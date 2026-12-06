using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ConnectivityManager;

/// <summary>One connection card: type badge, name + address, live preview / status, copy buttons.</summary>
public class Tile : Control
{
    public ServerEntry Entry { get; }
    public event Action<Tile> Activated;
    public event Action<Tile> FullScreenRequested;
    public event Action<Tile, string> CopyRequested;   // "ip" | "user" | "pass"
    public event Action<Tile> EditRequested;

    string _state = "Disconnected";
    Color _stateColor = Theme.Muted;
    Image _thumb;
    bool _hover;
    int _hotButton = -1;
    readonly ToolTip _tip = new();
    readonly (string kind, string glyph, string tip)[] _buttons;

    public Tile(ServerEntry e)
    {
        Entry = e;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
        Size = new Size(LogicalToDeviceUnits(224), LogicalToDeviceUnits(184));
        Margin = new Padding(0, 0, LogicalToDeviceUnits(14), LogicalToDeviceUnits(14));
        Cursor = Cursors.Hand;
        BackColor = Color.Transparent;

        _buttons = new[]
        {
            ("ip", e.Type == ConnType.URL ? G.Globe : G.Network, e.Type == ConnType.URL ? "Copy URL" : "Copy IP address"),
            ("user", G.User, "Copy username"),
            ("pass", G.Key, "Copy password (clears after 30 s)")
        };

        var cm = new ContextMenuStrip();
        cm.Items.Add(e.Type == ConnType.URL ? "Open" : "Connect", Theme.Glyph(G.Play, Theme.Text), (_, _) => Activated?.Invoke(this));
        cm.Items.Add("Connect full screen", Theme.Glyph(G.FullScreen, Theme.Text), (_, _) => FullScreenRequested?.Invoke(this));
        cm.Items.Add(new ToolStripSeparator());
        cm.Items.Add(e.Type == ConnType.URL ? "Copy URL" : "Copy IP", Theme.Glyph(_buttons[0].glyph, Theme.Text), (_, _) => CopyRequested?.Invoke(this, "ip"));
        cm.Items.Add("Copy username", Theme.Glyph(G.User, Theme.Text), (_, _) => CopyRequested?.Invoke(this, "user"));
        cm.Items.Add("Copy password", Theme.Glyph(G.Key, Theme.Text), (_, _) => CopyRequested?.Invoke(this, "pass"));
        cm.Items.Add(new ToolStripSeparator());
        cm.Items.Add("Edit...", Theme.Glyph(G.Edit, Theme.Text), (_, _) => EditRequested?.Invoke(this));
        ContextMenuStrip = cm;
    }

    public void SetState(string text, Color color)
    {
        if (text == _state && color == _stateColor) return;
        _state = text; _stateColor = color;
        Invalidate();
    }

    /// <summary>Preview image (owned by the caller). Pass null to clear.</summary>
    public void SetThumbnail(Image img)
    {
        if (ReferenceEquals(_thumb, img)) return;
        _thumb = img;
        Invalidate();
    }

    // ---------------------------------------------------------------- layout
    int S(int v) => LogicalToDeviceUnits(v);
    RectangleF Card => new(S(1), S(1), Width - S(3), Height - S(3));
    Rectangle Preview => new(S(14), S(58), Width - S(29), S(84));

    Rectangle ButtonRect(int i)
    {
        int w = S(28), h = S(26), gap = S(2);
        int right = Width - S(14);
        int x = right - (_buttons.Length - i) * (w + gap) + gap;
        return new Rectangle(x, Height - S(36), w, h);
    }

    int HitButton(Point p)
    {
        for (int i = 0; i < _buttons.Length; i++) if (ButtonRect(i).Contains(p)) return i;
        return -1;
    }

    // ---------------------------------------------------------------- paint
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        bool url = Entry.Type == ConnType.URL;
        bool live = _stateColor == Theme.Ok;

        // card + shadow
        var card = Card;
        using (var sh = Theme.Round(new RectangleF(card.X, card.Y + S(1), card.Width, card.Height), S(10)))
        using (var sb = new SolidBrush(Color.FromArgb(Theme.Dark ? 60 : 18, 0, 0, 0)))
            g.FillPath(sb, sh);
        using (var path = Theme.Round(card, S(10)))
        {
            using var fill = new SolidBrush(Theme.Surface);
            g.FillPath(fill, path);
            using var pen = new Pen(_hover ? Theme.Accent : Theme.Border, _hover ? 1.5f : 1f);
            g.DrawPath(pen, path);
        }

        // type badge
        var badge = new RectangleF(S(14), S(14), S(34), S(34));
        using (var bp = Theme.Round(badge, S(8)))
        using (var bb = new SolidBrush(url ? Theme.Blend(Theme.Surface, Theme.Link, 0.15f) : Theme.AccentSoft))
            g.FillPath(bb, bp);
        using (var gf = Theme.GlyphFont(12f))
            TextRenderer.DrawText(g, url ? G.Globe : G.Monitor, gf, Rectangle.Round(badge),
                url ? Theme.Link : Theme.Accent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        // status dot on badge
        if (live)
        {
            var d = new RectangleF(badge.Right - S(9), badge.Bottom - S(9), S(11), S(11));
            using var ring = new SolidBrush(Theme.Surface);
            g.FillEllipse(ring, d);
            d.Inflate(-S(2), -S(2));
            using var dot = new SolidBrush(Theme.Ok);
            g.FillEllipse(dot, d);
        }

        // title + address
        int tx = S(58), tw = Width - tx - S(12);
        using (var tf = new Font("Segoe UI Semibold", 10f))
            TextRenderer.DrawText(g, Entry.DisplayName, tf, new Rectangle(tx, S(12), tw, S(22)), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using (var sf = new Font("Segoe UI", 8.25f))
            TextRenderer.DrawText(g, string.IsNullOrEmpty(Entry.Address) ? "(no address)" : Entry.Address, sf,
                new Rectangle(tx, S(32), tw, S(18)), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        // preview well
        var pv = Preview;
        using (var pp = Theme.Round(pv, S(6)))
        {
            if (_thumb != null)
            {
                g.SetClip(pp);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(_thumb, pv);
                g.ResetClip();
            }
            else
            {
                using var wb = new SolidBrush(Theme.Inset);
                g.FillPath(wb, pp);
                using var gf = Theme.GlyphFont(18f);
                var glyphRect = new Rectangle(pv.X, pv.Y + S(10), pv.Width, S(34));
                TextRenderer.DrawText(g, url ? G.Globe : live ? G.Monitor : G.Play, gf, glyphRect,
                    Theme.Blend(Theme.Inset, Theme.Muted, 0.6f), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                using var hf = new Font("Segoe UI", 8f);
                TextRenderer.DrawText(g, url ? "Double-click to open" : "Double-click to connect", hf,
                    new Rectangle(pv.X, pv.Bottom - S(30), pv.Width, S(20)), Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        // status pill
        var by = Height - S(36);
        string state = _state.Replace(" (double-click)", "");
        using (var stf = new Font("Segoe UI", 8.25f))
        {
            var sz = TextRenderer.MeasureText(g, state, stf, Size.Empty, TextFormatFlags.NoPadding);
            int maxW = ButtonRect(0).X - S(18) - S(20);
            int pw = Math.Min(sz.Width, maxW) + S(22);
            var pill = new RectangleF(S(14), by + S(2), pw, S(22));
            using (var pp = Theme.Round(pill, pill.Height / 2))
            using (var pb = new SolidBrush(Theme.Blend(Theme.Surface, _stateColor, 0.13f)))
                g.FillPath(pb, pp);
            using (var db = new SolidBrush(_stateColor))
                g.FillEllipse(db, pill.X + S(8), pill.Y + pill.Height / 2 - S(3), S(6), S(6));
            TextRenderer.DrawText(g, state, stf, new Rectangle((int)pill.X + S(18), (int)pill.Y, pw - S(20), (int)pill.Height),
                _stateColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }

        // copy buttons
        using (var bf = Theme.GlyphFont(9.5f))
            for (int i = 0; i < _buttons.Length; i++)
            {
                var r = ButtonRect(i);
                if (i == _hotButton)
                {
                    using var hp = Theme.Round(r, S(5));
                    using var hb = new SolidBrush(Theme.Hover);
                    g.FillPath(hb, hp);
                }
                TextRenderer.DrawText(g, _buttons[i].glyph, bf, r, i == _hotButton ? Theme.Accent : Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
    }

    // ---------------------------------------------------------------- mouse
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }

    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false; _hotButton = -1; _tip.Hide(this); Invalidate();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int hot = HitButton(e.Location);
        if (hot != _hotButton)
        {
            _hotButton = hot;
            if (hot >= 0) _tip.SetToolTip(this, _buttons[hot].tip); else _tip.SetToolTip(this, null);
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && HitButton(e.Location) is var i and >= 0)
            CopyRequested?.Invoke(this, _buttons[i].kind);
        base.OnMouseClick(e);
    }

    protected override void OnMouseDoubleClick(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && HitButton(e.Location) < 0) Activated?.Invoke(this);
        base.OnMouseDoubleClick(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _tip.Dispose(); ContextMenuStrip?.Dispose(); }
        base.Dispose(disposing);
    }
}
