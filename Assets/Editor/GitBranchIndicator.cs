using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MiniJam.Editor
{
    [InitializeOnLoad]
    public static class GitBranchIndicator
    {
        private static string _cachedBranch = "unknown";

        static GitBranchIndicator()
        {
            RefreshBranch();
            EditorApplication.updateMainWindowTitle += OnUpdateMainWindowTitle;
            EditorApplication.focusChanged += OnFocusChanged;
            EditorApplication.delayCall += EditorApplication.UpdateMainWindowTitle;
        }

        private static void OnFocusChanged(bool hasFocus)
        {
            if (!hasFocus)
                return;

            string previous = _cachedBranch;
            RefreshBranch();
            if (previous != _cachedBranch)
            {
                EditorApplication.UpdateMainWindowTitle();
            }
        }

        private static void OnUpdateMainWindowTitle(ApplicationTitleDescriptor desc)
        {
            if (string.IsNullOrEmpty(_cachedBranch))
                return;

            string prefix = $"[Git: {_cachedBranch}] ";
            if (!desc.title.StartsWith(prefix, StringComparison.Ordinal))
            {
                desc.title = prefix + desc.title;
            }
        }

        [MenuItem("Tools/Git/Aktif Branch'i Göster")]
        public static void ShowCurrentBranch()
        {
            RefreshBranch();
            EditorApplication.UpdateMainWindowTitle();
            EditorUtility.DisplayDialog(
                "Git Branch Bilgisi",
                $"Aktif Git branch: {_cachedBranch}",
                "Tamam");
            Debug.Log($"[GitBranchIndicator] Aktif branch: {_cachedBranch}");
        }

        private static void RefreshBranch()
        {
            try
            {
                string projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
                if (string.IsNullOrEmpty(projectRoot))
                {
                    _cachedBranch = "unknown";
                    return;
                }

                string headPath = FindGitHead(projectRoot);
                if (string.IsNullOrEmpty(headPath) || !File.Exists(headPath))
                {
                    _cachedBranch = "no-git";
                    return;
                }

                string content = File.ReadAllText(headPath).Trim();
                const string refPrefix = "ref: refs/heads/";
                if (content.StartsWith(refPrefix, StringComparison.Ordinal))
                {
                    _cachedBranch = content.Substring(refPrefix.Length);
                }
                else if (content.Length >= 7)
                {
                    _cachedBranch = content.Substring(0, 7);
                }
                else
                {
                    _cachedBranch = content;
                }
            }
            catch (Exception)
            {
                _cachedBranch = "unknown";
            }
        }

        private static string FindGitHead(string startDir)
        {
            DirectoryInfo dir = new DirectoryInfo(startDir);
            while (dir != null)
            {
                string gitPath = Path.Combine(dir.FullName, ".git");
                if (Directory.Exists(gitPath))
                {
                    return Path.Combine(gitPath, "HEAD");
                }
                if (File.Exists(gitPath))
                {
                    string gitFile = File.ReadAllText(gitPath).Trim();
                    const string gitDirPrefix = "gitdir:";
                    if (gitFile.StartsWith(gitDirPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        string relative = gitFile.Substring(gitDirPrefix.Length).Trim();
                        string resolved = Path.IsPathRooted(relative)
                            ? relative
                            : Path.GetFullPath(Path.Combine(dir.FullName, relative));
                        return Path.Combine(resolved, "HEAD");
                    }
                }
                dir = dir.Parent;
            }
            return null;
        }
    }
}
