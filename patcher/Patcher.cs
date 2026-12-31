// 한글 패치 적용기 (korean-patch-release 스킬의 틀로 생성)
// xdelta3.exe(내장)에 패치를 표준 입력으로 넣고, 나온 ISO를 저장하면서 MD5를 함께 확인한다.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: AssemblyTitle("나루토 얼티밋 닌자 스톰 한글 패치 v1.0")]
[assembly: AssemblyProduct("나루토 얼티밋 닌자 스톰 한글 패치 v1.0")]
[assembly: AssemblyVersion("1.0.0.0")]

static class Info
{
    public const string Title = "나루토 얼티밋 닌자 스톰 한글 패치 v1.0", SrcLabel = "PS3 북미판 BLUS30200", SrcNeed = "북미판(BLUS30200)을 복호화한 ISO가 필요합니다.", OutName = "Naruto - Ultimate Ninja Storm (KO).iso", Url = "https://github.com/hollantopia/naruto-storm-korean-patch", Note = "전에 실행한 적이 있다면 RPCS3의 dev_hdd0\\game 안에 있는\nBLUS30200 폴더를 지우거나 옮긴 뒤 실행하세요.";
    public const string PatchName = "NarutoStorm_KO_v1.0.xdelta", PatchMd5 = "d11c439dfcac90650674ee5aad097cb7", SrcMd5 = "0b379debb8ba2e3573eb77fc9164d207", OutMd5 = "6220657bb5604fad25cab5d717a0a37a";
    public const long SrcSize = 7848853504L, OutSize = 7849771008L;
    public static string Filter { get { string e = System.IO.Path.GetExtension(OutName); return e.TrimStart('.').ToUpperInvariant() + " 파일|*" + e; } }
}

class PatchError : Exception { public PatchError(string m) : base(m) { } }

// 창과 분리된 실제 작업. report(단계 문구, 0~1000)
class Job
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern uint GetShortPathName(string l, StringBuilder s, uint n);

    public volatile bool Cancel;
    readonly Action<string, int> report;
    public Job(Action<string, int> r) { report = r; }

    void Check() { if (Cancel) throw new OperationCanceledException(); }

    string Md5(string path, string label, int from, int to)
    {
        using (var h = MD5.Create())
        using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan))
        {
            var b = new byte[4 << 20]; long done = 0; int n;
            while ((n = f.Read(b, 0, b.Length)) > 0)
            {
                Check(); h.TransformBlock(b, 0, n, null, 0); done += n;
                report(label, from + (int)((to - from) * done / f.Length));
            }
            h.TransformFinalBlock(b, 0, 0); return Hex(h.Hash);
        }
    }
    static string Hex(byte[] b) { return BitConverter.ToString(b).Replace("-", "").ToLowerInvariant(); }

    // xdelta3는 시스템 코드 페이지에 없는 글자가 든 경로를 열지 못한다
    static string ToolPath(string p)
    {
        Func<string, bool> ok = s => Encoding.Default.GetString(Encoding.Default.GetBytes(s)) == s;
        if (ok(p)) return p;
        var sb = new StringBuilder(2048);
        if (GetShortPathName(p, sb, 2048) > 0 && ok(sb.ToString())) return sb.ToString();
        throw new PatchError("원본 파일의 경로에 처리할 수 없는 글자가 있습니다.\n파일과 폴더 이름을 영문으로 바꾼 뒤 다시 시도해 주세요.");
    }

    public void Run(string src, string patch, string dst)
    {
        src = Path.GetFullPath(src); dst = Path.GetFullPath(dst);
        if (!File.Exists(src)) throw new PatchError("원본 파일 파일을 찾을 수 없습니다.");
        if (!File.Exists(patch)) throw new PatchError("패치 파일(" + Info.PatchName + ")을 찾을 수 없습니다.\n압축을 푼 폴더에 이 프로그램과 함께 두세요.");
        if (string.Equals(src, dst, StringComparison.OrdinalIgnoreCase)) throw new PatchError("저장할 파일은 원본과 다른 이름이어야 합니다.");
        if (!Directory.Exists(Path.GetDirectoryName(dst))) throw new PatchError("저장할 폴더가 없습니다.");
        long size = new FileInfo(src).Length;
        if (size == Info.OutSize && size != Info.SrcSize) throw new PatchError("이미 한글 패치가 적용된 파일로 보입니다.\n패치하지 않은 원본을 골라 주세요.");
        if (size != Info.SrcSize) throw new PatchError("이 패치에 맞는 원본이 아닙니다.\n\n필요한 크기: " + Info.SrcSize.ToString("N0") + " 바이트\n고른 파일: " + size.ToString("N0") + " 바이트\n\n" + Info.SrcNeed);
        string root = Path.GetPathRoot(dst);
        if (root.Length == 3)
        {
            var di = new DriveInfo(root);
            if (di.AvailableFreeSpace < Info.OutSize + (64L << 20)) throw new PatchError("디스크 공간이 부족합니다. " + root + " 드라이브에 약 " + (Info.OutSize / 1e9).ToString("0.0") + "GB가 필요합니다.");
            if (di.DriveFormat == "FAT32" && Info.OutSize >= 1L << 32) throw new PatchError(root + " 드라이브는 FAT32 형식이라 4GB가 넘는 파일을 저장할 수 없습니다.\n다른 드라이브를 골라 주세요.");
        }
        string tool = ToolPath(src);
        if (Md5(patch, "패치 파일 확인 중", 0, 20) != Info.PatchMd5) throw new PatchError("패치 파일이 손상되었습니다. 다시 내려받아 주세요.");
        string got = Md5(src, "원본 확인 중", 20, 300);
        if (got != Info.SrcMd5) throw new PatchError("이 패치에 맞는 원본이 아닙니다.\n\n필요한 MD5: " + Info.SrcMd5 + "\n고른 파일: " + got);

        string tmp = Path.Combine(Path.GetTempPath(), "kopatch_" + Guid.NewGuid().ToString("N")), exe = Path.Combine(tmp, "xdelta3.exe"), part = dst + ".part";
        Directory.CreateDirectory(tmp); bool made = false;
        try
        {
            using (var r = Assembly.GetExecutingAssembly().GetManifestResourceStream("xdelta3.exe"))
            using (var w = File.Create(exe)) r.CopyTo(w);
            using (var o = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 20)) { made = true; Decode(exe, tool, patch, o); }
            Check();
            if (File.Exists(dst)) File.Delete(dst);
            File.Move(part, dst); made = false; report("완료", 1000);
        }
        finally
        {
            if (made) try { File.Delete(part); } catch { }
            try { Directory.Delete(tmp, true); } catch { }
        }
    }

    void Decode(string exe, string src, string patch, Stream o)
    {
        var si = new ProcessStartInfo(exe, "-d -c -s \"" + src + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        using (var p = Process.Start(si))
        using (var h = MD5.Create())
        {
            var err = new StringBuilder(); p.ErrorDataReceived += (s, e) => { if (e.Data != null) lock (err) err.AppendLine(e.Data); }; p.BeginErrorReadLine();
            var feed = new Thread(() =>
            {
                try { using (var f = File.OpenRead(patch)) f.CopyTo(p.StandardInput.BaseStream, 1 << 20); } catch (IOException) { }
                try { p.StandardInput.Close(); } catch (IOException) { }
            }) { IsBackground = true };
            feed.Start();
            try
            {
                var b = new byte[1 << 20]; long done = 0; int n; var q = p.StandardOutput.BaseStream;
                while ((n = q.Read(b, 0, b.Length)) > 0)
                {
                    Check(); o.Write(b, 0, n); h.TransformBlock(b, 0, n, null, 0); done += n;
                    report("한글 패치 적용 중", 300 + (int)(Math.Min(1.0, (double)done / Info.OutSize) * 695));
                }
                p.WaitForExit(); h.TransformFinalBlock(b, 0, 0);
                if (p.ExitCode != 0) throw new PatchError("패치 적용에 실패했습니다.\n\n" + err.ToString().Trim());
                if (done != Info.OutSize || Hex(h.Hash) != Info.OutMd5) throw new PatchError("만들어진 파일이 올바르지 않습니다. 다시 시도해 주세요.");
            }
            finally { try { if (!p.HasExited) { p.Kill(); p.WaitForExit(); } } catch (InvalidOperationException) { } }
        }
    }
}

class MainForm : Form
{
    readonly TextBox src = new TextBox { ReadOnly = true }, dst = new TextBox { ReadOnly = true };
    readonly Button bs = new Button { Text = "찾아보기..." }, bd = new Button { Text = "바꾸기..." }, go = new Button { Text = "한글 패치 적용", Enabled = false };
    readonly ProgressBar bar = new ProgressBar { Maximum = 1000 };
    readonly Label state = new Label { AutoSize = true, Text = "원본 파일을 고르거나 이 창에 끌어다 놓으세요." };
    readonly string patch = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Info.PatchName);
    Job job; bool closing;

    public MainForm(string first)
    {
        SuspendLayout();
        AutoScaleDimensions = new SizeF(96, 96); AutoScaleMode = AutoScaleMode.Dpi;
        Text = Info.Title; Font = new Font("맑은 고딕", 9F); ClientSize = new Size(560, 268);
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen; AllowDrop = true;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Action<Control, int, int, int, int> put = (c, x, y, w, h) => { c.SetBounds(x, y, w, h); Controls.Add(c); };
        put(new Label { AutoSize = true, Text = "원본 파일 (" + Info.SrcLabel + ")" }, 16, 14, 420, 20); put(src, 16, 36, 420, 25); put(bs, 444, 35, 100, 27);
        put(new Label { AutoSize = true, Text = "한글판을 저장할 파일" }, 16, 74, 420, 20); put(dst, 16, 96, 420, 25); put(bd, 444, 95, 100, 27);
        put(bar, 16, 142, 528, 18); put(state, 16, 168, 528, 40); put(go, 394, 218, 150, 36);
        var link = new LinkLabel { AutoSize = true, Text = "설명서와 문의 (GitHub)" }; put(link, 16, 228, 260, 20);
        link.LinkClicked += (s, e) => { try { Process.Start(Info.Url); } catch (Win32Exception) { } };
        foreach (var c in new Control[] { src, dst, bs, bd, go }) c.BringToFront(); ResumeLayout(false); PerformLayout();

        bs.Click += (s, e) => { using (var d = new OpenFileDialog { Filter = Info.Filter + "|모든 파일|*.*", Title = "원본 파일 고르기" }) if (d.ShowDialog(this) == DialogResult.OK) Pick(d.FileName); };
        bd.Click += (s, e) => { using (var d = new SaveFileDialog { Filter = Info.Filter, Title = "저장할 파일", OverwritePrompt = false, FileName = dst.Text == "" ? Info.OutName : Path.GetFileName(dst.Text), InitialDirectory = dst.Text == "" ? "" : Path.GetDirectoryName(dst.Text) }) if (d.ShowDialog(this) == DialogResult.OK) { dst.Text = d.FileName; Ready(); } };
        DragEnter += (s, e) => { if (job == null && e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
        DragDrop += (s, e) => { var f = (string[])e.Data.GetData(DataFormats.FileDrop); if (job == null && f.Length > 0) Pick(f[0]); };
        go.Click += (s, e) => { if (job == null) Start(); else Stop(); };
        FormClosing += (s, e) => { if (job != null) { e.Cancel = true; if (Stop()) closing = true; } };
        if (first != null) Pick(first);
    }
    void Pick(string f) { src.Text = f; dst.Text = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(f)), Info.OutName); Ready(); }
    void Ready() { go.Enabled = src.Text != "" && dst.Text != ""; if (go.Enabled) ActiveControl = go; bar.Value = 0; if (go.Enabled) state.Text = "준비되었습니다. 원본 파일은 바뀌지 않습니다."; }
    bool Stop()
    {
        if (MessageBox.Show(this, "패치를 중단할까요?", Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return false;
        if (job != null) job.Cancel = true; return true;
    }
    void Busy(bool b) { bs.Enabled = bd.Enabled = !b; go.Text = b ? "중단" : "한글 패치 적용"; }
    void Start()
    {
        if (File.Exists(dst.Text) && !string.Equals(src.Text, dst.Text, StringComparison.OrdinalIgnoreCase) &&
            MessageBox.Show(this, "같은 이름의 파일이 이미 있습니다. 새로 만든 파일로 바꿀까요?\n\n" + dst.Text, Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
        string a = src.Text, b = dst.Text; int last = -1; string lastText = null;
        job = new Job((t, v) => { if (v == last && t == lastText) return; last = v; lastText = t; BeginInvoke((Action)(() => { bar.Value = v; state.Text = t + "... " + (v / 10) + "%"; })); });
        Busy(true);
        var w = new BackgroundWorker(); w.DoWork += (s, e) => job.Run(a, patch, b);
        w.RunWorkerCompleted += (s, e) =>
        {
            job = null; Busy(false);
            if (e.Error == null)
            {
                state.Text = "완료했습니다." + (Info.Note == "" ? "" : " " + Info.Note); bar.Value = 1000;
                MessageBox.Show(this, "한글 패치가 끝났습니다.\n\n" + b + (Info.Note == "" ? "" : "\n\n" + Info.Note), Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                bar.Value = 0; bool c = e.Error is OperationCanceledException; state.Text = c ? "중단했습니다." : "적용하지 못했습니다.";
                if (!c) MessageBox.Show(this, e.Error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            if (closing) Close();
        };
        w.RunWorkerAsync();
    }
}

static class Program
{
    [STAThread]
    static int Main(string[] a)
    {
        // 창 없이 적용: 패치프로그램.exe --cli 원본.iso 결과.iso (종료 코드 0이면 성공, 내용은 결과.iso.log)
        if (a.Length == 3 && a[0] == "--cli")
        {
            try { new Job((t, v) => { }).Run(a[1], Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Info.PatchName), a[2]); return 0; }
            catch (Exception e) { File.WriteAllText(a[2] + ".log", e.Message, Encoding.UTF8); return 1; }
        }
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm(a.Length > 0 && File.Exists(a[0]) ? a[0] : null)); return 0;
    }
}
