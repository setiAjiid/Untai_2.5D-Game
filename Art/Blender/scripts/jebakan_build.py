"""Bangun model Jebakan (konsep A: bantalan jarum tegak) di Blender background, render preview, simpan .blend,
ekspor FBX.

Bantalan flanel merah memanjang ke dalam layar (sumbu Y Blender = Z Unity) di atas papan kayu, ditancapi deretan
jarum jahit perak yang ujung tajamnya menghadap ke atas. Pivot di tanah (origin). Semua di dalam trigger
1,1 x 0,6 x 2 (x +-0,55, tinggi 0..0,6, kedalaman +-1,0).
- Base   : papan kayu, bantalan merah berjahit zig-zag, ujung benang. Netral.
- Needles: semua jarum (perak) dengan lubang di pangkal; sebagian berbenang oranye.

Jalankan: blender --background --factory-startup --python jebakan_build.py -- <root proyek>
"""
import os, sys, math, random
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import untai_common as U
import bmesh
from mathutils import Vector, Matrix

P = U.begin("Jebakan", "Level")

M_CUSHION = U.mat("Jebakan_Cushion", "#C8372D", 0.9)    # merah bahaya (Trap.DefaultColor 0.9, 0.2, 0.2)
M_WOOD = U.mat("Jebakan_Wood", "#6B4226", 0.6)
M_STITCH = U.mat("Jebakan_Stitch", "#F2E6CF", 0.8)
M_STEEL = U.mat("Jebakan_Needle", "#E4E8EE", 0.28, 0.55)   # setengah logam: tetap perak di lingkungan gelap
M_ORANGE = U.mat("Jebakan_Thread", "#E2711A", 0.8)

HX, HY = 0.5, 0.9          # setengah lebar (x) dan setengah kedalaman (y) papan
BOARD_T = 0.05
CUSH_H = 0.12              # tinggi bantalan di atas papan

rng = random.Random(11)

# ---------------------------------------------------------------- papan + bantalan
base = []
base.append(U.box("Base_board", (2 * HX, 2 * HY, BOARD_T), M_WOOD, center=(0, 0, BOARD_T / 2), bevel=0.012))

# bantalan: kotak membulat (superellipse di XY) yang menggembung di atas
bm = bmesh.new()
nu, nv = 48, 14
cx, cy = HX - 0.04, HY - 0.04
rows = []
for j in range(nv + 1):
    v = j / nv
    # profil: dari dasar papan naik membulat ke puncak
    zr = math.sin(v * math.pi / 2)
    rscale = math.cos(v * math.pi / 2) ** 0.35 if v < 1 else 0.0
    z = BOARD_T + CUSH_H * zr
    row = []
    for i in range(nu):
        t = math.tau * i / nu
        c, s = math.cos(t), math.sin(t)
        px = cx * math.copysign(abs(c) ** 0.25, c)
        py = cy * math.copysign(abs(s) ** 0.25, s)
        k = max(rscale, 0.0)
        # puncak tidak menyusut ke titik: rata dengan kubah kecil
        kk = 0.86 + 0.14 * k
        zz = z + (0.02 * (1 - (px / cx) ** 2) if j == nv else 0)
        row.append(bm.verts.new((px * kk, py * kk, zz)))
    rows.append(row)
for a, b in zip(rows, rows[1:]):
    for i in range(nu):
        bm.faces.new((a[i], a[(i + 1) % nu], b[(i + 1) % nu], b[i]))
top = bm.faces.new(rows[-1])
bot = bm.faces.new(list(reversed(rows[0])))
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
bmesh.ops.triangulate(bm, faces=[top, bot], quad_method="BEAUTY", ngon_method="BEAUTY")
U.finish(bm, 70)
base.append(U.to_obj("Base_cushion", bm, M_CUSHION))
TOP_Z = BOARD_T + CUSH_H
# jarak permukaan samping bantalan di tengah tinggi (kk pada v = 0,5)
SIDE_K = 0.86 + 0.14 * math.cos(math.pi / 4) ** 0.35

# jahitan zig-zag krem di sepanjang sisi bantalan (dua sisi panjang yang terlihat kamera + dua ujung)
for sx in (-1, 1):
    pts = []
    n = 26
    for k in range(n + 1):
        y = -HY * 0.86 + 2 * HY * 0.86 * k / n
        z = BOARD_T + CUSH_H * (0.5 + 0.18 * (1 if k % 2 else -1))
        pts.append((sx * (cx * SIDE_K + 0.004), y, z))
    base.append(U.tube("Base_zig%d" % sx, pts, 0.0055, M_STITCH, mseg=6, smooth_curve=False))
for sy in (-1, 1):
    pts = []
    n = 14
    for k in range(n + 1):
        x = -HX * 0.82 + 2 * HX * 0.82 * k / n
        z = BOARD_T + CUSH_H * (0.5 + 0.18 * (1 if k % 2 else -1))
        pts.append((x, sy * (cy * SIDE_K + 0.004), z))
    base.append(U.tube("Base_zigE%d" % sy, pts, 0.0055, M_STITCH, mseg=6, smooth_curve=False))
# tanda peringatan: dua jahitan silang krem besar di ujung depan (ke kamera)
for i, x in enumerate((-0.22, 0.22)):
    y = -(cy * SIDE_K + 0.008)
    s = 0.035
    zc = BOARD_T + CUSH_H * 0.52
    base.append(U.tube("Base_warnA%d" % i, [(x - s, y, zc - s), (x + s, y, zc + s)], 0.009, M_STITCH, mseg=6))
    base.append(U.tube("Base_warnB%d" % i, [(x - s, y, zc + s), (x + s, y, zc - s)], 0.009, M_STITCH, mseg=6))
base = U.join("Base", base)

# ---------------------------------------------------------------- jarum
needles = []
L_MIN, L_MAX = 0.36, 0.44       # panjang di atas bantalan; ujung tertinggi < 0.6
cols = (-0.3, -0.1, 0.1, 0.3)
rows_y = [-0.68 + 1.36 * k / 4 for k in range(5)]
idx = 0
for ri, y in enumerate(rows_y):
    for ci, x in enumerate(cols):
        # baris berselang-seling supaya dari depan jarum tidak saling menutup
        xo = x + (0.055 if ri % 2 else -0.055) * 0.5
        xo += rng.uniform(-0.02, 0.02)
        yo = y + rng.uniform(-0.04, 0.04)
        L = rng.uniform(L_MIN, L_MAX)
        lean = Vector((rng.uniform(-0.12, 0.12), rng.uniform(-0.1, 0.1), 1.0)).normalized()
        base_pt = Vector((xo, yo, TOP_Z - 0.03))
        # lathe jarum di sumbu Z: pangkal di 0, ujung di L
        prof = [(0.0, -0.04), (0.018, -0.038), (0.022, 0.0), (0.02, L * 0.6), (0.011, L * 0.86), (0.0, L)]
        nd = U.lathe("Needle%d" % idx, prof, M_STEEL, seg=14, smooth_angle=60)
        rot = Vector((0, 0, 1)).rotation_difference(lean).to_matrix().to_4x4()
        nd.data.transform(Matrix.Translation(base_pt) @ rot)
        needles.append(nd)
        # beberapa jarum berbenang oranye pendek yang terkulai dari pangkal
        if (ri + ci) % 5 == 0:
            p0 = base_pt + lean * 0.06
            side = Vector((1, 0, 0)) if ci < 2 else Vector((-1, 0, 0))
            thr = [p0, p0 + side * 0.04 + Vector((0, -0.02, -0.01)), p0 + side * 0.07 + Vector((0, -0.03, -0.05)),
                   Vector((p0.x + side.x * 0.08, p0.y - 0.04, TOP_Z - 0.01))]
            needles.append(U.tube("Thread%d" % idx, thr, 0.0055, M_ORANGE, mseg=6))
        idx += 1
needles = U.join("Needles", needles)

MODEL = [base, needles]
for o in MODEL:
    U.triangulate_all(o)
U.report(MODEL)
lo, hi = U.world_bounds(MODEL)
assert hi.z < 0.6 and lo.z >= -1e-4 and abs(lo.x) <= 0.55 and hi.x <= 0.55 and abs(lo.y) <= 1.0 and hi.y <= 1.0, \
    "model harus muat di trigger 1,1 x 0,6 x 2"

# ---------------------------------------------------------------- preview
pv = U.Preview(scale=1.0, wall_y=1.3, floor_z=0.0, target=(0, 0, 0.25))
def turn(deg):
    def f():
        for o in MODEL:
            o.rotation_euler = (0, 0, math.radians(deg))
    return f


# depan (kamera game), samping (diputar 90 derajat, memperlihatkan kedalaman 2), serong atas
pv.render(P["preview"], [
    ((0, -5.0, 1.4), 1.5, turn(0)),
    ((0, -5.0, 1.4), 2.4, turn(90)),
    ((2.0, -2.8, 1.8), None, turn(0)),
])
turn(0)()

U.save_blend(P["blend"])
U.export_fbx(P["fbx"], MODEL, base)
U.verify_fbx(P["fbx"])
print("DONE")
