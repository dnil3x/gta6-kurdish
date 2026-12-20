using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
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
                Invoke(new Action(delegate { yes = MessageBox.Show("وەشانی نوێی دامەزرێنەر هەیە (v" + sv + ").\r\n" + notes + "\r\nدایبگرم و نوێ بکەمەوە؟", "نوێکردنەوە", MessageBoxButtons.YesNo) == DialogResult.Yes; }));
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
    static void Main(string[] args) { LoadVersion(); if (args.Length == 2 && args[0] == "--fetch-test") { try { FetchPayload(args[1]); Environment.Exit(0); } catch (Exception e) { File.WriteAllText(args[1] + ".err", e.Message); Environment.Exit(2); } } Application.EnableVisualStyles(); Application.Run(new Setup()); }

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
        Text = "ژێرنووسی کوردی - GTA VI"; ClientSize = new Size(540, 624); StartPosition = FormStartPosition.CenterScreen;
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
        string plug = null, local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        string vodka = Path.Combine(local, "VODKA");
        if (File.Exists(Path.Combine(vodka, "vodka.exe"))) plug = Path.Combine(vodka, "mods");
        else
        {
            Chip("گەڕان بەدوای VODKA...", GOLD);
            string ign = null; DateTime stop2 = DateTime.Now.AddSeconds(25);
            foreach (DriveInfo di in DriveInfo.GetDrives())
                if (di.DriveType == DriveType.Fixed && di.IsReady)
                {
                    ign = FindDir(di.Name, 3, delegate (string d) { return File.Exists(Path.Combine(d, "Ignition.exe")); }, stop2);
                    if (ign != null) break;
                }
            if (ign != null) plug = Path.Combine(ign, "bin", "plugins");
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
                    if (!IsGame(d.SelectedPath)) { MessageBox.Show("ئەم فۆڵدەرە یاریەکە نییە (data.rpf و pack\\story000\\story000.rpf نەدۆزرانەوە)."); return; }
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
        if (MessageBox.Show("ئەمانە لادەبرێن: " + (cbText.Checked ? "وەرگێڕانی کوردی (فایلی ڕەسەنی یاریەکە دەگەڕێتەوە)  " : "") + (cbMenu.Checked ? "مینیوی مۆد (Kerosene)" : "") + "\r\nبەردەوام دەبیت؟", "لابردن", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        Go(false);
    }

    string AskPlugins()
    {
        if (plugPath.Length > 0 && Directory.Exists(plugPath)) return plugPath;
        using (FolderBrowserDialog d = new FolderBrowserDialog())
        {
            d.Description = "VODKA یان Ignition نەدۆزرایەوە. فۆڵدەری پلاگینەکان هەڵبژێرە (VODKA\\mods یان Ignition\\bin\\plugins).";
            if (d.ShowDialog() == DialogResult.OK) { plugPath = d.SelectedPath; return plugPath; }
        }
        return null;
    }

    void Go(bool install)
    {
        string run = RunningGame();
        if (run != null) { MessageBox.Show("ئەمە کراوەیە: " + run + "\r\nیاریەکە و VODKA/Ignition دابخە و دووبارە هەوڵ بدەرەوە."); return; }
        string plug = AskPlugins(); if (plug == null) return;
        string game = gamePath; bool menu = cbMenu.Checked, text = cbText.Checked;
        if (!text && !menu) { MessageBox.Show("لانیکەم یەک بەش دیاری بکە."); busy = false; return; }
        busy = true; done = false; bMain.Enabled = false; bRemove.Enabled = false; Chip(install ? "دامەزراندن بەردەوامە..." : "لابردن بەردەوامە...", GOLD);
        Thread th = new Thread(delegate ()
        {
            bool ok = true;
            try { Work(game, plug, install, text, menu, false); }
            catch (Exception e) { ok = false; Log("هەڵە: " + e.Message); Chip("هەڵەیەک ڕوویدا", RED); }
            BeginInvoke(new Action(delegate
            {
                busy = false; done = ok; bar.Invalidate(); bMain.Enabled = true; bRemove.Enabled = true; RefreshRows();
                if (ok) { installed = install; Chip(install ? "تەواو بوو! زمانی یاری بکە بە English" : "لابرا", GREEN); bMain.Text = install ? "دووبارە دامەزراندنەوە" : "دامەزراندن"; }
                else MessageBox.Show(lbLine.Text);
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

    void Work(string game, string plug, bool install, bool text, bool menu, bool leo)
    {
        string p = Path.Combine(temp, "p");
        string data = Path.Combine(game, "data.rpf"), story = Path.Combine(game, "pack", "story000", "story000.rpf");
        if (install) Extract();
        if (text)
        {
            if (install)
            {
                long need = 22L * 1024 * 1024 * 1024;
                if (new DriveInfo(Path.GetPathRoot(game)).AvailableFreeSpace < need) throw new Exception("شوێنی بەتاڵی 22 GB پێویستە لەسەر دیسکی یاریەکە.");
                if (File.Exists(data + ".original")) { File.Copy(data + ".original", data, true); File.Delete(data + ".original"); }
                if (File.Exists(story + ".original")) { File.Copy(story + ".original", story, true); File.Delete(story + ".original"); }
                Log("دروستکردنی data.rpf و story000.rpf... ئەمە چەند خولەکێک دەخایەنێت.");
                string outd = Path.Combine(temp, "out");
                ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(p, "tools", "vicerpf.exe"), "mod pack \"" + game + "\" \"" + Path.Combine(p, "mod") + "\" -o \"" + outd + "\"");
                psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
                psi.EnvironmentVariables["VICERPF_NAMES"] = Path.Combine(p, "tools", "names.txt");
                Process pr = Process.Start(psi);
                pr.OutputDataReceived += delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                pr.ErrorDataReceived += delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) Log(e.Data); };
                pr.BeginOutputReadLine(); pr.BeginErrorReadLine(); pr.WaitForExit();
                string nd = Path.Combine(outd, "data.rpf"), ns = Path.Combine(outd, "pack", "story000", "story000.rpf");
                if (pr.ExitCode != 0 || !File.Exists(nd)) throw new Exception("بنیاتنانی شکستی هێنا. هیچ شتێک لە یاریەکە نەگۆڕدرا.");
                File.Move(data, data + ".original"); File.Move(nd, data);
                if (File.Exists(ns)) { File.Move(story, story + ".original"); File.Move(ns, story); }
                File.Copy(Path.Combine(p, "plugins", "000-rpf-sigoff.asi"), Path.Combine(plug, "000-rpf-sigoff.asi"), true);
                Log("وەرگێڕانی کوردی دامەزرا. زمانی یاریەکە بکە بە English.");
            }
            else
            {
                if (File.Exists(data + ".original")) { File.Copy(data + ".original", data, true); File.Delete(data + ".original"); Log("data.rpf ی ڕەسەن گەڕایەوە."); } else Log("data.rpf.original نەدۆزرایەوە.");
                if (File.Exists(story + ".original")) { File.Copy(story + ".original", story, true); File.Delete(story + ".original"); Log("story000.rpf ی ڕەسەن گەڕایەوە."); } else Log("story000.rpf.original نەدۆزرایەوە.");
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
