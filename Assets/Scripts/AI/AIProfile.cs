using System;
using System.Text;
using UnityEngine;

namespace Untai.AI
{
    /// <summary>
    /// Profil perilaku AI yang diturunkan dari agresivitas DDA (0 = termudah, 1 = tersulit).
    /// Selain angka (jarak deteksi, kecepatan), profil ini menyalakan atau mematikan perilaku:
    /// mundur setelah menyerang, mendengar getaran benang, memprediksi arah pemain, dan
    /// Ngengat yang mengincar benang saat pemain berayun. Jadi DDA mengubah keputusan AI,
    /// bukan hanya statistiknya.
    /// </summary>
    public struct AIProfile
    {
        public float aggression;

        /// <summary>Peluang Penjaga mundur (Retreat) setelah menyerang.</summary>
        public float retreatChance;
        /// <summary>Penjaga mendengar getaran benang (pemain berayun atau benang tegang).</summary>
        public bool hearsThread;
        public float hearRange;
        /// <summary>Penjaga mengejar posisi pemain yang diprediksi, bukan posisi sekarang.</summary>
        public bool predictsPlayer;
        public float predictTime;
        /// <summary>Lama Penjaga memeriksa posisi terakhir pemain (memory) sebelum kembali.</summary>
        public float investigateTime;
        /// <summary>Penjaga yang melihat pemain memanggil Penjaga lain di sekitarnya.</summary>
        public bool groupAlert;
        public float alertRange;
        /// <summary>Penjaga yang dipanggil mengapit pemain dari sisi berlawanan, bukan sekadar memeriksa.</summary>
        public bool flanks;

        /// <summary>Pengali skor "makan benang" Ngengat (makin berani makin tinggi).</summary>
        public float mothBravery;
        /// <summary>Pengali skor "kabur" Ngengat saat pemain mendekat.</summary>
        public float mothFear;
        /// <summary>Ngengat tertarik pada benang yang bergetar saat pemain berayun.</summary>
        public bool mothTargetsSwing;
        /// <summary>Panjang benang yang dimakan per gigitan.</summary>
        public float mothBite;
        /// <summary>Batas bawah panjang benang (rasio dari panjang dasar DDA) agar level tetap bisa diselesaikan.</summary>
        public float mothFloorRatio;
        /// <summary>Ngengat menghindar saat pemain menyergapnya (lebih sulit dijatuhkan).</summary>
        public bool mothDodges;

        /// <summary>Gunting menunggu diam di samping jangkar (ambush), bukan berpatroli.</summary>
        public bool scissorsAmbush;
        /// <summary>Gunting pindah lebih dulu ke jangkar yang sedang dibidik pemain.</summary>
        public bool scissorsPredict;
        public float scissorsDetect;
        /// <summary>Lama ancang-ancang sebelum memotong (waktu reaksi pemain).</summary>
        public float scissorsWindup;
        public float scissorsCooldown;
        /// <summary>Peluang Gunting muncul pada satu jangkar.</summary>
        public float scissorsChance;

        public static AIProfile From(float a)
        {
            a = Mathf.Clamp01(a);
            var p = new AIProfile { aggression = a };
            p.retreatChance = Mathf.Lerp(0.75f, 0.05f, a);
            p.hearsThread = a >= 0.35f;
            p.hearRange = p.hearsThread ? Mathf.Lerp(4f, 9f, Mathf.InverseLerp(0.35f, 1f, a)) : 0f;
            p.predictsPlayer = a >= 0.6f;
            p.predictTime = p.predictsPlayer ? Mathf.Lerp(0.2f, 0.5f, Mathf.InverseLerp(0.6f, 1f, a)) : 0f;
            p.investigateTime = Mathf.Lerp(1.2f, 4f, a);
            p.groupAlert = a >= 0.4f;
            p.alertRange = p.groupAlert ? Mathf.Lerp(8f, 16f, Mathf.InverseLerp(0.4f, 1f, a)) : 0f;
            p.flanks = a >= 0.7f;

            p.mothBravery = Mathf.Lerp(0.55f, 1.1f, a);
            p.mothFear = Mathf.Lerp(1.2f, 0.35f, a);
            p.mothTargetsSwing = a >= 0.5f;
            p.mothBite = Mathf.Lerp(1.5f, 3f, a);
            p.mothFloorRatio = Mathf.Lerp(0.85f, 0.7f, a);
            p.mothDodges = a >= 0.6f;

            p.scissorsAmbush = a >= 0.5f;
            p.scissorsPredict = a >= 0.7f;
            p.scissorsDetect = Mathf.Lerp(4f, 8f, a);
            p.scissorsWindup = Mathf.Lerp(1.2f, 0.45f, a);
            p.scissorsCooldown = Mathf.Lerp(6f, 2.5f, a);
            p.scissorsChance = Mathf.Lerp(0.2f, 0.75f, a);
            return p;
        }

        public static AIProfile Current => From(Data.GameplayParameters.Active.aggression);

        /// <summary>Ringkasan perilaku untuk HUD debug.</summary>
        public void Describe(StringBuilder sb)
        {
            sb.Append("  mundur ").Append((retreatChance * 100f).ToString("0")).Append('%')
              .Append("  dengar benang ").Append(hearsThread ? "YA (" + hearRange.ToString("0.0") + ")" : "tidak")
              .Append("  prediksi ").Append(predictsPlayer ? "YA (" + predictTime.ToString("0.00") + "s)" : "tidak")
              .Append("  investigasi ").Append(investigateTime.ToString("0.0")).Append("s\n");
            sb.Append("  alert kelompok ").Append(groupAlert ? "YA (" + alertRange.ToString("0") + ")" : "tidak")
              .Append("  mengapit ").Append(flanks ? "YA" : "tidak").Append('\n');
            sb.Append("  Ngengat: berani x").Append(mothBravery.ToString("0.00"))
              .Append("  takut x").Append(mothFear.ToString("0.00"))
              .Append("  incar ayunan ").Append(mothTargetsSwing ? "YA" : "tidak")
              .Append("  gigit ").Append(mothBite.ToString("0.0"))
              .Append("  batas benang ").Append((mothFloorRatio * 100f).ToString("0")).Append('%')
              .Append("  menghindar ").Append(mothDodges ? "YA" : "tidak").Append('\n');
            sb.Append("  Gunting: ").Append(scissorsAmbush ? "AMBUSH di jangkar" : "patroli")
              .Append("  prediksi jangkar ").Append(scissorsPredict ? "YA" : "tidak")
              .Append("  ancang ").Append(scissorsWindup.ToString("0.00")).Append('s')
              .Append("  jeda ").Append(scissorsCooldown.ToString("0.0")).Append('s')
              .Append("  muncul ").Append((scissorsChance * 100f).ToString("0")).Append("%\n");
        }
    }

    /// <summary>Event khusus Game AI (bisa didengar DDA atau HUD).</summary>
    public static class AIEvents
    {
        /// <summary>Ngengat menggigit benang (jumlah panjang benang yang hilang).</summary>
        public static event Action<float> ThreadBitten;

        /// <summary>Gunting memutus benang saat pemain berayun (pemain terlepas dari jangkar).</summary>
        public static event Action ThreadCut;

        /// <summary>
        /// Versi berposisi dari ThreadBitten: (titik gigitan di dunia, panjang yang hilang). Dipakai efek visual
        /// benang (kilat dan semburan serat di titik gigitan) tanpa harus mengenal MothBrain.
        /// </summary>
        public static event Action<Vector3, float> ThreadBittenAt;

        /// <summary>Versi berposisi dari ThreadCut: titik potong di dunia (posisi bilah gunting).</summary>
        public static event Action<Vector3> ThreadCutAt;

        public static void RaiseThreadBitten(float amount) => ThreadBitten?.Invoke(amount);
        public static void RaiseThreadCut() => ThreadCut?.Invoke();

        /// <summary>Picu ThreadBitten lalu ThreadBittenAt (pendengar lama tetap menerima event yang sama).</summary>
        public static void RaiseThreadBitten(float amount, Vector3 at)
        {
            ThreadBitten?.Invoke(amount);
            ThreadBittenAt?.Invoke(at, amount);
        }

        /// <summary>Picu ThreadCut lalu ThreadCutAt (pendengar lama tetap menerima event yang sama).</summary>
        public static void RaiseThreadCut(Vector3 at)
        {
            ThreadCut?.Invoke();
            ThreadCutAt?.Invoke(at);
        }

        /// <summary>Pemain menjatuhkan ngengat (panjang benang yang dikembalikan).</summary>
        public static event Action<float> MothDefeated;
        public static void RaiseMothDefeated(float refund) => MothDefeated?.Invoke(refund);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            ThreadBitten = null;
            ThreadCut = null;
            ThreadBittenAt = null;
            ThreadCutAt = null;
            MothDefeated = null;
        }
    }
}
