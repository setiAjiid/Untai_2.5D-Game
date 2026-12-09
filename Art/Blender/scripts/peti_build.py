"""Bangun model Peti tarik (konsep A: kotak jahit berpanel) di Blender background, render preview, simpan .blend,
ekspor FBX.

Kotak jahit kayu walnut tepat 1,2 x 1,2 x 1,2 dengan pivot di tengah (origin), sama dengan BoxCollider
PullCrate. Sisi atas datar tepat di z +0,6 (tinggi 1,2 dari dasar) supaya pemain bisa berdiri di atasnya; tidak
ada yang menonjol di atas atau di samping kiri-kanan (arah tarikan), hanya di depan (ke kamera) sedikit.
- Panels : panel kain berlapis (quilted) di depan, belakang, kiri, kanan; SATU material. Renderer ini menjadi
           PullCrate.targetRenderer (idle cokelat, kuning saat bisa dikait).
- Frame  : rangka kayu gelap, tutup datar, sudut kuningan, jahitan silang oranye, cincin tarik kuningan di
           tengah depan (tempat benang pemain dikait), label kain. Netral.

Jalankan: blender --background --factory-startup --python peti_build.py -- <root proyek>
"""
import os, sys, math
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import untai_common as U
import bmesh
from mathutils import Vector, Matrix

P = U.begin("Peti", "Level")

M_PANEL = U.mat("Peti_Panel", U.lin_rgb(0.62, 0.43, 0.24), 0.9)   # = PullCrate.DefaultColor
M_FRAME = U.mat("Peti_Frame", "#5A3A22", 0.55)
M_LID = U.mat("Peti_Lid", "#6E472A", 0.5)
M_BRASS = U.mat("Peti_Brass", "#C9A04A", 0.3, 1.0)
M_ORANGE = U.mat("Peti_Thread", "#E2711A", 0.8)
M_LABEL = U.mat("Peti_Label", "#EFE3C8", 0.9)
M_INK = U.mat("Peti_Ink", "#3A2416", 0.7)

H = 0.6            # setengah ukuran
POST = 0.1         # lebar tiang sudut rangka
RAIL = 0.09        # tinggi palang atas/bawah
PANEL_IN = 0.035   # panel tenggelam dari permukaan rangka


def rotate_about_z(ob, deg):
    ob.data.transform(Matrix.Rotation(math.radians(deg), 4, "Z"))


# ---------------------------------------------------------------- rangka: kotak inti + tiang + palang
frame = []
# kotak inti (sedikit lebih kecil, menjadi dasar panel) - kayu gelap
frame.append(U.box("Frame_core", (2 * (H - PANEL_IN - 0.01),) * 3, M_FRAME, bevel=0.01))
# tiang sudut tegak
for sx in (-1, 1):
    for sy in (-1, 1):
        frame.append(U.box("Frame_post%d%d" % (sx, sy), (POST, POST, 2 * H - 2 * RAIL + 0.002), M_FRAME,
                           center=(sx * (H - POST / 2), sy * (H - POST / 2), 0), bevel=0.012))
# palang atas dan bawah di empat sisi
for z in (-1, 1):
    zc = z * (H - RAIL / 2)
    for sy in (-1, 1):
        frame.append(U.box("Frame_railX%d%d" % (z, sy), (2 * H, POST, RAIL), M_FRAME,
                           center=(0, sy * (H - POST / 2), zc), bevel=0.014))
    for sx in (-1, 1):
        frame.append(U.box("Frame_railY%d%d" % (z, sx), (POST, 2 * H - 2 * POST + 0.002, RAIL), M_FRAME,
                           center=(sx * (H - POST / 2), 0, zc), bevel=0.014))
# tutup atas: papan datar tepat di z = +0.6 (bevel hanya di tepi, permukaan atas rata)
lid_t = 0.06
lid = U.box("Frame_lid", (2 * H - 0.004, 2 * H - 0.004, lid_t), M_LID, center=(0, 0, H - lid_t / 2), bevel=0.012)
frame.append(lid)
# alur papan di tutup (dua garis tipis, sedikit di bawah permukaan supaya atas tetap rata)
for x in (-0.2, 0.2):
    frame.append(U.box("Frame_lidGroove%d" % int(x * 10), (0.012, 2 * H - 0.12, 0.004), M_FRAME,
                       center=(x, 0, H - 0.0025), bevel=0.0))
# kaki kecil membulat di bawah (tidak menonjol keluar kubus)
for sx in (-1, 1):
    for sy in (-1, 1):
        frame.append(U.ellipsoid("Frame_foot%d%d" % (sx, sy), (sx * (H - 0.07), sy * (H - 0.07), -H + 0.02),
                                 (0.05, 0.05, 0.025), M_BRASS, seg=16, rings=8))
# sudut kuningan: pelat siku di 8 sudut (tipis, tidak keluar dari kubus lebih dari 0.004)
for sx in (-1, 1):
    for sy in (-1, 1):
        for sz in (-1, 1):
            c = Vector((sx * (H - 0.055), sy * (H - 0.055), sz * (H - 0.055)))
            if sz > 0:
                # sudut atas: hanya di sisi samping supaya permukaan atas tetap rata
                frame.append(U.box("Frame_cornerA%d%d" % (sx, sy), (0.11, 0.11, 0.1), M_BRASS,
                                   center=(c.x, c.y, sz * (H - 0.11)), bevel=0.01))
            else:
                frame.append(U.box("Frame_cornerB%d%d" % (sx, sy), (0.116, 0.116, 0.116), M_BRASS,
                                   center=(c.x, c.y, c.z), bevel=0.012))
frame = U.join("Frame", frame)

# ---------------------------------------------------------------- panel kain (targetRenderer)
PW = 2 * (H - POST)                # lebar panel
PH = 2 * (H - RAIL)                # tinggi panel


def quilt_panel(name, nx=3, nz=3, puff=0.025):
    """Panel kain berlapis di bidang XZ menghadap -Y, kotak-kotak menggembung seperti quilting."""
    bm = bmesh.new()
    res = 36
    verts = {}
    for i in range(res + 1):
        for j in range(res + 1):
            u, v = i / res, j / res
            x = (u - 0.5) * PW
            z = (v - 0.5) * PH
            # gembung per kotak: sin^0.6 supaya alur jahitan tajam
            cu = abs(math.sin(math.pi * u * nx)) ** 0.6
            cv = abs(math.sin(math.pi * v * nz)) ** 0.6
            edge = min(u, 1 - u, v, 1 - v)
            fall = min(1.0, edge * 18)
            y = -puff * cu * cv * fall
            verts[i, j] = bm.verts.new((x, y, z))
    for i in range(res):
        for j in range(res):
            bm.faces.new((verts[i, j], verts[i + 1, j], verts[i + 1, j + 1], verts[i, j + 1]))
    # urutan verteks membuat normal menghadap -Y (keluar); jangan recalc pada mesh terbuka
    for f in bm.faces:
        f.smooth = True
    ob = U.to_obj(name, bm, M_PANEL)
    return ob


panels = []
for k, deg in enumerate((0, 90, 180, 270)):
    pn = quilt_panel("Panel%d" % k, nx=3, nz=3)
    pn.data.transform(Matrix.Translation((0, -(H - PANEL_IN), 0)))
    rotate_about_z(pn, deg)
    panels.append(pn)
panels = U.join("Panels", panels)

# ---------------------------------------------------------------- detail depan: cincin tarik, label, jahitan
det = []
FY = -(H - PANEL_IN) - 0.03   # sedikit di depan permukaan panel
# pelat kuningan + cincin tarik tergantung di tengah depan (titik kait benang = pusat peti)
# (panel menggembung sampai y -0.59 di tengah kotak, jadi detail depan dipasang di depan itu)
det.append(U.lathe("Det_plate", [(0.0, 0.0), (0.075, 0.0), (0.08, 0.008), (0.07, 0.018), (0.0, 0.02)], M_BRASS,
                   seg=32, axis="Y", center=(0, -0.588, 0.07)))
det.append(U.torus("Det_hinge", (0, -0.606, 0.06), 0.022, 0.009, M_BRASS, axis="X", seg=20, mseg=8))
det.append(U.torus("Det_ring", (0, -0.612, -0.02), 0.085, 0.014, M_BRASS, axis="Y", seg=40, mseg=10))
# label kain di atas cincin (tulisan "benang" diganti garis-garis tinta)
lbl_z = 0.32
det.append(U.box("Det_label", (0.34, 0.012, 0.12), M_LABEL, center=(0, -0.598, lbl_z), bevel=0.004))
for i, w in enumerate((0.22, 0.16)):
    det.append(U.box("Det_ink%d" % i, (w, 0.004, 0.014), M_INK,
                     center=(0, -0.605, lbl_z + 0.02 - i * 0.04), bevel=0.0))
for sx in (-1, 1):
    det.append(U.ellipsoid("Det_tack%d" % sx, (sx * 0.15, -0.605, lbl_z), (0.012, 0.008, 0.012),
                           M_BRASS, seg=12, rings=6))
# jahitan silang oranye di titik temu alur quilting (keempat sisi)
for deg in (0, 90, 180, 270):
    xs = []
    for sx in (-1, 1):
        for sz in (-1, 1):
            cx, cz = sx * PW / 6, sz * PH / 6
            yy = -(H - PANEL_IN) - 0.003
            s = 0.025
            xs.append(U.tube("Det_x%d%d%d" % (deg, sx, sz), [(cx - s, yy, cz - s), (cx + s, yy, cz + s)], 0.006,
                             M_ORANGE, mseg=6))
            xs.append(U.tube("Det_y%d%d%d" % (deg, sx, sz), [(cx - s, yy, cz + s), (cx + s, yy, cz - s)], 0.006,
                             M_ORANGE, mseg=6))
    for o in xs:
        rotate_about_z(o, deg)
    det += xs
detail = U.join("Detail", det)
frame = U.join("Frame", [frame, detail])

MODEL = [panels, frame]
for o in MODEL:
    U.triangulate_all(o)
U.report(MODEL)
lo, hi = U.world_bounds(MODEL)
assert abs(hi.z - H) < 1e-3, "sisi atas harus tepat di +0.6"

# ---------------------------------------------------------------- preview
M_HI = U.mat("Peti_Preview_Highlight", U.lin_rgb(1.0, 0.9, 0.35), 0.9)


def idle():
    panels.data.materials[0] = M_PANEL


def hi_():
    panels.data.materials[0] = M_HI


pv = U.Preview(scale=1.0, wall_y=1.0, floor_z=-0.6)
pv.render(P["preview"], [
    ((0, -5.0, 0.0), 1.75, idle),
    ((0, -5.0, 0.0), 1.75, hi_),
    ((2.4, -3.2, 2.2), None, idle),
])
idle()
U.bpy.data.materials.remove(M_HI)

U.save_blend(P["blend"])
U.export_fbx(P["fbx"], MODEL, panels)
U.verify_fbx(P["fbx"])
print("DONE")
