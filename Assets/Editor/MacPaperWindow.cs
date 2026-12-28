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
        InstallIcon(contents);
        Run("/usr/bin/codesign", $"--force -s - \"{path}\"");
    }

    static void InstallIcon(string contents)
    {
        string resources = Path.Combine(contents, "Resources");
        string plist = Path.Combine(contents, "Info.plist");
        // Keep the original ICNS for older systems and command-line-tools-only builds.
        File.Copy("Tools/PlayerIcon.icns", Path.Combine(resources, "PlayerIcon.icns"), true);
        string sdk = Run("/usr/bin/xcrun", "--sdk macosx --show-sdk-version").Trim();
        if (!System.Version.TryParse(sdk, out var version) || version.Major < 26 ||
            string.IsNullOrWhiteSpace(Run("/usr/bin/xcrun", "--find actool", optional: true)))
        {
            UnityEngine.Debug.LogWarning("Icon Composer needs Xcode 26 or later. Using the supplied ICNS.");
            return;
        }

        string source = Path.GetFullPath("Assets/Mac Icon.icon");
        string name = Path.GetFileNameWithoutExtension(source);
        string temp = Path.GetFullPath(FileUtil.GetUniqueTempPathInProject());
        Directory.CreateDirectory(temp);
        try
        {
            Run("/usr/bin/xcrun", $"actool \"{source}\" --compile \"{temp}\" --platform macosx --target-device mac " +
                $"--minimum-deployment-target 12.0 --app-icon \"{name}\" --output-partial-info-plist \"{temp}/icon.plist\" " +
                "--output-format human-readable-text --warnings --errors");
            File.Copy(Path.Combine(temp, "Assets.car"), Path.Combine(resources, "Assets.car"), true);
            Run("/usr/bin/plutil", $"-replace CFBundleIconName -string \"{name}\" \"{plist}\"");
        }
        finally { Directory.Delete(temp, true); }
    }

    static string Run(string program, string args, bool optional = false)
    {
        using var process = Process.Start(new ProcessStartInfo(program, args)
            { UseShellExecute = false, RedirectStandardError = true, RedirectStandardOutput = true });
        var output = process.StandardOutput.ReadToEndAsync();
        string errors = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (optional && process.ExitCode != 0) return "";
        if (process.ExitCode != 0) throw new BuildFailedException(program + " " + errors);
        return output.GetAwaiter().GetResult();
    }
}
#endif
