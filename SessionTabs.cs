using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ConnectivityManager;

/// <summary>Browser-style tab strip: a fixed "Overview" tab plus one closable tab per open session.</summary>
public class SessionTabs : Control
{
    public record Item(string Text, string Glyph, Color Dot, bool Active, bool Closable, Action Click, Action Close);

    List<Item> _items = new();
    readonly List<(Rectangle tab, Rectangle close)> _rects = new();
    int _hot = -1;
    bool _hotClose;
    readonly ToolTip _tip = new();

    public SessionTabs()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        Dock = DockStyle.Top;
        Height = LogicalToDeviceUnits(40);
    }

    public void SetItems(List<Item> items)
    {
        _items = items ?? new();
        _hot = -1; _hotClose = false;
        RelayoutNow();          // hit-testing must match the new tabs before the next paint
        Invalidate();
    }

    /// <summary>Recomputes tab rectangles immediately (not only in OnPaint), so mouse handling never sees stale tabs.</summary>
    void RelayoutNow()
    {
        if (!IsHandleCreated) { _rects.Clear(); return; }
        using var g = CreateGraphics();
        using var f = new Font("Segoe UI", 9f);
        LayoutTabs(g, f);
    }

    protected override void OnResize(EventArgs e) { base.OnResize(e); RelayoutNow(); }

    /// <summary>Index of the tab under the point, or -1. Safe even if tabs changed since the last layout.</summary>
    int HitTab(Point p)
    {
        int n = Math.Min(_rects.Count, _items.Count);
        for (int i = 0; i < n; i++) if (_rects[i].tab.Contains(p)) return i;
        return -1;
    }

    int S(int v) => LogicalToDeviceUnits(v);

    void LayoutTabs(Graphics g, Font f)
    {
        _rects.Clear();
        int x = S(10), top = S(6), h = Height - top;
        int avail = Width - x - S(10);
        var natural = _items.Select(i =>
        {
            int w = TextRenderer.MeasureText(g, i.Text, f, Size.Empty, TextFormatFlags.NoPrefix).Width + S(56) + (i.Closable ? S(24) : 0);
            return Math.Min(w, S(280));
        }).ToList();
        int fixedW = natural.Sum() + S(2) * _items.Count;
        float shrink = fixedW > avail && fixedW > 0 ? (float)avail / fixedW : 1f;
        for (int i = 0; i < _items.Count; i++)
        {
            int w = Math.Max(S(90), (int)(natural[i] * shrink));
            var tab = new Rectangle(x, top, w, h);
            var close = _items[i].Closable ? new Rectangle(tab.Right - S(28), tab.Y + (h - S(20)) / 2, S(20), S(20)) : Rectangle.Empty;
            _rects.Add((tab, close));
            x += w + S(2);
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.Clear(Theme.Bar);

        using var f = new Font("Segoe UI", 9f);
        using var gf = Theme.GlyphFont(9f);
        using var cf = Theme.GlyphFont(7f);
        LayoutTabs(g, f);

        using (var line = new Pen(Theme.Border))
            g.DrawLine(line, 0, Height - 1, Width, Height - 1);

        for (int i = 0; i < Math.Min(_items.Count, _rects.Count); i++)
        {
            var it = _items[i];
            var (tab, close) = _rects[i];
            bool hot = i == _hot;

            if (it.Active || hot)
            {
                var r = new RectangleF(tab.X, tab.Y, tab.Width, tab.Height + S(8));
                using var path = Theme.Round(r, S(8));
                using var b = new SolidBrush(it.Active ? Theme.Window : Theme.Hover);
                g.SetClip(new Rectangle(tab.X - 1, tab.Y - 1, tab.Width + 2, tab.Height + 1));
                g.FillPath(b, path);
                if (it.Active)
                {
                    using var p = new Pen(Theme.Border);
                    g.DrawPath(p, path);
                }
                g.ResetClip();
                if (it.Active)
                {
                    using var ab = new SolidBrush(Theme.Accent);
                    using var ap = Theme.Round(new RectangleF(tab.X + S(10), tab.Y + 1, tab.Width - S(20), S(3)), S(1));
                    g.FillPath(ab, ap);
                }
            }

            // glyph with status dot
            var gr = new Rectangle(tab.X + S(10), tab.Y, S(20), tab.Height);
            TextRenderer.DrawText(g, it.Glyph, gf, gr, it.Active ? Theme.Accent : Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (it.Dot != Color.Empty)
            {
                using var ring = new SolidBrush(it.Active ? Theme.Window : hot ? Theme.Hover : Theme.Bar);
                using var dot = new SolidBrush(it.Dot);
                float cx = gr.Right - S(4), cy = tab.Y + tab.Height / 2f + S(4);
                g.FillEllipse(ring, cx - S(5), cy - S(5), S(10), S(10));
                g.FillEllipse(dot, cx - S(3), cy - S(3), S(6), S(6));
            }

            int textRight = it.Closable ? close.X - S(4) : tab.Right - S(10);
            TextRenderer.DrawText(g, it.Text, f, new Rectangle(gr.Right + S(6), tab.Y, textRight - gr.Right - S(6), tab.Height),
                it.Active ? Theme.Text : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (it.Closable && (hot || it.Active))
            {
                if (hot && _hotClose)
                {
                    using var cp = Theme.Round(close, S(4));
                    using var cb = new SolidBrush(Theme.Blend(Theme.Hover, Theme.Danger, 0.18f));
                    g.FillPath(cb, cp);
                }
                TextRenderer.DrawText(g, G.Close, cf, close, hot && _hotClose ? Theme.Danger : Theme.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int hot = HitTab(e.Location);
        bool hc = hot >= 0 && _rects[hot].close.Contains(e.Location);
        if (hot != _hot || hc != _hotClose)
        {
            _hot = hot; _hotClose = hc;
            _tip.SetToolTip(this, hc ? "Close session" : hot >= 0 ? _items[hot].Text : null);
            Invalidate();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseLeave(EventArgs e) { _hot = -1; _hotClose = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        int i = HitTab(e.Location);
        if (i >= 0)
        {
            var it = _items[i];
            bool onClose = it.Closable && _rects[i].close.Contains(e.Location);
            if (e.Button == MouseButtons.Middle && it.Closable) it.Close?.Invoke();
            else if (e.Button == MouseButtons.Left)
            {
                if (onClose) it.Close?.Invoke();
                else it.Click?.Invoke();
            }
        }
        base.OnMouseUp(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _tip.Dispose();
        base.Dispose(disposing);
    }
}
