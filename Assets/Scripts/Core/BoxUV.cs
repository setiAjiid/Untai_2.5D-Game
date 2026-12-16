using System.Collections.Generic;
using UnityEngine;

namespace Untai.Core
{
    /// <summary>
    /// UV proyeksi kotak (box mapping) dalam meter: permukaan diproyeksikan ke bidang sumbu yang paling tegak lurus
    /// terhadap normalnya, sehingga 1 satuan UV = 1 meter di semua model. Dipakai karena model Blender Untai diekspor
    /// tanpa UV; normal map bahan (Untai > Setup Material Polish) butuh UV dan tangent. Kerapatan tekstur diatur
    /// lewat tiling material (ulangan per meter), jadi kain, wol, dan kayu terlihat sama halusnya di semua model.
    /// </summary>
    public static class BoxUV
    {
        /// <summary>Sumbu dominan arah n: 0 = X, 1 = Y, 2 = Z.</summary>
        public static int DominantAxis(Vector3 n)
        {
            float ax = Mathf.Abs(n.x), ay = Mathf.Abs(n.y), az = Mathf.Abs(n.z);
            if (ax >= ay && ax >= az) return 0;
            return ay >= az ? 1 : 2;
        }

        /// <summary>Koordinat UV posisi p pada bidang yang tegak lurus sumbu axis.</summary>
        public static Vector2 Project(Vector3 p, int axis)
        {
            switch (axis)
            {
                case 0: return new Vector2(p.z, p.y);
                case 1: return new Vector2(p.x, p.z);
                default: return new Vector2(p.x, p.y);
            }
        }

        /// <summary>
        /// UV per vertex dari normal vertex (tanpa memecah vertex). Cukup untuk mesh yang sebagian besar datar seperti
        /// platform 9-slice; di tepi melengkung pola sedikit meregang, tidak terlihat dengan Normal Scale kecil.
        /// </summary>
        public static void PerVertex(List<Vector3> vertices, List<Vector3> normals, List<Vector2> uvs)
        {
            uvs.Clear();
            for (int i = 0; i < vertices.Count; i++)
                uvs.Add(Project(vertices[i], DominantAxis(normals[i])));
        }
    }
}
