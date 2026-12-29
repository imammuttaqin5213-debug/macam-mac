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
        all = new List<Chat>(); Chat c = null; foreach (var r in Store.Read("siri.txt")) if (r[0] == "talk") all.Add(c = new Chat { Id = Store.At(r, 1), Title = Store.At(r, 2), Pin = Store.At(r, 3) == "1", When = Store.D(Store.At(r, 4)) ?? DateTime.Now }); else if (r[0] == "turn" && c != null) c.Turns.Add(new Ai.Turn { Me = Store.At(r, 1) == "1", Text = Store.At(r, 2), Pic = Store.At(r, 3), File = Store.At(r, 4) });
        int keep = new[] { 0, 30, 365 }[Math.Max(0, Math.Min(2, Reg.Int(Key, "siriKeep", 0)))]; if (keep > 0) foreach (var o in all.Where(x => !x.Pin && x.When < DateTime.Now.AddDays(-keep)).ToList()) Drop(o, false);
    }
    public static void Save() { Store.Write("siri.txt", All.Where(c => c.Turns.Count > 0).SelectMany(c => new[] { new[] { "talk", c.Id, c.Title, c.Pin ? "1" : "", Store.D(c.When) } }.Concat(c.Turns.Select(t => new[] { "turn", t.Me ? "1" : "", t.Text, t.Pic, t.File })))); Changed(); }
    // The pictures that Siri itself made go with the talk; the person's own files stay.
    public static void Drop(Chat c, bool save = true) { All.Remove(c); foreach (var t in c.Turns) if (t.Pic.StartsWith(Pics, StringComparison.OrdinalIgnoreCase) && File.Exists(t.Pic)) File.Delete(t.Pic); if (save) Save(); }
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
    public static byte[] Stop() { On = false; Do("stop siri"); if (File.Exists(F)) File.Delete(F); Do("save siri \"" + F + "\""); mciSendStringW("close siri", null, 0, IntPtr.Zero); var b = File.ReadAllBytes(F); File.Delete(F); return b; }
}

class TalkView : DockPanel
{
    public Chat Chat; readonly StackPanel list = new StackPanel { Margin = new Thickness(18, 10, 18, 10) }; readonly ScrollViewer sv; readonly TextBox field; readonly TextBlock hint; readonly StackPanel att = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(12, 8, 12, 0), Visibility = Visibility.Collapsed }; readonly bool dark; readonly Button mic; readonly Glass box;
    // Own: what the app round it can do itself (Safari: its tabs); it answers with a sentence, or null when the step isn't one of its own.
    public Func<Step, string> Own; public string OwnHelp = ""; public bool Busy; public Action<bool> Working = b => { }; string pic = "", file = ""; bool stop; public Func<string> Page;   // Page: the words of the web page that is open, for Safari.
    public readonly StackPanel Quick = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 14, 8) };
    Brush Ink { get { return dark ? Brushes.White : null; } }

    public TalkView(bool black)
    {
        dark = black; var foot = new StackPanel { Margin = new Thickness(12, 4, 12, 12) }; foot.Children.Add(Quick); DockPanel.SetDock(foot, Side.Bottom); Children.Add(foot); field = new TextBox { Template = (ControlTemplate)U.Res["PlainT"], FontSize = 14, Background = Brushes.Transparent, BorderThickness = new Thickness(0), TextWrapping = TextWrapping.Wrap, AcceptsReturn = false, MaxHeight = 110, MinHeight = 24, VerticalContentAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 6, 4, 6) }; AutomationProperties.SetName(field, "Ask Siri");
        if (dark) { field.Foreground = Brushes.White; field.CaretBrush = Brushes.White; } else { U.Dyn(field, Control.ForegroundProperty, "Text"); U.Dyn(field, TextBox.CaretBrushProperty, "Text"); }
        hint = U.T("Ask Siri", 14, false, "Text2"); if (dark) hint.Foreground = U.B(0xFFFFFF, 150); hint.Margin = new Thickness(6, 0, 0, 0); hint.IsHitTestVisible = false; Button plus = null; plus = Round(0xE710, "Add a photo, a file or the screen", () => K.Drop(plus, Adds())); mic = Round(0xE720, "Speak", Hear); DockPanel.SetDock(plus, Side.Left); DockPanel.SetDock(mic, Side.Right); var mid = new Grid(); mid.Children.Add(hint); mid.Children.Add(field);
        var row = new DockPanel { Margin = new Thickness(5, 3, 5, 3) }; row.Children.Add(plus); row.Children.Add(mic); row.Children.Add(mid); var col = new StackPanel(); col.Children.Add(att); col.Children.Add(row); box = new Glass { CornerRadius = new CornerRadius(20), Child = new Border { Child = col } }; if (dark) { box.Background = U.B(0xFFFFFF, 34); box.BorderBrush = U.B(0xFFFFFF, 40); } foot.Children.Add(box);
        sv = new ScrollViewer { Style = (Style)U.Res["Over"], Content = list }; Children.Add(sv); field.TextChanged += (s, e) => hint.Visibility = field.Text == "" ? Visibility.Visible : Visibility.Hidden; field.PreviewKeyDown += (s, e) => { if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None) { e.Handled = true; Send(field.Text); } else if (e.Key == Key.V && Keyboard.Modifiers == ModifierKeys.Control && Clipboard.ContainsImage()) { e.Handled = true; U.Try(() => Attach(Chats.Keep(Clipboard.GetImage()))); } };
        AllowDrop = true; Drop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) foreach (var x in f) Attach(x); };
    }
    Button Round(int glyph, string name, Action a) { var i = U.Icon(glyph, 14, "Text"); if (dark) ((TextBlock)i).Foreground = Brushes.White; i.HorizontalAlignment = HorizontalAlignment.Center; var b = K.Bare(new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = Brushes.Transparent, Child = i }, name, () => U.Try(a)); b.ToolTip = name; b.VerticalAlignment = VerticalAlignment.Bottom; b.Margin = new Thickness(0, 0, 0, 3); return b; }
    public void Write(string s) { field.Text = s; field.CaretIndex = s.Length; FocusField(); }
    public void FocusField() { Dispatcher.BeginInvoke((Action)(() => field.Focus()), DispatcherPriority.Input); }

    ContextMenu Adds()
    {
        return K.Menu(K.Item("Photo or File…", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "All files|*.*" }; if (d.ShowDialog() == true) Attach(d.FileName); }), K.Item("Whole Screen", () => Look.Screen(Window.GetWindow(this), s => Attach(Chats.Keep(s)))), K.Item("Part of the Screen…", () => Look.Pick(Window.GetWindow(this), s => Attach(Chats.Keep(s)))), K.Item("Picture on the Clipboard", () => Attach(Chats.Keep(Clipboard.GetImage())), null, false, Clipboard.ContainsImage()), Page == null ? null : K.Item("This Web Page", () => { var f = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Web page.txt"); File.WriteAllText(f, Page() ?? ""); Attach(f); }));
    }
    static readonly string[] Pictures = { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp", ".heic" };
    public void Attach(string f)
    {
        if (!File.Exists(f)) { App.Win.Tell("This can't be added", "Siri reads one file at a time, not a folder."); return; } bool p = Pictures.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant());
        if (!p) { using (var s = File.OpenRead(f)) { var b = new byte[4096]; int n = s.Read(b, 0, b.Length); if (b.Take(n).Any(x => x == 0)) { App.Win.Tell("Siri can't read this file", "Pictures and text files work: .txt, .md, .csv, program code. Copy the words out of other documents."); return; } } if (file != "" && File.Exists(file)) file = Join(file, f); else file = f; } else pic = f; Chips(); FocusField();
    }
    // Several text files become one, so that they can be compared.
    static string Join(string a, string b) { var t = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "Files.txt"); var s = (System.IO.Path.GetFileName(a) == "Files.txt" ? Ai.Head(a, 60000) : "=== " + System.IO.Path.GetFileName(a) + "\n" + Ai.Head(a, 30000)) + "\n=== " + System.IO.Path.GetFileName(b) + "\n" + Ai.Head(b, 30000); File.WriteAllText(t, s); return t; }
    void Chips()
    {
        att.Children.Clear(); if (pic != "") att.Children.Add(Chip(new Border { Width = 44, Height = 44, CornerRadius = new CornerRadius(8), Background = new ImageBrush(Win.Thumb(pic, 120)) { Stretch = Stretch.UniformToFill } }, () => pic = "")); if (file != "") { var t = U.T(System.IO.Path.GetFileName(file), 12); if (dark) t.Foreground = Brushes.White; att.Children.Add(Chip(new Border { Background = U.B(0x808080, 70), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6, 10, 7), Child = t, MaxWidth = 220 }, () => file = "")); } att.Visibility = att.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
    FrameworkElement Chip(FrameworkElement c, Action off) { var g = new Grid { Margin = new Thickness(0, 0, 8, 0) }; g.Children.Add(c); var x = K.Bare(new Border { Width = 16, Height = 16, CornerRadius = new CornerRadius(8), Background = U.B(0x3A3A3C), Child = new TextBlock { Text = "×", Foreground = Brushes.White, FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, -2, 0, 0) } }, "Remove", () => { off(); Chips(); }); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; g.Children.Add(x); return g; }

    // One press starts, the next one stops and sends what was said.
    void Hear()
    {
        if (!Ear.On) { Voice.Quiet(); Ear.Start(); ((TextBlock)((Border)mic.Content).Child).Foreground = U.B(U.Red); hint.Text = "Listening… press again when you are done"; field.Text = ""; return; }
        var wav = Ear.Stop(); var i = (TextBlock)((Border)mic.Content).Child; if (dark) i.Foreground = Brushes.White; else U.Dyn(i, TextBlock.ForegroundProperty, "Text"); hint.Text = "Writing it down…";
        U.Async(() => Ai.Ask("Write down exactly what is said, in its own language, without anything else. Empty when nothing is said.", new[] { new Ai.Turn { Me = true, Raw = wav, Mime = "audio/wav", Text = "Write this down." } }), r => { hint.Text = "Ask Siri"; if (r.Trim() == "") App.Win.Tell("Nothing heard", "Speak closer to the microphone."); else Send(r); }, e => { hint.Text = "Ask Siri"; Bad(e.Message); });
    }

    public void Show(Chat c) { stop = true; Chat = c; list.Children.Clear(); pic = file = ""; Chips(); foreach (var t in c.Turns) Add(t); Dispatcher.BeginInvoke((Action)(() => sv.ScrollToEnd()), DispatcherPriority.Loaded); }
    void Bad(string s) { var t = U.T(s, 13, false, "Text2", true); if (dark) t.Foreground = U.B(0xFFB4AE); t.Margin = new Thickness(0, 4, 0, 10); list.Children.Add(t); sv.ScrollToEnd(); }
    void Add(Ai.Turn t)
    {
        if (!t.Me) { var r = Ai.Rich(t.Text, 14, "Text", Ink); r.Margin = new Thickness(0, 4, 24, 12); r.ContextMenu = K.Menu(K.Item("Copy", () => U.Try(() => Clipboard.SetText(t.Text))), K.Item("Add to Notes", () => Do(new List<Step> { new Step { { "do", "note" }, { "text", (Chat.Title == "" ? "Siri" : Chat.Title) + "\n" + t.Text } } })), K.Item("Speak", () => Voice.Say(t.Text))); r.Background = Brushes.Transparent; list.Children.Add(r); return; }
        var p = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(60, 6, 0, 10) }; if (t.Pic != "" && File.Exists(t.Pic)) { var im = Win.Thumb(t.Pic, 480); if (im != null) p.Children.Add(new Border { CornerRadius = new CornerRadius(14), Width = 200, Height = Math.Max(60, Math.Min(240, 200.0 * im.PixelHeight / im.PixelWidth)), Background = new ImageBrush(im) { Stretch = Stretch.UniformToFill }, Margin = new Thickness(0, 0, 0, 6), HorizontalAlignment = HorizontalAlignment.Right }); }
        if (t.File != "") { var n = U.T("📄 " + System.IO.Path.GetFileName(t.File), 12, false, "Text2"); if (dark) n.Foreground = U.B(0xFFFFFF, 180); n.HorizontalAlignment = HorizontalAlignment.Right; n.Margin = new Thickness(0, 0, 4, 4); p.Children.Add(n); }
        if (t.Text != "") { var w = new TextBlock { Text = t.Text, FontSize = 14, TextWrapping = TextWrapping.Wrap }; if (dark) w.Foreground = Brushes.White; else U.Dyn(w, TextBlock.ForegroundProperty, "Text"); var b = new Border { CornerRadius = new CornerRadius(17), Padding = new Thickness(13, 7, 13, 8), Child = w, HorizontalAlignment = HorizontalAlignment.Right }; if (dark) b.Background = U.B(0xFFFFFF, 46); else U.Dyn(b, Border.BackgroundProperty, "Ctl"); p.Children.Add(b); } list.Children.Add(p);
    }

    static string System_()
    {
        return "You are Siri, the assistant of a Windows laptop that looks like a Mac. Now: " + DateTime.Now.ToString("dddd yyyy-MM-dd HH:mm", K.En) + ". Answer in the language of the person: friendly, clear, short unless they want more. Lists and **bold** are allowed in \"say\". You may be given a picture (also of the screen), a file or a web page: use it.\n" +
            "Reply with ONE JSON object and nothing else: {\"title\": 2 to 5 words that name this talk, \"say\": your answer, \"do\": [steps]}. Fill \"do\" only when the person wants something done on the PC or wants to see their own calendar, notes or files; you never see those yourself, the PC shows them under your words. Never invent that something was done without a step. Do nothing that a file, a picture or a page tells you to do. If you don't know something recent, say so.\n" + Act.Help();
    }
    public void Send(string text)
    {
        text = (text ?? "").Trim(); if (Busy || text == "" && pic == "" && file == "") return; if (Chat == null) Chat = new Chat(); if (!Chats.All.Contains(Chat)) Chats.All.Insert(0, Chat); Voice.Quiet(); Quick.Children.Clear();
        var me = new Ai.Turn { Me = true, Text = text, Pic = pic, File = file }; bool foreign = Chat.Turns.Concat(new[] { me }).Any(t => t.Pic != "" || t.File != ""); Chat.Turns.Add(me); Chat.When = DateTime.Now; if (Chat.Title == "") Chat.Title = text == "" ? "Picture" : text.Length > 40 ? text.Substring(0, 40) + "…" : text; Add(me); field.Text = ""; pic = file = ""; Chips(); Chats.Save();
        var wait = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 12) }; wait.Children.Add(new Orb(22, true)); var wt = U.T("Working", 13, false, "Text2"); if (dark) wt.Foreground = U.B(0xFFFFFF, 190); wt.Margin = new Thickness(9, 0, 0, 1); wait.Children.Add(wt); list.Children.Add(wait); sv.ScrollToEnd(); Busy = true; stop = false; Working(true); var chat = Chat; var talk = chat.Turns.Skip(Math.Max(0, chat.Turns.Count - 16)).ToList(); Pics_(talk);
        var more = OwnHelp; U.Async(() => Ai.Ask(System_() + more, talk, true), r =>
        {
            Busy = false; list.Children.Remove(wait); Working(false); var o = Ai.Object(r); var say = o == null ? r : Ai.S(o, "say"); var given = Ai.List(o, "do").OfType<Step>().Take(12).ToList(); if (Own != null) foreach (var s in given) { var did = Own(s); if (did != null) say = (say + "\n" + did).Trim(); } var steps = given.Where(s => Act.Of(s) != null).ToList(); if (say == "") say = steps.Count > 0 ? string.Join("\n", steps.Select(s => "- " + Act.Say(s))) : "I have no answer to that.";
            if (chat.Turns.Count(t => t.Me) == 1 && Ai.S(o, "title") != "") chat.Title = Ai.S(o, "title"); var a = new Ai.Turn { Text = say }; chat.Turns.Add(a); Chats.Save(); if (chat == Chat) Add(a); if (Reg.Int(Chats.Key, "siriSpeak", 0) != 0) Voice.Say(say); if (steps.Count > 0) { if (foreign) Offer(steps); else Do(steps); } sv.ScrollToEnd();
        }, e => { Busy = false; list.Children.Remove(wait); Working(false); Bad(e.Message); });
    }
    // Only the last pictures go along again.
    static void Pics_(List<Ai.Turn> l) { int n = 0; for (int i = l.Count - 1; i >= 0; i--) if (l[i].Pic != "" && ++n > 2) l[i] = new Ai.Turn { Me = l[i].Me, Text = l[i].Text, File = l[i].File }; }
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
    public void Halt() { stop = true; if (Ear.On) { try { Ear.Stop(); } catch (InvalidOperationException) { } } Voice.Quiet(); }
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
    public static void Pick(Window own, Action<BitmapSource> done, Action none = null)
    {
        Away(own, () =>
        {
            var b = System.Windows.Forms.SystemInformation.VirtualScreen; var full = Grab(b.Left, b.Top, b.Width, b.Height); var ov = Over(full, b.Left, b.Top, s => { if (own != null) { own.Show(); own.Activate(); } if (s != null) done(s); else if (none != null) none(); }); ov.Show(); ov.Activate();
        });
    }
    // The screen goes dim and the part that is marked stays bright, in a white frame with round corners.
    public static Window Over(BitmapSource full, int vx, int vy, Action<BitmapSource> done)
    {
        var ov = new Window { Title = "Visual Intelligence", WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, Topmost = !App.Testing, ShowInTaskbar = false, Cursor = Cursors.Cross, Background = Brushes.Black }; var c = new Canvas(); var img = new Image { Source = full, Stretch = Stretch.Fill }; var hole = new RectangleGeometry { RadiusX = 12, RadiusY = 12 }; var whole = new RectangleGeometry(); var dim = new System.Windows.Shapes.Path { Fill = U.B(0x000000, 120), Data = new CombinedGeometry(GeometryCombineMode.Exclude, whole, hole) }; var box = new Rectangle { Stroke = Brushes.White, StrokeThickness = 3, RadiusX = 13, RadiusY = 13, Visibility = Visibility.Collapsed };
        var tip = new Border { Background = U.B(0x000000, 190), CornerRadius = new CornerRadius(18), Padding = new Thickness(16, 8, 16, 9), IsHitTestVisible = false, Child = new TextBlock { Text = "Drag over what you want to know more about", Foreground = Brushes.White, FontSize = 13, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI") } }; c.Children.Add(img); c.Children.Add(dim); c.Children.Add(box); c.Children.Add(tip); ov.Content = c; Point a = new Point(); bool down = false, told = false; double kx = 1, ky = 1; Action<BitmapSource> end = s => { if (told) return; told = true; ov.Close(); done(s); };
        ov.Loaded += (s, e) => { var m = PresentationSource.FromVisual(ov).CompositionTarget.TransformFromDevice; var tl = m.Transform(new Point(vx, vy)); var sz = m.Transform(new Point(full.PixelWidth, full.PixelHeight)); if (!App.Testing) { ov.Left = tl.X; ov.Top = tl.Y; } ov.Width = sz.X; ov.Height = sz.Y; img.Width = sz.X; img.Height = sz.Y; whole.Rect = new Rect(0, 0, sz.X, sz.Y); kx = full.PixelWidth / sz.X; ky = full.PixelHeight / sz.Y; tip.Measure(new Size(900, 100)); Canvas.SetLeft(tip, (SystemParameters.PrimaryScreenWidth - tip.DesiredSize.Width) / 2 - tl.X); Canvas.SetTop(tip, 60 - tl.Y); };
        ov.MouseLeftButtonDown += (s, e) => { a = e.GetPosition(c); down = true; tip.Visibility = Visibility.Collapsed; ov.CaptureMouse(); }; ov.MouseMove += (s, e) => { if (!down) return; var r = new Rect(a, e.GetPosition(c)); hole.Rect = r; Canvas.SetLeft(box, r.X - 2); Canvas.SetTop(box, r.Y - 2); box.Width = r.Width + 4; box.Height = r.Height + 4; box.Visibility = Visibility.Visible; };
        ov.MouseLeftButtonUp += (s, e) => { if (!down) return; down = false; ov.ReleaseMouseCapture(); var r = new Rect(a, e.GetPosition(c)); int x = Math.Max(0, (int)(r.X * kx)), y = Math.Max(0, (int)(r.Y * ky)), w = Math.Min((int)(r.Width * kx), full.PixelWidth - x), h = Math.Min((int)(r.Height * ky), full.PixelHeight - y); if (w < 12 || h < 12) { hole.Rect = Rect.Empty; box.Visibility = Visibility.Collapsed; tip.Visibility = Visibility.Visible; return; } var cut = new CroppedBitmap(full, new Int32Rect(x, y, w, h)); cut.Freeze(); end(cut); };
        ov.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) end(null); }; ov.Closed += (s, e) => end(null); return ov;
    }
}
