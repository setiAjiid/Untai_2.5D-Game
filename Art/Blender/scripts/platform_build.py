"""Bangun model Platform (konsep 3: gulungan kain di papan) di Blender background, render preview, simpan .blend,
ekspor FBX.

Platform adalah kain yang digulung pada papan karton: kain (warna tingkat) menutupi badan pilar, ujung karton krem
di kiri-kanan memisahkan platform yang menempel, dan pita ukur kuning di tepi atas depan menandai garis pijakan.

Teknik 9-slice: model dibuat pada ukuran acuan REF_W x REF_H x REF_D (4 x 4 x 3) dengan origin di pusat kotak,
sama seperti root prefab Platform. PlatformVisual (Unity) menggeser vertex Body: zona EDGE di kiri-kanan, TOP di atas,
dan BOTTOM di bawah tetap ukurannya, zona tengah direntang. Detail lain tidak direntang tetapi disebar per ukuran:
- Body      : kain (slot pertama = material tingkat), ujung karton, pita ukur. Direntang 9-slice.
- Fold      : lapisan kain mendatar di depan. Direntang di X saja, diulang ke bawah dengan jarak FOLD_STEPS.
- TickMajor : garis ukur panjang di pita, TickMinor: garis ukur pendek. Diulang setiap TICK_STEP, menempel ke atas.
- Tag       : label kertas bertali oranye, menggantung di bawah pita (platform selebar >= TAG_MIN_W).
- Pin       : jarum pentul tertancap di kain (platform selebar >= PIN_MIN_W).
Semua objek ber-origin (0, 0, 0). Detail dimodel di posisi acuannya dengan X = 0; kode hanya menggeser X dan
menempelkan Y ke atas platform. Aturan susun yang sama dipakai preview di bawah dan PlatformVisual.cs.

Jalankan: blender --background --factory-startup --python platform_build.py -- <root proyek>
"""
import os, sys, math
sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import untai_common as U
import bpy
import numpy as np
from mathutils import Vector, Matrix

P = U.begin("Platform", "Level")

# ---------------------------------------------------------------- ukuran acuan dan aturan susun (sama dengan C#)
REF_W, REF_H, REF_D = 4.0, 4.0, 3.0
EDGE, TOP, BOTTOM = 0.32, 0.45, 0.15
FOLD_FIRST, FOLD_MARGIN = 0.72, 0.35                   # dari atas
FOLD_STEPS = (0.42, 0.55, 0.36, 0.62, 0.47)            # jarak lipatan berulang, tak beraturan
TICK_STEP, TICK_MARGIN = 0.25, 0.1                     # dari tepi dalam zona EDGE
TAG_MIN_W, TAG_X = 2.5, 0.8                            # dari tepi kiri
PIN_MIN_W, PIN_X = 5.0, 0.75                           # dari tepi kanan

TIER_HEX = ("#6B8C73", "#6B7A9E", "#946B99")           # PlatformVisual.DefaultTierColors

M_FABRIC = U.mat("Platform_Fabric", TIER_HEX[0], 0.92)
M_CARD = U.mat("Platform_Cardboard", "#E6D3A8", 0.85)
M_TAPE = U.mat("Platform_Tape", "#F2C94C", 0.55)
M_INK = U.mat("Platform_Ink", "#4A3B30", 0.7)
M_PAPER = U.mat("Platform_TagPaper", "#F7F2E6", 0.8)
M_THREAD = U.mat("Platform_Thread", "#E2711A", 0.85)
M_PINHEAD = U.mat("Platform_PinHead", "#D85A30", 0.35)
M_STEEL = U.mat("Platform_Steel", "#B8BCC2", 0.3, 1.0)

HW, HH, HD = REF_W / 2, REF_H / 2, REF_D / 2
FAB_Y = 1.42            # muka depan kain (y = -FAB_Y)
TAPE_TOP, TAPE_H = 1.80, 0.18

# ---------------------------------------------------------------- Body
body = []
# kain: kotak membulat, sedikit masuk ke karton di kiri-kanan, atas 2 cm di bawah collider
body.append(U.box("Fabric", (2 * 1.81, 2 * FAB_Y, REF_H - 0.02), M_FABRIC, center=(0, 0, -0.01), bevel=0.09,
                  segments=4))
# ujung karton (setebal 0,2), penuh setinggi dan sedalam collider
for sx in (-1, 1):
    body.append(U.box("Card%d" % sx, (0.2, REF_D, REF_H), M_CARD, center=(sx * (HW - 0.1), 0, 0), bevel=0.035,
                      segments=3))
# pita ukur di tepi atas depan, ujungnya terselip di karton
body.append(U.box("Tape", (2 * 1.80, 0.06, TAPE_H), M_TAPE, center=(0, -(FAB_Y + 0.01), TAPE_TOP - TAPE_H / 2),
                  bevel=0.015, segments=2))
body = U.join("Body", body)

# ---------------------------------------------------------------- Fold (lipatan kain mendatar, pusat y = 0)
fold = U.tube("Fold", [(-1.70, -(FAB_Y - 0.008), 0.0), (1.70, -(FAB_Y - 0.008), 0.0)], 0.022, M_FABRIC, mseg=10)

# ---------------------------------------------------------------- garis ukur di pita
tick_major = U.box("TickMajor", (0.022, 0.012, 0.09), M_INK, center=(0, -(FAB_Y + 0.047), TAPE_TOP - 0.01 - 0.045),
                   bevel=0.003, segments=1)
tick_minor = U.box("TickMinor", (0.018, 0.012, 0.05), M_INK, center=(0, -(FAB_Y + 0.047), TAPE_TOP - 0.01 - 0.025),
                   bevel=0.003, segments=1)

# ---------------------------------------------------------------- Tag (label kertas bertali)
tag = []
TAG_TOP, TAG_W, TAG_HGT, CLIP = 1.47, 0.28, 0.36, 0.075
ty0, ty1 = -(FAB_Y + 0.04), -(FAB_Y + 0.028)
outline = [Vector((-TAG_W / 2, TAG_TOP - TAG_HGT)), Vector((TAG_W / 2, TAG_TOP - TAG_HGT)),
           Vector((TAG_W / 2, TAG_TOP - CLIP)), Vector((TAG_W / 2 - CLIP, TAG_TOP)),
           Vector((-TAG_W / 2 + CLIP, TAG_TOP)), Vector((-TAG_W / 2, TAG_TOP - CLIP))]
tag.append(U.slab("Tag_paper", outline, ty0, ty1, M_PAPER, bevel=0.003))
hole = Vector((0, ty0 - 0.002, TAG_TOP - 0.06))
tag.append(U.torus("Tag_ring", tuple(hole), 0.026, 0.008, M_THREAD, axis="Y", seg=20, mseg=6))
for i, w in enumerate((0.16, 0.11)):
    z = TAG_TOP - 0.19 - 0.06 * i
    tag.append(U.box("Tag_ink%d" % i, (w, 0.004, 0.014), M_INK, center=(0, ty0 - 0.001, z), bevel=0.0))
# miring sedikit seperti tergantung, berputar di lubang
rot = Matrix.Translation(hole) @ Matrix.Rotation(math.radians(-8), 4, "Y") @ Matrix.Translation(-hole)
for o in tag:
    o.data.transform(rot)
tag.append(U.tube("Tag_thread", [(0.0, -(FAB_Y + 0.035), TAPE_TOP - TAPE_H + 0.01),
                                  (0.02, -(FAB_Y + 0.05), TAPE_TOP - TAPE_H - 0.05),
                                  (0.005, -(FAB_Y + 0.05), hole.z + 0.03), (0.0, hole.y - 0.004, hole.z)],
                  0.007, M_THREAD, mseg=6))
tag = U.join("Tag", tag)

# ---------------------------------------------------------------- Pin (jarum pentul)
pin = []
head = Vector((0, -(FAB_Y + 0.02), 1.10))
pin.append(U.ellipsoid("Pin_head", tuple(head), (0.05, 0.05, 0.05), M_PINHEAD, seg=20, rings=12))
pin.append(U.tube("Pin_shaft", [tuple(head), (0.10, -(FAB_Y - 0.08), 0.98)], 0.008, M_STEEL, mseg=6))
pin = U.join("Pin", pin)

MODEL = [body, fold, tick_major, tick_minor, tag, pin]
for o in MODEL:
    U.triangulate_all(o)
U.report(MODEL)
U.world_bounds([body])


# ---------------------------------------------------------------- aturan susun (cermin PlatformVisual.cs)
def slice_axis(v, ref, size, lo_keep, hi_keep):
    """9-slice satu sumbu: lo_keep dari bawah/kiri dan hi_keep dari atas/kanan tetap, tengah direntang."""
    h, n = ref / 2, size / 2
    out = v.copy()
    lo = v <= -h + lo_keep
    hi = v >= h - hi_keep
    mid = ~(lo | hi)
    out[lo] = v[lo] + h - n
    out[hi] = v[hi] - h + n
    t = (v[mid] - (-h + lo_keep)) / (ref - lo_keep - hi_keep)
    out[mid] = (-n + lo_keep) + t * (size - lo_keep - hi_keep)
    return out


def layout(W, H):
    """Daftar (bagian, geser_x, geser_z, rentang_x) seperti PlatformVisual.Layout."""
    items = [("Body", 0.0, 0.0, "nine")]
    top_shift = H / 2 - HH
    f = H / 2 - FOLD_FIRST
    k = 0
    while f > -H / 2 + FOLD_MARGIN:
        items.append(("Fold", 0.0, f, "x"))
        f -= FOLD_STEPS[k % len(FOLD_STEPS)]
        k += 1
    span = W - 2 * (EDGE + TICK_MARGIN)
    n = int(math.floor(span / TICK_STEP + 1e-4))
    x0 = -n * TICK_STEP / 2
    for i in range(n + 1):
        items.append(("TickMajor" if i % 2 == 0 else "TickMinor", x0 + i * TICK_STEP, top_shift, None))
    if W >= TAG_MIN_W:
        items.append(("Tag", -W / 2 + TAG_X, top_shift, None))
    if W >= PIN_MIN_W:
        items.append(("Pin", W / 2 - PIN_X, top_shift, None))
    return items


parts = {o.name: o for o in MODEL}


def build_platform(name, cx, top, W, tier, coll, bottom=-5.0, depth=REF_D):
    H = top - bottom
    tier_mat = M_FABRIC if tier == 0 else U.mat("Platform_FabricTier%d" % tier, TIER_HEX[tier], 0.92)
    objs = []
    for part, sx, sz, mode in layout(W, H):
        src = parts[part]
        me = src.data.copy()
        co = np.empty(len(me.vertices) * 3, dtype=np.float64)
        me.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        if mode == "nine":
            co[:, 0] = slice_axis(co[:, 0], REF_W, W, EDGE, EDGE)
            co[:, 2] = slice_axis(co[:, 2], REF_H, H, BOTTOM, TOP)
        elif mode == "x":
            co[:, 0] = slice_axis(co[:, 0], REF_W, W, EDGE, EDGE)
        co[:, 0] += sx
        co[:, 2] += sz
        co[:, 1] *= depth / REF_D
        me.vertices.foreach_set("co", co.ravel())
        for i, m in enumerate(me.materials):
            if m == M_FABRIC:
                me.materials[i] = tier_mat
        ob = bpy.data.objects.new(name + "_" + part, me)
        coll.objects.link(ob)
        ob.location = (cx, 0, top - H / 2)
        objs.append(ob)
    return objs


# ---------------------------------------------------------------- preview
# Model acuan disembunyikan; contoh platform disusun seperti ChunkBuilder (dasar pilar y -5).
for o in MODEL:
    o.hide_render = True
samples = bpy.data.collections.new("Platform_Samples")
U.scene.collection.children.link(samples)
SAMPLE = ((-7.0, 0.0, 4.0, 0), (-3.0, 1.5, 6.0, 1), (5.0, 0.0, 1.5, 2), (8.5, 3.0, 5.0, 2))
for i, (x_left, top, w, tier) in enumerate(SAMPLE):
    build_platform("Sample%d" % i, x_left + w / 2, top, w, tier, samples)

pv = U.Preview(scale=4.0, wall_y=0.9, floor_z=None, target=(0, 0, 0.5))
pv.render(P["preview"], [
    ((3.25, -44.0, 5.7), None, None, (3.25, 0, 1.9)),     # kamera game: pitch sekitar 5 derajat
    ((-9.5, -6.5, 3.2), None, None, (-6.2, 0, 0.6)),      # close-up sudut kiri depan (karton + pita + label)
    ((14.5, -7.5, 6.5), None, None, (11.0, 0, 2.4)),      # serong kanan atas: permukaan pijakan dan jarum
])
for o in MODEL:
    o.hide_render = False
bpy.data.collections["Platform_Samples"].hide_render = True
samples.hide_viewport = True

U.save_blend(P["blend"])
U.export_fbx(P["fbx"], MODEL, body)
U.verify_fbx(P["fbx"])
print("DONE")
