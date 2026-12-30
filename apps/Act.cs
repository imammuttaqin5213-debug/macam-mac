// What Siri and Shortcuts can do on this PC. A step is a small object like {"do":"volume","level":40}.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Step = System.Collections.Generic.Dictionary<string, object>;

static class Act
{
    public class Kind { public string Name, Title, Use; public int Sign; public uint Color; }
    // Use: the fields the model may fill in.
    public static readonly Kind[] Kinds = {
        K_("open", "Open App", "\"what\": app name from the list, a web address, or one of the folders downloads/documents/pictures/music/videos/desktop", 0xE8A7, U.Blue), K_("quit", "Quit App", "\"what\": app name", 0xE711, U.Gray),
        K_("volume", "Set Volume", "\"level\": 0-100", 0xE767, U.Pink), K_("mute", "Mute", "\"on\": true/false", 0xE74F, U.Pink), K_("brightness", "Set Brightness", "\"level\": 0-100", 0xE706, U.Blue),
        K_("appearance", "Set Appearance", "\"mode\": \"dark\", \"light\" or \"toggle\"", 0xE793, U.Dark), K_("focus", "Set Focus", "\"on\": true/false (Do Not Disturb)", 0xE708, U.Indigo), K_("wifi", "Set Wi-Fi", "\"on\": true/false", 0xE701, U.Blue), K_("bluetooth", "Set Bluetooth", "\"on\": true/false", 0xE702, U.Blue),
        K_("music", "Play Music", "\"what\": \"play\", \"pause\", \"next\", \"previous\", or the title and artist of a song to play", 0xE8D6, U.Red), K_("timer", "Start Timer", "\"minutes\": number (may be a fraction), \"label\"", 0xE916, U.Orange),
        K_("reminder", "Add Reminder", "\"title\", \"at\": \"yyyy-MM-ddTHH:mm:ss\" or \"\"", 0xE8FD, U.Orange), K_("note", "Create Note", "\"text\" (first line is the title); \"append\": title of a note to add the text to, or \"\"", 0xE70B, 0xF5B800), K_("event", "Add Event", "\"title\", \"from\" and \"to\": \"yyyy-MM-ddTHH:mm:ss\", \"place\"", 0xE787, U.Red),
        K_("agenda", "Show Calendar", "\"day\": \"yyyy-MM-dd\", \"days\": number; shows events and free time, only on the PC", 0xE787, U.Red), K_("find", "Find Files", "\"text\": words of the name, \"kind\": \"any\", \"photo\", \"document\", \"folder\" or \"note\"", 0xE721, U.Blue),
        K_("notify", "Show Notification", "\"title\", \"text\"", 0xEA8F, U.Red), K_("wait", "Wait", "\"seconds\"", 0xE823, U.Gray), K_("say", "Speak Text", "\"text\"", 0xE767, U.Teal), K_("copy", "Copy to Clipboard", "\"text\"", 0xE8C8, U.Gray), K_("ask", "Ask Siri", "\"text\": a question; its answer becomes {result}", 0xE99A, U.Purple),
        K_("screenshot", "Take Screenshot", "no fields; its file becomes {file}", 0xE722, U.Gray), K_("rename", "Rename File", "\"file\": \"{file}\", \"name\": new name without extension; {date} and {time} are filled in", 0xE8AC, U.Blue), K_("move", "Move File", "\"file\": \"{file}\", \"to\": folder name or path", 0xE8DE, U.Blue), K_("resize", "Resize Image", "\"file\": \"{file}\", \"width\": pixels", 0xE740, U.Purple),
        K_("wallpaper", "Set Wallpaper", "\"file\": path of a picture", 0xE8B9, U.Cyan), K_("lock", "Lock Screen", "no fields", 0xE72E, U.Dark), K_("sleep", "Sleep", "no fields", 0xE708, U.Dark), K_("web", "Search the Web", "\"text\": search words; \"images\": true for pictures", 0xE774, U.Blue),
        // Only for shortcuts: Siri itself never throws files away.
        K_("latest", "Get Latest File", "\"in\": folder name or path (\"screenshots\" for screenshots), \"kind\": \"any\", \"photo\" or \"video\"; the newest file there becomes {file}", 0xE8A5, U.Blue), K_("trash", "Move to Trash", "\"file\": \"{file}\"; it can be put back from the Trash", 0xE74D, U.Gray), K_("convert", "Convert Image", "\"file\": \"{file}\", \"to\": \"jpg\", \"png\", \"tiff\" or \"bmp\"; the copy becomes {file}", 0xE8B9, U.Purple), K_("gif", "Make GIF", "\"file\": \"{file}\" (a video), \"seconds\": at most 30; the GIF becomes {file}", 0xE714, U.Purple), K_("read", "Get Text from Image", "\"file\": \"{file}\"; its words become {result}", 0xE8D2, U.Orange) };
    static readonly string[] Late = { "latest", "trash", "convert", "gif", "read" };
    static Kind K_(string n, string t, string u, int s, uint c) { return new Kind { Name = n, Title = t, Use = u, Sign = s, Color = c }; }
    public static Kind Of(Step s) { var n = Ai.S(s, "do"); return Kinds.FirstOrDefault(k => k.Name == n); }
    // For the model: the steps, and the names of the apps.
    public static string Help(bool all = false) { return "Steps (JSON objects with \"do\"):\n" + string.Join("\n", Kinds.Where(k => all || !Late.Contains(k.Name)).Select(k => "- " + k.Name + ": " + k.Use)) + "\nInstalled apps: " + string.Join(", ", Apps().Keys.OrderBy(x => x).Take(220)); }

    static Dictionary<string, string> names;   // Name of an app and what starts it.
    static Dictionary<string, string> Apps()
    {
        if (names != null) return names; var d = new Dictionary<string, string>(StringComparer.CurrentCultureIgnoreCase); if (!App.Testing) foreach (var a in Win.Apps()) if (!Regex.IsMatch(a.Value, "uninstall|readme|license|website", RegexOptions.IgnoreCase)) d[a.Value] = "shell:AppsFolder\\" + a.Key;
        foreach (var f in Directory.GetFiles(App.Dir, "*.exe")) d[Path.GetFileNameWithoutExtension(f)] = f; return names = d;   // Our own app wins over one of the same name.
    }
    static string FindApp(string what)
    {
        var a = Apps(); string f; if (a.TryGetValue(what, out f)) return f; var k = a.Keys.Where(x => x.IndexOf(what, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderBy(x => x.Length).FirstOrDefault(); return k == null ? null : a[k];
    }
    static readonly Dictionary<string, Environment.SpecialFolder> Places = new Dictionary<string, Environment.SpecialFolder>(StringComparer.OrdinalIgnoreCase) { { "documents", Environment.SpecialFolder.MyDocuments }, { "pictures", Environment.SpecialFolder.MyPictures }, { "music", Environment.SpecialFolder.MyMusic }, { "videos", Environment.SpecialFolder.MyVideos }, { "movies", Environment.SpecialFolder.MyVideos }, { "desktop", Environment.SpecialFolder.DesktopDirectory } };
    public static string Folder(string s)
    {
        Environment.SpecialFolder f; s = (s ?? "").Trim(); if (s.Equals("downloads", StringComparison.OrdinalIgnoreCase)) return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        if (Places.TryGetValue(s, out f)) return Environment.GetFolderPath(f); if (s == "" || s.IndexOfAny(Path.GetInvalidPathChars()) >= 0) return null; return Path.IsPathRooted(s) ? s : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), s);
    }

    // What a step does, as one line of a list.
    public static string Say(Step s)
    {
        Func<string, string> t = k => Ai.S(s, k); bool on = Ai.B(s, "on", true); var q = "“" + (t("text").Length > 60 ? t("text").Substring(0, 60) + "…" : t("text")) + "”"; switch (t("do"))
        {
            case "open": return "Open " + t("what"); case "quit": return "Quit " + t("what"); case "volume": return "Set the volume to " + t("level") + "%"; case "mute": return on ? "Mute the sound" : "Turn the sound on"; case "brightness": return "Set the brightness to " + t("level") + "%";
            case "appearance": return t("mode") == "toggle" ? "Switch between light and dark" : "Turn on " + t("mode") + " mode"; case "focus": return (on ? "Turn on" : "Turn off") + " Do Not Disturb"; case "wifi": return (on ? "Turn on" : "Turn off") + " Wi‑Fi"; case "bluetooth": return (on ? "Turn on" : "Turn off") + " Bluetooth";
            case "music": { var w = t("what"); return w == "play" ? "Play music" : w == "pause" ? "Pause music" : w == "next" ? "Play the next song" : w == "previous" ? "Play the previous song" : "Play " + w; }
            case "timer": return "Start a timer for " + Span(Ai.N(s, "minutes", 1)) + (t("label") == "" ? "" : " (" + t("label") + ")"); case "reminder": return "Remind you: " + t("title") + When(t("at")); case "note": return t("append") == "" ? "Write a note " + q : "Add " + q + " to the note “" + t("append") + "”"; case "event": return "Add “" + t("title") + "” to Calendar" + When(t("from"));
            case "agenda": return "Show your calendar"; case "find": return "Find " + (t("text") == "" ? "files" : "“" + t("text") + "”"); case "notify": return "Show the notification “" + (t("title") == "" ? t("text") : t("title")) + "”"; case "wait": return "Wait " + t("seconds") + " seconds"; case "say": return "Speak " + q; case "copy": return "Copy " + q; case "ask": return "Ask Siri " + q;
            case "latest": return "Get the latest " + (t("kind") == "photo" ? "picture" : t("kind") == "video" ? "video" : "file") + " in " + t("in"); case "trash": return "Move the file to the Trash"; case "convert": return "Convert the picture to " + t("to").ToUpperInvariant(); case "gif": return "Turn the video into a GIF"; case "read": return "Get the text from the picture";
            case "screenshot": return "Take a screenshot"; case "rename": return "Rename the file to “" + t("name") + "”"; case "move": return "Move the file to " + t("to"); case "resize": return "Resize the picture to " + t("width") + " pixels wide"; case "wallpaper": return "Change the wallpaper"; case "lock": return "Lock the screen"; case "sleep": return "Put the PC to sleep"; case "web": return "Search the web for " + q;
        }
        return "Unknown step";
    }
    static string When(string at) { var d = Date(at); return d == null ? "" : ", " + K.Day(d.Value) + (d.Value.TimeOfDay == TimeSpan.Zero ? "" : " " + K.Time(d.Value)); }
    static string Span(double min) { return min < 1 ? Math.Round(min * 60) + " seconds" : min == 1 ? "1 minute" : min.ToString("0.##") + " minutes"; }
    public static DateTime? Date(string s) { DateTime d; return DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out d) ? d : (DateTime?)null; }

    // What steps hand on to the ones after them. Cards: files, notes and events that Siri shows; they stay on this PC.
    public class Run_ { public string File = "", Result = ""; public readonly List<Card> Cards = new List<Card>(); public Func<bool> Stop = () => false; }
    public class Card { public string Title, Sub, Open; public int Sign; }
    static string Fill(string s, Run_ r) { return (s ?? "").Replace("{file}", r.File).Replace("{result}", r.Result).Replace("{date}", DateTime.Now.ToString("yyyy-MM-dd")).Replace("{time}", DateTime.Now.ToString("HH.mm")); }

    // One after the other, on a background thread; the first one that can't be done ends the row.
    public static void All(IEnumerable<Step> steps, Run_ r) { foreach (var s in steps) { if (r.Stop()) return; One(s, r); } }
    public static void One(Step s, Run_ r)
    {
        Func<string, string> t = k => Fill(Ai.S(s, k), r); bool on = Ai.B(s, "on", true); var what = t("what"); switch (t("do"))
        {
            case "open": Open(what); break;
            case "quit": Quit(what); break;
            case "volume": Snd.Mute(0, false); Snd.Set(0, Math.Max(0, Math.Min(100, Ai.N(s, "level"))) / 100); break;
            case "mute": Snd.Mute(0, on); break;
            case "brightness": { int v = (int)Math.Max(0, Math.Min(100, Ai.N(s, "level"))); if (Power.Read(Power.Bright, Power.OnAc) < 0) throw new InvalidOperationException("This screen's brightness can't be changed."); Power.Write(Power.Bright, Power.OnAc, v); break; }
            case "appearance": { const string p = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"; int v = t("mode") == "toggle" ? 1 - Reg.Int(p, "AppsUseLightTheme", 0) : t("mode") == "light" ? 1 : 0; Reg.Set(p, "AppsUseLightTheme", v); Reg.Set(p, "SystemUsesLightTheme", v); Win.Changed("ImmersiveColorSet"); break; }
            case "focus": Snd.Focus = on; break;
            case "wifi": RadioSwitch.Set(Windows.Devices.Radios.RadioKind.WiFi, on); break;
            case "bluetooth": RadioSwitch.Set(Windows.Devices.Radios.RadioKind.Bluetooth, on); break;
            case "music": Music(what); break;
            case "timer": { double sec = Math.Max(1, Ai.N(s, "minutes", 1) * 60); var end = DateTime.Now.AddSeconds(sec); var name = t("label") == "" ? "Timer" : t("label"); Into("Clock", "clock.txt", new[] { "timer", name, sec.ToString(K.En), "0", Store.D(end) }, new Alerts.One { Title = name, Text = "Time is up", At = end, Ring = true }); if (Reg.Int(Own, "clockTimerEnd", 0) == 0 || !Alive("Clock")) Reg.Set(Own, "clockTimerEnd", (int)(uint)(end.ToUniversalTime() - new DateTime(1970, 1, 1)).TotalSeconds); break; }
            case "reminder": { var d = Date(t("at")); if (t("title") == "") throw new InvalidOperationException("The reminder has no words."); Into("Reminders", "reminders.txt", new[] { "item", Store.Id(), First("reminders.txt", "list"), t("title"), "", Store.D(d), d != null && d.Value.TimeOfDay != TimeSpan.Zero ? "1" : "", "", "", "0", "0" }, d == null ? null : new Alerts.One { Title = t("title"), Text = "Reminders", At = d.Value.TimeOfDay == TimeSpan.Zero ? d.Value.AddHours(9) : d.Value }); break; }
            case "event": { var a = Date(t("from")); if (a == null) throw new InvalidOperationException("The event has no date."); var b = Date(t("to")); bool whole = a.Value.TimeOfDay == TimeSpan.Zero && (b == null || b.Value.TimeOfDay == TimeSpan.Zero); if (b == null || b <= a) b = whole ? a.Value.AddDays(1) : a.Value.AddHours(1); Into("Calendar", "calendar.txt", new[] { "event", Store.Id(), First("calendar.txt", "cal"), t("title"), Store.D(a), Store.D(b), whole ? "1" : "", "0", "15", t("place"), "", "", "", "0" }, new Alerts.One { Title = t("title"), Text = K.Day(a.Value) + (whole ? "" : ", " + K.Time(a.Value)), At = a.Value.AddMinutes(-15) }); break; }
            case "note": Note(t("text"), t("append")); break;
            case "agenda": Agenda(Date(t("day")) ?? DateTime.Today, (int)Math.Max(1, Math.Min(14, Ai.N(s, "days", 1))), r); break;
            case "find": Find(t("text"), t("kind"), r); break;
            case "notify": Toast(t("title") == "" ? "Shortcuts" : t("title"), t("text")); break;
            case "wait": { var end = DateTime.Now.AddSeconds(Math.Max(0, Math.Min(3600, Ai.N(s, "seconds", 1)))); while (DateTime.Now < end && !r.Stop()) Thread.Sleep(50); break; }
            case "say": Voice.Say(t("text"), true); break;
            case "copy": Sta(() => System.Windows.Forms.Clipboard.SetText(t("text") == "" ? " " : t("text"))); break;
            case "ask": r.Result = Ai.Ask("Answer shortly, in the language of the question, as plain text.", new[] { new Ai.Turn { Me = true, Text = t("text"), Pic = r.File != "" && Media_(r.File) ? r.File : "" } }, true); r.Cards.Add(new Card { Title = r.Result, Sub = "Siri", Sign = 0xE99A }); break;
            case "screenshot": r.File = Shot(); r.Cards.Add(new Card { Title = Path.GetFileName(r.File), Sub = "Screenshot", Open = r.File, Sign = 0xE722 }); break;
            case "rename": { var f = Need(t("file"), r); var name = string.Join("-", t("name").Split(Path.GetInvalidFileNameChars())).Trim(); if (name == "") throw new InvalidOperationException("The new name is empty."); r.File = Free(Path.GetDirectoryName(f), name, Path.GetExtension(f)); File.Move(f, r.File); break; }
            case "move": { var f = Need(t("file"), r); var to = Folder(t("to")); if (to == null) throw new InvalidOperationException("The folder isn't clear."); Directory.CreateDirectory(to); if (string.Equals(Path.GetDirectoryName(f), to.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) break; r.File = Free(to, Path.GetFileNameWithoutExtension(f), Path.GetExtension(f)); File.Move(f, r.File); break; }
            case "latest": r.File = Latest(t("in"), t("kind")); break;
            case "trash": { var f = Need(t("file"), r); if (App.Testing) File.Delete(f); else Files.Bin(f); r.File = ""; break; }
            case "convert": { var f = Need(t("file"), r); var x = t("to").ToLowerInvariant().Trim('.'); x = x == "jpeg" ? "jpg" : x == "tif" ? "tiff" : x; if (!new[] { "jpg", "png", "tiff", "bmp" }.Contains(x)) throw new InvalidOperationException("Pictures can become JPG, PNG, TIFF or BMP."); BitmapSource p; using (var i = File.OpenRead(f)) p = BitmapFrame.Create(i, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad); if (x == "jpg") p = new FormatConvertedBitmap(p, PixelFormats.Bgr24, null, 0); var to = Free(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f), "." + x); Files.Save(p, to); r.File = to; break; }
            case "gif": r.File = Gif(Need(t("file"), r), Math.Max(1, Math.Min(30, Ai.N(s, "seconds", 10)))); r.Cards.Add(new Card { Title = Path.GetFileName(r.File), Sub = "GIF", Open = r.File, Sign = 0xE714 }); break;
            case "read": r.Result = Words(Need(t("file"), r)); if (r.Result == "") throw new InvalidOperationException("There is no text in the picture."); break;
            case "resize": Resize(Need(t("file"), r), (int)Ai.N(s, "width", 1200)); break;
            case "wallpaper": { var f = Need(t("file"), r); Win.Ok(Win.SystemParametersInfoW(0x14, 0, f, 3)); break; }
            case "lock": LockWorkStation(); break;
            case "sleep": SetSuspendState(false, false, false); break;
            case "web": Process.Start("https://www.google.com/search?q=" + Uri.EscapeDataString(t("text")) + (Ai.B(s, "images") ? "&udm=2" : "")); break;
            default: throw new InvalidOperationException("“" + t("do") + "” isn't something this PC can do.");
        }
    }
    const string Own = @"HKCU\Software\MacamMac";
    [DllImport("user32")] static extern bool LockWorkStation();
    [DllImport("powrprof")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    [DllImport("user32")] static extern void keybd_event(byte vk, byte scan, int flags, IntPtr x);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string t);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr GetPropW(IntPtr h, string n);
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h, int m, IntPtr w, ref App.Copy c, int f, int ms, out IntPtr r);
    static bool Media_(string f) { return Regex.IsMatch(f, @"\.(png|jpe?g|bmp|gif|webp)$", RegexOptions.IgnoreCase); }
    static string Need(string f, Run_ r) { if (f == "") f = r.File; if (f == "" || !File.Exists(f)) throw new FileNotFoundException("The file isn't there any more."); return f; }
    static string Free(string dir, string name, string ext) { var f = Path.Combine(dir, name + ext); for (int i = 2; File.Exists(f); i++) f = Path.Combine(dir, name + " " + i + ext); return f; }
    static void Sta(Action a) { Exception ex = null; var t = new Thread(() => { try { a(); } catch (Exception e) { ex = e; } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); if (ex != null) throw ex; }

    static string Latest(string where, string kind)
    {
        bool shots = where.StartsWith("screenshot", StringComparison.OrdinalIgnoreCase); var dirs = shots ? new[] { Folder("desktop"), Path.Combine(Folder("pictures"), "Screenshots") } : new[] { Folder(where) };
        var f = dirs.Where(d => d != null && Directory.Exists(d)).SelectMany(d => new DirectoryInfo(d).GetFiles()).Where(x => (x.Attributes & FileAttributes.Hidden) == 0 && (!shots || Regex.IsMatch(x.Name, "^screen ?shot|^tangkapan layar|^cuplikan layar", RegexOptions.IgnoreCase) || x.DirectoryName.EndsWith("Screenshots")) && (kind == "photo" ? Photo.Contains(x.Extension.ToLower()) : kind != "video" || Regex.IsMatch(x.Extension, @"^\.(mp4|mov|mkv|avi|webm|wmv)$", RegexOptions.IgnoreCase))).OrderByDescending(x => x.CreationTime).FirstOrDefault();
        if (f == null) throw new FileNotFoundException("There is no such file in " + where + "."); return f.FullName;
    }
    static string Gif(string f, double sec)
    {
        var tool = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';').Concat(new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WinGet\Links") }).Where(d => d.Trim() != "").Select(d => { try { return Path.Combine(d.Trim(), "ffmpeg.exe"); } catch (ArgumentException) { return ""; } }).FirstOrDefault(File.Exists); if (tool == null) throw new InvalidOperationException("Making a GIF needs the free program ffmpeg.");
        var to = Free(Path.GetDirectoryName(f), Path.GetFileNameWithoutExtension(f), ".gif"); using (var p = Process.Start(new ProcessStartInfo(tool, "-nostdin -v error -t " + sec.ToString(CultureInfo.InvariantCulture) + " -i \"" + f + "\" -vf \"fps=12,scale='min(640,iw)':-1:flags=lanczos,split[a][b];[a]palettegen[p];[b][p]paletteuse\" \"" + to + "\"") { UseShellExecute = false, CreateNoWindow = true })) if (!p.WaitForExit(120000)) { p.Kill(); throw new InvalidOperationException("Making the GIF took too long."); } if (!File.Exists(to)) throw new InvalidOperationException("This video can't be turned into a GIF."); return to;
    }
    static string Words(string f)
    {
        var e = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages(); if (e == null) throw new InvalidOperationException("Windows has no text reader for your languages."); var file = Files.Wait(Windows.Storage.StorageFile.GetFileFromPathAsync(f)); using (var s = Files.Wait(file.OpenReadAsync()))
        { var dec = Files.Wait(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(s)); double k = Math.Min(1, 2500.0 / Math.Max(dec.PixelWidth, dec.PixelHeight)); using (var b = Files.Wait(dec.GetSoftwareBitmapAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied, new Windows.Graphics.Imaging.BitmapTransform { ScaledWidth = (uint)(dec.PixelWidth * k), ScaledHeight = (uint)(dec.PixelHeight * k) }, Windows.Graphics.Imaging.ExifOrientationMode.RespectExifOrientation, Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage))) return string.Join("\n", Files.Wait(e.RecognizeAsync(b)).Lines.Select(l => l.Text)); }
    }
    static void Open(string what)
    {
        if (U.IsWeb(what)) { Process.Start(what); return; } if (Regex.IsMatch(what, @"^[\w-]+(\.[\w-]+)+(/\S*)?$") && FindApp(what) == null) { Process.Start("https://" + what); return; }
        if (what.Equals("downloads", StringComparison.OrdinalIgnoreCase) || Places.ContainsKey(what) && FindApp(what) == null) { var f = Folder(what); var finder = Path.Combine(App.Dir, "Finder.exe"); if (File.Exists(finder)) Process.Start(finder, "\"" + f + "\""); else Process.Start(f); return; }
        var a = FindApp(what); if (a == null) throw new InvalidOperationException("There is no app called " + what + "."); if (a.StartsWith("shell:")) Process.Start("explorer.exe", a); else Process.Start(a);
    }
    // Asks the app to close its windows; it can still ask to save.
    static void Quit(string what)
    {
        int n = 0; foreach (var p in Process.GetProcesses()) using (p) { bool hit; try { hit = p.MainWindowHandle != IntPtr.Zero && (p.ProcessName.Equals(what, StringComparison.CurrentCultureIgnoreCase) || p.ProcessName.Equals(what.Replace(" ", ""), StringComparison.CurrentCultureIgnoreCase) || p.MainWindowTitle.Equals(what, StringComparison.CurrentCultureIgnoreCase) || p.MainWindowTitle.EndsWith("- " + what, StringComparison.CurrentCultureIgnoreCase)); } catch (InvalidOperationException) { continue; } if (hit) { n++; p.CloseMainWindow(); } }
        if (n == 0) throw new InvalidOperationException(what + " isn't open.");
    }
    static void Music(string what)
    {
        int key = what == "next" ? 0xB0 : what == "previous" ? 0xB1 : what == "play" || what == "pause" ? 0xB3 : 0; if (key == 0xB3) { var m = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager.RequestAsync(); while (m.Status == Windows.Foundation.AsyncStatus.Started) Thread.Sleep(5); var c = m.GetResults().GetCurrentSession(); if (c == null) { if (what == "play") Open("Music"); return; } bool now = c.GetPlaybackInfo().PlaybackStatus == Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; if (now == (what == "play")) return; }
        if (key != 0) { keybd_event((byte)key, 0, 1, IntPtr.Zero); keybd_event((byte)key, 0, 3, IntPtr.Zero); return; } Process.Start(Path.Combine(App.Dir, "Music.exe"), "\"find:" + what.Replace("\"", "") + "\"");
    }

    // ---- Into the files of the other apps ----
    static IntPtr Window(string app) { var h = FindWindowW(null, app); return h != IntPtr.Zero && GetPropW(h, "MacamMacApp") != IntPtr.Zero ? h : IntPtr.Zero; }
    static bool Alive(string app) { return !App.Testing && Window(app) != IntPtr.Zero; }
    static void Tell(string app, int what) { var h = App.Testing ? IntPtr.Zero : Window(app); if (h == IntPtr.Zero) return; IntPtr r; var c = new App.Copy { id = (IntPtr)what }; SendMessageTimeoutW(h, 0x4A, IntPtr.Zero, ref c, 2, 4000, out r); }
    // An app that is open first writes down what it has, and reads everything again afterwards.
    public static void Into(string app, string file, string[] row, Alerts.One alert)
    {
        Tell(app, 0x4D42); var all = Store.Read(file); int end = all.FindIndex(x => x[0] == "end"); if (end < 0) all.Add(row); else all.Insert(end, row); Store.Write(file, all); bool open = Alive(app); Tell(app, 0x4D43); if (!open && alert != null) Alerts.Add(app, alert);
    }
    static string First(string file, string kind)
    {
        var r = Store.Read(file).FirstOrDefault(x => x[0] == kind); if (r != null) return Store.At(r, 1); var id = Store.Id(); var all = Store.Read(file); all.Insert(0, kind == "list" ? new[] { "list", id, "Reminders", "007AFF" } : new[] { "cal", id, "Home", "1BADF8", "1" }); Store.Write(file, all); return id;
    }
    static void Note(string text, string append)
    {
        if (text.Trim() == "") throw new InvalidOperationException("The note has no words."); Tell("Notes", 0x4D42); var all = Store.Read("notes.txt"); string[] was = append == "" ? null : all.FirstOrDefault(x => x[0] == "note" && Store.At(x, 5) == "" && Store.At(x, 6).TrimStart().StartsWith(append, StringComparison.CurrentCultureIgnoreCase)); var id = was == null ? Store.Id() : was[1];
        Sta(() => { var d = new System.Windows.Documents.FlowDocument { FontFamily = new FontFamily("Segoe UI"), FontSize = 14 }; var all_ = new System.Windows.Documents.TextRange(d.ContentStart, d.ContentEnd); var rtf = Store.File(id + ".rtf"); if (was != null && File.Exists(rtf)) using (var f = File.OpenRead(rtf)) all_.Load(f, System.Windows.DataFormats.Rtf); bool first = was == null; foreach (var l in text.Replace("\r", "").Split('\n')) { d.Blocks.Add(new System.Windows.Documents.Paragraph(new System.Windows.Documents.Run(l) { FontSize = first ? 22 : 14, FontWeight = first ? System.Windows.FontWeights.Bold : System.Windows.FontWeights.Normal }) { Margin = new System.Windows.Thickness(0) }); first = false; } using (var m = new MemoryStream()) { new System.Windows.Documents.TextRange(d.ContentStart, d.ContentEnd).Save(m, System.Windows.DataFormats.Rtf); Store.Bytes(id + ".rtf", m.ToArray()); } });
        if (was == null) all.Add(new[] { "note", id, "Notes", "", Store.D(DateTime.Now), "", text }); else { was[4] = Store.D(DateTime.Now); was[6] = was[6].TrimEnd('\n') + "\n" + text; } Store.Write("notes.txt", all); Tell("Notes", 0x4D43);
    }
    // Events and the free hours between them.
    static void Agenda(DateTime day, int days, Run_ r)
    {
        var ev = Store.Read("calendar.txt").Where(x => x[0] == "event").Select(x => { int n; int.TryParse(Store.At(x, 7), out n); return new { T = Store.At(x, 3), A = Store.D(Store.At(x, 4)), B = Store.D(Store.At(x, 5)), W = Store.At(x, 6) == "1", R = Math.Max(0, Math.Min(5, n)), Skip = Store.At(x, 11) }; }).Where(x => x.A != null && x.B != null).ToList();
        for (int i = 0; i < days; i++)
        {
            var d = day.Date.AddDays(i); var today = new List<Tuple<DateTime, DateTime, string, bool>>(); foreach (var e in ev) for (int n = 0; n < (e.R == 0 ? 1 : 4000); n++) { var a = K.Next(e.A.Value, e.R, n); if (a >= d.AddDays(1)) break; var b = a + (e.B.Value - e.A.Value); if (b > d && !e.Skip.Contains(Store.D(a.Date))) { today.Add(Tuple.Create(a, b, e.T, e.W)); if (e.R == 0) break; } }
            foreach (var e in today.OrderBy(x => x.Item4 ? DateTime.MinValue : x.Item1)) r.Cards.Add(new Card { Title = e.Item3, Sub = K.Day(d) + (e.Item4 ? ", all day" : ", " + K.Time(e.Item1) + " – " + K.Time(e.Item2)), Open = "Calendar", Sign = 0xE787 });
            var free = new List<string>(); var at = d.AddHours(8); if (at < DateTime.Now && d == DateTime.Today) at = DateTime.Now; foreach (var e in today.Where(x => !x.Item4).OrderBy(x => x.Item1)) { if (e.Item1 > at && (e.Item1 - at).TotalMinutes >= 30) free.Add(K.Time(at) + " – " + K.Time(e.Item1)); if (e.Item2 > at) at = e.Item2; } if ((d.AddHours(20) - at).TotalMinutes >= 30) free.Add(K.Time(at) + " – " + K.Time(d.AddHours(20)));
            r.Cards.Add(new Card { Title = free.Count == 0 ? "No free time" : "Free: " + string.Join(", ", free), Sub = K.Day(d) + (today.Count == 0 ? ", no events" : ""), Open = "Calendar", Sign = 0xE823 });
        }
    }
    static readonly string[] Photo = { ".jpg", ".jpeg", ".png", ".heic", ".gif", ".bmp", ".webp" }, Paper = { ".pdf", ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".txt", ".md", ".rtf", ".csv", ".odt" };
    // By name, in the person's own folders. A word may be in the name of the folder around it.
    static void Find(string text, string kind, Run_ r)
    {
        var words = text.ToLower().Split(new[] { ' ', ',' }, StringSplitOptions.RemoveEmptyEntries); if (kind == "note") { foreach (var n in Store.Read("notes.txt").Where(x => x[0] == "note" && Store.At(x, 5) == "" && words.All(w => Store.At(x, 6).ToLower().Contains(w))).OrderByDescending(x => Store.At(x, 4)).Take(8)) r.Cards.Add(new Card { Title = Store.At(n, 6).Trim().Split('\n')[0], Sub = "Notes", Open = "Notes", Sign = 0xE70B }); if (r.Cards.Count == 0) r.Cards.Add(new Card { Title = "No notes found", Sign = 0xE721 }); return; }
        var hits = new List<FileSystemInfo>(); var end = DateTime.Now.AddSeconds(8); foreach (var root in new[] { "desktop", "documents", "downloads", "pictures", "music", "videos" }.Select(Folder).Distinct()) Walk(new DirectoryInfo(root), 0, words, kind, hits, end);
        foreach (var f in hits.OrderByDescending(x => x.LastWriteTime).Take(8)) r.Cards.Add(new Card { Title = f.Name, Sub = Path.GetFileName(Path.GetDirectoryName(f.FullName)) + ", " + K.Day(f.LastWriteTime), Open = f.FullName, Sign = f is DirectoryInfo ? 0xE8B7 : Photo.Contains(f.Extension.ToLower()) ? 0xE8B9 : 0xE8A5 }); if (hits.Count == 0) r.Cards.Add(new Card { Title = "Nothing found", Sub = text, Sign = 0xE721 });
    }
    static void Walk(DirectoryInfo d, int deep, string[] words, string kind, List<FileSystemInfo> hits, DateTime end)
    {
        if (deep > 6 || DateTime.Now > end || hits.Count > 2000) return; FileSystemInfo[] all; try { all = d.GetFileSystemInfos(); } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
        foreach (var f in all)
        {
            if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0 || f.Name.StartsWith(".") || f.Name == "node_modules") continue; var sub = f as DirectoryInfo; var ext = f.Extension.ToLower(); bool right = kind == "folder" ? sub != null : kind == "photo" ? Photo.Contains(ext) : kind == "document" ? Paper.Contains(ext) : true; var name = (f.Name + " " + d.Name).ToLower();
            if (right && words.All(name.Contains) && (words.Length == 0 || words.Any(f.Name.ToLower().Contains))) hits.Add(f); if (sub != null) Walk(sub, deep + 1, words, kind, hits, end);
        }
    }
    public static void Toast(string title, string text)
    {
        if (App.Testing) return; var x = new Windows.Data.Xml.Dom.XmlDocument(); Func<string, string> e = v => System.Security.SecurityElement.Escape(v ?? ""); x.LoadXml("<toast><visual><binding template=\"ToastGeneric\"><text>" + e(title) + "</text><text>" + e(text) + "</text></binding></visual></toast>"); Windows.UI.Notifications.ToastNotificationManager.CreateToastNotifier("MacamMac.Shortcuts").Show(new Windows.UI.Notifications.ToastNotification(x));
    }
    static string Shot()
    {
        var b = System.Windows.Forms.SystemInformation.VirtualScreen; using (var bm = new System.Drawing.Bitmap(b.Width, b.Height)) { using (var g = System.Drawing.Graphics.FromImage(bm)) g.CopyFromScreen(b.Left, b.Top, 0, 0, bm.Size); var f = Free(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Screenshot " + DateTime.Now.ToString("yyyy-MM-dd 'at' HH.mm.ss"), ".png"); bm.Save(f, System.Drawing.Imaging.ImageFormat.Png); return f; }
    }
    static void Resize(string f, int width)
    {
        if (width < 16 || width > 20000) throw new InvalidOperationException("The width must be between 16 and 20000 pixels."); BitmapSource p; using (var s = File.OpenRead(f)) p = BitmapFrame.Create(s, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad); double k = (double)width / p.PixelWidth; var e = f.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? (BitmapEncoder)new PngBitmapEncoder() : new JpegBitmapEncoder { QualityLevel = 92 }; if (!(e is PngBitmapEncoder) && !Regex.IsMatch(f, @"\.jpe?g$", RegexOptions.IgnoreCase)) throw new InvalidOperationException("Only PNG and JPEG pictures can be resized.");
        e.Frames.Add(BitmapFrame.Create(new TransformedBitmap(p, new ScaleTransform(k, k)))); var t = f + ".tmp"; using (var o = File.Create(t)) e.Save(o); File.Replace(t, f, null);
    }
}

// Windows' own voices.
static class Voice
{
    static System.Speech.Synthesis.SpeechSynthesizer s;
    public static List<string> All() { using (var x = new System.Speech.Synthesis.SpeechSynthesizer()) return x.GetInstalledVoices().Where(v => v.Enabled).Select(v => v.VoiceInfo.Name).ToList(); }
    public static void Say(string text, bool wait = false, int rate = int.MinValue)
    {
        if (App.Testing || text.Trim() == "") return; Quiet(); s = new System.Speech.Synthesis.SpeechSynthesizer(); s.SetOutputToDefaultAudioDevice(); var v = Reg.Str(@"HKCU\Software\MacamMac", "siriVoice", ""); if (v != "") try { s.SelectVoice(v); } catch (ArgumentException) { } s.Rate = rate != int.MinValue ? rate : Math.Max(-10, Math.Min(10, Reg.Int(@"HKCU\Software\MacamMac", "siriPace", 0)));
        text = Regex.Replace(text, @"[*#`_]", ""); if (wait) s.Speak(text); else s.SpeakAsync(text);
    }
    public static void Quiet() { if (s != null) { s.SpeakAsyncCancelAll(); s.Dispose(); s = null; } }
}
