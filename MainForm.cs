using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ConnectivityManager;

public class MainForm : Form
{
    List<ServerEntry> _entries = Store.Load();
    List<Credential> _creds = Store.LoadCredentials();

    /// <summary>Tag of a group node in the tree.</summary>
    sealed record GroupKey(string Group);

    readonly TreeView _tree = new()
    {
        Dock = DockStyle.Fill, ShowLines = false, ShowPlusMinus = false, ShowRootLines = false,
        HideSelection = false, FullRowSelect = true, BorderStyle = BorderStyle.None,
        DrawMode = TreeViewDrawMode.OwnerDrawAll, ImageList = Icons.Make()
    };
    readonly TextBox _filter = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, PlaceholderText = "Search sites and servers" };
    readonly Panel _search = new() { Dock = DockStyle.Top };
    readonly FlowLayoutPanel _tiles = new() { Dock = DockStyle.Fill, AutoScroll = true };
    readonly Panel _tilesView = new() { Dock = DockStyle.Fill };
    readonly Panel _siteHeader = new() { Dock = DockStyle.Top };
    readonly FlowLayoutPanel _siteActions = new() { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
    readonly Panel _content = new() { Dock = DockStyle.Fill };
    readonly Panel _sessionArea = new() { Dock = DockStyle.Fill };
    readonly Panel _hostPanel = new() { Dock = DockStyle.Fill, BackColor = Color.Black };
    readonly ToolStrip _sessionBar = new() { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden, CanOverflow = true };
    readonly ToolStripLabel _sessionTitle = new() { Font = new Font("Segoe UI Semibold", 9.5f) };
    readonly ToolStripLabel _sessionInfo = new() { Tag = "muted" };
    readonly ToolStrip _toolbar = new() { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top };
    readonly StatusStrip _status = new() { SizingGrip = false };
    readonly ToolStripStatusLabel _statusLabel = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    readonly ToolStripStatusLabel _statusLive = new() { Tag = "muted" };
    readonly System.Windows.Forms.Timer _timer = new() { Interval = 1000 };
    readonly SessionTabs _tabs = new();
    readonly Panel _brand = new() { Dock = DockStyle.Top };
    readonly Label _treeHeader = new() { Dock = DockStyle.Top, Text = "CONNECTIONS", TextAlign = ContentAlignment.BottomLeft };

    readonly Dictionary<ServerEntry, RdpHost> _hosts = new();
    readonly Dictionary<ServerEntry, TreeNode> _nodes = new();
    readonly HashSet<ServerEntry> _closing = new();
    readonly Dictionary<ServerEntry, WebPane> _webs = new();
    readonly Dictionary<ServerEntry, Bitmap> _thumbs = new();
    readonly List<(ToolStripItem item, Func<string> glyph, Func<Color> color)> _glyphItems = new();
    readonly List<Button> _accentButtons = new(), _plainButtons = new();
    SplitContainer _split;
    ToolStripMenuItem _miLight, _miDark;
    ToolStripButton _themeBtn;
    ServerEntry _current;
    bool _full;
    FormBorderStyle _oldBorder;
    FormWindowState _oldState;
    Rectangle _oldBounds;
    ToolStripButton _fullBtn;
    SiteKey _lastSite;
    TreeNode _hotNode;
    bool _quietSelect;
    string _tabSig = "";
    int _tickCount;
    string _flash = "";
    DateTime _flashUntil = DateTime.MinValue;

    int S(int v) => LogicalToDeviceUnits(v);

    public MainForm()
    {
        Text = "Connectivity Manager";
        ServerEntry.CredentialLookup = id => _creds.FirstOrDefault(c => c.Id == id);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }   // app.ico, embedded via ApplicationIcon
        Font = new Font("Segoe UI", 9f);
        Size = new Size(S(1400), S(860));
        MinimumSize = new Size(S(900), S(560));
        StartPosition = FormStartPosition.CenterScreen;

        var menu = BuildMenu();
        MainMenuStrip = menu;
        BuildToolbar();
        BuildSessionBar();

        // session area: host panel (fill) + session toolbar
        _sessionArea.Controls.Add(_hostPanel);
        _sessionArea.Controls.Add(_sessionBar);

        // tile view: site header + card grid
        BuildSiteHeader();
        _tiles.Padding = new Padding(S(24), S(4), S(12), S(24));
        _tiles.Paint += PaintEmptyState;
        _tiles.Resize += (_, _) => { if (_tiles.Controls.Count == 0) _tiles.Invalidate(); };
        _tilesView.Controls.Add(_tiles);
        _tilesView.Controls.Add(_siteHeader);

        _content.Controls.Add(_tilesView);
        _content.Controls.Add(_sessionArea);
        _content.Controls.Add(_tabs);     // added last = docked first (top)
        _tilesView.BringToFront();

        // sidebar: brand, search, section label, tree
        BuildSidebarChrome();
        var treeWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(S(6), S(2), S(2), S(6)) };
        treeWrap.Controls.Add(_tree);
        var left = new Panel { Dock = DockStyle.Fill };
        left.Controls.Add(treeWrap);
        left.Controls.Add(_treeHeader);
        left.Controls.Add(_search);
        left.Controls.Add(_brand);
        _tree.ItemHeight = S(30);
        _tree.Indent = S(16);

        _split = new SplitContainer
        {
            Dock = DockStyle.Fill, FixedPanel = FixedPanel.Panel1, SplitterWidth = 1, Panel1MinSize = S(200)
        };
        _split.Panel1.Controls.Add(left);
        _split.Panel2.Controls.Add(_content);

        _status.Items.Add(_statusLabel);
        _status.Items.Add(_statusLive);

        Controls.Add(_split);
        Controls.Add(_toolbar);
        Controls.Add(_status);
        Controls.Add(menu);

        BuildContextMenu();

        _filter.TextChanged += (_, _) => BuildTree();
        _tree.DrawNode += DrawTreeNode;
        _tree.AfterSelect += (_, e) => { if (!_quietSelect) OnTreeSelect(e.Node); };
        _tree.NodeMouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Right) _tree.SelectedNode = e.Node;
            else if (e.Button == MouseButtons.Left && e.Node.Nodes.Count > 0 && e.X < ChevronRight(e.Node)) e.Node.Toggle();
        };
        _tree.NodeMouseDoubleClick += (_, e) => { if (e.Node.Tag is ServerEntry se) Connect(se); };
        _tree.MouseMove += (_, e) =>
        {
            var n = _tree.GetNodeAt(e.Location);
            if (n == _hotNode) return;
            var old = _hotNode; _hotNode = n;
            if (old != null) _tree.Invalidate(RowRect(old));
            if (n != null) _tree.Invalidate(RowRect(n));
        };
        _tree.MouseLeave += (_, _) => { if (_hotNode != null) { var o = _hotNode; _hotNode = null; _tree.Invalidate(RowRect(o)); } };
        _tree.HandleCreated += (_, _) => ApplyTreeTheme();
        _timer.Tick += (_, _) => Tick();
        _timer.Start();

        FormClosing += (_, _) =>
        {
            _timer.Stop();
            foreach (var h in _hosts.Values) h.Disconnect();
        };
        Shown += (_, _) =>
        {
            _split.SplitterDistance = S(280);
            if (_entries.Count == 0) ImportExcel();
        };

        ApplyTheme();
        BuildTree();
        RefreshTabs();
    }

    // ---------------------------------------------------------------- chrome
    T Glyphed<T>(T item, string glyph, Func<Color> color = null) where T : ToolStripItem
    {
        _glyphItems.Add((item, () => glyph, color ?? (() => Theme.Text)));
        return item;
    }

    void BuildToolbar()
    {
        _toolbar.Padding = new Padding(S(8), S(3), S(8), S(3));
        _toolbar.ImageScalingSize = new Size(S(16), S(16));

        ToolStripButton B(string text, string glyph, string tip, Action a, bool textToo = true, Func<Color> color = null)
        {
            var b = new ToolStripButton(text)
            {
                DisplayStyle = textToo ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Image,
                ToolTipText = tip, Padding = new Padding(S(4), S(2), S(4), S(2)), Margin = new Padding(S(1), 0, S(1), 0)
            };
            b.Click += (_, _) => a();
            return Glyphed(b, glyph, color);
        }

        _toolbar.Items.AddRange(new ToolStripItem[]
        {
            B("Import", G.Import, "Import servers from Excel", ImportExcel),
            B("Add server", G.Add, "Add a server or web page to a new or existing group (Ctrl+N)", AddEntry),
            B("Edit", G.Edit, "Edit the selected server (F2)", () => { if (SelectedEntry is { } e) EditEntry(e); }),
            B("Delete", G.Delete, "Delete the selected server", DeleteEntry, false),
            B("Credentials", G.Lock, "Credential Manager (Ctrl+K)", () => ManageCredentials()),
            new ToolStripSeparator(),
            B("Connect", G.Play, "Connect / open the selected server", () => { if (SelectedEntry is { } e) Connect(e); }, true, () => Theme.Accent),
            B("Full screen", G.FullScreen, "Connect in full screen (F11)", () => { if (SelectedEntry is { } e) ConnectFull(e); }),
            B("Disconnect", G.Stop, "Disconnect the selected server", () => { if (SelectedEntry is { } e) Disconnect(e); }),
            new ToolStripSeparator(),
            B("Copy IP", G.Network, "Copy IP / URL", () => { if (SelectedEntry is { } e) CopyFor(e, "ip"); }, false),
            B("Copy user", G.User, "Copy username", () => { if (SelectedEntry is { } e) CopyFor(e, "user"); }, false),
            B("Copy password", G.Key, "Copy password (clears after 30 s)", () => { if (SelectedEntry is { } e) CopyFor(e, "pass"); }, false),
        });

        _themeBtn = new ToolStripButton
        {
            DisplayStyle = ToolStripItemDisplayStyle.Image, Alignment = ToolStripItemAlignment.Right,
            Padding = new Padding(S(4), S(2), S(4), S(2))
        };
        _themeBtn.Click += (_, _) => SetTheme(!Theme.Dark);
        _glyphItems.Add((_themeBtn, () => Theme.Dark ? G.Sun : G.Moon, () => Theme.Text));
        _toolbar.Items.Add(_themeBtn);
    }

    void BuildSessionBar()
    {
        _sessionBar.Padding = new Padding(S(10), S(3), S(8), S(3));
        _sessionBar.ImageScalingSize = new Size(S(16), S(16));

        ToolStripButton B(string text, string glyph, Action a, bool textToo = true, Func<Color> color = null)
        {
            var b = new ToolStripButton(text)
            {
                DisplayStyle = textToo ? ToolStripItemDisplayStyle.ImageAndText : ToolStripItemDisplayStyle.Image,
                ToolTipText = text, Alignment = ToolStripItemAlignment.Right,
                Padding = new Padding(S(4), S(2), S(4), S(2))
            };
            b.Click += (_, _) => a();
            return Glyphed(b, glyph, color);
        }

        _fullBtn = B("Full screen", G.FullScreen, () => SetFull(!_full));
        _sessionBar.Items.Add(_sessionTitle);
        _sessionBar.Items.Add(_sessionInfo);
        // right-aligned items: first added = right-most
        _sessionBar.Items.Add(B("Disconnect", G.Stop, () => { if (_current != null) Disconnect(_current); }, true, () => Theme.Danger));
        _sessionBar.Items.Add(B("Reconnect", G.Refresh, () =>
        {
            if (_current == null) return;
            if (_webs.TryGetValue(_current, out var wp)) wp.Reload(); else Connect(_current);
        }));
        _sessionBar.Items.Add(_fullBtn);
        _sessionBar.Items.Add(B("Overview", G.Grid, () => { if (_current != null) ShowTiles(new SiteKey(_current.Group, _current.Site)); }));
        _sessionBar.Items.Add(new ToolStripSeparator { Alignment = ToolStripItemAlignment.Right });
        _sessionBar.Items.Add(B("Copy password", G.Key, () => { if (_current != null) CopyFor(_current, "pass"); }, false));
        _sessionBar.Items.Add(B("Copy username", G.User, () => { if (_current != null) CopyFor(_current, "user"); }, false));
        _sessionBar.Items.Add(B("Copy IP / URL", G.Network, () => { if (_current != null) CopyFor(_current, "ip"); }, false));
    }

    void BuildSidebarChrome()
    {
        _brand.Height = S(60);
        _brand.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var badge = new RectangleF(S(16), S(16), S(30), S(30));
            using (var p = Theme.Round(badge, S(8)))
            using (var b = new LinearGradientBrush(badge, Theme.Accent, Theme.Blend(Theme.Accent, Theme.Link, 0.55f), 45f))
                g.FillPath(b, p);
            using (var gf = Theme.GlyphFont(11f))
                TextRenderer.DrawText(g, G.Monitor, gf, Rectangle.Round(badge), Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using (var tf = new Font("Segoe UI Semibold", 11f))
                TextRenderer.DrawText(g, "Connectivity", tf, new Point(S(54), S(13)), Theme.Text, TextFormatFlags.NoPadding);
            using (var sf = new Font("Segoe UI", 8f))
                TextRenderer.DrawText(g, "Manager  ·  RDP & web", sf, new Point(S(55), S(33)), Theme.Muted,
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        };

        _search.Height = S(48);
        _search.Padding = new Padding(S(44), S(14), S(14), S(8));
        _search.Controls.Add(_filter);
        _search.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(S(12), S(6), _search.Width - S(24), S(34));
            using var p = Theme.Round(r, S(8));
            using var b = new SolidBrush(Theme.Inset);
            g.FillPath(b, p);
            using var pen = new Pen(_filter.Focused ? Theme.Accent : Theme.Border);
            g.DrawPath(pen, p);
            using var gf = Theme.GlyphFont(9f);
            TextRenderer.DrawText(g, G.Search, gf, new Rectangle(S(20), S(6), S(20), S(34)), Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        };
        _filter.GotFocus += (_, _) => _search.Invalidate();
        _filter.LostFocus += (_, _) => _search.Invalidate();
        _filter.KeyDown += (_, e) => { if (e.KeyCode == Keys.Escape) { _filter.Clear(); e.SuppressKeyPress = true; } };

        _treeHeader.Height = S(30);
        _treeHeader.Padding = new Padding(S(16), 0, 0, S(4));
        _treeHeader.Font = new Font("Segoe UI Semibold", 7.5f);
    }

    void BuildSiteHeader()
    {
        _siteHeader.Height = S(92);
        _siteHeader.Padding = new Padding(S(24), S(28), S(24), S(20));
        _siteHeader.Paint += (_, e) =>
        {
            var g = e.Graphics;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var k = _lastSite;
            string title = k?.Site ?? (_entries.Count == 0 ? "Welcome" : "All sites");
            string sub;
            if (k == null)
                sub = _entries.Count == 0 ? "Import your server list to get started"
                    : $"{_entries.Select(x => (x.Group, x.Site)).Distinct().Count()} sites  ·  {_entries.Count} connections";
            else
            {
                var list = SiteEntries(k).ToList();
                int live = list.Count(x => _hosts.TryGetValue(x, out var h) && h.State == 1) + list.Count(_webs.ContainsKey);
                var loc = list.Select(x => x.Location).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
                sub = string.Join("  ·  ", new[] { k.Group, loc, $"{list.Count} connections", $"{live} active" }
                    .Where(s => !string.IsNullOrWhiteSpace(s)));
            }
            int w = (_siteActions.Visible ? _siteActions.Left : _siteHeader.Width - S(24)) - S(24) - S(12);
            using var tf = new Font("Segoe UI Semibold", 16f);
            TextRenderer.DrawText(g, title, tf, new Rectangle(S(22), S(16), w, S(36)), Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            using var sf = new Font("Segoe UI", 9f);
            TextRenderer.DrawText(g, sub, sf, new Rectangle(S(24), S(52), w, S(22)), Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };

        Button Btn(string text, bool accent, Action a)
        {
            var b = new Button
            {
                Text = text, FlatStyle = FlatStyle.Flat, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(S(10), S(3), S(10), S(3)), Margin = new Padding(S(8), 0, 0, 0),
                Font = new Font("Segoe UI Semibold", 9f), Cursor = Cursors.Hand
            };
            b.Click += (_, _) => a();
            (accent ? _accentButtons : _plainButtons).Add(b);
            return b;
        }
        _siteActions.Controls.Add(Btn("Disconnect all", false, () => ForSite(Disconnect, false)));
        _siteActions.Controls.Add(Btn("Connect all", true, () => ForSite(Connect, true)));
        _siteActions.Padding = new Padding(0, S(2), 0, 0);
        _siteActions.Visible = false;
        _siteHeader.Controls.Add(_siteActions);
    }

    void PaintEmptyState(object sender, PaintEventArgs e)
    {
        if (_tiles.Controls.Count > 0) return;
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        bool none = _entries.Count == 0;
        var c = new Rectangle(0, _tiles.Height / 2 - S(80), _tiles.Width, S(60));
        using (var gf = Theme.GlyphFont(30f))
            TextRenderer.DrawText(g, none ? G.Import : G.Grid, gf, c, Theme.Blend(Theme.Window, Theme.Muted, 0.6f),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        using (var tf = new Font("Segoe UI Semibold", 11f))
            TextRenderer.DrawText(g, none ? "No connections yet" : "Pick a site", tf,
                new Rectangle(0, c.Bottom + S(8), _tiles.Width, S(26)), Theme.Text, TextFormatFlags.HorizontalCenter);
        using (var sf = new Font("Segoe UI", 9f))
            TextRenderer.DrawText(g, none ? "Use Import on the toolbar (or File > Import from Excel) to load your servers."
                                          : "Choose a site in the sidebar to see its servers and web pages.", sf,
                new Rectangle(0, c.Bottom + S(36), _tiles.Width, S(22)), Theme.Muted, TextFormatFlags.HorizontalCenter);
    }

    // ---------------------------------------------------------------- menus
    MenuStrip BuildMenu()
    {
        var m = new MenuStrip { Padding = new Padding(S(6), S(2), 0, S(2)) };
        ToolStripMenuItem Top(string t, params ToolStripItem[] items)
        { var i = new ToolStripMenuItem(t); i.DropDownItems.AddRange(items); return i; }
        ToolStripMenuItem It(string t, Action a) { var i = new ToolStripMenuItem(t); i.Click += (_, _) => a(); return i; }
        ToolStripMenuItem Ig(string t, string glyph, Action a) => Glyphed(It(t, a), glyph);

        m.Items.Add(Top("File",
            Ig("Import from Excel...", G.Import, ImportExcel),
            It("Generate sample Excel file...", GenerateSampleExcel),
            It("Reset stored data...", ResetData),
            new ToolStripSeparator(),
            It("Exit", Close)));
        var add = Ig("Add server...", G.Add, AddEntry);
        add.ShortcutKeys = Keys.Control | Keys.N;
        var edit = Ig("Edit server...", G.Edit, () => { if (SelectedEntry is { } e) EditEntry(e); });
        edit.ShortcutKeys = Keys.F2;
        var credMgr = Ig("Credential Manager...", G.Lock, () => ManageCredentials());
        credMgr.ShortcutKeys = Keys.Control | Keys.K;
        m.Items.Add(Top("Edit",
            add,
            edit,
            Ig("Duplicate server", G.Duplicate, DuplicateEntry),
            Ig("Delete server", G.Delete, DeleteEntry),
            new ToolStripSeparator(),
            AssignMenu("Assign credential")));
        m.Items.Add(Top("Session",
            Ig("Connect", G.Play, () => { if (SelectedEntry is { } e) Connect(e); }),
            Ig("Connect full screen", G.FullScreen, () => { if (SelectedEntry is { } e) ConnectFull(e); }),
            Ig("Disconnect", G.Stop, () => { if (SelectedEntry is { } e) Disconnect(e); }),
            new ToolStripSeparator(),
            Ig("Copy IP", G.Network, () => { if (SelectedEntry is { } e) CopyFor(e, "ip"); }),
            Ig("Copy username", G.User, () => { if (SelectedEntry is { } e) CopyFor(e, "user"); }),
            Ig("Copy password", G.Key, () => { if (SelectedEntry is { } e) CopyFor(e, "pass"); }),
            new ToolStripSeparator(),
            It("Connect all in site", () => ForSite(Connect, true)),
            It("Disconnect all in site", () => ForSite(Disconnect, false))));
        m.Items.Add(Top("View",
            Ig("Site overview", G.Grid, () => { if (SelectedSite is { } k) ShowTiles(k); }),
            Ig("Full screen (F11)", G.FullScreen, () => SetFull(!_full)),
            It("Expand all", () => _tree.ExpandAll()),
            It("Collapse all", () => { _tree.CollapseAll(); if (_tree.Nodes.Count > 0) _tree.Nodes[0].Expand(); }),
            new ToolStripSeparator(),
            ThemeMenu(It)));
        m.Items.Add(Top("Tools",
            credMgr,
            new ToolStripSeparator(),
            Ig("Open with mstsc (external)", G.Open, () => { if (SelectedEntry is { } e) OpenExternal(e); })));
        const string repo = "https://github.com/spdeveloper1993/ConnectivityManager";
        m.Items.Add(Top("Help",
            It("Project on GitHub", () => OpenUrl(repo)),
            It("Check for updates", () => OpenUrl(repo + "/releases/latest")),
            new ToolStripSeparator(),
            It("About", () => MessageBox.Show(this,
                "Connectivity Manager\nVersion 2.0\n\nMulti-server RDP + URL launcher.\n\nDeveloped by SP\n" +
                "Vibe-coded with Claude Code (Anthropic).\n\n" + repo + "\nMIT License", "About"))));
        return m;
    }

    ToolStripMenuItem ThemeMenu(Func<string, Action, ToolStripMenuItem> it)
    {
        _miLight = it("Light", () => SetTheme(false));
        _miDark = it("Dark", () => SetTheme(true));
        var theme = new ToolStripMenuItem("Theme");
        theme.DropDownItems.AddRange(new ToolStripItem[] { _miLight, _miDark });
        return theme;
    }

    void BuildContextMenu()
    {
        var cm = new ContextMenuStrip();
        void Add(string t, string glyph, Action a)
        {
            var i = new ToolStripMenuItem(t);
            i.Click += (_, _) => a();
            cm.Items.Add(glyph == null ? i : Glyphed(i, glyph));
        }
        Add("Connect", G.Play, () => { if (SelectedEntry is { } e) Connect(e); });
        Add("Connect full screen", G.FullScreen, () => { if (SelectedEntry is { } e) ConnectFull(e); });
        Add("Disconnect", G.Stop, () => { if (SelectedEntry is { } e) Disconnect(e); });
        cm.Items.Add(new ToolStripSeparator());
        Add("Copy IP", G.Network, () => { if (SelectedEntry is { } e) CopyFor(e, "ip"); });
        Add("Copy username", G.User, () => { if (SelectedEntry is { } e) CopyFor(e, "user"); });
        Add("Copy password", G.Key, () => { if (SelectedEntry is { } e) CopyFor(e, "pass"); });
        cm.Items.Add(new ToolStripSeparator());
        Add("Connect all in site", null, () => ForSite(Connect, true));
        Add("Disconnect all in site", null, () => ForSite(Disconnect, false));
        cm.Items.Add(new ToolStripSeparator());
        Add("Add server here...", G.Add, AddEntry);
        Add("Edit server...", G.Edit, () => { if (SelectedEntry is { } e) EditEntry(e); });
        Add("Duplicate server", G.Duplicate, DuplicateEntry);
        cm.Items.Add(AssignMenu("Assign credential"));
        Add("Delete server", G.Delete, DeleteEntry);
        cm.Items.Add(new ToolStripSeparator());
        Add("Open with mstsc (external)", G.Open, () => { if (SelectedEntry is { } e) OpenExternal(e); });

        // show only what makes sense for the node that was right-clicked
        cm.Opening += (_, _) =>
        {
            bool server = SelectedEntry != null, site = SelectedSite != null;
            foreach (ToolStripItem i in cm.Items)
                i.Visible = i.Text switch
                {
                    "Connect" or "Connect full screen" or "Disconnect" or "Copy IP" or "Copy username" or "Copy password"
                        or "Edit server..." or "Duplicate server" or "Delete server" or "Open with mstsc (external)" => server,
                    "Connect all in site" or "Disconnect all in site" => site,
                    "Assign credential" => AssignTargets().Count > 0,
                    _ => true
                };
            // tidy separators: hide leading, trailing and doubled ones
            ToolStripItem last = null;
            foreach (ToolStripItem i in cm.Items)
            {
                if (i is ToolStripSeparator) i.Visible = last != null && last is not ToolStripSeparator;
                if (i.Visible) last = i;
            }
            if (last is ToolStripSeparator) last.Visible = false;
        };
        _tree.ContextMenuStrip = cm;
    }

    // ---------------------------------------------------------------- selection helpers
    ServerEntry SelectedEntry => _tree.SelectedNode?.Tag as ServerEntry;

    SiteKey SelectedSite => _tree.SelectedNode?.Tag switch
    {
        SiteKey k => k,
        ServerEntry e => new SiteKey(e.Group, e.Site),
        _ => null
    };

    IEnumerable<ServerEntry> SiteEntries(SiteKey k) => _entries.Where(e => e.Group == k.Group && e.Site == k.Site);

    void ForSite(Action<ServerEntry> action, bool onlyRdp)
    {
        if ((SelectedSite ?? _lastSite) is not { } k) return;
        foreach (var e in SiteEntries(k).ToList())
            if (!onlyRdp || e.Type == ConnType.RDP) action(e);
        ShowTiles(k);
    }

    // ---------------------------------------------------------------- tree
    static bool Match(ServerEntry e, string f) =>
        f == "" || new[] { e.Group, e.Site, e.Role, e.HostName, e.Address, e.Location }
            .Any(s => s != null && s.Contains(f, StringComparison.OrdinalIgnoreCase));

    void BuildTree()
    {
        var f = _filter.Text.Trim();
        // remember what was selected / expanded so edits don't collapse the tree
        var selTag = _tree.SelectedNode?.Tag;
        var expanded = AllNodes(_tree.Nodes).Where(n => n.IsExpanded && n.Tag != null).Select(n => n.Tag).ToHashSet();
        bool firstBuild = _tree.Nodes.Count == 0;
        _tree.BeginUpdate();
        _tree.Nodes.Clear();
        _nodes.Clear();
        _hotNode = null;

        var root = new TreeNode("All sites", 0, 0);
        foreach (var g in _entries.GroupBy(e => e.Group))
        {
            var gn = new TreeNode(g.Key, 0, 0) { Tag = new GroupKey(g.Key) };
            foreach (var s in g.GroupBy(e => e.Site))
            {
                var hits = s.Where(e => Match(e, f)).ToList();
                if (hits.Count == 0) continue;
                var sn = new TreeNode(s.Key, 0, 0) { Tag = new SiteKey(g.Key, s.Key) };
                foreach (var e in hits)
                {
                    int img = e.Type == ConnType.URL ? 2 : 1;
                    var n = new TreeNode(e.DisplayName, img, img) { Tag = e };
                    _nodes[e] = n;
                    sn.Nodes.Add(n);
                }
                gn.Nodes.Add(sn);
            }
            if (gn.Nodes.Count > 0) root.Nodes.Add(gn);
        }
        _tree.Nodes.Add(root);
        root.Expand();
        foreach (TreeNode gn in root.Nodes)
            if (firstBuild || expanded.Contains(gn.Tag) || !expanded.OfType<GroupKey>().Any()) gn.Expand();
        foreach (var n in AllNodes(root.Nodes).Where(n => n.Tag is SiteKey && expanded.Contains(n.Tag))) n.Expand();
        if (f != "") root.ExpandAll();
        if (selTag != null && AllNodes(_tree.Nodes).FirstOrDefault(n => Equals(n.Tag, selTag)) is { } again)
        {
            _quietSelect = true;
            try { _tree.SelectedNode = again; } finally { _quietSelect = false; }
        }
        _tree.EndUpdate();
        _siteHeader.Invalidate();
        _tiles.Invalidate();
        UpdateStatus();
    }

    static IEnumerable<TreeNode> AllNodes(TreeNodeCollection nodes)
    {
        foreach (TreeNode n in nodes)
        {
            yield return n;
            foreach (var c in AllNodes(n.Nodes)) yield return c;
        }
    }

    Rectangle RowRect(TreeNode n)
    {
        var b = n.Bounds;
        return new Rectangle(0, b.Y, _tree.ClientSize.Width, _tree.ItemHeight);
    }

    int ChevronRight(TreeNode n) => S(8) + n.Level * _tree.Indent + S(18);

    void DrawTreeNode(object sender, DrawTreeNodeEventArgs e)
    {
        if (e.Bounds.Height <= 0 || e.Node == null) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var n = e.Node;
        var row = new Rectangle(0, e.Bounds.Y, _tree.ClientSize.Width, e.Bounds.Height);
        using (var bg = new SolidBrush(Theme.Sidebar)) g.FillRectangle(bg, row);

        bool sel = n.IsSelected, hot = n == _hotNode;
        if (sel || hot)
        {
            var r = new RectangleF(row.X + S(4), row.Y + S(2), row.Width - S(10), row.Height - S(4));
            using var p = Theme.Round(r, S(6));
            using var b = new SolidBrush(sel ? Theme.AccentSoft : Theme.Hover);
            g.FillPath(b, p);
            if (sel)
            {
                using var ab = new SolidBrush(Theme.Accent);
                using var ap = Theme.Round(new RectangleF(r.X, r.Y + S(7), S(3), r.Height - S(14)), S(1));
                g.FillPath(ab, ap);
            }
        }

        int x = S(8) + n.Level * _tree.Indent;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        if (n.Nodes.Count > 0)
            using (var cf = Theme.GlyphFont(6.5f))
                TextRenderer.DrawText(g, n.IsExpanded ? G.ChevronDown : G.ChevronRight, cf,
                    new Rectangle(x, row.Y, S(16), row.Height), Theme.Muted, flags | TextFormatFlags.HorizontalCenter);
        x += S(18);

        string glyph; Color gc;
        int state = n.ImageIndex;
        switch (n.Tag)
        {
            case ServerEntry se:
                glyph = se.Type == ConnType.URL ? G.Globe : G.Monitor;
                gc = se.Type == ConnType.URL ? Theme.Link : state == 3 ? Theme.Ok : Theme.Muted;
                break;
            case SiteKey: glyph = G.Home; gc = Theme.Accent; break;
            default: glyph = n.Level == 0 ? G.Library : G.Folder; gc = Theme.Muted; break;
        }
        using (var gf = Theme.GlyphFont(9.5f))
            TextRenderer.DrawText(g, glyph, gf, new Rectangle(x, row.Y, S(20), row.Height), gc, flags | TextFormatFlags.HorizontalCenter);
        x += S(26);

        // right side: count badge for sites, status dot for live sessions
        int right = row.Right - S(14);
        if (n.Tag is SiteKey)
        {
            using var bf = new Font("Segoe UI", 7.5f);
            string cnt = n.Nodes.Count.ToString();
            var sz = TextRenderer.MeasureText(g, cnt, bf, Size.Empty, TextFormatFlags.NoPadding);
            var pill = new RectangleF(right - sz.Width - S(12), row.Y + (row.Height - S(18)) / 2f, sz.Width + S(12), S(18));
            using (var pp = Theme.Round(pill, S(9)))
            using (var pb = new SolidBrush(sel ? Theme.Surface : Theme.Hover))
                g.FillPath(pb, pp);
            TextRenderer.DrawText(g, cnt, bf, Rectangle.Round(pill), Theme.Muted, flags | TextFormatFlags.HorizontalCenter);
            right = (int)pill.X - S(6);
        }
        else if (n.Tag is ServerEntry se2 && (state == 3 || _webs.ContainsKey(se2) ||
                 (_hosts.TryGetValue(se2, out var hh) && hh.State == 2)))
        {
            var c = state == 3 || _webs.ContainsKey(se2) ? Theme.Ok : Theme.Warn;
            using var db = new SolidBrush(c);
            g.FillEllipse(db, right - S(8), row.Y + row.Height / 2f - S(4), S(8), S(8));
            right -= S(16);
        }

        bool strong = n.Level <= 1 || sel;
        using var tf = new Font("Segoe UI", 9f, strong && n.Level <= 1 ? FontStyle.Bold : FontStyle.Regular);
        TextRenderer.DrawText(g, n.Text, tf, new Rectangle(x, row.Y, Math.Max(0, right - x), row.Height),
            sel ? Theme.Text : n.Level <= 1 ? Theme.Text : Theme.Blend(Theme.Text, Theme.Muted, 0.25f),
            flags | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    static extern int SetWindowTheme(IntPtr hwnd, string app, string idList);

    void ApplyTreeTheme()
    {
        if (!_tree.IsHandleCreated) return;
        try { SetWindowTheme(_tree.Handle, Theme.Dark ? "DarkMode_Explorer" : "Explorer", null); } catch { }
    }

    void OnTreeSelect(TreeNode n)
    {
        switch (n?.Tag)
        {
            case ServerEntry e when _hosts.ContainsKey(e) || _webs.ContainsKey(e): ShowSession(e); break;
            case ServerEntry e: ShowTiles(new SiteKey(e.Group, e.Site)); break;
            case SiteKey k: ShowTiles(k); break;
        }
    }

    // ---------------------------------------------------------------- views
    void ShowTiles(SiteKey k)
    {
        if (_full) SetFull(false);
        _current = null;
        _lastSite = k;
        RebuildTiles(k);
        _tilesView.BringToFront();
        _siteHeader.Invalidate();
        Text = $"{k.Site} - Connectivity Manager";
        Tick();
        RefreshTabs();
    }

    void RebuildTiles(SiteKey k)
    {
        _tiles.SuspendLayout();
        foreach (var c in _tiles.Controls.OfType<Control>().ToList()) { _tiles.Controls.Remove(c); c.Dispose(); }
        if (k != null)
            foreach (var e in SiteEntries(k))
            {
                var t = new Tile(e);
                t.Activated += x => Connect(x.Entry);
                t.FullScreenRequested += x => ConnectFull(x.Entry);
                t.CopyRequested += (x, kind) => CopyFor(x.Entry, kind);
                t.EditRequested += x => EditEntry(x.Entry);
                _tiles.Controls.Add(t);
            }
        _tiles.ResumeLayout();
        _siteActions.Visible = k != null;
        _tiles.Invalidate();
    }

    void ShowSession(ServerEntry e)
    {
        Control pane = _hosts.TryGetValue(e, out var h) ? h : _webs.TryGetValue(e, out var w) ? w : null;
        if (pane == null) return;
        _current = e;
        _sessionTitle.Text = $"{e.Site}  ›  {e.DisplayName}";
        _sessionInfo.Text = $"   {e.Address}   ·   user: {(string.IsNullOrEmpty(e.EffectiveUser) ? "—" : e.EffectiveUser)}   ·   password: " +
                            (string.IsNullOrEmpty(e.EffectivePassword) ? "EMPTY" : e.EffectivePassword.Length + " chars") +
                            (e.Credential is { } cr ? $"   ·   credential: {cr.Name}" : "");
        _sessionArea.BringToFront();
        pane.BringToFront();
        Text = $"{e.DisplayName} - {e.Site} - Connectivity Manager";
        RefreshTabs();
    }

    // ---------------------------------------------------------------- connect / disconnect
    void OpenWeb(ServerEntry e)
    {
        if (string.IsNullOrWhiteSpace(e.Address)) { MessageBox.Show(this, "No URL configured."); return; }
        if (!_webs.ContainsKey(e))
        {
            _sessionArea.BringToFront();
            var pane = new WebPane(e.Address) { Dock = DockStyle.Fill };
            _hostPanel.Controls.Add(pane);
            _webs[e] = pane;
        }
        ShowSession(e);
    }

    void Connect(ServerEntry e)
    {
        if (e.Type == ConnType.URL) { OpenWeb(e); return; }
        if (string.IsNullOrWhiteSpace(e.Address)) { MessageBox.Show(this, "No IP address configured."); return; }

        if (string.IsNullOrEmpty(e.EffectivePassword) &&
            MessageBox.Show(this, $"No password is stored for {e.DisplayName} ({e.Address}).\nConnect anyway?",
                            "Missing password", MessageBoxButtons.YesNo) != DialogResult.Yes) return;

        // drop a stale (disconnected) host before re-connecting
        if (_hosts.TryGetValue(e, out var old))
        {
            if (old.State != 0) { ShowSession(e); return; }
            _hostPanel.Controls.Remove(old); old.Dispose(); _hosts.Remove(e); _closing.Remove(e);
        }

        if (!string.IsNullOrEmpty(e.EffectivePassword)) CopyFor(e, "pass");   // password ready to paste if the server prompts

        try
        {
            _sessionArea.BringToFront();          // control must be on a visible, created parent
            var host = new RdpHost { Dock = DockStyle.Fill };
            _hostPanel.Controls.Add(host);
            _hosts[e] = host;
            ShowSession(e);
            host.ConfigureAndConnect(e, _hostPanel.Width, _hostPanel.Height);
        }
        catch (Exception ex)
        {
            if (_hosts.Remove(e, out var bad)) { _hostPanel.Controls.Remove(bad); bad.Dispose(); }
            ShowTiles(new SiteKey(e.Group, e.Site));
            MessageBox.Show(this,
                $"Could not start the embedded RDP session for {e.DisplayName}:\n{ex.Message}\n\n" +
                "Use Tools > Open with mstsc (external) as a fallback.", "RDP error");
        }
    }

    void Disconnect(ServerEntry e)
    {
        if (_webs.Remove(e, out var wp))                 // browser tab: close immediately
        {
            _hostPanel.Controls.Remove(wp);
            wp.Dispose();
            if (_current == e)
            {
                if (_entries.Contains(e)) ShowTiles(new SiteKey(e.Group, e.Site));
                else { _current = null; _tilesView.BringToFront(); }
            }
            _tabSig = "";
            RefreshTabs();
            return;
        }
        if (!_hosts.TryGetValue(e, out var h)) return;
        h.Disconnect();
        _closing.Add(e);          // removed in Tick() once the control reports disconnected
    }

    static void OpenUrl(string url)
    {
        foreach (var exe in new[] { "msedge", "chrome" })      // dedicated new window
        {
            try
            {
                Process.Start(new ProcessStartInfo(exe, $"--new-window \"{url}\"") { UseShellExecute = true });
                return;
            }
            catch { }
        }
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    async void OpenExternal(ServerEntry e)
    {
        if (e.Type == ConnType.URL) { OpenUrl(e.Address); return; }
        string host = e.Address.Split(':')[0];
        if (!string.IsNullOrEmpty(e.EffectivePassword)) CopyFor(e, "pass");
        Run("cmdkey", $"/generic:TERMSRV/{host} /user:\"{e.EffectiveUser}\" /pass:\"{e.EffectivePassword}\"");
        Process.Start(new ProcessStartInfo("mstsc", $"/v:{e.Address}") { UseShellExecute = true });
        await Task.Delay(15000);                                 // remove the temporary credential
        Run("cmdkey", $"/delete:TERMSRV/{host}");
    }

    static void Run(string exe, string args)
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo(exe, args)
            { UseShellExecute = false, CreateNoWindow = true });
            p?.WaitForExit(3000);
        }
        catch { }
    }

    // ---------------------------------------------------------------- periodic refresh
    void Tick()
    {
        foreach (var e in _closing.ToList())
        {
            if (_hosts.TryGetValue(e, out var h) && h.State == 0)
            {
                _hostPanel.Controls.Remove(h); h.Dispose(); _hosts.Remove(e); _closing.Remove(e);
                if (_current == e)
                {
                    if (_entries.Contains(e)) ShowTiles(new SiteKey(e.Group, e.Site));
                    else { _current = null; _tilesView.BringToFront(); RefreshTabs(); }
                }
            }
            else if (!_hosts.ContainsKey(e)) _closing.Remove(e);
        }

        if (++_tickCount % 2 == 0) CaptureThumb();
        foreach (var k in _thumbs.Keys.Where(k => !_hosts.ContainsKey(k)).ToList())
        { _thumbs[k].Dispose(); _thumbs.Remove(k); }

        foreach (var t in _tiles.Controls.OfType<Tile>())
        {
            var (text, color, _) = Describe(t.Entry);
            t.SetState(text, color);
            _thumbs.TryGetValue(t.Entry, out var th);
            t.SetThumbnail(text == "Connected" ? th : null);
        }
        bool treeDirty = false;
        foreach (var (e, node) in _nodes)
        {
            int img = Describe(e).img;
            if (node.ImageIndex != img) { node.ImageIndex = img; node.SelectedImageIndex = img; treeDirty = true; }
        }
        if (treeDirty) _tree.Invalidate();
        if (_tickCount % 2 == 0 || treeDirty) _siteHeader.Invalidate();
        UpdateStatus();
        RefreshTabs();
    }

    (string text, Color color, int img) Describe(ServerEntry e)
    {
        if (e.Type == ConnType.URL)
            return _webs.ContainsKey(e) ? ("Open in app", Theme.Ok, 2) : ("Web page", Theme.Link, 2);
        if (_hosts.TryGetValue(e, out var h))
        {
            switch (h.State)
            {
                case 1: return ("Connected", Theme.Ok, 3);
                case 2: return ("Connecting...", Theme.Warn, 1);
            }
        }
        return ("Disconnected", Theme.Muted, 1);
    }

    // Copy IP / username / password to the clipboard (password is cleared after 30 s).
    void CopyFor(ServerEntry e, string kind)
    {
        string text = kind switch { "ip" => e.Address, "user" => e.EffectiveUser, "pass" => e.EffectivePassword, _ => "" };
        string what = kind switch { "ip" => e.Type == ConnType.URL ? "URL" : "IP", "user" => "Username", _ => "Password" };

        if (string.IsNullOrEmpty(text))
        {
            Flash($"No {what.ToLower()} stored for {e.DisplayName}");
            return;
        }
        try { Clipboard.SetText(text); }
        catch (Exception ex) { MessageBox.Show(this, "Clipboard unavailable: " + ex.Message); return; }

        Flash(kind == "pass" ? $"{what} for {e.DisplayName} copied (clears in 30 s)"
                             : $"{what} for {e.DisplayName} copied");

        if (kind == "pass")
        {
            var t = new System.Windows.Forms.Timer { Interval = 30000 };
            t.Tick += (_, _) =>
            {
                t.Stop(); t.Dispose();
                try { if (Clipboard.ContainsText() && Clipboard.GetText() == text) Clipboard.Clear(); } catch { }
            };
            t.Start();
        }
    }

    void Flash(string msg)
    {
        _flash = msg;
        _flashUntil = DateTime.Now.AddSeconds(5);
        _statusLabel.Text = msg;
    }

    // Snapshot the visible session so its tile can show a live-ish preview in tile view.
    void CaptureThumb()
    {
        if (_current == null || !_hosts.TryGetValue(_current, out var h) || h.State != 1) return;
        if (WindowState == FormWindowState.Minimized || !Visible || ActiveForm != this) return;
        var r = _hostPanel.RectangleToScreen(_hostPanel.ClientRectangle);
        if (r.Width < 50 || r.Height < 50) return;
        try
        {
            using var full = new Bitmap(r.Width, r.Height);
            using (var g = Graphics.FromImage(full)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
            int tw = S(196), th = Math.Max(1, tw * r.Height / r.Width);
            var thumb = new Bitmap(tw, th);
            using (var g = Graphics.FromImage(thumb))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(full, 0, 0, tw, th);
            }
            if (_thumbs.TryGetValue(_current, out var old)) old.Dispose();
            _thumbs[_current] = thumb;
        }
        catch { }
    }

    // Tab strip: [Site overview] [PACS x] [EIS x] ...
    void RefreshTabs()
    {
        var sig = (_current == null ? "T" : "S" + _current.GetHashCode()) + "|" + _lastSite?.Site + "|" +
                  string.Join(",", _hosts.Select(kv => kv.Key.GetHashCode() + ":" + kv.Value.State)) +
                  "|W" + string.Join(",", _webs.Keys.Select(k => k.GetHashCode()));
        if (sig == _tabSig) return;
        _tabSig = sig;

        var items = new List<SessionTabs.Item>
        {
            new(_lastSite != null ? _lastSite.Site : "Overview", G.Grid, Color.Empty, _current == null, false, () =>
            {
                if (_lastSite != null) ShowTiles(_lastSite);
                else if (SelectedSite is { } k) ShowTiles(k);
            }, null)
        };
        foreach (var (e, h) in _hosts)
        {
            var c = e;
            var dot = h.State == 1 ? Theme.Ok : h.State == 2 ? Theme.Warn : Theme.Muted;
            items.Add(new($"{e.DisplayName} · {e.Site}", G.Monitor, dot, _current == e, true, () => ShowSession(c), () => Disconnect(c)));
        }
        foreach (var e in _webs.Keys)
        {
            var c = e;
            items.Add(new($"{e.DisplayName} · {e.Site}", G.Globe, Theme.Link, _current == e, true, () => ShowSession(c), () => Disconnect(c)));
        }
        _tabs.SetItems(items);
    }

    void UpdateStatus()
    {
        int live = _hosts.Values.Count(h => h.State == 1);
        _statusLabel.Text = DateTime.Now < _flashUntil
            ? _flash
            : $"{_entries.Count} connections  ·  {_entries.Select(e => (e.Group, e.Site)).Distinct().Count()} sites";
        _statusLive.Text = live + _webs.Count == 0 ? "No active sessions"
            : $"● {live} RDP  ·  {_webs.Count} web";
        _statusLive.ForeColor = live + _webs.Count == 0 ? Theme.Muted : Theme.Ok;
    }

    // ---------------------------------------------------------------- full screen
    void ConnectFull(ServerEntry e)
    {
        Connect(e);
        if (_current == e) SetFull(true);
    }

    /// <summary>Hides the sidebar, menu, toolbar, tabs and status bar; the session bar stays so you can exit or copy the password.</summary>
    void SetFull(bool on)
    {
        if (on == _full) return;
        if (on && _current == null) { Flash("Open a session first, then use full screen."); return; }

        _full = on;
        SuspendLayout();
        if (on)
        {
            _oldBorder = FormBorderStyle;
            _oldState = WindowState;
            _oldBounds = Bounds;
            MainMenuStrip.Visible = false;
            _toolbar.Visible = false;
            _status.Visible = false;
            _tabs.Visible = false;
            _split.Panel1Collapsed = true;
            WindowState = FormWindowState.Normal;
            FormBorderStyle = FormBorderStyle.None;
            WindowState = FormWindowState.Maximized;     // covers the taskbar
        }
        else
        {
            FormBorderStyle = _oldBorder;
            WindowState = _oldState;
            if (_oldState == FormWindowState.Normal) Bounds = _oldBounds;
            MainMenuStrip.Visible = true;
            _toolbar.Visible = true;
            _status.Visible = true;
            _tabs.Visible = true;
            _split.Panel1Collapsed = false;
        }
        _fullBtn.Text = on ? "Exit full screen" : "Full screen";
        _fullBtn.Image?.Dispose();
        _fullBtn.Image = Theme.Glyph(on ? G.BackToWindow : G.FullScreen, Theme.Text, S(16));
        ResumeLayout(true);
        ResizeRemoteSoon();
    }

    // After the window changes size, ask the server to match it (RDP sessions only).
    async void ResizeRemoteSoon()
    {
        await Task.Delay(500);
        if (_current != null && _hosts.TryGetValue(_current, out var h) && h.State == 1)
            h.TryResize(_hostPanel.Width, _hostPanel.Height);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F11) { SetFull(!_full); return true; }
        if (keyData == (Keys.Control | Keys.F)) { _filter.Focus(); _filter.SelectAll(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    // ---------------------------------------------------------------- theme
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ApplyTitleBar();
    }

    void ApplyTitleBar()
    {
        if (!IsHandleCreated) return;
        int v = Theme.Dark ? 1 : 0;
        try
        {
            if (DwmSetWindowAttribute(Handle, 20, ref v, 4) != 0) DwmSetWindowAttribute(Handle, 19, ref v, 4);
            // Windows 11: caption colour matches the menu bar (ignored on Windows 10)
            var bar = Theme.Bar; int caption = bar.R | bar.G << 8 | bar.B << 16;
            var txt = Theme.Text; int text = txt.R | txt.G << 8 | txt.B << 16;
            DwmSetWindowAttribute(Handle, 35, ref caption, 4);
            DwmSetWindowAttribute(Handle, 36, ref text, 4);
        }
        catch { }
    }

    void SetTheme(bool dark)
    {
        if (Theme.Dark == dark) return;
        Theme.Set(dark);
        ApplyTheme();
        foreach (var wp in _webs.Values) wp.ApplyTheme();
        RebuildTiles(_lastSite);       // tiles pick their colours when created
        _tabSig = "";
        RefreshTabs();
        Tick();
    }

    void ApplyTheme()
    {
        ToolStripManager.Renderer = new ThemeRenderer();
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        _split.BackColor = Theme.Border;
        _split.Panel1.BackColor = Theme.Sidebar;
        _split.Panel2.BackColor = Theme.Window;
        foreach (Control c in _split.Panel1.Controls) SetBack(c, Theme.Sidebar);
        _tree.BackColor = Theme.Sidebar;
        _tree.ForeColor = Theme.Text;
        _search.BackColor = Theme.Sidebar;
        _filter.BackColor = Theme.Inset;
        _filter.ForeColor = Theme.Text;
        _treeHeader.ForeColor = Theme.Muted;
        _tiles.BackColor = Theme.Window;
        _tilesView.BackColor = Theme.Window;
        _siteHeader.BackColor = Theme.Window;
        _siteActions.BackColor = Theme.Window;
        _content.BackColor = Theme.Window;
        foreach (var b in _accentButtons)
        {
            b.BackColor = Theme.Accent; b.ForeColor = Theme.AccentText;
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Theme.Blend(Theme.Accent, Theme.Text, 0.12f);
            b.FlatAppearance.MouseDownBackColor = Theme.Blend(Theme.Accent, Theme.Text, 0.22f);
        }
        foreach (var b in _plainButtons)
        {
            b.BackColor = Theme.Surface; b.ForeColor = Theme.Text;
            b.FlatAppearance.BorderColor = Theme.Border;
            b.FlatAppearance.MouseOverBackColor = Theme.Hover;
            b.FlatAppearance.MouseDownBackColor = Theme.Border;
        }
        _sessionBar.BackColor = Theme.Bar;
        _toolbar.BackColor = Theme.Bar;
        _status.BackColor = Theme.Bar;
        _statusLabel.ForeColor = Theme.Text;

        int px = S(16);
        foreach (var (item, glyph, color) in _glyphItems)
        {
            var old = item.Image;
            item.Image = Theme.Glyph(glyph(), color(), px);
            old?.Dispose();
        }
        if (_full) { _fullBtn.Image?.Dispose(); _fullBtn.Image = Theme.Glyph(G.BackToWindow, Theme.Text, px); }
        _themeBtn.ToolTipText = Theme.Dark ? "Switch to light theme" : "Switch to dark theme";
        if (_miLight != null) _miLight.Checked = !Theme.Dark;
        if (_miDark != null) _miDark.Checked = Theme.Dark;
        ApplyTitleBar();
        ApplyTreeTheme();
        Invalidate(true);
    }

    static void SetBack(Control c, Color color)
    {
        if (c is TextBox) return;
        c.BackColor = color;
        foreach (Control k in c.Controls) SetBack(k, color);
    }

    // ---------------------------------------------------------------- data editing
    void ImportExcel()
    {
        using var dlg = new OpenFileDialog { Filter = "Excel (*.xlsx)|*.xlsx", Title = "Import servers" };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var imported = ExcelImporter.Import(dlg.FileName);
            if (_entries.Count > 0)
            {
                var r = MessageBox.Show(this, "Replace the existing list?\nYes = replace, No = append.",
                    "Import", MessageBoxButtons.YesNoCancel);
                if (r == DialogResult.Cancel) return;
                if (r == DialogResult.Yes) { foreach (var e in _hosts.Keys.Concat(_webs.Keys).ToList()) Disconnect(e); _entries = imported; }
                else _entries.AddRange(imported);
            }
            else _entries = imported;
            Store.Save(_entries);
            BuildTree();
            MessageBox.Show(this, $"Imported {imported.Count} entries.\nThe list is stored encrypted for your Windows user. " +
                                  "You can now delete the Excel file or protect it.", "Import");
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Import failed"); }
    }

    void GenerateSampleExcel()
    {
        using var dlg = new SaveFileDialog
        {
            Filter = "Excel (*.xlsx)|*.xlsx", Title = "Save sample Excel file",
            FileName = "ConnectivityManager-Sample.xlsx",
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            ExcelImporter.WriteSample(dlg.FileName);
            Flash("Sample Excel file saved");
            if (MessageBox.Show(this,
                    $"Sample saved to:\n{dlg.FileName}\n\nReplace the example rows with your servers, save, then use " +
                    "File > Import from Excel.\n\nOpen the file now?", "Sample Excel file",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
        }
        catch (Exception ex) { MessageBox.Show(this, ex.Message, "Could not save sample"); }
    }

    void ResetData()
    {
        var r = MessageBox.Show(this,
            "This closes all open sessions and permanently deletes the saved server list and the Credential Manager, " +
            "including every stored username and password, from this PC.\n\n" +
            "Your Excel file is not touched, and you can import it again later.\n\nContinue?",
            "Reset stored data", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
        if (r != DialogResult.Yes) return;

        foreach (var e in _hosts.Keys.Concat(_webs.Keys).ToList()) Disconnect(e);   // RDP tabs are removed by Tick()
        Store.Delete();
        _entries = new List<ServerEntry>();
        _creds.Clear();
        foreach (var b in _thumbs.Values) b.Dispose();
        _thumbs.Clear();

        _current = null;
        _lastSite = null;
        _filter.Text = "";
        RebuildTiles(null);
        _tilesView.BringToFront();
        Text = "Connectivity Manager";
        _tabSig = "";
        BuildTree();
        RefreshTabs();
        Flash("Stored data cleared.");
        MessageBox.Show(this, "Stored data cleared.\nUse File > Import from Excel to load your servers again.",
            "Reset stored data");
    }

    void EditEntry(ServerEntry e)
    {
        using var f = new ServerDialog(e, false, _entries, _creds, () => ManageCredentials());
        if (f.ShowDialog(this) != DialogResult.OK) return;
        SaveAll();
        if (_current == e) ShowSession(e); else Reveal(e);
        Flash($"Saved {e.DisplayName}");
    }

    /// <summary>New server, pre-filled with the group / site that is selected in the tree.</summary>
    void AddEntry() => AddEntry(null);

    void AddEntry(ServerEntry template)
    {
        string group = template?.Group, site = template?.Site;
        if (template == null)
            switch (_tree.SelectedNode?.Tag)
            {
                case ServerEntry s: group = s.Group; site = s.Site; break;
                case SiteKey k: group = k.Group; site = k.Site; break;
                case GroupKey gk: group = gk.Group; break;
                default: group = _lastSite?.Group; site = _lastSite?.Site; break;
            }
        var e = template == null
            ? new ServerEntry { Group = group ?? "", Site = site ?? "" }
            : new ServerEntry
            {
                Group = template.Group, Site = template.Site, Location = template.Location, Role = template.Role + " (copy)",
                Type = template.Type, HostName = template.HostName, Address = template.Address, Port = template.Port,
                UserName = template.UserName, Password = template.Password, CredentialId = template.CredentialId
            };
        using var f = new ServerDialog(e, true, _entries, _creds, () => ManageCredentials());
        if (f.ShowDialog(this) != DialogResult.OK) return;
        _entries.Add(e);
        SaveAll();
        Reveal(e);
        Flash($"Added {e.DisplayName} to {e.Group} › {e.Site}");
    }

    void DuplicateEntry()
    {
        if (SelectedEntry is { } e) AddEntry(e);
    }

    void DeleteEntry()
    {
        if (SelectedEntry is not { } e) return;
        if (MessageBox.Show(this, $"Delete {e.DisplayName} ({e.Site})?", "Delete", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        Disconnect(e);
        _entries.Remove(e);
        SaveAll();
        if (_lastSite != null && _current == null)
        {
            if (SiteEntries(_lastSite).Any()) ShowTiles(_lastSite);
            else { _lastSite = null; RebuildTiles(null); _siteHeader.Invalidate(); RefreshTabs(); }
        }
    }

    /// <summary>Saves servers and credentials, then refreshes the tree, tiles and session bar.</summary>
    void SaveAll()
    {
        Store.Save(_entries);
        Store.SaveCredentials(_creds);
        BuildTree();
        if (_current != null && (_hosts.ContainsKey(_current) || _webs.ContainsKey(_current))) ShowSession(_current);
        else if (_lastSite != null) RebuildTiles(_lastSite);
        _siteHeader.Invalidate();
        Tick();
    }

    /// <summary>Selects a server in the tree and shows its site.</summary>
    void Reveal(ServerEntry e)
    {
        if (!_nodes.ContainsKey(e) && _filter.Text != "") _filter.Text = "";     // make sure it is not filtered out
        if (_nodes.TryGetValue(e, out var n))
        {
            n.EnsureVisible();
            _tree.SelectedNode = n;
        }
        ShowTiles(new SiteKey(e.Group, e.Site));
    }

    // ---------------------------------------------------------------- credentials
    void ManageCredentials(Credential select = null)
    {
        using var f = new CredentialManagerForm(_creds, _entries, SaveAll, select);
        f.ShowDialog(this);
        SaveAll();
    }

    /// <summary>Servers the "Assign credential" menu applies to: the selected server, or everything in the selected site / group.</summary>
    List<ServerEntry> AssignTargets() => _tree.SelectedNode?.Tag switch
    {
        ServerEntry e => new() { e },
        SiteKey k => SiteEntries(k).ToList(),
        GroupKey g => _entries.Where(e => e.Group == g.Group).ToList(),
        _ => new()
    };

    string AssignTargetText() => _tree.SelectedNode?.Tag switch
    {
        ServerEntry e => e.DisplayName,
        SiteKey k => $"all of {k.Site}",
        GroupKey g => $"all of {g.Group}",
        _ => ""
    };

    ToolStripMenuItem AssignMenu(string text)
    {
        var menu = Glyphed(new ToolStripMenuItem(text), G.Lock);
        menu.DropDownItems.Add("(none)");          // placeholder so the arrow shows
        menu.DropDownOpening += (_, _) =>
        {
            menu.DropDownItems.Clear();
            var targets = AssignTargets();
            if (targets.Count == 0)
            {
                menu.DropDownItems.Add(new ToolStripMenuItem("Select a server, site or group first") { Enabled = false });
                return;
            }
            menu.DropDownItems.Add(new ToolStripMenuItem($"For {AssignTargetText()} ({targets.Count} server{(targets.Count == 1 ? "" : "s")})")
                                   { Enabled = false });
            menu.DropDownItems.Add(new ToolStripSeparator());

            var own = new ToolStripMenuItem("Own sign-in (no shared credential)") { Checked = targets.All(t => t.CredentialId == null) };
            own.Click += (_, _) => AssignCredential(targets, null);
            menu.DropDownItems.Add(own);
            foreach (var c in _creds.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase))
            {
                var cc = c;
                var i = new ToolStripMenuItem(c.ToString()) { Checked = targets.All(t => t.CredentialId == c.Id) };
                i.Click += (_, _) => AssignCredential(targets, cc);
                menu.DropDownItems.Add(i);
            }
            menu.DropDownItems.Add(new ToolStripSeparator());
            var mgr = new ToolStripMenuItem("New / manage credentials...", Theme.Glyph(G.Lock, Theme.Text, S(16)));
            mgr.Click += (_, _) => ManageCredentials();
            menu.DropDownItems.Add(mgr);
        };
        return menu;
    }

    void AssignCredential(List<ServerEntry> targets, Credential c)
    {
        int noOwn = 0;
        foreach (var e in targets)
        {
            e.CredentialId = c?.Id;
            if (c == null && string.IsNullOrEmpty(e.UserName) && string.IsNullOrEmpty(e.Password)) noOwn++;
        }
        SaveAll();
        Flash(c == null
            ? $"{targets.Count} server(s) now use their own sign-in" + (noOwn > 0 ? $" ({noOwn} have none stored - edit them to add one)" : "")
            : $"{targets.Count} server(s) now sign in with \"{c.Name}\"");
    }
}
