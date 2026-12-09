"""Helper bersama untuk skrip build model statis Untai (Jangkar, Checkpoint, Pickup, Peti, Jebakan, Goal).

Diambil dari ngengat_build.py / gunting_build.py: bmesh helper, material Principled BSDF polos, preview Eevee
dengan AgX "AgX - Punchy" dan lighting tiga titik, ekspor FBX (objek terpilih, Apply Scalings "FBX All",
Forward -Z, Up Y, tanpa leaf bones), dan verifikasi impor ulang di scene sementara.

Konvensi: satuan meter, depan menghadap -Y (ke kamera setelah impor Unity dengan bakeAxisConversion),
+X Blender = +X Unity, +Z Blender = +Y Unity.

Pemakaian dari skrip aset:
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import untai_common as U
    P = U.begin("Jangkar", "Thread")     # reset scene, path .blend / preview / FBX
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

scene = None


def begin(asset, category):
    """Reset Blender ke scene kosong dan kembalikan path standar aset."""
    global scene
    root = sys.argv[sys.argv.index("--") + 1]
    paths = {
        "root": root,
        "blend": os.path.join(root, "Art", "Blender", asset + ".blend"),
        "prev_dir": os.path.join(root, "Art", "Blender", "preview"),
        "fbx_dir": os.path.join(root, "Assets", "Art", category, asset),
    }
    paths["fbx"] = os.path.join(paths["fbx_dir"], asset + ".fbx")
    paths["preview"] = os.path.join(paths["prev_dir"], asset.lower() + "_preview.png")
    os.makedirs(paths["prev_dir"], exist_ok=True)
    os.makedirs(paths["fbx_dir"], exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    return paths


# ---------------------------------------------------------------- material

def lin(h):
    h = h.lstrip("#")
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return tuple(((v / 12.92) if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4) for v in c) + (1.0,)


def lin_rgb(r, g, b):
    """Warna Unity (linear-ish sRGB 0..1 dari Color) ke hex untuk preview."""
    return "#%02X%02X%02X" % (round(r * 255), round(g * 255), round(b * 255))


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


# ---------------------------------------------------------------- bmesh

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


def to_obj(name, bm, material, collection=None):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    if material is not None:
        me.materials.append(material)
    ob = bpy.data.objects.new(name, me)
    (collection or scene.collection).objects.link(ob)
    return ob


def join(name, objs):
    objs = [o for o in objs if o is not None]
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    if len(objs) > 1:
        with bpy.context.temp_override(active_object=objs[0], selected_editable_objects=objs, selected_objects=objs):
            bpy.ops.object.join()
    ob = objs[0]
    ob.name = name
    ob.data.name = name
    return ob


def set_origin(ob, point):
    """Pindahkan origin objek ke titik dunia `point` tanpa menggeser geometri."""
    point = Vector(point)
    off = point - ob.matrix_world.translation
    ob.data.transform(Matrix.Translation(-off))
    ob.location = ob.location + off


def catmull(pts, n=8, closed=False):
    P = list(pts)
    out = []
    m = len(P)
    segs = m if closed else m - 1
    for i in range(segs):
        p0 = P[(i - 1) % m] if closed else P[max(i - 1, 0)]
        p1 = P[i % m]
        p2 = P[(i + 1) % m]
        p3 = P[(i + 2) % m] if closed else P[min(i + 2, m - 1)]
        for k in range(n):
            t = k / n
            t2, t3 = t * t, t * t * t
            out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t2 +
                              (-p0 + 3 * p1 - 3 * p2 + p3) * t3))
    if not closed:
        out.append(P[-1].copy())
    return out


def ellipsoid(name, center, radii, material, seg=24, rings=14):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    bmesh.ops.scale(bm, verts=bm.verts, vec=radii)
    bmesh.ops.translate(bm, verts=bm.verts, vec=center)
    finish(bm, 80)
    return to_obj(name, bm, material)


def tube(name, pts, r, material, r_end=None, mseg=10, sub=6, caps=True, closed=False, smooth_curve=True):
    """Tabung sepanjang kurva halus melalui pts (parallel transport); jari-jari mengecil dari r ke r_end."""
    V = [Vector(p) for p in pts]
    if closed:
        P = catmull(V, sub, closed=True) if smooth_curve else V
        caps = False
    elif len(V) > 2 and smooth_curve:
        P = catmull(V, sub)
    elif len(V) == 2:
        P = [V[0].lerp(V[1], i / 6) for i in range(7)]
    else:
        P = V
    r_end = r if r_end is None else r_end
    bm = bmesh.new()
    n = len(P)
    if closed:
        tang = [(P[(i + 1) % n] - P[(i - 1) % n]).normalized() for i in range(n)]
    else:
        tang = [(P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized() for i in range(n)]
    ref = Vector((0, 1, 0)) if abs(tang[0].y) < 0.9 else Vector((1, 0, 0))
    nrm = tang[0].cross(ref).normalized()
    rows = []
    for i in range(n):
        if i > 0:
            axis = tang[i - 1].cross(tang[i])
            if axis.length > 1e-6:
                ang = tang[i - 1].angle(tang[i])
                nrm = Matrix.Rotation(ang, 3, axis.normalized()) @ nrm
        bin_ = tang[i].cross(nrm).normalized()
        rr = r + (r_end - r) * (i / max(n - 1, 1))
        rows.append([bm.verts.new(P[i] + (nrm * math.cos(a) + bin_ * math.sin(a)) * rr)
                     for a in (math.tau * j / mseg for j in range(mseg))])
    last = n if closed else n - 1
    for i in range(last):
        ra, rb = rows[i], rows[(i + 1) % n]
        for j in range(mseg):
            bm.faces.new((ra[j], rb[j], rb[(j + 1) % mseg], ra[(j + 1) % mseg]))
    if caps:
        for i, sign in ((0, -1), (n - 1, 1)):
            rr = r if i == 0 else r_end
            c = bm.verts.new(P[i] + tang[i] * sign * rr * 0.8)
            row = rows[i]
            for j in range(mseg):
                f = (row[j], row[(j + 1) % mseg], c) if sign > 0 else (row[(j + 1) % mseg], row[j], c)
                bm.faces.new(f)
    finish(bm, 80)
    return to_obj(name, bm, material)


def lathe(name, profile, material, seg=48, axis="Z", center=(0, 0, 0), smooth_angle=40, bevel=0.0):
    """Putar profil [(r, h), ...] (dari bawah ke atas) mengelilingi sumbu. r = 0 di ujung menutup lubang.
    axis "Z": tegak. axis "Y": sumbu menghadap kamera, h positif ke arah kamera (-Y)."""
    bm = bmesh.new()
    rows = []
    for r, h in profile:
        if r <= 1e-6:
            rows.append([bm.verts.new((0, 0, h))])
        else:
            rows.append([bm.verts.new((r * math.cos(t), r * math.sin(t), h))
                         for t in (math.tau * j / seg for j in range(seg))])
    for a, b in zip(rows, rows[1:]):
        if len(a) == 1 and len(b) == 1:
            continue
        if len(a) == 1:
            for j in range(seg):
                bm.faces.new((a[0], b[j], b[(j + 1) % seg]))
        elif len(b) == 1:
            for j in range(seg):
                bm.faces.new((a[j], b[0], a[(j + 1) % seg]))
        else:
            for j in range(seg):
                bm.faces.new((a[j], b[j], b[(j + 1) % seg], a[(j + 1) % seg]))
    # tutup ujung yang masih terbuka
    for row in (rows[0], rows[-1]):
        if len(row) > 1:
            bm.faces.new(row)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0:
        bevel_sharp(bm, bevel, angle_deg=50)
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons, quad_method="BEAUTY", ngon_method="BEAUTY")
    if axis == "Y":
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"))
    elif axis == "X":
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
    bmesh.ops.translate(bm, verts=bm.verts, vec=center)
    finish(bm, smooth_angle)
    return to_obj(name, bm, material)


def box(name, size, material, center=(0, 0, 0), bevel=0.01, segments=2):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, verts=bm.verts, vec=size)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=segments, profile=0.5,
                        affect="EDGES", clamp_overlap=True)
    bmesh.ops.translate(bm, verts=bm.verts, vec=center)
    finish(bm, 50)
    return to_obj(name, bm, material)


def slab(name, outline_xz, y0, y1, material, bevel=0.005):
    """Poligon (bisa cekung) di bidang XZ, diekstrusi dari y0 ke y1."""
    bm = bmesh.new()
    vs = [bm.verts.new((p.x, y0, p.y)) for p in outline_xz]
    f = bm.faces.new(vs)
    res = bmesh.ops.extrude_face_region(bm, geom=[f])
    moved = [g for g in res["geom"] if isinstance(g, bmesh.types.BMVert)]
    bmesh.ops.translate(bm, verts=moved, vec=(0, y1 - y0, 0))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel > 0:
        bevel_sharp(bm, bevel, angle_deg=50)
    big = [fc for fc in bm.faces if len(fc.verts) > 4]
    bmesh.ops.triangulate(bm, faces=big, quad_method="BEAUTY", ngon_method="EAR_CLIP")
    finish(bm, 50)
    bm.normal_update()
    for fc in bm.faces:
        if abs(fc.normal.y) > 0.995:
            fc.smooth = False
    return to_obj(name, bm, material)


def torus(name, center, R, r, material, axis="Y", seg=40, mseg=12):
    """Cincin; axis = sumbu cincin ("Y" menghadap kamera, "Z" mendatar, "X")."""
    bm = bmesh.new()
    rows = []
    for i in range(seg):
        t = math.tau * i / seg
        rows.append([bm.verts.new(Vector((R * math.cos(t) + r * math.cos(p) * math.cos(t),
                                           R * math.sin(t) + r * math.cos(p) * math.sin(t),
                                           r * math.sin(p))))
                     for p in (math.tau * j / mseg for j in range(mseg))])
    for i in range(seg):
        ra, rb = rows[i], rows[(i + 1) % seg]
        for j in range(mseg):
            bm.faces.new((ra[j], rb[j], rb[(j + 1) % mseg], ra[(j + 1) % mseg]))
    if axis == "Y":
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"))
    elif axis == "X":
        bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "Y"))
    bmesh.ops.translate(bm, verts=bm.verts, vec=center)
    finish(bm, 80)
    return to_obj(name, bm, material)


def triangulate_all(ob):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    ngons = [f for f in bm.faces if len(f.verts) > 4]
    if ngons:
        bmesh.ops.triangulate(bm, faces=ngons, quad_method="BEAUTY", ngon_method="BEAUTY")
    bm.to_mesh(ob.data)
    bm.free()


def report(objs):
    tris = 0
    for o in objs:
        t = sum(len(p.vertices) - 2 for p in o.data.polygons)
        tris += t
        print("OBJ", o.name, "parent", o.parent.name if o.parent else None,
              "loc", tuple(round(v, 3) for v in o.location), "dims", tuple(round(v, 3) for v in o.dimensions),
              "tris", t, "mats", [m.name for m in o.data.materials])
    print("TOTAL_TRIS", tris)


def world_bounds(objs):
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        for v in o.data.vertices:
            w = o.matrix_world @ v.co
            lo = Vector(map(min, lo, w))
            hi = Vector(map(max, hi, w))
    print("BOUNDS min", tuple(round(v, 4) for v in lo), "max", tuple(round(v, 4) for v in hi))
    return lo, hi


# ---------------------------------------------------------------- preview

class Preview:
    """Lighting tiga titik, dinding belakang hijau sage, AgX Punchy, Eevee; gabungkan beberapa sudut jadi satu PNG."""

    def __init__(self, scale=1.0, wall_y=0.8, floor_z=None, res=(900, 700), target=(0, 0, 0)):
        self.coll = bpy.data.collections.new("Preview")
        scene.collection.children.link(self.coll)
        s = scale
        self.target = Vector(target)
        t = self.target
        self.light("Key", 130 * s * s, t + Vector((-1.6, -2.2, 1.8)) * s, 1.5 * s, (1.0, 0.95, 0.88))
        self.light("Fill", 45 * s * s, t + Vector((2.0, -1.8, 0.3)) * s, 2.0 * s, (0.85, 0.9, 1.0))
        self.light("Rim", 110 * s * s, t + Vector((0.6, 2.2, 1.6)) * s, 1.0 * s, (1, 1, 1))

        world = bpy.data.worlds.new("PreviewWorld")
        scene.world = world
        try:
            world.use_nodes = True
        except Exception:
            pass
        bg = next(n for n in world.node_tree.nodes if n.type == "BACKGROUND")
        bg.inputs[0].default_value = lin("#3A332E")
        bg.inputs[1].default_value = 0.6

        gmat = mat("Preview_Wall", "#8FA58A", 0.9)
        wb = bmesh.new()
        bmesh.ops.create_grid(wb, x_segments=1, y_segments=1, size=5 * s)
        wall = to_obj("Preview_Wall", wb, gmat, self.coll)
        wall.location = (t.x, wall_y * s if wall_y is not None else 0.8, t.z)
        wall.rotation_euler = (math.radians(90), 0, 0)
        if floor_z is not None:
            fb = bmesh.new()
            bmesh.ops.create_grid(fb, x_segments=1, y_segments=1, size=5 * s)
            floor = to_obj("Preview_Floor", fb, mat("Preview_Floor", "#7E9479", 0.9), self.coll)
            floor.location = (t.x, 0, floor_z)

        self.cam_d = bpy.data.cameras.new("PreviewCam")
        self.cam = bpy.data.objects.new("PreviewCam", self.cam_d)
        self.coll.objects.link(self.cam)
        scene.camera = self.cam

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
        scene.render.resolution_x, scene.render.resolution_y = res
        scene.render.film_transparent = False
        scene.render.image_settings.file_format = "PNG"

    def light(self, name, energy, loc, size, color):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy = energy
        ld.color = color
        ld.size = size
        ob = bpy.data.objects.new(name, ld)
        ob.location = loc
        ob.rotation_euler = (self.target - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        self.coll.objects.link(ob)

    def render(self, out_png, shots):
        """shots: [(cam_loc, ortho_scale_or_None, setup_fn_or_None, target_or_None), ...]"""
        tmp = out_png + "_tmp"
        os.makedirs(tmp, exist_ok=True)
        files = []
        for i, shot in enumerate(shots):
            loc, ortho, fn = shot[0], shot[1], shot[2]
            target = Vector(shot[3]) if len(shot) > 3 and shot[3] is not None else self.target
            if fn:
                fn()
            self.cam.location = loc
            self.cam.rotation_euler = (target - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
            if ortho:
                self.cam_d.type = "ORTHO"
                self.cam_d.ortho_scale = ortho
            else:
                self.cam_d.type = "PERSP"
                self.cam_d.lens = 60
            p = os.path.join(tmp, "%d.png" % i)
            scene.render.filepath = p
            bpy.ops.render.render(write_still=True)
            files.append(p)
        imgs = []
        for p in files:
            im = bpy.data.images.load(p)
            w, h = im.size
            imgs.append(np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4))
            bpy.data.images.remove(im)
        comb = np.concatenate(imgs, axis=1)
        H, W = comb.shape[:2]
        out = bpy.data.images.new("preview_out", W, H, alpha=True)
        out.pixels = comb.ravel()
        out.filepath_raw = out_png
        out.file_format = "PNG"
        out.save()
        bpy.data.images.remove(out)
        for p in files:
            os.remove(p)
        os.rmdir(tmp)
        print("PREVIEW", out_png)


# ---------------------------------------------------------------- simpan, ekspor, verifikasi

def save_blend(path):
    bpy.ops.wm.save_as_mainfile(filepath=path)
    print("SAVED", path)


def export_fbx(path, objs, active):
    for o in bpy.context.view_layer.objects:
        o.select_set(o in objs)
    bpy.context.view_layer.objects.active = active
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH", "EMPTY"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             add_leaf_bones=False, bake_anim=False, use_mesh_modifiers=True,
                             mesh_smooth_type="OFF")
    print("EXPORTED", path)


def verify_fbx(path):
    vs = bpy.data.scenes.new("FBX_Verify")
    before = set(bpy.data.objects)
    with bpy.context.temp_override(scene=vs, view_layer=vs.view_layers[0]):
        bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    for o in sorted(new, key=lambda o: o.name):
        print("REIMPORT", o.name, "parent", o.parent.name if o.parent else None,
              "loc", tuple(round(v, 4) for v in o.location),
              "rot", tuple(round(math.degrees(v), 2) for v in o.rotation_euler),
              "scale", tuple(round(v, 3) for v in o.scale),
              "dims", tuple(round(v, 3) for v in o.dimensions),
              "mats", [m.name for m in o.data.materials] if o.data else None)
    for o in new:
        me = o.data
        bpy.data.objects.remove(o)
        if me and me.users == 0:
            bpy.data.meshes.remove(me)
    bpy.data.scenes.remove(vs)
    print("VERIFY_COUNT", len(new))
    return len(new)
