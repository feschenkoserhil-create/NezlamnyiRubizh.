using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace NezlamnyiRubizh.Accounts
{
    /// <summary>Mobile account entry: guest, Google OAuth and Facebook Login via the HTTPS auth service.</summary>
    public sealed class AccountAuthController : MonoBehaviour
    {
        private const string TokenKey = "nr_account_jwt";
        private const string ApiKey = "nr_auth_api";
        private const string RedirectUri = "nezlamnyirubizh://auth";

        [SerializeField] private string authApiBaseUrl = "";
        private string status = "Увійдіть, щоб грати онлайн.";
        private string emailInput = "";
        private string passwordInput = "";
        private bool busy;
        private static string accessToken = "";

        public static string AccessToken => accessToken;
        public static bool IsAuthenticated => !string.IsNullOrEmpty(accessToken);
        public static string ServiceUrl { get; private set; } = "";
        public string AuthApiBaseUrl => authApiBaseUrl;

        private void Awake()
        {
            accessToken = PlayerPrefs.GetString(TokenKey, "");
            string serverApi = Environment.GetEnvironmentVariable("NR_AUTH_API_URL");
            authApiBaseUrl = !string.IsNullOrWhiteSpace(serverApi)
                ? serverApi.Trim() : PlayerPrefs.GetString(ApiKey, authApiBaseUrl);
            ServiceUrl = (authApiBaseUrl ?? "").Trim().TrimEnd('/');
            Application.deepLinkActivated += HandleDeepLink;
            if (!string.IsNullOrEmpty(Application.absoluteURL) &&
                Application.absoluteURL.StartsWith(RedirectUri, StringComparison.OrdinalIgnoreCase))
                HandleDeepLink(Application.absoluteURL);
        }

        private void OnDestroy() => Application.deepLinkActivated -= HandleDeepLink;

        private void OnGUI()
        {
            if (IsAuthenticated) return;
            float width = Mathf.Min(430f, Screen.width - 28f);
            float height = 470f;
            float x = (Screen.width - width) * 0.5f;
            float y = Mathf.Max(12f, (Screen.height - height) * 0.5f);
            GUI.Box(new Rect(x, y, width, height), "НЕЗЛАМНИЙ РУБІЖ — ВХІД / РЕЄСТРАЦІЯ");
            GUI.Label(new Rect(x + 16f, y + 34f, width - 32f, 24f), "АДРЕСА СЕРВІСУ АВТОРИЗАЦІЇ (HTTPS)");
            authApiBaseUrl = GUI.TextField(new Rect(x + 16f, y + 58f, width - 32f, 34f), authApiBaseUrl);
            GUI.Label(new Rect(x + 16f, y + 96f, width - 32f, 22f), "ЕЛЕКТРОННА ПОШТА");
            emailInput = GUI.TextField(new Rect(x + 16f, y + 118f, width - 32f, 34f), emailInput);
            GUI.Label(new Rect(x + 16f, y + 154f, width - 32f, 22f), "ПАРОЛЬ (МІНІМУМ 10 СИМВОЛІВ)");
            passwordInput = GUI.PasswordField(new Rect(x + 16f, y + 176f, width - 32f, 34f), passwordInput, '*');
            GUI.enabled = !busy;
            if (GUI.Button(new Rect(x + 16f, y + 216f, (width - 40f) * 0.5f, 40f), "СТВОРИТИ АКАУНТ"))
                StartCoroutine(EmailAccount(true));
            if (GUI.Button(new Rect(x + 24f + (width - 40f) * 0.5f, y + 216f,
                (width - 40f) * 0.5f, 40f), "УВІЙТИ ПО ПОШТІ"))
                StartCoroutine(EmailAccount(false));
            if (GUI.Button(new Rect(x + 16f, y + 262f, width - 32f, 38f), "УВІЙТИ ЧЕРЕЗ GOOGLE"))
                BeginOAuth("google");
            if (GUI.Button(new Rect(x + 16f, y + 306f, width - 32f, 38f), "УВІЙТИ ЧЕРЕЗ FACEBOOK"))
                BeginOAuth("facebook");
            if (GUI.Button(new Rect(x + 16f, y + 350f, width - 32f, 38f), busy ? "ЗАЧЕКАЙТЕ..." : "ПРОДОВЖИТИ ЯК ГОСТЬ"))
                StartCoroutine(CreateGuestAccount());
            GUI.enabled = true;
            GUI.Label(new Rect(x + 16f, y + 394f, width - 32f, 62f), status);
            if (GUI.changed)
            {
                PlayerPrefs.SetString(ApiKey, authApiBaseUrl);
                ServiceUrl = (authApiBaseUrl ?? "").Trim().TrimEnd('/');
                PlayerPrefs.Save();
            }
        }

        private void BeginOAuth(string provider)
        {
            if (!TryGetApi(out string api)) return;
            string url = api + "/auth/" + provider + "?redirect_uri=" + Uri.EscapeDataString(RedirectUri);
            status = "Відкриваємо безпечний вхід " + provider + "...";
            PlayerPrefs.SetString(ApiKey, authApiBaseUrl);
            Application.OpenURL(url);
        }

        private IEnumerator EmailAccount(bool register)
        {
            if (!TryGetApi(out string api)) yield break;
            if (string.IsNullOrWhiteSpace(emailInput) || string.IsNullOrEmpty(passwordInput))
            {
                status = "Вкажіть електронну пошту та пароль.";
                yield break;
            }
            busy = true;
            status = register ? "Створюємо акаунт..." : "Перевіряємо дані...";
            string body = JsonUtility.ToJson(new EmailAuthRequest {
                email = emailInput.Trim(), password = passwordInput
            });
            using (var request = new UnityWebRequest(api + (register ? "/auth/register" : "/auth/login"), "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 20;
                yield return request.SendWebRequest();
                busy = false;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    AuthError error = null;
                    try { error = JsonUtility.FromJson<AuthError>(request.downloadHandler.text); }
                    catch { }
                    status = error != null && !string.IsNullOrEmpty(error.error)
                        ? error.error : "Не вдалося виконати вхід: " + request.error;
                    yield break;
                }
                AuthResponse response;
                try { response = JsonUtility.FromJson<AuthResponse>(request.downloadHandler.text); }
                catch { response = null; }
                if (response == null || string.IsNullOrEmpty(response.token))
                {
                    status = "Сервіс не повернув токен акаунта.";
                    yield break;
                }
                SaveToken(response.token);
                passwordInput = "";
                status = "Вхід виконано.";
            }
        }

        private IEnumerator CreateGuestAccount()
        {
            if (!TryGetApi(out string api)) yield break;
            busy = true;
            status = "Створюємо гостьовий акаунт...";
            using (var request = new UnityWebRequest(api + "/auth/guest", "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes("{}"));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                request.timeout = 20;
                yield return request.SendWebRequest();
                busy = false;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    status = "Не вдалося увійти: " + request.error;
                    yield break;
                }
                AuthResponse response;
                try { response = JsonUtility.FromJson<AuthResponse>(request.downloadHandler.text); }
                catch { response = null; }
                if (response == null || string.IsNullOrEmpty(response.token))
                {
                    status = "Сервіс не повернув токен акаунта.";
                    yield break;
                }
                SaveToken(response.token);
                status = "Вхід виконано.";
            }
        }

        private void HandleDeepLink(string url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith(RedirectUri, StringComparison.OrdinalIgnoreCase))
                return;
            int queryStart = url.IndexOf('?');
            if (queryStart < 0) { status = "Авторизація не повернула токен."; return; }
            string query = url.Substring(queryStart + 1);
            foreach (string pair in query.Split('&'))
            {
                string[] keyValue = pair.Split(new[] { '=' }, 2);
                if (keyValue.Length == 2 && keyValue[0] == "token")
                {
                    string token = Uri.UnescapeDataString(keyValue[1]);
                    if (token.Length > 100 && token.Length < 4096)
                    {
                        SaveToken(token);
                        status = "Вхід виконано.";
                        return;
                    }
                }
            }
            status = "Не вдалося завершити авторизацію.";
        }

        private static void SaveToken(string token)
        {
            accessToken = token;
            PlayerPrefs.SetString(TokenKey, token);
            PlayerPrefs.Save();
        }

        public void SignOut()
        {
            accessToken = "";
            PlayerPrefs.DeleteKey(TokenKey);
            PlayerPrefs.Save();
        }

        private bool TryGetApi(out string api)
        {
            api = (authApiBaseUrl ?? "").Trim().TrimEnd('/');
            ServiceUrl = api;
            if (api.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return true;
            status = "Для входу потрібна публічна HTTPS-адреса сервісу авторизації.";
            return false;
        }

        [Serializable] private sealed class EmailAuthRequest
        {
            public string email;
            public string password;
        }
        [Serializable] private sealed class AuthError { public string error; }
        [Serializable] private sealed class AuthResponse
        {
            public string token;
            public string userId;
            public string displayName;
            public string provider;
        }
    }
}
