"""Kit dekorasi lapisan TENGAH (Z +3..+8 di Unity): perkakas jahit raksasa di atas papan meja kerja.

Semua potongan berskala besar (beberapa kali pemain) dan berwarna redup-dingin supaya tidak tertukar dengan objek
interaktif. Sengaja dibedakan dari model gameplay:
- MidShears      : gunting penjahit tertutup yang tertancap ujung-duluan, gagang abu-biru, TANPA wajah kancing
                   (beda dengan musuh Gunting yang terbuka dan bergagang cokelat-oranye).
- MidButton      : kancing raksasa lila keabuan bersandar miring ke belakang, tanpa jahitan oranye (beda dengan Jangkar).
- MidSpool       : gulungan benang rebah di sisinya, tanpa tiang (beda dengan Checkpoint dan Goal).
- MidPincushion  : bantalan jarum persegi di nampan kayu (beda dengan Penjaga yang bulat hijau).
- MidTape        : pita meteran gulung dengan pita terjulur di meja.
- MidDesk        : papan meja 12 x 7 m (ubin, disambung di X). Origin di tengah permukaan ATAS, bukan dasar.

Origin potongan lain di dasar (titik terendah). Jalankan:
    blender --background --factory-startup --python backdrop_mid_build.py -- <root proyek>
"""
import os, sys, math
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import untai_common as U
import backdrop_common as B
from mathutils import Vector, Matrix

P = B.begin("Backdrop_Mid")

# Warna preview = warna M_Backdrop_* di BackdropSetup.cs (redup dan dingin).
M_DESK = U.mat("Mid_Wood", "#6F6257", 0.8)
M_DESK_DARK = U.mat("Mid_WoodDark", "#4D443E", 0.85)
M_STEEL = U.mat("Mid_Steel", "#8C949C", 0.45, 0.7)
M_HANDLE = U.mat("Mid_Handle", "#424A58", 0.6)
M_BUTTON = U.mat("Mid_Button", "#857B92", 0.55)
M_BUTTON_DARK = U.mat("Mid_ButtonDark", "#4F4859", 0.7)
M_THREAD = U.mat("Mid_Thread", "#58777E", 0.9)
M_CUSHION = U.mat("Mid_Cushion", "#76657A", 0.9)
M_PIN = U.mat("Mid_PinHead", "#9AA2AD", 0.5)
M_TAPE = U.mat("Mid_Tape", "#ADA27E", 0.7)
M_TAPE_CASE = U.mat("Mid_TapeCase", "#8A7B59", 0.55)


def rot(ob, axis, deg):
    ob.data.transform(Matrix.Rotation(math.radians(deg), 4, axis))
    ob.data.update()
    return ob


# ---------------------------------------------------------------- papan meja (ubin 12 m di X)
DESK_W, DESK_D, DESK_T = 12.0, 7.0, 0.5
desk = []
plank_d = DESK_D / 4
for i in range(4):
    y = -DESK_D / 2 + plank_d * (i + 0.5)
    desk.append(U.box("Desk_p%d" % i, (DESK_W - 0.02, plank_d - 0.06, DESK_T), M_DESK, center=(0, y, -DESK_T / 2), bevel=0.04))
# celah antar papan dan lis depan yang lebih gelap
desk.append(U.box("Desk_gap", (DESK_W, DESK_D - 0.1, 0.1), M_DESK_DARK, center=(0, 0, -DESK_T + 0.02), bevel=0.0))
desk.append(U.box("Desk_lip", (DESK_W, 0.12, 0.7), M_DESK_DARK, center=(0, -DESK_D / 2 - 0.04, -0.42), bevel=0.02))
desk = B.piece("MidDesk", desk, origin=(0, 0, 0))

# ---------------------------------------------------------------- gunting penjahit tertancap (tinggi ~6 m)
sh = []
blade1 = [Vector(v) for v in ((-0.30, 3.45), (0.26, 3.30), (0.16, 1.2), (0.03, 0.0), (-0.07, 1.3))]
blade2 = [Vector((-v.x * 0.9 + 0.02, v.y)) for v in blade1]
sh.append(U.slab("Shears_b1", blade1, -0.09, 0.0, M_STEEL))
sh.append(U.slab("Shears_b2", blade2, 0.0, 0.09, M_STEEL))
sh.append(U.lathe("Shears_screw", [(0.0, 0.0), (0.16, 0.0), (0.16, 0.08), (0.1, 0.13), (0.0, 0.14)], M_STEEL,
                  seg=20, axis="Y", center=(0, -0.09, 3.3)))
# gagang: dua lengan dan dua lubang (yang besar memanjang, khas gunting penjahit)
sh.append(U.tube("Shears_arm1", [(-0.05, -0.05, 3.4), (-0.25, -0.05, 4.0), (-0.55, -0.05, 4.35)], 0.11, M_HANDLE, mseg=10))
sh.append(U.tube("Shears_arm2", [(0.05, 0.05, 3.4), (0.3, 0.05, 4.0), (0.55, 0.05, 4.4)], 0.11, M_HANDLE, mseg=10))
loop1 = U.torus("Shears_loop1", (0, 0, 0), 0.42, 0.11, M_HANDLE, axis="Y", seg=28, mseg=10)
loop1.data.transform(Matrix.Translation((-0.75, -0.05, 4.75)))
loop2 = U.torus("Shears_loop2", (0, 0, 0), 0.45, 0.11, M_HANDLE, axis="Y", seg=28, mseg=10)
loop2.data.transform(Matrix.Translation((0.85, 0.05, 5.0)) @ Matrix.Diagonal((1.35, 1, 1, 1)))
sh += [loop1, loop2]
shears = B.piece("MidShears", sh)

# ---------------------------------------------------------------- kancing raksasa bersandar (diameter 3,2 m)
R = 1.6
bt = [U.lathe("Button_body", [(0.0, -0.17), (R - 0.12, -0.17), (R, -0.1), (R + 0.02, 0.05), (R - 0.08, 0.17),
                              (R - 0.3, 0.19), (R - 0.4, 0.12), (0.0, 0.08)], M_BUTTON, seg=56, axis="Y", smooth_angle=50)]
for i, (hx, hz) in enumerate(((-0.35, 0.35), (0.35, 0.35), (0.35, -0.35), (-0.35, -0.35))):
    bt.append(U.lathe("Button_hole%d" % i, [(0.0, 0.0), (0.17, 0.0), (0.17, 0.115), (0.0, 0.115)], M_BUTTON_DARK,
                      seg=16, axis="Y", center=(hx, 0.0, hz), smooth_angle=30))
button = U.join("MidButton_tmp", bt)
rot(button, "X", -22)          # bersandar ke belakang (atas menjauhi kamera)
button.data.transform(Matrix.Translation((0, 0, R + 0.1)))
button = B.piece("MidButton", [button])

# ---------------------------------------------------------------- gulungan benang rebah (panjang 4,2 m)
FL_R, CORE_L = 1.45, 3.4
sp = []
for s in (-1, 1):
    sp.append(U.lathe("Spool_flange%d" % s, [(0.0, 0.0), (FL_R - 0.05, 0.0), (FL_R, 0.06), (FL_R, 0.3), (FL_R - 0.05, 0.36),
                                             (0.3, 0.36), (0.3, 0.42), (0.0, 0.42)], M_DESK, seg=40, axis="X", smooth_angle=45))
    if s < 0:
        sp[-1].data.transform(Matrix.Rotation(math.pi, 4, "Z"))
    sp[-1].data.transform(Matrix.Translation((s * CORE_L / 2, 0, 0)))
# benang tergulung: profil bergelombang (alur lilitan)
prof = [(0.0, -CORE_L / 2)]
for k in range(25):
    h = -CORE_L / 2 + CORE_L * k / 24
    prof.append((1.08 + (0.03 if k % 2 else 0.0), h))
prof.append((0.0, CORE_L / 2))
sp.append(U.lathe("Spool_thread", prof, M_THREAD, seg=40, axis="X", smooth_angle=60))
# ujung benang lepas yang menjuntai ke meja
sp.append(U.tube("Spool_tail", [(0.6, -0.95, 0.5), (0.9, -1.2, 0.05), (1.6, -1.6, 0.02), (2.6, -1.3, 0.02),
                                (3.2, -1.8, 0.02)], 0.06, M_THREAD, mseg=8))
spool = U.join("MidSpool_tmp", sp)
spool.data.transform(Matrix.Translation((0, 0, FL_R)))
spool = B.piece("MidSpool", [spool])

# ---------------------------------------------------------------- bantalan jarum persegi di nampan
pc = [U.box("Pin_tray", (2.8, 2.8, 0.3), M_DESK_DARK, center=(0, 0, 0.15), bevel=0.06)]
cushion = U.box("Pin_cushion", (2.4, 2.4, 1.0), M_CUSHION, center=(0, 0, 0.8), bevel=0.32, segments=4)
pc.append(cushion)
pc.append(U.ellipsoid("Pin_tuft", (0, 0, 1.3), (0.16, 0.16, 0.08), M_CUSHION, seg=16, rings=8))
for i, (x, y, tx, ty) in enumerate(((-0.6, -0.4, -0.5, -0.2), (0.5, -0.5, 0.4, -0.35), (0.1, 0.4, 0.1, 0.5),
                                    (-0.4, 0.5, -0.45, 0.3), (0.7, 0.3, 0.6, 0.2))):
    base = Vector((x, y, 1.15))
    d = Vector((tx, ty, 1.4)).normalized()
    top = base + d * 1.3
    pc.append(U.tube("Pin_shaft%d" % i, [base - d * 0.2, top], 0.035, M_STEEL, mseg=6))
    # kepala jarum pipih (cakram), bukan bola, supaya tidak mirip jarum pentul Penjaga
    head = U.lathe("Pin_head%d" % i, [(0.0, 0.0), (0.16, 0.0), (0.16, 0.08), (0.0, 0.1)], M_PIN, seg=14)
    head.data.transform(Matrix.Translation(top) @ Vector((0, 0, 1)).rotation_difference(d).to_matrix().to_4x4())
    pc.append(head)
pincushion = B.piece("MidPincushion", pc)

# ---------------------------------------------------------------- pita meteran gulung
CR = 0.95
tp = [U.lathe("Tape_case", [(0.0, -0.3), (CR - 0.1, -0.3), (CR, -0.22), (CR + 0.02, 0.0), (CR, 0.22), (CR - 0.1, 0.3),
                            (0.0, 0.3)], M_TAPE_CASE, seg=44, axis="Y", smooth_angle=45)]
tp.append(U.lathe("Tape_cap", [(0.0, 0.0), (0.38, 0.0), (0.38, 0.06), (0.0, 0.08)], M_DESK_DARK, seg=24, axis="Y",
                  center=(0, -0.3, 0)))
for t in tp:
    t.data.transform(Matrix.Translation((0, 0, CR)))
# pita terjulur dari bawah wadah menyusuri meja lalu melengkung naik di ujung
path = [(0.8, -0.1, 0.12), (1.3, -0.25, 0.03), (2.4, -0.45, 0.03), (3.6, -0.3, 0.03), (4.4, -0.55, 0.05), (4.75, -0.6, 0.35)]
tp.append(B.ribbon("Tape_strip", path, 0.45, 0.03, M_TAPE, face=(0, 0, 1)))
for k in range(13):
    x = 1.35 + k * 0.26
    tp.append(U.box("Tape_tick%d" % k, (0.03, 0.18 if k % 2 else 0.3, 0.012), M_DESK_DARK,
                    center=(x, -0.36, 0.055), bevel=0.0))
tape = B.piece("MidTape", tp)

MODEL = [desk, shears, button, spool, pincushion, tape]
SP = [13.0, 3.0, 4.0, 5.5, 3.5, 6.0]
B.finish(P, MODEL, [
    ((0, -52, 9.0), None, None, (0, 0, 1.5)),
    ((9, -17, 8.0), None, None, (3, 0, 1.0)),
], scale=4.0, target=(0, 0, 1.5), spacing=SP, floor_z=-1.0)
