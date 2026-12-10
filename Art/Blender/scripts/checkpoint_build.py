"""Bangun model Checkpoint (konsep A: tiang gulungan) di Blender background, render preview, simpan .blend,
ekspor FBX.

Tiang kayu bubut di atas alas bundar, dengan gulungan benang besar tegak di pin kuningan (seperti pin gulungan
mesin jahit) di puncak dan pasak
kayu di ketinggian 1,0 yang menjorok ke kamera sebagai tempat simpul benang pemain (ThreadKnot di z -0,6 Unity).
Pivot di tanah (origin), pusat x/z sama dengan root Checkpoint.
- Base  : alas, tiang, pin gulungan, pasak tambat, ujung benang. Netral, diam.
- Reel  : dua piringan kayu bertakik, origin di pusat gulungan (z 1,6), sumbu putar tegak (Z Blender = Y Unity).
          Diputar CheckpointVisual saat aktif.
- Spool : lilitan benang (anak Reel), SATU material; renderer ini menjadi Checkpoint.spool
          (idle abu, hijau saat aktif).

Jalankan: blender --background --factory-startup --python checkpoint_build.py -- <root proyek>
"""
import os, sys, math
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import untai_common as U
from mathutils import Vector

P = U.begin("Checkpoint", "Level")

M_THREAD_IDLE = U.mat("Checkpoint_Spool", U.lin_rgb(0.55, 0.55, 0.6), 0.85)   # = Checkpoint.DefaultIdleColor
M_WOOD = U.mat("Checkpoint_Wood", "#B07A47", 0.55)
M_DARK = U.mat("Checkpoint_WoodDark", "#6B4226", 0.6)
M_BRASS = U.mat("Checkpoint_Brass", "#C9A04A", 0.3, 1.0)
M_ORANGE = U.mat("Checkpoint_Thread", "#E2711A", 0.8)
M_FELT = U.mat("Checkpoint_Felt", "#8FA58A", 0.95)

REEL_Z = 1.6          # pusat gulungan (sama dengan Spool primitif lama)
TETHER_Z = 1.0        # Checkpoint.tetherHeight
FLANGE_R = 0.34
CORE_HALF = 0.18      # setengah tinggi lilitan
FLANGE_T = 0.045
RS = 0.25            # jari-jari lilitan

# ---------------------------------------------------------------- Base: alas, tiang, pasak
base = []
# alas kayu bundar bertingkat dengan bantalan flanel hijau di atasnya
base.append(U.lathe("Base_foot", [
    (0.0, 0.0), (0.40, 0.0), (0.42, 0.02), (0.42, 0.06), (0.40, 0.08), (0.30, 0.09), (0.27, 0.12),
    (0.27, 0.15), (0.0, 0.15)], M_WOOD, seg=56, smooth_angle=50))
base.append(U.lathe("Base_felt", [(0.0, 0.088), (0.37, 0.088), (0.375, 0.1), (0.36, 0.108), (0.0, 0.108)],
                    M_FELT, seg=56, smooth_angle=60))
# jahitan jelujur di tepi flanel
n = 28
for k in range(0, n, 2):
    t0, t1 = math.tau * k / n, math.tau * (k + 1) / n
    pts = [(0.33 * math.cos(t), 0.33 * math.sin(t), 0.11) for t in (t0, (t0 + t1) / 2, t1)]
    base.append(U.tube("Base_st%d" % k, pts, 0.006, M_DARK, mseg=6, sub=4))
# tiang bubut (profil kayu dengan cincin)
base.append(U.lathe("Base_pole", [
    (0.0, 0.14), (0.09, 0.14), (0.1, 0.18), (0.075, 0.24), (0.06, 0.32), (0.055, 0.85), (0.075, 0.9),
    (0.075, 0.95), (0.055, 1.0), (0.05, 1.2), (0.065, 1.24), (0.065, 1.28), (0.05, 1.32), (0.045, 1.42),
    (0.0, 1.42)], M_WOOD, seg=36, smooth_angle=35))
# cincin kuningan dekorasi
for z in (0.925, 1.26):
    base.append(U.torus("Base_band%d" % int(z * 100), (0, 0, z), 0.077, 0.012, M_BRASS, axis="Z", seg=32, mseg=8))
# pin kuningan yang menembus gulungan (pin gulungan mesin jahit), dengan ring di bawah dan kepala bulat di atas
base.append(U.lathe("Base_pin", [(0.0, 1.40), (0.03, 1.40), (0.03, 1.90), (0.0, 1.90)], M_BRASS, seg=24,
                    smooth_angle=40))
base.append(U.ellipsoid("Base_pinTop", (0, 0, 1.915), (0.045, 0.045, 0.04), M_BRASS, seg=24, rings=12))
base.append(U.lathe("Base_washer", [(0.0, 1.405), (0.1, 1.405), (0.11, 1.415), (0.1, 1.425), (0.0, 1.425)],
                    M_BRASS, seg=36, smooth_angle=40))
# pasak tambat: menjorok ke kamera (-Y) di ketinggian 1,0, ujung membulat tempat simpul benang
peg = [(0, 0.0, TETHER_Z), (0, -0.25, TETHER_Z + 0.005), (0, -0.5, TETHER_Z + 0.03)]
base.append(U.tube("Base_peg", peg, 0.035, M_DARK, r_end=0.03, mseg=14))
base.append(U.ellipsoid("Base_pegKnob", (0, -0.52, TETHER_Z + 0.035), (0.05, 0.05, 0.05), M_DARK, seg=20, rings=12))
base.append(U.torus("Base_pegCollar", (0, -0.06, TETHER_Z), 0.05, 0.014, M_BRASS, axis="Y", seg=28, mseg=8))
# sejumput benang oranye yang terlilit di pangkal pasak: ujung benang pemain
coil = []
for k in range(25):
    a = k / 24 * math.tau * 3
    coil.append((0.05 * math.cos(a), -0.12 - 0.02 * k / 24 * 3, TETHER_Z + 0.05 * math.sin(a)))
base.append(U.tube("Base_coil", coil, 0.012, M_ORANGE, mseg=8, sub=2))
base = U.join("Base", base)


# ---------------------------------------------------------------- Reel: dua piringan kayu (berputar di sumbu tegak)
reel = []
for sz in (-1, 1):
    z_in = REEL_Z + sz * CORE_HALF
    z_out = REEL_Z + sz * (CORE_HALF + FLANGE_T)
    lo, hi = min(z_in, z_out), max(z_in, z_out)
    prof = [(0.032, lo), (FLANGE_R - 0.025, lo), (FLANGE_R, lo + 0.018), (FLANGE_R, hi - 0.018),
            (FLANGE_R - 0.025, hi), (0.032, hi)]
    fl = U.lathe("Reel_flange%d" % sz, prof, M_WOOD, seg=72, smooth_angle=40)
    reel.append(fl)
    # alur dekoratif di tepi piringan (cincin gelap tipis) + cincin kuningan di sisi luar
    reel.append(U.torus("Reel_groove%d" % sz, (0, 0, (lo + hi) / 2), FLANGE_R + 0.002, 0.007, M_DARK, axis="Z",
                        seg=64, mseg=8))
    reel.append(U.torus("Reel_ring%d" % sz, (0, 0, z_out + sz * 0.002), 0.2, 0.01, M_BRASS, axis="Z", seg=48,
                        mseg=8))
    # takik-takik di tepi piringan: kayu gelap, membuat putaran terbaca dari samping
    for k in range(8):
        a = math.tau * k / 8
        reel.append(U.ellipsoid("Reel_notch%d_%d" % (sz, k), (FLANGE_R * math.cos(a), FLANGE_R * math.sin(a),
                                (lo + hi) / 2), (0.022, 0.022, FLANGE_T * 0.42), M_DARK, seg=12, rings=8))
reel = U.join("Reel", reel)
U.set_origin(reel, (0, 0, REEL_Z))

# ---------------------------------------------------------------- Spool: lilitan benang (satu material)
# Lilitan dengan alur benang mendatar, ditambah beberapa helai miring (lilitan silang) agar putaran terlihat.
prof = []
rows = 36
for i in range(rows + 1):
    h = REEL_Z - CORE_HALF + 2 * CORE_HALF * i / rows
    r = RS + 0.006 * math.cos(i * math.pi)
    r -= 0.015 * (abs(h - REEL_Z) / CORE_HALF) ** 8
    prof.append((r, h))
prof = [(0.03, prof[0][1])] + prof + [(0.03, prof[-1][1])]
sp = [U.lathe("Spool", prof, M_THREAD_IDLE, seg=72, smooth_angle=89)]
for k in range(5):
    a0 = math.tau * k / 5
    pts = []
    for j in range(13):
        t = j / 12
        a = a0 + t * math.radians(110)
        z = REEL_Z - CORE_HALF * 0.86 + 2 * CORE_HALF * 0.86 * t
        pts.append(((RS + 0.004) * math.cos(a), (RS + 0.004) * math.sin(a), z))
    sp.append(U.tube("Spool_cross%d" % k, pts, 0.009, M_THREAD_IDLE, mseg=8, sub=2))
spool = U.join("Spool", sp)
U.set_origin(spool, (0, 0, REEL_Z))
spool.parent = reel
spool.location = (0, 0, 0)

# ujung benang dari lilitan turun ke pasak tambat (statis, oranye seperti benang pemain)
a = math.radians(-115)
tail_pts = [(RS * math.cos(a), RS * math.sin(a), REEL_Z - 0.05), (-0.17, -0.3, 1.36), (-0.1, -0.25, 1.15),
            (-0.03, -0.14, TETHER_Z + 0.06)]
tail = U.tube("Spool_tail", tail_pts, 0.012, M_ORANGE, mseg=8)
base = U.join("Base", [base, tail])

MODEL = [base, reel, spool]
for o in MODEL:
    U.triangulate_all(o)
U.report(MODEL)
U.world_bounds(MODEL)

# ---------------------------------------------------------------- preview
M_ACTIVE = U.mat("Checkpoint_Preview_Active", U.lin_rgb(0.3, 0.95, 0.45), 0.85)


def idle():
    spool.data.materials[0] = M_THREAD_IDLE
    reel.rotation_euler = (0, 0, 0)


def active():
    spool.data.materials[0] = M_ACTIVE
    reel.rotation_euler = (0, 0, math.radians(40))


pv = U.Preview(scale=1.4, wall_y=0.9, floor_z=0.0, target=(0, 0, 0.98))
pv.render(P["preview"], [
    ((0, -6.0, 0.98), 2.9, idle),
    ((0, -6.0, 0.98), 2.9, active),
    ((2.6, -3.6, 1.9), None, idle),
])
idle()
U.bpy.data.materials.remove(M_ACTIVE)

U.save_blend(P["blend"])
U.export_fbx(P["fbx"], MODEL, base)
U.verify_fbx(P["fbx"])
print("DONE")
