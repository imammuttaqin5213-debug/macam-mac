// Subtitles that the PC writes itself: the voice helper's Whisper listens to the file. Nothing goes to the internet.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

class Captions
{
    public class Line { public double A, B; public string Text; }
    static readonly string Dev = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"Documents\MACAM-MACAM\WindhawkMacDock\voice"), Home = Directory.Exists(Dev) ? Dev : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Macam Mac\voice"), Py = Path.Combine(Home, @".venv\Scripts\python.exe"), Code = Path.Combine(Home, "captions.py");
    public static bool Ready { get { return File.Exists(Py) && File.Exists(Code); } }
    readonly List<Line> lines = new List<Line>(); Process p; public string Lang = "", Error = ""; public bool Done; readonly string keep;
    // What was written down once is kept, and read again the next time.
    public Captions(string file, bool english)
    {
        var i = new FileInfo(file); string key; using (var h = System.Security.Cryptography.SHA1.Create()) key = BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(file.ToLowerInvariant() + "|" + i.Length + "|" + i.LastWriteTimeUtc.Ticks + (english ? "|en" : "")))).Replace("-", "").Substring(0, 16); keep = Store.File(@"captions\" + key + ".txt"); if (File.Exists(keep)) { foreach (var l in File.ReadAllLines(keep)) Take(l); Done = true; return; }
        p = new Process { StartInfo = new ProcessStartInfo(Py, "\"" + Code + "\" \"" + file + "\"" + (english ? " --english" : "")) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8 } }; var all = new List<string>(); p.Start(); try { p.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (InvalidOperationException) { }
        p.ErrorDataReceived += (s, e) => { if (!string.IsNullOrWhiteSpace(e.Data)) Error = e.Data; }; p.BeginErrorReadLine(); new Thread(() => { string l; while ((l = p.StandardOutput.ReadLine()) != null) { all.Add(l); Take(l); } p.WaitForExit(); if (p.ExitCode == 0) { Directory.CreateDirectory(Path.GetDirectoryName(keep)); File.WriteAllLines(keep, all); Error = ""; } Done = true; }) { IsBackground = true }.Start();
    }
    void Take(string l) { Dictionary<string, object> d; try { d = new System.Web.Script.Serialization.JavaScriptSerializer().DeserializeObject(l) as Dictionary<string, object>; } catch (ArgumentException) { return; } if (d == null) return; if (d.ContainsKey("lang")) { Lang = (string)d["lang"]; return; } lock (lines) lines.Add(new Line { A = Convert.ToDouble(d["a"], CultureInfo.InvariantCulture), B = Convert.ToDouble(d["b"], CultureInfo.InvariantCulture), Text = (string)d["t"] }); }
    // The words at a moment; "…" while the helper hasn't come that far.
    public string At(double sec) { lock (lines) { var l = lines.FirstOrDefault(x => sec >= x.A && sec <= x.B + .4); if (l != null) return l.Text; return !Done && (lines.Count == 0 || sec > lines[lines.Count - 1].B) ? "…" : ""; } }
    public int Count { get { lock (lines) return lines.Count; } }
    public void Stop() { try { if (p != null && !p.HasExited) p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { } }
}
