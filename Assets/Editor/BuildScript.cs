using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

// 빌드 메뉴: 상단 메뉴 Build > Windows (64bit)
//  - 결과물: 프로젝트 폴더/Builds/Windows/COLORS.exe  (Builds 폴더는 git에 안 올라감)
//  - 빌드 씬: Main 하나 (사망 후 재시작도 이 씬을 다시 불러옴)
//  - 개발용 MCP 도구 파일(StreamingAssets/realvirtual-MCP)은 빌드 결과물에서 지움
public static class BuildScript
{
    const string MainScene = "Assets/Scenes/Main.unity";
    const string OutputDir = "Builds/Windows";
    const string ReportFile = "Builds/build_report.txt";

    [MenuItem("Build/Windows (64bit)")]
    public static void BuildWindows()
    {
        // 빌드 씬 목록을 Main 하나로 맞춤
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(MainScene, true) };

        string exe = Path.Combine(OutputDir, PlayerSettings.productName + ".exe");
        Directory.CreateDirectory(OutputDir);

        var options = new BuildPlayerOptions
        {
            scenes = new[] { MainScene },
            locationPathName = exe,
            target = BuildTarget.StandaloneWindows64,
            targetGroup = BuildTargetGroup.Standalone,
            options = BuildOptions.None,
        };

        BuildReport report = BuildPipeline.BuildPlayer(options);
        var s = report.summary;

        if (s.result == BuildResult.Succeeded)
        {
            // 개발용 MCP 도구 파일은 게임에 필요 없으므로 결과물에서 제거
            string extra = Path.Combine(OutputDir, PlayerSettings.productName + "_Data", "StreamingAssets", "realvirtual-MCP");
            if (Directory.Exists(extra)) Directory.Delete(extra, true);
            string sa = Path.GetDirectoryName(extra);
            if (Directory.Exists(sa) && Directory.GetFileSystemEntries(sa).Length == 0) Directory.Delete(sa);
        }

        string text = $"result={s.result}\nerrors={s.totalErrors}\nwarnings={s.totalWarnings}\n" +
                      $"time={s.totalTime}\nsize={s.totalSize / (1024f * 1024f):0.0}MB\nexe={Path.GetFullPath(exe)}\n";
        foreach (var step in report.steps)
            foreach (var m in step.messages)
                if (m.type == LogType.Error || m.type == LogType.Exception)
                    text += $"ERROR [{step.name}] {m.content}\n";
        File.WriteAllText(ReportFile, text);
        Debug.Log("[Build] " + text);
    }
}
