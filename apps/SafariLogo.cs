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
        var root = new Uri(site.GetLeftPart(UriPartial.Authority) + "/"); var list = new List<string>(); string own; if (Own.TryGetValue(site.Host, out own)) list.Add(own);
        else { try { var at = root; var html = Encoding.UTF8.GetString(Get(ref at, 900000)); list = Named(html, at); } catch (WebException) { } list.Add(new Uri(root, "apple-touch-icon.png").AbsoluteUri); }
        list.Add(new Uri(root, "favicon.ico").AbsoluteUri); BitmapSource best = null;
        foreach (var x in list.Distinct().Take(7)) { BitmapSource s; try { var u = new Uri(x); s = Read(Get(ref u, 3000000)); } catch (WebException) { continue; } catch (IOException) { continue; } if (s != null && (best == null || s.PixelWidth > best.PixelWidth)) best = s; if (best != null && best.PixelWidth >= 120) break; }
        return best;
    }
}

partial class SafariWin
{
    readonly Dictionary<string, BitmapSource> logos = new Dictionary<string, BitmapSource>(); readonly HashSet<string> asked = new HashSet<string>(); readonly Dictionary<string, Action<BitmapSource>> faces = new Dictionary<string, Action<BitmapSource>>();   // The tile that is on the page now: the page may be drawn again while a logo is on its way.
    static string LogoFile(string host) { var f = IconFile(host); return f.Substring(0, f.Length - 4) + "-hd.png"; }

    // The picture on a tile of the start page; the site is asked once, and again after a month.
    Border Face(string title, string url)
    {
        var host = Tab.HostOf(url); BitmapSource s; var f = LogoFile(host); var tile = new Border { Width = 66, Height = 66, CornerRadius = new CornerRadius(16) }; RenderOptions.SetBitmapScalingMode(tile, BitmapScalingMode.HighQuality);
        if (!logos.TryGetValue(host, out s) && host != "" && File.Exists(f)) U.Try(() => { if ((s = SiteLogo.Read(File.ReadAllBytes(f))) != null) logos[host] = s; });
        Action<BitmapSource> put = p =>
        {
            tile.BorderThickness = new Thickness(1); U.Dyn(tile, Border.BorderBrushProperty, "Line"); if (SiteLogo.Full(p)) { tile.Child = null; tile.Background = new ImageBrush(p) { Stretch = Stretch.UniformToFill }; return; }
            tile.Background = Brushes.White; tile.Child = Mid(U.Pic(p, p.PixelWidth < 64 ? 34 : 46));
        };
        faces[host] = put; if (s != null) put(s); else { var i = IconOf(host); if (i != null) tile.Child = Mid(U.Pic(i, 34)); else tile.Child = Mid(U.T(title == "" ? "?" : char.ToUpper(title[0]) + "", 28, true, "Text2")); U.Dyn(tile, Border.BackgroundProperty, "Ctl"); }
        Uri u; if (secret || SiteLogo.Off || !Uri.TryCreate(url, UriKind.Absolute, out u) || !U.IsWeb(url) || s != null && File.GetLastWriteTime(f) > DateTime.Now.AddDays(-30) || !asked.Add(host)) return tile;
        U.Async(() => SiteLogo.Fetch(u), p => { if (p == null) return; logos[host] = p; U.Try(() => { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, SiteLogo.Png(p)); }); faces[host](p); }, e => App.Log(e)); return tile;
    }
}
