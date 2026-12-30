// Pages of System Settings that came with macOS 27: Siri, subtitles, the glass preview, battery charts and text replacements.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Xml.Linq;
using DS = Dock;

static partial class Pages
{
    const string Own = @"HKCU\Software\MacamMac";
    static FrameworkElement OwnToggle(string label, string key, string sub = null) { return U.Toggle(label, Reg.Int(Own, key, 0) != 0, v => Reg.Set(Own, key, v ? 1 : 0), sub); }
    static FrameworkElement OwnPop(string label, string key, string[] names, int def = 0, string sub = null) { return U.Popup(label, names, Math.Max(0, Math.Min(names.Length - 1, Reg.Int(Own, key, def))), i => Reg.Set(Own, key, i), sub); }

    // ---- Siri --------------------------------------------------------------
    static UIElement Siri()
    {
        var voices = new List<string> { "Automatic" }; try { using (var x = new System.Speech.Synthesis.SpeechSynthesizer()) voices.AddRange(x.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo.Name)); } catch (PlatformNotSupportedException) { }
        bool on = DS.On("siri", true); Action<bool> set = v => { DS.Set("siri", v ? 1 : 0); App.Win.Refresh(); };
        var sw = U.Toggle("Siri", on, v => { if (v || App.Testing) { set(v); return; } App.Win.Ask("Turn off Siri?", "Spotlight then only searches, and the microphone goes away. Your talks are kept.", "Turn Off", () => set(false), null, "Cancel", () => App.Win.Refresh()); }, "Ask in Spotlight, in the Siri app or by voice.");
        var test = U.Btn("Play a Sample", () => { var s = new System.Speech.Synthesis.SpeechSynthesizer(); var v = Reg.Str(Own, "siriVoice", ""); if (v != "") s.SelectVoice(v); s.Rate = Math.Max(-10, Math.Min(10, Reg.Int(Own, "siriPace", 0))); s.SpeakCompleted += (o, e) => s.Dispose(); s.SpeakAsync(new System.Globalization.CultureInfo("en").Equals(s.Voice.Culture.Parent) ? "Hi, I'm Siri. This is how I sound." : "Hai, aku Siri. Begini suaraku."); });
        return U.Page(U.Hero(0xE99A, U.Purple, "Siri", "Siri answers questions, works with your apps and looks at what you show it. What you ask, and the part of the screen you pick, is sent to Google Gemini."), U.Group(sw, ModToggle("Spotlight", "spotlight", true, "The search field on the desktop.")),
            !on ? null : U.Head("Siri Requests"), !on ? null : U.Group(U.Popup("Voice", voices, Math.Max(0, voices.IndexOf(Reg.Str(Own, "siriVoice", ""))), i => Reg.Set(Own, "siriVoice", i == 0 ? "" : voices[i])), U.SliderRow("Pace", -6, 6, Reg.Int(Own, "siriPace", 0), v => Reg.Set(Own, "siriPace", (int)Math.Round(v)), false, "Slow", "Fast", 0, 0, 0), OwnPop("Responses", "siriSpeak", new[] { "Silent", "Spoken" }), U.Row("Sample", test)),
            !on ? null : U.Head("Siri App"), !on ? null : U.Group(OwnPop("Opens to", "siriOpen", new[] { "Last conversation", "New conversation" }), OwnPop("Keep conversations", "siriKeep", new[] { "Forever", "30 days", "1 year" }, 0, "Pinned conversations always stay."), OwnPop("Preview", "siriPreview", new[] { "None", "1 line", "2 lines" }, 1), U.Row("Conversations", U.Btn("Open Siri", () => U.Open(System.IO.Path.Combine(App.Dir, "Siri.exe"))))),
            U.Head("Spotlight"), U.Group(ClipKeep()), U.Group(U.Link("Copilot", "ms-settings:privacy-copilot", 0xE99A, U.Purple), U.Link("Speech", "ms-settings:speech", 0xE720, U.Gray), U.Link("Voice activation", "ms-settings:privacy-voiceactivation", 0xE767, U.Gray)));
    }
    static FrameworkElement ClipKeep() { int[] m = { 30, 480, 10080 }; return U.Popup("Keep copied text for", new[] { "30 minutes", "8 hours", "7 days" }, Math.Max(0, Array.IndexOf(m, Reg.Int(Own, "clipKeep", 480))), i => Reg.Set(Own, "clipKeep", m[i]), "Shown under Clipboard in Spotlight. It stays in memory and is gone after a restart; what a password manager copies is left out."); }

    // ---- Subtitles ---------------------------------------------------------
    static UIElement Subtitles()
    {
        return U.Page(U.Head("Generated Subtitles"), U.Group(OwnToggle("Show automatically", "capOn", "The words of a video are written down on this PC. Nothing is sent anywhere."), OwnToggle("Show when muted", "capMuted"), OwnToggle("Show on skip back", "capBack", "For 30 seconds after you go back a little."), OwnToggle("Translate to English", "capEnglish")), U.Note("Used by QuickTime Player for the videos you open in it."),
            U.Head("Other Apps"), U.Group(U.Val("Live captions of any sound", "Press Win + Ctrl + L"), U.Link("Caption style", "ms-settings:easeofaccess-closedcaptioning")));
    }

    // ---- Liquid Glass ------------------------------------------------------
    const string Dog = "M8,30V20Q8,14 14,14H34L40,6L43,11L52,13V18L44,21V30H39V24H16V30ZM8,18Q3,16 3,9";
    static UIElement Effects()
    {
        double now = DS.Get("glassTint", 20); var art = new StackPanel { Margin = new Thickness(22, 16, 22, 90) }; Action<string, double, bool> p = (s, z, b) => { var t = U.T(s, z, b, "Text", true); t.Margin = new Thickness(0, 0, 0, 9); art.Children.Add(t); };
        p("How glass behaves", 19, true); var sky = new Border { Height = 96, CornerRadius = new CornerRadius(12), Margin = new Thickness(0, 2, 0, 12) }; var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) }; foreach (var c in new[] { 0x3A7BFFu, 0x8C5CFFu, 0xFF5C8Au, 0xFFB03Au }) g.GradientStops.Add(new GradientStop(U.C(c), g.GradientStops.Count / 3.0)); sky.Background = g; art.Children.Add(sky);
        p("A sheet of glass takes on the colours of whatever lies under it. Scroll this page and watch the bar below: over the picture it turns bright, over the text it calms down.", 12.5, false); p("Clear glass shows the most of what is behind it. Tinted glass is easier to read on, because the words behind it fade away.", 12.5, false);
        foreach (var s in new[] { "The change is visible at once in the Dock, the widgets, Spotlight and the windows.", "Text and signs on the glass always keep enough contrast.", "Nothing more to see here.", "Really.", "You are still scrolling." }) p(s, 12.5, false); art.Children.Add(new Border { Height = 260 });
        var dog = new System.Windows.Shapes.Path { Data = Geometry.Parse(Dog), StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round, Width = 60, Height = 34, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Center }; dog.SetResourceReference(Shape.StrokeProperty, "Text"); art.Children.Add(dog); var moof = U.T("Moof!", 12, true); moof.HorizontalAlignment = HorizontalAlignment.Center; moof.Margin = new Thickness(0, 6, 0, 0); art.Children.Add(moof);
        var sv = new ScrollViewer { Style = (Style)U.Res["Over"], Content = art, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; var paper = new Border { Child = sv }; paper.SetResourceReference(Border.BackgroundProperty, "Card"); const double W = 230, H = 44; var behind = new VisualBrush(paper) { Stretch = Stretch.Fill, ViewboxUnits = BrushMappingMode.Absolute, AutoLayoutContent = false }; var blur = new BlurEffect { RenderingBias = RenderingBias.Performance }; var shot = new Rectangle { Fill = behind, Effect = blur, Margin = new Thickness(-10) }; var film = new Border(); var bar = new Grid { Width = W, Height = H, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 14), Clip = new RectangleGeometry(new Rect(0, 0, W, H), 22, 22) };
        var signs = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; foreach (var s in new[] { 0xE72B, 0xE72A, 0xE72D, 0xE734, 0xE8C8 }) { var i = U.Icon(s, 15, "Text"); i.Margin = new Thickness(11, 0, 11, 0); signs.Children.Add(i); } var rim = new Border { CornerRadius = new CornerRadius(22), BorderThickness = new Thickness(1) }; rim.SetResourceReference(Border.BorderBrushProperty, "Line"); bar.Children.Add(shot); bar.Children.Add(film); bar.Children.Add(signs); bar.Children.Add(rim);
        Action<double> look = v => { film.Background = U.B(App.Win.IsLight ? 0xFFFFFFu : 0x1C1C1Eu, (byte)(20 + v * 2.05)); blur.Radius = 5 + v * .2; }; look(now); var host = new Grid { Height = 230 }; host.Children.Add(paper); host.Children.Add(bar); host.SizeChanged += (s, e) => { behind.Viewbox = new Rect(host.ActualWidth / 2 - W / 2 - 10, host.ActualHeight - 14 - H - 10, W + 20, H + 20); host.Clip = new RectangleGeometry(new Rect(0, 0, host.ActualWidth, host.ActualHeight), 12, 12); };
        return U.Page(U.Group(U.SliderRow("Liquid Glass", 0, 100, now, v => { look(v); DS.Set("glassTint", (int)v); }, true, "Clear", "Tinted"), host), U.Group(Widgets.Films()[0], Widgets.Films()[1], U.Toggle("See-through apps", Reg.Int(@"HKCU\Software\MacamMac", "appGlass", 1) != 0, v => { Reg.Set(@"HKCU\Software\MacamMac", "appGlass", v ? 1 : 0); App.Win.Theme(App.Win.IsLight); U.Async(() => { Win.Changed("ImmersiveColorSet"); return 0; }, r => { }); }, "What is behind a macOS app shines through its left side."), U.Toggle("Transparency in Windows", Reg.Int(Pers, "EnableTransparency", 1) != 0, v => { Reg.Set(Pers, "EnableTransparency", v ? 1 : 0); App.Win.Theme(App.Win.IsLight); U.Async(() => { Win.Changed("ImmersiveColorSet"); return 0; }, r => { }); }, "Menus and panels of Windows itself."), ModToggle("Glass in File Explorer", "explorerGlass"), ModToggle("Springy movement", "jellyEffect"), U.SliderRow("Animation speed", 25, 200, DS.Get("animationSpeed", 100), v => DS.Set("animationSpeed", (int)v), false, "Slow", "Fast", 0, 0, 100)));
    }

    // ---- Battery charts ----------------------------------------------------
    class Use { public DateTime At; public double Level, Spent; public bool Ac; }
    static bool tenDays;
    // Windows' own battery report, read once and thrown away.
    static List<Use> Report()
    {
        var f = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "macam-battery-" + Process.GetCurrentProcess().Id + ".xml");
        try
        {
            using (var p = Process.Start(new ProcessStartInfo("powercfg.exe", "/batteryreport /xml /duration 10 /output \"" + f + "\"") { UseShellExecute = false, CreateNoWindow = true })) if (!p.WaitForExit(15000) || p.ExitCode != 0) throw new InvalidOperationException("Windows has no battery report.");
            return Uses(XDocument.Load(f));
        }
        finally { if (File.Exists(f)) File.Delete(f); }
    }
    static List<Use> Uses(XDocument d) { Func<XElement, string, double> n = (e, k) => { double v; return double.TryParse((string)e.Attribute(k), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : 0; }; return d.Descendants().Where(e => e.Name.LocalName == "UsageEntry" && n(e, "FullChargeCapacity") > 0).Select(e => new Use { At = DateTime.Parse((string)e.Attribute("LocalTimestamp"), System.Globalization.CultureInfo.InvariantCulture), Level = Math.Min(1, n(e, "ChargeCapacity") / n(e, "FullChargeCapacity")), Spent = Math.Max(0, n(e, "Discharge")) / n(e, "FullChargeCapacity"), Ac = (string)e.Attribute("Ac") == "1" }).OrderBy(u => u.At).ToList(); }
    // The level at the start of each half hour, or what was used on each day.
    static List<Use> Bars(List<Use> all, bool days, DateTime now)
    {
        var l = new List<Use>(); if (days) { for (int i = 9; i >= 0; i--) { var d = now.Date.AddDays(-i); l.Add(new Use { At = d, Level = all.Where(u => u.At.Date == d).Sum(u => u.Spent) }); } return l; }
        var from = now.AddHours(-24); for (int i = 0; i < 48; i++) { var t = from.AddMinutes(30 * i); var u = all.LastOrDefault(x => x.At <= t.AddMinutes(30)); l.Add(new Use { At = t, Level = u == null ? 0 : u.Level, Ac = u != null && u.Ac }); } return l;
    }
    static FrameworkElement Chart(List<Use> all)
    {
        var bars = Bars(all, tenDays, DateTime.Now); double top = tenDays ? Math.Max(1, Math.Ceiling(bars.Max(b => b.Level))) : 1; const double H = 120; var g = new Grid { Margin = new Thickness(14, 12, 14, 10) }; g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(H) }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        for (int i = 0; i < 3; i++) { var ln = new Border { Height = 1, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, i * (H - 1) / 2, 0, 0) }; ln.SetResourceReference(Border.BackgroundProperty, "Line"); g.Children.Add(ln); var t = U.T(Math.Round(top * 100 * (2 - i) / 2) + "%", 10, false, "Text2"); t.VerticalAlignment = VerticalAlignment.Top; t.Margin = new Thickness(8, Math.Max(0, i * H / 2 - (i == 2 ? 13 : i == 1 ? 7 : 0)), 0, 0); Grid.SetColumn(t, 1); g.Children.Add(t); }
        var u = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Columns = bars.Count }; foreach (var b in bars) { var c = new Grid { Background = Brushes.Transparent, ToolTip = tenDays ? b.At.ToString("d MMMM") + ": " + Math.Round(b.Level * 100) + "% used" : b.At.ToString("HH:mm") + ": " + Math.Round(b.Level * 100) + "%" + (b.Ac ? ", power adapter" : "") }; c.Children.Add(new Border { Height = Math.Max(b.Level > 0 ? 2 : 0, H * b.Level / top), VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(tenDays ? 7 : 1, 0, tenDays ? 7 : 1, 0), CornerRadius = new CornerRadius(2, 2, 0, 0), Background = U.B(tenDays ? U.Blue : b.Level <= .2 ? U.Red : U.Green, (byte)(b.Ac && !tenDays ? 130 : 255)) }); u.Children.Add(c); } g.Children.Add(u);
        var x = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Margin = new Thickness(0, 5, 0, 0) }; foreach (var b in bars.Where((b, i) => tenDays || i % 8 == 0)) x.Children.Add(U.T(tenDays ? b.At.ToString("ddd") : b.At.ToString("HH:mm"), 10, false, "Text2")); if (tenDays) foreach (TextBlock t in x.Children) t.HorizontalAlignment = HorizontalAlignment.Center; Grid.SetRow(x, 1); g.Children.Add(x); return g;
    }
    static UIElement Charts()
    {
        var box = new Border { MinHeight = 160 }; var wait = U.T("Reading…", 12, false, "Text2"); wait.HorizontalAlignment = HorizontalAlignment.Center; wait.VerticalAlignment = VerticalAlignment.Center; box.Child = wait; List<Use> data = null; var hint = U.T("", 11, false, "Text2", true); Action show = () => { if (data == null) return; box.Child = data.Count == 0 ? (UIElement)U.T("Windows has kept nothing yet.", 12, false, "Text2") : Chart(data); hint.Text = tenDays ? "How much of a full battery was used on each day." : "The battery level. Lighter bars: on the power adapter."; };
        U.Async(Report, r => { data = r; show(); }, e => { wait.Text = e.Message; }); hint.Margin = new Thickness(14, 0, 14, 12); var p = new StackPanel(); p.Children.Add(box); p.Children.Add(hint); return U.Group(U.Popup("Show", new[] { "Last 24 Hours", "Last 10 Days" }, tenDays ? 1 : 0, i => { tenDays = i == 1; show(); }), p);
    }

    // ---- Text replacements, typed out by Espanso when that is installed ----
    static readonly string EspansoExe = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Espanso\espansod.exe"), EspansoFile = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"espanso\match\macam.yml");
    static List<KeyValuePair<string, string>> Swaps(string yml) { var j = new System.Web.Script.Serialization.JavaScriptSerializer(); return Regex.Matches(yml, "- trigger: (\".*\")\\r?\\n\\s+replace: (\".*\")").Cast<Match>().Select(m => new KeyValuePair<string, string>(j.Deserialize<string>(m.Groups[1].Value), j.Deserialize<string>(m.Groups[2].Value))).ToList(); }
    static string Yml(IEnumerable<KeyValuePair<string, string>> l) { var j = new System.Web.Script.Serialization.JavaScriptSerializer(); return "# Written by System Settings > Keyboard > Text Replacements.\nmatches:" + (l.Any() ? "\n" + string.Concat(l.Select(x => "  - trigger: " + j.Serialize(x.Key) + "\n    replace: " + j.Serialize(x.Value) + "\n    word: true\n")) : " []\n"); }
    static UIElement Replacements()
    {
        if (!File.Exists(EspansoExe)) return U.Page(U.Group(U.Val("Text Replacements", "Needs the free program Espanso"), U.Link("espanso.org", "https://espanso.org")));
        var all = File.Exists(EspansoFile) ? Swaps(File.ReadAllText(EspansoFile)) : new List<KeyValuePair<string, string>>(); Action save = () => { Directory.CreateDirectory(System.IO.Path.GetDirectoryName(EspansoFile)); File.WriteAllText(EspansoFile, Yml(all)); App.Win.Refresh(); }; bool on = Process.GetProcessesByName("espansod").Length > 0;
        Action<string> run = a => { using (var p = Process.Start(new ProcessStartInfo(EspansoExe, a) { UseShellExecute = false, CreateNoWindow = true })) { } }; var rows = all.Select((x, i) => (UIElement)U.Row(x.Key, U.Right(U.T(x.Value.Length > 40 ? x.Value.Substring(0, 40) + "…" : x.Value, 12, false, "Text2"), U.Btn("Delete", () => { all.RemoveAt(i); save(); })))).ToList(); if (rows.Count == 0) rows.Add(U.Row("No replacements yet"));
        return U.Page(U.Group(U.Toggle("Replace text while typing", on, v => run(v ? "start --unmanaged" : "stop"), "Works in every app, through Espanso.")), U.Group(rows), U.Buttons(U.Btn("Add…", () =>
        {
            var a = new TextBox { Width = 230, Margin = new Thickness(0, 0, 0, 8) }; var b = new TextBox { Width = 230 }; var p = new StackPanel(); p.Children.Add(U.T("Replace", 11, false, "Text2")); p.Children.Add(a); p.Children.Add(U.T("With", 11, false, "Text2")); p.Children.Add(b); App.Win.Ask("New Text Replacement", "", "Add", () => { var k = a.Text.Trim(); if (k == "" || b.Text == "") return; all.RemoveAll(x => x.Key == k); all.Add(new KeyValuePair<string, string>(k, b.Text)); save(); }, p);
        }, true)));
    }

    // Self-check of what these pages work out.
    public static void CheckMore()
    {
        Action<bool, string> must = (ok, w) => { if (!ok) App.Log(new Exception("check failed: " + w)); }; var l = new List<KeyValuePair<string, string>> { new KeyValuePair<string, string>("omw", "On my \"way\"!\nBaris: dua \\ ok") }; must(Swaps(Yml(l)).SequenceEqual(l) && Swaps(Yml(l.Take(0))).Count == 0, "text replacements survive being written");
        var now = new DateTime(2026, 12, 30, 12, 0, 0); var u = Uses(XDocument.Parse("<r xmlns=\"http://x\"><UsageEntry LocalTimestamp=\"2026-12-30T09:00:00\" Ac=\"0\" ChargeCapacity=\"50\" Discharge=\"25\" FullChargeCapacity=\"100\"/><UsageEntry LocalTimestamp=\"2026-12-29T09:00:00\" Ac=\"1\" ChargeCapacity=\"100\" Discharge=\"0\" FullChargeCapacity=\"100\"/></r>")); must(u.Count == 2 && u[1].Level == .5, "battery report"); var d = Bars(u, true, now); must(d.Count == 10 && d[9].Level == .25 && d[8].Level == 0, "battery days"); var h = Bars(u, false, now); must(h.Count == 48 && h[47].Level == .5 && h[0].Level == 1 && h[0].Ac, "battery hours");
    }
}
