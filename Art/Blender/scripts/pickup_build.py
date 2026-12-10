"""Bangun model Pickup gulungan benang (konsep A: bola wol + jarum) di Blender background, render preview,
simpan .blend, ekspor FBX.

Bola wol merah muda (diameter sekitar 0,46) berlilit helai-helai benang dari berbagai arah, ditusuk jarum jahit
perak serong, dengan ekor benang yang menjuntai dan melingkar. Pivot di pusat bola (origin). Kode memutar pickup
di sumbu Y dunia dan membuatnya naik-turun, jadi bentuknya dibuat menarik dari semua sisi.
- Ball  : inti bola + lilitan + ekor benang merah muda (inti sedikit lebih gelap).
- Needle: jarum perak dengan lubang dan seutas benang oranye di lubangnya.

Jalankan: blender --background --factory-startup --python pickup_build.py -- <root proyek>
"""
import os, sys, math, random
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import untai_common as U
from mathutils import Vector, Matrix

P = U.begin("Pickup", "Thread")

M_CORE = U.mat("Pickup_Core", "#D9659F", 0.9)          # sela antar helai, sedikit lebih gelap
M_YARN = U.mat("Pickup_Yarn", "#F590C4", 0.85)          # merah muda wol (ThreadPickup.DefaultColor lebih pucat)
M_STEEL = U.mat("Pickup_Needle", "#D8DCE2", 0.18, 1.0)
M_ORANGE = U.mat("Pickup_Thread", "#E2711A", 0.8)

R = 0.205          # jari-jari inti
YR = 0.0135        # jari-jari helai

rng = random.Random(7)
parts = [U.ellipsoid("Ball_core", (0, 0, 0), (R, R, R), M_CORE, seg=40, rings=24)]


def great_circle(normal, radius, n=72, wobble=0.0, phase=0.0):
    nrm = Vector(normal).normalized()
    a = nrm.orthogonal().normalized()
    b = nrm.cross(a).normalized()
    pts = []
    for i in range(n):
        t = math.tau * i / n
        rr = radius + wobble * math.sin(3 * t + phase)
        pts.append((a * math.cos(t) + b * math.sin(t)) * rr)
    return pts


# lilitan: kelompok helai sejajar (seperti benang yang digulung bergantian arah)
bands = 13
for k in range(bands):
    # sebar sumbu kelompok di bola memakai spiral Fibonacci
    y = 1 - 2 * (k + 0.5) / bands
    rad = math.sqrt(1 - y * y)
    th = k * math.pi * (3 - math.sqrt(5))
    axis = Vector((rad * math.cos(th), y, rad * math.sin(th)))
    # tiap kelompok: 4 helai berdampingan, sedikit bergeser sepanjang sumbu
    a = axis.orthogonal().normalized()
    for j in range(5):
        tilt = (j - 2.0) * 0.068
        nrm = (axis + a * tilt).normalized()
        pts = great_circle(nrm, R + YR * 0.5 + 0.0025 * (k % 4), n=40, wobble=0.002, phase=k + j)
        parts.append(U.tube("Ball_w%d_%d" % (k, j), pts, YR, M_YARN, mseg=6, closed=True, smooth_curve=False))

# ekor benang: keluar dari bola di bawah-depan, menjuntai lalu melingkar keriting
start = Vector((0.06, -0.17, -0.11)).normalized() * (R + 0.01)
tail = [start, start + Vector((0.03, -0.05, -0.06)), Vector((0.12, -0.2, -0.24)), Vector((0.2, -0.16, -0.27)),
        Vector((0.22, -0.1, -0.22)), Vector((0.17, -0.1, -0.18)), Vector((0.15, -0.15, -0.23)),
        Vector((0.2, -0.2, -0.29)), Vector((0.27, -0.2, -0.3))]
parts.append(U.tube("Ball_tail", tail, YR * 1.05, M_YARN, r_end=YR * 0.9, mseg=10, sub=8))
parts.append(U.ellipsoid("Ball_tailEnd", tail[-1], (0.016, 0.016, 0.016), M_YARN, seg=12, rings=8))
ball = U.join("Ball", parts)

# ---------------------------------------------------------------- jarum serong menembus bola
needle = []
d = Vector((1.0, 0.25, 0.75)).normalized()        # arah jarum (ujung tajam)
L_TIP, L_EYE = 0.33, 0.31
tip = d * L_TIP
butt = -d * L_EYE
# batang: lathe di sepanjang Z lalu diputar ke arah d
prof = [(0.0, -L_EYE), (0.011, -L_EYE + 0.004), (0.013, -L_EYE + 0.02), (0.012, L_TIP - 0.09), (0.006, L_TIP - 0.03),
        (0.0, L_TIP)]
shaft = U.lathe("Needle_shaft", prof, M_STEEL, seg=20, smooth_angle=60)
# lubang jarum: cincin pipih di pangkal
eye = U.torus("Needle_eye", (0, 0, 0), 0.018, 0.0065, M_STEEL, axis="X", seg=24, mseg=8)
eye.scale = (1, 1, 1.7)
eye.location = (0, 0, -L_EYE + 0.035)
needle += [shaft, eye]
# benang oranye pendek yang melewati lubang jarum lalu menjuntai
loop = [(0.0, -0.03, -L_EYE + 0.06), (0.0, 0.0, -L_EYE + 0.035), (0.0, 0.03, -L_EYE + 0.02),
        (0.02, 0.06, -L_EYE - 0.03), (0.0, 0.05, -L_EYE - 0.08), (-0.03, 0.02, -L_EYE - 0.1)]
needle.append(U.tube("Needle_thread", loop, 0.0065, M_ORANGE, mseg=8))
needle = U.join("Needle", needle)
rot = Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4()
needle.data.transform(rot)
needle.data.update()

MODEL = [ball, needle]
for o in MODEL:
    U.triangulate_all(o)
U.report(MODEL)
U.world_bounds(MODEL)

# ---------------------------------------------------------------- preview (depan, samping kanan, serong atas)
def spin(deg):
    def f():
        for o in MODEL:
            o.rotation_euler = (0, 0, math.radians(deg))
    return f


pv = U.Preview(scale=0.45, wall_y=1.2)
pv.render(P["preview"], [
    ((0, -1.6, 0), 0.82, spin(0)),
    ((0, -1.6, 0), 0.82, spin(120)),
    ((0.9, -1.2, 0.8), None, spin(240)),
])
spin(0)()

U.save_blend(P["blend"])
U.export_fbx(P["fbx"], MODEL, ball)
U.verify_fbx(P["fbx"])
print("DONE")
