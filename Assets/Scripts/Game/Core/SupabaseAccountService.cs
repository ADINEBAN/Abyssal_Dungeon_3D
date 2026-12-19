using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace AbyssGame
{
    [Serializable]
    public class SupabaseConfigData
    {
        public string projectUrl = "";
        public string anonKey = "";
        public string tableName = "player_profiles";
    }

    /// <summary>
    /// Zero-dependency Supabase Auth + PostgREST Cloud Profile Client for Unity 2021.3.11f1.
    /// - Uses only the public `anon` key + PostgreSQL Row Level Security (auth.uid() = user_id).
    /// - Maps simple game usernames to synthetic emails (`<key>@abyssal.local`) so players log in with username + password.
    /// - Gracefully reports IsConfigured = false when SupabaseConfig.json still has placeholder values.
    /// </summary>
    public sealed class SupabaseAccountService : MonoBehaviour
    {
        private const string PrefAccessToken = "Abyssal_Sb_AccessToken_v1";
        private const string PrefRefreshToken = "Abyssal_Sb_RefreshToken_v1";
        private const string PrefUserId = "Abyssal_Sb_UserId_v1";
        private const string PrefUsername = "Abyssal_Sb_Username_v1";
        private const string EmailDomain = "abyssal.local";

        private static SupabaseAccountService _inst;
        public static SupabaseAccountService I
        {
            get
            {
                if (_inst == null)
                {
                    _inst = FindObjectOfType<SupabaseAccountService>();
                    if (_inst == null && Application.isPlaying)
                    {
                        var go = new GameObject("[SupabaseAccountService]");
                        DontDestroyOnLoad(go);
                        _inst = go.AddComponent<SupabaseAccountService>();
                    }
                }
                return _inst;
            }
        }

        private SupabaseConfigData _config;
        private bool _configLoaded;
        private bool _isSyncingProfile;
        private bool _pendingResync;
        private PersistentProfile _pendingProfile;
        private string _pendingUsername;

        public string AccessToken { get; private set; } = "";
        public string RefreshToken { get; private set; } = "";
        public string UserId { get; private set; } = "";
        public string SessionUsername { get; private set; } = "";

        public bool HasActiveSession => IsConfigured && !string.IsNullOrEmpty(AccessToken) && !string.IsNullOrEmpty(UserId);

        public bool IsConfigured
        {
            get
            {
                EnsureConfigLoaded();
                if (_config == null) return false;
                if (string.IsNullOrWhiteSpace(_config.projectUrl) || string.IsNullOrWhiteSpace(_config.anonKey)) return false;
                if (_config.projectUrl.Contains("YOUR_PROJECT_ID") || _config.anonKey.Contains("YOUR_SUPABASE_ANON_KEY")) return false;
                return _config.projectUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            }
        }

        public string ConfigSummary
        {
            get
            {
                EnsureConfigLoaded();
                return IsConfigured ? "Supabase Cloud" : "Cục bộ (chưa điền SupabaseConfig.json)";
            }
        }

        private void Awake()
        {
            if (_inst != null && _inst != this)
            {
                Destroy(gameObject);
                return;
            }
            _inst = this;
            if (Application.isPlaying) DontDestroyOnLoad(gameObject);
            EnsureConfigLoaded();
            RestoreSavedSession();
        }

        private void EnsureConfigLoaded()
        {
            if (_configLoaded) return;
            _configLoaded = true;
            try
            {
                TextAsset ta = Resources.Load<TextAsset>("SupabaseConfig");
                if (ta != null && !string.IsNullOrWhiteSpace(ta.text))
                {
                    _config = JsonUtility.FromJson<SupabaseConfigData>(ta.text);
                    if (_config != null)
                    {
                        _config.projectUrl = (_config.projectUrl ?? "").Trim().TrimEnd('/');
                        _config.anonKey = (_config.anonKey ?? "").Trim();
                        if (string.IsNullOrWhiteSpace(_config.tableName))
                            _config.tableName = "player_profiles";
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Supabase] Failed reading Resources/SupabaseConfig.json: " + e.Message);
            }
        }

        private void RestoreSavedSession()
        {
            AccessToken = PlayerPrefs.GetString(PrefAccessToken, "");
            RefreshToken = PlayerPrefs.GetString(PrefRefreshToken, "");
            UserId = PlayerPrefs.GetString(PrefUserId, "");
            SessionUsername = PlayerPrefs.GetString(PrefUsername, "");
        }

        private void PersistSession(string accessToken, string refreshToken, string userId, string username)
        {
            AccessToken = accessToken ?? "";
            RefreshToken = refreshToken ?? "";
            UserId = userId ?? "";
            SessionUsername = username ?? "";
            PlayerPrefs.SetString(PrefAccessToken, AccessToken);
            PlayerPrefs.SetString(PrefRefreshToken, RefreshToken);
            PlayerPrefs.SetString(PrefUserId, UserId);
            PlayerPrefs.SetString(PrefUsername, SessionUsername);
            PlayerPrefs.Save();
        }

        public void ClearSession()
        {
            PersistSession("", "", "", "");
        }

        public static string BuildSyntheticEmail(string username)
        {
            string raw = (username ?? "").Trim().ToLowerInvariant();
            var sb = new StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if ((c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-' || c == '.')
                    sb.Append(c);
            }
            if (sb.Length < 2)
            {
                // Fallback deterministic hex encoding for non-ASCII usernames (e.g., Vietnamese diacritics)
                byte[] utf8 = Encoding.UTF8.GetBytes(raw);
                sb.Length = 0;
                sb.Append("u");
                for (int i = 0; i < utf8.Length && sb.Length < 40; i++)
                    sb.Append(utf8[i].ToString("x2"));
            }
            return sb.ToString() + "@" + EmailDomain;
        }

        public void SignUp(string username, string password, PersistentProfile initialProfile, Action<bool, string, PersistentProfile> onComplete)
        {
            if (!IsConfigured)
            {
                onComplete?.Invoke(false, "Chưa cấu hình SupabaseConfig.json.", null);
                return;
            }
            StartCoroutine(SignUpRoutine(username, password, initialProfile, onComplete));
        }

        public void SignIn(string username, string password, Action<bool, string, PersistentProfile> onComplete)
        {
            if (!IsConfigured)
            {
                onComplete?.Invoke(false, "Chưa cấu hình SupabaseConfig.json.", null);
                return;
            }
            StartCoroutine(SignInRoutine(username, password, onComplete));
        }

        public void SyncProfileInBackground(string username, PersistentProfile profile)
        {
            if (!HasActiveSession || profile == null) return;
            _pendingUsername = username;
            _pendingProfile = profile;
            if (_isSyncingProfile)
            {
                _pendingResync = true;
                return;
            }
            StartCoroutine(BackgroundUpsertRoutine());
        }

        // =====================================================================
        // AUTH COROUTINES
        // =====================================================================

        private IEnumerator SignUpRoutine(string username, string password, PersistentProfile initialProfile, Action<bool, string, PersistentProfile> onComplete)
        {
            string email = BuildSyntheticEmail(username);
            var bodyObj = new AuthSignUpRequest
            {
                email = email,
                password = password,
                data = new AuthUserMetadata { username = username }
            };

            string url = _config.projectUrl + "/auth/v1/signup";
            using (var req = BuildJsonRequest(url, "POST", JsonUtility.ToJson(bodyObj), useBearer: false))
            {
                yield return req.SendWebRequest();
                string respText = req.downloadHandler != null ? req.downloadHandler.text : "";

                if (!IsHttpSuccess(req))
                {
                    onComplete?.Invoke(false, TranslateSupabaseError(req.error, respText, isRegister: true), null);
                    yield break;
                }

                var parsed = TryParseAuthResponse(respText);
                if (parsed == null || string.IsNullOrEmpty(parsed.access_token) || parsed.user == null || string.IsNullOrEmpty(parsed.user.id))
                {
                    // Happens if "Confirm email" is still enabled in Supabase Auth settings
                    onComplete?.Invoke(false, "Supabase đang bật xác nhận Email — hãy tắt 'Confirm email' trong Authentication -> Providers -> Email!", null);
                    yield break;
                }

                PersistSession(parsed.access_token, parsed.refresh_token, parsed.user.id, username);

                PersistentProfile toSave = initialProfile ?? new PersistentProfile();
                toSave.heroName = username;

                bool upsertOk = false;
                string upsertErr = "";
                yield return UpsertProfileCoroutine(parsed.user.id, username, parsed.access_token, toSave, (ok, err) =>
                {
                    upsertOk = ok;
                    upsertErr = err;
                });

                if (!upsertOk)
                {
                    Debug.LogWarning("[Supabase] Profile row insert warning: " + upsertErr);
                    onComplete?.Invoke(true, $"Tạo tài khoản \"{username}\" thành công (lưu cloud sẽ đồng bộ lại sau).", toSave);
                    yield break;
                }

                onComplete?.Invoke(true, $"Tạo tài khoản Cloud \"{username}\" thành công!", toSave);
            }
        }

        private IEnumerator SignInRoutine(string username, string password, Action<bool, string, PersistentProfile> onComplete)
        {
            string email = BuildSyntheticEmail(username);
            var bodyObj = new AuthSignInRequest { email = email, password = password };

            string url = _config.projectUrl + "/auth/v1/token?grant_type=password";
            using (var req = BuildJsonRequest(url, "POST", JsonUtility.ToJson(bodyObj), useBearer: false))
            {
                yield return req.SendWebRequest();
                string respText = req.downloadHandler != null ? req.downloadHandler.text : "";

                if (!IsHttpSuccess(req))
                {
                    onComplete?.Invoke(false, TranslateSupabaseError(req.error, respText, isRegister: false), null);
                    yield break;
                }

                var parsed = TryParseAuthResponse(respText);
                if (parsed == null || string.IsNullOrEmpty(parsed.access_token) || parsed.user == null || string.IsNullOrEmpty(parsed.user.id))
                {
                    onComplete?.Invoke(false, "Phản hồi đăng nhập từ Supabase không hợp lệ.", null);
                    yield break;
                }

                string displayUser = username;
                PersistSession(parsed.access_token, parsed.refresh_token, parsed.user.id, displayUser);

                PersistentProfile cloudProfile = null;
                string cloudUsername = null;
                yield return FetchProfileCoroutine(parsed.user.id, parsed.access_token, (prof, uname) =>
                {
                    cloudProfile = prof;
                    cloudUsername = uname;
                });

                if (!string.IsNullOrWhiteSpace(cloudUsername))
                {
                    displayUser = cloudUsername;
                    PersistSession(parsed.access_token, parsed.refresh_token, parsed.user.id, displayUser);
                }

                if (cloudProfile != null)
                {
                    cloudProfile.heroName = displayUser;
                    onComplete?.Invoke(true, $"Đăng nhập Cloud thành công — Xin chào {displayUser}!", cloudProfile);
                }
                else
                {
                    // Authenticated user exists in auth.users but has no profile row yet
                    var fresh = new PersistentProfile { heroName = displayUser };
                    yield return UpsertProfileCoroutine(parsed.user.id, displayUser, parsed.access_token, fresh, null);
                    onComplete?.Invoke(true, $"Đăng nhập Cloud thành công — Xin chào {displayUser}!", fresh);
                }
            }
        }

        private IEnumerator BackgroundUpsertRoutine()
        {
            _isSyncingProfile = true;
            do
            {
                _pendingResync = false;
                string uname = _pendingUsername;
                PersistentProfile prof = _pendingProfile;
                if (HasActiveSession && prof != null)
                {
                    bool ok = false;
                    string err = "";
                    yield return UpsertProfileCoroutine(UserId, uname, AccessToken, prof, (s, e) => { ok = s; err = e; });
                    if (!ok && !string.IsNullOrEmpty(RefreshToken))
                    {
                        bool refreshed = false;
                        yield return RefreshSessionCoroutine(r => refreshed = r);
                        if (refreshed)
                            yield return UpsertProfileCoroutine(UserId, uname, AccessToken, prof, (s, e) => { ok = s; err = e; });
                    }
                    if (!ok)
                        Debug.LogWarning("[Supabase] Background profile sync warning: " + err);
                }
            }
            while (_pendingResync);
            _isSyncingProfile = false;
        }

        private IEnumerator RefreshSessionCoroutine(Action<bool> onDone)
        {
            if (!IsConfigured || string.IsNullOrEmpty(RefreshToken))
            {
                onDone?.Invoke(false);
                yield break;
            }
            var body = new AuthRefreshRequest { refresh_token = RefreshToken };
            string url = _config.projectUrl + "/auth/v1/token?grant_type=refresh_token";
            using (var req = BuildJsonRequest(url, "POST", JsonUtility.ToJson(body), useBearer: false))
            {
                yield return req.SendWebRequest();
                string resp = req.downloadHandler != null ? req.downloadHandler.text : "";
                if (IsHttpSuccess(req))
                {
                    var parsed = TryParseAuthResponse(resp);
                    if (parsed != null && !string.IsNullOrEmpty(parsed.access_token))
                    {
                        string uid = (parsed.user != null && !string.IsNullOrEmpty(parsed.user.id)) ? parsed.user.id : UserId;
                        PersistSession(parsed.access_token, parsed.refresh_token, uid, SessionUsername);
                        onDone?.Invoke(true);
                        yield break;
                    }
                }
                onDone?.Invoke(false);
            }
        }

        // =====================================================================
        // POSTGREST PROFILE CRUD
        // =====================================================================

        private IEnumerator FetchProfileCoroutine(string userId, string accessToken, Action<PersistentProfile, string> onDone)
        {
            string url = $"{_config.projectUrl}/rest/v1/{_config.tableName}?user_id=eq.{UnityWebRequest.EscapeURL(userId)}&select=username,level,gold,highest_floor,selected_class,profile_json&limit=1";
            using (var req = UnityWebRequest.Get(url))
            {
                req.timeout = 10;
                req.SetRequestHeader("apikey", _config.anonKey);
                req.SetRequestHeader("Authorization", "Bearer " + accessToken);
                yield return req.SendWebRequest();

                string resp = req.downloadHandler != null ? req.downloadHandler.text : "";
                if (!IsHttpSuccess(req) || string.IsNullOrWhiteSpace(resp))
                {
                    onDone?.Invoke(null, null);
                    yield break;
                }

                try
                {
                    // Wrap JSON array for Unity JsonUtility
                    var wrapper = JsonUtility.FromJson<ProfileRowList>("{\"items\":" + resp + "}");
                    if (wrapper != null && wrapper.items != null && wrapper.items.Length > 0)
                    {
                        var row = wrapper.items[0];
                        PersistentProfile prof = null;
                        if (!string.IsNullOrWhiteSpace(row.profile_json))
                            prof = JsonUtility.FromJson<PersistentProfile>(row.profile_json);
                        if (prof == null) prof = new PersistentProfile();
                        if (row.level > 0) prof.level = Mathf.Max(prof.level, row.level);
                        if (row.highest_floor > 0) prof.highestFloor = Mathf.Max(prof.highestFloor, row.highest_floor);
                        onDone?.Invoke(prof, row.username);
                        yield break;
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[Supabase] Parse profile row failed: " + e.Message);
                }
                onDone?.Invoke(null, null);
            }
        }

        private IEnumerator UpsertProfileCoroutine(string userId, string username, string accessToken, PersistentProfile profile, Action<bool, string> onDone)
        {
            string url = $"{_config.projectUrl}/rest/v1/{_config.tableName}?on_conflict=user_id";
            var row = new ProfileRow
            {
                user_id = userId,
                username = string.IsNullOrWhiteSpace(username) ? profile.heroName : username,
                level = Mathf.Max(1, profile.level),
                gold = Mathf.Max(0, profile.gold),
                highest_floor = Mathf.Max(1, profile.highestFloor),
                selected_class = profile.selectedClass,
                profile_json = JsonUtility.ToJson(profile),
                updated_at = DateTime.UtcNow.ToString("o")
            };

            using (var req = BuildJsonRequest(url, "POST", JsonUtility.ToJson(row), useBearer: true, bearerToken: accessToken))
            {
                req.SetRequestHeader("Prefer", "resolution=merge-duplicates,return=minimal");
                yield return req.SendWebRequest();
                string resp = req.downloadHandler != null ? req.downloadHandler.text : "";
                if (IsHttpSuccess(req))
                    onDone?.Invoke(true, "");
                else
                    onDone?.Invoke(false, string.IsNullOrEmpty(resp) ? req.error : resp);
            }
        }

        // =====================================================================
        // HELPERS & DTOs
        // =====================================================================

        private UnityWebRequest BuildJsonRequest(string url, string method, string jsonBody, bool useBearer, string bearerToken = null)
        {
            var req = new UnityWebRequest(url, method);
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody ?? "{}");
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.timeout = 12;
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("apikey", _config.anonKey);
            if (useBearer && !string.IsNullOrEmpty(bearerToken))
                req.SetRequestHeader("Authorization", "Bearer " + bearerToken);
            return req;
        }

        private static bool IsHttpSuccess(UnityWebRequest req)
        {
            return req.result == UnityWebRequest.Result.Success && req.responseCode >= 200 && req.responseCode < 300;
        }

        private static AuthResponse TryParseAuthResponse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return JsonUtility.FromJson<AuthResponse>(json); }
            catch { return null; }
        }

        private static string TranslateSupabaseError(string netErr, string body, bool isRegister)
        {
            string lower = ((body ?? "") + " " + (netErr ?? "")).ToLowerInvariant();
            if (lower.Contains("invalid login credentials"))
                return "Sai tên đăng nhập hoặc mật khẩu.";
            if (lower.Contains("user already registered") || lower.Contains("already been registered"))
                return "Tên tài khoản này đã tồn tại — hãy chuyển sang Đăng Nhập!";
            if (lower.Contains("password should be at least") || lower.Contains("weak_password"))
                return "Mật khẩu phải có ít nhất 6 ký tự.";
            if (lower.Contains("email not confirmed"))
                return "Tài khoản chưa xác nhận email (hãy tắt Confirm Email trên Supabase).";
            if (lower.Contains("rate limit"))
                return "Thao tác quá nhanh — vui lòng chờ vài giây rồi thử lại.";
            if (lower.Contains("cannot connect") || lower.Contains("unable to resolve") || lower.Contains("timed out"))
                return "Không kết nối được máy chủ Supabase (kiểm tra mạng hoặc URL).";
            return isRegister
                ? "Đăng ký Supabase thất bại: " + (string.IsNullOrEmpty(netErr) ? "Lỗi máy chủ" : netErr)
                : "Đăng nhập Supabase thất bại: " + (string.IsNullOrEmpty(netErr) ? "Lỗi máy chủ" : netErr);
        }

        [Serializable] private class AuthUserMetadata { public string username; }
        [Serializable] private class AuthSignUpRequest { public string email; public string password; public AuthUserMetadata data; }
        [Serializable] private class AuthSignInRequest { public string email; public string password; }
        [Serializable] private class AuthRefreshRequest { public string refresh_token; }
        [Serializable] private class AuthUserDto { public string id; public string email; }
        [Serializable] private class AuthResponse { public string access_token; public string refresh_token; public AuthUserDto user; }

        [Serializable]
        private class ProfileRow
        {
            public string user_id;
            public string username;
            public int level;
            public int gold;
            public int highest_floor;
            public int selected_class;
            public string profile_json;
            public string updated_at;
        }

        [Serializable]
        private class ProfileRowList
        {
            public ProfileRow[] items;
        }
    }
}
