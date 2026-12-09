using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Untai.AI;

namespace Untai.DebugTools
{
    /// <summary>
    /// Garis debug AI di Game view, aktif bersama HUD debug (F1). Gizmos hanya tampil di Scene view,
    /// jadi garis ini yang dipakai saat demo:
    ///   hijau  : Line of Sight Penjaga/Gunting ke pemain (terlihat)
    ///   merah  : Line of Sight terhalang, berhenti di titik tabrakan
    ///   cyan   : jalur A* Ngengat (oranye bila parsial), kotak = waypoint aktif
    ///   kuning : vektor kecepatan hasil steering Ngengat
    /// Garis digambar di atas semua objek (ZTest Always) dan memakai pool LineRenderer.
    /// </summary>
    public class AIDebugLines : MonoBehaviour
    {
        public float width = 0.06f;

        static readonly Color SeeColor = new Color(0.3f, 1f, 0.4f);
        static readonly Color BlockColor = new Color(1f, 0.25f, 0.25f);
        static readonly Color PathColor = new Color(0.3f, 0.95f, 1f);
        static readonly Color PartialColor = new Color(1f, 0.6f, 0.2f);
        static readonly Color VelocityColor = new Color(1f, 0.95f, 0.3f);

        readonly List<LineRenderer> _pool = new List<LineRenderer>(32);
        readonly List<Vector3> _points = new List<Vector3>(32);
        int _used;
        Material _material;
        Transform _root;

        void LateUpdate()
        {
            _used = 0;
            if (DebugHud.Visible)
            {
                DrawGuards();
                DrawScissors();
                DrawMoths();
            }
            for (int i = _used; i < _pool.Count; i++)
                if (_pool[i].enabled) _pool[i].enabled = false;
        }

        void DrawGuards()
        {
            var all = EnemyBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                var e = all[i];
                if (e.Target == null) continue;
                if (e.SeesTarget) Segment(e.Eye, e.Target.transform.position, SeeColor);
                else if (e.SightBlocked) Segment(e.Eye, e.SightBlockPoint, BlockColor);
            }
        }

        void DrawScissors()
        {
            var all = ScissorsBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                var s = all[i];
                if (s.Target == null) continue;
                if (s.SeesTarget) Segment(s.transform.position, s.Target.transform.position, SeeColor);
                else if (s.SightBlocked) Segment(s.transform.position, s.SightBlockPoint, BlockColor);
            }
        }

        void DrawMoths()
        {
            var all = MothBrain.All;
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                Vector3 pos = m.transform.position;
                var path = m.Path;
                if (!m.PathFailed && path.Count > 0)
                {
                    _points.Clear();
                    _points.Add(pos);
                    for (int k = m.PathIndex; k < path.Count; k++) _points.Add(path[k]);
                    Polyline(_points, m.PathPartial ? PartialColor : PathColor);
                    Box(path[Mathf.Min(m.PathIndex, path.Count - 1)], 0.14f, m.PathPartial ? PartialColor : PathColor);
                }
                Segment(pos, pos + (Vector3)m.Velocity * 0.5f, VelocityColor);
            }
        }

        // ---------- Gambar ----------

        void Segment(Vector3 a, Vector3 b, Color c)
        {
            var lr = Next(c);
            lr.positionCount = 2;
            lr.SetPosition(0, Flat(a));
            lr.SetPosition(1, Flat(b));
        }

        void Polyline(List<Vector3> pts, Color c)
        {
            var lr = Next(c);
            lr.positionCount = pts.Count;
            for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, Flat(pts[i]));
        }

        void Box(Vector3 center, float h, Color c)
        {
            var lr = Next(c);
            lr.positionCount = 5;
            center = Flat(center);
            lr.SetPosition(0, center + new Vector3(-h, -h, 0f));
            lr.SetPosition(1, center + new Vector3(h, -h, 0f));
            lr.SetPosition(2, center + new Vector3(h, h, 0f));
            lr.SetPosition(3, center + new Vector3(-h, h, 0f));
            lr.SetPosition(4, center + new Vector3(-h, -h, 0f));
        }

        static Vector3 Flat(Vector3 p) { p.z = 0f; return p; }

        LineRenderer Next(Color c)
        {
            if (_used == _pool.Count) _pool.Add(Create());
            var lr = _pool[_used++];
            lr.enabled = true;
            lr.startColor = c;
            lr.endColor = c;
            return lr;
        }

        LineRenderer Create()
        {
            if (_root == null)
            {
                _root = new GameObject("AIDebugLines").transform;
                _root.SetParent(transform, false);
            }
            if (_material == null) _material = CreateMaterial();
            var go = new GameObject("Line");
            go.transform.SetParent(_root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.sharedMaterial = _material;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.numCapVertices = 2;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.alignment = LineAlignment.View;
            return lr;
        }

        /// <summary>Material warna-per-vertex yang selalu digambar di atas (tidak tertutup pilar).</summary>
        static Material CreateMaterial()
        {
            var shader = Shader.Find("Hidden/Internal-Colored");
            if (shader != null)
            {
                var m = new Material(shader) { hideFlags = HideFlags.DontSave, name = "AIDebugLines" };
                m.SetColor("_Color", Color.white);
                m.SetInt("_ZTest", (int)CompareFunction.Always);
                m.SetInt("_ZWrite", 0);
                m.SetInt("_Cull", (int)CullMode.Off);
                m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.renderQueue = (int)RenderQueue.Overlay;
                return m;
            }
            // Cadangan: tertutup pilar, tetapi tetap berwarna.
            return new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.DontSave };
        }

        void OnDestroy()
        {
            if (_material != null) Destroy(_material);
        }
    }
}
