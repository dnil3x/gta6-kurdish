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
    string gamePath = "", plugPath = "", chipText = "فۆڵدەری یاری و لانچەر هەڵبژێرە", subLine = "";
    Color chipColor = Color.FromArgb(235, 140, 0);
    CheckBox cbMenu, cbText;
    PopBtn bMain, bRemove, bSwitch, bGame, bPlug;
    Label lbMore, lbLine;
    Panel bar, extra;
    Image logo;
    System.Windows.Forms.Timer tm = new System.Windows.Forms.Timer();
    bool busy, done; int pos;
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
                    try { Version fv = new Version(Path.GetFileNameWithoutExtension(f).Substring(8)); if (fv > v || (fv == v && best == null)) { v = fv; best = f; } } catch { }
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

    // A copy that was cut off keeps its full size on disk but ends in zeros, so the header, the end and samples of the content are read too.
    static bool Intact(string f)
    {
        try
        {
            using (FileStream h = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            {
                byte[] b = new byte[4096]; if (h.Length < 1048576 || h.Read(b, 0, 4) != 4 || b[0] != 0x39 || b[1] != 0x46 || b[2] != 0x50 || b[3] != 0x52) return false;
                h.Position = h.Length - b.Length; if (Blank(h, b)) return false;
                int zero = 0; for (int i = 1; i < 100; i++) { h.Position = h.Length / 100 * i; if (Blank(h, b)) zero++; }
                return zero <= 20;
            }
        }
        catch { return false; }
    }

    static bool Blank(FileStream h, byte[] b)
    {
        int n = 0, r; while (n < b.Length && (r = h.Read(b, n, b.Length - n)) > 0) n += r;
        for (int i = 0; i < n; i++) if (b[i] != 0) return false;
        return true;
    }

    // The untouched release: known sizes and readable content. Nothing is ever deleted unless such a pair stays in the game folder.
    static bool GoodPair(string data, string story) { return KnownOk(Sz(data), Sz(story)) && Intact(data) && Intact(story); }

    static void FlushFile(string f) { using (FileStream h = new FileStream(f, FileMode.Open, FileAccess.ReadWrite, FileShare.Read)) h.Flush(true); }

    static void Recycle(string f) { Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin); }

    static long Sz(string p) { try { return File.Exists(p) ? new FileInfo(p).Length : -1; } catch { return -1; } }
    static string Mb(long b) { return b < 0 ? "missing" : b.ToString("N0") + " bytes (" + (b / 1048576.0).ToString("0.0") + " MB)"; }

    class GameProbe { public long cd, cs, od, os, md = -1, ms = -1, omd = -1, oms = -1; public bool broken, stale, half, mod, marker; public char dm, sm; }

    // State of one archive. While Kurdish is active the English file is kept as X.original; while English is active the Kurdish file is kept as X.ku.
    // K = Kurdish active, E = English active, X = a switch was interrupted, R = only X.original is left, N = nothing of ours, M = missing
    static char Mode(string f)
    {
        bool m = File.Exists(f), o = File.Exists(f + ".original"), k = File.Exists(f + ".ku");
        if (m) return o ? 'K' : k ? 'E' : 'N';
        return o ? (k ? 'X' : 'R') : 'M';
    }

    static string DataOf(string game) { return Path.Combine(game, "data.rpf"); }
    static string StoryOf(string game) { return Path.Combine(game, "pack", "story000", "story000.rpf"); }

    // Looks at the game folder: current files, .original/.ku files and the marker written by our last install.
    static GameProbe Probe(string game)
    {
        GameProbe g = new GameProbe(); string data = DataOf(game), story = StoryOf(game);
        g.cd = Sz(data); g.cs = Sz(story); long d0 = Sz(data + ".original"), s0 = Sz(story + ".original");
        g.dm = Mode(data); g.sm = Mode(story);
        try
        {
            string mk = data + ".kurdish";
            if (File.Exists(mk))
            {
                string[] a = File.ReadAllText(mk).Trim().Split(' '); g.md = long.Parse(a[0]); g.ms = long.Parse(a[1]); g.marker = true;
                if (a.Length >= 4) { g.omd = long.Parse(a[2]); g.oms = long.Parse(a[3]); }
            }
        }
        catch { }
        bool k = g.dm == 'K' && g.sm == 'K', e = g.dm == 'E' && g.sm == 'E';
        g.mod = k || e || (Switchable(g.dm) && Switchable(g.sm));
        g.broken = !g.mod && (d0 >= 0) != (s0 >= 0);
        // the game was updated or replaced after our install
        // (a file with the size of its .original is a copy of it that an older setup may have left unfinished: the .original is the good one)
        if (k && g.md >= 0)
        {
            g.stale = (g.cd != g.md && g.cd != d0) || (g.cs != g.ms && g.cs != s0);
            g.half = !g.stale && (g.cd != g.md || g.cs != g.ms);
        }
        else if (e) g.stale = g.omd >= 0 && (g.cd != g.omd || g.cs != g.oms);
        g.od = (!g.stale && d0 >= 0) ? d0 : g.cd; g.os = (!g.stale && s0 >= 0) ? s0 : g.cs;
        return g;
    }

    // An install or removal that stopped half way: the untouched files are still there, one as X.original and one in place.
    // They are recognised by the exact sizes of the known release, so nothing is guessed.
    static bool CanRepair(string game)
    {
        GameProbe g = Probe(game); if (!g.broken && g.dm != 'R' && g.sm != 'R') return false;
        string d = DataOf(game), t = StoryOf(game);
        return GoodPair(File.Exists(d + ".original") ? d + ".original" : d, File.Exists(t + ".original") ? t + ".original" : t);
    }

    static void Repair(string game)
    {
        if (!CanRepair(game)) return;
        foreach (string f in new string[] { DataOf(game), StoryOf(game) })
        {
            if (!File.Exists(f + ".original")) continue;
            // the changed file is only dropped after the untouched one is back in place
            string aside = f + ".ku"; if (File.Exists(aside)) File.Delete(aside);
            if (File.Exists(f)) File.Move(f, aside);
            try { File.Move(f + ".original", f); } catch { if (File.Exists(aside) && !File.Exists(f)) File.Move(aside, f); throw; }
        }
        if (GoodPair(DataOf(game), StoryOf(game))) { DropParked(DataOf(game), StoryOf(game)); File.Delete(DataOf(game) + ".kurdish"); }
    }

    static bool Switchable(char c) { return c == 'K' || c == 'E' || c == 'X'; }

    // ---------- language switch: renames only, both language files stay on the disk ----------
    static void ToEnglish(string f)
    {
        char m = Mode(f);
        if (m == 'K') { if (File.Exists(f + ".ku")) File.Delete(f + ".ku"); File.Move(f, f + ".ku"); File.Move(f + ".original", f); }
        else if (m == 'X') File.Move(f + ".original", f);
    }

    static void ToKurdish(string f)
    {
        char m = Mode(f);
        if (m == 'E') { File.Move(f, f + ".original"); File.Move(f + ".ku", f); }
        else if (m == 'X') File.Move(f + ".ku", f);
    }

    static void SwitchLanguage(string game, bool kurdish)
    {
        GameProbe g = Probe(game); string data = DataOf(game), story = StoryOf(game);
        if (!g.mod) throw new Exception("مۆدەکەمان لەم فۆڵدەرەدا دانەمەزراوە.");
        if (g.stale) throw new Exception("فایلەکانی یاری دوای دامەزراندن گۆڕاون (نوێکردنەوە). «دووبارە دامەزراندنەوە» بکە.");
        if (!kurdish && !(Intact(g.dm == 'E' ? data : data + ".original") && Intact(g.sm == 'E' ? story : story + ".original"))) throw new Exception("فایلە ڕەسەنەکان ناتەواون. هیچ شتێک نەگۆڕدرا.");
        if (kurdish && g.md >= 0 && ((g.dm != 'K' && Sz(data + ".ku") != g.md) || (g.sm != 'K' && Sz(story + ".ku") != g.ms))) throw new Exception("فایلە کوردییەکان تەواو نین. «دووبارە دامەزراندنەوە» بکە.");
        if (kurdish && !(Intact(g.dm == 'K' ? data : data + ".ku") && Intact(g.sm == 'K' ? story : story + ".ku"))) throw new Exception("فایلە کوردییەکان تەواو نین. «دووبارە دامەزراندنەوە» بکە.");
        bool wasK = !g.half && g.dm == 'K' && g.sm == 'K';
        if (wasK) File.WriteAllText(data + ".kurdish", g.cd + " " + g.cs + " " + Sz(data + ".original") + " " + Sz(story + ".original"));
        try { if (kurdish) { ToKurdish(data); ToKurdish(story); } else { ToEnglish(data); ToEnglish(story); } }
        catch
        {
            // never leave one file in each language: undo what was done
            try { if (kurdish) { ToEnglish(data); ToEnglish(story); } else { ToKurdish(data); ToKurdish(story); } } catch { }
            throw;
        }
    }

    // ---------- ownership: is this really our work? ----------
    const string ListName = "GTA6-Kurdish.files.txt", SigName = "000-rpf-sigoff.asi", SigDll = "000-kurdish-sigoff.dll", MenuName = "Kerosene.asi", Backup = ".before-kurdish";

    static Dictionary<string, string> ReadList(string plug)
    {
        Dictionary<string, string> r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            string f = Path.Combine(plug, ListName);
            if (File.Exists(f)) foreach (string l in File.ReadAllLines(f)) { int i = l.IndexOf('\t'); if (i == 64 && SafeRel(l.Substring(i + 1))) r[l.Substring(i + 1)] = l.Substring(0, i); }
        }
        catch { }
        return r;
    }

    // Only the plugin and menu files can ever be listed; anything else in the list is ignored.
    static bool SafeRel(string rel)
    {
        if (rel.Contains("..") || rel.Contains(":")) return false;
        return IsSig(rel) || rel.Equals(MenuName, StringComparison.OrdinalIgnoreCase) || rel.StartsWith("Kerosene\\", StringComparison.OrdinalIgnoreCase);
    }

    static void WriteList(string plug, Dictionary<string, string> list)
    {
        string f = Path.Combine(plug, ListName);
        if (list.Count == 0) { if (File.Exists(f)) File.Delete(f); return; }
        List<string> l = new List<string>(); foreach (KeyValuePair<string, string> e in list) l.Add(e.Value + "\t" + e.Key);
        File.WriteAllLines(f, l.ToArray());
    }

    static bool IsSig(string rel) { return rel.Equals(SigName, StringComparison.OrdinalIgnoreCase) || rel.Equals(SigDll, StringComparison.OrdinalIgnoreCase); }

    static bool OwnsSig(string plug) { return OwnsSig(plug, SigName) || OwnsSig(plug, SigDll); }

    // Both copies: the .dll is loaded early by the launcher itself, the .asi by plugin hosts such as ViceHook.
    static bool SigReady(string plug) { return OwnsSig(plug, SigName) && OwnsSig(plug, SigDll); }

    static bool OwnsSig(string plug, string name)
    {
        if (plug.Length == 0) return false; string f = Path.Combine(plug, name); if (!File.Exists(f)) return false;
        try
        {
            string h; if (ReadList(plug).TryGetValue(name, out h) && string.Equals(h, Sha256(f), StringComparison.OrdinalIgnoreCase)) return true;
            // installs made before the list existed: the plugin carries its own name
            if (new FileInfo(f).Length > 5000000) return false; byte[] b = File.ReadAllBytes(f);
            return Encoding.ASCII.GetString(b).Contains("rpf_sigoff loaded") || Encoding.ASCII.GetString(b).Replace("\0", "").Contains("rpf_sigoff loaded");
        }
        catch { return false; }
    }

    // Installs made before the list existed are recognised by the WiNLAD artwork that only our package carries.
    static bool OwnsMenu(string plug)
    {
        if (plug.Length == 0 || !File.Exists(Path.Combine(plug, MenuName))) return false;
        return ReadList(plug).ContainsKey(MenuName) || File.Exists(Path.Combine(plug, "Kerosene", "WiNLAD_banner.png"));
    }

    // Copies one file and records it. A file that is not ours is kept as X.before-kurdish and comes back on removal.
    static void PutFile(string src, string plug, string rel, bool ours, Dictionary<string, string> list)
    {
        string dst = Path.Combine(plug, rel), h = Sha256(src), was;
        if (File.Exists(dst) && !IsSame(dst, h))
        {
            bool listed = list.TryGetValue(rel, out was);
            if (!ours && !listed) { string keep = dst + Backup; for (int n = 2; File.Exists(keep); n++) keep = dst + Backup + n; File.Move(dst, keep); }
            else if (!IsSig(rel) && !(listed && IsSame(dst, was)))
            {
                // changed after our install (settings, or a newer version from the menu's own updater): the user's file stays
                if (listed || rel.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)) { if (!listed) { list[rel] = h; WriteList(plug, list); } return; }
                Recycle(dst);
            }
        }
        list[rel] = h; WriteList(plug, list);
        Directory.CreateDirectory(Path.GetDirectoryName(dst)); File.Copy(src, dst, true);
    }

    static bool IsSame(string f, string sha) { return string.Equals(Sha256(f), sha, StringComparison.OrdinalIgnoreCase); }

    static void DropFile(string plug, string rel, Dictionary<string, string> list)
    {
        string f = Path.Combine(plug, rel), was;
        if (File.Exists(f)) { if (IsSig(rel) || (list.TryGetValue(rel, out was) && IsSame(f, was))) File.Delete(f); else Recycle(f); }
        if (File.Exists(f + Backup) && !File.Exists(f)) File.Move(f + Backup, f);
        list.Remove(rel); WriteList(plug, list);
    }

    // VODKA switches a mod off by renaming it to X.disabled, Tequila by moving it to disabled/X. Only our own copies are deleted.
    static void DropSwitchedOff(string plug)
    {
        foreach (string n in new string[] { SigName, SigDll }) foreach (string f in new string[] { n + ".disabled", "disabled\\" + n }) if (OwnsSig(plug, f)) File.Delete(Path.Combine(plug, f));
    }

    static void InstallSig(string src, string plug)
    {
        string asi = Path.Combine(src, SigName), dll = Path.Combine(src, SigDll); if (!File.Exists(dll)) dll = asi;   // older packages carry one file
        Dictionary<string, string> list = ReadList(plug);
        PutFile(asi, plug, SigName, OwnsSig(plug, SigName), list); PutFile(dll, plug, SigDll, OwnsSig(plug, SigDll), list);
        DropSwitchedOff(plug);
    }

    // Reads VODKA's own settings (read-only).
    static string VodkaSetting(string key)
    {
        try
        {
            string cfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.skuza.vodka", "launcher-config.json");
            return File.Exists(cfg) ? Field(File.ReadAllText(cfg), key).Replace("\\\\", "\\") : "";
        }
        catch { return ""; }
    }

    // The plugin folder of the VODKA that is really used to start the game, when it is not the chosen one.
    static string OtherVodka(string plug)
    {
        try
        {
            string exe = VodkaSetting("larpExe"); if (exe.Length == 0 || !File.Exists(exe) || !plug.EndsWith("mods", StringComparison.OrdinalIgnoreCase) || !IsVodka(Path.GetDirectoryName(plug))) return null;
            string q = NormPlug(Path.GetDirectoryName(exe)); return q == null || string.Equals(q.TrimEnd('\\'), plug.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ? null : q;
        }
        catch { return null; }
    }

    static string LauncherNote(string plug)
    {
        try
        {
            string cfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "app.skuza.vodka", "launcher-config.json");
            if (plug.Length == 0 || !plug.EndsWith("mods", StringComparison.OrdinalIgnoreCase)) return "";
            if (File.Exists(Path.Combine(plug, "all-off.txt"))) return "هەموو مۆدەکان لە Tequila دا کوژاونەتەوە. لە بەشی Mods چالاکیان بکە، ئەگەرنا یاری بە فایلی کوردی ناکرێتەوە.";
            if (!IsVodka(Path.GetDirectoryName(plug)) || !File.Exists(cfg)) return "";
            string j = File.ReadAllText(cfg), r = "";
            if (Regex.IsMatch(j, "\"disableNativeMods\"\\s*:\\s*true")) r += "لە VODKA دا Native mods کوژاوەتەوە. لە بەشی Mods چالاکی بکە، ئەگەرنا یاری بە فایلی کوردی ناکرێتەوە.\r\n";
            return r.TrimEnd();
        }
        catch { return ""; }
    }

    static void InstallMenu(string src, string plug)
    {
        bool ours = OwnsMenu(plug); Dictionary<string, string> list = ReadList(plug);
        PutFile(Path.Combine(src, MenuName), plug, MenuName, ours, list);
        string root = Path.Combine(src, "Kerosene");
        foreach (string f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) PutFile(f, plug, "Kerosene" + f.Substring(root.Length), ours, list);
    }

    static void RemoveMenu(string plug)
    {
        if (!OwnsMenu(plug)) return;
        Dictionary<string, string> list = ReadList(plug); string dir = Path.Combine(plug, "Kerosene");
        if (!list.ContainsKey(MenuName))
        {
            // old install without a list: the folder may hold the user's own files too, so it goes to the Recycle Bin
            if (Directory.Exists(dir)) Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(dir, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            File.Delete(Path.Combine(plug, MenuName)); return;
        }
        foreach (string rel in new List<string>(list.Keys)) if (!IsSig(rel)) DropFile(plug, rel, list);
        if (Directory.Exists(dir))
        {
            string[] ds = Directory.GetDirectories(dir, "*", SearchOption.AllDirectories); Array.Sort(ds); Array.Reverse(ds);
            foreach (string d in ds) if (Directory.GetFileSystemEntries(d).Length == 0) Directory.Delete(d);
            if (Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir);
        }
    }

    // Archives without our marker (very old installs, or another mod): reads one text table and looks for our glyphs. Read-only.
    bool VerifyText(string game)
    {
        try
        {
            Extract(); string p = Path.Combine(temp, "p"), f = DataOf(game); if (Mode(f) != 'K') f += ".ku";
            ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(p, "tools", "vicerpf.exe"), "cat \"" + f + "/data/lang/american_final.rpf/083d15a7f9cd9f1c\"");
            psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true;
            psi.EnvironmentVariables["VICERPF_NAMES"] = Path.Combine(p, "tools", "names.txt");
            using (Process pr = Process.Start(psi))
            {
                MemoryStream ms = new MemoryStream(); pr.StandardOutput.BaseStream.CopyTo(ms); pr.WaitForExit();
                byte[] b = ms.ToArray(); int n = 0; for (int i = 0; i + 1 < b.Length; i++) if (b[i] == 0xEE && b[i + 1] >= 0x80 && b[i + 1] <= 0x83) n++;
                return n > 1000;
            }
        }
        finally { try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { } }
    }

    // ---------- folders chosen by the user ----------
    static string GameProblem(string d)
    {
        List<string> miss = new List<string>();
        if (!File.Exists(Path.Combine(d, "game_scarlett_master.exe"))) miss.Add("game_scarlett_master.exe");
        if (Mode(DataOf(d)) == 'M') miss.Add("data.rpf");
        if (Mode(StoryOf(d)) == 'M') miss.Add("pack\\story000\\story000.rpf");
        return miss.Count == 0 ? null : string.Join("\r\n", miss.ToArray());
    }

    // Accepts the launcher folder or its plugin folder. Returns the plugin folder, or null when this is not VODKA, Tequila or Ignition.
    static string NormPlug(string d)
    {
        try
        {
            string r = d.TrimEnd('\\'), up = Path.GetDirectoryName(r), up2 = up != null ? Path.GetDirectoryName(up) : null;
            if (IsVodka(d) || IsTequila(d)) return Path.Combine(d, "mods");
            if (up != null && Path.GetFileName(r).Equals("mods", StringComparison.OrdinalIgnoreCase) && (IsVodka(up) || IsTequila(up))) return r;
            string ig = Path.Combine(d, "bin", "plugins");
            if (File.Exists(Path.Combine(d, "Ignition.exe")) && Directory.Exists(ig)) return ig;
            if (up2 != null && r.EndsWith("bin\\plugins", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(up2, "Ignition.exe"))) return r;
        }
        catch { }
        return null;
    }

    static bool IsTequila(string d) { return File.Exists(Path.Combine(d, "tequila.exe")) || File.Exists(Path.Combine(d, "tequila-launcher.exe")); }
    static bool IsVodka(string d) { return File.Exists(Path.Combine(d, "vodka.exe")) || File.Exists(Path.Combine(d, "vodka-launcher.exe")); }

    // Remembers the user's own choice; it is checked again on every start.
    static string PathsFile { get { return Path.Combine(CacheDir, "paths.txt"); } }
    void SavePaths() { try { Directory.CreateDirectory(CacheDir); File.WriteAllLines(PathsFile, new string[] { "game=" + gamePath, "plug=" + plugPath }); } catch { } }
    void LoadPaths()
    {
        try
        {
            if (!File.Exists(PathsFile)) return;
            foreach (string l in File.ReadAllLines(PathsFile))
            {
                if (l.StartsWith("game=") && l.Length > 5 && GameProblem(l.Substring(5)) == null) gamePath = l.Substring(5);
                if (l.StartsWith("plug=") && l.Length > 5) { string q = NormPlug(l.Substring(5)); if (q != null) plugPath = q; }
            }
        }
        catch { }
    }

    // Sizes of the untouched Xbox 1.0.2.1 archives (metadata only, no game data). A wrong size means a damaged or different copy of the game.
    static readonly object[][] GameFiles = new object[][] { new object[]{"anim.rpf", 4407626384L}, new object[]{"appdata0.rpf", 8880L}, new object[]{"audio.rpf", 28543454672L}, new object[]{"common.rpf", 6642192L}, new object[]{"levels.rpf", 76155065056L}, new object[]{"movies.rpf", 8832481776L}, new object[]{"navmeshes.rpf", 6707512496L}, new object[]{"packs.rpf", 4798213264L}, new object[]{"script.rpf", 4358960L}, new object[]{"shaders.rpf", 411695600L}, new object[]{"textures.rpf", 192585024L}, new object[]{"pack/core_bvh4/core_bvh4.rpf", 8297921520L}, new object[]{"pack/core_licenses/core_licenses_data.rpf", 13536L}, new object[]{"pack/core_restofworld/core_restofworld.rpf", 1295760752L}, new object[]{"pack/core_restofworld001/core_restofworld001.rpf", 791984L}, new object[]{"pack/shared_minigame000/shared_minigame000.rpf", 810581008L}, new object[]{"pack/shared_minigame000_bvh4/shared_minigame000_bvh4.rpf", 61987040L}, new object[]{"pack/story000/story000_script.rpf", 78023728L}, new object[]{"pack/story000_bvh4/story000_bvh4.rpf", 5632L}, new object[]{"pack/story000_restofworld/story000_restofworld.rpf", 198354992L} };

    static string FileCheck(string game)
    {
        StringBuilder sb = new StringBuilder(); int bad = 0;
        foreach (object[] e in GameFiles)
        {
            string rel = (string)e[0]; long want = (long)e[1], have = Sz(Path.Combine(game, rel.Replace('/', '\\')));
            if (have == want) continue;
            bad++; sb.AppendLine("  " + rel + ": " + (have < 0 ? "MISSING" : have + " bytes, expected " + want + (have < want ? " (truncated)" : "")));
        }
        if (bad == 0) return "Game archives: all " + GameFiles.Length + " untouched archives have the expected size.\n";
        return "Game archives: " + bad + " of " + GameFiles.Length + " DIFFER from the Xbox 1.0.2.1 release:\n" + sb + "  Fix: copy these files again from your original game copy. Setup cannot repair game files.\n";
    }


    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    class MemStatus { public uint dwLength = 64; public uint dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual; }
    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)] static extern bool GlobalMemoryStatusEx([System.Runtime.InteropServices.In, System.Runtime.InteropServices.Out] MemStatus m);

    // RAM and paging file: "os error 1455 / paging file is too small" crashes VODKA when the commit limit is low.
    static string MemCheck()
    {
        try
        {
            MemStatus m = new MemStatus(); if (!GlobalMemoryStatusEx(m)) return "";
            double ram = m.ullTotalPhys / 1073741824.0, pf = Math.Max(0, (m.ullTotalPageFile - m.ullTotalPhys) / 1073741824.0);
            string r = "Memory: RAM " + ram.ToString("0.0") + " GB, paging file " + pf.ToString("0.0") + " GB, commit limit " + (m.ullTotalPageFile / 1073741824.0).ToString("0.0") + " GB\n";
            if (m.ullTotalPageFile < 48UL * 1073741824UL) r += "  WARNING: commit limit is under 48 GB. VODKA can crash with 'The paging file is too small (os error 1455)'. Fix: Windows > Advanced system settings > Performance > Advanced > Virtual memory > Custom size C: initial 32768, maximum 65536, then restart.\n";
            return r;
        }
        catch { return ""; }
    }

    string Diagnose()
    {
        StringBuilder sb = new StringBuilder();
        string g = gamePath, p = plugPath, data = Path.Combine(g.Length > 0 ? g : "x", "data.rpf"), story = Path.Combine(g.Length > 0 ? g : "x", "pack", "story000", "story000.rpf");
        sb.AppendLine("GTA6 Kurdish setup report");
        sb.AppendLine("Setup v" + SetupVer + " | payload v" + PayloadVer + " | " + Environment.OSVersion.VersionString);
        sb.AppendLine("Game folder: " + (g.Length > 0 ? g : "NOT SELECTED"));
        sb.AppendLine("Plugins folder: " + (p.Length > 0 ? p : "NOT SELECTED"));
        if (g.Length > 0)
        {
            long d = Sz(data), d0 = Sz(data + ".original"), s2 = Sz(story), s0 = Sz(story + ".original");
            sb.AppendLine("data.rpf: " + Mb(d)); sb.AppendLine("data.rpf.original: " + Mb(d0)); sb.AppendLine("data.rpf.ku: " + Mb(Sz(data + ".ku")));
            sb.AppendLine("story000.rpf: " + Mb(s2)); sb.AppendLine("story000.rpf.original: " + Mb(s0)); sb.AppendLine("story000.rpf.ku: " + Mb(Sz(story + ".ku")));
            long od = d0 >= 0 ? d0 : d, os = s0 >= 0 ? s0 : s2;
            sb.AppendLine("Original archives: " + (KnownOk(od, os) ? "match the known Xbox 1.0.2.1 release" : "DIFFERENT from every known Xbox 1.0.2.1 release (data " + od + ", story " + os + ")"));
            sb.Append(FileCheck(g));
            sb.Append(MemCheck());
            try { string mf = Path.Combine(g, "appxmanifest.xml"); if (File.Exists(mf)) { Match mm = Regex.Match(File.ReadAllText(mf), "Version=\"([0-9.]+)\""); sb.AppendLine("appx version: " + (mm.Success ? mm.Groups[1].Value : "?")); } else sb.AppendLine("appxmanifest.xml: missing"); } catch { }
            try { string ex = Path.Combine(g, "game_scarlett_master.exe"); if (File.Exists(ex)) { sb.AppendLine("game exe: " + Mb(Sz(ex))); sb.AppendLine("game exe SHA-256: " + Sha256(ex)); } else sb.AppendLine("game_scarlett_master.exe: missing"); } catch { }
            GameProbe gp = Probe(g);
            if (gp.stale) sb.AppendLine("NOTE: the game files changed after our install (the game was updated or replaced). The old .original files are stale and will be dropped on the next Install/Remove.");
            bool mod = gp.mod;
            sb.AppendLine("Kurdish text installed: " + (mod ? (gp.marker ? "yes" : "backup files exist, but without our marker (old install or another mod)") : "no"));
            if (mod) sb.AppendLine("Active language: " + (gp.dm == 'K' && gp.sm == 'K' ? "Kurdish" : gp.dm == 'E' && gp.sm == 'E' ? "English" : "MIXED (a switch was interrupted, press the switch button)"));
            if (mod && (d < 100000000L || s2 < 10000000000L)) sb.AppendLine("PROBLEM: the built archive looks truncated. Press Remove, then Install again with 22 GB free.");
            if (gp.broken) sb.AppendLine("PROBLEM: only one .original exists. " + (CanRepair(g) ? "Press Install: Setup can repair this by itself." : "Copy data.rpf and story000.rpf again from the original game copy."));
            try { string par = Path.GetDirectoryName(g.TrimEnd('\\')); string lb = par != null ? Path.Combine(par, "GTA6KU-build") : null; if (lb != null && Directory.Exists(lb)) sb.AppendLine("NOTE: an unfinished build folder exists: " + lb + " (" + (DirSize(lb) / 1073741824L) + " GB). It is safe to delete."); } catch { }
            try { sb.AppendLine("Free space on game drive: " + (new DriveInfo(Path.GetPathRoot(g)).AvailableFreeSpace / 1073741824L) + " GB"); } catch { }
        }
        if (p.Length > 0)
        {
            if (!p.EndsWith("mods", StringComparison.OrdinalIgnoreCase) && !p.EndsWith("plugins", StringComparison.OrdinalIgnoreCase)) sb.AppendLine("PROBLEM: the plugins folder looks wrong. It must be VODKA\\mods, Tequila\\mods or Ignition\\bin\\plugins.");
            foreach (string sn in new string[] { SigDll, SigName })
            {
                string sg = Path.Combine(p, sn), lg = Path.ChangeExtension(sg, ".log");
                sb.AppendLine(sn + ": " + (!File.Exists(sg) ? "MISSING (the game can stop with 0x80000003)" : OwnsSig(p, sn) ? "present" : "present, but not ours"));
                if (!File.Exists(lg)) { sb.AppendLine("  log: not created yet (the launcher has not loaded it)"); continue; }
                try { string[] t = File.ReadAllLines(lg); sb.AppendLine("  last start: " + (t.Length > 0 && t[t.Length - 1].Contains("check off") ? "signature check is switched off (good)" : "NOT confirmed")); for (int q = Math.Max(0, t.Length - 3); q < t.Length; q++) sb.AppendLine("  " + t[q]); } catch { }
            }
            if (p.EndsWith("mods", StringComparison.OrdinalIgnoreCase)) sb.AppendLine("ViceHook.dll: " + (File.Exists(Path.Combine(p, "ViceHook.dll")) ? "present" : "not installed (not required for the Kurdish text)"));
            string ln = LauncherNote(p); if (ln.Length > 0) sb.AppendLine("LAUNCHER: " + ln);
            string ov = OtherVodka(p); if (ov != null) sb.AppendLine("PROBLEM: VODKA starts the game from another folder, whose plugin folder is: " + ov);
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
            if (gamePath.Length == 0) { Info("سەرەتا فۆڵدەری یاری هەڵبژێرە."); return; }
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

    // Windows allows renaming a running EXE, so no helper script is needed. The .old copy is deleted on the next start.
    void SelfUpdate(WebClient wc, string url, string sha)
    {
        while (busy) Thread.Sleep(500);   // never replace the program while it is changing files
        Chip("دامەزرێنەری نوێ دادەگیرێت...", GOLD);
        Invoke(new Action(delegate { SetBusy(true); }));
        string cur = Application.ExecutablePath, old = cur + ".old", nw = Path.Combine(CacheDir, "setup.tmp");
        try
        {
            Directory.CreateDirectory(CacheDir); wc.DownloadFile(url, nw);
            if (!string.Equals(Sha256(nw), sha, StringComparison.OrdinalIgnoreCase)) throw new Exception("hash mismatch");
            if (File.Exists(old)) File.Delete(old);
            File.Move(cur, old);
            try { File.Copy(nw, cur); } catch { if (File.Exists(cur)) File.Delete(cur); File.Move(old, cur); throw; }
            BeginInvoke(new Action(delegate { SetBusy(false); try { if (single != null) single.ReleaseMutex(); } catch { } Process.Start(cur); Application.Exit(); }));
        }
        catch { BeginInvoke(new Action(delegate { SetBusy(false); RefreshState(); })); throw; }
        finally { try { File.Delete(nw); } catch { } }
    }

    static void DropOldExe()
    {
        string old = Application.ExecutablePath + ".old";
        for (int i = 0; i < 10 && File.Exists(old); i++) { try { File.Delete(old); } catch { Thread.Sleep(500); } }
    }

    [STAThread]
    static void Main(string[] args) { LoadVersion(); if (args.Length == 3 && args[0] == "--compat") { Setup sx = new Setup(); File.WriteAllText(args[2], sx.CompatReport(args[1])); Environment.Exit(0); } if (args.Length == 3 && args[0] == "--report") { Setup sr = new Setup(); sr.gamePath = args[1]; File.WriteAllText(args[2], sr.Diagnose()); Environment.Exit(0); } if (args.Length == 3 && args[0] == "--probe") { GameProbe q = Probe(args[1]); File.WriteAllText(args[2], q.cd + " " + q.cs + " od=" + q.od + " os=" + q.os + " md=" + q.md + " ms=" + q.ms + " broken=" + q.broken + " stale=" + q.stale + " mod=" + q.mod + " plug=" + NormPlug(args[1])); Environment.Exit(0); } if (args.Length == 2 && args[0] == "--fetch-test") { try { FetchPayload(args[1]); Environment.Exit(0); } catch (Exception e) { File.WriteAllText(args[1] + ".err", e.Message); Environment.Exit(2); } } Application.EnableVisualStyles(); if (!OnlyOne()) { MessageBox.Show("دامەزرێنەرەکە پێشتر کراوەیە.", "GTA VI"); return; } Application.Run(new Setup()); }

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
        Text = "ژێرنووسی کوردی - GTA VI"; ClientSize = new Size(540, 690); StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; BackColor = BGC; ForeColor = TXT; DoubleBuffered = true;
        Font = new Font("Segoe UI", 10f); RightToLeft = RightToLeft.Yes; RightToLeftLayout = false;
        using (Stream ls = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png")) { logo = Image.FromStream(ls); }
        PictureBox pic = new PictureBox(); pic.Left = 142; pic.Top = 4; pic.Width = 256; pic.Height = 144; pic.SizeMode = PictureBoxSizeMode.Zoom; pic.BackColor = Color.Transparent;
        using (Stream es = Assembly.GetExecutingAssembly().GetManifestResourceStream("egg.gif")) { MemoryStream ms = new MemoryStream(); es.CopyTo(ms); ms.Position = 0; pic.Image = Image.FromStream(ms); }
        Controls.Add(pic);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        bMain = Btn("دامەزراندن", CORAL, 476, 420, 54, 15f);
        bMain.Click += delegate { MainClick(); };
        bar = new Panel(); bar.Left = 60; bar.Top = 594; bar.Width = 420; bar.Height = 14; bar.BackColor = BGC; Controls.Add(bar);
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
        lbLine = new Label(); lbLine.Left = 40; lbLine.Top = 612; lbLine.Width = 460; lbLine.Height = 22; lbLine.ForeColor = MUTED; lbLine.TextAlign = ContentAlignment.MiddleCenter; lbLine.Font = new Font("Segoe UI", 9f); lbLine.RightToLeft = RightToLeft.No; Controls.Add(lbLine);
        cbText = new CheckBox(); cbText.Checked = true; cbText.BackColor = Color.White; cbText.Left = 440; cbText.Top = 388 + 8 + 5; cbText.Width = 22; cbText.Height = 22; cbText.Cursor = Cursors.Hand; Controls.Add(cbText); cbText.BringToFront();
        cbMenu = new CheckBox(); cbMenu.Checked = false; cbMenu.BackColor = Color.White; cbMenu.Left = 440; cbMenu.Top = 388 + 8 + 30 + 5; cbMenu.Width = 22; cbMenu.Height = 22; cbMenu.Cursor = Cursors.Hand; Controls.Add(cbMenu); cbMenu.BringToFront();
        bRemove = new PopBtn(); bRemove.Text = "لابردنی دیاریکراوەکان"; bRemove.Fill = Color.White; bRemove.Left = 60; bRemove.Top = 540; bRemove.Width = 204; bRemove.Height = 42; bRemove.FlatStyle = FlatStyle.Flat; bRemove.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold); bRemove.Cursor = Cursors.Hand; Controls.Add(bRemove);
        bRemove.Click += delegate { RemoveClick(); };
        bSwitch = new PopBtn(); bSwitch.Text = "گۆڕینی زمان"; bSwitch.Fill = GOLD; bSwitch.Left = 276; bSwitch.Top = 540; bSwitch.Width = 204; bSwitch.Height = 42; bSwitch.FlatStyle = FlatStyle.Flat; bSwitch.Font = new Font("Segoe UI", 10.5f, FontStyle.Bold); bSwitch.Cursor = Cursors.Hand; Controls.Add(bSwitch);
        bSwitch.Click += delegate { SwitchClick(); };
        bGame = PickBtn(306); bGame.Click += delegate { PickGame(); }; bPlug = PickBtn(338); bPlug.Click += delegate { PickLauncher(); };
        Label lbDiag = new Label(); lbDiag.Text = "پشکنین (بۆ ڕاپۆرتی کێشە)"; lbDiag.Left = 40; lbDiag.Top = 636; lbDiag.Width = 460; lbDiag.Height = 24; lbDiag.ForeColor = MUTED; lbDiag.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold); lbDiag.TextAlign = ContentAlignment.MiddleCenter; lbDiag.Cursor = Cursors.Hand; Controls.Add(lbDiag);
        lbDiag.Click += delegate { ShowReport(); }; lbDiag.MouseEnter += delegate { lbDiag.ForeColor = CORAL; }; lbDiag.MouseLeave += delegate { lbDiag.ForeColor = MUTED; };
        Shown += delegate { tm.Interval = 25; tm.Tick += delegate { pos += 7; if (busy) bar.Invalidate(); }; tm.Start(); LoadPaths(); RefreshState(); AutoPlugin(); Thread th = new Thread(DropOldExe); th.IsBackground = true; th.Start(); Thread uth = new Thread(CheckUpdate); uth.IsBackground = true; uth.Start(); };
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (busy && e.CloseReason != CloseReason.WindowsShutDown) { e.Cancel = true; Info("کارەکە هێشتا تەواو نەبووە. بۆ پاراستنی فایلەکانی یاری، چاوەڕێ بکە تا تەواو دەبێت."); }
        base.OnFormClosing(e);
    }

    static Mutex single;
    static bool OnlyOne()
    {
        try { single = new Mutex(false, "GTA6KurdishSetup"); return single.WaitOne(8000); }   // after a self-update the old window needs a moment to close
        catch (AbandonedMutexException) { return true; }
        catch { return true; }
    }

    PopBtn PickBtn(int y)
    {
        PopBtn b = new PopBtn(); b.Text = "هەڵبژاردن"; b.Fill = Color.White; b.Left = 72; b.Top = y; b.Width = 92; b.Height = 26; b.FlatStyle = FlatStyle.Flat; b.Font = new Font("Segoe UI", 9f, FontStyle.Bold); b.Cursor = Cursors.Hand; b.Back = Color.White; Controls.Add(b); return b;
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
        int w = sz.Width + 66, x = (540 - w) / 2, y = 252;
        Pop(g, new Rectangle(x, y, w, 36), 36, Color.White, 3);
        g.FillEllipse(new SolidBrush(chipColor), x + w - 30, y + 12, 12, 12); g.DrawEllipse(new Pen(INK, 1.6f), x + w - 30, y + 12, 12, 12);
        TextRenderer.DrawText(g, chipText, cf, new Rectangle(x + 8, y + 4, w - 44, 28), INK, R);
        // folders chosen by the user
        Pop(g, new Rectangle(60, 300, 414, 70), 22, Color.White, 5);
        string[] pn = new string[] { "فۆڵدەری یاری", "فۆڵدەری لانچەر" }, pv = new string[] { gamePath, plugPath };
        for (int k = 0; k < 2; k++)
        {
            int yy = 305 + k * 32;
            TextRenderer.DrawText(g, pn[k], new Font("Segoe UI", 10f, FontStyle.Bold), new Rectangle(346, yy, 116, 28), INK, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            bool has = pv[k].Length > 0;
            TextRenderer.DrawText(g, has ? pv[k] : "هەڵنەبژێردراوە", new Font("Segoe UI", 9f), new Rectangle(172, yy, 172, 28), has ? GREEN : RED, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | (has ? TextFormatFlags.PathEllipsis : TextFormatFlags.RightToLeft));
        }
        // component card
        int rx = 60, ry = 388, rw = 414, rh = 70;
        Pop(g, new Rectangle(rx, ry, rw, rh), 22, Color.White, 5);
        string[] names = new string[] { "وەرگێڕانی کوردیی یاریەکە", "مینیوی مۆد (Kerosene)" };
        for (int k = 0; k < 2; k++)
        {
            int yy = ry + 8 + k * 30;
            TextRenderer.DrawText(g, names[k], new Font("Segoe UI", 10.5f, FontStyle.Bold), new Rectangle(rx + 130, yy, 244, 28), INK, TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            Color sc = rowState[k] == 2 ? GREEN : rowState[k] == 1 ? GOLD : MUTED;
            g.FillEllipse(new SolidBrush(sc), rx + 22, yy + 9, 10, 10);
            TextRenderer.DrawText(g, rowText[k], new Font("Segoe UI", 9.5f, FontStyle.Bold), new Rectangle(rx + 36, yy, 180, 28), sc, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.RightToLeft | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
        }
        TextRenderer.DrawText(g, "WiNLAD & DNiLX  -  v" + SetupVer, new Font("Segoe UI", 9f, FontStyle.Bold), new Rectangle(0, ClientSize.Height - 28, 540, 22), MUTED, Lf);
    }

    int[] rowState = new int[] { 0, 0, 0 };
    string[] rowText = new string[] { "...", "...", "..." };
    // Reads the chosen folders again and updates the rows, the buttons and the status line.
    void RefreshState()
    {
        GameProbe g = gamePath.Length > 0 ? Probe(gamePath) : new GameProbe();
        bool sg = SigReady(plugPath), en = g.dm == 'E' && g.sm == 'E', ku = g.dm == 'K' && g.sm == 'K';
        rowState[0] = !g.mod ? 0 : (sg && g.marker && !g.stale) ? 2 : 1;
        rowText[0] = !g.mod ? "دانەمەزراوە" : !g.marker ? "دڵنیا نەکراوەتەوە" : g.stale ? "فایلەکانی یاری گۆڕاون" : g.half ? "دامەزراندن تەواو نەبووە" : en ? "ئێستا: ئینگلیزی" : !ku ? "گۆڕین تەواو نەبووە" : sg ? "ئێستا: کوردی" : OwnsSig(plugPath) ? "پلاگین کۆنە" : "پلاگین نییە";
        bool km = plugPath.Length > 0 && File.Exists(Path.Combine(plugPath, MenuName)), mine = km && OwnsMenu(plugPath);
        rowState[1] = mine ? 2 : km ? 1 : 0; rowText[1] = mine ? "دامەزراوە" : km ? "هی ئێمە نییە" : "دانەمەزراوە";
        bMain.Text = gamePath.Length > 0 && plugPath.Length > 0 && PluginOnly(gamePath, plugPath) ? "نوێکردنەوەی پلاگین (خێرا)" : g.mod ? "دووبارە دامەزراندنەوە" : "دامەزراندن";
        bSwitch.Text = ku ? "گۆڕین بۆ ئینگلیزی" : en ? "گۆڕین بۆ کوردی" : "گۆڕینی زمان";
        if (gamePath.Length == 0) Chip("فۆڵدەری یاری هەڵبژێرە", GOLD); else if (plugPath.Length == 0) Chip("فۆڵدەری لانچەر هەڵبژێرە", GOLD);
        else if (!g.mod) Chip("ئامادەیە بۆ دامەزراندن", GREEN); else if (en) Chip("زمانی یاری ئێستا ئینگلیزییە", GREEN); else if (ku) Chip("زمانی یاری ئێستا کوردییە", GREEN); else Chip("گۆڕینی زمان تەواو نەبووە", GOLD);
        Invalidate();
    }
    void Chip(string t, Color c) { if (InvokeRequired) { BeginInvoke(new Action<string, Color>(Chip), t, c); return; } chipText = t; chipColor = c; Invalidate(new Rectangle(0, 250, 540, 56)); }
    void Log(string s) { if (InvokeRequired) { BeginInvoke(new Action<string>(Log), s); return; } if (s.Length > 70) s = s.Substring(0, 70) + "..."; lbLine.Text = s; try { File.AppendAllText(Path.Combine(Path.GetTempPath(), "GTA6KU-setup.log"), s + "\r\n"); } catch { } }

    // ---------- actions ----------
    static string PickFolder(string text, string start)
    {
        using (FolderBrowserDialog d = new FolderBrowserDialog()) { d.Description = text; d.ShowNewFolderButton = false; if (start.Length > 0) d.SelectedPath = start; return d.ShowDialog() == DialogResult.OK ? d.SelectedPath : null; }
    }

    static string VodkaDir() { try { string e = VodkaSetting("larpExe"); return File.Exists(e) ? Path.GetDirectoryName(e) : ""; } catch { return ""; } }

    // Kurdish files without a working plugin stop the game (0x80000003), so this is repaired as soon as both folders are known.
    void AutoPlugin()
    {
        if (busy || gamePath.Length == 0 || plugPath.Length == 0 || GameProblem(gamePath) != null || RunningGame() != null || !PluginOnly(gamePath, plugPath)) return;
        Go(true, true, false, null);
    }

    void PickGame()
    {
        if (busy) return;
        string d = PickFolder("فۆڵدەری یاریەکە هەڵبژێرە (ئەو فۆڵدەرەی game_scarlett_master.exe و data.rpf ی تێدایە)", gamePath.Length > 0 ? gamePath : VodkaSetting("gameDir")); if (d == null) return;
        string miss = GameProblem(d);
        if (miss != null) { Info("ئەم فۆڵدەرە فۆڵدەری یاریەکە نییە. ئەمانەی تێدا نییە:\r\n" + miss); return; }
        gamePath = d; SavePaths(); RefreshState(); AutoPlugin();
    }

    void PickLauncher()
    {
        if (busy) return;
        string d = PickFolder("فۆڵدەری لانچەر هەڵبژێرە: VODKA (vodka.exe)، Tequila (tequila.exe) یان Ignition (Ignition.exe)", plugPath.Length > 0 ? plugPath : VodkaDir()); if (d == null) return;
        string q = NormPlug(d);
        if (q == null) { Info("ئەم فۆڵدەرە VODKA یان Tequila یان Ignition نییە.\r\nپێویستە vodka.exe یان tequila.exe ی تێدابێت، یان Ignition.exe لەگەڵ bin\\plugins."); return; }
        plugPath = q; SavePaths(); RefreshState(); AutoPlugin();
    }

    // Folders can change while the window is open, so they are checked again before every action.
    bool Ready()
    {
        if (busy) return false;
        if (gamePath.Length == 0 || GameProblem(gamePath) != null) { Info("سەرەتا فۆڵدەری دروستی یاری هەڵبژێرە."); return false; }
        if (plugPath.Length == 0 || NormPlug(plugPath) == null) { Info("سەرەتا فۆڵدەری دروستی لانچەر (VODKA، Tequila یان Ignition) هەڵبژێرە."); return false; }
        string run = RunningGame();
        if (run != null) { Info("ئەمە کراوەیە: " + run + "\r\nیاریەکە و لانچەرەکە دابخە و دووبارە هەوڵ بدەرەوە."); return false; }
        return true;
    }

    void SetBusy(bool b) { busy = b; bMain.Enabled = bRemove.Enabled = bSwitch.Enabled = bGame.Enabled = bPlug.Enabled = cbText.Enabled = cbMenu.Enabled = !b; bar.Invalidate(); }

    void NotOurs(string path) { Info("مۆدەکەمان لەم شوێنەدا دانەمەزراوە:\r\n" + path + "\r\n\r\nهیچ فایلێک نەسڕایەوە و نەگۆڕدرا."); }

    // Calls next(true) only when the Kurdish text in this folder is proven to be ours: by our marker, or by its content for older installs.
    void ProveText(Action<bool> next)
    {
        GameProbe g = Probe(gamePath); bool some = g.mod || g.broken;
        if (!some || g.marker) { next(some); return; }
        if (g.broken) { next(false); return; }
        SetBusy(true); Chip("پشکنین: ئایا ئەمە مۆدی ئێمەیە؟", GOLD); string game = gamePath;
        Thread th = new Thread(delegate ()
        {
            bool ok = false; string err = null; try { ok = VerifyText(game); } catch (Exception e) { err = e.Message; }
            BeginInvoke(new Action(delegate { SetBusy(false); RefreshState(); if (err != null) Info("نەتوانرا بپشکنرێت کە ئەمە مۆدی ئێمەیە، بۆیە هیچ شتێک نەگۆڕدرا.\r\n" + err); else next(ok); }));
        });
        th.IsBackground = true; th.Start();
    }

    void SwitchClick()
    {
        if (!Ready()) return;
        ProveText(delegate (bool ours)
        {
            GameProbe g = Probe(gamePath);
            if (!ours || !g.mod) { NotOurs(gamePath); return; }
            // an interrupted switch is always completed towards the original English files
            bool kurdish = g.dm == 'E' && g.sm == 'E';
if (kurdish && !SigReady(plugPath)) { Go(true, true, false, delegate { SwitchClick(); }); return; }
            try { SwitchLanguage(gamePath, kurdish); done = true; bar.Invalidate(); Log(kurdish ? "زمان گۆڕدرا بۆ کوردی." : "زمان گۆڕدرا بۆ ئینگلیزی."); RefreshState(); }
            catch (Exception e) { RefreshState(); Info("گۆڕینی زمان سەرکەوتوو نەبوو:\r\n" + e.Message); }
        });
    }

    void MainClick()
    {
        if (!Ready()) return;
        bool text = cbText.Checked, menu = cbMenu.Checked;
        if (!text && !menu) { Info("لانیکەم یەک بەش دیاری بکە."); return; }
        if (text)
        {
            GameProbe gp = Probe(gamePath);
            if (CanRepair(gamePath))
            {
                if (Ask(this, "چاککردنەوە", "کارێکی پێشوو لە ناوەڕاستدا وەستاوە. فایلە ڕەسەنەکانی یاری هێشتا ماون و ئینستالەر دەتوانێت خۆی بیانگەڕێنێتەوە، پاشان دامەزراندن بەردەوام دەبێت.\r\nبەردەوام دەبیت؟", "بەڵێ، چاکی بکەوە", "نەخێر")) Go(true, text, menu, null);
                return;
            }
            if (gp.broken || gp.dm == 'R' || gp.sm == 'R') { Info("یاریەکەت لە دۆخێکی تێکچوودایە: تەنها یەکێک لە فایلە ڕەسەنەکان (`.original`) ماوە.\r\nبەبێ ئەوەی هیچ شتێک بگۆڕدرێت، پێویستە فایلی data.rpf و story000.rpf لە سەرچاوەی ڕەسەنی یاریەکەت دووبارە کۆپی بکەیتەوە، دواتر دووبارە هەوڵ بدەرەوە."); return; }
            if (gp.dm == 'X' || gp.sm == 'X' || gp.dm != gp.sm) { Info("گۆڕینی زمان لە پێشوودا تەواو نەبووە. سەرەتا دوگمەی «گۆڕینی زمان» دابگرە."); return; }
            if (!KnownOk(gp.od, gp.os))
            { Info("ئەم وەرگێڕانە تەنها بۆ یاریی Xbox 1.0.2.1 دروست کراوە و یاریەکەی تۆ وەشانێکی تر یان کۆپییەکی تایبەتە (Recomp و هاوشێوەکانی).\r\ndata.rpf: " + gp.od.ToString("N0") + "  |  story000.rpf: " + gp.os.ToString("N0") + "\r\nبۆ پاراستنی یاریەکەت، هیچ شتێک دانامەزرێت."); return; }
            if (gp.mod && !gp.marker && !Ask(this, "ئاگاداری", "لەم یاریەدا فایلی `.original` هەیە بەڵام نیشانەی مۆدی ئێمەی لەگەڵ نییە. ڕەنگە مۆدێکی تر داینابێت.\r\nئەگەر بەردەوام بیت، گۆڕانکارییەکانی ئەو مۆدە لە data.rpf و story000.rpf لادەبرێن.\r\nبەردەوام دەبیت؟", "بەڵێ، بەردەوام بە", "نەخێر")) return;
        }
        Go(true, text, menu, null);
    }

    void RemoveClick()
    {
        if (!Ready()) return;
        bool text = cbText.Checked, menu = cbMenu.Checked;
        if (!text && !menu) { Info("لانیکەم یەک بەش دیاری بکە."); return; }
        if (text && CanRepair(gamePath))
        {
            if (Ask(this, "چاککردنەوە", "کارێکی پێشوو لە ناوەڕاستدا وەستاوە. فایلە ڕەسەنەکانی یاری دەگەڕێنرێنەوە و وەرگێڕانی کوردی لادەبرێت" + (menu && OwnsMenu(plugPath) ? "، لەگەڵ مینیوی مۆد" : "") + ".\r\nبەردەوام دەبیت؟", "بەڵێ، بیگەڕێنەرەوە", "نەخێر")) Go(false, true, menu && OwnsMenu(plugPath), null);
            return;
        }
        if (text) ProveText(delegate (bool ours) { ConfirmRemove(ours, menu); }); else ConfirmRemove(false, menu);
    }

    void ConfirmRemove(bool textOurs, bool menuWanted)
    {
        bool textWanted = cbText.Checked, menuOurs = menuWanted && OwnsMenu(plugPath);
        string missing = "";
        if (textWanted && !textOurs) missing += "وەرگێڕانی کوردی: " + gamePath + "\r\n";
        if (menuWanted && !menuOurs) missing += "مینیوی مۆد (Kerosene): " + plugPath + "\r\n";
        if (!textOurs && !menuOurs) { NotOurs(missing.TrimEnd()); return; }
        GameProbe g = Probe(gamePath);
        if (textOurs && (g.broken || g.dm == 'R' || g.sm == 'R')) { Info("فایلە ڕەسەنەکان ناتەواون (تەنها یەکێک لە `.original`ـەکان ماوە)، بۆیە لابردن ڕاگیرا و هیچ شتێک نەگۆڕدرا.\r\ndata.rpf و story000.rpf لە کۆپیی ڕەسەنی یاریەکەت دووبارە کۆپی بکەرەوە."); return; }
        string q = "ئەمانە لادەبرێن:\r\n" + (textOurs ? "وەرگێڕانی کوردی (فایلی ڕەسەنی یاریەکە دەگەڕێتەوە)\r\n" : "") + (menuOurs ? "مینیوی مۆد (Kerosene)\r\n" : "");
        if (textOurs && g.stale) q += "\r\nئاگاداری: فایلەکانی یاری دوای دامەزراندن گۆڕاون. فایلەکانی ئێستا وەک خۆیان دەمێننەوە. ئەگەر وەشانی ناسراو نەبن، پشتگیرییە کۆنەکان بە ناوی `.original-old` دەپارێزرێن.\r\n";
        if (missing.Length > 0) q += "\r\nمۆدەکەمان لێرەدا دانەمەزراوە و دەستی لێ نادرێت:\r\n" + missing;
        if (!Ask(this, "لابردن", q + "\r\nبەردەوام دەبیت؟", "بەڵێ، لایببە", "نەخێر")) return;
        Go(false, textOurs, menuOurs, null);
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

    void Go(bool install, bool text, bool menu, Action after)
    {
        string game = gamePath, plug = plugPath;
        done = false; SetBusy(true); Chip(install ? "دامەزراندن بەردەوامە..." : "لابردن بەردەوامە...", GOLD);
        Thread th = new Thread(delegate ()
        {
            string err = null;
            try { Work(game, plug, install, text, menu); }
            catch (Exception e) { CleanBuild(); try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { } err = e.Message; Log("هەڵە: " + e.Message); }
            BeginInvoke(new Action(delegate
            {
                done = err == null; SetBusy(false); RefreshState();
                if (err != null) { Chip("هەڵەیەک ڕوویدا", RED); Info(err); }
                else if (after != null) after();
                else { string note = install ? LauncherNote(plug) : ""; if (note.Length > 0) Info(note); Chip(install ? (text ? "تەواو بوو! زمانی یاری بکە بە English" : "تەواو بوو!") : "لابرا", GREEN);
                    string other = install && text ? OtherVodka(plug) : null;
                    if (other != null && !SigReady(other) && Ask(this, "ئاگاداری", "VODKA یاری لە فۆڵدەرێکی ترەوە دەکاتەوە:\r\n" + Path.GetDirectoryName(other) + "\r\nبەبێ پلاگین لەوێدا یاری بە فایلی کوردی ناکرێتەوە. لەوێش دایبنێم؟", "بەڵێ، دایبنێ", "نەخێر")) { plugPath = other; SavePaths(); RefreshState(); AutoPlugin(); }
                }
            }));
        });
        th.IsBackground = true; th.Start();
    }

    static string RunningGame()
    {
        foreach (string n in new string[] { "vodka", "tequila", "game_scarlett_master", "larp", "Ignition" })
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

    string buildDirUsed;

    static long DirSize(string d) { long n = 0; foreach (string f in Directory.GetFiles(d, "*", SearchOption.AllDirectories)) { try { n += new FileInfo(f).Length; } catch { } } return n; }

    // The new archives are built on the SAME drive as the game, so nothing is copied across drives and the C: drive is left alone.
    static bool OurBuild(string d)
    {
        if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) return false;
        foreach (string e in Directory.GetFileSystemEntries(d)) { string n = Path.GetFileName(e).ToLowerInvariant(); if (n != "data.rpf" && n != "pack" && n != "t.txt") return false; }
        return true;
    }

    static string ChooseBuildDir(string game, string tempFallback)
    {
        string g = game.TrimEnd('\\');
        List<string> cands = new List<string>();
        try { string par = Path.GetDirectoryName(g); if (!string.IsNullOrEmpty(par)) cands.Add(Path.Combine(par, "GTA6KU-build")); } catch { }
        cands.Add(Path.Combine(g, "GTA6KU-build")); cands.Add(Path.Combine(g, "GTA6KU-build-2"));
        foreach (string c in cands)
        {
            try { if (Directory.Exists(c)) { if (!OurBuild(c)) continue; Directory.Delete(c, true); } Directory.CreateDirectory(c); File.WriteAllText(Path.Combine(c, "t.txt"), "x"); File.Delete(Path.Combine(c, "t.txt")); return c; } catch { }
        }
        return Path.Combine(tempFallback, "out");
    }

    void CleanBuild() { try { if (buildDirUsed != null && Directory.Exists(buildDirUsed)) Directory.Delete(buildDirUsed, true); } catch { } }

    // Asks vicerpf to open a new archive and read its table of contents.
    static bool Readable(string p, string game, string rpf)
    {
        ProcessStartInfo psi = new ProcessStartInfo(Path.Combine(p, "tools", "vicerpf.exe"), "info --exe \"" + Path.Combine(game, "game_scarlett_master.exe") + "\" \"" + rpf + "\"");
        psi.UseShellExecute = false; psi.CreateNoWindow = true; psi.RedirectStandardOutput = true;
        psi.EnvironmentVariables["VICERPF_NAMES"] = Path.Combine(p, "tools", "names.txt");
        using (Process pr = Process.Start(psi)) { pr.StandardOutput.ReadToEnd(); pr.WaitForExit(); return pr.ExitCode == 0; }
    }

    // Our archives are intact and only the plugin is missing or old (new launcher folder, launcher update): no 20 GB rebuild needed.
    static bool PluginOnly(string game, string plug)
    {
        GameProbe g = Probe(game); bool k = g.dm == 'K' && g.sm == 'K', e = g.dm == 'E' && g.sm == 'E';
        return g.marker && !g.stale && !g.half && (k || e) && !SigReady(plug);
    }

    static void DropParked(string data, string story) { foreach (string f in new string[] { data + ".ku", story + ".ku" }) if (File.Exists(f)) File.Delete(f); }

    void Work(string game, string plug, bool install, bool text, bool menu)
    {
        string p = Path.Combine(temp, "p");
        string data = Path.Combine(game, "data.rpf"), story = Path.Combine(game, "pack", "story000", "story000.rpf");
        if (install) { Extract(); Directory.CreateDirectory(plug); }
        if (text && !install) { string run0 = RunningGame(); if (run0 != null) throw new Exception("یاری یان لانچەر کراوەیە (" + run0 + "). هیچ شتێک نەگۆڕدرا."); }
        if (text && CanRepair(game)) { Repair(game); Log("فایلە ڕەسەنەکانی یاری گەڕێنرانەوە."); }
        if (text)
        {
            if (install && PluginOnly(game, plug)) { InstallSig(Path.Combine(p, "plugins"), plug); Log("پلاگین دانرا."); }
            else if (install)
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
                if (gp0.stale && !GoodPair(data, story)) throw new Exception("فایلەکانی یاری وەشانی ناسراو نین. هیچ شتێک نەگۆڕدرا.");
                if (gp0.stale) { Log("یاری دوای دامەزراندنەکەی پێشوو نوێ کراوەتەوە: فایلی ڕەسەنی کۆن دەسڕدرێتەوە و فایلە نوێیەکانی یاری بەکار دێن."); try { DropParked(data, story); File.Delete(data + ".original"); File.Delete(story + ".original"); File.Delete(data + ".kurdish"); } catch { } }
                else
                {
                    // renames only: the untouched English files are in place before any old Kurdish file is deleted
                    if (gp0.mod && !(GoodPair(gp0.dm == 'E' ? data : data + ".original", gp0.sm == 'E' ? story : story + ".original"))) throw new Exception("فایلە ڕەسەنەکانی یاری ناتەواون. هیچ شتێک نەگۆڕدرا.");
                    ToEnglish(data); ToEnglish(story);
                    if (File.Exists(data + ".original") || File.Exists(story + ".original") || !GoodPair(data, story)) throw new Exception("فایلە ڕەسەنەکانی یاری ناتەواون. هیچ فایلێکی ڕەسەن نەسڕایەوە.");
                    DropParked(data, story); File.Delete(data + ".kurdish");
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
                if (pr.ExitCode != 0 || !File.Exists(nd) || !File.Exists(ns)) throw new Exception("بنیاتنانی شکستی هێنا. هیچ شتێک لە یاریەکە نەگۆڕدرا.");
                long od0 = Sz(data), os0 = Sz(story);
                if (Sz(nd) < od0 * 9 / 10 || (File.Exists(ns) && Sz(ns) < os0 * 9 / 10)) throw new Exception("فایلی بنیاتنراو ناتەواوە (کورتتر لە ڕەسەنەکە). هیچ شتێک نەگۆڕدرا. شوێنی بەتاڵ و دیسکەکە بپشکنە، پاشان دووبارە هەوڵ بدەرەوە.");
                // last checks before the only step that touches the game folder
                if (!Intact(nd) || !Intact(ns) || !Readable(p, game, nd) || !Readable(p, game, ns)) throw new Exception("فایلی بنیاتنراو ناتەواوە. هیچ شتێک لە یاریەکە نەگۆڕدرا.");
                if (!GoodPair(data, story)) throw new Exception("فایلەکانی یاری لە کاتی بنیاتناندا گۆڕاون. هیچ شتێک نەگۆڕدرا.");
                FlushFile(nd); FlushFile(ns);
                string run = RunningGame(); if (run != null) throw new Exception("یاری یان لانچەر کراوەتەوە (" + run + "). هیچ شتێک نەگۆڕدرا. دایبخە و دووبارە هەوڵ بدەرەوە.");
                try
                {
                    File.Move(data, data + ".original"); File.Move(nd, data);
                    if (File.Exists(ns)) { File.Move(story, story + ".original"); File.Move(ns, story); }
                }
                catch
                {
                    // put the untouched files back at once
                    foreach (string f in new string[] { data, story }) try { if (File.Exists(f + ".original")) { if (File.Exists(f)) File.Delete(f); File.Move(f + ".original", f); } } catch { }
                    throw;
                }
                try { File.WriteAllText(data + ".kurdish", Sz(data) + " " + Sz(story) + " " + od0 + " " + os0); } catch { }
                InstallSig(Path.Combine(p, "plugins"), plug);
                Log("وەرگێڕانی کوردی دامەزرا. زمانی یاریەکە بکە بە English.");
            }
            else
            {
                GameProbe gr = Probe(game);
                if (gr.stale)
                {
                    if (GoodPair(data, story)) { DropParked(data, story); File.Delete(data + ".original"); File.Delete(story + ".original"); }
                    else foreach (string f in new string[] { data, story }) if (File.Exists(f + ".original")) { string keep = f + ".original-old"; for (int n = 2; File.Exists(keep); n++) keep = f + ".original-old" + n; File.Move(f + ".original", keep); }
                    DropParked(data, story); File.Delete(data + ".kurdish");
                    Log("فایلەکانی ئێستای یاری دەستیان لێ نەدرا.");
                }
                else if (gr.dm == 'N' && gr.sm == 'N') { }   // already repaired above
                else if (gr.dm == 'E' && gr.sm == 'E') { DropParked(data, story); File.Delete(data + ".kurdish"); Log("فایلە کوردییەکان سڕانەوە. فایلی ڕەسەنی یاری وەک خۆی ماوە."); }
                else
                {
                    if (!GoodPair(gr.dm == 'E' ? data : data + ".original", gr.sm == 'E' ? story : story + ".original")) throw new Exception("فایلە ڕەسەنەکان (.original) لەگەڵ وەشانی ناسراو یەک ناگرنەوە، بۆیە هیچ فایلێک نەسڕایەوە. بۆ ئینگلیزی دوگمەی «گۆڕین بۆ ئینگلیزی» بەکار بهێنە.");
                    // the English files must be in place before any Kurdish file is deleted
                    ToEnglish(data); ToEnglish(story);
                    if (Mode(data) != 'E' || Mode(story) != 'E') throw new Exception("فایلە ڕەسەنەکان ناتەواون. هیچ فایلێک نەسڕایەوە.");
                    DropParked(data, story); File.Delete(data + ".kurdish"); Log("data.rpf و story000.rpf ی ڕەسەن گەڕانەوە.");
                }
                foreach (string sn in new string[] { SigName, SigDll }) if (OwnsSig(plug, sn)) DropFile(plug, sn, ReadList(plug));
                DropSwitchedOff(plug);
            }
        }
        if (menu)
        {
            if (install) { InstallMenu(Path.Combine(p, "kerosene"), plug); Log("مینیوی مۆد (Kerosene) دامەزرا."); }
            else { RemoveMenu(plug); Log("مینیوی مۆد لابرا."); }
        }
        try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
        CleanBuild();
        Log("تەواو بوو.");
    }
}

class PopBtn : Button
{
    public Color Fill = Color.FromArgb(255, 46, 147), Ink = Color.FromArgb(44, 16, 58);
    public Color Back = Color.Empty;
    bool down, hover;
    public PopBtn() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs pe)
    {
        Graphics g = pe.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        g.Clear(Back != Color.Empty ? Back : Parent != null ? Parent.BackColor : Color.White);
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
