using System;
using System.Threading;
using System.Windows.Forms;

namespace DirtTownMorePlayers
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length > 0 && args[0].StartsWith("--"))
                return Cli(args);

            bool created;
            using (var mutex = new Mutex(true, "DirtTownMorePlayers.SingleInstance", out created))
            {
                if (!created)
                {
                    MessageBox.Show("Dirt Town More Players is already open.", "Dirt Town More Players", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }

                InitWinForms();
                Application.Run(new MainForm());
                return 0;
            }
        }

        private static void InitWinForms()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
        }

        private static int Cli(string[] args)
        {
            Native.AttachConsole(-1);
            var cmd = args[0].ToLowerInvariant();
            if (cmd == "--snapshot" && args.Length > 1)
            {
                InitWinForms();
                using (var f = new MainForm(true))
                {
                    f.SaveSnapshot(args[1]);
                    Console.WriteLine("saved " + args[1]);
                    return 0;
                }
            }

            if ((cmd == "--scan" || cmd == "--scan-locate") && args.Length > 1)
            {
                Console.WriteLine(GamePatch.ScanFile(args[1], cmd == "--scan-locate"));
                return 0;
            }

            using (var game = new GamePatch())
            {
                var st = game.Refresh();
                if (cmd == "--status")
                {
                    Console.WriteLine(string.Format("state {0}, pid {1}, max players {2}, sites {3}", st, game.Pid, game.CurrentMax, game.Describe()));
                    return 0;
                }

                if (cmd == "--apply" && args.Length > 1 && int.TryParse(args[1], out int n))
                {
                    var r = game.Apply(n);
                    Console.WriteLine((r.Item1 ? "ok: " : "failed: ") + r.Item2 + "  [" + game.Describe() + "]");
                    return r.Item1 ? 0 : 1;
                }

                Console.WriteLine("usage: DirtTownMorePlayers.exe [--status | --apply N | --snapshot file.png | --scan dirttown.exe]");
                return 2;
            }
        }
    }
}
