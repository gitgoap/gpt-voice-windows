using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace GPTVoiceWindows
{
    internal sealed class DictationError : Exception
    {
        internal readonly bool CanRetry;
        internal DictationError(string message, bool canRetry = true) : base(message) { CanRetry = canRetry; }
    }

    internal sealed class Session
    {
        internal readonly string AccessToken, AccountId;

        private Session(string token, string account)
        {
            AccessToken = token;
            AccountId = account;
        }

        internal static string CodexHome
        {
            get
            {
                var configured = Environment.GetEnvironmentVariable("CODEX_HOME");
                return string.IsNullOrWhiteSpace(configured)
                    ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex")
                    : configured;
            }
        }

        internal static Session Load()
        {
            try
            {
                var auth = Json.Parse(File.ReadAllText(Path.Combine(CodexHome, "auth.json")));
                var tokens = Json.Child(auth, "tokens");
                string token = Json.String(tokens, "access_token");
                string account = Json.String(tokens, "account_id");
                if (Json.String(auth, "auth_mode") == "chatgpt" && HeaderValue(token) && HeaderValue(account))
                    return new Session(token, account);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (ArgumentException) { }
            catch (InvalidOperationException) { }
            return null;
        }

        private static bool HeaderValue(string value)
        {
            return !string.IsNullOrWhiteSpace(value) && value.All(c => c > 32 && c < 127);
        }

        internal bool ExpiresSoon
        {
            get
            {
                string[] pieces = AccessToken.Split('.');
                if (pieces.Length != 3) return false;
                try
                {
                    string segment = pieces[1].Replace('-', '+').Replace('_', '/');
                    segment = segment.PadRight((segment.Length + 3) / 4 * 4, '=');
                    var claim = Json.Value(Json.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(segment))), "exp");
                    if (claim == null) return false;
                    return Convert.ToDouble(claim) < (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds + 60;
                }
                catch (FormatException) { return false; }
                catch (ArgumentException) { return false; }
                catch (InvalidOperationException) { return false; }
                catch (InvalidCastException) { return false; }
                catch (OverflowException) { return false; }
            }
        }
    }

    internal sealed class TranscriptionClient : IDisposable
    {
        private static readonly Uri Endpoint = new Uri("https://chatgpt.com/backend-api/transcribe");
        private readonly HttpClient http;
        private readonly CodexSignIn signIn;

        internal TranscriptionClient(CodexSignIn signIn)
            : this(signIn, new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { }

        internal TranscriptionClient(CodexSignIn signIn, HttpMessageHandler handler)
        {
            this.signIn = signIn;
            http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(110), MaxResponseContentBufferSize = 1000000 };
        }

        internal async Task<string> Transcribe(byte[] wave, CancellationToken cancel)
        {
            if (wave == null || wave.Length <= 44 || wave.Length >= 20000000)
                throw new DictationError("The recording is empty or too large.", false);

            Session session = Session.Load();
            if (session == null) throw new DictationError("Sign in with ChatGPT from Settings, then retry.");
            bool refreshed = false;
            if (session.ExpiresSoon)
            {
                session = await signIn.Refresh(cancel).ConfigureAwait(false);
                refreshed = true;
            }
            for (int attempt = 0; attempt < 2; attempt++)
            {
                using (var response = await Send(wave, session, cancel).ConfigureAwait(false))
                {
                    if ((int)response.StatusCode != 401 || refreshed)
                        return await ReadResult(response).ConfigureAwait(false);
                }
                session = await signIn.Refresh(cancel).ConfigureAwait(false);
                refreshed = true;
            }
            throw new DictationError("ChatGPT ended the session. Sign in again from Settings.");
        }

        private async Task<HttpResponseMessage> Send(byte[] wave, Session session, CancellationToken cancel)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Post, Endpoint))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
                request.Headers.Add("ChatGPT-Account-Id", session.AccountId);
                request.Headers.Add("originator", "codex_dictation");
                request.Headers.UserAgent.ParseAdd("GPTVoice");
                var multipart = new MultipartFormDataContent("----codex-dictation-" + Guid.NewGuid());
                request.Content = multipart;
                var file = new ByteArrayContent(wave);
                file.Headers.ContentType = new MediaTypeHeaderValue("audio/wav");
                file.Headers.ContentDisposition = new ContentDispositionHeaderValue("form-data") {
                    Name = "\"file\"", FileName = "\"dictation.wav\"" };
                multipart.Add(file);
                return await http.SendAsync(request, cancel).ConfigureAwait(false);
            }
        }

        private static async Task<string> ReadResult(HttpResponseMessage response)
        {
            switch ((int)response.StatusCode)
            {
                case 200: break;
                case 401: throw new DictationError("ChatGPT ended the session. Sign in again from Settings.");
                case 403: throw new DictationError("ChatGPT denied transcription for this account. Check your account or workspace.");
                case 429: throw new DictationError("ChatGPT's transcription limit was reached. Try again later.");
                default: throw new DictationError("ChatGPT transcription returned HTTP " + (int)response.StatusCode + ".");
            }
            string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
            string text = Json.String(Json.Parse(body), "text");
            if (text == null) throw new DictationError("ChatGPT returned an unreadable transcript.");
            if (string.IsNullOrWhiteSpace(text)) throw new DictationError("No speech was transcribed. Try a new recording.", false);
            return text;
        }

        public void Dispose() { http.Dispose(); }
    }

    internal sealed class CodexSignIn
    {
        private readonly string helper;
        private readonly string target;

        internal CodexSignIn(string appFolder)
        {
            helper = Path.Combine(appFolder, "Codex", "codex-app-server.exe");
            string architecture = Environment.GetEnvironmentVariable("PROCESSOR_ARCHITEW6432") ??
                Environment.GetEnvironmentVariable("PROCESSOR_ARCHITECTURE");
            target = string.Equals(architecture, "ARM64", StringComparison.OrdinalIgnoreCase)
                ? "aarch64-pc-windows-msvc" : "x86_64-pc-windows-msvc";
        }

        internal async Task Connect(IProgress<string> progress, CancellationToken cancel)
        {
            string executable = Find();
            if (executable == null)
            {
                progress.Report("Downloading the official Codex sign-in helper…");
                try { await Task.Run(() => Download(cancel), cancel).ConfigureAwait(false); }
                catch (OperationCanceledException)
                {
                    cancel.ThrowIfCancellationRequested();
                    throw new DictationError("The Codex download timed out. Try again or install Codex CLI from OpenAI.");
                }
                catch (Exception)
                {
                    throw new DictationError("The Codex download failed. Try again or install Codex CLI from OpenAI.");
                }
                executable = helper;
            }
            await Run(executable, true, progress, cancel).ConfigureAwait(false);
            if (Session.Load() == null)
                throw new DictationError("Codex did not save a file-backed ChatGPT session. Check your Codex settings.");
        }

        internal async Task<Session> Refresh(CancellationToken cancel)
        {
            string executable = Find();
            if (executable == null) throw new DictationError("Open Settings and sign in with ChatGPT to renew your session.");
            await Run(executable, false, null, cancel).ConfigureAwait(false);
            var session = Session.Load();
            if (session == null || session.ExpiresSoon)
                throw new DictationError("The ChatGPT session could not be renewed. Sign in again from Settings.");
            return session;
        }

        internal string Find()
        {
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string npm = Path.Combine(roaming, @"npm\node_modules\@openai\codex");
            string tag = target.StartsWith("aarch64", StringComparison.Ordinal) ? "arm64" : "x64";
            string vendor = Path.Combine(npm, @"node_modules\@openai\codex-win32-" + tag, "vendor", target);
            var paths = new[] { Path.Combine(local, @"Programs\OpenAI\Codex\bin\codex.exe"),
                Path.Combine(Session.CodexHome, @"packages\standalone\current\bin\codex.exe"),
                Path.Combine(vendor, @"bin\codex.exe"), Path.Combine(vendor, @"codex\codex.exe"),
                Path.Combine(npm, "vendor", target, @"codex\codex.exe") };
            foreach (string path in paths)
                if (File.Exists(path)) return path;

            string search = (Environment.GetEnvironmentVariable("PATH") ?? "") + ";" +
                (Environment.GetEnvironmentVariable("PATH", EnvironmentVariableTarget.User) ?? "");
            foreach (string part in search.Split(';'))
            {
                string directory = Environment.ExpandEnvironmentVariables(part.Trim().Trim('"'));
                if (directory.Length < 3 || directory[1] != ':' || directory[2] != '\\') continue;
                try
                {
                    string path = Path.Combine(directory, "codex.exe");
                    if (File.Exists(path)) return path;
                }
                catch (ArgumentException) { }
            }
            return File.Exists(helper) ? helper : null;
        }

        private static async Task Run(string executable, bool login, IProgress<string> progress, CancellationToken cancel)
        {
            var info = new ProcessStartInfo(executable)
            {
                Arguments = (Path.GetFileName(executable) == "codex-app-server.exe" ? "" : "app-server ") +
                    "--listen stdio:// -c cli_auth_credentials_store=file",
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8
            };
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using (var process = new Process { StartInfo = info })
            {
                deadline.CancelAfter(login ? TimeSpan.FromMinutes(10) : TimeSpan.FromSeconds(30));
                try
                {
                    deadline.Token.ThrowIfCancellationRequested();
                    process.Start();
                    process.BeginErrorReadLine();
                    using (deadline.Token.Register(() => Stop(process)))
                    {
                        Send(process, "{\"id\":1,\"method\":\"initialize\",\"params\":{\"clientInfo\":{\"name\":\"gpt_voice_windows\",\"version\":\"1.0\"}}}");
                        string line;
                        string loginId = null;
                        while ((line = await process.StandardOutput.ReadLineAsync().ConfigureAwait(false)) != null)
                        {
                            deadline.Token.ThrowIfCancellationRequested();
                            var message = Json.Parse(line);
                            object id = Json.Value(message, "id");
                            if (id != null && Json.Value(message, "error") != null) break;
                            if (Equals(id, 1))
                            {
                                Send(process, "{\"method\":\"initialized\"}");
                                Send(process, login
                                    ? "{\"id\":2,\"method\":\"account/login/start\",\"params\":{\"type\":\"chatgpt\"}}"
                                    : "{\"id\":2,\"method\":\"account/read\",\"params\":{\"refreshToken\":true}}");
                            }
                            else if (Equals(id, 2))
                            {
                                if (!login) return;
                                var result = Json.Child(message, "result");
                                loginId = Json.String(result, "loginId");
                                Uri url;
                                if (string.IsNullOrEmpty(loginId) ||
                                    !Uri.TryCreate(Json.String(result, "authUrl"), UriKind.Absolute, out url) ||
                                    url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort || url.UserInfo.Length > 0 ||
                                    (url.Host != "auth.openai.com" && url.Host != "auth.chatgpt.com" && url.Host != "chatgpt.com"))
                                    break;
                                using (Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true })) { }
                                progress.Report("Finish signing in in your browser.");
                            }
                            else if (loginId != null && Json.String(message, "method") == "account/login/completed")
                            {
                                var result = Json.Child(message, "params");
                                if (loginId != Json.String(result, "loginId")) continue;
                                if (Equals(Json.Value(result, "success"), true)) return;
                                break;
                            }
                        }
                    }
                }
                catch (IOException) { }
                catch (System.ComponentModel.Win32Exception) { }
                catch (OperationCanceledException) { if (cancel.IsCancellationRequested) throw; }
                finally { Stop(process); }
                cancel.ThrowIfCancellationRequested();
                throw new DictationError(login ? "Codex could not complete browser sign-in. Try again or update Codex CLI." :
                    "Codex could not renew the session. Sign in again from Settings.");
            }
        }

        private static void Send(Process process, string json)
        {
            process.StandardInput.WriteLine(json);
            process.StandardInput.Flush();
        }

        private static void Stop(Process process)
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (InvalidOperationException) { }
            catch (System.ComponentModel.Win32Exception) { }
        }

        private async Task Download(CancellationToken cancel)
        {
            string binary = "codex-app-server-" + target + ".exe";
            string assetName = binary + ".zip";
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            using (var http = new HttpClient(new HttpClientHandler { UseCookies = false }))
            {
                http.DefaultRequestHeaders.UserAgent.ParseAdd("GPTVoiceWindows");
                deadline.CancelAfter(TimeSpan.FromMinutes(10));
                var token = deadline.Token;
                using (var response = await http.GetAsync("https://api.github.com/repos/openai/codex/releases/latest", token).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    var release = Json.Parse(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    string tag = Json.String(release, "tag_name") ?? "";
                    var assets = Json.Value(release, "assets") as object[];
                    if (assets == null || !Regex.IsMatch(tag, @"\Arust-v\d+\.\d+\.\d+\z")) throw new InvalidDataException();
                    var asset = assets.OfType<Dictionary<string, object>>().FirstOrDefault(x => Json.String(x, "name") == assetName);
                    string digest = Json.String(asset, "digest") ?? "";
                    if (!Regex.IsMatch(digest, @"\Asha256:[a-fA-F0-9]{64}\z")) throw new InvalidDataException();
                    await SaveDownload(http, tag, binary, assetName, digest.Substring(7), token).ConfigureAwait(false);
                }
            }
        }

        private async Task SaveDownload(HttpClient http, string tag, string binary, string asset, string hash, CancellationToken cancel)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(helper));
            string zipPath = helper + ".zip.tmp";
            string staging = helper + ".tmp";
            try
            {
                string uri = "https://github.com/openai/codex/releases/download/" + tag + "/" + asset;
                using (var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    using (var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var file = File.Create(zipPath))
                        await source.CopyToAsync(file, 81920, cancel).ConfigureAwait(false);
                }
                using (var archive = File.OpenRead(zipPath))
                using (var sha = SHA256.Create())
                {
                    string actual = BitConverter.ToString(sha.ComputeHash(archive)).Replace("-", "");
                    if (!actual.Equals(hash, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
                }
                using (var archive = ZipFile.OpenRead(zipPath))
                {
                    var entry = archive.Entries.Single(x => x.Name == binary || x.Name == "codex-app-server.exe");
                    using (var source = entry.Open())
                    using (var file = File.Create(staging))
                        await source.CopyToAsync(file, 81920, cancel).ConfigureAwait(false);
                }
                cancel.ThrowIfCancellationRequested();
                File.Move(staging, helper);
            }
            finally
            {
                File.Delete(zipPath);
                File.Delete(staging);
            }
        }
    }

    internal static class Json
    {
        internal static Dictionary<string, object> Parse(string text)
        {
            try { return new JavaScriptSerializer().DeserializeObject(text) as Dictionary<string, object>; }
            catch (ArgumentException) { return null; }
            catch (InvalidOperationException) { return null; }
        }

        internal static object Value(Dictionary<string, object> data, string name)
        {
            object value;
            return data != null && data.TryGetValue(name, out value) ? value : null;
        }

        internal static Dictionary<string, object> Child(Dictionary<string, object> data, string name)
        {
            return Value(data, name) as Dictionary<string, object>;
        }

        internal static string String(Dictionary<string, object> data, string name) { return Value(data, name) as string; }
    }
}
