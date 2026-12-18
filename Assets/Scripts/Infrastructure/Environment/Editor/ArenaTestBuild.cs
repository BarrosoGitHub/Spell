using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class ArenaTestBuild
{
    private const BuildTarget Target = BuildTarget.StandaloneWindows64;

    [MenuItem("Tools/Build/Windows Arena Test")]
    public static void Build()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, Target))
            throw new BuildFailedException("Install Windows Build Support for this Unity editor.");

        if (!AssetDatabase.LoadAssetAtPath<SceneAsset>(NatureArenaBuilder.ScenePath))
            throw new BuildFailedException("Could not load " + NatureArenaBuilder.ScenePath);

        string directory = Path.Combine("Builds", "ArenaTest-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss"));
        Directory.CreateDirectory(directory);

        // Keep the test independent of the shared scene list and the active scene.
        var options = new BuildPlayerOptions
        {
            scenes = new[] { NatureArenaBuilder.ScenePath },
            locationPathName = Path.Combine(directory, "Spell.exe"),
            target = Target,
            options = BuildOptions.Development
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Arena build {report.summary.result} with {report.summary.totalErrors} errors.");

        Debug.Log("Windows arena test built in " + Path.GetFullPath(directory));
    }
}
