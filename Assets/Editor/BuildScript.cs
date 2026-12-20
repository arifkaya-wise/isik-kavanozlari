// Komut satırından derleme: Unity.exe -batchmode -quit -projectPath . -executeMethod IsikKavanozlari.EditorTools.BuildScript.BuildWindows
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IsikKavanozlari.EditorTools
{
    public static class BuildScript
    {
        const string ScenePath = "Assets/Scenes/Main.unity";

        // Oyun kendini GameBootstrap ile kurar; derleme için yalnızca boş bir sahne gerekir.
        static void EnsureScene()
        {
            if (File.Exists(ScenePath)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
        }

        /// <summary>Üç mevsimin tüm meyvelerini tek bir resimde Logs/meyveler.png olarak kaydeder (satırlar: yaz, sonbahar, kış).</summary>
        [MenuItem("Işık Kavanozları/Meyve sayfasını kaydet")]
        public static void ExportFruitSheet()
        {
            int n = IsikKavanozlari.Game.Palette.Bugs.Length, cell = 112;
            const int rows = 3;
            var sheet = new Texture2D(cell * n, cell * rows, TextureFormat.RGBA32, false);
            var white = new Color[cell * n * cell * rows];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            sheet.SetPixels(white);
            for (int k = 0; k < n * rows; k++)
            {
                int i = k % n, season = k / n;
                var tex = IsikKavanozlari.Game.ProceduralArt.Fruit(i, (IsikKavanozlari.Game.Season)season).texture;
                var px = tex.GetPixels();
                int ox = i * cell, oy = (rows - 1 - season) * cell;
                for (int y = 0; y < cell; y++)
                    for (int x = 0; x < cell; x++)
                    {
                        var s = px[y * cell + x];
                        sheet.SetPixel(ox + x, oy + y, Color.Lerp(Color.white, new Color(s.r, s.g, s.b), s.a));
                    }
            }
            sheet.Apply();
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/meyveler.png", sheet.EncodeToPNG());
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        /// <summary>Meyve ve kapak seslerini Logs/sesler klasörüne WAV olarak kaydeder (dinleyip kontrol için).</summary>
        [MenuItem("Işık Kavanozları/Sesleri kaydet")]
        public static void ExportSounds()
        {
            var type = typeof(IsikKavanozlari.Game.SoundSynth);
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var lidM = type.GetMethod("LidClose", F);
            var freqs = (float[])type.GetField("Pentatonic", F).GetValue(null);
            string[] makers = { "FruitSound", "AutumnFruitSound", "WinterFruitSound" };
            string[] seasonNames = { "yaz", "sonbahar", "kis" };
            Directory.CreateDirectory("Logs/sesler");
            for (int season = 0; season < makers.Length; season++)
            {
                var fruit = type.GetMethod(makers[season], F);
                for (int i = 0; i < freqs.Length; i++)
                {
                    var clip = (AudioClip)fruit.Invoke(null, new object[] { i, freqs[i] });
                    string name = IsikKavanozlari.Game.ProceduralArt.SeasonFruitNames[season, i];
                    SaveWav(clip, $"Logs/sesler/{seasonNames[season]}_{i}_{name}.wav");
                }
                SaveWav((AudioClip)lidM.Invoke(null, new object[] { season }), $"Logs/sesler/{seasonNames[season]}_kapak.wav");
            }
            SaveWav((AudioClip)type.GetMethod("Music", F).Invoke(null, null), "Logs/sesler/muzik.wav");
            SaveWav((AudioClip)type.GetMethod("Fanfare", F).Invoke(null, null), "Logs/sesler/bolum_bitti.wav");
            SaveWav((AudioClip)type.GetMethod("Opening", F).Invoke(null, null), "Logs/sesler/bolum_acildi.wav");
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        static void SaveWav(AudioClip clip, string path)
        {
            var data = new float[clip.samples];
            clip.GetData(data, 0);
            float peak = 0f;
            foreach (var s in data) peak = Mathf.Max(peak, Mathf.Abs(s));
            Debug.Log($"SES {Path.GetFileName(path)} peak={peak:F3}");
            using (var w = new BinaryWriter(File.Create(path)))
            {
                int bytes = data.Length * 2;
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
                w.Write(clip.frequency); w.Write(clip.frequency * 2); w.Write((short)2); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
                foreach (var s in data) w.Write((short)(Mathf.Clamp(s, -1f, 1f) * 32767));
            }
        }

        /// <summary>Bulut dokularını Logs/bulut{n}.png olarak kaydeder (görsel kontrol için).</summary>
        [MenuItem("Işık Kavanozları/Bulutları kaydet")]
        public static void ExportClouds()
        {
            var type = typeof(IsikKavanozlari.Game.SummerBackdrop);
            const System.Reflection.BindingFlags F = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static;
            var m = type.GetMethod("CloudPixels", F);
            Directory.CreateDirectory("Logs");
            for (int s = 1; s <= 3; s++)
            {
                var p = m.Invoke(null, new object[] { s });
                var pt = p.GetType();
                var px = (Color[])pt.GetField("Pixels").GetValue(p);
                int w = (int)pt.GetField("W").GetValue(p), h = (int)pt.GetField("H").GetValue(p);
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                var sky = new Color(0.45f, 0.70f, 0.95f);
                var o = new Color[px.Length];
                for (int i = 0; i < px.Length; i++) o[i] = Color.Lerp(sky, new Color(px[i].r, px[i].g, px[i].b), px[i].a);
                tex.SetPixels(o);
                tex.Apply();
                File.WriteAllBytes($"Logs/bulut{s}.png", tex.EncodeToPNG());
            }
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        // Geçici test paket adı. Yayından önce kalıcı ad seçilince değiştirilecek.
        const string AndroidTestId = "com.arifkaya.isikkavanozlari.test";

        /// <summary>Telefona elle kurmak için Builds/Android/IsikKavanozlari.apk üretir (Unity'nin hata ayıklama anahtarıyla imzalı).</summary>
        [MenuItem("Işık Kavanozları/Android için derle (APK)")]
        public static void BuildAndroid()
        {
            EnsureScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "Işık Kavanozları";
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, AndroidTestId);
            PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)36;
            // Oyun dikey tasarlandı: telefon yatırılınca dönmesin
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            EditorUserBuildSettings.buildAppBundle = false;

            Directory.CreateDirectory("Builds/Android");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Android/IsikKavanozlari.apk",
                target = BuildTarget.Android,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }

        [MenuItem("Işık Kavanozları/Windows için derle")]
        public static void BuildWindows()
        {
            EnsureScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            PlayerSettings.productName = "Işık Kavanozları";
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = "Builds/Windows/IsikKavanozlari.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log("BUILD RESULT: " + report.summary.result + " size=" + report.summary.totalSize);
            if (Application.isBatchMode)
                EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
