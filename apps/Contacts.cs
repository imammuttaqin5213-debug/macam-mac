// Contacts: people with their phone numbers, emails and more. contacts.txt keeps them; vCards come in and go out.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Side = System.Windows.Controls.Dock;

[assembly: System.Reflection.AssemblyTitle("Contacts")]

static class Start
{
    [STAThread]
    static int Main(string[] a) { U.SideTone = 0xFFFFFF; return App.Run(a, "Contacts", x => { var w = new ContactsWin(x); App.Win = w; return w; }, dir => ((ContactsWin)App.Win).Check(dir)); }
}

class Person
{
    public string Id = Store.Id(), First = "", Last = "", Company = "", Phone = "", Email = "", Address = "", Birthday = "", Note = "", More = "", Lists = "", Photo = "", Job = "", Nick = ""; public bool Me, New;
    public string Name { get { var n = (First + " " + Last).Trim(); return n == "" ? (Company == "" ? "No Name" : Company) : n; } }
    public string[] Row() { return new[] { Id, First, Last, Company, Phone, Email, Address, Birthday, Note, More, Lists, Photo, Job, Nick, Me ? "1" : "", New ? "1" : "" }; }
    public static Person Of(string[] r) { return new Person { Id = Store.At(r, 0), First = Store.At(r, 1), Last = Store.At(r, 2), Company = Store.At(r, 3), Phone = Store.At(r, 4), Email = Store.At(r, 5), Address = Store.At(r, 6), Birthday = Store.At(r, 7), Note = Store.At(r, 8), More = Store.At(r, 9), Lists = Store.At(r, 10), Photo = Store.At(r, 11), Job = Store.At(r, 12), Nick = Store.At(r, 13), Me = Store.At(r, 14) == "1", New = Store.At(r, 15) == "1" }; }
    // Further numbers, addresses and links: one per line as kind|label|value.
    public IEnumerable<string[]> Rest { get { return More.Split('\n').Select(l => l.Split(new[] { '|' }, 3)).Where(p => p.Length == 3 && p[2] != ""); } }
    public void Add(string kind, string label, string value) { value = value.Replace("\n", ", ").Trim(); if (value != "") More += (More == "" ? "" : "\n") + kind + "|" + label + "|" + value; }
    public bool In(string list) { return Lists.Split('\n').Contains(list); }
}

static class VCard
{
    static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace(",", "\\,").Replace(";", "\\;").Replace("\r", "").Replace("\n", "\\n"); }
    static string Un(string s) { return s.Replace("\\n", "\n").Replace("\\N", "\n").Replace("\\,", ",").Replace("\\;", ";").Replace("\\\\", "\\"); }
    // Splits on ";" that is not escaped.
    static string[] Parts(string v) { var o = new List<string>(); var b = new StringBuilder(); for (int i = 0; i < v.Length; i++) { if (v[i] == '\\' && i + 1 < v.Length) { b.Append(v[i]).Append(v[++i]); } else if (v[i] == ';') { o.Add(b.ToString()); b.Clear(); } else b.Append(v[i]); } o.Add(b.ToString()); return o.ToArray(); }
    public static string Write(IEnumerable<Person> ps)
    {
        var b = new StringBuilder(); foreach (var p in ps)
        {
            b.Append("BEGIN:VCARD\r\nVERSION:3.0\r\nN:" + Esc(p.Last) + ";" + Esc(p.First) + ";;;\r\nFN:" + Esc(p.Name) + "\r\n"); if (p.Company != "") b.Append("ORG:" + Esc(p.Company) + "\r\n");
            if (p.Phone != "") b.Append("TEL;TYPE=CELL:" + Esc(p.Phone) + "\r\n"); if (p.Email != "") b.Append("EMAIL;TYPE=INTERNET:" + Esc(p.Email) + "\r\n"); if (p.Address != "") b.Append("ADR;TYPE=HOME:;;" + Esc(p.Address) + ";;;;\r\n");
            foreach (var x in p.Rest) b.Append((x[0] == "phone" ? "TEL;TYPE=" + Esc(x[1]).ToUpperInvariant() : x[0] == "email" ? "EMAIL;TYPE=" + Esc(x[1]).ToUpperInvariant() : x[0] == "address" ? "ADR;TYPE=" + Esc(x[1]).ToUpperInvariant() : "URL") + ":" + (x[0] == "address" ? ";;" + Esc(x[2]) + ";;;;" : Esc(x[2])) + "\r\n"); if (p.Job != "") b.Append("TITLE:" + Esc(p.Job) + "\r\n"); if (p.Nick != "") b.Append("NICKNAME:" + Esc(p.Nick) + "\r\n"); if (p.Birthday != "") b.Append("BDAY:" + Esc(p.Birthday) + "\r\n"); if (p.Note != "") b.Append("NOTE:" + Esc(p.Note) + "\r\n"); b.Append("END:VCARD\r\n");
        }
        return b.ToString();
    }
    static string Label(string l, int c) { var h = l.Substring(0, c).ToUpperInvariant(); return h.Contains("WORK") ? "work" : h.Contains("HOME") ? "home" : h.Contains("CELL") ? "mobile" : "other"; }
    static string Picture(string head, string v) { if (!head.ToUpperInvariant().Contains("ENCODING=B") && !v.StartsWith("data:image")) return ""; try { var raw = Convert.FromBase64String(v.Substring(v.IndexOf(',') + 1).Replace(" ", "")); return raw.Length > 20000000 ? "" : ContactsWin.Keep(raw); } catch (FormatException) { return ""; } catch (NotSupportedException) { return ""; } }
    // Lines folded with a leading space are joined first (RFC 6350).
    public static List<Person> Read(string text)
    {
        var o = new List<Person>(); Person p = null; foreach (var raw in text.Replace("\r\n ", "").Replace("\n ", "").Split('\n'))
        {
            var l = raw.TrimEnd('\r'); int c = l.IndexOf(':'); if (c < 0) continue; var key = l.Substring(0, c).Split(';')[0].ToUpperInvariant(); var v = l.Substring(c + 1); if (key.Contains(".")) key = key.Substring(key.IndexOf('.') + 1);
            if (key == "BEGIN") p = new Person(); else if (p == null) continue; else if (key == "END") { o.Add(p); p = null; }
            else if (key == "N") { var n = Parts(v); p.Last = Un(n[0]); p.First = n.Length > 1 ? Un(n[1]) : ""; } else if (key == "FN" && p.First == "" && p.Last == "") p.First = Un(v);
            else if (key == "ORG") p.Company = Un(Parts(v)[0]); else if (key == "TEL") { if (p.Phone == "") p.Phone = Un(v); else p.Add("phone", Label(l, c), Un(v)); } else if (key == "EMAIL") { if (p.Email == "") p.Email = Un(v); else p.Add("email", Label(l, c), Un(v)); } else if (key == "URL") p.Add("url", "homepage", Un(v)); else if (key == "TITLE") p.Job = Un(v); else if (key == "NICKNAME") p.Nick = Un(v); else if (key == "PHOTO") p.Photo = Picture(l.Substring(0, c), v);
            else if (key == "ADR") { var ad = string.Join(", ", Parts(v).Select(Un).Where(x => x.Trim() != "")); if (p.Address == "") p.Address = ad; else p.Add("address", Label(l, c), ad); } else if (key == "BDAY") p.Birthday = Un(v); else if (key == "NOTE") p.Note = Un(v);
        }
        return o;
    }
}

class ContactsWin : MacWin
{
    const string All = "*", Last_ = "-import"; readonly List<Person> all = new List<Person>(); readonly List<string[]> lists = new List<string[]>(); readonly ListBox side = new ListBox { Style = (Style)U.Res["Side"] }; readonly Rows list; readonly TextBox find = new TextBox(); readonly Border card = new Border(), edit; Person cur; bool editing, quiet; string view = All;
    static readonly uint[] Hues = { 0xC9447E, 0x9A6B1F, 0x4C6FBF, 0x3F8F6B, 0x8A56B8, 0xC4623A, 0x3B8EA5, 0x7D7F8C };

    public ContactsWin(string arg) : base("Contacts", "contacts.png", 980, 660, 178)
    {
        App.Win = this; Load(); LeftSide.Children.Add(side); side.SelectionChanged += (s, e) => { var i = side.SelectedItem as ListBoxItem; if (!quiet && i != null && i.Tag is string) { view = (string)i.Tag; Fill(); } }; var tg = Caps(Tool(SideSign, "Show or hide the lists", () => ToggleSide(lead))); tg.HorizontalAlignment = HorizontalAlignment.Right; tg.VerticalAlignment = VerticalAlignment.Top; tg.Margin = new Thickness(10, 9, 10, 8); TopBar.Children.Add(tg);
        lead = new DockPanel { Margin = new Thickness(12, 9, 10, 8), Height = 34, LastChildFill = false }; Button add = null; add = Tool(0xE710, "Add (Ctrl+N)", () => K.Drop(add, K.Menu(K.Item("New Contact", New, "Ctrl+N"), K.Item("New List\u2026", () => NewList(false)), K.Item("New Smart List\u2026", () => NewList(true)), new Separator(), K.Item("Import vCard\u2026", Import), K.Item("Export All\u2026", () => Export(all)), new Separator(), K.Item("Look for Duplicates\u2026", Twins))), 15);
        var fb = SearchBox(find, true); fb.Width = 190; var ac = Caps(add); ac.Margin = new Thickness(0, 0, 10, 0); edit = Caps(K.Bare(new Border { Background = Brushes.Transparent, Padding = new Thickness(13, 5, 13, 6), Child = U.T("Edit", 13) }, "Edit (Ctrl+E)", () => { if (cur != null) { editing = true; See(cur); } })); edit.Margin = new Thickness(0, 0, 10, 0); foreach (var x in new FrameworkElement[] { fb, ac, edit }) { DockPanel.SetDock(x, Side.Right); lead.Children.Add(x); } DockPanel.SetDock(lead, Side.Top); RightSide.Children.Add(lead);
        var g = new Grid(); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(232) }); g.ColumnDefinitions.Add(new ColumnDefinition()); RightSide.Children.Add(g); list = new Rows(Line) { ItemContainerStyle = (Style)U.Res["BlueItem"], Margin = new Thickness(0, 0, 4, 8) }; Loaded += (s, e) => list.Focus(); g.Children.Add(list); Grid.SetColumn(card, 1); card.CornerRadius = new CornerRadius(U.Look == 1 ? 17 : U.Look == 0 ? 12 : 8); card.Margin = new Thickness(2, 0, 8, 8); g.Children.Add(card);
        find.TextChanged += (s, e) => Fill(); list.SelectionChanged += (s, e) => { var p = list.SelectedItem as Person; if (!quiet && p != null) { editing = false; See(p); } }; Sides(); Fill();
        PreviewKeyDown += (s, e) => { if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.N) { New(); e.Handled = true; } else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.E && cur != null) { editing = true; See(cur); e.Handled = true; } else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F) { find.Focus(); e.Handled = true; } else if (e.Key == Key.Delete && list.IsKeyboardFocusWithin && cur != null) { Delete(cur); e.Handled = true; } }; AllowDrop = true; Drop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f != null) foreach (var x in f.Where(x => x.EndsWith(".vcf", StringComparison.OrdinalIgnoreCase))) Take(x); };
        if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) Take(arg);
    }
    readonly DockPanel lead;
    protected override void Asked(string arg) { if (!string.IsNullOrEmpty(arg) && File.Exists(arg)) Take(arg); }
    void Load() { foreach (var r in Store.Read("contacts.txt")) all.Add(Person.Of(r)); foreach (var r in Store.Read("contact-lists.txt")) lists.Add(new[] { Store.At(r, 0), Store.At(r, 1), Store.At(r, 2) }); }
    void Write() { Store.Write("contacts.txt", all.Select(p => p.Row())); Store.Write("contact-lists.txt", lists); }
    bool Shown(Person p) { if (view == All) return true; if (view == Last_) return p.New; var l = lists.FirstOrDefault(x => x[1] == view); return l != null && l[0] == "smart" ? Has(p, l[2]) : p.In(view); }
    static bool Has(Person p, string q) { return string.Join(" ", p.Row().Skip(1).Take(9).Concat(new[] { p.Job, p.Nick })).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0; }
    void Sides()
    {
        quiet = true; side.Items.Clear(); Action<string, string> a = (tag, name) => { var i = SideRow(0, name, tag); i.Height = 28; side.Items.Add(i); if (tag == view) side.SelectedItem = i; if (lists.Any(l => l[1] == tag)) i.ContextMenu = K.Menu(K.Item("Rename List\u2026", () => Rename(tag)), K.Item("Send Email to \"" + name + "\"", () => Mail(tag)), K.Item("Export\u2026", () => { var v = view; view = tag; var ps = all.Where(Shown).ToList(); view = v; Export(ps); }), new Separator(), K.Item("Delete List", () => { lists.RemoveAll(l => l[1] == tag); foreach (var p in all.Where(p => p.In(tag))) p.Lists = string.Join("\n", p.Lists.Split('\n').Where(x => x != tag)); view = All; Write(); Sides(); Fill(); })); if (lists.Any(l => l[1] == tag && l[0] == "list")) { i.AllowDrop = true; i.Drop += (s, e) => { var p = all.FirstOrDefault(z => z.Id == e.Data.GetData("MacContact") as string); if (p != null && !p.In(tag)) { p.Lists = (p.Lists + "\n" + tag).Trim('\n'); Write(); } }; } };
        side.Items.Add(SideHead("On This PC")); a(All, "All Contacts"); foreach (var l in lists.Where(l => l[0] == "list")) a(l[1], l[1]); if (all.Any(p => p.New) || lists.Any(l => l[0] == "smart")) { side.Items.Add(SideHead("Smart Lists")); if (all.Any(p => p.New)) a(Last_, "Last Import"); foreach (var l in lists.Where(l => l[0] == "smart")) a(l[1], l[1]); } quiet = false;
    }
    void NewList(bool smart) { var t = K.Field("", "Name"); var q = K.Field("", "Card contains"); Ask(smart ? "New Smart List" : "New List", smart ? "The list gathers every card that contains the text." : "", "OK", () => { var n = t.Text.Trim(); if (n == "" || smart && q.Text.Trim() == "") return; if (lists.Any(l => l[1] == n) || n == All || n == Last_) { Tell("That name is taken", "Choose another name."); return; } lists.Add(new[] { smart ? "smart" : "list", n, q.Text.Trim() }); view = n; Write(); Sides(); Fill(); }, smart ? K.Form(U.Row("Name", t), U.Row("Card contains", q)) : (FrameworkElement)t, "Cancel", null, smart ? 360 : 290); if (smart) t.Width = q.Width = 170; }
    void Rename(string was) { var t = K.Field(was, "Name"); Ask("Rename List", "", "OK", () => { var n = t.Text.Trim(); if (n == "" || n == was || lists.Any(l => l[1] == n)) return; lists.First(l => l[1] == was)[1] = n; foreach (var p in all.Where(p => p.In(was))) p.Lists = string.Join("\n", p.Lists.Split('\n').Select(x => x == was ? n : x)); view = n; Write(); Sides(); Fill(); }, t); }
    void Mail(string tag) { var v = view; view = tag; var to = string.Join(",", all.Where(Shown).Where(p => p.Email != "").Select(p => p.Email)); view = v; if (to == "") Tell("No email addresses", "Nobody in this list has an email address."); else U.Open("mailto:" + to); }

    void Fill(Person pick = null)
    {
        var q = find.Text.Trim(); var o = new List<object>(); string letter = null; var some = all.Where(Shown).Where(p => q == "" || Has(p, q)).OrderBy(p => p.Last == "" ? p.Name : p.Last + " " + p.First, StringComparer.CurrentCultureIgnoreCase).ToList(); var me = some.FirstOrDefault(p => p.Me); if (me != null) o.Add(me);
        foreach (var p in some.Where(p => !p.Me)) { var k = (p.Last == "" ? p.Name : p.Last).Substring(0, 1).ToUpper(); if (!char.IsLetter(k[0])) k = "#"; if (k != letter) { letter = k; o.Add(k); } o.Add(p); }
        quiet = true; list.ItemsSource = o; var c = pick ?? cur; if (c == null || !some.Contains(c)) c = o.OfType<Person>().FirstOrDefault(); list.SelectedItem = c; if (c != null && pick != null) list.ScrollIntoView(c); quiet = false;
        if (c != null) { if (c != cur || !editing) See(c); } else { cur = null; edit.Visibility = Visibility.Collapsed; card.Background = Brushes.Transparent; card.Child = X.Empty(all.Count == 0 ? "No Contacts\n\nPress + to add someone, or import a vCard (.vcf)." : "No Results"); }
    }
    void Line(ListBoxItem i, object o)
    {
        i.ContextMenu = null; if (o is string) { i.IsEnabled = false; i.Height = 26; var h = new Grid(); h.Children.Add(U.T((string)o, 11.5, true, "Text2")); h.Children.Add(U.Dyn(new Border { Height = 1, VerticalAlignment = VerticalAlignment.Bottom }, Border.BackgroundProperty, "Line")); i.Content = h; i.HorizontalContentAlignment = HorizontalAlignment.Stretch; return; }
        var p = (Person)o; i.IsEnabled = true; i.Height = 46; var d = new DockPanel(); var f = Face(p, 32); f.Margin = new Thickness(0, 0, 10, 0); d.Children.Add(f); var t = new TextBlock { FontSize = 13, TextTrimming = TextTrimming.CharacterEllipsis }; t.Text = p.Name; var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; sp.Children.Add(t); if (p.Me) sp.Children.Add(new TextBlock { Text = "My Card", FontSize = 11, Opacity = .6 }); d.Children.Add(sp); i.Content = d; i.ContextMenu = Menu_(p); System.Windows.Automation.AutomationProperties.SetName(i, p.Name);
        i.PreviewMouseMove += (s, e) => { if (e.LeftButton == MouseButtonState.Pressed && i.Tag is Person) { var at = e.GetPosition(i); if (at.Y < 2 || at.Y > i.ActualHeight - 2 || at.X < 3) DragDrop.DoDragDrop(i, new DataObject("MacContact", ((Person)i.Tag).Id), DragDropEffects.Copy); } };
    }
    static uint Hue(Person p) { int h = 0; foreach (var c in p.Name) h = (h * 31 + c) & 0xFFFFFF; return Hues[h % Hues.Length]; }
    static Color Mix(uint c, double k) { var x = U.C(c); Func<byte, byte> f = v => (byte)(k > 0 ? v + (255 - v) * k : v * (1 + k)); return Color.FromRgb(f(x.R), f(x.G), f(x.B)); }
    // A photo, an emoji ("emoji:...") or the first letters.
    static readonly Dictionary<string, ImageSource> seen = new Dictionary<string, ImageSource>();
    static ImageSource Photo(string f) { ImageSource s; if (seen.TryGetValue(f, out s)) return s; var path = Path.Combine(Store.File("contact-photos"), Path.GetFileName(f)); if (File.Exists(path)) try { var b = new System.Windows.Media.Imaging.BitmapImage(); b.BeginInit(); b.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; b.UriSource = new Uri(path); b.DecodePixelWidth = 300; b.EndInit(); b.Freeze(); s = b; } catch (NotSupportedException e) { App.Log(e); } catch (IOException e) { App.Log(e); } return seen[f] = s; }
    static Border Face(Person p, double size)
    {
        var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2) }; var im = p.Photo != "" && !p.Photo.StartsWith("emoji:") ? Photo(p.Photo) : null; if (im != null) { b.Background = new ImageBrush(im) { Stretch = Stretch.UniformToFill }; return b; }
        bool em = p.Photo.StartsWith("emoji:"); b.Background = new LinearGradientBrush(Mix(Hue(p), .35), Mix(Hue(p), .1), 90); b.Child = new TextBlock { Text = em ? p.Photo.Substring(6) : X.Initials(p.Name), FontFamily = em ? new FontFamily("Segoe UI Emoji") : new FontFamily("Segoe UI"), FontWeight = FontWeights.SemiBold, FontSize = size * (em ? .55 : .38), Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; return b;
    }
    // Pictures become a square of 600 pixels at most.
    public static string Keep(byte[] raw)
    {
        var f = System.Windows.Media.Imaging.BitmapFrame.Create(new MemoryStream(raw), System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile, System.Windows.Media.Imaging.BitmapCacheOption.OnLoad); int n = Math.Min(f.PixelWidth, f.PixelHeight); System.Windows.Media.Imaging.BitmapSource s = new System.Windows.Media.Imaging.CroppedBitmap(f, new Int32Rect((f.PixelWidth - n) / 2, (f.PixelHeight - n) / 3, n, n)); if (n > 600) s = new System.Windows.Media.Imaging.TransformedBitmap(s, new ScaleTransform(600.0 / n, 600.0 / n));
        Directory.CreateDirectory(Store.File("contact-photos")); var name = Store.Id() + ".png"; var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(s)); using (var o = File.Create(Path.Combine(Store.File("contact-photos"), name))) e.Save(o); return name;
    }
    ContextMenu Menu_(Person p)
    {
        var m = K.Menu(K.Item("Edit Card", () => { editing = true; See(p); }), K.Item(p.Me ? "This Is Not My Card" : "Make This My Card", () => { bool on = !p.Me; foreach (var x in all) x.Me = false; p.Me = on; Write(); Fill(p); }), K.Item("Export vCard\u2026", () => Export(new[] { p })), K.Item("Copy vCard", () => U.Try(() => Clipboard.SetText(VCard.Write(new[] { p })))), new Separator()); foreach (var l in lists.Where(l => l[0] == "list")) { var n = l[1]; bool on = p.In(n); m.Items.Add(K.Item("List: " + n, () => { p.Lists = on ? string.Join("\n", p.Lists.Split('\n').Where(x => x != n)) : (p.Lists + "\n" + n).Trim('\n'); Write(); Fill(); }, null, on)); } if (lists.Any(l => l[0] == "list")) m.Items.Add(new Separator()); m.Items.Add(K.Item("Delete Card\u2026", () => Delete(p), "Del")); return m;
    }
    void Delete(Person p) { Ask("Delete \"" + p.Name + "\"?", "You can't undo this action.", "Delete", () => { all.Remove(p); cur = null; editing = false; Write(); Sides(); Fill(); }); }

    void See(Person p) { cur = p; edit.Visibility = editing ? Visibility.Collapsed : Visibility.Visible; if (editing) Edit(p); else View(p); }
    static TextBlock White(string s, double size, bool bold = false, double op = 1) { return new TextBlock { Text = s, FontSize = size, FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Foreground = Brushes.White, Opacity = op, TextWrapping = TextWrapping.Wrap }; }
    void View(Person p)
    {
        uint h = Hue(p); card.Background = new LinearGradientBrush(Mix(h, .22), Mix(h, -.12), 90); var g = new Grid(); var s = new StackPanel { Margin = new Thickness(34, 26, 34, 24), MaxWidth = 390 }; var face = Face(p, 168); face.HorizontalAlignment = HorizontalAlignment.Center; face.BorderBrush = U.B(0xFFFFFF, 60); if (!(face.Background is ImageBrush)) face.BorderThickness = new Thickness(1); s.Children.Add(face);
        var n = White(p.Name, 31, true); n.TextAlignment = TextAlignment.Center; n.Margin = new Thickness(0, 18, 0, 3); n.FontWeight = FontWeights.Bold; s.Children.Add(n); foreach (var w in new[] { p.Nick == "" ? "" : "\u201C" + p.Nick + "\u201D", string.Join(" \u2014 ", new[] { p.Job, p.Company == p.Name ? "" : p.Company }.Where(x => x != "")) }) if (w != "") { var c = White(w, 13, false, .85); c.TextAlignment = TextAlignment.Center; s.Children.Add(c); }
        var acts = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 14, 0, 18) }; var num = new string(p.Phone.Where(char.IsDigit).ToArray()); if (num.StartsWith("0")) num = "62" + num.Substring(1); acts.Children.Add(Act(0xE8BD, "Message", p.Phone != "", () => U.Open("https://wa.me/" + num))); acts.Children.Add(Act(0xE717, "Call", p.Phone != "", () => U.Open("tel:" + p.Phone))); acts.Children.Add(Act(0xE714, "Video call", p.Phone != "", () => U.Open("https://wa.me/" + num))); acts.Children.Add(Act(0xE715, "Mail", p.Email != "", () => U.Open("mailto:" + p.Email))); if (!p.Me) s.Children.Add(acts); else s.Children.Add(new Border { Height = 18 }); Action<StackPanel, UIElement> put = (to, x) => { if (to.Children.Count > 0) to.Children.Add(new Border { Height = 1, Background = U.B(0xFFFFFF, 34), Margin = new Thickness(14, 0, 14, 0) }); to.Children.Add(x); }; StackPanel facts = new StackPanel(), more = new StackPanel(); Action<StackPanel> box = q => { if (q.Children.Count > 0) s.Children.Add(new Border { CornerRadius = new CornerRadius(17), Background = U.B(0x000000, 52), Margin = new Thickness(0, 0, 0, 10), Child = q }); };
        Action<string, string, int, Action> f = (label, v, glyph, a) => { if (v == "") return; var d = new DockPanel(); if (glyph != 0) { var b = Act(glyph, label, true, a, 26); DockPanel.SetDock(b, Side.Right); d.Children.Add(b); } var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; sp.Children.Add(White(label, 11, false, .85)); sp.Children.Add(White(v, 13.5)); d.Children.Add(sp); var line = new Border { Background = Brushes.Transparent, Padding = new Thickness(14, 8, 9, 9), Child = d }; line.ContextMenu = K.Menu(K.Item("Copy", () => U.Try(() => Clipboard.SetText(v)))); put(facts, line); };
        Action<string> call = v => U.Open("tel:" + v), mail = v => U.Open("mailto:" + v), map = v => U.Open("https://www.google.com/maps/search/?api=1&query=" + Uri.EscapeDataString(v)), web = v => { Uri u; if (Uri.TryCreate(v.Contains("://") ? v : "https://" + v, UriKind.Absolute, out u) && u.Scheme.StartsWith("http")) U.Open(u.AbsoluteUri); };
        f("mobile", p.Phone, 0xE717, () => call(p.Phone)); foreach (var x in p.Rest.Where(x => x[0] == "phone")) { var v = x[2]; f(x[1], v, 0xE717, () => call(v)); } f("home", p.Email, 0xE715, () => mail(p.Email)); foreach (var x in p.Rest.Where(x => x[0] == "email")) { var v = x[2]; f(x[1], v, 0xE715, () => mail(v)); } foreach (var x in p.Rest.Where(x => x[0] == "url")) { var v = x[2]; f(x[1], v, 0xE774, () => web(v)); } f("birthday", p.Birthday, 0, null); f("home", p.Address, 0xE707, () => map(p.Address)); foreach (var x in p.Rest.Where(x => x[0] == "address")) { var v = x[2]; f(x[1], v, 0xE707, () => map(v)); } f("Notes", p.Note, 0, null); box(facts);
        Action<string, Action> act = (w, a) => { var b = K.Bare(new Border { Background = Brushes.Transparent, Padding = new Thickness(14, 9, 14, 10), Child = White(w, 13.5) }, w, a); b.HorizontalContentAlignment = HorizontalAlignment.Stretch; put(more, b); }; if (p.Phone != "") act("Send Message", () => U.Open("https://wa.me/" + num)); else if (p.Email != "") act("Send Email", () => mail(p.Email)); act("Share Contact", () => Export(new[] { p })); if (!p.Me) act("Make This My Card", () => { foreach (var x in all) x.Me = false; p.Me = true; Write(); Fill(p); }); box(more);
        g.Children.Add(X.Scroll(s)); card.Child = g;
    }
    static FrameworkElement Corner(string name, Action a, bool blue) { var b = new Border { CornerRadius = new CornerRadius(16), Padding = new Thickness(15, 6, 15, 7), Child = White(name, 13, true), BorderThickness = new Thickness(1), BorderBrush = U.B(0xFFFFFF, 50), Background = U.B(0xFFFFFF, 40) }; if (blue) U.Dyn(b, Border.BackgroundProperty, "Accent"); var k = K.Bare(b, name, a); k.HorizontalAlignment = HorizontalAlignment.Right; k.VerticalAlignment = VerticalAlignment.Top; k.Margin = new Thickness(0, 10, 12, 0); return k; }
    static readonly Dictionary<int, string> Glyphs = new Dictionary<int, string> { { 0xE8BD, "bubble" }, { 0xE717, "phone" }, { 0xE714, "video" }, { 0xE715, "mail" }, { 0xE707, "pin" } };
    static FrameworkElement Act(int g, string name, bool on, Action a, double size = 38) { var b = K.Bare(new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 2), Background = U.B(0xFFFFFF, 48), Child = Glyphs.ContainsKey(g) ? (UIElement)U.Sign(Glyphs[g], size * .45, Brushes.White) : new TextBlock { Text = ((char)g).ToString(), FontFamily = U.Icons, FontSize = size * .42, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }, name, a ?? (() => { })); b.IsEnabled = on; b.Opacity = on ? 1 : .4; b.ToolTip = name; if (size > 30) b.Margin = new Thickness(5, 0, 5, 0); return b; }

    static readonly string[] Kinds = { "phone", "email", "address", "url" }, Marks = { "mobile", "home", "work", "school", "other", "homepage" };
    void Edit(Person p)
    {
        card.Background = Brushes.Transparent; var g = new Grid(); var s = new StackPanel { Margin = new Thickness(26, 26, 26, 24), MaxWidth = 440 }; var photo = p.Photo; var face = new ContentControl { HorizontalAlignment = HorizontalAlignment.Center, Focusable = false }; Action draw = () => { var was = p.Photo; p.Photo = photo; face.Content = Face(p, 104); p.Photo = was; }; draw(); s.Children.Add(face);
        FrameworkElement pick = null; pick = K.Bare(U.T("edit", 12, false, "Accent"), "Edit photo", () => K.Drop(pick, K.Menu(K.Item("Choose Photo\u2026", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp;*.heic" }; if (d.ShowDialog(this) == true) U.Try(() => { photo = Keep(File.ReadAllBytes(d.FileName)); draw(); }); }), K.Item("Emoji\u2026", () => { var w = new WrapPanel { Width = 264 }; foreach (var e in "\U0001F600 \U0001F60E \U0001F970 \U0001F913 \U0001F920 \U0001F478 \U0001F9D1 \U0001F469 \U0001F468 \U0001F9D5 \U0001F474 \U0001F475 \U0001F476 \U0001F431 \U0001F436 \U0001F98A \U0001F43C \U0001F981 \U0001F438 \U0001F33B \U0001F339 \U0001F355 \u26BD \U0001F697 \U0001F3E0 \U0001F3E2 \u2B50 \u2764".Split(' ')) { var x = e; w.Children.Add(K.Bare(new Border { Width = 37, Height = 37, Background = Brushes.Transparent, Child = new TextBlock { Text = x, FontFamily = new FontFamily("Segoe UI Emoji"), FontSize = 22, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }, x, () => { photo = "emoji:" + x; draw(); Dismiss(); })); } Ask("Emoji", "", "Cancel", () => { }, w, null, null, 310); }), K.Item("Monogram", () => { photo = ""; draw(); })))); pick.HorizontalAlignment = HorizontalAlignment.Center; pick.Margin = new Thickness(0, 6, 0, 12); s.Children.Add(pick);
        var names = new[] { "First name", "Last name", "Nickname", "Job title", "Company", "Phone (mobile)", "Email (home)", "Address (home)", "Birthday", "Note" }; var vals = new[] { p.First, p.Last, p.Nick, p.Job, p.Company, p.Phone, p.Email, p.Address, p.Birthday, p.Note }; var fs = new List<TextBox>(); var rows = new List<UIElement>(); for (int i = 0; i < names.Length; i++) { var f = K.Field(vals[i], names[i], 230, i == 9); fs.Add(f); rows.Add(U.Row(names[i], f)); }
        var one = U.Group(rows); one.Margin = new Thickness(0, 0, 0, 12); s.Children.Add(one); var more = new StackPanel(); s.Children.Add(more); var lines = new List<object[]>(); Action<string, string, string> add = (kind, label, v) => { var d = new DockPanel { Margin = new Thickness(0, 0, 0, 7) }; var kd = U.Pop(Kinds, Math.Max(0, Array.IndexOf(Kinds, kind)), i => { }); var mk = U.Pop(Marks, Math.Max(0, Array.IndexOf(Marks, label)), i => { }); var t = K.Field(v, "Value"); var row = new object[] { kd, mk, t }; var x = Tool(0xE738, "Remove", () => { more.Children.Remove(d); lines.Remove(row); }, 12); d.Children.Add(x); kd.Margin = mk.Margin = new Thickness(0, 0, 6, 0); d.Children.Add(kd); d.Children.Add(mk); d.Children.Add(t); lines.Add(row); more.Children.Add(d); }; foreach (var x in p.Rest.ToList()) add(x[0], x[1], x[2]);
        FrameworkElement plus = null; plus = K.Bare(U.T("+  Add Field", 13, false, "Accent"), "Add field", () => K.Drop(plus, K.Menu(K.Item("Phone", () => add("phone", "home", "")), K.Item("Email", () => add("email", "work", "")), K.Item("Address", () => add("address", "work", "")), K.Item("URL", () => add("url", "homepage", ""))))); plus.HorizontalAlignment = HorizontalAlignment.Left; plus.Margin = new Thickness(6, 4, 0, 16); s.Children.Add(plus);
        var del = U.Btn("Delete Contact", () => Delete(p)); del.HorizontalAlignment = HorizontalAlignment.Left; s.Children.Add(del); g.Children.Add(X.Scroll(s));
        g.Children.Add(Corner("Done", () => { p.First = fs[0].Text.Trim(); p.Last = fs[1].Text.Trim(); p.Nick = fs[2].Text.Trim(); p.Job = fs[3].Text.Trim(); p.Company = fs[4].Text.Trim(); p.Phone = fs[5].Text.Trim(); p.Email = fs[6].Text.Trim(); p.Address = fs[7].Text.Trim(); p.Birthday = fs[8].Text.Trim(); p.Note = fs[9].Text.Trim(); p.Photo = photo; p.More = ""; foreach (var l in lines) p.Add(Kinds[((ComboBox)l[0]).SelectedIndex], Marks[((ComboBox)l[1]).SelectedIndex], ((TextBox)l[2]).Text); editing = false; if (p.Name == "No Name" && p.Phone == "" && p.Email == "") { all.Remove(p); cur = null; p = null; } Write(); Fill(p); }, true)); var cancel = Corner("Cancel", () => { editing = false; if (p.Name == "No Name" && p.Phone == "" && p.Email == "") { all.Remove(p); cur = null; Write(); Fill(); } else See(p); }, false); cancel.HorizontalAlignment = HorizontalAlignment.Left; cancel.Margin = new Thickness(12, 10, 0, 0); U.Dyn((Border)((Button)cancel).Content, Border.BackgroundProperty, "Ctl"); U.Dyn((TextBlock)((Border)((Button)cancel).Content).Child, TextBlock.ForegroundProperty, "Text"); g.Children.Add(cancel); card.Child = g; Dispatcher.BeginInvoke((Action)(() => fs[0].Focus()));
    }
    void New() { var p = new Person(); if (lists.Any(l => l[0] == "list" && l[1] == view)) p.Lists = view; else view = All; all.Add(p); find.Text = ""; editing = true; cur = p; Sides(); Fill(p); See(p); }
    void Import() { var d = new Microsoft.Win32.OpenFileDialog { Filter = "vCard (*.vcf)|*.vcf", Multiselect = true }; if (d.ShowDialog(this) == true) foreach (var f in d.FileNames) Take(f); }
    void Take(string f)
    {
        try { var ps = VCard.Read(File.ReadAllText(f, Encoding.UTF8)); foreach (var x in all) x.New = false; foreach (var x in ps) x.New = true; all.AddRange(ps); Write(); Sides(); Fill(ps.FirstOrDefault()); Tell(ps.Count + (ps.Count == 1 ? " contact imported" : " contacts imported"), Path.GetFileName(f)); }
        catch (Exception e) { Tell("The vCard can't be read", e.Message); }
    }
    void Export(IEnumerable<Person> some)
    {
        var ps = some.ToList(); if (ps.Count == 0) return; var d = new Microsoft.Win32.SaveFileDialog { FileName = (ps.Count == 1 ? string.Join("", ps[0].Name.Split(Path.GetInvalidFileNameChars())) : "Contacts") + ".vcf", Filter = "vCard (*.vcf)|*.vcf" }; if (d.ShowDialog(this) != true) return;
        try { File.WriteAllText(d.FileName, VCard.Write(ps), new UTF8Encoding(false)); } catch (Exception e) { Tell("The contacts can't be exported", e.Message); }
    }
    // Cards with the same name become one; nothing on them is lost.
    static int Join(List<Person> all)
    {
        int n = 0; foreach (var g in all.Where(p => p.Name != "No Name").GroupBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).Where(g => g.Count() > 1).ToList())
        {
            var a = g.First(); foreach (var b in g.Skip(1)) { if (a.Phone == "") a.Phone = b.Phone; else if (b.Phone != "" && b.Phone != a.Phone) a.Add("phone", "other", b.Phone); if (a.Email == "") a.Email = b.Email; else if (b.Email != "" && b.Email != a.Email) a.Add("email", "other", b.Email); if (a.Address == "") a.Address = b.Address; else if (b.Address != "" && b.Address != a.Address) a.Add("address", "other", b.Address); foreach (var x in b.Rest) if (!a.Rest.Any(y => y[2] == x[2]) && x[2] != a.Phone && x[2] != a.Email) a.Add(x[0], x[1], x[2]); if (a.Company == "") a.Company = b.Company; if (a.Job == "") a.Job = b.Job; if (a.Nick == "") a.Nick = b.Nick; if (a.Birthday == "") a.Birthday = b.Birthday; if (a.Photo == "") a.Photo = b.Photo; if (b.Note != "" && b.Note != a.Note) a.Note = (a.Note + "\n" + b.Note).Trim(); a.Lists = string.Join("\n", (a.Lists + "\n" + b.Lists).Split('\n').Where(x => x != "").Distinct()); a.Me |= b.Me; all.Remove(b); n++; }
        }
        return n;
    }
    void Twins() { int n = all.Where(p => p.Name != "No Name").GroupBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).Sum(g => g.Count() - 1); if (n == 0) Tell("No duplicates found", "Every card has a name of its own."); else Ask(n + (n == 1 ? " duplicate card found" : " duplicate cards found"), "Cards with the same name are merged into one. You can't undo this.", "Merge", () => { Join(all); Write(); Sides(); Fill(); }); }

    public void Check(string dir)
    {
        var a = new Person { First = "Siti", Last = "Rahma", Phone = "+62 812 3456 789", Email = "siti@contoh.id", Address = "Jl. Merdeka 1; Bandung", Note = "Teman kuliah\nSuka kopi", Job = "Guru", Company = "SD Harapan", Me = true }; a.Add("phone", "work", "022-5551"); a.Add("url", "homepage", "contoh.id"); var b = new Person { First = "Budi", Company = "Toko Jaya", Phone = "0812-1111", Photo = "emoji:\U0001F98A" };
        var back = VCard.Read(VCard.Write(new[] { a, b })); K.Must(back.Count == 2 && back[0].Note == a.Note && back[0].Address.Contains("Merdeka 1; Bandung") && back[1].Company == "Toko Jaya" && back[0].Rest.Count() == 2 && back[0].Rest.First()[1] == "work" && back[0].Job == "Guru", "vcard");
        all.Add(a); all.Add(b); foreach (var n in new[] { "Ani Wijaya", "Citra Dewi", "Dedi Kurnia", "Eka Putri" }) all.Add(new Person { First = n.Split(' ')[0], Last = n.Split(' ')[1], Lists = "Tetangga" }); lists.Add(new[] { "list", "Tetangga", "" }); lists.Add(new[] { "smart", "Guru", "guru" }); Write(); all.Clear(); lists.Clear(); Load(); K.Must(all.Count == 6 && all[0].Note == a.Note && lists.Count == 2 && all[0].Rest.Count() == 2, "file"); cur = null; view = All; Sides(); Fill(); App.Shot(dir + "/contacts.png"); view = "Guru"; Sides(); Fill(); K.Must(list.Items.OfType<Person>().Count() == 1, "smart list"); view = "Tetangga"; Fill(); K.Must(list.Items.OfType<Person>().Count() == 4, "list"); view = All; Sides(); Theme(true); Fill(all.First(p => p.First == "Citra")); App.Shot(dir + "/contacts-light.png"); editing = true; See(all[0]); App.Shot(dir + "/contacts-edit.png"); editing = false;
        all.Add(new Person { First = "Siti", Last = "Rahma", Phone = "999" }); K.Must(Join(all) == 1 && all.Count == 6 && all[0].Rest.Any(x => x[2] == "999"), "merge"); for (int i = 0; i < 4000; i++) all.Add(new Person { First = "Orang", Last = "Ke" + i }); var w = System.Diagnostics.Stopwatch.StartNew(); Fill(); UpdateLayout(); K.Must(w.ElapsedMilliseconds < 800, "slow with 4000: " + w.ElapsedMilliseconds); Directory.Delete(Store.Dir, true);
    }
}
