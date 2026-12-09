"""Bangun model Goal (konsep A: gerbang gulungan) di Blender background, render preview, simpan .blend, ekspor FBX.

Gerbang akhir level: dua tiang dari tumpukan gulungan benang warna-warni (oranye, hijau sage, krem) di atas alas
kayu, palang kayu dengan untaian bendera flanel segitiga, dan medali kancing emas besar di puncak. Pivot di tanah
(origin) di tengah gerbang. Lebar total sekitar 2,0, tinggi sekitar 3,3; celah antar tiang 1,4 dan palang mulai
di y 2,55, jadi pemain setinggi 2 lewat dengan leluasa. Label "GOAL" (TextMesh di prefab) tetap di y 3,8.
- Gate  : tiang, gulungan, palang, bendera, untaian benang. Statis.
- Medal : kancing emas berbingkai dengan jahitan silang dan bintang, origin di pusat medali (z 2,95).
          Diputar pelan dan dinaikturunkan oleh GoalVisual.

Jalankan: blender --background --factory-startup --python goal_build.py -- <root proyek>
"""
import os, sys, math
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import untai_common as U
from mathutils import Vector, Matrix

P = U.begin("Goal", "Level")

M_WOOD = U.mat("Goal_Wood", "#B07A47", 0.55)
M_DARK = U.mat("Goal_WoodDark", "#6B4226", 0.6)
M_GOLD = U.mat("Goal_Gold", "#E8B341", 0.28, 1.0)
M_GOLD_D = U.mat("Goal_GoldDeep", "#B9822A", 0.35, 1.0)
M_ORANGE = U.mat("Goal_ThreadOrange", "#E2711A", 0.85)
M_SAGE = U.mat("Goal_ThreadSage", "#8FA58A", 0.85)
M_CREAM = U.mat("Goal_ThreadCream", "#EFE3C8", 0.85)
M_FELT_R = U.mat("Goal_FeltCoral", "#D85A30", 0.95)
M_FELT_Y = U.mat("Goal_FeltYellow", "#F2C14E", 0.95)
M_FELT_T = U.mat("Goal_FeltTeal", "#3E8E7E", 0.95)
M_STRING = U.mat("Goal_String", "#F7EEDC", 0.8)

POST_X = 0.8          # pusat tiang (sama dengan PostL/PostR primitif)
BEAM_Z = 2.62         # pusat palang
MEDAL_Z = 2.98

gate = []


def spool(name, z0, height, mat_thread, r_core=0.13, r_flange=0.17, x=0.0):
    """Gulungan benang tegak: dua piringan kayu + lilitan berwarna dengan alur halus."""
    parts = []
    ft = 0.035
    for zz in (z0, z0 + height - ft):
        parts.append(U.lathe(name + "_fl%d" % int(zz * 100), [
            (0.0, zz), (r_flange - 0.012, zz), (r_flange, zz + 0.012), (r_flange, zz + ft - 0.012),
            (r_flange - 0.012, zz + ft), (0.0, zz + ft)], M_WOOD, seg=40, center=(x, 0, 0), smooth_angle=40))
    prof = []
    n = max(8, int((height - 2 * ft) / 0.016))
    for i in range(n + 1):
        h = z0 + ft + (height - 2 * ft) * i / n
        prof.append((r_core + 0.004 * math.cos(i * math.pi), h))
    prof = [(0.0, prof[0][1])] + prof + [(0.0, prof[-1][1])]
    parts.append(U.lathe(name + "_thr", prof, mat_thread, seg=40, center=(x, 0, 0), smooth_angle=89))
    return parts


# ---------------------------------------------------------------- tiang: alas + tumpukan gulungan
for sx in (-1, 1):
    x = sx * POST_X
    gate.append(U.lathe("Post_base%d" % sx, [(0.0, 0.0), (0.24, 0.0), (0.25, 0.015), (0.25, 0.06), (0.22, 0.08),
                                             (0.18, 0.09), (0.18, 0.12), (0.0, 0.12)], M_DARK, seg=40,
                        center=(x, 0, 0), smooth_angle=50))
    z = 0.12
    stack = ((0.62, M_CREAM), (0.62, M_SAGE), (0.62, M_ORANGE), (0.5, M_CREAM))
    for k, (h, m) in enumerate(stack):
        r_core = 0.14 - 0.008 * k
        gate += spool("Post%d_sp%d" % (sx, k), z, h, m, r_core=r_core, r_flange=r_core + 0.045, x=x)
        z += h
    # kepala tiang: kancing kayu kecil (menahan palang)
    gate.append(U.lathe("Post_cap%d" % sx, [(0.0, z), (0.16, z), (0.17, z + 0.02), (0.15, z + 0.05), (0.0, z + 0.055)],
                        M_DARK, seg=40, center=(x, 0, 0), smooth_angle=40))
    # jarum perak kecil menancap di gulungan oranye (detail jahit)
TOP_POST = z + 0.055

# ---------------------------------------------------------------- palang kayu + untaian bendera
beam_len = 2 * POST_X + 0.4
gate.append(U.box("Beam", (beam_len, 0.16, 0.14), M_DARK, center=(0, 0, BEAM_Z), bevel=0.03, segments=3))
# ujung palang membulat
for sx in (-1, 1):
    gate.append(U.ellipsoid("Beam_end%d" % sx, (sx * beam_len / 2, 0, BEAM_Z), (0.05, 0.09, 0.08), M_DARK,
                            seg=20, rings=10))
# benang oranye melilit palang (spiral)
pts = []
turns = 9
for i in range(turns * 16 + 1):
    t = i / (turns * 16)
    a = t * turns * math.tau
    x = -beam_len / 2 + 0.12 + (beam_len - 0.24) * t
    pts.append((x, 0.095 * math.cos(a), BEAM_Z + 0.085 * math.sin(a)))
gate.append(U.tube("Beam_wrap", pts, 0.012, M_ORANGE, mseg=8, sub=2))

# untaian bendera di bawah palang (melengkung), menghadap kamera
FELTS = (M_FELT_R, M_FELT_Y, M_FELT_T)
n_flags = 7
sag = 0.16
x0, x1 = -POST_X + 0.18, POST_X - 0.18
yb = -0.11
string_pts = []
for i in range(21):
    t = i / 20
    x = x0 + (x1 - x0) * t
    string_pts.append((x, yb, BEAM_Z - 0.08 - sag * 4 * t * (1 - t)))
gate.append(U.tube("Bunting_string", string_pts, 0.008, M_STRING, mseg=6))
for i in range(n_flags):
    t = (i + 0.5) / n_flags
    x = x0 + (x1 - x0) * t
    ztop = BEAM_Z - 0.08 - sag * 4 * t * (1 - t)
    w, h = 0.1, 0.2
    out = [Vector((x - w, ztop)), Vector((x + w, ztop)), Vector((x, ztop - h))]
    flag = U.slab("Bunting_flag%d" % i, out, yb - 0.008, yb + 0.008, FELTS[i % 3], bevel=0.004)
    # sedikit miring bergantian supaya hidup
    ang = math.radians(6 if i % 2 else -6)
    flag.data.transform(Matrix.Translation((x, 0, ztop)) @ Matrix.Rotation(ang, 4, "Y") @
                        Matrix.Translation((-x, 0, -ztop)))
    gate.append(flag)
    # jahitan kecil di tengah bendera
    gate.append(U.tube("Bunting_st%d" % i, [(x - 0.03, yb - 0.012, ztop - 0.06), (x + 0.03, yb - 0.012, ztop - 0.06)],
                       0.005, M_STRING, mseg=6))

# dudukan medali: dua tali benang dari palang ke medali + pita kecil
for sx in (-1, 1):
    gate.append(U.tube("Medal_cord%d" % sx, [(sx * 0.2, 0.0, BEAM_Z + 0.07), (sx * 0.12, 0.0, BEAM_Z + 0.16),
                                             (sx * 0.05, 0.0, MEDAL_Z - 0.17)], 0.011, M_ORANGE, mseg=8))
gate = U.join("Gate", gate)

# ---------------------------------------------------------------- medali kancing emas (berputar)
medal = []
R = 0.24
medal.append(U.lathe("Medal_body", [(0.0, -0.035), (R - 0.03, -0.04), (R, -0.025), (R + 0.005, 0.0), (R, 0.025),
                                     (R - 0.03, 0.04), (0.06, 0.03), (0.0, 0.034)], M_GOLD, seg=64, axis="Y",
                     center=(0, 0, MEDAL_Z), smooth_angle=50))
for sgn in (-1, 1):
    medal.append(U.torus("Medal_rim%d" % sgn, (0, sgn * 0.038, MEDAL_Z), R - 0.035, 0.012, M_GOLD_D, axis="Y",
                         seg=56, mseg=8))
    # empat lubang kancing + jahitan silang oranye di kedua sisi (medali berputar, jadi dua sisi berhias)
    yy = sgn * 0.033
    holes = [(dx, MEDAL_Z + dz) for dx, dz in ((-0.05, 0.05), (0.05, 0.05), (0.05, -0.05), (-0.05, -0.05))]
    for i, (hx, hz) in enumerate(holes):
        medal.append(U.torus("Medal_hole%d_%d" % (sgn, i), (hx, yy, hz), 0.022, 0.007, M_GOLD_D, axis="Y", seg=20,
                             mseg=6))
    for a, b in ((0, 2), (1, 3)):
        pa, pb = holes[a], holes[b]
        medal.append(U.tube("Medal_x%d_%d" % (sgn, a), [(pa[0], yy * 1.25, pa[1]), (0, yy * 1.6, MEDAL_Z),
                                                         (pb[0], yy * 1.25, pb[1])], 0.012, M_ORANGE, mseg=8))
# lingkaran bintang kecil di sekeliling (titik-titik emas tua)
for k in range(12):
    a = math.tau * k / 12
    for sgn in (-1, 1):
        medal.append(U.ellipsoid("Medal_dot%d_%d" % (k, sgn), (0.16 * math.cos(a), sgn * 0.036,
                                                             MEDAL_Z + 0.16 * math.sin(a)), (0.012, 0.006, 0.012),
                                 M_GOLD_D, seg=10, rings=6))
# mata cincin di atas medali (tempat tali)
medal.append(U.torus("Medal_eye", (0, 0, MEDAL_Z + R + 0.03), 0.035, 0.01, M_GOLD_D, axis="X", seg=24, mseg=8))
medal = U.join("Medal", medal)
U.set_origin(medal, (0, 0, MEDAL_Z))

MODEL = [gate, medal]
for o in MODEL:
    U.triangulate_all(o)
U.report(MODEL)
lo, hi = U.world_bounds(MODEL)

# ---------------------------------------------------------------- preview
def turn(deg):
    def f():
        medal.rotation_euler = (0, 0, math.radians(deg))
    return f


pv = U.Preview(scale=2.2, wall_y=0.9, floor_z=0.0, target=(0, 0, 1.65))
pv.render(P["preview"], [
    ((0, -9.0, 2.4), 4.3, turn(0)),
    ((0, -9.0, 2.4), 4.3, turn(55)),
    ((4.0, -6.0, 3.6), None, turn(20)),
])
turn(0)()

U.save_blend(P["blend"])
U.export_fbx(P["fbx"], MODEL, gate)
U.verify_fbx(P["fbx"])
print("DONE")
