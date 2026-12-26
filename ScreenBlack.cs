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
