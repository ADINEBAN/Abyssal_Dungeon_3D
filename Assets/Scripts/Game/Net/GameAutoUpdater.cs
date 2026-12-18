using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace AbyssGame
{
    [Serializable]
    public class RemoteVersionManifest
    {
        public string version;
        public string url;
        public string sha256;
        public string notes;
        public long sizeBytes;
        public bool mandatory;
        public string releasedAt;
    }

    [Serializable]
    internal class GitHubReleaseAssetDto
    {
        public string name;
        public string browser_download_url;
        public long size;
    }

    [Serializable]
    internal class GitHubReleaseDto
    {
        public string tag_name;
        public string body;
        public string html_url;
        public GitHubReleaseAssetDto[] assets;
    }

    public class UpdateCheckResult
    {
        public bool CheckedOk;
        public bool HasUpdate;
        public string CurrentVersion;
        public string LatestVersion;
        public string DownloadUrl;
        public string Sha256;
        public string ReleaseNotes;
        public long SizeBytes;
        public bool Mandatory;
        public string Error;
    }

    /// <summary>
    /// Built-in In-Game Auto-Updater for Abyssal Dungeon 3D (Windows Standalone + Editor-safe test mode).
    /// Checks GitHub Releases (static version.json first for zero rate-limits, falling back to Releases API),
    /// streams the patch zip to %TEMP% with progress reporting, verifies SHA-256, and applies/relaunches cleanly.
    /// </summary>
    public class GameAutoUpdater : MonoBehaviour
    {
        public const string CurrentVersion = "1.0.4";
        public const string RepoOwner = "ADINEBAN";
        public const string RepoName = "Abyssal_Dungeon_3D";
        public const string ManifestUrl = "https://github.com/ADINEBAN/Abyssal_Dungeon_3D/releases/latest/download/version.json";
        public const string ReleasesApiUrl = "https://api.github.com/repos/ADINEBAN/Abyssal_Dungeon_3D/releases/latest";
        public const string ReleasesPageUrl = "https://github.com/ADINEBAN/Abyssal_Dungeon_3D/releases/latest";

        private static GameAutoUpdater _inst;
        public static GameAutoUpdater I
        {
            get
            {
                if (_inst == null)
                {
                    _inst = FindObjectOfType<GameAutoUpdater>();
                    if (_inst == null)
                    {
                        var go = new GameObject("[GameAutoUpdater]");
                        DontDestroyOnLoad(go);
                        _inst = go.AddComponent<GameAutoUpdater>();
                    }
                }
                return _inst;
            }
        }

        public UpdateCheckResult LastResult { get; private set; }
        public bool IsChecking { get; private set; }
        public bool IsDownloading { get; private set; }
        public bool AutoPopupShownThisSession { get; set; }

        public event Action<UpdateCheckResult> OnCheckCompleted;
        public event Action<float, string> OnDownloadProgress;
        public event Action<bool, string> OnDownloadFinished;

        private CancellationTokenSource _downloadCts;
        private bool _cancelRequested;

        private void Awake()
        {
            if (_inst != null && _inst != this) { Destroy(gameObject); return; }
            _inst = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (_inst == this) CancelDownload();
        }

        public static string CleanVersion(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return "";
            string s = raw.Trim();
            if (s.StartsWith("v", StringComparison.OrdinalIgnoreCase))
                s = s.Substring(1).Trim();
            return s;
        }

        public static int CompareVersions(string a, string b)
        {
            string ca = CleanVersion(a);
            string cb = CleanVersion(b);
            if (string.Equals(ca, cb, StringComparison.OrdinalIgnoreCase)) return 0;
            if (string.IsNullOrEmpty(ca)) return -1;
            if (string.IsNullOrEmpty(cb)) return 1;

            string[] pa = ca.Split('.');
            string[] pb = cb.Split('.');
            int len = Mathf.Max(pa.Length, pb.Length);
            for (int i = 0; i < len; i++)
            {
                int va = ParseVerSegment(i < pa.Length ? pa[i] : "0");
                int vb = ParseVerSegment(i < pb.Length ? pb[i] : "0");
                if (va != vb) return va.CompareTo(vb);
            }
            return string.Compare(ca, cb, StringComparison.OrdinalIgnoreCase);
        }

        private static int ParseVerSegment(string seg)
        {
            if (string.IsNullOrEmpty(seg)) return 0;
            int dash = seg.IndexOf('-');
            if (dash >= 0) seg = seg.Substring(0, dash);
            return int.TryParse(seg.Trim(), out int n) ? n : 0;
        }

        public static bool IsNewerVersion(string remote, string local)
        {
            return !string.IsNullOrWhiteSpace(remote) && CompareVersions(remote, local) > 0;
        }

        public void CheckForUpdate(bool force = false, Action<UpdateCheckResult> callback = null)
        {
            if (!force && LastResult != null && LastResult.CheckedOk)
            {
                callback?.Invoke(LastResult);
                return;
            }
            if (IsChecking)
            {
                if (callback != null)
                {
                    Action<UpdateCheckResult> once = null;
                    once = res => { OnCheckCompleted -= once; callback(res); };
                    OnCheckCompleted += once;
                }
                return;
            }
            StartCoroutine(CheckForUpdateRoutine(callback));
        }

        private IEnumerator CheckForUpdateRoutine(Action<UpdateCheckResult> callback)
        {
            IsChecking = true;
            UpdateCheckResult result = new UpdateCheckResult
            {
                CheckedOk = false,
                HasUpdate = false,
                CurrentVersion = CurrentVersion,
                LatestVersion = CurrentVersion
            };

            // 1. Primary path: static version.json hosted on GitHub Releases (no API rate limit)
            bool parsedManifest = false;
            string cacheBust = ManifestUrl + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            using (var req = UnityWebRequest.Get(cacheBust))
            {
                req.timeout = 8;
                req.SetRequestHeader("User-Agent", "AbyssalDungeon-Updater/" + CurrentVersion);
                yield return req.SendWebRequest();

                if (req.result == UnityWebRequest.Result.Success && !string.IsNullOrWhiteSpace(req.downloadHandler.text))
                {
                    try
                    {
                        var mf = JsonUtility.FromJson<RemoteVersionManifest>(req.downloadHandler.text);
                        if (mf != null && !string.IsNullOrWhiteSpace(mf.version))
                        {
                            string latest = CleanVersion(mf.version);
                            result.CheckedOk = true;
                            result.LatestVersion = latest;
                            result.DownloadUrl = string.IsNullOrWhiteSpace(mf.url) ? ReleasesPageUrl : mf.url.Trim();
                            result.Sha256 = (mf.sha256 ?? "").Trim();
                            result.ReleaseNotes = string.IsNullOrWhiteSpace(mf.notes)
                                ? "Bản cập nhật mới cho Abyssal Dungeon 3D."
                                : mf.notes.Trim();
                            result.SizeBytes = mf.sizeBytes;
                            result.Mandatory = mf.mandatory;
                            result.HasUpdate = IsNewerVersion(latest, CurrentVersion);
                            parsedManifest = true;
                        }
                    }
                    catch { }
                }
            }

            // 2. Fallback path: GitHub Releases API (supports manually uploaded .zip without version.json)
            if (!parsedManifest)
            {
                using (var apiReq = UnityWebRequest.Get(ReleasesApiUrl))
                {
                    apiReq.timeout = 8;
                    apiReq.SetRequestHeader("User-Agent", "AbyssalDungeon-Updater/" + CurrentVersion);
                    apiReq.SetRequestHeader("Accept", "application/vnd.github+json");
                    yield return apiReq.SendWebRequest();

                    if (apiReq.result == UnityWebRequest.Result.Success && !string.IsNullOrWhiteSpace(apiReq.downloadHandler.text))
                    {
                        try
                        {
                            var dto = JsonUtility.FromJson<GitHubReleaseDto>(apiReq.downloadHandler.text);
                            if (dto != null && !string.IsNullOrWhiteSpace(dto.tag_name))
                            {
                                string latest = CleanVersion(dto.tag_name);
                                string zipUrl = null;
                                long zipSize = 0;
                                if (dto.assets != null)
                                {
                                    for (int i = 0; i < dto.assets.Length; i++)
                                    {
                                        var a = dto.assets[i];
                                        if (a != null && !string.IsNullOrEmpty(a.browser_download_url) &&
                                            a.name != null && a.name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                                        {
                                            zipUrl = a.browser_download_url;
                                            zipSize = a.size;
                                            break;
                                        }
                                    }
                                }

                                result.CheckedOk = true;
                                result.LatestVersion = latest;
                                result.DownloadUrl = !string.IsNullOrEmpty(zipUrl) ? zipUrl : (dto.html_url ?? ReleasesPageUrl);
                                result.SizeBytes = zipSize;
                                result.ReleaseNotes = string.IsNullOrWhiteSpace(dto.body)
                                    ? "Phiên bản mới đã sẵn sàng trên GitHub Releases."
                                    : dto.body.Trim();
                                result.HasUpdate = IsNewerVersion(latest, CurrentVersion);
                            }
                        }
                        catch (Exception ex)
                        {
                            result.Error = "Lỗi đọc dữ liệu cập nhật: " + ex.Message;
                        }
                    }
                    else if (apiReq.responseCode == 404)
                    {
                        // No GitHub Release published yet — completely normal before first release
                        result.CheckedOk = true;
                        result.HasUpdate = false;
                        result.LatestVersion = CurrentVersion;
                    }
                    else
                    {
                        result.Error = "Không kiểm tra được bản cập nhật (" + apiReq.error + ")";
                    }
                }
            }

            LastResult = result;
            IsChecking = false;
            callback?.Invoke(result);
            OnCheckCompleted?.Invoke(result);
        }

        public void StartDownloadAndInstall(UpdateCheckResult info)
        {
            if (IsDownloading) return;
            if (info == null || string.IsNullOrWhiteSpace(info.DownloadUrl))
            {
                OnDownloadFinished?.Invoke(false, "Chưa có đường dẫn tệp cập nhật.");
                return;
            }
            if (!info.DownloadUrl.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) &&
                info.DownloadUrl.IndexOf(".zip?", StringComparison.OrdinalIgnoreCase) < 0)
            {
                Application.OpenURL(info.DownloadUrl);
                OnDownloadFinished?.Invoke(false, "Đã mở trang tải bản mới trên trình duyệt.");
                return;
            }

            _cancelRequested = false;
            StartCoroutine(DownloadAndApplyRoutine(info));
        }

        public void CancelDownload()
        {
            _cancelRequested = true;
            try { _downloadCts?.Cancel(); } catch { }
            IsDownloading = false;
        }

        private sealed class DownloadState
        {
            public long DownloadedBytes;
            public long TotalBytes;
            public volatile bool Done;
            public volatile bool Ok;
            public string Error;
        }

        private static async Task StreamDownloadWithHttpClientAsync(string url, string destPath, DownloadState state, CancellationToken ct)
        {
            try
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                    ServicePointManager.DefaultConnectionLimit = 16;
                }
                catch { }

                var handler = new HttpClientHandler
                {
                    AllowAutoRedirect = true,
                    MaxAutomaticRedirections = 10,
                    AutomaticDecompression = DecompressionMethods.None
                };

                using (var client = new HttpClient(handler, disposeHandler: true))
                {
                    client.Timeout = Timeout.InfiniteTimeSpan;
                    client.DefaultRequestHeaders.UserAgent.ParseAdd("AbyssalDungeon-Updater/" + CurrentVersion);

                    using (var headCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                    {
                        headCts.CancelAfter(TimeSpan.FromSeconds(20));
                        using (var resp = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, headCts.Token).ConfigureAwait(false))
                        {
                            if (!resp.IsSuccessStatusCode)
                            {
                                state.Error = $"HTTP {(int)resp.StatusCode} {resp.ReasonPhrase}";
                                state.Ok = false;
                                return;
                            }

                            long? contentLen = resp.Content.Headers.ContentLength;
                            if (contentLen.HasValue && contentLen.Value > 0)
                                Interlocked.Exchange(ref state.TotalBytes, contentLen.Value);

                            using (var netStream = await resp.Content.ReadAsStreamAsync().ConfigureAwait(false))
                            using (var fs = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None, 262144, FileOptions.SequentialScan))
                            {
                                byte[] buffer = new byte[262144];
                                while (true)
                                {
                                    ct.ThrowIfCancellationRequested();
                                    using (var chunkCts = CancellationTokenSource.CreateLinkedTokenSource(ct))
                                    {
                                        chunkCts.CancelAfter(TimeSpan.FromSeconds(25));
                                        int read = await netStream.ReadAsync(buffer, 0, buffer.Length, chunkCts.Token).ConfigureAwait(false);
                                        if (read <= 0) break;
                                        await fs.WriteAsync(buffer, 0, read, ct).ConfigureAwait(false);
                                        Interlocked.Add(ref state.DownloadedBytes, read);
                                    }
                                }
                                await fs.FlushAsync(ct).ConfigureAwait(false);
                            }
                        }
                    }
                }

                state.Ok = true;
            }
            catch (OperationCanceledException)
            {
                state.Ok = false;
                state.Error = ct.IsCancellationRequested ? "Đã hủy tải." : "Kết nối tải bị gián đoạn (timeout). Vui lòng thử lại.";
                try { if (File.Exists(destPath)) File.Delete(destPath); } catch { }
            }
            catch (Exception ex)
            {
                state.Ok = false;
                state.Error = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                try { if (File.Exists(destPath)) File.Delete(destPath); } catch { }
            }
            finally
            {
                state.Done = true;
            }
        }

        private IEnumerator DownloadAndApplyRoutine(UpdateCheckResult info)
        {
            IsDownloading = true;
            string tempRoot = Path.Combine(Path.GetTempPath(), "AbyssalDungeonUpdate");
            try { Directory.CreateDirectory(tempRoot); } catch { }

            string safeVer = CleanVersion(info.LatestVersion).Replace('/', '_').Replace('\\', '_');
            if (string.IsNullOrEmpty(safeVer)) safeVer = "latest";
            string zipPath = Path.Combine(tempRoot, "patch_" + safeVer + ".zip");
            try { if (File.Exists(zipPath)) File.Delete(zipPath); } catch { }

            OnDownloadProgress?.Invoke(0f, "Đang kết nối máy chủ tải bản v" + safeVer + "...");

            try { _downloadCts?.Dispose(); } catch { }
            _downloadCts = new CancellationTokenSource();
            var ct = _downloadCts.Token;

            var state = new DownloadState { TotalBytes = info.SizeBytes };
            Task.Run(() => StreamDownloadWithHttpClientAsync(info.DownloadUrl, zipPath, state, ct));

            float lastSpeedTime = Time.realtimeSinceStartup;
            long lastSpeedBytes = 0;
            float smoothMbps = 0f;

            while (!state.Done)
            {
                if (_cancelRequested)
                {
                    try { _downloadCts.Cancel(); } catch { }
                }

                long dlBytes = Interlocked.Read(ref state.DownloadedBytes);
                long totalBytes = Interlocked.Read(ref state.TotalBytes);

                float now = Time.realtimeSinceStartup;
                float elapsed = now - lastSpeedTime;
                if (elapsed >= 0.35f)
                {
                    float instMbPerSec = ((dlBytes - lastSpeedBytes) / (1024f * 1024f)) / Mathf.Max(0.05f, elapsed);
                    smoothMbps = smoothMbps <= 0.01f ? instMbPerSec : Mathf.Lerp(smoothMbps, instMbPerSec, 0.35f);
                    lastSpeedBytes = dlBytes;
                    lastSpeedTime = now;
                }

                float dlMb = dlBytes / (1024f * 1024f);
                float prog = totalBytes > 0 ? Mathf.Clamp01((float)dlBytes / totalBytes) : 0f;
                string spdStr = smoothMbps >= 0.05f ? $" • {smoothMbps:F1} MB/s" : "";

                string status = totalBytes > 0
                    ? $"Đang tải v{safeVer}: {(prog * 100f):0}%  ({dlMb:F1} / {(totalBytes / (1024f * 1024f)):F1} MB{spdStr})"
                    : $"Đang tải v{safeVer}: {dlMb:F1} MB{spdStr}";

                OnDownloadProgress?.Invoke(prog, status);
                yield return null;
            }

            bool ok = !_cancelRequested && state.Ok;
            string errMsg = state.Error;
            try { _downloadCts?.Dispose(); } catch { }
            _downloadCts = null;

            if (_cancelRequested)
            {
                IsDownloading = false;
                OnDownloadFinished?.Invoke(false, "Đã hủy tải bản cập nhật.");
                yield break;
            }

            if (!ok || !File.Exists(zipPath) || new FileInfo(zipPath).Length < 1024)
            {
                IsDownloading = false;
                OnDownloadFinished?.Invoke(false, "Tải bản cập nhật thất bại: " + (string.IsNullOrEmpty(errMsg) ? "Tệp không hợp lệ" : errMsg));
                yield break;
            }

            // Optional SHA-256 verification on background thread
            if (!string.IsNullOrWhiteSpace(info.Sha256))
            {
                OnDownloadProgress?.Invoke(0.98f, "Đang xác thực toàn vẹn tệp (SHA-256)...");
                string expected = info.Sha256.Trim().ToLowerInvariant();
                var hashTask = Task.Run(() => ComputeFileSha256(zipPath));
                while (!hashTask.IsCompleted) yield return null;

                string actual = hashTask.IsFaulted ? "" : (hashTask.Result ?? "").ToLowerInvariant();
                if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                {
                    try { File.Delete(zipPath); } catch { }
                    IsDownloading = false;
                    OnDownloadFinished?.Invoke(false, "Tệp tải về bị lỗi kiểm tra SHA-256. Vui lòng bấm Cập Nhật lại.");
                    yield break;
                }
            }

            OnDownloadProgress?.Invoke(1f, "Tải xong! Đang chuẩn bị cài đặt & khởi động lại...");

#if UNITY_EDITOR
            IsDownloading = false;
            OnDownloadFinished?.Invoke(true, $"[Editor Test] Đã tải & xác thực v{safeVer} tại %TEMP%. Tự ghi đè chỉ chạy ở bản Build .exe.");
            yield break;
#else
            if (Application.platform != RuntimePlatform.WindowsPlayer)
            {
                IsDownloading = false;
                Application.OpenURL(info.DownloadUrl);
                OnDownloadFinished?.Invoke(false, "Tự cài đặt chỉ hỗ trợ Windows .exe — đã mở link tải.");
                yield break;
            }

            string launchErr;
            if (!LaunchWindowsSelfPatcher(tempRoot, zipPath, safeVer, out launchErr))
            {
                IsDownloading = false;
                OnDownloadFinished?.Invoke(false, "Không thể chạy bộ cài cập nhật: " + launchErr);
                yield break;
            }

            IsDownloading = false;
            OnDownloadFinished?.Invoke(true, "Đang cài bản v" + safeVer + " — game sẽ tự mở lại sau vài giây...");
            yield return new WaitForSecondsRealtime(0.45f);
            Application.Quit();
#endif
        }

        private static string ComputeFileSha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var fs = File.OpenRead(path))
            {
                byte[] hash = sha.ComputeHash(fs);
                var sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                    sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        private static bool LaunchWindowsSelfPatcher(string tempRoot, string zipPath, string versionLabel, out string error)
        {
            error = null;
            try
            {
                var curProc = Process.GetCurrentProcess();
                string exePath = curProc.MainModule != null ? curProc.MainModule.FileName : null;
                if (string.IsNullOrEmpty(exePath) || !File.Exists(exePath))
                {
                    string fallbackDir = Directory.GetParent(Application.dataPath)?.FullName ?? "";
                    exePath = Path.Combine(fallbackDir, Application.productName + ".exe");
                }

                string installDir = Path.GetDirectoryName(exePath);
                string exeName = Path.GetFileName(exePath);
                if (string.IsNullOrEmpty(installDir) || !Directory.Exists(installDir))
                {
                    error = "Không xác định được thư mục cài game.";
                    return false;
                }

                string scriptPath = Path.Combine(tempRoot, "apply_update.ps1");
                string script = @"param(
    [int]$PidToWait,
    [string]$ZipPath,
    [string]$InstallDir,
    [string]$ExeName,
    [string]$VersionLabel
)
$ErrorActionPreference = 'Stop'
$Host.UI.RawUI.WindowTitle = ""Abyssal Dungeon - Cap nhat v$VersionLabel""
Write-Host ""=============================================""
Write-Host ""  ABYSSAL DUNGEON 3D - DANG CAP NHAT v$VersionLabel""
Write-Host ""=============================================""
Write-Host ""Cho game dong hoan toan (PID $PidToWait)...""

for ($i = 0; $i -lt 50; $i++) {
    if (-not (Get-Process -Id $PidToWait -ErrorAction SilentlyContinue)) { break }
    Start-Sleep -Milliseconds 500
}
Start-Sleep -Milliseconds 600

$Staging = Join-Path (Split-Path $ZipPath -Parent) 'staging'
if (Test-Path $Staging) { Remove-Item -Recurse -Force $Staging }
New-Item -ItemType Directory -Force -Path $Staging | Out-Null

Write-Host ""Dang giai nen goi cap nhat...""
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::ExtractToDirectory($ZipPath, $Staging)

$SourceDir = $Staging
$topExe = Get-ChildItem -Path $Staging -Filter '*.exe' -File -ErrorAction SilentlyContinue
if (-not $topExe) {
    $subDirs = Get-ChildItem -Path $Staging -Directory -ErrorAction SilentlyContinue
    if ($subDirs.Count -eq 1) {
        $SourceDir = $subDirs[0].FullName
    }
}

$verifyExe = Get-ChildItem -Path $SourceDir -Filter '*.exe' -File -ErrorAction SilentlyContinue
if (-not $verifyExe) {
    Write-Host ""LOI: Goi zip khong chua file .exe hop le. Huy cap nhat de bao ve du lieu!"" -ForegroundColor Red
    Start-Sleep -Seconds 5
    exit 1
}

Write-Host ""Dang cap nhat file vao: $InstallDir""
& robocopy.exe $SourceDir $InstallDir /E /IS /IT /R:5 /W:1 /NFL /NDL /NJH /NJS | Out-Null
$rcCode = $LASTEXITCODE
if ($rcCode -ge 8) {
    Write-Host ""LOI khi sao chep file (robocopy exit $rcCode)."" -ForegroundColor Red
    Start-Sleep -Seconds 5
    exit 2
}

$LaunchExe = Join-Path $InstallDir $ExeName
if (-not (Test-Path $LaunchExe)) {
    $firstExe = Get-ChildItem -Path $InstallDir -Filter 'Abyssal*.exe' -File -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $firstExe) { $firstExe = Get-ChildItem -Path $InstallDir -Filter '*.exe' -File -ErrorAction SilentlyContinue | Select-Object -First 1 }
    if ($firstExe) { $LaunchExe = $firstExe.FullName }
}

Write-Host ""Cap nhat hoan tat! Dang mo lai game..."" -ForegroundColor Green
if (Test-Path $LaunchExe) {
    Start-Process -FilePath $LaunchExe -WorkingDirectory $InstallDir
}

try { Remove-Item -Recurse -Force $Staging -ErrorAction SilentlyContinue } catch {}
try { Remove-Item -Force $ZipPath -ErrorAction SilentlyContinue } catch {}
Start-Sleep -Milliseconds 800
";
                File.WriteAllText(scriptPath, script, new UTF8Encoding(true));

                var psi = new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-NoProfile -ExecutionPolicy Bypass -File \"{scriptPath}\" -PidToWait {curProc.Id} -ZipPath \"{zipPath}\" -InstallDir \"{installDir}\" -ExeName \"{exeName}\" -VersionLabel \"{versionLabel}\"",
                    UseShellExecute = true,
                    WindowStyle = ProcessWindowStyle.Normal
                };
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
