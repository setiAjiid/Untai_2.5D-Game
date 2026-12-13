using System.Collections.Generic;
using UnityEngine;

namespace Untai.Core
{
    /// <summary>
    /// Membuat label TextMesh di dunia tetap tajam di bawah Depth of Field VP_Untai.
    /// Material bawaan font memakai "GUI/Text Shader" yang tidak menulis depth, sehingga DoF mengira huruf berada
    /// sejauh latar di belakangnya dan mengaburkannya. Di sini material font diganti material "Untai/World Text"
    /// (Resources/Shaders/WorldText.shader) yang menulis depth pada piksel huruf. Satu material per font, dan
    /// teksturnya diperbarui bila atlas font dinamis dibangun ulang.
    /// </summary>
    public static class WorldText
    {
        const string ShaderName = "Untai/World Text";

        static readonly Dictionary<Font, Material> s_Materials = new Dictionary<Font, Material>();
        static Shader s_Shader;
        static bool s_Hooked;

        /// <summary>Pasang material tajam ke satu TextMesh (aman dipanggil berulang).</summary>
        public static void Apply(TextMesh text)
        {
            if (text == null || text.font == null) return;
            var renderer = text.GetComponent<MeshRenderer>();
            if (renderer == null) return;
            var mat = MaterialFor(text.font);
            if (mat != null) renderer.sharedMaterial = mat;
        }

        /// <summary>Pasang material tajam ke semua TextMesh di bawah root (termasuk yang nonaktif).</summary>
        public static void ApplyAll(GameObject root)
        {
            if (root == null) return;
            foreach (var t in root.GetComponentsInChildren<TextMesh>(true)) Apply(t);
        }

        static Material MaterialFor(Font font)
        {
            // Di mode Edit (generator prefab) material runtime tidak boleh tersimpan ke prefab; pakai material font.
            if (!Application.isPlaying) return font.material;

            if (s_Materials.TryGetValue(font, out var m) && m != null) return m;
            if (s_Shader == null) s_Shader = Shader.Find(ShaderName);
            if (s_Shader == null || font.material == null) return font.material;

            m = new Material(s_Shader) { name = "WorldText_" + font.name, mainTexture = font.material.mainTexture };
            s_Materials[font] = m;
            if (!s_Hooked)
            {
                Font.textureRebuilt += OnFontTextureRebuilt;
                s_Hooked = true;
            }
            return m;
        }

        static void OnFontTextureRebuilt(Font font)
        {
            if (font != null && s_Materials.TryGetValue(font, out var m) && m != null && font.material != null)
                m.mainTexture = font.material.mainTexture;
        }
    }
}
