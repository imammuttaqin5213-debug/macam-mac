// Voice Memos: records the microphone to .wav files in Documents\Voice Memos, shows their waveform, plays, trims and replaces parts of them.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Path = System.IO.Path;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Voice Memos")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Voice Memos", x => { var w = new MemoWin(); App.Win = w; return w; }, dir => ((MemoWin)App.Win).Check(dir)); }
}

// The sound in a .wav file: where it is and how it is stored. Read in pieces, so long recordings don't fill the memory.
class Wav
{
    public const int PerSecond = 18;   // Lines of the waveform for each second.
    public string File; public long At, Len; public int Rate, Ch, Bits, Align;
    public double Seconds { get { return Len / (double)Align / Rate; } }
    public static Wav Read(string f)
    {
        using (var r = new BinaryReader(System.IO.File.OpenRead(f)))
        {
            var w = new Wav { File = f }; if (r.BaseStream.Length < 12 || new string(r.ReadChars(4)) != "RIFF") throw new InvalidDataException("Not a wave file"); r.ReadInt32(); r.ReadInt32();
            while (r.BaseStream.Position + 8 <= r.BaseStream.Length)
            {
                var id = Encoding.ASCII.GetString(r.ReadBytes(4)); long n = r.ReadUInt32(), at = r.BaseStream.Position;
                if (id == "fmt ") { r.ReadInt16(); w.Ch = r.ReadInt16(); w.Rate = r.ReadInt32(); r.ReadInt32(); w.Align = r.ReadInt16(); w.Bits = r.ReadInt16(); }
                if (id == "data") { w.At = at; w.Len = Math.Min(n, r.BaseStream.Length - at); break; } r.BaseStream.Position = at + n + n % 2;
            }
            if (w.At == 0 || w.Align < 1 || w.Rate < 1 || w.Bits != 8 && w.Bits != 16) throw new InvalidDataException("Not a wave file this app can edit"); w.Len -= w.Len % w.Align; return w;
        }
    }
    double Sample(byte[] b, int i) { return Bits == 8 ? (b[i] - 128) / 128.0 : BitConverter.ToInt16(b, i) / 32768.0; }
    public float[] Peaks()
    {
        int step = Math.Max(1, Rate / PerSecond) * Align, n; var o = new List<float>(); var b = new byte[step]; using (var s = System.IO.File.OpenRead(File)) { s.Position = At; long left = Len; while (left > 0 && (n = s.Read(b, 0, (int)Math.Min(step, left))) > 0) { left -= n; double m = 0; for (int i = 0; i + Bits / 8 <= n; i += Bits / 8) m = Math.Max(m, Math.Abs(Sample(b, i))); o.Add((float)m); } } return o.ToArray();
    }
    static void Head(BinaryWriter w, Wav f, long len) { w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write((uint)(36 + len)); w.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)f.Ch); w.Write(f.Rate); w.Write(f.Rate * f.Align); w.Write((short)f.Align); w.Write((short)f.Bits); w.Write(Encoding.ASCII.GetBytes("data")); w.Write((uint)len); }
    public class Cut { public Wav From; public double A, B; }
    // One file made of pieces of others, which are all stored the same way.
    public static void Join(string to, params Cut[] parts)
    {
        var f = parts[0].From; if (parts.Any(p => p.From.Rate != f.Rate || p.From.Align != f.Align || p.From.Bits != f.Bits)) throw new InvalidDataException("The two recordings are stored in different ways"); Func<Wav, double, long> at = (w, s) => Math.Max(0, Math.Min(w.Len, (long)(s * w.Rate) * w.Align));
        using (var o = new BinaryWriter(System.IO.File.Create(to))) { Head(o, f, parts.Sum(p => Math.Max(0, at(p.From, p.B) - at(p.From, p.A)))); var b = new byte[1 << 16]; foreach (var p in parts) using (var s = System.IO.File.OpenRead(p.From.File)) { long a = at(p.From, p.A), left = at(p.From, p.B) - a; s.Position = p.From.At + a; int n; while (left > 0 && (n = s.Read(b, 0, (int)Math.Min(b.Length, left))) > 0) { o.Write(b, 0, n); left -= n; } } }
    }
    // Takes out the hum below 100 Hz, turns quiet noise down and brings the voice up.
    public void Enhance(string to, float peak)
    {
        double k = Math.Exp(-2 * Math.PI * 100 / Rate), gain = Math.Min(8, .9 / Math.Max(.02, peak)), fall = Math.Exp(-1 / (.12 * Rate)); var x0 = new double[Ch]; var y0 = new double[Ch]; double env = 0; int size = Bits / 8; var b = new byte[Align * 8192];
        using (var s = System.IO.File.OpenRead(File)) using (var o = new BinaryWriter(System.IO.File.Create(to))) { Head(o, this, Len); s.Position = At; long left = Len; int n; while (left > 0 && (n = s.Read(b, 0, (int)Math.Min(b.Length, left))) > 0) { left -= n; for (int i = 0; i + size <= n; i += size) { int c = i / size % Ch; double x = Sample(b, i), y = k * (y0[c] + x - x0[c]); x0[c] = x; y0[c] = y; env = Math.Max(Math.Abs(y), env * fall); double g = gain * Math.Min(1, .15 + env / Math.Max(.01, peak * .12)), v = Math.Max(-1, Math.Min(.9999, y * g)); if (Bits == 8) b[i] = (byte)(128 + v * 127); else { short q = (short)(v * 32767); b[i] = (byte)q; b[i + 1] = (byte)(q >> 8); } } o.Write(b, 0, n); } }
    }
}

// The waveform: lines with the blue mark in the middle, moved by dragging; or, as `Small`, the whole recording with handles to trim.
class Wave : FrameworkElement
{
    const double Gap = 5.4; public float[] P = new float[0]; public double At, Total, From, To; public bool Small, Red, Trim; public Action<double> Seek; public Action Moved; Point last; int hold; double was;
    public Wave(bool small) { Small = small; ClipToBounds = !small; Cursor = Cursors.Hand; }
    double Sec { get { return Gap * Wav.PerSecond; } }
    protected override void OnRender(DrawingContext d)
    {
        double w = ActualWidth, h = ActualHeight; if (w < 4 || h < 10) return; var ink = (Brush)U.Res["Text"]; var dim = (Brush)U.Res["Text2"]; var bg = U.Light ? U.B(0xF4F4F5) : (Brush)U.Res["Card"]; var mark = U.B(Red ? 0xFF3B30u : 0x3478F6u); d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));
        var pen = new Pen(ink, 1.5); pen.Freeze(); if (Small)
        {
            d.DrawRoundedRectangle(bg, null, new Rect(0, 0, w, h), 6, 6); int n = (int)(w / 3); if (P.Length > 0) for (int i = 0; i < n; i++) { int a = (int)((long)i * P.Length / n), b = Math.Max(a + 1, (int)((long)(i + 1) * P.Length / n)); float m = 0; for (int j = a; j < b && j < P.Length; j++) m = Math.Max(m, P[j]); double y = Tall(m) * (h - 10) / 2; d.DrawLine(pen, new Point(i * 3 + 1.5, h / 2 - y), new Point(i * 3 + 1.5, h / 2 + y)); }
            if (Trim && Total > 0) { double a = X(From), b = X(To); var y = U.B(0xFFCC00); d.DrawRectangle(U.B(U.Light ? 0xFFFFFFu : 0u, 150), null, new Rect(0, 0, a, h)); d.DrawRectangle(U.B(U.Light ? 0xFFFFFFu : 0u, 150), null, new Rect(b, 0, Math.Max(0, w - b), h)); d.DrawRoundedRectangle(null, new Pen(y, 2.5), new Rect(a, 1, Math.Max(1, b - a), h - 2), 5, 5); foreach (var q in new[] { a - 9, b - 1 }) { d.DrawRoundedRectangle(y, null, new Rect(q, 0, 10, h), 4, 4); d.DrawRoundedRectangle(Brushes.White, null, new Rect(q + 4, h / 2 - 7, 2, 14), 1, 1); } }
            if (Total > 0) { double x = X(At); d.DrawRectangle(mark, null, new Rect(x - 1, -3, 2, h + 6)); } return;
        }
        double top = 14, low = h - 34, mid = (top + low) / 2, c = w / 2; d.DrawRectangle(bg, null, new Rect(0, top, w, low - top)); int first = Math.Max(0, (int)((At * Sec - c) / Gap)), end = Math.Min(P.Length, (int)((At * Sec + c) / Gap) + 2);
        for (int i = first; i < end; i++) { double x = c + i * Gap - At * Sec, y = Math.Max(1, Tall(P[i]) * (low - top) * .47); d.DrawLine(pen, new Point(x, mid - y), new Point(x, mid + y)); }
        var tick = new Pen(U.B(U.Light ? 0xD8D8DCu : 0x48484Au), 1); tick.Freeze(); int q0 = Math.Max(0, (int)((At - c / Sec) * 4)); for (int q = q0; q <= (At + c / Sec) * 4 && (Total <= 0 || Red || q <= Total * 4 + 1); q++) { double x = c + q * Sec / 4 - At * Sec; d.DrawLine(tick, new Point(x, low), new Point(x, low + (q % 4 == 0 ? 12 : 6))); if (q % 4 == 0) { var t = new FormattedText(Files.Time(TimeSpan.FromSeconds(q / 4)), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 10.5, dim); d.DrawText(t, new Point(x - t.Width / 2, low + 14)); } }
        d.DrawRectangle(mark, null, new Rect(c - 1, 9, 2, low - 4)); d.DrawEllipse(mark, null, new Point(c, 9), 4.5, 4.5); d.DrawEllipse(mark, null, new Point(c, low + 5), 4.5, 4.5);
    }
    static double Tall(double v) { return Math.Pow(Math.Min(1, v), .7); }
    double X(double s) { return Total <= 0 ? 0 : s / Total * ActualWidth; }
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { if (Red) return; last = e.GetPosition(this); was = At; hold = Small && Trim && Math.Abs(last.X - X(From)) < 12 ? 1 : Small && Trim && Math.Abs(last.X - X(To)) < 12 ? 2 : 3; CaptureMouse(); Pull(last); e.Handled = true; }
    protected override void OnMouseMove(MouseEventArgs e) { if (hold > 0) Pull(e.GetPosition(this)); }
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { hold = 0; ReleaseMouseCapture(); }
    protected override void OnLostMouseCapture(MouseEventArgs e) { hold = 0; }
    void Pull(Point p) { double s = Small ? p.X / Math.Max(1, ActualWidth) * Total : was - (p.X - last.X) / Sec; s = Math.Max(0, Math.Min(Total, s)); if (hold == 1) From = Math.Min(s, To - .1); else if (hold == 2) To = Math.Max(s, From + .1); else if (Seek != null) Seek(s); InvalidateVisual(); if (Moved != null) Moved(); }
    protected override void OnMouseWheel(MouseWheelEventArgs e) { if (!Small && !Red && Seek != null) { Seek(Math.Max(0, Math.Min(Total, At - e.Delta / 120.0 * .5))); e.Handled = true; } }
}

class Memo { public string File, Folder = "", Id = ""; public bool Fav, Skip, Clear; public double Speed = 1; public DateTime? Gone; }

class MemoWin : MacWin
{
    [DllImport("winmm", CharSet = CharSet.Unicode)] static extern int mciSendStringW(string cmd, StringBuilder ret, int len, IntPtr h);
    [DllImport("winmm", CharSet = CharSet.Unicode)] static extern bool mciGetErrorStringW(int err, StringBuilder s, int len);
    static string Mci(string c) { var o = new StringBuilder(64); int r = mciSendStringW(c, o, 64, IntPtr.Zero); if (r != 0) { var b = new StringBuilder(256); mciGetErrorStringW(r, b, 256); throw new InvalidOperationException(b.ToString()); } return o.ToString(); }
    static readonly string[] Kinds = { ".wav", ".m4a", ".mp3", ".wma", ".aac", ".flac" };
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }, list = new ListBox { Style = (Style)U.Res["Plain"] }; readonly TextBox find = new TextBox(); readonly Grid lead = new Grid { Margin = new Thickness(14, 9, 12, 5), Height = 36 }; readonly TextBlock head = U.T("", 21, true), when = U.T("", 12.5, false, "Text2"), clock = U.T("00:00.00", 40, true), fold = U.T("All Recordings", 14, true), none = U.T("No Recordings", 15, false, "Text2");
    readonly Button rec; readonly MediaPlayer p = new MediaPlayer(); readonly Wave big = new Wave(false), small = new Wave(true) { Height = 44, Margin = new Thickness(0, 6, 0, 0) }; readonly DockPanel detail = new DockPanel(); readonly ContentControl ctl = new ContentControl { Focusable = false }; readonly StackPanel tools = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; readonly Border words = new Border { Visibility = Visibility.Collapsed };
    readonly List<Memo> memos = new List<Memo>(); readonly List<string[]> folders = new List<string[]>(); readonly List<float> live = new List<float>(); string dir, where = "All Recordings"; Memo cur; string playing; Wav wav; bool recording, paused, on, editing, quiet, said; double start = -1; int asked;

    public MemoWin() : base("Voice Memos", "voicememos.png", 1060, 660, 210)
    {
        App.Win = this; MinWidth = 860; MinHeight = 500; dir = App.Testing ? Path.Combine(Store.Dir, "memos") : Path.Combine(Files.Folder(Environment.SpecialFolder.MyDocuments), "Voice Memos"); Directory.CreateDirectory(dir);
        foreach (var r in Store.Read("memos.txt")) if (r[0] == "folder") folders.Add(new[] { Store.At(r, 1), Store.At(r, 2) }); else memos.Add(new Memo { File = Store.At(r, 1), Folder = Store.At(r, 2), Fav = Store.At(r, 3) == "1", Gone = Store.D(Store.At(r, 4)), Speed = Math.Max(.5, X.Num(Store.At(r, 5))), Skip = Store.At(r, 6) == "1", Clear = Store.At(r, 7) == "1" });
        foreach (var m in memos.Where(m => m.Gone != null && m.Gone < DateTime.Now.AddDays(-30)).ToList()) Erase(m);
        LeftSide.Children.Add(side); side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (!quiet && i != null) { where = (string)i.Tag; Fill(null); } }; var tg = Caps(Tool("M1.5,3.5A1,1,0,0,1,2.5,2.5H5.6L7,4H13.5A1,1,0,0,1,14.5,5V8M1.5,3.5V12A1,1,0,0,0,2.5,13H8.5M1.5,6H14.5M12,9.5V14.5M9.5,12H14.5", "New folder", NewFolder), Tool(SideSign, "Show or hide the sidebar", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg);
        var body = new Grid(); body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(270) }); body.ColumnDefinitions.Add(new ColumnDefinition()); var left = new DockPanel(); DockPanel.SetDock(lead, Side.Top); left.Children.Add(lead); fold.VerticalAlignment = VerticalAlignment.Center; lead.Children.Add(fold);
        var fb = SearchBox(find); fb.Margin = new Thickness(14, U.Look == 3 ? 10 : 0, 14, 8); DockPanel.SetDock(fb, Side.Top); left.Children.Add(fb); find.TextChanged += (s, e) => Fill(cur == null ? null : cur.File);
        var rb = new Border { Width = 58, Height = 58, CornerRadius = new CornerRadius(29), BorderThickness = new Thickness(3), Child = new Border { Width = 46, Height = 46, CornerRadius = new CornerRadius(23), Background = U.B(0xFF3B30) } }; U.Dyn(rb, Border.BorderBrushProperty, "Track"); rec = K.Bare(rb, "Record", () => Rec(-1)); rec.ToolTip = "Record (Ctrl+N)"; rec.HorizontalAlignment = HorizontalAlignment.Center; var foot = U.Dyn(new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 12, 0, 14), Child = rec }, Border.BorderBrushProperty, "Line"); DockPanel.SetDock(foot, Side.Bottom); left.Children.Add(foot); var lg = new Grid(); none.HorizontalAlignment = HorizontalAlignment.Center; lg.Children.Add(list); lg.Children.Add(none); left.Children.Add(lg); body.Children.Add(U.Dyn(new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = left }, Border.BorderBrushProperty, "Line"));
        list.SelectionChanged += (s, e) => { var i = list.SelectedItem as ListBoxItem; if (i != null && !quiet) Open((Memo)i.Tag); };
        var right = new DockPanel(); Grid.SetColumn(right, 1); body.Children.Add(right); tools.Margin = new Thickness(12, 9, 12, 5); tools.Height = 36; DockPanel.SetDock(tools, Side.Top); right.Children.Add(tools); right.Children.Add(detail); RightSide.Children.Add(body);
        var hd = new StackPanel { Margin = new Thickness(26, 6, 26, 12) }; var nm = K.Bare(head, "Rename", Rename); nm.HorizontalAlignment = HorizontalAlignment.Left; hd.Children.Add(nm); hd.Children.Add(when); DockPanel.SetDock(hd, Side.Top); detail.Children.Add(hd); var ft = new StackPanel { Margin = new Thickness(26, 0, 26, 20) }; ft.Children.Add(small); clock.HorizontalAlignment = HorizontalAlignment.Center; clock.Margin = new Thickness(0, 14, 0, 8); System.Windows.Documents.Typography.SetNumeralAlignment(clock, FontNumeralAlignment.Tabular); ft.Children.Add(clock); ft.Children.Add(ctl); DockPanel.SetDock(ft, Side.Bottom); detail.Children.Add(ft); var mid = new Grid(); mid.Children.Add(big); mid.Children.Add(words); U.Dyn(words, Border.BackgroundProperty, "Win"); detail.Children.Add(mid);
        big.Seek = small.Seek = To; small.Moved = () => { if (editing) small.InvalidateVisual(); }; AutomationProperties.SetName(big, "Waveform"); AutomationProperties.SetName(small, "The whole recording");
        p.MediaEnded += (s, e) => { p.Pause(); on = false; To(0); Controls_(); }; p.MediaFailed += (s, e) => { on = false; Controls_(); if (cur != null) Tell("It can't be played", e.ErrorException == null ? "" : e.ErrorException.Message); };
        K.Every(55, Tick); K.Every(3000, () => { if (!recording && !App.Testing && IsActive) Look(); });
        PreviewKeyDown += (s, e) => { if (Keyboard.FocusedElement is TextBox) return; bool c = Keyboard.Modifiers == ModifierKeys.Control; if (e.Key == Key.Space) { if (recording) Pause(); else Toggle(); } else if (c && e.Key == Key.N) Rec(-1); else if (c && e.Key == Key.D) Duplicate(); else if (c && e.Key == Key.T) Edit(!editing); else if (c && e.Key == Key.F) find.Focus(); else if (e.Key == Key.Delete && !recording) Delete(); else if (e.Key == Key.Left && Keyboard.FocusedElement is ListBoxItem == false) To(big.At - 5); else if (e.Key == Key.Right && Keyboard.FocusedElement is ListBoxItem == false) To(big.At + 5); else if (e.Key == Key.Escape && editing) Edit(false); else return; e.Handled = true; };
        AllowDrop = true; Drop += (s, e) => { var fs = e.Data.GetData(DataFormats.FileDrop) as string[]; if (fs == null) return; string to = null; foreach (var f in fs.Where(f => File.Exists(f) && Kinds.Contains(Path.GetExtension(f).ToLowerInvariant()))) { to = Files.Fresh(dir, Path.GetFileNameWithoutExtension(f), Path.GetExtension(f)); File.Copy(f, to); } if (to != null) Fill(Path.GetFileName(to)); };
        Closing += (s, e) => { if (recording) Stop(); p.Close(); }; Fill(null);
    }
    void Write() { Store.Write("memos.txt", folders.Select(f => new[] { "folder", f[0], f[1] }).Concat(memos.Select(m => new[] { "memo", m.File, m.Folder, m.Fav ? "1" : "", Store.D(m.Gone), m.Speed.ToString(CultureInfo.InvariantCulture), m.Skip ? "1" : "", m.Clear ? "1" : "" }))); }
    void Erase(Memo m) { var f = At(m); if (File.Exists(f)) { try { if (App.Testing) File.Delete(f); else Files.Bin(f); } catch (IOException e) { App.Log(e); return; } } memos.Remove(m); }
    string At(Memo m) { return Path.Combine(dir, m.File); }
    static string Name_(Memo m) { return Path.GetFileNameWithoutExtension(m.File); }
    string had = "";
    // New files in the folder show by themselves.
    void Look() { var now = string.Join("|", Files.Find(dir, Kinds, false).Select(Path.GetFileName)); if (now != had && !editing) Fill(cur == null ? null : cur.File); }

    // ---- Folders and the list ----
    bool In(Memo m, string v) { if (v == "Recently Deleted") return m.Gone != null; return m.Gone == null && (v == "All Recordings" || (v == "Favorites" ? m.Fav : m.Folder == v)); }
    void Fill(string pick)
    {
        var fs = Files.Find(dir, Kinds, false).Select(Path.GetFileName).ToList(); had = string.Join("|", fs); foreach (var f in fs) if (!memos.Any(m => m.File.Equals(f, StringComparison.OrdinalIgnoreCase))) memos.Add(new Memo { File = f, Folder = folders.Any(x => x[0] == where) ? where : "" }); memos.RemoveAll(m => !fs.Contains(m.File, StringComparer.OrdinalIgnoreCase)); if (!App.Testing) Write();
        quiet = true; side.Items.Clear(); string[] nm = { "All Recordings", "Favorites", "Recently Deleted" }; int[] gl = { 0xE189, 0xEB51, 0xE74D }; for (int i = 0; i < 3; i++) { var x = SideRow(gl[i], nm[i], nm[i], U.T(memos.Count(m => In(m, nm[i])).ToString(), 12, false, "Text2")); side.Items.Add(x); if (where == nm[i]) side.SelectedItem = x; }
        if (folders.Count > 0) side.Items.Add(SideHead("My Folders")); foreach (var f in folders) { var q = f; var x = SideRow(0xE8B7, f[1], f[0], U.T(memos.Count(m => In(m, q[0])).ToString(), 12, false, "Text2")); x.ContextMenu = K.Menu(K.Item("Rename…", () => { var t = K.Field(q[1], "Name"); Ask("Rename Folder", "", "Rename", () => { if (t.Text.Trim() != "") q[1] = t.Text.Trim(); Fill(null); }, t); }), K.Item("Delete Folder", () => { folders.Remove(q); foreach (var m in memos.Where(m => m.Folder == q[0])) m.Folder = ""; if (where == q[0]) where = nm[0]; Fill(null); })); side.Items.Add(x); if (where == f[0]) side.SelectedItem = x; }
        var fo = folders.FirstOrDefault(f => f[0] == where); fold.Text = fo == null ? where : fo[1]; var s = find.Text.Trim(); list.Items.Clear(); foreach (var f in fs) { var m = memos.First(x => x.File.Equals(f, StringComparison.OrdinalIgnoreCase)); if (!In(m, where) || s != "" && Name_(m).IndexOf(s, StringComparison.CurrentCultureIgnoreCase) < 0) continue; var i = Row(m); list.Items.Add(i); if (pick != null && f.Equals(pick, StringComparison.OrdinalIgnoreCase)) list.SelectedItem = i; }
        quiet = false; none.Text = s != "" ? "No Results" : "No Recordings"; none.Visibility = list.Items.Count == 0 && !recording ? Visibility.Visible : Visibility.Collapsed; if (recording) return; if (list.SelectedItem == null && list.Items.Count > 0) { quiet = true; list.SelectedIndex = 0; quiet = false; } var sel = list.SelectedItem as ListBoxItem; if (sel == null) { p.Close(); cur = null; wav = null; detail.Visibility = tools.Visibility = Visibility.Hidden; } else if (cur != sel.Tag || playing == null) Open((Memo)sel.Tag); else Bars();
    }
    ListBoxItem Row(Memo m)
    {
        var t = File.GetLastWriteTime(At(m)); var g = new Grid { Margin = new Thickness(4, 7, 4, 7) }; g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition()); var a = new DockPanel(); if (m.Fav) { var h = U.Icon(0xEB52, 11); ((TextBlock)h).Foreground = U.B(0xFF3B30); DockPanel.SetDock(h, Side.Right); a.Children.Add(h); } a.Children.Add(U.T(Name_(m), 13.5, true)); g.Children.Add(a); var b = new DockPanel { Margin = new Thickness(0, 3, 0, 0) }; double len = Length(At(m)); var l = U.T(len < 0 ? "" : Files.Time(TimeSpan.FromSeconds(len)), 12, false, "Text2"); DockPanel.SetDock(l, Side.Right); b.Children.Add(l); b.Children.Add(U.T(t.Date == DateTime.Today ? K.Time(t) : K.Day(t), 12, false, "Text2")); Grid.SetRow(b, 1); g.Children.Add(b);
        var i = new ListBoxItem { Content = g, Tag = m, HorizontalContentAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(i, Name_(m)); i.ContextMenu = Menu_(m); return i;
    }
    static readonly Dictionary<string, double> lens = new Dictionary<string, double>();
    static double Length(string f) { var k = f + File.GetLastWriteTimeUtc(f).Ticks; double v; if (lens.TryGetValue(k, out v)) return v; try { v = Path.GetExtension(f).ToLowerInvariant() == ".wav" ? Wav.Read(f).Seconds : -1; } catch (Exception) { v = -1; } return lens[k] = v; }
    void NewFolder() { var t = K.Field("New Folder", "Name"); Ask("New Folder", "", "Save", () => { if (t.Text.Trim() == "") return; folders.Add(new[] { Store.Id(), t.Text.Trim() }); Fill(cur == null ? null : cur.File); }, t); t.SelectAll(); }
    ContextMenu Menu_(Memo m)
    {
        if (m.Gone != null) return K.Menu(K.Item("Recover", () => { m.Gone = null; Fill(null); }), K.Item("Delete Forever…", () => Gone(m))); Action<Action> me = a => { Pick(m); a(); }; var mv = new MenuItem { Header = "Move to Folder" }; mv.Items.Add(K.Item("All Recordings", () => { m.Folder = ""; Fill(m.File); }, null, m.Folder == "")); foreach (var f in folders) { var q = f; mv.Items.Add(K.Item(f[1], () => { m.Folder = q[0]; Fill(m.File); }, null, m.Folder == f[0])); }
        return K.Menu(K.Item("Rename…", () => me(Rename)), K.Item(m.Fav ? "Unfavorite" : "Favorite", () => { m.Fav = !m.Fav; Fill(m.File); }), K.Item("Edit Recording", () => me(() => Edit(true)), "Ctrl+T"), K.Item("Duplicate", () => me(Duplicate), "Ctrl+D"), mv, K.Item("Show in Finder", () => U.Open("explorer.exe", "/select,\"" + At(m) + "\"")), new Separator(), K.Item("Delete", () => me(Delete), "Del"));
    }
    void Pick(Memo m) { foreach (ListBoxItem i in list.Items) if (i.Tag == m) list.SelectedItem = i; }

    // ---- One recording ----
    void Open(Memo m)
    {
        if (recording) return; on = false; editing = false; cur = m; wav = null; said = false; words.Visibility = Visibility.Collapsed; p.Stop(); playing = At(m); big.P = small.P = new float[0]; big.Total = small.Total = 0; big.Red = false; small.Visibility = Visibility.Visible; Bars(); Look_(0); int me = ++asked; var f = At(m); bool clear = m.Clear;
        U.Async(() => { var w = Plainly(f); var pk = w.Peaks(); if (clear) { var c = Path.Combine(Cache, "clear-" + Key_(f) + ".wav"); if (!File.Exists(c)) w.Enhance(c, pk.Length == 0 ? 0 : pk.Max()); w = Wav.Read(c); pk = w.Peaks(); } return Tuple.Create(w, pk); }, r => { if (me != asked || recording) return; wav = r.Item1; big.P = small.P = r.Item2; big.Total = small.Total = wav.Seconds; playing = wav.File; p.Open(new Uri(playing)); p.SpeedRatio = m.Speed; if (on) p.Play(); Heads(); Look_(big.At); }, e => { if (me != asked) return; App.Log(e); Heads(); if (!App.Testing) Tell("The recording can't be read", e.Message); });
    }
    static string Cache { get { var d = Path.Combine(Store.Dir, "MemoCache"); Directory.CreateDirectory(d); return d; } }
    static string Key_(string f) { var i = new FileInfo(f); return ((uint)(f.ToLowerInvariant() + i.Length + i.LastWriteTimeUtc.Ticks).GetHashCode()).ToString("x8"); }
    // The recording as a wave file: itself, or a copy when it is an .m4a or .mp3.
    static Wav Plainly(string f)
    {
        if (Path.GetExtension(f).ToLowerInvariant() == ".wav") return Wav.Read(f); var name = "wave-" + Key_(f) + ".wav"; var to = Path.Combine(Cache, name); if (File.Exists(to)) return Wav.Read(to);
        var src = Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(f)); var into = Files.Wait(Windows.Storage.StorageFolder.GetFolderFromPathAsync(Cache)); var dst = Files.Wait(into.CreateFileAsync(name, Windows.Storage.CreationCollisionOption.ReplaceExisting)); var r = Files.Wait(new Windows.Media.Transcoding.MediaTranscoder().PrepareFileTranscodeAsync(src, dst, Windows.Media.MediaProperties.MediaEncodingProfile.CreateWav(Windows.Media.MediaProperties.AudioEncodingQuality.Medium))); if (!r.CanTranscode) throw new InvalidDataException("Windows can't read this kind of sound"); var op = r.TranscodeAsync(); while (op.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(10); if (op.Status != Windows.Foundation.AsyncStatus.Completed) { File.Delete(to); throw op.ErrorCode ?? new IOException("The sound can't be read"); } return Wav.Read(to);
    }
    void Heads() { if (cur == null) return; var t = File.GetLastWriteTime(At(cur)); head.Text = Name_(cur); when.Text = t.ToString("d MMMM yyyy", K.En) + "  " + K.Time(t) + (big.Total > 0 ? "   " + Files.Time(TimeSpan.FromSeconds(big.Total)) : ""); }
    void Look_(double at) { big.At = small.At = at; big.InvalidateVisual(); small.InvalidateVisual(); clock.Text = Clock(at); }
    static string Clock(double s) { var t = TimeSpan.FromSeconds(s); return (t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"mm\:ss")) + "." + (t.Milliseconds / 10).ToString("00"); }
    void To(double s) { if (recording || cur == null) return; s = Math.Max(0, Math.Min(big.Total, s)); p.Position = TimeSpan.FromSeconds(s); Look_(s); }
    void Toggle() { if (cur == null || recording || wav == null) return; on = !on; if (on) { if (big.At >= big.Total - .05) To(0); p.SpeedRatio = cur.Speed; p.Play(); } else p.Pause(); Controls_(); }
    bool lit = U.Light;
    void Tick()
    {
        if (lit != U.Light) { lit = U.Light; big.InvalidateVisual(); small.InvalidateVisual(); }
        if (recording) { if (paused) return; double lv = 0; try { lv = Math.Abs((double)(short)(long.Parse(Mci("status memo level")) & 0xFFFF)) / 32768; big.Total = long.Parse(Mci("status memo position")) / 1000.0; } catch (Exception) { } int want = (int)(big.Total * Wav.PerSecond); while (live.Count < want) live.Add((float)Math.Min(1, lv)); big.P = live.ToArray(); Look_(big.Total); return; }
        if (!on || wav == null) return; double at = p.Position.TotalSeconds; if (editing && at >= small.To - .03 && big.At < small.To) { p.Pause(); on = false; To(small.From); Controls_(); return; }
        if (cur.Skip) { int i = (int)(at * Wav.PerSecond), j = i; double low = Math.Max(.015, (big.P.Length == 0 ? 0 : big.P.Max()) * .06); while (j < big.P.Length && big.P[j] < low) j++; if (j - i > Wav.PerSecond / 2 && j < big.P.Length) { at = (j - 2) / (double)Wav.PerSecond; p.Position = TimeSpan.FromSeconds(at); } } Look_(at);
    }
    // The buttons over the waveform and those under it.
    void Bars()
    {
        detail.Visibility = tools.Visibility = Visibility.Visible; Heads(); tools.Children.Clear(); if (recording) { Controls_(); return; }
        if (cur.Gone != null) { tools.Children.Add(U.Btn("Recover", () => { cur.Gone = null; Fill(null); })); var d = U.Btn("Delete Forever…", () => Gone(cur)); d.Margin = new Thickness(8, 0, 0, 0); tools.Children.Add(d); Controls_(); return; }
        if (!editing) { Button op = null, sh = null; op = Tool("M2,4.5H8M12,4.5H14M10,2.7A1.8,1.8,0,1,0,10,6.3A1.8,1.8,0,1,0,10,2.7ZM2,11.5H4M8,11.5H14M6,9.7A1.8,1.8,0,1,0,6,13.3A1.8,1.8,0,1,0,6,9.7Z", "Playback options", () => K.Drop(op, Options())); sh = Tool(ShareSign, "Share", () => K.Drop(sh, K.Menu(K.Item("Copy File", () => { var c = new System.Collections.Specialized.StringCollection(); c.Add(At(cur)); U.Try(() => Clipboard.SetFileDropList(c)); }), K.Item("Save a Copy…", SaveCopy), K.Item("Show in Finder", () => U.Open("explorer.exe", "/select,\"" + At(cur) + "\""))))); var a = Caps(op, Tool("M3,2.5H13A1.5,1.5,0,0,1,14.5,4V10A1.5,1.5,0,0,1,13,11.5H8L4.5,14.3V11.5H3A1.5,1.5,0,0,1,1.5,10V4A1.5,1.5,0,0,1,3,2.5ZM4.5,5.7H11.5M4.5,8.3H9", "Transcript", Transcript)); a.Margin = new Thickness(0, 0, 8, 0); tools.Children.Add(a); var hb = Tool(cur.Fav ? 0xEB52 : 0xEB51, cur.Fav ? "Unfavorite" : "Favorite", () => { cur.Fav = !cur.Fav; Fill(cur.File); }, 14); if (cur.Fav) ((TextBlock)hb.Content).Foreground = U.B(0xFF3B30); var b = Caps(sh, hb, Tool(TraySign, "Delete", Delete)); b.Margin = new Thickness(0, 0, 8, 0); tools.Children.Add(b); var t = U.T("Edit", 13, true); t.Margin = new Thickness(12, 0, 12, 1); var eb = K.Bare(t, "Edit", () => Edit(true)); eb.ToolTip = "Trim or replace (Ctrl+T)"; tools.Children.Add(Caps(eb)); }
        else { var tr = U.T("Trim", 13, true); tr.Margin = new Thickness(12, 0, 10, 1); var dl = U.T("Delete", 13, true); dl.Margin = new Thickness(10, 0, 12, 1); var c = Caps(K.Bare(tr, "Keep only the part between the yellow handles", () => Cut(true)), K.Bare(dl, "Delete the part between the yellow handles", () => Cut(false))); c.Margin = new Thickness(0, 0, 8, 0); tools.Children.Add(c); var dn = U.Btn("Done", () => Edit(false), true); tools.Children.Add(dn); } Controls_();
    }
    static FrameworkElement Fifteen(bool back) { var g = new Grid { Width = 30, Height = 30, Background = Brushes.Transparent }; var a = new System.Windows.Shapes.Path { Data = Geometry.Parse("M15,4.5A11.5,11.5,0,1,1,5,10.2M15,4.5L11,1M15,4.5L11,8"), StrokeThickness = 1.9, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, RenderTransformOrigin = new Point(.5, .5), RenderTransform = new ScaleTransform(back ? 1 : -1, 1) }; a.Data = Geometry.Parse("M15,4.5A11.2,11.2,0,1,1,5.3,10.1M15,4.5L18.6,1.2M15,4.5L18.6,7.8"); a.SetResourceReference(Shape.StrokeProperty, "Text"); a.Width = a.Height = 30; g.Children.Add(a); var t = U.T("15", 9.5, true); t.HorizontalAlignment = HorizontalAlignment.Center; t.Margin = new Thickness(0, 1, 0, 0); g.Children.Add(t); return g; }
    void Controls_()
    {
        var r = new Grid { Height = 50 }; var c = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; r.Children.Add(c);
        if (recording) { var pb = K.Bare(Pill(paused ? "Resume" : "Pause", 0xFF3B30, 40), paused ? "Resume" : "Pause", Pause); c.Children.Add(pb); var dn = K.Bare(Pill("Done", 0x3478F6, 255), "Done", Stop); dn.Margin = new Thickness(14, 0, 0, 0); c.Children.Add(dn); ctl.Content = r; return; }
        c.Children.Add(K.Bare(Fifteen(true), "Back 15 seconds", () => To(big.At - 15))); var ic = new System.Windows.Shapes.Path { Data = Geometry.Parse(on ? "M0,0H7.5V28H0ZM15,0H22.5V28H15Z" : "M0,0L25,14L0,28Z"), Width = 25, Height = 28, Stretch = Stretch.Uniform }; ic.SetResourceReference(Shape.FillProperty, "Text"); var pl = K.Bare(new Border { Width = 46, Height = 44, Background = Brushes.Transparent, Child = ic }, on ? "Pause" : "Play", Toggle); pl.ToolTip = (on ? "Pause" : "Play") + " (Space)"; pl.Margin = new Thickness(26, 0, 26, 0); c.Children.Add(pl); c.Children.Add(K.Bare(Fifteen(false), "Forward 15 seconds", () => To(big.At + 15)));
        if (editing) { bool end = big.At >= big.Total - .05; var rp = K.Bare(Pill(end ? "Resume" : "Replace", 0xFF3B30, 40), end ? "Record more at the end" : "Record over the rest from the blue mark", () => Rec(big.At)); rp.HorizontalAlignment = HorizontalAlignment.Left; r.Children.Add(rp); } ctl.Content = r;
    }
    static FrameworkElement Pill(string t, uint c, byte a) { return new Border { CornerRadius = new CornerRadius(19), MinWidth = 104, Height = 38, Background = U.B(c, a), Child = new TextBlock { Text = t, FontSize = 14, FontWeight = FontWeights.SemiBold, Foreground = a == 255 ? Brushes.White : U.B(c), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 18, 1) } }; }
    ContextMenu Options()
    {
        var sp = new MenuItem { Header = "Playback Speed" }; foreach (var v in new[] { .5, .75, 1, 1.25, 1.5, 1.75, 2 }) { double q = v; sp.Items.Add(K.Item(v.ToString(CultureInfo.InvariantCulture) + "×", () => { cur.Speed = q; p.SpeedRatio = q; Write(); }, null, cur.Speed == v)); }
        return K.Menu(sp, K.Item("Skip Silence", () => { cur.Skip = !cur.Skip; Write(); }, null, cur.Skip), K.Item("Enhance Recording", () => { cur.Clear = !cur.Clear; Write(); Open(cur); }, null, cur.Clear), new Separator(), K.Item("Reset", () => { cur.Speed = 1; cur.Skip = false; bool c = cur.Clear; cur.Clear = false; p.SpeedRatio = 1; Write(); if (c) Open(cur); }));
    }
    // What was said, by the speech recognition of Windows. It knows only the languages Windows has it for.
    void Transcript()
    {
        if (words.Visibility == Visibility.Visible) { words.Visibility = Visibility.Collapsed; return; } words.Visibility = Visibility.Visible; if (said) return; var t = U.T("Listening…", 14, false, "Text2", true); t.Margin = new Thickness(26, 14, 26, 14); words.Child = X.Scroll(t); if (App.Testing || cur == null) return; var f = At(cur); int me = asked;
        U.Async(() => { var have = System.Speech.Recognition.SpeechRecognitionEngine.InstalledRecognizers(); if (have.Count == 0) return Tuple.Create("", ""); var pick = have.FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == K.Loc.TwoLetterISOLanguageName) ?? have[0]; var b = new StringBuilder(); using (var e = new System.Speech.Recognition.SpeechRecognitionEngine(pick)) { e.LoadGrammar(new System.Speech.Recognition.DictationGrammar()); e.SetInputToWaveFile(Plainly(f).File); while (true) { System.Speech.Recognition.RecognitionResult r; try { r = e.Recognize(); } catch (InvalidOperationException) { break; } if (r == null) { if (e.AudioPosition == TimeSpan.Zero || e.AudioState == System.Speech.Recognition.AudioState.Stopped) break; continue; } b.Append(r.Text + " "); } } return Tuple.Create(b.ToString().Trim(), pick.Culture.EnglishName); }, r => { if (me != asked) return; said = true; U.Dyn(t, TextBlock.ForegroundProperty, "Text"); t.Text = r.Item2 == "" ? "Windows has no speech recognition language installed." : (r.Item1 == "" ? "No words were heard." : r.Item1) + "\n\nMade on this PC in " + r.Item2 + ", the language Windows can recognize. Other languages come out wrong."; });
    }
    void SaveCopy() { var d = new Microsoft.Win32.SaveFileDialog { FileName = cur.File, Filter = "Sound|*" + Path.GetExtension(cur.File) }; if (d.ShowDialog(this) == true) U.Try(() => File.Copy(At(cur), d.FileName, true)); }

    // ---- Trim and replace ----
    void Edit(bool yes) { if (cur == null || recording || yes && wav == null) return; if (yes && cur.Clear) { cur.Clear = false; Write(); Open(cur); Tell("Enhance is off now", "A recording is edited as it was recorded. Choose Edit again."); return; } editing = small.Trim = yes; small.From = 0; small.To = small.Total; small.InvalidateVisual(); Bars(); }
    // Swaps the file for its new version; the old one goes to the Bin.
    void Swap(string made) { p.Close(); playing = null; var f = At(cur); var t = File.GetLastWriteTime(f); if (App.Testing) File.Delete(f); else Files.Bin(f); var to = Path.ChangeExtension(f, ".wav"); if (File.Exists(to)) to = Files.Fresh(dir, Name_(cur), ".wav"); File.Move(made, to); File.SetLastWriteTime(to, t); cur.File = Path.GetFileName(to); small.Trim = editing = false; Fill(cur.File); }
    void Cut(bool keep)
    {
        double a = small.From, b = small.To; if (keep ? b - a > small.Total - .02 : b - a < .02) { Tell("Move the yellow handles first", "They mark the part to keep or to delete."); return; } if (!keep && b - a > small.Total - .05) { Tell("Nothing would be left", "Delete the recording instead."); return; }
        try { var tmp = Path.Combine(Cache, Store.Id() + ".wav"); if (keep) Wav.Join(tmp, new Wav.Cut { From = wav, A = a, B = b }); else Wav.Join(tmp, new Wav.Cut { From = wav, A = 0, B = a }, new Wav.Cut { From = wav, A = b, B = wav.Seconds + 1 }); Swap(tmp); } catch (Exception e) { App.Log(e); Tell("It can't be trimmed", e.Message); }
    }

    // ---- Recording. from: where in the open recording it goes, or -1 for a new one ----
    void Rec(double from)
    {
        if (recording) { Stop(); return; } if (App.Testing) return; p.Pause(); on = false; int rate = from < 0 ? 44100 : wav.Rate, ch = from < 0 ? 1 : wav.Ch, bits = from < 0 ? 16 : wav.Bits, al = ch * bits / 8;
        try { Mci("open new type waveaudio alias memo"); Mci("set memo time format ms bitspersample " + bits + " channels " + ch + " samplespersec " + rate + " bytespersec " + rate * al + " alignment " + al); Mci("record memo"); }
        catch (Exception e) { try { Mci("close memo"); } catch (Exception) { } Tell("The microphone can't record", e.Message + "\n\nCheck Settings > Privacy > Microphone: let desktop apps use the microphone."); return; } Begin(from);
    }
    void Begin(double from) { recording = true; paused = false; start = from; live.Clear(); none.Visibility = Visibility.Collapsed; big.Red = true; big.P = new float[0]; big.Total = 0; small.Visibility = Visibility.Hidden; words.Visibility = Visibility.Collapsed; if (from < 0) { head.Text = "New Recording" + (folders.Any(f => f[0] == where) ? " - " + folders.First(f => f[0] == where)[1] : ""); } when.Text = DateTime.Now.ToString("d MMMM yyyy", K.En) + "  " + K.Time(DateTime.Now); list.IsEnabled = side.IsEnabled = false; ((Border)((Border)rec.Content).Child).CornerRadius = new CornerRadius(7); ((Border)((Border)rec.Content).Child).Width = ((Border)((Border)rec.Content).Child).Height = 26; detail.Visibility = tools.Visibility = Visibility.Visible; tools.Children.Clear(); Look_(0); Controls_(); }
    void Pause() { try { if (!App.Testing) Mci(paused ? "record memo" : "pause memo"); paused = !paused; when.Text = paused ? "Paused" : "Recording…"; } catch (InvalidOperationException e) { Tell("It can't be paused", e.Message); } Controls_(); }
    void Stop()
    {
        recording = paused = false; big.Red = false; list.IsEnabled = side.IsEnabled = true; var b = (Border)((Border)rec.Content).Child; b.CornerRadius = new CornerRadius(23); b.Width = b.Height = 46; if (App.Testing) { Fill(null); return; }
        int n = 1; while (Directory.GetFiles(dir, "New Recording" + (n == 1 ? "" : " " + n) + ".*").Length > 0) n++; var f = start < 0 ? Path.Combine(dir, "New Recording" + (n == 1 ? "" : " " + n) + ".wav") : Path.Combine(Cache, Store.Id() + ".wav"); bool ok = false;
        try { Mci("stop memo"); Mci("save memo \"" + f + "\" wait"); ok = File.Exists(f); } catch (Exception e) { Tell("The recording can't be saved", e.Message); } finally { try { Mci("close memo"); } catch (Exception) { } }
        if (start >= 0 && ok) try { var tmp = Path.Combine(Cache, Store.Id() + ".wav"); var w = Wav.Read(f); Wav.Join(tmp, new Wav.Cut { From = wav, A = 0, B = start }, new Wav.Cut { From = w, A = 0, B = w.Seconds + 1 }, new Wav.Cut { From = wav, A = start + w.Seconds, B = wav.Seconds + 1 }); File.Delete(f); Swap(tmp); return; } catch (Exception e) { App.Log(e); var safe = Files.Fresh(dir, Name_(cur) + " (new part)", ".wav"); File.Move(f, safe); Tell("The part can't be put in", e.Message + "\nIt is kept as a recording of its own."); }
        playing = null; if (start < 0 && (where == "Favorites" || where == "Recently Deleted")) where = "All Recordings"; Fill(ok && start < 0 ? Path.GetFileName(f) : null);
    }
    void Rename()
    {
        if (cur == null || recording) return; var m = cur; var t = K.Field(Name_(m), "Name", 260); Ask("Rename Recording", "", "Rename", () => { var n = string.Concat(t.Text.Trim().Split(Path.GetInvalidFileNameChars())); if (n == "" || n == Name_(m)) return; var to = Path.Combine(dir, n + Path.GetExtension(m.File)); if (File.Exists(to) && !n.Equals(Name_(m), StringComparison.OrdinalIgnoreCase)) { Tell("That name is taken", "Choose another name."); return; } p.Close(); playing = null; File.Move(At(m), to); m.File = Path.GetFileName(to); Fill(m.File); }, t); t.SelectAll();
    }
    void Duplicate() { if (cur == null || recording) return; var to = Files.Fresh(dir, Name_(cur) + " copy", Path.GetExtension(cur.File)); File.Copy(At(cur), to); memos.Add(new Memo { File = Path.GetFileName(to), Folder = cur.Folder }); Fill(Path.GetFileName(to)); }
    void Delete() { if (cur == null || recording) return; if (cur.Gone != null) { Gone(cur); return; } p.Close(); playing = null; cur.Gone = DateTime.Now; Fill(null); }
    void Gone(Memo m) { Ask("Delete \"" + Name_(m) + "\" forever?", "It goes to the Bin of Windows.", "Delete", () => { p.Close(); playing = null; Erase(m); Fill(null); }); }

    public void Check(string d)
    {
        var made = new Action<string, double, int>((name, sec, seed) => { var r = new Random(seed); int n = (int)(8000 * sec); using (var o = new BinaryWriter(File.Create(Path.Combine(dir, name)))) { o.Write(Encoding.ASCII.GetBytes("RIFF")); o.Write(36 + n * 2); o.Write(Encoding.ASCII.GetBytes("WAVEfmt ")); o.Write(16); o.Write((short)1); o.Write((short)1); o.Write(8000); o.Write(16000); o.Write((short)2); o.Write((short)16); o.Write(Encoding.ASCII.GetBytes("data")); o.Write(n * 2); double a = .3; for (int i = 0; i < n; i++) { if (i % 440 == 0) a = Math.Max(.03, Math.Min(.95, a * (.55 + r.NextDouble() * .9) + .05 * r.NextDouble())); o.Write((short)(30000 * a * Math.Sin(i * .5))); } } });
        made("Rapat pagi.wav", 95, 3); made("Ide lagu.wav", 24, 5); made("Catatan kuliah.wav", 61, 9); File.SetLastWriteTime(Path.Combine(dir, "Catatan kuliah.wav"), DateTime.Now.AddDays(-1)); File.SetLastWriteTime(Path.Combine(dir, "Ide lagu.wav"), DateTime.Now.AddDays(-3)); folders.Add(new[] { "k", "Kuliah" }); Fill(null); K.Must(list.Items.Count == 3 && cur.File == "Rapat pagi.wav", "list"); memos.First(m => m.File == "Catatan kuliah.wav").Folder = "k"; cur.Fav = true; Fill(cur.File); App.Shot(d + "/warm.png"); File.Delete(d + "/warm.png"); K.Must(Math.Abs(big.Total - 95) < .01 && big.P.Length > 1600, "peaks " + big.Total + "/" + big.P.Length); To(41.3); App.Shot(d + "/voicememos.png");
        Edit(true); small.From = 20; small.To = 70; small.InvalidateVisual(); App.Shot(d + "/voicememos-edit.png"); Cut(true); App.Shot(d + "/x.png"); K.Must(Math.Abs(big.Total - 50) < .01, "trim " + big.Total); Edit(true); small.From = 10; small.To = 20; Cut(false); App.Shot(d + "/x.png"); File.Delete(d + "/x.png"); K.Must(Math.Abs(big.Total - 40) < .01, "cut " + big.Total); var e = Path.Combine(Cache, "e.wav"); wav.Enhance(e, big.P.Max()); K.Must(Math.Abs(Wav.Read(e).Seconds - 40) < .01 && Wav.Read(e).Peaks().Max() > .5, "enhance");
        Duplicate(); K.Must(list.Items.Count == 4, "duplicate"); Delete(); K.Must(list.Items.Count == 3 && memos.Count(m => m.Gone != null) == 1, "delete"); where = "k"; Fill(null); K.Must(list.Items.Count == 1, "folder"); where = "All Recordings"; Fill(null); Begin(-1); paused = true; var rr = new Random(2); for (int i = 0; i < 260; i++) live.Add((float)(.05 + .6 * rr.NextDouble() * rr.NextDouble())); big.P = live.ToArray(); big.Total = 260.0 / Wav.PerSecond; Look_(big.Total); paused = false; Controls_(); paused = true; App.Shot(d + "/voicememos-record.png"); Stop(); Theme(false); App.Shot(d + "/voicememos-dark.png"); p.Close(); cur = null; Directory.Delete(Store.Dir, true);
    }
}
