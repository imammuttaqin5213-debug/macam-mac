// Audio MIDI Setup: sound devices (default, volume, format) and the MIDI devices Windows has.
using System;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;
using System.Windows.Media;
using System.Windows.Input;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;

[assembly: System.Reflection.AssemblyTitle("Audio MIDI Setup")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Audio MIDI Setup", x => { var w = new MidiWin(); App.Win = w; return w; }, dir => ((MidiWin)App.Win).Check(dir)); }
}

[ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IFormats { void U0(); [PreserveSig] int GetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, int standard, out IntPtr format); void U2(); [PreserveSig] int SetDeviceFormat([MarshalAs(UnmanagedType.LPWStr)] string id, IntPtr format, IntPtr mix); }

// One sound device: its format and the volume of every channel.
class Dev
{
    public int Flow; public SndDev D; public int Channels, Rate, Bits; byte[] raw; public IVol Vol;
    static IFormats Policy() { return (IFormats)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9"))); }
    public static List<Dev> All()
    {
        var r = new List<Dev>(); for (int f = 1; f >= 0; f--) foreach (var d in Snd.List(f)) { var x = new Dev { Flow = f, D = d }; x.Look(); r.Add(x); } return r;
    }
    void Look()
    {
        IntPtr p; if (Policy().GetDeviceFormat(D.Id, 0, out p) == 0 && p != IntPtr.Zero) { raw = new byte[18 + Marshal.ReadInt16(p, 16)]; Marshal.Copy(p, raw, 0, raw.Length); Marshal.FreeCoTaskMem(p); Channels = BitConverter.ToInt16(raw, 2); Rate = BitConverter.ToInt32(raw, 4); Bits = raw.Length >= 40 ? BitConverter.ToInt16(raw, 18) : BitConverter.ToInt16(raw, 14); }
        try { IMMCol c; ((IMMEnum)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")))).EnumAudioEndpoints(Flow, 1, out c); int n; c.GetCount(out n); for (int i = 0; i < n; i++) { IMMDev d; c.Item(i, out d); string id; d.GetId(out id); if (id != D.Id) continue; object o; var g = typeof(IVol).GUID; d.Activate(ref g, 23, IntPtr.Zero, out o); Vol = (IVol)o; int k; Vol.C(out k); if (Channels == 0) Channels = k; } } catch (COMException e) { App.Log(e); }
    }
    // Windows checks the format itself and says no to one the device can't play.
    public void Use(int rate, int bits)
    {
        if (raw == null || raw.Length < 40) throw new NotSupportedException("This device doesn't tell its format."); var b = (byte[])raw.Clone(); int box = bits == 24 ? 32 : bits, align = Channels * box / 8; Action<int, byte[]> put = (o, v) => Array.Copy(v, 0, b, o, v.Length); put(4, BitConverter.GetBytes(rate)); put(8, BitConverter.GetBytes(rate * align)); put(12, BitConverter.GetBytes((short)align)); put(14, BitConverter.GetBytes((short)box)); put(18, BitConverter.GetBytes((short)bits)); var sub = new Guid("00000001-0000-0010-8000-00aa00389b71").ToByteArray(); put(24, sub);
        var p = Marshal.AllocCoTaskMem(b.Length); try { Marshal.Copy(b, 0, p, b.Length); int r = Policy().SetDeviceFormat(D.Id, p, IntPtr.Zero); if (r != 0) Marshal.ThrowExceptionForHR(r); } finally { Marshal.FreeCoTaskMem(p); } Look();
    }
}

class MidiWin : MacWin
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct OutCaps { public ushort mid, pid; public uint ver; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name; public ushort tech, voices, notes, chans; public uint support; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct InCaps { public ushort mid, pid; public uint ver; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string name; public uint support; }
    [DllImport("winmm")] static extern int midiOutGetNumDevs(); [DllImport("winmm")] static extern int midiInGetNumDevs();
    [DllImport("winmm", CharSet = CharSet.Unicode)] static extern int midiOutGetDevCapsW(IntPtr id, out OutCaps c, int size); [DllImport("winmm", CharSet = CharSet.Unicode)] static extern int midiInGetDevCapsW(IntPtr id, out InCaps c, int size);
    [DllImport("winmm")] static extern int midiOutOpen(out IntPtr h, int id, IntPtr cb, IntPtr inst, int flags); [DllImport("winmm")] static extern int midiOutShortMsg(IntPtr h, int msg); [DllImport("winmm")] static extern int midiOutClose(IntPtr h);
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly DockPanel page = new DockPanel(); readonly Grid lead = new Grid { Margin = new Thickness(14, 9, 14, 7), Height = 34 }; readonly TextBlock title = U.T("Audio Devices", 14, true); readonly Border tabs = new Border { HorizontalAlignment = HorizontalAlignment.Right }; Dev cur; int tab; bool list; double scale = 1; string picked;

    public MidiWin() : base("Audio MIDI Setup", "audiomidi.png", 900, 560, 250)
    {
        App.Win = this; MinWidth = 760; MinHeight = 420; var tg = Caps(Tool(SideSign, "Show or hide the sidebar", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg);
        var foot = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 4, 0, 8) }; foot.Children.Add(Tool(0xE710, "Add a sound device", () => U.Open("ms-settings:bluetooth"), 11)); foot.Children.Add(Tool(0xE738, "Remove a sound device (Settings)", () => U.Open("ms-settings:sound-devices"), 11)); Button gear = null; gear = Tool(0xE713, "What to do with this device", () => K.Drop(gear, Menu_()), 13); foot.Children.Add(gear); DockPanel.SetDock(foot, System.Windows.Controls.Dock.Bottom); LeftSide.Children.Add(foot); LeftSide.Children.Add(side);
        title.HorizontalAlignment = HorizontalAlignment.Left; lead.Children.Add(title); lead.Children.Add(tabs); DockPanel.SetDock(lead, System.Windows.Controls.Dock.Top); RightSide.Children.Insert(0, lead); RightSide.Children.Add(page); side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (i != null && i.Tag is Dev) { cur = (Dev)i.Tag; if (tab == 0) See(); else Go_(0); } }; PreviewKeyDown += (s, e) => { if (e.Key == Key.F5) { Fill(); e.Handled = true; } }; Fill(); Go_(0);
    }
    void Go_(int t) { tab = t; title.Text = t == 0 ? "Audio Devices" : "MIDI Studio"; tabs.Child = K.Tabs(new[] { "Audio Devices", "MIDI Studio" }, t, Go_); if (t == 0) See(); else Studio(); }
    public static List<string> Midi(bool output)
    {
        var o = new List<string>(); int n = output ? midiOutGetNumDevs() : midiInGetNumDevs();
        for (int i = 0; i < n; i++) { if (output) { OutCaps c; if (midiOutGetDevCapsW((IntPtr)i, out c, Marshal.SizeOf(typeof(OutCaps))) == 0) o.Add(c.name); } else { InCaps c; if (midiInGetDevCapsW((IntPtr)i, out c, Marshal.SizeOf(typeof(InCaps))) == 0) o.Add(c.name); } }
        return o;
    }
    static FrameworkElement Face(Dev d) { var n = d.D.Name.ToLowerInvariant(); int g = d.Flow == 1 ? 0xE720 : n.Contains("head") || n.Contains("ear") || n.Contains("buds") ? 0xE7F6 : n.Contains("display") || n.Contains("hdmi") || n.Contains("monitor") || n.Contains("nvidia") ? 0xE7F4 : 0xE767; var i = U.Icon(g, 19, "Text"); i.Width = 28; i.Opacity = .75; return i; }
    void Fill()
    {
        var keep = cur == null ? null : cur.D.Id; side.Items.Clear(); ListBoxItem pick = null; foreach (var d in Dev.All())
        {
            var p = new DockPanel { Width = 214 }; if (d.D.Current) { var u = U.Icon(d.Flow == 1 ? 0xE720 : 0xE767, 11, "Text2"); u.VerticalAlignment = VerticalAlignment.Bottom; u.Margin = new Thickness(4, 0, 0, 2); u.ToolTip = d.Flow == 1 ? "Used for sound input" : "Used for sound output"; DockPanel.SetDock(u, System.Windows.Controls.Dock.Right); p.Children.Add(u); } p.Children.Add(Face(d)); var t = new StackPanel { Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(U.T(d.D.Name, 12.5)); t.Children.Add(U.T((d.Flow == 1 ? d.Channels : 0) + " ins / " + (d.Flow == 0 ? d.Channels : 0) + " outs", 11, false, "Text2")); p.Children.Add(t);
            var i = new ListBoxItem { Content = p, Tag = d, Height = 42, HorizontalContentAlignment = HorizontalAlignment.Stretch }; System.Windows.Automation.AutomationProperties.SetName(i, d.D.Name); i.ContextMenu = new ContextMenu(); i.ContextMenuOpening += (s, e) => { side.SelectedItem = s; ((ListBoxItem)s).ContextMenu = Menu_(); }; side.Items.Add(i); if (d.D.Id == keep || pick == null || keep == null && d.D.Current && d.Flow == 0) pick = i;
        }
        cur = pick == null ? null : (Dev)pick.Tag; side.SelectedItem = pick;
    }
    ContextMenu Menu_() { bool o = cur != null && cur.Flow == 0; return K.Menu(K.Item("Use This Device for Sound " + (o ? "Output" : "Input"), () => { U.Try(() => Snd.Use(cur.D.Id)); Fill(); See(); }, null, cur != null && cur.D.Current, cur != null), K.Item("Configure Speakers…", Speakers, null, false, o), new Separator(), K.Item("Look for Devices", () => { Fill(); See(); }, "F5"), K.Item("Sound Settings…", () => U.Open("ms-settings:sound"))); }
    void See()
    {
        page.Children.Clear(); if (cur == null) { page.Children.Add(X.Empty("No sound devices")); return; } var d = cur; var top = new StackPanel { Margin = new Thickness(20, 6, 20, 12) }; var h = new DockPanel(); var help = K.Bare(U.Dyn(new Border { Width = 21, Height = 21, CornerRadius = new CornerRadius(11), Child = new TextBlock { Text = "?", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontWeight = FontWeights.SemiBold } }, Border.BackgroundProperty, "Ctl"), "Help", () => Tell("Audio Devices", "Pick a device on the left. Format sets the sample rate and bit depth Windows uses for it, and the sliders set how loud each channel is.")); DockPanel.SetDock(help, System.Windows.Controls.Dock.Right); h.Children.Add(help); h.Children.Add(U.T(d.D.Name, 14, true)); top.Children.Add(h);
        Func<string, FrameworkElement, FrameworkElement> line = (a, b) => { var q = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 7, 0, 0), Height = 26 }; var l = U.T(a, 12.5); l.Width = 92; q.Children.Add(l); b.VerticalAlignment = VerticalAlignment.Center; q.Children.Add(b); return q; }; top.Children.Add(line("Clock Source:", U.T("Default", 12.5)));
        var seg = K.Tabs(new[] { "Input", "Output" }, d.Flow == 1 ? 0 : 1, i => { var o = side.Items.OfType<ListBoxItem>().FirstOrDefault(x => ((Dev)x.Tag).Flow == (i == 0 ? 1 : 0)); if (o != null) side.SelectedItem = o; }); seg.HorizontalAlignment = HorizontalAlignment.Center; seg.Margin = new Thickness(0, 6, 0, 2); top.Children.Add(seg); top.Children.Add(line("Source:", U.T(d.D.Name, 12.5, false, "Text2")));
        var rates = new[] { 44100, 48000, 88200, 96000, 176400, 192000 }.ToList(); if (d.Rate > 0 && !rates.Contains(d.Rate)) { rates.Add(d.Rate); rates.Sort(); } var bits = new[] { 16, 24, 32 }.ToList(); if (d.Bits > 0 && !bits.Contains(d.Bits)) bits.Add(d.Bits); Action<int, int> use = (r, b) => { U.Try(() => d.Use(r, b)); See(); }; var f = new StackPanel { Orientation = Orientation.Horizontal }; f.Children.Add(U.Pop(rates.Select(r => r.ToString("#,0", K.En) + " Hz"), rates.IndexOf(d.Rate), i => { if (i >= 0 && rates[i] != d.Rate) use(rates[i], d.Bits); })); var bp = U.Pop(bits.Select(b => d.Channels + " ch " + b + "-bit"), bits.IndexOf(d.Bits), i => { if (i >= 0 && bits[i] != d.Bits) use(d.Rate, bits[i]); }); bp.Margin = new Thickness(10, 0, 0, 0); f.Children.Add(bp); top.Children.Add(line("Format:", f)); var tb = U.Dyn(new Border { Child = top }, Border.BackgroundProperty, "Card"); if (U.Light) tb.Background = U.B(0xF1F1F3); DockPanel.SetDock(tb, System.Windows.Controls.Dock.Top); page.Children.Add(tb);
        if (d.Flow == 0) { var cb = U.Btn("Configure Speakers…", Speakers); cb.HorizontalAlignment = HorizontalAlignment.Right; cb.Margin = new Thickness(0, 8, 16, 12); DockPanel.SetDock(cb, System.Windows.Controls.Dock.Bottom); page.Children.Add(cb); }
        var g = new Grid { Margin = new Thickness(20, 0, 20, 0), VerticalAlignment = VerticalAlignment.Top }; foreach (var w in new[] { 70.0, -1, 60, 60, 54 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = w < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(w) }); int row = -1; Action<int, FrameworkElement> put = (c, e) => { Grid.SetRow(e, row); Grid.SetColumn(e, c); e.VerticalAlignment = VerticalAlignment.Center; if (c > 1) e.HorizontalAlignment = HorizontalAlignment.Center; g.Children.Add(e); }; Action<double> next = ht => { row++; g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ht) }); };
        next(28); var cv = U.T("Channel Volume", 11.5); Grid.SetColumnSpan(cv, 2); put(0, cv); put(2, U.T("Value", 11.5)); put(3, U.T("dB", 11.5)); put(4, U.T("Mute", 11.5)); var ln = U.Dyn(new Border { Height = 1 }, Border.BackgroundProperty, "Line"); Grid.SetColumnSpan(ln, 5); put(0, ln); ln.VerticalAlignment = VerticalAlignment.Bottom; next(26); var ps = U.T("⌄  Primary Stream", 11.5, true, "Text2"); Grid.SetColumnSpan(ps, 2); put(0, ps);
        var vol = d.Vol; if (vol != null) try { int n; vol.C(out n); for (int i = -1; i < n; i++) { int ch = i; float v, db; if (ch < 0) { vol.GetScalar(out v); vol.E(out db); } else { vol.I(ch, out v); vol.H(ch, out db); } next(27); var nm = U.T(ch < 0 ? "Primary" : (ch + 1).ToString(), 12); nm.HorizontalAlignment = HorizontalAlignment.Right; nm.Margin = new Thickness(0, 0, 8, 0); put(0, nm); var tv = U.T(v.ToString("0.00", K.En), 12); var td = U.T(db.ToString("0.0", K.En), 12); var sl = U.Range(0, 1, v, x => { try { if (ch < 0) vol.SetScalar((float)x, IntPtr.Zero); else vol.G(ch, (float)x, IntPtr.Zero); float a; if (ch < 0) vol.E(out a); else vol.H(ch, out a); tv.Text = x.ToString("0.00", K.En); td.Text = a.ToString("0.0", K.En); } catch (COMException e) { App.Log(e); } }, true, 100); sl.Width = double.NaN; sl.HorizontalAlignment = HorizontalAlignment.Stretch; System.Windows.Automation.AutomationProperties.SetName(sl, "Volume " + nm.Text); put(1, sl); put(2, tv); put(3, td); if (ch < 0) { int m; vol.GetMute(out m); var bx = new CheckBox { IsChecked = m != 0 }; System.Windows.Automation.AutomationProperties.SetName(bx, "Mute"); bx.Click += (s, e) => { try { vol.SetMute(bx.IsChecked == true ? 1 : 0, IntPtr.Zero); } catch (COMException x) { App.Log(x); } }; put(4, bx); } } } catch (COMException e) { App.Log(e); }
        page.Children.Add(X.Scroll(g));
    }
    // A tone of 0.8 s on one channel of the device Windows plays on now.
    public static byte[] Wav(int channels, int only)
    {
        const int rate = 44100; int n = rate * 8 / 10; var m = new MemoryStream(); var w = new BinaryWriter(m); w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n * channels * 2); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16); w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n * channels * 2);
        for (int i = 0; i < n; i++) for (int c = 0; c < channels; c++) w.Write((short)(c == only ? 9000 * Math.Sin(i * 2 * Math.PI * 440 / rate) * Math.Min(1, Math.Min(i, n - i) / 1500.0) : 0)); w.Flush(); return m.ToArray();
    }
    static FrameworkElement Box(string name) { var c = new Canvas { Width = 62, Height = 74 }; c.Children.Add(new Path { Data = Geometry.Parse("M4,0H58A4,4,0,0,1,62,4V54L55,74H7L0,54V4A4,4,0,0,1,4,0Z"), Fill = new LinearGradientBrush(U.C(0x1C1C1E), U.C(0x3A3A3C), 90) }); c.Children.Add(new Ellipse { Width = 26, Height = 7, Fill = U.B(0x0A0A0A), Stroke = U.B(0x55555A), StrokeThickness = 1, Margin = new Thickness(18, 52, 0, 0) }); c.Children.Add(new Ellipse { Width = 38, Height = 9, Fill = U.B(0x0A0A0A), Stroke = U.B(0x55555A), StrokeThickness = 1, Margin = new Thickness(12, 61, 0, 0) }); return c; }
    void Speakers()
    {
        if (cur == null || cur.Flow != 0) return; var d = cur; var p = new StackPanel(); var t = U.T(d.D.Current ? "To test a speaker, click it to play a test tone." : "Test tones play on the device in use for sound output. Choose \u201CUse This Device\u201D first to test this one.", 12, false, "Text2", true); t.TextAlignment = TextAlignment.Center; t.Margin = new Thickness(0, 0, 0, 14); p.Children.Add(t); var u = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 }; var names = new[] { "Left", "Right", "Center", "Subwoofer", "Left Surround", "Right Surround", "Left Side", "Right Side" }; int n = Math.Max(1, Math.Min(8, d.Channels)); if (n > 4) u.Rows = 2;
        for (int i = 0; i < n; i++) { int ch = i; var q = new StackPanel { Margin = new Thickness(6, 0, 6, 10) }; var a = U.T(n == 1 ? "Mono" : names[i], 12.5); a.HorizontalAlignment = HorizontalAlignment.Center; a.Margin = new Thickness(0, 0, 0, 10); q.Children.Add(a); q.Children.Add(Box(a.Text)); var c = U.T((i + 1).ToString(), 12.5, false, "Text2"); c.HorizontalAlignment = HorizontalAlignment.Center; c.Margin = new Thickness(0, 8, 0, 0); q.Children.Add(c); u.Children.Add(K.Bare(q, "Test " + a.Text, () => { try { new System.Media.SoundPlayer(new MemoryStream(Wav(n, ch))).Play(); } catch (Exception e) { App.Log(e); } })); }
        p.Children.Add(u); Ask("Configure Speakers", "", "Done", null, p, null, null, n > 2 ? 460 : 380);
    }

    // The MIDI ports as boxes on a dark table; they stay where they are put.
    void Studio()
    {
        page.Children.Clear(); var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 14, 8) }; var sl = U.Range(.6, 1.6, scale, v => { scale = v; Table_(); }, true, 90); sl.Margin = new Thickness(0, 0, 12, 0); System.Windows.Automation.AutomationProperties.SetName(sl, "Size"); bar.Children.Add(sl); bar.Children.Add(Caps(Tool(0xE946, "Show Info", Info, 13), Tool(0xE8D6, "Play a test note", () => { var x = Ports().FirstOrDefault(y => y.Item1 == picked); if (x == null || x.Item2 < 0) { Tell("Pick a device that plays", "Click a device with an arrow going in, then press this button again."); return; } Note(x.Item2); }, 13), Tool(0xE72C, "Look for devices", Table_, 13), Tool(0xE702, "Bluetooth MIDI", () => U.Open("ms-settings:bluetooth"), 13), Tool(0xE80A, "Icons", () => { list = false; Table_(); }, 13), Tool(0xE8FD, "List", () => { list = true; Table_(); }, 13))); DockPanel.SetDock(bar, System.Windows.Controls.Dock.Top); page.Children.Add(bar); page.Children.Add(table); Table_();
    }
    readonly Border table = new Border { ClipToBounds = true };
    // Name, output port or -1, input port or -1. A device that goes both ways is one box.
    static List<Tuple<string, int, int>> Ports() { var o = Midi(true); var i = Midi(false); return o.Union(i).Select(n => Tuple.Create(n, o.IndexOf(n), i.IndexOf(n))).ToList(); }
    void Table_()
    {
        var ps = Ports(); table.Background = U.B(0x3E3E3E); if (list) { table.SetResourceReference(Border.BackgroundProperty, "Win"); var tb = new Table(false, "", "Device:*", "Plays:90", "Sends:90"); tb.Show(ps.Select(p => new Row { Tag = p.Item1, C = new[] { p.Item1, p.Item2 >= 0 ? "Port " + (p.Item2 + 1) : "No", p.Item3 >= 0 ? "Port " + (p.Item3 + 1) : "No" } }).ToList()); tb.Pick = r => picked = (string)r.Tag; table.Child = tb; return; }
        var cv = new Canvas { Background = Brushes.Transparent }; cv.LayoutTransform = new ScaleTransform(scale, scale); cv.MouseLeftButtonDown += (s, e) => { if (e.Source == cv) { picked = null; Table_(); } }; var at = App.Testing ? new List<string[]>() : Store.Read("midi.txt"); uint[] hue = { 0xE8472B, 0xE0A75A, 0xD16FC9, 0x4F7FB5, 0x5FA86A }; int k = 0; foreach (var p in ps)
        {
            var x = p; int n = k++; var box = new StackPanel { Width = 116 }; var hd = new Border { Background = U.B(hue[n % hue.Length]), CornerRadius = new CornerRadius(6, 6, 0, 0), Padding = new Thickness(6, 3, 6, 3) }; var ht = U.T(p.Item1, 11, true); ht.Foreground = Brushes.White; ht.HorizontalAlignment = HorizontalAlignment.Center; hd.Child = ht; box.Children.Add(hd); var ic = U.Icon(n == 0 && p.Item1.Contains("Wavetable") ? 0xEC4F : 0xE8D6, 34); ((TextBlock)ic).Foreground = U.B(0xE8E8E8); ic.HorizontalAlignment = HorizontalAlignment.Center; box.Children.Add(new Border { Background = U.B(0x7A7A7A), CornerRadius = new CornerRadius(0, 0, 6, 6), Height = 62, Child = ic }); var fr = new Border { BorderBrush = p.Item1 == picked ? U.B(0x4DA3FF) : U.B(0xC8C8C8), BorderThickness = new Thickness(p.Item1 == picked ? 2.5 : 1.2), CornerRadius = new CornerRadius(8), Child = box }; var ends = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center }; if (p.Item2 >= 0) ends.Children.Add(new Path { Data = Geometry.Parse("M0,0H12L6,9Z"), Stroke = U.B(0xD8D8D8), StrokeThickness = 1.2, Margin = new Thickness(2, 1, 2, 0) }); if (p.Item3 >= 0) ends.Children.Add(new Path { Data = Geometry.Parse("M0,9H12L6,0Z"), Stroke = U.B(0xD8D8D8), StrokeThickness = 1.2, Margin = new Thickness(2, 1, 2, 0) }); var all = new StackPanel { Background = Brushes.Transparent }; all.Children.Add(fr); all.Children.Add(ends); var was = at.FirstOrDefault(r => r[0] == p.Item1 && r.Length > 2); Canvas.SetLeft(all, was == null ? 28 + n % 4 * 150 : X.Num(was[1])); Canvas.SetTop(all, was == null ? 26 + n / 4 * 130 : X.Num(was[2])); System.Windows.Automation.AutomationProperties.SetName(all, p.Item1);
            Point from = new Point(); bool drag = false; all.MouseLeftButtonDown += (s, e) => { picked = x.Item1; if (e.ClickCount == 2) { Info(); return; } from = e.GetPosition(all); drag = true; all.CaptureMouse(); fr.BorderBrush = U.B(0x4DA3FF); e.Handled = true; }; all.MouseMove += (s, e) => { if (!drag) return; var q = e.GetPosition(cv); Canvas.SetLeft(all, Math.Max(0, q.X - from.X)); Canvas.SetTop(all, Math.Max(0, q.Y - from.Y)); }; all.MouseLeftButtonUp += (s, e) => { if (!drag) return; drag = false; all.ReleaseMouseCapture(); if (!App.Testing) { var rows = Store.Read("midi.txt").Where(r => r[0] != x.Item1).ToList(); rows.Add(new[] { x.Item1, Canvas.GetLeft(all).ToString(K.En), Canvas.GetTop(all).ToString(K.En) }); Store.Write("midi.txt", rows); } Table_(); }; cv.Children.Add(all);
        }
        if (ps.Count == 0) { var none = U.T("No MIDI devices", 14); none.Foreground = U.B(0xBBBBBB); Canvas.SetLeft(none, 30); Canvas.SetTop(none, 26); cv.Children.Add(none); } table.Child = cv;
    }
    void Info() { var p = Ports().FirstOrDefault(y => y.Item1 == picked); if (p == null) { Tell("Pick a device first", "Click one of the boxes, then press this button again."); return; } Ask(p.Item1, "", "Done", null, X.Info("Device name", p.Item1, "Plays (output port)", p.Item2 < 0 ? "No" : (p.Item2 + 1).ToString(), "Sends (input port)", p.Item3 < 0 ? "No" : (p.Item3 + 1).ToString()), null, null, 380); }
    // Middle C, then off after a moment.
    static void Note(int id)
    {
        IntPtr h; if (midiOutOpen(out h, id, IntPtr.Zero, IntPtr.Zero, 0) != 0) { App.Win.Tell("The MIDI port can't be opened", "Another app may be using it."); return; }
        midiOutShortMsg(h, 0x90 | 60 << 8 | 100 << 16); var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; t.Tick += (s, e) => { t.Stop(); midiOutShortMsg(h, 0x80 | 60 << 8); midiOutClose(h); }; t.Start();
    }

    public void Check(string dir) { var ds = Dev.All(); K.Must(Midi(true) != null, "midi"); foreach (var d in ds) K.Must(d.Rate >= 8000 && d.Channels > 0 && d.Bits >= 8 && d.Vol != null, "format " + d.Rate + " " + d.Channels + " " + d.Bits); K.Must(Wav(2, 1).Length == 44 + 35280 * 4, "tone"); App.Shot(dir + "/audiomidi.png"); if (cur != null) { Speakers(); App.Shot(dir + "/audiomidi-speakers.png"); Dismiss(); } Go_(1); App.Shot(dir + "/audiomidi-midi.png"); Go_(0); }
}
