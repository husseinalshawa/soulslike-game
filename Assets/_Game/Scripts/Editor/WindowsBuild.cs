using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace SoulsGame.EditorTools
{
    // نسخة ويندوز تفتح بضغطتين — تُكتب خارج Assets وخارج git (Builds/).
    // سطر الأوامر: Unity -batchmode -quit -executeMethod SoulsGame.EditorTools.WindowsBuild.Build
    public static class WindowsBuild
    {
        public const string Folder = "Builds/SoulGame";
        private const string ArenaScene = "Assets/_Game/Scenes/Arena.unity";

        [MenuItem("Tools/SoulsGame/8 - Build Windows Game")]
        public static void Build()
        {
            Directory.CreateDirectory(Folder);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Game/Art/Icon/SoulGameIcon.png");
            var target = UnityEditor.Build.NamedBuildTarget.Standalone;
            int sizes = PlayerSettings.GetIconSizes(target, IconKind.Application).Length;
            PlayerSettings.SetIcons(target, Enumerable.Repeat(icon, sizes).ToArray(), IconKind.Application);
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ArenaScene },
                locationPathName = Folder + "/SoulGame.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC
            });
            var s = report.summary;
            Debug.Log($"[WindowsBuild] {s.result} {s.totalSize / 1048576} MB in {s.totalTime.TotalSeconds:0}s errors {s.totalErrors} warnings {s.totalWarnings}");
            if (Application.isBatchMode && System.Environment.CommandLine.Contains("-executeMethod"))
                EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
