// Stickies: every note is a small window of its own. stickies.txt keeps colour, text and place; sticky-<id>.xaml the look of the text.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Documents;
using System.Windows.Media.Imaging;
using System.IO;
using System.Windows.Shapes;
using Path = System.IO.Path;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Stickies")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Stickies", x => { var w = new StickiesWin(); App.Win = w; return w; }, dir => ((StickiesWin)App.Win).Check(dir)); }
}

class Sticky { public string Id = Store.Id(), Text = ""; public int Color; public double X = double.NaN, Y, W = 300, H = 200; public bool Shut, Top, Clear; public DateTime Made = DateTime.Now, Mod = DateTime.Now; }

// One note. The bar on top moves it; a double click folds it.
class NoteWin : Window
{
    public readonly Sticky N; readonly StickiesWin all; public readonly RichTextBox Ed = new RichTextBox(); readonly Border page = new Border { BorderThickness = new Thickness(1) }, bar = new Border { Height = 15 }; readonly TextBlock line = new TextBlock { FontSize = 10, Foreground = Brushes.Black, Opacity = .75, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(20, 0, 32, 0) }; readonly Grid g = new Grid(); bool quiet = true; Rect? big;
    public NoteWin(StickiesWin w, Sticky n)
    {
        all = w; N = n; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.CanResize; MinWidth = 90; MinHeight = 60; Width = n.W; Height = n.H; UseLayoutRounding = true; Icon = w.Icon; if (App.Testing) { ShowActivated = false; ShowInTaskbar = false; }
        System.Windows.Shell.WindowChrome.SetWindowChrome(this, new System.Windows.Shell.WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(5), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0) }); Place();
        var top = new Grid { Background = Brushes.Transparent }; Func<Shape, string, Action, HorizontalAlignment, Button> b = (sh, name, act, side) => { sh.Stroke = Brushes.Black; sh.StrokeThickness = 1; sh.Opacity = .55; var k = K.Bare(new Border { Width = 15, Height = 15, Background = Brushes.Transparent, Child = sh }, name, act); sh.HorizontalAlignment = HorizontalAlignment.Center; sh.VerticalAlignment = VerticalAlignment.Center; k.HorizontalAlignment = side; k.Focusable = false; System.Windows.Shell.WindowChrome.SetIsHitTestVisibleInChrome(k, true); return k; };
        top.Children.Add(line); top.Children.Add(b(new Rectangle { Width = 8, Height = 8 }, "Close note", () => all.Remove(this), HorizontalAlignment.Left)); var z = b(new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,8L8,0V8Z"), Width = 8, Height = 8 }, "Zoom note", Big, HorizontalAlignment.Right); z.Margin = new Thickness(0, 0, 15, 0); top.Children.Add(z); top.Children.Add(b(new Rectangle { Width = 8, Height = 4 }, "Fold note", Fold, HorizontalAlignment.Right)); bar.Child = top;
        top.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) Fold(); else if (e.ButtonState == MouseButtonState.Pressed) { DragMove(); Keep(); } }; top.ToolTipOpening += (s, e) => top.ToolTip = Tip(); top.ToolTip = "";
        var d = new DockPanel(); DockPanel.SetDock(bar, Side.Top); d.Children.Add(bar); Ed.Background = Brushes.Transparent; Ed.BorderThickness = new Thickness(0); Ed.Padding = new Thickness(4, 3, 4, 4); Ed.FontFamily = new FontFamily("Helvetica, Arial"); Ed.FontSize = 13; Ed.Foreground = Ed.CaretBrush = Brushes.Black; Ed.AcceptsTab = true; Ed.Resources[typeof(Paragraph)] = Tight(); Ed.VerticalScrollBarVisibility = ScrollBarVisibility.Auto; AutomationProperties.SetName(Ed, "Note"); SpellCheck.SetIsEnabled(Ed, false); d.Children.Add(Ed); g.Children.Add(d); page.Child = g; Content = page;
        Fill(); Paint(); quiet = false; Ed.TextChanged += (s, e) => { if (quiet) return; N.Text = new TextRange(Ed.Document.ContentStart, Ed.Document.ContentEnd).Text.TrimEnd('\r', '\n'); N.Mod = DateTime.Now; Title = First; Dirty = true; X.Again(all.Later); };
        SizeChanged += (s, e) => { if (!N.Shut) Keep(); }; PreviewKeyDown += Keys_; ContextMenuOpening += (s, e) => { e.Handled = true; var m = all.Menu_(this); m.PlacementTarget = this; m.Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint; m.IsOpen = true; }; Ed.ContextMenu = new ContextMenu(); ContextMenu = new ContextMenu();
        Ed.AllowDrop = true; Ed.PreviewDragOver += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) { e.Effects = DragDropEffects.Copy; e.Handled = true; } }; Ed.PreviewDrop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f == null) return; e.Handled = true; foreach (var x in f) U.Try(() => Picture(x)); }; if (N.Shut) { N.Shut = false; Fold(); }
    }
    static Style Tight() { var s = new Style(typeof(Paragraph)); s.Setters.Add(new Setter(Block.MarginProperty, new Thickness(0))); return s; }
    public bool Dirty; string First { get { var t = N.Text.Split('\n').Select(x => x.Trim()).FirstOrDefault(x => x != "") ?? "Note"; return t.Length > 60 ? t.Substring(0, 60) : t; } }
    string Tip() { return "Created: " + N.Made.ToString("g", K.Loc) + "\nEdited: " + N.Mod.ToString("g", K.Loc); }
    static string File_(Sticky n) { return Store.File("sticky-" + n.Id + ".xaml"); }
    void Fill() { Ed.Document = new FlowDocument { PagePadding = new Thickness(0) }; var r = new TextRange(Ed.Document.ContentStart, Ed.Document.ContentEnd); if (File.Exists(File_(N))) try { using (var s = File.OpenRead(File_(N))) r.Load(s, DataFormats.XamlPackage); Title = First; return; } catch (Exception e) { App.Log(e); } r.Text = N.Text; Title = First; }
    public void Save() { if (!Dirty) return; Dirty = false; using (var m = new MemoryStream()) { new TextRange(Ed.Document.ContentStart, Ed.Document.ContentEnd).Save(m, DataFormats.XamlPackage); Store.Bytes(Path.GetFileName(File_(N)), m.ToArray()); } }
    public static void Gone(Sticky n) { foreach (var f in new[] { File_(n), File_(n) + ".bak" }) if (File.Exists(f)) File.Delete(f); }
    public void Paint() { var c = U.C(StickiesWin.Colors[N.Color]); byte a = (byte)(N.Clear ? 165 : 255); page.Background = new SolidColorBrush(Color.FromArgb(a, c.R, c.G, c.B)); Func<byte, byte> k = v => (byte)(v * .9); bar.Background = new SolidColorBrush(Color.FromArgb(a, k(c.R), k(c.G), k(c.B))); page.BorderBrush = new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)); Topmost = N.Top; }
    void Place() { var r = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight); WindowStartupLocation = WindowStartupLocation.Manual; if (double.IsNaN(N.X) || !r.Contains(new Point(N.X + 30, N.Y + 8))) { int i = all.Count % 9; N.X = SystemParameters.WorkArea.Left + 80 + i * 34; N.Y = SystemParameters.WorkArea.Top + 90 + i * 34; } Left = App.Testing ? -4000 : N.X; Top = N.Y; }
    void Keep() { if (App.Testing || !IsLoaded) return; N.X = Left; N.Y = Top; if (!N.Shut) { N.W = ActualWidth; N.H = ActualHeight; } X.Again(all.Later); }
    // Windows keeps a window above a least height, so the sheet folds inside it.
    public void Fold() { N.Shut = !N.Shut; if (N.Shut) { line.Text = First; Ed.Visibility = Visibility.Collapsed; page.VerticalAlignment = VerticalAlignment.Top; page.Height = 17; ResizeMode = ResizeMode.NoResize; } else { line.Text = ""; Ed.Visibility = Visibility.Visible; page.VerticalAlignment = VerticalAlignment.Stretch; page.Height = double.NaN; ResizeMode = ResizeMode.CanResize; } X.Again(all.Later); }
    void Big() { if (N.Shut) Fold(); if (big != null) { Width = big.Value.Width; Height = big.Value.Height; big = null; return; } big = new Rect(0, 0, ActualWidth, ActualHeight); var w = SystemParameters.WorkArea; Ed.Measure(new Size(Width, 9999)); Width = Math.Max(Width, Math.Min(480, w.Width)); Height = Math.Min(w.Bottom - Top - 10, Math.Max(Height, Ed.ExtentHeight + 30)); }
    public void Picture(string f)
    {
        var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.UriSource = new Uri(f); i.DecodePixelWidth = 600; try { i.EndInit(); } catch (NotSupportedException) { Ed.CaretPosition.InsertTextInRun(File.Exists(f) && new FileInfo(f).Length < 200000 ? File.ReadAllText(f) : f); return; } var p = Ed.CaretPosition.Paragraph; if (p == null) Ed.Document.Blocks.Add(p = new Paragraph()); p.Inlines.Add(new InlineUIContainer(new Image { Source = i, Width = Math.Min(260, i.PixelWidth) }));
    }
    void Keys_(object s, KeyEventArgs e) { bool c = Keyboard.Modifiers == ModifierKeys.Control; Action a = null; if (c && e.Key == Key.N) a = () => all.New(); else if (c && e.Key == Key.W) a = () => all.Remove(this); else if (c && e.Key == Key.M) a = Fold; else if (c && e.Key == Key.F) a = all.Find_; else if (c && e.Key == Key.Q) a = all.Close; else if (Keyboard.Modifiers == ModifierKeys.Alt && e.SystemKey == Key.Tab) a = () => EditingCommands.ToggleBullets.Execute(null, Ed); else if (c && e.Key >= Key.D1 && e.Key <= Key.D6) a = () => { N.Color = e.Key - Key.D1; Paint(); X.Again(all.Later); }; if (a != null) { a(); e.Handled = true; } }
    // Asks inside the note itself.
    public void Ask(string head, string yes, Action ok)
    {
        if (N.Shut) Fold(); var box = new Border { Background = U.B(0x000000, 90) }; var p = new StackPanel { Margin = new Thickness(12) }; p.Children.Add(U.T(head, 12.5, true, "Text", true)); var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) }; r.Children.Add(U.Btn("Cancel", () => g.Children.Remove(box))); var y = U.Btn(yes, () => { g.Children.Remove(box); ok(); }, true); y.Margin = new Thickness(8, 0, 0, 0); r.Children.Add(y); p.Children.Add(r); box.Child = U.Dyn(new Border { CornerRadius = new CornerRadius(12), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 250, Child = p }, Border.BackgroundProperty, "Menu"); g.Children.Add(box);
    }
}

class StickiesWin : MacWin
{
    public static readonly uint[] Colors = { 0xFEF49C, 0xADF4FF, 0xB2FFA1, 0xFFC7C7, 0xB6CAFF, 0xEEEEEE }; static readonly string[] Names = { "Yellow", "Blue", "Green", "Pink", "Purple", "Gray" };
    readonly List<Sticky> all = new List<Sticky>(); readonly List<NoteWin> wins = new List<NoteWin>(); public readonly DispatcherTimer Later; public int Count { get { return wins.Count; } } readonly TextBox find = new TextBox(); readonly StackPanel hits = new StackPanel { Margin = new Thickness(16, 6, 16, 16) }; bool done;

    // This window itself is the search window; it stays hidden until it is asked for.
    public StickiesWin() : base("Stickies", "stickies.png", 460, 420, 0)
    {
        App.Win = this; Plain(); MinWidth = 420; Later = X.Later(Write); Read(); if (all.Count == 0 && !App.Testing && Store.Read("stickies.txt").Count() == 0) { all.Add(new Sticky { Text = "Welcome to Stickies!\n\nStickies lets you keep notes on your desktop. Everything is saved by itself.\n\nCtrl+N makes a new note, Ctrl+1 to Ctrl+6 change the color. Right-click for fonts, colors and more.", W = 320, H = 220 }); all.Add(new Sticky { Color = 1, Text = "Double-click the bar at the top to fold a note. Drop a picture on a note to add it.", X = 470, Y = 130 }); }
        var t = U.T("Find in Notes", 13, true); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(-70, 15, 0, 0); TopBar.Children.Add(t); var fb = SearchBox(find); fb.Margin = new Thickness(16, 8, 16, 6); DockPanel.SetDock(fb, Side.Top); LeftSide.Children.Add(fb); LeftSide.Children.Add(X.Scroll(hits)); find.TextChanged += (s, e) => Look();
        Closing += (s, e) => { if (!done && !App.Testing && IsVisible) { e.Cancel = true; find.Text = ""; Hide(); return; } Later.Stop(); if (!App.Testing) Write(); foreach (var w in wins.ToList()) w.Close(); };
        Loaded += (s, e) => { if (App.Testing) return; foreach (var n in all) Open(n); Hide(); if (wins.Count > 0) wins[0].Activate(); };
    }
    protected override void Asked(string arg) { if (wins.Count == 0) New(); foreach (var w in wins) { if (w.WindowState == WindowState.Minimized) w.WindowState = WindowState.Normal; w.Activate(); } }
    // Quit from a note closes all of them for good.
    public new void Close() { done = true; base.Close(); }
    void Read()
    {
        int old = 0; foreach (var r in Store.Read("stickies.txt")) { int c; if (r.Length < 3 || !int.TryParse(r[1], out c)) continue; var n = new Sticky { Id = r[0], Color = Math.Max(0, Math.Min(5, c)), Text = r[2] }; var v = Store.At(r, 3).Split(' '); if (v.Length >= 7) { Func<int, double> d = i => { double x; return double.TryParse(v[i], System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out x) ? x : 0; }; n.X = d(0); n.Y = d(1); n.W = Math.Max(90, d(2)); n.H = Math.Max(40, d(3)); n.Shut = v[4] == "1"; n.Top = v[5] == "1"; n.Clear = v[6] == "1"; n.Made = Store.D(Store.At(r, 4)) ?? n.Made; n.Mod = Store.D(Store.At(r, 5)) ?? n.Mod; } else { n.Color = new[] { 0, 2, 3, 1, 4, 5 }[n.Color]; old++; } all.Add(n); }   // Notes of the older version counted the colours in another order.
    }
    void Write() { foreach (var w in wins) w.Save(); var f = System.Globalization.CultureInfo.InvariantCulture; Store.Write("stickies.txt", all.Select(n => new[] { n.Id, n.Color.ToString(), n.Text, string.Join(" ", new[] { double.IsNaN(n.X) ? 0 : n.X, n.Y, n.W, n.H }.Select(x => Math.Round(x).ToString(f))) + " " + (n.Shut ? 1 : 0) + " " + (n.Top ? 1 : 0) + " " + (n.Clear ? 1 : 0), Store.D(n.Made), Store.D(n.Mod) })); }
    NoteWin Open(Sticky n) { var w = new NoteWin(this, n); wins.Add(w); w.Show(); return w; }
    public NoteWin New(int color = -1) { var d = Reg.Int(@"HKCU\Software\MacamMac", "stickyColor", 0); var n = new Sticky { Color = color >= 0 ? color : Math.Max(0, Math.Min(5, d)) }; all.Add(n); var w = Open(n); Write(); if (!App.Testing) { w.Activate(); w.Ed.Focus(); } return w; }
    public void Remove(NoteWin w) { Action go = () => { all.Remove(w.N); wins.Remove(w); w.Dirty = false; NoteWin.Gone(w.N); w.Close(); Write(); if (wins.Count == 0 && !App.Testing) Close(); }; if (w.N.Text.Trim() == "") go(); else w.Ask("Delete this note? You can't undo this.", "Delete Note", go); }
    public void Find_() { Show(); Activate(); Look(); Dispatcher.BeginInvoke((Action)(() => find.Focus()), DispatcherPriority.Input); }
    void Look()
    {
        hits.Children.Clear(); var q = find.Text.Trim(); foreach (var w in wins.Where(w => q == "" || w.N.Text.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0)) { var x = w; var d = new DockPanel { Height = 40, Background = Brushes.Transparent }; d.Children.Add(new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(4), Background = U.B(Colors[w.N.Color]), Margin = new Thickness(4, 0, 10, 0) }); var t = U.T(w.Title, 13); t.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(t); hits.Children.Add(K.Bare(d, w.Title, () => { if (x.N.Shut) x.Fold(); x.Activate(); if (q != "") { var p = x.Ed.Document.ContentStart; while (p != null) { if (p.GetPointerContext(LogicalDirection.Forward) == TextPointerContext.Text) { int i = p.GetTextInRun(LogicalDirection.Forward).IndexOf(q, StringComparison.CurrentCultureIgnoreCase); if (i >= 0) { var a = p.GetPositionAtOffset(i); x.Ed.Selection.Select(a, a.GetPositionAtOffset(q.Length)); x.Ed.Focus(); break; } } p = p.GetNextContextPosition(LogicalDirection.Forward); } } })); } if (hits.Children.Count == 0) hits.Children.Add(X.Empty("No Results"));
    }
    void Arrange(Func<Sticky, object> by) { double x = SystemParameters.WorkArea.Left + 20, y = SystemParameters.WorkArea.Top + 20; foreach (var w in wins.OrderBy(w => by(w.N)).ToList()) { if (!w.N.Shut) w.Fold(); w.Left = w.N.X = x; w.Top = w.N.Y = y; y += 20; if (y > SystemParameters.WorkArea.Bottom - 60) { y = SystemParameters.WorkArea.Top + 20; x += 320; } } Write(); }
    public ContextMenu Menu_(NoteWin w)
    {
        var e = w.Ed; Action done_ = () => { w.Dirty = true; X.Again(Later); }; Func<string, object[], MenuItem> sub = (n, i) => { var m = new MenuItem { Header = n }; foreach (var x in i) if (x != null) m.Items.Add(x); return m; }; Action<double> size = d => { var v = e.Selection.GetPropertyValue(TextElement.FontSizeProperty); e.Selection.ApplyPropertyValue(TextElement.FontSizeProperty, Math.Max(8, Math.Min(96, (v is double ? (double)v : 13) + d))); };
        return K.Menu(K.Item("New Note", () => New(), "Ctrl+N"), K.Item("Close Note", () => Remove(w), "Ctrl+W"), new Separator(), K.Item("Cut", e.Cut, "Ctrl+X"), K.Item("Copy", e.Copy, "Ctrl+C"), K.Item("Paste", e.Paste, "Ctrl+V"), K.Item("Find\u2026", Find_, "Ctrl+F"), new Separator(),
            sub("Font", new[] { "Helvetica", "Arial", "Segoe UI", "Segoe Print", "Georgia", "Consolas" }.Select(f => (object)K.Item(f, () => e.Selection.ApplyPropertyValue(TextElement.FontFamilyProperty, new FontFamily(f)))).Concat(new object[] { new Separator(), K.Item("Bold", () => EditingCommands.ToggleBold.Execute(null, e), "Ctrl+B"), K.Item("Italic", () => EditingCommands.ToggleItalic.Execute(null, e), "Ctrl+I"), K.Item("Underline", () => EditingCommands.ToggleUnderline.Execute(null, e), "Ctrl+U"), new Separator(), K.Item("Bigger", () => size(2)), K.Item("Smaller", () => size(-2)), K.Item("List", () => EditingCommands.ToggleBullets.Execute(null, e), "Alt+Tab") }).ToArray()),
            sub("Text Color", new[] { "Black=000000", "Red=D70015", "Blue=0040DD", "Green=248A3D", "Purple=8944AB" }.Select(c => (object)K.Item(c.Split('=')[0], () => e.Selection.ApplyPropertyValue(TextElement.ForegroundProperty, U.B(Convert.ToUInt32(c.Split('=')[1], 16))))).ToArray()),
            sub("Color", Names.Select((c, i) => (object)K.Item(c, () => { w.N.Color = i; w.Paint(); X.Again(Later); }, "Ctrl+" + (i + 1), w.N.Color == i)).ToArray()), sub("Window", new object[] { K.Item(w.N.Shut ? "Expand" : "Collapse", w.Fold, "Ctrl+M"), K.Item("Float on Top", () => { w.N.Top = !w.N.Top; w.Paint(); X.Again(Later); }, null, w.N.Top), K.Item("Translucent", () => { w.N.Clear = !w.N.Clear; w.Paint(); X.Again(Later); }, null, w.N.Clear), K.Item("Use as Default", () => Reg.Set(@"HKCU\Software\MacamMac", "stickyColor", w.N.Color)), new Separator(), K.Item("Arrange by Color", () => Arrange(n => n.Color)), K.Item("Arrange by Title", () => Arrange(n => n.Text)), K.Item("Arrange by Date", () => Arrange(n => n.Mod)), K.Item("Bring All to Front", () => Asked("")) }), new Separator(),
            K.Item("Import Text\u2026", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Text|*.txt|All files|*.*" }; if (d.ShowDialog(w) == true) U.Try(() => { var n = New(); n.Ed.AppendText(File.ReadAllText(d.FileName)); }); }), K.Item("Export Text\u2026", () => { var d = new Microsoft.Win32.SaveFileDialog { FileName = "Note.txt", Filter = "Text|*.txt" }; if (d.ShowDialog(w) == true) U.Try(() => File.WriteAllText(d.FileName, w.N.Text)); }), K.Item("Print\u2026", () => { var d = new PrintDialog(); if (d.ShowDialog() != true) return; var f = new FlowDocument(new Paragraph(new Run(w.N.Text))) { PagePadding = new Thickness(60), ColumnWidth = 9999 }; U.Try(() => d.PrintDocument(((IDocumentPaginatorSource)f).DocumentPaginator, w.Title)); }), new Separator(), K.Item("Quit Stickies", Close, "Ctrl+Q"));
    }

    static void Shot(NoteWin w, string f) { w.UpdateLayout(); var r = new RenderTargetBitmap((int)w.ActualWidth, (int)w.ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render((Visual)w.Content); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var o = File.Create(f)) e.Save(o); }
    public void Check(string dir)
    {
        var a = New(2); a.Ed.AppendText("Beli susu\nTelur satu kilo"); var b = New(1); b.Ed.AppendText("Rapat jam 10"); b.Ed.SelectAll(); EditingCommands.ToggleBold.Execute(null, b.Ed); b.N.Top = true; b.Paint(); Write(); Shot(a, dir + "/sticky-a.png"); Shot(b, dir + "/sticky-b.png"); a.Fold(); K.Must(a.N.Shut && ((FrameworkElement)a.Content).Height == 17, "fold"); Shot(a, dir + "/sticky-shut.png"); a.Fold(); K.Must(Menu_(a).Items.Count > 10, "menu"); Look(); find.Text = "telur"; K.Must(hits.Children.Count == 1 && hits.Children[0] is Button, "find"); App.Shot(dir + "/stickies.png");
        foreach (var w in wins) w.Close(); wins.Clear(); all.Clear(); Read(); K.Must(all.Count == 2 && all[0].Text.Replace("\r", "") == "Beli susu\nTelur satu kilo" && all[1].Color == 1 && all[1].Top, "stickies file"); var c = Open(all[1]); K.Must(((Paragraph)c.Ed.Document.Blocks.FirstBlock).Inlines.FirstInline.FontWeight == FontWeights.Bold, "look kept"); c.Close(); wins.Clear(); Store.Write("stickies.txt", new[] { new[] { "x", "3", "lama" } }); all.Clear(); Read(); K.Must(all[0].Color == 1 && all[0].Text == "lama", "older file"); Later.Stop(); Directory.Delete(Store.Dir, true);
    }
}
