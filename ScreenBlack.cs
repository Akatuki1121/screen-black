using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// 全モニターを真っ黒にするだけの小さな道具。
// モニターごとに1枚ずつ最大化した黒窓を出す（何枚でも対応）。
// マウスを動かす・クリック・キー入力で終了する。常駐しない。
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

    // IMEの表示など、後から最前面へ出てくる窓に覆われないよう、
    // 黒窓を定期的に最前面へ置き直す。
    static void KeepOnTop()
    {
        var timer = new Timer { Interval = 300 };
        timer.Tick += (s, e) =>
        {
            foreach (var form in forms)
                SetWindowPos(form.Handle, new IntPtr(-1), 0, 0, 0, 0,
                    0x0001 | 0x0002 | 0x0010); // SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE
        };
        timer.Start();
    }

    public BlackForm(Rectangle bounds)
    {
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Color.Black;
        TopMost = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Bounds = bounds;
        WindowState = FormWindowState.Maximized;
        Cursor.Hide();
        forms.Add(this);
        if (forms.Count == 1) KeepOnTop();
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
        Cursor.Show();
        Application.Exit();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (armed && (Math.Abs(Cursor.Position.X - startPos.X) > 8 ||
                      Math.Abs(Cursor.Position.Y - startPos.Y) > 8))
            Quit();
        base.OnMouseMove(e);
    }

    protected override void OnMouseClick(MouseEventArgs e) { if (armed) Quit(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (armed) Quit(); }
}
