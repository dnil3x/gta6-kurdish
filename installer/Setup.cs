using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Text;
using System.Security.Cryptography;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

// GTA VI Kurdish (Sorani) setup - DNiLX & WiNLAD. Components: Kurdish game text, mod menu.
class Setup : Form
{
    static readonly Color BGC = Color.FromArgb(252, 244, 235), INK = Color.FromArgb(44, 16, 58), CORAL = Color.FromArgb(255, 46, 147), GOLD = Color.FromArgb(235, 140, 0), CARD = Color.White,
        GREEN = Color.FromArgb(22, 158, 96), TXT = Color.FromArgb(44, 16, 58), MUTED = Color.FromArgb(120, 98, 135), RED = Color.FromArgb(222, 48, 64), BLOB = Color.FromArgb(255, 210, 232);
    string gamePath = "", plugPath = "", chipText = "گەڕان بەدوای یاریەکە...", subLine = "";
    Color chipColor = Color.FromArgb(235, 140, 0);
    CheckBox cbMenu, cbText;
    PopBtn bMain, bRemove;
    Label lbMore, lbLine;
    Panel bar, extra;
    Image logo;
    System.Windows.Forms.Timer tm = new System.Windows.Forms.Timer();
    bool busy, done, installed, found, open; int pos;
    string temp = Path.Combine(Path.GetTempPath(), "GTA6KU-setup");

    static Version SetupVer = new Version(1, 0, 0), PayloadVer = new Version(1, 0, 0);
    static string UpdateUrl = "";
    static string CacheDir = Path.Combine(Environment.GetEnvironmentVariable("LOCALAPPDATA"), "GTA6KurdishSetup");

    static void LoadVersion()
    {
        try
        {
            using (Stream vs = Assembly.GetExecutingAssembly().GetManifestResourceStream("version.txt"))
            using (StreamReader r = new StreamReader(vs))
            {
                string l;
                while ((l = r.ReadLine()) != null)
                {
                    int i = l.IndexOf('='); if (i < 0) continue; string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim();
                    if (k == "setup") SetupVer = new Version(v); else if (k == "payload") PayloadVer = new Version(v); else if (k == "url") UpdateUrl = v;
                }
            }
        }
        catch { }
    }

    static string Field(string json, string key) { Match m = Regex.Match(json, "\"" + key + "\"\\s*:\\s*\"([^\"]*)\""); return m.Success ? m.Groups[1].Value : ""; }

    static string Sha256(string path)
    {
        using (FileStream f = File.OpenRead(path)) using (SHA256 h = SHA256.Create()) { byte[] b = h.ComputeHash(f); System.Text.StringBuilder sb = new System.Text.StringBuilder(); foreach (byte x in b) sb.Append(x.ToString("x2")); return sb.ToString(); }
    }

    static string BestPayload(out Version v)
    {
        v = PayloadVer; string best = null;
        try
        {
            if (Directory.Exists(CacheDir))
                foreach (string f in Directory.GetFiles(CacheDir, "payload-*.zip"))
                {
                    try { Version fv = new Version(Path.GetFileNameWithoutExtension(f).Substring(8)); if (fv > v) { v = fv; best = f; } } catch { }
                }
        }
        catch { }
        return best;
    }

    // Lite build: the EXE carries no payload, so the translation is downloaded once from the update host and cached.
    void DownloadPayload(string zip)
    {
        Chip("دابەزاندنی وەرگێڕانەکە (نزیکەی 31 MB)...", GOLD); Log("دابەزاندنی فایلەکان...");
        FetchPayload(zip);
        Chip("دامەزراندن بەردەوامە...", GOLD);
    }

    static void FetchPayload(string zip)
    {
        if (UpdateUrl.Length == 0) throw new Exception("فایلەکانی وەرگێڕان لەگەڵ ئەم EXEـە نییە و ناونیشانی دابەزاندن دیاری نەکراوە.");
        ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
        WebClient wc = new WebClient(); wc.Encoding = System.Text.Encoding.UTF8; wc.Headers["User-Agent"] = "GTA6KurdishSetup/" + SetupVer;
        string json = wc.DownloadString(UpdateUrl + (UpdateUrl.Contains("?") ? "&" : "?") + "t=" + DateTime.Now.Ticks);
        string url = Field(json, "payloadUrl"), sha = Field(json, "payloadSha256"); Version pv = new Version(Field(json, "payloadVersion"));
        string tmp = zip + ".dl"; wc.DownloadFile(url, tmp);
        if (!string.Equals(Sha256(tmp), sha, StringComparison.OrdinalIgnoreCase)) { File.Delete(tmp); throw new Exception("فایلی دابەزێنراو دروست نییە (hash). دووبارە هەوڵ بدەرەوە."); }
        Directory.CreateDirectory(CacheDir); File.Copy(tmp, Path.Combine(CacheDir, "payload-" + pv + ".zip"), true);
        File.Move(tmp, zip);
    }

    // Xbox 1.0.2.1 (exe SHA-256 e95020b2...): the pristine release archives, and the maintainer's copy that an earlier tool had already modified.
    static bool KnownOk(long d, long s2) { return (d == 481544304L && s2 == 20022508672L) || (d == 483953056L && s2 == 20035337968L); }

    static long Sz(string p) { try { return File.Exists(p) ? new FileInfo(p).Length : -1; } catch { return -1; } }
    static string Mb(long b) { return b < 0 ? "missing" : b.ToString("N0") + " bytes (" + (b / 1048576.0).ToString("0.0") + " MB)"; }

    class GameProbe { public long cd, cs, od, os, md = -1, ms = -1; public bool broken, stale, mod; }

    // Looks at the game folder: current files, .original files and the marker written by our last install.
    static GameProbe Probe(string game)
    {
        GameProbe g = new GameProbe(); string data = Path.Combine(game, "data.rpf"), story = Path.Combine(game, "pack", "story000", "story000.rpf");
        g.cd = Sz(data); g.cs = Sz(story); long d0 = Sz(data + ".original"), s0 = Sz(story + ".original");
        try { string mk = data + ".kurdish"; if (File.Exists(mk)) { string[] a = File.ReadAllText(mk).Trim().Split(' '); g.md = long.Parse(a[0]); g.ms = long.Parse(a[1]); } } catch { }
        g.broken = (d0 >= 0) != (s0 >= 0);
        g.stale = g.md >= 0 && (g.cd != g.md || g.cs != g.ms);   // the game was updated or replaced after our install
        g.mod = d0 >= 0 || s0 >= 0;
        g.od = (!g.stale && d0 >= 0) ? d0 : g.cd; g.os = (!g.stale && s0 >= 0) ? s0 : g.cs;
        return g;
    }

    // A launcher folder (VODKA root, Ignition root) becomes its plugin folder.
    static string NormPlug(string d)
    {
        try
        {
            if (d == null || !Directory.Exists(d)) return d;
            if (File.Exists(Path.Combine(d, "vodka.exe")) || File.Exists(Path.Combine(d, "vodka-launcher.exe"))) { string m = Path.Combine(d, "mods"); Directory.CreateDirectory(m); return m; }
            if (File.Exists(Path.Combine(d, "Ignition.exe"))) { string m = Path.Combine(d, "bin", "plugins"); if (Directory.Exists(m)) return m; }
        }
        catch { }
        return d;
    }

    static string FindVodka()
    {
        string local = Environment.GetEnvironmentVariable("LOCALAPPDATA"), v = Path.Combine(local, "VODKA");
        if (File.Exists(Path.Combine(v, "vodka.exe"))) return v;
        try
        {
            string cfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.skuza.vodka", "launcher-config.json");
            if (File.Exists(cfg)) { Match m = Regex.Match(File.ReadAllText(cfg), "\"larpExe\"\\s*:\\s*\"([^\"]+)\""); if (m.Success) { string e = m.Groups[1].Value.Replace("\\\\", "\\"); if (File.Exists(e)) return Path.GetDirectoryName(e); } }
        }
        catch { }
        DateTime stop = DateTime.Now.AddSeconds(25); string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        List<string> roots = new List<string>(); roots.Add(Path.Combine(home, "Downloads")); roots.Add(Path.Combine(home, "Desktop")); roots.Add(Path.Combine(home, "Documents"));
        foreach (DriveInfo di in DriveInfo.GetDrives()) if (di.DriveType == DriveType.Fixed && di.IsReady) { roots.Add(Path.Combine(di.Name, "Games")); roots.Add(di.Name); }
        foreach (string r in roots) { if (!Directory.Exists(r)) continue; string f = FindDir(r, r.Length <= 3 ? 3 : 4, delegate (string d) { return File.Exists(Path.Combine(d, "vodka.exe")); }, stop); if (f != null) return f; }
        return null;
    }

    string Diagnose()
    {
        StringBuilder sb = new StringBuilder();
        string g = gamePath, p = plugPath, data = Path.Combine(g.Length > 0 ? g : "x", "data.rpf"), story = Path.Combine(g.Length > 0 ? g : "x", "pack", "story000", "story000.rpf");
        sb.AppendLine("GTA6 Kurdish setup report");
        sb.AppendLine("Setup v" + SetupVer + " | payload v" + PayloadVer + " | " + Environment.OSVersion.VersionString);
        sb.AppendLine("Game folder: " + (g.Length > 0 ? g : "NOT FOUND"));
        sb.AppendLine("Plugins folder: " + (p.Length > 0 ? p : "NOT FOUND"));
        if (g.Length > 0)
        {
            long d = Sz(data), d0 = Sz(data + ".original"), s2 = Sz(story), s0 = Sz(story + ".original");
            sb.AppendLine("data.rpf: " + Mb(d)); sb.AppendLine("data.rpf.original: " + Mb(d0));
            sb.AppendLine("story000.rpf: " + Mb(s2)); sb.AppendLine("story000.rpf.original: " + Mb(s0));
            long od = d0 >= 0 ? d0 : d, os = s0 >= 0 ? s0 : s2;
            sb.AppendLine("Original archives: " + (KnownOk(od, os) ? "match the known Xbox 1.0.2.1 release" : "DIFFERENT from every known Xbox 1.0.2.1 release (data " + od + ", story " + os + ")"));
            try { string mf = Path.Combine(g, "appxmanifest.xml"); if (File.Exists(mf)) { Match mm = Regex.Match(File.ReadAllText(mf), "Version=\"([0-9.]+)\""); sb.AppendLine("appx version: " + (mm.Success ? mm.Groups[1].Value : "?")); } else sb.AppendLine("appxmanifest.xml: missing"); } catch { }
            try { string ex = Path.Combine(g, "game_scarlett_master.exe"); if (File.Exists(ex)) { sb.AppendLine("game exe: " + Mb(Sz(ex))); sb.AppendLine("game exe SHA-256: " + Sha256(ex)); } else sb.AppendLine("game_scarlett_master.exe: missing"); } catch { }
            GameProbe gp = Probe(g);
            if (gp.stale) sb.AppendLine("NOTE: the game files changed after our install (the game was updated or replaced). The old .original files are stale and will be dropped on the next Install/Remove.");
            bool mod = d0 >= 0 || s0 >= 0;
            sb.AppendLine("Kurdish text installed: " + (mod ? "yes" : "no"));
            if (mod && (d < 100000000L || s2 < 10000000000L)) sb.AppendLine("PROBLEM: the built archive looks truncated. Press Remove, then Install again with 22 GB free.");
            if (d0 < 0 != s0 < 0) sb.AppendLine("PROBLEM: only one .original exists. Press Remove, then Install again.");
            try { string par = Path.GetDirectoryName(g.TrimEnd('\\')); string lb = par != null ? Path.Combine(par, "GTA6KU-build") : null; if (lb != null && Directory.Exists(lb)) sb.AppendLine("NOTE: an unfinished build folder exists: " + lb + " (" + (DirSize(lb) / 1073741824L) + " GB). It is safe to delete."); } catch { }
            try { sb.AppendLine("Free space on game drive: " + (new DriveInfo(Path.GetPathRoot(g)).AvailableFreeSpace / 1073741824L) + " GB"); } catch { }
        }
        if (p.Length > 0)
        {
            if (!p.EndsWith("mods", StringComparison.OrdinalIgnoreCase) && !p.EndsWith("plugins", StringComparison.OrdinalIgnoreCase)) sb.AppendLine("PROBLEM: the plugins folder looks wrong. It must be VODKA\\mods or Ignition\\bin\\plugins.");
            string sg = Path.Combine(p, "000-rpf-sigoff.asi");
            sb.AppendLine("000-rpf-sigoff.asi: " + (File.Exists(sg) ? "present" : "MISSING (the game will stop with 0x80000003)"));
            bool vodka = p.EndsWith("mods", StringComparison.OrdinalIgnoreCase);
            if (vodka) sb.AppendLine("ViceHook.dll: " + (File.Exists(Path.Combine(p, "ViceHook.dll")) ? "present" : "MISSING"));
            string lg = Path.Combine(p, "000-rpf-sigoff.log");
            if (File.Exists(lg)) { try { string t = File.ReadAllText(lg); sb.AppendLine("sigoff log: " + (t.Contains("signature check off") ? "signature check is switched off (good)" : "never reported success: the plugin did not patch the game")); } catch { } }
            else sb.AppendLine("sigoff log: not created yet (start the game once)");
            try { string cl = Path.Combine(Path.GetDirectoryName(p), "CHANGELOG.md"); if (File.Exists(cl)) foreach (string l in File.ReadLines(cl)) if (l.StartsWith("## ")) { sb.AppendLine("VODKA: " + l.Substring(3).Split('-')[0].Trim()); break; } } catch { }
        }
        return sb.ToString();
    }

    // Read-only: asks vicerpf to check every translated file against this game. Writes nothing to the game folder.
    string RunCheck(string p, string game, out bool ok)
    {
        ok = false;
        ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(p, "tools", "vicerpf.exe"), "mod check \"" + game + "\" \"" + Path.Combine(p, "mod") + "\"");
        psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
        psi.EnvironmentVariables["VICERPF_NAMES"] = Path.Combine(p, "tools", "names.txt");
        Process pr = Process.Start(psi); StringBuilder o = new StringBuilder();
        pr.OutputDataReceived += delegate (object s2, DataReceivedEventArgs e) { if (e.Data != null) o.AppendLine(e.Data); };
        pr.ErrorDataReceived += delegate (object s2, DataReceivedEventArgs e) { if (e.Data != null) o.AppendLine(e.Data); };
        pr.BeginOutputReadLine(); pr.BeginErrorReadLine();
        bool timedOut = false;
        if (!pr.WaitForExit(150000)) { timedOut = true; try { pr.Kill(); } catch { } pr.WaitForExit(); }
        string t = o.ToString(); Match m = Regex.Match(t, "(\\d+) files: (\\d+) errors");
        int errs = m.Success ? int.Parse(m.Groups[2].Value) : -1;
        if (timedOut) t += "\ntimeout error: the check did not finish in 150 seconds";
        StringBuilder sb = new StringBuilder(); sb.AppendLine("--- compatibility check (read-only, nothing was written to the game) ---");
        sb.AppendLine(timedOut ? "the check did not finish in 150 seconds and was stopped" : m.Success ? m.Value + ", exit code " + pr.ExitCode : "vicerpf could not read this game (exit code " + pr.ExitCode + ")");
        if (!timedOut && errs == 0 && pr.ExitCode == 0) { ok = true; sb.AppendLine("RESULT: the translation files fit this game. NOT verified inside the game itself."); }
        else
        {
            sb.AppendLine("RESULT: NOT compatible.");
            int n = 0; foreach (string l in t.Split('\n')) if (l.ToLowerInvariant().Contains("error") && n++ < 8) sb.AppendLine("  " + (l.Length > 150 ? l.Substring(0, 150) : l.Trim()));
        }
        return sb.ToString();
    }

    // Read-only: asks vicerpf to check every translated file against this game. Writes nothing to the game folder.
    string CompatReport(string game)
    {
        string res;
        try { Extract(); bool ok; res = RunCheck(Path.Combine(temp, "p"), game, out ok); }
        catch (Exception e) { res = "--- compatibility check failed: " + e.Message + " ---\n"; }
        try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
        return res;
    }

    void ShowReport()
    {
        string r = Diagnose();
        Form f = new Form(); f.Text = "پشکنین"; f.ClientSize = new Size(620, 460); f.StartPosition = FormStartPosition.CenterParent; f.BackColor = BGC; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = false; f.MinimizeBox = false;
        TextBox t = new TextBox(); t.Multiline = true; t.ReadOnly = true; t.ScrollBars = ScrollBars.Vertical; t.Text = r.Replace("\n", "\r\n"); t.Left = 16; t.Top = 16; t.Width = 588; t.Height = 380; t.Font = new Font("Consolas", 9.5f); t.BackColor = Color.White; t.ForeColor = INK; t.RightToLeft = RightToLeft.No; f.Controls.Add(t); f.Shown += delegate { t.Select(0, 0); };
        PopBtn c = new PopBtn(); c.Text = "کۆپی کردنی ڕاپۆرت"; c.Fill = CORAL; c.Left = 16; c.Top = 406; c.Width = 188; c.Height = 42; c.FlatStyle = FlatStyle.Flat; c.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        c.Click += delegate { try { Clipboard.SetText(r); c.Text = "کۆپی کرا"; } catch { } };
        f.Controls.Add(c);
        PopBtn k = new PopBtn(); k.Text = "پشکنینی گونجان"; k.Fill = Color.White; k.Left = 216; k.Top = 406; k.Width = 188; k.Height = 42; k.FlatStyle = FlatStyle.Flat; k.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
        k.Click += delegate
        {
            if (busy) { Info("چاوەڕێ بکە تا کارەکەی ئێستا تەواو دەبێت."); return; }
            if (gamePath.Length == 0) { Info("یاریەکە نەدۆزرایەوە."); return; }
            k.Enabled = false; k.Text = "چاوەڕێ بکە (30 چرکە)..."; string gp = gamePath;
            Thread th2 = new Thread(delegate ()
            {
                string cr = CompatReport(gp);
                f.BeginInvoke(new Action(delegate { r = r + "\n" + cr; t.Text = r.Replace("\n", "\r\n"); t.Select(0, 0); k.Text = "پشکنینی گونجان"; k.Enabled = true; }));
            });
            th2.IsBackground = true; th2.Start();
        };
        f.Controls.Add(k);
        PopBtn x = new PopBtn(); x.Text = "داخستن"; x.Fill = Color.White; x.Left = 416; x.Top = 406; x.Width = 188; x.Height = 42; x.FlatStyle = FlatStyle.Flat; x.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold);
        x.Click += delegate { f.Close(); }; f.Controls.Add(x);
        f.ShowDialog(this);
    }

    void CheckUpdate()
    {
        try
        {
            if (UpdateUrl.Length == 0) return;
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            WebClient wc = new WebClient(); wc.Encoding = System.Text.Encoding.UTF8; wc.Headers["User-Agent"] = "GTA6KurdishSetup/" + SetupVer;
            string json = wc.DownloadString(UpdateUrl + (UpdateUrl.Contains("?") ? "&" : "?") + "t=" + DateTime.Now.Ticks);
            Version sv = new Version(Field(json, "setupVersion")), pv = new Version(Field(json, "payloadVersion"));
            Version have; BestPayload(out have);
            if (pv > have)
            {
                string pc = chipText; Color pcc = chipColor;
                Chip("نوێکردنەوەی وەرگێڕان دادەگیرێت...", GOLD);
                Directory.CreateDirectory(CacheDir);
                string tmp = Path.Combine(CacheDir, "payload.tmp"), url = Field(json, "payloadUrl");
                wc.DownloadFile(url, tmp);
                if (!string.Equals(Sha256(tmp), Field(json, "payloadSha256"), StringComparison.OrdinalIgnoreCase)) { File.Delete(tmp); throw new Exception("hash mismatch"); }
                File.Copy(tmp, Path.Combine(CacheDir, "payload-" + pv + ".zip"), true); File.Delete(tmp);
                Log("وەرگێڕانی نوێ (v" + pv + ") ئامادەیە.");
                Chip(pc, pcc);
            }
            if (sv > SetupVer)
            {
                string url = Field(json, "setupUrl"), sha = Field(json, "setupSha256"), notes = Field(json, "notes");
                bool yes = false;
                Invoke(new Action(delegate { yes = Ask(this, "نوێکردنەوە", "وەشانی نوێی دامەزرێنەر هەیە (v" + sv + ").\r\n" + notes + "\r\n\r\nدایبگرم و نوێ بکەمەوە؟", "نوێ بکەرەوە", "دواتر"); }));
                if (yes) SelfUpdate(wc, url, sha);
            }
        }
        catch (Exception e) { try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "GTA6KU-setup.log"), "update check failed: " + e.Message + "\r\n"); } catch { } }
    }

    void SelfUpdate(WebClient wc, string url, string sha)
    {
        Chip("دامەزرێنەری نوێ دادەگیرێت...", GOLD);
        string cur = Application.ExecutablePath, nw = Path.Combine(Path.GetTempPath(), "GTA6-Kurdish-Setup.new.exe");
        wc.DownloadFile(url, nw);
        if (!string.Equals(Sha256(nw), sha, StringComparison.OrdinalIgnoreCase)) { File.Delete(nw); throw new Exception("hash mismatch"); }
        string bat = Path.Combine(Path.GetTempPath(), "gta6ku-update.bat");
        File.WriteAllText(bat, "@echo off\r\nping 127.0.0.1 -n 3 >nul\r\ncopy /y \"" + nw + "\" \"" + cur + "\" >nul\r\nstart \"\" \"" + cur + "\"\r\ndel \"" + nw + "\"\r\ndel \"%~f0\"\r\n");
        ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"" + bat + "\""); psi.CreateNoWindow = true; psi.UseShellExecute = false; Process.Start(psi);
        BeginInvoke(new Action(delegate { Application.Exit(); }));
    }

    [STAThread]
    static void Main(string[] args) { LoadVersion(); if (args.Length == 3 && args[0] == "--compat") { Setup sx = new Setup(); File.WriteAllText(args[2], sx.CompatReport(args[1])); Environment.Exit(0); } if (args.Length == 3 && args[0] == "--probe") { GameProbe q = Probe(args[1]); File.WriteAllText(args[2], q.cd + " " + q.cs + " od=" + q.od + " os=" + q.os + " md=" + q.md + " ms=" + q.ms + " broken=" + q.broken + " stale=" + q.stale + " mod=" + q.mod + " plug=" + NormPlug(args[1])); Environment.Exit(0); } if (args.Length == 2 && args[0] == "--fetch-test") { try { FetchPayload(args[1]); Environment.Exit(0); } catch (Exception e) { File.WriteAllText(args[1] + ".err", e.Message); Environment.Exit(2); } } Application.EnableVisualStyles(); Application.Run(new Setup()); }

    static System.Drawing.Drawing2D.GraphicsPath RR(Rectangle r, int d)
    {
        System.Drawing.Drawing2D.GraphicsPath p = new System.Drawing.Drawing2D.GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.CloseFigure(); return p;
    }

    static void Pop(Graphics g, Rectangle r, int d, Color fill, int off)
    {
        using (System.Drawing.Drawing2D.GraphicsPath sp = RR(new Rectangle(r.X + off, r.Y + off, r.Width, r.Height), d)) g.FillPath(new SolidBrush(INK), sp);
        using (System.Drawing.Drawing2D.GraphicsPath bp = RR(r, d)) { g.FillPath(new SolidBrush(fill), bp); g.DrawPath(new Pen(INK, 3f), bp); }
    }

    PopBtn Btn(string text, Color bg, int y, int w, int h, float size)
    {
        PopBtn b = new PopBtn(); b.Text = text; b.Fill = bg; b.FlatStyle = FlatStyle.Flat; b.FlatAppearance.BorderSize = 0;
        b.Font = new Font("Segoe UI", size, FontStyle.Bold); b.Width = w; b.Height = h; b.Left = (ClientSize.Width - w) / 2; b.Top = y; b.Cursor = Cursors.Hand;
        Controls.Add(b); return b;
    }

    Setup()
    {
        Text = "ژێرنووسی کوردی - GTA VI"; ClientSize = new Size(540, 650); StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; BackColor = BGC; ForeColor = TXT; DoubleBuffered = true;
        Font = new Font("Segoe UI", 10f); RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        using (Stream ls = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")) { logo = Image.FromStream(ls); }
        PictureBox pic = new PictureBox(); pic.Left = 142; pic.Top = 4; pic.Width = 256; pic.Height = 144; pic.SizeMode = PictureBoxSizeMode.Zoom; pic.BackColor = Color.Transparent;
        using (Stream es = Assembly.GetExecutingAssembly().GetManifestResourceStream("egg.gif")) { MemoryStream ms = new MemoryStream(); es.CopyTo(ms); ms.Position = 0; pic.Image = Image.FromStream(ms); }
        Controls.Add(pic);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        bMain = Btn("چاوەڕێ بە...", CORAL, 408, 420, 58, 15f); bMain.Enabled = false;
        bMain.Click += delegate { MainClick(); };
        bar = new Panel(); bar.Left = 60; bar.Top = 540; bar.Width = 420; bar.Height = 14; bar.BackColor = BGC; Controls.Add(bar);
        bar.Paint += delegate (object o, PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.Clear(BGC);
            Rectangle tr = new Rectangle(1, 1, bar.Width - 3, bar.Height - 3);
            using (System.Drawing.Drawing2D.GraphicsPath tp = RR(tr, bar.Height - 3))
            {
                g.FillPath(Brushes.White, tp);
                g.SetClip(tp);
                if (busy) { int w = 140; int x = pos % (bar.Width + w) - w; g.FillRectangle(new SolidBrush(CORAL), x, 0, w, bar.Height); }
                else if (done) g.FillRectangle(new SolidBrush(GREEN), 0, 0, bar.Width, bar.Height);
                g.ResetClip(); g.DrawPath(new Pen(INK, 2f), tp);
            }
        };
        lbLine = new Label(); lbLine.Left = 40; lbLine.Top = 558; lbLine.Width = 460; lbLine.Height = 22; lbLine.ForeColor = MUTED; lbLine.TextAlign = ContentAlignment.MiddleCenter; lbLine.Font = new Font("Segoe UI", 9f); lbLine.RightToLeft = RightToLeft.No; Controls.Add(lbLine);
        cbText = new CheckBox(); cbText.Checked = true; cbText.BackColor = Color.White; cbText.Left = 440; cbText.Top = 312 + 8 + 5; cbText.Width = 22; cbText.Height = 22; cbText.Cursor = Cursors.Hand; Controls.Add(cbText); cbText.BringToFront();
        cbMenu = new CheckBox(); cbMenu.Checked = false; cbMenu.BackColor = Color.White; cbMenu.Left = 440; cbMenu.Top = 312 + 8 + 30 + 5; cbMenu.Width = 22; cbMenu.Height = 22; cbMenu.Cursor = Cursors.Hand; Controls.Add(cbMenu); cbMenu.BringToFront();
        bRemove = new PopBtn(); bRemove.Text = "لابردنی ئەوانەی دیاریکراون"; bRemove.Fill = Color.White; bRemove.Left = 60; bRemove.Top = 478; bRemove.Width = 420; bRemove.Height = 42; bRemove.FlatStyle = FlatStyle.Flat; bRemove.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold); bRemove.Cursor = Cursors.Hand; Controls.Add(bRemove);
        bRemove.Click += delegate { RemoveClick(); };
        Label lbDiag = new Label(); lbDiag.Text = "پشکنین (بۆ ڕاپۆرتی کێشە)"; lbDiag.Left = 40; lbDiag.Top = 586; lbDiag.Width = 460; lbDiag.Height = 24; lbDiag.ForeColor = MUTED; lbDiag.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold); lbDiag.TextAlign = ContentAlignment.MiddleCenter; lbDiag.Cursor = Cursors.Hand; Controls.Add(lbDiag);
        lbDiag.Click += delegate { ShowReport(); }; lbDiag.MouseEnter += delegate { lbDiag.ForeColor = CORAL; }; lbDiag.MouseLeave += delegate { lbDiag.ForeColor = MUTED; };
        Shown += delegate { tm.Interval = 25; tm.Tick += delegate { pos += 7; if (busy) bar.Invalidate(); }; tm.Start(); Thread th = new Thread(AutoDetect); th.IsBackground = true; th.Start(); Thread uth = new Thread(CheckUpdate); uth.IsBackground = true; uth.Start(); };
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        // sticker blob + polka dots behind the egg
        g.FillEllipse(new SolidBrush(BLOB), 150, 8, 240, 136);
        using (Pen bp = new Pen(INK, 3f)) g.DrawEllipse(bp, 150, 8, 240, 136);
        foreach (int[] d in new int[][] { new int[] { 70, 30, 10 }, new int[] { 450, 60, 8 }, new int[] { 96, 96, 6 }, new int[] { 428, 118, 12 }, new int[] { 40, 150, 7 } })
            g.FillEllipse(new SolidBrush(d[2] % 2 == 0 ? CORAL : GOLD), d[0], d[1], d[2], d[2]);
        TextFormatFlags R = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        TextFormatFlags Lf = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        TextRenderer.DrawText(g, "ژێرنووسی کوردی", new Font("Segoe UI", 28f, FontStyle.Bold), new Rectangle(0, 146, 540, 50), INK, R);
        TextRenderer.DrawText(g, "G T A   V I", new Font("Segoe UI", 14f, FontStyle.Bold), new Rectangle(0, 194, 540, 26), CORAL, Lf);
        TextRenderer.DrawText(g, "وەرگێڕانی تەواوی کوردیی سۆرانی بۆ یاریەکە", new Font("Segoe UI", 11f), new Rectangle(0, 224, 540, 26), MUTED, R);
        // status pill
        Font cf = new Font("Segoe UI", 10.5f, FontStyle.Bold); Size sz = TextRenderer.MeasureText(chipText, cf);
        int w = sz.Width + 66, x = (540 - w) / 2, y = 258;
        Pop(g, new Rectangle(x, y, w, 36), 36, Color.White, 3);
        g.FillEllipse(new SolidBrush(chipColor), x + w - 30, y + 12, 12, 12); g.DrawEllipse(new Pen(INK, 1.6f), x + w - 30, y + 12, 12, 12);
        TextRenderer.DrawText(g, chipText, cf, new Rectangle(x + 8, y + 4, w - 44, 28), INK, R);
        // component card
        int rx = 60, ry = 312, rw = 414, rh = 70;
        Pop(g, new Rectangle(rx, ry, rw, rh), 22, Color.White, 5);
        string[] names = new string[] { "وەرگێڕانی کوردیی یاریەکە", "مینیوی مۆد (Kerosene)" };
        for (int k = 0; k < 2; k++)
        {
            int yy = ry + 8 + k * 30;
            TextRenderer.DrawText(g, names[k], new Font("Segoe UI", 10.5f, FontStyle.Bold), new Rectangle(rx + 130, yy, 262, 28), INK, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            Color sc = rowState[k] == 2 ? GREEN : rowState[k] == 1 ? GOLD : MUTED;
            g.FillEllipse(new SolidBrush(sc), rx + 22, yy + 9, 10, 10);
            TextRenderer.DrawText(g, rowText[k], new Font("Segoe UI", 9.5f, FontStyle.Bold), new Rectangle(rx + 36, yy, 180, 28), sc, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
        TextRenderer.DrawText(g, "WiNLAD & DNiLX  -  v" + SetupVer, new Font("Segoe UI", 9f, FontStyle.Bold), new Rectangle(0, ClientSize.Height - 28, 540, 22), MUTED, Lf);
    }

    int[] rowState = new int[] { 0, 0, 0 };
    string[] rowText = new string[] { "...", "...", "..." };
    void RefreshRows()
    {
        bool g1 = gamePath.Length > 0 && File.Exists(Path.Combine(gamePath, "data.rpf.original"));
        bool sg = plugPath.Length > 0 && File.Exists(Path.Combine(plugPath, "000-rpf-sigoff.asi"));
        rowState[0] = g1 ? (sg ? 2 : 1) : 0; rowText[0] = g1 ? (sg ? "دامەزراوە" : "دامەزراوە (پلاگین نییە)") : "دانەمەزراوە";
        bool km = plugPath.Length > 0 && File.Exists(Path.Combine(plugPath, "Kerosene.asi"));
        rowState[1] = km ? 2 : 0; rowText[1] = km ? "دامەزراوە" : "دانەمەزراوە";
        Invalidate(new Rectangle(0, 304, 540, 100));
    }
    void Chip(string t, Color c) { if (InvokeRequired) { BeginInvoke(new Action<string, Color>(Chip), t, c); return; } chipText = t; chipColor = c; Invalidate(new Rectangle(0, 250, 540, 56)); }
    void Log(string s) { if (InvokeRequired) { BeginInvoke(new Action<string>(Log), s); return; } if (s.Length > 70) s = s.Substring(0, 70) + "..."; lbLine.Text = s; try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "GTA6KU-setup.log"), s + "\r\n"); } catch { } }

    // ---------- auto detection ----------
    static bool IsGame(string d)
    {
        try { return File.Exists(Path.Combine(d, "data.rpf")) && File.Exists(Path.Combine(d, "pack", "story000", "story000.rpf")); } catch { return false; }
    }

    static string FindDir(string root, int depth, Predicate<string> ok, DateTime stop)
    {
        if (depth < 0 || DateTime.Now > stop) return null;
        try
        {
            if (ok(root)) return root;
            foreach (string d in Directory.GetDirectories(root))
            {
                string n = Path.GetFileName(d).ToLowerInvariant();
                if (n == "windows" || n == "$recycle.bin" || n == "system volume information" || n == "programdata" || n == "node_modules" || n.StartsWith(".")) continue;
                string r = FindDir(d, depth - 1, ok, stop);
                if (r != null) return r;
            }
        }
        catch { }
        return null;
    }

    void AutoDetect()
    {
        Chip("گەڕان بەدوای یاریەکە...", GOLD);
        string game = null;
        string cfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.skuza.vodka", "launcher-config.json");
        try
        {
            if (File.Exists(cfg))
            {
                Match m = Regex.Match(File.ReadAllText(cfg), "\"gameDir\"\\s*:\\s*\"([^\"]+)\"");
                if (m.Success) { string d = m.Groups[1].Value.Replace("\\\\", "\\"); if (IsGame(d)) game = d; }
            }
        }
        catch { }
        DateTime stop = DateTime.Now.AddSeconds(40);
        if (game == null)
        {
            List<string> roots = new List<string>();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            roots.Add(Path.Combine(home, "Desktop")); roots.Add(Path.Combine(home, "Downloads")); roots.Add(Path.Combine(home, "Documents"));
            foreach (DriveInfo di in DriveInfo.GetDrives())
                if (di.DriveType == DriveType.Fixed && di.IsReady)
                {
                    roots.Add(Path.Combine(di.Name, "XboxGames")); roots.Add(Path.Combine(di.Name, "Games")); roots.Add(Path.Combine(di.Name, "Program Files")); roots.Add(di.Name);
                }
            foreach (string r in roots)
            {
                if (!Directory.Exists(r)) continue;
                game = FindDir(r, r.Length <= 3 ? 3 : 4, IsGame, stop);
                if (game != null) break;
            }
        }
        string plug = null;
        Chip("گەڕان بەدوای VODKA...", GOLD);
        string vd = FindVodka();
        if (vd != null) plug = NormPlug(vd);
        else
        {
            Chip("گەڕان بەدوای Ignition...", GOLD);
            string ign = null; DateTime stop2 = DateTime.Now.AddSeconds(25);
            foreach (DriveInfo di in DriveInfo.GetDrives())
                if (di.DriveType == DriveType.Fixed && di.IsReady)
                {
                    ign = FindDir(di.Name, 3, delegate (string d) { return File.Exists(Path.Combine(d, "Ignition.exe")); }, stop2);
                    if (ign != null) break;
                }
            if (ign != null) plug = NormPlug(ign);
        }
        BeginInvoke(new Action(delegate
        {
            if (game != null) gamePath = game;
            if (plug != null) plugPath = plug;
            found = game != null; installed = found && File.Exists(Path.Combine(game, "data.rpf.original"));
            if (!found) { Chip("یاریەکە نەدۆزرایەوە", RED); bMain.Text = "هەڵبژاردنی فۆڵدەری یاری"; }
            else if (installed) { Chip("ژێرنووسی کوردی دامەزراوە", GREEN); bMain.Text = "دووبارە دامەزراندنەوە"; lbLine.Text = Path.GetFileName(game.TrimEnd('\\')); }
            else { Chip("یاریەکە دۆزرایەوە", GREEN); bMain.Text = "دامەزراندن"; lbLine.Text = Path.GetFileName(game.TrimEnd('\\')); }
            bMain.Enabled = true; RefreshRows();
        }));
    }

    // ---------- actions ----------
    void MainClick()
    {
        if (busy) return;
        if (!found)
        {
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = "فۆڵدەری یاریەکە هەڵبژێرە (ئەو فۆڵدەرەی data.rpf ی تێدایە)";
                if (d.ShowDialog() == DialogResult.OK)
                {
                    if (!IsGame(d.SelectedPath)) { Info("ئەم فۆڵدەرە یاریەکە نییە (data.rpf و pack\\story000\\story000.rpf نەدۆزرانەوە)."); return; }
                    gamePath = d.SelectedPath; found = true; installed = File.Exists(Path.Combine(gamePath, "data.rpf.original"));
                    Chip("یاریەکە دۆزرایەوە", GREEN); bMain.Text = installed ? "دووبارە دامەزراندنەوە" : "دامەزراندن"; lbLine.Text = Path.GetFileName(gamePath);
                }
            }
            return;
        }
        Go(true);
    }

    void RemoveClick()
    {
        if (busy || !found) return;
        if (!Ask(this, "لابردن", "ئەمانە لادەبرێن: " + (cbText.Checked ? "وەرگێڕانی کوردی (فایلی ڕەسەنی یاریەکە دەگەڕێتەوە)  " : "") + (cbMenu.Checked ? "مینیوی مۆد (Kerosene)" : "") + "\r\nبەردەوام دەبیت؟", "بەڵێ، لایببە", "نەخێر")) return;
        Go(false);
    }

    // Themed message boxes (Kurdish buttons, same look as the window).
    static bool Ask(IWin32Window owner, string title, string text, string yes, string no)
    {
        Form f = new Form(); f.Text = title; f.StartPosition = FormStartPosition.CenterParent; f.FormBorderStyle = FormBorderStyle.FixedDialog; f.MaximizeBox = false; f.MinimizeBox = false; f.ShowInTaskbar = false;
        f.BackColor = BGC; f.RightToLeft = RightToLeft.Yes; f.RightToLeftLayout = false; f.ClientSize = new Size(480, 100);
        Label l = new Label(); l.Text = text; l.Left = 24; l.Top = 22; l.Width = 432; l.AutoSize = false; l.ForeColor = INK; l.Font = new Font("Segoe UI", 11f);
        Size sz = TextRenderer.MeasureText(text, l.Font, new Size(432, 2000), TextFormatFlags.WordBreak | TextFormatFlags.RightToLeft); l.Height = sz.Height + 6; f.Controls.Add(l);
        int by = l.Top + l.Height + 22; bool res = false; int bw = no != null ? 212 : 432;
        PopBtn y = new PopBtn(); y.Text = yes; y.Fill = CORAL; y.FlatStyle = FlatStyle.Flat; y.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold); y.Left = 24; y.Top = by; y.Width = bw; y.Height = 42; y.Click += delegate { res = true; f.Close(); }; f.Controls.Add(y);
        if (no != null) { PopBtn n = new PopBtn(); n.Text = no; n.Fill = Color.White; n.FlatStyle = FlatStyle.Flat; n.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold); n.Left = 244; n.Top = by; n.Width = 212; n.Height = 42; n.Click += delegate { f.Close(); }; f.Controls.Add(n); }
        f.ClientSize = new Size(480, by + 42 + 22); f.ShowDialog(owner); return res;
    }

    void Info(string text) { Ask(this, "GTA VI", text, "باشە", null); }

    string AskPlugins()
    {
        if (plugPath.Length > 0 && Directory.Exists(plugPath)) { plugPath = NormPlug(plugPath); return plugPath; }
        using (FolderBrowserDialog d = new FolderBrowserDialog())
        {
            d.Description = "VODKA یان Ignition نەدۆزرایەوە. فۆڵدەری VODKA (ئەو فۆڵدەرەی vodka.exe ی تێدایە) یان Ignition هەڵبژێرە.";
            if (d.ShowDialog() == DialogResult.OK) { plugPath = NormPlug(d.SelectedPath); return plugPath; }
        }
        return null;
    }

    void Go(bool install)
    {
        string run = RunningGame();
        if (run != null) { Info("ئەمە کراوەیە: " + run + "\r\nیاریەکە و VODKA/Ignition دابخە و دووبارە هەوڵ بدەرەوە."); return; }
        string plug = AskPlugins(); if (plug == null) return;
        if (install && cbText.Checked)
        {
            GameProbe gp = Probe(gamePath);
            if (gp.broken) { Info("یاریەکەت لە دۆخێکی تێکچوودایە: تەنها یەکێک لە فایلە ڕەسەنەکان (`.original`) ماوە.\r\nبەبێ ئەوەی هیچ شتێک بگۆڕدرێت، پێویستە فایلی data.rpf و story000.rpf لە سەرچاوەی ڕەسەنی یاریەکەت دووبارە کۆپی بکەیتەوە، دواتر دووبارە هەوڵ بدەرەوە."); return; }
            if (!KnownOk(gp.od, gp.os))
            { Info("ئەم وەرگێڕانە تەنها بۆ یاریی Xbox 1.0.2.1 دروست کراوە و یاریەکەی تۆ وەشانێکی تر یان کۆپییەکی تایبەتە (Recomp و هاوشێوەکانی).\r\ndata.rpf: " + gp.od.ToString("N0") + "  |  story000.rpf: " + gp.os.ToString("N0") + "\r\nبۆ پاراستنی یاریەکەت، هیچ شتێک دانامەزرێت."); return; }
        }
        string game = gamePath; bool menu = cbMenu.Checked, text = cbText.Checked;
        if (!text && !menu) { Info("لانیکەم یەک بەش دیاری بکە."); busy = false; return; }
        busy = true; done = false; bMain.Enabled = false; bRemove.Enabled = false; Chip(install ? "دامەزراندن بەردەوامە..." : "لابردن بەردەوامە...", GOLD);
        Thread th = new Thread(delegate ()
        {
            bool ok = true;
            try { Work(game, plug, install, text, menu, false); }
            catch (Exception e) { CleanBuild(); try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { } ok = false; Log("هەڵە: " + e.Message); Chip("هەڵەیەک ڕوویدا", RED); }
            BeginInvoke(new Action(delegate
            {
                busy = false; done = ok; bar.Invalidate(); bMain.Enabled = true; bRemove.Enabled = true; RefreshRows();
                if (ok) { installed = install; Chip(install ? "تەواو بوو! زمانی یاری بکە بە English" : "لابرا", GREEN); bMain.Text = install ? "دووبارە دامەزراندنەوە" : "دامەزراندن"; }
                else Info(lbLine.Text);
            }));
        });
        th.IsBackground = true; th.Start();
    }

    static string RunningGame()
    {
        foreach (string n in new string[] { "vodka", "game_scarlett_master", "larp", "Ignition" })
            if (Process.GetProcessesByName(n).Length > 0) return n + ".exe";
        return null;
    }

    void Extract()
    {
        if (Directory.Exists(temp)) Directory.Delete(temp, true);
        Directory.CreateDirectory(temp);
        string zip = Path.Combine(temp, "payload.zip");
        Version pv; string cached = BestPayload(out pv);
        if (cached != null) { File.Copy(cached, zip, true); Log("وەرگێڕانی نوێکراوە بەکار دێت (v" + pv + ")."); }
        else
        {
            Stream es = Assembly.GetExecutingAssembly().GetManifestResourceStream("payload.zip");
            if (es != null) { using (es) using (FileStream f = File.Create(zip)) es.CopyTo(f); }
            else DownloadPayload(zip);
        }
        Log("دەرهێنانی فایلەکان...");
        ZipFile.ExtractToDirectory(zip, Path.Combine(temp, "p"));
        File.Delete(zip);
    }

    static void CopyDir(string a, string b)
    {
        Directory.CreateDirectory(b);
        foreach (string f in Directory.GetFiles(a)) File.Copy(f, Path.Combine(b, Path.GetFileName(f)), true);
        foreach (string d in Directory.GetDirectories(a)) CopyDir(d, Path.Combine(b, Path.GetFileName(d)));
    }

    string buildDirUsed;

    static long DirSize(string d) { long n = 0; foreach (string f in Directory.GetFiles(d, "*", SearchOption.AllDirectories)) { try { n += new FileInfo(f).Length; } catch { } } return n; }

    // The new archives are built on the SAME drive as the game, so nothing is copied across drives and the C: drive is left alone.
    static string ChooseBuildDir(string game, string tempFallback)
    {
        string g = game.TrimEnd('\\');
        List<string> cands = new List<string>();
        try { string par = Path.GetDirectoryName(g); if (!string.IsNullOrEmpty(par)) cands.Add(Path.Combine(par, "GTA6KU-build")); } catch { }
        cands.Add(Path.Combine(g, "GTA6KU-build"));
        foreach (string c in cands)
        {
            try { if (Directory.Exists(c)) Directory.Delete(c, true); Directory.CreateDirectory(c); File.WriteAllText(Path.Combine(c, "t.txt"), "x"); File.Delete(Path.Combine(c, "t.txt")); return c; } catch { }
        }
        return Path.Combine(tempFallback, "out");
    }

    void CleanBuild() { try { if (buildDirUsed != null && Directory.Exists(buildDirUsed)) Directory.Delete(buildDirUsed, true); } catch { } }

    void Work(string game, string plug, bool install, bool text, bool menu, bool leo)
    {
        string p = Path.Combine(temp, "p");
        string data = Path.Combine(game, "data.rpf"), story = Path.Combine(game, "pack", "story000", "story000.rpf");
        if (install) Extract();
        if (text)
        {
            if (install)
            {
                Chip("پشکنینی گونجانی فایلەکان (30 چرکە)...", GOLD); Log("پشکنینی گونجانی فایلەکان لەگەڵ یاریەکەت (تەنها خوێندنەوە)...");
                bool cok; string crep = RunCheck(p, game, out cok);
                if (!cok) { try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "GTA6KU-setup.log"), crep + "\r\n"); } catch { } throw new Exception("فایلەکانی وەرگێڕان لەگەڵ ئەم یاریە ناگونجێن (پشکنین شکستی هێنا). هیچ شتێک نەگۆڕدرا. «پشکنین» بکە و ڕاپۆرتەکە بنێرە."); }
                Chip("دامەزراندن بەردەوامە...", GOLD);
                long need = 22L * 1024 * 1024 * 1024;
                if (new DriveInfo(Path.GetPathRoot(game)).AvailableFreeSpace < need) throw new Exception("شوێنی بەتاڵی 22 GB پێویستە لەسەر دیسکی یاریەکە.");
                string bdir = ChooseBuildDir(game, temp); buildDirUsed = bdir;
                if (!string.Equals(Path.GetPathRoot(bdir), Path.GetPathRoot(game), StringComparison.OrdinalIgnoreCase) && new DriveInfo(Path.GetPathRoot(bdir)).AvailableFreeSpace < need) throw new Exception("شوێنی بەتاڵی 22 GB پێویستە لەسەر دیسکی " + Path.GetPathRoot(bdir) + " (فۆڵدەری کاتی).");
                GameProbe gp0 = Probe(game);
                if (gp0.stale) { Log("یاری دوای دامەزراندنەکەی پێشوو نوێ کراوەتەوە: فایلی ڕەسەنی کۆن دەسڕدرێتەوە و فایلە نوێیەکانی یاری بەکار دێن."); try { File.Delete(data + ".original"); File.Delete(story + ".original"); File.Delete(data + ".kurdish"); } catch { } }
                else
                {
                    if (File.Exists(data + ".original")) { File.Copy(data + ".original", data, true); File.Delete(data + ".original"); }
                    if (File.Exists(story + ".original")) { File.Copy(story + ".original", story, true); File.Delete(story + ".original"); }
                }
                Log("دروستکردنی data.rpf و story000.rpf... ئەمە چەند خولەکێک دەخایەنێت.");
                string outd = buildDirUsed;
                ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(p, "tools", "vicerpf.exe"), "mod pack \"" + game + "\" \"" + Path.Combine(p, "mod") + "\" -o \"" + outd + "\"");
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                psi.EnvironmentVariables["VICERPF_NAMES"] = Path.Combine(p, "tools", "names.txt");
                Process pr = Process.Start(psi);
                pr.OutputDataReceived += delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                pr.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                pr.BeginOutputReadLine(); pr.BeginErrorReadLine();
                bool buildDone = false; string od1 = outd;
                Thread mon = new Thread(delegate () { while (!buildDone) { try { double gb = DirSize(od1) / 1073741824.0; Chip("دروستکردن: " + gb.ToString("0.0") + " GB لە نزیکەی 19 GB", GOLD); } catch { } Thread.Sleep(3000); } });
                mon.IsBackground = true; mon.Start();
                pr.WaitForExit(); buildDone = true;
                Chip("پشکنین و گۆڕینی فایلەکان...", GOLD);
                string nd = Path.Combine(outd, "data.rpf"), ns = Path.Combine(outd, "pack", "story000", "story000.rpf");
                if (pr.ExitCode != 0 || !File.Exists(nd)) throw new Exception("بنیاتنانی شکستی هێنا. هیچ شتێک لە یاریەکە نەگۆڕدرا.");
                long od0 = Sz(data), os0 = Sz(story);
                if (Sz(nd) < od0 * 9 / 10 || (File.Exists(ns) && Sz(ns) < os0 * 9 / 10)) throw new Exception("فایلی بنیاتنراو ناتەواوە (کورتتر لە ڕەسەنەکە). هیچ شتێک نەگۆڕدرا. شوێنی بەتاڵ و دیسکەکە بپشکنە، پاشان دووبارە هەوڵ بدەرەوە.");
                File.Move(data, data + ".original"); File.Move(nd, data);
                if (File.Exists(ns)) { File.Move(story, story + ".original"); File.Move(ns, story); }
                try { File.WriteAllText(data + ".kurdish", Sz(data) + " " + Sz(story)); } catch { }
                File.Copy(Path.Combine(p, "plugins", "000-rpf-sigoff.asi"), Path.Combine(plug, "000-rpf-sigoff.asi"), true);
                Log("وەرگێڕانی کوردی دامەزرا. زمانی یاریەکە بکە بە English.");
            }
            else
            {
                GameProbe gr = Probe(game);
                if (gr.stale)
                {
                    Log("یاری دوای دامەزراندنەکەی پێشوو نوێ کراوەتەوە. فایلی ڕەسەنی کۆن دەسڕدرێتەوە و فایلە نوێیەکانی یاری وەک خۆیان دەمێنن.");
                    try { File.Delete(data + ".original"); File.Delete(story + ".original"); File.Delete(data + ".kurdish"); } catch { }
                }
                else
                {
                    if (File.Exists(data + ".original")) { File.Copy(data + ".original", data, true); File.Delete(data + ".original"); Log("data.rpf ی ڕەسەن گەڕایەوە."); } else Log("data.rpf.original نەدۆزرایەوە.");
                    if (File.Exists(story + ".original")) { File.Copy(story + ".original", story, true); File.Delete(story + ".original"); Log("story000.rpf ی ڕەسەن گەڕایەوە."); } else Log("story000.rpf.original نەدۆزرایەوە.");
                    try { File.Delete(data + ".kurdish"); } catch { }
                }
                string sg = Path.Combine(plug, "000-rpf-sigoff.asi"); if (File.Exists(sg)) File.Delete(sg);
            }
        }
        if (menu)
        {
            if (install) { File.Copy(Path.Combine(p, "kerosene", "Kerosene.asi"), Path.Combine(plug, "Kerosene.asi"), true); CopyDir(Path.Combine(p, "kerosene", "Kerosene"), Path.Combine(plug, "Kerosene")); Log("مینیوی مۆد (Kerosene) دامەزرا."); }
            else
            {
                string a = Path.Combine(plug, "Kerosene.asi"); if (File.Exists(a)) File.Delete(a);
                string d = Path.Combine(plug, "Kerosene"); if (Directory.Exists(d)) Directory.Delete(d, true);
                Log("مینیوی مۆد لابرا.");
            }
        }
        try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
        CleanBuild();
        Log("تەواو بوو.");
    }
}

class PopBtn : Button
{
    public Color Fill = Color.FromArgb(255, 46, 147), Ink = Color.FromArgb(44, 16, 58);
    bool down, hover;
    public PopBtn() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs pe)
    {
        Graphics g = pe.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Parent != null ? Parent.BackColor : Color.White);
        int d = Height - 2;
        Rectangle body = new Rectangle(1, 1, Width - 3, Height - 3);
        System.Drawing.Drawing2D.GraphicsPath bp = new System.Drawing.Drawing2D.GraphicsPath();
        bp.AddArc(body.X, body.Y, d, d, 180, 90); bp.AddArc(body.Right - d, body.Y, d, d, 270, 90); bp.AddArc(body.Right - d, body.Bottom - d, d, d, 0, 90); bp.AddArc(body.X, body.Bottom - d, d, d, 90, 90); bp.CloseFigure();
        bool light = Fill.GetBrightness() > 0.8f;
        Color f = !Enabled ? Color.FromArgb(214, 206, 220) : down ? ControlPaint.Dark(Fill, 0.12f) : hover ? (light ? Color.FromArgb(255, 235, 245) : ControlPaint.Dark(Fill, 0.05f)) : Fill;
        g.FillPath(new SolidBrush(f), bp);
        if (light) g.DrawPath(new Pen(Ink, 2f), bp);
        Color tc = light ? Ink : Color.White;
        TextRenderer.DrawText(g, Text, Font, body, tc, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
    }
}
