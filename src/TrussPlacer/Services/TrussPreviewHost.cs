using System;
using System.IO;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace TrussPlacer.Services
{
    public class TrussPreviewHost : IDisposable
    {
        public const int DefaultPort = 17864;

        private static readonly Regex OverrideRegex = new Regex(
            "\"id\"\\s*:\\s*\"([^\"]+)\"[\\s\\S]*?\"familyId\"\\s*:\\s*\"([^\"]*)\"|\"familyId\"\\s*:\\s*\"([^\"]*)\"[\\s\\S]*?\"id\"\\s*:\\s*\"([^\"]+)\"",
            RegexOptions.Compiled | RegexOptions.CultureInvariant);

        private readonly object _gate = new object();
        private HttpListener _listener;
        private CancellationTokenSource _cts;
        private string _sceneJson = "{\"format\":\"trussplacer-scene/v2\",\"elements\":[],\"families\":{\"framing\":[],\"columns\":[]}}";
        private bool _disposed;

        public Action<string, string> FamilyOverrideApplied { get; set; }

        public int Port { get; private set; } = DefaultPort;

        public bool IsRunning
        {
            get { return _listener != null && _listener.IsListening; }
        }

        public string BaseUrl
        {
            get { return "http://127.0.0.1:" + Port + "/"; }
        }

        public string ViewerUrl
        {
            get { return BaseUrl; }
        }

        public string ApiTrussUrl
        {
            get { return BaseUrl + "api/truss"; }
        }

        public void UpdateSceneJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("JSON is empty.", nameof(json));

            lock (_gate)
            {
                _sceneJson = json;
            }
        }

        public void UpdateTrussJson(string json)
        {
            UpdateSceneJson(json);
        }

        public void Start(int preferredPort = DefaultPort)
        {
            if (IsRunning)
                return;

            Exception last = null;
            for (var attempt = 0; attempt < 8; attempt++)
            {
                var port = preferredPort + attempt;
                var listener = new HttpListener();
                listener.Prefixes.Add("http://127.0.0.1:" + port + "/");
                try
                {
                    listener.Start();
                    Port = port;
                    _listener = listener;
                    _cts = new CancellationTokenSource();
                    var token = _cts.Token;
                    Task.Run(() => LoopAsync(listener, token), token);
                    return;
                }
                catch (Exception ex)
                {
                    last = ex;
                    listener.Close();
                }
            }

            throw new InvalidOperationException(
                "Не удалось запустить локальный 3D-просмотрщик (порт занят).", last);
        }

        public void Stop()
        {
            try { _cts?.Cancel(); } catch { }
            try { _listener?.Stop(); } catch { }
            try { _listener?.Close(); } catch { }
            _listener = null;
            _cts = null;
        }

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            Stop();
        }

        private async Task LoopAsync(HttpListener listener, CancellationToken token)
        {
            while (!token.IsCancellationRequested && listener.IsListening)
            {
                HttpListenerContext ctx;
                try
                {
                    ctx = await listener.GetContextAsync().ConfigureAwait(false);
                }
                catch (HttpListenerException)
                {
                    break;
                }
                catch (ObjectDisposedException)
                {
                    break;
                }

                _ = Task.Run(() => Handle(ctx), token);
            }
        }

        private void Handle(HttpListenerContext ctx)
        {
            try
            {
                var path = ctx.Request.Url != null ? ctx.Request.Url.AbsolutePath : "/";
                if (path == "/")
                    path = "/index.html";

                var method = ctx.Request.HttpMethod != null ? ctx.Request.HttpMethod : "GET";

                if (method.Equals("OPTIONS", StringComparison.OrdinalIgnoreCase))
                {
                    ctx.Response.StatusCode = 204;
                    AddCors(ctx);
                    ctx.Response.OutputStream.Close();
                    return;
                }

                if (IsApi(path, "/api/truss") || IsApi(path, "/api/scene"))
                {
                    if (method.Equals("GET", StringComparison.OrdinalIgnoreCase))
                    {
                        string json;
                        lock (_gate)
                        {
                            json = _sceneJson;
                        }

                        WriteText(ctx, 200, "application/json; charset=utf-8", json);
                        return;
                    }
                }

                if (IsApi(path, "/api/override") || IsApi(path, "/api/overrides"))
                {
                    if (method.Equals("POST", StringComparison.OrdinalIgnoreCase))
                    {
                        string body;
                        using (var reader = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
                        {
                            body = reader.ReadToEnd();
                        }

                        string id;
                        string familyId;
                        if (!TryParseOverride(body, out id, out familyId))
                        {
                            WriteText(ctx, 400, "application/json; charset=utf-8",
                                "{\"ok\":false,\"error\":\"Expected {\\\"id\\\",\\\"familyId\\\"}\"}");
                            return;
                        }

                        try
                        {
                            if (FamilyOverrideApplied != null)
                                FamilyOverrideApplied(id, familyId != null ? familyId : string.Empty);
                        }
                        catch (Exception ex)
                        {
                            WriteText(ctx, 500, "application/json; charset=utf-8",
                                "{\"ok\":false,\"error\":\"" + EscapeJson(ex.Message) + "\"}");
                            return;
                        }

                        WriteText(ctx, 200, "application/json; charset=utf-8",
                            "{\"ok\":true,\"id\":\"" + EscapeJson(id) + "\",\"familyId\":\"" + EscapeJson(familyId) + "\"}");
                        return;
                    }
                }

                if (IsApi(path, "/api/health"))
                {
                    WriteText(ctx, 200, "application/json; charset=utf-8", "{\"ok\":true}");
                    return;
                }

                if (!method.Equals("GET", StringComparison.OrdinalIgnoreCase) &&
                    !method.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
                {
                    WriteText(ctx, 405, "text/plain; charset=utf-8", "Method not allowed");
                    return;
                }

                var relative = path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
                if (relative.Contains(".."))
                {
                    WriteText(ctx, 400, "text/plain; charset=utf-8", "Bad path");
                    return;
                }

                var root = ResolveViewerRoot();
                var full = Path.Combine(root, relative);
                if (!File.Exists(full))
                {
                    WriteText(ctx, 404, "text/plain; charset=utf-8", "Not found: " + path);
                    return;
                }

                var bytes = File.ReadAllBytes(full);
                ctx.Response.StatusCode = 200;
                ctx.Response.ContentType = GuessContentType(full);
                ctx.Response.ContentLength64 = bytes.Length;
                AddCors(ctx);
                if (!method.Equals("HEAD", StringComparison.OrdinalIgnoreCase))
                    ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);

                ctx.Response.OutputStream.Close();
            }
            catch
            {
                ctx.Response.Abort();
            }
        }

        private static bool IsApi(string path, string api)
        {
            return string.Equals(path, api, StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(path, api + "/", StringComparison.OrdinalIgnoreCase);
        }

        private static bool TryParseOverride(string body, out string id, out string familyId)
        {
            id = string.Empty;
            familyId = null;
            if (string.IsNullOrWhiteSpace(body))
                return false;

            var m = OverrideRegex.Match(body);
            if (!m.Success)
                return false;

            if (m.Groups[1].Success)
            {
                id = m.Groups[1].Value;
                familyId = m.Groups[2].Value;
                return !string.IsNullOrWhiteSpace(id);
            }

            if (m.Groups[4].Success)
            {
                id = m.Groups[4].Value;
                familyId = m.Groups[3].Value;
                return !string.IsNullOrWhiteSpace(id);
            }

            return false;
        }

        private static void WriteText(HttpListenerContext ctx, int code, string contentType, string body)
        {
            var bytes = Encoding.UTF8.GetBytes(body);
            ctx.Response.StatusCode = code;
            ctx.Response.ContentType = contentType;
            ctx.Response.ContentLength64 = bytes.Length;
            AddCors(ctx);
            ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
            ctx.Response.OutputStream.Close();
        }

        private static void AddCors(HttpListenerContext ctx)
        {
            ctx.Response.Headers["Access-Control-Allow-Origin"] = "*";
            ctx.Response.Headers["Access-Control-Allow-Methods"] = "GET, POST, OPTIONS";
            ctx.Response.Headers["Access-Control-Allow-Headers"] = "Content-Type";
            ctx.Response.Headers["Cache-Control"] = "no-store";
        }

        private static string GuessContentType(string path)
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".html")
                return "text/html; charset=utf-8";
            if (ext == ".js")
                return "text/javascript; charset=utf-8";
            if (ext == ".css")
                return "text/css; charset=utf-8";
            if (ext == ".json")
                return "application/json; charset=utf-8";
            if (ext == ".svg")
                return "image/svg+xml";
            if (ext == ".png")
                return "image/png";

            return "application/octet-stream";
        }

        private static string EscapeJson(string value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            return value
                .Replace("\\", "\\\\")
                .Replace("\"", "\\\"");
        }

        private static string ResolveViewerRoot()
        {
            var asm = Assembly.GetExecutingAssembly().Location;
            var dir = Path.GetDirectoryName(asm);
            if (dir == null)
                dir = ".";

            var candidate = Path.Combine(dir, "viewer");
            if (Directory.Exists(candidate))
                return candidate;

            var projectViewer = Path.GetFullPath(Path.Combine(dir, "..", "..", "viewer"));
            if (Directory.Exists(projectViewer))
                return projectViewer;

            return candidate;
        }
    }
}
