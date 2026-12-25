// YouTube Music inside Music: the real site in Microsoft's web view, so that famous songs play in full. Music asks for a
// song and stays on its own page, or the person picks one on the site; the buttons of our player steer both. Its adverts play. The window of an app is layered, where a web view can't be
// drawn, so the view lives in a plain window of its own that belongs to the app and lies exactly over the page.
using System;
using System.IO;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

class Tube
{
    public const string Site = "https://music.youtube.com/";
    public string Title = "", Artist = "", Album = "", Pic = ""; public bool Paused = true; public double Position, Length; public bool Advert;
    public event Action Changed = delegate { }; public event Action<string> Failed = delegate { };
    readonly Window host; readonly WebView2 web = new WebView2(); readonly DispatcherTimer clock = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
    string want; bool ready, asking;
    // A song that Music asked for: looked up, then followed to its end, where the site would go on with one of its own.
    public event Action Ended = delegate { }, Missing = delegate { }; string pick, name; bool mine, hold; int tries; double volume = 1; DateTime still;
    public bool Busy { get { return pick != null || (mine && name == null); } }
    public bool Settled { get { return DateTime.Now > still; } }
    public void Song(string title, string artist, double secs)
    {
        var words = title + " " + artist; pick = "(" + Pick + ")(" + new JavaScriptSerializer().Serialize(new object[] { words, title, artist, secs }) + ")"; name = null; mine = true; tries = 0; Position = Length = 0; Paused = true; Advert = false; Pause(); hold = false; Find(words);
    }
    public void Drop() { pick = name = null; mine = false; still = DateTime.Now.AddSeconds(2); Pause(); }
    // The result with the same title and artist, and about the same length; 0 while there are none (the list fills
    // bit by bit, so a fair match waits a moment for a better one), -1 when none is right.
    public const string Pick = @"a=>{if(new URLSearchParams(location.search).get('q')!==a[0])return 0;
const n=s=>(s||'').toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g,'').replace(/\(.*?\)|\[.*?\]/g,' ').replace(/[^\p{L}\p{N}]+/gu,' ').trim(),t=n(a[1])||a[1],w=n(a[2].split(/,|&| feat| x /i)[0]),odd=/karaoke|cover|instrumental|remix|sped|slowed|nightcore|live|8d/i;
const l=[...document.querySelectorAll('ytmusic-card-shelf-renderer .card-container, ytmusic-card-shelf-renderer .main-card-container, ytmusic-responsive-list-item-renderer')];let best=null,top=0;
for(const e of l){const h=e.querySelector('.title'),b=e.querySelector('ytmusic-play-button-renderer')||e.querySelector('a[href*=""watch?v=""]');if(!h||!b)continue;const x=h.textContent,all=e.textContent,m=n(x);
let s=m===t?4:m&&(m.includes(t)||t.includes(m))?2:0;if(!s)continue;if(w&&n(all).includes(w))s+=3;const d=all.match(/(\d+):(\d\d)(?!.*\d:\d\d)/s);if(d&&a[3]){const f=Math.abs(d[1]*60+ +d[2]-a[3]);s+=f<5?2:f<20?1:0}if(odd.test(all)&&!odd.test(a[1]))s-=3;if(s>top){top=s;best=b}}
window.__n=(window.__n||0)+1;if(top<(a[3]?8:7)&&window.__n<6)return 0;if(top<5)return l.length?-1:0;best.click();return 1}";
    async void Look()
    {
        if (asking || hold) return; asking = true; var now = pick; try
        {
            var r = await web.CoreWebView2.ExecuteScriptAsync(now); if (pick != now) return; if (r == "1") { pick = null; still = DateTime.Now.AddSeconds(3); tries = 0; } else if ((tries += r == "-1" ? 8 : 1) > 60) { Drop(); Missing(); }
        }
        catch (InvalidOperationException) { } catch (System.Runtime.InteropServices.COMException) { } finally { asking = false; }
    }

    public Tube(Window owner, string data)
    {
        host = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, ShowActivated = false, Background = Brushes.Black, WindowStartupLocation = WindowStartupLocation.Manual, Left = -4000, Top = 0, Width = 800, Height = 500, Title = "YouTube Music", Content = web };
        this.owner = owner; if (owner != null) new WindowInteropHelper(owner).EnsureHandle();
        web.DefaultBackgroundColor = System.Drawing.Color.Black; web.CreationProperties = new CoreWebView2CreationProperties { UserDataFolder = data, AdditionalBrowserArguments = "--disable-features=HardwareMediaKeyHandling" };   // Music itself answers the media keys.
        clock.Tick += (s, e) => { if (pick != null) Look(); else Ask(); }; Begin();
    }
    async void Begin()
    {
        try
        {
            host.Show(); var h = new WindowInteropHelper(host).Handle; SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x80);   // Not in Alt+Tab.
            await web.EnsureCoreWebView2Async(null); var c = web.CoreWebView2; c.Settings.AreDevToolsEnabled = false; c.Settings.IsStatusBarEnabled = false;
            // A new window (help, terms) opens in the person's own browser.
            c.NewWindowRequested += (s, e) => { e.Handled = true; if (U.IsWeb(e.Uri)) U.Open(e.Uri); };
            c.Settings.AreDefaultScriptDialogsEnabled = false; c.ScriptDialogOpening += (s, e) => { if (e.Kind == CoreWebView2ScriptDialogKind.Beforeunload) e.Accept(); }; await c.AddScriptToExecuteOnDocumentCreatedAsync(Keys); ready = true; if (want != null) c.Navigate(want); clock.Start();
        }
        catch (Exception e) { Failed(e.Message); }
    }
    // The site's own processes stop with it, so that the next start finds its folder free.
    public void End()
    {
        clock.Stop(); try { web.Dispose(); } catch (Exception e) { if (!(e is InvalidOperationException) && !(e is InvalidCastException) && !(e is System.Runtime.InteropServices.COMException)) throw; App.Log(e); }   // A view that never started.
        host.Close();
    }
    public void Go(string url) { want = url; if (ready) web.CoreWebView2.Navigate(url); }
    public void Find(string words) { Go(Site + "search?q=" + Uri.EscapeDataString(words)); }

    // Over this part of the screen, in pixels. Null puts it beside the screen, on its own: a site that is hidden, or whose
    // app is minimized, starts no song.
    [System.Runtime.InteropServices.DllImport("user32")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int H, int f);
    [System.Runtime.InteropServices.DllImport("user32")] static extern int GetWindowLong(IntPtr h, int i);
    [System.Runtime.InteropServices.DllImport("user32")] static extern int SetWindowLong(IntPtr h, int i, int v);
    Rect last; bool away = true; readonly Window owner;
    public void Place(Rect? r)
    {
        var h = new WindowInteropHelper(host).Handle; if (h == IntPtr.Zero || (r == null && away)) return;
        if (r == null) { away = true; last = Rect.Empty; host.Owner = null; SetWindowPos(h, IntPtr.Zero, -4000, 0, 0, 0, 0x15); return; }
        var q = r.Value; if (q == last) return; last = q; if (away) { away = false; host.Owner = owner; } SetWindowPos(h, IntPtr.Zero, (int)q.X, (int)q.Y, (int)q.Width, (int)q.Height, 0x10);
    }

    const string State = "(()=>{const v=document.querySelector('video'),m=navigator.mediaSession&&navigator.mediaSession.metadata;if(!v||!m)return null;const a=m.artwork||[];return [m.title||'',m.artist||'',m.album||'',a.length?a[a.length-1].src:'',v.paused,v.currentTime||0,isFinite(v.duration)?v.duration:0,!!document.querySelector('.ad-showing')]})()";
    async void Ask()
    {
        if (asking) return; asking = true; if (mine) Do("if(v){if(Math.abs(v.volume-" + N(volume) + ")>.02)v.volume=" + N(volume) + ";if(!v.paused&&v.duration-v.currentTime<.7&&!document.querySelector('.ad-showing'))v.pause()}");
        try { Read(await web.CoreWebView2.ExecuteScriptAsync(State)); } catch (Exception e) { if (!(e is InvalidOperationException) && !(e is System.Runtime.InteropServices.COMException)) App.Log(e); } finally { asking = false; }
    }
    public bool Read(string json)
    {
        var a = new JavaScriptSerializer().DeserializeObject(json) as object[]; if (a == null || a.Length < 8 || (string)a[0] == "") return false;
        Title = (string)a[0]; Artist = (string)a[1]; Album = (string)a[2]; Pic = U.IsWeb((string)a[3]) ? (string)a[3] : ""; Paused = (bool)a[4]; Position = Convert.ToDouble(a[5]); Length = Convert.ToDouble(a[6]); Advert = (bool)a[7]; if (!mine) { if (Settled) Changed(); return true; } if (Advert || Length <= 0) return true;
        if (name == null) { name = Title; still = DateTime.Now.AddSeconds(2); if (hold) Pause(); } else if (name != Title && !away) { mine = false; Changed(); }   // Picked on the site.
        else if (name != Title || (Paused && Length - Position < 1.2)) { Drop(); Ended(); }
        return true;
    }
    async void Do(string js) { if (!ready) return; try { await web.CoreWebView2.ExecuteScriptAsync("(()=>{const v=document.querySelector('video');" + js + "})()"); } catch (InvalidOperationException) { } catch (System.Runtime.InteropServices.COMException) { } }
    static string N(double d) { return d.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture); }
    public void Play() { hold = false; still = DateTime.Now.AddSeconds(2); Do("if(v)v.play()"); }
    public void Toggle() { Do("if(v)v.paused?v.play():v.pause()"); }
    public void Pause() { hold = true; if (Settled) still = DateTime.Now.AddSeconds(2); Do("if(v)v.pause()"); }
    // The site's own answer to the next and previous keys of a keyboard: its buttons have no names that stay.
    const string Keys = "(()=>{const s=navigator.mediaSession;if(!s)return;const k=window.__keys={},o=s.setActionHandler.bind(s);s.setActionHandler=(a,f)=>{k[a]=f;return o(a,f)}})()";
    public void Step(int d) { Do("const a='" + (d < 0 ? "previoustrack" : "nexttrack") + "',f=(window.__keys||{})[a];if(f)f({action:a})"); }
    public void Seek(double to) { Do("if(v&&!document.querySelector('.ad-showing'))v.currentTime=" + N(to));   /* Not in an advert: it plays out. */ }
    public void Volume(double to) { volume = Math.Max(0, Math.Min(1, to)); Do("if(v)v.volume=" + N(Math.Max(0, Math.Min(1, to)))); }
    // A picture of the page, for checks.
    public async System.Threading.Tasks.Task Photo(string file) { using (var f = File.Create(file)) await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, f); }
}
