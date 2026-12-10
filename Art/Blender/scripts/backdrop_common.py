"""Helper bersama skrip kit dekorasi latar berlapis (Polish Visual Batch 2).

Satu .blend per kelompok (Backdrop_Far, Backdrop_Mid, Backdrop_Near). Setiap potongan dekorasi adalah SATU objek
mesh (submesh per material) dengan origin di dasar (titik terendah, tengah X-Y), satuan meter, depan menghadap -Y.
Tiap potongan diekspor ke FBX sendiri di Assets/Art/Environment/Backdrop/<Nama>.fbx supaya Unity bisa membuat satu
prefab per potongan (menu Untai > Setup Backdrop). Material di FBX hanya untuk preview: Unity memetakan ulang ke
material M_Backdrop_* yang warnanya diatur di BackdropSetup.cs.

Pemakaian:
    sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
    import untai_common as U, backdrop_common as B
    P = B.begin("Backdrop_Mid")
    ...
    B.finish(P, [obj, ...], shots)
"""
import bpy, math, os
from mathutils import Vector
import untai_common as U


def begin(group):
    P = U.begin(group, "Environment")
    # FBX per potongan, bukan per kelompok: folder bersama Backdrop/.
    P["fbx_dir"] = os.path.join(P["root"], "Assets", "Art", "Environment", "Backdrop")
    os.makedirs(P["fbx_dir"], exist_ok=True)
    # U.begin membuat folder Assets/Art/Environment/<group>; tidak dipakai, hapus bila kosong.
    stray = os.path.join(P["root"], "Assets", "Art", "Environment", group)
    if os.path.isdir(stray) and not os.listdir(stray):
        os.rmdir(stray)
    return P


def piece(name, parts, origin="base"):
    """Gabung bagian menjadi satu objek; origin di dasar (z terendah, tengah X/Y) lalu objek dipindah ke 0."""
    ob = U.join(name, parts)
    U.triangulate_all(ob)
    lo, hi = U.world_bounds([ob])
    if origin == "base":
        p = Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))
    else:
        p = Vector(origin)
    U.set_origin(ob, p)
    ob.location = (0, 0, 0)
    return ob


def ribbon(name, pts, width, thick, material, face=(0, 0, 1), twist=None, notch=0.0, sub=6):
    """Pita pipih sepanjang kurva halus melalui pts. face = arah muka pita (normal); twist = sudut puntir (radian)
    per titik hasil interpolasi (fungsi t 0..1 -> sudut). notch > 0 memotong ujung awal berbentuk V."""
    import bmesh
    from mathutils import Matrix
    V = [Vector(p) for p in pts]
    P = U.catmull(V, sub) if len(V) > 2 else V
    n = len(P)
    face = Vector(face).normalized()
    bm = bmesh.new()
    rows = []
    for i in range(n):
        tng = (P[min(i + 1, n - 1)] - P[max(i - 1, 0)]).normalized()
        side = tng.cross(face)
        if side.length < 1e-5:
            side = tng.orthogonal()
        side.normalize()
        if twist is not None:
            side = Matrix.Rotation(twist(i / max(n - 1, 1)), 3, tng) @ side
        nrm = side.cross(tng).normalized()
        c = P[i].copy()
        lift = notch if i == 0 else 0.0
        # tiga kolom (kiri, tengah, kanan) x dua lapis (depan, belakang)
        row = []
        for k, sgn in enumerate((-1, 0, 1)):
            base = c + side * (width / 2) * sgn + (tng * lift if sgn == 0 else Vector())
            row.append((bm.verts.new(base - nrm * thick / 2), bm.verts.new(base + nrm * thick / 2)))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for k in range(2):
            bm.faces.new((a[k][0], a[k + 1][0], b[k + 1][0], b[k][0]))
            bm.faces.new((a[k][1], b[k][1], b[k + 1][1], a[k + 1][1]))
        for k, j in ((0, 0), (2, 2)):
            bm.faces.new((a[k][0], b[k][0], b[k][1], a[k][1]))
    for row in (rows[0], rows[-1]):
        for k in range(2):
            try:
                bm.faces.new((row[k][0], row[k][1], row[k + 1][1], row[k + 1][0]))
            except ValueError:
                pass
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    U.finish(bm, 50)
    return U.to_obj(name, bm, material)


def emissive(name, hexcol, strength=4.0):
    m = U.mat(name, hexcol, 0.5)
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    for key in ("Emission Color", "Emission"):
        if key in bsdf.inputs:
            bsdf.inputs[key].default_value = U.lin(hexcol)
            break
    if "Emission Strength" in bsdf.inputs:
        bsdf.inputs["Emission Strength"].default_value = strength
    return m


def finish(P, objs, shots, scale, target, spacing, floor_z=0.0):
    """Susun potongan berjajar untuk preview, render, simpan .blend, lalu ekspor tiap potongan ke FBX sendiri."""
    U.report(objs)
    x = -sum(spacing) / 2
    for o, s in zip(objs, spacing):
        o.location = (x + s / 2, 0, 0)
        x += s
    pv = U.Preview(scale=scale, wall_y=None, floor_z=floor_z, target=target)
    for nm in ("Preview_Wall", "Preview_Floor"):
        if nm in bpy.data.objects:
            bpy.data.objects[nm].scale = (3, 3, 1)
    # Dinding preview di belakang jajaran (lebih jauh dari objek terdalam).
    wall = bpy.data.objects["Preview_Wall"]
    wall.location = (target[0], max(o.dimensions.y for o in objs) / 2 + 1.0 * scale, target[2])
    pv.render(P["preview"], shots)
    for o in objs:
        o.location = (0, 0, 0)
    U.save_blend(P["blend"])
    for o in objs:
        path = os.path.join(P["fbx_dir"], o.name + ".fbx")
        U.export_fbx(path, [o], o)
        U.verify_fbx(path)
    print("DONE")
