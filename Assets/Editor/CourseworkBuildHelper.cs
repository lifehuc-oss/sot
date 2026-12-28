#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class CourseworkBuildHelper
{
    public const BuildOptions ReleaseCompressionFlags = BuildOptions.CompressWithLz4HC;

    [MenuItem("Tools/Coursework/Build Release (LZ4HC)")]
    public static void BuildOptimizedRelease()
    {
        BuildPlayerOptions opts = new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/Level1_Telegraph.unity" },
            locationPathName = "Builds/After_Release/ShadowsOfTerminus.exe",
            target = BuildTarget.StandaloneWindows64,
            options = ReleaseCompressionFlags
        };

        BuildReport report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("After_Release (LZ4HC) build result: " + report.summary.result);
    }
}
#endif
