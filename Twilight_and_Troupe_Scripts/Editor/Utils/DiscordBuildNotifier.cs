using UnityEngine;
using UnityEditor;
using UnityEditor.Build.Reporting;
using System;
using System.Net.Http;
using System.Text;
using System.Diagnostics;
using System.Linq;

// 작성자: 김형진

// 로컬 Build Settings 창 빌드와 원격(batchmode) 빌드 양쪽에서
// 빌드 성공/실패 여부와 상관없이 Discord로 알림을 보내는 스크립트예요.
[InitializeOnLoad]
public class DiscordBuildNotifier
{
    // 웹훅 URL은 하드코딩하지 않고 환경변수로 받습니다.
    // 로컬: 시스템/사용자 환경변수로 설정, CI: 워크플로에서 secrets.DISCORD_BUILD_WEBHOOK을 주입.
    private static string WebhookUrl => Environment.GetEnvironmentVariable("DISCORD_BUILD_WEBHOOK");

    // 에러 로그 몇 줄까지 메시지에 포함할지
    private const int MaxErrorLines = 5;

    static DiscordBuildNotifier()
    {
        BuildPlayerWindow.RegisterBuildPlayerHandler(OnBuildPlayer);
    }

    private static void OnBuildPlayer(BuildPlayerOptions options)
    {
        BuildReport report = BuildPipeline.BuildPlayer(options);
        NotifyBuildResult(report);
    }

    // 원격(batchmode) 빌드에서는 BuildPlayerWindow를 거치지 않으므로
    // BuildScript가 빌드 직후 이 메서드를 직접 호출합니다.
    public static void NotifyBuildResult(BuildReport report)
    {
        if (string.IsNullOrEmpty(WebhookUrl))
        {
            UnityEngine.Debug.LogWarning("DISCORD_BUILD_WEBHOOK 환경변수가 없어 Discord 알림을 건너뜁니다.");
            return;
        }

        var summary = report.summary;
        bool success = summary.result == BuildResult.Succeeded;

        string builder = GetGitConfigValue("user.name");
        string branch = GetGitBranchName();
        string version = PlayerSettings.bundleVersion;
        string errorLog = success ? "" : BuildErrorLog(report);

        SendNotification(summary, builder, branch, version, success, errorLog);
    }

    // 빌드 리포트에서 에러/예외 메시지만 뽑아서 최대 MaxErrorLines줄까지 정리
    private static string BuildErrorLog(BuildReport report)
    {
        var errorMessages = report.steps
            .SelectMany(step => step.messages)
            .Where(m => m.type == LogType.Error || m.type == LogType.Exception)
            .Select(m => m.content)
            .Take(MaxErrorLines)
            .ToList();

        if (errorMessages.Count == 0)
            return "(구체적인 에러 메시지를 찾지 못했어요. 콘솔 로그를 직접 확인하세요.)";

        return string.Join("\n", errorMessages.Select(e => "- " + e.Trim()));
    }

    private static string GetGitConfigValue(string key) => RunGitCommand($"config {key}");

    private static string GetGitBranchName()
    {
        string result = RunGitCommand("rev-parse --abbrev-ref HEAD");
        return string.IsNullOrEmpty(result) ? "Unknown" : result;
    }

    private static string RunGitCommand(string arguments)
    {
        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = "git",
                Arguments = arguments,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = System.IO.Directory.GetParent(Application.dataPath).FullName
            };

            using (var process = Process.Start(psi))
            {
                string output = process.StandardOutput.ReadToEnd().Trim();
                process.WaitForExit();
                return string.IsNullOrEmpty(output) ? "Unknown" : output;
            }
        }
        catch
        {
            return "Unknown";
        }
    }

    // GitHub Actions가 잡마다 자동으로 심어주는 환경변수로 이 실행의 Actions 링크를 만듭니다.
    // 로컬 빌드에서는 값이 없어서 그냥 링크 줄이 빠집니다.
    private static string BuildActionsRunUrl()
    {
        string server = Environment.GetEnvironmentVariable("GITHUB_SERVER_URL");
        string repo = Environment.GetEnvironmentVariable("GITHUB_REPOSITORY");
        string runId = Environment.GetEnvironmentVariable("GITHUB_RUN_ID");

        if (string.IsNullOrEmpty(server) || string.IsNullOrEmpty(repo) || string.IsNullOrEmpty(runId))
            return null;

        return $"{server}/{repo}/actions/runs/{runId}";
    }

    private static async void SendNotification(BuildSummary summary, string builder, string branch, string version, bool success, string errorLog)
    {
        string statusEmoji = success ? "✅" : "❌";
        string statusText = success ? "빌드 성공" : "빌드 실패";

        var sb = new StringBuilder();
        sb.AppendLine($"{statusEmoji} **{statusText}** ({summary.platform})");
        sb.AppendLine($"버전: `{version}`");
        sb.AppendLine($"브랜치: `{branch}`");
        sb.AppendLine($"작업자: {builder}");
        sb.AppendLine($"소요 시간: {summary.totalTime.TotalMinutes:F1}분");
        sb.AppendLine($"에러: {summary.totalErrors} / 경고: {summary.totalWarnings}");
        sb.AppendLine($"경로: `{summary.outputPath}`");
        sb.AppendLine($"시간: {System.DateTime.Now:yyyy-MM-dd HH:mm}");

        string runUrl = BuildActionsRunUrl();
        if (!string.IsNullOrEmpty(runUrl))
        {
            sb.AppendLine($"로그: {runUrl}");
        }

        if (!success)
        {
            sb.AppendLine();
            sb.AppendLine($"**에러 로그 (최대 {MaxErrorLines}줄)**");
            sb.Append(errorLog);
        }

        string message = sb.ToString();

        // Discord 메시지 2000자 제한 대응
        if (message.Length > 1900)
        {
            message = message.Substring(0, 1900) + "\n...(길이 제한으로 생략)";
        }

        string json = $"{{\"content\": \"{EscapeJson(message)}\"}}";

        using (var client = new HttpClient())
        {
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            await client.PostAsync(WebhookUrl, content);
        }
    }

    private static string EscapeJson(string text)
    {
        return text
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\r", "")
            .Replace("\n", "\\n");
    }
}
