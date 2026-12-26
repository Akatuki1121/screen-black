using System;
using System.Drawing;
using System.Windows.Forms;

// 全モニターを真っ黒にするだけの小さな道具。
// マウスを動かす・クリック・キー入力で終了する。常駐しない。
static class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new BlackForm());
    }
}

class BlackForm : Form
{
    Point startPos;
    bool armed;

    public BlackForm()
    {
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Color.Black;
        TopMost = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        // 全モニターを覆う仮想画面いっぱいに広げる（モニター何枚でも対応）
        Bounds = SystemInformation.VirtualScreen;
        Cursor.Hide();
        startPos = Cursor.Position;
        // 起動直後のマウスの微動で即消えないよう、少し待ってから解除を受け付ける
        var timer = new Timer { Interval = 800 };
        timer.Tick += (s, e) => { armed = true; startPos = Cursor.Position; timer.Stop(); };
        timer.Start();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (armed && (Math.Abs(Cursor.Position.X - startPos.X) > 8 ||
                      Math.Abs(Cursor.Position.Y - startPos.Y) > 8))
            Close();
        base.OnMouseMove(e);
    }

    protected override void OnMouseClick(MouseEventArgs e) { if (armed) Close(); }
    protected override void OnKeyDown(KeyEventArgs e) { if (armed) Close(); }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        Cursor.Show();
        base.OnFormClosed(e);
    }
}
