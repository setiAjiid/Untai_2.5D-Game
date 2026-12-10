"""Kit dekorasi lapisan JAUH (Z +25..+40 di Unity): dinding ruang jahit saat senja.

Objek ini tertutup fog dan blur DoF di game, jadi yang penting siluet besar dan warnanya, bukan detail kecil.
- FarWall   : ubin dinding 12 x 40 m. Wallpaper bergaris tegak (periode 4 m, jadi sambungan ubin tak terlihat) dengan
              motif belah ketupat, panel lambri di bawah, dan lis kayu. Disusun berulang di X oleh BackdropBuilder.
- FarWindow : jendela 6 x 8 m berkaca hangat (material Far_Glow diberi emisi HDR di Unity supaya tertangkap Bloom)
              dengan tirai kain di kedua sisi.
- FarShelf  : rak dua tingkat 11 m berisi deretan gulungan benang kecil berwarna redup.

Origin di dasar (titik terendah). Jalankan:
    blender --background --factory-startup --python backdrop_far_build.py -- <root proyek>
"""
import os, sys, math
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import untai_common as U
import backdrop_common as B
from mathutils import Vector, Matrix

P = B.begin("Backdrop_Far")

M_PAPER = U.mat("Far_Paper", "#4F5A6B", 0.95)
M_STRIPE = U.mat("Far_Stripe", "#5D6778", 0.95)
M_MOTIF = U.mat("Far_Motif", "#6E6A78", 0.9)
M_PANEL = U.mat("Far_Panel", "#4A433F", 0.85)
M_TRIM = U.mat("Far_Trim", "#5E534B", 0.8)
M_GLOW = B.emissive("Far_Glow", "#F2C98A", 3.0)
M_CURTAIN = U.mat("Far_Curtain", "#6A5A66", 0.95)
SPOOL_HEX = ("#6B7D8A", "#7D6E84", "#82786A", "#5F7A72")
M_SPOOLS = [U.mat("Far_Spool%d" % i, h, 0.9) for i, h in enumerate(SPOOL_HEX)]

# ---------------------------------------------------------------- ubin dinding
W, H = 12.0, 40.0
wall = [U.box("Wall_base", (W, 0.3, H), M_PAPER, center=(0, 0.15, H / 2), bevel=0.0)]
for k in range(3):
    x = -W / 2 + 2.0 + 4.0 * k
    wall.append(U.box("Wall_stripe%d" % k, (1.1, 0.06, H - 6.4), M_STRIPE, center=(x, -0.03, 6.4 + (H - 6.4) / 2), bevel=0.0))
# motif belah ketupat di antara garis, berselang-seling tiap baris
for row in range(11):
    z = 8.5 + row * 3.0
    for k in range(3):
        x = -W / 2 + (0.0 if row % 2 else 4.0) + 4.0 * k
        if abs(x) > W / 2 - 0.4:
            continue
        d = [Vector(v) for v in ((x, z - 0.55), (x + 0.42, z), (x, z + 0.55), (x - 0.42, z))]
        wall.append(U.slab("Wall_motif%d_%d" % (row, k), d, -0.05, 0.0, M_MOTIF, bevel=0.0))
# lambri bawah dan lis
wall.append(U.box("Wall_panel", (W, 0.35, 6.0), M_PANEL, center=(0, -0.17, 3.0), bevel=0.0))
for k in range(3):
    wall.append(U.box("Wall_inset%d" % k, (3.2, 0.06, 4.0), M_TRIM, center=(-4.0 + 4.0 * k, -0.37, 3.0), bevel=0.05))
wall.append(U.box("Wall_rail", (W, 0.5, 0.4), M_TRIM, center=(0, -0.25, 6.2), bevel=0.05))
wall = B.piece("FarWall", wall)

# ---------------------------------------------------------------- jendela bercahaya
WW, WH = 6.0, 8.0
win = [U.box("Win_glass", (WW - 0.4, 0.1, WH - 0.4), M_GLOW, center=(0, 0.1, WH / 2), bevel=0.0)]
for x in (-WW / 2, WW / 2):
    win.append(U.box("Win_side", (0.4, 0.5, WH), M_TRIM, center=(x, 0, WH / 2), bevel=0.04))
for z in (0.0, WH):
    win.append(U.box("Win_head", (WW + 0.4, 0.5, 0.4), M_TRIM, center=(0, 0, z), bevel=0.04))
win.append(U.box("Win_mullion", (0.22, 0.3, WH), M_TRIM, center=(0, -0.05, WH / 2), bevel=0.0))
win.append(U.box("Win_transom", (WW, 0.3, 0.22), M_TRIM, center=(0, -0.05, WH * 0.62), bevel=0.0))
win.append(U.box("Win_sill", (WW + 1.2, 0.9, 0.3), M_TRIM, center=(0, -0.35, -0.1), bevel=0.05))
# tirai: kain bergelombang yang menggantung di kedua sisi, diikat di tengah
for s in (-1, 1):
    pts = []
    for i in range(9):
        z = WH + 0.6 - i * (WH + 0.4) / 8
        pinch = 0.5 if 3 <= i <= 4 else 1.0
        pts.append(Vector((s * (WW / 2 + 0.2 - 0.9 * pinch + 0.9), -0.45, z)))
    for f in range(3):
        off = Vector((s * (-0.45 * f), -0.1 * (f % 2), 0))
        win.append(B.ribbon("Win_curtain%d_%d" % (s, f), [p + off for p in pts], 0.55, 0.12, M_CURTAIN, face=(0, -1, 0)))
win.append(U.box("Win_rod", (WW + 3.0, 0.2, 0.2), M_TRIM, center=(0, -0.5, WH + 0.7), bevel=0.0))
window = B.piece("FarWindow", win)

# ---------------------------------------------------------------- rak berisi gulungan benang
SW = 11.0
shelf = []
for z in (2.0, 4.6):
    shelf.append(U.box("Shelf_plank", (SW, 1.3, 0.25), M_TRIM, center=(0, -0.4, z), bevel=0.04))
    for x in (-SW / 2 + 0.8, SW / 2 - 0.8):
        shelf.append(U.slab("Shelf_bracket", [Vector((x - 0.08, z - 0.12)), Vector((x + 0.08, z - 0.12)),
                                              Vector((x + 0.08, z - 1.1)), Vector((x - 0.08, z - 0.12 - 0.05))],
                            -0.9, 0.2, M_TRIM, bevel=0.0))
rng_cols = [0, 2, 1, 3, 0, 1, 2, 3, 1, 0, 2]
for row, (z, n, hgt) in enumerate(((2.125, 10, 1.15), (4.725, 8, 1.4))):
    step = (SW - 1.4) / n
    for i in range(n):
        x = -SW / 2 + 0.7 + step * (i + 0.5)
        r = 0.36 if row == 0 else 0.42
        m = M_SPOOLS[rng_cols[(i + row * 3) % len(rng_cols)]]
        shelf.append(U.lathe("Shelf_spool%d_%d" % (row, i), [(0.0, 0.0), (r + 0.1, 0.0), (r + 0.1, 0.1), (r, 0.12),
                                                            (r, hgt - 0.12), (r + 0.1, hgt - 0.1), (r + 0.1, hgt),
                                                            (0.0, hgt)], m, seg=16, center=(x, -0.4, z), smooth_angle=50))
shelf = B.piece("FarShelf", shelf)

MODEL = [wall, window, shelf]
B.finish(P, MODEL, [
    ((0, -70, 14), None, None, (0, 0, 10)),
    ((0, -30, 5), None, None, (6, 0, 3.5)),
], scale=10.0, target=(0, 0, 10), spacing=[13.0, 8.0, 12.0], floor_z=-0.2)
