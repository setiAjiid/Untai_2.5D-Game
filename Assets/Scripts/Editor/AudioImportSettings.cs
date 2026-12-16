using UnityEditor;
using UnityEngine;

namespace Untai.EditorTools
{
    /// <summary>
    /// Import settings audio Untai, diterapkan otomatis saat file masuk ke Resources/Untai/Audio:
    /// - Sfx: Decompress On Load (pendek, sering diputar, tanpa beban CPU dekode saat main), Vorbis 70%.
    /// - Music: Streaming (lagu panjang tidak dimuat utuh ke memori), Vorbis 70%, dimuat di latar.
    /// Loudness setiap file sudah dinormalisasi sebelum masuk proyek (docs/AUDIO_LIST.md), jadi tidak ada
    /// normalisasi Unity yang perlu dinyalakan.
    /// </summary>
    public class AudioImportSettings : AssetPostprocessor
    {
        const string Root = "Assets/Data/Resources/Untai/Audio/";

        void OnPreprocessAudio()
        {
            if (!assetPath.StartsWith(Root)) return;
            var importer = (AudioImporter)assetImporter;
            bool music = assetPath.StartsWith(Root + "Music/");

            var s = importer.defaultSampleSettings;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            s.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            s.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            s.preloadAudioData = !music;
            importer.defaultSampleSettings = s;
            importer.forceToMono = false;
            importer.loadInBackground = music;
        }
    }
}
