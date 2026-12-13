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

        /// <summary>Tüm meyveleri tek bir resimde Logs/meyveler.png olarak kaydeder (görsel kontrol için).</summary>
        [MenuItem("Işık Kavanozları/Meyve sayfasını kaydet")]
        public static void ExportFruitSheet()
        {
            int n = IsikKavanozlari.Game.Palette.Bugs.Length, cell = 112;
            var sheet = new Texture2D(cell * 5, cell * 2, TextureFormat.RGBA32, false);
            var white = new Color[cell * 5 * cell * 2];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            sheet.SetPixels(white);
            for (int i = 0; i < n; i++)
            {
                var tex = IsikKavanozlari.Game.ProceduralArt.Fruit(i).texture;
                var px = tex.GetPixels();
                int ox = (i % 5) * cell, oy = (1 - i / 5) * cell;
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
