using UnityEngine;
using Untai.UI;

namespace Untai.DebugTools
{
    /// <summary>
    /// Gaya IMGUI untuk HUD debug, legenda tombol demo, dan perbandingan seed, senada dengan UI uGUI:
    /// panel flanel gelap bersudut bulat dengan tepi jahitan putus-putus, chip alur berwarna wol.
    /// Warna diambil dari <see cref="UiTheme"/>. Tekstur dibuat sekali; tidak ada alokasi per frame.
    /// Saat layar ditutup transisi (<see cref="ScreenFader"/>), panel ikut memudar.
    /// </summary>
    public static class DebugGui
    {
        static GUIStyle s_Panel, s_Chip, s_ChipLit;
        static Texture2D s_PanelTex, s_ChipTex, s_ChipLitTex, s_DashH, s_DashV, s_DashLitH;
        static Color s_Stitch;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_Panel = s_Chip = s_ChipLit = null;
        }

        /// <summary>Panggil di awal OnGUI: buat gaya bila belum ada dan pudarkan bersama transisi layar.</summary>
        public static void Begin()
        {
            Ensure();
            var c = GUI.color;
            c.a = 1f - ScreenFader.CoverAlpha;
            GUI.color = c;
        }

        public static void End()
        {
            var c = GUI.color;
            c.a = 1f;
            GUI.color = c;
        }

        static void Ensure()
        {
            if (s_Panel != null && s_PanelTex != null) return;
            var t = UiTheme.Active;
            s_PanelTex = UiSprites.BuildImguiPanel(t.feltDebug, 10f);
            var chip = t.felt;
            chip.a = 0.92f;
            s_ChipTex = UiSprites.BuildImguiPanel(chip, 9f);
            s_ChipLitTex = UiSprites.BuildImguiPanel(t.wool, 9f);
            s_Stitch = t.stitch;
            var dash = t.stitch;
            dash.a = 0.55f;
            s_DashH = UiSprites.BuildImguiDash(dash, false);
            s_DashV = UiSprites.BuildImguiDash(dash, true);
            var dashLit = t.textDark;
            dashLit.a = 0.7f;
            s_DashLitH = UiSprites.BuildImguiDash(dashLit, false);

            s_Panel = new GUIStyle { border = new RectOffset(12, 12, 12, 12) };
            s_Panel.normal.background = s_PanelTex;

            s_Chip = new GUIStyle(GUI.skin.label)
            {
                border = new RectOffset(10, 10, 10, 10),
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                fontSize = 11,
                padding = new RectOffset(6, 6, 2, 2),
            };
            s_Chip.normal.background = s_ChipTex;
            s_Chip.normal.textColor = t.textLight;
            s_ChipLit = new GUIStyle(s_Chip);
            s_ChipLit.normal.background = s_ChipLitTex;
            s_ChipLit.normal.textColor = t.textDark;
        }

        /// <summary>Panel flanel dengan jahitan putus-putus di dalam tepinya.</summary>
        public static void Panel(Rect r)
        {
            Ensure();
            if (Event.current.type != EventType.Repaint) return;
            s_Panel.Draw(r, false, false, false, false);
            Stitch(r, 6f, s_DashH, s_DashV);
        }

        /// <summary>Chip tahap alur (menyala = wol oranye).</summary>
        public static void Chip(Rect r, string text, bool lit)
        {
            Ensure();
            GUI.Label(r, text, lit ? s_ChipLit : s_Chip);
            if (lit && Event.current.type == EventType.Repaint) Stitch(r, 4f, s_DashLitH, null);
        }

        /// <summary>Benang pendek penghubung antar chip.</summary>
        public static void Thread(Rect r, bool lit)
        {
            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;
            var c = lit ? UiTheme.Active.wool : s_Stitch;
            c.a *= old.a;
            GUI.color = c;
            GUI.DrawTexture(new Rect(r.x, r.center.y - 1.5f, r.width, 3f), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(r.xMax - 6f, r.center.y - 4.5f, 3f, 9f), Texture2D.whiteTexture);
            GUI.color = old;
        }

        static void Stitch(Rect r, float inset, Texture2D h, Texture2D v)
        {
            float x = r.x + inset + 4f, y = r.y + inset, w = r.width - (inset + 4f) * 2f, hgt = r.height - inset * 2f;
            if (w <= 0f || hgt <= 0f) return;
            GUI.DrawTextureWithTexCoords(new Rect(x, y, w, 1.5f), h, new Rect(0f, 0f, w / h.width, 1f));
            GUI.DrawTextureWithTexCoords(new Rect(x, y + hgt - 1.5f, w, 1.5f), h, new Rect(0f, 0f, w / h.width, 1f));
            if (v == null) return;
            float vy = r.y + inset + 4f, vh = r.height - (inset + 4f) * 2f;
            if (vh <= 0f) return;
            GUI.DrawTextureWithTexCoords(new Rect(r.x + inset, vy, 1.5f, vh), v, new Rect(0f, 0f, 1f, vh / v.height));
            GUI.DrawTextureWithTexCoords(new Rect(r.xMax - inset - 1.5f, vy, 1.5f, vh), v, new Rect(0f, 0f, 1f, vh / v.height));
        }
    }
}
