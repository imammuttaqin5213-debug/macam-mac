// What Finder can do on top of showing files: rename many at once, smart folders, folders with a face of their own, quick actions and name suggestions.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using IOPath = System.IO.Path;
using Side = System.Windows.Controls.Dock;

// Folders that hold what fits a rule, wherever it lies in the person's own folder. smart-folders.txt: id, name, words, kind, days, over.
static class Smart
{
    public class Rule { public string Id = Store.Id(), Name = "", Words = ""; public int Kind, When, Size; }
    public static readonly string[] Kinds = { "Any", "Image", "Movie", "Music", "PDF", "Document", "Folder", "Archive" }, Whens = { "Any time", "Today", "Last 7 days", "Last 30 days", "This year" }, Sizes = { "Any size", "Over 1 MB", "Over 100 MB", "Over 1 GB" };
    static readonly string[][] Ext = { null, new[] { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".tif", ".tiff", ".heic", ".webp" }, new[] { ".mp4", ".m4v", ".mov", ".mkv", ".avi", ".wmv", ".webm" }, new[] { ".mp3", ".m4a", ".aac", ".wav", ".wma", ".flac", ".ogg" }, new[] { ".pdf" }, new[] { ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".md", ".rtf", ".csv", ".odt", ".pdf" }, null, new[] { ".zip", ".rar", ".7z", ".tar", ".gz", ".iso" } };
    static List<Rule> all; public static List<Rule> All { get { return all ?? (all = Store.Read("smart-folders.txt").Where(r => r.Length > 1).Select(r => { int k, w, s; int.TryParse(Store.At(r, 3), out k); int.TryParse(Store.At(r, 4), out w); int.TryParse(Store.At(r, 5), out s); return new Rule { Id = r[0], Name = r[1], Words = Store.At(r, 2), Kind = Math.Max(0, Math.Min(7, k)), When = Math.Max(0, Math.Min(4, w)), Size = Math.Max(0, Math.Min(3, s)) }; }).ToList()); } }
    public static void Save() { Store.Write("smart-folders.txt", All.Select(r => new[] { r.Id, r.Name, r.Words, r.Kind.ToString(), r.When.ToString(), r.Size.ToString() })); }
    public static Rule Of(string id) { return All.FirstOrDefault(r => "smart:" + r.Id == id); }
    public static bool Fits(Rule r, FileSystemInfo f)
    {
        var d = f as DirectoryInfo; if (r.Kind == 6 ? d == null : r.Kind > 0 && (d != null || !Ext[r.Kind].Contains(f.Extension.ToLowerInvariant()))) return false; if (r.Words.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Any(w => f.Name.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) < 0)) return false;
        if (r.When > 0 && f.LastWriteTime < (r.When == 1 ? DateTime.Today : r.When == 2 ? DateTime.Today.AddDays(-7) : r.When == 3 ? DateTime.Today.AddDays(-30) : new DateTime(DateTime.Today.Year, 1, 1))) return false; return r.Size == 0 || d == null && ((FileInfo)f).Length > new[] { 0L, 1000000L, 100000000L, 1000000000L }[r.Size];
    }
}

// Color, sign or emoji of single folders. folder-looks.txt: path, color (0: as all), sign.
static class Faces
{
    static Dictionary<string, string[]> all; public static Dictionary<string, string[]> All { get { return all ?? (all = Store.Read("folder-looks.txt").Where(r => r.Length > 2).GroupBy(r => r[0].ToLowerInvariant()).ToDictionary(g => g.Key, g => g.Last())); } }
    public static string[] Of(string p) { string[] r; return p != null && All.TryGetValue(p.ToLowerInvariant(), out r) ? r : null; }
    public static void Set(string p, int color, string sign) { if (color == 0 && sign == "") All.Remove(p.ToLowerInvariant()); else All[p.ToLowerInvariant()] = new[] { p, color.ToString(), sign }; Store.Write("folder-looks.txt", All.Values); }
    public static void Moved(string from, string to) { var r = Of(from); if (r == null) return; Set(from, 0, ""); Set(to, int.Parse(r[1]), r[2]); }
}

static class Maker
{
    // One picture on each page, 150 dots to the inch.
    public static void Pdf(IList<string> pics, string to)
    {
        var at = new List<long>(); using (var o = File.Create(to))
        {
            Action<string> w = s => { var b = Encoding.ASCII.GetBytes(s); o.Write(b, 0, b.Length); }; Action begin = () => { at.Add(o.Position); w(at.Count + " 0 obj\n"); }; w("%PDF-1.4\n"); int n = pics.Count; begin(); w("<</Type/Catalog/Pages 2 0 R>>\nendobj\n"); begin(); w("<</Type/Pages/Count " + n + "/Kids[" + string.Join(" ", Enumerable.Range(0, n).Select(i => (3 + i * 3) + " 0 R")) + "]>>\nendobj\n");
            for (int i = 0; i < n; i++)
            {
                BitmapSource p = Open(pics[i]); double k = Math.Min(1, 2600.0 / Math.Max(p.PixelWidth, p.PixelHeight)); if (k < 1) p = new TransformedBitmap(p, new ScaleTransform(k, k)); p = White(p); byte[] j; var e = new JpegBitmapEncoder { QualityLevel = 90 }; e.Frames.Add(BitmapFrame.Create(p)); using (var m = new MemoryStream()) { e.Save(m); j = m.ToArray(); }
                var x = (p.PixelWidth * .48).ToString("0.##", CultureInfo.InvariantCulture); var y = (p.PixelHeight * .48).ToString("0.##", CultureInfo.InvariantCulture); int a = 3 + i * 3; begin(); w("<</Type/Page/Parent 2 0 R/MediaBox[0 0 " + x + " " + y + "]/Resources<</XObject<</I " + (a + 2) + " 0 R>>>>/Contents " + (a + 1) + " 0 R>>\nendobj\n"); var c = "q " + x + " 0 0 " + y + " 0 0 cm /I Do Q"; begin(); w("<</Length " + c.Length + ">>stream\n" + c + "\nendstream\nendobj\n");
                begin(); w("<</Type/XObject/Subtype/Image/Width " + p.PixelWidth + "/Height " + p.PixelHeight + "/ColorSpace/DeviceRGB/BitsPerComponent 8/Filter/DCTDecode/Length " + j.Length + ">>stream\n"); o.Write(j, 0, j.Length); w("\nendstream\nendobj\n");
            }
            long x0 = o.Position; w("xref\n0 " + (at.Count + 1) + "\n0000000000 65535 f \n" + string.Concat(at.Select(v => v.ToString("0000000000") + " 00000 n \n")) + "trailer<</Size " + (at.Count + 1) + "/Root 1 0 R>>\nstartxref\n" + x0 + "\n%%EOF");
        }
    }
    static BitmapSource Open(string f) { using (var s = File.OpenRead(f)) return Upright(BitmapFrame.Create(s, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad)); }
    // Phones save a photo lying down and note how to turn it.
    static BitmapSource Upright(BitmapFrame f)
    {
        int o = 1; try { var m = f.Metadata as BitmapMetadata; var q = m == null ? null : m.GetQuery("System.Photo.Orientation"); if (q != null) o = Convert.ToInt32(q); } catch (NotSupportedException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return o == 3 || o == 6 || o == 8 ? new TransformedBitmap(f, new RotateTransform(o == 3 ? 180 : o == 6 ? 90 : 270)) : (BitmapSource)f;
    }
    // Without see-through parts: those would turn black in a JPEG.
    static BitmapSource White(BitmapSource p) { var v = new DrawingVisual(); using (var c = v.RenderOpen()) { var r = new Rect(0, 0, p.PixelWidth, p.PixelHeight); c.DrawRectangle(Brushes.White, null, r); c.DrawImage(p, r); } var b = new RenderTargetBitmap(p.PixelWidth, p.PixelHeight, 96, 96, PixelFormats.Pbgra32); b.Render(v); return new FormatConvertedBitmap(b, PixelFormats.Bgr24, null, 0); }
    // max: longest side in pixels, 0 for as it is.
    public static string Convert_(string f, string ext, int max)
    {
        BitmapSource p = Open(f); double k = max == 0 ? 1 : Math.Min(1, (double)max / Math.Max(p.PixelWidth, p.PixelHeight)); if (k < 1) p = new TransformedBitmap(p, new ScaleTransform(k, k)); if (ext == ".jpg") p = White(p); var to = Files.Fresh(IOPath.GetDirectoryName(f), IOPath.GetFileNameWithoutExtension(f), ext); Files.Save(p, to); return to;
    }
    // Names from what a file says, worked out on this PC: Windows' own reader for words in pictures and pages.
    public static List<string> Names(string f)
    {
        var x = IOPath.GetExtension(f).ToLowerInvariant(); var o = new List<string>(); string text = ""; if (new[] { ".txt", ".md", ".log", ".csv", ".html", ".rtf" }.Contains(x)) using (var r = new StreamReader(f, Encoding.UTF8, true)) { var c = new char[6000]; text = new string(c, 0, r.ReadBlock(c, 0, c.Length)); if (x == ".rtf") text = Regex.Replace(text, @"\{\\\*[^{}]*\}|\\'..|\\[a-z]+-?\d* ?|[{}]", ""); if (x == ".html") { var t = Regex.Match(text, "<title>(.*?)</title>", RegexOptions.Singleline | RegexOptions.IgnoreCase); text = t.Success ? t.Groups[1].Value : Regex.Replace(text, "<[^>]+>", "\n"); } }
        else if (x == ".docx") { using (var z = System.IO.Packaging.Package.Open(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) { var u = new Uri("/word/document.xml", UriKind.Relative); if (z.PartExists(u)) using (var r = new StreamReader(z.GetPart(u).GetStream())) text = Regex.Replace(Regex.Replace(r.ReadToEnd(), "</w:p>", "\n"), "<[^>]+>", ""); } }
        else if (Smart.Fits(new Smart.Rule { Kind = 1 }, new FileInfo(f)) || x == ".pdf") text = Words(f);
        foreach (var l in text.Replace("\r", "").Split('\n')) { var s = Clean(l); if (s.Length < 4 || s.Count(char.IsLetter) < s.Length / 2 || o.Contains(s)) continue; o.Add(s); if (o.Count == 2) break; }
        if (Smart.Fits(new Smart.Rule { Kind = 1 }, new FileInfo(f))) { DateTime d = File.GetLastWriteTime(f); try { using (var s = File.OpenRead(f)) { var m = BitmapFrame.Create(s, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Metadata as BitmapMetadata; DateTime t; if (m != null && DateTime.TryParse(m.DateTaken, out t)) d = t; } } catch (NotSupportedException) { } catch (FileFormatException) { } o.Add("Photo " + d.ToString("yyyy-MM-dd 'at' HH.mm")); } return o;
    }
    static string Clean(string l) { var s = Regex.Replace(Regex.Replace(l, @"^[\s#>*\-=_`|]+|[\s*_`|:;,.]+$", ""), @"[\\/:*?""<>|\x00-\x1f]+", " "); s = Regex.Replace(s, @"\s+", " ").Trim(); if (s.Length > 48) { s = s.Substring(0, 48); int i = s.LastIndexOf(' '); if (i > 20) s = s.Substring(0, i); } return s.Trim('.', ' '); }
    static string Words(string f)
    {
        var file = Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(f)); Windows.Storage.Streams.IRandomAccessStream s; if (f.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) { var d = Files.Wait(Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(file)); s = new Windows.Storage.Streams.InMemoryRandomAccessStream(); using (var p = d.GetPage(0)) Files.Wait(p.RenderToStreamAsync(s, new Windows.Data.Pdf.PdfPageRenderOptions { DestinationWidth = 1400 })); } else s = Files.Wait(file.OpenReadAsync());
        using (s) { var e = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages(); if (e == null) return ""; var dec = Files.Wait(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(s)); double k = Math.Min(1, 2000.0 / Math.Max(dec.PixelWidth, dec.PixelHeight)); var b = Files.Wait(dec.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied, new Windows.Graphics.Imaging.BitmapTransform { ScaledWidth = (uint)(dec.PixelWidth * k), ScaledHeight = (uint)(dec.PixelHeight * k) }, Windows.Graphics.Imaging.ExifOrientationMode.RespectExifOrientation, Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage)); using (b) return string.Join("\n", Files.Wait(e.RecognizeAsync(b)).Lines.Select(l => l.Text)); }
    }
}

partial class FinderWin
{
    const string GearSign = "M8,5.4A2.6,2.6,0,1,1,7.99,5.4ZM8,1.4V3.2M8,12.8V14.6M1.4,8H3.2M12.8,8H14.6M3.3,3.3L4.6,4.6M11.4,11.4L12.7,12.7M12.7,3.3L11.4,4.6M4.6,11.4L3.3,12.7";
    // ---- Many names at once ----
    static List<string> NewNames(IList<string> old, int kind, string a, string b, int style, int from, bool before)
    {
        var o = new List<string>(); foreach (var p in old)
        {
            var ext = Directory.Exists(p) ? "" : IOPath.GetExtension(p); var n = ext == "" ? IOPath.GetFileName(p) : IOPath.GetFileNameWithoutExtension(p); if (kind == 0) n = a == "" ? n : Regex.Replace(n, Regex.Escape(a), b.Replace("$", "$$"), RegexOptions.IgnoreCase); else if (kind == 1) n = before ? a + n : n + a;
            else { var t = style == 2 ? DateTime.Now.ToString("yyyy-MM-dd 'at' HH.mm.ss") + (o.Count == 0 ? "" : " " + (o.Count + 1)) : (from + o.Count).ToString(style == 1 ? "00000" : "0"); n = before ? t + (a == "" ? "" : " " + a) : (a == "" ? "" : a + " ") + t; } o.Add(n.Trim() + ext);
        }
        return o;
    }
    void RenameMany()
    {
        var l = Sel().Where(x => x.App == null && !x.Drive).Select(x => x.Path).ToList(); if (l.Count < 2) return; int kind = 0, style = 0; bool before = false; var a = K.Field("", "Find"); var b = K.Field("", "Replace with"); var start = K.Field("1", "Start numbers at"); var ex = U.T("", 12, false, "Text2"); var box = new StackPanel(); Func<List<string>> names = () => { int f; int.TryParse(start.Text, out f); return NewNames(l, kind, a.Text, b.Text, style, f, before); };
        Action show = () => ex.Text = "Example: " + names()[0]; Action fill = null; Func<string, UIElement, FrameworkElement> row = (t, c) => { var d = new DockPanel { Margin = new Thickness(0, 4, 0, 4) }; var x = U.T(t, 12, false, "Text2"); x.Width = 104; d.Children.Add(x); var p = VisualTreeHelper.GetParent(c) as Panel; if (p != null) p.Children.Remove(c); d.Children.Add(c); return d; };
        fill = () => { foreach (Panel d in box.Children.OfType<Panel>()) d.Children.Clear(); box.Children.Clear(); box.Children.Add(row("Rename:", U.Pop(new[] { "Replace Text", "Add Text", "Format" }, kind, i => { kind = i; fill(); }))); if (kind == 2) box.Children.Add(row("Name format:", U.Pop(new[] { "Name and Index", "Name and Counter", "Name and Date" }, style, i => { style = i; fill(); }))); if (kind > 0) box.Children.Add(row("Where:", U.Pop(new[] { "after name", "before name" }, before ? 1 : 0, i => { before = i == 1; show(); }))); box.Children.Add(row(kind == 0 ? "Find:" : kind == 1 ? "Add:" : "Custom name:", a)); if (kind == 0) box.Children.Add(row("Replace with:", b)); if (kind == 2 && style < 2) box.Children.Add(row("Start numbers at:", start)); ex.Margin = new Thickness(0, 8, 0, 0); box.Children.Add(ex); show(); };
        foreach (var t in new[] { a, b, start }) t.TextChanged += (s, e) => show(); fill(); Ask("Rename " + l.Count + " Finder items", "", "Rename", () => Renamed(l, names()), box, "Cancel", null, 400);
    }
    void Renamed(List<string> l, List<string> n)
    {
        if (n.Any(x => x.Trim() == "" || x.IndexOfAny(IOPath.GetInvalidFileNameChars()) >= 0)) { Tell("These names can't be used", "A name can't be empty or have \\ / : * ? \" < > |"); return; } if (n.Distinct(StringComparer.OrdinalIgnoreCase).Count() < n.Count) { Tell("Two items would get the same name", "Nothing was changed."); return; } var to = l.Select((p, i) => IOPath.Combine(IOPath.GetDirectoryName(p), n[i])).ToList();
        if (to.Any(t => (File.Exists(t) || Directory.Exists(t)) && !l.Contains(t, StringComparer.OrdinalIgnoreCase))) { Tell("A name is already taken", "Nothing was changed."); return; } Action<string, string> move = (x, y) => { if (Directory.Exists(x)) Directory.Move(x, y); else File.Move(x, y); };
        // In two steps, so that a name of the row can go to another one of it. What can't be renamed gets its old name back.
        U.Try(() => { var tmp = l.Select(p => p + ".macam-" + Store.Id()).ToList(); int k = 0; try { for (; k < l.Count; k++) move(l[k], tmp[k]); } catch { while (--k >= 0) move(tmp[k], l[k]); throw; } for (int i = 0; i < l.Count; i++) { int tg = Tags.Of(l[i]); move(tmp[i], to[i]); if (tg != 0) { Tags.Set(l[i], 0); Tags.Set(to[i], tg); } Faces.Moved(l[i], to[i]); } first = to; Load(true); });
    }

    // ---- Smart folders ----
    void EditSmart(Smart.Rule old)
    {
        var r = old ?? new Smart.Rule { Words = find.Text.Trim() }; int kind = r.Kind, when = r.When, size_ = r.Size; var name = K.Field(r.Name, "Name"); var words = K.Field(r.Words, "Name contains"); var p = U.Group(U.Row("Name", name), U.Row("File name has", words), U.Popup("Kind", Smart.Kinds, kind, i => kind = i), U.Popup("Changed", Smart.Whens, when, i => when = i), U.Popup("Size", Smart.Sizes, size_, i => size_ = i)); name.Width = words.Width = 190;
        Ask(old == null ? "New Smart Folder" : "Edit Smart Folder", "It always shows the files in your user folder that fit.", "Save", () => { r.Name = name.Text.Trim() == "" ? Smart.Kinds[kind] == "Any" ? "Smart Folder" : Smart.Kinds[kind] : name.Text.Trim(); r.Words = words.Text.Trim(); r.Kind = kind; r.When = when; r.Size = size_; if (old == null) Smart.All.Add(r); Smart.Save(); Places(); if (Here == "smart:" + r.Id) { title.Text = r.Name; Load(); } else Go("smart:" + r.Id); }, p, "Cancel", null, 420);
    }
    static List<It> SmartRead(string id, Func<bool> stop)
    {
        var rule = Smart.Of(id); var r = new List<It>(); if (rule == null) return r; var end = DateTime.Now.AddSeconds(20); var todo = new Queue<string>(); todo.Enqueue(Home); while (todo.Count > 0 && r.Count < 600 && !stop() && DateTime.Now < end)
            try { foreach (var f in new DirectoryInfo(todo.Dequeue()).EnumerateFileSystemInfos()) { if (!Shown(f) || (f.Attributes & FileAttributes.Hidden) != 0 || f.Name == "node_modules") continue; if (Smart.Fits(rule, f)) r.Add(FileIt(f)); if (f is DirectoryInfo && (f.Attributes & FileAttributes.ReparsePoint) == 0) todo.Enqueue(f.FullName); } } catch (UnauthorizedAccessException) { } catch (IOException) { }
        return r;
    }
    void SideMenu(MouseButtonEventArgs e)
    {
        var i = Hit(e.OriginalSource); var id = i == null ? null : i.Tag as string; if (id == null) return; e.Handled = true; var m = new ContextMenu(); m.Items.Add(Mi("Open in New Tab", () => NewTab(id))); var r = Smart.Of(id); if (r != null) { m.Items.Add(new Separator()); m.Items.Add(Mi("Edit Smart Folder…", () => EditSmart(r))); m.Items.Add(Mi("Delete Smart Folder", () => Ask("Delete “" + r.Name + "”?", "Only the smart folder goes; the files stay where they are.", "Delete", () => { Smart.All.Remove(r); Smart.Save(); if (Here == id) Go(Home); else Places(); }))); } else if (IOPath.IsPathRooted(id) && id.Length > 3) m.Items.Add(Mi("Get Info", () => Details(PathIt(id)))); m.PlacementTarget = i; m.IsOpen = true;
    }

    // ---- A folder with its own face ----
    static readonly string[] Signs_ = { "\uE734", "\uEB51", "\uE8A5", "\uE8B9", "\uE8D6", "\uE8B2", "\uE77B", "\uE80F", "\uE7BE", "\uE943", "\uE7FC", "\uE719", "\uE825", "\uE707", "\uE72E", "\uE9D9" };
    void Customize()
    {
        var l = Sel().Where(x => x.Dir && !x.Drive).Select(x => x.Path).ToList(); if (l.Count == 0) return; var now = Faces.Of(l[0]) ?? new[] { l[0], "0", "" }; int color = int.Parse(now[1]); var sign = now[2]; var pic = new Image { Width = 96, Height = 96, Margin = new Thickness(0, 0, 0, 10) }; var p = new StackPanel(); p.Children.Add(pic); var cl = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center }; var sg = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Width = 304, Margin = new Thickness(0, 10, 0, 6) }; var em = K.Field(sign != "" && !Signs_.Contains(sign) ? sign : "", "Emoji or letters"); em.Width = 150; Action draw = null;
        draw = () => { pic.Source = Face(color == 0 ? Math.Max(0, Math.Min(FolderColors.Length - 1, global::Dock.Get("folderColor", 0))) : color, sign, 0); for (int i = 0; i < cl.Children.Count; i++) ((Ellipse)((Button)cl.Children[i]).Content).Stroke = i == color ? (Brush)U.Res["Text"] : Brushes.Transparent; for (int i = 0; i < sg.Children.Count; i++) { var b = (Border)((Button)sg.Children[i]).Content; if (Signs_[i] == sign) U.Dyn(b, Border.BackgroundProperty, "Track"); else b.Background = Brushes.Transparent; } };
        for (int i = 0; i < FolderColors.Length; i++) { int k = i; var b = K.Bare(new Ellipse { Width = 22, Height = 22, StrokeThickness = 2, Fill = U.B(i == 0 ? 0xC7C7CCu : FolderColors[i]) }, i == 0 ? "As all folders" : "Color " + i, () => { color = k; draw(); }); b.ToolTip = i == 0 ? "As all folders" : null; b.Margin = new Thickness(3); cl.Children.Add(b); }
        foreach (var x in Signs_) { var s = x; var t = U.T(s, 17); t.FontFamily = U.Icons; t.HorizontalAlignment = HorizontalAlignment.Center; var b = K.Bare(new Border { Width = 34, Height = 32, CornerRadius = new CornerRadius(8), Child = t }, "Sign", () => { sign = sign == s ? "" : s; em.Text = ""; draw(); }); b.Margin = new Thickness(2); sg.Children.Add(b); }
        em.TextChanged += (s, e) => { if (em.Text.Trim() != "") sign = new StringInfo(em.Text.Trim()).SubstringByTextElements(0, Math.Min(2, new StringInfo(em.Text.Trim()).LengthInTextElements)); else if (!Signs_.Contains(sign)) sign = ""; draw(); }; p.Children.Add(cl); p.Children.Add(sg); p.Children.Add(U.Row("Emoji", em)); draw(); Ask("Customize Folder", l.Count == 1 ? IOPath.GetFileName(l[0]) : l.Count + " folders", "Done", () => { foreach (var f in l) Faces.Set(f, color, sign); Load(true); }, p, "Cancel", null, 380);
    }

    // ---- Quick actions ----
    void AddQuick(ContextMenu m, List<It> l)
    {
        var f = l.Where(x => !x.Dir && x.App == null).Select(x => x.Path).ToList(); var pics = f.Where(x => Pics.Contains(IOPath.GetExtension(x).ToLowerInvariant())).ToList(); var q = new MenuItem { Header = "Quick Actions" };
        if (pics.Count > 0 && pics.Count == l.Count) { q.Items.Add(Mi("Rotate Left", () => { foreach (var x in pics) if (new[] { ".jpg", ".jpeg", ".png", ".bmp" }.Contains(IOPath.GetExtension(x).ToLowerInvariant())) RotateLeft(x); })); q.Items.Add(Mi("Create PDF", () => CreatePdf(pics))); q.Items.Add(Mi("Convert Image…", () => ConvertPics(pics))); }
        if (l.Count > 0 && l.All(x => x.Dir)) q.Items.Add(Mi("Customize Folder…", Customize)); var auto = File.Exists(IOPath.Combine(App.Dir, "Shortcuts.exe")) && f.Count > 0 ? Store.Read("shortcuts.txt").Where(r => r[0] == "cut" && Store.At(r, 5).Contains("q")).ToList() : new List<string[]>(); if (auto.Count > 0 && q.Items.Count > 0) q.Items.Add(new Separator()); foreach (var r in auto) { var id = r[1]; q.Items.Add(Mi(Store.At(r, 2), () => U.Open(IOPath.Combine(App.Dir, "Shortcuts.exe"), "\"run:" + id + "|" + string.Join("|", f) + "\""))); }
        if (q.Items.Count > 0) m.Items.Add(q); if (f.Count > 0 && f.Count <= 6 && File.Exists(IOPath.Combine(App.Dir, "Siri.exe"))) m.Items.Add(Mi("Ask Siri", () => U.Open(IOPath.Combine(App.Dir, "Siri.exe"), "\"ask:" + string.Join("|", f) + "\"")));
    }
    void CreatePdf(List<string> pics) { var to = Files.Fresh(IOPath.GetDirectoryName(pics[0]), pics.Count == 1 ? IOPath.GetFileNameWithoutExtension(pics[0]) : "Pictures", ".pdf"); status.Text = "Creating the PDF…"; U.Async(() => { Maker.Pdf(pics, to); return 0; }, x => { first = new List<string> { to }; Load(true); }, e => { Load(true); Tell("The PDF couldn't be made", e.Message); }); }
    void ConvertPics(List<string> pics)
    {
        int kind = 0, big_ = 3; var p = U.Group(U.Popup("Format", new[] { "JPEG", "PNG", "TIFF", "BMP" }, 0, i => kind = i), U.Popup("Image size", new[] { "Small (640)", "Medium (1280)", "Large (2560)", "Actual size" }, 3, i => big_ = i)); Ask("Convert " + (pics.Count == 1 ? "“" + IOPath.GetFileName(pics[0]) + "”" : pics.Count + " images"), "The originals stay as they are.", "Convert", () => { status.Text = "Converting…"; U.Async(() => pics.Select(x => Maker.Convert_(x, new[] { ".jpg", ".png", ".tiff", ".bmp" }[kind], new[] { 640, 1280, 2560, 0 }[big_])).ToList(), n => { first = n; Load(true); }, e => { Load(true); Tell("It couldn't be converted", e.Message); }); }, p, "Cancel", null, 380);
    }

    // ---- Folders open while something is held over them ----
    string overWas; DateTime overFrom; void Spring(string to) { if (to != overWas) { overWas = to; overFrom = DateTime.Now; return; } if (to == null || to == Folder || !IOPath.IsPathRooted(to) || (DateTime.Now - overFrom).TotalMilliseconds < 900) return; overWas = null; Dispatcher.BeginInvoke((Action)(() => Go(to))); }

    // ---- Suggested names, in a small window under the field ----
    void Suggest(string file, TextBox box, Action<string> take)
    {
        if (Reg.Int(Me, "finderSuggest", 1) == 0) return; var pop = new System.Windows.Controls.Primitives.Popup { PlacementTarget = box, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, VerticalOffset = 6, HorizontalOffset = -8, AllowsTransparency = true, StaysOpen = true }; bool gone = false; box.Unloaded += (s, e) => { gone = true; pop.IsOpen = false; }; box.TextChanged += (s, e) => { gone = true; pop.IsOpen = false; };
        U.Async(() => Maker.Names(file).Where(n => !n.Equals(IOPath.GetFileNameWithoutExtension(file), StringComparison.CurrentCultureIgnoreCase)).Take(3).ToList(), l => { if (gone || l.Count == 0) return; pop.Child = SuggestCard(l, n => { pop.IsOpen = false; take(n + IOPath.GetExtension(file)); }); if (!App.Testing) pop.IsOpen = true; }, e => { });
    }
    static FrameworkElement SuggestCard(List<string> l, Action<string> take)
    {
        var p = new StackPanel(); var h = U.T("Suggested", 11, true, "Text2"); h.Margin = new Thickness(8, 1, 8, 4); p.Children.Add(h); foreach (var x in l) { var n = x; var t = U.T(n); t.Margin = new Thickness(8, 5, 8, 6); t.MaxWidth = 300; var b = new Button { Style = (Style)U.Res["Bare"], Content = t, Focusable = false }; AutomationProperties.SetName(b, n); b.Click += (s, e) => take(n); p.Children.Add(b); }
        var c = new Border { CornerRadius = new CornerRadius(12), Padding = new Thickness(5, 7, 5, 5), BorderThickness = new Thickness(1), Child = p }; U.Dyn(c, Border.BackgroundProperty, "Menu"); return U.Dyn(c, Border.BorderBrushProperty, "Edge");
    }
    void Settings()
    {
        Func<string, string, int, string, FrameworkElement> t = (n, k, d, s) => U.Toggle(n, Reg.Int(Me, k, d) != 0, v => { Reg.Set(Me, k, v ? 1 : 0); Load(true); }, s);
        Ask("Finder Settings", "", "Done", null, U.Group(t("Suggest file names", "finderSuggest", 1, "While you rename a file. Worked out on this PC."), t("Use relative dates", "finderRelative", 1, "Today and Yesterday in the list."), t("Calculate all sizes", "finderSizes", 0, "Folders in the list show their size too."), U.Popup("When performing a search", new[] { "Search the current folder", "Search your user folder" }, Reg.Int(Me, "finderScope", 0), i => Reg.Set(Me, "finderScope", i)), t("Folders open while you drag over them", "finderSpring", 1, null)), null, null, 440);
    }
    static string Stamp(DateTime d) { return Reg.Int(Me, "finderRelative", 1) != 0 && d.Date == DateTime.Today ? "Today, " + d.ToString("HH:mm") : Reg.Int(Me, "finderRelative", 1) != 0 && d.Date == DateTime.Today.AddDays(-1) ? "Yesterday, " + d.ToString("HH:mm") : d.ToString("d MMM yyyy, HH:mm"); }

    void MoreCheck(string dir)
    {
        var t = IOPath.Combine(IOPath.GetTempPath(), "Holiday " + System.Diagnostics.Process.GetCurrentProcess().Id); Directory.CreateDirectory(t + @"\Trips"); Action wait = () => App.Shot(IOPath.Combine(dir, "finder-more.png"));
        try
        {
            var px = new byte[60 * 40 * 4]; for (int i = 0; i < px.Length; i++) px[i] = (byte)(i % 251); var bm = BitmapSource.Create(60, 40, 96, 96, PixelFormats.Bgra32, null, px, 240); Files.Save(bm, t + @"\IMG_1.png"); Files.Save(bm, t + @"\IMG_2.png"); File.WriteAllText(t + @"\x.md", "# Rencana Liburan Bali\n\n- pantai\n");
            Must(string.Join(",", NewNames(new[] { t + @"\IMG_1.png", t + @"\IMG_2.png" }, 0, "IMG_", "Bali $", 0, 1, false)) == "Bali $1.png,Bali $2.png", "replace text"); Must(string.Join(",", NewNames(new[] { t + @"\IMG_1.png", t + @"\IMG_2.png" }, 2, "Trip", "", 1, 9, false)) == "Trip 00009.png,Trip 00010.png", "counter");
            Go(t); wait(); Renamed(new List<string> { t + @"\IMG_1.png", t + @"\IMG_2.png" }, new List<string> { "IMG_2.png", "IMG_1.png" }); wait(); Must(Directory.GetFiles(t, "IMG_*.png").Length == 2, "swapped names"); var n = Maker.Names(t + @"\x.md"); Must(n.Count > 0 && n[0] == "Rencana Liburan Bali", "suggested name"); Must(Maker.Names(t + @"\IMG_1.png").Last().StartsWith("Photo 20"), "photo name");
            Maker.Pdf(new[] { t + @"\IMG_1.png", t + @"\IMG_2.png" }, t + @"\p.pdf"); Must(Files.Wait(Windows.Data.Pdf.PdfDocument.LoadFromFileAsync(Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(t + @"\p.pdf")))).PageCount == 2, "pdf"); Must(Maker.Convert_(t + @"\IMG_1.png", ".jpg", 30).EndsWith("IMG_1.jpg"), "convert");
            Faces.Set(t + @"\Trips", 6, "\u2708"); Must(Smart.Fits(new Smart.Rule { Kind = 1, Words = "img", When = 1 }, new FileInfo(t + @"\IMG_1.png")) && !Smart.Fits(new Smart.Rule { Kind = 4 }, new FileInfo(t + @"\IMG_1.png")), "smart rule"); Load(); wait(); files.UnselectAll(); Pick("Trips"); Customize(); App.Shot(IOPath.Combine(dir, "finder-customize.png")); Dismiss(); Faces.Set(t + @"\Trips", 0, "");
            Pick("IMG_1.png", "IMG_2.png"); RenameMany(); App.Shot(IOPath.Combine(dir, "finder-rename.png")); Dismiss(); EditSmart(null); App.Shot(IOPath.Combine(dir, "finder-smart.png")); Dismiss(); Settings(); App.Shot(IOPath.Combine(dir, "finder-settings.png")); Dismiss();
        }
        finally { Go(Home); wait(); Directory.Delete(t, true); }
    }
}
