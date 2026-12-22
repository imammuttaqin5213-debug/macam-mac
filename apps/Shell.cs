// The Mac window that System Settings and Finder share.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

static class App
{
    public static MacWin Win;
    public static string Dir = System.IO.Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location);
    public static bool Testing;
    public static string Out;                      // Where the self-check saves its pictures.
    public static int Errors, Patience = 6;
    public static void Log(Exception e)
    {
        Errors++; if (Testing) Console.Error.WriteLine(e);
        try { File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "mac-apps.log"), DateTime.Now + " " + e + "\r\n"); } catch (IOException) { }
    }

    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string t);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageW(IntPtr h, int m, IntPtr w, ref Copy c);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr GetPropW(IntPtr h, string n);
    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);
    [StructLayout(LayoutKind.Sequential)] public struct Copy { public IntPtr id; public int size; public IntPtr data; }

    // One window for each app: a second start hands its argument over to the first.
    public static int Run(string[] a, string name, Func<string, MacWin> make, Action<string> shots)
    {
        string arg = a.FirstOrDefault(x => !x.StartsWith("--")) ?? "", dir = a.Where(x => x.StartsWith("--shots=")).Select(x => x.Substring(8)).FirstOrDefault();
        Testing = dir != null; bool first, pick = a.Any(x => x.StartsWith("--pick=")); var one = new Mutex(!pick, "Macam" + name.Replace(" ", ""), out first);   // A picker for another app stands apart.
        if (!first && !Testing && !pick)
        {
            for (int i = 0; i < 20; i++, Thread.Sleep(100)) // The first one may still be starting.
            {
                var h = FindWindowW(null, name); if (h == IntPtr.Zero || GetPropW(h, "MacamMacApp") == IntPtr.Zero) continue;
                SetForegroundWindow(h); var p = Marshal.StringToHGlobalUni(arg); var c = new Copy { id = (IntPtr)0x4D41, size = arg.Length * 2, data = p }; SendMessageW(h, 0x4A, IntPtr.Zero, ref c); Marshal.FreeHGlobal(p); break;
            }
            return 0;
        }
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        // Scroll bars show while the page moves, unless "Always" is chosen.
        EventManager.RegisterClassHandler(typeof(ScrollViewer), ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler((s, e) =>
        {
            var v = (ScrollViewer)s; var b = v.Template == null ? null : v.Template.FindName("PART_VerticalScrollBar", v) as UIElement; if (b == null || b.IsMouseCaptureWithin) return;
            if (Reg.Int(@"HKCU\Software\MacamMac", "scrollBars", 0) != 0) { b.BeginAnimation(UIElement.OpacityProperty, null); b.Opacity = 1; return; }
            if (e.VerticalChange == 0 || e.ExtentHeightChange != 0) { b.Opacity = 0; return; }
            b.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0, new Duration(TimeSpan.FromMilliseconds(350))) { BeginTime = TimeSpan.FromMilliseconds(900) }); b.Opacity = 0;
        }));
        app.DispatcherUnhandledException += (s, e) => { Log(e.Exception); e.Handled = true; if (!Testing && Win != null) Win.Tell("Something went wrong", e.Exception.Message); };
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Theme.xaml")) U.Res = app.Resources = (ResourceDictionary)XamlReader.Load(s);
        try { Win = make(arg); }
        catch (Exception e) { Log(e); if (!Testing) MessageBox.Show(e.Message, name); return 1; }
        if (Testing) { Directory.CreateDirectory(dir); Win.Dispatcher.BeginInvoke((Action)(() => { shots(dir); Out = dir; if (!Win.Zooms()) Log(new Exception("zoom")); Console.WriteLine("errors " + Errors); Win.Close(); }), DispatcherPriority.ApplicationIdle); }
        app.Run(Win); GC.KeepAlive(one); return Testing ? Errors : 0;
    }

    // For the self-check: waits until the page has read everything, then saves a picture of the window.
    public static void Shot(string file)
    {
        var end = DateTime.Now.AddSeconds(Patience);
        do { Pump(); } while (U.Pending > 0 && DateTime.Now < end); for (int i = 0; i < 10; i++) Pump();   // The switches move first.
        if (U.Pending > 0) Console.WriteLine("slow " + System.IO.Path.GetFileName(file));
        Save(file);
    }
    static void Pump() { var f = new DispatcherFrame(); Win.Dispatcher.BeginInvoke((Action)(() => f.Continue = false), DispatcherPriority.ApplicationIdle); Dispatcher.PushFrame(f); Thread.Sleep(25); }
    static void Save(string file)
    {
        var r = new RenderTargetBitmap((int)Win.ActualWidth, (int)Win.ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render((Visual)Win.Content);
        var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var o = File.Create(file)) e.Save(o);
    }
}

class MacWin : Window
{
    protected readonly DockPanel LeftSide = new DockPanel(), RightSide = new DockPanel();
    protected readonly Grid TopBar = new Grid();   // Beside the three buttons.
    protected readonly Border Frame;
    protected bool Fixed;                          // Its size can't be changed.
    readonly bool one;                             // One pane instead of a side and a page.
    readonly double sideW; readonly Border left, shadow, rim; readonly Border wall = new Border();
    readonly Grid root = new Grid(), sheet = new Grid { Visibility = Visibility.Collapsed };
    bool light; Rect? unzoomed; Action onCancel;
    public const double Edge = 26;
    const string Pers = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    [DllImport("user32", CharSet = CharSet.Unicode)] protected static extern bool SetPropW(IntPtr h, string n, IntPtr v);
    [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int H, int f);

    // side 0: one pane, all of it in LeftSide.
    public MacWin(string title, string icon, double w, double h, double side)
    {
        one = side == 0;
        Title = title; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.CanMinimize;
        Width = w + 2 * Edge; Height = Math.Min(h, SystemParameters.WorkArea.Height - 20) + 2 * Edge; MinWidth = 640; MinHeight = 420; UseLayoutRounding = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        if (App.Testing) { ShowInTaskbar = false; ShowActivated = false; WindowStartupLocation = WindowStartupLocation.Manual; Left = -4000; }
        var ico = System.IO.Path.Combine(App.Dir, "icons", icon); if (File.Exists(ico)) Icon = BitmapFrame.Create(new Uri(ico));

        var all = new CornerRadius(14); var lr = new CornerRadius(14, 0, 0, 14);
        shadow = U.Dyn(new Border { Margin = new Thickness(Edge), CornerRadius = all, IsHitTestVisible = false, Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 5, Direction = 270, Opacity = .45 } }, Border.BackgroundProperty, "Win");
        Frame = U.Dyn(new Border { Margin = new Thickness(Edge), CornerRadius = all }, Border.BackgroundProperty, "Win");
        rim = U.Dyn(new Border { Margin = new Thickness(Edge), CornerRadius = all, BorderThickness = new Thickness(1), IsHitTestVisible = false }, Border.BorderBrushProperty, "Edge");
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = one ? new GridLength(1, GridUnitType.Star) : new GridLength(sideW = side) }); g.ColumnDefinitions.Add(new ColumnDefinition { Width = one ? new GridLength(0) : new GridLength(1, GridUnitType.Star) }); Frame.Child = g;
        wall.CornerRadius = lr; g.Children.Add(wall); left = U.Dyn(new Border { CornerRadius = lr, BorderThickness = new Thickness(0, 0, 1, 0), Child = LeftSide }, Border.BackgroundProperty, "SideBg"); U.Dyn(left, Border.BorderBrushProperty, "Line"); g.Children.Add(left);
        Grid.SetColumn(RightSide, 1); g.Children.Add(RightSide);

        var lights = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(15, 16, 0, 0), Background = Brushes.Transparent, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        // On the left like a Mac, in Windows' order: minimize, zoom, close.
        lights.Children.Add(Light(0xFEBC2E, "M2.6,6L9.4,6", "Minimize", () => WindowState = WindowState.Minimized));
        lights.Children.Add(Light(0x28C840, "M2.9,2.9L6.1,2.9L2.9,6.1ZM9.1,9.1L5.9,9.1L9.1,5.9Z", "Zoom", Zoom));
        lights.Children.Add(Light(0xFF5F57, "M3.3,3.3L8.7,8.7M8.7,3.3L3.3,8.7", "Close", Quit));
        Action<double> signs = o => { foreach (Button b in lights.Children) ((Grid)b.Content).Children[1].Opacity = o; };
        lights.MouseEnter += (s, e) => signs(1); lights.MouseLeave += (s, e) => signs(0);
        var top = new DockPanel(); top.Children.Add(lights); top.Children.Add(TopBar); DockPanel.SetDock(top, System.Windows.Controls.Dock.Top); LeftSide.Children.Add(top);

        root.Children.Add(shadow); root.Children.Add(Frame); root.Children.Add(rim); sheet.Margin = new Thickness(Edge); root.Children.Add(sheet); Content = root;
        Theme(Reg.Int(Pers, "AppsUseLightTheme", 0) != 0);
        Frame.MouseLeftButtonDown += (s, e) => { if (e.GetPosition(Frame).Y < 50 && e.ButtonState == MouseButtonState.Pressed) { grab = e.GetPosition(this); if (e.ClickCount == 2) { grab.X = -1; Zoom(); } else if (unzoomed == null) DragMove(); } };
        PreviewMouseMove += (s, e) => Pull(e); PreviewMouseLeftButtonUp += (s, e) => grab.X = -1;
        PreviewKeyDown += (s, e) =>
        {
            bool c = Keyboard.Modifiers == ModifierKeys.Control;
            if (e.Key == Key.Escape && sheet.Visibility == Visibility.Visible) { var f = onCancel; Dismiss(); if (f != null) f(); e.Handled = true; }
            else if (c && e.Key == Key.W) Quit(); else if (c && e.Key == Key.M) WindowState = WindowState.Minimized;
        };
        SourceInitialized += (s, e) => { var hw = new WindowInteropHelper(this).Handle; SetPropW(hw, "MacamMacApp", (IntPtr)1); Inset(); HwndSource.FromHwnd(hw).AddHook(Proc); };
        DpiChanged += (s, e) => Inset();
        LocationChanged += (s, e) => PlaceWall(); SizeChanged += (s, e) => PlaceWall();
        SystemEvents.UserPreferenceChanged += Pref; Closed += (s, e) => SystemEvents.UserPreferenceChanged -= Pref;
    }

    // ---- The wallpaper shining through the left side ----
    ImageBrush wallBrush;
    void LoadWall()
    {
        wallBrush = null; wall.Background = null; int look = Reg.Int(@"HKCU\Software\MacamMac", "macStyle", 1); if (look == 0 || look == 3 || Reg.Int(Pers, "EnableTransparency", 1) == 0) return;
        var pic = global::Win.Thumb(global::Win.WallFile, 240); if (pic == null) return;
        double w = 480, h = Math.Round(480 * SystemParameters.PrimaryScreenHeight / SystemParameters.PrimaryScreenWidth);
        var r = new Rectangle { Width = w + 120, Height = h + 120, Fill = new ImageBrush(pic) { Stretch = Stretch.UniformToFill }, Effect = new BlurEffect { Radius = 34 }, Margin = new Thickness(-60) };
        var c = new Grid { Width = w, Height = h, ClipToBounds = true }; c.Children.Add(r); c.Measure(new Size(w, h)); c.Arrange(new Rect(0, 0, w, h));
        var b = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32); b.Render(c); b.Freeze();
        wall.Background = wallBrush = new ImageBrush(b) { Stretch = Stretch.Fill, TileMode = TileMode.FlipXY }; PlaceWall();
    }
    void PlaceWall()
    {
        if (wallBrush == null || wall.ActualWidth < 1) return; double W = SystemParameters.PrimaryScreenWidth, H = SystemParameters.PrimaryScreenHeight;
        double w = Math.Min(1, wall.ActualWidth / W), h = Math.Min(1, wall.ActualHeight / H);
        wallBrush.Viewbox = new Rect(Math.Max(0, Math.Min(1 - w, ((App.Testing ? 200 : Left) + Edge) / W)), Math.Max(0, Math.Min(1 - h, (Top + Edge) / H)), w, h);
    }

    void Pref(object s, UserPreferenceChangedEventArgs e) { Dispatcher.BeginInvoke((Action)(() => { var l = Reg.Int(Pers, "AppsUseLightTheme", 0) != 0; if (l != light || e.Category == UserPreferenceCategory.Desktop) Theme(l); })); }
    public void Theme(bool l)
    {
        int look = Reg.Int(@"HKCU\Software\MacamMac", "macStyle", 1); if (look == 3) l = true;   // Leopard was always light.
        light = l; U.Theme(l, (uint)Reg.Int(@"HKCU\Software\MacamMac", "accentColor", 0x007AFF), Reg.Int(Pers, "EnableTransparency", 1) != 0, look);
        double r = new[] { 16.0, 20, 11, 6 }[look]; bool island = look == 1 && !one; Frame.CornerRadius = shadow.CornerRadius = rim.CornerRadius = new CornerRadius(r);
        // The wallpaper ends one point inside the edge line, or it shows through as a dark outline.
        if (!one) ((Grid)Frame.Child).ColumnDefinitions[0].Width = new GridLength(sideW + (island ? 14 : 0));
        left.CornerRadius = wall.CornerRadius = island ? new CornerRadius(14) : one ? new CornerRadius(r) : new CornerRadius(r, 0, 0, r); left.Margin = wall.Margin = new Thickness(island ? 7 : 0); left.BorderThickness = island ? new Thickness(1) : new Thickness(0, 0, one ? 0 : 1, 0); if (island) wall.Margin = new Thickness(8);
        LoadWall();
    }
    public bool IsLight { get { return light; } }

    // What System Settings adds.
    public virtual void Go(string id) { }
    public virtual void Refresh() { }
    public virtual string Current { get { return ""; } }
    protected virtual void Asked(string arg) { }

    static Button Light(uint c, string sign, string name, Action a)
    {
        // A pixel of room round the 14px circle: at 125% and 150% scaling its edge would be cut off.
        var g = new Grid { Width = 16, Height = 16 }; g.Children.Add(new Ellipse { Fill = U.B(c), Width = 14, Height = 14 });
        g.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(sign), Stroke = sign.Contains("Z") ? null : U.B(0x280A00, 165), Fill = sign.Contains("Z") ? U.B(0x002800, 165) : null, StrokeThickness = 1.35, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Opacity = 0, Margin = new Thickness(2) });
        var b = new Button { Style = (Style)U.Res["Bare"], Content = g, Margin = new Thickness(0, 0, 7, 0) }; AutomationProperties.SetName(b, name); b.Click += (s, e) => a(); return b;
    }
    protected static Button Tool(int glyph, string name, Action a, double size = 13)
    {
        var i = U.Icon(glyph, size, "Text"); i.HorizontalAlignment = HorizontalAlignment.Center;
        var b = new Button { Style = (Style)U.Res["Bare"], Content = i, Width = 32, Height = 28, ToolTip = name }; AutomationProperties.SetName(b, name); b.Click += (s, e) => a(); return b;
    }

    // A pane without the wallpaper shining through.
    protected void Plain() { U.Dyn(left, Border.BackgroundProperty, "Win"); }

    double maxW, maxH, minW, minH;   // Kept while the window fills the screen.
    // The one size of a fixed-size app; while it fills the screen, the size to come back to.
    protected void Fix(double w, double h)
    {
        if (unzoomed != null) { maxW = minW = w; maxH = minH = h; unzoomed = new Rect(unzoomed.Value.Left, unzoomed.Value.Top, w, h); }
        else { MaxWidth = MinWidth = Width = w; MaxHeight = MinHeight = Height = h; }
    }
    // Tells the minimize animation how wide the see-through shadow margin is, in pixels, so it leaves it out.
    void Inset() { var src = PresentationSource.FromVisual(this); if (src != null) SetPropW(new WindowInteropHelper(this).Handle, "MacamMacInset", (IntPtr)(int)Math.Round(Edge * src.CompositionTarget.TransformToDevice.M11)); }
    // Close: the window first goes down into the Dock like a minimize (the genie), then the app quits.
    void Quit()
    {
        if (App.Testing || !SystemParameters.ClientAreaAnimation || WindowState == WindowState.Minimized) { Close(); return; }
        WindowState = WindowState.Minimized; var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(950) };
        t.Tick += (s, e) => { t.Stop(); Close(); }; t.Start();
    }
    bool moving; Point grab = new Point(-1, 0);
    void Zoom() { Zoom(SystemParameters.ClientAreaAnimation && !App.Testing); }
    void Zoom(bool show)   // The green button: fill the screen, also for a fixed-size app.
    {
        if (moving) return; var from = new Rect(Left, Top, ActualWidth, ActualHeight); var w = SystemParameters.WorkArea; Rect to;
        if (unzoomed != null)
        {
            to = unzoomed.Value; Action back = () => { unzoomed = null; MaxWidth = maxW; MaxHeight = maxH; MinWidth = minW; MinHeight = minH; Place(to); };
            if (show) Grow(Rect.Offset(to, -from.Left, -from.Top), true, back); else back(); return;
        }
        maxW = MaxWidth; maxH = MaxHeight; minW = MinWidth; minH = MinHeight;   // A fixed app has all four the same size.
        MaxWidth = MaxHeight = double.PositiveInfinity; MinWidth = 0; MinHeight = 0; unzoomed = from; to = new Rect(w.Left - Edge, w.Top - Edge, w.Width + 2 * Edge, w.Height + 2 * Edge);
        if (show) Grow(Rect.Offset(from, -to.Left, -to.Top), false, null, to); Place(to);
    }
    // All four at once, so the window doesn't jump.
    void Place(Rect r)
    {
        var m = PresentationSource.FromVisual(this).CompositionTarget.TransformToDevice; int x = (int)Math.Round(r.Left * m.M11), y = (int)Math.Round(r.Top * m.M22);
        SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, x, y, (int)Math.Round(r.Width * m.M11), (int)Math.Round(r.Height * m.M22), 0x14);
    }
    // The page grows out of (or shrinks to) the small place inside the big window. Windows itself doesn't animate see-through windows like ours.
    void Grow(Rect small, bool back, Action done, Rect? size = null)
    {
        moving = true; double W = size == null ? ActualWidth : size.Value.Width, H = size == null ? ActualHeight : size.Value.Height; root.RenderTransformOrigin = new Point(0, 0);
        double x = small.Width / W, y = small.Height / H; var sc = new ScaleTransform(x, y); var mv = new TranslateTransform(small.Left, small.Top); var g = new TransformGroup(); g.Children.Add(sc); g.Children.Add(mv); root.RenderTransform = g;
        var d = new Duration(TimeSpan.FromMilliseconds(320)); Func<double, double, DoubleAnimation> a = (p, q) => new DoubleAnimation(back ? q : p, back ? p : q, d) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseInOut } };
        sc.BeginAnimation(ScaleTransform.ScaleYProperty, a(y, 1)); mv.BeginAnimation(TranslateTransform.XProperty, a(small.Left, 0)); mv.BeginAnimation(TranslateTransform.YProperty, a(small.Top, 0));
        var last = a(x, 1); last.Completed += (s, e) => { root.RenderTransform = Transform.Identity; moving = false; if (done != null) done(); }; sc.BeginAnimation(ScaleTransform.ScaleXProperty, last);
    }
    // Pulling a full-screen window by its top makes it small again, under the pointer.
    void Pull(MouseEventArgs e)
    {
        if (grab.X < 0 || unzoomed == null || moving || e.LeftButton != MouseButtonState.Pressed) return; var p = e.GetPosition(this); if (Math.Abs(p.X - grab.X) + Math.Abs(p.Y - grab.Y) < 8) return;
        grab.X = -1; var u = unzoomed.Value; unzoomed = new Rect(Left + p.X - u.Width * p.X / ActualWidth, Top + p.Y - grab.Y, u.Width, u.Height); Zoom(false); DragMove();
    }
    // For the self-check: the window fills the screen and comes back to the same place.
    public bool Zooms()
    {
        var o = new Rect(Left, Top, ActualWidth, ActualHeight); var w = SystemParameters.WorkArea; Zoom(false); UpdateLayout(); bool big = Math.Abs(ActualWidth - 2 * Edge - w.Width) < 2 && Math.Abs(ActualHeight - 2 * Edge - w.Height) < 2 && Math.Abs(Left + Edge - w.Left) < 2;
        if (!big) Console.WriteLine("zoom " + Left + "," + Top + " " + ActualWidth + "x" + ActualHeight + " of " + w); if (big) App.Shot(App.Out + "/zoomed.png"); Zoom(false); UpdateLayout(); if (big) Console.WriteLine("back " + Left + "," + Top + " " + ActualWidth + "x" + ActualHeight + " of " + o); return big && Math.Abs(ActualWidth - o.Width) < 2 && Math.Abs(ActualHeight - o.Height) < 2 && Math.Abs(Left - o.Left) < 2;
    }

    IntPtr Proc(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
    {
        if (m == 0x4A) // Another start hands over its argument.
        {
            var c = (App.Copy)Marshal.PtrToStructure(l, typeof(App.Copy)); if (c.id != (IntPtr)0x4D41 || c.size < 0 || c.size > 2000) return IntPtr.Zero;
            var p = c.size == 0 ? "" : Marshal.PtrToStringUni(c.data, c.size / 2); done = true;
            Dispatcher.BeginInvoke((Action)(() => { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); Asked(p); })); return (IntPtr)1;
        }
        if (m == 0x24 && unzoomed != null) { Marshal.WriteInt32(l, 32, 20000); Marshal.WriteInt32(l, 36, 20000); }   // Windows keeps a window no wider than the screen; our shadow goes past it.
        if (m == 0x84 && !Fixed && unzoomed == null) // The edges of the window can be dragged.
        {
            int v = (int)(l.ToInt64() & 0xFFFFFFFF); var p = PointFromScreen(new Point((short)v, (short)(v >> 16))); double r = ActualWidth - Edge, b = ActualHeight - Edge; const double k = 5;
            if (p.X < Edge || p.Y < Edge || p.X > r || p.Y > b) return IntPtr.Zero;
            bool R = p.X > r - k, B = p.Y > b - k, T = p.Y < Edge + k, L = p.X < Edge + k; int c = R && B ? 17 : L && B ? 16 : R ? 11 : L ? 10 : B ? 15 : T ? 12 : 0;
            if (c != 0) { done = true; return (IntPtr)c; }
        }
        return IntPtr.Zero;
    }

    // A small panel over the window, like a macOS alert.
    public void Ask(string head, string text, string ok, Action yes, FrameworkElement extra = null, string cancel = "Cancel", Action no = null, double wide = 290)
    {
        var p = new StackPanel { Margin = new Thickness(18) }; var t = U.T(head, 13, true, "Text", true); t.TextAlignment = TextAlignment.Center; p.Children.Add(t);
        var d = U.T(text, 12, false, "Text2", true); d.TextAlignment = TextAlignment.Center; d.Margin = new Thickness(0, 7, 0, 14); p.Children.Add(d);
        if (extra != null) { extra.Margin = new Thickness(0, 0, 0, 14); p.Children.Add(extra); }
        var g = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 }; onCancel = no;
        if (cancel != null) { var x = U.Btn(cancel, () => { Dismiss(); if (no != null) no(); }); x.Margin = new Thickness(4, 0, 4, 0); g.Children.Add(x); }
        var b = U.Btn(ok, () => { Dismiss(); if (yes != null) yes(); }, true); b.IsDefault = true; b.Margin = new Thickness(4, 0, 4, 0); g.Children.Add(b); p.Children.Add(g);
        var card = U.Dyn(new Border { Width = wide, CornerRadius = new CornerRadius(18), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = p, BorderThickness = new Thickness(1) }, Border.BackgroundProperty, "Menu");
        U.Dyn(card, Border.BorderBrushProperty, "Edge"); sheet.Children.Clear(); sheet.Children.Add(new Border { Background = U.B(0, 90), CornerRadius = new CornerRadius(14) }); sheet.Children.Add(card); sheet.Visibility = Visibility.Visible;
        KeyboardNavigation.SetTabNavigation(sheet, KeyboardNavigationMode.Cycle); Dispatcher.BeginInvoke((Action)(() => (extra ?? b).Focus()), DispatcherPriority.Input);
    }
    public void Dismiss() { onCancel = null; sheet.Visibility = Visibility.Collapsed; sheet.Children.Clear(); }
    public void Tell(string head, string text) { Ask(head, text, "OK", null, null, null); }

    // The rounded search field.
    protected static Border SearchBox(TextBox find)
    {
        var fb = U.Dyn(new Border { Height = 28, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1) }, Border.BackgroundProperty, "Ctl"); U.Dyn(fb, Border.BorderBrushProperty, "Line"); var fg = new Grid(); fb.Child = fg;
        var mag = U.Icon(0xE721, 12); mag.HorizontalAlignment = HorizontalAlignment.Left; mag.Margin = new Thickness(9, 0, 0, 0); fg.Children.Add(mag);
        var hint = U.T("Search", 13, false, "Text2"); hint.Margin = new Thickness(29, 0, 0, 1); hint.IsHitTestVisible = false; fg.Children.Add(hint);
        find.Template = (ControlTemplate)U.Res["PlainT"]; find.FontSize = 13; find.Background = Brushes.Transparent; find.BorderThickness = new Thickness(0); find.Margin = new Thickness(27, 0, 8, 1);
        U.Dyn(find, Control.ForegroundProperty, "Text"); U.Dyn(find, TextBox.CaretBrushProperty, "Text"); AutomationProperties.SetName(find, "Search"); fg.Children.Add(find);
        find.TextChanged += (s, e) => hint.Visibility = find.Text == "" ? Visibility.Visible : Visibility.Hidden; return fb;
    }
}
