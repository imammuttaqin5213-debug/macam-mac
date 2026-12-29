// Freeform: boards without edges, with drawing, text, shapes, sticky notes, tables, files and lines between them. Each board is a .xaml file of its own.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using IOPath = System.IO.Path;
using Path = System.Windows.Shapes.Path;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Freeform")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { U.SideTone = 0xEDEDED; return App.Run(a, "Freeform", x => { var w = new BoardWin(); App.Win = w; return w; }, dir => ((BoardWin)App.Win).Check(dir)); }
}

// What a board has besides its drawing. Gone: when it was deleted.
class Meta { public string File, Folder = "", Scenes = ""; public bool Fav, Grid; public DateTime? Gone; public string Paper = ""; }

class BoardWin : MacWin
{
    const uint Cyan = 0x00B8DE;
    static readonly string[] Views = { "All Boards", "Recents", "Shared", "Favorites", "Recently Deleted" };
    // Name=outline in a square of 100.
    static readonly string[] Shapes_ = {
        "Rectangle=M0,0H100V100H0Z", "Rounded Rectangle=M14,0H86A14,14,0,0,1,100,14V86A14,14,0,0,1,86,100H14A14,14,0,0,1,0,86V14A14,14,0,0,1,14,0Z", "Oval=M50,0A50,50,0,1,1,50,100A50,50,0,1,1,50,0Z", "Triangle=M50,0L100,100H0Z", "Right Triangle=M0,0L100,100H0Z",
        "Diamond=M50,0L100,50L50,100L0,50Z", "Pentagon=M50,0L100,38L81,100H19L0,38Z", "Hexagon=M25,4H75L100,50L75,96H25L0,50Z", "Star=M50,0L62,36L100,36L69,58L81,95L50,72L19,95L31,58L0,36L38,36Z", "Heart=M50,95C10,62,0,45,0,28C0,10,14,2,26,2C37,2,45,8,50,17C55,8,63,2,74,2C86,2,100,10,100,28C100,45,90,62,50,95Z",
        "Arrow=M0,32H58V8L100,50L58,92V68H0Z", "Double Arrow=M0,50L28,12V34H72V12L100,50L72,88V66H28V88Z", "Speech Bubble=M12,0H88A12,12,0,0,1,100,12V62A12,12,0,0,1,88,74H46L22,100V74H12A12,12,0,0,1,0,62V12A12,12,0,0,1,12,0Z", "Cloud=M26,88C10,88,0,78,0,64C0,52,8,43,19,41C20,24,33,12,50,12C64,12,75,20,80,33C92,34,100,46,100,60C100,76,90,88,75,88Z", "Cross=M35,0H65V35H100V65H65V100H35V65H0V35H35Z",
        "Line=M0,100L100,0", "Curve=M0,100C30,100,20,0,100,0", "Arch=M0,100A50,100,0,0,1,100,100Z", "Ring=M50,0A50,50,0,1,1,50,100A50,50,0,1,1,50,0ZM50,24A26,26,0,1,0,50,76A26,26,0,1,0,50,24Z", "Parallelogram=M25,0H100L75,100H0Z" };
    static readonly uint[] Tones = { 0x000000, 0x8E8E93, 0xFFFFFF, 0x007AFF, 0x34C759, 0xFFCC00, 0xFF9500, 0xFF3B30, 0xFF2D55, 0xAF52DE, 0x00C7BE, 0xA2845E }, Papers = { 0xFFE16C, 0xFFC48A, 0xFFB3C7, 0xD9B8FF, 0xA9DCFF, 0xB2F0C0, 0xE5E5EA };

    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly Grid lead = new Grid { Margin = new Thickness(12, 9, 12, 4), Height = 34 }, page = new Grid(); readonly TextBox find = new TextBox();
    readonly List<Meta> metas = new List<Meta>(); readonly List<string[]> folders = new List<string[]>();   // id, name, id of the folder it is in
    readonly InkCanvas ink = new InkCanvas { Background = Brushes.White, Width = 4000, Height = 3000, ClipToBounds = false }; readonly ScrollViewer view = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false };
    readonly ScaleTransform zoom = new ScaleTransform(1, 1); readonly System.Windows.Threading.DispatcherTimer save; readonly Grid board = new Grid(); readonly TextBlock percent = U.T("100%", 12); readonly Border fmt = new Border { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Visibility = Visibility.Collapsed }, pens = new Border { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 14), Visibility = Visibility.Collapsed };
    string where = "All Boards", cur, tool = "pen"; bool asList, quiet, links = true, snap, wasOff; Color pen = Colors.Black; double wide = 3; int scene = -1; readonly List<string> past = new List<string>(), next = new List<string>(); string last; Point? pan; Point panAt; List<UIElement> chosen = new List<UIElement>();
    string Dir { get { var d = IOPath.Combine(Store.Dir, "Freeform"); Directory.CreateDirectory(d); return d; } }
    string Media { get { var d = IOPath.Combine(Dir, "Media"); Directory.CreateDirectory(d); return d; } }

    public BoardWin() : base("Freeform", "freeform.png", 1100, 740, 220)
    {
        App.Win = this; MinWidth = 860; save = X.Later(Save, 800);
        foreach (var r in Store.Read("freeform.txt")) if (r[0] == "folder") folders.Add(new[] { Store.At(r, 1), Store.At(r, 2), Store.At(r, 3) }); else metas.Add(new Meta { File = Store.At(r, 1), Folder = Store.At(r, 2), Fav = Store.At(r, 3) == "1", Gone = Store.D(Store.At(r, 4)), Scenes = Store.At(r, 5), Grid = Store.At(r, 6) == "1", Paper = Store.At(r, 7) });
        foreach (var m in metas.Where(m => m.Gone != null && m.Gone < DateTime.Now.AddDays(-30)).ToList()) Erase(m);
        if (!Directory.GetFiles(Dir, "*.xaml").Any() && !App.Testing) File.WriteAllText(IOPath.Combine(Dir, "Untitled.xaml"), XamlWriter.Save(new InkCanvas()));
        LeftSide.Children.Add(side); side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (!quiet && i != null) { where = (string)i.Tag; Browse(); } };
        nf = Tool("M1.5,3.5A1,1,0,0,1,2.5,2.5H5.6L7,4H13.5A1,1,0,0,1,14.5,5V8M1.5,3.5V12A1,1,0,0,0,2.5,13H8.5M1.5,6H14.5M12,9.5V14.5M9.5,12H14.5", "New folder", () => NewFolder("")); var tg = Caps(nf, Tool(SideSign, "Show or hide the sidebar", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg);
        var right = new DockPanel(); DockPanel.SetDock(lead, Side.Top); Panel.SetZIndex(lead, 2); right.Children.Add(lead); right.Children.Add(page); RightSide.Children.Add(right); find.TextChanged += (s, e) => { if (cur == null) Cards(); }; MakeBoard();
        PreviewKeyDown += Keys_; Closing += (s, e) => { if (cur != null) { save.Stop(); if (!App.Testing) { Save(); Thumb(); } } }; Browse();
    }
    void WriteMeta() { Store.Write("freeform.txt", folders.Select(f => new[] { "folder", f[0], f[1], f[2] }).Concat(metas.Select(m => new[] { "board", m.File, m.Folder, m.Fav ? "1" : "", Store.D(m.Gone), m.Scenes, m.Grid ? "1" : "", m.Paper })).Concat(new[] { new[] { "folder-end" } }.Where(x => false))); }
    Meta Of(string f) { var n = IOPath.GetFileName(f); var m = metas.FirstOrDefault(x => x.File.Equals(n, StringComparison.OrdinalIgnoreCase)); if (m == null) metas.Add(m = new Meta { File = n }); return m; }
    static string Name_(string f) { return IOPath.GetFileNameWithoutExtension(f); }

    // ---- All the boards ----
    bool In(Meta m, string v) { if (v == "Recently Deleted") return m.Gone != null; if (m.Gone != null) return false; if (v == "All Boards" || v == "Recents") return true; if (v == "Favorites") return m.Fav; if (v == "Shared") return false; return m.Folder == v; }
    List<string> Boards(string v) { var q = Directory.GetFiles(Dir, "*.xaml").Where(f => In(Of(f), v)).OrderByDescending(File.GetLastWriteTime); return (v == "Recents" ? q.Take(12) : q).ToList(); }
    void Sides()
    {
        quiet = true; side.Items.Clear(); side.Items.Add(SideHead("Boards")); string[] sg = { "boards", "clock", "people", "heart", "trash" }; uint[] hu = { 0x32ADE6, 0xFF9500, 0x007AFF, 0xFF3B30, 0x8E8E93 };
        for (int i = 0; i < 5; i++) Add(U.Dot(sg[i], hu[i]), Views[i], Views[i], Boards(Views[i]).Count, 0); if (folders.Count > 0) side.Items.Add(SideHead("Folders")); Action<string, int> sub = null; sub = (p, deep) => { foreach (var f in folders.Where(f => f[2] == p).OrderBy(f => f[1])) { var x = f; var it = Add(U.Icon(0xE8B7, 16, "Text2"), f[1], f[0], Boards(f[0]).Count, deep * 16); it.ContextMenu = K.Menu(K.Item("New Folder Inside…", () => NewFolder(x[0])), K.Item("Rename…", () => Rename(x)), K.Item("Delete Folder", () => { foreach (var m in metas.Where(m => m.Folder == x[0])) m.Folder = ""; foreach (var g in folders.Where(g => g[2] == x[0])) g[2] = x[2]; folders.Remove(x); if (where == x[0]) where = Views[0]; WriteMeta(); Browse(); })); it.AllowDrop = true; it.Drop += (s, e) => { var b = e.Data.GetData("board") as string; if (b != null) { Of(b).Folder = x[0]; WriteMeta(); Browse(); } }; if (deep < 6) sub(f[0], deep + 1); } }; sub("", 0); quiet = false;
    }
    ListBoxItem Add(FrameworkElement icon, string name, string tag, int n, double indent)
    {
        var d = new DockPanel { Margin = new Thickness(indent, 0, 0, 0) }; icon.Width = 20; icon.Margin = new Thickness(0, 0, 8, 0); d.Children.Add(icon); var c = U.T(n.ToString(), 12, false, "Text2"); DockPanel.SetDock(c, Side.Right); d.Children.Add(c); d.Children.Add(U.T(name));
        var i = new ListBoxItem { Content = d, Tag = tag, Height = 30, HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(i, name); side.Items.Add(i); if (tag == where) side.SelectedItem = i; return i;
    }
    void NewFolder(string inside) { var t = K.Field("New Folder", "Name"); Ask("New Folder", "", "Create", () => { var n = t.Text.Trim(); if (n == "") return; folders.Add(new[] { Store.Id(), n, inside }); WriteMeta(); Sides(); }, t); t.SelectAll(); }
    void Rename(string[] f) { var t = K.Field(f[1], "Name"); Ask("Rename Folder", "", "Rename", () => { if (t.Text.Trim() == "") return; f[1] = t.Text.Trim(); WriteMeta(); Browse(); }, t); }
    Button nf; Border bar; readonly Border cards = new Border(); readonly TextBlock count = U.T("", 13, false, "Text2");
    void Browse()
    {
        if (cur != null) { save.Stop(); Save(); Thumb(); cur = null; ink.EditingMode = InkCanvasEditingMode.None; if (SideOff && !wasOff) ToggleSide(lead); nf.Visibility = Visibility.Visible; } Title = "Freeform"; Sides(); lead.Children.Clear(); page.Children.Clear();
        var r = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; Button g = Tool(0xF0E2, "As cards", () => { asList = false; Browse(); }, 14), l = Tool(0xE8FD, "As a list", () => { asList = true; Browse(); }, 14); (asList ? l : g).Content = Lit((FrameworkElement)(asList ? l : g).Content); r.Children.Add(Caps(Tool(ComposeSign, "New board (Ctrl+N)", New))); var two = Caps(g, l); two.Margin = new Thickness(10, 0, 10, 0); r.Children.Add(two);
        if (bar == null) { bar = SearchBox(find, true); bar.Width = 230; } r.Children.Add(Free(bar)); lead.Children.Add(r);
        var top = new StackPanel { Margin = new Thickness(28, 6, 28, 14) }; var fo = folders.FirstOrDefault(f => f[0] == where); var h = U.T(fo == null ? where : fo[1], 27, true); h.Foreground = U.B(Cyan); top.Children.Add(h); top.Children.Add(Free(count)); var d = new DockPanel(); DockPanel.SetDock(top, Side.Top); d.Children.Add(top); d.Children.Add(Free(cards)); page.Children.Add(d); Cards();
    }
    // Takes the sign out of its button first: an element has one parent.
    static T Free<T>(T e) where T : FrameworkElement { var p = e.Parent as Panel; if (p != null) p.Children.Remove(e); return e; }
    static FrameworkElement Lit(FrameworkElement c) { var had = c.Parent as ContentControl; if (had != null) had.Content = null; c.HorizontalAlignment = HorizontalAlignment.Center; return U.Dyn(new Border { CornerRadius = new CornerRadius(12), Width = 30, Height = 24, Child = c }, Border.BackgroundProperty, "Track"); }
    const string ComposeSign = "M13.5,8.5V12.5A1.5,1.5,0,0,1,12,14H4A1.5,1.5,0,0,1,2.5,12.5V4.5A1.5,1.5,0,0,1,4,3H8M6.5,9.8L7,7.6L12.9,1.7L14.4,3.2L8.6,9.1Z";
    void Cards()
    {
        var q = find.Text.Trim(); var bs = Boards(where).Where(b => q == "" || Name_(b).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList(); count.Text = bs.Count + (bs.Count == 1 ? " board" : " boards");
        if (bs.Count == 0) { cards.Child = X.Empty(where == "Shared" ? "No Shared Boards\nBoards on this PC stay on this PC. Use Share in a board to send a picture of it." : q != "" ? "No Results" : "No Boards"); return; }
        Panel w = asList ? (Panel)new StackPanel() : new WrapPanel(); w.Margin = new Thickness(asList ? 28 : 18, 0, 18, 20); foreach (var b in bs) w.Children.Add(asList ? Line_(b) : Card(b)); cards.Child = X.Scroll(w);
    }
    string ThumbOf(string f) { return IOPath.Combine(Media, Name_(f) + ".thumb.png"); }
    static string Said(DateTime t) { return K.Day(t) + ", " + K.Time(t); }
    FrameworkElement Pic(string f) { var t = ThumbOf(f); try { if (File.Exists(t)) return new Image { Source = Files.Load(t), Stretch = Stretch.Uniform, Margin = new Thickness(8) }; } catch (Exception e) { App.Log(e); } return new Border(); }
    FrameworkElement Heart(Meta m) { var h = U.Icon(m.Fav ? 0xEB52 : 0xEB51, 12); if (m.Fav) ((TextBlock)h).Foreground = U.B(0xFF3B30); var b = K.Bare(new Border { Background = Brushes.Transparent, Padding = new Thickness(8), Child = h }, m.Fav ? "Remove from favorites" : "Add to favorites", () => { m.Fav = !m.Fav; WriteMeta(); Browse(); }); return b; }
    FrameworkElement Card(string f)
    {
        var m = Of(f); var p = new StackPanel(); var pic = U.Dyn(new Border { Height = 112, CornerRadius = new CornerRadius(10, 10, 0, 0), Background = Brushes.White }, Border.BorderBrushProperty, "Line"); var pg = new Grid(); pg.Children.Add(Pic(f)); var h = Heart(m); h.HorizontalAlignment = HorizontalAlignment.Left; h.VerticalAlignment = VerticalAlignment.Bottom; h.Opacity = m.Fav ? 1 : 0; pg.Children.Add(h); pic.Child = pg; p.Children.Add(pic);
        var t = new StackPanel { Margin = new Thickness(10, 8, 10, 12), MinHeight = 48 }; t.Children.Add(U.T(Name_(f), 13, true)); t.Children.Add(U.T(Said(File.GetLastWriteTime(f)), 11, false, "Text2")); var fo = folders.FirstOrDefault(x => x[0] == m.Folder); if (fo != null) { var fl = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 0, 0) }; var ic = U.Icon(0xE8B7, 11); ic.Margin = new Thickness(0, 0, 4, 0); fl.Children.Add(ic); fl.Children.Add(U.T(fo[1], 11, false, "Text2")); t.Children.Add(fl); } p.Children.Add(t);
        var b = K.Bare(U.Dyn(U.Dyn(new Border { Width = 200, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1), Margin = new Thickness(10, 8, 10, 14), Child = p }, Border.BackgroundProperty, "Card"), Border.BorderBrushProperty, "Line"), Name_(f), () => { if (m.Gone == null) Open(f); else Recover(f); });
        b.MouseEnter += (s, e) => h.Opacity = 1; b.MouseLeave += (s, e) => h.Opacity = m.Fav ? 1 : 0; b.ContextMenu = BoardMenu(f); Drags(b, f); return b;
    }
    static void Drags(FrameworkElement b, string f) { var from = new Point(); b.PreviewMouseLeftButtonDown += (s, e) => from = e.GetPosition(b); b.PreviewMouseMove += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed && (e.GetPosition(b) - from).Length > 10) DragDrop.DoDragDrop(b, new DataObject("board", f), DragDropEffects.Move); }; }
    FrameworkElement Line_(string f)
    {
        var m = Of(f); var d = new DockPanel { Margin = new Thickness(0, 6, 10, 6) }; var t = U.Dyn(new Border { Width = 64, Height = 40, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Background = Brushes.White, Margin = new Thickness(0, 0, 12, 0), Child = Pic(f) }, Border.BorderBrushProperty, "Line"); ((FrameworkElement)t.Child).Margin = new Thickness(2); d.Children.Add(t); var h = Heart(m); DockPanel.SetDock(h, Side.Right); d.Children.Add(h); var when = U.T(Said(File.GetLastWriteTime(f)), 12, false, "Text2"); DockPanel.SetDock(when, Side.Right); d.Children.Add(when); d.Children.Add(U.T(Name_(f), 13, true));
        var b = K.Bare(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 0, 1), Background = Brushes.Transparent, Child = d }, Border.BorderBrushProperty, "Line"), Name_(f), () => { if (m.Gone == null) Open(f); else Recover(f); }); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.ContextMenu = BoardMenu(f); Drags(b, f); return b;
    }
    ContextMenu BoardMenu(string f)
    {
        var m = Of(f); if (m.Gone != null) return K.Menu(K.Item("Recover", () => { m.Gone = null; WriteMeta(); Browse(); }), K.Item("Delete Immediately…", () => Ask("Delete \"" + Name_(f) + "\"?", "You can't undo this action.", "Delete", () => { Erase(m); WriteMeta(); Browse(); })));
        var mv = new MenuItem { Header = "Move to" }; mv.Items.Add(K.Item("No Folder", () => { m.Folder = ""; WriteMeta(); Browse(); }, null, m.Folder == "")); foreach (var x in folders) { var y = x; mv.Items.Add(K.Item(y[1], () => { m.Folder = y[0]; WriteMeta(); Browse(); }, null, m.Folder == y[0])); }
        return K.Menu(K.Item("Open", () => Open(f)), K.Item(m.Fav ? "Unfavorite" : "Favorite", () => { m.Fav = !m.Fav; WriteMeta(); Browse(); }), K.Item("Rename…", () => RenameBoard(f)), K.Item("Duplicate", () => { var to = Files.Fresh(Dir, Name_(f) + " copy", ".xaml"); File.Copy(f, to); if (File.Exists(ThumbOf(f))) File.Copy(ThumbOf(f), ThumbOf(to), true); Of(to).Folder = m.Folder; WriteMeta(); Browse(); }), mv, new Separator(), K.Item("Delete", () => { m.Gone = DateTime.Now; WriteMeta(); Browse(); }));
    }
    void Recover(string f) { Ask("\"" + Name_(f) + "\" is in Recently Deleted", "Recover it to open it. After 30 days it is deleted for good.", "Recover", () => { Of(f).Gone = null; WriteMeta(); Open(f); }); }
    void Erase(Meta m) { metas.Remove(m); var f = IOPath.Combine(Dir, m.File); if (File.Exists(f)) File.Delete(f); if (File.Exists(ThumbOf(f))) File.Delete(ThumbOf(f)); }
    void RenameBoard(string f)
    {
        var t = K.Field(Name_(f), "Name"); Ask("Rename Board", "", "Rename", () =>
        {
            var n = string.Concat(t.Text.Trim().Split(IOPath.GetInvalidFileNameChars())); if (n == "" || n == Name_(f)) return; var to = IOPath.Combine(Dir, n + ".xaml"); if (File.Exists(to) && !n.Equals(Name_(f), StringComparison.OrdinalIgnoreCase)) { Tell("That name is taken", "Choose another name."); return; }
            var m = Of(f); if (cur == f) { save.Stop(); Save(); } File.Move(f, to); if (File.Exists(ThumbOf(f))) { File.Delete(ThumbOf(to)); File.Move(ThumbOf(f), ThumbOf(to)); } m.File = IOPath.GetFileName(to); WriteMeta(); if (cur == f) { cur = to; BoardBar(); } else Browse();
        }, t); t.SelectAll();
    }
    void New() { var f = Files.Fresh(Dir, "Untitled", ".xaml"); File.WriteAllText(f, XamlWriter.Save(new InkCanvas())); if (folders.Any(x => x[0] == where)) Of(f).Folder = where; WriteMeta(); Open(f); }

    // ---- One board ----
    void MakeBoard()
    {
        ink.LayoutTransform = zoom; Frame_(); ink.UseCustomCursor = false; view.Content = ink; board.Children.Add(view); board.Children.Add(fmt); board.Children.Add(pens); ink.PreferredPasteFormats = new[] { InkCanvasClipboardFormat.InkSerializedFormat, InkCanvasClipboardFormat.Xaml };
        percent.Width = 38; percent.TextAlignment = TextAlignment.Center; var pc = K.Bare(percent, "Zoom", () => { }); pc.Click += (s, e) => { var m = new ContextMenu(); foreach (var z in new[] { 25, 50, 75, 100, 150, 200, 400 }) { int v = z; m.Items.Add(K.Item(v + "%", () => Zoom(v / 100.0), null, Math.Abs(zoom.ScaleX - v / 100.0) < .01)); } m.Items.Add(new Separator()); m.Items.Add(K.Item("Zoom to Fit", Fit, "Ctrl+0")); m.Items.Add(K.Item("Zoom to Selection", () => { if (chosen.Count > 0) Fit(ink.GetSelectionBounds()); }, null, false, chosen.Count > 0)); K.Drop(pc, m); };
        Button st = null; st = Tool("M2,3H14V13H2ZM8,5L8.9,7L11,7.2L9.4,8.6L9.9,10.8L8,9.7L6.1,10.8L6.6,8.6L5,7.2L7.1,7Z", "Scenes", () => K.Drop(st, Scenes_())); var zc = Caps(Tool(0xE738, "Zoom out (Ctrl+-)", () => Zoom(zoom.ScaleX / 1.25), 11), pc, Tool(0xE710, "Zoom in (Ctrl++)", () => Zoom(zoom.ScaleX * 1.25), 11), st); zc.HorizontalAlignment = HorizontalAlignment.Left; zc.VerticalAlignment = VerticalAlignment.Bottom; zc.Margin = new Thickness(14, 0, 0, 14); board.Children.Add(zc);
        Button ln = null, gr = null; ln = Tool("M4,9.5A2,2,0,1,0,4,13.5A2,2,0,1,0,4,9.5ZM12,9.5A2,2,0,1,0,12,13.5A2,2,0,1,0,12,9.5ZM8,2.5A2,2,0,1,0,8,6.5A2,2,0,1,0,8,2.5ZM4,9.5C4,7,5,5.5,6.2,5M12,9.5C12,7,11,5.5,9.8,5", "Connector lines", () => { links = !links; ln.Opacity = links ? 1 : .4; Bar(); }); gr = Tool("M2.5,2.5H13.5V13.5H2.5Z", "Grid and guides", () => K.Drop(gr, K.Menu(K.Item("Show Grid", () => { var m = Of(cur); m.Grid = !m.Grid; WriteMeta(); Paper(); }, null, cur != null && Of(cur).Grid), K.Item("Snap to Grid", () => snap = !snap, null, snap)))); Button tn = null; tn = Tool(0xE790, "Board color", () => { if (cur != null) K.Drop(tn, TintMenu()); }, 14); Perfect.On(ink); var lc = Caps(ln, gr, tn); lc.HorizontalAlignment = HorizontalAlignment.Right; lc.VerticalAlignment = VerticalAlignment.Bottom; lc.Margin = new Thickness(0, 0, 14, 14); board.Children.Add(lc);
        ink.StrokeCollected += (s, e) => Changed(); ink.StrokeErased += (s, e) => Changed(); ink.SelectionChanged += (s, e) => { chosen = ink.GetSelectedElements().ToList(); Bar(); }; ink.SelectionMoving += (s, e) => { fmt.Visibility = Visibility.Collapsed; if (snap) { var r = e.NewRectangle; r.X = Math.Round(r.X / 20) * 20; r.Y = Math.Round(r.Y / 20) * 20; e.NewRectangle = r; } }; ink.SelectionMoved += (s, e) => { Lines(); Changed(); Bar(); }; ink.SelectionResizing += (s, e) => fmt.Visibility = Visibility.Collapsed; ink.SelectionResized += (s, e) => { Lines(); Changed(); Bar(); };
        view.PreviewMouseWheel += (s, e) => { if (Keyboard.Modifiers == ModifierKeys.Control) Zoom(zoom.ScaleX * (e.Delta > 0 ? 1.1 : 1 / 1.1), e.GetPosition(view)); else if (Keyboard.Modifiers == ModifierKeys.Shift) view.ScrollToHorizontalOffset(view.HorizontalOffset - e.Delta); else view.ScrollToVerticalOffset(view.VerticalOffset - e.Delta); e.Handled = true; }; view.ScrollChanged += (s, e) => { if (fmt.Visibility == Visibility.Visible) PlaceBar(); };
        // The middle button, or the space bar with the left one, moves the board.
        view.PreviewMouseDown += (s, e) =>
        {
            if (e.ChangedButton == MouseButton.Middle || e.ChangedButton == MouseButton.Left && Keyboard.IsKeyDown(Key.Space) && !(Keyboard.FocusedElement is TextBox)) { pan = e.GetPosition(view); panAt = new Point(view.HorizontalOffset, view.VerticalOffset); view.CaptureMouse(); e.Handled = true; return; }
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2 && ink.EditingMode == InkCanvasEditingMode.Select) { var at = Under(e.GetPosition(ink)); var f = at == null ? null : FileOf(at); if (f != null) { U.Open(f); e.Handled = true; return; } var t = at == null ? null : Boxes(at).OrderBy(b => { var p = e.GetPosition(b); return p.X >= 0 && p.Y >= 0 && p.X <= b.ActualWidth && p.Y <= b.ActualHeight ? 0 : 1; }).FirstOrDefault(); if (t != null) { Type_(t); e.Handled = true; } else if (at == null) { Put(Text(""), e.GetPosition(ink)); e.Handled = true; } }
            else if (e.ChangedButton == MouseButton.Left && ink.EditingMode == InkCanvasEditingMode.None && !(e.OriginalSource is TextBox) && Within(e.OriginalSource as DependencyObject) == null) Select();
        };
        view.PreviewMouseMove += (s, e) => { if (pan != null) { var p = e.GetPosition(view); view.ScrollToHorizontalOffset(panAt.X + pan.Value.X - p.X); view.ScrollToVerticalOffset(panAt.Y + pan.Value.Y - p.Y); } }; view.PreviewMouseUp += (s, e) => { if (pan != null) { pan = null; view.ReleaseMouseCapture(); e.Handled = true; } };
        view.PreviewMouseRightButtonUp += (s, e) => { var at = Under(e.GetPosition(ink)); if (at != null && !chosen.Contains(at)) { Select(); ink.Select(new[] { at }); } var m = at == null && chosen.Count == 0 ? BoardRight(e.GetPosition(ink)) : ItemMenu(); m.IsOpen = true; e.Handled = true; };
        ink.AllowDrop = true; ink.Drop += (s, e) => { var fs = e.Data.GetData(DataFormats.FileDrop) as string[]; if (fs != null) { var at = e.GetPosition(ink); foreach (var f in fs.Where(File.Exists)) { Attach(f, at); at.Offset(30, 30); } e.Handled = true; } };
    }
    // The frame round what is selected: thin and blue like Freeform's, in place of the hatched one of WPF. It has no public setting, so a WPF without these fields keeps its own.
    void Frame_()
    {
        var all = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic; var pr = typeof(InkCanvas).GetProperty("SelectionAdorner", all); var ad = pr == null ? null : pr.GetValue(ink, null); if (ad == null) return; Action<string, object> set = (n, v) => { var f = ad.GetType().GetField(n, all); if (f != null) f.SetValue(ad, v); };
        var blue = U.B(0x0088FF); var line = new Pen(blue, 1.5); line.Freeze(); var none = new Pen(Brushes.Transparent, 1); none.Freeze(); set("_adornerBorderPen", line); set("_adornerPenBrush", line); set("_adornerFillBrush", Brushes.White); set("_hatchPen", none);
    }
    static TextBox Within(DependencyObject o) { while (o != null) { var t = o as TextBox; if (t != null) return t; o = o is Visual ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o); } return null; }
    UIElement Under(Point p) { for (int i = ink.Children.Count - 1; i >= 0; i--) { var c = (FrameworkElement)ink.Children[i]; if (Kind(c) != "link" && BoundsOf(c).Contains(p)) return c; } return null; }
    static Rect BoundsOf(FrameworkElement c) { double x = InkCanvas.GetLeft(c), y = InkCanvas.GetTop(c); return new Rect(double.IsNaN(x) ? 0 : x, double.IsNaN(y) ? 0 : y, c.ActualWidth > 0 ? c.ActualWidth : double.IsNaN(c.Width) ? 100 : c.Width, c.ActualHeight > 0 ? c.ActualHeight : double.IsNaN(c.Height) ? 40 : c.Height); }
    void Type_(TextBox t) { ink.EditingMode = InkCanvasEditingMode.None; fmt.Visibility = Visibility.Collapsed; t.IsHitTestVisible = true; t.Focusable = true; t.Focus(); t.SelectAll(); }
    void Select() { Keyboard.ClearFocus(); ink.EditingMode = InkCanvasEditingMode.Select; pens.Visibility = Visibility.Collapsed; }
    void BoardBar()
    {
        lead.Children.Clear(); Title = Name_(cur) + " - Freeform"; var l = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        l.Children.Add(Caps(Tool(0xE76B, "Back to the boards", Browse, 12))); var n = U.T(Name_(cur), 14, true); n.MaxWidth = 170; n.Margin = new Thickness(12, 0, 0, 0); l.Children.Add(K.Bare(n, "Rename " + Name_(cur), () => RenameBoard(cur))); lead.Children.Add(l);
        Button sh = null, stk = null, tb = null; var mid = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; stk = Tool("M4,5.5H12A1.5,1.5,0,0,1,13.5,7V12.5A1.5,1.5,0,0,1,12,14H4A1.5,1.5,0,0,1,2.5,12.5V7A1.5,1.5,0,0,1,4,5.5ZM4,3.5H12M5.5,1.5H10.5", "Pictures of this board", () => K.Drop(stk, Stock())); var c0 = Caps(stk); c0.Margin = new Thickness(0, 0, 10, 0); mid.Children.Add(c0);
        sh = Tool("M10.5,5.5V3A1,1,0,0,0,9.5,2H3A1,1,0,0,0,2,3V9.5A1,1,0,0,0,3,10.5H5.5M9.5,5.5A4.2,4.2,0,1,0,9.5,13.9A4.2,4.2,0,1,0,9.5,5.5Z", "Insert a shape", () => ShapesPop(sh)); tb = Tool(0xE8D2, "", () => { });
        mid.Children.Add(Caps(Tool("M8,1.6A6.4,6.4,0,1,0,8,14.4A6.4,6.4,0,1,0,8,1.6ZM5.2,12.6L7.2,6.2L8,4.4L8.8,6.2L10.8,12.6M6.4,9.6H9.6", "Draw (P)", () => { if (pens.Visibility == Visibility.Visible) Select(); else Draw(); }), Tool("M2,5V3H4.5M7,3H9M11.5,3H14V5M14,7.5V8.5M14,11V13H11.5M9,13H7M4.5,13H2V11M2,8.5V7.5M5.6,10.6L8,5.2L10.4,10.6M6.4,8.8H9.6", "Text (T)", () => Put(Text(""))), sh, Tool("M3,2.5H13V13.5H3ZM3,4.6H13M5,7.2H11M5,9.6H11M5,12H8.5", "Sticky note (N)", () => Put(Note(""))), Tool(TableSign, "Table", () => Put(Table(4, 4))), Tool(0xE723, "Attach a file", Pick, 15))); lead.Children.Add(mid);
        Button ex = null; ex = Tool(ShareSign, "Share", () => K.Drop(ex, ShareMenu())); lead.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { Caps(ex, Tool(ComposeSign, "New board (Ctrl+N)", New)) } });
    }
    void Open(string f)
    {
        if (cur != null && cur != f) { save.Stop(); Save(); Thumb(); } if (cur == null) { wasOff = SideOff; nf.Visibility = Visibility.Collapsed; if (!SideOff) ToggleSide(lead); }
        cur = f; past.Clear(); next.Clear(); scene = -1; page.Children.Clear(); page.Children.Add(board); BoardBar(); string x = null; try { x = File.ReadAllText(f); Show_(x); } catch (Exception e) { App.Log(e); cur = null; Browse(); Tell("The board can't be opened", e.Message); return; } last = x; Paper(); Select(); Dispatcher.BeginInvoke((Action)(() => { if (cur == f) { Lines(); Fit(); } }), System.Windows.Threading.DispatcherPriority.Loaded);
    }
    void Show_(string xaml)
    {
        if (xaml.Contains("clr-namespace") || xaml.Contains("DataProvider")) throw new InvalidDataException("It holds something a board never has.");   // Such a file could start programs.
        var old = (InkCanvas)XamlReader.Parse(xaml); ink.Select(new UIElement[0]); ink.Children.Clear(); ink.Strokes = old.Strokes.Clone(); double w = 4000, h = 3000;
        foreach (var c in old.Children.OfType<FrameworkElement>().ToList()) { old.Children.Remove(c); Hook(c); ink.Children.Add(c); var r = BoundsOf(c); w = Math.Max(w, r.Right + 1500); h = Math.Max(h, r.Bottom + 1200); } ink.Width = w; ink.Height = h; Dress(Dim); ink.UpdateLayout();
    }
    // On a dark board black ink and text without a fill of its own show in white, as on a Mac; files and pictures keep black.
    static readonly Color Chalk = U.C(0xFEFEFE);
    protected override void Themed() { if (cur == null) return; Dress(Dim); Paper(); if (ink.EditingMode == InkCanvasEditingMode.Ink) Draw(); }
    void Dress(bool dark)
    {
        Color a = dark ? Colors.Black : Chalk, b = dark ? Chalk : Colors.Black; Func<Brush, bool> isA = x => x is SolidColorBrush && ((SolidColorBrush)x).Color == a; bool was = quiet; quiet = true;
        foreach (var s in ink.Strokes) { var c = s.DrawingAttributes.Color; if (c.R == a.R && c.G == a.G && c.B == a.B) s.DrawingAttributes.Color = Color.FromArgb(c.A, b.R, b.G, b.B); }
        foreach (UIElement e in ink.Children)
        {
            var l = e as Path; if (l != null && Kind(l) == "link") { l.Stroke = l.Fill = new SolidColorBrush(dark ? Chalk : U.C(0x3A3A3C)); continue; }
            var g = e as Grid; var p = g != null && g.Children.Count > 0 ? g.Children[0] as Path : null; if (p != null && isA(p.Stroke)) p.Stroke = new SolidColorBrush(b);
            foreach (var t in Boxes(e)) if (isA(t.Foreground) && !(dark && (p != null && p.Fill != null || Filled(t)))) t.Foreground = t.CaretBrush = new SolidColorBrush(b);
        }
        quiet = was;
    }
    static bool Filled(FrameworkElement e)
    {
        for (; e != null && !(e is InkCanvas); e = e.Parent as FrameworkElement) { var c = e is Border ? ((Border)e).Background : e is Panel ? ((Panel)e).Background : e is TextBox ? ((TextBox)e).Background : null; if (c != null && !(c is SolidColorBrush && ((SolidColorBrush)c).Color.A == 0)) return true; }
        return false;
    }
    // Saves through XamlWriter: strokes and the items with their places.
    void Save() { if (cur == null) return; var had = ink.Background; ink.Background = Brushes.White; Dress(false); var x = XamlWriter.Save(ink); ink.Background = had; Dress(Dim); if (x == last && File.Exists(cur)) return; var t = cur + ".tmp"; File.WriteAllText(t, x); if (File.Exists(cur)) File.Replace(t, cur, null); else File.Move(t, cur); if (last != null) { past.Add(last); if (past.Count > 40) past.RemoveAt(0); next.Clear(); } last = x; }
    void Changed() { X.Again(save); }
    void Undo(List<string> from, List<string> to) { save.Stop(); Save(); if (from.Count == 0) return; var x = from[from.Count - 1]; from.RemoveAt(from.Count - 1); to.Add(last); Show_(x); Lines(); last = x; File.WriteAllText(cur, x); }
    void Hook(UIElement c) { foreach (var t in Boxes(c)) { var b = t; b.TextChanged += (s, e) => Changed(); b.LostKeyboardFocus += (s, e) => { if (ink.EditingMode == InkCanvasEditingMode.None && pens.Visibility != Visibility.Visible && !(e.NewFocus is TextBox)) ink.EditingMode = InkCanvasEditingMode.Select; }; } }
    static IEnumerable<TextBox> Boxes(UIElement e) { var t = e as TextBox; if (t != null) return new[] { t }; var b = e as Border; if (b != null) return b.Child == null ? new TextBox[0] : Boxes(b.Child); var p = e as Panel; return p == null ? new TextBox[0] : p.Children.Cast<UIElement>().SelectMany(Boxes); }
    Rect Content_() { Rect r = ink.Strokes.Count > 0 ? ink.Strokes.GetBounds() : Rect.Empty; foreach (FrameworkElement c in ink.Children) if (Kind(c) != "link") r.Union(BoundsOf(c)); return r; }
    void Thumb()
    {
        try { var b = Picture_(420); if (b == null) { if (File.Exists(ThumbOf(cur))) File.Delete(ThumbOf(cur)); } else Files.Save(b, ThumbOf(cur)); } catch (Exception e) { App.Log(e); }
    }
    BitmapSource Picture_(double width)
    {
        var r = Content_(); if (r.IsEmpty || r.Width < 1) return null; r.Inflate(24, 24); ink.Select(new UIElement[0]); var had = ink.Background; ink.Background = Brushes.White; Dress(false); double k = Math.Min(3, width / r.Width); var v = new DrawingVisual(); ink.UpdateLayout();
        using (var c = v.RenderOpen()) { c.DrawRectangle(Brushes.White, null, new Rect(0, 0, r.Width * k, r.Height * k)); c.DrawRectangle(new VisualBrush(ink) { Viewbox = r, ViewboxUnits = BrushMappingMode.Absolute, Stretch = Stretch.Fill }, null, new Rect(0, 0, r.Width * k, r.Height * k)); }
        var b = new RenderTargetBitmap(Math.Max(1, (int)(r.Width * k)), Math.Max(1, (int)(r.Height * k)), 96, 96, PixelFormats.Pbgra32); b.Render(v); ink.Background = had; Dress(Dim); b.Freeze(); return b;
    }
    // The color of the board: automatic follows Light and Dark. Ink that would vanish on it turns white or black.
    static readonly string[] Boards_ = { "Automatic=", "White=FFFFFF", "Black=1E1E1E", "Cream=FBF3E0", "Yellow=FFF3B8", "Pink=FFE1E8", "Purple=EDE2FF", "Blue=DDEEFF", "Green=DFF5E3", "Midnight=17233C", "Forest=17301F", "Plum=33183A" };
    SolidColorBrush Page_() { uint v; var m = cur == null ? "" : Of(cur).Paper; return U.B(uint.TryParse(m, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v) ? v : IsLight ? 0xFFFFFFu : 0x1E1E1Eu); }
    bool Dim { get { var c = Page_().Color; return .299 * c.R + .587 * c.G + .114 * c.B < 110; } }
    void Tint_(string hex) { Of(cur).Paper = hex; WriteMeta(); Dress(Dim); Paper(); if (ink.EditingMode == InkCanvasEditingMode.Ink) Draw(); }
    ContextMenu TintMenu() { return K.Menu(Boards_.Select(x => { var n = x.Split('='); var i = K.Item(n[0], () => Tint_(n[1]), null, Of(cur).Paper == n[1]); if (n[1] != "") i.Icon = new Ellipse { Width = 13, Height = 13, Fill = U.B(Convert.ToUInt32(n[1], 16)), Stroke = U.B(0x808080, 120), StrokeThickness = 1 }; return (object)i; }).ToArray()); }
    void Paper()
    {
        var page = Page_(); lead.Background = Of(cur).Paper == "" ? null : page; if (!Of(cur).Grid) { ink.Background = page; return; } var g = new GeometryDrawing(U.B(Dim ? 0x4A4A4Du : 0xC9C9CEu), null, new EllipseGeometry(new Point(10, 10), 1, 1)); var d = new DrawingGroup(); d.Children.Add(new GeometryDrawing(page, null, new RectangleGeometry(new Rect(0, 0, 20, 20)))); d.Children.Add(g); ink.Background = new DrawingBrush(d) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 20, 20), ViewportUnits = BrushMappingMode.Absolute };
    }
    void Zoom(double z, Point? at = null)
    {
        z = Math.Max(.1, Math.Min(4, z)); var p = at ?? new Point(view.ViewportWidth / 2, view.ViewportHeight / 2); double x = (view.HorizontalOffset + p.X) / zoom.ScaleX, y = (view.VerticalOffset + p.Y) / zoom.ScaleY; zoom.ScaleX = zoom.ScaleY = z; percent.Text = Math.Round(z * 100) + "%"; view.UpdateLayout(); view.ScrollToHorizontalOffset(x * z - p.X); view.ScrollToVerticalOffset(y * z - p.Y); if (fmt.Visibility == Visibility.Visible) PlaceBar();
    }
    void Fit() { var r = Content_(); if (r.IsEmpty) { Zoom(1); view.ScrollToHorizontalOffset(0); view.ScrollToVerticalOffset(0); } else Fit(r); }
    void Fit(Rect r) { view.UpdateLayout(); if (view.ViewportWidth < 10) return; Zoom(Math.Max(.1, Math.Min(1, Math.Min(view.ViewportWidth / (r.Width + 80), view.ViewportHeight / (r.Height + 120))))); view.UpdateLayout(); view.ScrollToHorizontalOffset((r.X + r.Width / 2) * zoom.ScaleX - view.ViewportWidth / 2); view.ScrollToVerticalOffset((r.Y + r.Height / 2) * zoom.ScaleY - view.ViewportHeight / 2); }

    // Scenes: places on the board to go back to, one after the other.
    ContextMenu Scenes_()
    {
        var m = Of(cur); var all = m.Scenes == "" ? new List<string>() : m.Scenes.Split('|').ToList(); Action<int> go = i => { scene = i; var v = all[i].Split(',').Select(X.Num).ToArray(); Zoom(v[2]); view.UpdateLayout(); view.ScrollToHorizontalOffset(v[0]); view.ScrollToVerticalOffset(v[1]); }; Action keep = () => { m.Scenes = string.Join("|", all); WriteMeta(); };
        var c = K.Menu(K.Item("Add Scene", () => { all.Add(string.Join(",", new[] { view.HorizontalOffset, view.VerticalOffset, zoom.ScaleX }.Select(v => v.ToString("0.###", CultureInfo.InvariantCulture)))); keep(); }), K.Item("Next Scene", () => go((scene + 1) % all.Count), "Ctrl+Right", false, all.Count > 0), K.Item("Previous Scene", () => go((scene + all.Count - 1 + (scene < 0 ? 1 : 0)) % all.Count), "Ctrl+Left", false, all.Count > 0)); if (all.Count > 0) c.Items.Add(new Separator()); for (int i = 0; i < all.Count; i++) { int j = i; c.Items.Add(K.Item("Scene " + (i + 1), () => go(j), null, j == scene)); } if (all.Count > 0) { c.Items.Add(new Separator()); c.Items.Add(K.Item("Delete All Scenes", () => { all.Clear(); scene = -1; keep(); })); } return c;
    }

    // ---- What can be put on a board. The Tag says what it is: kind, id, and file or "a>b" for a line ----
    static string Part(UIElement e, int i) { var f = e as FrameworkElement; var s = f == null ? null : f.Tag as string; var p = s == null ? new string[0] : s.Split('|'); return i < p.Length ? p[i] : ""; }
    static string Kind(UIElement e) { return Part(e, 0); }
    static string IdOf(UIElement e) { var id = Part(e, 1); if (id == "") { id = Store.Id(); var f = (FrameworkElement)e; f.Tag = (Kind(e) == "" ? "item" : Kind(e)) + "|" + id + "|" + Part(e, 2); } return id; }
    string FileOf(UIElement e) { if (Kind(e) != "file") return null; var f = IOPath.Combine(Media, Part(e, 2)); return File.Exists(f) ? f : null; }
    static TextBox Box(string t, double size, Brush fg) { return new TextBox { Text = t, FontSize = size, Foreground = fg, Background = Brushes.Transparent, BorderThickness = new Thickness(0), AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, CaretBrush = fg, FontFamily = new FontFamily("Segoe UI") }; }
    static FrameworkElement Note(string t) { var b = Box(t, 17, Brushes.Black); b.TextAlignment = TextAlignment.Center; b.VerticalContentAlignment = VerticalAlignment.Center; return new Border { Tag = "note|" + Store.Id(), Width = 180, Height = 180, Background = new SolidColorBrush(U.C(0xFFE16C)), Padding = new Thickness(12), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 3, Direction = 270, Opacity = .22 }, Child = b }; }
    static FrameworkElement Text(string t) { var b = Box(t, 24, Brushes.Black); b.Tag = "text|" + Store.Id(); b.MinWidth = 120; b.Width = 260; return b; }
    static FrameworkElement Shape_(string name, double w = 160, double h = 140)
    {
        var geo = Shapes_.First(s => s.StartsWith(name + "=")).Substring(name.Length + 1); bool open = !geo.EndsWith("Z"); var g = new Grid { Tag = "shape|" + Store.Id(), Width = w, Height = h, Background = Brushes.Transparent }; g.Children.Add(new Path { Data = Geometry.Parse(geo), Stretch = Stretch.Fill, Fill = open ? null : new SolidColorBrush(U.C(0x34AADC)), Stroke = open ? new SolidColorBrush(Colors.Black) : null, StrokeThickness = open ? 3 : 0, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round });
        if (!open) { var t = Box("", 18, Brushes.White); t.TextAlignment = TextAlignment.Center; t.VerticalContentAlignment = VerticalAlignment.Center; t.Margin = new Thickness(w * .14, h * .1, w * .14, h * .1); g.Children.Add(t); } return g;
    }
    static FrameworkElement Table(int rows, int cols)
    {
        var g = new Grid(); for (int c = 0; c < cols; c++) g.ColumnDefinitions.Add(new ColumnDefinition()); for (int r = 0; r < rows; r++) g.RowDefinitions.Add(new RowDefinition()); for (int r = 0; r < rows; r++) for (int c = 0; c < cols; c++) g.Children.Add(Cell(r, c)); return new Border { Tag = "table|" + Store.Id(), Width = cols * 110, Height = rows * 38, Background = new SolidColorBrush(Colors.White), BorderBrush = new SolidColorBrush(U.C(0xB5B5BA)), BorderThickness = new Thickness(1, 1, 0, 0), Child = g };
    }
    static UIElement Cell(int r, int c) { var t = Box("", 14, Brushes.Black); t.VerticalContentAlignment = VerticalAlignment.Center; t.Padding = new Thickness(5, 2, 5, 2); if (r == 0) t.FontWeight = FontWeights.SemiBold; var b = new Border { BorderBrush = new SolidColorBrush(U.C(0xB5B5BA)), BorderThickness = new Thickness(0, 0, 1, 1), Child = t }; if (r == 0) b.Background = new SolidColorBrush(U.C(0xEDEDF0)); Grid.SetRow(b, r); Grid.SetColumn(b, c); return b; }
    void Grow_(Border t, bool row, int by) { var g = (Grid)t.Child; int R = g.RowDefinitions.Count, C = g.ColumnDefinitions.Count; if (by < 0 && (row ? R : C) < 2) return; if (row) { t.Height *= (double)(R + by) / R; if (by > 0) { g.RowDefinitions.Add(new RowDefinition()); for (int c = 0; c < C; c++) { var x = Cell(R, c); Hook(x); g.Children.Add(x); } } else { foreach (var x in g.Children.Cast<UIElement>().Where(x => Grid.GetRow(x) == R - 1).ToList()) g.Children.Remove(x); g.RowDefinitions.RemoveAt(R - 1); } } else { t.Width *= (double)(C + by) / C; if (by > 0) { g.ColumnDefinitions.Add(new ColumnDefinition()); for (int r = 0; r < R; r++) { var x = Cell(r, C); Hook(x); g.Children.Add(x); } } else { foreach (var x in g.Children.Cast<UIElement>().Where(x => Grid.GetColumn(x) == C - 1).ToList()) g.Children.Remove(x); g.ColumnDefinitions.RemoveAt(C - 1); } } Changed(); }
    void Put(UIElement e, Point? where_ = null)
    {
        Select(); var f = (FrameworkElement)e; var p = where_ ?? new Point((view.HorizontalOffset + view.ViewportWidth / 2) / zoom.ScaleX - (double.IsNaN(f.Width) ? 100 : f.Width) / 2, (view.VerticalOffset + view.ViewportHeight / 2) / zoom.ScaleY - (double.IsNaN(f.Height) ? 30 : f.Height) / 2); while (ink.Children.OfType<FrameworkElement>().Any(c => Math.Abs(InkCanvas.GetLeft(c) - p.X) < 4 && Math.Abs(InkCanvas.GetTop(c) - p.Y) < 4)) p.Offset(24, 24);
        InkCanvas.SetLeft(e, Math.Max(0, p.X)); InkCanvas.SetTop(e, Math.Max(0, p.Y)); Hook(e); ink.Children.Add(e); Dress(Dim); ink.UpdateLayout(); var t = Boxes(e).FirstOrDefault(); if (Kind(e) == "text" && t != null) Type_(t); else ink.Select(new[] { e }); Changed();
    }
    void Pick() { var d = new Microsoft.Win32.OpenFileDialog { Filter = "All files|*.*|Pictures|" + string.Join(";", Files.Images.Select(x => "*" + x)), Multiselect = true }; if (d.ShowDialog(this) != true) return; foreach (var f in d.FileNames) Attach(f, null); }
    // The board keeps its own copy, so it stays whole when the file moves.
    void Attach(string f, Point? at)
    {
        try
        {
            if (new FileInfo(f).Length > 500L * 1000 * 1000) { Tell("The file is too big", "A board takes files up to 500 MB."); return; } var to = Files.Fresh(Media, IOPath.GetFileNameWithoutExtension(f), IOPath.GetExtension(f)); File.Copy(f, to); FrameworkElement e;
            if (Files.Is(f, Files.Images)) { var b = Files.Load(to, 1600); double k = Math.Min(1, 420.0 / Math.Max(b.Width, 1)); e = new Image { Tag = "picture|" + Store.Id(), Source = b, Width = b.Width * k, Height = b.Height * k, Stretch = Stretch.Fill }; }
            else { var p = new StackPanel(); var pic = global::Win.Thumb(to, 160); if (pic != null) { var tf = to + ".thumb.png"; Files.Save(pic, tf); p.Children.Add(new Image { Source = Files.Load(tf), Height = 96, Margin = new Thickness(0, 4, 0, 8) }); } p.Children.Add(new TextBlock { Text = IOPath.GetFileName(f), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black, TextTrimming = TextTrimming.CharacterEllipsis, TextAlignment = TextAlignment.Center }); p.Children.Add(new TextBlock { Text = global::Win.Size(new FileInfo(to).Length), FontSize = 11, Foreground = new SolidColorBrush(U.C(0x7B7B80)), TextAlignment = TextAlignment.Center }); e = new Border { Tag = "file|" + Store.Id() + "|" + IOPath.GetFileName(to), Width = 190, Height = 170, CornerRadius = new CornerRadius(12), Background = new SolidColorBrush(U.C(0xF2F2F5)), Padding = new Thickness(10), Child = p }; }
            Put(e, at);
        }
        catch (Exception e) { App.Log(e); Tell("The file can't be added", e.Message); }
    }
    ContextMenu Stock()
    {
        var m = new ContextMenu(); var fs = Files.Find(Media, Files.Images, false, 200).Where(f => !f.EndsWith(".thumb.png")).Take(12).ToList(); foreach (var f in fs) { var x = f; m.Items.Add(K.Item(IOPath.GetFileName(f), () => Attach(x, null))); } if (fs.Count == 0) m.Items.Add(K.Item("No Pictures Yet", () => { }, null, false, false)); m.Items.Add(new Separator()); m.Items.Add(K.Item("Choose a Picture…", Pick)); return m;
    }
    void ShapesPop(FrameworkElement at)
    {
        var g = new UniformGrid { Columns = 5, Margin = new Thickness(8) }; var pop = new Popup { PlacementTarget = at, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true }; foreach (var s in Shapes_) { var n = s.Split('=')[0]; var d = s.Substring(n.Length + 1); var p = new Path { Data = Geometry.Parse(d), Stretch = Stretch.Uniform, Width = 28, Height = 26, HorizontalAlignment = HorizontalAlignment.Center }; if (d.EndsWith("Z")) p.SetResourceReference(Shape.FillProperty, "Text"); else { p.SetResourceReference(Shape.StrokeProperty, "Text"); p.StrokeThickness = 2; } var b = K.Bare(new Border { Width = 46, Height = 42, Background = Brushes.Transparent, Child = p }, n, () => { pop.IsOpen = false; Put(Shape_(n)); }); b.ToolTip = n; g.Children.Add(b); }
        pop.Child = U.Dyn(U.Dyn(new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Margin = new Thickness(0, 6, 0, 0), Child = g }, Border.BackgroundProperty, "Menu"), Border.BorderBrushProperty, "Edge"); pop.IsOpen = true;
    }

    // ---- Lines that stay on what they join ----
    void Join()
    {
        var two = chosen.Where(c => Kind(c) != "link").Take(2).ToList(); if (two.Count == 0) return; if (two.Count == 1) { var r = BoundsOf((FrameworkElement)two[0]); var twin = Kind(two[0]) == "note" ? Note("") : Shape_("Rounded Rectangle", 160, 100); InkCanvas.SetLeft(twin, r.Right + 120); InkCanvas.SetTop(twin, r.Y); Hook(twin); ink.Children.Add(twin); ink.UpdateLayout(); two.Add(twin); }
        ink.Children.Insert(0, new Path { Tag = "link|" + Store.Id() + "|" + IdOf(two[0]) + ">" + IdOf(two[1]), Stroke = new SolidColorBrush(U.C(0x3A3A3C)), Fill = new SolidColorBrush(U.C(0x3A3A3C)), StrokeThickness = 2.5, StrokeLineJoin = PenLineJoin.Round, IsHitTestVisible = false }); Dress(Dim); Lines(); ink.Select(new[] { two[1] }); Changed();
    }
    void Lines()
    {
        foreach (var l in ink.Children.OfType<Path>().Where(l => Kind(l) == "link").ToList())
        {
            var p = Part(l, 2).Split('>'); var a = ink.Children.OfType<FrameworkElement>().FirstOrDefault(c => Part(c, 1) == p[0]); var b = ink.Children.OfType<FrameworkElement>().FirstOrDefault(c => p.Length > 1 && Part(c, 1) == p[1]); if (a == null || b == null) { ink.Children.Remove(l); continue; }
            Rect x = BoundsOf(a), y = BoundsOf(b); Point c1 = new Point(x.X + x.Width / 2, x.Y + x.Height / 2), c2 = new Point(y.X + y.Width / 2, y.Y + y.Height / 2); bool side_ = Math.Abs(c2.X - c1.X) > Math.Abs(c2.Y - c1.Y); double s = side_ ? Math.Sign(c2.X - c1.X) : Math.Sign(c2.Y - c1.Y); if (s == 0) s = 1; Point f = side_ ? new Point(s > 0 ? x.Right : x.Left, c1.Y) : new Point(c1.X, s > 0 ? x.Bottom : x.Top), t = side_ ? new Point(s > 0 ? y.Left - 6 : y.Right + 6, c2.Y) : new Point(c2.X, s > 0 ? y.Top - 6 : y.Bottom + 6); double k = (side_ ? Math.Abs(t.X - f.X) : Math.Abs(t.Y - f.Y)) * .5; var h = side_ ? new Vector(k * s, 0) : new Vector(0, k * s);
            var line = new PathFigure(f, new[] { new BezierSegment(f + h, t - h, t, true) }, false) { IsFilled = false }; var back = side_ ? new Vector(-11 * s, 0) : new Vector(0, -11 * s); var off = side_ ? new Vector(0, 6) : new Vector(6, 0); var tip = new PathFigure(t, new[] { new LineSegment(t + back + off, true), new LineSegment(t + back - off, true) }, true); l.Data = new PathGeometry(new[] { line, tip }); InkCanvas.SetLeft(l, 0); InkCanvas.SetTop(l, 0);
        }
    }

    // ---- The bar over what is selected ----
    void Bar()
    {
        if (chosen.Count == 0 && ink.GetSelectedStrokes().Count == 0 || cur == null || ink.EditingMode != InkCanvasEditingMode.Select) { fmt.Visibility = Visibility.Collapsed; return; } var b = new List<UIElement>(); var one = chosen.FirstOrDefault(c => Kind(c) != "link");
        var fillAt = Fill_(one); if (one != null && fillAt != null) b.Add(Drop_(fillAt() as SolidColorBrush, "Fill color", (at) => Colors_(at, Kind(one) == "note" ? Papers : Tones, c => { foreach (var x in chosen) SetFill(x, c); Changed(); Bar(); }, true)));
        if (one != null && Kind(one) == "shape") b.Add(Drop_(((Path)((Grid)one).Children[0]).Stroke as SolidColorBrush, "Line color", at => Colors_(at, Tones, c => { foreach (var x in chosen.Where(x => Kind(x) == "shape")) { var p = (Path)((Grid)x).Children[0]; p.Stroke = c == null ? null : new SolidColorBrush(c.Value); p.StrokeThickness = c == null ? 0 : Math.Max(3, p.StrokeThickness); } Changed(); Bar(); }, true), true)); if (ink.GetSelectedStrokes().Count > 0) b.Add(Drop_(new SolidColorBrush(ink.GetSelectedStrokes()[0].DrawingAttributes.Color), "Ink color", at => Colors_(at, Tones, c => { foreach (var s in ink.GetSelectedStrokes()) s.DrawingAttributes.Color = c ?? Colors.Black; Changed(); }, false)));
        if (one != null && Boxes(one).Any()) { Button a = null; a = new Button { Style = (Style)U.Res["Bare"], Content = U.T("Aa", 13, true), Width = 34, Height = 28, ToolTip = "Text style" }; ((FrameworkElement)a.Content).HorizontalAlignment = HorizontalAlignment.Center; AutomationProperties.SetName(a, "Text style"); a.Click += (s, e) => K.Drop(a, TextMenu()); b.Add(a); }
        if (one != null && links) b.Add(Tool("M3,8H12M9,4.5L12.5,8L9,11.5", chosen.Count > 1 ? "Join with a line" : "Add a connected item", Join)); Button more = null; more = Tool(0xE712, "More", () => K.Drop(more, ItemMenu()), 13); b.Add(more); fmt.Child = Caps(b.ToArray()); fmt.Visibility = Visibility.Visible; PlaceBar();
    }
    void PlaceBar() { var r = ink.GetSelectionBounds(); if (r.IsEmpty) { fmt.Visibility = Visibility.Collapsed; return; } fmt.Measure(new Size(900, 100)); double x = (r.X + r.Width / 2) * zoom.ScaleX - view.HorizontalOffset - fmt.DesiredSize.Width / 2 + fmt.Margin.Left / 2, y = r.Y * zoom.ScaleY - view.VerticalOffset - 58; if (y < 4) y = r.Bottom * zoom.ScaleY - view.VerticalOffset + 24; fmt.Margin = new Thickness(Math.Max(8, Math.Min(Math.Max(8, view.ViewportWidth - 200), x)), Math.Max(4, Math.Min(Math.Max(4, view.ViewportHeight - 90), y)), 0, 0); }
    static Button Drop_(SolidColorBrush c, string name, Action<FrameworkElement> open, bool ring = false) { var e = new Ellipse { Width = 17, Height = 17 }; if (ring) { e.Stroke = c ?? (Brush)U.B(0xC7C7CC); e.StrokeThickness = 4; } else e.Fill = c ?? (Brush)U.B(0xE5E5EA); if (!ring) { e.Stroke = U.B(0, 40); e.StrokeThickness = 1; } Button b = null; b = K.Bare(new Border { Width = 32, Height = 28, Background = Brushes.Transparent, Child = e }, name, () => open(b)); b.ToolTip = name; return b; }
    static void Colors_(FrameworkElement at, uint[] all, Action<Color?> set, bool none)
    {
        var g = new UniformGrid { Columns = 6, Margin = new Thickness(8) }; var pop = new Popup { PlacementTarget = at, Placement = PlacementMode.Bottom, StaysOpen = false, AllowsTransparency = true }; foreach (var c in all) { var x = c; g.Children.Add(K.Bare(new Border { Padding = new Thickness(4), Background = Brushes.Transparent, Child = new Ellipse { Width = 22, Height = 22, Fill = U.B(c), Stroke = U.B(0, 40), StrokeThickness = 1 } }, "#" + c.ToString("X6"), () => { pop.IsOpen = false; set(U.C(x)); })); } if (none) g.Children.Add(K.Bare(new Border { Padding = new Thickness(4), Background = Brushes.Transparent, Child = new Grid { Width = 22, Height = 22, Children = { new Ellipse { Fill = Brushes.White, Stroke = U.B(0, 60), StrokeThickness = 1 }, new Line { X1 = 4, Y1 = 18, X2 = 18, Y2 = 4, Stroke = U.B(0xFF3B30), StrokeThickness = 2 } } } }, "None", () => { pop.IsOpen = false; set(null); }));
        pop.Child = U.Dyn(U.Dyn(new Border { CornerRadius = new CornerRadius(14), BorderThickness = new Thickness(1), Margin = new Thickness(0, 6, 0, 0), Child = g }, Border.BackgroundProperty, "Menu"), Border.BorderBrushProperty, "Edge"); pop.IsOpen = true;
    }
    static Func<Brush> Fill_(UIElement e) { if (e == null) return null; var k = Kind(e); if (k == "note" || k == "file" || k == "") { var b = e as Border; return b == null ? null : (Func<Brush>)(() => b.Background); } if (k == "shape") { var p = (Path)((Grid)e).Children[0]; return () => p.Fill; } if (k == "text") return () => ((TextBox)e).Background; return null; }
    static void SetFill(UIElement e, Color? c) { var br = c == null ? null : new SolidColorBrush(c.Value); var k = Kind(e); if (k == "shape") ((Path)((Grid)e).Children[0]).Fill = br; else if (e is TextBox) ((TextBox)e).Background = br ?? Brushes.Transparent; else if (e is Border && k != "table") ((Border)e).Background = br ?? Brushes.Transparent; if (c == null || k == "text") return; double lum = .3 * c.Value.R + .59 * c.Value.G + .11 * c.Value.B; foreach (var t in Boxes(e)) t.Foreground = t.CaretBrush = lum > 150 ? Brushes.Black : Brushes.White; }
    ContextMenu TextMenu()
    {
        Action<Action<TextBox>> all = f => { foreach (var t in chosen.SelectMany(Boxes)) f(t); Changed(); }; var one = chosen.SelectMany(Boxes).First(); var sz = new MenuItem { Header = "Size" }; foreach (var z in new[] { 12, 14, 18, 24, 32, 48, 64, 96 }) { int v = z; sz.Items.Add(K.Item(v + " pt", () => all(t => t.FontSize = v), null, Math.Abs(one.FontSize - v) < .5)); } var fo = new MenuItem { Header = "Font" }; foreach (var n in new[] { "Segoe UI", "Georgia", "Courier New", "Comic Sans MS", "Segoe Print", "Impact" }) { var v = n; fo.Items.Add(K.Item(v, () => all(t => t.FontFamily = new FontFamily(v)), null, one.FontFamily.Source == v)); } var co = new MenuItem { Header = "Color" }; foreach (var x in new[] { "Black=000000", "White=FFFFFF", "Blue=007AFF", "Green=34C759", "Orange=FF9500", "Red=FF3B30", "Purple=AF52DE" }) { var p = x.Split('='); co.Items.Add(K.Item(p[0], () => all(t => t.Foreground = t.CaretBrush = new SolidColorBrush(U.C(Convert.ToUInt32(p[1], 16)))))); }
        return K.Menu(K.Item("Bold", () => { var w = one.FontWeight == FontWeights.Bold ? FontWeights.Normal : FontWeights.Bold; all(t => t.FontWeight = w); }, null, one.FontWeight == FontWeights.Bold), K.Item("Italic", () => { var w = one.FontStyle == FontStyles.Italic ? FontStyles.Normal : FontStyles.Italic; all(t => t.FontStyle = w); }, null, one.FontStyle == FontStyles.Italic), K.Item("Underline", () => { bool on = one.TextDecorations != null && one.TextDecorations.Count > 0; all(t => t.TextDecorations = on ? null : TextDecorations.Underline); }, null, one.TextDecorations != null && one.TextDecorations.Count > 0), new Separator(), fo, sz, co, new Separator(), K.Item("Align Left", () => all(t => t.TextAlignment = TextAlignment.Left), null, one.TextAlignment == TextAlignment.Left), K.Item("Center", () => all(t => t.TextAlignment = TextAlignment.Center), null, one.TextAlignment == TextAlignment.Center), K.Item("Align Right", () => all(t => t.TextAlignment = TextAlignment.Right), null, one.TextAlignment == TextAlignment.Right));
    }
    ContextMenu ItemMenu()
    {
        var m = K.Menu(K.Item("Cut", () => { ink.CutSelection(); Lines(); Changed(); }, "Ctrl+X"), K.Item("Copy", () => ink.CopySelection(), "Ctrl+C"), K.Item("Paste", Paste, "Ctrl+V"), K.Item("Duplicate", Duplicate, "Ctrl+D"), K.Item("Delete", Del, "Del"), new Separator(), K.Item("Bring to Front", () => Order(true)), K.Item("Send to Back", () => Order(false)), K.Item("Lock", () => { foreach (var c in chosen.ToList()) c.IsHitTestVisible = false; ink.Select(new UIElement[0]); Changed(); }));
        if (chosen.Count > 1) { var al = new MenuItem { Header = "Align" }; Action<string, Action<FrameworkElement, Rect>> a = (n, f) => al.Items.Add(K.Item(n, () => { var r = ink.GetSelectionBounds(); foreach (FrameworkElement c in chosen) f(c, r); Lines(); Changed(); ink.Select(chosen.ToArray()); })); a("Left", (c, r) => InkCanvas.SetLeft(c, r.Left)); a("Center", (c, r) => InkCanvas.SetLeft(c, r.X + (r.Width - BoundsOf(c).Width) / 2)); a("Right", (c, r) => InkCanvas.SetLeft(c, r.Right - BoundsOf(c).Width)); a("Top", (c, r) => InkCanvas.SetTop(c, r.Top)); a("Middle", (c, r) => InkCanvas.SetTop(c, r.Y + (r.Height - BoundsOf(c).Height) / 2)); a("Bottom", (c, r) => InkCanvas.SetTop(c, r.Bottom - BoundsOf(c).Height)); m.Items.Add(al); m.Items.Add(K.Item("Join with a Line", Join)); }
        var t = chosen.Count == 1 && Kind(chosen[0]) == "table" ? (Border)chosen[0] : null; if (t != null) { m.Items.Add(new Separator()); m.Items.Add(K.Item("Add Row", () => Grow_(t, true, 1))); m.Items.Add(K.Item("Add Column", () => Grow_(t, false, 1))); m.Items.Add(K.Item("Delete Last Row", () => Grow_(t, true, -1))); m.Items.Add(K.Item("Delete Last Column", () => Grow_(t, false, -1))); }
        var f2 = chosen.Count == 1 ? FileOf(chosen[0]) : null; if (f2 != null) { m.Items.Add(new Separator()); m.Items.Add(K.Item("Open", () => U.Open(f2))); } return m;
    }
    ContextMenu BoardRight(Point at) { return K.Menu(K.Item("Paste", Paste, "Ctrl+V"), K.Item("Select All", () => ink.Select(ink.Strokes, ink.Children.Cast<UIElement>().Where(c => c.IsHitTestVisible)), "Ctrl+A"), K.Item("Unlock All", () => { foreach (UIElement c in ink.Children) if (Kind(c) != "link") c.IsHitTestVisible = true; Changed(); }, null, false, ink.Children.Cast<UIElement>().Any(c => !c.IsHitTestVisible && Kind(c) != "link")), new Separator(), K.Item("Add Sticky Note", () => Put(Note(""), at)), K.Item("Add Text", () => Put(Text(""), at)), new Separator(), K.Item("Zoom to Fit", Fit, "Ctrl+0")); }
    void Order(bool front) { foreach (var c in chosen.ToList()) { ink.Children.Remove(c); if (front) ink.Children.Add(c); else ink.Children.Insert(0, c); } Changed(); }
    static UIElement Twin(UIElement e) { var c = (FrameworkElement)XamlReader.Parse(XamlWriter.Save(e)); c.Tag = (Kind(e) == "" ? "item" : Kind(e)) + "|" + Store.Id() + "|" + Part(e, 2); return c; }
    void Duplicate() { var to = new List<UIElement>(); foreach (FrameworkElement c in chosen.Where(c => Kind(c) != "link").ToList()) { var n = Twin(c); var r = BoundsOf(c); InkCanvas.SetLeft(n, r.X + 24); InkCanvas.SetTop(n, r.Y + 24); Hook(n); ink.Children.Add(n); to.Add(n); } var st = ink.GetSelectedStrokes().Clone(); var mv = new Matrix(); mv.Translate(24, 24); st.Transform(mv, false); ink.Strokes.Add(st); ink.UpdateLayout(); ink.Select(st, to); Changed(); }
    void Paste()
    {
        if (Clipboard.ContainsImage() && !ink.CanPaste()) { var to = Files.Fresh(Media, "Pasted", ".png"); Files.Save(Clipboard.GetImage(), to); var tmp = IOPath.Combine(IOPath.GetTempPath(), Store.Id() + ".png"); File.Move(to, tmp); Attach(tmp, null); File.Delete(tmp); return; } if (Clipboard.ContainsFileDropList()) { foreach (string f in Clipboard.GetFileDropList()) if (File.Exists(f)) Attach(f, null); return; } if (Clipboard.ContainsText() && !Clipboard.ContainsData(DataFormats.Xaml)) { Put(Text(Clipboard.GetText())); return; }
        if (!ink.CanPaste()) return; ink.Paste(new Point((view.HorizontalOffset + 200) / zoom.ScaleX, (view.VerticalOffset + 160) / zoom.ScaleY)); foreach (var c in ink.GetSelectedElements()) { ((FrameworkElement)c).Tag = (Kind(c) == "" ? "item" : Kind(c)) + "|" + Store.Id() + "|" + Part(c, 2); Hook(c); } Changed();
    }
    void Del() { foreach (var c in chosen.ToList()) ink.Children.Remove(c); var s = ink.GetSelectedStrokes(); if (s.Count > 0) ink.Strokes.Remove(s); chosen.Clear(); fmt.Visibility = Visibility.Collapsed; Lines(); Changed(); }

    // ---- Drawing ----
    void Draw()
    {
        ink.Select(new UIElement[0]); fmt.Visibility = Visibility.Collapsed; if (tool == "eraser") ink.EditingMode = InkCanvasEditingMode.EraseByStroke; else if (tool == "pixel") ink.EditingMode = InkCanvasEditingMode.EraseByPoint; else ink.EditingMode = InkCanvasEditingMode.Ink; double w = tool == "marker" ? wide * 5 : tool == "crayon" ? wide * 2.4 : wide; ink.DefaultDrawingAttributes = new DrawingAttributes { Color = tool == "crayon" ? Color.FromArgb(200, pen.R, pen.G, pen.B) : pen, Width = w, Height = tool == "marker" ? w * .8 : w, StylusTip = tool == "marker" ? StylusTip.Rectangle : StylusTip.Ellipse, IsHighlighter = tool == "marker", FitToCurve = true, IgnorePressure = tool != "pen" }; if (!IsLight && pen == Colors.Black) ink.DefaultDrawingAttributes.Color = Color.FromArgb(ink.DefaultDrawingAttributes.Color.A, Chalk.R, Chalk.G, Chalk.B); ink.EraserShape = new EllipseStylusShape(wide * 5, wide * 5);
        var p = new List<UIElement>(); foreach (var t in new[] { "pen=Pen=M3,13L4,9.5L10.8,2.7A1.6,1.6,0,0,1,13.3,5.2L6.5,12Z", "crayon=Crayon=M5,14V6L8,1.5L11,6V14ZM5,8H11M5,11.5H11", "marker=Highlighter=59366", "eraser=Object eraser=59228", "pixel=Pixel eraser=59228" }) { var x = t.Split('='); Action go = () => { tool = x[0]; Draw(); }; var b = x[2][0] == 'M' ? Tool(x[2], x[1], go) : Tool(int.Parse(x[2]), x[1], go, 16); if (tool == x[0]) b.Content = Lit((FrameworkElement)b.Content); if (x[0] == "pixel") ((UIElement)b.Content).Opacity = .55; p.Add(b); } p.Add(U.Dyn(new Border { Width = 1, Height = 18, Margin = new Thickness(6, 0, 6, 0) }, Border.BackgroundProperty, "Track"));
        foreach (var c in new uint[] { 0x000000, 0x007AFF, 0x34C759, 0xFFCC00, 0xFF3B30, 0xAF52DE }) { var x = U.C(c); var dot = c == 0 && !IsLight ? 0xFEFEFEu : c; bool on = pen == x; var e = new Grid { Width = 22, Height = 22 }; if (on) e.Children.Add(new Ellipse { Stroke = U.B(dot), StrokeThickness = 2 }); e.Children.Add(new Ellipse { Fill = U.B(dot), Margin = new Thickness(on ? 4 : 2) }); var b = K.Bare(new Border { Padding = new Thickness(2, 0, 2, 0), Background = Brushes.Transparent, Child = e }, "Color #" + c.ToString("X6"), () => { pen = x; if (tool == "eraser" || tool == "pixel") tool = "pen"; Draw(); }); p.Add(b); } Button more = null; more = Drop_(new SolidColorBrush(pen == Colors.Black && !IsLight ? Chalk : pen), "More colors", at => Colors_(at, Tones, c => { pen = c ?? Colors.Black; Draw(); }, false)); p.Add(more);
        p.Add(U.Dyn(new Border { Width = 1, Height = 18, Margin = new Thickness(6, 0, 6, 0) }, Border.BackgroundProperty, "Track")); var sl = U.Range(1, 14, wide, v => { wide = v; Draw(); }, false, 90); AutomationProperties.SetName(sl, "Line width"); p.Add(sl); var done = K.Bare(new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = U.B(Cyan), Margin = new Thickness(8, 0, 4, 0), Child = U.Sign("check", 12, Brushes.White) }, "Done drawing (Esc)", Select); p.Add(done); var cap = Caps(p.ToArray()); cap.Height = 42; cap.CornerRadius = new CornerRadius(21); cap.Padding = new Thickness(8, 0, 4, 0); pens.Child = cap; pens.Visibility = Visibility.Visible;
    }

    ContextMenu ShareMenu()
    {
        return K.Menu(K.Item("Copy as Picture", () => { var b = Picture_(2400); if (b != null) U.Try(() => Clipboard.SetImage(b)); }), K.Item("Export as Picture…", () => { var b = Picture_(3200); if (b == null) { Tell("The board is empty", "Put something on it first."); return; } var d = new Microsoft.Win32.SaveFileDialog { Filter = "PNG|*.png|JPEG|*.jpg", FileName = Name_(cur) }; if (d.ShowDialog(this) == true) U.Try(() => Files.Save(b, d.FileName)); }), K.Item("Print or Save as PDF…", Print, "Ctrl+P"), K.Item("Show in Finder", () => { save.Stop(); Save(); U.Open("explorer.exe", "/select,\"" + cur + "\""); }));
    }
    void Print() { var b = Picture_(3200); if (b == null) return; var d = new PrintDialog(); if (d.ShowDialog() != true) return; double w = d.PrintableAreaWidth - 60, h = d.PrintableAreaHeight - 60, k = Math.Min(w / b.PixelWidth, h / b.PixelHeight); var v = new DrawingVisual(); using (var c = v.RenderOpen()) c.DrawImage(b, new Rect(30, 30, b.PixelWidth * k, b.PixelHeight * k)); d.PrintVisual(v, Name_(cur)); }
    void Keys_(object s, KeyEventArgs e)
    {
        bool c = Keyboard.Modifiers == ModifierKeys.Control; var k = e.Key; if (k == Key.Escape && cur != null) { Select(); ink.Select(new UIElement[0]); e.Handled = true; return; } if (c && k == Key.N) { New(); e.Handled = true; return; } if (c && k == Key.F && cur == null) { find.Focus(); e.Handled = true; return; } if (cur == null || Keyboard.FocusedElement is TextBox) return;
        if (c && k == Key.Z) Undo(past, next); else if (c && k == Key.Y) Undo(next, past); else if (c && k == Key.D) Duplicate(); else if (c && k == Key.A) { Select(); ink.Select(ink.Strokes, ink.Children.Cast<UIElement>().Where(x => x.IsHitTestVisible)); } else if (c && k == Key.V) Paste(); else if (c && k == Key.C) ink.CopySelection(); else if (c && k == Key.X) { ink.CutSelection(); Lines(); Changed(); } else if (c && k == Key.P) Print(); else if (c && (k == Key.OemPlus || k == Key.Add)) Zoom(zoom.ScaleX * 1.25); else if (c && (k == Key.OemMinus || k == Key.Subtract)) Zoom(zoom.ScaleX / 1.25); else if (c && k == Key.D0) Fit(); else if (c) return; else if (k == Key.V) Select(); else if (k == Key.P) Draw(); else if (k == Key.E) { tool = "eraser"; Draw(); } else if (k == Key.N) Put(Note("")); else if (k == Key.T) Put(Text("")); else if (k == Key.Delete || k == Key.Back) Del(); else return; e.Handled = true;
    }

    public void Check(string dir)
    {
        bool no = false; try { Show_("<InkCanvas xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'><InkCanvas.Resources><ObjectDataProvider x:Key='a' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'/></InkCanvas.Resources></InkCanvas>"); } catch (InvalidDataException) { no = true; } K.Must(no, "unsafe board");
        // A board of the first version still opens.
        var o = new InkCanvas(); var ob = new Border { Width = 180, Height = 170, Background = new SolidColorBrush(Color.FromRgb(255, 230, 128)), Child = Box("Lama", 15, Brushes.Black) }; InkCanvas.SetLeft(ob, 40); InkCanvas.SetTop(ob, 40); o.Children.Add(ob); File.WriteAllText(IOPath.Combine(Dir, "Papan Lama.xaml"), XamlWriter.Save(o)); Open(IOPath.Combine(Dir, "Papan Lama.xaml")); K.Must(ink.Children.Count == 1, "old board"); Browse();
        New(); var f = cur; UpdateLayout(); Put(Shape_("Star"), new Point(520, 80)); SetFill(chosen[0], U.C(0xFFCC00)); Put(Note("Setelah toko buka, hubungi blog"), new Point(760, 60)); Put(Note("Ajak teman bagikan di media sosial"), new Point(840, 210)); var t = (TextBox)Text("Rencana Toko 2027"); t.FontSize = 40; t.Width = 420; t.FontWeight = FontWeights.Bold; Put(t, new Point(60, 40)); Select(); Put(Shape_("Rounded Rectangle", 170, 90), new Point(80, 170)); Boxes(chosen[0]).First().Text = "Desain"; K.Must(links, "links on"); Join(); K.Must(ink.Children.OfType<Path>().Count(l => Kind(l) == "link") == 1, "line"); SetFill(chosen[0], U.C(0xFF9500)); var tb = (Border)Table(3, 3); Put(tb, new Point(80, 330)); Boxes(tb).First().Text = "Barang"; Grow_(tb, true, 1); K.Must(((Grid)tb.Child).Children.Count == 12, "table row");
        ink.Strokes.Add(new Stroke(new StylusPointCollection(Enumerable.Range(0, 60).Select(i => new StylusPoint(500 + i * 6, 420 + 40 * Math.Sin(i / 6.0))))) { DrawingAttributes = new DrawingAttributes { Color = U.C(0x007AFF), Width = 5, Height = 5, FitToCurve = true } }); save.Stop(); Save(); int n = ink.Children.Count, before = past.Count; ink.Select(new[] { tb }); Duplicate(); save.Stop(); Save(); K.Must(ink.Children.Count == n + 1, "duplicate"); bool lit = IsLight; Theme(false); K.Must(ink.Children.OfType<TextBox>().All(q => ((SolidColorBrush)q.Foreground).Color == Chalk), "white text on a dark board"); int had = past.Count; Save(); K.Must(past.Count == had && !File.ReadAllText(cur).Contains("FFFEFEFE"), "the file keeps black"); App.Shot(dir + "/freeform-night.png"); Theme(lit); Undo(past, next); K.Must(ink.Children.Count == n && past.Count == before, "undo " + ink.Children.Count); Undo(next, past); K.Must(ink.Children.Count == n + 1, "redo"); Undo(past, next);
        Browse(); Open(f); K.Must(ink.Strokes.Count == 1 && ink.Children.Count == n, "board again: " + ink.Strokes.Count + "/" + ink.Children.Count + " of " + n); Lines(); Fit(); var star = ink.Children.OfType<Grid>().First(); ink.Select(new UIElement[] { star }); App.Shot(dir + "/freeform-board.png"); Of(cur).Grid = true; Paper(); Draw(); App.Shot(dir + "/freeform-draw.png"); var png = IOPath.Combine(Store.Dir, "a.png"); Files.Save(Picture_(300), png); Select(); Attach(png, new Point(700, 420)); K.Must(Kind(chosen[0]) == "picture", "picture"); var txt = IOPath.Combine(Store.Dir, "catatan.txt"); File.WriteAllText(txt, "halo"); Attach(txt, new Point(500, 560)); K.Must(FileOf(chosen[0]) != null, "file"); App.Shot(dir + "/freeform-files.png");
        Browse(); folders.Add(new[] { "f1", "Kelas", "" }); folders.Add(new[] { "f2", "Proyek", "f1" }); Of(f).Folder = "f2"; Of(f).Fav = true; WriteMeta(); K.Must(Boards("Favorites").Count == 1 && Boards("f2").Count == 1, "folders"); Browse(); App.Shot(dir + "/freeform.png"); asList = true; Browse(); App.Shot(dir + "/freeform-list.png"); asList = false; Of(f).Gone = DateTime.Now; K.Must(Boards("All Boards").Count == 1 && Boards("Recently Deleted").Count == 1, "bin"); Theme(false); Of(f).Gone = null; Browse(); App.Shot(dir + "/freeform-dark.png"); Directory.Delete(Store.Dir, true);
    }
}
