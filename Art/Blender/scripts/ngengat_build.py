"""Bangun model Ngengat (konsep A: pompom flanel) di Blender background, render preview, simpan .blend,
ekspor FBX.

Konvensi: satuan meter, wajah menghadap -Y (ke kamera setelah impor Unity), pusat badan di origin (sama dengan
bola primitif lama). Sayap terbentang di bidang XZ (menghadap kamera) sehingga kepakan di sumbu Y Blender
(= Z lokal Unity) terlihat penuh dari samping layar.
- Body   : badan pompom berbulu, SATU material (diganti warna aksi oleh MothBrain).
- WingL/R: objek terpisah, origin tepat di pangkal sayap, rotasi identitas saat netral. Unity
           Euler(0,0,+a) pada WingL = rotasi Y -a di Blender (ujung sayap turun).
- Face, Antennae, Legs: detail netral yang tidak ikut berganti warna.

Jalankan: blender --background --factory-startup --python ngengat_build.py -- <root proyek>
"""
import bpy, bmesh, math, os, sys
import numpy as np
from mathutils import Vector, Matrix

ROOT = sys.argv[sys.argv.index("--") + 1]
BLEND = os.path.join(ROOT, "Art", "Blender", "Ngengat.blend")
PREV_DIR = os.path.join(ROOT, "Art", "Blender", "preview")
FBX_DIR = os.path.join(ROOT, "Assets", "Art", "Characters", "Ngengat")
FBX = os.path.join(FBX_DIR, "Ngengat.fbx")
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


M_FELT = mat("Ngengat_BodyFelt", "#D6CCE0", 0.95)      # badan (di game diganti warna aksi)
M_WING_F = mat("Ngengat_WingFore", "#D3BA93", 0.9)
M_WING_H = mat("Ngengat_WingHind", "#B8946A", 0.9)
M_STITCH = mat("Ngengat_Stitch", "#6B4226", 0.8)
M_BUTTON = mat("Ngengat_Button", "#D9A866", 0.5)
M_RIM = mat("Ngengat_ButtonRim", "#9A6634", 0.5)
M_THREAD = mat("Ngengat_Thread", "#E2711A", 0.8)
M_EYE = mat("Ngengat_Eye", "#1E1611", 0.12)
M_GLINT = mat("Ngengat_Glint", "#FFF8EC", 0.3)
M_TOOTH = mat("Ngengat_Tooth", "#FFF4E0", 0.35)
M_ANT = mat("Ngengat_Antenna", "#6B4226", 0.7)
M_LEG = mat("Ngengat_Leg", "#4A3324", 0.7)

RX, RY, RZ = 0.23, 0.20, 0.21   # jari-jari badan (lebar, tebal, tinggi)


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


def catmull(pts, n=8, closed=False):
    """Kurva Catmull-Rom melalui pts (Vector)."""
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


def fuzzy(name, center, radii, material, amp, seed, seg=56, rings=32, front_damp=True):
    """Ellipsoid berbulu: benjolan bulu lembut di sepanjang normal, lebih halus di area wajah (-Y)."""
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=1.0)
    rx, ry, rz = radii
    for v in bm.verts:
        n = v.co.normalized()
        az = math.atan2(n.y, n.x)
        el = math.asin(max(-1.0, min(1.0, n.z)))
        f = 0.6 * math.sin(9 * az + seed) * math.cos(7 * el + 0.5 * seed) + \
            0.4 * math.sin(15 * az + 2 * seed) * math.sin(11 * el + seed)
        f = (0.5 + 0.5 * f) ** 3
        w = 1.0
        if front_damp:
            t = max(0.0, min(1.0, (n.y + 0.92) / 0.55))
            w = 0.25 + 0.75 * t * t * (3 - 2 * t)
        p = Vector((n.x * rx, n.y * ry, n.z * rz))
        nn = Vector((n.x / rx, n.y / ry, n.z / rz)).normalized()
        v.co = p + nn * (amp * w * f) + Vector(center)
    bmesh.ops.smooth_vert(bm, verts=bm.verts, factor=0.3, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    finish(bm, 85)
    return to_obj(name, bm, material)


def tube(name, pts, r, material, r_end=None, mseg=10, sub=6, caps=True):
    """Tabung sepanjang kurva halus melalui pts; jari-jari mengecil dari r ke r_end."""
    P = catmull([Vector(p) for p in pts], sub) if len(pts) > 2 else [Vector(p) for p in pts]
    if len(pts) == 2:
        a, b = P
        P = [a.lerp(b, i / 6) for i in range(7)]
    r_end = r if r_end is None else r_end
    bm = bmesh.new()
    n = len(P)
    tang = [(P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized() for i in range(n)]
    ref = Vector((0, 1, 0)) if abs(tang[0].y) < 0.9 else Vector((1, 0, 0))
    nrm = tang[0].cross(ref).normalized()
    rows = []
    for i in range(n):
        if i > 0:
            # parallel transport
            axis = tang[i - 1].cross(tang[i])
            if axis.length > 1e-6:
                ang = tang[i - 1].angle(tang[i])
                nrm = Matrix.Rotation(ang, 3, axis.normalized()) @ nrm
        bin_ = tang[i].cross(nrm).normalized()
        rr = r + (r_end - r) * (i / (n - 1))
        row = []
        for j in range(mseg):
            a = math.tau * j / mseg
            row.append(bm.verts.new(P[i] + (nrm * math.cos(a) + bin_ * math.sin(a)) * rr))
        rows.append(row)
    for i in range(n - 1):
        for j in range(mseg):
            bm.faces.new((rows[i][j], rows[i + 1][j], rows[i + 1][(j + 1) % mseg], rows[i][(j + 1) % mseg]))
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


def slab(name, outline_xz, y0, y1, material, bevel=0.005):
    """Poligon (bisa cekung) di bidang XZ, diekstrusi dari y0 ke y1, sisi depan/belakang ditriangulasi."""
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
    # sisi datar depan/belakang tanpa smooth agar tidak belang; tepi bevel tetap halus
    bm.normal_update()
    for fc in bm.faces:
        if abs(fc.normal.y) > 0.995:
            fc.smooth = False
    return to_obj(name, bm, material)


def disk(name, r, y0, y1, material, x=0.0, z=0.0, seg=32, bevel=0.004):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=abs(y1 - y0))
    bmesh.ops.rotate(bm, verts=bm.verts, cent=(0, 0, 0), matrix=Matrix.Rotation(math.radians(90), 3, "X"))
    bmesh.ops.translate(bm, verts=bm.verts, vec=(x, (y0 + y1) / 2, z))
    if bevel > 0:
        bevel_sharp(bm, bevel)
    finish(bm)
    return to_obj(name, bm, material)


def torus_y(name, center, R, r, material, seg=36, mseg=10):
    """Cincin di bidang XZ (sumbu Y)."""
    pts = []
    bm = bmesh.new()
    rows = []
    for i in range(seg):
        t = math.tau * i / seg
        c = Vector((R * math.cos(t), 0, R * math.sin(t)))
        radial = Vector((math.cos(t), 0, math.sin(t)))
        rows.append([bm.verts.new(Vector(center) + c + radial * (r * math.cos(p)) + Vector((0, r * math.sin(p), 0)))
                     for p in (math.tau * j / mseg for j in range(mseg))])
    for i in range(seg):
        ra, rb = rows[i], rows[(i + 1) % seg]
        for j in range(mseg):
            bm.faces.new((ra[j], rb[j], rb[(j + 1) % mseg], ra[(j + 1) % mseg]))
    finish(bm, 70)
    return to_obj(name, bm, material)


def surf_y(x, z, off=0.0):
    """Titik permukaan depan badan (ellipsoid dasar) pada (x, z), digeser off ke depan."""
    k = 1 - (x / RX) ** 2 - (z / RZ) ** 2
    return -RY * math.sqrt(max(k, 0.0)) - off


# ---------------------------------------------------------------- badan pompom (satu material)
body_parts = [fuzzy("Body", (0, 0, 0), (RX, RY, RZ), M_FELT, 0.034, 0.7)]
for i, (x, z, r) in enumerate(((-0.075, 0.175, 0.07), (0.0, 0.2, 0.075), (0.078, 0.172, 0.068))):
    body_parts.append(fuzzy("Body_tuft%d" % i, (x, 0.02, z), (r, r * 0.95, r * 0.9), M_FELT, 0.012, 1.3 + i,
                            seg=28, rings=16, front_damp=False))
# jambul kecil di dada (bulu leher) supaya siluet bawah tidak bulat sempurna
for i, x in enumerate((-0.06, 0.0, 0.06)):
    body_parts.append(fuzzy("Body_ruff%d" % i, (x, -0.06, -0.165), (0.065, 0.06, 0.05), M_FELT, 0.01, 2.1 + i,
                            seg=24, rings=14, front_damp=False))
body = join("Body", body_parts)

# ---------------------------------------------------------------- wajah (mata besar, seringai, gigi, benang)
face = []
for sx in (-1, 1):
    ex, ez = 0.074 * sx, 0.03
    ey = surf_y(ex, ez) + 0.012
    face.append(ellipsoid("Face_eye%d" % sx, (ex, ey, ez), (0.056, 0.03, 0.064), M_EYE, seg=32, rings=18))
    face.append(ellipsoid("Face_glint%d" % sx, (ex + 0.02, ey - 0.026, ez + 0.026), (0.014, 0.006, 0.016),
                          M_GLINT, seg=12, rings=8))
    face.append(ellipsoid("Face_glintS%d" % sx, (ex - 0.016, ey - 0.026, ez - 0.022), (0.006, 0.004, 0.006),
                          M_GLINT, seg=10, rings=6))
    # kelopak nakal: separuh atas mata sedikit tertutup bulu (garis tebal miring)
    lid = [Vector((ex - 0.05 * sx, 0, ez + 0.05)), Vector((ex + 0.0, 0, ez + 0.068)),
           Vector((ex + 0.05 * sx, 0, ez + 0.058))]
    lid3 = [(p.x, surf_y(p.x, p.z, 0.014), p.z) for p in lid]
    face.append(tube("Face_lid%d" % sx, lid3, 0.008, M_EYE, r_end=0.006))

# seringai miring: sudut kanan lebih tinggi
mouth = []
for i in range(9):
    u = -1 + 2 * i / 8
    x = 0.046 * u
    z = -0.07 - 0.02 * (1 - u * u) + 0.009 * u
    mouth.append((x, surf_y(x, z, 0.006), z))
face.append(tube("Face_mouth", mouth, 0.0065, M_EYE))
# dua gigi tonggos
for i, x in enumerate((-0.011, 0.011)):
    w, h = 0.0095, 0.024
    pts = [Vector((x - w, -0.085)), Vector((x + w, -0.085)), Vector((x + w, -0.085 - h)), Vector((x - w, -0.085 - h))]
    yf = surf_y(x, -0.095, 0.004)
    face.append(slab("Face_tooth%d" % i, pts[::-1], yf - 0.008, yf + 0.006, M_TOOTH, bevel=0.0045))
# benang oranye curian yang menjuntai dari sudut mulut kiri
strand = [(-0.04, surf_y(-0.04, -0.072, 0.008), -0.072), (-0.06, surf_y(-0.06, -0.11, 0.01), -0.11),
          (-0.05, surf_y(-0.05, -0.15, 0.03), -0.15), (-0.075, -0.15, -0.205), (-0.06, -0.13, -0.26),
          (-0.085, -0.12, -0.3)]
face.append(tube("Face_strand", strand, 0.0085, M_THREAD, r_end=0.007))
face.append(ellipsoid("Face_strandEnd", (-0.087, -0.12, -0.305), (0.012, 0.012, 0.016), M_THREAD, seg=12, rings=8))
face = join("Face", face)

# ---------------------------------------------------------------- antena berbulu
ant = []
for sx in (-1, 1):
    stem = [(0.05 * sx, -0.07, 0.2), (0.085 * sx, -0.09, 0.28), (0.14 * sx, -0.09, 0.335),
            (0.2 * sx, -0.075, 0.355), (0.24 * sx, -0.06, 0.335)]
    ant.append(tube("Ant_stem%d" % sx, stem, 0.009, M_ANT, r_end=0.006))
    curve = catmull([Vector(p) for p in stem], 10)
    for k in range(4, len(curve) - 3, 4):
        p = curve[k]
        t = (curve[k + 1] - curve[k - 1]).normalized()
        side = Vector((-t.z, 0, t.x)).normalized()
        ln = 0.032 * (1 - 0.4 * k / len(curve))
        for sgn in (-1, 1):
            tip = p + side * sgn * ln + t * 0.016
            ant.append(tube("Ant_barb%d_%d_%d" % (sx, k, sgn), [p, tip], 0.0045, M_ANT, r_end=0.003, mseg=6))
    ant.append(ellipsoid("Ant_tip%d" % sx, stem[-1], (0.014, 0.014, 0.014), M_ANT, seg=12, rings=8))
antennae = join("Antennae", ant)

# ---------------------------------------------------------------- kaki kecil menjuntai
legs = []
for sx in (-1, 1):
    for x0, y0, splay in ((0.05, -0.08, 0.02), (0.125, -0.04, 0.05)):
        a = Vector((x0 * sx, y0, -0.15))
        b = Vector(((x0 + splay) * sx, y0 - 0.02, -0.215))
        c = Vector(((x0 + splay + 0.012) * sx, y0 - 0.035, -0.255))
        legs.append(tube("Leg%d_%d" % (sx, int(x0 * 1000)), [a, b, c], 0.011, M_LEG, r_end=0.009, mseg=8))
        legs.append(ellipsoid("Foot%d_%d" % (sx, int(x0 * 1000)), c + Vector((0.004 * sx, -0.006, -0.008)),
                              (0.016, 0.018, 0.012), M_LEG, seg=12, rings=8))
legs = join("Legs", legs)

# ---------------------------------------------------------------- sayap (objek terpisah, pivot di pangkal)
WING_ROOT_X, WING_ROOT_Y, WING_ROOT_Z = 0.1, 0.075, 0.03
FORE = [(0.0, 0.07), (0.12, 0.17), (0.28, 0.235), (0.43, 0.245), (0.53, 0.2), (0.56, 0.12), (0.52, 0.045),
        (0.42, 0.005), (0.28, -0.015), (0.12, -0.02), (0.0, -0.025)]
HIND = [(0.0, 0.0), (0.14, -0.02), (0.26, -0.075), (0.31, -0.155), (0.27, -0.235), (0.17, -0.26),
        (0.08, -0.19), (0.01, -0.09)]
BITES = [((0.2, -0.272), 0.042), ((0.29, -0.2), 0.032)]   # gigitan di sayap belakang kiri


def outline(pts, s, bites=None, n=10):
    P = catmull([Vector((x, z)) for x, z in pts], n, closed=True)
    if bites:
        for c, r in bites:
            c = Vector(c)
            for i, p in enumerate(P):
                d = p - c
                if d.length < r:
                    P[i] = c + d.normalized() * r
    P = [Vector((p.x * s, p.y)) for p in P]
    if s < 0:
        P.reverse()
    return P


def stitches(tag, pts, s, inset, y, step=0.034, dash=0.016, bites=None):
    """Jahitan jelujur sepanjang tepi sayap, sedikit di dalam tepi."""
    P = outline(pts, 1, bites, n=16)
    # geser ke dalam: ke arah pusat massa poligon
    cx = sum(p.x for p in P) / len(P)
    cz = sum(p.y for p in P) / len(P)
    C = Vector((cx, cz))
    Q = [p + (C - p).normalized() * inset for p in P]
    # sampling sama jarak
    marks = []
    seglen = [(Q[(i + 1) % len(Q)] - Q[i]).length for i in range(len(Q))]
    L = sum(seglen)
    t = 0.0
    while t + dash < L - 0.005:
        marks.append((t, t + dash))
        t += step

    def at(d):
        for i, sl in enumerate(seglen):
            if d <= sl:
                return Q[i].lerp(Q[(i + 1) % len(Q)], d / sl if sl > 0 else 0)
            d -= sl
        return Q[0]

    parts = []
    for k, (a, b) in enumerate(marks):
        pa, pb = at(a), at(b)
        parts.append(tube("%s_st%d" % (tag, k), [(pa.x * s, y, pa.y), (pb.x * s, y, pb.y)], 0.0042, M_STITCH,
                          mseg=6))
    return parts


def wing(tag, s):
    parts = []
    bites = BITES if s < 0 else None
    # sayap depan menutupi sayap belakang dari arah kamera (y lebih kecil = lebih dekat kamera)
    parts.append(slab(tag + "_fore", outline(FORE, s), -0.009, 0.007, M_WING_F, bevel=0.0055))
    parts.append(slab(tag + "_hind", outline(HIND, s, bites), 0.004, 0.018, M_WING_H, bevel=0.0055))
    parts += stitches(tag + "_f", FORE, s, 0.03, -0.0105)
    parts += stitches(tag + "_h", HIND, s, 0.028, 0.0025, bites=bites)
    # dua urat jahitan dari pangkal
    for k, end in enumerate(((0.3, 0.17), (0.25, 0.04))):
        pts = [(0.03 * s, -0.0105, 0.03), (0.15 * s, -0.0105, (0.03 + end[1]) / 2 + 0.025),
               (end[0] * s, -0.0105, end[1])]
        parts.append(tube(tag + "_vein%d" % k, pts, 0.004, M_STITCH, mseg=6))
    # kancing kayu sebagai "mata" sayap, dijahit silang benang oranye
    bx, bz = 0.4 * s, 0.135
    parts.append(disk(tag + "_btn", 0.05, -0.022, -0.009, M_BUTTON, x=bx, z=bz, seg=36, bevel=0.004))
    parts.append(torus_y(tag + "_btnRim", (bx, -0.022, bz), 0.046, 0.007, M_RIM, seg=36, mseg=8))
    holes = [(bx + dx, bz + dz) for dx, dz in ((-0.014, 0.014), (0.014, 0.014), (0.014, -0.014), (-0.014, -0.014))]
    for i, (hx, hz) in enumerate(holes):
        parts.append(disk(tag + "_hole%d" % i, 0.0065, -0.0245, -0.0215, M_RIM, x=hx, z=hz, seg=12, bevel=0))
    for a, b in ((0, 2), (1, 3)):
        pa, pb = holes[a], holes[b]
        parts.append(tube(tag + "_x%d" % a, [(pa[0], -0.0255, pa[1]), (pb[0], -0.0275, pb[1])], 0.0048,
                          M_THREAD, mseg=6))
    ob = join(tag, parts)
    ob.location = (WING_ROOT_X * s, WING_ROOT_Y, WING_ROOT_Z)
    return ob


wingL = wing("WingL", -1)
wingR = wing("WingR", +1)

MODEL = [body, face, antennae, legs, wingL, wingR]
for o in MODEL:
    print("OBJ", o.name, "loc", tuple(round(v, 3) for v in o.location), "dims", tuple(round(v, 3) for v in o.dimensions),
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


light("Key", "AREA", 130, (-1.6, -2.2, 1.8), 1.5, (1.0, 0.95, 0.88))
light("Fill", "AREA", 45, (2.0, -1.8, 0.3), 2.0, (0.85, 0.9, 1.0))
light("Rim", "AREA", 110, (0.6, 2.2, 1.6), 1.0)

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
gmat = mat("Preview_Wall", "#8FA58A", 0.9)
ground = to_obj("Preview_Wall", ground_bm, gmat)
ground.location = (0, 0.6, 0)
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
scene.render.resolution_y = 700
scene.render.film_transparent = False
scene.render.image_settings.file_format = "PNG"


def flap(a):
    """Sudut kepak seperti MothBrain.Flap: Unity WingL Euler(0,0,a) = Blender rotasi Y -a."""
    wingL.rotation_euler = (0, math.radians(-a), 0)
    wingR.rotation_euler = (0, math.radians(a), 0)


def shoot(path, cam_loc, ortho=None, a=0.0):
    flap(a)
    cam.location = cam_loc
    target = Vector((0, 0, 0.03))
    cam.rotation_euler = (target - Vector(cam_loc)).to_track_quat("-Z", "Y").to_euler()
    if ortho:
        cam_d.type = "ORTHO"
        cam_d.ortho_scale = ortho
    else:
        cam_d.type = "PERSP"
        cam_d.lens = 60
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


tmp = os.path.join(PREV_DIR, "_tmp_ngengat")
os.makedirs(tmp, exist_ok=True)
shots = [
    (os.path.join(tmp, "a.png"), (0, -3.0, 0.03), 1.55, -30),   # sayap naik
    (os.path.join(tmp, "b.png"), (0, -3.0, 0.03), 1.55, 25),    # sayap turun
    (os.path.join(tmp, "c.png"), (1.7, -2.4, 1.0), None, -10),  # serong
]
for p, loc, o, a in shots:
    shoot(p, loc, o, a)
flap(0)

imgs = []
for p, *_ in shots:
    im = bpy.data.images.load(p)
    w, h = im.size
    imgs.append(np.array(im.pixels[:], dtype=np.float32).reshape(h, w, 4))
    bpy.data.images.remove(im)
comb = np.concatenate(imgs, axis=1)
H, W = comb.shape[:2]
out = bpy.data.images.new("ngengat_preview", W, H, alpha=True)
out.pixels = comb.ravel()
out.filepath_raw = os.path.join(PREV_DIR, "ngengat_preview.png")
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
bpy.context.view_layer.objects.active = body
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
          "dims", tuple(round(v, 3) for v in o.dimensions),
          "mats", [m.name for m in o.data.materials] if o.data else None)
for o in new:
    me = o.data
    bpy.data.objects.remove(o)
    if me and me.users == 0:
        bpy.data.meshes.remove(me)
bpy.data.scenes.remove(vs)
print("DONE")
