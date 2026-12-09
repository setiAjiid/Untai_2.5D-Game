"""Bangun model Gunting (konsep A) di Blender background, render preview, simpan .blend, ekspor FBX.

Konvensi: satuan meter, wajah menghadap -Y, bilah ke +X, pivot sekrup di origin, sumbu putar bilah = Y
(menjadi Z lokal di Unity). Model hasil impor menghadap -Z Unity (ke kamera), jadi tanpa rotasi tambahan.
BladeA: bilah di atas garis tengah, gagang di bawah (di Unity Euler(0,0,+open) mengangkat ujungnya).
BladeB: kebalikannya.

Jalankan: blender --background --factory-startup --python gunting_build.py -- <root proyek>
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix, Quaternion

ROOT = sys.argv[sys.argv.index("--") + 1]
BLEND = os.path.join(ROOT, "Art", "Blender", "Gunting.blend")
PREV_DIR = os.path.join(ROOT, "Art", "Blender", "preview")
FBX_DIR = os.path.join(ROOT, "Assets", "Art", "Characters", "Gunting")
FBX = os.path.join(FBX_DIR, "Gunting.fbx")
os.makedirs(PREV_DIR, exist_ok=True)
os.makedirs(FBX_DIR, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
scene.unit_settings.scale_length = 1.0


def lin(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(((v / 12.92) if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in c) + (1.0,)


def mat(name, hexcol, rough=0.6, metal=0.0):
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = lin(hexcol)
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Metallic"].default_value = metal
    m.diffuse_color = lin(hexcol)
    return m


M_STEEL = mat("Gunting_Steel", "#BCC3CC", 0.32, 0.55)
M_WOOD = mat("Gunting_Walnut", "#6B4226", 0.55)
M_THREAD = mat("Gunting_Thread", "#E2711A", 0.8)
M_BUTTON = mat("Gunting_Button", "#D9A866", 0.5)
M_RIM = mat("Gunting_ButtonRim", "#9A6634", 0.5)
M_EYE = mat("Gunting_EyeWhite", "#FFF8EC", 0.35)
M_INK = mat("Gunting_Ink", "#2A1C12", 0.4)
M_BRASS = mat("Gunting_Brass", "#C9A24A", 0.35, 0.6)


# ---------------------------------------------------------------- helpers bmesh

def bevel_sharp(bm, width, angle_deg=30, segments=2):
    edges = [e for e in bm.edges if e.is_manifold and e.calc_face_angle(0) > math.radians(angle_deg)]
    if edges:
        bmesh.ops.bevel(bm, geom=edges, offset=width, segments=segments, profile=0.5,
                        affect="EDGES", clamp_overlap=True)


def finish(bm, smooth_angle=45):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    for f in bm.faces:
        f.smooth = True
    for e in bm.edges:
        if e.is_manifold and e.calc_face_angle(0) > math.radians(smooth_angle):
            e.smooth = False


def to_obj(name, bm, material):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    me.materials.append(material)
    ob = bpy.data.objects.new(name, me)
    scene.collection.objects.link(ob)
    return ob


def profile(name, pts_xz, y0, y1, material, bevel=0.006):
    """Poligon di bidang XZ, diekstrusi dari y0 ke y1."""
    bm = bmesh.new()
    vs = [bm.verts.new((x, y0, z)) for x, z in pts_xz]
    f = bm.faces.new(vs)
    res = bmesh.ops.extrude_face_region(bm, geom=[f])
    moved = [g for g in res["geom"] if isinstance(g, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=moved, vec=(0, y1 - y0, 0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0:
        bevel_sharp(bm, bevel)
    finish(bm)
    return to_obj(name, bm, material)


def disk(name, r, y0, y1, material, x=0.0, z=0.0, seg=40, bevel=0.006):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=abs(y1 - y0))
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"))
    bmesh.ops.translate(bm, verts=bm.verts, vec=(x, (y0 + y1) / 2, z))
    if bevel > 0:
        bevel_sharp(bm, bevel)
    finish(bm)
    return to_obj(name, bm, material)


def ellipsoid(name, center, radii, material, seg=24, rings=14):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    bmesh.ops.scale(bm, verts=bm.verts, vec=radii)
    bmesh.ops.translate(bm, verts=bm.verts, vec=center)
    finish(bm, 80)
    return to_obj(name, bm, material)


def torus(name, center, R, r, material, axis=(0, 1, 0), arc=None, seg=40, mseg=12):
    """Torus dengan sumbu `axis`. arc=(a0, a1) derajat untuk busur sebagian (ujung ditutup bola)."""
    bm = bmesh.new()
    full = arc is None
    a0, a1 = (0.0, 360.0) if full else arc
    n = seg if full else max(4, int(seg * (a1 - a0) / 360) + 1)
    rows = []
    for i in range(n):
        t = math.radians(a0 + (a1 - a0) * i / (n if full else n - 1))
        c = Vector((R * math.cos(t), 0, R * math.sin(t)))
        radial = Vector((math.cos(t), 0, math.sin(t)))
        row = []
        for j in range(mseg):
            p = math.tau * j / mseg
            row.append(bm.verts.new(c + radial * (r * math.cos(p)) + Vector((0, r * math.sin(p), 0))))
        rows.append(row)
    for i in range(n if full else n - 1):
        ra, rb = rows[i], rows[(i + 1) % n]
        for j in range(mseg):
            bm.faces.new((ra[j], rb[j], rb[(j + 1) % mseg], ra[(j + 1) % mseg]))
    if not full:
        for row in (rows[0], rows[-1]):
            bm.faces.new(row)
    q = Vector((0, 1, 0)).rotation_difference(Vector(axis))
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=q.to_matrix())
    bmesh.ops.translate(bm, verts=bm.verts, vec=center)
    finish(bm, 70)
    return to_obj(name, bm, material)


def join(name, objs):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    with bpy.context.temp_override(active_object=objs[0], selected_editable_objects=objs, selected_objects=objs):
        bpy.ops.object.join()
    ob = objs[0]
    ob.name = name
    ob.data.name = name
    return ob


# ---------------------------------------------------------------- satu bilah + gagang

BLADE_PTS = [(-0.02, 0.0), (0.52, 0.0), (0.552, -0.004), (0.556, 0.010), (0.53, 0.024), (0.46, 0.040),
             (0.36, 0.056), (0.25, 0.068), (0.14, 0.076), (0.05, 0.079), (-0.02, 0.072)]
RING_C = Vector((-0.355, 0.0, -0.092))
RING_R, RING_r = 0.072, 0.026


def piece(tag, s, y0, y1):
    """s=+1: bilah di atas garis tengah, gagang di bawah. s=-1: dicerminkan."""
    pts = [(x, z * s) for x, z in BLADE_PTS]
    if s < 0:
        pts.reverse()
    blade = profile("Blade" + tag + "_blade", pts, y0, y1, M_STEEL, bevel=0.007)
    boss = disk("Blade" + tag + "_boss", 0.074, y0, y1, M_STEEL, bevel=0.007)
    blade = join("Blade" + tag, [blade, boss])

    yc = (y0 + y1) / 2
    ring_c = Vector((RING_C.x, yc, RING_C.z * s))
    # batang gagang: dari pinggir bos ke cincin, sedikit meruncing
    p0 = Vector((-0.04, -0.012 * s))
    p1 = Vector((ring_c.x + 0.05, ring_c.z - 0.0 * s + 0.045 * s))
    d = (p1 - p0).normalized()
    nrm = Vector((-d.y, d.x))
    w0, w1 = 0.034, 0.024
    sh = [p0 + nrm * w0, p1 + nrm * w1, p1 - nrm * w1, p0 - nrm * w0]
    sh_pts = [(v.x, v.y) for v in sh]
    if s < 0:
        sh_pts.reverse()
    shank = profile("Handle" + tag + "_shank", sh_pts, y0 - 0.004, y1 + 0.004, M_WOOD, bevel=0.008)
    ring = torus("Handle" + tag + "_ring", ring_c, RING_R, RING_r, M_WOOD, axis=(0, 1, 0), seg=48, mseg=14)
    parts = [shank, ring]
    # lilitan benang oranye di sisi luar cincin
    base = 90 if s < 0 else 270
    step = math.degrees(0.019 / RING_R)
    for k in range(-4, 5):
        # base 270 = bawah cincin untuk s=+1 (cincin di bawah), 90 = atas untuk s=-1
        t = math.radians(base + k * step)
        c = ring_c + Vector((RING_R * math.cos(t), 0, RING_R * math.sin(t)))
        tan = Vector((-math.sin(t), 0, math.cos(t)))
        parts.append(torus("Handle" + tag + "_wrap%d" % k, c, RING_r + 0.004, 0.0075, M_THREAD,
                           axis=tan, seg=20, mseg=8))
    # dua ikatan benang di batang
    for f in (0.35, 0.62):
        p = p0.lerp(p1, f)
        band = [p + nrm * 0.036 + d * 0.011, p - nrm * 0.036 + d * 0.011,
                p - nrm * 0.036 - d * 0.011, p + nrm * 0.036 - d * 0.011]
        band = [(v.x, v.y) for v in band]
        if s < 0:
            band.reverse()
        parts.append(profile("Handle" + tag + "_band%.0f" % (f * 100), band,
                             y0 - 0.009, y1 + 0.009, M_THREAD, bevel=0.005))
    handle = join("Handle" + tag, parts)
    handle.parent = blade
    return blade, handle


bladeA, handleA = piece("A", +1, -0.034, -0.003)  # depan, bilah di atas
bladeB, handleB = piece("B", -1, 0.003, 0.034)    # belakang, bilah di bawah

# ---------------------------------------------------------------- kepala sekrup = kancing berwajah
hub_parts = [
    disk("Hub_base", 0.105, -0.074, -0.036, M_BUTTON, bevel=0.01),
    ellipsoid("Hub_dome", (0, -0.074, 0), (0.094, 0.024, 0.094), M_BUTTON, seg=40, rings=16),
    torus("Hub_rim", (0, -0.068, 0), 0.099, 0.013, M_RIM, seg=56, mseg=12),
    disk("Hub_screwBack", 0.036, 0.034, 0.052, M_BRASS, bevel=0.006),
]
for i, ang in enumerate((45, 135, 225, 315)):
    a = math.radians(ang)
    rd = Vector((math.cos(a), math.sin(a)))
    tg = Vector((-rd.y, rd.x))
    pts = [rd * 0.084 + tg * 0.007, rd * 0.116 + tg * 0.007, rd * 0.116 - tg * 0.007, rd * 0.084 - tg * 0.007]
    hub_parts.append(profile("Hub_stitch%d" % i, [(v.x, v.y) for v in pts][::-1], -0.088, -0.060, M_THREAD,
                             bevel=0.004))
for sx in (-1, 1):
    ex = 0.038 * sx
    hub_parts.append(ellipsoid("Hub_eye%d" % sx, (ex, -0.095, 0.012), (0.027, 0.016, 0.031), M_EYE))
    hub_parts.append(ellipsoid("Hub_pupil%d" % sx, (ex + 0.008, -0.108, 0.008), (0.015, 0.008, 0.017), M_INK))
    hub_parts.append(ellipsoid("Hub_glint%d" % sx, (ex + 0.013, -0.1155, 0.016), (0.0045, 0.002, 0.0045), M_EYE,
                               seg=10, rings=6))
    # alis marah: ujung dalam lebih rendah
    outer = Vector((0.066 * sx, 0.064))
    inner = Vector((0.016 * sx, 0.046))
    d = (inner - outer).normalized()
    n = Vector((-d.y, d.x)) * 0.0075
    pts = [outer + n, inner + n, inner - n, outer - n]
    pts = [(v.x, v.y) for v in pts]
    if sx < 0:
        pts.reverse()
    hub_parts.append(profile("Hub_brow%d" % sx, pts, -0.112, -0.094, M_INK, bevel=0.004))
hub_parts.append(torus("Hub_mouth", (0.004, -0.097, -0.058), 0.016, 0.0048, M_INK, axis=(0, 1, 0),
                       arc=(35, 145), seg=24, mseg=8))
hub = join("Hub", hub_parts)

MODEL = [hub, bladeA, handleA, bladeB, handleB]
for o in MODEL:
    print("OBJ", o.name, "parent", o.parent.name if o.parent else None, "dims", tuple(round(v, 3) for v in o.dimensions),
          "faces", len(o.data.polygons), "mats", [m.name for m in o.data.materials])

# ---------------------------------------------------------------- preview: AgX Punchy + 3 titik
prev = bpy.data.collections.new("Preview")
scene.collection.children.link(prev)


def light(name, kind, energy, loc, size, color=(1, 1, 1)):
    ld = bpy.data.lights.new(name, kind)
    ld.energy = energy
    ld.color = color
    if kind == "AREA":
        ld.size = size
    ob = bpy.data.objects.new(name, ld)
    ob.location = loc
    ob.rotation_euler = (Vector((0, 0, 0)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    prev.objects.link(ob)
    return ob


light("Key", "AREA", 120, (-1.6, -2.2, 1.8), 1.5, (1.0, 0.95, 0.88))
light("Fill", "AREA", 40, (2.0, -1.8, 0.3), 2.0, (0.85, 0.9, 1.0))
light("Rim", "AREA", 90, (0.6, 2.2, 1.6), 1.0)

world = bpy.data.worlds.new("PreviewWorld")
scene.world = world
try:
    world.use_nodes = True
except Exception:
    pass
bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
bg.inputs[0].default_value = lin("#3A332E")
bg.inputs[1].default_value = 0.6

ground_bm = bmesh.new()
bmesh.ops.create_grid(ground_bm, x_segments=1, y_segments=1, size=3)
gmat = mat("Preview_Floor", "#8FA58A", 0.9)
ground = to_obj("Preview_Floor", ground_bm, gmat)
ground.location = (0, 0.4, -0.35)
ground.rotation_euler = (math.radians(90), 0, 0)  # dinding belakang hijau sage
scene.collection.objects.unlink(ground)
prev.objects.link(ground)

cam_d = bpy.data.cameras.new("PreviewCam")
cam = bpy.data.objects.new("PreviewCam", cam_d)
prev.objects.link(cam)
scene.camera = cam

try:
    scene.view_settings.view_transform = "AgX"
except TypeError as e:
    print("VT?", e)
if scene.view_settings.view_transform == "AgX":
    for cand in ("AgX - Punchy", "Punchy"):
        try:
            scene.view_settings.look = cand
            break
        except TypeError as e:
            print("LOOK?", e)
print("VIEW", scene.view_settings.view_transform, scene.view_settings.look)

for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES"):
    try:
        scene.render.engine = eng
        break
    except TypeError:
        continue
print("ENGINE", scene.render.engine)
if scene.render.engine == "CYCLES":
    scene.cycles.samples = 48
scene.render.resolution_x = 900
scene.render.resolution_y = 640
scene.render.film_transparent = False
scene.render.image_settings.file_format = "PNG"


def shoot(path, cam_loc, ortho=None, open_deg=0.0):
    # rotasi Y negatif di Blender = ujung naik (sama dengan +open di Unity)
    bladeA.rotation_euler = (0, math.radians(-open_deg), 0)
    bladeB.rotation_euler = (0, math.radians(open_deg), 0)
    cam.location = cam_loc
    target = Vector((0.03, 0, 0))
    cam.rotation_euler = (target - Vector(cam_loc)).to_track_quat("-Z", "Y").to_euler()
    if ortho:
        cam_d.type = "ORTHO"
        cam_d.ortho_scale = ortho
    else:
        cam_d.type = "PERSP"
        cam_d.lens = 70
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


tmp = os.path.join(PREV_DIR, "_tmp")
os.makedirs(tmp, exist_ok=True)
shots = [
    (os.path.join(tmp, "a.png"), (0.03, -3.0, 0.0), 1.35, 14),
    (os.path.join(tmp, "b.png"), (0.03, -3.0, 0.0), 1.35, 45),
    (os.path.join(tmp, "c.png"), (1.5, -2.6, 1.0), None, 20),
]
for p, loc, o, a in shots:
    shoot(p, loc, o, a)
bladeA.rotation_euler = (0, 0, 0)
bladeB.rotation_euler = (0, 0, 0)

# gabungkan tiga render jadi satu gambar lebar
imgs = []
for p, *_ in shots:
    im = bpy.data.images.load(p)
    w, h = im.size
    arr = np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4)
    imgs.append(arr)
    bpy.data.images.remove(im)
comb = np.concatenate(imgs, axis=1)
H, W = comb.shape[:2]
out = bpy.data.images.new("gunting_preview", W, H, alpha=True)
out.pixels = comb.ravel()
out.filepath_raw = os.path.join(PREV_DIR, "gunting_preview.png")
out.file_format = "PNG"
out.save()
for p, *_ in shots:
    os.remove(p)
os.rmdir(tmp)
print("PREVIEW", out.filepath_raw)

# ---------------------------------------------------------------- simpan .blend
bpy.ops.wm.save_as_mainfile(filepath=BLEND)
print("SAVED", BLEND)

# ---------------------------------------------------------------- ekspor FBX (objek model saja)
for o in bpy.context.view_layer.objects:
    o.select_set(o in MODEL)
bpy.context.view_layer.objects.active = hub
bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, object_types={"MESH"},
                         apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                         add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=True,
                         mesh_smooth_type="OFF")
print("EXPORTED", FBX)

# ---------------------------------------------------------------- verifikasi impor ulang di scene sementara
vs = bpy.data.scenes.new("FBX_Verify")
before = set(bpy.data.objects)
with bpy.context.temp_override(scene=vs, view_layer=vs.view_layers[0]):
    bpy.ops.import_scene.fbx(filepath=FBX)
new = [o for o in bpy.data.objects if o not in before]
for o in sorted(new, key=lambda o: o.name):
    print("REIMPORT", o.name, "parent", o.parent.name if o.parent else None,
          "loc", tuple(round(v, 4) for v in o.location),
          "rot", tuple(round(math.degrees(v), 2) for v in o.rotation_euler),
          "scale", tuple(round(v, 3) for v in o.scale),
          "dims", tuple(round(v, 3) for v in o.dimensions))
for o in new:
    me = o.data
    bpy.data.objects.remove(o)
    if me and me.users == 0:
        bpy.data.meshes.remove(me)
bpy.data.scenes.remove(vs)
print("DONE")
