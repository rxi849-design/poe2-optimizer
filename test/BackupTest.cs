using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Win32;
using Poe2Optimizer;

class BackupTest
{
    static int Main(string[] a)
    {
        string dir = a[0];
        Directory.CreateDirectory(dir);
        const string K = @"Software\POE2OptimizerSelfTest";
        const string K2 = @"Software\POE2OptimizerSelfTest2\Sub\PerfOptions";
        // исходное состояние: существующее значение 5 и строка
        Util.RegWrite(RegistryHive.CurrentUser, K, "Existing", 5, RegistryValueKind.DWord);
        Util.RegWrite(RegistryHive.CurrentUser, K, "Str", "orig;value", RegistryValueKind.String);

        string ini = Path.Combine(dir, "poe2_production_Config.ini");
        File.WriteAllText(ini, "[DISPLAY]\r\nvsync=true\r\n");

        var s = new BackupSession { Dir = dir };
        s.IniOriginalPath = ini;
        File.Copy(ini, Path.Combine(dir, "backup_copy.ini"), true);
        s.SetReg(RegistryHive.CurrentUser, K, "Existing", 1, RegistryValueKind.DWord);
        s.SetReg(RegistryHive.CurrentUser, K, "Str", "new", RegistryValueKind.String);
        s.SetReg(RegistryHive.CurrentUser, K, "NewValue", 1, RegistryValueKind.DWord);
        s.SetReg(RegistryHive.CurrentUser, K2, "CpuPriorityClass", 6, RegistryValueKind.DWord);
        File.WriteAllText(ini, "[DISPLAY]\r\nvsync=false\r\n");

        BackupSession.WriteScripts(dir, ini, "backup_copy.ini", s.Reg, s.Boost, null, new List<string>(), "SELFTEST");
        Console.WriteLine("after apply: Existing=" + Util.RegRead(RegistryHive.CurrentUser, K, "Existing") + " Str=" + Util.RegRead(RegistryHive.CurrentUser, K, "Str") +
            " NewValue=" + Util.RegRead(RegistryHive.CurrentUser, K, "NewValue") + " K2exists=" + Util.RegKeyExists(RegistryHive.CurrentUser, K2));
        return 0;
    }
}
