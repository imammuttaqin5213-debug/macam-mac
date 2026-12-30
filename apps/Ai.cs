// Google's Gemini, for Siri, Shortcuts and Safari: what the person asks goes there, nothing else. The key is the one of the voice helper.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Ai
{
    // One turn of a talk. Pic: a picture file; File: a text file that belongs to the question; Raw: sound or a picture that is not a file.
    public class Turn { public bool Me; public string Text = "", Pic = "", File = "", Src = ""; public byte[] Raw; public string Mime = "image/jpeg"; public string[] Pics { get { return Pic.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries); } } }   // Several pictures stand in Pic with a | between them; Src: "name<tab>address" of each source, one a line.
    public static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    const string Reg_ = @"HKCU\Software\MacamMac", Model = "gemini-3.5-flash-lite", Host = "https://generativelanguage.googleapis.com/v1beta/models/";
    // The key of the voice helper, or your own in %APPDATA%\Macam Mac.
    static string KeyFile { get { var dev = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"Documents\MACAM-MACAM\WindhawkMacDock\voice\gemini-key.txt"); return File.Exists(dev) ? dev : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Macam Mac\gemini-key.txt"); } }
    static string Key() { return !File.Exists(KeyFile) ? "" : File.ReadAllLines(KeyFile).Select(l => l.Trim()).FirstOrDefault(l => l != "" && l[0] != '#') ?? ""; }
    public static bool Ready { get { return Key() != ""; } }

    // The self-check answers itself: no test goes out to the internet.
    public static Func<string, IList<Turn>, string> Fake;
    // Waits for the answer: only from a background thread. search: Google Search may help (the free tier often has none).
    public static string Ask(string system, IList<Turn> talk, bool search = false, int max = 2000)
    {
        if (App.Testing) return Fake == null ? "" : Fake(system, talk);
        var key = Key(); if (key == "") throw new InvalidOperationException("Siri needs a Gemini key in " + KeyFile + ".");
        var body = new Dictionary<string, object> {
            { "systemInstruction", new { parts = new object[] { new { text = system } } } },
            { "contents", talk.Select(t => new { role = t.Me ? "user" : "model", parts = Parts(t) }).ToArray() },
            { "generationConfig", new { temperature = .3, maxOutputTokens = max } } };
        bool look = search && Reg.Int(Reg_, "aiNoSearch", 0) != DateTime.Today.DayOfYear; if (look) body["tools"] = new object[] { new Dictionary<string, object> { { "google_search", new Dictionary<string, object>() } } };
        try { return Post(body, key); }
        catch (WebException e)
        {
            var r = e.Response as HttpWebResponse; int code = r == null ? 0 : (int)r.StatusCode;
            if (look && (code == 400 || code == 429)) { Reg.Set(Reg_, "aiNoSearch", DateTime.Today.DayOfYear); body.Remove("tools"); try { return Post(body, key); } catch (WebException x) { throw Plain(x); } }
            throw Plain(e);
        }
    }
    static Exception Plain(WebException e)
    {
        var r = e.Response as HttpWebResponse; int code = r == null ? 0 : (int)r.StatusCode;
        return new InvalidOperationException(code == 0 ? "Siri can't be reached. Check the internet connection." : code == 429 ? "Too many questions for now. Try again in a minute." : code >= 500 ? "Siri is busy. Try again in a moment." : code == 400 || code == 401 || code == 403 ? "Google refused the question or the key (" + code + ")." : "No answer (" + code + ").", e);
    }
    static object[] Parts(Turn t)
    {
        var o = new List<object>(); if (t.Raw != null) o.Add(new { inline_data = new { mime_type = t.Mime, data = Convert.ToBase64String(t.Raw) } });
        foreach (var f in t.Pics) if (File.Exists(f)) o.Add(new { inline_data = new { mime_type = "image/jpeg", data = Convert.ToBase64String(Small(f)) } });
        if (t.File != "" && File.Exists(t.File)) o.Add(new { text = "File \"" + System.IO.Path.GetFileName(t.File) + "\":\n" + Head(t.File, 40000) });
        o.Add(new { text = t.Text == "" ? "(no words)" : t.Text }); return o.ToArray();
    }
    public static string Head(string f, int max) { using (var r = new StreamReader(f, Encoding.UTF8, true)) { var b = new char[max]; int n = r.ReadBlock(b, 0, max); return new string(b, 0, n); } }
    // At most 1280 pixels wide or high, as a JPEG.
    public static byte[] Small(string f) { using (var s = File.OpenRead(f)) return Small(BitmapFrame.Create(s, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad)); }
    public static byte[] Small(BitmapSource p)
    {
        double k = Math.Min(1, 1280.0 / Math.Max(p.PixelWidth, p.PixelHeight)); BitmapSource s = new FormatConvertedBitmap(k < 1 ? new TransformedBitmap(p, new ScaleTransform(k, k)) : p, PixelFormats.Bgr24, null, 0);
        var e = new JpegBitmapEncoder { QualityLevel = 85 }; e.Frames.Add(BitmapFrame.Create(s)); using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); }
    }
    // Where the last answer of this thread came from, when Google Search helped.
    [ThreadStatic] public static string Found;
    public static string Sources(string json)
    {
        var c = List(Json.DeserializeObject(json) as Dictionary<string, object>, "candidates"); if (c.Length == 0) return ""; var seen = new HashSet<string>(); return string.Join("\n", List(Dict(c[0] as Dictionary<string, object>, "groundingMetadata"), "groundingChunks").OfType<Dictionary<string, object>>().Select(x => Dict(x, "web")).Where(w => w != null && U.IsWeb(S(w, "uri")) && seen.Add(S(w, "title"))).Select(w => S(w, "title").Replace('\t', ' ').Replace('\n', ' ') + "\t" + S(w, "uri")).Take(8));
    }
    // An answer without its marks, for a preview, a note or the voice.
    public static string Bare(string s) { return Regex.Replace(s ?? "", @"\[\[([^\[\]\n]{1,80})\]\]", "$1"); }
    static string Post(object body, string key)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var q = (HttpWebRequest)WebRequest.Create(Host + Model + ":generateContent"); q.Method = "POST"; q.ContentType = "application/json"; q.Timeout = q.ReadWriteTimeout = 45000; q.Headers["x-goog-api-key"] = key;
        var b = Encoding.UTF8.GetBytes(Json.Serialize(body)); using (var s = q.GetRequestStream()) s.Write(b, 0, b.Length);
        using (var r = q.GetResponse()) using (var t = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) { var all = t.ReadToEnd(); Found = Sources(all); return Text(all); }
    }
    public static string Text(string json)
    {
        var d = Json.DeserializeObject(json) as Dictionary<string, object>; var c = List(d, "candidates"); if (c.Length == 0) return ""; var parts = List(Dict(c[0] as Dictionary<string, object>, "content"), "parts");
        return string.Concat(parts.OfType<Dictionary<string, object>>().Where(p => !p.ContainsKey("thought")).Select(p => S(p, "text"))).Trim();
    }
    // The object inside an answer, with or without words round it. Null when there is none.
    public static Dictionary<string, object> Object(string s)
    {
        int a = s.IndexOf('{'), b = s.LastIndexOf('}'); if (a < 0 || b < a) return null;
        try { return Json.DeserializeObject(s.Substring(a, b - a + 1)) as Dictionary<string, object>; } catch (ArgumentException) { return null; } catch (InvalidOperationException) { return null; }
    }
    public static object[] List(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) && o is object[] ? (object[])o : new object[0]; }
    public static Dictionary<string, object> Dict(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o as Dictionary<string, object> : null; }
    public static string S(Dictionary<string, object> d, string k, string def = "") { object o; return d != null && d.TryGetValue(k, out o) && o != null ? Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture).Trim() : def; }
    public static double N(Dictionary<string, object> d, string k, double def = 0) { double v; return double.TryParse(S(d, k), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v) ? v : def; }
    public static bool B(Dictionary<string, object> d, string k, bool def = false) { var s = S(d, k).ToLowerInvariant(); return s == "" ? def : s == "true" || s == "1" || s == "on" || s == "yes"; }

    static Inline Thing(string name, Brush own)
    {
        var h = new Hyperlink(new Run(name)) { TextDecorations = new TextDecorationCollection { new TextDecoration(TextDecorationLocation.Underline, new Pen(own != null ? U.B(0xFFFFFF, 110) : U.B(U.Light ? 0xBDBDBDu : 0x6E6E72u), 1), 2, TextDecorationUnit.Pixel, TextDecorationUnit.Pixel) }, Focusable = true, ToolTip = "Look up in Wikipedia" }; if (own != null) h.Foreground = own; else h.SetResourceReference(TextElement.ForegroundProperty, "Text"); h.Click += (s, e) => U.Open(System.IO.Path.Combine(App.Dir, "Safari.exe"), "https://" + System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName + ".wikipedia.org/w/index.php?search=" + Uri.EscapeDataString(name)); return h;
    }
    // Headings, lists and bold words of an answer.
    // look: 22 point headings and close lines, as the Siri app has them. [[Name]] is a person, place or thing that opens in Wikipedia.
    public static StackPanel Rich(string text, double size, string brush, Brush own = null, bool look = false)
    {
        var p = new StackPanel(); foreach (var raw in (text ?? "").Replace("\r", "").Split('\n'))
        {
            var l = raw.TrimEnd(); if (l.Trim() == "") { if (p.Children.Count > 0) p.Children.Add(new Border { Height = size * .5 }); continue; } int h = 0; while (h < l.Length && h < 4 && l[h] == '#') h++; if (h > 0) l = l.Substring(h).Trim();
            var m = Regex.Match(l, @"^(\s*)([-*•]|\d+[.)])\s+(.*)$"); var t = new TextBlock { FontSize = h > 0 ? look ? Math.Round(size * 1.45) : size + 2 : size, TextWrapping = TextWrapping.Wrap, LineHeight = h > 0 && look ? Math.Round(size * 1.85) : Math.Round(size * 1.42), Margin = new Thickness(0, h > 0 ? look ? 14 : 6 : 1, 0, h > 0 && look ? 5 : 1) }; if (h > 0) t.FontWeight = FontWeights.SemiBold;
            Action<TextBlock> ink = x => { if (own != null) x.Foreground = own; else U.Dyn(x, TextBlock.ForegroundProperty, brush); }; ink(t); FrameworkElement row = t;
            if (m.Success) { var sign = new TextBlock { Text = char.IsDigit(m.Groups[2].Value[0]) ? m.Groups[2].Value : "•", FontSize = size, LineHeight = t.LineHeight, MinWidth = 16, Margin = new Thickness(4 + 8 * Math.Min(3, m.Groups[1].Length / 2), 1, 2, 1) }; ink(sign); var d = new DockPanel(); d.Children.Add(sign); d.Children.Add(t); row = d; l = m.Groups[3].Value; }
            int at = 0; foreach (Match b in Regex.Matches(l, @"\*\*(.+?)\*\*|`([^`]+)`|\[\[([^\[\]]{1,80})\]\]")) { if (b.Index > at) t.Inlines.Add(new Run(l.Substring(at, b.Index - at))); if (b.Groups[3].Success) t.Inlines.Add(Thing(b.Groups[3].Value, own)); else t.Inlines.Add(b.Groups[1].Success ? new Run(Bare(b.Groups[1].Value)) { FontWeight = FontWeights.SemiBold } : new Run(b.Groups[2].Value) { FontFamily = new FontFamily("Cascadia Mono, Consolas") }); at = b.Index + b.Length; } if (at < l.Length) t.Inlines.Add(new Run(l.Substring(at))); p.Children.Add(row);
        }
        return p;
    }
}
