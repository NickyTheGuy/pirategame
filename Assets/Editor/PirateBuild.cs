using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

public static class PirateBuild
{
    [MenuItem("Pirate Game/Build/Island Walk")]
    public static void WalkClient() => Build(BuildTarget.StandaloneWindows64, false, "IslandWalk/PirateGame.exe");

    public static void SurveyClient() => Build(BuildTarget.StandaloneWindows64, false, "Survey/PirateGame.exe");

    [MenuItem("Pirate Game/Build/Windows Client")]
    public static void Client() => Build(BuildTarget.StandaloneWindows64, false, "Client/PirateGame.exe");

    [MenuItem("Pirate Game/Build/macOS Client")]
    public static void MacClient() => Build(BuildTarget.StandaloneOSX, false, "Mac/Pirate Game.app");

    [MenuItem("Pirate Game/Build/Windows Server")]
    public static void Server() => Build(BuildTarget.StandaloneWindows64, true, "Server/PirateServer.exe");

    [MenuItem("Pirate Game/Build/Linux Server")]
    public static void LinuxServer() => Build(BuildTarget.StandaloneLinux64, true, "LinuxServer/PirateServer.x86_64");

    static void Build(BuildTarget target, bool server, string path)
    {
        if (target != BuildTarget.StandaloneWindows64)
        {
            BuildPlayer(target, server, path);
            return;
        }

        // Unity shares the Standalone icon slots across desktop platforms.
        // Override them only while producing a Windows executable.
        var platform = NamedBuildTarget.Standalone;
        var previous = PlayerSettings.GetIcons(platform, IconKind.Application);
        try
        {
            SetWindowsIcon();
            BuildPlayer(target, server, path);
        }
        finally
        {
            PlayerSettings.SetIcons(platform, previous, IconKind.Application);
        }
    }

    static void SetWindowsIcon()
    {
        var compass = AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>("Assets/Windows Icon.png");
        if (!compass) throw new BuildFailedException("Missing Windows compass icon.");
        var platform = NamedBuildTarget.Standalone;
        var sizes = PlayerSettings.GetIconSizes(platform, IconKind.Application);
        PlayerSettings.SetIcons(platform, System.Array.ConvertAll(sizes, _ => compass), IconKind.Application);
    }

    static void BuildPlayer(BuildTarget target, bool server, string path)
    {
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = EditorBuildSettingsScene.GetActiveSceneList(EditorBuildSettings.scenes),
            target = target,
            subtarget = (int)(server ? StandaloneBuildSubtarget.Server : StandaloneBuildSubtarget.Player),
            locationPathName = "Builds/" + path
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Build failed for {path}: {report.summary.result}");
    }
}
