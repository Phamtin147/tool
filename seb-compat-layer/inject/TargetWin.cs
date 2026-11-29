using System;
using System.Drawing;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;

// Stands in for the exam client: a red window stamped with WDA_EXCLUDEFROMCAPTURE.
class TargetWin
{
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("user32.dll")] static extern bool GetWindowDisplayAffinity(IntPtr h, out uint a);

    [STAThread]
    static void Main()
    {
        var f = new Form();
        f.FormBorderStyle = FormBorderStyle.None;
        f.StartPosition = FormStartPosition.Manual;
        f.Location = new Point(120, 120);
        f.Size = new Size(520, 380);
        f.TopMost = true;
        f.BackColor = Color.Red;

        f.Shown += delegate
        {
            SetWindowDisplayAffinity(f.Handle, 0x11);
            uint a; GetWindowDisplayAffinity(f.Handle, out a);
            Console.WriteLine("TARGET hwnd=" + f.Handle.ToInt64() + " affinity_set=" + a);
            var t = new Thread(delegate()
            {
                for (int i = 0; i < 12; i++)
                {
                    Thread.Sleep(1000);
                    uint x; GetWindowDisplayAffinity(f.Handle, out x);
                    Console.WriteLine("TARGET t+" + i + "s affinity=" + x);
                }
                f.BeginInvoke(new Action(delegate { f.Close(); }));
            });
            t.IsBackground = true; t.Start();
        };
        Application.Run(f);
    }
}
