using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace WifiAwingAutoConnect
{
    internal static class NativeMethods
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_FRAMECHANGED = 0x0020;

        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_20 = 20;
        private const int DWMWA_USE_IMMERSIVE_DARK_MODE_19 = 19;

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(
            IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void EnableDarkTitleBar(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return;
            try
            {
                int val = 1;
                if (DwmSetWindowAttribute(hWnd, DWMWA_USE_IMMERSIVE_DARK_MODE_20, ref val, sizeof(int)) != 0)
                {
                    DwmSetWindowAttribute(hWnd, DWMWA_USE_IMMERSIVE_DARK_MODE_19, ref val, sizeof(int));
                }
            }
            catch { }
        }

        public static void ApplyOverlayStyle(IntPtr hWnd, bool clickThrough)
        {
            if (hWnd == IntPtr.Zero) return;
            int ex = GetWindowLong(hWnd, GWL_EXSTYLE);
            ex |= WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_LAYERED;
            if (clickThrough) ex |= WS_EX_TRANSPARENT;
            else ex &= ~WS_EX_TRANSPARENT;
            SetWindowLong(hWnd, GWL_EXSTYLE, ex);
            SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }

        public static void KeepTopmostNoActivate(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return;
            SetWindowPos(hWnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
    }

    internal static class AppConfig
    {
        public const string AppName = "WiFi Awing";
        public const string MutexName = "Global\\WifiAwingAutoConnect_CS_Lock";
        public const string RegAppKey = @"Software\WifiAwingAutoConnect";
        public const string RegRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string RegRunValue = "WifiAwingAutoConnect";

        public const string DefaultUsername = "inet_15m-15m";
        public const string GatewayHost = "192.168.200.1";
        public const int GatewayPort = 80;
        public const string GatewayLoginUrl = "http://192.168.200.1/login";
        public const string GatewayEntryUrl = "http://192.168.200.1/login?dst=http%3A%2F%2Fwww.msftconnecttest.com%2Fredirect";
        public const string PortalProbeUrl = "http://www.msftconnecttest.com/redirect";
        public const string FallbackAwingLogin = "http://v1.awingconnect.vn/login";
        public const string FallbackSuccessUrl = "http://v1.awingconnect.vn/Success";

        public const int SessionDurationSeconds = 15 * 60;
        public const int NearExpiryWindowSeconds = 20;
        public const int FailNotifyThreshold = 5;
        public const int DefaultAdWaitMs = 6500;
        public const int MaxAdWaitMs = 15000;

        public const string UserAgent =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0.0.0 Safari/537.36";

        public static int WarnBeforeExpirySeconds = 45;

        public static readonly Color BgColor = ColorTranslator.FromHtml("#0D1017");
        public static readonly Color CardColor = ColorTranslator.FromHtml("#151922");
        public static readonly Color InputColor = ColorTranslator.FromHtml("#0F131B");
        public static readonly Color BorderColor = ColorTranslator.FromHtml("#232A38");
        public static readonly Color HoverColor = ColorTranslator.FromHtml("#1E2433");
        public static readonly Color TextColor = ColorTranslator.FromHtml("#F1F5F9");
        public static readonly Color MutedColor = ColorTranslator.FromHtml("#7C879B");
        public static readonly Color OnlineColor = ColorTranslator.FromHtml("#10B981");
        public static readonly Color OfflineColor = ColorTranslator.FromHtml("#EF4444");
        public static readonly Color ConnectingColor = ColorTranslator.FromHtml("#F59E0B");
        public static readonly Color WaitingColor = ColorTranslator.FromHtml("#64748B");
    }

    internal static class UiHelpers
    {
        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            if (radius <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal class RoundedCard : Panel
    {
        public int CornerRadius;
        public Color FillColor;
        public Color StrokeColor;
        public int DividerY;

        public RoundedCard()
        {
            CornerRadius = 10;
            FillColor = AppConfig.CardColor;
            StrokeColor = AppConfig.BorderColor;
            DividerY = -1;
            this.DoubleBuffered = true;
            this.BackColor = AppConfig.BgColor;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = UiHelpers.CreateRoundedRect(rect, CornerRadius))
            using (SolidBrush fill = new SolidBrush(FillColor))
            using (Pen border = new Pen(StrokeColor, 1F))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }
            if (DividerY > 0)
            {
                using (Pen div = new Pen(StrokeColor, 1F))
                {
                    e.Graphics.DrawLine(div, 12, DividerY, this.Width - 13, DividerY);
                }
            }
        }
    }

    internal class ModernToggle : Control
    {
        private bool isChecked;
        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                this.Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        public void SetCheckedSilent(bool value)
        {
            if (isChecked == value) return;
            isChecked = value;
            this.Invalidate();
        }

        public ModernToggle()
        {
            this.Size = new Size(34, 18);
            this.Cursor = Cursors.Hand;
            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            this.Checked = !this.Checked;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color trackColor = isChecked ? AppConfig.OnlineColor : ColorTranslator.FromHtml("#2A3244");
            Rectangle track = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = UiHelpers.CreateRoundedRect(track, (this.Height - 1) / 2))
            using (SolidBrush brush = new SolidBrush(trackColor))
            {
                e.Graphics.FillPath(brush, path);
            }

            int knobSize = this.Height - 4;
            int knobX = isChecked ? (this.Width - knobSize - 2) : 2;
            using (SolidBrush knob = new SolidBrush(Color.White))
            {
                e.Graphics.FillEllipse(knob, knobX, 2, knobSize, knobSize);
            }
        }
    }

    internal class FlatButton : Control
    {
        private bool hovered;
        private bool pressed;
        public Color NormalBg;
        public Color HoverBg;
        public Color BorderCol;
        public Color TextCol;
        public int CornerRadius;

        public FlatButton()
        {
            NormalBg = AppConfig.CardColor;
            HoverBg = AppConfig.HoverColor;
            BorderCol = AppConfig.BorderColor;
            TextCol = AppConfig.TextColor;
            CornerRadius = 7;
            this.Cursor = Cursors.Hand;
            this.Font = new Font("Segoe UI", 8.5F, FontStyle.Regular);
            this.SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.UserPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; pressed = false; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); if (e.Button == MouseButtons.Left) { pressed = true; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); pressed = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color bg = pressed ? AppConfig.BorderColor : (hovered ? HoverBg : NormalBg);
            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = UiHelpers.CreateRoundedRect(rect, CornerRadius))
            using (SolidBrush fill = new SolidBrush(bg))
            using (Pen border = new Pen(BorderCol, 1F))
            {
                e.Graphics.FillPath(fill, path);
                e.Graphics.DrawPath(border, path);
            }
            TextRenderer.DrawText(
                e.Graphics, this.Text, this.Font, this.ClientRectangle, TextCol,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    internal class UserSettings
    {
        public bool ShowOverlay;
        public bool ClickThrough;
        public bool Notifications;
        public int WarnSeconds;
        public int OverlayX;
        public int OverlayY;

        public static UserSettings Load()
        {
            UserSettings s = new UserSettings();
            s.ShowOverlay = true;
            s.ClickThrough = false;
            s.Notifications = true;
            s.WarnSeconds = 45;
            s.OverlayX = 24;
            s.OverlayY = 24;

            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AppConfig.RegAppKey))
                {
                    if (key != null)
                    {
                        s.ShowOverlay = Convert.ToInt32(key.GetValue("show_overlay", 1)) != 0;
                        s.ClickThrough = Convert.ToInt32(key.GetValue("click_through", 0)) != 0;
                        s.Notifications = Convert.ToInt32(key.GetValue("notifications", 1)) != 0;
                        s.WarnSeconds = Convert.ToInt32(key.GetValue("warn_seconds", 45));
                        s.OverlayX = Convert.ToInt32(key.GetValue("overlay_x", 24));
                        s.OverlayY = Convert.ToInt32(key.GetValue("overlay_y", 24));
                    }
                }
            }
            catch { }
            return s;
        }

        public static void SaveInt(string name, int val)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AppConfig.RegAppKey))
                {
                    if (key != null) key.SetValue(name, val, RegistryValueKind.DWord);
                }
            }
            catch { }
        }

        public static bool IsAutostartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AppConfig.RegRunKey))
                {
                    return key != null && key.GetValue(AppConfig.RegRunValue) != null;
                }
            }
            catch { return false; }
        }

        public static bool SetAutostart(bool enabled)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AppConfig.RegRunKey, true))
                {
                    if (key == null) return false;
                    if (enabled)
                    {
                        string cmd = "\"" + Application.ExecutablePath + "\" --minimized";
                        key.SetValue(AppConfig.RegRunValue, cmd, RegistryValueKind.String);
                    }
                    else
                    {
                        key.DeleteValue(AppConfig.RegRunValue, false);
                    }
                    return true;
                }
            }
            catch { return false; }
        }
    }

    internal class ParsedForm
    {
        public string Action;
        public string Method;
        public Dictionary<string, string> Inputs;

        public ParsedForm()
        {
            Action = "";
            Method = "get";
            Inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    internal class AwingPortalClient
    {
        private CookieContainer cookies;
        private readonly ManualResetEvent stopEvent;
        private readonly JavaScriptSerializer jsonSerializer;

        public AwingPortalClient(ManualResetEvent stopEvent)
        {
            this.stopEvent = stopEvent;
            this.cookies = new CookieContainer();
            this.jsonSerializer = new JavaScriptSerializer();
            try
            {
                ServicePointManager.Expect100Continue = false;
                ServicePointManager.SecurityProtocol =
                    (SecurityProtocolType)3072 | SecurityProtocolType.Tls11 | SecurityProtocolType.Tls;
            }
            catch { }
        }

        private class HttpResult
        {
            public int StatusCode;
            public string FinalUrl;
            public string Body;
        }

        private HttpResult HttpCall(string url, string method, string body, string contentType, Dictionary<string, string> extraHeaders, int timeoutMs)
        {
            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = method;
            req.Proxy = null;
            req.CookieContainer = cookies;
            req.UserAgent = AppConfig.UserAgent;
            req.Accept = "text/html,application/xhtml+xml,application/xml;q=0.9,*/*;q=0.8";
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.AllowAutoRedirect = true;
            req.KeepAlive = false;

            if (!string.IsNullOrEmpty(contentType)) req.ContentType = contentType;
            if (extraHeaders != null)
            {
                foreach (KeyValuePair<string, string> kv in extraHeaders)
                {
                    if (kv.Key.Equals("Referer", StringComparison.OrdinalIgnoreCase)) req.Referer = kv.Value;
                    else if (kv.Key.Equals("Accept", StringComparison.OrdinalIgnoreCase)) req.Accept = kv.Value;
                    else req.Headers[kv.Key] = kv.Value;
                }
            }

            if (body != null && method.Equals("POST", StringComparison.OrdinalIgnoreCase))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                req.ContentLength = bytes.Length;
                using (Stream s = req.GetRequestStream())
                {
                    s.Write(bytes, 0, bytes.Length);
                }
            }

            HttpWebResponse resp = null;
            try
            {
                resp = (HttpWebResponse)req.GetResponse();
            }
            catch (WebException wex)
            {
                resp = wex.Response as HttpWebResponse;
                if (resp == null) throw;
            }

            using (resp)
            using (Stream rs = resp.GetResponseStream())
            using (StreamReader sr = new StreamReader(rs, Encoding.UTF8))
            {
                HttpResult res = new HttpResult();
                res.StatusCode = (int)resp.StatusCode;
                res.FinalUrl = resp.ResponseUri != null ? resp.ResponseUri.AbsoluteUri : url;
                res.Body = sr.ReadToEnd();
                return res;
            }
        }

        private static string CompactText(string raw, int maxLen)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string clean = Regex.Replace(raw, "\\s+", " ").Trim();
            return clean.Length > maxLen ? clean.Substring(0, maxLen) + "..." : clean;
        }

        private static string ShortUrl(string url)
        {
            try
            {
                Uri u = new Uri(url);
                return u.Host + u.AbsolutePath;
            }
            catch
            {
                return url ?? "";
            }
        }

        private static bool IsGatewayHost(string url)
        {
            try
            {
                Uri u = new Uri(url);
                return u.Host.Equals(AppConfig.GatewayHost, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        private static bool IsExternalPortalUrl(string url)
        {
            try
            {
                Uri u = new Uri(url);
                if (!u.Scheme.Equals("http", StringComparison.OrdinalIgnoreCase) &&
                    !u.Scheme.Equals("https", StringComparison.OrdinalIgnoreCase))
                    return false;
                string h = u.Host.ToLowerInvariant();
                if (h == AppConfig.GatewayHost) return false;
                if (h.EndsWith("msftconnecttest.com") || h.EndsWith("msftncsi.com") || h == "www.google.com")
                    return false;
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string GetAttr(string tag, string attrName)
        {
            Match m = Regex.Match(tag,
                "\\b" + Regex.Escape(attrName) + "\\s*=\\s*(?:\"([^\"]*)\"|'([^']*)'|([^\\s>]+))",
                RegexOptions.IgnoreCase);
            if (!m.Success) return "";
            if (m.Groups[1].Success) return WebUtility.HtmlDecode(m.Groups[1].Value);
            if (m.Groups[2].Success) return WebUtility.HtmlDecode(m.Groups[2].Value);
            return WebUtility.HtmlDecode(m.Groups[3].Value);
        }

        private static Dictionary<string, string> ExtractAllInputs(string html)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(html, "<input\\b[^>]*>", RegexOptions.IgnoreCase))
            {
                string tag = m.Value;
                string name = GetAttr(tag, "name");
                string id = GetAttr(tag, "id");
                string val = GetAttr(tag, "value");
                if (!string.IsNullOrEmpty(name)) map[name] = val;
                if (!string.IsNullOrEmpty(id) && !map.ContainsKey(id)) map[id] = val;
            }
            return map;
        }

        private static List<ParsedForm> ExtractForms(string html)
        {
            List<ParsedForm> list = new List<ParsedForm>();
            foreach (Match fm in Regex.Matches(html, "<form\\b([^>]*)>(.*?)</form>", RegexOptions.IgnoreCase | RegexOptions.Singleline))
            {
                ParsedForm pf = new ParsedForm();
                string openTag = fm.Groups[1].Value;
                pf.Action = GetAttr(openTag, "action");
                string method = GetAttr(openTag, "method");
                pf.Method = string.IsNullOrEmpty(method) ? "get" : method.ToLowerInvariant();
                pf.Inputs = ExtractAllInputs(fm.Groups[2].Value);
                list.Add(pf);
            }
            return list;
        }

        private static string ResolveUrl(string baseUrl, string rel)
        {
            if (string.IsNullOrEmpty(rel)) return baseUrl;
            try { return new Uri(new Uri(baseUrl), rel).AbsoluteUri; }
            catch { return rel; }
        }

        private static string BuildFormEncoded(Dictionary<string, string> data)
        {
            StringBuilder sb = new StringBuilder();
            bool first = true;
            foreach (KeyValuePair<string, string> kv in data)
            {
                if (!first) sb.Append("&");
                sb.Append(Uri.EscapeDataString(kv.Key));
                sb.Append("=");
                sb.Append(Uri.EscapeDataString(kv.Value ?? ""));
                first = false;
            }
            return sb.ToString();
        }

        private static Dictionary<string, string> ParseQueryMap(string url)
        {
            Dictionary<string, string> map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string q = new Uri(url).Query;
                if (q.StartsWith("?")) q = q.Substring(1);
                string[] parts = q.Split(new char[] { '&' }, StringSplitOptions.RemoveEmptyEntries);
                foreach (string p in parts)
                {
                    int idx = p.IndexOf('=');
                    if (idx > 0)
                    {
                        string k = Uri.UnescapeDataString(p.Substring(0, idx).Replace('+', ' '));
                        string v = Uri.UnescapeDataString(p.Substring(idx + 1).Replace('+', ' '));
                        map[k] = v;
                    }
                }
            }
            catch { }
            return map;
        }

        private static string ExtractRedirect(string html, string baseUrl)
        {
            // Bắt thẻ <meta http-equiv="refresh"> không phụ thuộc thứ tự thuộc tính
            foreach (Match m in Regex.Matches(html, "<meta\\b[^>]*>", RegexOptions.IgnoreCase))
            {
                string tag = m.Value;
                if (GetAttr(tag, "http-equiv").Equals("refresh", StringComparison.OrdinalIgnoreCase))
                {
                    string content = GetAttr(tag, "content");
                    Match um = Regex.Match(content, "url\\s*=\\s*['\"]?([^'\"\\s;>]+)", RegexOptions.IgnoreCase);
                    if (um.Success) return ResolveUrl(baseUrl, um.Groups[1].Value);
                }
            }

            string[] jsPatterns = new string[]
            {
                "window\\.location(?:\\.href)?\\s*=\\s*[\"']([^\"']+)[\"']",
                "document\\.location(?:\\.href)?\\s*=\\s*[\"']([^\"']+)[\"']",
                "location\\.replace\\(\\s*[\"']([^\"']+)[\"']\\s*\\)",
                "location\\.assign\\(\\s*[\"']([^\"']+)[\"']\\s*\\)"
            };
            foreach (string pat in jsPatterns)
            {
                Match m = Regex.Match(html, pat, RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    string candidate = ResolveUrl(baseUrl, WebUtility.HtmlDecode(m.Groups[1].Value));
                    if (!candidate.Equals(baseUrl, StringComparison.OrdinalIgnoreCase))
                        return candidate;
                }
            }

            // Bắt trực tiếp liên kết máy chủ Awing nằm trong mã script nếu có
            Match aw = Regex.Match(html, "https?://[A-Za-z0-9._-]*awing[A-Za-z0-9._-]*(?:/[^\"'\\s<>]*)?", RegexOptions.IgnoreCase);
            if (aw.Success) return WebUtility.HtmlDecode(aw.Value);

            return null;
        }

        private static bool FindRouterAuthForm(string html, string baseUrl, out string actionUrl, out Dictionary<string, string> fields)
        {
            actionUrl = AppConfig.GatewayLoginUrl;
            fields = null;

            List<ParsedForm> forms = ExtractForms(html);
            foreach (ParsedForm f in forms)
            {
                if (f.Inputs.ContainsKey("password") && !string.IsNullOrEmpty(f.Inputs["password"]))
                {
                    actionUrl = string.IsNullOrEmpty(f.Action) ? AppConfig.GatewayLoginUrl : ResolveUrl(baseUrl, f.Action);
                    fields = new Dictionary<string, string>(f.Inputs, StringComparer.OrdinalIgnoreCase);
                    return true;
                }
            }

            Dictionary<string, string> all = ExtractAllInputs(html);
            if (all.ContainsKey("password") && !string.IsNullOrEmpty(all["password"]))
            {
                fields = all;
                return true;
            }
            return false;
        }

        private bool ExtractAuthFromObject(object obj, string baseUrl, out string actionUrl, out Dictionary<string, string> fields)
        {
            actionUrl = AppConfig.GatewayLoginUrl;
            fields = null;
            if (obj == null) return false;

            IDictionary<string, object> dict = obj as IDictionary<string, object>;
            if (dict != null)
            {
                if (dict.ContainsKey("captiveContext") && dict["captiveContext"] is IDictionary<string, object>)
                {
                    IDictionary<string, object> ctx = (IDictionary<string, object>)dict["captiveContext"];
                    string htmlPart = "";
                    if (ctx.ContainsKey("contentAuthenForm") && ctx["contentAuthenForm"] != null)
                        htmlPart = ctx["contentAuthenForm"].ToString();
                    else if (ctx.ContainsKey("html") && ctx["html"] != null)
                        htmlPart = ctx["html"].ToString();

                    if (!string.IsNullOrEmpty(htmlPart) && FindRouterAuthForm(htmlPart, baseUrl, out actionUrl, out fields))
                        return true;
                }

                if (dict.ContainsKey("password") && dict["password"] != null && !string.IsNullOrEmpty(dict["password"].ToString()))
                {
                    fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    fields["password"] = dict["password"].ToString();
                    fields["username"] = (dict.ContainsKey("username") && dict["username"] != null) ? dict["username"].ToString() : AppConfig.DefaultUsername;
                    fields["dst"] = (dict.ContainsKey("dst") && dict["dst"] != null) ? dict["dst"].ToString() : AppConfig.FallbackSuccessUrl;
                    fields["popup"] = "false";
                    if (dict.ContainsKey("loginUrl") && dict["loginUrl"] != null) actionUrl = dict["loginUrl"].ToString();
                    return true;
                }

                foreach (object val in dict.Values)
                {
                    if (ExtractAuthFromObject(val, baseUrl, out actionUrl, out fields))
                        return true;
                }
            }
            else if (obj is string)
            {
                string text = (string)obj;
                if (text.IndexOf("password", StringComparison.OrdinalIgnoreCase) >= 0)
                    return FindRouterAuthForm(text, baseUrl, out actionUrl, out fields);
            }
            return false;
        }

        private static List<string> ExtractVerifyEndpoints(string html, string baseUrl)
        {
            List<string> endpoints = new List<string>();
            Uri u = new Uri(baseUrl);
            string origin = u.Scheme + "://" + u.Authority;

            // Chỉ ghép /Home/VerifyUrl khi đã ở trên máy chủ cổng bên ngoài, không ghép vào 192.168.200.1
            if (IsExternalPortalUrl(baseUrl))
            {
                endpoints.Add(origin + "/Home/VerifyUrl");
            }

            foreach (Match m in Regex.Matches(html,
                "[\"']((?:https?://[^\"']+)?/[A-Za-z0-9_/-]*(?:VerifyUrl|Verify|Authen|Connect|Submit|GetPassword|Captive)[A-Za-z0-9_/-]*)[\"']",
                RegexOptions.IgnoreCase))
            {
                string raw = m.Groups[1].Value;
                if (raw.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
                    raw.EndsWith(".css", StringComparison.OrdinalIgnoreCase) ||
                    raw.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    continue;
                string cand = ResolveUrl(origin, raw);
                if (IsExternalPortalUrl(cand) && !endpoints.Contains(cand))
                {
                    endpoints.Add(cand);
                }
            }
            return endpoints;
        }

        private static string ExtractNextAdUrl(object payload, string baseUrl)
        {
            IDictionary<string, object> dict = payload as IDictionary<string, object>;
            if (dict == null) return null;
            string[] keys = new string[] { "redirectUrl", "nextUrl", "landingUrl", "adUrl", "url" };
            foreach (string k in keys)
            {
                if (dict.ContainsKey(k) && dict[k] != null)
                {
                    string v = dict[k].ToString();
                    if (v.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                        v.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                        v.StartsWith("/"))
                        return ResolveUrl(baseUrl, v);
                }
            }
            return null;
        }

        private static int ExtractAdWaitMs(string rawText)
        {
            if (string.IsNullOrEmpty(rawText)) return AppConfig.DefaultAdWaitMs;
            Match m = Regex.Match(rawText, "(?:countdown|timeWait|waitTime|adTime|delaySeconds|duration)[\"']?\\s*[:=]\\s*(\\d+(?:\\.\\d+)?)", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                double val;
                if (double.TryParse(m.Groups[1].Value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out val))
                {
                    if (val > 100) val /= 1000.0;
                    int ms = (int)((val + 0.5) * 1000);
                    if (ms >= 1000 && ms <= AppConfig.MaxAdWaitMs) return ms;
                }
            }
            return AppConfig.DefaultAdWaitMs;
        }

        private bool OpenAwingLanding(Action<string> log, out string awingUrl, out string awingBody)
        {
            awingUrl = null;
            awingBody = null;
            string[] entries = new string[]
            {
                AppConfig.GatewayEntryUrl,
                AppConfig.GatewayLoginUrl,
                AppConfig.PortalProbeUrl
            };

            string lastUrl = null;
            string lastBody = null;

            foreach (string entry in entries)
            {
                try
                {
                    HttpResult res = HttpCall(entry, "GET", null, null, null, 3500);
                    lastUrl = res.FinalUrl;
                    lastBody = res.Body;

                    if (IsExternalPortalUrl(res.FinalUrl))
                    {
                        awingUrl = res.FinalUrl;
                        awingBody = res.Body;
                        log("Trang cổng: " + ShortUrl(awingUrl));
                        return true;
                    }

                    // 1) Trang router đã chứa sẵn mật khẩu đăng nhập cục bộ
                    string dummyAct;
                    Dictionary<string, string> dummyFields;
                    if (FindRouterAuthForm(res.Body, res.FinalUrl, out dummyAct, out dummyFields))
                    {
                        awingUrl = res.FinalUrl;
                        awingBody = res.Body;
                        return true;
                    }

                    // 2) Trang router có form chuyển sang máy chủ cổng bên ngoài
                    foreach (ParsedForm f in ExtractForms(res.Body))
                    {
                        string act = ResolveUrl(res.FinalUrl, f.Action);
                        if (IsExternalPortalUrl(act))
                        {
                            Dictionary<string, string> h = new Dictionary<string, string>();
                            h["Referer"] = res.FinalUrl;
                            HttpResult r2;
                            if (f.Method == "post")
                                r2 = HttpCall(act, "POST", BuildFormEncoded(f.Inputs), "application/x-www-form-urlencoded", h, 4000);
                            else
                            {
                                string qs = BuildFormEncoded(f.Inputs);
                                string target = (!string.IsNullOrEmpty(qs) && act.IndexOf('?') < 0) ? (act + "?" + qs) : act;
                                r2 = HttpCall(target, "GET", null, null, h, 4000);
                            }
                            awingUrl = r2.FinalUrl;
                            awingBody = r2.Body;
                            log("Chuyển form tới: " + ShortUrl(awingUrl));
                            return true;
                        }
                    }

                    // 3) Trang router kiểu MikroTik chứa input ẩn serial/client_mac/client_ip
                    Dictionary<string, string> inp = ExtractAllInputs(res.Body);
                    if (inp.ContainsKey("serial") && inp.ContainsKey("client_mac") && inp.ContainsKey("client_ip"))
                    {
                        string chapId = inp.ContainsKey("chap-id") ? inp["chap-id"] : (inp.ContainsKey("chap_id") ? inp["chap_id"] : "");
                        string chapCh = inp.ContainsKey("chap-challenge") ? inp["chap-challenge"] : (inp.ContainsKey("chap_challenge") ? inp["chap_challenge"] : "");
                        Dictionary<string, string> q = new Dictionary<string, string>();
                        q["serial"] = inp["serial"];
                        q["client_mac"] = inp["client_mac"];
                        q["client_ip"] = inp["client_ip"];
                        q["userurl"] = inp.ContainsKey("userurl") ? inp["userurl"] : "";
                        q["login_url"] = (inp.ContainsKey("login_url") && !string.IsNullOrEmpty(inp["login_url"])) ? inp["login_url"] : AppConfig.GatewayLoginUrl;
                        q["chap_id"] = chapId;
                        q["chap_challenge"] = chapCh;

                        string target = AppConfig.FallbackAwingLogin + "?" + BuildFormEncoded(q);
                        Dictionary<string, string> h = new Dictionary<string, string>();
                        h["Referer"] = res.FinalUrl;
                        HttpResult r2 = HttpCall(target, "GET", null, null, h, 4000);
                        awingUrl = r2.FinalUrl;
                        awingBody = r2.Body;
                        log("Mở trang Awing: " + ShortUrl(awingUrl));
                        return true;
                    }

                    // 4) Chuyển hướng bằng thẻ meta refresh, JS hoặc liên kết Awing nhúng
                    string redir = ExtractRedirect(res.Body, res.FinalUrl);
                    if (!string.IsNullOrEmpty(redir))
                    {
                        Dictionary<string, string> h = new Dictionary<string, string>();
                        h["Referer"] = res.FinalUrl;
                        HttpResult r2 = HttpCall(redir, "GET", null, null, h, 4000);
                        awingUrl = r2.FinalUrl;
                        awingBody = r2.Body;
                        log("Chuyển hướng tới: " + ShortUrl(awingUrl));
                        return true;
                    }
                }
                catch (Exception ex)
                {
                    log("Lỗi mở " + ShortUrl(entry) + ": " + ex.Message);
                }
            }

            if (!string.IsNullOrEmpty(lastBody))
            {
                log("Kẹt tại " + ShortUrl(lastUrl) + " | HTML: " + CompactText(lastBody, 180));
            }
            return false;
        }

        private bool CallVerifyApi(List<string> endpoints, string awingUrl, string csrfToken, Action<string> log,
            out string actionUrl, out Dictionary<string, string> fields, out object lastPayload, out string lastRaw, out int lastStatus)
        {
            actionUrl = AppConfig.GatewayLoginUrl;
            fields = null;
            lastPayload = null;
            lastRaw = "";
            lastStatus = 0;

            Uri u = new Uri(awingUrl);
            string origin = u.Scheme + "://" + u.Authority;
            Dictionary<string, string> qMap = ParseQueryMap(awingUrl);

            Dictionary<string, string> headers = new Dictionary<string, string>();
            headers["Accept"] = "application/json, text/javascript, */*; q=0.01";
            headers["Origin"] = origin;
            headers["Referer"] = awingUrl;
            headers["X-Requested-With"] = "XMLHttpRequest";
            if (!string.IsNullOrEmpty(csrfToken))
            {
                headers["RequestVerificationToken"] = csrfToken;
                headers["X-CSRF-TOKEN"] = csrfToken;
            }

            foreach (string ep in endpoints)
            {
                try
                {
                    HttpResult res = HttpCall(ep, "POST", "{}", "application/json; charset=UTF-8", headers, 4000);
                    lastStatus = res.StatusCode;
                    lastRaw = res.Body;
                    try { lastPayload = jsonSerializer.DeserializeObject(res.Body); }
                    catch { lastPayload = res.Body; }

                    if (ExtractAuthFromObject(lastPayload, awingUrl, out actionUrl, out fields))
                        return true;

                    if (qMap.Count > 0 && (res.StatusCode == 200 || res.StatusCode == 400))
                    {
                        string qJson = jsonSerializer.Serialize(qMap);
                        HttpResult res2 = HttpCall(ep, "POST", qJson, "application/json; charset=UTF-8", headers, 4000);
                        lastStatus = res2.StatusCode;
                        lastRaw = res2.Body;
                        try { lastPayload = jsonSerializer.DeserializeObject(res2.Body); }
                        catch { lastPayload = res2.Body; }

                        if (ExtractAuthFromObject(lastPayload, awingUrl, out actionUrl, out fields))
                            return true;
                    }

                    log("API " + ShortUrl(ep) + " -> HTTP " + lastStatus);
                }
                catch (Exception ex)
                {
                    log("Lỗi API " + ShortUrl(ep) + ": " + ex.Message);
                }
            }
            return false;
        }

        public bool PerformLoginCycle(Action<string> log)
        {
            cookies = new CookieContainer();
            log("Khởi tạo phiên cổng Awing...");

            string awingUrl;
            string awingBody;
            if (!OpenAwingLanding(log, out awingUrl, out awingBody))
            {
                return false;
            }

            string actionUrl;
            Dictionary<string, string> fields;
            if (!FindRouterAuthForm(awingBody, awingUrl, out actionUrl, out fields))
            {
                if (IsGatewayHost(awingUrl))
                {
                    log("Trang bộ định tuyến không có form chuyển sang Awing: " + CompactText(awingBody, 160));
                    return false;
                }

                Dictionary<string, string> awInputs = ExtractAllInputs(awingBody);
                string csrf = awInputs.ContainsKey("__RequestVerificationToken") ? awInputs["__RequestVerificationToken"] : "";
                List<string> endpoints = ExtractVerifyEndpoints(awingBody, awingUrl);
                if (endpoints.Count == 0)
                {
                    log("Không tìm thấy API xác thực trên " + ShortUrl(awingUrl));
                    return false;
                }

                object payload;
                string rawResp;
                int apiStatus;
                if (!CallVerifyApi(endpoints, awingUrl, csrf, log, out actionUrl, out fields, out payload, out rawResp, out apiStatus))
                {
                    if (stopEvent.WaitOne(0)) return false;

                    string nextUrl = ExtractNextAdUrl(payload, awingUrl);
                    if (!string.IsNullOrEmpty(nextUrl) && !nextUrl.Equals(awingUrl, StringComparison.OrdinalIgnoreCase))
                    {
                        log("Nạp bước quảng cáo: " + ShortUrl(nextUrl));
                        try
                        {
                            Dictionary<string, string> h = new Dictionary<string, string>();
                            h["Referer"] = awingUrl;
                            HttpResult nr = HttpCall(nextUrl, "GET", null, null, h, 4000);
                            awingUrl = nr.FinalUrl;
                            awingBody = nr.Body;
                            FindRouterAuthForm(awingBody, awingUrl, out actionUrl, out fields);
                            endpoints = ExtractVerifyEndpoints(awingBody, awingUrl);
                        }
                        catch { }
                    }

                    if (fields == null)
                    {
                        if (apiStatus == 404)
                        {
                            log("Cổng đổi đường dẫn API. Phản hồi: " + CompactText(rawResp, 120));
                            return false;
                        }

                        int waitMs = ExtractAdWaitMs(!string.IsNullOrEmpty(rawResp) ? rawResp : awingBody);
                        log(string.Format("Đang chờ quảng cáo {0:0.0} giây...", waitMs / 1000.0));
                        if (stopEvent.WaitOne(waitMs)) return false;

                        if (!CallVerifyApi(endpoints, awingUrl, csrf, log, out actionUrl, out fields, out payload, out rawResp, out apiStatus))
                        {
                            log("Không lấy được mật khẩu. Phản hồi: " + CompactText(rawResp, 140));
                            return false;
                        }
                    }
                }
            }

            string postUrl = (!string.IsNullOrEmpty(actionUrl) && actionUrl.IndexOf(AppConfig.GatewayHost, StringComparison.OrdinalIgnoreCase) >= 0)
                ? actionUrl : AppConfig.GatewayLoginUrl;

            if (!fields.ContainsKey("username") || string.IsNullOrEmpty(fields["username"]))
                fields["username"] = AppConfig.DefaultUsername;
            if (!fields.ContainsKey("dst") || string.IsNullOrEmpty(fields["dst"]))
                fields["dst"] = AppConfig.FallbackSuccessUrl;
            if (!fields.ContainsKey("popup"))
                fields["popup"] = "false";

            log("Gửi xác thực '" + fields["username"] + "' về bộ định tuyến...");
            try
            {
                Dictionary<string, string> h = new Dictionary<string, string>();
                h["Referer"] = awingUrl;
                HttpResult pr = HttpCall(postUrl, "POST", BuildFormEncoded(fields), "application/x-www-form-urlencoded", h, 3000);
                log("Mã phản hồi bộ định tuyến: " + pr.StatusCode);
            }
            catch (Exception ex)
            {
                log("Lỗi gửi đăng nhập: " + ex.Message);
            }

            DateTime deadline = DateTime.UtcNow.AddSeconds(3.0);
            while (DateTime.UtcNow < deadline && !stopEvent.WaitOne(0))
            {
                if (CheckInternet(1000))
                {
                    log("Kết nối Internet thành công.");
                    return true;
                }
                Thread.Sleep(250);
            }

            log("Chưa xác nhận được Internet.");
            return false;
        }

        public static bool IsOnAwingNetwork()
        {
            try
            {
                using (TcpClient client = new TcpClient())
                {
                    IAsyncResult ar = client.BeginConnect(AppConfig.GatewayHost, AppConfig.GatewayPort, null, null);
                    if (ar.AsyncWaitHandle.WaitOne(500))
                    {
                        client.EndConnect(ar);
                        return true;
                    }
                }
            }
            catch { }
            return false;
        }

        public static bool CheckInternet(int timeoutMs)
        {
            string[] urls = new string[]
            {
                "http://www.google.com/generate_204",
                "http://www.msftconnecttest.com/connecttest.txt"
            };
            for (int i = 0; i < urls.Length; i++)
            {
                try
                {
                    HttpWebRequest req = (HttpWebRequest)WebRequest.Create(urls[i]);
                    req.Method = "GET";
                    req.Proxy = null;
                    req.KeepAlive = false;
                    req.Timeout = timeoutMs;
                    req.ReadWriteTimeout = timeoutMs;
                    req.AllowAutoRedirect = false;
                    req.UserAgent = AppConfig.UserAgent;
                    using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                    {
                        if (i == 0 && (int)resp.StatusCode == 204) return true;
                        if (i == 1 && (int)resp.StatusCode == 200)
                        {
                            using (StreamReader sr = new StreamReader(resp.GetResponseStream()))
                            {
                                if (sr.ReadToEnd().IndexOf("Microsoft Connect Test", StringComparison.Ordinal) >= 0)
                                    return true;
                            }
                        }
                    }
                }
                catch { }
            }
            return false;
        }
    }

    internal class CountdownOverlay : Form
    {
        private readonly Font timeFont = new Font("Consolas", 12.5F, FontStyle.Bold);
        private System.Windows.Forms.Timer tickTimer;
        private System.Windows.Forms.Timer zOrderTimer;
        private DateTime? expiryUtc;
        private string lastText = "--:--";
        private Color lastColor = AppConfig.MutedColor;
        private bool clickThrough;
        private bool dragging;
        private Point dragStart;
        private readonly Action onHiddenByUser;
        private readonly Action onToggleClickThroughByUser;

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST;
                if (clickThrough) cp.ExStyle |= NativeMethods.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        public CountdownOverlay(int x, int y, bool clickThrough, Action onHiddenByUser, Action onToggleClickThroughByUser)
        {
            this.clickThrough = clickThrough;
            this.onHiddenByUser = onHiddenByUser;
            this.onToggleClickThroughByUser = onToggleClickThroughByUser;

            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.Location = new Point(x, y);
            this.Size = new Size(76, 28);
            this.BackColor = AppConfig.BgColor;
            this.Opacity = 0.88;
            this.DoubleBuffered = true;
            this.Cursor = Cursors.SizeAll;

            using (GraphicsPath regionPath = UiHelpers.CreateRoundedRect(new Rectangle(0, 0, this.Width, this.Height), 8))
            {
                this.Region = new Region(regionPath);
            }

            ContextMenuStrip ctx = new ContextMenuStrip();
            ctx.Items.Add("Khóa xuyên chuột", null, delegate
            {
                if (this.onToggleClickThroughByUser != null) this.onToggleClickThroughByUser();
            });
            ctx.Items.Add("Ẩn đồng hồ", null, delegate
            {
                this.Hide();
                if (this.onHiddenByUser != null) this.onHiddenByUser();
            });
            this.ContextMenuStrip = ctx;

            tickTimer = new System.Windows.Forms.Timer();
            tickTimer.Interval = 500;
            tickTimer.Tick += delegate { RefreshTimeState(); };
            tickTimer.Start();

            zOrderTimer = new System.Windows.Forms.Timer();
            zOrderTimer.Interval = 1500;
            zOrderTimer.Tick += delegate
            {
                if (this.Visible) NativeMethods.KeepTopmostNoActivate(this.Handle);
            };
            zOrderTimer.Start();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                dragging = true;
                dragStart = e.Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging)
            {
                Point screenPos = this.PointToScreen(e.Location);
                this.Location = new Point(screenPos.X - dragStart.X, screenPos.Y - dragStart.Y);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragging)
            {
                dragging = false;
                UserSettings.SaveInt("overlay_x", this.Location.X);
                UserSettings.SaveInt("overlay_y", this.Location.Y);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = UiHelpers.CreateRoundedRect(rect, 7))
            using (SolidBrush bg = new SolidBrush(ColorTranslator.FromHtml("#11141D")))
            using (Pen border = new Pen(ColorTranslator.FromHtml("#2B3345"), 1F))
            {
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(border, path);
            }
            TextRenderer.DrawText(
                e.Graphics, lastText, timeFont, this.ClientRectangle, lastColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        public void SetExpiry(DateTime? utcTime)
        {
            expiryUtc = utcTime;
            RefreshTimeState();
        }

        public void SetClickThrough(bool enabled)
        {
            clickThrough = enabled;
            if (this.IsHandleCreated) NativeMethods.ApplyOverlayStyle(this.Handle, clickThrough);
        }

        public void ShowOverlay()
        {
            if (!this.Visible) this.Show();
            NativeMethods.ApplyOverlayStyle(this.Handle, clickThrough);
            RefreshTimeState();
        }

        private void RefreshTimeState()
        {
            string nextText;
            Color nextColor;
            if (!expiryUtc.HasValue)
            {
                nextText = "--:--";
                nextColor = AppConfig.MutedColor;
            }
            else
            {
                int rem = Math.Max(0, (int)(expiryUtc.Value - DateTime.UtcNow).TotalSeconds);
                nextText = string.Format("{0:00}:{1:00}", rem / 60, rem % 60);
                if (rem <= 10) nextColor = AppConfig.OfflineColor;
                else if (rem <= AppConfig.WarnBeforeExpirySeconds) nextColor = AppConfig.ConnectingColor;
                else nextColor = AppConfig.OnlineColor;
            }

            if (nextText != lastText || nextColor != lastColor)
            {
                lastText = nextText;
                lastColor = nextColor;
                if (this.Visible) this.Invalidate();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (tickTimer != null) tickTimer.Dispose();
                if (zOrderTimer != null) zOrderTimer.Dispose();
                timeFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal class ToastForm : Form
    {
        private Label msgLabel;
        private System.Windows.Forms.Timer hideTimer;

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_TOOLWINDOW |
                              NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_LAYERED;
                return cp;
            }
        }

        public ToastForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.ShowInTaskbar = false;
            this.TopMost = true;
            this.StartPosition = FormStartPosition.Manual;
            this.Size = new Size(280, 62);
            this.BackColor = AppConfig.CardColor;
            this.Opacity = 0.94;
            this.DoubleBuffered = true;

            using (GraphicsPath rp = UiHelpers.CreateRoundedRect(new Rectangle(0, 0, this.Width, this.Height), 8))
            {
                this.Region = new Region(rp);
            }

            Label title = new Label();
            title.Text = "WiFi Awing";
            title.Font = new Font("Segoe UI", 8.5F, FontStyle.Bold);
            title.ForeColor = AppConfig.ConnectingColor;
            title.BackColor = Color.Transparent;
            title.Location = new Point(14, 8);
            title.AutoSize = true;
            this.Controls.Add(title);

            msgLabel = new Label();
            msgLabel.Font = new Font("Segoe UI", 8.5F);
            msgLabel.ForeColor = AppConfig.TextColor;
            msgLabel.BackColor = Color.Transparent;
            msgLabel.Location = new Point(14, 26);
            msgLabel.Size = new Size(254, 30);
            this.Controls.Add(msgLabel);

            hideTimer = new System.Windows.Forms.Timer();
            hideTimer.Interval = 5500;
            hideTimer.Tick += delegate { hideTimer.Stop(); this.Hide(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rect = new Rectangle(0, 0, this.Width - 1, this.Height - 1);
            using (GraphicsPath path = UiHelpers.CreateRoundedRect(rect, 7))
            using (SolidBrush bg = new SolidBrush(AppConfig.CardColor))
            using (Pen border = new Pen(AppConfig.BorderColor, 1F))
            {
                e.Graphics.FillPath(bg, path);
                e.Graphics.DrawPath(border, path);
            }
            using (SolidBrush bar = new SolidBrush(AppConfig.ConnectingColor))
            {
                e.Graphics.FillRectangle(bar, 0, 0, 4, this.Height);
            }
        }

        public void ShowMessage(string text)
        {
            msgLabel.Text = text;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            this.Location = new Point(wa.Right - this.Width - 16, wa.Bottom - this.Height - 16);
            if (!this.Visible) this.Show();
            NativeMethods.ApplyOverlayStyle(this.Handle, true);
            hideTimer.Stop();
            hideTimer.Start();
        }
    }

    internal class MainForm : Form
    {
        private Panel statusDot;
        private Color currentDotColor = AppConfig.WaitingColor;
        private Label statusLabel;
        private Label subTimerLabel;
        private TextBox warnBox;
        private ModernToggle tglOverlay;
        private ModernToggle tglClickThrough;
        private ModernToggle tglAutostart;
        private ModernToggle tglNotify;
        private TextBox logBox;

        private System.Windows.Forms.Timer uiClockTimer;
        private NotifyIcon trayIcon;
        private Icon currentTrayIcon;
        private CountdownOverlay overlay;
        private ToastForm toast;

        private readonly ManualResetEvent stopEvent = new ManualResetEvent(false);
        private readonly AutoResetEvent wakeEvent = new AutoResetEvent(false);
        private Thread workerThread;
        private DateTime? sessionExpiryUtc;
        private bool warnedThisSession;
        private bool isQuitting;
        private readonly bool startMinimized;

        public MainForm(bool startMinimized)
        {
            this.startMinimized = startMinimized;
            UserSettings settings = UserSettings.Load();
            AppConfig.WarnBeforeExpirySeconds = settings.WarnSeconds;

            this.Text = AppConfig.AppName;
            this.ClientSize = new Size(360, 470);
            this.MinimumSize = new Size(376, 440);
            this.MaximumSize = new Size(376, 900);
            this.BackColor = AppConfig.BgColor;
            this.ForeColor = AppConfig.TextColor;
            this.StartPosition = FormStartPosition.CenterScreen;
            this.DoubleBuffered = true;
            try { this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            BuildUi(settings);
            BuildTray();

            overlay = new CountdownOverlay(
                settings.OverlayX,
                settings.OverlayY,
                settings.ClickThrough,
                delegate
                {
                    tglOverlay.SetCheckedSilent(false);
                    UserSettings.SaveInt("show_overlay", 0);
                },
                delegate
                {
                    tglClickThrough.Checked = !tglClickThrough.Checked;
                });

            if (settings.ShowOverlay) overlay.ShowOverlay();
            toast = new ToastForm();

            uiClockTimer = new System.Windows.Forms.Timer();
            uiClockTimer.Interval = 1000;
            uiClockTimer.Tick += delegate { UpdateInlineCountdown(); };
            uiClockTimer.Start();

            this.HandleCreated += delegate { NativeMethods.EnableDarkTitleBar(this.Handle); };
            this.FormClosing += OnMainFormClosing;

            if (startMinimized)
            {
                this.WindowState = FormWindowState.Minimized;
                this.ShowInTaskbar = false;
            }
            this.Shown += delegate
            {
                NativeMethods.EnableDarkTitleBar(this.Handle);
                if (this.startMinimized)
                {
                    this.Hide();
                    this.ShowInTaskbar = true;
                }
            };

            workerThread = new Thread(WorkerLoop);
            workerThread.IsBackground = true;
            workerThread.Start();
        }

        private void BuildUi(UserSettings settings)
        {
            RoundedCard statusCard = new RoundedCard();
            statusCard.Location = new Point(14, 14);
            statusCard.Size = new Size(332, 66);
            this.Controls.Add(statusCard);

            statusDot = new Panel();
            statusDot.Location = new Point(14, 23);
            statusDot.Size = new Size(20, 20);
            statusDot.BackColor = AppConfig.CardColor;
            statusDot.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (SolidBrush glow = new SolidBrush(Color.FromArgb(45, currentDotColor)))
                    e.Graphics.FillEllipse(glow, 1, 1, 17, 17);
                using (SolidBrush core = new SolidBrush(currentDotColor))
                    e.Graphics.FillEllipse(core, 5, 5, 9, 9);
            };
            statusCard.Controls.Add(statusDot);

            statusLabel = new Label();
            statusLabel.Text = "Đang khởi động...";
            statusLabel.Font = new Font("Segoe UI", 9.5F, FontStyle.Bold);
            statusLabel.ForeColor = AppConfig.TextColor;
            statusLabel.BackColor = AppConfig.CardColor;
            statusLabel.Location = new Point(40, 14);
            statusLabel.Size = new Size(204, 19);
            statusCard.Controls.Add(statusLabel);

            subTimerLabel = new Label();
            subTimerLabel.Text = "Phiên còn: --:--";
            subTimerLabel.Font = new Font("Consolas", 8.5F);
            subTimerLabel.ForeColor = AppConfig.MutedColor;
            subTimerLabel.BackColor = AppConfig.CardColor;
            subTimerLabel.Location = new Point(40, 36);
            subTimerLabel.Size = new Size(204, 16);
            statusCard.Controls.Add(subTimerLabel);

            FlatButton btnCheck = new FlatButton();
            btnCheck.Text = "Kiểm tra";
            btnCheck.NormalBg = AppConfig.InputColor;
            btnCheck.Location = new Point(250, 19);
            btnCheck.Size = new Size(70, 28);
            btnCheck.Click += delegate
            {
                wakeEvent.Set();
                AppendLog("Kiểm tra kết nối ngay.");
            };
            statusCard.Controls.Add(btnCheck);

            FlatButton btnReset = new FlatButton();
            btnReset.Text = "Đặt lại 15:00";
            btnReset.Location = new Point(14, 88);
            btnReset.Size = new Size(106, 28);
            btnReset.Click += delegate
            {
                sessionExpiryUtc = DateTime.UtcNow.AddSeconds(AppConfig.SessionDurationSeconds);
                warnedThisSession = false;
                overlay.SetExpiry(sessionExpiryUtc);
                UpdateInlineCountdown();
                AppendLog("Đặt lại bộ đếm 15:00.");
            };
            this.Controls.Add(btnReset);

            FlatButton btnHide = new FlatButton();
            btnHide.Text = "Ẩn khay";
            btnHide.Location = new Point(127, 88);
            btnHide.Size = new Size(106, 28);
            btnHide.Click += delegate
            {
                this.Hide();
                AppendLog("Đã ẩn xuống khay hệ thống.");
            };
            this.Controls.Add(btnHide);

            FlatButton btnQuit = new FlatButton();
            btnQuit.Text = "Thoát";
            btnQuit.TextCol = AppConfig.OfflineColor;
            btnQuit.Location = new Point(240, 88);
            btnQuit.Size = new Size(106, 28);
            btnQuit.Click += delegate { QuitApp(); };
            this.Controls.Add(btnQuit);

            RoundedCard settingsCard = new RoundedCard();
            settingsCard.Location = new Point(14, 126);
            settingsCard.Size = new Size(332, 174);
            settingsCard.DividerY = 134;
            this.Controls.Add(settingsCard);

            tglOverlay = AddToggleRow(settingsCard, "Đồng hồ đếm ngược nổi", 12, settings.ShowOverlay, delegate
            {
                UserSettings.SaveInt("show_overlay", tglOverlay.Checked ? 1 : 0);
                if (tglOverlay.Checked) overlay.ShowOverlay();
                else overlay.Hide();
            });

            tglClickThrough = AddToggleRow(settingsCard, "Xuyên chuột khi chơi game", 42, settings.ClickThrough, delegate
            {
                UserSettings.SaveInt("click_through", tglClickThrough.Checked ? 1 : 0);
                overlay.SetClickThrough(tglClickThrough.Checked);
            });

            tglAutostart = AddToggleRow(settingsCard, "Chạy ngầm cùng Windows", 72, UserSettings.IsAutostartEnabled(), delegate
            {
                if (UserSettings.SetAutostart(tglAutostart.Checked))
                    AppendLog(tglAutostart.Checked ? "Bật tự chạy cùng Windows." : "Tắt tự chạy cùng Windows.");
                else
                {
                    tglAutostart.SetCheckedSilent(!tglAutostart.Checked);
                    AppendLog("Không ghi được khóa tự khởi động.");
                }
            });

            tglNotify = AddToggleRow(settingsCard, "Thông báo nổi", 102, settings.Notifications, delegate
            {
                UserSettings.SaveInt("notifications", tglNotify.Checked ? 1 : 0);
            });

            Label warnLbl = new Label();
            warnLbl.Text = "Cảnh báo trước hết phiên (giây)";
            warnLbl.Font = new Font("Segoe UI", 8.5F);
            warnLbl.ForeColor = AppConfig.MutedColor;
            warnLbl.BackColor = AppConfig.CardColor;
            warnLbl.Location = new Point(14, 146);
            warnLbl.AutoSize = true;
            settingsCard.Controls.Add(warnLbl);

            warnBox = new TextBox();
            warnBox.Text = settings.WarnSeconds.ToString();
            warnBox.Location = new Point(226, 143);
            warnBox.Size = new Size(42, 21);
            warnBox.TextAlign = HorizontalAlignment.Center;
            warnBox.BackColor = AppConfig.InputColor;
            warnBox.ForeColor = AppConfig.TextColor;
            warnBox.BorderStyle = BorderStyle.FixedSingle;
            warnBox.Font = new Font("Consolas", 9F);
            warnBox.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    SaveWarnSeconds();
                }
            };
            settingsCard.Controls.Add(warnBox);

            FlatButton btnSaveWarn = new FlatButton();
            btnSaveWarn.Text = "Lưu";
            btnSaveWarn.NormalBg = AppConfig.InputColor;
            btnSaveWarn.CornerRadius = 5;
            btnSaveWarn.Location = new Point(274, 142);
            btnSaveWarn.Size = new Size(44, 23);
            btnSaveWarn.Click += delegate { SaveWarnSeconds(); };
            settingsCard.Controls.Add(btnSaveWarn);

            RoundedCard logCard = new RoundedCard();
            logCard.Location = new Point(14, 310);
            logCard.Size = new Size(332, 146);
            logCard.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            this.Controls.Add(logCard);

            Label logHdr = new Label();
            logHdr.Text = "NHẬT KÝ";
            logHdr.Font = new Font("Segoe UI", 7.5F, FontStyle.Bold);
            logHdr.ForeColor = AppConfig.MutedColor;
            logHdr.BackColor = AppConfig.CardColor;
            logHdr.Location = new Point(12, 8);
            logHdr.AutoSize = true;
            logCard.Controls.Add(logHdr);

            Label copyLog = new Label();
            copyLog.Text = "Chép";
            copyLog.Font = new Font("Segoe UI", 8F);
            copyLog.ForeColor = AppConfig.MutedColor;
            copyLog.BackColor = AppConfig.CardColor;
            copyLog.Cursor = Cursors.Hand;
            copyLog.Location = new Point(256, 7);
            copyLog.AutoSize = true;
            copyLog.Click += delegate
            {
                if (!string.IsNullOrEmpty(logBox.Text))
                {
                    try { Clipboard.SetText(logBox.Text); } catch { }
                }
            };
            logCard.Controls.Add(copyLog);

            Label clearLog = new Label();
            clearLog.Text = "Xóa";
            clearLog.Font = new Font("Segoe UI", 8F);
            clearLog.ForeColor = AppConfig.MutedColor;
            clearLog.BackColor = AppConfig.CardColor;
            clearLog.Cursor = Cursors.Hand;
            clearLog.Location = new Point(296, 7);
            clearLog.AutoSize = true;
            clearLog.Click += delegate { logBox.Clear(); };
            logCard.Controls.Add(clearLog);

            logBox = new TextBox();
            logBox.Multiline = true;
            logBox.ReadOnly = true;
            logBox.ScrollBars = ScrollBars.Vertical;
            logBox.BackColor = AppConfig.CardColor;
            logBox.ForeColor = AppConfig.MutedColor;
            logBox.BorderStyle = BorderStyle.None;
            logBox.Font = new Font("Consolas", 8.5F);
            logBox.Location = new Point(12, 26);
            logBox.Size = new Size(308, 110);
            logBox.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            logCard.Controls.Add(logBox);
        }

        private ModernToggle AddToggleRow(Control parent, string text, int y, bool initial, EventHandler onChange)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = new Font("Segoe UI", 9F);
            lbl.ForeColor = AppConfig.TextColor;
            lbl.BackColor = AppConfig.CardColor;
            lbl.Location = new Point(14, y + 1);
            lbl.AutoSize = true;
            parent.Controls.Add(lbl);

            ModernToggle toggle = new ModernToggle();
            toggle.Location = new Point(284, y);
            toggle.BackColor = AppConfig.CardColor;
            toggle.SetCheckedSilent(initial);
            toggle.CheckedChanged += onChange;
            parent.Controls.Add(toggle);
            return toggle;
        }

        private void SaveWarnSeconds()
        {
            int v;
            if (!int.TryParse(warnBox.Text.Trim(), out v) || v < 5 || v > 600)
            {
                AppendLog("Nhập giá trị từ 5 đến 600 giây.");
                warnBox.Text = AppConfig.WarnBeforeExpirySeconds.ToString();
                return;
            }
            AppConfig.WarnBeforeExpirySeconds = v;
            UserSettings.SaveInt("warn_seconds", v);
            AppendLog("Đã lưu mức báo trước " + v + " giây.");
        }

        private void UpdateInlineCountdown()
        {
            if (!this.Visible) return;
            if (!sessionExpiryUtc.HasValue)
            {
                subTimerLabel.Text = "Phiên còn: --:--";
                return;
            }
            int rem = Math.Max(0, (int)(sessionExpiryUtc.Value - DateTime.UtcNow).TotalSeconds);
            subTimerLabel.Text = string.Format("Phiên còn: {0:00}:{1:00}", rem / 60, rem % 60);
        }

        private Icon CreateCircleIcon(Color c)
        {
            using (Bitmap bmp = new Bitmap(16, 16))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (SolidBrush b = new SolidBrush(c))
                    g.FillEllipse(b, 2, 2, 12, 12);
                IntPtr hIcon = bmp.GetHicon();
                Icon clone = (Icon)Icon.FromHandle(hIcon).Clone();
                NativeMethods.DestroyIcon(hIcon);
                return clone;
            }
        }

        private void BuildTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Mở cửa sổ", null, delegate { ShowFromTray(); });
            menu.Items.Add("Bật / Ẩn đồng hồ", null, delegate { tglOverlay.Checked = !tglOverlay.Checked; });
            menu.Items.Add("Kiểm tra ngay", null, delegate { wakeEvent.Set(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Thoát", null, delegate { QuitApp(); });

            trayIcon = new NotifyIcon();
            currentTrayIcon = CreateCircleIcon(AppConfig.WaitingColor);
            trayIcon.Icon = currentTrayIcon;
            trayIcon.Text = AppConfig.AppName;
            trayIcon.ContextMenuStrip = menu;
            trayIcon.Visible = true;
            trayIcon.DoubleClick += delegate { ShowFromTray(); };
        }

        private void ShowFromTray()
        {
            this.Show();
            this.WindowState = FormWindowState.Normal;
            this.ShowInTaskbar = true;
            this.Activate();
            UpdateInlineCountdown();
        }

        private void OnMainFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!isQuitting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
            }
        }

        private void QuitApp()
        {
            isQuitting = true;
            stopEvent.Set();
            wakeEvent.Set();
            if (uiClockTimer != null) uiClockTimer.Dispose();
            if (trayIcon != null) { trayIcon.Visible = false; trayIcon.Dispose(); }
            if (currentTrayIcon != null) currentTrayIcon.Dispose();
            if (overlay != null) overlay.Close();
            if (toast != null) toast.Close();
            Application.Exit();
        }

        private void UiInvoke(Action action)
        {
            if (this.IsDisposed || !this.IsHandleCreated) return;
            try { this.BeginInvoke((MethodInvoker)delegate { if (!this.IsDisposed) action(); }); }
            catch { }
        }

        private void AppendLog(string message)
        {
            string line = string.Format("[{0}] {1}\r\n", DateTime.Now.ToString("HH:mm:ss"), message);
            UiInvoke(delegate
            {
                if (logBox.TextLength > 12000) logBox.Text = logBox.Text.Substring(logBox.TextLength - 6000);
                logBox.AppendText(line);
            });
        }

        private void SetStatus(string label, Color color)
        {
            UiInvoke(delegate
            {
                statusLabel.Text = label;
                currentDotColor = color;
                statusDot.Invalidate();
                Icon next = CreateCircleIcon(color);
                Icon prev = currentTrayIcon;
                currentTrayIcon = next;
                trayIcon.Icon = next;
                string tip = AppConfig.AppName + " - " + label;
                trayIcon.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
                if (prev != null) prev.Dispose();
            });
        }

        private void NotifyUser(string message)
        {
            AppendLog("Cảnh báo: " + message);
            UiInvoke(delegate
            {
                if (tglNotify.Checked) toast.ShowMessage(message);
            });
        }

        private void SleepInterruptible(int ms)
        {
            WaitHandle.WaitAny(new WaitHandle[] { stopEvent, wakeEvent }, ms);
        }

        private void WorkerLoop()
        {
            AwingPortalClient client = new AwingPortalClient(stopEvent);
            AppendLog("Bắt đầu theo dõi WiFi Awing.");
            int consecutiveFailures = 0;

            while (!stopEvent.WaitOne(0))
            {
                try
                {
                    if (AwingPortalClient.CheckInternet(1200))
                    {
                        SetStatus("Đã kết nối Internet", AppConfig.OnlineColor);
                        consecutiveFailures = 0;

                        if (!sessionExpiryUtc.HasValue && AwingPortalClient.IsOnAwingNetwork())
                        {
                            sessionExpiryUtc = DateTime.UtcNow.AddSeconds(AppConfig.SessionDurationSeconds);
                            UiInvoke(delegate { overlay.SetExpiry(sessionExpiryUtc); UpdateInlineCountdown(); });
                        }

                        double rem = sessionExpiryUtc.HasValue
                            ? (sessionExpiryUtc.Value - DateTime.UtcNow).TotalSeconds
                            : 9999;

                        if (rem > 0 && rem <= AppConfig.WarnBeforeExpirySeconds && !warnedThisSession)
                        {
                            warnedThisSession = true;
                            NotifyUser(string.Format("Phiên còn {0} giây, sẽ tự nối lại ngay khi ngắt.", (int)rem));
                        }

                        SleepInterruptible(rem <= AppConfig.NearExpiryWindowSeconds ? 300 : 2000);
                        continue;
                    }

                    SetStatus("Mất kết nối", AppConfig.OfflineColor);
                    if (!AwingPortalClient.IsOnAwingNetwork())
                    {
                        SetStatus("Ngoài mạng Awing", AppConfig.WaitingColor);
                        SleepInterruptible(1500);
                        continue;
                    }

                    SetStatus("Đang vượt cổng Awing...", AppConfig.ConnectingColor);
                    if (client.PerformLoginCycle(AppendLog))
                    {
                        consecutiveFailures = 0;
                        sessionExpiryUtc = DateTime.UtcNow.AddSeconds(AppConfig.SessionDurationSeconds);
                        warnedThisSession = false;
                        UiInvoke(delegate { overlay.SetExpiry(sessionExpiryUtc); UpdateInlineCountdown(); });
                        AppendLog("Phiên mới bắt đầu: 15:00.");
                        continue;
                    }

                    consecutiveFailures++;
                    if (consecutiveFailures % AppConfig.FailNotifyThreshold == 0)
                    {
                        NotifyUser(string.Format("Thất bại {0} lần liên tiếp. Xem nhật ký.", consecutiveFailures));
                    }
                    SleepInterruptible(1500);
                }
                catch (Exception ex)
                {
                    AppendLog("Lỗi nền: " + ex.Message);
                    SleepInterruptible(1500);
                }
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, AppConfig.MutexName, out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("Ứng dụng đang chạy dưới khay hệ thống.", AppConfig.AppName, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                bool minimized = false;
                foreach (string a in args)
                {
                    if (a.Equals("--minimized", StringComparison.OrdinalIgnoreCase)) minimized = true;
                }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(minimized));
            }
        }
    }
}