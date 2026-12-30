// The logos on Safari's start page: the big one that each site offers for home screens, fetched from the site itself and kept on the PC.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class SiteLogo
{
    public static bool Off { get { return App.Testing && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MACAM_LIVE")); } }
    // These two name no big logo on their pages.
    static readonly Dictionary<string, string> Own = new Dictionary<string, string> { { "www.google.com", "https://www.google.com/images/branding/googleg/1x/googleg_standard_color_128dp.png" }, { "mail.google.com", "https://www.gstatic.com/images/branding/product/2x/gmail_2020q4_96dp.png" } };

    static byte[] Get(ref Uri u, int most)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; var q = (HttpWebRequest)WebRequest.Create(u); q.Timeout = q.ReadWriteTimeout = 9000; q.UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64)"; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        using (var r = q.GetResponse()) using (var s = r.GetResponseStream()) { u = r.ResponseUri; var m = new MemoryStream(); var b = new byte[16384]; int n; while (m.Length < most && (n = s.Read(b, 0, b.Length)) > 0) m.Write(b, 0, n); return m.ToArray(); }
    }
    static string Attr(string tag, string name) { var m = Regex.Match(tag, @"\s" + name + @"\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))", RegexOptions.IgnoreCase); return m.Success ? WebUtility.HtmlDecode(m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value) : ""; }

    // The addresses a page names, the biggest first.
    public static List<string> Named(string html, Uri page)
    {
        var all = new List<KeyValuePair<int, string>>();
        foreach (Match m in Regex.Matches(html, @"<link\b[^>]*>", RegexOptions.IgnoreCase))
        {
            var rel = Attr(m.Value, "rel").ToLowerInvariant(); if (!rel.Contains("icon") || rel.Contains("mask")) continue; Uri u; if (!Uri.TryCreate(page, Attr(m.Value, "href"), out u) || !u.Scheme.StartsWith("http") || u.AbsolutePath.EndsWith(".svg")) continue;
            var z = Regex.Match(Attr(m.Value, "sizes"), @"\d+"); int n; if (!int.TryParse(z.Value, out n)) n = rel.Contains("apple-touch") ? 180 : rel.Contains("fluid") ? 512 : 32; all.Add(new KeyValuePair<int, string>(n + (rel.Contains("apple-touch") ? 400 : 0), u.AbsoluteUri));
        }
        return all.OrderByDescending(x => x.Key).Select(x => x.Value).Distinct().ToList();
    }

    public static BitmapSource Read(byte[] b)
    {
        try
        {
            var f = BitmapDecoder.Create(new MemoryStream(b), BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames.OrderByDescending(x => x.PixelWidth).First(); if (f.PixelWidth < 16 || f.PixelWidth > 4096) return null;
            BitmapSource s = new FormatConvertedBitmap(f, PixelFormats.Pbgra32, null, 0); if (s.PixelWidth > 256) s = new TransformedBitmap(s, new ScaleTransform(256.0 / s.PixelWidth, 256.0 / s.PixelWidth)); s = new WriteableBitmap(s); s.Freeze(); return s;
        }
        catch (Exception e) { if (e is NotSupportedException || e is FileFormatException || e is ArgumentException || e is System.Runtime.InteropServices.COMException || e is OverflowException) return null; throw; }
    }
    public static byte[] Png(BitmapSource s) { var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(s)); var m = new MemoryStream(); e.Save(m); return m.ToArray(); }
    // A logo that is coloured into its corners fills the whole tile.
    public static bool Full(BitmapSource s) { int w = s.PixelWidth, h = s.PixelHeight; var p = new byte[4]; foreach (var c in new[] { new Int32Rect(0, 0, 1, 1), new Int32Rect(w - 1, 0, 1, 1), new Int32Rect(0, h - 1, 1, 1), new Int32Rect(w - 1, h - 1, 1, 1) }) { s.CopyPixels(c, p, 4, 0); if (p[3] < 250) return false; } return true; }

    public static BitmapSource Fetch(Uri site)
    {
        string own; if (Own.TryGetValue(site.Host, out own)) return Best(new[] { own }, null);
        var best = Site_(new Uri(site.GetLeftPart(UriPartial.Authority) + "/")); if (Good(best)) return best;
        // Two public collections, then the site one level up (web.whatsapp.com has its logo at whatsapp.com). They get the name of the website, nothing else.
        var p = site.Host.Split('.'); bool local = p.Length < 2 || site.IsLoopback || site.HostNameType != UriHostNameType.Dns || Regex.IsMatch(site.Host, @"\.(local|lan|home|internal|test)$"); if (local) return best; var hosts = new List<string> { site.Host }; int least = p.Length > 2 && p[p.Length - 2].Length <= 3 && p[p.Length - 1].Length == 2 ? 3 : 2; if (p.Length > least) hosts.Add(string.Join(".", p.Skip(p.Length - least)));
        foreach (var h in hosts) { if (h != site.Host) { var up = Site_(new Uri("https://" + h + "/")); if (up != null && (best == null || up.PixelWidth > best.PixelWidth)) best = up; if (Good(best)) return best; } best = Best(new[] { "https://www.google.com/s2/favicons?sz=256&domain=" + h, "https://icons.duckduckgo.com/ip3/" + h + ".ico" }, best); if (Good(best)) return best; } return best;
    }
    static bool Good(BitmapSource s) { return s != null && s.PixelWidth >= 120; }
    static BitmapSource Best(IEnumerable<string> list, BitmapSource best) { foreach (var x in list) { BitmapSource s; try { var u = new Uri(x); s = Read(Get(ref u, 3000000)); } catch (WebException) { continue; } catch (IOException) { continue; } if (s != null && (best == null || s.PixelWidth > best.PixelWidth)) best = s; if (Good(best)) break; } return best; }
    // What the site says itself: its page, its manifest for apps, and the two usual places.
    static BitmapSource Site_(Uri root)
    {
        var list = new List<string>(); try { var at = root; var html = Encoding.UTF8.GetString(Get(ref at, 900000)); list = Named(html, at); var m = Regex.Matches(html, @"<link\b[^>]*>", RegexOptions.IgnoreCase).Cast<Match>().FirstOrDefault(x => Attr(x.Value, "rel").ToLowerInvariant() == "manifest"); Uri f; if (m != null && Uri.TryCreate(at, Attr(m.Value, "href"), out f) && f.Scheme.StartsWith("http")) list.InsertRange(Math.Min(1, list.Count), Manifest(Encoding.UTF8.GetString(Get(ref f, 300000)), f)); } catch (WebException) { } catch (IOException) { }
        list.Add(new Uri(root, "apple-touch-icon.png").AbsoluteUri); list.Add(new Uri(root, "favicon.ico").AbsoluteUri); return Best(list.Distinct().Take(8), null);
    }
    public static List<string> Manifest(string json, Uri at)
    {
        try { var o = Ai.Json.DeserializeObject(json) as Dictionary<string, object>; return o == null ? new List<string>() : Ai.List(o, "icons").OfType<Dictionary<string, object>>().Where(i => !Ai.S(i, "purpose").Contains("monochrome") && !Ai.S(i, "src").EndsWith(".svg") && Ai.S(i, "src") != "").OrderBy(i => { int z; return int.TryParse(Regex.Match(Ai.S(i, "sizes"), @"\d+").Value, out z) ? Math.Abs(z - 256) : 9999; }).Select(i => { Uri u; return Uri.TryCreate(at, Ai.S(i, "src"), out u) && u.Scheme.StartsWith("http") ? u.AbsoluteUri : ""; }).Where(x => x != "").Take(2).ToList(); } catch (ArgumentException) { return new List<string>(); } catch (InvalidOperationException) { return new List<string>(); }
    }
}

partial class SafariWin
{
    readonly Dictionary<string, BitmapSource> logos = new Dictionary<string, BitmapSource>(); readonly HashSet<string> asked = new HashSet<string>(); readonly Dictionary<string, Action<BitmapSource>> faces = new Dictionary<string, Action<BitmapSource>>();   // The tiles that wait for a logo: the page may be drawn again while it is on its way.
    static readonly uint[] Letters = { 0xFC6100, 0xF8AE05, 0x5F2ACD, 0x2F6FED, 0x23A559, 0xE0245E, 0x0FA3B1, 0x8E5BD9 };
    static string LogoFile(string host) { var f = IconFile(host); return f.Substring(0, f.Length - 4) + "-hd.png"; }

    // The picture on a tile of the start page; the site is asked once, and again after a month.
    Border Face(string title, string url) { return Face(title, url, 72, 19); }
    public Border Face(string title, string url, double z, double round)
    {
        var host = Tab.HostOf(url); BitmapSource s; var f = LogoFile(host); var tile = new Border { Width = z, Height = z, CornerRadius = new CornerRadius(round) }; RenderOptions.SetBitmapScalingMode(tile, BitmapScalingMode.HighQuality);
        if (!logos.TryGetValue(host, out s) && host != "" && File.Exists(f)) U.Try(() => { if ((s = SiteLogo.Read(File.ReadAllBytes(f))) != null) logos[host] = s; });
        Action<BitmapSource> put = p =>
        {
            if (SiteLogo.Full(p)) { tile.Child = null; tile.Background = new ImageBrush(p) { Stretch = Stretch.UniformToFill }; return; }
            if (z > 20) U.Dyn(tile, Border.BackgroundProperty, "Tile"); else tile.Background = Brushes.White; tile.Child = Mid(U.Pic(p, z * (p.PixelWidth < 64 ? .5 : .72)));
        };
        if (s != null) put(s); else { Action<BitmapSource> other; faces.TryGetValue(host, out other); faces[host] = other + put; var i = IconOf(host); if (i != null) { tile.Child = Mid(U.Pic(i, z * .5)); U.Dyn(tile, Border.BackgroundProperty, "Tile"); } else { var n = U.T(title == "" ? "?" : char.ToUpper(title[0]) + "", z * .53); n.Foreground = Brushes.White; n.FontWeight = FontWeights.Light; tile.Child = Mid(n); tile.Background = U.B(Letters[host.Sum(c => c) % Letters.Length]); } }
        Uri u; if (secret || SiteLogo.Off || !Uri.TryCreate(url, UriKind.Absolute, out u) || !U.IsWeb(url) || s != null && File.GetLastWriteTime(f) > DateTime.Now.AddDays(s.PixelWidth >= 120 ? -30 : -3) || !asked.Add(host)) return tile;
        U.Async(() => SiteLogo.Fetch(u), p => { if (p == null) return; logos[host] = p; U.Try(() => { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, SiteLogo.Png(p)); }); Action<BitmapSource> wait; if (faces.TryGetValue(host, out wait)) wait(p); faces.Remove(host); }, e => App.Log(e)); return tile;
    }
    // A website of one's own: its logo and name come by themselves while the address is typed.
    void AddFav()
    {
        var a = K.Field("", "Website"); var n = K.Field("", "Name"); n.Margin = new Thickness(0, 8, 0, 0); var spot = new Border { Width = 72, Height = 72, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 14), CornerRadius = new CornerRadius(19) }; U.Dyn(spot, Border.BackgroundProperty, "Ctl"); bool own = false, mine = false; var wait = X.Later(() => { var u = Address(a.Text); if (Tab.HostOf(u) == "" || u.StartsWith(Engine.Split('|')[1])) return; spot.Background = Brushes.Transparent; spot.Child = Face(Tab.HostOf(u), u); if (!own) { mine = true; n.Text = SiteName(Tab.HostOf(u)); mine = false; } }, 500); a.TextChanged += (s, e) => X.Again(wait); n.TextChanged += (s, e) => { if (!mine) own = n.Text != ""; };
        Ask("Add Favorite", "", "Add", () => { var u = Address(a.Text.Trim()); if (a.Text.Trim() == "") return; if (u.StartsWith(Engine.Split('|')[1])) { Tell("That is not a website", "Type an address like tokopedia.com."); return; } marks.Add(new Mark { Kind = "fav", Title = n.Text.Trim() == "" ? SiteName(Tab.HostOf(u)) : n.Text.Trim(), Url = u }); Later(); Home_(); }, K.Form(spot, K.Hint(a, "tokopedia.com"), K.Hint(n, "Name")), "Cancel", null, 320);
    }
}
