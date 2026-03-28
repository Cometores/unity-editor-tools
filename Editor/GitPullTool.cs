using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Process = System.Diagnostics.Process;
using ProcessStartInfo = System.Diagnostics.ProcessStartInfo;

namespace Cometores.EditorTools
{
    public static class GitPullTool
    {
        [MenuItem("Tools/Cometores/Git Hard Pull", priority = 2000)]
        public static void PullProject()
        {
            bool confirm = EditorUtility.DisplayDialog(
                "Hard Pull Project",
                "This operation will perform a destructive git sync:\n\n" +
                "- Remove all local changes (modified, staged, and untracked files)\n" +
                "- Reset the current branch to origin/<current-branch>\n\n" +
                "Do you want to continue?",
                "Yes, hard pull",
                "Cancel");

            if (!confirm)
                return;

            try
            {
                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                string gitDirectory = Path.Combine(projectRoot, ".git");

                if (!Directory.Exists(gitDirectory))
                {
                    EditorUtility.DisplayDialog(
                        "Git Repository Not Found",
                        "The .git folder was not found in the project root.\n" +
                        "Make sure the Unity project is located at the root of a Git repository.",
                        "OK");
                    return;
                }

                if (!RunGitCommand("git --version", projectRoot, out string gitVersionOutput, out string gitVersionError))
                {
                    EditorUtility.DisplayDialog(
                        "Git Error",
                        "Failed to execute 'git --version'.\n" +
                        "Make sure Git is installed and available in PATH.\n\n" +
                        gitVersionError,
                        "OK");
                    return;
                }

                Debug.Log($"[GitPullTool] Git detected: {gitVersionOutput.Trim()}");

                LogStep("git fetch --all");
                if (!RunGitCommand("git fetch --all", projectRoot, out _, out string fetchError))
                    throw new InvalidOperationException("git fetch --all failed:\n" + fetchError);

                LogStep("git rev-parse --abbrev-ref HEAD");
                if (!RunGitCommand("git rev-parse --abbrev-ref HEAD", projectRoot, out string branchName, out string branchError))
                    throw new InvalidOperationException("Failed to determine the current branch:\n" + branchError);

                branchName = branchName.Trim();
                if (string.IsNullOrWhiteSpace(branchName))
                    throw new InvalidOperationException("Git returned an empty branch name.");

                Debug.Log($"[GitPullTool] Current branch: {branchName}");

                LogStep($"git reset --hard origin/{branchName}");
                if (!RunGitCommand($"git reset --hard origin/{branchName}", projectRoot, out _, out string resetError))
                    throw new InvalidOperationException("git reset --hard origin/<branch> failed:\n" + resetError);

                LogStep("git clean -fd");
                if (!RunGitCommand("git clean -fd", projectRoot, out _, out string cleanError))
                    throw new InvalidOperationException("git clean -fd failed:\n" + cleanError);

                Debug.Log($"[GitPullTool] Project successfully synced with origin/{branchName}.");

                EditorUtility.DisplayDialog(
                    "Completed",
                    $"The project was successfully synced with origin/{branchName}.\nAll local changes were removed.",
                    "OK");
            }
            catch (Exception exception)
            {
                Debug.LogError("[GitPullTool] Error: " + exception);

                EditorUtility.DisplayDialog(
                    "Operation Failed",
                    "An error occurred while performing the hard pull:\n\n" + exception.Message,
                    "OK");
            }
        }

        private static bool RunGitCommand(string command, string workingDirectory, out string standardOutput, out string standardError)
        {
            using var process = new Process();
            process.StartInfo = new ProcessStartInfo
            {
                FileName = GetShell(),
                Arguments = GetShellArguments(command),
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            process.Start();

            standardOutput = process.StandardOutput.ReadToEnd();
            standardError = process.StandardError.ReadToEnd();

            process.WaitForExit();

            if (!string.IsNullOrWhiteSpace(standardOutput))
                Debug.Log("[GitPullTool][OUT] " + standardOutput);

            if (!string.IsNullOrWhiteSpace(standardError))
                Debug.LogWarning("[GitPullTool][ERR] " + standardError);

            return process.ExitCode == 0;
        }

        private static string GetShell()
        {
#if UNITY_EDITOR_WIN
            return "cmd.exe";
#else
            return "/bin/bash";
#endif
        }

        private static string GetShellArguments(string command)
        {
#if UNITY_EDITOR_WIN
            return "/C " + command;
#else
            return "-lc \"" + command.Replace("\"", "\\\"") + "\"";
#endif
        }

        private static void LogStep(string step)
        {
            Debug.Log($"[GitPullTool] >>> {step}");
        }
    }
}