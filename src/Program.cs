using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace Poe2Optimizer
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // CLI:  --report <файл>       сканирование + план в текстовый файл (без изменений системы)
            //       --restore <папка>     запустить откат из папки бэкапа
            //       --screenshots <папка> снять скриншоты всех вкладок для проверки вёрстки
            //       --lang <код>          язык интерфейса (ru, en, zh, ko, ja, de, pt-BR, es, fr, pl)
            string langOverride = null;
            int li = Array.IndexOf(args, "--lang");
            if (li >= 0 && li + 1 < args.Length) langOverride = args[li + 1];
            Loc.Init(langOverride);
            string themeOverride = null;
            int ti = Array.IndexOf(args, "--theme");
            if (ti >= 0 && ti + 1 < args.Length) themeOverride = args[ti + 1];
            PoeTheme.LoadSaved(themeOverride);
            int repIdx = Array.IndexOf(args, "--report");
            if (repIdx >= 0 && repIdx + 1 < args.Length)
            {
                string repOut = args[repIdx + 1];
                try
                {
                    var r = Scanner.Scan(null);
                    int ci = Array.IndexOf(args, "--config");
                    if (ci >= 0 && ci + 1 < args.Length)
                    {
                        r.Game.ConfigPath = args[ci + 1];
                        r.Game.ConfigExists = File.Exists(args[ci + 1]);
                        r.Findings.Clear();
                        Advisor.Analyze(r);
                    }
                    var o = new PlanOptions { AntiThrottle = r.IsLaptop };
                    if (Array.IndexOf(args, "--balanced") >= 0) o.Profile = Profile.Balanced;
                    if (Array.IndexOf(args, "--ultra") >= 0) { o.Profile = Profile.UltraPerf; o.CleanScreen = true; o.MuteSfxCpu = true; }
                    var plan = GameOptimizer.BuildPlan(r, o);
                    var tw = SystemTweaks.Build(r, o, plan);
                    File.WriteAllText(repOut, Report.Build(r, plan, tw, null), new UTF8Encoding(true));
                    if (Array.IndexOf(args, "--apply-ini") >= 0 && r.Game.ConfigExists) GameOptimizer.Apply(r.Game.ConfigPath, plan.Changes);
                    return 0;
                }
                catch (Exception ex) { File.WriteAllText(repOut, "ERROR: " + ex); return 1; }
            }
            int rstIdx = Array.IndexOf(args, "--restore");
            if (rstIdx >= 0 && rstIdx + 1 < args.Length)
            {
                string err;
                return Engine.RunRestore(args[rstIdx + 1], out err) ? 0 : 1;
            }

            string shotDir = null;
            string cfgOverride = null;
            int si = Array.IndexOf(args, "--screenshots");
            if (si >= 0 && si + 1 < args.Length) shotDir = args[si + 1];
            int cfgi = Array.IndexOf(args, "--config");
            if (cfgi >= 0 && cfgi + 1 < args.Length) cfgOverride = args[cfgi + 1];

            if (shotDir != null)
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(cfgOverride, shotDir));
                return 0;
            }

            bool created;
            using (var mutex = new Mutex(true, "POE2Optimizer_SingleInstance", out created))
            {
                if (!created) { MessageBox.Show(Loc.T("prog.already"), "POE2 Optimizer"); return 0; }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += (s, e) => MessageBox.Show(Loc.F("prog.err", e.Exception.Message), "POE2 Optimizer", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Application.Run(new MainForm());
            }
            return 0;
        }
    }
}
