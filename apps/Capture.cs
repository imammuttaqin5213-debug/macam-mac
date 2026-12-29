// Records the screen with the free program ffmpeg, together with what the PC plays and what the microphone hears.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

// One sound source, written down as raw samples. Windows sends nothing while it is quiet: the gaps are filled, so that picture and sound stay together.
class Wire
{
    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IEnum { [PreserveSig] int All(int flow, int mask, out IntPtr o); [PreserveSig] int Default(int flow, int role, out IDev d); }
    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IDev { [PreserveSig] int Activate(ref Guid id, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IClient { [PreserveSig] int Initialize(int share, int flags, long dur, long per, IntPtr fmt, IntPtr s); [PreserveSig] int Size(out uint n); [PreserveSig] int Latency(out long l); [PreserveSig] int Padding(out uint n); [PreserveSig] int Supported(int share, IntPtr f, out IntPtr c); [PreserveSig] int Mix(out IntPtr f); [PreserveSig] int Period(out long a, out long b); [PreserveSig] int Start(); [PreserveSig] int Stop(); [PreserveSig] int Reset(); [PreserveSig] int Event(IntPtr h); [PreserveSig] int Service(ref Guid id, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
    [ComImport, Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface ICapture { [PreserveSig] int Get(out IntPtr data, out uint frames, out uint flags, out ulong pos, out ulong qpc); [PreserveSig] int Release(uint n); [PreserveSig] int Next(out uint n); }
    static void Ok(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }

    public string File, Format; public int Rate, Channels; public Exception Error; volatile bool stop; readonly Thread run; readonly ManualResetEvent ready = new ManualResetEvent(false);
    // mic: the microphone; otherwise everything that the PC plays.
    public Wire(bool mic, string file) { File = file; run = new Thread(() => { try { Run(mic); } catch (Exception e) { Error = e; } ready.Set(); }) { IsBackground = true }; run.SetApartmentState(ApartmentState.MTA); run.Start(); ready.WaitOne(4000); }
    void Run(bool mic)
    {
        var en = (IEnum)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); IDev d; Ok(en.Default(mic ? 1 : 0, 0, out d)); var ic = typeof(IClient).GUID; object o; Ok(d.Activate(ref ic, 23, IntPtr.Zero, out o)); var c = (IClient)o; IntPtr f; Ok(c.Mix(out f)); Channels = Marshal.ReadInt16(f, 2); Rate = Marshal.ReadInt32(f, 4); int block = Marshal.ReadInt16(f, 12), bits = Marshal.ReadInt16(f, 14); Format = bits == 16 ? "s16le" : bits == 24 ? "s24le" : "f32le";
        Ok(c.Initialize(0, mic ? 0 : 0x20000, 5000000, 0, f, IntPtr.Zero)); Marshal.FreeCoTaskMem(f); var ig = typeof(ICapture).GUID; Ok(c.Service(ref ig, out o)); var cap = (ICapture)o;
        using (var w = System.IO.File.Create(File))
        {
            var buf = new byte[block * Rate]; var quiet = new byte[block * Rate / 10]; Ok(c.Start()); var t = Stopwatch.StartNew(); long done = 0; ready.Set();
            for (bool last = false; ; )
            {
                uint n; while (cap.Next(out n) >= 0 && n > 0) { IntPtr p; uint flags; ulong a, b; if (cap.Get(out p, out n, out flags, out a, out b) < 0 || n == 0) break; int len = (int)n * block; if (len > buf.Length) buf = new byte[len]; if ((flags & 2) != 0) Array.Clear(buf, 0, len); else Marshal.Copy(p, buf, 0, len); cap.Release(n); w.Write(buf, 0, len); done += n; }
                long due = (long)(t.Elapsed.TotalSeconds * Rate); if (last) { while (done < due) { int m = (int)Math.Min(due - done, quiet.Length / block); w.Write(quiet, 0, m * block); done += m; } break; } if (due - done > Rate / 5) { w.Write(quiet, 0, quiet.Length); done += quiet.Length / block; } last = stop; if (!last) Thread.Sleep(10);
            }
            c.Stop();
        }
    }
    public void Stop() { stop = true; run.Join(3000); }
    public double Seconds { get { return Rate == 0 || !System.IO.File.Exists(File) ? 0 : new FileInfo(File).Length / (double)(Rate * Channels * (Format == "s16le" ? 2 : Format == "s24le" ? 3 : 4)); } }
}

class Film
{
    static string tool;
    public static string Tool { get { if (tool == null) { var l = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Concat(new[] { System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Links"), System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"ffmpeg\bin") }); tool = l.Where(p => p.Trim() != "" && p.IndexOfAny(System.IO.Path.GetInvalidPathChars()) < 0).Select(p => System.IO.Path.Combine(p.Trim(), "ffmpeg.exe")).FirstOrDefault(File.Exists) ?? ""; } return tool; } }
    readonly string dir = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "macam-film-" + Guid.NewGuid().ToString("N"))).FullName; readonly List<Wire> wires = new List<Wire>(); readonly Process p; string said = ""; public readonly DateTime From = DateTime.Now;
    static Process Run(string args, bool ask) { return Process.Start(new ProcessStartInfo(Tool, "-hide_banner -y -loglevel error -stats_period 1 " + args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardError = true }); }
    public Film(Int32Rect r, bool pointer, bool system, bool mic)
    {
        int w = Math.Max(16, r.Width & ~1), h = Math.Max(16, r.Height & ~1); if (system) wires.Add(new Wire(false, dir + "\\pc.raw")); if (mic) wires.Add(new Wire(true, dir + "\\mic.raw")); var bad = wires.FirstOrDefault(x => x.Error != null); if (bad != null) { foreach (var x in wires) x.Stop(); Clean(); throw new InvalidOperationException("The sound can't be recorded. " + bad.Error.Message); }
        p = Run("-f gdigrab -framerate 30 -draw_mouse " + (pointer ? 1 : 0) + " -offset_x " + r.X + " -offset_y " + r.Y + " -video_size " + w + "x" + h + " -i desktop -c:v libx264 -preset veryfast -crf 20 -pix_fmt yuv420p \"" + dir + "\\film.mp4\"", true); p.ErrorDataReceived += (s, e) => { if (e.Data != null) said = e.Data; }; p.BeginErrorReadLine();
    }
    public bool Alive { get { return !p.HasExited; } }
    // Sound and picture end at the same moment, so what the sound has more was before the first picture.
    public void Stop(string to)
    {
        try
        {
            if (!p.HasExited) { p.StandardInput.Write("q"); p.StandardInput.Flush(); } foreach (var w in wires) w.Stop(); if (!p.WaitForExit(20000)) { p.Kill(); throw new IOException("The recorder didn't answer."); } var film = dir + "\\film.mp4"; if (!File.Exists(film) || new FileInfo(film).Length < 500) throw new IOException("Nothing was recorded. " + said);
            if (wires.Count == 0) { File.Move(film, to); return; } double len = Files.Wait(Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(film)).Properties.GetVideoPropertiesAsync()).Duration.TotalSeconds; var a = "-i \"" + film + "\""; foreach (var w in wires) a += " -f " + w.Format + " -ar " + w.Rate + " -ac " + w.Channels + " -ss " + Math.Max(0, w.Seconds - len).ToString("0.###", CultureInfo.InvariantCulture) + " -i \"" + w.File + "\"";
            a += wires.Count == 1 ? " -map 0:v -map 1:a" : " -filter_complex \"[1:a][2:a]amix=inputs=2:normalize=0[a]\" -map 0:v -map \"[a]\""; using (var m = Run(a + " -c:v copy -c:a aac -b:a 192k -ac 2 -shortest -movflags +faststart \"" + to + "\"", false)) { m.StandardInput.Close(); var err = m.StandardError.ReadToEnd(); m.WaitForExit(); if (m.ExitCode != 0) { File.Copy(film, to, true); throw new IOException("The sound couldn't be added; the picture is saved. " + err); } }
        }
        finally { Clean(); }
    }
    void Clean() { try { Directory.Delete(dir, true); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
}

// While it records: the time with a stop button and a frame round the part, which the film itself doesn't show, and a ring at every click, which it does.
class FilmBar
{
    [DllImport("user32")] static extern bool SetWindowDisplayAffinity(IntPtr h, int a); [DllImport("user32")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32")] static extern int SetWindowLongW(IntPtr h, int i, int v); [DllImport("user32")] static extern short GetAsyncKeyState(int k); [DllImport("user32")] static extern bool GetCursorPos(out System.Drawing.Point p); [DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int H, int f);
    readonly Window bar, frame; Window ring; readonly System.Windows.Threading.DispatcherTimer clock; bool down;
    static Window Bare(UIElement c, bool through, bool hidden)
    {
        var w = new Window { WindowStyle = WindowStyle.None, AllowsTransparency = true, Background = Brushes.Transparent, ResizeMode = ResizeMode.NoResize, Topmost = true, ShowInTaskbar = false, ShowActivated = false, Content = c, WindowStartupLocation = WindowStartupLocation.Manual }; w.SourceInitialized += (s, e) => { var h = new WindowInteropHelper(w).Handle; SetWindowLongW(h, -20, GetWindowLongW(h, -20) | 0x80 | 0x8000000 | (through ? 0x20 : 0)); if (hidden) SetWindowDisplayAffinity(h, 0x11); }; return w;
    }
    public FilmBar(Film f, Int32Rect r, bool part, bool clicks, Action stop)
    {
        var t = new TextBlock { Text = "0:00", Foreground = Brushes.White, FontSize = 13, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 10, 1), MinWidth = 32 }; var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(new Ellipse { Width = 9, Height = 9, Fill = U.B(U.Red), VerticalAlignment = VerticalAlignment.Center }); row.Children.Add(t);
        var b = K.Bare(new Border { Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Background = U.B(0xFFFFFF, 50), Child = new Border { Width = 10, Height = 10, CornerRadius = new CornerRadius(2.5), Background = Brushes.White } }, "Stop Recording", stop); b.ToolTip = "Stop Recording"; row.Children.Add(b); bar = Bare(new Border { CornerRadius = new CornerRadius(18), Height = 36, Padding = new Thickness(13, 0, 5, 0), Background = U.B(0x1C1C1E, 240), BorderBrush = U.B(0xFFFFFF, 40), BorderThickness = new Thickness(1), Child = row }, false, true); bar.Title = "Screen Recording"; bar.SizeToContent = SizeToContent.WidthAndHeight; bar.Top = SystemParameters.WorkArea.Top + 6; bar.Loaded += (s, e) => bar.Left = (SystemParameters.PrimaryScreenWidth - bar.ActualWidth) / 2; bar.Show();
        if (part) { frame = Bare(new Border { BorderBrush = U.B(0xFFFFFF, 200), BorderThickness = new Thickness(2), CornerRadius = new CornerRadius(3) }, true, true); frame.Show(); SetWindowPos(new WindowInteropHelper(frame).Handle, IntPtr.Zero, r.X - 3, r.Y - 3, r.Width + 6, r.Height + 6, 0x14); }
        clock = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(clicks ? 25 : 500) }; clock.Tick += (s, e) => { var now = Files.Time(DateTime.Now - f.From); if (t.Text != now) t.Text = now; if (!f.Alive) { stop(); return; } if (!clicks) return; bool d = GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0; if (d && !down) Ring(); down = d; }; clock.Start();
    }
    void Ring()
    {
        System.Drawing.Point p; if (!GetCursorPos(out p)) return; if (ring == null) { ring = Bare(new Ellipse { Margin = new Thickness(3), Stroke = U.B(0x8E8E93), StrokeThickness = 3, Fill = U.B(0x8E8E93, 60) }, true, false); ring.Show(); } SetWindowPos(new WindowInteropHelper(ring).Handle, IntPtr.Zero, p.X - 22, p.Y - 22, 44, 44, 0x14); ring.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(420)));
    }
    public void Close() { clock.Stop(); foreach (var w in new[] { bar, frame, ring }) if (w != null) w.Close(); }
}
