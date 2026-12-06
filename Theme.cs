using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ConnectivityManager;

/// <summary>Light / dark colour sets. The choice is remembered in %AppData%\ConnectivityManager\theme.txt.</summary>
public static class Theme
{
    public static bool Dark { get; private set; }

    static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ConnectivityManager");
    static string FilePath => Path.Combine(Dir, "theme.txt");

    static Theme()
    {
        try { Dark = File.Exists(FilePath) && File.ReadAllText(FilePath).Trim() == "dark"; }
        catch { Dark = false; }
    }

    public static void Set(bool dark)
    {
        Dark = dark;
        try { Directory.CreateDirectory(Dir); File.WriteAllText(FilePath, dark ? "dark" : "light"); }
        catch { }
    }

    static Color P(Color light, Color dark) => Dark ? dark : light;
    static Color C(int r, int g, int b) => Color.FromArgb(r, g, b);

    // base surfaces
    public static Color Window     => P(C(243, 244, 247), C(22, 23, 27));     // content background
    public static Color Surface    => P(Color.White,      C(32, 34, 40));     // cards, inputs, menus
    public static Color Sidebar    => P(C(250, 250, 252), C(27, 28, 33));
    public static Color Bar        => P(Color.White,      C(30, 31, 37));     // toolbar, tab strip, status bar
    public static Color Inset      => P(C(238, 240, 244), C(24, 25, 30));     // preview wells, search box
    public static Color Text       => P(C(26, 29, 36),    C(231, 233, 238));
    public static Color Muted      => P(C(108, 115, 128), C(148, 154, 167));
    public static Color Border     => P(C(223, 226, 233), C(50, 53, 62));
    public static Color Hover      => P(C(236, 238, 243), C(42, 44, 52));

    // brand accent (teal)
    public static Color Accent     => P(C(13, 148, 136),  C(45, 212, 191));
    public static Color AccentText => P(Color.White,      C(10, 30, 28));
    public static Color AccentSoft => P(C(220, 244, 241), C(22, 60, 58));

    // status
    public static Color Ok         => P(C(22, 163, 74),   C(74, 222, 128));
    public static Color Warn       => P(C(217, 119, 6),   C(251, 191, 36));
    public static Color Link       => P(C(37, 99, 235),   C(96, 165, 250));
    public static Color Danger     => P(C(220, 38, 38),   C(248, 113, 113));

    // legacy names kept for callers
    public static Color TabIdle    => Bar;
    public static Color TabActive  => Surface;
    public static Color TileHead   => AccentSoft;
    public static Color TileBody   => Surface;
    public static Color TileFoot   => Inset;
    public static Color MenuHover  => Hover;

    // ---------------------------------------------------------------- fonts / glyphs
    static string _glyphFamily;
    /// <summary>Segoe Fluent Icons (Windows 11) or Segoe MDL2 Assets (Windows 10) - same code points.</summary>
    public static string GlyphFamily
    {
        get
        {
            if (_glyphFamily != null) return _glyphFamily;
            using var fonts = new InstalledFontCollection();
            var names = fonts.Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            _glyphFamily = names.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons"
                         : names.Contains("Segoe MDL2 Assets") ? "Segoe MDL2 Assets" : "Segoe UI Symbol";
            return _glyphFamily;
        }
    }

    public static Font GlyphFont(float pt) => new(GlyphFamily, pt, FontStyle.Regular, GraphicsUnit.Point);

    /// <summary>A glyph rendered to a bitmap, for toolbar and menu images.</summary>
    public static Bitmap Glyph(string glyph, Color color, int px = 16)
    {
        var bmp = new Bitmap(px, px);
        using var g = Graphics.FromImage(bmp);
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using var f = new Font(GlyphFamily, px * 0.72f, FontStyle.Regular, GraphicsUnit.Pixel);
        using var b = new SolidBrush(color);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(glyph, f, b, new RectangleF(0, 0, px, px + 1), sf);
        return bmp;
    }

    public static GraphicsPath Round(RectangleF r, float radius)
    {
        var p = new GraphicsPath();
        float d = radius * 2;
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static Color Blend(Color a, Color b, float t) => Color.FromArgb(
        (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
}

/// <summary>Common glyph code points (Segoe Fluent Icons / MDL2).</summary>
static class G
{
    public const string Add = "", Delete = "", Edit = "", Import = "",
        Play = "", Stop = "", FullScreen = "", BackToWindow = "",
        Refresh = "", Copy = "", User = "", Key = "", Globe = "",
        Monitor = "", Grid = "", Home = "", Library = "", Back = "", Forward = "", Open = "",
        Search = "", Moon = "", Sun = "", Folder = "", ChevronRight = "",
        ChevronDown = "", Close = "", Network = "", Settings = "", Lock = "", Duplicate = "";
}

/// <summary>Colours for menus, drop-downs and the status bar.</summary>
sealed class ThemeColorTable : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => Theme.Surface;
    public override Color ImageMarginGradientBegin => Theme.Surface;
    public override Color ImageMarginGradientMiddle => Theme.Surface;
    public override Color ImageMarginGradientEnd => Theme.Surface;
    public override Color MenuBorder => Theme.Border;
    public override Color MenuItemBorder => Theme.Hover;
    public override Color MenuItemSelected => Theme.Hover;
    public override Color MenuItemSelectedGradientBegin => Theme.Hover;
    public override Color MenuItemSelectedGradientEnd => Theme.Hover;
    public override Color MenuItemPressedGradientBegin => Theme.Hover;
    public override Color MenuItemPressedGradientMiddle => Theme.Hover;
    public override Color MenuItemPressedGradientEnd => Theme.Hover;
    public override Color MenuStripGradientBegin => Theme.Bar;
    public override Color MenuStripGradientEnd => Theme.Bar;
    public override Color ToolStripGradientBegin => Theme.Bar;
    public override Color ToolStripGradientMiddle => Theme.Bar;
    public override Color ToolStripGradientEnd => Theme.Bar;
    public override Color ToolStripBorder => Theme.Bar;
    public override Color StatusStripGradientBegin => Theme.Bar;
    public override Color StatusStripGradientEnd => Theme.Bar;
    public override Color SeparatorDark => Theme.Border;
    public override Color SeparatorLight => Theme.Border;
    public override Color CheckBackground => Theme.AccentSoft;
    public override Color CheckSelectedBackground => Theme.AccentSoft;
    public override Color CheckPressedBackground => Theme.AccentSoft;
    public override Color ButtonSelectedHighlight => Theme.Hover;
    public override Color ButtonSelectedBorder => Theme.Hover;
}

sealed class ThemeRenderer : ToolStripProfessionalRenderer
{
    public ThemeRenderer() : base(new ThemeColorTable()) { RoundedEdges = false; }

    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
    {
        if (e.ToolStrip is ToolStripDropDown) { base.OnRenderToolStripBorder(e); return; }
        // single hairline under menu / toolbars, above the status bar
        using var p = new Pen(Theme.Border);
        var r = e.AffectedBounds;
        if (e.ToolStrip is StatusStrip) e.Graphics.DrawLine(p, r.Left, r.Top, r.Right, r.Top);
        else if (e.ToolStrip is not MenuStrip) e.Graphics.DrawLine(p, r.Left, r.Bottom - 1, r.Right, r.Bottom - 1);
    }

    protected override void OnRenderButtonBackground(ToolStripItemRenderEventArgs e)
    {
        if (e.Item is not ToolStripButton b) { base.OnRenderButtonBackground(e); return; }
        bool on = b.Checked || b.Pressed || b.Selected;
        if (!on || !b.Enabled) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = new RectangleF(1, 2, e.Item.Width - 2, e.Item.Height - 4);
        using var path = Theme.Round(r, 4);
        using var br = new SolidBrush(b.Pressed || b.Checked ? Theme.Blend(Theme.Hover, Theme.Border, 0.5f) : Theme.Hover);
        g.FillPath(br, path);
    }

    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
    {
        if (!e.Item.Selected && !e.Item.Pressed) { base.OnRenderMenuItemBackground(e); return; }
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var r = e.Item.IsOnDropDown
            ? new RectangleF(3, 1, e.Item.Width - 6, e.Item.Height - 2)
            : new RectangleF(1, 2, e.Item.Width - 2, e.Item.Height - 4);
        using var path = Theme.Round(r, 4);
        using var br = new SolidBrush(Theme.Hover);
        g.FillPath(br, path);
    }

    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
    {
        e.TextColor = !e.Item.Enabled ? Theme.Muted
                    : e.Item.Tag as string == "muted" ? Theme.Muted : Theme.Text;
        base.OnRenderItemText(e);
    }

    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
    {
        e.ArrowColor = Theme.Muted;
        base.OnRenderArrow(e);
    }

    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
    {
        using var p = new Pen(Theme.Border);
        var b = e.Item.Bounds;
        if (e.Vertical) e.Graphics.DrawLine(p, b.Width / 2, 5, b.Width / 2, b.Height - 5);
        else e.Graphics.DrawLine(p, 8, b.Height / 2, b.Width - 8, b.Height / 2);
    }
}
