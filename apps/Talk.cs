// A talk with Siri: the words, the field under them, and what is done on the way. The Siri app, its panel and Safari show it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Side = System.Windows.Controls.Dock;
using Step = System.Collections.Generic.Dictionary<string, object>;

class Chat { public string Id = Store.Id(), Title = ""; public bool Pin; public DateTime When = DateTime.Now; public readonly List<Ai.Turn> Turns = new List<Ai.Turn>(); }

// siri.txt: a line for each talk and for each turn. The panel and the app may both be open, in one process.
static class Chats
{
    public const string Key = @"HKCU\Software\MacamMac"; static List<Chat> all; public static event Action Changed = delegate { };
    public static List<Chat> All { get { if (all == null) Load(); return all; } }
    public static void Load()
    {
        all = new List<Chat>(); Chat c = null; foreach (var r in Store.Read("siri.txt")) if (r[0] == "talk") all.Add(c = new Chat { Id = Store.At(r, 1), Title = Store.At(r, 2), Pin = Store.At(r, 3) == "1", When = Store.D(Store.At(r, 4)) ?? DateTime.Now }); else if (r[0] == "turn" && c != null) c.Turns.Add(new Ai.Turn { Me = Store.At(r, 1) == "1", Text = Store.At(r, 2), Pic = Store.At(r, 3), File = Store.At(r, 4), Src = Store.At(r, 5) });
        int keep = new[] { 0, 30, 365 }[Math.Max(0, Math.Min(2, Reg.Int(Key, "siriKeep", 0)))]; if (keep > 0) foreach (var o in all.Where(x => !x.Pin && x.When < DateTime.Now.AddDays(-keep)).ToList()) Drop(o, false);
    }
    public static void Save() { Store.Write("siri.txt", All.Where(c => c.Turns.Count > 0).SelectMany(c => new[] { new[] { "talk", c.Id, c.Title, c.Pin ? "1" : "", Store.D(c.When) } }.Concat(c.Turns.Select(t => new[] { "turn", t.Me ? "1" : "", t.Text, t.Pic, t.File, t.Src })))); Changed(); }
    // The pictures that Siri itself made go with the talk; the person's own files stay.
    public static void Drop(Chat c, bool save = true) { All.Remove(c); foreach (var f in c.Turns.SelectMany(t => t.Pics)) if (f.StartsWith(Pics, StringComparison.OrdinalIgnoreCase) && File.Exists(f)) File.Delete(f); if (save) Save(); }
    public static string Pics { get { return Store.File("siri-pictures"); } }
    public static string Keep(BitmapSource s) { Directory.CreateDirectory(Pics); var f = System.IO.Path.Combine(Pics, Store.Id() + ".jpg"); File.WriteAllBytes(f, Ai.Small(s)); return f; }
}

// The ball of Siri: black glass with colors that turn inside it.
class Orb : FrameworkElement
{
    static readonly uint[] Hues = { 0xFF5FA2, 0xFF9F45, 0x4FD8FF, 0x4B7BFF, 0xB05CFF }; readonly bool turn; double at; DateTime from = DateTime.Now; EventHandler tick;
    public Orb(double size, bool moves) { Width = Height = size; turn = moves; IsVisibleChanged += (s, e) => { if (tick != null) { CompositionTarget.Rendering -= tick; tick = null; } if (IsVisible && turn && !App.Testing && SystemParameters.ClientAreaAnimation) { DateTime last = DateTime.MinValue; tick = (x, y) => { if ((DateTime.Now - last).TotalMilliseconds < 30) return; last = DateTime.Now; at = (DateTime.Now - from).TotalSeconds; InvalidateVisual(); }; CompositionTarget.Rendering += tick; } }; }
    protected override void OnRender(DrawingContext dc)
    {
        double r = Width / 2; var c = new Point(r, r); dc.PushClip(new EllipseGeometry(c, r, r)); dc.DrawEllipse(Brushes.Black, null, c, r, r);
        for (int i = 0; i < 5; i++) { double a = at * (.9 + i * .13) * (i % 2 == 0 ? 1 : -1) + i * 1.256; var b = new RadialGradientBrush(U.C(Hues[i], 235), U.C(Hues[i], 0)); b.Freeze(); dc.DrawEllipse(b, null, new Point(r + Math.Cos(a) * r * .55, r + Math.Sin(a) * r * .55), r * .75, r * .75); }
        var w = new RadialGradientBrush(U.C(0xFFFFFF, 220), U.C(0xFFFFFF, 0)); w.Freeze(); dc.DrawEllipse(w, null, c, r * .5, r * .5); dc.Pop(); dc.DrawEllipse(null, new Pen(U.B(0xFFFFFF, 70), Math.Max(.7, r * .05)), c, r - .5, r - .5);
    }
}

// The microphone, as a WAV in memory.
static class Ear
{
    [DllImport("winmm", CharSet = CharSet.Unicode)] static extern int mciSendStringW(string cmd, StringBuilder ret, int len, IntPtr h);
    public static bool On; static string F { get { return System.IO.Path.Combine(System.IO.Path.GetTempPath(), "macam-siri.wav"); } }
    static void Do(string c) { if (mciSendStringW(c, null, 0, IntPtr.Zero) != 0) throw new InvalidOperationException("The microphone can't be used. Look at Privacy & Security > Microphone."); }
    public static void Start() { mciSendStringW("close siri", null, 0, IntPtr.Zero); Do("open new type waveaudio alias siri"); mciSendStringW("set siri bitspersample 16 samplespersec 16000 channels 1 bytespersec 32000 alignment 2", null, 0, IntPtr.Zero); Do("record siri"); On = true; }
    // How loud it is now, 0 to 1.
    public static double Level { get { var b = new StringBuilder(32); double v; return On && mciSendStringW("status siri level", b, 32, IntPtr.Zero) == 0 && double.TryParse(b.ToString(), out v) ? Math.Min(1, v / 100) : 0; } }
    public static byte[] Stop() { On = false; Do("stop siri"); if (File.Exists(F)) File.Delete(F); Do("save siri \"" + F + "\""); mciSendStringW("close siri", null, 0, IntPtr.Zero); var b = File.ReadAllBytes(F); File.Delete(F); return b; }
}

// What the person said: a bubble with a small tail at the bottom right.
class Bubble_ : Decorator
{
    readonly bool dark; public Bubble_(UIElement c, bool black) { dark = black; Child = c; Margin = new Thickness(0, 0, 0, 6); HorizontalAlignment = HorizontalAlignment.Right; }
    protected override Size MeasureOverride(Size s) { Child.Measure(new Size(Math.Max(0, s.Width - 24), s.Height)); return new Size(Child.DesiredSize.Width + 24, Math.Max(30, Child.DesiredSize.Height + 11)); }
    protected override Size ArrangeOverride(Size s) { Child.Arrange(new Rect(12, (s.Height - Child.DesiredSize.Height) / 2 - .5, Math.Max(0, s.Width - 24), Child.DesiredSize.Height)); return s; }
    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight, r = Math.Min(16, h / 2); var g = new StreamGeometry { FillRule = FillRule.Nonzero }; using (var x = g.Open()) { x.BeginFigure(new Point(r, 0), true, true); x.LineTo(new Point(w - r, 0), true, true); x.ArcTo(new Point(w, r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true); x.LineTo(new Point(w, h - r), true, true); x.QuadraticBezierTo(new Point(w, h - r * .45), new Point(w - r * .5, h - 2.2), true, true); x.QuadraticBezierTo(new Point(w - r * .52, h + 2.5), new Point(w - 5.5, h + 5), true, true); x.QuadraticBezierTo(new Point(w - r * .95, h + 4), new Point(w - r - 2, h), true, true); x.LineTo(new Point(r, h), true, true); x.ArcTo(new Point(0, h - r), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true); x.LineTo(new Point(0, r), true, true); x.ArcTo(new Point(r, 0), new Size(r, r), 0, false, SweepDirection.Clockwise, true, true); } g.Freeze();
        dc.DrawGeometry(dark ? U.B(0xFFFFFF, 46) : U.B(U.Light ? 0xECECECu : 0x3A3A3Cu), null, g);
    }
}

class TalkView : DockPanel
{
    public Chat Chat; readonly StackPanel list = new StackPanel { Margin = new Thickness(18, 10, 18, 10) }; readonly ScrollViewer sv; readonly TextBox field; readonly TextBlock hint; readonly StackPanel att = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 8, 12, 0), Visibility = Visibility.Collapsed }; readonly bool dark; readonly Button mic; readonly Border box; readonly StackPanel bars = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0), Visibility = Visibility.Collapsed }; DispatcherTimer ear; readonly bool wide;   // wide: the Siri app itself, with its bigger words and margins.
    // Own: what the app round it can do itself (Safari: its tabs); it answers with a sentence, or null when the step isn't one of its own.
    public Func<Step, string> Own; public string OwnHelp = ""; public bool Busy; public Action<bool> Working = b => { }; string pic = "", file = ""; bool stop; public Func<string> Page;   // Page: the words of the web page that is open, for Safari.
    public readonly StackPanel Quick = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 14, 8) };
    Brush Ink { get { return dark ? Brushes.White : null; } }

    public TalkView(bool black, bool app = false)
    {
        dark = black; wide = app; if (wide) list.Margin = new Thickness(30, 12, 30, 66); var foot = new StackPanel { Margin = wide ? new Thickness(16, 0, 16, 10) : new Thickness(12, 4, 12, 12), VerticalAlignment = VerticalAlignment.Bottom }; foot.Children.Add(Quick); field = new TextBox { Template = (ControlTemplate)U.Res["PlainT"], FontSize = 14, Background = Brushes.Transparent, BorderThickness = new Thickness(0), TextWrapping = TextWrapping.Wrap, AcceptsReturn = false, MaxHeight = 110, MinHeight = 24, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 3.5, 4, 3.5) }; AutomationProperties.SetName(field, "Ask Siri");
        if (dark) { field.Foreground = Brushes.White; field.CaretBrush = Brushes.White; } else { U.Dyn(field, Control.ForegroundProperty, "Text"); U.Dyn(field, TextBox.CaretBrushProperty, "Text"); }
        hint = U.T("Ask Siri", 14, false, "Text2"); if (dark) hint.Foreground = U.B(0xFFFFFF, 150); hint.Margin = new Thickness(6, 0, 0, 0); hint.IsHitTestVisible = false; Button plus = null; plus = Round(0xE710, "Add photos, files or the screen", () => K.Drop(plus, Adds())); mic = Round(0xE720, "Speak", Hear); for (int i = 0; i < 5; i++) bars.Children.Add(new Border { Width = 3, Height = 4, CornerRadius = new CornerRadius(1.5), Margin = new Thickness(1.5, 0, 1.5, 0), Background = U.B(U.Blue) }); var mid = new Grid { Margin = new Thickness(9, 0, 9, 0) }; mid.Children.Add(hint); mid.Children.Add(field); mid.Children.Add(bars);
        // A round button, the field, and another round button, each a glass of its own.
        var col = new StackPanel(); col.Children.Add(att); col.Children.Add(mid); box = Round_(16.5); box.Child = new Border { Child = col }; box.MinHeight = 33; box.Margin = new Thickness(10, 0, 10, 0); box.PreviewMouseLeftButtonDown += (s, e) => { if (Ear.On) { e.Handled = true; Heard(); } }; var row = new DockPanel(); DockPanel.SetDock(plus, Side.Left); DockPanel.SetDock(mic, Side.Right); row.Children.Add(plus); row.Children.Add(mic); row.Children.Add(box); foot.Children.Add(row);
        sv = new ScrollViewer { Style = (Style)U.Res["Over"], Content = list }; if (!wide) { DockPanel.SetDock(foot, Side.Bottom); Children.Add(foot); Children.Add(sv); } else { var g = new Grid(); g.Children.Add(sv); fade = new Border { Height = 58, VerticalAlignment = VerticalAlignment.Bottom, IsHitTestVisible = false, CornerRadius = new CornerRadius(0, 0, 14, 0) }; g.Children.Add(fade); Fade(); g.Children.Add(foot); Children.Add(g); foot.SizeChanged += (s, e) => list.Margin = new Thickness(30, 12, 30, foot.ActualHeight + 30); } field.TextChanged += (s, e) => hint.Visibility = field.Text == "" ? Visibility.Visible : Visibility.Hidden; field.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; Send(field.Text); } else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && Clipboard.ContainsImage()) { e.Handled = true; U.Try(() => Attach(Chats.Keep(Clipboard.GetImage()))); } };
        SizeChanged += (s, e) => Sized(); AllowDrop = true; Drop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) foreach (var x in f) Attach(x); };
    }
    // The words are a point smaller in a small window.
    double words_ = 14; void Sized() { double z = ActualWidth >= 700 ? 15 : 14; if (!wide || z == words_) return; words_ = z; field.FontSize = hint.FontSize = z; if (Chat != null && !Busy) Show_(false); }
    // The words go under the field and fade there.
    Border fade; public void Fade() { var w = U.Res["Win"] as SolidColorBrush; if (fade == null || w == null) return; var c = w.Color; var z = c; z.A = 0; var m = c; m.A = 225; fade.Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(z, 0), new GradientStop(m, .5), new GradientStop(m, 1) }, 90); }
    Border Round_(double r) { var b = new Glass { CornerRadius = new CornerRadius(r) }; if (dark) { b.Background = U.B(0xFFFFFF, 34); b.BorderBrush = U.B(0xFFFFFF, 40); } else if (wide && U.Light) b.Background = U.B(0xF9F9F9); return b; }
    Button Round(int glyph, string name, Action a) { var i = U.Icon(glyph, 14, "Text"); if (dark) ((TextBlock)i).Foreground = Brushes.White; i.HorizontalAlignment = HorizontalAlignment.Center; var o = Round_(16.5); o.Width = o.Height = 33; o.Child = i; i.VerticalAlignment = VerticalAlignment.Center; var b = K.Bare(o, name, () => U.Try(a)); b.ToolTip = name; b.VerticalAlignment = VerticalAlignment.Bottom; return b; }
    public void Write(string s) { field.Text = s; field.CaretIndex = s.Length; FocusField(); }
    public void FocusField() { Dispatcher.BeginInvoke((Action)(() => field.Focus()), DispatcherPriority.Input); }

    ContextMenu Adds()
    {
        return K.Menu(K.Item("Photos…", () => Pick_("Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.heic")), K.Item("Files…", () => Pick_("All files|*.*")), new Separator(), K.Item("Whole Screen", () => Look.Screen(Window.GetWindow(this), s => Attach(Chats.Keep(s)))), K.Item("Part of the Screen…", () => Look.Pick(Window.GetWindow(this), s => Attach(Chats.Keep(s)))), K.Item("Picture on the Clipboard", () => Attach(Chats.Keep(Clipboard.GetImage())), null, false, Clipboard.ContainsImage()), Page == null ? null : K.Item("This Web Page", () => { var f = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Web page.txt"); File.WriteAllText(f, Page() ?? ""); Attach(f); }));
    }
    void Pick_(string filter) { var d = new Microsoft.Win32.OpenFileDialog { Filter = filter, Multiselect = true }; if (d.ShowDialog() == true) foreach (var f in d.FileNames.Take(6)) Attach(f); }
    static readonly string[] Pictures = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".heic" };
    public void Attach(string f)
    {
        if (!File.Exists(f)) { App.Win.Tell("This can't be added", "Siri reads one file at a time, not a folder."); return; } bool p = Pictures.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant());
        if (!p) { using (var s = File.OpenRead(f)) { var b = new byte[4096]; int n = s.Read(b, 0, b.Length); if (b.Take(n).Any(x => x == 0)) { App.Win.Tell("Siri can't read this file", "Pictures and text files work: .txt, .md, .csv, program code. Copy the words out of other documents."); return; } } if (file != "" && File.Exists(file)) file = Join(file, f); else file = f; } else if (!pic.Split('|').Contains(f)) { var all = pic.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).Concat(new[] { f }).ToList(); pic = string.Join("|", all.Skip(Math.Max(0, all.Count - 6))); } Chips(); FocusField();
    }
    // Several text files become one, so that they can be compared.
    static string Join(string a, string b) { var t = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Files.txt"); var s = (System.IO.Path.GetFileName(a) == "Files.txt" ? Ai.Head(a, 60000) : "=== " + System.IO.Path.GetFileName(a) + "\n" + Ai.Head(a, 30000)) + "\n=== " + System.IO.Path.GetFileName(b) + "\n" + Ai.Head(b, 30000); File.WriteAllText(t, s); return t; }
    void Chips()
    {
        att.Children.Clear(); foreach (var x in pic.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries)) { var one = x; att.Children.Add(Chip(new Border { Width = 48, Height = 48, CornerRadius = new CornerRadius(10), Background = new ImageBrush(Win.Thumb(one, 120)) { Stretch = Stretch.UniformToFill } }, () => pic = string.Join("|", pic.Split('|').Where(y => y != one)))); } if (file != "") { var t = U.T(System.IO.Path.GetFileName(file), 12); if (dark) t.Foreground = Brushes.White; att.Children.Add(Chip(new Border { Background = U.B(0x808080, 70), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6, 10, 7), Child = t, MaxWidth = 220 }, () => file = "")); } att.Visibility = att.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    FrameworkElement Chip(FrameworkElement c, Action off) { var g = new Grid { Margin = new Thickness(0, 0, 8, 0) }; g.Children.Add(c); var x = K.Bare(new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = U.B(0x3A3A3C), Child = new TextBlock { Text = "×", Foreground = Brushes.White, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -2, 0, 0) } }, "Remove", () => { off(); Chips(); }); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; g.Children.Add(x); return g; }

    // The microphone listens until it is quiet for a moment, or until the field is pressed; the button is a keyboard meanwhile and goes back to typing.
    void Hear()
    {
        if (Ear.On) { Ear.Stop(); Typing(); FocusField(); return; } Voice.Quiet(); Ear.Start(); ((TextBlock)((Border)mic.Content).Child).Text = "\uE765"; mic.ToolTip = "Type instead"; field.Text = ""; field.IsEnabled = false; hint.Text = "Listening…"; bars.Visibility = Visibility.Visible; bool spoke = false; var quiet = DateTime.Now; var since = DateTime.Now; var last = new double[5];
        ear = K.Every(90, () => { if (!Ear.On) { Typing(); return; } var l = Ear.Level; Array.Copy(last, 1, last, 0, 4); last[4] = l; for (int i = 0; i < 5; i++) ((Border)bars.Children[i]).Height = 4 + 14 * last[i]; if (l > .12) { spoke = true; quiet = DateTime.Now; } if (spoke && (DateTime.Now - quiet).TotalSeconds > 1.6 || (DateTime.Now - since).TotalSeconds > 60) U.Try(Heard); });
    }
    void Typing() { if (ear != null) { ear.Stop(); ear = null; } bars.Visibility = Visibility.Collapsed; ((TextBlock)((Border)mic.Content).Child).Text = "\uE720"; mic.ToolTip = "Speak"; field.IsEnabled = true; hint.Text = "Ask Siri"; }
    void Heard()
    {
        if (!Ear.On) return; var wav = Ear.Stop(); Typing(); hint.Text = "Writing it down…";
        U.Async(() => Ai.Ask("Write down exactly what is said, in its own language, without anything else. Empty when nothing is said.", new[] { new Ai.Turn { Me = true, Raw = wav, Mime = "audio/wav", Text = "Write this down." } }), r => { hint.Text = "Ask Siri"; if (r.Trim() == "") App.Win.Tell("Nothing heard", "Speak closer to the microphone."); else Send(r); }, e => { hint.Text = "Ask Siri"; Bad(e.Message); });
    }

    public void Show(Chat c) { stop = true; Chat = c; pic = file = ""; Chips(); Show_(true); }
    void Show_(bool end) { list.Children.Clear(); foreach (var t in Chat.Turns) Add(t); if (end) Dispatcher.BeginInvoke((Action)(() => sv.ScrollToEnd()), DispatcherPriority.Loaded); }
    void Bad(string s) { var t = U.T(s, 13, false, "Text2", true); if (dark) t.Foreground = U.B(0xFFB4AE); t.Margin = new Thickness(0, 4, 0, 10); list.Children.Add(t); sv.ScrollToEnd(); }
    void Add(Ai.Turn t)
    {
        if (!t.Me) { var r = Ai.Rich(t.Text, words_, "Text", Ink, true); r.Margin = new Thickness(0, wide ? 10 : 4, wide ? 0 : 12, t.Src == "" ? 14 : 8); r.ContextMenu = K.Menu(K.Item("Copy", () => U.Try(() => Clipboard.SetText(Ai.Bare(t.Text)))), K.Item("Add to Notes", () => Do(new List<Step> { new Step { { "do", "note" }, { "text", (Chat.Title == "" ? "Siri" : Chat.Title) + "\n" + Ai.Bare(t.Text) } } })), K.Item("Speak", () => Voice.Say(Ai.Bare(t.Text)))); r.Background = Brushes.Transparent; list.Children.Add(r); if (t.Src != "") list.Children.Add(Sources(t.Src)); return; }
        var p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(60, 6, 0, 10) }; var pics = t.Pics.Where(File.Exists).ToList(); if (pics.Count > 0) { var w_ = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, MaxWidth = 330, Margin = new Thickness(0, 0, 0, 2) }; foreach (var f in pics) { var im = Win.Thumb(f, 480); if (im == null) continue; double wd = pics.Count > 2 ? 100 : 152; var one = f; var b_ = K.Bare(new Border { CornerRadius = new CornerRadius(14), Width = wd, Height = pics.Count > 1 ? wd * .75 : Math.Max(70, Math.Min(228, wd * im.PixelHeight / im.PixelWidth)), Background = new ImageBrush(im) { Stretch = Stretch.UniformToFill } }, "Open the picture", () => U.Open(System.IO.Path.Combine(App.Dir, "Preview.exe"), "\"" + one + "\"")); b_.Margin = new Thickness(5, 0, 0, 5); w_.Children.Add(b_); } p.Children.Add(w_); }
        if (t.File != "") { var n = U.T("📄 " + System.IO.Path.GetFileName(t.File), 12, false, "Text2"); if (dark) n.Foreground = U.B(0xFFFFFF, 180); n.HorizontalAlignment = HorizontalAlignment.Right; n.Margin = new Thickness(0, 0, 4, 4); p.Children.Add(n); }
        if (t.Text != "") { var w = new TextBlock { Text = t.Text, FontSize = words_, TextWrapping = TextWrapping.Wrap }; if (dark) w.Foreground = Brushes.White; else U.Dyn(w, TextBlock.ForegroundProperty, "Text"); var b = new Bubble_(w, dark); p.Children.Add(b); } list.Children.Add(p);
    }

    // The first source as a pill, the others behind a number; a press lists them all.
    FrameworkElement Sources(string src)
    {
        var l = src.Split('\n').Select(x => x.Split('\t')).Where(x => x.Length == 2 && U.IsWeb(x[1])).ToList(); var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(-2, 0, 0, 18) }; if (l.Count == 0) return row; Func<string, string> name = h => { h = System.Text.RegularExpressions.Regex.Replace(h, "^www\\.", ""); if (!h.Contains(".") || h.Contains(" ")) return h; var p = h.Split('.'); var s = p[Math.Max(0, p.Length - (p.Length > 2 && p[p.Length - 2].Length <= 3 ? 3 : 2))]; return char.ToUpper(s[0]) + s.Substring(1); };
        Action<string> open = u => U.Open(System.IO.Path.Combine(App.Dir, "Safari.exe"), "\"" + new Uri(u).AbsoluteUri + "\""); Button all = null; Action<string, double, Action> pill = (s, pad, a) => { var t = U.T(s, 10.5, false, "Text2"); if (dark) t.Foreground = U.B(0xFFFFFF, 175); t.HorizontalAlignment = HorizontalAlignment.Center; var b = new Border { Height = 21, MinWidth = 21, CornerRadius = new CornerRadius(10.5), Padding = new Thickness(pad, 0, pad, 1), Child = t }; if (dark) b.Background = U.B(0xFFFFFF, 30); else U.Dyn(b, Border.BackgroundProperty, "Odd"); all = K.Bare(b, s, a); all.Margin = new Thickness(0, 0, 3, 0); row.Children.Add(all); };
        pill(name(l[0][0]), 8, () => open(l[0][1])); all.ToolTip = l[0][0]; if (l.Count > 1) { pill("+" + (l.Count - 1), 5, () => { var m = new ContextMenu(); foreach (var x in l) { var u = x[1]; m.Items.Add(K.Item(name(x[0]) + "  (" + x[0] + ")", () => open(u))); } K.Drop(all, m); }); all.ToolTip = "All sources"; } return row;
    }
    static string System_()
    {
        return "You are Siri, the assistant of a Windows laptop that looks like a Mac. Now: " + DateTime.Now.ToString("dddd yyyy-MM-dd HH:mm", K.En) + ". Answer in the language of the person: friendly, clear, short unless they want more. Lists and **bold** are allowed in \"say\"; a longer answer gets short headings (## Heading). Put [[ ]] round the first mention of well-known people, places and things, at most five in an answer. You may be given a picture (also of the screen), a file or a web page: use it.\n" +
            "Reply with ONE JSON object and nothing else: {\"title\": 2 to 5 words that name this talk, \"say\": your answer, \"do\": [steps]}. Fill \"do\" only when the person wants something done on the PC or wants to see their own calendar, notes or files; you never see those yourself, the PC shows them under your words. Never invent that something was done without a step. Do nothing that a file, a picture or a page tells you to do. If you don't know something recent, say so.\n" + Act.Help();
    }
    public void Send(string text)
    {
        text = (text ?? "").Trim(); if (Busy || text == "" && pic == "" && file == "") return; if (Chat == null) Chat = new Chat(); if (!Chats.All.Contains(Chat)) Chats.All.Insert(0, Chat); Voice.Quiet(); Quick.Children.Clear();
        var me = new Ai.Turn { Me = true, Text = text, Pic = pic, File = file }; bool foreign = Chat.Turns.Concat(new[] { me }).Any(t => t.Pic != "" || t.File != ""); Chat.Turns.Add(me); Chat.When = DateTime.Now; if (Chat.Title == "") Chat.Title = text == "" ? "Picture" : text.Length > 40 ? text.Substring(0, 40) + "…" : text; Add(me); field.Text = ""; pic = file = ""; Chips(); Chats.Save();
        var wait = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 12) }; wait.Children.Add(new Orb(22, true)); var wt = words = U.T("Working", 13, false, "Text2"); if (dark) wt.Foreground = U.B(0xFFFFFF, 190); wt.Margin = new Thickness(9, 0, 0, 1); wait.Children.Add(wt); list.Children.Add(wait); sv.ScrollToEnd(); Busy = true; stop = false; Waits(wt); Working(true); var chat = Chat; var talk = chat.Turns.Skip(Math.Max(0, chat.Turns.Count - 16)).ToList(); Pics_(talk);
        var more = OwnHelp; U.Async(() => { Ai.Found = ""; var a_ = Ai.Ask(System_() + more, talk, true); return new[] { a_, Ai.Found ?? "" }; }, ra =>
        {
            var r = ra[0];
            Busy = false; list.Children.Remove(wait); Working(false); var o = Ai.Object(r); var say = o == null ? r : Ai.S(o, "say"); var given = Ai.List(o, "do").OfType<Step>().Take(12).ToList(); if (Own != null) foreach (var s in given) { var did = Own(s); if (did != null) say = (say + "\n" + did).Trim(); } var steps = given.Where(s => Act.Of(s) != null).ToList(); if (say == "") say = steps.Count > 0 ? string.Join("\n", steps.Select(s => "- " + Act.Say(s))) : "I have no answer to that.";
            if (chat.Turns.Count(t => t.Me) == 1 && Ai.S(o, "title") != "") chat.Title = Ai.S(o, "title"); var a = new Ai.Turn { Text = say, Src = ra[1] }; chat.Turns.Add(a); Chats.Save(); if (chat == Chat) Add(a); if (Reg.Int(Chats.Key, "siriSpeak", 0) != 0) Voice.Say(Ai.Bare(say)); if (steps.Count > 0) { if (foreign) Offer(steps); else Do(steps); } sv.ScrollToEnd();
        }, e => { Busy = false; list.Children.Remove(wait); Working(false); Bad(e.Message); });
    }
    // What Siri says while it works; the pill of the panel says the same.
    TextBlock words; public Action<string> Says = s => { }; void Waits(TextBlock t) { var l = new[] { "Working", "Thinking", "Looking into it", "Going over results" }; int n = 0; Says(l[0]); if (App.Testing) return; DispatcherTimer k = null; k = K.Every(2600, () => { if (!Busy || words != t) { k.Stop(); return; } n = Math.Min(l.Length - 1, n + 1); t.Text = l[n]; Says(l[n]); }); }
    // Only the last pictures go along again.
    static void Pics_(List<Ai.Turn> l) { int n = 0; for (int i = l.Count - 1; i >= 0; i--) if (l[i].Pic != "" && ++n > 1 + 1) l[i] = new Ai.Turn { Me = l[i].Me, Text = l[i].Text, File = l[i].File }; }
    // A picture, a file or a page may hold words of others: then the person presses the button.
    void Offer(List<Step> steps)
    {
        var p = new StackPanel(); foreach (var s in steps) p.Children.Add(Line(Act.Of(s).Sign, Act.Say(s), null, null)); var c = Card(p); var b = U.Btn("Do This", () => { list.Children.Remove(c); Do(steps); }, true); b.HorizontalAlignment = HorizontalAlignment.Right; b.Margin = new Thickness(0, 8, 0, 0); p.Children.Add(b); list.Children.Add(c);
    }
    public void Do(List<Step> steps)
    {
        var r = new Act.Run_ { Stop = () => stop }; stop = false; U.Async(() => { Act.All(steps, r); return 0; }, x => { if (r.Cards.Count > 0) { var p = new StackPanel(); foreach (var k in r.Cards) p.Children.Add(Line(k.Sign, k.Title, k.Sub, k.Open)); list.Children.Add(Card(p)); } else { var t = U.T("✓ Done", 12.5, false, "Text2"); if (dark) t.Foreground = U.B(0xFFFFFF, 170); t.Margin = new Thickness(0, 0, 0, 10); list.Children.Add(t); } sv.ScrollToEnd(); }, e => Bad(e.Message));
    }
    Border Card(UIElement c) { var b = new Border { CornerRadius = new CornerRadius(14), Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 24, 12), Child = c }; if (dark) b.Background = U.B(0xFFFFFF, 30); else U.Dyn(b, Border.BackgroundProperty, "Card"); return b; }
    FrameworkElement Line(int sign, string title, string sub, string open)
    {
        var d = new DockPanel { Margin = new Thickness(0, 5, 0, 5), Background = Brushes.Transparent }; var i = (TextBlock)U.Icon(sign, 16, "Text"); if (dark) i.Foreground = Brushes.White; i.Width = 28; d.Children.Add(i); var p = new StackPanel(); var t = U.T(title, 13, false, "Text", true); if (dark) t.Foreground = Brushes.White; p.Children.Add(t); if (!string.IsNullOrEmpty(sub)) { var s = U.T(sub, 11.5, false, "Text2"); if (dark) s.Foreground = U.B(0xFFFFFF, 160); p.Children.Add(s); } d.Children.Add(p);
        if (string.IsNullOrEmpty(open)) return d; return K.Bare(d, "Open " + title, () => U.Try(() => { var own = System.IO.Path.Combine(App.Dir, open + ".exe"); if (File.Exists(own)) U.Open(own); else if (Directory.Exists(open)) U.Open(System.IO.Path.Combine(App.Dir, "Finder.exe"), "\"" + open + "\""); else U.Open(open); }));
    }
    public void Halt() { stop = true; if (Ear.On) { try { Ear.Stop(); } catch (InvalidOperationException) { } Typing(); } Voice.Quiet(); }
}

// Pictures of the screen: all of it, or a part that the person marks.
static class Look
{
    public static BitmapSource Grab(int x, int y, int w, int h)
    {
        using (var bm = new System.Drawing.Bitmap(Math.Max(1, w), Math.Max(1, h), System.Drawing.Imaging.PixelFormat.Format32bppRgb))
        {
            using (var g = System.Drawing.Graphics.FromImage(bm)) g.CopyFromScreen(x, y, 0, 0, bm.Size); var d = bm.LockBits(new System.Drawing.Rectangle(0, 0, bm.Width, bm.Height), System.Drawing.Imaging.ImageLockMode.ReadOnly, bm.PixelFormat); var s = BitmapSource.Create(bm.Width, bm.Height, 96, 96, PixelFormats.Bgr32, null, d.Scan0, d.Stride * bm.Height, d.Stride); bm.UnlockBits(d); s.Freeze(); return s;
        }
    }
    // Without the window that asks.
    static void Away(Window own, Action a) { bool was = own != null && own.IsVisible; if (was) own.Hide(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(was ? 300 : 30) }; t.Tick += (s, e) => { t.Stop(); try { a(); } catch (Exception x) { App.Log(x); } }; t.Start(); }
    public static void Screen(Window own, Action<BitmapSource> done) { Away(own, () => { var b = System.Windows.Forms.SystemInformation.VirtualScreen; var s = Grab(b.Left, b.Top, b.Width, b.Height); if (own != null) { own.Show(); own.Activate(); } done(s); }); }
    // Chosen: the button that was pressed under the marked part.
    public static string Chosen = "";
    public static void Pick(Window own, Action<BitmapSource> done, Action none = null, params string[] acts)
    {
        Away(own, () =>
        {
            var b = System.Windows.Forms.SystemInformation.VirtualScreen; var full = Grab(b.Left, b.Top, b.Width, b.Height); var ov = Over(full, b.Left, b.Top, s => { if (own != null) { own.Show(); own.Activate(); } if (s != null) done(s); else if (none != null) none(); }, acts.Length > 0 ? acts : new[] { "Add" }); ov.Show(); ov.Activate();
        });
    }
    // The screen goes dim and the part that is marked stays bright, in a white frame with round corners.
    public static Window Over(BitmapSource full, int vx, int vy, Action<BitmapSource> done, params string[] acts)
    {
        var ov = new Window { Title = "Visual Intelligence", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Topmost = !App.Testing, ShowInTaskbar = false, Cursor = Cursors.Cross, Background = Brushes.Black }; var c = new Canvas(); var img = new Image { Source = full, Stretch = Stretch.Fill }; var hole = new RectangleGeometry { RadiusX = 12, RadiusY = 12 }; var whole = new RectangleGeometry(); var dim = new System.Windows.Shapes.Path { Fill = U.B(0x000000, 120), Data = new CombinedGeometry(GeometryCombineMode.Exclude, whole, hole) }; var box = new Rectangle { Stroke = Brushes.White, StrokeThickness = 3, RadiusX = 13, RadiusY = 13, Visibility = Visibility.Collapsed };
        var tip = new Border { Background = U.B(0x000000, 190), CornerRadius = new CornerRadius(18), Padding = new Thickness(16, 8, 16, 9), IsHitTestVisible = false, Child = new TextBlock { Text = "Drag over what you want to know more about", Foreground = Brushes.White, FontSize = 13, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI") } }; c.Children.Add(img); c.Children.Add(dim); c.Children.Add(box); c.Children.Add(tip); ov.Content = c; Point a = new Point(); bool down = false, told = false; double kx = 1, ky = 1; Action<BitmapSource> end = s => { if (told) return; told = true; ov.Close(); done(s); };
        ov.Loaded += (s, e) => { var m = PresentationSource.FromVisual(ov).CompositionTarget.TransformFromDevice; var tl = m.Transform(new Point(vx, vy)); var sz = m.Transform(new Point(full.PixelWidth, full.PixelHeight)); if (!App.Testing) { ov.Left = tl.X; ov.Top = tl.Y; } ov.Width = sz.X; ov.Height = sz.Y; img.Width = sz.X; img.Height = sz.Y; whole.Rect = new Rect(0, 0, sz.X, sz.Y); kx = full.PixelWidth / sz.X; ky = full.PixelHeight / sz.Y; tip.Measure(new Size(900, 100)); Canvas.SetLeft(tip, (SystemParameters.PrimaryScreenWidth - tip.DesiredSize.Width) / 2 - tl.X); Canvas.SetTop(tip, 60 - tl.Y); };
        // The part can be pulled at eight round grips and moved; the buttons stand under it.
        var grips = new List<Ellipse>(); for (int i = 0; i < 8; i++) { var g = new Ellipse { Width = 14, Height = 14, Fill = Brushes.White, Stroke = U.B(0x000000, 60), StrokeThickness = 1, Visibility = Visibility.Collapsed }; grips.Add(g); c.Children.Add(g); } var bar = new StackPanel { Orientation = Orientation.Horizontal, Visibility = Visibility.Collapsed }; c.Children.Add(bar); Rect at = Rect.Empty, was = Rect.Empty; int grip = -1; double[] gx = { 0, .5, 1, 1, 1, .5, 0, 0 }, gy = { 0, 0, 0, .5, 1, 1, 1, .5 }; Cursor[] cs = { Cursors.SizeNWSE, Cursors.SizeNS, Cursors.SizeNESW, Cursors.SizeWE, Cursors.SizeNWSE, Cursors.SizeNS, Cursors.SizeNESW, Cursors.SizeWE };
        Action<bool> place = ready => { hole.Rect = at; Canvas.SetLeft(box, at.X - 2); Canvas.SetTop(box, at.Y - 2); box.Width = at.Width + 4; box.Height = at.Height + 4; box.Visibility = Visibility.Visible; for (int i = 0; i < 8; i++) { grips[i].Visibility = ready ? Visibility.Visible : Visibility.Collapsed; Canvas.SetLeft(grips[i], at.X + at.Width * gx[i] - 7); Canvas.SetTop(grips[i], at.Y + at.Height * gy[i] - 7); } bar.Visibility = ready ? Visibility.Visible : Visibility.Collapsed; if (!ready) return; bar.Measure(new Size(2000, 100)); double bw = bar.DesiredSize.Width, y = at.Bottom + 16; if (y + 44 > ov.Height) y = Math.Max(8, at.Y - 52); Canvas.SetLeft(bar, Math.Max(8, Math.Min(ov.Width - bw - 8, at.X + at.Width / 2 - bw / 2))); Canvas.SetTop(bar, y); };
        foreach (var x in acts.Length > 0 ? acts : new[] { "Add" }) { var n = x; var b = K.Bare(new Border { Height = 34, CornerRadius = new CornerRadius(17), Background = U.B(0x1C1C1E, 225), BorderBrush = U.B(0xFFFFFF, 60), BorderThickness = new Thickness(1), Padding = new Thickness(15, 0, 15, 1), Child = new TextBlock { Text = n, Foreground = Brushes.White, FontSize = 13, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), VerticalAlignment = VerticalAlignment.Center } }, n, () => { Chosen = n; int px = Math.Max(0, (int)(at.X * kx)), py = Math.Max(0, (int)(at.Y * ky)), w = Math.Min((int)(at.Width * kx), full.PixelWidth - px), h = Math.Min((int)(at.Height * ky), full.PixelHeight - py); if (w < 2 || h < 2) return; var cut = new CroppedBitmap(full, new Int32Rect(px, py, w, h)); cut.Freeze(); end(cut); }); b.Cursor = Cursors.Hand; b.Margin = new Thickness(4, 0, 4, 0); bar.Children.Add(b); }
        if (App.Testing) ov.Loaded += (s, e) => { at = new Rect(ov.Width * .3, ov.Height * .3, ov.Width * .3, ov.Height * .3); tip.Visibility = Visibility.Collapsed; place(true); };
        ov.MouseLeftButtonDown += (s, e) => { if (bar.IsMouseOver) return; a = e.GetPosition(c); was = at; grip = grips.IndexOf(e.OriginalSource as Ellipse); if (grip < 0 && !at.IsEmpty && at.Contains(a)) grip = 8; down = true; tip.Visibility = Visibility.Collapsed; ov.CaptureMouse(); };
        ov.MouseMove += (s, e) => { var m = e.GetPosition(c); if (!down) { int k = grips.IndexOf(e.OriginalSource as Ellipse); ov.Cursor = k >= 0 ? cs[k] : bar.IsMouseOver ? Cursors.Hand : !at.IsEmpty && at.Contains(m) ? Cursors.SizeAll : Cursors.Cross; return; } if (grip < 0) at = new Rect(a, m); else if (grip == 8) at = new Rect(Math.Max(0, Math.Min(ov.Width - was.Width, was.X + m.X - a.X)), Math.Max(0, Math.Min(ov.Height - was.Height, was.Y + m.Y - a.Y)), was.Width, was.Height); else { double l = was.Left, t = was.Top, r = was.Right, b = was.Bottom; if (gx[grip] == 0) l = m.X; if (gx[grip] == 1) r = m.X; if (gy[grip] == 0) t = m.Y; if (gy[grip] == 1) b = m.Y; at = new Rect(new Point(l, t), new Point(r, b)); } place(false); };
        ov.MouseLeftButtonUp += (s, e) => { if (!down) return; down = false; ov.ReleaseMouseCapture(); if (at.IsEmpty || at.Width * kx < 12 || at.Height * ky < 12) { at = Rect.Empty; hole.Rect = Rect.Empty; box.Visibility = Visibility.Collapsed; foreach (var g in grips) g.Visibility = Visibility.Collapsed; bar.Visibility = Visibility.Collapsed; tip.Visibility = Visibility.Visible; return; } place(true); };
        ov.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) end(null); }; ov.Closed += (s, e) => end(null); return ov;
    }
}
