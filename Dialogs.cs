using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace ConnectivityManager;

/// <summary>Shared look for the app's dialogs.</summary>
static class Ui
{
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    public static void Prepare(Form f, string title, bool resizable = false)
    {
        f.Text = title;
        f.Font = new Font("Segoe UI", 9f);
        f.BackColor = Theme.Window;
        f.ForeColor = Theme.Text;
        f.FormBorderStyle = resizable ? FormBorderStyle.Sizable : FormBorderStyle.FixedDialog;
        f.MaximizeBox = resizable;
        f.MinimizeBox = false;
        f.ShowInTaskbar = false;
        f.ShowIcon = false;
        f.StartPosition = FormStartPosition.CenterParent;
        f.HandleCreated += (_, _) =>
        {
            int v = Theme.Dark ? 1 : 0;
            try { if (DwmSetWindowAttribute(f.Handle, 20, ref v, 4) != 0) DwmSetWindowAttribute(f.Handle, 19, ref v, 4); } catch { }
            var bar = Theme.Window; int cap = bar.R | bar.G << 8 | bar.B << 16;
            try { DwmSetWindowAttribute(f.Handle, 35, ref cap, 4); } catch { }
        };
    }

    public static Label Label(string text, bool muted = false, float size = 9f, bool bold = false) => new()
    {
        Text = text, AutoSize = true, ForeColor = muted ? Theme.Muted : Theme.Text,
        Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size), Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 6, 12, 6), UseMnemonic = false
    };

    public static TextBox Input(string text = "", bool password = false) => Style(new TextBox
    {
        Text = text ?? "", UseSystemPasswordChar = password, Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4)
    });

    public static ComboBox Combo(bool editable) => Style(new ComboBox
    {
        DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList,
        Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 4), FlatStyle = FlatStyle.Flat,
        AutoCompleteMode = editable ? AutoCompleteMode.SuggestAppend : AutoCompleteMode.None,
        AutoCompleteSource = editable ? AutoCompleteSource.ListItems : AutoCompleteSource.None
    });

    public static T Style<T>(T c) where T : Control
    {
        c.BackColor = Theme.Surface;
        c.ForeColor = Theme.Text;
        if (c is TextBox t) t.BorderStyle = BorderStyle.FixedSingle;
        return c;
    }

    public static Button Button(string text, bool primary = false)
    {
        var b = new Button
        {
            Text = text, FlatStyle = FlatStyle.Flat, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(12, 3, 12, 3), Margin = new Padding(8, 0, 0, 0), Cursor = Cursors.Hand,
            Font = new Font("Segoe UI Semibold", 9f), MinimumSize = new Size(84, 0), UseMnemonic = false
        };
        if (primary)
        {
            b.BackColor = Theme.Accent; b.ForeColor = Theme.AccentText; b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Theme.Blend(Theme.Accent, Theme.Text, 0.12f);
            b.FlatAppearance.MouseDownBackColor = Theme.Blend(Theme.Accent, Theme.Text, 0.22f);
        }
        else
        {
            b.BackColor = Theme.Surface; b.ForeColor = Theme.Text; b.FlatAppearance.BorderColor = Theme.Border;
            b.FlatAppearance.MouseOverBackColor = Theme.Hover; b.FlatAppearance.MouseDownBackColor = Theme.Border;
        }
        return b;
    }

    public static CheckBox Check(string text) => new()
    {
        Text = text, AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(8, 6, 0, 4), UseMnemonic = false
    };

    /// <summary>Right-aligned button row at the bottom of a dialog.</summary>
    public static Panel ButtonBar(Form f, params Button[] buttons)
    {
        var bar = new Panel { Dock = DockStyle.Bottom, Height = f.LogicalToDeviceUnits(58), BackColor = Theme.Bar };
        bar.Paint += (_, e) => { using var p = new Pen(Theme.Border); e.Graphics.DrawLine(p, 0, 0, bar.Width, 0); };
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false,
            Padding = new Padding(0, f.LogicalToDeviceUnits(14), f.LogicalToDeviceUnits(16), 0), BackColor = Theme.Bar
        };
        flow.Controls.AddRange(buttons);
        bar.Controls.Add(flow);
        return bar;
    }

    /// <summary>A password box with a "Show" toggle, as one row control.</summary>
    public static (Control row, TextBox box, CheckBox show) Password(string text)
    {
        var box = Input(text, true);
        var show = Check("Show");
        show.CheckedChanged += (_, _) => box.UseSystemPasswordChar = !show.Checked;
        var row = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, AutoSize = true, Margin = new Padding(0) };
        row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        row.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        row.Controls.Add(box, 0, 0);
        row.Controls.Add(show, 1, 0);
        return (row, box, show);
    }

    public static TableLayoutPanel Form2Col(Form f)
    {
        var t = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2,
            Padding = new Padding(f.LogicalToDeviceUnits(22), f.LogicalToDeviceUnits(14), f.LogicalToDeviceUnits(22), f.LogicalToDeviceUnits(14))
        };
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, f.LogicalToDeviceUnits(120)));
        t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        return t;
    }

    public static void Row(TableLayoutPanel t, string label, Control c)
    {
        t.Controls.Add(Label(label, true), 0, t.RowCount);
        t.Controls.Add(c, 1, t.RowCount);
        t.RowCount++;
    }

    public static void Section(TableLayoutPanel t, string title)
    {
        var l = Label(title.ToUpperInvariant(), true, 7.5f, true);
        l.Margin = new Padding(0, t.RowCount == 0 ? 4 : 16, 0, 4);
        t.Controls.Add(l, 0, t.RowCount);
        t.SetColumnSpan(l, 2);
        t.RowCount++;
    }

    public static void Note(TableLayoutPanel t, Label l)
    {
        l.Margin = new Padding(0, 0, 0, 6);
        t.Controls.Add(new Label { Width = 1, Height = 1 }, 0, t.RowCount);
        t.Controls.Add(l, 1, t.RowCount);
        t.RowCount++;
    }
}

// =====================================================================================================
/// <summary>Add or edit one server / web page, including which group and site it belongs to and how it signs in.</summary>
public class ServerDialog : Form
{
    const string OwnSignIn = "Use this server's own sign-in (below)";
    readonly ServerEntry _e;
    readonly List<ServerEntry> _all;
    readonly List<Credential> _creds;
    readonly Action _manageCredentials;
    readonly RadioButton _rdp = new() { Text = "Remote Desktop (RDP)", AutoSize = true, Margin = new Padding(0, 6, 18, 4) };
    readonly RadioButton _url = new() { Text = "Web page (URL)", AutoSize = true, Margin = new Padding(0, 6, 0, 4) };
    readonly TextBox _name, _loc, _host, _addr, _user;
    readonly ComboBox _group = Ui.Combo(true), _site = Ui.Combo(true), _cred = Ui.Combo(false);
    readonly NumericUpDown _port;
    readonly TextBox _pass;
    readonly Label _addrHint, _credHint;
    readonly Control _passRow;

    public ServerDialog(ServerEntry e, bool isNew, List<ServerEntry> all, List<Credential> creds, Action manageCredentials)
    {
        _e = e; _all = all; _creds = creds; _manageCredentials = manageCredentials;
        Ui.Prepare(this, isNew ? "Add server" : "Edit server - " + e.DisplayName);
        int S(int v) => LogicalToDeviceUnits(v);

        var t = Ui.Form2Col(this);

        // --- connection
        Ui.Section(t, "Connection");
        var typeRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(0), WrapContents = false };
        _rdp.ForeColor = _url.ForeColor = Theme.Text;
        typeRow.Controls.Add(_rdp); typeRow.Controls.Add(_url);
        Ui.Row(t, "Type", typeRow);
        _name = Ui.Input(e.Role);
        Ui.Row(t, "Name *", _name);
        Ui.Note(t, Ui.Label("Shown on the tile and in the tree, e.g. PACS Server, EIS, ILO.", true, 8f));
        _addr = Ui.Input(e.Address);
        Ui.Row(t, "Address *", _addr);
        _addrHint = Ui.Label("", true, 8f);
        Ui.Note(t, _addrHint);
        _port = Ui.Style(new NumericUpDown
        {
            Minimum = 1, Maximum = 65535, Value = e.Port is > 0 and <= 65535 ? e.Port : 3389,
            Width = S(100), Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 0, 4), BorderStyle = BorderStyle.FixedSingle
        });
        Ui.Row(t, "RDP port", _port);
        _host = Ui.Input(e.HostName);
        Ui.Row(t, "Host name", _host);

        // --- placement
        Ui.Section(t, "Group and site");
        foreach (var g in all.Select(x => x.Group).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s))
            _group.Items.Add(g);
        _group.Text = e.Group;
        Ui.Row(t, "Group *", _group);
        Ui.Row(t, "Site *", _site);
        Ui.Note(t, Ui.Label("Pick an existing group or site, or type a new name to create one.", true, 8f));
        _loc = Ui.Input(e.Location);
        Ui.Row(t, "Location", _loc);
        FillSites();
        _site.Text = e.Site;
        _group.TextChanged += (_, _) => { var keep = _site.Text; FillSites(); _site.Text = keep; };

        // --- sign-in
        Ui.Section(t, "Sign-in");
        var credRow = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoSize = true, Margin = new Padding(0) };
        credRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        credRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var manage = Ui.Button("Manage...");
        manage.Margin = new Padding(8, 3, 0, 3);
        manage.Click += (_, _) => { _manageCredentials?.Invoke(); FillCredentials(SelectedCredential?.Id); };
        credRow.Controls.Add(_cred, 0, 0);
        credRow.Controls.Add(manage, 1, 0);
        Ui.Row(t, "Credential", credRow);
        _credHint = Ui.Label("", true, 8f);
        Ui.Note(t, _credHint);
        _user = Ui.Input(e.UserName);
        Ui.Row(t, "Username", _user);
        var (passRow, passBox, _) = Ui.Password(e.Password);
        _pass = passBox; _passRow = passRow;
        Ui.Row(t, "Password", passRow);

        FillCredentials(e.CredentialId);
        _cred.SelectedIndexChanged += (_, _) => UpdateSignIn();

        // --- type switching
        (e.Type == ConnType.URL ? _url : _rdp).Checked = true;
        _rdp.CheckedChanged += (_, _) => UpdateType();
        UpdateType();
        UpdateSignIn();

        var save = Ui.Button(isNew ? "Add server" : "Save", true);
        var cancel = Ui.Button("Cancel");
        save.Click += (_, _) => Save();
        cancel.DialogResult = DialogResult.Cancel;
        AcceptButton = save; CancelButton = cancel;

        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
        scroll.Controls.Add(t);
        Controls.Add(scroll);
        Controls.Add(Ui.ButtonBar(this, cancel, save));

        Load += (_, _) =>
        {
            var wa = Screen.FromControl(this).WorkingArea;
            ClientSize = new Size(S(560), Math.Min(t.PreferredSize.Height + S(58) + S(28), wa.Height - S(80)));
            _name.Select();
        };
    }

    Credential SelectedCredential => _cred.SelectedItem as Credential;

    void FillSites()
    {
        _site.Items.Clear();
        foreach (var s in _all.Where(x => string.Equals(x.Group, _group.Text.Trim(), StringComparison.OrdinalIgnoreCase))
                              .Select(x => x.Site).Where(s => !string.IsNullOrWhiteSpace(s))
                              .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s))
            _site.Items.Add(s);
    }

    void FillCredentials(Guid? select)
    {
        _cred.Items.Clear();
        _cred.Items.Add(OwnSignIn);
        foreach (var c in _creds.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)) _cred.Items.Add(c);
        var hit = select is { } id ? _creds.FirstOrDefault(c => c.Id == id) : null;
        _cred.SelectedItem = hit != null ? hit : OwnSignIn;
        UpdateSignIn();
    }

    void UpdateType()
    {
        bool rdp = _rdp.Checked;
        _port.Enabled = rdp;
        _addrHint.Text = rdp ? "IP address or DNS name, optionally with :port (e.g. 10.0.1.11 or 10.0.1.11:3390)."
                             : "Full address of the page, e.g. https://10.0.1.40";
    }

    void UpdateSignIn()
    {
        var c = SelectedCredential;
        bool own = c == null;
        _user.Enabled = _passRow.Enabled = own;
        _user.BackColor = _pass.BackColor = own ? Theme.Surface : Theme.Inset;
        _credHint.Text = own
            ? (_creds.Count == 0 ? "Tip: create shared credentials with Manage... and reuse them on many servers."
                                 : "Or pick a saved credential above to share one sign-in across servers.")
            : $"Signs in as {(string.IsNullOrEmpty(c.UserName) ? "(no username)" : c.UserName)}. " +
              "Changing the credential later updates every server that uses it.";
    }

    void Save()
    {
        string Need(Control c, string what)
        {
            if (!string.IsNullOrWhiteSpace(c.Text)) return null;
            c.Focus();
            return what + " is required.";
        }
        var err = Need(_name, "Name") ?? Need(_addr, "Address") ?? Need(_group, "Group") ?? Need(_site, "Site");
        if (err != null) { MessageBox.Show(this, err, Text, MessageBoxButtons.OK, MessageBoxIcon.Information); return; }

        string addr = _addr.Text.Trim();
        if (_url.Checked && !addr.Contains("://")) addr = "https://" + addr;

        _e.Type = _url.Checked ? ConnType.URL : ConnType.RDP;
        _e.Role = _name.Text.Trim();
        _e.Address = addr;
        _e.Port = (int)_port.Value;
        _e.HostName = _host.Text.Trim();
        _e.Group = MatchExisting(_group.Text.Trim(), _all.Select(x => x.Group));
        _e.Site = MatchExisting(_site.Text.Trim(), _all.Where(x => x.Group == _e.Group).Select(x => x.Site));
        _e.Location = _loc.Text.Trim();
        _e.CredentialId = SelectedCredential?.Id;
        if (SelectedCredential == null) { _e.UserName = _user.Text.Trim(); _e.Password = _pass.Text; }
        DialogResult = DialogResult.OK;
    }

    /// <summary>"north region" joins the existing "North Region" instead of creating a near-duplicate.</summary>
    static string MatchExisting(string typed, IEnumerable<string> existing) =>
        existing.FirstOrDefault(s => string.Equals(s, typed, StringComparison.OrdinalIgnoreCase)) ?? typed;
}

// =====================================================================================================
/// <summary>Create, edit and delete named credentials, and assign them to servers.</summary>
public class CredentialManagerForm : Form
{
    readonly List<Credential> _creds;
    readonly List<ServerEntry> _entries;
    readonly Action _save;
    readonly ListBox _list = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false };
    readonly TextBox _name = Ui.Input(), _user = Ui.Input(), _notes;
    readonly TextBox _pass;
    readonly Label _usedBy = Ui.Label("", true, 8.5f);
    readonly Panel _detail = new() { Dock = DockStyle.Fill };
    readonly Label _empty;
    Credential _cur;
    bool _dirty, _loading;

    public CredentialManagerForm(List<Credential> creds, List<ServerEntry> entries, Action save, Credential select = null)
    {
        _creds = creds; _entries = entries; _save = save;
        Ui.Prepare(this, "Credential Manager", resizable: true);
        int S(int v) => LogicalToDeviceUnits(v);
        Size = new Size(S(820), S(540));
        MinimumSize = new Size(S(680), S(440));

        // ---- left: list + new/delete
        var left = new Panel { Dock = DockStyle.Left, Width = S(290), BackColor = Theme.Sidebar, Padding = new Padding(S(10)) };
        var head = Ui.Label("SAVED CREDENTIALS", true, 7.5f, true);
        head.Dock = DockStyle.Top; head.AutoSize = false; head.Height = S(26); head.Padding = new Padding(S(4), 0, 0, 0);
        head.TextAlign = ContentAlignment.MiddleLeft; head.BackColor = Theme.Sidebar;
        _list.BackColor = Theme.Sidebar; _list.ForeColor = Theme.Text;
        _list.ItemHeight = S(50);
        _list.DrawItem += DrawItem;
        _list.SelectedIndexChanged += (_, _) => { if (!_loading) Display(_list.SelectedItem as Credential); };
        var newBtn = Ui.Button("+ New credential", true);
        var delBtn = Ui.Button("Delete");
        newBtn.Margin = new Padding(0); delBtn.Margin = new Padding(S(8), 0, 0, 0);
        var leftBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = S(44), Padding = new Padding(0, S(8), 0, 0), BackColor = Theme.Sidebar, WrapContents = false };
        leftBar.Controls.Add(newBtn); leftBar.Controls.Add(delBtn);
        left.Controls.Add(_list); left.Controls.Add(leftBar); left.Controls.Add(head);
        newBtn.Click += (_, _) => NewCredential();
        delBtn.Click += (_, _) => DeleteCredential();

        // ---- right: details
        var t = Ui.Form2Col(this);
        Ui.Section(t, "Details");
        Ui.Row(t, "Name *", _name);
        Ui.Note(t, Ui.Label("A label you'll recognise, e.g. \"Hospital domain admin\".", true, 8f));
        Ui.Row(t, "Username", _user);
        Ui.Note(t, Ui.Label("user, DOMAIN\\user or user@domain", true, 8f));
        var (passRow, passBox, _) = Ui.Password("");
        _pass = passBox;
        Ui.Row(t, "Password", passRow);
        _notes = Ui.Input();
        _notes.Multiline = true; _notes.Height = S(54); _notes.ScrollBars = ScrollBars.Vertical;
        Ui.Row(t, "Notes", _notes);
        Ui.Section(t, "Used by");
        _usedBy.MaximumSize = new Size(S(440), 0);
        t.Controls.Add(_usedBy, 0, t.RowCount); t.SetColumnSpan(_usedBy, 2); t.RowCount++;
        var assign = Ui.Button("Assign to servers...");
        assign.Margin = new Padding(0, S(8), 0, 0);
        assign.Click += (_, _) => AssignServers();
        t.Controls.Add(assign, 0, t.RowCount); t.SetColumnSpan(assign, 2); t.RowCount++;

        foreach (var tb in new[] { _name, _user, _pass, _notes })
            tb.TextChanged += (_, _) => { if (!_loading) _dirty = true; };
        _name.TextChanged += (_, _) => { if (!_loading && _cur != null) { _cur.Name = _name.Text; _list.Invalidate(); } };

        _detail.AutoScroll = true;
        _detail.Controls.Add(t);
        _empty = Ui.Label("No credentials yet.\n\nCreate one with \"+ New credential\", then pick it when you add or edit a server, " +
                          "or use \"Assign to servers...\" to apply it to many servers at once.", true);
        _empty.AutoSize = false; _empty.Dock = DockStyle.Fill; _empty.TextAlign = ContentAlignment.MiddleCenter;
        _empty.Padding = new Padding(S(40));
        var right = new Panel { Dock = DockStyle.Fill };
        right.Controls.Add(_detail);
        right.Controls.Add(_empty);

        var saveBtn = Ui.Button("Save", true);
        var close = Ui.Button("Close");
        saveBtn.Click += (_, _) => { Apply(); _save(); _list.Invalidate(); UpdateUsedBy(); };
        close.Click += (_, _) => Close();
        CancelButton = close;

        Controls.Add(right);
        Controls.Add(new Panel { Dock = DockStyle.Left, Width = 1, BackColor = Theme.Border });
        Controls.Add(left);
        Controls.Add(Ui.ButtonBar(this, close, saveBtn));

        FormClosing += (_, _) => { if (Apply()) _save(); };
        Reload(select ?? _creds.FirstOrDefault());
    }

    void Reload(Credential select)
    {
        _loading = true;
        _list.Items.Clear();
        foreach (var c in _creds.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase)) _list.Items.Add(c);
        _list.SelectedItem = select;
        _loading = false;
        Display(select);
    }

    void Display(Credential c)
    {
        if (!ReferenceEquals(c, _cur) && Apply()) _save();
        _cur = c;
        _loading = true;
        _name.Text = c?.Name ?? ""; _user.Text = c?.UserName ?? ""; _pass.Text = c?.Password ?? ""; _notes.Text = c?.Notes ?? "";
        _loading = false;
        _dirty = false;
        _detail.Visible = c != null;
        _empty.Visible = c == null;
        UpdateUsedBy();
    }

    /// <summary>Copies the edit boxes into the current credential. Returns true if anything changed.</summary>
    bool Apply()
    {
        if (_cur == null || !_dirty) return false;
        _cur.Name = string.IsNullOrWhiteSpace(_name.Text) ? "Untitled credential" : _name.Text.Trim();
        _cur.UserName = _user.Text.Trim();
        _cur.Password = _pass.Text;
        _cur.Notes = _notes.Text;
        _dirty = false;
        return true;
    }

    List<ServerEntry> Users(Credential c) => c == null ? new() : _entries.Where(e => e.CredentialId == c.Id).ToList();

    void UpdateUsedBy()
    {
        var u = Users(_cur);
        _usedBy.Text = u.Count == 0 ? "Not assigned to any server yet."
            : $"{u.Count} server{(u.Count == 1 ? "" : "s")}: " +
              string.Join(",  ", u.Take(6).Select(e => $"{e.Site} › {e.DisplayName}")) + (u.Count > 6 ? $"  +{u.Count - 6} more" : "");
    }

    void NewCredential()
    {
        if (Apply()) _save();
        var c = new Credential { Name = "New credential" };
        _creds.Add(c);
        _save();
        Reload(c);
        _name.Focus(); _name.SelectAll();
    }

    void DeleteCredential()
    {
        if (_cur is not { } c) return;
        var u = Users(c);
        string msg = u.Count == 0 ? $"Delete the credential \"{c.Name}\"?"
            : $"\"{c.Name}\" is used by {u.Count} server(s).\n\nThose servers will keep working: its username and password " +
              "are copied into each server's own sign-in.\n\nDelete it?";
        if (MessageBox.Show(this, msg, "Delete credential", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                            MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        foreach (var e in u) { e.UserName = c.UserName; e.Password = c.Password; e.CredentialId = null; }
        _cur = null; _dirty = false;
        _creds.Remove(c);
        _save();
        Reload(_creds.OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).FirstOrDefault());
    }

    void AssignServers()
    {
        if (_cur == null) return;
        if (Apply()) _save();
        using var f = new AssignCredentialForm(_cur, _entries);
        if (f.ShowDialog(this) == DialogResult.OK) { _save(); UpdateUsedBy(); _list.Invalidate(); }
    }

    void DrawItem(object sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var c = (Credential)_list.Items[e.Index];
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        int S(int v) => LogicalToDeviceUnits(v);
        using (var bg = new SolidBrush(Theme.Sidebar)) g.FillRectangle(bg, e.Bounds);
        bool sel = (e.State & DrawItemState.Selected) != 0;
        var r = new RectangleF(e.Bounds.X + 1, e.Bounds.Y + S(2), e.Bounds.Width - 3, e.Bounds.Height - S(4));
        if (sel)
        {
            using var p = Theme.Round(r, S(6));
            using var b = new SolidBrush(Theme.AccentSoft);
            g.FillPath(b, p);
        }
        var badge = new RectangleF(r.X + S(8), r.Y + (r.Height - S(30)) / 2, S(30), S(30));
        using (var bp = Theme.Round(badge, S(7)))
        using (var bb = new SolidBrush(sel ? Theme.Surface : Theme.AccentSoft))
            g.FillPath(bb, bp);
        using (var gf = Theme.GlyphFont(10f))
            TextRenderer.DrawText(g, G.Lock, gf, Rectangle.Round(badge), Theme.Accent,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        int x = (int)badge.Right + S(10), w = (int)r.Right - x - S(8);
        int n = _entries.Count(s => s.CredentialId == c.Id);
        using var tf = new Font("Segoe UI Semibold", 9.5f);
        using var sf = new Font("Segoe UI", 8f);
        var flags = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(g, c.Name, tf, new Rectangle(x, (int)r.Y + S(5), w, S(20)), Theme.Text, flags);
        TextRenderer.DrawText(g, $"{(string.IsNullOrEmpty(c.UserName) ? "no username" : c.UserName)}  ·  {n} server{(n == 1 ? "" : "s")}",
            sf, new Rectangle(x, (int)r.Y + S(24), w, S(18)), Theme.Muted, flags);
    }
}

// =====================================================================================================
/// <summary>Tick the servers that should sign in with a credential.</summary>
public class AssignCredentialForm : Form
{
    readonly Credential _c;
    readonly List<ServerEntry> _entries;
    readonly HashSet<ServerEntry> _checked;
    readonly CheckedListBox _list = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, CheckOnClick = true, IntegralHeight = false };
    readonly TextBox _filter = Ui.Input();
    readonly Label _count = Ui.Label("", true, 8.5f);
    bool _loading;

    sealed record Row(ServerEntry E, Guid Assigning)
    {
        public override string ToString()
        {
            var other = E.Credential is { } c && c.Id != Assigning ? $"   [now uses {c.Name}]" : "";
            return $"{E.Group}  ›  {E.Site}  ›  {E.DisplayName}     {E.Address}{other}";
        }
    }

    public AssignCredentialForm(Credential c, List<ServerEntry> entries)
    {
        _c = c; _entries = entries;
        _checked = entries.Where(e => e.CredentialId == c.Id).ToHashSet();
        Ui.Prepare(this, $"Assign \"{c.Name}\" to servers", resizable: true);
        int S(int v) => LogicalToDeviceUnits(v);
        Size = new Size(S(720), S(560));
        MinimumSize = new Size(S(520), S(400));

        var top = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 4, Padding = new Padding(S(16), S(14), S(16), S(8)) };
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        top.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var all = Ui.Button("Tick shown"); var none = Ui.Button("Untick shown");
        all.Margin = none.Margin = new Padding(S(8), S(3), 0, S(3));
        top.Controls.Add(Ui.Label("Filter", true), 0, 0);
        top.Controls.Add(_filter, 1, 0);
        top.Controls.Add(all, 2, 0);
        top.Controls.Add(none, 3, 0);
        var note = Ui.Label("Ticked servers sign in with this credential. Unticked servers that used it go back to their own sign-in.", true, 8f);
        top.Controls.Add(note, 0, 1); top.SetColumnSpan(note, 4);

        var wrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(S(16), 0, S(16), S(8)) };
        _list.BackColor = Theme.Surface; _list.ForeColor = Theme.Text;
        wrap.Controls.Add(_list);

        _filter.TextChanged += (_, _) => Fill();
        _list.ItemCheck += (_, e) =>
        {
            if (_loading) return;
            var row = (Row)_list.Items[e.Index];
            if (e.NewValue == CheckState.Checked) _checked.Add(row.E); else _checked.Remove(row.E);
            BeginInvoke(UpdateCount);
        };
        all.Click += (_, _) => SetShown(true);
        none.Click += (_, _) => SetShown(false);

        var ok = Ui.Button("Apply", true);
        var cancel = Ui.Button("Cancel");
        cancel.DialogResult = DialogResult.Cancel;
        CancelButton = cancel;
        ok.Click += (_, _) =>
        {
            foreach (var e in _entries)
                if (_checked.Contains(e)) e.CredentialId = _c.Id;
                else if (e.CredentialId == _c.Id) e.CredentialId = null;
            DialogResult = DialogResult.OK;
        };

        var bar = Ui.ButtonBar(this, cancel, ok);
        _count.Dock = DockStyle.Left; _count.Padding = new Padding(S(16), S(18), 0, 0);
        bar.Controls.Add(_count);

        Controls.Add(wrap);
        Controls.Add(top);
        Controls.Add(bar);
        Fill();
    }

    void Fill()
    {
        var f = _filter.Text.Trim();
        _loading = true;
        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var e in _entries.OrderBy(e => e.Group).ThenBy(e => e.Site).ThenBy(e => e.DisplayName))
        {
            if (f != "" && !new[] { e.Group, e.Site, e.DisplayName, e.Address, e.HostName }
                    .Any(s => s != null && s.Contains(f, StringComparison.OrdinalIgnoreCase))) continue;
            _list.Items.Add(new Row(e, _c.Id), _checked.Contains(e));
        }
        _list.EndUpdate();
        _loading = false;
        UpdateCount();
    }

    void SetShown(bool on)
    {
        foreach (Row r in _list.Items) if (on) _checked.Add(r.E); else _checked.Remove(r.E);
        Fill();
    }

    void UpdateCount() => _count.Text = $"{_checked.Count} of {_entries.Count} servers ticked";
}
