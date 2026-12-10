"""Kit dekorasi lapisan DEPAN (Z -6..-10 di Unity, antara kamera dan level).

Keduanya menggantung dari atas layar dan hanya lewat sesaat saat kamera bergerak. Di Unity keduanya dirender sebagai
siluet gelap unlit yang sedikit transparan (material M_Backdrop_NearSilhouette), jadi bentuk lebih penting daripada
warna. Origin di titik TERENDAH (ujung jarum / ujung pita) supaya BackdropBuilder mudah membatasi seberapa jauh
objek turun ke layar.
- NearNeedle : jarum jahit 6 m menggantung miring dengan benang terjuntai dari lubangnya.
- NearRibbon : ujung pita lebar 0,8 m yang berpilin pelan dengan potongan V di ujung bawah.

Jalankan:
    blender --background --factory-startup --python backdrop_near_build.py -- <root proyek>
"""
import os, sys, math
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import untai_common as U
import backdrop_common as B
from mathutils import Vector, Matrix

P = B.begin("Backdrop_Near")

M_STEEL = U.mat("Near_Steel", "#2E3138", 0.5, 0.6)
M_THREAD = U.mat("Near_Thread", "#3A3440", 0.9)
M_RIBBON = U.mat("Near_Ribbon", "#3B3542", 0.7)

# ---------------------------------------------------------------- jarum (ujung di bawah)
L = 6.0
nd = [U.lathe("Needle_shaft", [(0.0, 0.0), (0.03, 0.25), (0.075, 0.9), (0.08, L - 0.5), (0.07, L - 0.05), (0.0, L)],
              M_STEEL, seg=14, smooth_angle=60)]
eye = U.torus("Needle_eye", (0, 0, 0), 0.07, 0.035, M_STEEL, axis="Y", seg=20, mseg=8)
eye.data.transform(Matrix.Translation((0, 0, L - 0.35)) @ Matrix.Diagonal((1, 1, 3.0, 1)))
nd.append(eye)
# benang dari lubang jarum yang menjuntai ke samping lalu ke bawah
nd.append(U.tube("Needle_thread", [(0, 0, L - 0.3), (0.25, -0.05, L - 0.1), (0.7, -0.1, L - 0.6), (0.9, -0.05, L - 2.0),
                                   (0.75, 0.0, L - 3.2), (0.95, 0.05, L - 3.9)], 0.035, M_THREAD, mseg=8))
needle = U.join("NearNeedle_tmp", nd)
needle.data.transform(Matrix.Rotation(math.radians(-18), 4, "Y"))
needle = B.piece("NearNeedle", [needle])

# ---------------------------------------------------------------- ujung pita berpilin
pts = [(0.0, 0, 0.0), (0.3, 0, 1.2), (-0.2, 0, 2.6), (0.25, 0, 4.0), (0.0, 0, 5.5), (0.1, 0, 7.0)]
ribbon = B.ribbon("Ribbon_strip", pts, 0.8, 0.04, M_RIBBON, face=(0, -1, 0),
                  twist=lambda t: math.sin(t * math.pi * 1.5) * 0.7, notch=0.35, sub=8)
ribbon = B.piece("NearRibbon", [ribbon])

MODEL = [needle, ribbon]
B.finish(P, MODEL, [
    ((0, -16, 3.5), None, None, (0, 0, 3.2)),
    ((6, -10, 1.0), None, None, (0, 0, 3.0)),
], scale=3.0, target=(0, 0, 3.0), spacing=[3.0, 3.0], floor_z=-0.5)
