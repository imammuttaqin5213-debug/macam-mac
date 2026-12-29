// Screenshot: the whole screen, a window or a part of it, now or after a few seconds. Saved to the Desktop.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

[assembly: System.Reflection.AssemblyTitle("Screenshot")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Screenshot", x => { var w = new ShotWin(); App.Win = w; return w; }, dir => ((ShotWin)App.Win).Check(dir)); }
}

class ShotWin : MacWin
{
    [StructLayout(LayoutKind.Sequential)] struct R { public int L, T, Ri, B; } [StructLayout(LayoutKind.Sequential)] struct Cur { public int size, flags; public IntPtr h; public int x, y; } [StructLayout(LayoutKind.Sequential)] struct IconI { public bool icon; public int hx, hy; public IntPtr mask, color; }
    delegate bool Each(IntPtr h, IntPtr p); [DllImport("user32")] static extern bool EnumWindows(Each f, IntPtr p); [DllImport("user32")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32")] static extern bool IsIconic(IntPtr h); [DllImport("user32")] static extern int GetWindowTextLengthW(IntPtr h);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out R r, int size); [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int r, int size); [DllImport("user32")] static extern int GetSystemMetrics(int i);
    [DllImport("user32")] static extern bool GetCursorInfo(ref Cur c); [DllImport("user32")] static extern bool GetIconInfo(IntPtr h, out IconI i); [DllImport("user32")] static extern bool DrawIcon(IntPtr dc, int x, int y, IntPtr h); [DllImport("gdi32")] static extern bool DeleteObject(IntPtr h);
    const string RegKey = @"HKCU\Software\MacamMac"; static readonly string[] Places = { "Desktop", "Documents", "Clipboard", "Preview" }, Waits = { "None", "5 Seconds", "10 Seconds" };
    int mode, wait, place; string other = ""; bool thumb = true, pointer, remember = true, sound, mic, clicks; Film film; FilmBar bar_; Rect? was; readonly StackPanel modes = new StackPanel { Orientation = Orientation.Horizontal }; readonly Border act = new Border();

    public ShotWin() : base("Screenshot", "screenshot.png", 560, 56, 0)
    {
        App.Win = this; Plain(); LeftSide.Children.Remove(topRow); Fix(568 + 2 * Edge, 58 + 2 * Edge); Topmost = !App.Testing; if (!App.Testing) { wait = Math.Max(0, Math.Min(2, Reg.Int(RegKey, "shotWait", 0))); place = Math.Max(0, Math.Min(4, Reg.Int(RegKey, "shotTo", 0))); other = Reg.Str(RegKey, "shotFolder", ""); if (place == 4 && !Directory.Exists(other)) place = 0; thumb = Reg.Int(RegKey, "shotThumb", 1) != 0; pointer = Reg.Int(RegKey, "shotPointer", 0) != 0; remember = Reg.Int(RegKey, "shotRemember", 1) != 0; sound = Reg.Int(RegKey, "shotSound", 0) != 0; mic = Reg.Int(RegKey, "shotMic", 0) != 0; clicks = Reg.Int(RegKey, "shotClicks", 0) != 0; mode = Math.Max(0, Math.Min(4, Reg.Int(RegKey, "shotMode", 0))); WindowStartupLocation = WindowStartupLocation.Manual; var w = SystemParameters.WorkArea; Left = w.Left + (w.Width - Width) / 2; Top = w.Bottom - Height - 70; }
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var x = Tool("M8,1.6A6.4,6.4,0,1,0,8,14.4A6.4,6.4,0,1,0,8,1.6ZM5.7,5.7L10.3,10.3M10.3,5.7L5.7,10.3", "Close (Esc)", Close); x.Margin = new Thickness(0, 0, 8, 0); bar.Children.Add(x); bar.Children.Add(modes); Button op = null; var ot = new StackPanel { Orientation = Orientation.Horizontal }; ot.Children.Add(U.T("Options", 13)); var oc = U.Icon(0xE70D, 9, "Text"); oc.Margin = new Thickness(6, 1, 0, 0); ot.Children.Add(oc); op = K.Bare(new Border { Background = Brushes.Transparent, Padding = new Thickness(12, 6, 12, 7), Child = ot }, "Options", () => K.Drop(op, Options())); bar.Children.Add(op); bar.Children.Add(Sep()); bar.Children.Add(act); LeftSide.Children.Add(bar); Modes();
        Frame.PreviewMouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2 && !(e.OriginalSource is TextBlock) && !(e.OriginalSource is System.Windows.Shapes.Path)) e.Handled = true; };   // A double click on the bar doesn't fill the screen.
        Closed += (s, e) => { if (film != null) Stop(); }; PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); else if (e.Key == Key.Enter) { Go(mode); e.Handled = true; } };
    }
    static FrameworkElement Sep() { return U.Dyn(new Border { Width = 1, Height = 30, Margin = new Thickness(8, 0, 8, 0) }, Border.BackgroundProperty, "Track"); }
    const string Scr = "M2.5,3H19.5A1,1,0,0,1,20.5,4V16A1,1,0,0,1,19.5,17H2.5A1,1,0,0,1,1.5,16V4A1,1,0,0,1,2.5,3Z", Dash = "M1.5,6V4A1,1,0,0,1,2.5,3H4.5M8,3H10M12.5,3H14.5M17.5,3H19.5A1,1,0,0,1,20.5,4V6M20.5,8.8V11.2M20.5,14V16A1,1,0,0,1,19.5,17H17.5M14.5,17H12.5M10,17H8M4.5,17H2.5A1,1,0,0,1,1.5,16V14M1.5,11.2V8.8";
    void Modes()
    {
        modes.Children.Clear(); var signs = new[] { Scr + "M1.5,14.2H20.5", Scr + "M1.5,6.4H20.5M4,4.7H4.1M6,4.7H6.1M8,4.7H8.1", Dash, Scr, Dash }; var names = new[] { "Capture Entire Screen", "Capture Selected Window", "Capture Selected Portion", "Record Entire Screen", "Record Selected Portion" };
        for (int i = 0; i < 5; i++)
        {
            int k = i; if (i == 3) modes.Children.Add(Sep()); var c = new Canvas { Width = 24, Height = 21 }; c.Children.Add(U.Dyn(new System.Windows.Shapes.Path { Data = Geometry.Parse(signs[i]), StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }, Shape.StrokeProperty, "Text")); if (i > 2) { var d = U.Dyn(new Border { Width = 11, Height = 11, CornerRadius = new CornerRadius(6), Margin = new Thickness(14, 10.5, 0, 0), BorderThickness = new Thickness(1.5) }, Border.BackgroundProperty, "Text"); U.Dyn(d, Border.BorderBrushProperty, "Win"); c.Children.Add(d); }
            var b = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 7, 9, 7), Background = Brushes.Transparent, Child = c }; if (i == mode) U.Dyn(b, Border.BackgroundProperty, "Track"); var x = K.Bare(b, names[i], () => { mode = k; if (!App.Testing) Reg.Set(RegKey, "shotMode", k); Modes(); if (k == 1 || k == 2) Go(k); }); x.ToolTip = names[i]; System.Windows.Automation.AutomationProperties.SetItemStatus(x, i == mode ? "selected" : ""); modes.Children.Add(x);
        }
        modes.Children.Add(Sep()); act.Child = K.Bare(U.Dyn(new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(12, 6, 12, 7), Child = U.T(mode > 2 ? "Record" : "Capture", 13, true) }, Border.BackgroundProperty, "Ctl"), mode > 2 ? "Record" : "Capture", () => Go(mode));
    }
    ContextMenu Options()
    {
        var m = new ContextMenu(); Action<string> head = t => m.Items.Add(new MenuItem { Header = t, IsEnabled = false }); Action<string, Action, bool> row = (t, a, on) => m.Items.Add(K.Item(t, a, null, on)); Action<string, int> set = (k, v) => { if (!App.Testing) Reg.Set(RegKey, k, v); }; head("Save to"); for (int i = 0; i < 4; i++) { int k = i; row(Places[i], () => { place = k; set("shotTo", k); }, place == i); } if (other != "") row(System.IO.Path.GetFileName(other.TrimEnd('\\')), () => { place = 4; set("shotTo", 4); }, place == 4);
        row("Other Location…", () => { using (var d = new System.Windows.Forms.FolderBrowserDialog()) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { other = d.SelectedPath; Reg.Set(RegKey, "shotFolder", other); place = 4; set("shotTo", 4); } }, false); m.Items.Add(new Separator()); head("Timer"); for (int i = 0; i < 3; i++) { int k = i; row(Waits[i], () => { wait = k; set("shotWait", k); }, wait == i); } m.Items.Add(new Separator()); if (Film.Tool != "") { head("Microphone"); row("None", () => { mic = false; set("shotMic", 0); }, !mic); row("Microphone of this PC", () => { mic = true; set("shotMic", 1); }, mic); m.Items.Add(new Separator()); } head("Options"); if (Film.Tool != "") { row("Include System Audio", () => { sound = !sound; set("shotSound", sound ? 1 : 0); }, sound); row("Show Mouse Clicks", () => { clicks = !clicks; set("shotClicks", clicks ? 1 : 0); }, clicks); } row("Show Floating Thumbnail", () => { thumb = !thumb; set("shotThumb", thumb ? 1 : 0); }, thumb); row("Remember Last Selection", () => { remember = !remember; set("shotRemember", remember ? 1 : 0); }, remember); row("Show Mouse Pointer", () => { pointer = !pointer; set("shotPointer", pointer ? 1 : 0); }, pointer); return m;
    }
    void Go(int kind)
    {
        // Without ffmpeg Windows' own recorder makes the video; it asks for the part itself.
        if (kind > 2 && Film.Tool == "") { try { System.Diagnostics.Process.Start("ms-screenclip:?type=recording"); Close(); } catch (Exception e) { Tell("The recorder can't be opened", e.Message); } return; }
        Hide(); int left = new[] { 0, 5, 10 }[wait]; var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(left == 0 ? 350 : 1000) }; Window big = left == 0 ? null : Count(left);
        t.Tick += (s, e) =>
        {
            if (--left > 0) { ((TextBlock)((Border)big.Content).Child).Text = left.ToString(); return; } if (big != null) { var b = big; big = null; b.Close(); t.Interval = TimeSpan.FromMilliseconds(300); return; } t.Stop();
            try { int x = GetSystemMetrics(76), y = GetSystemMetrics(77), w = GetSystemMetrics(78), h = GetSystemMetrics(79); if (kind == 3) { var o = System.Windows.Forms.Screen.PrimaryScreen.Bounds; Roll(new Int32Rect(o.X, o.Y, o.Width, o.Height), false); return; } var full = Grab(x, y, w, h, pointer); if (kind == 0) Done(full); else Over(full, x, y, kind == 1); } catch (Exception q) { Show(); Tell("The screenshot can't be taken", q.Message); }
        };
        t.Start();
    }
    void Roll(Int32Rect r, bool part) { try { film = new Film(r, pointer || clicks, sound, mic); bar_ = new FilmBar(film, r, part, clicks, Stop); } catch (Exception e) { film = null; Show(); Tell("The screen can't be recorded", e.Message); } }
    void Stop()
    {
        if (film == null) return; var f = film; film = null; bar_.Close(); var t = f.From; bool open = IsLoaded; var dir = place == 1 ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : place == 3 ? Environment.GetFolderPath(Environment.SpecialFolder.MyVideos) : place == 4 ? other : Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); var to = Files.Fresh(dir, "Screen Recording " + t.ToString("yyyy-MM-dd 'at' HH.mm.ss"), ".mp4"); if (!open) { try { f.Stop(to); } catch (Exception e) { App.Log(e); } return; }
        U.Async(() => { f.Stop(to); return global::Win.Thumb(to, 360); }, p => { if (place == 2) { var l = new System.Collections.Specialized.StringCollection(); l.Add(to); try { Clipboard.SetFileDropList(l); } catch (Exception) { } } if (place == 3) U.Open(System.IO.Path.Combine(App.Dir, "QuickTime Player.exe"), "\"" + to + "\""); else if (thumb && p != null) Float(p, to).Show(); Close(); }, e => { Show(); Tell("The recording can't be saved", e.Message); });
    }
    // The shortcut pressed again ends the recording.
    protected override void Asked(string arg) { if (film != null) Stop(); }
    // The seconds that are left, on top of everything.
    static Window Count(int n) { var t = new TextBlock { Text = n.ToString(), FontSize = 60, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true, ShowInTaskbar = false, ShowActivated = false, IsHitTestVisible = false, Width = 120, Height = 120, WindowStartupLocation = WindowStartupLocation.CenterScreen, Content = new Border { CornerRadius = new CornerRadius(26), Background = U.B(0x000000, 150), Child = t } }; w.Show(); return w; }
    // Pixels of the screen, in physical pixels (the app is per-monitor DPI aware).
    public static BitmapSource Grab(int x, int y, int w, int h, bool arrow = false)
    {
        using (var bm = new System.Drawing.Bitmap(Math.Max(1, w), Math.Max(1, h), System.Drawing.Imaging.PixelFormat.Format32bppArgb))
        {
            using (var g = System.Drawing.Graphics.FromImage(bm)) { g.CopyFromScreen(x, y, 0, 0, bm.Size); if (arrow) Arrow(g, x, y); }
            var d = bm.LockBits(new System.Drawing.Rectangle(0, 0, bm.Width, bm.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, bm.PixelFormat);
            var s = BitmapSource.Create(bm.Width, bm.Height, 96, 96, PixelFormats.Bgra32, null, d.Scan0, d.Stride * bm.Height, d.Stride); bm.UnlockBits(d); s.Freeze(); return s;
        }
    }
    static void Arrow(System.Drawing.Graphics g, int x, int y) { var c = new Cur { size = Marshal.SizeOf(typeof(Cur)) }; IconI i; if (!GetCursorInfo(ref c) || c.flags != 1 || !GetIconInfo(c.h, out i)) return; DeleteObject(i.mask); if (i.color != IntPtr.Zero) DeleteObject(i.color); var dc = g.GetHdc(); DrawIcon(dc, c.x - x - i.hx, c.y - y - i.hy, c.h); g.ReleaseHdc(dc); }
    // The windows a person can see, the front one first, in pixels of the screen.
    static List<Int32Rect> Windows_()
    {
        var o = new List<Int32Rect>(); EnumWindows((h, p) => { int hid; R r; if (!IsWindowVisible(h) || IsIconic(h) || GetWindowTextLengthW(h) == 0 || DwmGetWindowAttribute(h, 14, out hid, 4) == 0 && hid != 0 || DwmGetWindowAttribute(h, 9, out r, 16) != 0) return true; if (r.Ri - r.L > 60 && r.B - r.T > 60) o.Add(new Int32Rect(r.L, r.T, r.Ri - r.L, r.B - r.T)); return true; }, IntPtr.Zero); return o;
    }
    // A frozen picture of the screen: click one of its windows, or drag a rectangle.
    void Over(BitmapSource full, int vx, int vy, bool win)
    {
        var all = win ? Windows_() : null; var ov = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Topmost = true, ShowInTaskbar = false, Cursor = win ? Cursors.Hand : Cursors.Cross, Background = Brushes.Black }; var c = new Canvas(); var img = new Image { Source = full, Stretch = Stretch.Fill }; var hole = new RectangleGeometry(); var whole = new RectangleGeometry(); var dim = new System.Windows.Shapes.Path { Fill = U.B(0x000000, (byte)(win ? 0 : 80)), Data = new CombinedGeometry(GeometryCombineMode.Exclude, whole, hole) }; var box = new Rectangle { Stroke = win ? U.B(0x0A84FF) : Brushes.White, StrokeThickness = win ? 2 : 1, Fill = win ? U.B(0x0A84FF, 70) : Brushes.Transparent, Visibility = Visibility.Collapsed }; if (!win) box.StrokeDashArray = new DoubleCollection { 4, 3 };
        var size = new Border { Background = U.B(0x000000, 170), CornerRadius = new CornerRadius(5), Padding = new Thickness(6, 2, 6, 3), Visibility = Visibility.Collapsed, IsHitTestVisible = false, Child = new TextBlock { Foreground = Brushes.White, FontSize = 11 } }; c.Children.Add(img); c.Children.Add(dim); c.Children.Add(box); c.Children.Add(size); ov.Content = c; Point a = new Point(); bool down = false; Int32Rect? on = null; double kx = 1, ky = 1;
        Action<Rect> put = r => { Canvas.SetLeft(box, r.X); Canvas.SetTop(box, r.Y); box.Width = r.Width; box.Height = r.Height; hole.Rect = r; box.Visibility = Visibility.Visible; ((TextBlock)size.Child).Text = (int)(r.Width * kx) + " × " + (int)(r.Height * ky); Canvas.SetLeft(size, r.Right + 6); Canvas.SetTop(size, r.Bottom + 6); size.Visibility = win ? Visibility.Collapsed : Visibility.Visible; };
        ov.Loaded += (s, e) => { var m = PresentationSource.FromVisual(ov).CompositionTarget.TransformFromDevice; var tl = m.Transform(new Point(vx, vy)); var sz = m.Transform(new Point(full.PixelWidth, full.PixelHeight)); ov.Left = tl.X; ov.Top = tl.Y; ov.Width = sz.X; ov.Height = sz.Y; img.Width = sz.X; img.Height = sz.Y; whole.Rect = new Rect(0, 0, sz.X, sz.Y); kx = full.PixelWidth / sz.X; ky = full.PixelHeight / sz.Y; if (!win && remember && was != null) put(was.Value); };
        Action<Int32Rect> take = r => { int x = Math.Max(0, r.X), y = Math.Max(0, r.Y), w = Math.Min(r.X + r.Width, full.PixelWidth) - x, h = Math.Min(r.Y + r.Height, full.PixelHeight) - y; ov.Close(); if (w < 4 || h < 4) { Show(); return; } if (mode == 4) { Roll(new Int32Rect(x + vx, y + vy, w, h), true); return; } Done(new CroppedBitmap(full, new Int32Rect(x, y, w, h))); };
        ov.MouseLeftButtonDown += (s, e) => { if (win) { if (on != null) take(on.Value); return; } a = e.GetPosition(c); down = true; ov.CaptureMouse(); };
        ov.MouseMove += (s, e) => { var p = e.GetPosition(c); if (win) { int x = (int)(p.X * kx) + vx, y = (int)(p.Y * ky) + vy; on = null; foreach (var r in all) if (x >= r.X && y >= r.Y && x < r.X + r.Width && y < r.Y + r.Height) { on = new Int32Rect(r.X - vx, r.Y - vy, r.Width, r.Height); break; } if (on == null) box.Visibility = Visibility.Collapsed; else put(new Rect(on.Value.X / kx, on.Value.Y / ky, on.Value.Width / kx, on.Value.Height / ky)); } else if (down) put(new Rect(a, p)); };
        ov.MouseLeftButtonUp += (s, e) => { if (!down) return; down = false; ov.ReleaseMouseCapture(); var r = new Rect(a, e.GetPosition(c)); was = r; take(new Int32Rect((int)(r.X * kx), (int)(r.Y * ky), (int)(r.Width * kx), (int)(r.Height * ky))); };
        ov.KeyDown += (s, e) => { if (e.Key == Key.Escape) { ov.Close(); Show(); } else if (e.Key == Key.Enter && !win && was != null) take(new Int32Rect((int)(was.Value.X * kx), (int)(was.Value.Y * ky), (int)(was.Value.Width * kx), (int)(was.Value.Height * ky))); }; ov.Show(); ov.Activate();
    }
    void Done(BitmapSource s)
    {
        try { Clipboard.SetImage(s); } catch (Exception) { }   // Another app holding the clipboard only loses the copy, not the file.
        string f = null; if (place != 2) try { f = Save(s, place == 0 ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory) : place == 1 ? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments) : place == 4 ? other : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), DateTime.Now); } catch (Exception e) { Show(); Tell("The screenshot can't be saved", e.Message + "\nIt is still on the clipboard."); return; }
        if (place == 3) U.Open(System.IO.Path.Combine(App.Dir, "Preview.exe"), "\"" + f + "\""); else if (thumb) Float(s, f).Show(); Close();
    }
    // The small picture in the corner: click to open it, right-click for more, or let it go away.
    static Window Float(BitmapSource s, string f)
    {
        double w = 180, h = Math.Min(180, Math.Max(40, w * s.PixelHeight / s.PixelWidth)); var pic = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(3), BorderBrush = Brushes.White, Background = new ImageBrush(s) { Stretch = Stretch.UniformToFill }, Width = w, Height = h, Margin = new Thickness(16), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = .4, Direction = 270 }, Cursor = Cursors.Hand };
        var a = SystemParameters.WorkArea; var o = new Window { Title = "Screenshot", WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, Topmost = true, ShowInTaskbar = false, ShowActivated = false, SizeToContent = SizeToContent.WidthAndHeight, Content = pic, Left = a.Right - w - 40, Top = a.Bottom - h - 90 }; var t = K.Every(5000, () => { }); t.Tick += (x, e) => { t.Stop(); o.Close(); }; o.MouseEnter += (x, e) => t.Stop(); o.MouseLeave += (x, e) => t.Start(); Action open = () => { t.Stop(); if (f != null) U.Open(System.IO.Path.Combine(App.Dir, Files.Is(f, Files.Video) ? "QuickTime Player.exe" : "Preview.exe"), "\"" + f + "\""); o.Close(); }; pic.MouseLeftButtonUp += (x, e) => open();
        pic.ContextMenu = K.Menu(K.Item("Open", open, null, false, f != null), K.Item("Show in Finder", () => { U.Open("explorer.exe", "/select,\"" + f + "\""); o.Close(); }, null, false, f != null), K.Item("Close", () => { t.Stop(); o.Close(); })); return o;
    }
    public static string Save(BitmapSource s, string dir, DateTime t)
    {
        var f = System.IO.Path.Combine(dir, "Screenshot " + t.ToString("yyyy-MM-dd 'at' HH.mm.ss") + ".png"); for (int i = 2; File.Exists(f); i++) f = System.IO.Path.Combine(dir, "Screenshot " + t.ToString("yyyy-MM-dd 'at' HH.mm.ss") + " (" + i + ").png");
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(s)); using (var o = File.Create(f)) e.Save(o); return f;
    }

    public void Check(string dir)
    {
        var s = Grab(0, 0, 64, 48, true); K.Must(s.PixelWidth == 64 && s.PixelHeight == 48, "grab"); var tmp = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "macam-shot-" + Guid.NewGuid().ToString("N"))).FullName;
        var t = new DateTime(2026, 12, 23, 9, 30, 5); var a = Save(s, tmp, t); var b = Save(s, tmp, t); K.Must(File.Exists(a) && b.EndsWith("(2).png"), "names"); Directory.Delete(tmp, true); K.Must(Windows_() != null && Options().Items.Count > 14, "windows and options"); Float(s, null).Close(); if (Film.Tool != "") { var fm = new Film(new Int32Rect(0, 0, 160, 90), false, true, false); System.Threading.Thread.Sleep(1500); var mp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "macam-film-" + Guid.NewGuid().ToString("N") + ".mp4"); fm.Stop(mp); var vp = Files.Wait(Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(mp)).Properties.GetVideoPropertiesAsync()); K.Must(vp.Width == 160 && vp.Duration.TotalSeconds > .7, "film " + vp.Duration.TotalSeconds); File.Delete(mp); } App.Shot(dir + "/screenshot.png"); mode = 4; Modes(); App.Shot(dir + "/screenshot-record.png");
    }
}
