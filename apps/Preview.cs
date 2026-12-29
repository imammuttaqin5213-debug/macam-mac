// Preview: pictures and PDF files. Zoom, rotate, crop, adjust, markup, signatures, text recognition, export.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Preview")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { U.SideTone = 0xEDEDED; int r = App.Run(a, "Preview", x => { var w = new PreviewWin(x); App.Win = w; return w; }, dir => ((PreviewWin)App.Win).Check(dir)); TerminateProcess((IntPtr)(-1), (uint)r); return r; }
    // PDF pages are drawn on the graphics card, and AMD's driver crashes when Windows unloads it at a normal exit. Everything is saved by then.
    [System.Runtime.InteropServices.DllImport("kernel32")] static extern bool TerminateProcess(IntPtr p, uint code);
}

// One picture or one page of a PDF, with what was drawn on it. The drawing lies in the pixels of the picture.
class Leaf { public int Page = -1; public BitmapSource Pic; public int Turn; public bool FlipH, FlipV, Edited; public readonly Canvas Ink = new Canvas { Background = Brushes.Transparent, ClipToBounds = true }; public List<Word> Words; }
class Word { public string Text; public Rect At; public int Line; }

static class Pdf
{
    public static byte[] Bytes(Windows.Storage.Streams.InMemoryRandomAccessStream s) { var r = new Windows.Storage.Streams.DataReader(s.GetInputStreamAt(0)); Files.Wait(r.LoadAsync((uint)s.Size)); var b = new byte[s.Size]; r.ReadBytes(b); return b; }
    public static Windows.Data.Pdf.PdfDocument Open(string f) { return Files.Wait(Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(Path.GetFullPath(f))))); }
    public static BitmapSource Page(Windows.Data.Pdf.PdfDocument d, int n, int width) { using (var p = d.GetPage((uint)n)) using (var s = new Windows.Storage.Streams.InMemoryRandomAccessStream()) { Files.Wait(p.RenderToStreamAsync(s, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = (uint)width })); var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.StreamSource = new MemoryStream(Bytes(s)); i.EndInit(); i.Freeze(); return i; } }
    // Each picture becomes a page of a new PDF.
    public static void Write(string f, IEnumerable<BitmapSource> pages)
    {
        var o = new MemoryStream(); var at = new List<long>(); Action<string> w = t => { var b = System.Text.Encoding.ASCII.GetBytes(t); o.Write(b, 0, b.Length); }; var kids = new List<int>(); w("%PDF-1.4\n"); at.Add(0); at.Add(0); int id = 3;
        foreach (var p in pages) { var j = new JpegBitmapEncoder { QualityLevel = 92 }; j.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(p, PixelFormats.Bgr24, null, 0))); var m = new MemoryStream(); j.Save(m); double W = 595, H = Math.Round(595.0 * p.PixelHeight / p.PixelWidth, 2); var h = H.ToString(System.Globalization.CultureInfo.InvariantCulture); var c = "q " + W + " 0 0 " + h + " 0 0 cm /I Do Q"; kids.Add(id); at.Add(o.Position); w(id + " 0 obj\n<</Type/Page/Parent 2 0 R/MediaBox[0 0 " + W + " " + h + "]/Resources<</XObject<</I " + (id + 1) + " 0 R>>>>/Contents " + (id + 2) + " 0 R>>\nendobj\n"); at.Add(o.Position); w((id + 1) + " 0 obj\n<</Type/XObject/Subtype/Image/Width " + p.PixelWidth + "/Height " + p.PixelHeight + "/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length " + m.Length + ">>\nstream\n"); m.WriteTo(o); w("\nendstream\nendobj\n"); at.Add(o.Position); w((id + 2) + " 0 obj\n<</Length " + c.Length + ">>\nstream\n" + c + "\nendstream\nendobj\n"); id += 3; }
        at[0] = o.Position; w("1 0 obj\n<</Type/Catalog/Pages 2 0 R>>\nendobj\n"); at[1] = o.Position; w("2 0 obj\n<</Type/Pages/Count " + kids.Count + "/Kids[" + string.Join(" ", kids.Select(k => k + " 0 R")) + "]>>\nendobj\n"); long x = o.Position; w("xref\n0 " + id + "\n0000000000 65535 f \n" + string.Join("", at.Select(z => z.ToString("0000000000") + " 00000 n \n")) + "trailer\n<</Size " + id + "/Root 1 0 R>>\nstartxref\n" + x + "\n%%EOF"); File.WriteAllBytes(f, o.ToArray());
    }
    public static List<Word> Read(BitmapSource b)
    {
        var o = new List<Word>(); var e = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages(); if (e == null) return o; double k = Math.Min(1, 2500.0 / Math.Max(b.PixelWidth, b.PixelHeight)); BitmapSource t = k < 1 ? new TransformedBitmap(b, new ScaleTransform(k, k)) : b;
        using (var s = new Windows.Storage.Streams.InMemoryRandomAccessStream()) { var p = new BmpBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(t)); var m = new MemoryStream(); p.Save(m); var w = new Windows.Storage.Streams.DataWriter(s.GetOutputStreamAt(0)); w.WriteBytes(m.ToArray()); Files.Wait(w.StoreAsync()); var d = Files.Wait(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(s)); var sb = Files.Wait(d.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied)); int n = 0; foreach (var l in Files.Wait(e.RecognizeAsync(sb)).Lines) { foreach (var x in l.Words) o.Add(new Word { Text = x.Text, Line = n, At = new Rect(x.BoundingRect.X / k, x.BoundingRect.Y / k, x.BoundingRect.Width / k, x.BoundingRect.Height / k) }); n++; } }
        return o;
    }
}

class PreviewWin : MacWin
{
    readonly Rows side; readonly Image img = new Image { Stretch = Stretch.Fill }; readonly Grid stage = new Grid(); readonly Canvas over = new Canvas { IsHitTestVisible = false }; readonly ScrollViewer view = new ScrollViewer { Style = (Style)U.Res["Over"], HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
    readonly TextBlock name = U.T("Preview", 13, true), info = U.T("", 11, false, "Text2"); readonly TextBox find = new TextBox(); readonly StackPanel marks = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Height = 34 }; readonly Dictionary<string, Button> tools = new Dictionary<string, Button>(); readonly DockPanel bar = new DockPanel { Margin = new Thickness(14, 10, 12, 4), Height = 34 };
    List<string> files = new List<string>(); readonly List<Leaf> leaves = new List<Leaf>(); Windows.Data.Pdf.PdfDocument doc; string cur; Leaf leaf; double zoom; bool quiet, dirty; string tool = "text"; readonly Stack<Action> undo = new Stack<Action>(); Button penBtn, markBtn; Action searchOpen;
    uint line = 0xFF3B30, mark = 0xFFD60A; uint? fill; double wide = 3, size = 18; bool bold; string high = "highlight"; bool penOn; FrameworkElement picked; readonly List<Word> chosen = new List<Word>();

    public PreviewWin(string arg) : base("Preview", "preview.png", 1080, 720, 170)
    {
        App.Win = this; side = new Rows(Thumb_); LeftSide.Children.Add(side); side.SelectionChanged += (s, e) => { if (quiet || side.SelectedItem == null) return; if (side.SelectedItem is Leaf) Turn_((Leaf)side.SelectedItem); else Leave(() => Show((string)side.SelectedItem)); };
        Button sb = null; sb = Tool(SideSign, "Sidebar", () => K.Drop(sb, K.Menu(K.Item("Hide Sidebar", () => ToggleSide(bar), null, SideOff), K.Item("Thumbnails", () => { if (SideOff) ToggleSide(bar); Inked(false); }, null, !SideOff && !inked && view.Content == stage), K.Item("Table of Contents", () => { }, null, false, false), K.Item("Highlights and Notes", () => { if (SideOff) ToggleSide(bar); Inked(true); }, null, inked, doc != null), K.Item("Contact Sheet", Sheet, null, view.Content == sheet, cur != null)))); var sc = Caps(sb); sc.HorizontalAlignment = HorizontalAlignment.Right; sc.VerticalAlignment = VerticalAlignment.Top; sc.Margin = new Thickness(6, 9, 8, 8); TopBar.Children.Add(sc);
        var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; DockPanel.SetDock(right, Side.Right); Action<Border> cap = c => { c.Margin = new Thickness(0, 0, 7, 0); right.Children.Add(c); };
        cap(Caps(Tool(0xE71F, "Zoom out (Ctrl+-)", () => Zoom(Now() / 1.25), 14), Tool("M7,1.5A5.5,5.5,0,1,1,6.99,1.5ZM11,11L14.5,14.5M6,5.2L7.2,4.4V9.4", "Actual size (Ctrl+0)", () => Zoom(1)), Tool(0xE8A3, "Zoom in (Ctrl++)", () => Zoom(Now() * 1.25), 14)));
        Button ha = null; penBtn = Tool(0xE7E6, "Highlight selected text", () => { penOn = !penOn; if (penOn) { Pick("text"); if (chosen.Count > 0) Highlight(); } Lit(penBtn, penOn); }, 14); ha = Tool(0xE70D, "Highlight style", () => K.Drop(ha, HighMenu()), 9); cap(Caps(penBtn, ha));
        cap(Caps(Tool("M4.5,8A3.5,3.5,0,1,1,11.5,8A3.5,3.5,0,1,1,4.5,8M1.5,3V1.5H3M13,1.5H14.5V3M14.5,13V14.5H13M3,14.5H1.5V13", "Remove background", NoBack), Tool("M3,6.5H10.5V14H3ZM6,3.5H9.5A3.5,3.5,0,0,1,13,7V8M11.4,6.6L13,8.3L14.6,6.6", "Rotate right (Ctrl+R)", () => Turn(90)), Tool("M1.8,4.5H9M1.8,4.5V11.5H14.2V9.5M4.5,8H7.5M9,7.8L13.4,3.4L14.8,4.8L10.4,9.2L8.6,9.6Z", "Fill in text", () => { Marks(true); Pick("type"); })));
        markBtn = Tool(0xE76D, "Show markup tools (Ctrl+Shift+A)", () => Marks(marks.Visibility != Visibility.Visible), 15); cap(Caps(markBtn)); Button sh = null, more = null; sh = Tool(ShareSign, "Share", () => K.Drop(sh, ShareMenu())); more = Tool(0xE712, "More", () => K.Drop(more, MoreMenu()), 14); cap(Caps(Tool(0xE946, "Inspector (Ctrl+I)", Inspect, 14), sh, more)); var cs = CapsSearch(find, 150); searchOpen = (Action)cs.Tag; right.Children.Add(cs);
        var ti = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; name.TextTrimming = TextTrimming.CharacterEllipsis; ti.Children.Add(name); ti.Children.Add(info); bar.Children.Add(right); bar.Children.Add(ti); DockPanel.SetDock(bar, Side.Top); RightSide.Children.Add(bar); MarkBar(); DockPanel.SetDock(marks, Side.Top); RightSide.Children.Add(marks); marks.Visibility = Visibility.Collapsed;
        RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality); view.Content = stage; view.SizeChanged += (s, e) => { if (zoom == 0) Draw(); }; view.Margin = new Thickness(0, 0, 2, 8); RightSide.Children.Add(view); stage.HorizontalAlignment = HorizontalAlignment.Center; stage.VerticalAlignment = VerticalAlignment.Center; stage.Margin = new Thickness(12); stage.MouseLeftButtonDown += Down; stage.MouseMove += Move; stage.MouseLeftButtonUp += Up;
        view.PreviewMouseWheel += (s, e) => { if (Keyboard.Modifiers == ModifierKeys.Control) { Zoom(Now() * (e.Delta > 0 ? 1.15 : 1 / 1.15)); e.Handled = true; } else if (doc != null) { int i = leaves.IndexOf(leaf); if (e.Delta < 0 && view.VerticalOffset >= view.ScrollableHeight - 1 && i + 1 < leaves.Count) { Turn_(leaves[i + 1]); view.ScrollToTop(); e.Handled = true; } else if (e.Delta > 0 && view.VerticalOffset <= 1 && i > 0) { Turn_(leaves[i - 1]); view.ScrollToEnd(); e.Handled = true; } } };
        AllowDrop = true; Drop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null && f.Length > 0) Leave(() => Load(f[0])); }; PreviewKeyDown += Keys_; find.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter) { Find_(); e.Handled = true; } }; find.TextChanged += (s, e) => { if (find.Text == "") { chosen.Clear(); Shade(); } };
        Closing += (s, e) => { if (!dirty || App.Testing) return; e.Cancel = true; Leave(Close); };
        if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) Load(arg); else if (!App.Testing) { var all = Files.Find(Files.Folder(Environment.SpecialFolder.MyPictures), Files.Images, false, 400); if (all.Count > 0) Load(all[0]); else Nothing(); }
    }
    void Nothing() { view.Content = X.Empty("Open a picture or PDF with Ctrl+O, or drop one here."); }
    protected override void Asked(string arg) { if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) Leave(() => Load(arg)); }
    static void Lit(Button b, bool on) { var t = b.Content as TextBlock; if (t != null) t.SetResourceReference(TextBlock.ForegroundProperty, on ? "Accent" : "Text"); var p = b.Content as Shape; if (p != null) p.SetResourceReference(Shape.StrokeProperty, on ? "Accent" : "Text"); }
    void Marks(bool on) { marks.Visibility = on ? Visibility.Visible : Visibility.Collapsed; Lit(markBtn, on); if (!on) Pick("text"); }
    void Pick(string t) { Commit(); tool = t; foreach (var x in tools) Lit(x.Value, x.Key == t); if (tools.ContainsKey("shapes")) Lit(tools["shapes"], Shapes_.Contains(t)); stage.Cursor = t == "text" ? Cursors.IBeam : t == "type" ? Cursors.IBeam : Cursors.Cross; chosen.Clear(); Mark_(null); }
    static readonly string[] Shapes_ = { "line", "arrow", "box", "round", "oval", "star", "bubble" };
    void MarkBar()
    {
        Action<string, Button> a = (t, b) => { tools[t] = b; marks.Children.Add(b); }; Action gap = () => marks.Children.Add(U.Dyn(new Border { Width = 1, Height = 16, Margin = new Thickness(7, 0, 7, 0) }, Border.BackgroundProperty, "Line")); Func<string, string, int, Button> mk = (t, n, g) => Tool(g, n, () => Pick(t), 14);
        a("text", Tool("M2,13L5.5,3L9,13M3.3,9.5H7.7M11,2.5H14.5M12.8,2.5V13.5M11,13.5H14.5", "Text selection", () => Pick("text"))); a("rect", mk("rect", "Rectangular selection", 0xEF20)); a("alpha", Tool("M2,14L9,7M8,4.5L11.5,8M10.5,2V4M10.5,2M13.5,2.5L12.3,3.7M14.5,5.5H12.5", "Instant alpha: click a colour to make it clear", () => Pick("alpha"))); a("sketch", mk("sketch", "Sketch", 0xEDFB)); a("draw", mk("draw", "Draw", 0xE76D)); gap();
        Button sh = null; sh = Tool("M2,6H9.5V13.5H2ZM6.5,3.8A3.8,3.8,0,1,1,11.5,9.5", "Shapes", () => K.Drop(sh, K.Menu(new[] { "Line", "Arrow", "Rectangle", "Rounded Rectangle", "Oval", "Star", "Speech Bubble" }.Select((n, i) => (object)K.Item(n, () => Pick(Shapes_[i]), null, tool == Shapes_[i])).ToArray()))); a("shapes", sh); a("type", Tool("M2,3H14V13H2ZM6,10.5L8,5.5L10,10.5M6.7,9H9.3", "Text", () => Pick("type"))); Button sg = null; sg = Tool("M1.5,11C4,3,7,2,6,7C5.3,10,4,12,5,12C6.5,12,7.5,8,8.5,8C9.5,8,8.5,11,10,11C11.5,11,12,9.5,14.5,9.5M1.5,14H14.5", "Sign", () => K.Drop(sg, SignMenu())); a("sign", sg); a("note", mk("note", "Note", 0xE70B)); a("crop", mk("crop", "Crop", 0xE7A8)); gap();
        marks.Children.Add(Tool(0xE706, "Adjust color", AdjustColor, 14)); marks.Children.Add(Tool(0xE740, "Adjust size", AdjustSize, 13)); gap();
        Button wd = null, bc = null, fc = null, aa = null; wd = Tool("M2,3.5H14M2,7.2H14M2,7.8H14M2,11.5H14M2,12H14M2,12.5H14", "Line width", () => K.Drop(wd, K.Menu(new[] { 1.0, 2, 3, 5, 8, 14 }.Select(w => (object)K.Item(w + " pt", () => { wide = w; Restyle(); }, null, wide == w)).ToArray()))); bc = Tool("M3,3H13V13H3Z", "Border color", () => K.Drop(bc, Colours(c => { line = c ?? 0; Restyle(); }, false))); fc = Tool("M3,3H13V13H3ZM3,13L13,3", "Fill color", () => K.Drop(fc, Colours(c => { fill = c; Restyle(); }, true)));
        aa = Tool(0xE8D2, "Text style", () => K.Drop(aa, K.Menu(new[] { 10.0, 14, 18, 24, 36, 48, 72 }.Select(z => (object)K.Item(z + " pt", () => { size = z; Restyle(); }, null, size == z)).Concat(new object[] { new Separator(), K.Item("Bold", () => { bold = !bold; Restyle(); }, null, bold) }).ToArray())), 14); aa.Content = U.T("Aa", 13); foreach (var b in new[] { wd, bc, fc, aa }) marks.Children.Add(b);
    }
    static readonly string[] Named = { "Red=FF3B30", "Orange=FF9500", "Yellow=FFD60A", "Green=34C759", "Blue=007AFF", "Purple=AF52DE", "Pink=FF2D55", "Black=1D1D1F", "White=FFFFFF" };
    ContextMenu Colours(Action<uint?> set, bool none) { var m = K.Menu(Named.Select(c => (object)K.Item(c.Split('=')[0], () => set(Convert.ToUInt32(c.Split('=')[1], 16)))).ToArray()); if (none) m.Items.Insert(0, K.Item("None", () => set(null))); return m; }
    ContextMenu HighMenu() { Action<string, uint> go = (h, c) => { high = h; mark = c; penOn = true; Lit(penBtn, true); Pick2(); }; return K.Menu(K.Item("Yellow", () => go("highlight", 0xFFD60A)), K.Item("Green", () => go("highlight", 0x34C759)), K.Item("Blue", () => go("highlight", 0x5AC8FA)), K.Item("Pink", () => go("highlight", 0xFF6B9A)), K.Item("Purple", () => go("highlight", 0xBF8AF0)), new Separator(), K.Item("Underline", () => go("underline", 0xFF3B30)), K.Item("Strikethrough", () => go("strike", 0xFF3B30))); }
    void Pick2() { if (chosen.Count > 0) Highlight(); else Pick("text"); }

    // ---- Opening ----
    void Leave(Action go) { if (!dirty) { go(); return; } Ask("Save changes to \"" + Path.GetFileName(cur) + "\"?", doc != null ? "A PDF is saved as a copy; the original stays as it is." : "Your changes will be lost if you don't save them.", "Save", () => { if (Save()) go(); }, null, "Don't Save", () => { dirty = false; go(); }); }
    void Open() { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Pictures and PDF|" + string.Join(";", Files.Images.Select(x => "*" + x)) + ";*.pdf|All files|*.*" }; if (d.ShowDialog(this) == true) Leave(() => Load(d.FileName)); }
    static readonly string[] Both = Files.Images.Concat(new[] { ".pdf" }).ToArray();
    public void Load(string f)
    {
        f = Path.GetFullPath(f); var dir = Path.GetDirectoryName(f); files = Files.Find(dir, Files.Images, false, 5000).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase).ToList(); bool pdf = f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase); if (!pdf && !files.Contains(f)) files.Insert(0, f); if (!Show(f)) return;
        quiet = true; side.ItemsSource = pdf ? (System.Collections.IEnumerable)leaves.ToList() : files; side.SelectedItem = pdf ? (object)leaf : files.FirstOrDefault(x => x == f); if (side.SelectedItem != null) side.ScrollIntoView(side.SelectedItem); quiet = false;
    }
    readonly Dictionary<object, ImageSource> small = new Dictionary<object, ImageSource>();
    void Thumb_(ListBoxItem i, object o)
    {
        i.Resources["Sel"] = U.Res["Accent"]; i.Resources["SelText"] = Brushes.White; var p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center }; var t = new Image { Height = o is Leaf ? 150 : 86, Width = 118, Stretch = Stretch.Uniform }; p.Children.Add(t); i.Height = t.Height + 32; i.HorizontalContentAlignment = HorizontalAlignment.Center; var label = o is Leaf ? (((Leaf)o).Page + 1).ToString() : Path.GetFileName((string)o); p.Children.Add(new TextBlock { Text = label, FontSize = 11, MaxWidth = 120, TextTrimming = TextTrimming.CharacterEllipsis, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 5, 0, 0) }); i.Content = p; System.Windows.Automation.AutomationProperties.SetName(i, label);
        if (o is Leaf) i.ContextMenu = K.Menu(K.Item("Delete Page", () => { if (leaves.Count < 2) return; var x = (Leaf)o; int at = leaves.IndexOf(x); leaves.Remove(x); undo.Push(() => { leaves.Insert(at, x); Again(x); }); Changed(); Again(leaves[Math.Min(at, leaves.Count - 1)]); }), K.Item("Rotate Page", () => { Turn_((Leaf)o); Turn(90); }));
        ImageSource s; if (small.TryGetValue(o, out s)) { t.Source = s; return; } var d = doc; U.Async(() => { try { return o is Leaf ? (ImageSource)Pdf.Page(d, ((Leaf)o).Page, 240) : global::Win.Thumb((string)o, 180); } catch (Exception) { return null; } }, r => { if (small.Count > 600) small.Clear(); small[o] = r; t.Source = r; });
    }
    void Again(Leaf at) { quiet = true; side.ItemsSource = leaves.ToList(); quiet = false; Turn_(at); }
    bool Show(string f)
    {
        var old = doc; bool pdf = f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase); var fresh = new List<Leaf>(); Windows.Data.Pdf.PdfDocument d = null;
        try { if (pdf) { d = Pdf.Open(f); for (int i = 0; i < d.PageCount; i++) fresh.Add(new Leaf { Page = i }); if (fresh.Count == 0) throw new IOException("The PDF has no pages."); } else fresh.Add(new Leaf { Pic = Files.Load(f) }); } catch (Exception e) { Tell(pdf ? "The PDF can't be opened" : "The picture can't be opened", pdf && e.HResult == unchecked((int)0x8007052B) ? "It is protected with a password." : e.Message); return false; }
        doc = d; inked = false; leaves.Clear(); leaves.AddRange(fresh); cur = f; dirty = false; undo.Clear(); zoom = 0; view.Content = stage; Title = Path.GetFileName(f) + " - Preview"; Turn_(leaves[0]); return true;
    }
    // Only the pages that are marked, or all of them.
    bool inked; WrapPanel sheet;
    void Inked(bool on) { inked = on; view.Content = stage; if (doc == null) return; quiet = true; side.ItemsSource = on ? leaves.Where(l => l.Ink.Children.Count > 0).ToList() : leaves.ToList(); side.SelectedItem = leaf; quiet = false; if (on && side.Items.Count == 0) { Tell("No highlights or notes", "Pages you mark show up here."); Inked(false); } }
    // Every page, or every picture of the folder, side by side; a click opens it.
    void Sheet()
    {
        sheet = new WrapPanel { Margin = new Thickness(14), HorizontalAlignment = HorizontalAlignment.Stretch }; U.Dyn(sheet, Panel.BackgroundProperty, "Ctl"); foreach (var o in doc != null ? leaves.Cast<object>() : files.Cast<object>().Take(400)) { var x = o; var i = new ListBoxItem { Width = 150, Margin = new Thickness(4) }; Thumb_(i, o); if (o is Leaf) ((Image)((StackPanel)i.Content).Children[0]).Height = 150; i.PreviewMouseLeftButtonUp += (s, e) => { view.Content = stage; if (x is Leaf) Turn_((Leaf)x); else Leave(() => Show((string)x)); }; sheet.Children.Add(i); } view.Content = sheet; view.ScrollToTop();
    }
    void Slides()
    {
        var some = files.ToList(); if (doc != null || some.Count == 0) return; int at = Math.Max(0, some.IndexOf(cur)); var pic = new Image { Stretch = Stretch.Uniform }; var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, WindowState = WindowState.Maximized, Background = Brushes.Black, Content = pic, Topmost = true, ShowInTaskbar = false, Owner = this, Cursor = Cursors.None }; Action<int> to = n => { at = (at + n + some.Count) % some.Count; var f = some[at]; U.Async(() => { try { return Files.Load(f); } catch (Exception) { return null; } }, r => { if (some[at] == f && r != null) pic.Source = r; }); };
        var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(4) }; t.Tick += (s, e) => to(1); w.KeyDown += (s, e) => { if (e.Key == Key.Right) { to(1); t.Stop(); t.Start(); } else if (e.Key == Key.Left) { to(-1); t.Stop(); t.Start(); } else if (e.Key == Key.Space) t.IsEnabled = !t.IsEnabled; else w.Close(); }; w.MouseLeftButtonDown += (s, e) => w.Close(); w.Closed += (s, e) => t.Stop(); to(0); t.Start(); w.Show();
    }
    static BitmapSource Need(Leaf l, Windows.Data.Pdf.PdfDocument d) { return l.Pic ?? Pdf.Page(d, l.Page, 1700); }
    void Turn_(Leaf l)
    {
        Commit(); leaf = l; chosen.Clear(); Mark_(null); if (doc != null) { int i = leaves.IndexOf(l); foreach (var x in leaves) if (!x.Edited && Math.Abs(leaves.IndexOf(x) - i) > 3) { x.Pic = null; x.Words = null; } quiet = true; side.SelectedItem = l; side.ScrollIntoView(l); quiet = false; }
        if (l.Pic == null) { if (App.Testing) l.Pic = Need(l, doc); else { var d = doc; U.Async(() => Need(l, d), p => { if (l.Pic == null) l.Pic = p; if (leaf == l) Draw(); }, e => Tell("The page can't be shown", e.Message)); } } Draw();
    }

    // ---- Showing ----
    double Fit() { if (leaf == null || leaf.Pic == null) return 1; bool r = leaf.Turn % 180 != 0; double w = r ? leaf.Pic.PixelHeight : leaf.Pic.PixelWidth, h = r ? leaf.Pic.PixelWidth : leaf.Pic.PixelHeight; double a = (view.ActualWidth - 24) / w, b = (view.ActualHeight - 24) / h; return Math.Max(.01, doc != null ? Math.Min(a, 1) : Math.Min(1, Math.Min(a, b))); }
    double Now() { return zoom == 0 ? Fit() : zoom; }
    void Zoom(double z) { zoom = z == 0 ? 0 : Math.Max(.05, Math.Min(16, z)); Draw(); }
    void Turn(int d) { if (leaf == null) return; var l = leaf; l.Turn = ((l.Turn + d) % 360 + 360) % 360; undo.Push(() => { l.Turn = ((l.Turn - d) % 360 + 360) % 360; Turn_(l); }); Changed(); Draw(); }
    void Flip(bool h) { if (leaf == null) return; var l = leaf; Action go = () => { if (h) l.FlipH = !l.FlipH; else l.FlipV = !l.FlipV; }; go(); undo.Push(() => { go(); Turn_(l); }); Changed(); Draw(); }
    void Changed() { dirty = true; if (leaf != null) leaf.Edited = true; Head(); }
    void Head()
    {
        if (cur == null) { name.Text = "Preview"; info.Text = ""; return; } name.Text = Path.GetFileName(cur); var e = dirty ? " \u2014 Edited" : ""; info.Text = doc != null ? (leaves.Count == 1 ? "1 page" : "Page " + (leaves.IndexOf(leaf) + 1) + " of " + leaves.Count) + e : dirty ? "Edited" : files.Count > 1 ? files.IndexOf(cur) + 1 + " of " + files.Count : "";
    }
    void Draw()
    {
        Head(); stage.Children.Clear(); if (leaf == null || leaf.Pic == null) return; double z = Now(); if (z <= 0 || double.IsNaN(z) || double.IsInfinity(z)) z = 1; img.Source = doc != null && Reg.Int(DarkKey, "pdfDark", 0) != 0 && !IsLight ? Night(leaf.Pic) : leaf.Pic; img.Width = leaf.Ink.Width = over.Width = leaf.Pic.PixelWidth; img.Height = leaf.Ink.Height = over.Height = leaf.Pic.PixelHeight; var p = leaf.Ink.Parent as Panel; if (p != null) p.Children.Remove(leaf.Ink); stage.Children.Add(img); stage.Children.Add(leaf.Ink); stage.Children.Add(over);
        var t = new TransformGroup(); t.Children.Add(new ScaleTransform(leaf.FlipH ? -z : z, leaf.FlipV ? -z : z)); t.Children.Add(new RotateTransform(leaf.Turn)); stage.LayoutTransform = t; Shade();
    }
    // A page of a PDF with light and dark swapped, colours kept. Only for looking: saving and printing use the page itself.
    const string DarkKey = @"HKCU\Software\MacamMac"; BitmapSource nightOf, night;
    BitmapSource Night(BitmapSource b)
    {
        if (nightOf == b) return night; var c = new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0); int w = c.PixelWidth, h = c.PixelHeight; var p = new byte[w * h * 4]; c.CopyPixels(p, w * 4, 0);
        for (int i = 0; i < p.Length; i += 4) { int add = 255 - Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])) - Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])); for (int k = 0; k < 3; k++) p[i + k] = (byte)(30 + (p[i + k] + add) * 225 / 255); }
        nightOf = b; night = BitmapSource.Create(w, h, b.DpiX, b.DpiY, PixelFormats.Bgr32, null, p, w * 4); night.Freeze(); return night;
    }
    // The picture with everything drawn on it.
    BitmapSource Flat(Leaf l)
    {
        var s = Need(l, doc); if (l.Ink.Children.Count > 0) { if (l == leaf) Commit(); var k = new Size(s.PixelWidth, s.PixelHeight); var r = new RenderTargetBitmap(s.PixelWidth, s.PixelHeight, 96, 96, PixelFormats.Pbgra32); var v = new DrawingVisual(); using (var d = v.RenderOpen()) d.DrawImage(s, new Rect(k)); r.Render(v); l.Ink.Width = k.Width; l.Ink.Height = k.Height; if (l.Ink.Parent == null) { l.Ink.Measure(k); l.Ink.Arrange(new Rect(k)); } l.Ink.UpdateLayout(); r.Render(l.Ink); r.Freeze(); s = r; }
        if (l.Turn != 0 || l.FlipH || l.FlipV) { var t = new TransformGroup(); t.Children.Add(new ScaleTransform(l.FlipH ? -1 : 1, l.FlipV ? -1 : 1)); t.Children.Add(new RotateTransform(l.Turn)); s = new TransformedBitmap(s, t); s.Freeze(); } return s;
    }
    BitmapSource Shown() { return leaf == null ? null : Flat(leaf); }
    // Puts a changed picture in place of the old one; what was drawn is now part of it.
    void Swap(BitmapSource s) { var l = leaf; var was = new { l.Pic, l.Turn, l.FlipH, l.FlipV, kids = l.Ink.Children.Cast<UIElement>().ToList() }; if (!s.IsFrozen) s.Freeze(); l.Ink.Children.Clear(); l.Pic = s; l.Turn = 0; l.FlipH = l.FlipV = false; l.Words = null; undo.Push(() => { l.Pic = was.Pic; l.Turn = was.Turn; l.FlipH = was.FlipH; l.FlipV = was.FlipV; l.Words = null; l.Ink.Children.Clear(); foreach (var k in was.kids) l.Ink.Children.Add(k); Turn_(l); }); chosen.Clear(); Mark_(null); Changed(); Draw(); }

    // ---- Markup ----
    Point from; bool down; FrameworkElement making; Vector grab; bool sizing; Rect? area; TextBox typing;
    double One { get { return Math.Max(1, (leaf == null || leaf.Pic == null ? 900 : leaf.Pic.PixelWidth) / 900.0); } }
    void Put(FrameworkElement e) { var l = leaf; l.Ink.Children.Add(e); undo.Push(() => { l.Ink.Children.Remove(e); if (picked == e) Mark_(null); if (leaf != l) Turn_(l); }); Changed(); }
    void Down(object s, MouseButtonEventArgs e)
    {
        if (leaf == null || leaf.Pic == null) return; if (typing != null && typing.IsMouseOver) return; Commit(); from = e.GetPosition(img); down = true; area = null; var hit = e.OriginalSource as FrameworkElement; while (hit != null && !(hit.Parent is Canvas && hit.Parent == leaf.Ink)) hit = hit.Parent as FrameworkElement ?? VisualTreeHelper.GetParent(hit) as FrameworkElement;
        if (picked != null) { var c = Corner(picked); if ((c - from).Length < 12 / Now() && !double.IsNaN(picked.Width)) { sizing = true; stage.CaptureMouse(); return; } }
        if (hit != null && (tool == "text" || tool == "rect" || tool == "type")) { if (e.ClickCount == 2 && hit.Tag is string && (string)hit.Tag == "type") { Retype((TextBlock)hit); down = false; return; } Mark_(hit); making = null; grab = from - new Point(Left_(hit), Top_(hit)); stage.CaptureMouse(); e.Handled = true; return; }
        Mark_(null); chosen.Clear(); Shade(); if (tool == "type") { Type(from, null); down = false; e.Handled = true; return; } if (tool == "note") { Note_(from); down = false; return; } if (tool == "alpha") { down = false; Clear_(from); return; } if (tool == "text" && leaf.Words == null) Read(null);
        stage.CaptureMouse(); if (tool == "draw" || tool == "sketch") { var p = new Polyline { StrokeThickness = wide * One, Stroke = U.B(line), StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; p.Points.Add(from); making = p; leaf.Ink.Children.Add(p); }
    }
    static double Left_(FrameworkElement e) { var v = Canvas.GetLeft(e); return double.IsNaN(v) ? 0 : v; }
    static double Top_(FrameworkElement e) { var v = Canvas.GetTop(e); return double.IsNaN(v) ? 0 : v; }
    static Rect Box(FrameworkElement e) { var p = e as Polyline; if (p != null) { var g = new PolyLineSegment(p.Points, true); var b = new PathGeometry(new[] { new PathFigure(p.Points[0], new[] { g }, false) }).Bounds; b.Offset(Left_(e), Top_(e)); return b; } var h = e as System.Windows.Shapes.Path; if (h != null && double.IsNaN(h.Width)) { var b = h.Data.Bounds; b.Offset(Left_(e), Top_(e)); return b; } return new Rect(Left_(e), Top_(e), Math.Max(1, e.ActualWidth), Math.Max(1, e.ActualHeight)); }
    static Point Corner(FrameworkElement e) { return Box(e).BottomRight; }
    void Move(object s, MouseEventArgs e)
    {
        if (!down || leaf == null || leaf.Pic == null) return; var p = e.GetPosition(img); p = new Point(Math.Max(0, Math.Min(img.Width, p.X)), Math.Max(0, Math.Min(img.Height, p.Y)));
        if (sizing) { picked.Width = Math.Max(8, p.X - Left_(picked)); if (!double.IsNaN(picked.Height)) picked.Height = Math.Max(8, p.Y - Top_(picked)); Shade(); return; }
        if (picked != null) { Canvas.SetLeft(picked, p.X - grab.X); Canvas.SetTop(picked, p.Y - grab.Y); Shade(); return; }
        if (tool == "draw" || tool == "sketch") { ((Polyline)making).Points.Add(p); return; } var r = new Rect(from, p); if (tool == "text") { Choose(from, p); return; } if (tool == "rect" || tool == "crop") { area = r; Shade(); return; }
        if (Shapes_.Contains(tool)) { if (making != null) leaf.Ink.Children.Remove(making); making = Shape_(tool, from, p); leaf.Ink.Children.Add(making); }
    }
    void Up(object s, MouseButtonEventArgs e)
    {
        if (!down) return; down = false; stage.ReleaseMouseCapture(); if (sizing) { sizing = false; Changed(); return; } if (picked != null) { if ((e.GetPosition(img) - from).Length > 1) { var x = picked; var g = grab; var o = from - g; undo.Push(() => { Canvas.SetLeft(x, o.X); Canvas.SetTop(x, o.Y); Shade(); }); Changed(); } return; }
        if (making != null) { var m = making; making = null; leaf.Ink.Children.Remove(m); if (tool == "sketch") m = Tidy((Polyline)m); Put(m); if (tool != "draw" && tool != "sketch") { Pick("text"); Mark_(m); } return; }
        if (tool == "text" && penOn && chosen.Count > 0) Highlight(); if (tool == "crop") { if (area != null && area.Value.Width > 4 && area.Value.Height > 4) Crop(); }
    }
    FrameworkElement Shape_(string t, Point a, Point b)
    {
        double w = wide * One; if (t == "line" || t == "arrow") { var g = new GeometryGroup(); g.Children.Add(new LineGeometry(a, b)); if (t == "arrow" && (b - a).Length > 1) { var v = a - b; v.Normalize(); v *= 5 * w + 6 * One; var m = Matrix.Identity; m.Rotate(28); g.Children.Add(new LineGeometry(b, b + m.Transform(v))); m = Matrix.Identity; m.Rotate(-28); g.Children.Add(new LineGeometry(b, b + m.Transform(v))); } return new System.Windows.Shapes.Path { Data = g, Stroke = U.B(line), StrokeThickness = w, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }; }
        var r = new Rect(a, b); Shape s = t == "oval" ? new Ellipse() : t == "star" ? new System.Windows.Shapes.Path { Data = Geometry.Parse("M50,0L61,35H98L68,57L79,91L50,70L21,91L32,57L2,35H39Z"), Stretch = Stretch.Fill } : t == "bubble" ? new System.Windows.Shapes.Path { Data = Geometry.Parse("M12,0H88A12,12,0,0,1,100,12V58A12,12,0,0,1,88,70H42L22,92V70H12A12,12,0,0,1,0,58V12A12,12,0,0,1,12,0Z"), Stretch = Stretch.Fill } : (Shape)new Rectangle { RadiusX = t == "round" ? 12 * One : 0, RadiusY = t == "round" ? 12 * One : 0 }; s.Width = Math.Max(1, r.Width); s.Height = Math.Max(1, r.Height); Canvas.SetLeft(s, r.X); Canvas.SetTop(s, r.Y); s.Stroke = U.B(line); s.StrokeThickness = w; s.StrokeLineJoin = PenLineJoin.Round; s.Fill = fill == null ? Brushes.Transparent : U.B(fill.Value); return s;
    }
    // A sketch that comes close to a line, a box or an oval becomes one.
    FrameworkElement Tidy(Polyline p)
    {
        var a = p.Points[0]; var b = p.Points[p.Points.Count - 1]; if (p.Points.Count < 6) return p; double len = 0; for (int i = 1; i < p.Points.Count; i++) len += (p.Points[i] - p.Points[i - 1]).Length; if ((b - a).Length > .93 * len) return Shape_("line", a, b); var r = Box(p); if (r.Width < 8 || r.Height < 8 || (b - a).Length > .25 * len) return p;
        double ro = 0, rb = 0; var c = new Point(r.X + r.Width / 2, r.Y + r.Height / 2); foreach (var q in p.Points) { double x = (q.X - c.X) / r.Width * 2, y = (q.Y - c.Y) / r.Height * 2; ro += Math.Abs(Math.Sqrt(x * x + y * y) - 1); rb += Math.Abs(Math.Max(Math.Abs(x), Math.Abs(y)) - 1); } ro /= p.Points.Count; rb /= p.Points.Count; return Math.Min(ro, rb) > .16 ? p : Shape_(ro < rb ? "oval" : "box", r.TopLeft, r.BottomRight);
    }
    void Type(Point at, TextBlock old)
    {
        var t = new TextBox { Text = old == null ? "" : old.Text, FontSize = old == null ? size * One : old.FontSize, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Foreground = old == null ? U.B(line) : old.Foreground, CaretBrush = U.B(0x007AFF), Background = U.B(0xFFFFFF, 40), BorderBrush = U.B(0x007AFF), BorderThickness = new Thickness(One), AcceptsReturn = true, MinWidth = 60 * One, Padding = new Thickness(0) }; Canvas.SetLeft(t, at.X); Canvas.SetTop(t, at.Y - (old == null ? t.FontSize * .7 : 0)); System.Windows.Automation.AutomationProperties.SetName(t, "Text"); leaf.Ink.Children.Add(t); typing = t; Dispatcher.BeginInvoke((Action)(() => { t.Focus(); t.CaretIndex = t.Text.Length; }), System.Windows.Threading.DispatcherPriority.Input);
    }
    void Retype(TextBlock b) { leaf.Ink.Children.Remove(b); Mark_(null); Type(new Point(Left_(b), Top_(b)), b); }
    void Commit() { if (typing == null) return; var t = typing; typing = null; var c = t.Parent as Canvas; if (c != null) c.Children.Remove(t); if (t.Text.Trim() == "" || leaf == null) return; var b = new TextBlock { Text = t.Text, FontSize = t.FontSize, FontWeight = t.FontWeight, Foreground = t.Foreground, Tag = "type", TextWrapping = TextWrapping.Wrap }; Canvas.SetLeft(b, Left_(t) + One); Canvas.SetTop(b, Top_(t) + One); Put(b); }
    void Note_(Point at) { var t = K.Field("", "Note", double.NaN, true); Ask("Note", "", "Add", () => { if (t.Text.Trim() == "") return; var b = new Border { Background = U.B(0xFFE680), Padding = new Thickness(8 * One), MaxWidth = 200 * One, Child = new TextBlock { Text = t.Text.Trim(), FontSize = 12 * One, Foreground = Brushes.Black, TextWrapping = TextWrapping.Wrap } }; Canvas.SetLeft(b, at.X); Canvas.SetTop(b, at.Y); Put(b); Pick("text"); }, t); }
    void Mark_(FrameworkElement e) { picked = e; area = null; Shade(); }
    // What is chosen shows above the page and is never saved with it.
    void Shade()
    {
        over.Children.Clear(); double k = 1 / Now(); foreach (var w in chosen) { var r = new Rectangle { Width = w.At.Width + 2, Height = w.At.Height + 2, Fill = U.B(0x007AFF, 90) }; Canvas.SetLeft(r, w.At.X - 1); Canvas.SetTop(r, w.At.Y - 1); over.Children.Add(r); }
        Action<Rect> frame = b => { var r = new Rectangle { Width = Math.Max(1, b.Width), Height = Math.Max(1, b.Height), Stroke = U.B(0x007AFF), StrokeThickness = 1.4 * k, StrokeDashArray = new DoubleCollection { 4, 3 } }; Canvas.SetLeft(r, b.X); Canvas.SetTop(r, b.Y); over.Children.Add(r); foreach (var c in new[] { b.TopLeft, b.TopRight, b.BottomLeft, b.BottomRight }) { var o = new Ellipse { Width = 9 * k, Height = 9 * k, Fill = U.B(0x007AFF), Stroke = Brushes.White, StrokeThickness = k }; Canvas.SetLeft(o, c.X - 4.5 * k); Canvas.SetTop(o, c.Y - 4.5 * k); over.Children.Add(o); } }; if (picked != null) { picked.UpdateLayout(); frame(Box(picked)); } if (area != null) frame(area.Value);
    }
    void Restyle() { var b = picked as TextBlock; var s = picked as Shape; if (b != null) { b.Foreground = U.B(line); b.FontSize = size * One; b.FontWeight = bold ? FontWeights.Bold : FontWeights.Normal; } else if (s != null) { s.Stroke = U.B(line); s.StrokeThickness = wide * One; if (!double.IsNaN(s.Width)) s.Fill = fill == null ? Brushes.Transparent : U.B(fill.Value); } else return; Changed(); Shade(); }
    void Remove() { var e = picked; var l = leaf; if (e == null) return; l.Ink.Children.Remove(e); undo.Push(() => { l.Ink.Children.Add(e); Turn_(l); }); Mark_(null); Changed(); }
    void Crop() { var a = area; if (a == null || leaf == null) return; var r = Rect.Intersect(a.Value, new Rect(0, 0, leaf.Pic.PixelWidth, leaf.Pic.PixelHeight)); if (r.IsEmpty || r.Width < 2 || r.Height < 2) return; int t = leaf.Turn; bool h = leaf.FlipH, v = leaf.FlipV; leaf.Turn = 0; leaf.FlipH = leaf.FlipV = false; var f = Flat(leaf); leaf.Turn = t; leaf.FlipH = h; leaf.FlipV = v; BitmapSource c = new CroppedBitmap(f, new Int32Rect((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height)); if (t != 0 || h || v) { var g = new TransformGroup(); g.Children.Add(new ScaleTransform(h ? -1 : 1, v ? -1 : 1)); g.Children.Add(new RotateTransform(t)); c = new TransformedBitmap(c, g); } Pick("text"); Swap(new WriteableBitmap(c)); }

    // ---- Signatures: drawn once, kept, and used again ----
    ContextMenu SignMenu() { var m = new ContextMenu(); foreach (var r in Store.Read("signatures.txt")) { var d = Store.At(r, 0); Geometry g; try { g = Geometry.Parse(d); } catch (FormatException) { continue; } m.Items.Add(new MenuItem { Header = new System.Windows.Shapes.Path { Data = g, Stretch = Stretch.Uniform, Height = 34, MaxWidth = 150, StrokeThickness = 1.4, Stroke = U.B(IsLight ? 0x1D1D1Fu : 0xFFFFFFu) } }); ((MenuItem)m.Items[m.Items.Count - 1]).Click += (s, e) => Signed(d); } if (m.Items.Count > 0) { m.Items.Add(new Separator()); m.Items.Add(K.Item("Remove Signatures", () => Store.Write("signatures.txt", new string[0][]))); } m.Items.Add(K.Item("Create Signature\u2026", NewSign)); return m; }
    void NewSign() { var c = new InkCanvas { Width = 420, Height = 170, Background = Brushes.White }; c.DefaultDrawingAttributes.Width = c.DefaultDrawingAttributes.Height = 2.4; c.DefaultDrawingAttributes.FitToCurve = true; Ask("Create Signature", "Write your name with the mouse, touchpad or pen.", "Done", () => { if (c.Strokes.Count == 0) return; var d = Lines(c.Strokes); Store.Write("signatures.txt", Store.Read("signatures.txt").Concat(new[] { new[] { d } })); Signed(d); }, new Border { Child = c, CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Center }, "Cancel", null, 470); }
    static string Lines(System.Windows.Ink.StrokeCollection ss) { var b = ss.GetBounds(); var f = System.Globalization.CultureInfo.InvariantCulture; return string.Join("", ss.Select(s => "M" + string.Join("L", s.StylusPoints.Select(p => Math.Round(p.X - b.X, 1).ToString(f) + "," + Math.Round(p.Y - b.Y, 1).ToString(f))))); }
    void Signed(string d) { if (leaf == null || leaf.Pic == null) return; var g = Geometry.Parse(d); var b = g.Bounds; double w = 170 * One; var p = new System.Windows.Shapes.Path { Data = g, Stretch = Stretch.Fill, Width = w, Height = Math.Max(6, w * b.Height / Math.Max(1, b.Width)), Stroke = U.B(0x1D1D1F), StrokeThickness = 1.8 * One, StrokeLineJoin = PenLineJoin.Round, Fill = Brushes.Transparent }; Canvas.SetLeft(p, (leaf.Pic.PixelWidth - w) / 2); Canvas.SetTop(p, leaf.Pic.PixelHeight * .6); Put(p); Pick("text"); Mark_(p); }

    // ---- Text in the picture ----
    void Read(Action then) { var l = leaf; if (l == null || l.Pic == null) return; if (l.Words != null) { if (then != null) then(); return; } var p = l.Pic; U.Async(() => Pdf.Read(p), w => { l.Words = w; if (then != null) then(); }, e => { App.Log(e); l.Words = new List<Word>(); }); }
    void Choose(Point a, Point b)
    {
        if (leaf.Words == null || leaf.Words.Count == 0) return; Func<Point, int> near = p => { int best = 0; double d = double.MaxValue; for (int i = 0; i < leaf.Words.Count; i++) { var r = leaf.Words[i].At; double dx = Math.Max(0, Math.Max(r.Left - p.X, p.X - r.Right)), dy = Math.Max(0, Math.Max(r.Top - p.Y, p.Y - r.Bottom)); var v = dx + 3 * dy; if (v < d) { d = v; best = i; } } return best; }; int x = near(a), y = near(b); chosen.Clear(); chosen.AddRange(leaf.Words.Skip(Math.Min(x, y)).Take(Math.Abs(x - y) + 1)); Shade();
    }
    string Chosen() { return string.Join("\r\n", chosen.GroupBy(w => w.Line).Select(g => string.Join(" ", g.Select(w => w.Text)))); }
    void Highlight() { var g = new GeometryGroup { FillRule = FillRule.Nonzero }; foreach (var l in chosen.GroupBy(w => w.Line)) { var r = l.Select(w => w.At).Aggregate(Rect.Union); g.Children.Add(high == "highlight" ? new RectangleGeometry(r) : new RectangleGeometry(new Rect(r.X, high == "strike" ? r.Y + r.Height * .5 : r.Bottom, r.Width, 2 * One))); } if (g.Children.Count == 0) return; Put(new System.Windows.Shapes.Path { Data = g, Fill = U.B(mark, (byte)(high == "highlight" ? 105 : 255)) }); chosen.Clear(); Shade(); }
    void Find_()
    {
        var q = find.Text.Trim(); if (q == "" || leaf == null) return; int at = leaves.IndexOf(leaf); bool had = chosen.Count > 0; Action<int> look = null; look = n => { if (n > leaves.Count) { Tell("Not found", "\"" + q + "\" isn't in this document."); return; } int i = (at + n + (had && leaves.Count > 1 ? 1 : 0)) % leaves.Count; var l = leaves[i]; Action<List<Word>> check = w => { var hit = Hits(w, q); if (hit.Count == 0) { look(n + 1); return; } if (l != leaf) Turn_(l); chosen.Clear(); chosen.AddRange(hit); Shade(); }; if (l.Words != null) { check(l.Words); return; } var d = doc; U.Async(() => Pdf.Read(Need(l, d)), w => { l.Words = w; check(w); }, e => Tell("The text can't be read", e.Message)); }; look(0);
    }
    static List<Word> Hits(List<Word> w, string q) { var parts = q.Split(' '); var o = new List<Word>(); for (int i = 0; i + parts.Length <= w.Count; i++) if (parts.Select((p, k) => w[i + k].Text.IndexOf(p, StringComparison.CurrentCultureIgnoreCase) >= 0).All(x => x)) o.AddRange(w.Skip(i).Take(parts.Length)); return o; }

    // ---- Colour, size and background ----
    static byte[] Pixels(BitmapSource s, out int w, out int h) { var b = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); w = b.PixelWidth; h = b.PixelHeight; var p = new byte[w * h * 4]; b.CopyPixels(p, w * 4, 0); return p; }
    static BitmapSource Of(byte[] p, int w, int h) { var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, p, w * 4); b.Freeze(); return b; }
    // v: exposure, contrast, highlights, shadows, saturation, temperature, tint, sepia, sharpness; each -1..1.
    static BitmapSource Tune(BitmapSource s, double[] v)
    {
        int w, h; var p = Pixels(s, out w, out h); double ex = Math.Pow(2, v[0]), co = 1 + v[1] * .8, sa = 1 + v[4]; System.Threading.Tasks.Parallel.For(0, h, y => { for (int i = y * w * 4, e = i + w * 4; i < e; i += 4) { double b = p[i] / 255.0 * ex, g = p[i + 1] / 255.0 * ex, r = p[i + 2] / 255.0 * ex; r += v[5] * .12; b -= v[5] * .12; g -= v[6] * .1; double l = .3 * r + .59 * g + .11 * b, k = l > .5 ? v[2] * .35 * (l - .5) * 2 : v[3] * .35 * (1 - 2 * l) * Math.Min(1, l * 6); Func<double, double> f = c => (l + (c - l) * sa + k - .5) * co + .5; r = f(r); g = f(g); b = f(b); if (v[7] > 0) { double m = .3 * r + .59 * g + .11 * b; r += (m * 1.07 + .06 - r) * v[7]; g += (m * .95 - g) * v[7]; b += (m * .72 - b) * v[7]; } p[i] = By(b); p[i + 1] = By(g); p[i + 2] = By(r); } });
        if (v[8] > 0) { var o = (byte[])p.Clone(); double a = v[8]; System.Threading.Tasks.Parallel.For(1, h - 1, y => { for (int x = 1; x < w - 1; x++) for (int c = 0; c < 3; c++) { int i = (y * w + x) * 4 + c; p[i] = By((o[i] * (1 + 4 * a) - a * (o[i - 4] + o[i + 4] + o[i - w * 4] + o[i + w * 4])) / 255); } }); } return Of(p, w, h);
    }
    static byte By(double x) { return (byte)(x <= 0 ? 0 : x >= 1 ? 255 : x * 255 + .5); }
    void AdjustColor()
    {
        if (leaf == null || leaf.Pic == null) return; var l = leaf; var full = l.Pic; double k = Math.Min(1, 1100.0 / Math.Max(full.PixelWidth, full.PixelHeight)); BitmapSource little = k < 1 ? new WriteableBitmap(new TransformedBitmap(full, new ScaleTransform(k, k))) : full; if (!little.IsFrozen) little.Freeze(); var v = new double[9]; Action see = () => img.Source = Tune(little, v); var names = new[] { "Exposure", "Contrast", "Highlights", "Shadows", "Saturation", "Temperature", "Tint", "Sepia", "Sharpness" }; var p = new StackPanel(); for (int i = 0; i < 9; i++) { int n = i; p.Children.Add(U.SliderRow(names[i], i > 6 ? 0 : -1, 1, 0, x => { v[n] = x; see(); }, true)); }
        Ask("Adjust Color", "", "Apply", () => { if (v.All(x => x == 0)) return; U.Async(() => Tune(full, v), s => { if (leaf != l) return; int t = l.Turn; bool h = l.FlipH, z = l.FlipV; var kids = l.Ink.Children.Cast<UIElement>().ToList(); Swap(s); l.Turn = t; l.FlipH = h; l.FlipV = z; foreach (var c in kids) l.Ink.Children.Add(c); Draw(); }); }, p, "Cancel", () => Draw(), 400);
    }
    void AdjustSize()
    {
        if (leaf == null || leaf.Pic == null) return; var f = Shown(); var w = K.Field(f.PixelWidth.ToString(), "Width", 90); var h = K.Field(f.PixelHeight.ToString(), "Height", 90); bool busy = false; double k = (double)f.PixelHeight / f.PixelWidth; var keep = U.Switch(true, x => { }); Action<TextBox, TextBox, Func<double, double>> tie = (a, b, g) => a.TextChanged += (s, e) => { double x; if (busy || keep.IsChecked != true || !double.TryParse(a.Text, out x)) return; busy = true; b.Text = Math.Round(g(x)).ToString(); busy = false; }; tie(w, h, x => x * k); tie(h, w, x => x / k);
        Ask("Image Dimensions", "", "OK", () => { int a, b; if (!int.TryParse(w.Text, out a) || !int.TryParse(h.Text, out b) || a < 1 || b < 1 || a > 20000 || b > 20000 || (long)a * b > 120000000) { Tell("That size can't be used", "Give whole numbers from 1 to 20,000."); return; } if (a == f.PixelWidth && b == f.PixelHeight) return; Swap(new WriteableBitmap(new TransformedBitmap(f, new ScaleTransform((double)a / f.PixelWidth, (double)b / f.PixelHeight)))); }, U.Group(U.Row("Width (pixels)", w), U.Row("Height (pixels)", h), U.Row("Scale proportionally", keep)), "Cancel", null, 340);
    }
    // Clears the colour that touches the given places, as far as it is alike.
    static BitmapSource Wash(BitmapSource s, IEnumerable<int[]> starts, int near)
    {
        int w, h; var p = Pixels(s, out w, out h); var seen = new bool[w * h]; var q = new Queue<int>(); foreach (var a in starts) { int st = a[1] * w + a[0]; if (seen[st]) continue; int B = p[st * 4], G = p[st * 4 + 1], R = p[st * 4 + 2]; seen[st] = true; q.Enqueue(st); while (q.Count > 0) { int i = q.Dequeue(), x = i % w, y = i / w; p[i * 4 + 3] = 0; for (int d = 0; d < 4; d++) { int nx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = y + (d == 2 ? 1 : d == 3 ? -1 : 0); if (nx < 0 || ny < 0 || nx >= w || ny >= h) continue; int n = ny * w + nx; if (seen[n]) continue; if (Math.Abs(p[n * 4] - B) + Math.Abs(p[n * 4 + 1] - G) + Math.Abs(p[n * 4 + 2] - R) <= near) { seen[n] = true; q.Enqueue(n); } } } } return Of(p, w, h);
    }
    void Wipe(IEnumerable<int[]> at, int near) { var l = leaf; int t = l.Turn; bool h = l.FlipH, v = l.FlipV; var p = l.Pic; U.Async(() => Wash(p, at, near), s => { if (leaf != l) return; Swap(s); l.Turn = t; l.FlipH = h; l.FlipV = v; Draw(); }); }
    void Clear_(Point p) { Wipe(new[] { new[] { Math.Min(leaf.Pic.PixelWidth - 1, (int)Math.Max(0, p.X)), Math.Min(leaf.Pic.PixelHeight - 1, (int)Math.Max(0, p.Y)) } }, 60); }
    void NoBack() { if (leaf == null || leaf.Pic == null || doc != null) return; int w = leaf.Pic.PixelWidth - 1, h = leaf.Pic.PixelHeight - 1; Wipe(new[] { new[] { 0, 0 }, new[] { w, 0 }, new[] { 0, h }, new[] { w, h }, new[] { w / 2, 0 }, new[] { 0, h / 2 }, new[] { w, h / 2 } }, 70); }

    // ---- Menus, saving ----
    ContextMenu MoreMenu()
    {
        bool on = cur != null; return K.Menu(K.Item("Open\u2026", Open, "Ctrl+O"), K.Item("Save", () => Save(), "Ctrl+S", false, on), K.Item("Export\u2026", Export, "Ctrl+E", false, on), new Separator(), K.Item("Undo", Undo, "Ctrl+Z", false, undo.Count > 0), K.Item("Copy", Copy, "Ctrl+C", false, on), K.Item("Copy All Text", () => Read(() => { chosen.Clear(); chosen.AddRange(leaf.Words); Shade(); if (chosen.Count == 0) Tell("No text found", "There is no readable text in this picture."); else U.Try(() => Clipboard.SetText(Chosen())); }), null, false, on), new Separator(), K.Item("Rotate Left", () => Turn(-90), "Ctrl+L", false, on), K.Item("Rotate Right", () => Turn(90), "Ctrl+R", false, on), K.Item("Flip Horizontal", () => Flip(true), null, false, on), K.Item("Flip Vertical", () => Flip(false), null, false, on), K.Item("Crop to Selection", Crop, "Ctrl+K", false, area != null), new Separator(), K.Item("Adjust Color\u2026", AdjustColor, null, false, on), K.Item("Adjust Size\u2026", AdjustSize, null, false, on), K.Item("Zoom to Fit", () => Zoom(0), "Ctrl+9", false, on), K.Item("Use Dark Appearance for PDF", () => { Reg.Set(DarkKey, "pdfDark", Reg.Int(DarkKey, "pdfDark", 0) == 0 ? 1 : 0); Draw(); }, null, Reg.Int(DarkKey, "pdfDark", 0) != 0, doc != null && !IsLight), K.Item("Slideshow", Slides, null, false, on && doc == null), new Separator(), K.Item("Set as Wallpaper", Wall, null, false, on && doc == null), K.Item("Move to Bin", Bin, "Del", false, on));
    }
    ContextMenu ShareMenu() { bool on = cur != null; return K.Menu(K.Item("Copy", Copy, null, false, on), K.Item("Print\u2026", Print, "Ctrl+P", false, on), K.Item("Export as PDF\u2026", () => { var d = new Microsoft.Win32.SaveFileDialog { FileName = Path.GetFileNameWithoutExtension(cur), Filter = "PDF|*.pdf" }; if (d.ShowDialog(this) == true) U.Try(() => Pdf.Write(d.FileName, leaves.Select(Flat))); }, null, false, on), K.Item("Show in Finder", () => U.Open("explorer.exe", "/select,\"" + cur + "\""), null, false, on)); }
    void Undo() { Commit(); if (undo.Count > 0) { undo.Pop()(); if (undo.Count == 0) dirty = false; Draw(); } }
    void Print() { if (leaf == null) return; var d = new PrintDialog(); if (d.ShowDialog() != true) return; U.Try(() => { foreach (var l in leaves) { var i = new Image { Source = Flat(l), Stretch = Stretch.Uniform, Width = d.PrintableAreaWidth, Height = d.PrintableAreaHeight }; i.Measure(new Size(i.Width, i.Height)); i.Arrange(new Rect(0, 0, i.Width, i.Height)); d.PrintVisual(i, Path.GetFileName(cur)); } }); }
    void Inspect()
    {
        if (cur == null || leaf == null || leaf.Pic == null) return; var f = new FileInfo(cur); if (!f.Exists) return; var a = new List<string> { "File name", f.Name, "Document type", doc != null ? "PDF document" : f.Extension.TrimStart('.').ToUpperInvariant() + " image", "File size", global::Win.Size(f.Length), "Created", f.CreationTime.ToString("g", K.Loc), "Modified", f.LastWriteTime.ToString("g", K.Loc) }; if (doc != null) a.AddRange(new[] { "Pages", leaves.Count.ToString() }); else a.AddRange(new[] { "Image size", leaf.Pic.PixelWidth + " \u00D7 " + leaf.Pic.PixelHeight + " pixels", "Image DPI", Math.Round(leaf.Pic.DpiX) + " pixels/inch", "Color depth", leaf.Pic.Format.BitsPerPixel + " bits", "Location", Path.GetDirectoryName(cur) }); Ask("Inspector", "", "OK", () => { }, X.Info(a.ToArray()), null, null, 420);
    }
    bool Save()
    {
        Commit(); if (cur == null) return false; if (doc != null) { var n = Files.Fresh(Path.GetDirectoryName(cur), Path.GetFileNameWithoutExtension(cur) + " (Edited)", ".pdf"); try { Pdf.Write(n, leaves.Select(Flat)); dirty = false; Head(); Tell("Saved as a copy", Path.GetFileName(n)); return true; } catch (Exception e) { Tell("The PDF can't be saved", e.Message); return false; } }
        var x = Path.GetExtension(cur).ToLowerInvariant(); if (!new[] { ".png", ".jpg", ".jpeg", ".bmp", ".tif", ".tiff" }.Contains(x)) return Export_(); if (x != ".png" && x[1] != 't' && leaf.Pic.Format == PixelFormats.Bgra32 && Clear(leaf.Pic)) return Export_();
        try { var t = cur + ".tmp" + x; Files.Save(Flat(leaf), t); File.Replace(t, cur, null); dirty = false; small.Remove(cur); Head(); return true; } catch (Exception e) { Tell("The picture can't be saved", e.Message); return false; }
    }
    static bool Clear(BitmapSource s) { int w, h; var p = Pixels(s, out w, out h); for (int i = 3; i < p.Length; i += 4) if (p[i] < 250) return true; return false; }
    void Export() { Export_(); }
    bool Export_()
    {
        if (leaf == null) return false; var d = new Microsoft.Win32.SaveFileDialog { FileName = Path.GetFileNameWithoutExtension(cur), Filter = "PNG|*.png|JPEG|*.jpg|TIFF|*.tiff|BMP|*.bmp|PDF|*.pdf", InitialDirectory = Path.GetDirectoryName(cur) }; if (d.ShowDialog(this) != true) return false;
        try { if (d.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) Pdf.Write(d.FileName, leaves.Select(Flat)); else Files.Save(Shown(), d.FileName); dirty = false; Head(); return true; } catch (Exception e) { Tell("It can't be exported", e.Message); return false; }
    }
    void Copy() { if (leaf == null || leaf.Pic == null) return; U.Try(() => { if (chosen.Count > 0) Clipboard.SetText(Chosen()); else if (area != null) { var a = Rect.Intersect(area.Value, new Rect(0, 0, img.Width, img.Height)); int t = leaf.Turn; leaf.Turn = 0; var f = Flat(leaf); leaf.Turn = t; Clipboard.SetImage(new CroppedBitmap(f, new Int32Rect((int)a.X, (int)a.Y, Math.Max(1, (int)a.Width), Math.Max(1, (int)a.Height)))); } else Clipboard.SetImage(Shown()); }); }
    void Wall() { if (cur != null) U.Try(() => global::Win.Ok(global::Win.SystemParametersInfoW(0x14, 0, cur, 3))); }
    void Bin()
    {
        if (cur == null) return; var f = cur; int i = files.IndexOf(f); Ask("Move \"" + Path.GetFileName(f) + "\" to the Bin?", "You can bring it back from the Bin.", "Move to Bin", () => { try { doc = null; Files.Bin(f); files.Remove(f); dirty = false; if (files.Count > 0) Load(files[Math.Max(0, Math.Min(i, files.Count - 1))]); else { cur = null; leaf = null; leaves.Clear(); side.ItemsSource = null; Head(); Nothing(); } } catch (Exception e) { Tell("It can't be moved to the Bin", e.Message); } });
    }
    void Keys_(object s, KeyEventArgs e)
    {
        bool c = Keyboard.Modifiers == ModifierKeys.Control, writing = Keyboard.FocusedElement is TextBox; Action a = null; if (c && e.Key == Key.S) a = () => Save(); else if (c && e.Key == Key.O) a = Open; else if (c && e.Key == Key.F) a = searchOpen; else if (writing) { if (e.Key == Key.Escape) { if (typing != null) Commit(); } return; }
        int i = doc != null ? leaves.IndexOf(leaf) : files.IndexOf(cur), n = doc != null ? leaves.Count : files.Count; Action<int> to = k => { if (doc != null) Turn_(leaves[k]); else Leave(() => Load2(files[k])); };
        if (a != null) { } else if (c && e.Key == Key.E) a = Export; else if (c && e.Key == Key.C) a = Copy; else if (c && e.Key == Key.Z) a = Undo; else if (c && e.Key == Key.K) a = Crop; else if (c && e.Key == Key.P) a = Print; else if (c && e.Key == Key.I) a = Inspect; else if (c && e.Key == Key.L) a = () => Turn(-90); else if (c && e.Key == Key.R) a = () => Turn(90); else if (c && e.Key == Key.A) a = () => Read(() => { chosen.Clear(); chosen.AddRange(leaf.Words); Shade(); }); else if (Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift) && e.Key == Key.A) a = () => Marks(marks.Visibility != Visibility.Visible);
        else if (c && (e.Key == Key.OemPlus || e.Key == Key.Add)) a = () => Zoom(Now() * 1.25); else if (c && (e.Key == Key.OemMinus || e.Key == Key.Subtract)) a = () => Zoom(Now() / 1.25); else if (c && e.Key == Key.D0) a = () => Zoom(1); else if (c && e.Key == Key.D9) a = () => Zoom(0);
        else if (!c && (e.Key == Key.Right || e.Key == Key.Down || e.Key == Key.PageDown) && i >= 0 && i + 1 < n) a = () => to(i + 1); else if (!c && (e.Key == Key.Left || e.Key == Key.Up || e.Key == Key.PageUp) && i > 0) a = () => to(i - 1); else if (e.Key == Key.Delete || e.Key == Key.Back) { if (picked != null) a = Remove; else if (e.Key == Key.Delete && doc == null) a = Bin; } else if (e.Key == Key.Escape) a = () => { chosen.Clear(); Mark_(null); Pick("text"); };
        if (a != null) { a(); e.Handled = true; }
    }
    void Load2(string f) { if (!Show(f)) return; quiet = true; side.SelectedItem = f; side.ScrollIntoView(f); quiet = false; }

    public void Check(string dir)
    {
        var tmp = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "macam-prev-" + Guid.NewGuid().ToString("N"))).FullName; var px = new byte[900 * 600 * 4]; for (int i = 0; i < px.Length; i += 4) { int x = i / 4 % 900, y = i / 3600; px[i] = (byte)(x * 255 / 900); px[i + 1] = 140; px[i + 2] = (byte)(255 - y / 4); px[i + 3] = 255; }
        var src = BitmapSource.Create(900, 600, 96, 96, PixelFormats.Bgra32, null, px, 3600); Files.Save(src, tmp + "\\a.png"); Files.Save(src, tmp + "\\b.jpg"); Load(tmp + "\\a.png"); K.Must(files.Count == 2, "folder"); Turn(90); K.Must(Shown().PixelWidth == 600, "rotate"); Undo(); K.Must(Shown().PixelWidth == 900 && !dirty, "undo");
        Marks(true); Put(Shape_("arrow", new Point(120, 420), new Point(330, 250))); fill = 0xFFFFFF; Put(Shape_("bubble", new Point(480, 90), new Point(760, 260))); fill = null; Type(new Point(520, 150), null); typing.Text = "Halo dunia"; Commit(); Signed("M0,20L20,0L30,25L50,5L60,22L90,10"); K.Must(leaf.Ink.Children.Count == 4, "markup"); App.Shot(dir + "/preview.png"); var flat = Shown(); K.Must(flat.PixelWidth == 900 && leaf.Ink.Children.Count == 4, "flat");
        var one = new Polyline { Points = new PointCollection(Enumerable.Range(0, 60).Select(i => new Point(200 + 80 * Math.Cos(i / 9.4), 200 + 50 * Math.Sin(i / 9.4)))) }; K.Must(Tidy(one) is Ellipse, "sketch"); area = new Rect(100, 100, 300, 200); Crop(); K.Must(leaf.Pic.PixelWidth == 300 && leaf.Ink.Children.Count == 0, "crop"); Undo(); K.Must(leaf.Pic.PixelWidth == 900 && leaf.Ink.Children.Count == 4, "crop undone"); K.Must(Save() && Files.Load(tmp + "\\a.png").PixelWidth == 900, "save");
        var page = new DrawingVisual(); using (var d = page.RenderOpen()) { d.DrawRectangle(Brushes.White, null, new Rect(0, 0, 1000, 1400)); d.DrawText(new FormattedText("Laporan Kelas\nNilai rata-rata sembilan puluh", K.En, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 52, Brushes.Black), new Point(90, 120)); } var rt = new RenderTargetBitmap(1000, 1400, 96, 96, PixelFormats.Pbgra32); rt.Render(page); Pdf.Write(tmp + "\\c.pdf", new BitmapSource[] { rt, src, rt }); Load(tmp + "\\c.pdf"); K.Must(leaves.Count == 3 && leaf.Pic.PixelWidth >= 1000, "pdf " + leaves.Count + " " + leaf.Pic.PixelWidth); leaf.Words = Pdf.Read(leaf.Pic); if (leaf.Words.Count == 0) Console.WriteLine("no text recognition on this computer"); else { var hit = Hits(leaf.Words, "laporan"); K.Must(hit.Count == 1, "find text"); chosen.AddRange(hit); Highlight(); }
        App.Shot(dir + "/preview-pdf.png"); K.Must(Save() && File.Exists(tmp + "\\c (Edited).pdf") && Pdf.Open(tmp + "\\c (Edited).pdf").PageCount == 3, "pdf copy"); Dismiss(); Sheet(); K.Must(sheet.Children.Count == leaves.Count, "contact sheet"); App.Shot(dir + "/preview-sheet.png"); Inked(false); K.Must(view.Content == stage, "back to the page"); Load(tmp + "\\b.jpg"); AdjustColor(); App.Shot(dir + "/preview-adjust.png"); Dismiss(); K.Must(!Clear(leaf.Pic) && Clear(Wash(leaf.Pic, new[] { new[] { 0, 0 } }, 60)), "alpha"); var t = System.Diagnostics.Stopwatch.StartNew(); Tune(leaf.Pic, new[] { .3, .2, 0, 0, .4, .1, 0, 0, .3 }); K.Must(t.ElapsedMilliseconds < 900, "tune slow " + t.ElapsedMilliseconds); Theme(true); App.Shot(dir + "/preview-light.png"); leaf = null; img.Source = null; try { Directory.Delete(tmp, true); } catch (IOException) { }
    }
}
