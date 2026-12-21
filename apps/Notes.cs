// Notes: folders, the list and the note itself. Each note is a file of its own (id.rtf); notes.txt lists them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Notes")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Notes", x => { var w = new NotesWin(); App.Win = w; return w; }, dir => ((NotesWin)App.Win).Check(dir)); }
}

class Note
{
    public string Id, Folder, Text = ""; public bool Pin; public DateTime Mod; public DateTime? Gone;
    public string Title { get { return Text.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x != "") ?? "New Note"; } }
    public string More { get { return Text.Split('\n').Select(x => x.Trim()).Where(x => x != "").Skip(1).FirstOrDefault() ?? "No additional text"; } }
}

class NotesWin : MacWin
{
    const string All = "*", Trash = "-", Main = "Notes";
    readonly List<Note> notes = new List<Note>(); readonly List<string> folders = new List<string>();
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }, list = new ListBox { Style = (Style)U.Res["Side"] };
    readonly TextBox find = new TextBox(); readonly RichTextBox ed = new RichTextBox(); readonly TextBlock date = U.T("", 11, false, "Text2"), head = U.T("", 15, true), count = U.T("", 11, false, "Text2");
    readonly DispatcherTimer save; readonly DockPanel page = new DockPanel(); string folder = All; Note cur; bool quiet, dirty; int sort;

    public NotesWin() : base("Notes", "notes.png", 980, 640, 190)
    {
        App.Win = this; Load(); if (!App.Testing) FromNotepad(IOPath_(@"Packages\Microsoft.WindowsNotepad_8wekyb3d8bbwe\LocalState\TabState")); sort = Reg.Int(@"HKCU\Software\MacamMac", "notesSort", 0);
        var add = K.Bare(Line(0xE710, "New Folder"), "New folder", NewFolder); add.Margin = new Thickness(16, 6, 10, 14); DockPanel.SetDock(add, Side.Bottom); LeftSide.Children.Add(add); LeftSide.Children.Add(side);
        side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (quiet || i == null || i.Tag == null) return; folder = (string)i.Tag; Rows(true); };

        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(258) }); g.ColumnDefinitions.Add(new ColumnDefinition()); RightSide.Children.Add(g);
        var mid = new DockPanel(); var mb = U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = mid }, Border.BorderBrushProperty, "Line"); g.Children.Add(mb);
        var mt = new DockPanel { Margin = new Thickness(16, 12, 8, 8), Height = 32 }; Button more = null; more = Tool(0xE712, "Sort", () => K.Drop(more, K.Menu(new[] { "Date Edited", "Title" }.Select((t, i) => (object)K.Item(t, () => { sort = i; Reg.Set(@"HKCU\Software\MacamMac", "notesSort", i); Rows(false); }, null, sort == i)).ToArray())));
        var bin = Tool(0xE74D, "Delete note", () => Delete(cur)); DockPanel.SetDock(more, Side.Right); DockPanel.SetDock(bin, Side.Right); mt.Children.Add(more); mt.Children.Add(bin); var ht = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; ht.Children.Add(head); ht.Children.Add(count); mt.Children.Add(ht); DockPanel.SetDock(mt, Side.Top); mid.Children.Add(mt); mid.Children.Add(list);
        list.SelectionChanged += (s, e) => { var i = list.SelectedItem as ListBoxItem; if (!quiet && i != null && i.Tag != null) Open((Note)i.Tag); };

        Grid.SetColumn(page, 1); g.Children.Add(page); var bar = new DockPanel { Margin = new Thickness(10, 12, 12, 6), Height = 32 }; DockPanel.SetDock(bar, Side.Top); page.Children.Add(bar);
        var fb = SearchBox(find); fb.Width = 170; DockPanel.SetDock(fb, Side.Right); bar.Children.Add(fb); find.TextChanged += (s, e) => { if (find.Text != "" && folder != Trash) folder = All; Sides(); Rows(true); };
        var tools = new StackPanel { Orientation = Orientation.Horizontal }; bar.Children.Add(tools); tools.Children.Add(Tool(0xE70F, "New note (Ctrl+N)", New, 15)); Button fmt = null; fmt = Tool(0xE8D2, "Format", () => K.Drop(fmt, Formats()), 15); tools.Children.Add(fmt); tools.Children.Add(Tool(0xE9D5, "Checklist", CheckLine, 15)); Button pin = null; pin = Tool(0xE718, "Pin", () => Pin(cur), 15); tools.Children.Add(pin);
        date.HorizontalAlignment = HorizontalAlignment.Center; date.Margin = new Thickness(0, 0, 0, 6); DockPanel.SetDock(date, Side.Top); page.Children.Add(date);
        ed.Background = Brushes.Transparent; ed.BorderThickness = new Thickness(0); ed.Padding = new Thickness(22, 0, 22, 16); ed.FontSize = 14; ed.AcceptsTab = true; ed.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; U.Dyn(ed, Control.ForegroundProperty, "Text"); U.Dyn(ed, System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "Text"); AutomationProperties.SetName(ed, "Note"); SpellCheck.SetIsEnabled(ed, false); page.Children.Add(ed);
        ed.TextChanged += (s, e) => { if (quiet || cur == null) return; dirty = true; save.Stop(); save.Start(); }; ed.PreviewMouseLeftButtonUp += Tick; ed.PreviewKeyDown += Keys_; DataObject.AddPastingHandler(ed, (s, e) => { if (e.DataObject.GetDataPresent(DataFormats.UnicodeText)) e.FormatToApply = DataFormats.UnicodeText; });
        ed.ContextMenu = null; ed.ContextMenuOpening += (s, e) => { e.Handled = true; var m = Formats(); m.Items.Insert(0, new Separator()); m.Items.Insert(0, K.Item("Paste", ed.Paste, "Ctrl+V")); m.Items.Insert(0, K.Item("Copy", ed.Copy, "Ctrl+C")); m.Items.Insert(0, K.Item("Cut", ed.Cut, "Ctrl+X")); m.IsOpen = true; };
        save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; save.Tick += (s, e) => { save.Stop(); Save(true); };
        PreviewKeyDown += (s, e) => { bool c = Keyboard.Modifiers == ModifierKeys.Control; if (c && e.Key == Key.N) { New(); e.Handled = true; } else if (c && e.Key == Key.F) { find.Focus(); e.Handled = true; } else if (e.Key == Key.Delete && list.IsKeyboardFocusWithin) { Delete(cur); e.Handled = true; } };
        Closing += (s, e) => { save.Stop(); Save(false); }; Deactivated += (s, e) => { save.Stop(); Save(true); };
        Sides(); Rows(true);
    }

    // ---- What is written in Windows' Notepad ----
    static string IOPath_(string p) { return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), p); }
    static uint Crc(byte[] b, int from, int to) { uint c = ~0u; for (int i = from; i < to; i++) { c ^= b[i]; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320 : c >> 1; } return ~c; }
    static int Num(byte[] b, ref int p) { long r = 0; for (int s = 0; s < 70; s += 7) { var c = b[p++]; r |= (long)(c & 127) << s; if (c < 128) return (int)r; } throw new InvalidDataException("number"); }
    static void Same(byte[] b, int from, ref int p) { if (Crc(b, from, p) != ((uint)b[p] << 24 | (uint)b[p + 1] << 16 | (uint)b[p + 2] << 8 | b[p + 3])) throw new InvalidDataException("checksum"); p += 4; }
    // One tab as Notepad keeps it: "NP", the text with a checksum, then the changes since. Null for its other files.
    static string Tab(byte[] b)
    {
        if (b.Length < 12 || b[0] != 'N' || b[1] != 'P' || b[2] != 0 || b[3] > 1) return null; int p = 4;
        if (b[3] == 1) { int n = Num(b, ref p); p += 2 * n; Num(b, ref p); p += 2; Num(b, ref p); p += 33; }   // The file's name, size, kind, time and hash.
        p++; Num(b, ref p); Num(b, ref p); p += 4 + b[p + 3]; int len = Num(b, ref p); var t = new System.Text.StringBuilder(System.Text.Encoding.Unicode.GetString(b, p, 2 * len)); p += 2 * len + 1; Same(b, 3, ref p);
        while (p < b.Length) { int from = p, at = Num(b, ref p), gone = Num(b, ref p), more = Num(b, ref p); t.Remove(at, gone).Insert(at, System.Text.Encoding.Unicode.GetString(b, p, 2 * more)); p += 2 * more; Same(b, from, ref p); }
        return t.ToString().Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd('\n');
    }
    // Each tab becomes a note in the folder "Notepad"; Notepad's own files are only read. A tab changed
    // later updates its note, unless the note was changed here: then it comes as another note.
    void FromNotepad(string dir)
    {
        const string Box = "Notepad"; if (!Directory.Exists(dir)) return; var known = Store.Read("notepad.txt").ToDictionary(r => r[0], r => Store.At(r, 1)); bool any = false;
        foreach (var f in new DirectoryInfo(dir).GetFiles("*.bin"))
        {
            string text; var tab = System.IO.Path.GetFileNameWithoutExtension(f.Name); if (tab.Contains(".")) continue;
            try { using (var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) { var b = new byte[s.Length]; int n = 0, k; while (n < b.Length && (k = s.Read(b, n, b.Length - n)) > 0) n += k; text = Tab(b); } }
            catch (Exception e) { if (!(e is IOException || e is InvalidDataException || e is IndexOutOfRangeException || e is ArgumentException || e is UnauthorizedAccessException)) throw; App.Log(e); continue; }
            if (string.IsNullOrWhiteSpace(text)) continue; var raw = System.Text.Encoding.Unicode.GetBytes(text); string mark = Crc(raw, 0, raw.Length).ToString("x8"), old; if (known.TryGetValue(tab, out old) && old == mark) continue;
            var id = "np" + tab.Replace("-", ""); var note = notes.FirstOrDefault(n => n.Id == id); if (note != null) { var was = System.Text.Encoding.Unicode.GetBytes(note.Text); if (note.Gone != null || Crc(was, 0, was.Length).ToString("x8") != old) { note = null; id += mark; } }
            if (note == null) { if (notes.Any(n => n.Id == id)) { known[tab] = mark; any = true; continue; } notes.Add(note = new Note { Id = id, Folder = Box }); } else if (File.Exists(Store.File(id + ".rtf"))) File.Delete(Store.File(id + ".rtf"));
            note.Text = text; note.Mod = f.LastWriteTime; known[tab] = mark; any = true;
        }
        if (!any) return; if (!folders.Contains(Box)) folders.Add(Box); Index(); Store.Write("notepad.txt", known.Select(x => new[] { x.Key, x.Value }));
    }
    void CheckNotepad()
    {
        var dir = Store.File("tabs"); Directory.CreateDirectory(dir); Func<string, byte[]> u = System.Text.Encoding.Unicode.GetBytes;
        Func<byte[], int, byte[]> seal = (b, from) => { var c = Crc(b, from, b.Length); return b.Concat(new[] { (byte)(c >> 24), (byte)(c >> 16), (byte)(c >> 8), (byte)c }).ToArray(); };
        Func<string, byte[]> tab = t => seal(new byte[] { 78, 80, 0, 0, 1, 0, 0, 1, 0, 0, 0, (byte)t.Length }.Concat(u(t)).Concat(new byte[] { 1 }).ToArray(), 3);
        var one = tab("Resep\rgula"); File.WriteAllBytes(dir + "/a.bin", one.Concat(seal(new byte[] { 6, 4, 5 }.Concat(u("garam")).ToArray(), 0)).ToArray());
        File.WriteAllBytes(dir + "/b.bin", seal(new byte[] { 78, 80, 0, 1, 2 }.Concat(u("C:")).Concat(new byte[] { 3, 5, 1, 200, 201, 202, 203, 204, 205, 206, 237, 1 }).Concat(new byte[33]).Concat(new byte[] { 1, 0, 0, 1, 0, 0, 0, 3 }).Concat(u("isi")).Concat(new byte[] { 0 }).ToArray(), 3));
        one[14] ^= 1; File.WriteAllBytes(dir + "/c.bin", one); int before = notes.Count, bad = App.Errors; FromNotepad(dir); App.Errors = bad;
        K.Must(notes.Count == before + 2 && notes.Any(n => n.Id == "npa" && n.Text == "Resep\ngaram") && notes.Any(n => n.Text == "isi"), "Notepad tabs"); FromNotepad(dir); App.Errors = bad; K.Must(notes.Count == before + 2, "Notepad tabs once");
        File.WriteAllBytes(dir + "/a.bin", tab("Resep baru")); FromNotepad(dir); App.Errors = bad; K.Must(notes.Count == before + 2 && notes.First(n => n.Id == "npa").Text == "Resep baru", "Notepad tab changed");
        notes.First(n => n.Id == "npa").Text = "punyaku"; File.WriteAllBytes(dir + "/a.bin", tab("Resep lain")); FromNotepad(dir); App.Errors = bad; K.Must(notes.Any(n => n.Text == "punyaku") && notes.Any(n => n.Text == "Resep lain"), "own changes stay");
        notes.RemoveAll(n => n.Id.StartsWith("np")); folders.Remove("Notepad");
    }

    // ---- Files ----
    void Load()
    {
        foreach (var r in Store.Read("notes.txt")) if (r[0] == "folder") folders.Add(Store.At(r, 1)); else if (r[0] == "note") notes.Add(new Note { Id = Store.At(r, 1), Folder = Store.At(r, 2), Pin = Store.At(r, 3) == "1", Mod = Store.D(Store.At(r, 4)) ?? DateTime.Now, Gone = Store.D(Store.At(r, 5)), Text = Store.At(r, 6) });
        if (!folders.Contains(Main)) folders.Insert(0, Main);
        // Deleted notes stay for 30 days, as on a Mac.
        foreach (var n in notes.Where(n => n.Gone != null && n.Gone < DateTime.Now.AddDays(-30)).ToList()) Erase(n);
    }
    void Index() { Store.Write("notes.txt", folders.Select(f => new[] { "folder", f }).Concat(notes.Select(n => new[] { "note", n.Id, n.Folder, n.Pin ? "1" : "", Store.D(n.Mod), Store.D(n.Gone), n.Text }))); }
    void Erase(Note n) { notes.Remove(n); foreach (var f in new[] { ".rtf", ".rtf.bak" }) if (File.Exists(Store.File(n.Id + f))) File.Delete(Store.File(n.Id + f)); }
    void Save(bool draw)
    {
        if (!dirty || cur == null) return; dirty = false; var r = new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd); var text = r.Text.Replace("\r", "").TrimEnd('\n');
        using (var m = new MemoryStream()) { r.Save(m, DataFormats.Rtf); Store.Bytes(cur.Id + ".rtf", m.ToArray()); }
        cur.Text = text; cur.Mod = DateTime.Now; Index(); if (draw) { Date(); Rows(false); }
    }

    // ---- Left side and list ----
    static FrameworkElement Line(int glyph, string name, string n = null)
    {
        var d = new DockPanel(); if (n != null) { var c = new TextBlock { Text = n, FontSize = 12, Opacity = .6, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(c, Side.Right); d.Children.Add(c); }
        var i = new TextBlock { Text = ((char)glyph).ToString(), FontFamily = U.Icons, FontSize = 14, Foreground = U.B(0xFFB800), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }; d.Children.Add(i); d.Children.Add(new TextBlock { Text = name, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }); U.Dyn(d, TextElement.ForegroundProperty, n == null ? "Text2" : "Text"); if (n != null) d.ClearValue(TextElement.ForegroundProperty); return d;
    }
    IEnumerable<Note> In(string f) { return notes.Where(n => f == Trash ? n.Gone != null : n.Gone == null && (f == All || n.Folder == f)); }
    void Sides()
    {
        quiet = true; side.Items.Clear(); side.HorizontalContentAlignment = HorizontalAlignment.Stretch; Action<string, string, int> a = (tag, name, g) => { var i = new ListBoxItem { Content = Line(g, name, In(tag).Count().ToString()), Tag = tag, Height = 28, HorizontalContentAlignment = HorizontalAlignment.Stretch }; ((FrameworkElement)i.Content).Width = 154; if (tag != All && tag != Trash) i.ContextMenu = K.Menu(tag == Main ? null : K.Item("Rename...", () => Rename(tag)), tag == Main ? null : K.Item("Delete Folder", () => DropFolder(tag)), K.Item("New Folder...", NewFolder)); side.Items.Add(i); if (tag == folder) side.SelectedItem = i; if (tag != All && tag != Trash) { i.AllowDrop = true; i.Drop += (s, e) => { var n = e.Data.GetData("MacNote") as string; var x = notes.FirstOrDefault(z => z.Id == n); if (x != null) { x.Folder = tag; x.Gone = null; Index(); Sides(); Rows(false); } }; } };
        side.Items.Add(new ListBoxItem { Content = U.T("On This PC", 11, true, "Text2"), IsEnabled = false, Height = 24 }); a(All, "All Notes", 0xE8B7); foreach (var f in folders) a(f, f, 0xE8B7); if (In(Trash).Any() || folder == Trash) a(Trash, "Recently Deleted", 0xE74D); quiet = false;
    }
    void Rows(bool first)
    {
        var q = find.Text.Trim(); var some = In(folder).Where(n => q == "" || n.Text.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList(); some = (sort == 1 ? some.OrderByDescending(n => n.Pin).ThenBy(n => n.Title, StringComparer.CurrentCultureIgnoreCase) : some.OrderByDescending(n => n.Pin).ThenByDescending(n => n.Mod)).ToList();
        head.Text = folder == All ? "All Notes" : folder == Trash ? "Recently Deleted" : folder; count.Text = some.Count + (some.Count == 1 ? " note" : " notes"); quiet = true; list.Items.Clear(); string group = null;
        foreach (var n in some)
        {
            int days = (DateTime.Today - n.Mod.Date).Days; var h = n.Pin && folder != Trash ? "Pinned" : days <= 0 ? "Today" : days == 1 ? "Yesterday" : days < 7 ? "Previous 7 Days" : days < 30 ? "Previous 30 Days" : n.Mod.ToString("yyyy", K.En); if (h != group && (sort == 0 || h == "Pinned")) { list.Items.Add(new ListBoxItem { Content = U.T(h, 12, true), IsEnabled = false, Height = 28 }); } group = h;
            var p = new StackPanel { Width = 206 }; p.Children.Add(new TextBlock { Text = n.Title, FontWeight = FontWeights.SemiBold, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis }); p.Children.Add(new TextBlock { Text = (days <= 0 ? K.Time(n.Mod) : days < 7 ? n.Mod.ToString("dddd", K.En) : n.Mod.ToString("d", K.Loc)) + "  " + n.More, FontSize = 12, Opacity = .7, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
            if (folder == All && folders.Count > 1) p.Children.Add(new TextBlock { Text = n.Folder, FontSize = 11, Opacity = .55, Margin = new Thickness(0, 2, 0, 0) }); var x = n; var i = new ListBoxItem { Content = p, Tag = n, Height = folder == All && folders.Count > 1 ? 66 : 50, ContextMenu = For(n) }; AutomationProperties.SetName(i, n.Title);
            i.PreviewMouseMove += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed && list.SelectedItem == s) { var at = e.GetPosition(i); if (at.X < 4 || at.Y < 2 || at.Y > i.ActualHeight - 2) DragDrop.DoDragDrop(i, new DataObject("MacNote", x.Id), DragDropEffects.Move); } }; list.Items.Add(i);
        }
        if (first || cur == null || !some.Contains(cur)) { quiet = false; Open(some.FirstOrDefault()); quiet = true; } list.SelectedItem = list.Items.OfType<ListBoxItem>().FirstOrDefault(i => i.Tag != null && i.Tag == cur); quiet = false;
    }
    ContextMenu For(Note n)
    {
        if (n.Gone != null) return K.Menu(K.Item("Recover", () => { n.Gone = null; Index(); Sides(); Rows(true); }), K.Item("Delete Permanently...", () => Delete(n)));
        var m = K.Menu(K.Item(n.Pin ? "Unpin Note" : "Pin Note", () => Pin(n)), K.Item("Duplicate Note", () => { Save(false); var c = new Note { Id = Store.Id(), Folder = n.Folder, Text = n.Text, Mod = DateTime.Now }; if (File.Exists(Store.File(n.Id + ".rtf"))) File.Copy(Store.File(n.Id + ".rtf"), Store.File(c.Id + ".rtf")); notes.Add(c); cur = c; Index(); Sides(); Rows(false); Open(c); }), new Separator());
        foreach (var f in folders.Where(f => f != n.Folder)) { var x = f; m.Items.Add(K.Item("Move to " + x, () => { n.Folder = x; Index(); Sides(); Rows(false); })); } if (folders.Count > 1) m.Items.Add(new Separator()); m.Items.Add(K.Item("Delete", () => Delete(n), "Del")); return m;
    }

    void Open(Note n)
    {
        save.Stop(); Save(false); cur = n; quiet = true; ed.Document = new FlowDocument { PagePadding = new Thickness(0) };
        // The bar with "New note" stays also when there's nothing to show.
        ed.Visibility = date.Visibility = n == null ? Visibility.Hidden : Visibility.Visible; if (n == null) { quiet = false; return; }
        var f = Store.File(n.Id + ".rtf"); if (File.Exists(f)) using (var s = File.OpenRead(f)) new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Load(s, DataFormats.Rtf); else ed.Document.Blocks.Add(new Paragraph(new Run(n.Text)));
        Plainly(ed.Document.Blocks); ed.IsReadOnly = n.Gone != null; Date(); quiet = false; dirty = false;
    }
    // Colors come from the theme, not from the file, so a note reads well in Light and Dark.
    static void Plainly(IEnumerable<Block> bs)
    {
        foreach (var b in bs) { b.ClearValue(TextElement.ForegroundProperty); b.ClearValue(TextElement.BackgroundProperty); b.Margin = new Thickness(0, 0, 0, 3); var p = b as Paragraph; if (p != null) foreach (var i in p.Inlines) Plainly(i); var l = b as List; if (l != null) foreach (var i in l.ListItems) { i.ClearValue(TextElement.ForegroundProperty); Plainly(i.Blocks); } }
    }
    static void Plainly(Inline i) { i.ClearValue(TextElement.ForegroundProperty); i.ClearValue(TextElement.BackgroundProperty); var s = i as Span; if (s != null) foreach (var x in s.Inlines) Plainly(x); }
    void Date() { date.Text = cur.Mod.ToString("d MMMM yyyy", K.En) + " at " + K.Time(cur.Mod); }

    // ---- What can be done ----
    void New()
    {
        Save(false); if (folder == Trash) folder = All; quiet = true; find.Text = ""; quiet = false; var n = new Note { Id = Store.Id(), Folder = folder == All ? Main : folder, Mod = DateTime.Now }; notes.Add(n); Index(); cur = n; Sides(); Rows(false); Open(n); Look(24, true); ed.Focus();
    }
    void Pin(Note n) { if (n == null || n.Gone != null) return; n.Pin = !n.Pin; Index(); Rows(false); }
    void Delete(Note n)
    {
        if (n == null) return; if (n.Gone != null) { Ask("Delete \"" + n.Title + "\"?", "This note will be deleted permanently. You can't undo this.", "Delete", () => { if (cur == n) { cur = null; dirty = false; } Erase(n); Index(); Sides(); Rows(true); }); return; }
        Save(false); if (n.Text.Trim() == "") { if (cur == n) cur = null; Erase(n); } else { n.Gone = DateTime.Now; n.Pin = false; } Index(); Sides(); Rows(true);
    }
    void Named(string title, string was, Action<string> ok) { var t = K.Field(was, "Name"); Ask(title, "Name", "OK", () => { var n = t.Text.Trim(); if (n == "" || n == was) return; if (n == All || n == Trash || folders.Contains(n)) { Tell("That name is taken", "Choose another name."); return; } ok(n); }, t); t.SelectAll(); }
    void NewFolder() { Named("New Folder", "", n => { folders.Add(n); folder = n; Index(); Sides(); Rows(true); }); }
    void Rename(string f) { Named("Rename Folder", f, n => { folders[folders.IndexOf(f)] = n; foreach (var x in notes.Where(x => x.Folder == f)) x.Folder = n; folder = n; Index(); Sides(); Rows(false); }); }
    void DropFolder(string f) { Ask("Delete \"" + f + "\"?", "Its notes move to Recently Deleted.", "Delete", () => { Save(false); foreach (var x in notes.Where(x => x.Folder == f)) { x.Folder = Main; if (x.Gone == null) x.Gone = DateTime.Now; } folders.Remove(f); folder = All; Index(); Sides(); Rows(true); }); }

    ContextMenu Formats()
    {
        return K.Menu(K.Item("Title", () => Look(24, true)), K.Item("Heading", () => Look(18, true)), K.Item("Subheading", () => Look(15, true)), K.Item("Body", () => Look(14, false)), new Separator(), K.Item("Bold", () => EditingCommands.ToggleBold.Execute(null, ed), "Ctrl+B"), K.Item("Italic", () => EditingCommands.ToggleItalic.Execute(null, ed), "Ctrl+I"), K.Item("Underline", () => EditingCommands.ToggleUnderline.Execute(null, ed), "Ctrl+U"), K.Item("Strikethrough", Strike), new Separator(),
            K.Item("Bulleted List", () => EditingCommands.ToggleBullets.Execute(null, ed)), K.Item("Numbered List", () => EditingCommands.ToggleNumbering.Execute(null, ed)), K.Item("Checklist", CheckLine, "Ctrl+Shift+L"));
    }
    void Look(double size, bool bold)
    {
        var a = ed.Selection.Start.Paragraph; var b = ed.Selection.End.Paragraph; if (a == null) { a = b = new Paragraph(); ed.Document.Blocks.Add(a); ed.CaretPosition = a.ContentStart; }
        var r = new TextRange(a.ContentStart, (b ?? a).ContentEnd); r.ApplyPropertyValue(TextElement.FontSizeProperty, size); r.ApplyPropertyValue(TextElement.FontWeightProperty, bold ? FontWeights.Bold : FontWeights.Normal);
        if (r.IsEmpty) { a.FontSize = size; a.FontWeight = bold ? FontWeights.Bold : FontWeights.Normal; } ed.Focus();
    }
    void Strike() { var v = ed.Selection.GetPropertyValue(Inline.TextDecorationsProperty) as TextDecorationCollection; ed.Selection.ApplyPropertyValue(Inline.TextDecorationsProperty, v != null && v.Count > 0 ? new TextDecorationCollection() : TextDecorations.Strikethrough); }

    // A checklist line starts with an empty or ticked circle; a click on it changes it.
    const char Off = '\u25CB', On = '\u25C9';
    static string TextOf(Paragraph p) { return new TextRange(p.ContentStart, p.ContentEnd).Text; }
    static void Head(Paragraph p, int remove, string put) { var a = p.ContentStart.GetInsertionPosition(LogicalDirection.Forward); if (remove > 0) { var e = a; for (int i = 0; i < remove && e != null; i++) e = e.GetNextInsertionPosition(LogicalDirection.Forward); if (e != null) new TextRange(a, e).Text = put; } else a.InsertTextInRun(put); }
    void CheckLine()
    {
        if (cur == null || ed.IsReadOnly) return; var p = ed.CaretPosition.Paragraph; if (p == null) { p = new Paragraph(); ed.Document.Blocks.Add(p); ed.CaretPosition = p.ContentStart; } var t = TextOf(p); bool has = t.Length > 1 && (t[0] == Off || t[0] == On); Head(p, has ? 2 : 0, has ? "" : Off + " "); ed.CaretPosition = p.ContentEnd; ed.Focus();
    }
    void Tick(object s, MouseButtonEventArgs e)
    {
        if (ed.IsReadOnly || !ed.Selection.IsEmpty) return; var at = e.GetPosition(ed); var pos = ed.GetPositionFromPoint(at, false); if (pos == null || pos.Paragraph == null) return; var p = pos.Paragraph; var a = p.ContentStart.GetInsertionPosition(LogicalDirection.Forward).GetCharacterRect(LogicalDirection.Forward); if (at.X >= a.X - 3 && at.X <= a.X + 17 && at.Y >= a.Y && at.Y <= a.Bottom) Turn(p);
    }
    void Turn(Paragraph p)
    {
        var t = TextOf(p); if (t.Length < 2 || t[0] != Off && t[0] != On) return; var next = t[0] == Off ? On : Off; Head(p, 1, next.ToString());
    }
    void Keys_(object s, KeyEventArgs e)
    {
        if (e.Key == Key.L && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) { CheckLine(); e.Handled = true; return; }
        if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None || ed.IsReadOnly) return; var p = ed.CaretPosition.Paragraph; if (p == null) return; var t = TextOf(p);
        if (t.Length > 1 && (t[0] == Off || t[0] == On)) { e.Handled = true; if (t.Trim().Length == 1) { Head(p, 2, ""); return; } var c = ed.CaretPosition.InsertParagraphBreak(); ed.CaretPosition = c; Head(c.Paragraph, 0, Off + " "); ed.CaretPosition = c.Paragraph.ContentStart.GetPositionAtOffset(3) ?? c.Paragraph.ContentEnd; if (new TextRange(ed.CaretPosition, c.Paragraph.ContentEnd).Text == "") ed.CaretPosition = c.Paragraph.ContentEnd; }
        // The line under the title is ordinary text.
        else if (p == ed.Document.Blocks.FirstBlock && p.ContentEnd.CompareTo(ed.CaretPosition.GetInsertionPosition(LogicalDirection.Forward)) >= 0 && new TextRange(ed.CaretPosition, p.ContentEnd).Text == "") { e.Handled = true; var n = new Paragraph { Margin = new Thickness(0, 0, 0, 3), FontSize = 14, FontWeight = FontWeights.Normal }; ed.Document.Blocks.InsertAfter(p, n); ed.CaretPosition = n.ContentStart; }
    }

    public void Check(string dir)
    {
        Action<string[]> type = l => { ed.Document.Blocks.Clear(); for (int i = 0; i < l.Length; i++) { var p = new Paragraph(new Run(l[i])) { Margin = new Thickness(0, 0, 0, 3) }; if (i == 0) { p.FontSize = 24; p.FontWeight = FontWeights.Bold; } ed.Document.Blocks.Add(p); } dirty = true; Save(true); };
        CheckNotepad(); New(); type(new[] { "Belanja minggu ini", "Untuk hari Sabtu", "Beras 5 kg", "Telur", "Kopi" }); foreach (var b in ed.Document.Blocks.Skip(2).ToList()) { ed.CaretPosition = b.ContentStart; CheckLine(); } var third = (Paragraph)ed.Document.Blocks.Skip(2).First(); Turn(third); K.Must(TextOf(third) == On + " Beras 5 kg", "checklist: " + TextOf(third)); dirty = true; Save(true);
        var one = cur; New(); type(new[] { "Ide proyek", "Dock dengan ikon sendiri" }); K.Must(notes.Count == 2 && cur.Title == "Ide proyek" && cur.More == "Dock dengan ikon sendiri", "title and text"); Pin(one); K.Must(((Note)list.Items.OfType<ListBoxItem>().First(i => i.Tag != null).Tag) == one, "pinned first"); folders.Add("Sekolah"); cur.Folder = "Sekolah"; Index(); Sides(); Rows(false); Open(one); Rows(false);
        K.Must(new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Text.Contains("Telur"), "opens again"); App.Shot(dir + "/notes.png"); var again = Store.Read("notes.txt"); K.Must(again.Count(r => r[0] == "note") == 2 && again.Any(r => Store.At(r, 6).Contains("Telur\n")), "file"); find.Text = "telur"; K.Must(list.Items.OfType<ListBoxItem>().Count(i => i.Tag != null) == 1, "search"); find.Text = "";
        Delete(one); K.Must(one.Gone != null && In(All).Count() == 1, "delete"); folder = Trash; Sides(); Rows(true); App.Shot(dir + "/notes-trash.png"); one.Gone = null; folder = All; Sides(); Theme(true); Rows(false); Open(one); Rows(false); App.Shot(dir + "/notes-light.png"); dirty = false; cur = null; Directory.Delete(Store.Dir, true);
    }
}
