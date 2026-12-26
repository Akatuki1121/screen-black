using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// 全モニターを真っ黒にするだけの小さな道具。
// モニターごとに1枚ずつ最大化した黒窓を出す（何枚でも対応）。
// 黒い画面には、小さな丸がゆっくり漂うスクリーンセーバーを添える。
// ESCキーで終了する。マウスでは解除されない。常駐しない。
static class Program
{
    [DllImport("user32.dll")]
    static extern bool SetProcessDPIAware();

    [STAThread]
    static void Main()
    {
        SetProcessDPIAware();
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
        StartScreensaver();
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
        Cursor.Show();
        Application.Exit();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (armed && e.KeyCode == Keys.Escape) Quit();
    }
}
