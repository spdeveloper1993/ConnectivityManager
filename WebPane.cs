using System.Diagnostics;
using System.Net;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ConnectivityManager;

/// <summary>An embedded browser tab (Edge WebView2) with a small address bar.</summary>
public class WebPane : Panel
{
    static Task<CoreWebView2Environment> _env;
    static Task<CoreWebView2Environment> Env => _env ??= CoreWebView2Environment.CreateAsync(
        null, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                           "ConnectivityManager", "WebView2"));

    readonly WebView2 _web = new() { Dock = DockStyle.Fill };
    readonly Panel _bar = new() { Dock = DockStyle.Top };
    readonly Panel _addrWrap = new() { Dock = DockStyle.Fill };
    readonly TextBox _addr = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None };
    readonly Label _error = new() { Dock = DockStyle.Fill, Visible = false, Padding = new Padding(16), TextAlign = ContentAlignment.TopLeft };
    readonly List<Button> _buttons = new();
    public string Url { get; }

    public WebPane(string url)
    {
        Url = url;
        Dock = DockStyle.Fill;

        int S(int v) => LogicalToDeviceUnits(v);
        _bar.Height = S(42);
        _bar.Padding = new Padding(S(8), S(6), S(8), S(6));
        var tip = new ToolTip();
        Button Btn(string glyph, string tipText, Action a, bool text = false)
        {
            var b = new Button
            {
                Text = glyph, Dock = text ? DockStyle.Right : DockStyle.Left, FlatStyle = FlatStyle.Flat,
                Font = text ? new Font("Segoe UI", 9f) : Theme.GlyphFont(9.5f), Cursor = Cursors.Hand
            };
            if (text) { b.AutoSize = true; b.AutoSizeMode = AutoSizeMode.GrowAndShrink; b.Padding = new Padding(S(6), 0, S(6), 0); }
            else b.Width = S(34);
            b.FlatAppearance.BorderSize = 0;
            tip.SetToolTip(b, tipText);
            b.Click += (_, _) => a();
            _buttons.Add(b);
            return b;
        }

        _addrWrap.Padding = new Padding(S(12), S(7), S(12), 0);
        _addrWrap.Controls.Add(_addr);
        _addrWrap.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var r = new RectangleF(S(2), 0, _addrWrap.Width - S(5), _addrWrap.Height - 1);
            using var p = Theme.Round(r, r.Height / 2);
            using var b = new SolidBrush(Theme.Inset);
            e.Graphics.FillPath(b, p);
            using var pen = new Pen(Theme.Border);
            e.Graphics.DrawPath(pen, p);
        };
        _bar.Controls.Add(_addrWrap);
        _bar.Controls.Add(Btn("Open in browser", "Open this page in your browser", OpenExternal, true));
        _bar.Controls.Add(new Panel { Dock = DockStyle.Left, Width = S(6) });
        _bar.Controls.Add(Btn(G.Refresh, "Reload", Reload));
        _bar.Controls.Add(Btn(G.Forward, "Forward", () => { if (_web.CoreWebView2?.CanGoForward == true) _web.CoreWebView2.GoForward(); }));
        _bar.Controls.Add(Btn(G.Back, "Back", () => { if (_web.CoreWebView2?.CanGoBack == true) _web.CoreWebView2.GoBack(); }));

        Controls.Add(_web);       // Fill first, Top last (docking order)
        Controls.Add(_error);
        Controls.Add(_bar);

        _addr.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            var u = _addr.Text.Trim();
            if (u.Length > 0 && !u.Contains("://")) u = "https://" + u;
            try { _web.CoreWebView2?.Navigate(u); } catch { }
        };

        ApplyTheme();
        HandleCreated += (_, _) => Init();
    }

    public void ApplyTheme()
    {
        BackColor = Theme.Window;
        _bar.BackColor = Theme.Bar;
        foreach (Control c in _bar.Controls) if (c is Panel) c.BackColor = Theme.Bar;
        _addrWrap.Invalidate();
        _addr.BackColor = Theme.Inset;
        _addr.ForeColor = Theme.Text;
        _error.BackColor = Theme.Window;
        _error.ForeColor = Theme.Text;
        foreach (var b in _buttons)
        {
            b.BackColor = Theme.Bar;
            b.ForeColor = Theme.Text;
            b.FlatAppearance.MouseOverBackColor = Theme.Hover;
            b.FlatAppearance.MouseDownBackColor = Theme.Border;
        }
    }

    async void Init()
    {
        try
        {
            await _web.EnsureCoreWebView2Async(await Env);
            var core = _web.CoreWebView2;

            // Management pages (iLO, switches...) usually use self-signed certificates:
            // accept the certificate error only when the address is a raw IP.
            core.ServerCertificateErrorDetected += (_, e) =>
            {
                try
                {
                    if (IPAddress.TryParse(new Uri(e.RequestUri).Host, out IPAddress ip))
                        e.Action = CoreWebView2ServerCertificateErrorAction.AlwaysAllow;
                }
                catch { }
            };
            core.NewWindowRequested += (_, e) => { e.Handled = true; core.Navigate(e.Uri); };   // stay in this tab
            core.SourceChanged += (_, _) => _addr.Text = core.Source;
            core.Navigate(Url);
        }
        catch (Exception ex)
        {
            _web.Visible = false;
            _error.Visible = true;
            _error.Text = "The embedded browser could not start.\n\n" + ex.Message +
                          "\n\nInstall the Microsoft Edge WebView2 Runtime (free, from microsoft.com), " +
                          "or use \"Open in browser\" above.";
        }
    }

    public void Reload()
    {
        try { _web.CoreWebView2?.Reload(); } catch { }
    }

    void OpenExternal()
    {
        try { Process.Start(new ProcessStartInfo(string.IsNullOrEmpty(_addr.Text) ? Url : _addr.Text) { UseShellExecute = true }); }
        catch { }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { try { _web.Dispose(); } catch { } }
        base.Dispose(disposing);
    }
}
