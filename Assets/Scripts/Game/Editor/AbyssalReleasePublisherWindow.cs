using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace AbyssGame.Editor
{
    [Serializable]
    internal class AutoBuildRequestDto
    {
        public string requestId;
        public string outputDir;
        public string notes;
        public bool upload;
    }

    [Serializable]
    internal class AutoBuildResultDto
    {
        public string requestId;
        public bool ok;
        public string version;
        public string exePath;
        public string error;
        public string finishedAtUtc;
    }

    /// <summary>
    /// One-click Unity Editor Release Publisher + automated CLI/Editor build bridge.
    /// - Menu: Abyssal Dungeon -> Build & Publish Release (Auto-Update)
    /// - Batchmode CLI: -executeMethod AbyssGame.Editor.AbyssalReleasePublisherWindow.BuildWin64Batch
    /// - Live Editor bridge: watches Temp/AbyssalAutoBuildRequest.json so Tools/AutoBuildAndPublish.ps1
    ///   can build even while the Unity Editor GUI is open!
    /// </summary>
    [InitializeOnLoad]
    public class AbyssalReleasePublisherWindow : EditorWindow
    {
        private const string DefaultRelBuildDir = "Builds/Win64";
        private const string ExeFileName = "Abyssal_Dungeon_3D.exe";
        private const string RequestRelPath = "Library/AbyssalAutoBuildRequest.json";
        private const string ResultRelPath = "Library/AbyssalAutoBuildResult.json";
        private const string UpdaterRelPath = "Assets/Scripts/Game/Net/GameAutoUpdater.cs";

        private static double _nextPollTime;
        private static bool _autoBuildInProgress;

        private string _versionField = "";
        private string _notesField = "- Sua loi va toi uu hieu nang\n- Cap nhat noi dung moi";
        private bool _uploadToGithub = true;
        private string _statusLine = "";

        static AbyssalReleasePublisherWindow()
        {
            EditorApplication.update -= PollAutoBuildRequest;
            EditorApplication.update += PollAutoBuildRequest;
        }

        [MenuItem("Abyssal Dungeon/Build & Publish Release (Auto-Update)", false, 200)]
        public static void OpenWindow()
        {
            var win = GetWindow<AbyssalReleasePublisherWindow>("Abyssal Release Publisher");
            win.minSize = new Vector2(460f, 320f);
            win._versionField = ReadCurrentVersionFromCode();
            win.Show();
        }

        /// <summary>
        /// Headless CLI entry point:
        /// Unity.exe -batchmode -quit -projectPath ... -executeMethod AbyssGame.Editor.AbyssalReleasePublisherWindow.BuildWin64Batch
        /// </summary>
        public static void BuildWin64Batch()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outDir = Path.Combine(projectRoot, DefaultRelBuildDir);
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "-buildOutDir", StringComparison.OrdinalIgnoreCase))
                    outDir = args[i + 1];
            }

            bool ok = ExecuteWin64Build(outDir, out string exePath, out string err);
            WriteResultFile("batch", ok, exePath, err);
            if (!ok)
            {
                Debug.LogError("[AbyssalRelease] Batch build FAILED: " + err);
                EditorApplication.Exit(1);
                return;
            }

            Debug.Log("[AbyssalRelease] Batch build SUCCEEDED: " + exePath);
            EditorApplication.Exit(0);
        }

        private static void PollAutoBuildRequest()
        {
            if (_autoBuildInProgress || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;
            if (EditorApplication.timeSinceStartup < _nextPollTime)
                return;
            _nextPollTime = EditorApplication.timeSinceStartup + 0.75;

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string reqPath = Path.Combine(projectRoot, RequestRelPath);
            if (!File.Exists(reqPath)) return;

            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                return;
            }

            AutoBuildRequestDto req = null;
            try
            {
                string raw = File.ReadAllText(reqPath, Encoding.UTF8);
                req = JsonUtility.FromJson<AutoBuildRequestDto>(raw);
            }
            catch (Exception ex)
            {
                Debug.LogError("[AbyssalRelease] Failed reading auto-build request: " + ex.Message);
                return;
            }

            if (req == null) return;

            // Stage 1: Always force AssetDatabase.Refresh BEFORE building so any newly edited C# scripts
            // compile & reload the Editor domain first (prevents Editor vs Player class layout mismatch!).
            string reqKey = string.IsNullOrEmpty(req.requestId) ? "auto" : req.requestId;
            if (!string.Equals(SessionState.GetString("AbyssalAutoBuildRefreshedId", ""), reqKey, StringComparison.Ordinal))
            {
                SessionState.SetString("AbyssalAutoBuildRefreshedId", reqKey);
                Debug.Log("[AbyssalRelease] Refreshing & compiling scripts before Win64 build...");
                AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);
                _nextPollTime = EditorApplication.timeSinceStartup + 1.25;
                return;
            }

            try { File.Delete(reqPath); } catch { }
            SessionState.EraseString("AbyssalAutoBuildRefreshedId");

            _autoBuildInProgress = true;
            try
            {
                string outDir = string.IsNullOrWhiteSpace(req.outputDir)
                    ? Path.Combine(projectRoot, DefaultRelBuildDir)
                    : req.outputDir;

                Debug.Log("[AbyssalRelease] Starting automated Win64 build -> " + outDir);
                bool ok = ExecuteWin64Build(outDir, out string exePath, out string err);
                WriteResultFile(req.requestId ?? "auto", ok, exePath, err);

                if (ok)
                    Debug.Log("[AbyssalRelease] Automated Win64 build SUCCEEDED: " + exePath);
                else
                    Debug.LogError("[AbyssalRelease] Automated Win64 build FAILED: " + err);
            }
            finally
            {
                _autoBuildInProgress = false;
            }
        }

        private static bool ExecuteWin64Build(string outputDir, out string exePath, out string error)
        {
            exePath = "";
            error = "";
            try
            {
                if (string.IsNullOrWhiteSpace(outputDir))
                {
                    error = "Output directory is empty.";
                    return false;
                }

                Directory.CreateDirectory(outputDir);
                exePath = Path.Combine(outputDir, ExeFileName);

                var scenes = new List<string>();
                foreach (var s in EditorBuildSettings.scenes)
                {
                    if (s != null && s.enabled && !string.IsNullOrEmpty(s.path))
                        scenes.Add(s.path);
                }

                if (scenes.Count == 0)
                {
                    error = "No enabled scenes found in EditorBuildSettings.";
                    return false;
                }

                var opts = new BuildPlayerOptions
                {
                    scenes = scenes.ToArray(),
                    locationPathName = exePath,
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.None
                };

                BuildReport report = BuildPipeline.BuildPlayer(opts);
                if (report == null || report.summary.result != BuildResult.Succeeded)
                {
                    string resName = report != null ? report.summary.result.ToString() : "NullReport";
                    int errs = report != null ? report.summary.totalErrors : -1;
                    error = $"BuildPipeline result={resName}, errors={errs}";
                    return false;
                }

                return File.Exists(exePath);
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static void WriteResultFile(string reqId, bool ok, string exePath, string err)
        {
            try
            {
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                string resPath = Path.Combine(projectRoot, ResultRelPath);
                Directory.CreateDirectory(Path.GetDirectoryName(resPath));
                var dto = new AutoBuildResultDto
                {
                    requestId = reqId,
                    ok = ok,
                    version = ReadCurrentVersionFromCode(),
                    exePath = exePath ?? "",
                    error = err ?? "",
                    finishedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ")
                };
                File.WriteAllText(resPath, JsonUtility.ToJson(dto, true), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Debug.LogError("[AbyssalRelease] Could not write build result: " + ex.Message);
            }
        }

        private static string ReadCurrentVersionFromCode()
        {
            try
            {
                string projectRoot = Directory.GetParent(Application.dataPath).FullName;
                string csPath = Path.Combine(projectRoot, UpdaterRelPath);
                if (!File.Exists(csPath)) return GameAutoUpdater.CurrentVersion;
                string txt = File.ReadAllText(csPath, Encoding.UTF8);
                var m = Regex.Match(txt, @"CurrentVersion\s*=\s*""([^""]+)""");
                return m.Success ? m.Groups[1].Value.Trim() : GameAutoUpdater.CurrentVersion;
            }
            catch
            {
                return GameAutoUpdater.CurrentVersion;
            }
        }

        private static bool WriteCurrentVersionToCode(string newVersion)
        {
            string clean = GameAutoUpdater.CleanVersion(newVersion);
            if (string.IsNullOrWhiteSpace(clean)) return false;

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string csPath = Path.Combine(projectRoot, UpdaterRelPath);
            if (!File.Exists(csPath)) return false;

            string txt = File.ReadAllText(csPath, Encoding.UTF8);
            string updated = Regex.Replace(
                txt,
                @"CurrentVersion\s*=\s*""[^""]+""",
                $"CurrentVersion = \"{clean}\"",
                RegexOptions.None);
            if (updated == txt) return true;

            File.WriteAllText(csPath, updated, new UTF8Encoding(false));
            AssetDatabase.Refresh();
            return true;
        }

        private static string BumpPatch(string ver)
        {
            string clean = GameAutoUpdater.CleanVersion(ver);
            string[] parts = clean.Split('.');
            if (parts.Length < 3) return clean + ".1";
            if (int.TryParse(parts[2], out int patch))
                return $"{parts[0]}.{parts[1]}.{patch + 1}";
            return clean;
        }

        private void OnGUI()
        {
            if (string.IsNullOrEmpty(_versionField))
                _versionField = ReadCurrentVersionFromCode();

            GUILayout.Space(8);
            EditorGUILayout.LabelField("ABYSSAL DUNGEON 3D — AUTO BUILD & GITHUB RELEASE", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Build Win64 -> nen Abyssal_Dungeon_3D_Win64.zip + version.json (SHA-256) -> tu dong dang len GitHub Releases.\n" +
                "May ban be mo game se tu hien Popup Cap Nhat!",
                MessageType.Info);

            GUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            _versionField = EditorGUILayout.TextField("Phien ban (CurrentVersion)", _versionField);
            if (GUILayout.Button("+0.0.1", GUILayout.Width(64)))
            {
                _versionField = BumpPatch(_versionField);
                WriteCurrentVersionToCode(_versionField);
                _statusLine = "Da tang CurrentVersion -> v" + _versionField + " (cho Unity compile xong roi bam Build).";
            }
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(4);
            EditorGUILayout.LabelField("Noi dung cap nhat (Release Notes):");
            _notesField = EditorGUILayout.TextArea(_notesField, GUILayout.Height(90));

            _uploadToGithub = EditorGUILayout.ToggleLeft("Tu dong dang len GitHub Releases (gh CLI)", _uploadToGithub);

            GUILayout.Space(10);
            GUI.enabled = !EditorApplication.isCompiling && !_autoBuildInProgress;
            Color prevBg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.35f, 0.78f, 0.42f);
            if (GUILayout.Button("BUILD .EXE + DONG GOI + DANG RELEASE NGAY", GUILayout.Height(38)))
            {
                RunManualWindowPublish();
            }
            GUI.backgroundColor = prevBg;
            GUI.enabled = true;

            if (!string.IsNullOrEmpty(_statusLine))
            {
                GUILayout.Space(8);
                EditorGUILayout.HelpBox(_statusLine, MessageType.None);
            }
        }

        private void RunManualWindowPublish()
        {
            string codeVer = ReadCurrentVersionFromCode();
            string wantVer = GameAutoUpdater.CleanVersion(_versionField);
            if (!string.Equals(codeVer, wantVer, StringComparison.OrdinalIgnoreCase))
            {
                WriteCurrentVersionToCode(wantVer);
                _statusLine = $"Da luu CurrentVersion = v{wantVer}. Hay doi Unity recompile xong (2-3 giay) roi bam nut Build lan nua!";
                return;
            }

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outDir = Path.Combine(projectRoot, DefaultRelBuildDir);
            if (!ExecuteWin64Build(outDir, out string exePath, out string err))
            {
                _statusLine = "BUILD THAT BAI: " + err;
                Debug.LogError("[AbyssalRelease] " + _statusLine);
                return;
            }

            string scriptPath = Path.Combine(projectRoot, "Tools", "PublishRelease.ps1");
            string safeNotes = (_notesField ?? "").Replace("\"", "'");
            string uploadFlag = _uploadToGithub ? " -Upload" : "";
            string args = $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\" -BuildDir \"{outDir}\" -Version \"{wantVer}\" -Notes \"{safeNotes}\"{uploadFlag}";

            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = args,
                    WorkingDirectory = projectRoot,
                    UseShellExecute = true
                };
                Process.Start(psi);
                _statusLine = $"Build v{wantVer} xong! Dang chay PublishRelease.ps1 de dong goi" + (_uploadToGithub ? " & dang GitHub Releases..." : "...");
            }
            catch (Exception ex)
            {
                _statusLine = "Build xong nhung loi chay PublishRelease.ps1: " + ex.Message;
            }
        }
    }
}
