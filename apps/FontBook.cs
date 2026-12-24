// Font Book: the fonts of this computer, a preview of each, and adding new ones for this user.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

[assembly: System.Reflection.AssemblyTitle("Font Book")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Font Book", x => { var w = new FontWin(x); App.Win = w; return w; }, dir => ((FontWin)App.Win).Check(dir)); }
}

class FontWin : MacWin
{
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly TextBox find = new TextBox(); readonly ContentControl body = new ContentControl(); readonly Grid lead = new Grid { Margin = new Thickness(14, 9, 14, 8), Height = 34 }; readonly TextBlock title = U.T("All Fonts", 15, true), count = U.T("", 11, false, "Text2"); readonly Button back; readonly Border backCaps; readonly Dictionary<string, List<string>> sets = new Dictionary<string, List<string>>(); readonly HashSet<string> mine = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    List<FontFamily> all; double size = 36; FontFamily cur; string group = "All Fonts", sample = "The quick brown fox jumps over the lazy dog. 0123456789"; bool rows; int turn;

    public FontWin(string arg) : base("Font Book", "fontbook.png", 1000, 680, 220)
    {
        App.Win = this; MinWidth = 760; MinHeight = 420; all = Fonts.SystemFontFamilies.OrderBy(f => f.Source).ToList(); foreach (var f in Mine()) mine.Add(f); if (!App.Testing) foreach (var r in Store.Read("fontbook.txt")) if (r.Length > 0 && r[0] != "") sets[r[0]] = r.Skip(1).ToList();
        var tg = Caps(Tool(SideSign, "Show or hide the sidebar", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg); LeftSide.Children.Add(side); side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i != null && i.Tag != null) { group = (string)i.Tag; cur = null; Fill(); } };
        back = Tool(0xE72B, "Back", () => { cur = null; Fill(); }, 12); backCaps = Caps(back); backCaps.Margin = new Thickness(0, 0, 10, 0); backCaps.Visibility = Visibility.Collapsed; var tl = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left }; tl.Children.Add(backCaps); var tt = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; tt.Children.Add(title); tt.Children.Add(count); tl.Children.Add(tt); lead.Children.Add(tl);
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; var sl = U.Range(12, 96, size, v => { size = v; if (cur != null) See(cur); }, true, 110); sl.Margin = new Thickness(6, 0, 12, 0); AutomationProperties.SetName(sl, "Size"); bar.Children.Add(sl); Button st = null; st = Tool(0xE8D2, "Preview text", () => K.Drop(st, K.Menu(K.Item("Sample", () => Text_("The quick brown fox jumps over the lazy dog. 0123456789"), null, sample.StartsWith("The quick")), K.Item("Repertoire", () => Text_("ABCDEFGHIJKLMNOPQRSTUVWXYZ abcdefghijklmnopqrstuvwxyz 0123456789 !?&@#%"), null, sample.StartsWith("ABCD")), K.Item("Custom…", () => { var f = K.Field(sample, "Preview text", 250); Ask("Preview Text", "", "OK", () => { if (f.Text.Trim() != "") Text_(f.Text.Trim()); }, f); }))), 14); Button lay = null; lay = Tool(0xE80A, "Show as a list or a grid", () => { rows = !rows; ((TextBlock)lay.Content).Text = ((char)(rows ? 0xE8FD : 0xE80A)).ToString(); cur = null; Fill(); }, 13); var c = Caps(Tool(0xE710, "Add Fonts…", Add, 13), lay, st, Tool(0xE8B7, "Show the fonts folder", () => U.Open(Environment.GetFolderPath(Environment.SpecialFolder.Fonts)), 13)); c.Margin = new Thickness(0, 0, 10, 0); bar.Children.Add(c); var fb = SearchBox(find, true); fb.Width = 180; bar.Children.Add(fb); lead.Children.Add(bar); DockPanel.SetDock(lead, System.Windows.Controls.Dock.Top); RightSide.Children.Insert(0, lead); RightSide.Children.Add(body);
        find.TextChanged += (s, e) => { cur = null; Fill(); }; PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape && cur != null) { cur = null; Fill(); e.Handled = true; } else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { find.Focus(); e.Handled = true; } else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.O) { Add(); e.Handled = true; } }; Sides();
        if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) Dispatcher.BeginInvoke((Action)(() => Install(new[] { arg })));
    }
    // The fonts this user added, by the names Windows keeps for them.
    static IEnumerable<string> Mine() { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Fonts")) return k == null ? new string[0] : k.GetValueNames().Select(n => n.Contains(" (") ? n.Substring(0, n.IndexOf(" (")) : n).ToArray(); }
    void Sides()
    {
        side.Items.Clear(); side.Items.Add(SideRow(0xE8D2, "All Fonts", "All Fonts")); side.Items.Add(SideRow(0xE77B, "My Fonts", "My Fonts")); side.Items.Add(SideHead("Smart Collections")); foreach (var n in new[] { "Fixed Width", "Handwriting", "Symbols", "Many Styles" }) side.Items.Add(SideRow(0xE713, n, n)); var h = SideHead("Collections"); side.Items.Add(h); foreach (var n in sets.Keys.ToList()) { var x = n; var i = SideRow(0xE8B7, n, "=" + n); i.ContextMenu = K.Menu(K.Item("Delete Collection", () => { sets.Remove(x); Write(); group = "All Fonts"; Sides(); })); side.Items.Add(i); } var add = new ListBoxItem { Content = K.Bare(U.T("+  New Collection…", 12.5, false, "Text2"), "New Collection", () => { var f = K.Field("", "Name", 220); Ask("New Collection", "", "Create", () => { var n = f.Text.Trim(); if (n != "" && !sets.ContainsKey(n)) { sets[n] = new List<string>(); Write(); Sides(); } }, f); }), Height = 28, Focusable = false }; side.Items.Add(add); foreach (var i in side.Items.OfType<ListBoxItem>()) if ((string)i.Tag == group) side.SelectedItem = i;
    }
    void Write() { if (!App.Testing) Store.Write("fontbook.txt", sets.Select(s => new[] { s.Key }.Concat(s.Value).ToArray())); }
    void Text_(string t) { sample = t; if (cur != null) See(cur); else Fill(); }
    static readonly string[] Hand = { "Script", "Hand", "Ink Free", "Comic", "Brush", "Chancery", "Mistral", "Freestyle", "Gabriola", "Bradley", "Caveat", "Dancing" }, Sign = { "Symbol", "Wingdings", "Webdings", "MDL2", "Icons", "Emoji", "Marlett", "HoloLens" };
    static bool Fixed_(FontFamily f) { var n = f.Source; return n.Contains("Mono") || n.Contains("Consol") || n.Contains("Courier") || n.Contains("Lucida Console") || n.Contains("Code") || n.Contains("NSimSun") || n.Contains("Gothic") && n.StartsWith("MS "); }
    IEnumerable<FontFamily> Chosen() { var q = find.Text.Trim(); Func<FontFamily, bool> ok = f => group == "All Fonts" || group == "My Fonts" && mine.Any(m => m.StartsWith(f.Source, StringComparison.OrdinalIgnoreCase)) || group == "Fixed Width" && Fixed_(f) || group == "Handwriting" && Hand.Any(h => f.Source.Contains(h)) || group == "Symbols" && Sign.Any(h => f.Source.Contains(h)) || group == "Many Styles" && f.FamilyTypefaces.Count >= 6 || group.StartsWith("=") && sets.ContainsKey(group.Substring(1)) && sets[group.Substring(1)].Contains(f.Source); return all.Where(f => ok(f) && (q == "" || f.Source.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)); }
    static int Styles(FontFamily f) { return f.FamilyTypefaces.Select(t => t.AdjustedFaceNames.Values.FirstOrDefault() ?? "Regular").Where(n => !n.Contains("Oblique")).Distinct().Count(); }
    static string N(int n, string w) { return n + " " + w + (n == 1 ? "" : "s"); }
    ContextMenu Menu_(FontFamily f) { var m = K.Menu(K.Item("Open", () => See(f)), K.Item("Copy Name", () => U.Try(() => Clipboard.SetText(f.Source))), K.Item("Show the Fonts Folder", () => U.Open(Environment.GetFolderPath(Environment.SpecialFolder.Fonts)))); if (sets.Count > 0) { m.Items.Add(new Separator()); foreach (var s in sets) { var x = s; bool on = x.Value.Contains(f.Source); m.Items.Add(K.Item("In \u201C" + s.Key + "\u201D", () => { if (on) x.Value.Remove(f.Source); else x.Value.Add(f.Source); Write(); if (group == "=" + x.Key) Fill(); }, null, on)); } } return m; }
    // The cards come a few at a time, so the window answers at once with hundreds of fonts.
    void Fill()
    {
        int t = ++turn; var fs = Chosen().ToList(); title.Text = group.TrimStart('='); count.Text = N(fs.Count, "typeface"); backCaps.Visibility = Visibility.Collapsed; Panel p = rows ? (Panel)new StackPanel { Margin = new Thickness(20, 4, 20, 20) } : new WrapPanel { Margin = new Thickness(14, 4, 14, 20), HorizontalAlignment = HorizontalAlignment.Center }; if (fs.Count == 0) { body.Content = X.Empty(group == "My Fonts" ? "No fonts of your own yet.\nAdd one with +." : "No fonts"); return; } body.Content = X.Scroll(p); int at = 0; Action more = null; more = () => { if (t != turn) return; for (int i = 0; i < 24 && at < fs.Count; i++, at++) p.Children.Add(rows ? Line(fs[at]) : Card(fs[at])); if (at < fs.Count) Dispatcher.BeginInvoke(more, System.Windows.Threading.DispatcherPriority.Background); }; more();
    }
    FrameworkElement Card(FontFamily f)
    {
        bool sign = Sign.Any(h => f.Source.Contains(h)); var g = new Grid(); var a = new TextBlock { Text = sign ? "\u2606" : "Aa", FontFamily = f, FontSize = 54, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 14) }; U.Dyn(a, TextBlock.ForegroundProperty, "Text"); g.Children.Add(a); var n = U.T(N(Styles(f), "style"), 12, false, "Text2"); n.HorizontalAlignment = HorizontalAlignment.Center; n.VerticalAlignment = VerticalAlignment.Bottom; n.Margin = new Thickness(0, 0, 0, 13); g.Children.Add(n); var card = U.Dyn(new Border { Width = 152, Height = 152, CornerRadius = new CornerRadius(18), BorderThickness = new Thickness(1), Child = g, ClipToBounds = true }, Border.BackgroundProperty, "Menu"); if (U.Light) card.Background = Brushes.White; U.Dyn(card, Border.BorderBrushProperty, "Rim"); var s = new StackPanel { Width = 176, Margin = new Thickness(0, 6, 0, 14) }; s.Children.Add(card); var t = U.T(f.Source, 12.5); t.HorizontalAlignment = HorizontalAlignment.Center; t.MaxWidth = 164; t.Margin = new Thickness(0, 9, 0, 0); s.Children.Add(t); var b = K.Bare(s, f.Source, () => See(f)); b.ContextMenu = Menu_(f); return b;
    }
    FrameworkElement Line(FontFamily f) { var d = new DockPanel { Height = 46 }; var n = U.T(N(Styles(f), "style"), 11.5, false, "Text2"); DockPanel.SetDock(n, System.Windows.Controls.Dock.Right); d.Children.Add(n); var t = U.T(f.Source, 12.5); t.Width = 210; d.Children.Add(t); var a = U.T(sample, 20); a.FontFamily = f; a.Margin = new Thickness(10, 0, 20, 0); d.Children.Add(a); var b = K.Bare(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Child = d }, Border.BorderBrushProperty, "Line"), f.Source, () => See(f)); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.ContextMenu = Menu_(f); return b; }
    void See(FontFamily f)
    {
        cur = f; turn++; title.Text = f.Source; count.Text = N(Styles(f), "style"); backCaps.Visibility = Visibility.Visible; var view = new StackPanel { Margin = new Thickness(26, 0, 26, 24) };
        foreach (var t in f.FamilyTypefaces.Where(t => !(t.AdjustedFaceNames.Values.FirstOrDefault() ?? "").Contains("Oblique")).Take(14)) { var n = t.AdjustedFaceNames.Values.FirstOrDefault() ?? "Regular"; var l = U.T(n, 11.5, false, "Text2"); l.Margin = new Thickness(0, 14, 0, 3); view.Children.Add(l); var p = U.T(sample, size, false, "Text", true); p.FontFamily = f; p.FontWeight = t.Weight; p.FontStyle = t.Style; p.FontStretch = t.Stretch; view.Children.Add(p); view.Children.Add(U.Dyn(new Border { Height = 1, Margin = new Thickness(0, 14, 0, 0) }, Border.BackgroundProperty, "Line")); }
        var ab = U.T("ABCDEFGHIJKLMNOPQRSTUVWXYZ\nabcdefghijklmnopqrstuvwxyz\n0123456789 !?&@#%", 20, false, "Text", true); ab.FontFamily = f; ab.Margin = new Thickness(0, 20, 0, 18); view.Children.Add(ab); GlyphTypeface gt; Typeface tf = f.GetTypefaces().FirstOrDefault(); if (tf != null && tf.TryGetGlyphTypeface(out gt)) { Func<IDictionary<System.Globalization.CultureInfo, string>, string> one = d => { string v; return d == null ? "" : d.TryGetValue(K.En, out v) ? v : d.Values.FirstOrDefault() ?? ""; }; Func<string, string> cut = v => v.Length > 90 ? v.Substring(0, 88) + "…" : v; view.Children.Add(X.Info("Family", f.Source, "Version", one(gt.VersionStrings), "Glyphs", gt.GlyphCount.ToString("N0", K.Loc), "Designer", cut(one(gt.DesignerNames)), "Manufacturer", cut(one(gt.ManufacturerNames)), "Copyright", cut(one(gt.Copyrights)), "File", Path.GetFileName(gt.FontUri.LocalPath))); } body.Content = X.Scroll(view);
    }
    void Add() { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Fonts (*.ttf;*.otf;*.ttc)|*.ttf;*.otf;*.ttc", Multiselect = true }; if (d.ShowDialog(this) == true) Install(d.FileNames); }
    [System.Runtime.InteropServices.DllImport("gdi32", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern int AddFontResourceW(string f);
    // For this user only, as Windows does without administrator rights.
    void Install(string[] files)
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Fonts"); Directory.CreateDirectory(dir); int n = 0;
        foreach (var f in files)
        {
            try
            {
                var to = Path.Combine(dir, Path.GetFileName(f)); File.Copy(f, to, true); var name = new GlyphTypeface(new Uri(to)).FamilyNames.Values.FirstOrDefault() ?? Path.GetFileNameWithoutExtension(f);
                Reg.Set(@"HKCU\Software\Microsoft\Windows NT\CurrentVersion\Fonts", name + (f.EndsWith(".otf", StringComparison.OrdinalIgnoreCase) ? " (OpenType)" : " (TrueType)"), to); AddFontResourceW(to); n++;
            }
            catch (Exception e) { Tell("\"" + Path.GetFileName(f) + "\" can't be added", e.Message); }
        }
        if (n > 0) { Tell(n + (n == 1 ? " font added" : " fonts added"), "Apps opened from now on can use them."); }
    }

    public void Check(string dir)
    {
        K.Must(all.Count > 20 && all.Any(f => f.Source == "Segoe UI"), "fonts"); find.Text = "s"; for (int i = 0; i < 8; i++) Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle); K.Must(Chosen().Count() >= 5 && Chosen().All(f => f.Source.ToLower().Contains("s")), "search"); App.Shot(dir + "/fontbook.png"); find.Text = ""; group = "Fixed Width"; K.Must(Chosen().Any(f => f.Source == "Consolas"), "fixed width"); See(all.First(f => f.Source == "Georgia")); App.Shot(dir + "/fontbook-one.png"); rows = true; group = "All Fonts"; find.Text = "sego"; App.Shot(dir + "/fontbook-list.png"); find.Text = "";
    }
}
