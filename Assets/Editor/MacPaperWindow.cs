#if UNITY_EDITOR_OSX
using System.Diagnostics;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Callbacks;
using UnityEngine;

static class MacPaperWindow
{
    // Start the paper with AppKit, before Unity creates its first window.
    [PostProcessBuild(500)]
    static void Build(BuildTarget target, string path)
    {
        if (target != BuildTarget.StandaloneOSX) return;
        string contents = Path.GetFullPath(Path.Combine(path, "Contents"));
        string executable = Path.Combine(contents, "MacOS", PlayerSettings.productName);
        string player = Path.Combine(contents, "Frameworks/UnityPlayer.dylib");
        string source = Path.GetFullPath("Tools/PaperWindow.mm");
        string[] architectures = Run("/usr/bin/lipo", $"-archs \"{executable}\"").Trim().Split(' ');
        string flags = string.Join(" ", System.Array.ConvertAll(architectures, arch => "-arch " + arch));
        Run("/usr/bin/xcrun", $"clang++ -std=c++17 -fobjc-arc -O2 {flags} -mmacosx-version-min=12.0 " +
            $"-framework AppKit -framework QuartzCore \"{source}\" \"{player}\" -o \"{executable}\"");
        var paper = WindowPaper.Create(AssetDatabase.LoadAssetAtPath<Shader>("Assets/Resources/PauseDrawing.shader"));
        try { File.WriteAllBytes(Path.Combine(contents, "Resources/WindowPaper.png"), paper.EncodeToPNG()); }
        finally { Object.DestroyImmediate(paper); }
        Run("/usr/bin/codesign", $"--force -s - \"{path}\"");
    }

    static string Run(string program, string args)
    {
        using var process = Process.Start(new ProcessStartInfo(program, args)
            { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true });
        string output = process.StandardOutput.ReadToEnd();
        string errors = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0) throw new BuildFailedException(program + " " + errors);
        return output;
    }
}
#endif
