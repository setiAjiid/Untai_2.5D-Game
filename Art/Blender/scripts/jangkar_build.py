"""Bangun model Jangkar (konsep A: kancing kait) di Blender background, render preview, simpan .blend, ekspor FBX.

Kancing kayu besar berlubang empat yang menghadap kamera. Benang pemain dikait tepat di pusat kancing
(pivot = origin = pusat transform Anchor). Diameter 0,70, tebal 0,15.
- Face : muka kancing (cekungan tengah + permukaan), SATU material; renderer ini menjadi
         Anchor.targetRenderer (idle biru muda, kuning saat terjangkau).
- Rim  : bibir kancing kayu walnut, lubang, jahitan silang benang oranye, dan peniti kuningan kecil di
         belakang sebagai "paku" yang menancapkan kancing ke dinding. Netral, tidak berganti warna.

Jalankan: blender --background --factory-startup --python jangkar_build.py -- <root proyek>
"""
import os, sys, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import untai_common as U
from mathutils import Vector

P = U.begin("Jangkar", "Thread")

# Warna Face di preview = Anchor.DefaultIdleColor (0.55, 0.75, 1) agar terlihat seperti di game.
M_FACE = U.mat("Jangkar_Face", U.lin_rgb(0.55, 0.75, 1.0), 0.55)
M_WOOD = U.mat("Jangkar_Rim", "#7A4E2D", 0.55)
M_HOLE = U.mat("Jangkar_Hole", "#3A2416", 0.7)
M_THREAD = U.mat("Jangkar_Thread", "#E2711A", 0.8)
M_BRASS = U.mat("Jangkar_Brass", "#C9A04A", 0.3, 1.0)

R_OUT = 0.35          # jari-jari kancing
T = 0.15              # tebal total (y -0.075 .. +0.075)
HOLE_D = 0.075        # jarak lubang dari pusat (diagonal per sumbu)
HOLE_R = 0.032

# ---------------------------------------------------------------- muka kancing (targetRenderer)
# Profil lathe di sumbu Y (h positif = ke arah kamera). Mangkuk cekung di dalam bibir.
face = U.lathe("Face", [
    (0.0, 0.020), (0.08, 0.022), (0.17, 0.030), (0.235, 0.046), (0.262, 0.056),
    (0.268, 0.040), (0.268, -0.050), (0.0, -0.050)], M_FACE, seg=64, axis="Y", smooth_angle=50)

# ---------------------------------------------------------------- bibir kayu
rim = [U.lathe("Rim_ring", [
    (0.262, -0.070), (0.31, -0.075), (0.338, -0.068), (0.350, -0.045), (0.352, 0.0), (0.348, 0.042),
    (0.334, 0.066), (0.31, 0.076), (0.285, 0.074), (0.264, 0.062), (0.258, 0.04), (0.258, -0.07)],
    M_WOOD, seg=64, axis="Y", smooth_angle=55)]

# empat lubang: silinder gelap tipis yang sedikit menonjol dari permukaan muka
holes = [(sx * HOLE_D, sz * HOLE_D) for sx, sz in ((-1, 1), (1, 1), (1, -1), (-1, -1))]
for i, (hx, hz) in enumerate(holes):
    # tepi lubang yang tergulung (torus kecil) + dasar gelap
    ry = -(0.024 + 0.004)
    rim.append(U.torus("Rim_holeLip%d" % i, (hx, ry, hz), HOLE_R, 0.008, M_WOOD, axis="Y", seg=24, mseg=8))
    rim.append(U.lathe("Rim_hole%d" % i, [(0.0, 0.0), (HOLE_R, 0.0), (HOLE_R, 0.03), (0.0, 0.03)], M_HOLE,
                       seg=20, axis="Y", center=(hx, 0.0, hz), smooth_angle=30))

# jahitan silang benang oranye (dua lilitan menyilang di depan pusat = tempat benang pemain dikait)
for a, b in ((0, 2), (1, 3)):
    pa, pb = Vector((holes[a][0], 0, holes[a][1])), Vector((holes[b][0], 0, holes[b][1]))
    mid = (pa + pb) / 2
    pts = [(pa.x, -0.026, pa.z), (pa.x * 0.6, -0.042, pa.z * 0.6), (mid.x, -0.05 - 0.006 * a, mid.z),
           (pb.x * 0.6, -0.042, pb.z * 0.6), (pb.x, -0.026, pb.z)]
    rim.append(U.tube("Rim_x%d" % a, pts, 0.013, M_THREAD, mseg=10))
    # ujung benang masuk ke lubang
    for h in (pa, pb):
        rim.append(U.ellipsoid("Rim_knot%d_%d" % (a, int(h.x * 100)), (h.x, -0.024, h.z), (0.017, 0.01, 0.017),
                               M_THREAD, seg=12, rings=8))

# jahitan kecil di bibir (jelujur) supaya terasa "kain-kancing"
n = 24
for k in range(n):
    if k % 2:
        continue
    t0, t1 = math.tau * k / n + 0.05, math.tau * (k + 1) / n - 0.05
    rr = 0.305
    pts = [(rr * math.cos(t), -0.078, rr * math.sin(t)) for t in (t0, (t0 + t1) / 2, t1)]
    rim.append(U.tube("Rim_st%d" % k, pts, 0.0055, M_HOLE, mseg=6, sub=4))

# cincin kuningan kecil di tepi atas: "mata" kait yang menegaskan kancing ini bisa dikaitkan
rim.append(U.torus("Rim_eye", (0.0, 0.0, R_OUT + 0.035), 0.04, 0.011, M_BRASS, axis="X", seg=28, mseg=10))
rim.append(U.lathe("Rim_eyeBase", [(0.0, 0.0), (0.03, 0.0), (0.028, 0.03), (0.0, 0.034)], M_BRASS, seg=24,
                   axis="Z", center=(0, 0, R_OUT - 0.012), smooth_angle=40))
rim = U.join("Rim", rim)

MODEL = [face, rim]
for o in MODEL:
    U.triangulate_all(o)
U.report(MODEL)
U.world_bounds(MODEL)

# ---------------------------------------------------------------- preview
pv = U.Preview(scale=0.6, wall_y=0.5, target=(0, 0, 0.04))


def hi():
    face.data.materials[0] = M_HI


def idle():
    face.data.materials[0] = M_FACE


M_HI = U.mat("Jangkar_Preview_Highlight", U.lin_rgb(1.0, 1.0, 0.3), 0.55)
pv.render(P["preview"], [
    ((0, -2.0, 0.04), 1.05, idle),
    ((0, -2.0, 0.04), 1.05, hi),
    ((1.2, -1.5, 0.7), None, idle),
])
idle()
bpy = U.bpy
bpy.data.materials.remove(M_HI)

U.save_blend(P["blend"])
U.export_fbx(P["fbx"], MODEL, face)
U.verify_fbx(P["fbx"])
print("DONE")
