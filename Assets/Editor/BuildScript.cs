using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BuildScript
{
    [MenuItem("ChristmasTree/Build for Windows")]
    public static void BuildWindows() { Build("Build/ChristmasTree.exe", BuildOptions.None); }

    /// <summary>Has the debug keys and the screenshot tour.</summary>
    public static void BuildDevelopment() { BuildForTests("Build/Dev/ChristmasTree.exe", BuildOptions.Development); }

    /// <summary>For pictures and videos: the tools of the development build, without the words "Development Build" in the corner.</summary>
    public static void BuildFilm() { BuildForTests("Build/Film/ChristmasTree.exe", BuildOptions.None, "SNOW_FILM"); }

    static void BuildForTests(string path, BuildOptions options, params string[] defines)
    {
        // Players run one copy, so that two cannot write the same save. Tests run several, each with a save of its own.
        PlayerSettings.forceSingleInstance = false;
        try { Build(path, options, defines); }
        finally { PlayerSettings.forceSingleInstance = true; AssetDatabase.SaveAssets(); }
    }

    static void Build(string path, BuildOptions options, params string[] defines)
    {
        BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Village.unity" },
            locationPathName = path,
            target = BuildTarget.StandaloneWindows64,
            options = options,
            extraScriptingDefines = defines
        });
        Debug.Log("Build " + report.summary.result + ", " + report.summary.totalErrors + " errors");
        // A failed build does not throw, so the exit code has to say it.
        if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    public static void SetupAndBuildDevelopment()
    {
        ProjectSetup.Run();
        BuildDevelopment();
    }
}
