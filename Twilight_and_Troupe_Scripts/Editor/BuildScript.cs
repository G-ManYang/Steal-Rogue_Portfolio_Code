using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 작성자: 김형진

public static class BuildScript
{
    public static void Build()
    {
        try
        {
            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = "build/TestBuild/Project_TT.exe",
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            DiscordBuildNotifier.NotifyBuildResult(report);

            bool success = report.summary.result == BuildResult.Succeeded;
            EditorApplication.Exit(success ? 0 : 1);
        }
        catch (Exception e)
        {
            Debug.LogError($"BuildScript.Build threw an exception: {e}");
            EditorApplication.Exit(1);
        }
    }
}
