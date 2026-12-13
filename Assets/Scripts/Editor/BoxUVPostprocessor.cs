using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Untai.Core;

namespace Untai.EditorTools
{
    /// <summary>
    /// Memberi UV0 proyeksi kotak (meter) dan tangent pada mesh FBX karakter dan objek level saat impor, karena model
    /// Blender Untai diekspor tanpa UV yang bisa dipakai normal map. Tiap segitiga diproyeksikan ke bidang sumbu yang
    /// paling tegak lurus normal permukaannya; vertex yang dipakai segitiga dengan sumbu berbeda dipecah, sehingga
    /// tidak ada pola meregang (hanya sambungan tipis yang tertutup Normal Scale kecil).
    ///
    /// Posisi, normal, warna vertex, dan submesh dipertahankan; collider tidak disentuh. Mesh skinned (Gelendong,
    /// Penjaga) dilewati: Unity menolak menulis ulang buffer mesh ber-rig saat impor, dan keduanya sudah membawa UV
    /// Blender sehingga tangent dihitung importer; MaterialPolishSetup menyesuaikan tiling dengan kerapatan UV itu.
    /// Latar (Assets/Art/Environment) dilewati karena memakai material polos tanpa normal map.
    /// Naikkan Version bila algoritma diubah agar FBX diimpor ulang.
    /// </summary>
    public class BoxUVPostprocessor : AssetPostprocessor
    {
        const uint Version = 2;

        public static readonly string[] Folders =
        {
            "Assets/Art/Characters/",
            "Assets/Art/Level/",
            "Assets/Art/Thread/",
        };

        public override uint GetVersion() => Version;

        public static bool Applies(string path)
        {
            if (!path.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) return false;
            foreach (var f in Folders)
                if (path.StartsWith(f, System.StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        void OnPostprocessModel(GameObject root)
        {
            if (!Applies(assetPath)) return;
            var done = new HashSet<Mesh>();
            var skinned = new HashSet<Mesh>();
            // Mesh skinned dilewati (lihat ringkasan kelas); tandai supaya MeshFilter yang kebetulan berbagi mesh
            // yang sama juga tidak menyentuhnya.
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.sharedMesh != null) skinned.Add(smr.sharedMesh);
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                if (mf.sharedMesh != null && !skinned.Contains(mf.sharedMesh) && done.Add(mf.sharedMesh)) Project(mf.sharedMesh);
        }

        /// <summary>Pecah vertex per sumbu proyeksi segitiga, tulis UV0 dalam meter, lalu hitung tangent (mesh statis).</summary>
        public static void Project(Mesh mesh)
        {
            var srcPos = new List<Vector3>(); mesh.GetVertices(srcPos);
            if (srcPos.Count == 0) return;
            var srcNrm = new List<Vector3>(); mesh.GetNormals(srcNrm);
            var srcCol = new List<Color>(); mesh.GetColors(srcCol);
            bool hasNrm = srcNrm.Count == srcPos.Count;
            bool hasCol = srcCol.Count == srcPos.Count;


            int subCount = mesh.subMeshCount;
            var subTopology = new MeshTopology[subCount];
            var subIndices = new List<int>[subCount];
            for (int s = 0; s < subCount; s++)
            {
                subTopology[s] = mesh.GetTopology(s);
                subIndices[s] = new List<int>();
                mesh.GetIndices(subIndices[s], s);
            }

            var pos = new List<Vector3>(srcPos.Count);
            var nrm = new List<Vector3>(srcPos.Count);
            var col = new List<Color>(srcPos.Count);
            var uv = new List<Vector2>(srcPos.Count);
            var remap = new Dictionary<long, int>(srcPos.Count);
            var outIndices = new List<int>[subCount];

            int Emit(int src, int axis)
            {
                long key = (long)src * 3 + axis;
                if (remap.TryGetValue(key, out int dst)) return dst;
                dst = pos.Count;
                remap[key] = dst;
                pos.Add(srcPos[src]);
                if (hasNrm) nrm.Add(srcNrm[src]);
                if (hasCol) col.Add(srcCol[src]);
                uv.Add(BoxUV.Project(srcPos[src], axis));
                return dst;
            }

            for (int s = 0; s < subCount; s++)
            {
                var src = subIndices[s];
                var dst = outIndices[s] = new List<int>(src.Count);
                if (subTopology[s] != MeshTopology.Triangles)
                {
                    // Garis atau titik: cukup proyeksi sumbu normal vertex.
                    foreach (int i in src)
                        dst.Add(Emit(i, hasNrm ? BoxUV.DominantAxis(srcNrm[i]) : 2));
                    continue;
                }
                for (int t = 0; t + 2 < src.Count; t += 3)
                {
                    int a = src[t], b = src[t + 1], c = src[t + 2];
                    Vector3 face = Vector3.Cross(srcPos[b] - srcPos[a], srcPos[c] - srcPos[a]);
                    if (face.sqrMagnitude < 1e-20f && hasNrm) face = srcNrm[a] + srcNrm[b] + srcNrm[c];
                    int axis = BoxUV.DominantAxis(face);
                    dst.Add(Emit(a, axis));
                    dst.Add(Emit(b, axis));
                    dst.Add(Emit(c, axis));
                }
            }

            mesh.Clear();
            mesh.indexFormat = pos.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.SetVertices(pos);
            if (hasNrm) mesh.SetNormals(nrm);
            if (hasCol) mesh.SetColors(col);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = subCount;
            for (int s = 0; s < subCount; s++)
                mesh.SetIndices(outIndices[s], subTopology[s], s, false);
            if (!hasNrm) mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
        }
    }
}
