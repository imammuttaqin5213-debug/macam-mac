// A plain sentence, in English or Indonesian, read as a time, a place, people and a title. Calendar and Reminders use it. All of it happens on this PC.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

class Phrase
{
    public string Title = "", Place = "", With = "", Tags = ""; public DateTime? From, To; public bool Timed, Flag; public int Repeat, Alert = -1, Pri; public readonly List<int[]> Marks = new List<int[]>();
    static readonly string[] Months = { "jan(?:uary|uari)?", "feb(?:ruary|ruari)?", "mar(?:ch|et)?", "apr(?:il)?", "may|mei", "jun(?:e|i)?", "jul(?:y|i)?", "aug(?:ust)?|agu(?:stus)?|agt", "sep(?:t|tember)?", "oct(?:ober)?|okt(?:ober)?", "nov(?:ember)?", "dec(?:ember)?|des(?:ember)?" };
    static readonly string[] Days = { "sun(?:day)?|minggu|ahad", "mon(?:day)?|senin", "tue(?:s|sday)?|selasa", "wed(?:nesday)?|rabu", "thu(?:rs|rsday)?|kamis", "fri(?:day)?|jumat|jum'at", "sat(?:urday)?|sabtu" };
    static readonly string Month = "(?<mon>" + string.Join("|", Months) + ")", DayName = "(?<wd>" + string.Join("|", Days) + ")";
    const string Clock = @"(?<h>\d{1,2})(?:[:.](?<m>\d{2}))?\s*(?<ap>am|pm|a\.m\.|p\.m\.|pagi|siang|sore|malam)?";
    static int Which(string[] of, string s) { return Array.FindIndex(of, x => Regex.IsMatch(s, "^(?:" + x + ")$", RegexOptions.IgnoreCase)); }

    string text; char[] left;
    // Finds a part once and takes it out of the title. `keep` says whether the found words make sense.
    Match Take(string pattern, Func<Match, bool> keep)
    {
        foreach (Match m in Regex.Matches(new string(left), @"(?<![\p{L}\d#])(?:" + pattern + @")(?![\p{L}\d])", RegexOptions.IgnoreCase))
        { if (!keep(m)) continue; Marks.Add(new[] { m.Index, m.Length }); for (int i = m.Index; i < m.Index + m.Length; i++) left[i] = '\u0001'; return m; } return null;
    }
    static bool Num(Group g, out int n) { n = 0; return g.Success && int.TryParse(g.Value, out n); }
    static bool Hour(Match m, string p, out TimeSpan t, string half = "")
    {
        t = TimeSpan.Zero; int h, mi; if (!Num(m.Groups["h" + p], out h)) return false; Num(m.Groups["m" + p], out mi); var a = m.Groups["ap" + p].Success ? m.Groups["ap" + p].Value.ToLowerInvariant() : half; if (h > 24 || mi > 59) return false;
        if (a.StartsWith("p") && a != "pagi" || a == "sore" || a == "malam") { if (h < 12 && !(a == "malam" && h < 5)) h += 12; } else if (a == "siang") { if (h < 6) h += 12; } else if (a.StartsWith("a") && h == 12) h = 0; if (h == 24) h = 0; t = new TimeSpan(h, mi, 0); return true;
    }
    public static Phrase Of(string s, DateTime now) { var p = new Phrase { text = s ?? "" }; p.left = p.text.ToCharArray(); p.Read(now); return p; }
    void Read(DateTime now)
    {
        DateTime? day = null, last = null; TimeSpan a = TimeSpan.Zero, b = TimeSpan.Zero; bool timed = false, ends = false; double len = 0; int n = 0; var today = now.Date;
        // How often.
        if (Take(@"every\s+(?:week|work)day|(?:setiap|tiap)\s+hari\s+kerja", m => true) != null) Repeat = 2; else if (Take(@"every\s*day|daily|(?:setiap|tiap)\s+hari", m => true) != null) Repeat = 1; else if (Take(@"every\s+week|weekly|(?:setiap|tiap)\s+(?:minggu|pekan)(?!\s*(?:pagi|siang|sore|malam))", m => true) != null) Repeat = 3; else if (Take(@"every\s+month|monthly|(?:setiap|tiap)\s+bulan", m => true) != null) Repeat = 4; else if (Take(@"every\s+year|yearly|annually|(?:setiap|tiap)\s+tahun", m => true) != null) Repeat = 5;
        else { var ev = Take(@"(?:every|setiap|tiap)\s+(?:hari\s+)?" + DayName, m => true); if (ev != null) { Repeat = 3; day = Next(today, Which(Days, ev.Groups["wd"].Value), false); } }
        // When to warn. "an hour before".
        var al = Take(@"(?:remind(?:\s+me)?|alert|ingatkan(?:\s+(?:saya|aku))?)\s+(?<n>\d+|an?|se)\s*(?<u>minutes?|mins?|menit|hours?|jam|days?|hari)\s+(?:before|sebelumnya|sebelum)", m => true); if (al != null) { if (!Num(al.Groups["n"], out n)) n = 1; var u = al.Groups["u"].Value.ToLowerInvariant(); Alert = n * (u.StartsWith("m") ? 1 : u.StartsWith("h") && u != "hari" || u == "jam" ? 60 : 1440); }
        // In a while.
        var inn = Take(@"(?:in\s+(?<n>\d+|an?|half\s+an)\s*(?<u>minutes?|mins?|hours?|days?|weeks?|months?)|(?<n>\d+|se(?=jam|hari|minggu|bulan)|setengah)\s*(?<u>menit|jam|hari|minggu|pekan|bulan)\s+(?:lagi|kemudian|dari\s+sekarang))", m => true);
        if (inn != null) { double k = Num(inn.Groups["n"], out n) ? n : inn.Groups["n"].Value.StartsWith("half", StringComparison.OrdinalIgnoreCase) || inn.Groups["n"].Value.StartsWith("setengah", StringComparison.OrdinalIgnoreCase) ? .5 : 1; var u = inn.Groups["u"].Value.ToLowerInvariant(); k = Math.Min(k, 1000); if (u.StartsWith("men") || u.StartsWith("mins") || u == "min" || u.StartsWith("minute") || u.StartsWith("hour") || u == "jam") { var t = now.AddMinutes(k * (u.StartsWith("hour") || u == "jam" ? 60 : 1)); day = t.Date; a = new TimeSpan(t.Hour, t.Minute, 0); timed = true; } else day = u.StartsWith("day") || u == "hari" ? today.AddDays(k) : u.StartsWith("week") || u == "minggu" || u == "pekan" ? today.AddDays(7 * k) : today.AddMonths((int)Math.Ceiling(k)); }
        // Which day.
        string half = ""; if (day == null || Repeat == 0 && inn == null)
        {
            var d = Take(@"(?:on\s+|from\s+|tanggal\s+|tgl\s+|dari\s+)?(?:(?<d>\d{1,2})(?:st|nd|rd|th)?(?:\s*(?:-|–|to|sampai|s/d)\s*(?<d2>\d{1,2})(?:st|nd|rd|th)?)?\s+(?:of\s+)?" + Month + @"|" + Month.Replace("<mon>", "<mon>") + @"\s+(?<d>\d{1,2})(?:st|nd|rd|th)?(?:\s*(?:-|–|to)\s*(?<d2>\d{1,2})(?:st|nd|rd|th)?)?(?!\s*[:.]\d))(?:,?\s+(?<y>20\d\d))?", m => { int x; return Num(m.Groups["d"], out x) && x >= 1 && x <= 31; });
            if (d != null) { int dd, y, d2; Num(d.Groups["d"], out dd); int mo = Which(Months, d.Groups["mon"].Value) + 1; bool given = Num(d.Groups["y"], out y); if (!given) y = today.Year; if (dd <= DateTime.DaysInMonth(y, mo)) { day = new DateTime(y, mo, dd); if (!given && day < today) day = day.Value.AddYears(1); if (Num(d.Groups["d2"], out d2) && d2 > dd && d2 <= DateTime.DaysInMonth(day.Value.Year, mo)) last = new DateTime(day.Value.Year, mo, d2); } }
            else
            {
                d = Take(@"(?:on\s+|tanggal\s+|tgl\s+)?(?:(?<y>20\d\d)-(?<mo>\d{1,2})-(?<d>\d{1,2})|(?<d>\d{1,2})/(?<mo>\d{1,2})(?:/(?<y>\d{4}|\d{2}))?)", m => { int x, z; return Num(m.Groups["d"], out x) && Num(m.Groups["mo"], out z) && z >= 1 && z <= 12 && x >= 1 && x <= 28 + 3; });
                if (d != null) { int dd, mo, y; Num(d.Groups["d"], out dd); Num(d.Groups["mo"], out mo); bool given = Num(d.Groups["y"], out y); if (!given) y = today.Year; else if (y < 100) y += 2000; if (dd <= DateTime.DaysInMonth(y, mo)) { day = new DateTime(y, mo, dd); if (!given && day < today) day = day.Value.AddYears(1); } }
                else if (Take(@"the\s+day\s+after\s+tomorrow|day\s+after\s+tomorrow|lusa", m => true) != null) day = today.AddDays(2);
                else if ((d = Take(@"tomorrow(?:\s+(?<p>morning|afternoon|evening|night))?|tmrw|besok(?:\s+(?<p>pagi|siang|sore|malam))?", m => true)) != null) { day = today.AddDays(1); half = d.Groups["p"].Value; }
                else if ((d = Take(@"today|tonight|this\s+(?<p>morning|afternoon|evening)|hari\s+ini|nanti\s+(?<p>pagi|siang|sore|malam)|(?<p>pagi|siang|sore|malam)\s+ini", m => true)) != null) { day = today; half = d.Value.Equals("tonight", StringComparison.OrdinalIgnoreCase) ? "night" : d.Groups["p"].Value; }
                else if (Take(@"next\s+week|minggu\s+depan|pekan\s+depan", m => true) != null) { var w = Take(@"(?:on\s+|hari\s+)?" + DayName, m => true); day = today.AddDays(7); if (w != null) day = Mini.First(today).AddDays(7 + (Which(Days, w.Groups["wd"].Value) - (int)Mini.First(today).DayOfWeek + 7) % 7); }
                else if (Take(@"next\s+month|bulan\s+depan", m => true) != null) day = today.AddMonths(1);
                else if (Take(@"(?:this\s+)?weekend|akhir\s+pekan", m => true) != null) day = Next(today, 6, true);
                else if ((d = Take(@"(?:(?<nx>next)\s+|on\s+|this\s+|hari\s+)?" + DayName + @"(?:\s+(?<p>pagi|siang|sore|malam|morning|afternoon|evening|night))?(?:\s+(?<nx>depan))?", m => m.Groups["wd"].Value.Length > 3 && !m.Value.Equals("minggu", StringComparison.OrdinalIgnoreCase) || m.Value.Contains(" ") || char.IsUpper(m.Value[0]))) != null) { day = Next(today, Which(Days, d.Groups["wd"].Value), false); if (d.Groups["nx"].Success && (day.Value - today).Days < 7 && Mini.First(day.Value) == Mini.First(today)) day = day.Value.AddDays(7); half = d.Groups["p"].Value; }
            }
        }
        half = half.ToLowerInvariant(); var hf = half == "morning" ? "pagi" : half == "afternoon" ? "siang" : half == "evening" || half == "night" ? "sore" : half;
        // At what time.
        if (!timed)
        {
            var c2 = Clock.Replace("<h>", "<hz>").Replace("<m>", "<mz>").Replace("<ap>", "<apz>");
            var r = Take(@"(?:from\s+|at\s+|@\s*|jam\s+|pukul\s+|pkl\.?\s+|dari\s+(?:jam\s+)?)?" + Clock + @"\s*(?:-|–|to|until|till|sampai|s/d|sd|hingga)\s*(?:jam\s+|pukul\s+)?" + c2, m => { TimeSpan x, y; return Hour(m, "", out x) && Hour(m, "z", out y) && (m.Groups["ap"].Success || m.Groups["apz"].Success || m.Groups["m"].Success || m.Groups["mz"].Success || Regex.IsMatch(m.Value, @"^\D")); });
            if (r != null) { var later = r.Groups["apz"].Success ? r.Groups["apz"].Value.ToLowerInvariant() : hf; Hour(r, "z", out b, hf); Hour(r, "", out a, r.Groups["ap"].Success ? "" : later); if (a >= b && !r.Groups["ap"].Success) Hour(r, "", out a, "am"); timed = ends = true; }
            else if (Take(@"(?:at\s+)?noon|tengah\s+hari", m => true) != null) { a = new TimeSpan(12, 0, 0); timed = true; } else if (Take(@"(?:at\s+)?midnight|tengah\s+malam", m => true) != null) { a = new TimeSpan(0, 0, 0); timed = true; }
            else if ((r = Take(@"(?:jam|pukul)\s+setengah\s+(?<h>\d{1,2})\s*(?<ap>pagi|siang|sore|malam)?(?<m>\u0002)?", m => { TimeSpan x; return Hour(m, "", out x); })) != null) { Hour(r, "", out a, hf); a = a.Subtract(TimeSpan.FromMinutes(30)); if (a < TimeSpan.Zero) a = a.Add(TimeSpan.FromDays(1)); timed = true; }
            else if ((r = Take(@"(?:at|@|by|around|jam|pukul|pkl\.?)\s*" + Clock, m => { TimeSpan x; return Hour(m, "", out x); })) != null || (r = Take(Clock, m => { TimeSpan x; return (m.Groups["ap"].Success || m.Groups["m"].Success && m.Value.Contains(":")) && Hour(m, "", out x); })) != null) { Hour(r, "", out a, hf); timed = true; }
            if (timed && !ends) { var l = Take(@"(?:for\s+|selama\s+)(?<n>\d+(?:[.,]\d)?|an?|half\s+an|se(?=jam)|setengah)\s*(?<u>minutes?|mins?|menit|hours?|hrs?|jam)", m => true); if (l != null) { double k; if (!double.TryParse(l.Groups["n"].Value.Replace(',', '.'), System.Globalization.NumberStyles.Float, K.En, out k)) k = l.Groups["n"].Value.StartsWith("half", StringComparison.OrdinalIgnoreCase) || l.Groups["n"].Value.StartsWith("setengah", StringComparison.OrdinalIgnoreCase) ? .5 : 1; len = k * (l.Groups["u"].Value.StartsWith("m", StringComparison.OrdinalIgnoreCase) ? 1 : 60); } }
        }
        if (day == null && (timed || Repeat > 0)) day = today + (timed ? a : TimeSpan.Zero) < now && (timed && Repeat == 0) ? today.AddDays(1) : today;
        if (day != null) { Timed = timed; From = day.Value.Date + (timed ? a : TimeSpan.Zero); To = !timed ? (last ?? day.Value.Date).AddDays(1) : ends ? day.Value.Date + b + (b <= a ? TimeSpan.FromDays(1) : TimeSpan.Zero) : From.Value.AddMinutes(len > 0 ? Math.Min(len, 1440) : 60); }
        // Tags, a flag, how important.
        Match g; while ((g = Take(@"#(?<t>[\p{L}\d_-]+)", m => true)) != null) Tags = (Tags + " " + g.Groups["t"].Value).Trim(); var ex = Regex.Match(new string(left), @"(?<=\s|^)!{1,3}(?=\s|$)"); if (ex.Success) { Pri = ex.Length; Marks.Add(new[] { ex.Index, ex.Length }); for (int i = ex.Index; i < ex.Index + ex.Length; i++) left[i] = '\u0001'; }
        // People and a place stay in the title of an event as macOS does; the place moves out.
        const string stop = @"(?=\s+(?:at|in|on|with|di|dengan|bersama|untuk|for)\s|[\u0001,;.]|\s*$)"; if (day != null) { var pl = Take(@"(?:at|in|di)\s+(?<p>[^\u0001,;]+?)" + stop, m => m.Groups["p"].Value.Trim().Length > 1); if (pl != null) Place = pl.Groups["p"].Value.Trim(); var w = Regex.Match(new string(left), @"(?:^|\s)(?:with|dengan|bersama|sama)\s+(?<p>[^\u0001,;]+?)" + stop, RegexOptions.IgnoreCase); if (w.Success) { With = w.Groups["p"].Value.Trim(); Marks.Add(new[] { w.Groups["p"].Index, w.Groups["p"].Length }); } }
        Title = Regex.Replace(Regex.Replace(new string(left).Replace('\u0001', ' '), @"\s+", " ").Trim(' ', ',', ';', '-'), @"(?:\s|^)(?:on|at|from|pada|di|by)$", "", RegexOptions.IgnoreCase).Trim(' ', ',', ';', '-'); if (Title.Length > 0) Title = char.ToUpper(Title[0]) + Title.Substring(1); Marks.Sort((x, y) => x[0] - y[0]);
    }
    static DateTime Next(DateTime from, int wd, bool same) { int n = (wd - (int)from.DayOfWeek + 7) % 7; return from.AddDays(n == 0 && !same ? 7 : n); }
    public string Say() { if (From == null) return ""; return K.Day(From.Value) + (Timed ? ", " + K.Time(From.Value) : "") + (Repeat > 0 ? ", " + K.Repeats[Repeat].ToLowerInvariant() : ""); }

    // A field that colours what it understood while the user types.
    public static FrameworkElement Field(string hint, Action<Phrase> read, out TextBox box)
    {
        var t = K.Plain("", hint, 14); t.TextWrapping = TextWrapping.Wrap; t.Foreground = Brushes.Transparent; t.AcceptsReturn = false; var show = new TextBlock { FontSize = 14, TextWrapping = TextWrapping.Wrap, IsHitTestVisible = false, Margin = new Thickness(2, 0, 2, 0) }; U.Dyn(show, TextBlock.ForegroundProperty, "Text"); var ask = U.T(hint, 14, false, "Text2"); ask.IsHitTestVisible = false; ask.Margin = new Thickness(2, 0, 0, 0); ask.TextTrimming = TextTrimming.CharacterEllipsis;
        var g = new Grid(); g.Children.Add(ask); g.Children.Add(show); g.Children.Add(t); var b = U.Dyn(new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(8, 7, 8, 7), Margin = new Thickness(0, 0, 0, 10), Child = g }, Border.BackgroundProperty, "Ctl");
        t.TextChanged += (s, e) =>
        {
            var x = t.Text; ask.Visibility = x == "" ? Visibility.Visible : Visibility.Hidden; var p = Of(x, DateTime.Now); show.Inlines.Clear(); int at = 0; foreach (var m in p.Marks) { if (m[0] < at) continue; if (m[0] > at) show.Inlines.Add(new Run(x.Substring(at, m[0] - at))); show.Inlines.Add(new Run(x.Substring(m[0], m[1])) { Foreground = U.B(0xFF453A) }); at = m[0] + m[1]; } if (at < x.Length) show.Inlines.Add(new Run(x.Substring(at))); read(p);
        }; box = t; return b;
    }

    public static void Check()
    {
        var now = new DateTime(2026, 12, 30, 10, 0, 0); Action<string, string, string, string, string> t = (s, title, from, to, place) => { var p = Of(s, now); var f = p.From == null ? "" : p.From.Value.ToString("MM-dd HH:mm"); var e = p.To == null ? "" : p.To.Value.ToString("MM-dd HH:mm"); if (p.Title != title || f != from || to != null && e != to || p.Place != place) { Console.WriteLine("phrase: " + s + " -> [" + p.Title + "] " + f + " " + e + " [" + p.Place + "]"); K.Must(false, "phrase " + s); } };
        t("Lunch with Sari tomorrow at 12:30 at Cafe Kita", "Lunch with Sari", "12-31 12:30", "12-31 13:30", "Cafe Kita"); t("Rapat guru besok jam 9 sampai 11 di Ruang 2", "Rapat guru", "12-31 09:00", "12-31 11:00", "Ruang 2"); t("Dentist on Friday 3pm for 2 hours", "Dentist", "01-01 15:00", "01-01 17:00", ""); t("Bayar listrik setiap bulan", "Bayar listrik", "12-30 00:00", null, "");
        t("Liburan 5-8 Januari di Bali", "Liburan", "01-05 00:00", "01-09 00:00", "Bali"); t("Telepon ibu 2 jam lagi", "Telepon ibu", "12-30 12:00", null, ""); t("Olahraga jam setengah 6 sore", "Olahraga", "12-30 17:30", null, ""); t("Buy 3 books", "Buy 3 books", "", null, ""); t("Baca bab 7", "Baca bab 7", "", null, ""); t("Meeting 4-5pm", "Meeting", "12-30 16:00", "12-30 17:00", ""); t("Ujian lusa pukul 07.30", "Ujian", "01-01 07:30", null, ""); t("Marathon", "Marathon", "", null, ""); t("Kirim laporan minggu depan hari Senin jam 8 pagi", "Kirim laporan", "01-04 08:00", null, ""); t("Party March 12 at 8pm", "Party", "03-12 20:00", null, "");
        var q = Of("Beli susu besok sore #belanja !!", now); K.Must(q.Tags == "belanja" && q.Pri == 2 && q.Title == "Beli susu", "tag and importance"); q = Of("Gym every Monday at 6am remind me 30 minutes before", now); K.Must(q.Repeat == 3 && q.Alert == 30 && q.Title == "Gym" && q.From == new DateTime(2027, 1, 4, 6, 0, 0), "repeat and alert"); K.Must(Of("Lunch with Sari tomorrow", now).With == "Sari", "people");
    }
}
