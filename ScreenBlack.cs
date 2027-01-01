using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// 全モニターを真っ黒にするだけの小さな道具。
// モニターごとに1枚ずつ最大化した黒窓を出す（何枚でも対応）。
// 既定は真っ黒なだけ。/ball を付けると小さな丸がゆっくり漂う。
// 起動時に画面の明るさを一番下まで下げ、ESCで終了する時に元の明るさへ戻す。
// マウスでは解除されない。常駐しない。画面オフ命令は使わない。
static class Program
{
    public static bool ShowBall = false;

    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main(string[] args)
    {
        foreach (var arg in args)
            if (arg == "/ball") ShowBall = true;
        SetProcessDPIAware();
        Brightness.Dim();
        Application.EnableVisualStyles();
        foreach (var screen in Screen.AllScreens)
            new BlackForm(screen.Bounds).Show();
        Application.Run();
    }
}

class BlackForm : Form
{
    static Point startPos;
    static bool armed;
    static bool closing;
    static readonly System.Collections.Generic.List<BlackForm> forms =
        new System.Collections.Generic.List<BlackForm>();

    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter,
        int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")]
    static extern IntPtr GetTopWindow(IntPtr hWnd);
    [DllImport("user32.dll")]
    static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    struct RECT { public int L, T, R, B; }
    [DllImport("user32.dll")]
    static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);
    [DllImport("user32.dll")]
    static extern bool UnhookWindowsHookEx(IntPtr hhk);
    [DllImport("user32.dll")]
    static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr GetModuleHandle(string lpModuleName);
    delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);
    static IntPtr keyboardHook;
    static LowLevelKeyboardProc keyboardProc;

    // 黒窓にフォーカスが無くてもESCで解除できるよう、キー入力を見張る。
    static void WatchEscape()
    {
        keyboardProc = (nCode, wParam, lParam) =>
        {
            if (nCode >= 0 && (int)wParam == 0x0100 && Marshal.ReadInt32(lParam) == 0x1B && armed)
                Quit();
            return CallNextHookEx(keyboardHook, nCode, wParam, lParam);
        };
        keyboardHook = SetWindowsHookEx(13, keyboardProc, GetModuleHandle(null), 0);
    }

    // 後から最前面へ出てくる窓に覆われた時だけ、黒窓を最前面へ置き直す。
    // 常に置き直すと画面がちらつくため、上に何か来た時だけにする。
    static void KeepOnTop()
    {
        var timer = new Timer { Interval = 500 };
        timer.Tick += (s, e) =>
        {
            var h = GetTopWindow(IntPtr.Zero);
            while (h != IntPtr.Zero)
            {
                if (IsWindowVisible(h))
                {
                    RECT r;
                    if (GetWindowRect(h, out r) && r.R > r.L && r.B > r.T)
                    {
                        bool ours = false;
                        foreach (var form in forms)
                            if (form.Handle == h) { ours = true; break; }
                        if (!ours)
                            foreach (var form in forms)
                                SetWindowPos(form.Handle, new IntPtr(-1), 0, 0, 0, 0,
                                    0x0001 | 0x0002 | 0x0010); // SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE
                        break;
                    }
                }
                h = GetWindow(h, 2); // GW_HWNDNEXT
            }
        };
        timer.Start();
    }

    // 小さなスクリーンセーバー: 淡い色の丸がゆっくり漂って端で跳ね返る。
    const int BallRadius = 42;
    double ballX, ballY, ballVx, ballVy, hue;
    readonly Random random = new Random();

    void StartScreensaver()
    {
        ballX = ClientSize.Width * (0.25 + random.NextDouble() * 0.5);
        ballY = ClientSize.Height * (0.25 + random.NextDouble() * 0.5);
        ballVx = 1.4; ballVy = 1.0;
        hue = random.NextDouble() * 360;
        var timer = new Timer { Interval = 40 };
        timer.Tick += (s, e) =>
        {
            var old = BallRect();
            ballX += ballVx; ballY += ballVy; hue = (hue + 0.4) % 360;
            if (ballX < BallRadius || ballX > ClientSize.Width - BallRadius) ballVx = -ballVx;
            if (ballY < BallRadius || ballY > ClientSize.Height - BallRadius) ballVy = -ballVy;
            ballX = Math.Max(BallRadius, Math.Min(ClientSize.Width - BallRadius, ballX));
            ballY = Math.Max(BallRadius, Math.Min(ClientSize.Height - BallRadius, ballY));
            Invalidate(old);
            Invalidate(BallRect());
        };
        timer.Start();
    }

    Rectangle BallRect()
    {
        return new Rectangle((int)ballX - BallRadius - 20, (int)ballY - BallRadius - 20,
            BallRadius * 2 + 40, BallRadius * 2 + 40);
    }

    static Color DimColor(double hue)
    {
        // 暗い画面で眩しくならないよう、明るさを抑えた色にする。
        double c = 0.35, x = c * (1 - Math.Abs(hue / 60 % 2 - 1)), m = 0.08;
        double r = 0, g = 0, b = 0;
        if (hue < 60) { r = c; g = x; }
        else if (hue < 120) { r = x; g = c; }
        else if (hue < 180) { g = c; b = x; }
        else if (hue < 240) { g = x; b = c; }
        else if (hue < 300) { r = x; b = c; }
        else { r = c; b = x; }
        return Color.FromArgb((int)((r + m) * 255), (int)((g + m) * 255), (int)((b + m) * 255));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (!Program.ShowBall) { base.OnPaint(e); return; }
        var color = DimColor(hue);
        using (var glow = new SolidBrush(Color.FromArgb(40, color)))
            e.Graphics.FillEllipse(glow, (float)(ballX - BallRadius - 16), (float)(ballY - BallRadius - 16),
                (BallRadius + 16) * 2, (BallRadius + 16) * 2);
        using (var brush = new SolidBrush(color))
            e.Graphics.FillEllipse(brush, (float)(ballX - BallRadius), (float)(ballY - BallRadius),
                BallRadius * 2, BallRadius * 2);
        base.OnPaint(e);
    }

    public BlackForm(Rectangle bounds)
    {
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Color.Black;
        TopMost = true;
        ShowInTaskbar = false;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.Manual;
        // 最大化だとタスクバーの分だけ避けてしまう画面があるため、
        // モニターの領域そのままの大きさで置く。
        Bounds = bounds;
        Cursor.Hide();
        forms.Add(this);
        if (forms.Count == 1) { KeepOnTop(); WatchEscape(); }
        if (Program.ShowBall) StartScreensaver();
        if (startPos == Point.Empty)
        {
            startPos = Cursor.Position;
            // 起動直後のマウスの微動で即消えないよう、少し待ってから解除を受け付ける
            var timer = new Timer { Interval = 800 };
            timer.Tick += (s, e) => { armed = true; startPos = Cursor.Position; timer.Stop(); };
            timer.Start();
        }
    }

    static void Quit()
    {
        if (closing) return;
        closing = true;
        if (keyboardHook != IntPtr.Zero) UnhookWindowsHookEx(keyboardHook);
        Brightness.Restore();
        Cursor.Show();
        Application.Exit();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (armed && e.KeyCode == Keys.Escape) Quit();
    }
}

// 明るさを一番下まで下げて、終了時に元へ戻す。
// 本体画面はWMI、外部モニターはDDC/CI（VCP 0x10）で触る。
// どちらも効かない画面はそのままにし、失敗しても黒窓は出す。
static class Brightness
{
    static int? internalOriginal;
    static readonly System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<IntPtr, uint>> externalOriginals =
        new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<IntPtr, uint>>();

    [DllImport("dxva2.dll")]
    static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);
    [DllImport("dxva2.dll")]
    static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count, [Out] PHYSICAL_MONITOR[] monitors);
    [DllImport("dxva2.dll")]
    static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr hMonitor, byte code, IntPtr type, out uint current, out uint maximum);
    [DllImport("dxva2.dll")]
    static extern bool SetVCPFeature(IntPtr hMonitor, byte code, uint value);
    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromPoint(Point pt, uint flags);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string description;
    }

    public static void Dim()
    {
        try
        {
            using (var searcher = new System.Management.ManagementObjectSearcher(
                "root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                foreach (System.Management.ManagementObject mo in searcher.Get())
                    internalOriginal = Convert.ToInt32(mo["CurrentBrightness"]);
            SetInternal(0);
        }
        catch { internalOriginal = null; }

        foreach (var screen in Screen.AllScreens)
        {
            try
            {
                var center = new Point(
                    screen.Bounds.Left + screen.Bounds.Width / 2,
                    screen.Bounds.Top + screen.Bounds.Height / 2);
                var hmon = MonitorFromPoint(center, 2); // MONITOR_DEFAULTTONEAREST
                uint count;
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hmon, out count) || count == 0) continue;
                var monitors = new PHYSICAL_MONITOR[count];
                if (!GetPhysicalMonitorsFromHMONITOR(hmon, count, monitors)) continue;
                foreach (var m in monitors)
                {
                    uint current, maximum;
                    if (GetVCPFeatureAndVCPFeatureReply(m.hPhysicalMonitor, 0x10, IntPtr.Zero, out current, out maximum))
                    {
                        externalOriginals.Add(new System.Collections.Generic.KeyValuePair<IntPtr, uint>(m.hPhysicalMonitor, current));
                        SetVCPFeature(m.hPhysicalMonitor, 0x10, 0);
                    }
                }
            }
            catch { }
        }
    }

    public static void Restore()
    {
        if (internalOriginal.HasValue)
            try { SetInternal((byte)internalOriginal.Value); } catch { }
        foreach (var pair in externalOriginals)
            try { SetVCPFeature(pair.Key, 0x10, pair.Value); } catch { }
    }

    static void SetInternal(byte level)
    {
        using (var searcher = new System.Management.ManagementObjectSearcher(
            "root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
            foreach (System.Management.ManagementObject mo in searcher.Get())
                mo.InvokeMethod("WmiSetBrightness", new object[] { 1, level });
    }
}
