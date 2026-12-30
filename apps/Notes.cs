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
using System.Windows.Media.Imaging;
using System.Text.RegularExpressions;
using System.Windows.Ink;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Notes")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { U.SideInk = 0xDB9A00; return App.Run(a, "Notes", x => { var w = new NotesWin(); App.Win = w; return w; }, dir => ((NotesWin)App.Win).Check(dir)); }
}

class Note
{
    public string Id, Folder, Text = ""; public bool Pin; public DateTime Mod; public DateTime? Gone;
    // A picture is a line of its own: this sign and the name of its file.
    public const char Pic = '\uFFFC'; public const string Rule = "\u2E3B", Clip = "\U0001F4CE ", Mic = "\U0001F399 ";
    IEnumerable<string> Lines { get { return Text.Split('\n').Select(x => x.Trim()).Where(x => x != "" && x != Rule); } }
    public string Title { get { return Lines.FirstOrDefault(x => x[0] != Pic) ?? (Lines.Any() ? "New Drawing or Photo" : "New Note"); } }
    public string More { get { var p = Pics.ToList(); return Lines.Where(x => x[0] != Pic).Skip(1).FirstOrDefault() ?? (p.Count == 0 ? "No additional text" : p[0].StartsWith("Drawing") ? "Handwritten note" : p.Count == 1 ? "1 photo" : p.Count + " photos"); } }
    public IEnumerable<string> Pics { get { return Lines.Where(x => x[0] == Pic).Select(x => x.Substring(1).Trim()); } }
    public IEnumerable<string> Files { get { return Lines.Where(x => x.StartsWith(Clip) || x.StartsWith(Mic)).Select(x => x.Substring(3).Trim()).Concat(Pics); } }
    public IEnumerable<string> Tags { get { return Regex.Matches(Text, @"(?<!\S)#[\w-]*\p{L}[\w-]*").Cast<Match>().Select(m => m.Value); } }
}

class SmartBox { public string Name, Tag = ""; public int Kind; }

partial class NotesWin : MacWin
{
    const string All = "*", Trash = "-", Main = "Notes";
    readonly List<Note> notes = new List<Note>(); readonly List<string> folders = new List<string>(); readonly List<SmartBox> smarts = new List<SmartBox>();
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }, list = new ListBox { Style = (Style)U.Res["Plain"] };
    readonly TextBox find = new TextBox(); readonly RichTextBox ed = new RichTextBox(); readonly TextBlock date = U.T("", 11, false, "Text2"), head = U.T("", 15, true), count = U.T("", 11, false, "Text2");
    readonly DispatcherTimer save; readonly DockPanel page = new DockPanel(); readonly ScrollViewer cards = new ScrollViewer { Style = (Style)U.Res["Over"] }; readonly WrapPanel wrap = new WrapPanel { Margin = new Thickness(18, 14, 8, 18) }; string folder = All; int kind; Note cur; bool quiet, dirty; int sort;

    public NotesWin() : base("Notes", "notes.png", 1060, 660, 190)
    {
        App.Win = this; Load(); if (!App.Testing) FromNotepad(IOPath_(@"Packages\Microsoft.WindowsNotepad_8wekyb3d8bbwe\LocalState\TabState")); sort = Reg.Int(@"HKCU\Software\MacamMac", "notesSort", 0); DockPanel mt = null; var tg = Caps(Tool(SideSign, "Show or hide the folders", () => ToggleSide(mt))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg);
        var add = K.Bare(Line(0xE710, "New Folder"), "New folder", NewFolder); add.Margin = new Thickness(16, 6, 10, 14); DockPanel.SetDock(add, Side.Bottom); LeftSide.Children.Add(add); LeftSide.Children.Add(side);
        side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (quiet || i == null || i.Tag == null) return; folder = (string)i.Tag; kind = 0; Rows(true); };

        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(258) }); g.ColumnDefinitions.Add(new ColumnDefinition()); RightSide.Children.Add(g);
        var mid = new DockPanel(); var mb = U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = mid }, Border.BorderBrushProperty, "Line"); g.Children.Add(mb);
        mt = new DockPanel { Margin = new Thickness(16, 10, 8, 8), Height = 36 }; Button more = null; more = Tool(0xE712, "View and sort", () => K.Drop(more, ViewMenu())); var mc = Caps(more); DockPanel.SetDock(mc, Side.Right); mt.Children.Add(mc);
        var ht = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; ht.Children.Add(head); ht.Children.Add(count); mt.Children.Add(ht); DockPanel.SetDock(mt, Side.Top); mid.Children.Add(mt); mid.Children.Add(list);
        list.SelectionChanged += (s, e) => { var i = list.SelectedItem as ListBoxItem; if (!quiet && i != null && i.Tag != null) Open((Note)i.Tag); };

        Grid.SetColumn(page, 1); g.Children.Add(page); var bar = new DockPanel { Margin = new Thickness(10, 10, 12, 6), Height = 34 }; DockPanel.SetDock(bar, Side.Top); page.Children.Add(bar);
        var fb = SearchBox(find, true); fb.Width = 160; DockPanel.SetDock(fb, Side.Right); bar.Children.Add(fb); find.TextChanged += (s, e) => { if (quiet) return; if (find.Text != "" && folder != Trash) folder = All; Sides(); Rows(true); }; find.GotKeyboardFocus += (s, e) => Suggest(fb); find.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { kind = 0; find.Text = ""; Rows(true); ed.Focus(); } };
        var tools = new StackPanel { Orientation = Orientation.Horizontal }; bar.Children.Add(tools); Action<Border> cap = c => { c.Margin = new Thickness(0, 0, 7, 0); tools.Children.Add(c); }; cap(Caps(Tool("M13.5,8.5V12.5A1.5,1.5,0,0,1,12,14H4A1.5,1.5,0,0,1,2.5,12.5V4.5A1.5,1.5,0,0,1,4,3H8M6.5,9.8L7,7.6L12.9,1.7L14.4,3.2L8.6,9.1Z", "New note (Ctrl+N)", New)));
        Button fmt = null, clip = null, write = null, share = null, dots = null; fmt = Tool(0xE8D2, "Format", () => K.Drop(fmt, Formats()), 15); fmt.Content = U.T("Aa", 14); clip = Tool(0xE723, "Attach", () => K.Drop(clip, K.Menu(K.Item("Photos or Videos\u2026", () => Attach(true)), K.Item("Attach File\u2026", () => Attach(false)), K.Item("Record Audio\u2026", Record), new Separator(), K.Item("Add Link\u2026", AddLink, "Ctrl+K"), K.Item("Divider", Divider, "Ctrl+L"))), 15);
        write = Tool(0xE8E9, "Write with Siri", () => writer.Open(write), 15); write.Content = Writer.Ball(16); write.ContextMenu = null; write.MouseRightButtonUp += (s, e) => { e.Handled = true; K.Drop(write, Writing()); }; cap(Caps(fmt, Tool(0xE9D5, "Checklist (Ctrl+Shift+L)", CheckLine, 15), Tool(TableSign, "Table", Table), clip, Tool(0xE76D, "Draw", Draw, 15), write)); share = Tool(ShareSign, "Share", () => K.Drop(share, ShareMenu())); dots = Tool(0xE712, "More", () => { if (cur != null) K.Drop(dots, For(cur)); }); cap(Caps(share, dots));
        cards.Visibility = Visibility.Collapsed; cards.Content = wrap;
        date.HorizontalAlignment = HorizontalAlignment.Center; date.Margin = new Thickness(0, 0, 0, 6); DockPanel.SetDock(date, Side.Top); page.Children.Add(date);
        ed.Background = Brushes.Transparent; ed.BorderThickness = new Thickness(0); ed.Padding = new Thickness(22, 0, 22, 16); ed.FontSize = 14; ed.AcceptsTab = true; ed.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; U.Dyn(ed, Control.ForegroundProperty, "Text"); U.Dyn(ed, System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "Text"); AutomationProperties.SetName(ed, "Note"); SpellCheck.SetIsEnabled(ed, false); { var body = new Grid(); body.Children.Add(ed); body.Children.Add(cards); writer = new Writer(this, ed, body, () => cur != null && cur.Gone == null && !gallery); writer.After = () => Plainly(ed.Document.Blocks); page.Children.Add(body); }
        ed.TextChanged += (s, e) => { if (quiet || cur == null) return; dirty = true; save.Stop(); save.Start(); }; ed.PreviewMouseLeftButtonUp += Tick; ed.PreviewKeyDown += Keys_; ed.PreviewTextInput += Typed; ed.PreviewDrop += Dropped; ed.PreviewDragOver += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; } }; DataObject.AddPastingHandler(ed, (s, e) => { if (!e.DataObject.GetDataPresent(DataFormats.UnicodeText) && e.DataObject.GetDataPresent(DataFormats.Bitmap)) { e.CancelCommand(); var b = Clipboard.GetImage(); if (b != null) PutPicture(b, "Photo"); } else if (e.DataObject.GetDataPresent(DataFormats.UnicodeText)) e.FormatToApply = DataFormats.UnicodeText; });
        ed.ContextMenu = null; ed.ContextMenuOpening += (s, e) => { e.Handled = true; var m = Formats(); CellMenu(m); m.Items.Insert(0, new Separator()); m.Items.Insert(0, K.Item("Paste as Markdown", () => PasteMarkdown(Clipboard.GetText()))); m.Items.Insert(0, K.Item("Paste", ed.Paste, "Ctrl+V")); m.Items.Insert(0, K.Item("Copy as Markdown", CopyMarkdown)); m.Items.Insert(0, K.Item("Copy", ed.Copy, "Ctrl+C")); m.Items.Insert(0, K.Item("Cut", ed.Cut, "Ctrl+X")); m.Items.Insert(0, new Separator()); if (!ed.Selection.IsEmpty) { var sel = ed.Selection.Text.Trim(); m.Items.Insert(0, K.Item("Ask Siri", () => U.Open(System.IO.Path.Combine(App.Dir, "Siri.exe"), "\"panel:" + sel.Substring(0, Math.Min(900, sel.Length)).Replace("\"", "'").Replace("\r", " ").Replace("\n", " ") + "\""))); } m.Items.Insert(0, K.Item("Write with Siri\u2026", () => writer.Open(ed, true))); foreach (var o in Writing().Items.OfType<object>().Take(3).Skip(2).ToList()) { ((ItemsControl)LogicalTreeHelper.GetParent((DependencyObject)o)).Items.Remove(o); m.Items.Add(o); } m.IsOpen = true; };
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
        foreach (var r in Store.Read("notes.txt")) if (r[0] == "folder") folders.Add(Store.At(r, 1)); else if (r[0] == "smart") { int k; int.TryParse(Store.At(r, 3), out k); smarts.Add(new SmartBox { Name = Store.At(r, 1), Tag = Store.At(r, 2), Kind = Math.Max(0, Math.Min(Kinds.Length - 1, k)) }); } else if (r[0] == "note") notes.Add(new Note { Id = Store.At(r, 1), Folder = Store.At(r, 2), Pin = Store.At(r, 3) == "1", Mod = Store.D(Store.At(r, 4)) ?? DateTime.Now, Gone = Store.D(Store.At(r, 5)), Text = Store.At(r, 6) });
        if (!folders.Contains(Main)) folders.Insert(0, Main);
        // Deleted notes stay for 30 days, as on a Mac.
        foreach (var n in notes.Where(n => n.Gone != null && n.Gone < DateTime.Now.AddDays(-30)).ToList()) Erase(n);
    }
    protected override void Sync(bool before) { if (before) { Save(false); return; } var id = cur == null ? null : cur.Id; notes.Clear(); folders.Clear(); smarts.Clear(); Load(); cur = notes.FirstOrDefault(n => n.Id == id); Sides(); Rows(false); if (cur != null) Open(cur); }
    void Index() { Store.Write("notes.txt", folders.Select(f => new[] { "folder", f }).Concat(smarts.Select(x => new[] { "smart", x.Name, x.Tag, x.Kind.ToString() })).Concat(notes.Select(n => new[] { "note", n.Id, n.Folder, n.Pin ? "1" : "", Store.D(n.Mod), Store.D(n.Gone), n.Text }))); }
    void Erase(Note n) { notes.Remove(n); foreach (var f in new[] { ".rtf", ".rtf.bak" }) if (File.Exists(Store.File(n.Id + f))) File.Delete(Store.File(n.Id + f)); foreach (var f in n.Files.ToList()) if (!notes.Any(x => x.Files.Contains(f)) && File.Exists(Att(f))) File.Delete(Att(f)); }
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
        var i = new TextBlock { Text = ((char)glyph).ToString(), FontFamily = U.Icons, FontSize = 14, Foreground = U.B(0xFFB800), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center }; if (U.Look == 1) i.ClearValue(TextBlock.ForegroundProperty); d.Children.Add(i); d.Children.Add(new TextBlock { Text = name, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }); U.Dyn(d, TextElement.ForegroundProperty, n == null ? "Text2" : "Text"); if (n != null) d.ClearValue(TextElement.ForegroundProperty); return d;
    }
    IEnumerable<Note> In(string f) { if (f[0] == '~') { var x = smarts.FirstOrDefault(z => z.Name == f.Substring(1)); return x == null ? Enumerable.Empty<Note>() : notes.Where(n => n.Gone == null && Kinds[x.Kind].Is(n) && (x.Tag == "" || n.Tags.Contains(x.Tag, StringComparer.OrdinalIgnoreCase))); } return f[0] == '#' ? notes.Where(n => n.Gone == null && n.Tags.Contains(f, StringComparer.OrdinalIgnoreCase)) : notes.Where(n => f == Trash ? n.Gone != null : n.Gone == null && (f == All || n.Folder == f)); }
    void Sides()
    {
        quiet = true; side.Items.Clear(); side.HorizontalContentAlignment = HorizontalAlignment.Stretch; Action<string, string, int> a = (tag, name, g) => { var i = new ListBoxItem { Content = Line(g, name, In(tag).Count().ToString()), Tag = tag, Height = 28, HorizontalContentAlignment = HorizontalAlignment.Stretch }; ((FrameworkElement)i.Content).Width = 154; if (tag != All && tag != Trash) i.ContextMenu = K.Menu(tag == Main ? null : K.Item("Rename...", () => Rename(tag)), tag == Main ? null : K.Item("Delete Folder", () => DropFolder(tag)), K.Item("New Folder...", NewFolder)); side.Items.Add(i); if (tag == folder) side.SelectedItem = i; if (tag != All && tag != Trash) { i.AllowDrop = true; i.Drop += (s, e) => { var n = e.Data.GetData("MacNote") as string; var x = notes.FirstOrDefault(z => z.Id == n); if (x != null) { x.Folder = tag; x.Gone = null; Index(); Sides(); Rows(false); } }; } };
        side.Items.Add(new ListBoxItem { Content = U.T("On This PC", 11, true, "Text2"), IsEnabled = false, Height = 24 }); a(All, "All Notes", 0xE8B7); foreach (var f in folders) a(f, f, 0xE8B7); foreach (var z in smarts.ToList()) { var x = z; a("~" + x.Name, x.Name, 0xE713); var li = (ListBoxItem)side.Items[side.Items.Count - 1]; li.AllowDrop = false; li.ContextMenu = K.Menu(K.Item("Edit Smart Folder\u2026", () => EditSmart(x)), K.Item("Delete Smart Folder", () => { smarts.Remove(x); folder = All; Index(); Sides(); Rows(true); })); } if (In(Trash).Any() || folder == Trash) a(Trash, "Recently Deleted", 0xE74D);
        var tags = notes.Where(n => n.Gone == null).SelectMany(n => n.Tags).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t => t).Take(60).ToList(); if (tags.Count > 0)
        {
            side.Items.Add(SideHead("Tags")); var w = new WrapPanel { Width = 164 }; foreach (var t in tags) { var n = t; bool on = folder == t; var tx = new TextBlock { Text = t, FontSize = 12 }; U.Dyn(tx, TextBlock.ForegroundProperty, "Text"); if (on) tx.Foreground = Brushes.White; var b = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 2, 8, 3), Margin = new Thickness(0, 0, 5, 5), Child = tx }; if (on) b.Background = U.B(0xE0A100); else U.Dyn(b, Border.BackgroundProperty, "Ctl"); w.Children.Add(K.Bare(b, t, () => { Save(false); folder = on ? All : n; kind = 0; Sides(); Rows(true); })); }
            side.Items.Add(new ListBoxItem { Content = w, Focusable = false, Template = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate TargetType='ListBoxItem' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><ContentPresenter Margin='8,2,0,4'/></ControlTemplate>") });
        }
        quiet = false;
    }
    void Rows(bool first)
    {
        var q = find.Text.Trim(); var some = In(folder).Where(n => Kinds[kind].Is(n)).Where(n => q == "" || n.Text.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList(); some = (sort == 1 ? some.OrderByDescending(n => n.Pin).ThenBy(n => n.Title, StringComparer.CurrentCultureIgnoreCase) : some.OrderByDescending(n => n.Pin).ThenByDescending(n => n.Mod)).ToList();
        if (U.Look < 2) list.Resources["Sel"] = U.B(U.Light ? 0xFCDD83u : 0x7D6316u); head.Text = kind > 0 ? Kinds[kind].Name : folder == All ? "All Notes" : folder == Trash ? "Recently Deleted" : folder.TrimStart('~'); count.Text = some.Count + (some.Count == 1 ? " note" : " notes"); quiet = true; list.Items.Clear(); string group = null;
        foreach (var n in some)
        {
            int days = (DateTime.Today - n.Mod.Date).Days; var h = n.Pin && folder != Trash ? "Pinned" : days <= 0 ? "Today" : days == 1 ? "Yesterday" : days < 7 ? "Previous 7 Days" : days < 30 ? "Previous 30 Days" : n.Mod.ToString(n.Mod.Year == DateTime.Today.Year ? "MMMM" : "yyyy", K.En); if (h != group && (sort == 0 || h == "Pinned")) { list.Items.Add(new ListBoxItem { Content = U.T(h, 16, true), IsEnabled = false, Height = 36, VerticalContentAlignment = VerticalAlignment.Bottom }); } group = h;
            var p = new StackPanel { Width = 206 }; p.Children.Add(new TextBlock { Text = n.Title, FontWeight = FontWeights.SemiBold, FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis }); p.Children.Add(new TextBlock { Text = (days <= 0 ? K.Time(n.Mod) : days < 7 ? n.Mod.ToString("dddd", K.En) : n.Mod.ToString("d", K.Loc)) + "  " + n.More, FontSize = 12, Opacity = .7, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 2, 0, 0) });
            if (folder == All && folders.Count > 1) { var fl = new StackPanel { Orientation = Orientation.Horizontal, Opacity = .55, Margin = new Thickness(0, 2, 0, 0) }; fl.Children.Add(new TextBlock { Text = "\uE8B7", FontFamily = U.Icons, FontSize = 11, Margin = new Thickness(0, 1, 5, 0) }); fl.Children.Add(new TextBlock { Text = n.Folder, FontSize = 11 }); p.Children.Add(fl); } var x = n; FrameworkElement face = p; var th = n.Pics.FirstOrDefault(); if (th != null) { var im = Picture(th, 90); if (im != null) { p.Width = 158; var dp = new DockPanel { Width = 210 }; var tb = new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(4), VerticalAlignment = VerticalAlignment.Center, Background = new ImageBrush(im) { Stretch = Stretch.UniformToFill } }; DockPanel.SetDock(tb, Side.Right); dp.Children.Add(tb); dp.Children.Add(p); face = dp; } } var i = new ListBoxItem { Content = face, Tag = n, Height = folder == All && folders.Count > 1 ? 66 : 50, ContextMenu = For(n) }; AutomationProperties.SetName(i, n.Title);
            i.PreviewMouseMove += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed && list.SelectedItem == s) { var at = e.GetPosition(i); if (at.X < 4 || at.Y < 2 || at.Y > i.ActualHeight - 2) DragDrop.DoDragDrop(i, new DataObject("MacNote", x.Id), DragDropEffects.Move); } }; list.Items.Add(i);
        }
        if (first || cur == null || !some.Contains(cur)) { quiet = false; Open(some.FirstOrDefault()); quiet = true; } list.SelectedItem = list.Items.OfType<ListBoxItem>().FirstOrDefault(i => i.Tag != null && i.Tag == cur); quiet = false; Gallery(some);
    }
    ContextMenu For(Note n)
    {
        if (n.Gone != null) return K.Menu(K.Item("Recover", () => { n.Gone = null; Index(); Sides(); Rows(true); }), K.Item("Delete Permanently\u2026", () => Delete(n)));
        var m = K.Menu(K.Item(n.Pin ? "Unpin Note" : "Pin Note", () => Pin(n)), K.Item("Duplicate Note", () => { Save(false); var c = new Note { Id = Store.Id(), Folder = n.Folder, Text = n.Text, Mod = DateTime.Now }; if (File.Exists(Store.File(n.Id + ".rtf"))) File.Copy(Store.File(n.Id + ".rtf"), Store.File(c.Id + ".rtf")); notes.Add(c); cur = c; Index(); Sides(); Rows(false); Open(c); }), new Separator());
        foreach (var f in folders.Where(f => f != n.Folder)) { var x = f; m.Items.Add(K.Item("Move to " + x, () => { n.Folder = x; Index(); Sides(); Rows(false); })); } if (folders.Count > 1) m.Items.Add(new Separator()); m.Items.Add(K.Item("Delete", () => Delete(n), "Del")); return m;
    }

    void Open(Note n)
    {
        save.Stop(); Save(false); cur = n; quiet = true; ed.Document = new FlowDocument { PagePadding = new Thickness(0) };
        // The bar with "New note" stays also when there's nothing to show.
        ed.Visibility = date.Visibility = n == null ? Visibility.Hidden : Visibility.Visible; if (n == null) { quiet = false; return; }
        var f = Store.File(n.Id + ".rtf"); if (File.Exists(f)) using (var s = File.OpenRead(f)) new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Load(s, DataFormats.Rtf); else ed.Document.Blocks.Add(new Paragraph(new Run(n.Text)));
        Plainly(ed.Document.Blocks); Dress(); ed.IsReadOnly = n.Gone != null; Date(); quiet = false; dirty = false;
    }
    // Colors come from the theme, not from the file, so a note reads well in Light and Dark.
    static void Plainly(IEnumerable<Block> bs)
    {
        foreach (var b in bs) { b.ClearValue(TextElement.ForegroundProperty); b.ClearValue(TextElement.BackgroundProperty); b.Margin = new Thickness(0, 0, 0, 3); var p = b as Paragraph; if (p != null) { p.ClearValue(Block.PaddingProperty); p.ClearValue(Block.BorderThicknessProperty); foreach (var i in p.Inlines) Plainly(i); } var l = b as List; if (l != null) foreach (var i in l.ListItems) { i.ClearValue(TextElement.ForegroundProperty); Plainly(i.Blocks); } }
    }
    // Highlights keep their colour; plain black or white text takes the theme's.
    static bool Hue(Brush b) { var c = b as SolidColorBrush; if (c == null) return false; var x = c.Color; return Math.Max(x.R, Math.Max(x.G, x.B)) - Math.Min(x.R, Math.Min(x.G, x.B)) > 60; }
    static void Plainly(Inline i) { if (i is Hyperlink) { Blue((Hyperlink)i); return; } if (!Hue(i.Foreground)) { i.ClearValue(TextElement.ForegroundProperty); i.ClearValue(TextElement.BackgroundProperty); } else { var c = ((SolidColorBrush)i.Foreground).Color; i.Background = new SolidColorBrush(Color.FromArgb(51, c.R, c.G, c.B)); } var s = i as Span; if (s != null) foreach (var x in s.Inlines) Plainly(x); }
    void Date() { date.Text = cur.Mod.ToString("d MMMM yyyy", K.En) + " at " + K.Time(cur.Mod); }

    // ---- Pictures, files and sound ----
    static string Att(string name) { return System.IO.Path.Combine(Store.File("files"), System.IO.Path.GetFileName(name)); }
    static string NewName(string name) { Directory.CreateDirectory(Store.File("files")); var b = System.IO.Path.GetFileNameWithoutExtension(name).Trim(); var x = System.IO.Path.GetExtension(name); if (b == "") b = "File"; var n = b + x; for (int i = 2; File.Exists(Att(n)); i++) n = b + " " + i + x; return n; }
    static readonly Dictionary<string, BitmapSource> seen = new Dictionary<string, BitmapSource>();
    static BitmapSource Picture(string name, int width)
    {
        var key = width + name; BitmapSource b; if (seen.TryGetValue(key, out b)) return b; if (!File.Exists(Att(name))) return null;
        try { int w; using (var s = File.OpenRead(Att(name))) w = BitmapDecoder.Create(s, BitmapCreateOptions.DelayCreation | BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.None).Frames[0].PixelWidth; var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.CreateOptions = BitmapCreateOptions.IgnoreColorProfile; i.UriSource = new Uri(Att(name)); if (w > width) i.DecodePixelWidth = width; i.EndInit(); i.Freeze(); b = i; }
        catch (Exception e) { if (!(e is IOException || e is NotSupportedException || e is FileFormatException || e is System.Runtime.InteropServices.COMException)) throw; App.Log(e); }
        if (seen.Count > 400) seen.Clear(); return seen[key] = b;
    }
    static string PicOf(Paragraph p) { var t = TextOf(p); return t.Length > 1 && t[0] == Note.Pic ? t.Substring(1).Trim() : null; }
    static string FileOf(Paragraph p) { var t = TextOf(p); return t.StartsWith(Note.Clip) || t.StartsWith(Note.Mic) ? t.Substring(3).Trim() : null; }
    // The line of a picture shows the picture as its background; the text itself is too small to see. So the note stays plain RTF.
    void Dress() { foreach (var p in ed.Document.Blocks.OfType<Paragraph>().ToList()) Dress(p); }
    void Dress(Paragraph p)
    {
        if (IsRule(p)) { DressRule(p); return; } var n = PicOf(p); if (n != null)
        {
            var b = Picture(n, 1100); double w = b == null ? 200 : Math.Min(560, b.PixelWidth), h = b == null ? 40 : Math.Min(440, w * b.PixelHeight / b.PixelWidth); foreach (var i in p.Inlines) { i.FontSize = 1; i.Foreground = Brushes.Transparent; i.Background = null; } p.FontSize = 1; p.Foreground = Brushes.Transparent; p.Padding = new Thickness(0, 0, 0, h); p.Margin = new Thickness(0, 6, 0, 8); p.Background = b == null ? (Brush)U.B(0x808080, 60) : new ImageBrush(b) { Stretch = Stretch.Uniform, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }; return;
        }
        if (FileOf(p) != null) { p.Background = U.B(0x808080, 45); p.Padding = new Thickness(12, 9, 12, 9); p.Margin = new Thickness(0, 6, 0, 8); }
    }
    // Adds a line below the caret and leaves the caret in an ordinary line after it.
    void PutLine(string text)
    {
        if (cur == null || ed.IsReadOnly) return; var p = new Paragraph(new Run(text)) { FontSize = 14, FontWeight = FontWeights.Normal, Margin = new Thickness(0, 0, 0, 3) }; var at = (Block)ed.CaretPosition.Paragraph; while (at != null && !(at.Parent is FlowDocument)) { DependencyObject o = at.Parent; while (o != null && !(o is Block)) o = LogicalTreeHelper.GetParent(o); at = o as Block; }
        if (at == null) ed.Document.Blocks.Add(p); else ed.Document.Blocks.InsertAfter(at, p); var q = new Paragraph { FontSize = 14, FontWeight = FontWeights.Normal, Margin = new Thickness(0, 0, 0, 3) }; ed.Document.Blocks.InsertAfter(p, q); Dress(p); ed.CaretPosition = q.ContentStart; ed.Focus(); dirty = true; Save(true);
    }
    void PutPicture(BitmapSource b, string name) { if (cur == null || ed.IsReadOnly) return; var n = NewName(name + ".png"); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var o = File.Create(Att(n))) e.Save(o); PutLine(Note.Pic + n); }
    static readonly string[] Photos = { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".heic", ".tif", ".tiff" };
    void PutFile(string path) { if (cur == null || ed.IsReadOnly || !File.Exists(path)) return; var n = NewName(System.IO.Path.GetFileName(path)); File.Copy(path, Att(n)); PutLine((Photos.Contains(System.IO.Path.GetExtension(path).ToLowerInvariant()) ? Note.Pic.ToString() : Note.Clip) + n); }
    void Attach(bool photos) { if (cur == null || ed.IsReadOnly) return; var d = new Microsoft.Win32.OpenFileDialog { Multiselect = true, Filter = photos ? "Photos and videos|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp;*.heic;*.tif;*.tiff;*.mp4;*.mov;*.mkv;*.avi|All files|*.*" : "All files|*.*" }; if (d.ShowDialog(this) == true) U.Try(() => { foreach (var f in d.FileNames) PutFile(f); }); }
    void Dropped(object s, DragEventArgs e) { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f == null) return; e.Handled = true; U.Try(() => { foreach (var x in f) PutFile(x); }); }
    [System.Runtime.InteropServices.DllImport("winmm", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int mciSendStringW(string cmd, System.Text.StringBuilder ret, int len, IntPtr h);
    readonly MediaPlayer sound = new MediaPlayer(); string playing;
    void Record()
    {
        if (cur == null || ed.IsReadOnly) return; if (mciSendStringW("open new type waveaudio alias note", null, 0, IntPtr.Zero) != 0) { Tell("Can't record", "Windows found no microphone, or it isn't allowed to be used."); return; }
        mciSendStringW("set note bitspersample 16 channels 1 samplespersec 44100 bytespersec 88200 alignment 2", null, 0, IntPtr.Zero); if (mciSendStringW("record note", null, 0, IntPtr.Zero) != 0) { mciSendStringW("close note", null, 0, IntPtr.Zero); Tell("Can't record", "Check the microphone and its permission in Windows Settings."); return; }
        var from = DateTime.Now; var t = U.T("00:00", 28); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 6, 0, 12); var k = K.Every(250, () => t.Text = (DateTime.Now - from).ToString(@"mm\:ss")); Ask("Recording", "", "Done", () => { k.Stop(); var n = NewName("Recording " + from.ToString("yyyy-MM-dd HH.mm") + ".wav"); mciSendStringW("stop note", null, 0, IntPtr.Zero); int r = mciSendStringW("save note \"" + Att(n) + "\"", null, 0, IntPtr.Zero); mciSendStringW("close note", null, 0, IntPtr.Zero); if (r == 0) PutLine(Note.Mic + n); else Tell("The recording wasn't saved", "Windows couldn't write the file."); }, t, "Cancel", () => { k.Stop(); mciSendStringW("close note", null, 0, IntPtr.Zero); });
    }
    static readonly string[] Runs = { ".exe", ".bat", ".cmd", ".com", ".scr", ".ps1", ".vbs", ".js", ".msi", ".lnk", ".hta" };
    void OpenFile(string name)
    {
        var f = Att(name); if (!File.Exists(f)) { Tell("The file is missing", name + " isn't in the notes folder any more."); return; }
        if (f.EndsWith(".wav") && name.StartsWith("Recording")) { if (playing == name) { sound.Stop(); playing = null; } else { sound.Open(new Uri(f)); sound.MediaEnded += (s, e) => playing = null; sound.Play(); playing = name; } return; }
        if (Runs.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant())) Ask("Open \"" + name + "\"?", "This file is a program and can change your computer.", "Open", () => U.Open(f)); else U.Open(f);
    }
    static BitmapSource Shot(InkCanvas c) { var b = c.Strokes.GetBounds(); b.Inflate(14, 14); var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.PushTransform(new TranslateTransform(-b.X, -b.Y)); d.DrawRectangle(Brushes.White, null, b); c.Strokes.Draw(d); } var r = new RenderTargetBitmap((int)Math.Ceiling(b.Width * 2), (int)Math.Ceiling(b.Height * 2), 192, 192, PixelFormats.Pbgra32); r.Render(v); return r; }
    void Draw() { if (cur == null || ed.IsReadOnly) return; var p = new StackPanel(); var c = Ink(p); Ask("Drawing", "", "Done", () => { if (c.Strokes.Count > 0) PutPicture(Shot(c), "Drawing"); }, p, "Cancel", null, 680); }

    // ---- Search, gallery and menus ----
    class Sort_ { public string Name; public int Glyph; public Func<Note, bool> Is; }
    static readonly Sort_[] Kinds = { new Sort_ { Name = "", Is = n => true }, new Sort_ { Name = "Notes with Checklists", Glyph = 0xE9D5, Is = n => n.Text.IndexOf(Off) >= 0 || n.Text.IndexOf(On) >= 0 }, new Sort_ { Name = "Notes with Tags", Glyph = 0xE8EC, Is = n => n.Tags.Any() }, new Sort_ { Name = "Notes with Drawings", Glyph = 0xE76D, Is = n => n.Pics.Any(p => p.StartsWith("Drawing")) }, new Sort_ { Name = "Notes with Photos", Glyph = 0xE91B, Is = n => n.Pics.Any(p => !p.StartsWith("Drawing")) }, new Sort_ { Name = "Notes with Attachments", Glyph = 0xE723, Is = n => n.Files.Any() }, new Sort_ { Name = "Pinned Notes", Glyph = 0xE718, Is = n => n.Pin } };
    void Suggest(FrameworkElement at)
    {
        if (find.Text != "" || App.Testing) return; var p = new StackPanel { Width = 230, Margin = new Thickness(6) }; var pop = new Popup { PlacementTarget = at, Placement = PlacementMode.Bottom, AllowsTransparency = true, StaysOpen = false, VerticalOffset = 4 }; var h = U.T("Suggested", 11, true, "Text2"); h.Margin = new Thickness(8, 4, 0, 4); p.Children.Add(h);
        for (int i = 1; i < Kinds.Length; i++) { int k = i; var d = new DockPanel { Height = 28, Background = Brushes.Transparent }; var g = U.Icon(Kinds[i].Glyph, 14); ((TextBlock)g).Foreground = U.B(0xFFB800); g.Margin = new Thickness(8, 0, 9, 0); d.Children.Add(g); d.Children.Add(U.T(Kinds[i].Name)); p.Children.Add(K.Bare(d, Kinds[i].Name, () => { pop.IsOpen = false; Save(false); folder = All; kind = k; Sides(); Rows(true); })); }
        pop.Child = U.Dyn(U.Dyn(new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), Child = p }, Border.BackgroundProperty, "Menu"), Border.BorderBrushProperty, "Edge"); find.TextChanged += (s, e) => pop.IsOpen = false; pop.IsOpen = true;
    }
    bool gallery;
    ContextMenu ViewMenu()
    {
        var m = K.Menu(K.Item("View as List", () => { gallery = false; Rows(false); }, null, !gallery), K.Item("View as Gallery", () => { gallery = true; Rows(false); }, null, gallery), new Separator()); foreach (var x in new[] { "Date Edited", "Title" }.Select((t, i) => new { t, i })) { int k = x.i; m.Items.Add(K.Item("Sort by " + x.t, () => { sort = k; Reg.Set(@"HKCU\Software\MacamMac", "notesSort", k); Rows(false); }, null, sort == k)); }
        m.Items.Add(new Separator()); m.Items.Add(K.Item("New Folder\u2026", NewFolder)); m.Items.Add(K.Item("New Smart Folder\u2026", () => EditSmart(null))); if (folder == Trash && In(Trash).Any()) m.Items.Add(K.Item("Delete All\u2026", () => Ask("Delete all notes in Recently Deleted?", "They will be deleted permanently. You can't undo this.", "Delete All", () => { cur = null; dirty = false; foreach (var n in In(Trash).ToList()) Erase(n); Index(); Sides(); Rows(true); }))); return m;
    }
    void Gallery(List<Note> some)
    {
        wrap.Children.Clear(); cards.Visibility = gallery ? Visibility.Visible : Visibility.Collapsed; ed.Visibility = date.Visibility = gallery || cur == null ? Visibility.Hidden : Visibility.Visible; if (!gallery) return;
        foreach (var n in some.Take(400)) // shortcut: shows 400 cards at most, make the panel virtual when somebody has more
        {
            var x = n; var pic = n.Pics.FirstOrDefault(); var b = pic == null ? null : Picture(pic, 360); var face = new Border { Width = 150, Height = 116, CornerRadius = new CornerRadius(9), BorderThickness = new Thickness(1), ClipToBounds = true }; U.Dyn(face, Border.BorderBrushProperty, n == cur ? "Accent" : "Line"); if (b != null) face.Background = new ImageBrush(b) { Stretch = Stretch.UniformToFill }; else { U.Dyn(face, Border.BackgroundProperty, "Card"); var t = U.T(n.Text.Length > 260 ? n.Text.Substring(0, 260) : n.Text, 8.5, false, "Text", true); t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(9, 8, 9, 4); face.Child = t; }
            var p = new StackPanel { Width = 150, Margin = new Thickness(0, 0, 16, 16), Background = Brushes.Transparent }; p.Children.Add(face); var h = U.T(n.Title, 12, true); h.TextTrimming = TextTrimming.CharacterEllipsis; h.HorizontalAlignment = HorizontalAlignment.Center; h.Margin = new Thickness(0, 6, 0, 1); p.Children.Add(h); var dt = U.T(n.Mod.Date == DateTime.Today ? K.Time(n.Mod) : n.Mod.ToString("d", K.Loc), 11, false, "Text2"); dt.HorizontalAlignment = HorizontalAlignment.Center; p.Children.Add(dt); var c = K.Bare(p, n.Title, () => { gallery = false; Open(x); Rows(false); }); c.ContextMenu = For(n); wrap.Children.Add(c);
        }
    }
    ContextMenu ShareMenu()
    {
        if (cur == null) return K.Menu(K.Item("No note is open", () => { }, null, false, false)); Save(true); var t = string.Join("\r\n", cur.Text.Split('\n').Where(x => !x.StartsWith(Note.Pic.ToString())));
        return K.Menu(K.Item("Copy Text", () => U.Try(() => Clipboard.SetText(t))), K.Item("Copy as Markdown", () => U.Try(() => Clipboard.SetText(Markdown(ed.Document.Blocks.ToList())))), K.Item("Mail\u2026", () => U.Open("mailto:?subject=" + Uri.EscapeDataString(cur.Title) + "&body=" + Uri.EscapeDataString(t.Length > 1500 ? t.Substring(0, 1500) : t))), K.Item("Export as Text or RTF\u2026", () => { var d = new Microsoft.Win32.SaveFileDialog { FileName = string.Join("", cur.Title.Split(System.IO.Path.GetInvalidFileNameChars())), Filter = "Text|*.txt|Rich text|*.rtf|Markdown|*.md" }; if (d.ShowDialog(this) == true) U.Try(() => { if (d.FilterIndex == 2 && File.Exists(Store.File(cur.Id + ".rtf"))) File.Copy(Store.File(cur.Id + ".rtf"), d.FileName, true); else if (d.FilterIndex == 3) File.WriteAllText(d.FileName, Markdown(ed.Document.Blocks.ToList())); else File.WriteAllText(d.FileName, t); }); }), new Separator(), K.Item("Print\u2026", () => { var d = new PrintDialog(); if (d.ShowDialog() != true) return; var f = new FlowDocument(new Paragraph(new Run(t))) { PagePadding = new Thickness(60), FontFamily = FontFamily, ColumnWidth = 9999 }; U.Try(() => d.PrintDocument(((IDocumentPaginatorSource)f).DocumentPaginator, cur.Title)); }));
    }
    ContextMenu Writing()
    {
        var t = cur == null ? "" : new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Text; int w = Regex.Matches(t, @"\w+").Count; Action<Func<string, string>> to = f => { if (cur != null && !ed.IsReadOnly && !ed.Selection.IsEmpty) ed.Selection.Text = f(ed.Selection.Text); }; bool on = SpellCheck.GetIsEnabled(ed), sel = cur != null && !ed.Selection.IsEmpty;
        return K.Menu(K.Item(w + (w == 1 ? " word, " : " words, ") + t.Count(c => c >= ' ') + " characters", () => { }, null, false, false), new Separator(), K.Item("Check Spelling While Typing", () => SpellCheck.SetIsEnabled(ed, !on), null, on), new Separator(), K.Item("Make Upper Case", () => to(x => x.ToUpper()), null, false, sel), K.Item("Make Lower Case", () => to(x => x.ToLower()), null, false, sel), K.Item("Capitalize", () => to(x => K.Loc.TextInfo.ToTitleCase(x.ToLower())), null, false, sel));
    }

    // ---- Sums: "12 * 3 =" gets its answer, and names from earlier lines count too ----
    class Sum { readonly string s; int i; public Sum(string t) { s = t; } char C { get { while (i < s.Length && s[i] == ' ') i++; return i < s.Length ? s[i] : '\0'; } } public double All() { var v = Add(); if (C != '\0') throw new FormatException(); return v; } double Add() { var v = Mul(); for (; ; ) if (C == '+') { i++; v += Mul(); } else if (C == '-') { i++; v -= Mul(); } else return v; } double Mul() { var v = One(); for (; ; ) if (C == '*') { i++; v *= One(); } else if (C == '/') { i++; v /= One(); } else return v; } double One() { if (C == '-') { i++; return -One(); } if (C == '(') { i++; var v = Add(); if (C != ')') throw new FormatException(); i++; return v; } int a = i; while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++; return double.Parse(s.Substring(a, i - a), System.Globalization.CultureInfo.InvariantCulture); } }
    static string Answer(string left, IEnumerable<string> above)
    {
        var inv = System.Globalization.CultureInfo.InvariantCulture; var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var l in above) { var m = Regex.Match(l, @"^\s*(\p{L}[\p{L} ]*?)\s*=\s*(.*=)?\s*([\d.]+)\s*$"); if (m.Success) names[m.Groups[1].Value] = m.Groups[3].Value; }
        var t = left; int eq = t.LastIndexOf('='); if (eq >= 0) t = t.Substring(eq + 1); foreach (var n in names.OrderByDescending(x => x.Key.Length)) t = Regex.Replace(t, @"(?<!\p{L})" + Regex.Escape(n.Key) + @"(?!\p{L})", n.Value, RegexOptions.IgnoreCase); t = t.Replace('\u00D7', '*').Replace('\u00F7', '/').Trim(); if (!Regex.IsMatch(t, @"^[\d.+\-*/() ]+$") || !Regex.IsMatch(t, @"[\d)]\s*[+\-*/]")) return null;
        try { var v = new Sum(t).All(); return double.IsNaN(v) || double.IsInfinity(v) ? null : Math.Round(v, 6).ToString(inv); } catch (FormatException) { return null; }
    }
    void Typed(object s, TextCompositionEventArgs e)
    {
        var p = ed.CaretPosition.Paragraph; if (p == null || ed.IsReadOnly) return; if (PicOf(p) != null || IsRule(p)) { var q = p.NextBlock as Paragraph; if (q == null) ed.Document.Blocks.InsertAfter(p, q = new Paragraph { FontSize = 14, Margin = new Thickness(0, 0, 0, 3) }); ed.CaretPosition = q.ContentStart; return; }
        if (e.Text != "=") return; var a = Answer(new TextRange(p.ContentStart, ed.CaretPosition).Text, ed.Document.Blocks.OfType<Paragraph>().TakeWhile(x => x != p).Select(TextOf).ToList()); if (a != null) Dispatcher.BeginInvoke((Action)(() => { ed.CaretPosition.InsertTextInRun(" " + a); ed.CaretPosition = p.ContentEnd; }), DispatcherPriority.Background);
    }

    // ---- What can be done ----
    void New()
    {
        Save(false); kind = 0; gallery = false; if (folder == Trash) folder = All; quiet = true; find.Text = ""; quiet = false; var n = new Note { Id = Store.Id(), Folder = folder == All || folder[0] == '#' || folder[0] == '~' ? Main : folder, Mod = DateTime.Now }; notes.Add(n); Index(); cur = n; Sides(); Rows(false); Open(n); if (folder[0] == '#' || folder[0] == '~') folder = All; Look(24, true); ed.Focus();
    }
    void Pin(Note n) { if (n == null || n.Gone != null) return; n.Pin = !n.Pin; Index(); Rows(false); }
    void Delete(Note n)
    {
        if (n == null) return; if (n.Gone != null) { Ask("Delete \"" + n.Title + "\"?", "This note will be deleted permanently. You can't undo this.", "Delete", () => { if (cur == n) { cur = null; dirty = false; } Erase(n); Index(); Sides(); Rows(true); }); return; }
        Save(false); if (n.Text.Trim() == "") { if (cur == n) cur = null; Erase(n); } else { n.Gone = DateTime.Now; n.Pin = false; } Index(); Sides(); Rows(true);
    }
    void Named(string title, string was, Action<string> ok) { var t = K.Field(was, "Name"); Ask(title, "Name", "OK", () => { var n = t.Text.Trim(); if (n == "" || n == was) return; if (n == All || n == Trash || n[0] == '#' || n[0] == '~' || folders.Contains(n)) { Tell("That name is taken", "Choose another name."); return; } ok(n); }, t); t.SelectAll(); }
    void EditSmart(SmartBox x)
    {
        var t = K.Field(x == null ? "" : x.Name, "Name"); int k = x == null ? 0 : x.Kind; string tag = x == null ? "" : x.Tag; var tags = new[] { "Any" }.Concat(notes.Where(n => n.Gone == null).SelectMany(n => n.Tags).Concat(tag == "" ? new string[0] : new[] { tag }).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(z => z)).ToList(); var g = U.Group(U.Popup("Tag", tags, Math.Max(0, tags.FindIndex(z => string.Equals(z, tag, StringComparison.OrdinalIgnoreCase))), i => tag = i == 0 ? "" : tags[i]), U.Popup("Include", new[] { "All Notes" }.Concat(Kinds.Skip(1).Select(z => z.Name)), k, i => k = i)); g.Margin = new Thickness(0, 10, 0, 0);
        Ask(x == null ? "New Smart Folder" : "Edit Smart Folder", "Gathers the notes that match.", "OK", () => { var n = t.Text.Trim(); if (n == "") return; if (smarts.Any(z => z != x && z.Name == n)) { Tell("That name is taken", "Choose another name."); return; } if (x == null) { x = new SmartBox(); smarts.Add(x); } x.Name = n; x.Tag = tag; x.Kind = k; folder = "~" + n; Index(); Sides(); Rows(true); }, K.Form(t, g), "Cancel", null, 340);
    }
    void NewFolder() { Named("New Folder", "", n => { folders.Add(n); folder = n; Index(); Sides(); Rows(true); }); }
    void Rename(string f) { Named("Rename Folder", f, n => { folders[folders.IndexOf(f)] = n; foreach (var x in notes.Where(x => x.Folder == f)) x.Folder = n; folder = n; Index(); Sides(); Rows(false); }); }
    void DropFolder(string f) { Ask("Delete \"" + f + "\"?", "Its notes move to Recently Deleted.", "Delete", () => { Save(false); foreach (var x in notes.Where(x => x.Folder == f)) { x.Folder = Main; if (x.Gone == null) x.Gone = DateTime.Now; } folders.Remove(f); folder = All; Index(); Sides(); Rows(true); }); }

    ContextMenu Formats()
    {
        return K.Menu(K.Item("Title", () => Look(24, true)), K.Item("Heading", () => Look(18, true)), K.Item("Subheading", () => Look(15, true)), K.Item("Body", () => Look(14, false)), new Separator(), K.Item("Bold", () => EditingCommands.ToggleBold.Execute(null, ed), "Ctrl+B"), K.Item("Italic", () => EditingCommands.ToggleItalic.Execute(null, ed), "Ctrl+I"), K.Item("Underline", () => EditingCommands.ToggleUnderline.Execute(null, ed), "Ctrl+U"), K.Item("Strikethrough", Strike), new Separator(),
            K.Item("Bulleted List", () => EditingCommands.ToggleBullets.Execute(null, ed)), K.Item("Numbered List", () => EditingCommands.ToggleNumbering.Execute(null, ed)), K.Item("Checklist", CheckLine, "Ctrl+Shift+L"), K.Item("Monostyled", Mono), new Separator(), Lights());
    }
    // The highlight colours of Notes on macOS Tahoe: the text takes the colour over a pale band of it.
    MenuItem Lights()
    {
        var m = new MenuItem { Header = "Highlight" }; foreach (var c in new[] { new { n = "Purple", c = 0xBF5AF2u }, new { n = "Pink", c = 0xFF2D55u }, new { n = "Orange", c = 0xFF9500u }, new { n = "Mint", c = 0x00C7BEu }, new { n = "Blue", c = 0x0A84FFu } }) { var x = c; m.Items.Add(K.Item(x.n, () => Light(U.B(x.c), U.B(x.c, 51)))); }
        m.Items.Add(new Separator()); m.Items.Add(K.Item("Remove Highlight", () => Light(null, null))); return m;
    }
    void Light(Brush fg, Brush bg)
    {
        if (cur == null || ed.IsReadOnly || ed.Selection.IsEmpty) return; if (fg == null) { ed.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, ed.Foreground); ed.Selection.ApplyPropertyValue(TextElement.BackgroundProperty, null); return; }
        ed.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, fg); ed.Selection.ApplyPropertyValue(TextElement.BackgroundProperty, bg);
    }
    void Mono() { if (cur == null || ed.IsReadOnly) return; var p = ed.CaretPosition.Paragraph; if (p == null) return; bool on = p.FontFamily != null && p.FontFamily.Source.StartsWith("Cascadia"); p.FontFamily = on ? ed.FontFamily : new FontFamily("Cascadia Mono, Consolas"); p.Background = on ? null : (Brush)U.B(0x808080, 40); p.Padding = new Thickness(on ? 0 : 8, on ? 0 : 4, 0, on ? 0 : 4); }
    // A table of three columns and two rows after the line with the caret, as Notes adds one.
    void Table()
    {
        if (cur == null || ed.IsReadOnly) return; var t = new System.Windows.Documents.Table { CellSpacing = 0, BorderBrush = U.B(0x808080, 120), BorderThickness = new Thickness(0.5) }; for (int c = 0; c < 3; c++) t.Columns.Add(new TableColumn()); var g = new TableRowGroup(); t.RowGroups.Add(g);
        for (int r = 0; r < 2; r++) { var row = new TableRow(); for (int c = 0; c < 3; c++) row.Cells.Add(new TableCell(new Paragraph()) { BorderBrush = U.B(0x808080, 120), BorderThickness = new Thickness(0.5), Padding = new Thickness(6, 3, 6, 3) }); g.Rows.Add(row); }
        var p = ed.CaretPosition.Paragraph; if (p != null && p.Parent is FlowDocument) ed.Document.Blocks.InsertAfter(p, t); else ed.Document.Blocks.Add(t); ed.Document.Blocks.InsertAfter(t, new Paragraph()); ed.CaretPosition = ((Paragraph)t.RowGroups[0].Rows[0].Cells[0].Blocks.FirstBlock).ContentStart; ed.Focus();
    }
    // With the caret in a table the menu also changes its rows and columns.
    void CellMenu(ContextMenu m)
    {
        DependencyObject o = ed.CaretPosition.Paragraph; while (o != null && !(o is TableCell)) o = LogicalTreeHelper.GetParent(o); var c = o as TableCell; if (c == null || ed.IsReadOnly) return; var row = (TableRow)c.Parent; var g = (TableRowGroup)row.Parent; var t = (System.Windows.Documents.Table)g.Parent; int x = row.Cells.IndexOf(c), y = g.Rows.IndexOf(row);
        var add = new object[] { K.Item("Add Row Above", () => AddRow(g, y)), K.Item("Add Row Below", () => AddRow(g, y + 1)), K.Item("Delete Row", () => { if (g.Rows.Count > 1) g.Rows.RemoveAt(y); else ed.Document.Blocks.Remove(t); }), new Separator(), K.Item("Add Column Before", () => AddColumn(t, g, x)), K.Item("Add Column After", () => AddColumn(t, g, x + 1)), K.Item("Delete Column", () => { if (row.Cells.Count > 1) { foreach (var r in g.Rows) if (x < r.Cells.Count) r.Cells.RemoveAt(x); if (t.Columns.Count > 1) t.Columns.RemoveAt(t.Columns.Count - 1); } else ed.Document.Blocks.Remove(t); }), new Separator(), K.Item("Delete Table", () => ed.Document.Blocks.Remove(t)), new Separator() }; for (int i = 0; i < add.Length; i++) m.Items.Insert(i, add[i]);
    }
    static TableCell Cell() { return new TableCell(new Paragraph()) { BorderBrush = U.B(0x808080, 120), BorderThickness = new Thickness(0.5), Padding = new Thickness(6, 3, 6, 3) }; }
    static void AddRow(TableRowGroup g, int at) { var r = new TableRow(); for (int i = 0; i < g.Rows[0].Cells.Count; i++) r.Cells.Add(Cell()); g.Rows.Insert(at, r); }
    static void AddColumn(System.Windows.Documents.Table t, TableRowGroup g, int at) { t.Columns.Add(new TableColumn()); foreach (var r in g.Rows) r.Cells.Insert(Math.Min(at, r.Cells.Count), Cell()); }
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
        if (ed.IsReadOnly || !ed.Selection.IsEmpty) return; var at = e.GetPosition(ed); var pos = ed.GetPositionFromPoint(at, false); if (pos == null || pos.Paragraph == null) return; if (Follow(pos)) return; var p = pos.Paragraph; var file = FileOf(p); if (file != null) { OpenFile(file); return; } if (e.ClickCount == 2 && PicOf(p) != null) { OpenFile(PicOf(p)); return; } if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) { var run = pos.GetTextInRun(LogicalDirection.Backward); int sp = run.LastIndexOf(' ') + 1; var url = Regex.Match(run.Substring(sp) + pos.GetTextInRun(LogicalDirection.Forward), @"^https?://\S+"); if (url.Success) { U.Open(url.Value); return; } } var a = p.ContentStart.GetInsertionPosition(LogicalDirection.Forward).GetCharacterRect(LogicalDirection.Forward); if (at.X >= a.X - 3 && at.X <= a.X + 17 && at.Y >= a.Y && at.Y <= a.Bottom) Turn(p);
    }
    void Turn(Paragraph p)
    {
        var t = TextOf(p); if (t.Length < 2 || t[0] != Off && t[0] != On) return; var next = t[0] == Off ? On : Off; Head(p, 1, next.ToString());
    }
    void Keys_(object s, KeyEventArgs e)
    {
        if (e.Key == Key.L && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) { CheckLine(); e.Handled = true; return; } if (Keyboard.Modifiers == ModifierKeys.Control && (e.Key == Key.L || e.Key == Key.K)) { if (e.Key == Key.L) Divider(); else AddLink(); e.Handled = true; return; }
        if (e.Key != Key.Enter || Keyboard.Modifiers != ModifierKeys.None || ed.IsReadOnly) return; var p = ed.CaretPosition.Paragraph; if (p == null) return; var t = TextOf(p); if (PicOf(p) != null || IsRule(p) || FileOf(p) != null) { e.Handled = true; var q = new Paragraph { FontSize = 14, FontWeight = FontWeights.Normal, Margin = new Thickness(0, 0, 0, 3) }; ed.Document.Blocks.InsertAfter(p, q); ed.CaretPosition = q.ContentStart; return; }
        if (t.Length > 1 && (t[0] == Off || t[0] == On)) { e.Handled = true; if (t.Trim().Length == 1) { Head(p, 2, ""); return; } var c = ed.CaretPosition.InsertParagraphBreak(); ed.CaretPosition = c; Head(c.Paragraph, 0, Off + " "); ed.CaretPosition = c.Paragraph.ContentStart.GetPositionAtOffset(3) ?? c.Paragraph.ContentEnd; if (new TextRange(ed.CaretPosition, c.Paragraph.ContentEnd).Text == "") ed.CaretPosition = c.Paragraph.ContentEnd; }
        // The line under the title is ordinary text.
        else if (p == ed.Document.Blocks.FirstBlock && p.ContentEnd.CompareTo(ed.CaretPosition.GetInsertionPosition(LogicalDirection.Forward)) >= 0 && new TextRange(ed.CaretPosition, p.ContentEnd).Text == "") { e.Handled = true; var n = new Paragraph { Margin = new Thickness(0, 0, 0, 3), FontSize = 14, FontWeight = FontWeights.Normal }; ed.Document.Blocks.InsertAfter(p, n); ed.CaretPosition = n.ContentStart; }
    }

    public void Check(string dir)
    {
        Action<string[]> type = l => { ed.Document.Blocks.Clear(); for (int i = 0; i < l.Length; i++) { var p = new Paragraph(new Run(l[i])) { Margin = new Thickness(0, 0, 0, 3) }; if (i == 0) { p.FontSize = 24; p.FontWeight = FontWeights.Bold; } ed.Document.Blocks.Add(p); } dirty = true; Save(true); };
        CheckNotepad(); MoreCheck(dir); New(); type(new[] { "Belanja minggu ini", "Untuk hari Sabtu", "Beras 5 kg", "Telur", "Kopi" }); foreach (var b in ed.Document.Blocks.Skip(2).ToList()) { ed.CaretPosition = b.ContentStart; CheckLine(); } var third = (Paragraph)ed.Document.Blocks.Skip(2).First(); Turn(third); K.Must(TextOf(third) == On + " Beras 5 kg", "checklist: " + TextOf(third)); dirty = true; Save(true);
        var one = cur; New(); type(new[] { "Ide proyek", "Dock dengan ikon sendiri" }); K.Must(notes.Count == 2 && cur.Title == "Ide proyek" && cur.More == "Dock dengan ikon sendiri", "title and text"); Pin(one); K.Must(((Note)list.Items.OfType<ListBoxItem>().First(i => i.Tag != null).Tag) == one, "pinned first"); folders.Add("Sekolah"); cur.Folder = "Sekolah"; Index(); Sides(); Rows(false); Open(one); Rows(false);
        smarts.Add(new SmartBox { Name = "Daftar", Kind = 1 }); Index(); smarts.Clear(); foreach (var r0 in Store.Read("notes.txt")) if (r0[0] == "smart") smarts.Add(new SmartBox { Name = r0[1], Kind = int.Parse(r0[3]) }); K.Must(smarts.Count == 1 && In("~Daftar").All(Kinds[1].Is) && In("~Daftar").Count() == notes.Count(z => z.Gone == null && Kinds[1].Is(z)), "smart folder"); Sides(); EditSmart(smarts[0]); App.Shot(dir + "/notes-smart.png"); Dismiss();
        K.Must(new TextRange(ed.Document.ContentStart, ed.Document.ContentEnd).Text.Contains("Telur"), "opens again"); var sec = (Paragraph)ed.Document.Blocks.Skip(1).First(); ed.Selection.Select(sec.ContentStart, sec.ContentEnd); Light(U.B(0xBF5AF2), U.B(0xBF5AF2, 51)); ed.CaretPosition = ed.Document.Blocks.LastBlock.ContentEnd; Table(); dirty = true; Save(true); Open(one); K.Must(ed.Document.Blocks.OfType<System.Windows.Documents.Table>().Any(), "table kept"); K.Must(((Paragraph)ed.Document.Blocks.Skip(1).First()).Inlines.Any(x => Hue(x.Foreground)), "highlight kept"); { var ps = new StackPanel(); var c = Ink(ps); var q = new System.Windows.Input.StylusPointCollection(); for (int i = 0; i < 90; i++) q.Add(new StylusPoint(40 + i * 4, 90 + 45 * Math.Sin(i / 7.0))); c.Strokes.Add(new Stroke(q, new DrawingAttributes { Color = U.C(0x007AFF), Width = 5, Height = 5 })); Ask("Drawing", "", "Done", () => { }, ps, "Cancel", null, 680); App.Shot(dir + "/notes-draw.png"); ed.CaretPosition = ed.Document.Blocks.LastBlock.ContentEnd; PutPicture(Shot(c), "Drawing"); Dismiss(); var f = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "macam daftar.txt"); File.WriteAllText(f, "isi"); PutFile(f); File.Delete(f); ed.CaretPosition.InsertTextInRun("Untuk #rumah dan #sekolah"); dirty = true; Save(true); Open(one); K.Must(one.Pics.Count() == 1 && one.Files.Count() == 2 && one.Tags.Count() == 2 && ed.Document.Blocks.OfType<Paragraph>().Any(p => p.Background is ImageBrush), "picture, file, tags"); K.Must(File.Exists(Att(one.Files.First())), "file copied"); }
        K.Must(Answer("12 * (3 + 1)", new string[0]) == "48" && Answer("Total = Tiket + Makan", new[] { "Tiket = 600", "Makan = 100 * 6 = 600" }) == "1200" && Answer("abc", new string[0]) == null && Answer("7", new string[0]) == null, "sums"); Sides(); App.Shot(dir + "/notes.png"); gallery = true; Rows(false); App.Shot(dir + "/notes-gallery.png"); gallery = false; kind = 3; Rows(false); K.Must(head.Text == "Notes with Drawings" && list.Items.OfType<ListBoxItem>().Count(i => i.Tag != null) == 1, "kinds"); kind = 0; Rows(false);
        { ed.CaretPosition = ed.Document.Blocks.OfType<System.Windows.Documents.Table>().First().RowGroups[0].Rows[0].Cells[1].ContentStart; var m = Formats(); CellMenu(m); K.Must(m.Items.OfType<MenuItem>().Any(i => (string)i.Header == "Add Column After"), "table menu"); var tb = ed.Document.Blocks.OfType<System.Windows.Documents.Table>().First(); AddRow(tb.RowGroups[0], 1); AddColumn(tb, tb.RowGroups[0], 1); K.Must(tb.RowGroups[0].Rows.Count == 3 && tb.RowGroups[0].Rows.All(r => r.Cells.Count == 4), "table grows"); dirty = true; Save(true); } var again = Store.Read("notes.txt"); K.Must(again.Count(r => r[0] == "note") == 2 && again.Any(r => Store.At(r, 6).Contains("Telur\n")), "file"); find.Text = "telur"; K.Must(list.Items.OfType<ListBoxItem>().Count(i => i.Tag != null) == 1, "search"); find.Text = "";
        Delete(one); K.Must(one.Gone != null && In(All).Count() == 1, "delete"); folder = Trash; Sides(); Rows(true); App.Shot(dir + "/notes-trash.png"); one.Gone = null; folder = All; Sides(); Theme(true); Rows(false); Open(one); Rows(false); App.Shot(dir + "/notes-light.png"); dirty = false; cur = null; Directory.Delete(Store.Dir, true);
    }
}
