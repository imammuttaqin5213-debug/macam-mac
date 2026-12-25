// The catalog of Music: charts, songs and albums from Apple's public catalog (30-second previews), full songs that artists
// share for free on Audius, and live radio from Radio Browser. No account and no key; answers are kept on disk for a while.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Dict = System.Collections.Generic.Dictionary<string, object>;

class Disc { public string Id, Name, Artist, Pic; }

static class Hits
{
    class Web : WebClient { public int Wait; protected override WebRequest GetWebRequest(Uri u) { var r = (HttpWebRequest)base.GetWebRequest(u); r.Timeout = r.ReadWriteTimeout = Wait > 0 ? Wait : u.AbsolutePath.EndsWith(".jpg") ? 6000 : 15000; r.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate; r.UserAgent = "MacamMac-Music"; return r; } }
    // The self-check stays off the internet, unless MACAM_LIVE is 1 (pages) or 2 (lists and playing).
    public static bool Off { get { return App.Testing && string.IsNullOrEmpty(Environment.GetEnvironmentVariable("MACAM_LIVE")); } }
    public static readonly string Land = RegionInfo.CurrentRegion.TwoLetterISORegionName.ToLowerInvariant();
    static readonly string dir = App.Testing ? Path.Combine(Path.GetTempPath(), "macam-music-net") : Path.Combine(Store.Dir, "music-net");
    static Hits()
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12; ServicePointManager.DefaultConnectionLimit = 16; System.Threading.ThreadPool.SetMinThreads(24, 24); Directory.CreateDirectory(dir);
        System.Threading.Tasks.Task.Run(() => { foreach (var f in new DirectoryInfo(dir).GetFiles()) if (f.LastWriteTime < DateTime.Now.AddDays(-21)) try { f.Delete(); } catch (IOException) { } });
    }

    // The same picture is on several servers of Audius, and some of them are often down: the next one is asked soon, and a dead one last from then on.
    static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string[]> twins = new System.Collections.Concurrent.ConcurrentDictionary<string, string[]>(); static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> dead = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>();
    static byte[] Load(string url)
    {
        int c = url.IndexOf("/content/"); string[] more; if (c < 0 || !twins.TryGetValue(url.Substring(c, url.LastIndexOf('/') - c), out more)) using (var w = new Web()) return w.DownloadData(url);
        WebException bad = null; foreach (var h in new[] { url.Substring(0, c) }.Concat(more).Distinct().OrderBy(h => dead.ContainsKey(h) ? 1 : 0)) try { using (var w = new Web { Wait = 3000 }) return w.DownloadData(h + url.Substring(c)); } catch (WebException e) { bad = e; if (e.Response == null) dead[h] = true; } throw bad;
    }
    static byte[] Raw(string url, double hours)
    {
        string f; using (var m = System.Security.Cryptography.MD5.Create()) f = Path.Combine(dir, BitConverter.ToString(m.ComputeHash(Encoding.UTF8.GetBytes(url))).Replace("-", ""));
        bool old = File.Exists(f); if (old && File.GetLastWriteTime(f) > DateTime.Now.AddHours(-hours)) return Get(f); if (Off) throw new WebException("offline check");
        byte[] b; try { b = Load(url); } catch (WebException) { if (old) return Get(f); throw; }
        Put(f, x => File.WriteAllBytes(x, b)); return b;
    }
    // Written beside it first: two pages may ask for the same thing. The one that comes too late leaves it.
    static byte[] Get(string f) { lock (dir) return File.ReadAllBytes(f); }
    static void Put(string f, Action<string> write) { var t = f + "." + Guid.NewGuid().ToString("N"); try { write(t); lock (dir) if (File.Exists(f)) File.Replace(t, f, null); else File.Move(t, f); } catch (Exception e) { if (!(e is IOException || e is UnauthorizedAccessException)) throw; try { File.Delete(t); } catch (IOException) { } } }
    static string Text(string url, double hours) { return Encoding.UTF8.GetString(Raw(url, hours)); }
    static Dict Json(string t) { return (Dict)new JavaScriptSerializer { MaxJsonLength = 1 << 26 }.DeserializeObject(t.Trim()); }

    static object At(object o, params string[] path) { foreach (var k in path) { var d = o as Dict; object v; if (d == null || !d.TryGetValue(k, out v)) return null; o = v; } return o; }
    static string S(object o, params string[] path) { var v = At(o, path); return v == null ? "" : Convert.ToString(v, CultureInfo.InvariantCulture); }
    static double N(object o, string k) { var v = At(o, k); return v == null ? 0 : Convert.ToDouble(v, CultureInfo.InvariantCulture); }
    // One entry comes as an object, more of them as a list.
    static IEnumerable<object> Many(object o) { return o == null ? new object[0] : o as object[] ?? new[] { o }; }

    // ---- Reading the answers ----
    public static List<Song> Feed(string json)
    {
        return Many(At(Json(json), "feed", "entry")).Select(e => { var pre = Many(At(e, "link")).FirstOrDefault(l => S(l, "attributes", "rel") == "enclosure"); if (pre == null) return null; var al = Regex.Match(S(e, "im:collection", "link", "attributes", "href"), @"/(\d+)(\?|$)"); var ar = Regex.Match(S(e, "im:artist", "attributes", "href"), @"/(\d+)(\?|$)"); return new Song { File = S(pre, "attributes", "href"), Title = S(e, "im:name", "label"), Artist = S(e, "im:artist", "label"), Album = S(e, "im:collection", "im:name", "label"), Pic = S(Many(At(e, "im:image")).LastOrDefault(), "label"), AlbumId = al.Groups[1].Value, ArtistId = ar.Groups[1].Value, Page = S(e, "id", "label") }; }).Where(s => s != null && s.File != "").ToList();
    }
    public static List<Disc> FeedDiscs(string json) { return Many(At(Json(json), "feed", "entry")).Select(e => new Disc { Id = S(e, "id", "attributes", "im:id"), Name = S(e, "im:name", "label"), Artist = S(e, "im:artist", "label"), Pic = S(Many(At(e, "im:image")).LastOrDefault(), "label") }).Where(d => d.Id != "").ToList(); }
    public static List<Song> Found(string json)
    {
        return Many(At(Json(json), "results")).Where(r => S(r, "wrapperType") == "track" && S(r, "previewUrl") != "").Select(r => new Song { File = S(r, "previewUrl"), Title = S(r, "trackName"), Artist = S(r, "artistName"), Album = S(r, "collectionName"), Secs = N(r, "trackTimeMillis") / 1000, Pic = S(r, "artworkUrl100"), AlbumId = S(r, "collectionId"), ArtistId = S(r, "artistId"), Page = S(r, "trackViewUrl"), Movie = S(r, "kind") == "music-video" }).ToList();
    }
    static List<Disc> FoundDiscs(string json) { return Many(At(Json(json), "results")).Where(r => S(r, "wrapperType") == "collection").Select(r => new Disc { Id = S(r, "collectionId"), Name = S(r, "collectionName"), Artist = S(r, "artistName"), Pic = S(r, "artworkUrl100") }).ToList(); }
    static string Known(object t) { var p = S(t, "artwork", "480x480"); int c = p.IndexOf("/content/"); if (c > 0) twins[p.Substring(c, p.LastIndexOf('/') - c)] = Many(At(t, "artwork", "mirrors")).Select(m => Convert.ToString(m).TrimEnd('/')).Where(m => m.StartsWith("https://")).ToArray(); return p; }
    // Audius: only what may be played in full by everyone.
    public static List<Song> Shared(string json)
    {
        return Many(At(Json(json), "data")).Where(t => !"True".Equals(S(t, "is_stream_gated")) && !"False".Equals(S(t, "is_streamable"))).Select(t => new Song { File = "https://api.audius.co/v1/tracks/" + S(t, "id") + "/stream?app_name=MacamMusic", Title = S(t, "title").Trim(), Artist = S(t, "user", "name").Trim(), Album = S(t, "genre"), Secs = N(t, "duration"), Pic = Known(t), Page = "https://audius.co" + S(t, "permalink"), Free = true }).ToList();
    }
    public static List<Song> Stations(string json)
    {
        var a = new JavaScriptSerializer { MaxJsonLength = 1 << 26 }.DeserializeObject(json) as object[] ?? new object[0]; return a.Where(r => S(r, "url_resolved").StartsWith("http") && !S(r, "url_resolved").EndsWith(".m3u")).Select(r => { var tags = S(r, "tags").Split(',').Select(x => x.Trim()).Where(x => x.Length > 2).Take(2).ToArray(); return new Song { File = S(r, "url_resolved"), Title = S(r, "name").Trim(), Artist = tags.Length > 0 ? CultureInfo.CurrentCulture.TextInfo.ToTitleCase(string.Join(", ", tags)) : S(r, "country"), Album = "Live Radio", Pic = S(r, "favicon").StartsWith("http") ? S(r, "favicon") : "", Page = S(r, "homepage"), Live = true }; }).GroupBy(s => s.Title, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).Where(s => s.Title != "").ToList();
    }

    // ---- Asking. A source is a word and what it is about: top:id, genre:14, find:words, album:1, artist:1, mix:A|B, free:House, radio:jazz ----
    static string Esc(string s) { return Uri.EscapeDataString(s); }
    static string Search(string words, string more) { return "https://itunes.apple.com/search?term=" + Esc(words) + "&country=" + Land + "&media=music" + more; }
    public static List<Song> Songs(string src)
    {
        int c = src.IndexOf(':'); string w = src.Substring(0, c), q = src.Substring(c + 1);
        if (w == "top") return Feed(Text(Chart(q, 100), 6));
        if (w == "genre") { var l = q == "14" ? Feed(Text("https://itunes.apple.com/" + Land + "/rss/topsongs/limit=100/genre=14/json", 6)) : new List<Song>(); return l.Count > 20 ? l : Feed(Text("https://itunes.apple.com/us/rss/topsongs/limit=100/genre=" + q + "/json", 6)); }
        if (w == "find") return Found(Text(Search(q, "&entity=song&limit=100"), 72)); if (w == "movie") return Found(Text(Search(q, "&entity=musicVideo&limit=50"), 72));
        if (w == "album") return Found(Text("https://itunes.apple.com/lookup?entity=song&limit=200&country=" + Land + "&id=" + q, 168)); if (w == "artist") return Found(Text("https://itunes.apple.com/lookup?entity=song&limit=100&country=" + Land + "&id=" + q, 72));
        // The best songs of several artists, one of each in turn.
        if (w == "mix") { var per = q.Split('|').AsParallel().AsOrdered().WithDegreeOfParallelism(4).Select(n => { try { return Found(Text(Search(n, "&entity=song&attribute=artistTerm&limit=12"), 168)); } catch (WebException) { return new List<Song>(); } }).ToList(); if (per.All(l => l.Count == 0)) throw new WebException("no answer"); return Enumerable.Range(0, 12).SelectMany(i => per.Where(l => l.Count > i).Select(l => l[i])).GroupBy(s => s.Title + s.Artist).Select(g => g.First()).ToList(); }
        if (w == "free") return Shared(Text(Trending(q, 100), 6)); if (w == "freefind") return Shared(Text("https://api.audius.co/v1/tracks/search?app_name=MacamMusic&query=" + Esc(q), 24));
        if (w == "radio") return Stations(Text("https://all.api.radio-browser.info/json/stations/search?hidebroken=true&order=clickcount&reverse=true&limit=40&" + q, 24)); throw new ArgumentException(src);
    }
    // Some songs of a list, for the picture on its card. The catalog answers about twenty searches a minute, fewer than
    // there are cards: lists that need a search have their covers in MusicArt.cs.
    public static List<Song> Faces(string src)
    {
        string[] a; if (Art.Of.TryGetValue(src, out a)) return a.Select(p => new Song { File = "http", Pic = "https://is1-ssl.mzstatic.com/image/thumb/" + p + "/100x100bb.jpg" }).ToList();
        // A dozen is enough, and comes much sooner than the whole list.
        try { return src.StartsWith("free:") ? Shared(Text(Trending(src.Substring(5), 12), 6)) : src.StartsWith("top:") ? Feed(Text(Chart(src.Substring(4), 12), 6)) : Songs(src); } catch (WebException) { return new List<Song>(); }
    }
    // Apple has no chart of songs for Korea: the K-Pop chart instead.
    static string Chart(string cc, int n) { return "https://itunes.apple.com/" + (cc == "kr" ? "us" : cc) + "/rss/topsongs/limit=" + n + (cc == "kr" ? "/genre=51" : "") + "/json"; }
    static string Trending(string genre, int n) { return "https://api.audius.co/v1/tracks/trending?app_name=MacamMusic&limit=" + n + "&time=week" + (genre == "" ? "" : "&genre=" + Esc(genre)); }
    // The finished picture of a card stays on disk: it's there at once the next time, and a new one is made behind it when it's old.
    static string Kept_(string src) { using (var m = System.Security.Cryptography.MD5.Create()) return Path.Combine(dir, "card-" + BitConverter.ToString(m.ComputeHash(Encoding.UTF8.GetBytes(src))).Replace("-", "")); }
    public static bool Has(string src) { return File.Exists(Kept_(src)); }
    public static bool Old(string src) { return File.GetLastWriteTime(Kept_(src)) < DateTime.Now.AddHours(-12); }
    public static System.Windows.Media.Imaging.BitmapSource Kept(string src)
    {
        if (!Has(src)) return null; try { return Decode(Get(Kept_(src)), 440); } catch (Exception e) { if (e is IOException || e is NotSupportedException || e is FileFormatException) return null; throw; }
    }
    public static void Keep(string src, System.Windows.Media.Imaging.BitmapSource i)
    {
        var j = new System.Windows.Media.Imaging.JpegBitmapEncoder { QualityLevel = 90 }; j.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(i)); Put(Kept_(src), x => { using (var o = File.Create(x)) j.Save(o); });
    }
    // What has no picture of its own gets one of its kind, in the color of the kind: words to look for, color, where the pictures are.
    static readonly string[][] looks = {
        new[] { "quran|qur'an|islam|sholawat|salawat|religi|muslim|murottal|nasyid|dakwah", "1E8F5A", "Religi & Sholawat" }, new[] { "dangdut|koplo|campursari|jawa|sunda", "D9772B", "Dangdut" }, new[] { "news|talk|berita|sport|information|politic", "55606E", "Classic Rock" }, new[] { "christmas|natal|holiday|xmas", "Holiday" }, new[] { "k-?pop|korea", "K-Pop" }, new[] { "j-?pop|j-?rock|japan", "J-Pop" }, new[] { "anime", "Anime" },
        new[] { "lo-?fi|chill|ambient|sleep|relax|calm|piano", "Wellbeing" }, new[] { "metal", "Metal" }, new[] { "jazz|swing|bossa", "Jazz" }, new[] { "blues", "Blues" }, new[] { "classical|klasik|baroque|opera|symphon", "Classical" }, new[] { "reggae|\\bska\\b", "Reggae" }, new[] { "hip.?hop|\\brap\\b|trap", "Hip-Hop" }, new[] { "r&b|soul|funk", "R&B" }, new[] { "country", "Country" }, new[] { "latin|salsa|reggaeton|spanish|mexic", "Latin" }, new[] { "brazil|samba", "Brazilian" },
        new[] { "dance|house|trance|club|disco|dugem", "Dance" }, new[] { "electro|techno|dubstep|edm|synth", "Electronic" }, new[] { "alternative|indie", "Alternative" }, new[] { "rock|punk|80s|1980s", "Rock" }, new[] { "gospel|christian|worship", "Gospel" }, new[] { "kids|children|anak", "Kids" }, new[] { "soundtrack|movie|film", "Soundtracks" }, new[] { "acoustic|folk", "Singer/Songwriter" }, new[] { "indonesia|jakarta|bandung|jogja|surabaya|radio ri\\b|\\brri\\b", "Indonesia" }, new[] { "world|tradition|ethnic", "World" }, new[] { "pop", "Pop" }, new[] { "", "Hits" } };
    static string[] Look(Song s) { var t = s.Artist + " " + s.Album + " " + s.Title; return looks.First(l => Regex.IsMatch(t, l[0], RegexOptions.IgnoreCase)); }
    // The address of the picture and its color.
    public static KeyValuePair<string, uint> Kin(Song s)
    {
        var l = Look(s); int h = 0; foreach (var c in s.Title + s.Artist) h = (h * 31 + c) & 0xFFFFFF; List<string> p; uint rgb;
        if (l.Length == 3) { rgb = Convert.ToUInt32(l[1], 16); p = Faces(Lists.First(x => x[1] == l[2])[3]).Select(x => x.Pic).ToList(); } else { var k = Kinds.First(x => x[0] == l[1]); rgb = Convert.ToUInt32(k[1], 16); p = Discs(k[2]).Select(x => x.Pic).ToList(); }
        p = p.Where(x => x != "").Distinct().ToList(); return new KeyValuePair<string, uint>(p.Count == 0 ? "" : p[h % p.Count], rgb);
    }
    // The cards have threads of their own, so that a page's songs never wait for them. The newest cards go first.
    static System.Collections.Concurrent.BlockingCollection<Action> cards;
    public static void Card(Action a)
    {
        if (cards == null) { cards = new System.Collections.Concurrent.BlockingCollection<Action>(new System.Collections.Concurrent.ConcurrentStack<Action>()); for (int i = 0; i < 6; i++) new System.Threading.Thread(() => { foreach (var x in cards.GetConsumingEnumerable()) try { x(); } catch (Exception e) { App.Log(e); } }) { IsBackground = true, Priority = System.Threading.ThreadPriority.BelowNormal }.Start(); } cards.Add(a);
    }
    public static List<Disc> Discs(string src)
    {
        int c = src.IndexOf(':'); string w = src.Substring(0, c), q = src.Substring(c + 1);
        if (w == "top") return FeedDiscs(Text("https://itunes.apple.com/" + q + "/rss/topalbums/limit=50/json", 6)); if (w == "genre") return FeedDiscs(Text("https://itunes.apple.com/us/rss/topalbums/limit=40/genre=" + q + "/json", 6));
        return FoundDiscs(Text(w == "artist" ? "https://itunes.apple.com/lookup?entity=album&limit=60&country=" + Land + "&id=" + q : Search(q, "&entity=album&limit=30"), 72));
    }
    // A picture of about this many pixels.
    public static string Sized(string pic, int n) { return Regex.Replace(Regex.Replace(pic, @"/\d+x\d+bb\.(png|jpg)$", "/" + n + "x" + n + "bb.jpg"), @"/480x480\.jpg$", n <= 150 ? "/150x150.jpg" : "/480x480.jpg"); }
    public static System.Windows.Media.Imaging.BitmapSource Picture(string pic, int n)
    {
        var b = Raw(Sized(pic, n), 24 * 20);
        // The tiny icon of a website is no cover.
        if (!pic.Contains("mzstatic.com") && System.Windows.Media.Imaging.BitmapDecoder.Create(new MemoryStream(b), System.Windows.Media.Imaging.BitmapCreateOptions.DelayCreation, System.Windows.Media.Imaging.BitmapCacheOption.None).Frames.Max(f => f.PixelWidth) < 48) throw new NotSupportedException("small picture"); return Decode(b, n);
    }
    static System.Windows.Media.Imaging.BitmapSource Decode(byte[] b, int n)
    {
        var i = new System.Windows.Media.Imaging.BitmapImage(); i.BeginInit(); i.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; i.CreateOptions = System.Windows.Media.Imaging.BitmapCreateOptions.IgnoreColorProfile; /* Reading the profile waits for another thread of the pool: with a page full of covers they all wait for each other. */ i.DecodePixelWidth = n; i.StreamSource = new MemoryStream(b); i.EndInit(); i.Freeze(); return i;
    }

    // ---- What there is to choose: group, name, about, source ----
    public static readonly string[][] Lists = {
        L("Indonesia", "Top 100: Indonesia", "The most popular songs in Indonesia, updated every day", "top:id"),
        L("Indonesia", "Pop Indonesia", "The voices everyone sings along to", "mix:Tulus|Raisa|Mahalini|Bernadya|Lyodra|Tiara Andini|Juicy Luicy|Afgan|Rizky Febian|Ziva Magnolya|Nadin Amizah|Andmesh"),
        L("Indonesia", "Lagu Galau", "Songs for a rainy evening", "mix:Bernadya|Mahalini|Judika|Andmesh|Nadin Amizah|Armada|Geisha|Last Child|Fabio Asher|Ghea Indrawari"),
        L("Indonesia", "Indie Indonesia", "Independent and made here", "mix:Hindia|.Feast|Payung Teduh|Fourtwnty|Banda Neira|Efek Rumah Kaca|Sal Priadi|Pamungkas|Reality Club|Danilla|The Panturas|Barasuara"),
        L("Indonesia", "Indonesia 2000s", "The songs of the 2000s", "mix:Peterpan|Sheila On 7|Padi|Ungu|Dewa 19|Nidji|Letto|Samsons|Ada Band|Kerispatih|D'Masiv|ST 12"),
        L("Indonesia", "Indonesia 90s", "Evergreen songs from the 90s", "mix:Dewa 19|Kla Project|Slank|GIGI|Java Jive|Kahitna|Chrisye|Nike Ardilla|Base Jam|Katon Bagaskara"),
        L("Indonesia", "Rock Indonesia", "Loud and local", "mix:Slank|Superman Is Dead|God Bless|Jamrud|Boomerang|Seringai|Burgerkill|Pas Band|J-Rocks|Netral"),
        L("Indonesia", "Dangdut", "Everybody sways", "mix:Rhoma Irama|Elvy Sukaesih|Inul Daratista|Via Vallen|Nella Kharisma|Ayu Ting Ting|Cita Citata|Lesti|Siti Badriah|Zaskia Gotik"),
        L("Indonesia", "Koplo & Campursari", "From the stage to your ears", "mix:Denny Caknan|Happy Asmara|Didi Kempot|Guyon Waton|NDX A.K.A.|Yeni Inka|Ndarboy Genk|Via Vallen|Gilga Sahid|Lavora"),
        L("Indonesia", "Religi & Sholawat", "For a calm heart", "mix:Maher Zain|Opick|Bimbo|Sabyan|Hadad Alwi|Wali|Haddad Alwi|Raihan|Sami Yusuf|Gita Gutawa"),
        L("Indonesia", "Lagu Anak", "For the little ones", "mix:Sherina|Tasya|Joshua Suherman|Trio Kwek Kwek|Super Simple Songs|Pinkfong|Lagu Anak Indonesia"),
        L("Indonesia", "Legenda Indonesia", "The greats", "mix:Iwan Fals|Chrisye|Ebiet G. Ade|Koes Plus|Broery Marantika|Titiek Puspa|Vina Panduwinata|Ruth Sahanaya|Franky Sahilatua|Leo Kristi"),
        L("Moods", "Chill", "Slow down for a while", "mix:Khalid|LANY|HONNE|Rex Orange County|Lauv|Joji|Daniel Caesar|keshi|Jeremy Zucker|Clairo"),
        L("Moods", "Pure Focus", "Piano and calm for work", "mix:Ludovico Einaudi|Yiruma|Nils Frahm|\u00D3lafur Arnalds|Max Richter|Brian Eno|Hania Rani|Joe Hisaishi"),
        L("Moods", "Lo-Fi Beats", "Beats to study to", "find:lofi study beats"), L("Moods", "Sleep", "Soft sounds for the night", "find:sleep music calm"), L("Moods", "Rain & Nature", "Rain, sea and forest", "find:rain sounds"),
        L("Moods", "Pure Motivation", "Energy for a workout", "mix:Imagine Dragons|Eminem|The Score|Skillet|Linkin Park|David Guetta|Black Eyed Peas|Survivor|Fort Minor"),
        L("Moods", "Party", "Turn it up", "mix:Bruno Mars|Rihanna|Pitbull|Dua Lipa|Calvin Harris|Lady Gaga|Usher|Black Eyed Peas|Kesha|LMFAO"),
        L("Moods", "Love Songs", "For the two of you", "mix:Ed Sheeran|John Legend|Westlife|Air Supply|Christina Perri|Shane Filan|Celine Dion|Boyzone|Michael Bubl\u00E9|Stephen Sanchez"),
        L("Moods", "Acoustic", "Voice and guitar", "mix:Jack Johnson|Ed Sheeran|Passenger|James Bay|Jason Mraz|Boyce Avenue|Vance Joy|Damien Rice|Kodaline"),
        L("Moods", "Coffee Shop", "A warm corner", "mix:Norah Jones|Laufey|Jamie Cullum|Corinne Bailey Rae|Lake Street Dive|Madeleine Peyroux|Diana Krall|Mocca"),
        L("Moods", "Road Trip", "Windows down", "mix:Coldplay|Maroon 5|OneRepublic|Train|The Killers|Hozier|Bon Jovi|Journey|Oasis|Snow Patrol"),
        L("Decades", "80s Hits", "The 80s", "mix:Michael Jackson|Madonna|a-ha|Queen|Toto|Duran Duran|Wham!|Cyndi Lauper|The Police|Eurythmics"), L("Decades", "90s Hits", "The 90s", "mix:Backstreet Boys|Oasis|Nirvana|Spice Girls|Mariah Carey|Boyz II Men|TLC|Radiohead|The Cranberries|Roxette"),
        L("Decades", "2000s Hits", "The 2000s", "mix:Linkin Park|Avril Lavigne|Beyonc\u00E9|Coldplay|Green Day|Simple Plan|Black Eyed Peas|Nelly Furtado|Usher|Evanescence"), L("Decades", "2010s Hits", "The 2010s", "mix:Adele|Bruno Mars|Katy Perry|One Direction|Taylor Swift|Maroon 5|The Chainsmokers|Justin Bieber|Ariana Grande|Shawn Mendes"),
        L("Decades", "Classic Rock", "The songs that built rock", "mix:Queen|Led Zeppelin|The Beatles|Pink Floyd|Eagles|Guns N' Roses|AC/DC|The Rolling Stones|Deep Purple|Scorpions"),
        L("Full songs", "Trending on Audius", "Full songs, shared for free by their artists", "free:"), L("Full songs", "Electronic", "Full songs", "free:Electronic"), L("Full songs", "Hip-Hop/Rap", "Full songs", "free:Hip-Hop/Rap"), L("Full songs", "House", "Full songs", "free:House"), L("Full songs", "Lo-Fi", "Full songs", "free:Lo-Fi"), L("Full songs", "Pop", "Full songs", "free:Pop"), L("Full songs", "Rock", "Full songs", "free:Rock"), L("Full songs", "R&B/Soul", "Full songs", "free:R&B/Soul"), L("Full songs", "Ambient", "Full songs", "free:Ambient"), L("Full songs", "Jazz", "Full songs", "free:Jazz"), L("Full songs", "Acoustic", "Full songs", "free:Acoustic"), L("Full songs", "Classical", "Full songs", "free:Classical"), L("Full songs", "Techno", "Full songs", "free:Techno"), L("Full songs", "Trap", "Full songs", "free:Trap"), L("Full songs", "World", "Full songs", "free:World"), L("Full songs", "Metal", "Full songs", "free:Metal"),
        C("USA", "us"), C("United Kingdom", "gb"), C("South Korea", "kr"), C("Japan", "jp"), C("Malaysia", "my"), C("Singapore", "sg"), C("Thailand", "th"), C("Philippines", "ph"), C("Vietnam", "vn"), C("India", "in"), C("Saudi Arabia", "sa"), C("Egypt", "eg"), C("T\u00FCrkiye", "tr"), C("France", "fr"), C("Germany", "de"), C("Italy", "it"), C("Spain", "es"), C("Netherlands", "nl"), C("Brazil", "br"), C("Mexico", "mx"), C("Nigeria", "ng"), C("South Africa", "za"), C("Australia", "au"), C("Canada", "ca"),
    };
    static string[] L(string g, string n, string about, string src) { return new[] { g, n, about, src }; }
    static string[] C(string n, string cc) { return L("Around the world", "Top 100: " + n, cc == "kr" ? "The most popular K-Pop songs" : "The most popular songs in " + n, "top:" + cc); }
    // The tiles of Search: name, color, chart, and the matching kind of free songs ("-" when there is none).
    public static readonly string[][] Kinds = {
        K_("Hits", "E2B203", "top:us", ""), K_("Alternative", "C5BE03", "genre:20", "Alternative"), K_("Pop", "F65C8B", "genre:14", "Pop"), K_("Hip-Hop", "6A8CEB", "genre:18", "Hip-Hop/Rap"), K_("Indonesia", "E5203B", "top:id", "-"), K_("Country", "DC8717", "genre:6", "Country"), K_("Dance", "3FBF83", "genre:17", "House"), K_("Rock", "EE5B32", "genre:21", "Rock"), K_("Latin", "F3358F", "genre:12", "Latin"), K_("R&B", "9673DF", "genre:15", "R&B/Soul"),
        K_("K-Pop", "F0609A", "genre:51", "-"), K_("J-Pop", "E8486F", "genre:27", "-"), K_("Electronic", "17B0A7", "genre:7", "Electronic"), K_("Metal", "D8402F", "genre:1153", "Metal"), K_("Jazz", "4A7FC1", "genre:11", "Jazz"), K_("Classical", "8E6BB5", "genre:5", "Classical"), K_("Soundtracks", "55606E", "genre:16", "Soundtrack"), K_("Singer/Songwriter", "C98A2B", "genre:10", "Acoustic"), K_("Reggae", "5AA02C", "genre:24", "Reggae"), K_("World", "2F9E6E", "genre:19", "World"),
        K_("Blues", "3D62A8", "genre:2", "Blues"), K_("Kids", "F2A413", "genre:4", "Kids"), K_("Anime", "B65CC9", "genre:29", "-"), K_("Holiday", "C62F2F", "genre:8", "-"), K_("Easy Listening", "7FA83A", "genre:25", "-"), K_("Wellbeing", "1DB9A5", "genre:13", "Ambient"), K_("Gospel", "D99A3D", "genre:22", "-"), K_("Brazilian", "3AAE4F", "genre:1122", "-") };
    static string[] K_(string n, string color, string src, string free) { return new[] { n, color, src, free }; }
}

// Plays a file or an address, and shows it to Windows: the media keys, the lock screen and the Now Playing widget of the dock.
class Deck
{
    readonly Windows.Media.Playback.MediaPlayer p = new Windows.Media.Playback.MediaPlayer(); readonly Windows.Media.SystemMediaTransportControls c; double told = -9; int turn; public Tube Far;   // Where the sound comes from when YouTube Music plays the song.
    public event Action Ended = delegate { }, Failed = delegate { }, Toggled = delegate { }; public event Action<int> Skipped = delegate { };
    public Deck(System.Windows.Threading.Dispatcher d)
    {
        Action<Action> ui = a => d.BeginInvoke(a); p.AudioCategory = Windows.Media.Playback.MediaPlayerAudioCategory.Media; p.MediaEnded += (s, e) => { int t = turn; ui(() => { if (t == turn) Ended(); }); }; p.MediaFailed += (s, e) => { int t = turn; ui(() => { if (t == turn) Failed(); }); };
        p.CommandManager.IsEnabled = false; c = p.SystemMediaTransportControls; if (App.Testing) { c.IsEnabled = false; return; } c.IsEnabled = c.IsPlayEnabled = c.IsPauseEnabled = c.IsNextEnabled = c.IsPreviousEnabled = true;
        c.ButtonPressed += (s, e) => { var b = e.Button; ui(() => { if (b == Windows.Media.SystemMediaTransportControlsButton.Next) Skipped(1); else if (b == Windows.Media.SystemMediaTransportControlsButton.Previous) Skipped(-1); else Toggled(); }); };
    }
    double loud = 1; public double Volume { get { return loud; } set { loud = p.Volume = Math.Max(0, Math.Min(1, value)); if (Far != null) Far.Volume(loud); } }
    public double Length { get { if (Far != null) return Far.Length; var s = p.PlaybackSession.NaturalDuration.TotalSeconds; return s > 1e6 ? 0 : s; } }   // 0 for live radio.
    public double Position { get { return Far != null ? Far.Position : p.PlaybackSession.Position.TotalSeconds; } set { if (Far != null) Far.Seek(Math.Max(0, value)); else p.PlaybackSession.Position = TimeSpan.FromSeconds(Math.Max(0, value)); told = -9; } }
    public bool Loading { get { if (Far != null) return Far.Busy; var s = p.PlaybackSession.PlaybackState; return s == Windows.Media.Playback.MediaPlaybackState.Opening || s == Windows.Media.Playback.MediaPlaybackState.Buffering; } }
    public void Open(Song s, Func<byte[]> cover, Tube far = null)
    {
        if (Far != null && far == null) Far.Drop(); Far = far; if (far != null) { p.Pause(); p.Source = null; far.Song(s.Title, s.Artist, s.Secs); far.Volume(loud); } else p.Source = s.Online ? Windows.Media.Core.MediaSource.CreateFromUri(new Uri(s.File)) : Windows.Media.Core.MediaSource.CreateFromStorageFile(Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(s.File))); Show(s, cover);
    }
    public void Show(Song s, Func<byte[]> cover)
    {
        int t = ++turn; told = -9; if (App.Testing) return;
        Action<byte[]> show = b => { var u = c.DisplayUpdater; u.Type = Windows.Media.MediaPlaybackType.Music; u.MusicProperties.Title = s.Title; u.MusicProperties.Artist = s.Artist; u.MusicProperties.AlbumTitle = s.Album; u.Thumbnail = b == null ? null : Windows.Storage.Streams.RandomAccessStreamReference.CreateFromStream(Mem(b)); u.Update(); };
        show(null); U.Async(cover, b => { if (t == turn && b != null) show(b); }, e => { });
    }
    static Windows.Storage.Streams.InMemoryRandomAccessStream Mem(byte[] b) { var m = new Windows.Storage.Streams.InMemoryRandomAccessStream(); var w = new Windows.Storage.Streams.DataWriter(m); w.WriteBytes(b); var op = w.StoreAsync(); while (op.Status == Windows.Foundation.AsyncStatus.Started) System.Threading.Thread.Sleep(1); w.DetachStream(); m.Seek(0); return m; }
    public void State(bool playing) { State(playing ? Windows.Media.MediaPlaybackStatus.Playing : Windows.Media.MediaPlaybackStatus.Paused); }
    void State(Windows.Media.MediaPlaybackStatus s) { if (!App.Testing) c.PlaybackStatus = s; }
    public void Play() { if (Far != null) Far.Play(); else p.Play(); State(Windows.Media.MediaPlaybackStatus.Playing); told = -9; }
    public void Pause() { if (Far != null) Far.Pause(); else p.Pause(); State(Windows.Media.MediaPlaybackStatus.Paused); told = -9; }
    public void Stop() { if (Far != null) Far.Drop(); Far = null; p.Pause(); p.PlaybackSession.Position = TimeSpan.Zero; State(Windows.Media.MediaPlaybackStatus.Stopped); }
    // Tells Windows where the song is, now and then; it counts on by itself in between.
    public void Tell() { double now = Position; if (App.Testing || Math.Abs(now - told) < 5) return; told = now; c.UpdateTimelineProperties(new Windows.Media.SystemMediaTransportControlsTimelineProperties { StartTime = TimeSpan.Zero, MinSeekTime = TimeSpan.Zero, Position = TimeSpan.FromSeconds(now), MaxSeekTime = TimeSpan.FromSeconds(Length), EndTime = TimeSpan.FromSeconds(Length) }); }
}
