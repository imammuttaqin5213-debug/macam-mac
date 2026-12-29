// Siri: every talk in one place, and the panel that Spotlight, the menus and the Shortcuts open over the other windows.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Siri")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { return App.Run(a, "Siri", x => { var w = new SiriWin(x); App.Win = w; return w; }, dir => ((SiriWin)App.Win).Check(dir)); }
}

class SiriWin : MacWin
{
    readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly TextBox find = new TextBox(); readonly TalkView talk = new TalkView(false); readonly TextBlock head = U.T("", 15, true); readonly DockPanel lead; readonly Border body = new Border(); bool quiet, grid; AskPanel panel;
    const string GridSign = "M2,2H7V7H2ZM9,2H14V7H9ZM2,9H7V14H2ZM9,9H14V14H9Z", ListSign = "M2,4H14M2,8H14M2,12H14", PenSign = "M13.6,2.4A1.6,1.6,0,0,0,11.3,2.4L6,7.7L5.4,10.6L8.3,10L13.6,4.7A1.6,1.6,0,0,0,13.6,2.4ZM12.5,9V12.2A1.6,1.6,0,0,1,10.9,13.8H3.8A1.6,1.6,0,0,1,2.2,12.2V5.1A1.6,1.6,0,0,1,3.8,3.5H7";

    public SiriWin(string arg) : base("Siri", "siri.png", 980, 660, 250)
    {
        App.Win = this; grid = Reg.Int(Chats.Key, "siriGrid", 0) != 0; var tg = Caps(Tool(SideSign, "Show or hide the talks", () => ToggleSide(lead)), Tool(PenSign, "New Conversation (Ctrl+N)", New)); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg);
        var fb = SearchBox(find); fb.Margin = new Thickness(12, 2, 12, 8); DockPanel.SetDock(fb, Side.Top); LeftSide.Children.Add(fb); LeftSide.Children.Add(side); find.TextChanged += (s, e) => List();
        side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (!quiet && i != null && i.Tag is Chat) See((Chat)i.Tag); };
        lead = new DockPanel { Margin = new Thickness(18, 10, 14, 6), Height = 34 }; Button view = null; view = Tool(grid ? ListSign : GridSign, "Show all talks as cards", () => { if (body.Child == talk) Cards(); else See(talk.Chat ?? new Chat()); }); Button more = null; more = Tool(0xE712, "More", () => K.Drop(more, More(talk.Chat))); var c = Caps(view, more); DockPanel.SetDock(c, Side.Right); lead.Children.Add(c); lead.Children.Add(head); DockPanel.SetDock(lead, Side.Top); RightSide.Children.Add(lead); RightSide.Children.Add(body); body.Child = talk;
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers != ModifierKeys.Control) return; if (e.Key == Key.N) { New(); e.Handled = true; } else if (e.Key == Key.F) { find.Focus(); e.Handled = true; } };
        Action upd = () => { List(); head.Text = talk.Chat == null || talk.Chat.Title == "" ? "New Conversation" : talk.Chat.Title; }; Chats.Changed += upd; Closed += (s, e) => { Chats.Changed -= upd; talk.Halt(); if (panel != null) panel.Close(); };
        var last = Chats.All.OrderByDescending(x => x.When).FirstOrDefault(); if (last != null && Reg.Int(Chats.Key, "siriOpen", 0) == 0) See(last); else New(); if (Apart(arg)) Dispatcher.BeginInvoke((Action)(() => Asked(arg)), DispatcherPriority.Loaded);
    }
    // panel:words, ask:file|file and look: open the panel, not this window.
    public override bool Apart(string arg) { return arg != null && (arg.StartsWith("panel:") || arg.StartsWith("ask:") || arg.StartsWith("look:") || arg.StartsWith("page:")); }
    protected override void Asked(string arg)
    {
        if (!Apart(arg)) return; var rest = arg.Substring(arg.IndexOf(':') + 1); if (arg.StartsWith("look:")) { Look.Pick(null, s => { var p = Open_(); p.Visual(s); }, () => { if (!IsVisible) Close(); }); return; }
        var w = Open_(); if (arg.StartsWith("ask:")) { foreach (var f in rest.Split('|').Where(File.Exists).Take(6)) w.Talk.Attach(f); w.Big(true); } else if (rest.Trim() == "") w.Big(true); else w.Talk.Send(rest);
    }
    AskPanel Open_() { if (panel != null) panel.Close(); panel = new AskPanel(c => { panel.Close(); if (!IsVisible) Show(); if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); See(c); }); var p = panel; p.Closed += (s, e) => { if (panel == p) panel = null; if (panel == null && !IsVisible) Close(); }; p.Show(); p.Activate(); return p; }

    void New() { See(new Chat()); }
    void See(Chat c) { body.Child = talk; talk.Show(c); head.Text = c.Title == "" ? "New Conversation" : c.Title; List(); talk.FocusField(); }
    static string Group(Chat c) { int n = (DateTime.Today - c.When.Date).Days; return c.Pin ? "Pinned" : n <= 0 ? "Today" : n == 1 ? "Yesterday" : n < 7 ? "Previous 7 Days" : n < 30 ? "Previous 30 Days" : c.When.ToString("MMMM yyyy", K.En); }
    IEnumerable<Chat> Found() { var q = find.Text.Trim(); return Chats.All.Where(c => c.Turns.Count > 0 && (q == "" || c.Title.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 || c.Turns.Any(t => t.Text.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0))).OrderByDescending(c => c.Pin).ThenByDescending(c => c.When); }
    static string First(Chat c) { var t = c.Turns.LastOrDefault(x => !x.Me); return t == null ? "" : System.Text.RegularExpressions.Regex.Replace(t.Text, @"[*#`]|\s+", m => m.Value.Trim() == "" ? " " : ""); }
    void List()
    {
        quiet = true; side.Items.Clear(); string g = null; int lines = Math.Max(0, Math.Min(2, Reg.Int(Chats.Key, "siriPreview", 1))); foreach (var x in Found()) { var c = x; if (Group(c) != g) side.Items.Add(SideHead(g = Group(c))); var p = new StackPanel { Width = 206, Margin = new Thickness(0, 5, 0, 6) }; p.Children.Add(new TextBlock { Text = c.Title, FontSize = 13, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis }); if (lines > 0) p.Children.Add(new TextBlock { Text = First(c), FontSize = 12, Opacity = .65, TextWrapping = lines > 1 ? TextWrapping.Wrap : TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, MaxHeight = 17 * lines }); var i = new ListBoxItem { Content = p, Tag = c, ContextMenu = More(c) }; AutomationProperties.SetName(i, c.Title); side.Items.Add(i); if (c == talk.Chat) side.SelectedItem = i; } quiet = false;
        if (side.Items.Count == 0) side.Items.Add(new ListBoxItem { IsEnabled = false, Content = U.T(find.Text == "" ? "Your talks with Siri are kept here." : "No results", 12, false, "Text2", true), Height = 60 }); if (body.Child != talk) Cards();
    }
    ContextMenu More(Chat c)
    {
        bool on = c != null && c.Turns.Count > 0; return K.Menu(K.Item(on && c.Pin ? "Unpin" : "Pin", () => { c.Pin = !c.Pin; Chats.Save(); }, null, false, on), K.Item("Rename…", () => { var t = K.Field(c.Title, "Name"); Ask("Rename Conversation", "", "Rename", () => { if (t.Text.Trim() != "") { c.Title = t.Text.Trim(); Chats.Save(); } }, t); }, null, false, on), K.Item("Add to Notes", () => talk.Do(new List<Dictionary<string, object>> { new Dictionary<string, object> { { "do", "note" }, { "text", c.Title + "\n" + string.Join("\n\n", c.Turns.Select(t => (t.Me ? "Me: " : "Siri: ") + t.Text)) } } }), null, false, on), new Separator(),
            K.Item("Delete", () => Ask("Delete “" + c.Title + "”?", "This conversation is removed from this PC.", "Delete", () => { Chats.Drop(c); if (c == talk.Chat) New(); }), null, false, on), new Separator(), K.Item("Siri Settings…", () => U.Open(System.IO.Path.Combine(App.Dir, "System Settings.exe"), "siri")));
    }
    // All talks as cards.
    void Cards()
    {
        var w = new WrapPanel { Margin = new Thickness(14, 6, 6, 14) }; foreach (var x in Found()) { var c = x; var p = new StackPanel(); p.Children.Add(U.T(c.Title, 14, true)); var t = U.T(First(c), 12, false, "Text2", true); t.Margin = new Thickness(0, 6, 0, 0); t.VerticalAlignment = VerticalAlignment.Top; t.MaxHeight = 98; p.Children.Add(t); var d = new DockPanel(); var when = U.T((c.Pin ? "📌 " : "") + K.Day(c.When), 11, false, "Text2"); DockPanel.SetDock(when, Side.Bottom); d.Children.Add(when); d.Children.Add(p); var b = K.Bare(U.Dyn(new Border { Width = 206, Height = 170, CornerRadius = new CornerRadius(18), Padding = new Thickness(15, 13, 15, 12), Child = d }, Border.BackgroundProperty, "Card"), c.Title, () => See(c)); b.Margin = new Thickness(6); b.ContextMenu = More(c); w.Children.Add(b); }
        body.Child = w.Children.Count == 0 ? X.Empty("No conversations yet") : (FrameworkElement)new ScrollViewer { Style = (Style)U.Res["Over"], Content = w }; head.Text = "All Conversations";
    }

    public void Check(string dir)
    {
        K.Must(Ai.Text("{\"candidates\":[{\"content\":{\"parts\":[{\"text\":\"a\"},{\"text\":\"b\"}]}}]}") == "ab", "answer"); var o = Ai.Object("```json\n{\"say\":\"x\",\"do\":[{\"do\":\"volume\",\"level\":40}]}\n```"); K.Must(Ai.S(o, "say") == "x" && Act.Say((Dictionary<string, object>)Ai.List(o, "do")[0]) == "Set the volume to 40%", "object"); K.Must(Ai.Object("no") == null, "no object");
        var run = new Act.Run_(); Act.All(new[] { new Dictionary<string, object> { { "do", "reminder" }, { "title", "Beli telur" }, { "at", DateTime.Today.AddDays(1).AddHours(9).ToString("s") } }, new Dictionary<string, object> { { "do", "event" }, { "title", "Rapat" }, { "from", DateTime.Today.AddDays(1).AddHours(10).ToString("s") } }, new Dictionary<string, object> { { "do", "note" }, { "text", "Belanja\nTelur" } }, new Dictionary<string, object> { { "do", "note" }, { "text", "Susu" }, { "append", "belanja" } }, new Dictionary<string, object> { { "do", "timer" }, { "minutes", 5 } }, new Dictionary<string, object> { { "do", "agenda" }, { "day", DateTime.Today.AddDays(1).ToString("yyyy-MM-dd") } } }, run);
        K.Must(Store.Read("reminders.txt").Any(r => Store.At(r, 3) == "Beli telur" && Store.At(r, 6) == "1"), "reminder"); K.Must(Store.Read("notes.txt").Count(r => r[0] == "note") == 1 && Store.At(Store.Read("notes.txt").First(r => r[0] == "note"), 6).EndsWith("Susu"), "note"); K.Must(run.Cards.Count == 2 && run.Cards[0].Title == "Rapat" && run.Cards[1].Title.Contains("–"), "agenda"); try { Act.One(new Dictionary<string, object> { { "do", "format" } }, run); K.Must(false, "unknown step"); } catch (InvalidOperationException) { }
        Ai.Fake = (s, t) => "{\"title\":\"Makan malam cepat\",\"say\":\"Coba **nasi goreng telur**, siap dalam 15 menit:\\n1. Tumis bawang dan telur\\n2. Masukkan nasi, kecap, garam\\n3. Aduk sampai panas\\n\\nMau kubuatkan daftar belanjanya?\",\"do\":[]}"; New(); talk.Send("Masak apa yang cepat buat malam ini?"); App.Shot(dir + "/siri.png"); K.Must(Chats.All.Count == 1 && Chats.All[0].Title == "Makan malam cepat" && Chats.All[0].Turns.Count == 2, "talk");
        var old = new Chat { Title = "Rencana liburan", Pin = true, When = DateTime.Now.AddDays(-3) }; old.Turns.Add(new Ai.Turn { Me = true, Text = "Bantu susun liburan tiga hari" }); old.Turns.Add(new Ai.Turn { Text = "Hari pertama santai dulu, hari kedua jalan pagi, hari ketiga belanja oleh-oleh." }); Chats.All.Add(old); Chats.Save(); Chats.Load(); K.Must(Chats.All.Count == 2 && Chats.All.Any(c => c.Pin && c.Turns.Count == 2), "file"); Cards(); App.Shot(dir + "/siri-cards.png"); find.Text = "oleh"; K.Must(Found().Count() == 1, "search"); find.Text = ""; See(Chats.All.First(c => !c.Pin));
        var pn = new AskPanel(c => { }); pn.Left = -3000; pn.Show(); pn.Talk.Show(Chats.All.First(c => !c.Pin)); pn.Big(true); pn.Save(dir + "/panel.png"); pn.Big(false); pn.Save(dir + "/panel-working.png"); pn.Close(); New(); App.Shot(dir + "/siri-new.png");
    }
}

// Over the other windows: a small pill while Siri works, then a tall glass that is black at the top and clear at the bottom.
class AskPanel : Window
{
    public readonly TalkView Talk = new TalkView(true); readonly Border card, pill; readonly Grid all = new Grid { VerticalAlignment = VerticalAlignment.Top };
    public AskPanel(Action<Chat> expand)
    {
        Title = "Ask Siri"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = !App.Testing; Width = 440; var a = SystemParameters.WorkArea; Height = Math.Min(680, a.Height - 60); WindowStartupLocation = WindowStartupLocation.Manual; Left = a.Left + (a.Width - Width) / 2; Top = a.Top + 14; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display); UseLayoutRounding = true;
        var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(new Orb(20, true)); row.Children.Add(new TextBlock { Text = "Working", Foreground = Brushes.White, FontSize = 13, Margin = new Thickness(9, 0, 4, 1), VerticalAlignment = VerticalAlignment.Center }); pill = new Border { CornerRadius = new CornerRadius(17), Height = 34, Padding = new Thickness(8, 0, 12, 0), Background = U.B(0x050506, 238), BorderBrush = U.B(0xFFFFFF, 40), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top, Child = row };
        var glass = new LinearGradientBrush(new GradientStopCollection { new GradientStop(U.C(0x000000, 246), 0), new GradientStop(U.C(0x08080A, 232), .45), new GradientStop(U.C(0x26262A, 196), 1) }, 90); glass.Freeze(); var d = new DockPanel(); var top = new DockPanel { Height = 40, Margin = new Thickness(10, 8, 10, 0), Background = Brushes.Transparent, LastChildFill = false }; var x = Key_("M4.5,4.5L11.5,11.5M11.5,4.5L4.5,11.5", "Close (Esc)", Close); var big = Key_("M9.5,2.8H13.2V6.5M13.2,2.8L9.2,6.8M6.5,13.2H2.8V9.5M2.8,13.2L6.8,9.2", "Open in Siri", () => expand(Talk.Chat ?? new Chat())); DockPanel.SetDock(big, Side.Right); top.Children.Add(x); top.Children.Add(big); top.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }; DockPanel.SetDock(top, Side.Top); d.Children.Add(top); d.Children.Add(Talk);
        card = new Border { CornerRadius = new CornerRadius(26), Background = glass, BorderBrush = U.B(0xFFFFFF, 46), BorderThickness = new Thickness(1), Child = d, Visibility = Visibility.Collapsed, RenderTransformOrigin = new Point(.5, 0) }; all.Children.Add(card); all.Children.Add(pill); Content = all; Talk.Show(new Chat());
        Talk.Working = w => { if (!w) Big(true); else if (card.Visibility != Visibility.Visible) Big(false); }; PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Close(); } }; Closed += (s, e) => Talk.Halt();
        SourceInitialized += (s, e) => { var h = new WindowInteropHelper(this).Handle; SetWindowLongW(h, -20, GetWindowLongW(h, -20) | 0x80); };   // Not in Alt+Tab, and no genie.
    }
    [System.Runtime.InteropServices.DllImport("user32")] static extern int GetWindowLongW(IntPtr h, int i); [System.Runtime.InteropServices.DllImport("user32")] static extern int SetWindowLongW(IntPtr h, int i, int v);
    static Button Key_(string sign, string name, Action a) { var b = K.Bare(new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = U.B(0xFFFFFF, 34), Child = new System.Windows.Shapes.Path { Data = Geometry.Parse(sign), Stroke = Brushes.White, StrokeThickness = 1.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Width = 16, Height = 16, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }, name, a); b.ToolTip = name; return b; }
    // The pill opens into the glass.
    public void Big(bool on)
    {
        bool was = card.Visibility == Visibility.Visible; card.Visibility = on ? Visibility.Visible : Visibility.Collapsed; pill.Visibility = on ? Visibility.Collapsed : Visibility.Visible; card.Height = Height; if (!on) return; Talk.FocusField(); if (was || App.Testing || !SystemParameters.ClientAreaAnimation) return;
        var sc = new ScaleTransform(.6, .12); card.RenderTransform = sc; var ease = new CubicEase(); var t = TimeSpan.FromMilliseconds(320); sc.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, t) { EasingFunction = ease }); sc.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, t) { EasingFunction = ease }); card.BeginAnimation(OpacityProperty, new DoubleAnimation(.4, 1, t));
    }
    // What was marked on the screen, with the things that can be done with it.
    public void Visual(BitmapSource s)
    {
        var f = Chats.Keep(s); Talk.Attach(f); Big(true); Action<string, Action> q = (n, a) => { var b = K.Bare(new Border { CornerRadius = new CornerRadius(15), Background = U.B(0xFFFFFF, 40), Padding = new Thickness(12, 6, 12, 7), Child = new TextBlock { Text = n, Foreground = Brushes.White, FontSize = 12.5 } }, n, a); b.Margin = new Thickness(0, 0, 6, 0); Talk.Quick.Children.Add(b); };
        q("Look Up", () => Talk.Send("What is this? Name it and tell the most useful facts. For food: estimate calories, protein, carbohydrates and fat. Answer in the language of the laptop's user: " + System.Globalization.CultureInfo.CurrentUICulture.EnglishName + " or the language in the picture."));
        q("Image Search", () => U.Async(() => Ai.Ask("Give 3 to 7 search words that find pictures like this one. Only the words.", new[] { new Ai.Turn { Me = true, Pic = f, Text = "Search words" } }), w => { U.Open("https://www.google.com/search?udm=2&q=" + Uri.EscapeDataString(w)); Close(); }, e => App.Win.Tell("The search didn't work", e.Message)));
        q("Add to Calendar", () => Talk.Send("Add the date or event in this picture to my calendar."));
    }
    public void Save(string file) { UpdateLayout(); for (int i = 0; i < 6; i++) App.Pump(); var v = new DrawingVisual(); using (var dc = v.RenderOpen()) { dc.DrawRectangle(U.B(0xC46A2B), null, new Rect(0, 0, ActualWidth, ActualHeight)); dc.DrawRectangle(new VisualBrush(all), null, new Rect(0, 0, all.ActualWidth, all.ActualHeight)); } var r = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32); r.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var o = File.Create(file)) e.Save(o); }
}
