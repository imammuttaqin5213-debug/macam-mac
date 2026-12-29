// QuickTime Player: plays a video or sound file, with the controls over the picture.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Path = System.IO.Path;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("QuickTime Player")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "QuickTime Player", x => { var w = new QtWin(x); App.Win = w; return w; }, dir => ((QtWin)App.Win).Check(dir)); }
}

// Trims with the media editor that is part of Windows.
static class Cut
{
    public static Windows.Media.Editing.MediaClip Open(string f) { return Files.Wait(Windows.Media.Editing.MediaClip.CreateFromFileAsync(Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(Path.GetFullPath(f))))); }
    public static List<ImageSource> Strip(string f, int n)
    {
        var c = Open(f); var m = new Windows.Media.Editing.MediaComposition(); m.Clips.Add(c); var o = new List<ImageSource>(); for (int i = 0; i < n; i++) { using (var s = Files.Wait(m.GetThumbnailAsync(TimeSpan.FromSeconds(c.OriginalDuration.TotalSeconds * (i + .5) / n), 0, 60, Windows.Media.Editing.VideoFramePrecision.NearestKeyFrame))) { var r = new Windows.Storage.Streams.DataReader(s.GetInputStreamAt(0)); Files.Wait(r.LoadAsync((uint)s.Size)); var b = new byte[s.Size]; r.ReadBytes(b); var p = new BitmapImage(); p.BeginInit(); p.CacheOption = BitmapCacheOption.OnLoad; p.StreamSource = new MemoryStream(b); p.EndInit(); p.Freeze(); o.Add(p); } } return o;
    }
    public static void Save(string f, string to, TimeSpan from, TimeSpan until)
    {
        var c = Open(f); c.TrimTimeFromStart = from; c.TrimTimeFromEnd = c.OriginalDuration - until; var m = new Windows.Media.Editing.MediaComposition(); m.Clips.Add(c); var dir = Files.Wait(Windows.Storage.StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(to))); var o = Files.Wait(dir.CreateFileAsync(Path.GetFileName(to), Windows.Storage.CreationCollisionOption.GenerateUniqueName));
        var op = m.RenderToFileAsync(o, Windows.Media.Editing.MediaTrimmingPreference.Fast); while (op.Status == Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(50); if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new IOException("The trim was stopped."); var r = op.GetResults(); if (r != Windows.Media.Transcoding.TranscodeFailureReason.None) throw new IOException("Windows couldn't write the video (" + r + ").");
    }
}

static class Out
{
    // Writes the video again in another size, or only its sound.
    public static void Save(string f, string to, int kind)
    {
        var q = new[] { Windows.Media.MediaProperties.VideoEncodingQuality.HD1080p, Windows.Media.MediaProperties.VideoEncodingQuality.HD720p, Windows.Media.MediaProperties.VideoEncodingQuality.Wvga }; var p = kind == 3 ? Windows.Media.MediaProperties.MediaEncodingProfile.CreateM4a(Windows.Media.MediaProperties.AudioEncodingQuality.High) : Windows.Media.MediaProperties.MediaEncodingProfile.CreateMp4(q[kind]);
        var from = Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(f)); var dir = Files.Wait(Windows.Storage.StorageFolder.GetFolderFromPathAsync(Path.GetDirectoryName(to))); var o = Files.Wait(dir.CreateFileAsync(Path.GetFileName(to), Windows.Storage.CreationCollisionOption.GenerateUniqueName)); var r = Files.Wait(new Windows.Media.Transcoding.MediaTranscoder().PrepareFileTranscodeAsync(from, o, p)); if (!r.CanTranscode) { File.Delete(to); throw new IOException("Windows can't convert this file (" + r.FailureReason + ")."); }
        var op = r.TranscodeAsync(); while (op.Status == Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(50); if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new IOException("The export was stopped.");
    }
}
class QtWin : MacWin
{
    readonly MediaElement m = new MediaElement { LoadedBehavior = MediaState.Manual, UnloadedBehavior = MediaState.Close, Stretch = Stretch.Uniform }; readonly Slider seek, vol; readonly TextBlock now = White("0:00", 11), left = White("0:00", 11), name = U.T("", 13, true); readonly Button play; readonly Border controls, trim; readonly Grid g; readonly FrameworkElement empty, song;
    bool playing, dragging, loop, total; double speed = 1; int turn; bool flipH, flipV; DateTime moved = DateTime.Now; string file; Rect? small; double a = 0, b = 1; readonly Canvas strip = new Canvas { Height = 46, ClipToBounds = true }; readonly StackPanel frames = new StackPanel { Orientation = Orientation.Horizontal }; bool cutting; Captions caps; bool capEn; DateTime capUntil; readonly TextBlock said = White("", 21); readonly Border saidBox;
    const string Key_ = @"HKCU\Software\MacamMac";
    static TextBlock White(string t, double z) { return new TextBlock { Text = t, FontSize = z, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center }; }
    static Button Dark(Button b) { b.Foreground = Brushes.White; var t = b.Content as TextBlock; if (t != null) t.Foreground = Brushes.White; var p = b.Content as Shape; if (p != null) p.Stroke = Brushes.White; return b; }

    public QtWin(string arg) : base("QuickTime Player", "quicktime.png", 860, 540, 0)
    {
        App.Win = this; Plain(U.B(0x28282A)); name.Foreground = Brushes.White; g = new Grid { Background = Brushes.Black, ClipToBounds = true }; g.Children.Add(m); name.HorizontalAlignment = HorizontalAlignment.Center; name.VerticalAlignment = VerticalAlignment.Top; name.Margin = new Thickness(0, 15, 70, 6); name.TextTrimming = TextTrimming.CharacterEllipsis; TopBar.Children.Add(name);
        var es = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; var et = White("Open a video or sound file, or drop one here.", 14); et.Opacity = .7; et.HorizontalAlignment = HorizontalAlignment.Center; es.Children.Add(et); var er = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 60) }; foreach (var x in new[] { U.Btn("Open File\u2026", Open, true), U.Btn("New Movie Recording", () => Start_("Photo Booth")), U.Btn("New Audio Recording", Record), U.Btn("New Screen Recording", () => Start_("Screenshot")) }) { x.Margin = new Thickness(4, 0, 4, 0); x.Foreground = Brushes.White; if (er.Children.Count > 0) x.Background = U.B(0xFFFFFF, 46); er.Children.Add(x); } es.Children.Add(er); empty = es; g.Children.Add(empty);
        song = new TextBlock { Text = "\uE8D6", FontFamily = U.Icons, FontSize = 90, Foreground = U.B(0x8E8E93), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 0, 80), Visibility = Visibility.Collapsed }; g.Children.Add(song);
        seek = U.Range(0, 1, 0, v => { if (m.NaturalDuration.HasTimeSpan) m.Position = TimeSpan.FromSeconds(v); }, false, double.NaN); seek.PreviewMouseLeftButtonDown += (s, e) => dragging = true; seek.PreviewMouseLeftButtonUp += (s, e) => dragging = false; seek.Resources["Accent"] = Brushes.White; System.Windows.Automation.AutomationProperties.SetName(seek, "Position");
        vol = U.Range(0, 1, .8, v => m.Volume = v, true, 92); vol.Resources["Accent"] = Brushes.White; System.Windows.Automation.AutomationProperties.SetName(vol, "Volume"); Button mute = null; mute = Dark(Tool(0xE767, "Mute", () => { m.IsMuted = !m.IsMuted; ((TextBlock)mute.Content).Text = m.IsMuted ? "\uE74F" : "\uE767"; }, 14)); var lp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left }; lp.Children.Add(mute); lp.Children.Add(vol);
        play = Dark(Tool(0xF5B0, "Play (Space)", Toggle, 24)); var mp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; var back = Dark(Tool(0xEB9E, "Back 10 seconds", () => Skip(-10), 18)); var fwd = Dark(Tool(0xEB9D, "Forward 10 seconds", () => Skip(10), 18)); back.Content = Wind("M10,0L0,6L10,12ZM20,0L10,6L20,12Z"); fwd.Content = Wind("M0,0L10,6L0,12ZM10,0L20,6L10,12Z"); play.Margin = new Thickness(10, 0, 10, 0); mp.Children.Add(back); mp.Children.Add(play); mp.Children.Add(fwd);
        Button sh = null, sp = null; sh = Dark(Tool(ShareSign, "Share", () => K.Drop(sh, K.Menu(K.Item("Copy File", () => { if (file != null) U.Try(() => { var l = new System.Collections.Specialized.StringCollection(); l.Add(file); Clipboard.SetFileDropList(l); }); }, null, false, file != null), K.Item("Show in Finder", () => { if (file != null) U.Open("explorer.exe", "/select,\"" + file + "\""); }, null, false, file != null))))); sp = Dark(Tool("M3,3L8,8L3,13M8.5,3L13.5,8L8.5,13", "Speed and more", () => K.Drop(sp, More()))); var rp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; rp.Children.Add(Dark(Tool("M1.5,3.5H14.5V12.5H1.5ZM8,8H13.5V12H8ZM3.5,5.5L6,8M6,6V8H4", "Picture in picture", Pip))); rp.Children.Add(sh); rp.Children.Add(sp);
        var top = new Grid(); top.Children.Add(lp); top.Children.Add(mp); top.Children.Add(rp); var row = new DockPanel { Margin = new Thickness(4, 5, 4, 0) }; now.Margin = new Thickness(4, 0, 10, 0); row.Children.Add(now); left.Margin = new Thickness(10, 0, 4, 0); left.Background = Brushes.Transparent; left.MouseLeftButtonDown += (s, e) => { total = !total; Clock(); }; DockPanel.SetDock(left, Side.Right); row.Children.Add(left); row.Children.Add(seek); var st = new StackPanel(); st.Children.Add(top); st.Children.Add(row);
        controls = new Border { CornerRadius = new CornerRadius(20), Padding = new Thickness(14, 10, 14, 11), Margin = new Thickness(40, 0, 40, 26), VerticalAlignment = VerticalAlignment.Bottom, MaxWidth = 460, Child = st, Background = new SolidColorBrush(Color.FromArgb(205, 44, 40, 48)), BorderThickness = new Thickness(1), BorderBrush = U.B(0xFFFFFF, 28) }; g.Children.Add(controls); m.Volume = .8;
        var td = new DockPanel(); var tp = Dark(Tool(0xF5B0, "Play the trimmed part", () => { m.Position = At(a); if (!playing) Toggle(); }, 22)); td.Children.Add(tp); var tb = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) }; tb.Children.Add(U.Btn("Trim", Trim_, true)); var tc = U.Btn("Cancel", () => Trimming(false)); tc.Margin = new Thickness(0, 5, 0, 0); tb.Children.Add(tc); DockPanel.SetDock(tb, Side.Right); td.Children.Add(tb); strip.Margin = new Thickness(8, 0, 0, 0); td.Children.Add(strip); strip.SizeChanged += (s, e) => Handles(); trim = new Border { CornerRadius = new CornerRadius(18), Padding = new Thickness(10, 9, 12, 9), Margin = new Thickness(40, 0, 40, 26), VerticalAlignment = VerticalAlignment.Bottom, Child = td, Background = new SolidColorBrush(Color.FromArgb(225, 34, 34, 36)), Visibility = Visibility.Collapsed }; trim.Resources["Text"] = Brushes.White; trim.Resources["Ctl"] = U.B(0xFFFFFF, 36); trim.Resources["Edge"] = Brushes.Transparent; g.Children.Add(trim); strip.Background = Brushes.Transparent; strip.MouseLeftButtonDown += Grab; strip.MouseMove += Pull; strip.MouseLeftButtonUp += (s, e) => { hold = 0; strip.ReleaseMouseCapture(); };
        said.TextWrapping = TextWrapping.Wrap; said.TextAlignment = TextAlignment.Center; said.FontWeight = FontWeights.SemiBold; saidBox = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 5, 12, 7), Background = U.B(0x000000, 170), Child = said, MaxWidth = 720, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(30, 0, 30, 34), Visibility = Visibility.Collapsed, IsHitTestVisible = false }; g.Children.Insert(g.Children.IndexOf(controls), saidBox); Closed += (s, e) => { if (caps != null) caps.Stop(); };
        LeftSide.Children.Add(new Border { Margin = new Thickness(1, 0, 1, 1), CornerRadius = new CornerRadius(0, 0, 13, 13), Background = Brushes.Black, Padding = new Thickness(0, 0, 0, 1), Child = g }); g.SizeChanged += (s, e) => g.Clip = new RectangleGeometry(new Rect(0, -20, g.ActualWidth, g.ActualHeight + 20), 13, 13);
        m.MediaOpened += (s, e) => { empty.Visibility = Visibility.Collapsed; song.Visibility = m.HasVideo ? Visibility.Collapsed : Visibility.Visible; if (m.NaturalDuration.HasTimeSpan) seek.Maximum = Math.Max(.1, m.NaturalDuration.TimeSpan.TotalSeconds); if (m.NaturalVideoWidth > 0 && WindowState == WindowState.Normal && !App.Testing && small == null) { var w0 = SystemParameters.WorkArea; double k = Math.Min(1, Math.Min(w0.Width * .8 / m.NaturalVideoWidth, (w0.Height * .85 - 40) / m.NaturalVideoHeight)); Width = Math.Max(560, m.NaturalVideoWidth * k) + 2 * Edge; Height = Math.Max(300, m.NaturalVideoHeight * k) + 2 * Edge + 38; } };
        m.MediaEnded += (s, e) => { m.Position = TimeSpan.Zero; if (loop) { m.Play(); return; } playing = false; m.Pause(); Icon_(); }; m.MediaFailed += (s, e) => { playing = false; Icon_(); empty.Visibility = Visibility.Visible; Tell("This file can't be played", e.ErrorException.Message); };
        K.Every(200, Clock); MouseMove += (s, e) => moved = DateTime.Now; AllowDrop = true; Drop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null && f.Length > 0) Load(f[0]); }; g.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2 && e.OriginalSource is MediaElement) Full(); else if (small != null && e.OriginalSource is MediaElement) DragMove(); };
        PreviewKeyDown += (s, e) => { bool c = Keyboard.Modifiers == ModifierKeys.Control; if (e.Key == Key.Space) Toggle(); else if (e.Key == Key.Left) Skip(-5); else if (e.Key == Key.Right) Skip(5); else if (e.Key == Key.Up) vol.Value = Math.Min(1, vol.Value + .05); else if (e.Key == Key.Down) vol.Value = Math.Max(0, vol.Value - .05); else if (c && e.Key == Key.O) Open(); else if (c && e.Key == Key.T) Trimming(true); else if (c && e.Key == Key.I) Inspect(); else if (c && e.Key == Key.L) loop = !loop; else if (e.Key == Key.Escape && cutting) Trimming(false); else if (e.Key == Key.F) Full(); else return; e.Handled = true; };
        if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) Load(arg);
    }
    protected override void Asked(string arg) { if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) Load(arg); }
    void Full() { WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }
    static UIElement Wind(string d) { return new System.Windows.Shapes.Path { Data = Geometry.Parse(d), Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; }
    void Clock()
    {
        if (!dragging && m.Source != null && m.NaturalDuration.HasTimeSpan) { U.Show(seek, seek.Maximum, m.Position.TotalSeconds); now.Text = Files.Time(m.Position); var d = m.NaturalDuration.TimeSpan; left.Text = total ? Files.Time(d) : "-" + Files.Time(d - m.Position); if (cutting && playing && m.Position.TotalSeconds >= At(b).TotalSeconds) { m.Pause(); playing = false; Icon_(); } }
        controls.Opacity = playing && m.HasVideo && (DateTime.Now - moved).TotalSeconds > 2.5 && !controls.IsMouseOver ? 0 : 1; controls.IsHitTestVisible = controls.Opacity > 0; Cursor = controls.Opacity == 0 && g.IsMouseOver ? Cursors.None : null; Say();
    }
    // ---- Subtitles: always, only while the sound is off, or for a moment after a step back ----
    static bool Cap(string k) { return !App.Testing && Reg.Int(Key_, k, 0) != 0; }
    void Say()
    {
        bool want = file != null && !cutting && (Cap("capOn") || Cap("capMuted") && (m.IsMuted || m.Volume < .01) || Cap("capBack") && DateTime.Now < capUntil); if (want && caps == null && Captions.Ready && File.Exists(file)) { capEn = Cap("capEnglish"); caps = new Captions(file, capEn); }
        var t = want && caps != null ? caps.Done && caps.Error != "" && caps.Count == 0 ? "The subtitles couldn't be made: " + caps.Error : caps.At(m.Position.TotalSeconds) : ""; if (said.Text != t) { said.Text = t; saidBox.Visibility = t == "" ? Visibility.Collapsed : Visibility.Visible; } saidBox.Margin = new Thickness(30, 0, 30, controls.Opacity > 0 ? 130 : 34);
    }
    void NoCaps() { if (caps != null) caps.Stop(); caps = null; }
    MenuItem Subtitles()
    {
        var s = new MenuItem { Header = "Subtitles", IsEnabled = file != null }; if (!Captions.Ready) { s.Items.Add(K.Item("The voice helper isn't installed", () => { }, null, false, false)); return s; } Action<string, string> row = (n, k) => s.Items.Add(K.Item(n, () => Reg.Set(Key_, k, Cap(k) ? 0 : 1), null, Cap(k))); s.Items.Add(K.Item("Off", () => Reg.Set(Key_, "capOn", 0), null, !Cap("capOn"))); s.Items.Add(K.Item("Automatic", () => { Reg.Set(Key_, "capOn", 1); if (capEn) NoCaps(); Reg.Set(Key_, "capEnglish", 0); }, null, Cap("capOn") && !Cap("capEnglish"))); s.Items.Add(K.Item("Translated to English", () => { Reg.Set(Key_, "capOn", 1); Reg.Set(Key_, "capEnglish", 1); if (!capEn) NoCaps(); }, null, Cap("capOn") && Cap("capEnglish"))); s.Items.Add(new Separator()); row("Show When Muted", "capMuted"); row("Show on Skip Back", "capBack"); return s;
    }
    TimeSpan At(double k) { return m.NaturalDuration.HasTimeSpan ? TimeSpan.FromSeconds(m.NaturalDuration.TimeSpan.TotalSeconds * k) : TimeSpan.Zero; }
    void Start_(string app) { var f = Path.Combine(App.Dir, app + ".exe"); if (File.Exists(f)) U.Open(f); else Tell(app + " isn't installed", "Install the Macam Mac apps again."); }
    ContextMenu More()
    {
        bool on = file != null; var s = new MenuItem { Header = "Playback Speed" }; foreach (var x in new[] { .5, .75, 1, 1.25, 1.5, 2 }) { var v = x; s.Items.Add(K.Item(x.ToString("0.##", K.En) + "\u00D7", () => { speed = v; m.SpeedRatio = v; }, null, speed == v)); } var n = new MenuItem { Header = "New" }; n.Items.Add(K.Item("Movie Recording", () => Start_("Photo Booth"))); n.Items.Add(K.Item("Audio Recording", Record)); n.Items.Add(K.Item("Screen Recording", () => Start_("Screenshot")));
        var xp = new MenuItem { Header = "Export As", IsEnabled = on }; for (int i = 0; i < 4; i++) { int k = i; xp.Items.Add(K.Item(new[] { "1080p\u2026", "720p\u2026", "480p\u2026", "Audio Only\u2026" }[i], () => Export(k), null, false, i == 3 || m.HasVideo)); }
        return K.Menu(s, Subtitles(), K.Item("Loop", () => loop = !loop, "Ctrl+L", loop), new Separator(), K.Item("Trim\u2026", () => Trimming(true), "Ctrl+T", false, on), K.Item("Rotate Left", () => Turn(-90), null, false, on && m.HasVideo), K.Item("Rotate Right", () => Turn(90), null, false, on && m.HasVideo), K.Item("Flip Horizontal", () => { flipH = !flipH; Turn(0); }, null, flipH, on && m.HasVideo), K.Item("Flip Vertical", () => { flipV = !flipV; Turn(0); }, null, flipV, on && m.HasVideo), xp, K.Item("Enter Full Screen", Full, "F"), K.Item("Show Movie Inspector", Inspect, "Ctrl+I", false, on), new Separator(), n, K.Item("Open File\u2026", Open, "Ctrl+O"));
    }
    void Turn(int d) { turn = (turn + d + 360) % 360; var t = new TransformGroup(); t.Children.Add(new ScaleTransform(flipH ? -1 : 1, flipV ? -1 : 1)); t.Children.Add(new RotateTransform(turn)); m.LayoutTransform = t; }
    void Export(int k)
    {
        var f = file; var d = new Microsoft.Win32.SaveFileDialog { FileName = Path.GetFileNameWithoutExtension(f), Filter = k == 3 ? "Audio|*.m4a" : "Movie|*.mp4" }; if (d.ShowDialog(this) != true) return; if (string.Equals(d.FileName, f, StringComparison.OrdinalIgnoreCase)) { Tell("Choose another name", "The original can't be replaced while it is open."); return; } var to = d.FileName; if (File.Exists(to)) to = Files.Fresh(Path.GetDirectoryName(to), Path.GetFileNameWithoutExtension(to), Path.GetExtension(to));
        name.Text = "Exporting\u2026"; U.Async(() => { Out.Save(f, to, k); return 0; }, r => { name.Text = Path.GetFileName(file); Tell("Exported", Path.GetFileName(to)); }, e => { name.Text = Path.GetFileName(file); Tell("It can't be exported", e.Message); });
    }
    // The window itself becomes a small one in the corner, in front of everything.
    void Pip()
    {
        if (small != null) { var r = small.Value; small = null; Topmost = false; MinWidth = 640; MinHeight = 420; Left = r.X; Top = r.Y; Width = r.Width; Height = r.Height; controls.Margin = new Thickness(40, 0, 40, 26); return; }
        if (WindowState != WindowState.Normal) WindowState = WindowState.Normal; small = new Rect(Left, Top, ActualWidth, ActualHeight); MinWidth = 320; MinHeight = 200; double k = m.NaturalVideoWidth > 0 ? (double)m.NaturalVideoHeight / m.NaturalVideoWidth : .5625; Width = 420 + 2 * Edge; Height = 420 * k + 38 + 2 * Edge; var w = SystemParameters.WorkArea; Left = w.Right - Width + Edge - 16; Top = w.Bottom - Height + Edge - 16; Topmost = true; controls.Margin = new Thickness(10, 0, 10, 10);
    }
    void Inspect()
    {
        if (file == null) return; var f = new FileInfo(file); if (!f.Exists) return; var rows = new List<string> { "Source", f.FullName, "Data size", global::Win.Size(f.Length), "Duration", m.NaturalDuration.HasTimeSpan ? Files.Time(m.NaturalDuration.TimeSpan) : "", "Created", f.CreationTime.ToString("g", K.Loc) }; if (m.NaturalVideoWidth > 0) rows.AddRange(new[] { "Resolution", m.NaturalVideoWidth + " \u00D7 " + m.NaturalVideoHeight, "Current size", (int)m.ActualWidth + " \u00D7 " + (int)m.ActualHeight }); if (m.NaturalDuration.HasTimeSpan && m.NaturalDuration.TimeSpan.TotalSeconds > 0) rows.AddRange(new[] { "Data rate", (f.Length * 8 / m.NaturalDuration.TimeSpan.TotalSeconds / 1e6).ToString("0.00", K.En) + " Mbit/s" }); bool v = m.HasVideo;
        U.Async(() => { var o = new List<string>(); if (v) try { var p = Cut.Open(f.FullName).GetVideoEncodingProperties(); o.AddRange(new[] { "Video format", p.Subtype, "Encoded FPS", ((double)p.FrameRate.Numerator / Math.Max(1, p.FrameRate.Denominator)).ToString("0.##", K.En) }); } catch (Exception) { } return o; }, o => { rows.AddRange(o); Ask("Inspector", f.Name, "OK", () => { }, X.Info(rows.ToArray()), null, null, 440); });
    }

    // ---- Trim ----
    int hold;
    void Trimming(bool on)
    {
        if (on && (file == null || !m.NaturalDuration.HasTimeSpan)) return; cutting = on; a = 0; b = 1; trim.Visibility = on ? Visibility.Visible : Visibility.Collapsed; controls.Visibility = on ? Visibility.Collapsed : Visibility.Visible; if (!on) return; if (playing) Toggle(); frames.Children.Clear(); Handles(); if (!m.HasVideo) return; var f = file; U.Async(() => Cut.Strip(f, 10), p => Frames(p), e => App.Log(e));
    }
    void Frames(List<ImageSource> p) { frames.Children.Clear(); foreach (var i in p) frames.Children.Add(new Border { Background = new ImageBrush(i) { Stretch = Stretch.UniformToFill } }); Handles(); }
    void Handles()
    {
        strip.Children.Clear(); double w = strip.ActualWidth, h = strip.Height; if (w < 40) return; strip.Children.Add(new Border { Width = w, Height = h, Background = U.B(0x3A3A3C), CornerRadius = new CornerRadius(5) }); foreach (Border f in frames.Children) { f.Width = w / frames.Children.Count; f.Height = h; } strip.Children.Add(frames); double x = a * w, y = b * w; Action<double, double> dim = (l, r) => { if (r <= l) return; var d = new Rectangle { Width = r - l, Height = h, Fill = U.B(0x000000, 150) }; Canvas.SetLeft(d, l); strip.Children.Add(d); }; dim(0, x); dim(y, w);
        var box = new Border { Width = Math.Max(24, y - x), Height = h, BorderBrush = U.B(0xFFCC00), BorderThickness = new Thickness(11, 3, 11, 3), CornerRadius = new CornerRadius(5) }; Canvas.SetLeft(box, x); strip.Children.Add(box); foreach (var k in new[] { x + 4.5, y - 6.5 }) { var l = new Rectangle { Width = 2, Height = 16, Fill = U.B(0x7A5C00) }; Canvas.SetLeft(l, k); Canvas.SetTop(l, h / 2 - 8); strip.Children.Add(l); }
    }
    void Grab(object s, MouseButtonEventArgs e) { double k = e.GetPosition(strip).X / strip.ActualWidth; hold = Math.Abs(k - a) <= Math.Abs(k - b) ? 1 : 2; strip.CaptureMouse(); Pull(s, e); }
    void Pull(object s, MouseEventArgs e) { if (hold == 0) return; double k = Math.Max(0, Math.Min(1, e.GetPosition(strip).X / strip.ActualWidth)), gap = Math.Min(.5, .2 / Math.Max(.2, seek.Maximum)); if (hold == 1) a = Math.Min(k, b - gap); else b = Math.Max(k, a + gap); m.Position = At(hold == 1 ? a : b); Handles(); }
    void Trim_()
    {
        if (a <= 0 && b >= 1) { Trimming(false); return; } var f = file; var from = At(a); var until = At(b); var to = Files.Fresh(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f) + " (Trimmed)", ".mp4"); Trimming(false); name.Text = "Trimming\u2026"; U.Async(() => { Cut.Save(f, to, from, until); return 0; }, r => { Load(to); Tell("Saved as a new file", Path.GetFileName(to) + "\nThe original stays as it is."); }, e => { name.Text = Path.GetFileName(f); Tell("It can't be trimmed", e.Message); });
    }

    // ---- Audio recording ----
    [DllImport("winmm", CharSet = CharSet.Unicode)] static extern int mciSendStringW(string cmd, System.Text.StringBuilder ret, int len, IntPtr h);
    static string Mci(string c) { var o = new System.Text.StringBuilder(128); return mciSendStringW(c, o, 128, IntPtr.Zero) == 0 ? o.ToString() : null; }
    void Record()
    {
        bool on = false; DateTime from = DateTime.Now; var t = U.T("--:--", 13, false, "Text2"); var z = U.T("Zero KB", 13, false, "Text2"); var bars = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; for (int i = 0; i < 30; i++) bars.Children.Add(new Rectangle { Width = 4, Height = 14, Margin = new Thickness(1, 0, 1, 0), Fill = U.B(0x808080, 110) }); var d = new DockPanel { Margin = new Thickness(4, 6, 4, 14) }; d.Children.Add(t); DockPanel.SetDock(z, Side.Right); d.Children.Add(z); d.Children.Add(bars);
        var dot = new Border { Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Background = U.B(0xFF3B30) }; Action stop = null; DispatcherTimer k = null; var rec = K.Bare(new Border { Width = 42, Height = 42, CornerRadius = new CornerRadius(21), Background = U.B(0xD9D9DE), Child = dot, HorizontalAlignment = HorizontalAlignment.Center }, "Record", () => { if (on) { stop(); return; } if (Mci("open new type waveaudio alias qt") == null) { Dismiss(); Tell("Can't record", "Windows found no microphone, or it isn't allowed to be used."); return; } Mci("set qt bitspersample 16 channels 1 samplespersec 44100 bytespersec 88200 alignment 2"); if (Mci("record qt") == null) { Mci("close qt"); Dismiss(); Tell("Can't record", "Check the microphone and its permission in Windows Settings."); return; } on = true; from = DateTime.Now; dot.Width = dot.Height = 14; dot.CornerRadius = new CornerRadius(3); }); rec.HorizontalAlignment = HorizontalAlignment.Center;
        k = K.Every(100, () => { if (!on) return; var s = DateTime.Now - from; t.Text = s.ToString(@"mm\:ss"); z.Text = global::Win.Size((long)(s.TotalSeconds * 88200)); int l; int.TryParse(Mci("status qt level") ?? "0", out l); for (int i = 0; i < 30; i++) ((Rectangle)bars.Children[i]).Fill = i < l * 30 / 128 ? U.B(i > 24 ? 0xFF3B30u : i > 18 ? 0xFFCC00u : 0x34C759u) : U.B(0x808080, 110); }); stop = () => { k.Stop(); on = false; var f = Files.Fresh(Files.Folder(Environment.SpecialFolder.MyMusic), "Audio Recording " + from.ToString("yyyy-MM-dd HH.mm"), ".wav"); Mci("stop qt"); bool ok = Mci("save qt \"" + f + "\"") != null; Mci("close qt"); Dismiss(); if (ok && File.Exists(f)) { Load(f); Toggle(); } else Tell("The recording wasn't saved", "Windows couldn't write the file."); };
        var p = new StackPanel(); p.Children.Add(d); p.Children.Add(rec); Ask("Audio Recording", "", "Close", () => { k.Stop(); if (on) stop(); }, p, null, null, 360);
    }

    void Open() { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Movies and sound|" + string.Join(";", Files.Video.Concat(Files.Audio).Select(x => "*" + x)) + "|All files|*.*" }; if (d.ShowDialog(this) == true) Load(d.FileName); }
    public void Load(string f) { if (cutting) Trimming(false); NoCaps(); file = f; turn = 0; flipH = flipV = false; m.LayoutTransform = null; name.Text = Path.GetFileName(f); Title = name.Text + " - QuickTime Player"; m.Source = new Uri(f); m.SpeedRatio = speed; playing = true; m.Play(); Icon_(); }
    void Toggle() { if (m.Source == null) { Open(); return; } playing = !playing; if (playing) m.Play(); else m.Pause(); Icon_(); }
    void Icon_() { ((TextBlock)play.Content).Text = playing ? "\uF8AE" : "\uF5B0"; System.Windows.Automation.AutomationProperties.SetName(play, playing ? "Pause" : "Play"); }
    void Skip(double s) { if (s < 0) capUntil = DateTime.Now.AddSeconds(30); if (m.NaturalDuration.HasTimeSpan) m.Position = TimeSpan.FromSeconds(Math.Max(0, Math.Min(m.NaturalDuration.TimeSpan.TotalSeconds, m.Position.TotalSeconds + s))); }

    public void Check(string dir)
    {
        K.Must(play.Content is TextBlock, "play button"); K.Must(Files.Time(TimeSpan.FromSeconds(3725)) == "1:02:05" && Files.Time(TimeSpan.FromSeconds(65)) == "1:05", "time"); App.Shot(dir + "/quicktime-empty.png"); empty.Visibility = Visibility.Collapsed; name.Text = "Liburan.mp4"; now.Text = "0:42"; left.Text = "-2:18"; seek.Value = .24; said.Text = "Selamat pagi, kita berangkat sekarang."; saidBox.Visibility = Visibility.Visible; saidBox.Margin = new Thickness(30, 0, 30, 130); App.Shot(dir + "/quicktime.png"); saidBox.Visibility = Visibility.Collapsed; said.Text = "";
        // A small film from still pictures: strip, trim and length.
        var tmp = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "macam-qt-" + Guid.NewGuid().ToString("N"))).FullName; try
        {
            var px = new byte[320 * 180 * 4]; for (int i = 0; i < px.Length; i += 4) { px[i] = (byte)(i / 4 % 320 * 255 / 320); px[i + 1] = 120; px[i + 2] = 200; px[i + 3] = 255; } Files.Save(BitmapSource.Create(320, 180, 96, 96, PixelFormats.Bgra32, null, px, 1280), tmp + "\\a.png"); var c = new Windows.Media.Editing.MediaComposition(); c.Clips.Add(Files.Wait(Windows.Media.Editing.MediaClip.CreateFromImageFileAsync(Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(tmp + "\\a.png")), TimeSpan.FromSeconds(4)))); var o = Files.Wait(Files.Wait(Windows.Storage.StorageFolder.GetFolderFromPathAsync(tmp)).CreateFileAsync("film.mp4")); var op = c.RenderToFileAsync(o); while (op.Status == Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(50); K.Must(op.Status == Windows.Foundation.AsyncStatus.Completed, "film");
            Frames(Cut.Strip(tmp + "\\film.mp4", 6)); K.Must(frames.Children.Count == 6, "strip"); trim.Visibility = Visibility.Visible; controls.Visibility = Visibility.Collapsed; a = .1; b = .8; Handles(); App.Shot(dir + "/quicktime-trim.png"); Cut.Save(tmp + "\\film.mp4", tmp + "\\cut.mp4", TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(3)); var len = Cut.Open(tmp + "\\cut.mp4").OriginalDuration.TotalSeconds; K.Must(len > 1.5 && len < 3.6, "trim length " + len); Out.Save(tmp + "\\film.mp4", tmp + "\\small.mp4", 2); K.Must(new FileInfo(tmp + "\\small.mp4").Length > 1000 && Cut.Open(tmp + "\\small.mp4").GetVideoEncodingProperties().Height == 480, "export size"); flipH = true; Turn(0); K.Must(((TransformGroup)m.LayoutTransform).Value.M11 == -1, "flip"); flipH = false; Turn(0);
        }
        finally { try { Directory.Delete(tmp, true); } catch (IOException) { } }
    }
}
