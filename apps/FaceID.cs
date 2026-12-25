// Face ID: teaches this PC a face, in a panel that hangs from the notch, and opens App Lock with it ("--unlock", started by the dock).
// Everything stays here: numbers instead of pictures, encrypted for this Windows user. The password always works too.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Windows.Media.Capture;
using Windows.Media.Capture.Frames;

[assembly: System.Reflection.AssemblyTitle("Face ID")]

static class Start
{
    [STAThread]
    static int Main(string[] a)
    {
        if (a.Contains("--unlock")) return Unlock.Run(); U.RefDark = true; U.WinTone = 0x000000;
        return App.Run(a, "Face ID", x => { var w = new FaceWin(); App.Win = w; return w; }, dir => ((FaceWin)App.Win).Check(dir));
    }
}

class Known { public string Name; public List<float[]> Looks = new List<float[]>(); }

static class Faces
{
    public const string File_ = "faces.dat"; static readonly byte[] salt = Encoding.ASCII.GetBytes("Macam Mac Face ID");
    public static string Models { get { return System.IO.Path.Combine(App.Dir, "face"); } }
    public static List<Known> Load()
    {
        var f = Store.File(File_); if (!File.Exists(f)) return new List<Known>();
        try { return Read(Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(f), salt, DataProtectionScope.CurrentUser))); } catch (CryptographicException) { return new List<Known>(); } catch (FormatException) { return new List<Known>(); }
    }
    public static void Save(List<Known> l)
    {
        var f = Store.File(File_); if (l.Count > 0) Store.Bytes(File_, ProtectedData.Protect(Encoding.UTF8.GetBytes(Text(l)), salt, DataProtectionScope.CurrentUser)); else File.Delete(f); File.Delete(f + ".bak");   // A removed face is gone.
    }
    public static string Text(List<Known> l) { return string.Join("\n", l.Select(k => k.Name.Replace("\t", " ").Replace("\n", " ") + "\t" + string.Join("\t", k.Looks.Select(v => { var b = new byte[v.Length * 4]; Buffer.BlockCopy(v, 0, b, 0, b.Length); return Convert.ToBase64String(b); })))); }
    public static List<Known> Read(string s)
    {
        return s.Split('\n').Select(x => x.Split('\t')).Where(p => p.Length > 1).Select(p => new Known { Name = p[0], Looks = p.Skip(1).Select(t => { var b = Convert.FromBase64String(t); var v = new float[b.Length / 4]; Buffer.BlockCopy(b, 0, v, 0, v.Length * 4); return v; }).Where(v => v.Length == 128).ToList() }).ToList();
    }
    public static double Best(List<Known> l, float[] v) { return l.SelectMany(k => k.Looks).Select(k => FaceEngine.Like(k, v)).DefaultIfEmpty(0).Max(); }
    // The camera chosen on the page; the first one when it's gone.
    public static string Camera { get { return Reg.Str(@"HKCU\Software\MacamMac", "faceCamera", ""); } set { Reg.Set(@"HKCU\Software\MacamMac", "faceCamera", value); } }
    // App Lock's own password, kept in the dock's settings. Only compared, never shown.
    static string Pass { get { using (var h = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64)) using (var k = h.OpenSubKey(@"SOFTWARE\Windhawk\Engine\Mods\local@macos-tahoe-dock\Settings")) return k == null ? "" : k.GetValue("appLockPassword") as string ?? ""; } }
    public static bool Locked { get { return Pass != ""; } }
    public static bool Right(string typed) { var p = Pass; return p != "" && string.Equals(p, typed, StringComparison.Ordinal); }
}

class Cam : IDisposable
{
    readonly MediaCapture cap; readonly MediaFrameReader reader; readonly Action<byte[], int, int> got; readonly object one = new object(); readonly int gap; long last; bool over;
    public static List<KeyValuePair<string, string>> All() { return Files.Wait(Windows.Devices.Enumeration.DeviceInformation.FindAllAsync(Windows.Devices.Enumeration.DeviceClass.VideoCapture)).Select(d => new KeyValuePair<string, string>(d.Id, d.Name)).ToList(); }
    // Off the UI thread. Frames come on the camera's thread; those that arrive within the gap (ms), or while one is looked at, are left out.
    public Cam(string id, int gap, Action<byte[], int, int> each)
    {
        // The chosen camera opens at once; the list, which takes a while, is asked for only when it doesn't.
        this.gap = gap; got = each; Exception why = null; if (id != "") try { cap = Begin(id, MediaCaptureSharingMode.ExclusiveControl); } catch (Exception) { cap = null; }
        if (cap == null) { var l = All(); if (l.Count == 0) throw new InvalidOperationException("No camera was found."); if (l.All(x => x.Key != id)) id = l[0].Key; foreach (var m in new[] { MediaCaptureSharingMode.ExclusiveControl, MediaCaptureSharingMode.SharedReadOnly }) try { cap = Begin(id, m); why = null; break; } catch (Exception e) { why = e; } }
        if (why != null) throw why; var s = cap.FrameSources.Values.FirstOrDefault(x => x.Info.SourceKind == MediaFrameSourceKind.Color && x.Info.MediaStreamType == Windows.Media.Capture.MediaStreamType.VideoPreview) ?? cap.FrameSources.Values.FirstOrDefault(x => x.Info.SourceKind == MediaFrameSourceKind.Color); if (s == null) { cap.Dispose(); throw new InvalidOperationException("No color camera was found."); }
        reader = Files.Wait(cap.CreateFrameReaderAsync(s, Windows.Media.MediaProperties.MediaEncodingSubtypes.Bgra8)); reader.FrameArrived += Arrived; var st = Files.Wait(reader.StartAsync()); if (st != MediaFrameReaderStartStatus.Success) { Dispose(); throw new InvalidOperationException("The camera did not start (" + st + ")."); }
    }
    static MediaCapture Begin(string id, MediaCaptureSharingMode m)
    {
        var c = new MediaCapture(); try { Files.Wait(c.InitializeAsync(new MediaCaptureInitializationSettings { VideoDeviceId = id, StreamingCaptureMode = StreamingCaptureMode.Video, MemoryPreference = MediaCaptureMemoryPreference.Cpu, SharingMode = m })); return c; } catch (Exception) { c.Dispose(); throw; }
    }
    void Arrived(MediaFrameReader r, MediaFrameArrivedEventArgs a)
    {
        if (!System.Threading.Monitor.TryEnter(one)) return; try
        {
            var now = System.Diagnostics.Stopwatch.GetTimestamp() * 1000 / System.Diagnostics.Stopwatch.Frequency; if (over || now - last < gap) return; last = now; using (var f = r.TryAcquireLatestFrame())
            {
                var sb = f == null || f.VideoMediaFrame == null ? null : f.VideoMediaFrame.SoftwareBitmap; if (sb == null) return; byte[] px; int w, h;
                using (var b = Windows.Graphics.Imaging.SoftwareBitmap.Convert(sb, Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Ignore)) { w = b.PixelWidth; h = b.PixelHeight; var buf = new Windows.Storage.Streams.Buffer((uint)(w * h * 4)); b.CopyToBuffer(buf); px = new byte[buf.Length]; using (var dr = Windows.Storage.Streams.DataReader.FromBuffer(buf)) dr.ReadBytes(px); }
                Dark = FaceEngine.Middle(px, w, h) < .35; got(Dark ? Clear(px, w, h) : px, w, h);
            }
        }
        catch (Exception e) { if (!over) App.Log(e); } finally { System.Threading.Monitor.Exit(one); }
    }
    // In a dark room, or with a lamp behind: the last three pictures together have less noise, and then each part gets its own light.
    public static bool Dark; byte[] a1 = new byte[0], a2 = new byte[0];
    byte[] Clear(byte[] px, int w, int h) { var o = new byte[px.Length]; bool three = a1.Length == px.Length && a2.Length == px.Length; for (int i = 0; i < o.Length; i++) o[i] = three ? (byte)((px[i] + a1[i] + a2[i]) / 3) : px[i]; a2 = a1; a1 = px; FaceEngine.Even(o, w, h); return o; }
    public void Dispose() { lock (one) { if (over) return; over = true; } reader.Dispose(); cap.Dispose(); }
}

// Watches for a known face, without a window. 77: known; 3: none in time; 2: no face was taught; 4: no camera.
static class Unlock
{
    public const int Open = 77;
    public static int Run()
    {
        try
        {
            var l = Faces.Load(); if (l.Count == 0) return 2; int hits = 0; var done = new System.Threading.ManualResetEvent(false);
            // The models load while the camera opens.
            var ready = System.Threading.Tasks.Task.Run(() => { var e = new FaceEngine(Faces.Models); e.Warm(); return e; });
            using (new Cam(Faces.Camera, 40, (px, w, h) =>
            {
                if (ready.IsFaulted) { done.Set(); return; } if (!ready.IsCompleted) return; var e = ready.Result; var f = e.Find(px, w, h); double like = f == null || !Straight(f) ? 0 : Faces.Best(l, e.Know(px, w, h, f)); hits = Next(hits, f, like); if (hits >= 3) done.Set();
            })) {
                // Out at once: closing the camera takes almost a second, and it closes with the program anyway.
                int code = done.WaitOne(20000) ? ready.IsFaulted ? 4 : Open : 3; Environment.Exit(code); return code;
            }
        }
        catch (Exception x) { App.Log(x); return 4; }
    }
    public static bool Straight(Face f) { return Math.Abs(f.Turn) < .5; }
    // Three pictures have to agree; one that doesn't takes a step back, and a frame without a face doesn't count either way.
    public static int Next(int hits, Face f, double like) { return f == null ? hits : like >= FaceEngine.Same ? hits + 1 : Math.Max(0, hits - 1); }
}

// Learns a face: straight ahead, then with the head turned to eight sides. Side 0 is the person's own left, 2 up, 4 right, 6 down.
class Learner
{
    public static readonly string[] Side = { "slightly left", "to the top left", "slightly up", "to the top right", "slightly right", "to the bottom right", "slightly down", "to the bottom left" }, Way = { "left", "to the left", "up", "to the right", "right", "to the right", "down", "to the left" };
    public int Facing = -1;   // Where the head is turned now; -1: ahead.
    public readonly bool[] Lit = new bool[8]; public readonly List<float[]> Looks = new List<float[]>(); public string Say = "Look straight at the camera"; public bool Done;
    double nod, turn; int calm, goal; DateTime began, asked, seen;
    // How alike a picture is to what was learned so far.
    double Near(float[] v) { return Looks.Max(l => FaceEngine.Like(v, l)); }
    public void Feed(Face f, int w, int h, Func<float[]> know, DateTime now)
    {
        if (Done) return; Facing = -1; if (f == null) { Say = Cam.Dark ? "It\u2019s dark here. Turn on a light in front of you" : "Move your face into the circle"; calm = Math.Max(0, calm - 1); return; } double big = f.W / Math.Min(w, h), cx = (f.X + f.W / 2) / w; if (big < .1) { Say = "Come a little closer"; return; } if (big > .95) { Say = "Move back a little"; return; } if (Math.Max(f.P[7], f.P[9]) > h * .97) { Say = "Tilt the screen towards you a little"; return; } if (Math.Min(f.P[1], f.P[3]) < h * .03) { Say = "Tilt the screen back a little"; return; } if (cx < .12 || cx > .88) { Say = "Move to the middle"; return; }
        // The camera may sit beside or below the eyes: what the person calls straight is the middle.
        if (Looks.Count == 0) { Say = "Look straight at the camera"; if (Math.Abs(f.Turn) > .4) { calm = Math.Max(0, calm - 1); return; } nod = calm == 0 ? f.Nod : nod * .7 + f.Nod * .3; turn = calm == 0 ? f.Turn : turn * .7 + f.Turn * .3; if (++calm < 3) return; Looks.Add(know()); began = asked = seen = now; Aim(now); return; }
        double x = f.Turn - turn, y = nod - f.Nod, far = Math.Sqrt(x * x + y * y); int s = ((int)Math.Round(Math.Atan2(y, x) / (Math.PI / 4)) + 8) % 8; if (far > .15) Facing = s;
        if (far > .9) { Say = "Too far " + Way[s]; return; }
        if (far > .15 && !Lit[s]) { var v = know(); if (Near(v) > .25) { Lit[s] = true; Looks.Add(v); if (s == goal) Aim(now); } }   // Someone else's face doesn't join in.
        // Straight ahead a few more times, so that a face which hardly turns is learned too.
        else if (far <= .15 && (now - seen).TotalSeconds > .8 && more < 5) { seen = now; var v = know(); if (Near(v) > .4) { more++; Looks.Add(v); } }
        if ((now - asked).TotalSeconds > 2) Aim(now); double t = (now - began).TotalSeconds; int n = Lit.Count(z => z); if (n == 8 || (n >= 5 && t > 3) || (n >= 3 && t > 5) || (n >= 2 && t > 7) || (Looks.Count >= 5 && t > 9)) { Done = true; Say = "Done"; return; }
        Say = "Turn your head " + Side[goal];
    }
    int more;
    void Aim(DateTime now) { asked = now; for (int i = 1; i <= 8; i++) if (!Lit[(goal + i) % 8]) { goal = (goal + i) % 8; return; } }
}

// The black shape that hangs from the top of the screen, with the small curves of a notch beside its top corners.
class Hang : Decorator
{
    public const double Ear = 12;
    protected override void OnRender(DrawingContext d) { d.DrawGeometry(Brushes.Black, null, Shape_(ActualWidth, ActualHeight)); }
    static Geometry Shape_(double w, double h)
    {
        double e = Ear, r = Math.Min(42, h / 2), k = r * .36; var g = new StreamGeometry(); using (var c = g.Open())
        {
            c.BeginFigure(new Point(0, 0), true, true); c.BezierTo(new Point(e * .7, 0), new Point(e, e * .3), new Point(e, e), true, false); c.LineTo(new Point(e, h - r), true, false); c.BezierTo(new Point(e, h - k), new Point(e + k, h), new Point(e + r, h), true, false);
            c.LineTo(new Point(w - e - r, h), true, false); c.BezierTo(new Point(w - e - k, h), new Point(w - e, h - k), new Point(w - e, h - r), true, false); c.LineTo(new Point(w - e, e), true, false); c.BezierTo(new Point(w - e, e * .3), new Point(w - e * .7, 0), new Point(w, 0), true, false);
        }
        g.Freeze(); return g;
    }
}

class FaceWin : MacWin
{
    const double W = 346, Scan_ = 294, Tall = 520; const int Marks = 80; const string Sign = "M1.5,7V5.5A4,4,0,0,1,5.5,1.5H7M17,1.5H18.5A4,4,0,0,1,22.5,5.5V7M22.5,17V18.5A4,4,0,0,1,18.5,22.5H17M7,22.5H5.5A4,4,0,0,1,1.5,18.5V17M6.9,7.2V10.2M17.1,7.2V10.2M12.4,7.2L11,13.6H12.6M6.4,16.2Q12,20.6,17.6,16.2";
    static readonly Brush blue = U.B(0x409CFF), lit = U.B(0x3D7BFF), aim = U.B(0x7CC4FF), unlit = U.B(0xE9E4D8), gray = U.B(0x1C1C1E), off = U.B(0x101E38), dim = U.B(0x98989D), faint = U.B(0x5C5C60), red = U.B(0xFF6961);
    static bool Move_ { get { return SystemParameters.ClientAreaAnimation && !App.Testing; } }
    readonly Hang panel = new Hang { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Center, Width = 120 + 2 * Hang.Ear, Height = 28, ClipToBounds = true }; readonly Grid layers = new Grid();
    List<Known> known = Faces.Load(); Learner learn; Cam cam; int turn, wrong; bool leaving; DateTime wait; FaceEngine engine;
    public FaceWin() : base("Face ID", "faceid.png", W + 2 * Hang.Ear, Tall, 0)
    {
        Fixed = true; Topmost = !App.Testing; Width = W + 2 * Hang.Ear; Height = Tall; MinWidth = MinHeight = 0; WindowStartupLocation = WindowStartupLocation.Manual; Top = 0; if (!App.Testing) Left = (SystemParameters.PrimaryScreenWidth - Width) / 2;
        panel.Child = layers; var g = new Grid(); g.Children.Add(panel); Content = g; Closed += (s, e) => Off(); PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Leave(); }; if (known.Count > 0 || App.Testing) Home(); else Setup();
    }
    public override bool Zooms() { return true; }   // It hangs from the notch and has one size.

    // ---- Parts ----
    static System.Windows.Shapes.Path Glyph(double size, Brush c) { return new System.Windows.Shapes.Path { Data = Geometry.Parse(Sign), Stroke = c, StrokeThickness = size * .062, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Stretch = Stretch.Uniform, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center }; }
    static TextBlock T(string s, double size, bool bold, Brush c) { return new TextBlock { Text = s, FontSize = size, FontWeight = bold ? FontWeights.Bold : FontWeights.Normal, Foreground = c, TextWrapping = TextWrapping.Wrap }; }
    static Button Pill(string s, bool main, Action a)
    {
        var t = new TextBlock { Text = s, FontSize = 12.5, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var x = new Border { Height = 36, CornerRadius = new CornerRadius(18), Background = main ? blue : gray, Child = t }; var b = K.Bare(x, s, a); b.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        b.IsEnabledChanged += (o, e) => { x.Background = b.IsEnabled ? main ? blue : gray : off; t.Foreground = b.IsEnabled ? Brushes.White : faint; }; return b;
    }
    static Border Box(UIElement c) { return new Border { Background = gray, CornerRadius = new CornerRadius(19), Padding = new Thickness(15, 0, 13, 0), Height = 38, Child = c }; }
    static Grid Pair(Button left, Button right) { var g = new Grid { Margin = new Thickness(0, 8, 0, 0) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(9) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.Children.Add(left); Grid.SetColumn(right, 2); g.Children.Add(right); return g; }
    static StackPanel Words(string head, string sub) { var t = new StackPanel { Margin = new Thickness(8, 0, 8, 0) }; t.Children.Add(T(head, 21, true, Brushes.White)); var u = T(sub, 11, false, dim); u.Margin = new Thickness(0, 5, 0, 0); t.Children.Add(u); return t; }
    void Page(string head, string sub, UIElement body, Button left, Button right) { var s = new StackPanel { Margin = new Thickness(23, 38, 23, 24) }; s.Children.Add(Words(head, sub)); var b = new Border { Margin = new Thickness(0, 13, 0, 0), Child = body }; s.Children.Add(b); s.Children.Add(Pair(left, right)); Put(s, W); }
    // One page melts into the next while the notch takes its size.
    void Put(FrameworkElement page, double w)
    {
        if (leaving) return; Off(); page.Width = w - page.Margin.Left - page.Margin.Right; page.VerticalAlignment = VerticalAlignment.Top; page.HorizontalAlignment = HorizontalAlignment.Center; page.Measure(new Size(w, double.PositiveInfinity)); double h = page.DesiredSize.Height;
        foreach (var x in layers.Children.Cast<FrameworkElement>().ToList()) { var old = x; old.IsHitTestVisible = false; old.IsEnabled = false; if (Move_) Melt(old, false, () => layers.Children.Remove(old)); else layers.Children.Remove(old); }
        layers.Children.Add(page); if (Move_) Melt(page, true, null); Size_(w + 2 * Hang.Ear, h, null);
    }
    static void Melt(FrameworkElement x, bool comes, Action then)
    {
        var d = new Duration(TimeSpan.FromMilliseconds(comes ? 340 : 200)); var b = new System.Windows.Media.Effects.BlurEffect { Radius = comes ? 16 : 0 }; x.Effect = b; var f = new System.Windows.Media.Animation.DoubleAnimation(comes ? 0 : 1, comes ? 1 : 0, d); f.Completed += (s, e) => { if (comes) x.Effect = null; if (then != null) then(); };
        b.BeginAnimation(System.Windows.Media.Effects.BlurEffect.RadiusProperty, new System.Windows.Media.Animation.DoubleAnimation(comes ? 16 : 0, comes ? 0 : 16, d)); x.BeginAnimation(OpacityProperty, f);
    }
    void Size_(double w, double h, Action then)
    {
        if (!Move_) { panel.Width = w; panel.Height = h; if (then != null) then(); return; } var ease = new System.Windows.Media.Animation.BackEase { Amplitude = then == null ? .22 : 0, EasingMode = System.Windows.Media.Animation.EasingMode.EaseOut }; var d = new Duration(TimeSpan.FromMilliseconds(then == null ? 420 : 260));
        var a = new System.Windows.Media.Animation.DoubleAnimation(w, d) { EasingFunction = ease }; if (then != null) a.Completed += (s, e) => then(); panel.BeginAnimation(WidthProperty, a); panel.BeginAnimation(HeightProperty, new System.Windows.Media.Animation.DoubleAnimation(h, d) { EasingFunction = ease });
    }
    // Goes back into the notch.
    void Leave() { if (leaving) return; Off(); leaving = true; foreach (FrameworkElement x in layers.Children) { x.IsEnabled = false; if (Move_) Melt(x, false, null); } Size_(120 + 2 * Hang.Ear, 28, Close); }
    void Off() { turn++; var c = cam; cam = null; if (c != null) System.Threading.ThreadPool.QueueUserWorkItem(x => c.Dispose()); }

    // ---- Pages ----
    void Setup()
    {
        var top = new DockPanel(); var g = Glyph(78, blue); g.Margin = new Thickness(0, 0, 12, 0); DockPanel.SetDock(g, System.Windows.Controls.Dock.Right); top.Children.Add(g); top.Children.Add(Words("Set up Face\nRecognition", "Follow the directions\nshown on the screen")); var s = new StackPanel { Margin = new Thickness(23, 38, 23, 24) }; s.Children.Add(top);
        var b = Pair(Pill("Back", false, () => { if (known.Count > 0) Home(); else Leave(); }), Pill("Next", true, Choose)); b.Margin = new Thickness(0, 16, 0, 0); s.Children.Add(b); Put(s, W);
    }
    // Only when faces are known already: to add or remove one.
    void Home()
    {
        if (known.Count == 0) { Setup(); return; }
        var l = new StackPanel(); foreach (var k in known) { var x = k; var d = new DockPanel(); var b = K.Bare(new TextBlock { Text = "Remove", FontSize = 12, Foreground = red, Padding = new Thickness(6) }, "Remove " + k.Name, () => Ask_("Your App Lock password is required to remove a face.", Home, () => { known.Remove(x); Faces.Save(known); Home(); })); DockPanel.SetDock(b, System.Windows.Controls.Dock.Right); b.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(b); var n = T(k.Name, 12.5, true, Brushes.White); n.VerticalAlignment = VerticalAlignment.Center; n.TextWrapping = TextWrapping.NoWrap; n.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(n); var r = Box(d); if (l.Children.Count > 0) r.Margin = new Thickness(0, 8, 0, 0); l.Children.Add(r); }
        Page("Face ID", "Opens your locked apps when it sees you. The password always works too. A photo of you may fool a normal camera.", new ScrollViewer { Content = l, MaxHeight = 230, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }, Pill("Add Face", false, Setup), Pill("Done", true, Leave));
    }
    void Choose()
    {
        if (!App.Testing && !Faces.Locked) { Page("App Lock has no password", "Face ID opens the apps of App Lock. Give App Lock a password first, in the settings of the dock.", null, Pill("Back", false, Setup), Pill("Close", true, Leave)); return; }
        var said = T("Looking for cameras\u2026", 12.5, true, dim); said.VerticalAlignment = VerticalAlignment.Center; said.TextWrapping = TextWrapping.NoWrap; said.TextTrimming = TextTrimming.CharacterEllipsis; var arrows = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,4L3.5,.5L7,4M0,8L3.5,11.5L7,8"), Stroke = dim, StrokeThickness = 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, VerticalAlignment = VerticalAlignment.Center }; DockPanel.SetDock(arrows, System.Windows.Controls.Dock.Right);
        var row = new DockPanel(); row.Children.Add(arrows); row.Children.Add(said); var box = Box(row); List<KeyValuePair<string, string>> all = null; Button pick = null; Action<int> use = i => { Faces.Camera = all[i].Key; said.Text = all[i].Value + (i == 0 ? " (Default)" : ""); };
        pick = K.Bare(box, "Camera", () => K.Drop(pick, K.Menu(all.Select((x, i) => (object)K.Item(x.Value + (i == 0 ? " (Default)" : ""), () => use(i), null, x.Key == Faces.Camera)).ToArray()))); pick.HorizontalContentAlignment = HorizontalAlignment.Stretch; pick.IsEnabled = false;
        var next = Pill("Next", true, Scan); next.IsEnabled = false; Page("Select camera", "Used for Face enrollment and for unlocking your Mac", pick, Pill("Back", false, Setup), next); int t = turn;
        Action<List<KeyValuePair<string, string>>> put = l => { if (t != turn) return; if (l.Count == 0) { said.Text = "No camera was found."; return; } all = l; int i = Math.Max(0, l.FindIndex(x => x.Key == Faces.Camera)); if (App.Testing) said.Text = l[0].Value + " (Default)"; else use(i); said.Foreground = Brushes.White; pick.IsEnabled = next.IsEnabled = true; };
        if (App.Testing) put(new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("x", "HD Camera") }); else U.Async(() => Cam.All(), put, e => { if (t == turn) said.Text = e.Message; });
    }

    readonly Line[] ticks = new Line[Marks]; WriteableBitmap live; ImageBrush see; TextBlock say; Button cross; Canvas ring; UIElement face; Rectangle seen;
    void Scan()
    {
        learn = new Learner(); live = null; var s = new Grid { Margin = new Thickness(0, 34, 0, 26) }; cross = K.Bare(new Border { Background = Brushes.Transparent, Padding = new Thickness(7), Child = new TextBlock { Text = "\uE711", FontFamily = U.Icons, FontSize = 11, Foreground = Brushes.White } }, "Cancel", () => { if (known.Count > 0) Home(); else Leave(); }); cross.HorizontalAlignment = HorizontalAlignment.Right; cross.VerticalAlignment = VerticalAlignment.Top; cross.Margin = new Thickness(0, -8, 20, 0);
        var v = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center }; ring = new Canvas { Width = 220, Height = 220 }; see = new ImageBrush { Stretch = Stretch.UniformToFill, RelativeTransform = new ScaleTransform(-1, 1, .5, .5) };
        // The picture is out of focus, as in the original: enough to see how the head turns.
        seen = new Rectangle { Width = 210, Height = 210, Fill = Brushes.Black, Effect = new System.Windows.Media.Effects.BlurEffect { Radius = 13, RenderingBias = System.Windows.Media.Effects.RenderingBias.Performance } }; Canvas.SetLeft(seen, -17); Canvas.SetTop(seen, -17); var hole = new Canvas { Width = 176, Height = 176, Clip = new EllipseGeometry(new Point(88, 88), 88, 88) }; hole.Children.Add(seen); Canvas.SetLeft(hole, 22); Canvas.SetTop(hole, 22); face = hole; ring.Children.Add(hole);
        for (int i = 0; i < Marks; i++) { double a = i * 2 * Math.PI / Marks; ring.Children.Add(ticks[i] = new Line { X1 = 110 + Math.Cos(a) * 94, Y1 = 110 + Math.Sin(a) * 94, X2 = 110 + Math.Cos(a) * 104, Y2 = 110 + Math.Sin(a) * 104, Stroke = unlit, StrokeThickness = 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round }); }
        // The camera's light: green while it looks.
        v.Children.Add(ring); say = T(learn.Say, 12.5, true, Brushes.White); say.HorizontalAlignment = HorizontalAlignment.Center; say.TextAlignment = TextAlignment.Center; say.Margin = new Thickness(20, 14, 20, 0); AutomationProperties.SetLiveSetting(say, AutomationLiveSetting.Polite); v.Children.Add(say); s.Children.Add(v); s.Children.Add(cross); s.Children.Add(new Ellipse { Width = 5, Height = 5, Fill = U.B(0x32D74B), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, -22, 0, 0) });
        Put(s, Scan_); int t = turn; if (App.Testing) return;
        U.Async(() => { if (engine == null) { engine = new FaceEngine(Faces.Models); engine.Warm(); } var l = learn; return new Cam(Faces.Camera, 30, (px, w, h) => { var f = engine.Find(px, w, h); l.Feed(f, w, h, () => engine.Know(px, w, h, f), DateTime.Now); var said = l.Say; var end = l.Done; int at = l.Facing; Dispatcher.BeginInvoke((Action)(() => { if (t == turn) Paint(px, w, h, at, said, end); }), DispatcherPriority.Render); }); },
            c => { if (t == turn) cam = c; else c.Dispose(); }, e => { if (t == turn) say.Text = "The camera can't be used: " + e.Message; });
    }
    // The picture is a mirror, so the person's left is at the left; the ring turns blue where the head has been, and shows lightly where it is.
    void Paint(byte[] px, int w, int h, int at, string said, bool end)
    {
        if (live == null || live.PixelWidth != w || live.PixelHeight != h) { see.ImageSource = live = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgr32, null); seen.Fill = see; } live.WritePixels(new Int32Rect(0, 0, w, h), px, w * 4, 0); say.Text = said;
        for (int i = 0; i < Marks; i++) { bool on = end || learn.Lit[Of(i)]; int mid = i % 10; bool here = !on && at >= 0 && Of(i) == at && (mid < 2 || mid > 7); double a = i * 2 * Math.PI / Marks, r = on ? 109 : 104; ticks[i].Stroke = on ? lit : here ? aim : unlit; ticks[i].X2 = 110 + Math.Cos(a) * r; ticks[i].Y2 = 110 + Math.Sin(a) * r; } if (end) Captured();
    }
    // Which side a mark of the ring belongs to. Mark 0 is at the right, and they go round with the clock.
    public static int Of(int mark) { return (((mark + 5) / 10 % 8) + 4) % 8; }
    // The marks close to one ring, and a tick is drawn in it.
    void Captured()
    {
        Off(); int t = turn; say.Text = "Face captured"; cross.Visibility = Visibility.Hidden; face.Visibility = Visibility.Hidden; foreach (var x in ticks) x.Visibility = Visibility.Hidden; var c = new Ellipse { Width = 206, Height = 206, Stroke = blue, StrokeThickness = 11 }; Canvas.SetLeft(c, 7); Canvas.SetTop(c, 7); ring.Children.Add(c);
        var p = new System.Windows.Shapes.Path { Data = Geometry.Parse("M88,112L103,127L133,94"), Stroke = blue, StrokeThickness = 6.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round }; ring.Children.Add(p); if (App.Testing) return;
        if (Move_) { const double len = 10.3; p.StrokeDashArray = new DoubleCollection { len, 100 }; p.StrokeDashCap = PenLineCap.Round; p.StrokeDashOffset = len; p.Opacity = 0; p.BeginAnimation(Shape.StrokeDashOffsetProperty, new System.Windows.Media.Animation.DoubleAnimation(len, 0, new Duration(TimeSpan.FromMilliseconds(260))) { BeginTime = TimeSpan.FromMilliseconds(140) }); p.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(0, 1, new Duration(TimeSpan.FromMilliseconds(20))) { BeginTime = TimeSpan.FromMilliseconds(140) }); c.BeginAnimation(Shape.StrokeThicknessProperty, new System.Windows.Media.Animation.DoubleAnimation(3, 11, new Duration(TimeSpan.FromMilliseconds(160)))); }
        var wait_ = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) }; wait_.Tick += (s, e) => { wait_.Stop(); if (t == turn && !leaving) Name_(); }; wait_.Start();
    }

    TextBox name; PasswordBox pass; TextBlock bad;
    void Name_()
    {
        name = K.Plain(Environment.UserName, "Name", 12.5, true); name.Foreground = Brushes.White; name.CaretBrush = blue; name.MaxLength = 40; name.VerticalAlignment = VerticalAlignment.Center; Page("Name this face", "Used to tell enrolled faces apart when more than one person is set up on this Mac.", Box(name), Pill("Back", false, Scan), Pill("Continue", true, Confirm)); name.KeyDown += (s, e) => { if (e.Key == Key.Enter) Confirm(); }; name.SelectAll(); Dispatcher.BeginInvoke((Action)(() => name.Focus()), DispatcherPriority.Input);
    }
    void Confirm()
    {
        var called = name.Text.Trim(); if (called == "") called = "Face " + (known.Count + 1);
        Ask_("Your App Lock password is required to add a face. The face is encrypted and securely stored on your device. Face ID works entirely offline, so your face and password never leave it.", Name_, () => { known.Add(new Known { Name = called, Looks = learn.Looks }); Faces.Save(known); Leave(); });
    }
    // Asks for App Lock's password; nothing goes on without it.
    void Ask_(string why, Action back, Action then)
    {
        pass = new PasswordBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Brushes.White, CaretBrush = blue, FontSize = 13, VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(pass, "App Lock password"); var hint = T("Enter password", 12.5, false, faint); hint.VerticalAlignment = VerticalAlignment.Center; hint.IsHitTestVisible = false; hint.Margin = new Thickness(3, 0, 0, 0); var f = new Grid(); f.Children.Add(hint); f.Children.Add(pass);
        bad = T("", 11, false, red); bad.Margin = new Thickness(8, 6, 0, 0); bad.Visibility = Visibility.Collapsed; var b = new StackPanel(); b.Children.Add(Box(f)); b.Children.Add(bad); Action go = () => { if (pass.Password != "") Keep(then); }; var ok = Pill("Confirm", true, go); ok.IsEnabled = false; pass.PasswordChanged += (s, e) => { ok.IsEnabled = pass.Password != ""; hint.Visibility = pass.Password == "" ? Visibility.Visible : Visibility.Hidden; }; pass.KeyDown += (s, e) => { if (e.Key == Key.Enter) go(); };
        Page("Enter your password", why, b, Pill("Back", false, back), ok); var now = pass; Dispatcher.BeginInvoke((Action)(() => now.Focus()), DispatcherPriority.Input);
    }
    void Bad(string s) { bad.Text = s; if (bad.Visibility == Visibility.Visible) return; bad.Visibility = Visibility.Visible; Size_(W + 2 * Hang.Ear, panel.ActualHeight + 22, null); }
    void Keep(Action then)
    {
        if (DateTime.Now < wait) { Bad("Too many tries. Try again in " + (int)Math.Ceiling((wait - DateTime.Now).TotalSeconds) + " s."); return; } bool ok = Faces.Right(pass.Password); pass.Clear(); if (!ok) { if (++wrong >= 5) { wrong = 0; wait = DateTime.Now.AddSeconds(30); } Bad("Wrong password."); return; }
        wrong = 0; then();
    }

    // MACAM_CAM=1: a quarter of a minute with the real camera. Only numbers are written, no picture is kept.
    static void Look()
    {
        var e = new FaceEngine(Faces.Models); var l = new Learner(); int n = 0, none = 0; var first = DateTime.Now; double ms = 0; using (new Cam(Faces.Camera, 60, (px, w, h) => { var at = System.Diagnostics.Stopwatch.StartNew(); var f = e.Find(px, w, h); l.Feed(f, w, h, () => e.Know(px, w, h, f), DateTime.Now); ms += at.ElapsedMilliseconds; if (f == null) none++; if (n++ % 12 == 0) Console.WriteLine((int)(DateTime.Now - first).TotalMilliseconds + " ms " + w + "x" + h + (f == null ? " no face" : string.Format(System.Globalization.CultureInfo.InvariantCulture, " score {0:0.00} size {1:0.00} middle {2:0.00} turn {3:0.00} nod {4:0.00}", f.Score, f.W / Math.Min(w, h), (f.X + f.W / 2) / w, f.Turn, f.Nod)) + " lit " + l.Lit.Count(z => z) + " looks " + l.Looks.Count + ": " + l.Say); })) { while (!l.Done && (DateTime.Now - first).TotalSeconds < 25) System.Threading.Thread.Sleep(100); }
        if (l.Done) { var know = new List<Known> { new Known { Name = "", Looks = l.Looks } }; var like = new List<double>(); int hits = 0; double open = 0; first = DateTime.Now; using (new Cam(Faces.Camera, 140, (px, w, h) => { var f = e.Find(px, w, h); double v = f == null || !Unlock.Straight(f) ? 0 : Faces.Best(know, e.Know(px, w, h, f)); if (v > 0) like.Add(v); hits = Unlock.Next(hits, f, v); if (hits >= 3 && open == 0) open = (DateTime.Now - first).TotalSeconds; })) System.Threading.Thread.Sleep(7000); Console.WriteLine("unlocked after " + open.ToString("0.0") + " s, alike in " + like.Count + " pictures: " + (like.Count == 0 ? "" : like.Min().ToString("0.00") + " to " + like.Max().ToString("0.00") + ", " + like.Count(z => z >= FaceEngine.Same) + " enough")); /*T*/ }
        Console.WriteLine("done " + l.Done + " after " + (int)(DateTime.Now - first).TotalSeconds + " s, pictures " + n + ", without a face " + none + ", " + (int)(ms / Math.Max(1, n)) + " ms each");
    }

    public void Check(string dir)
    {
        // The learner, with made-up faces: every side gets its picture, and another person's doesn't count.
        Func<double, double, Face> at = (x, y) => { var f = new Face { X = 220, Y = 140, W = 200, H = 220 }; double nose = 290 + (x + 1) / 2 * 60, down = (y / 2.5 + .53) * 80; f.P = new[] { 290, 200, 350, 200, nose, 200 + down, 295, 280, 345, 280 }; return f; };
        K.Must(Math.Abs(at(.4, 0).Turn - .4) < .01 && Math.Abs(at(0, -.3).Nod + .3) < .01, "head angles"); var me = new float[128]; me[0] = 1; var you = new float[128]; you[1] = 1; var l = new Learner(); var now = DateTime.Now; l.Feed(null, 640, 480, () => me, now); K.Must(l.Say.StartsWith("Move your"), "no face"); for (int i = 0; i < 6; i++) l.Feed(at(0, 0), 640, 480, () => me, now); K.Must(l.Looks.Count == 1 && !l.Done, "straight look");
        l.Feed(at(.4, 0), 640, 480, () => you, now); K.Must(!l.Lit.Any(z => z), "another face joined in"); l.Feed(at(1, 0), 640, 480, () => me, now); K.Must(l.Say == "Too far left" && l.Facing == 0, "too far"); for (int k = 0; k < 8; k++) { double a = k * Math.PI / 4; l.Feed(at(.4 * Math.Cos(a), -.4 * Math.Sin(a)), 640, 480, () => me, now); K.Must(l.Lit[k], "side " + Learner.Side[k]); } K.Must(l.Done && l.Looks.Count == 9, "all sides");
        K.Must(Of(40) == 0 && Of(50) == 1 && Of(60) == 2 && Of(0) == 4 && Of(20) == 6 && Of(79) == 4, "marks of the ring");
        // A face that never turns, off the middle, with pictures without a face in between, is learned as well; another person's isn't.
        var q = new Learner(); var t0 = now; for (int i = 0; i < 400 && !q.Done; i++, t0 = t0.AddMilliseconds(60)) q.Feed(i % 5 == 4 ? null : at(.3, .6), 640, 480, () => me, t0); K.Must(q.Done && q.Looks.Count >= 5 && (t0 - now).TotalSeconds < 11, "a face that hardly turns"); q = new Learner(); t0 = now; for (int i = 0; i < 400; i++, t0 = t0.AddMilliseconds(60)) q.Feed(at(0, 0), 640, 480, () => i < 10 ? me : you, t0); K.Must(!q.Done && q.Looks.Count == 1, "another face was learned");
        var dark = new byte[640 * 480 * 4]; for (int i = 0; i < dark.Length; i++) dark[i] = (byte)(5 + i / 4 % 640 % 40); K.Must(FaceEngine.Middle(dark, 640, 480) < .1, "dark"); FaceEngine.Even(dark, 640, 480); K.Must(dark[39 * 4] - dark[0] > 100, "local light"); var low = at(0, 0); low.P[7] = low.P[9] = 475; q = new Learner(); q.Feed(low, 640, 480, () => me, now); K.Must(q.Say.StartsWith("Tilt"), "chin out of the picture");
        if (Environment.GetEnvironmentVariable("MACAM_CAM") == "1") { Look(); return; }
        K.Must(Unlock.Next(0, at(0, 0), .4) == 0 && Unlock.Next(2, null, 0) == 2 && Unlock.Next(2, l.Looks == null ? null : at(0, 0), .6) == 3 && Unlock.Next(2, at(0, 0), .4) == 1 && !Unlock.Straight(at(.7, 0)), "three that agree");
        var kn = new List<Known> { new Known { Name = "A\tb", Looks = { me, you } } }; Faces.Save(kn); var re = Faces.Load(); K.Must(re.Count == 1 && re[0].Name == "A b" && re[0].Looks.Count == 2 && Faces.Best(re, you) == 1 && !Encoding.UTF8.GetString(File.ReadAllBytes(Store.File(Faces.File_))).Contains("A b"), "kept encrypted"); Faces.Save(new List<Known>()); K.Must(!File.Exists(Store.File(Faces.File_)) && Faces.Load().Count == 0, "removed for good");
        K.Must(File.Exists(System.IO.Path.Combine(Faces.Models, "yunet.onnx")), "models"); var en = new FaceEngine(Faces.Models); K.Must(en.Find(new byte[640 * 480 * 4], 640, 480) == null, "a face in the dark"); K.Must(Math.Abs(en.Know(new byte[640 * 480 * 4], 640, 480, at(0, 0)).Sum(z => z * z) - 1) < .01, "face numbers");
Setup(); App.Shot(dir + "/face-start.png"); Choose(); App.Shot(dir + "/face-camera.png"); Scan(); App.Shot(dir + "/face-ready.png"); learn = l; Array.Clear(l.Lit, 3, 5); var px = new byte[640 * 480 * 4]; for (int i = 0; i < px.Length; i++) px[i] = (byte)(i / 4 % 640 / 40 * 14); Paint(px, 640, 480, 6, "Turn your head to the top right", false); App.Shot(dir + "/face-scan.png"); Paint(px, 640, 480, 6, "", true); App.Shot(dir + "/face-captured.png");
        Name_(); App.Shot(dir + "/face-name.png"); Confirm(); App.Shot(dir + "/face-password.png"); K.Must(pass.Password == "" && bad.Visibility != Visibility.Visible, "password page"); known = new List<Known> { new Known { Name = "Face 1" }, new Known { Name = "With glasses" } }; Home(); App.Shot(dir + "/face-home.png"); K.Must(layers.Children.Count == 1, "old pages gone"); bool went = false; Ask_("", Home, () => went = true); pass.Password = "not it " + Guid.NewGuid(); Keep(() => went = true); K.Must(!went && known.Count == 2 && bad.Visibility == Visibility.Visible, "a wrong password went on");
    }
}
