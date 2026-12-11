using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

public static class CasinoPlayerBuild
{
    public static void Windows()
    {
        string output = Environment.GetEnvironmentVariable("CASINO_PLAYER_PATH");
        if (string.IsNullOrEmpty(output)) throw new ArgumentException("Set CASINO_PLAYER_PATH to the output executable path.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(output)));
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray(),
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.StrictMode
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Windows player build failed: " + report.summary.result);
    }
}
