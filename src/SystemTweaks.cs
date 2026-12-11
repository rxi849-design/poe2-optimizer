using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Poe2Optimizer
{
    public static class PowerUtil
    {
        public const string Balanced = "381b4222-f694-41f0-9685-ff5bb260df2e";
        public const string HighPerf = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
        public const string Ultimate = "e9a42b02-d5df-448d-aa00-03f14749eb61";
        public const string OurName = "POE2 Optimizer - High Performance";

        public static Dictionary<string, string> ListSchemes()
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Regex.Matches(Util.Run("powercfg", "/list"), "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})\\s*\\(([^)]*)\\)"))
                d[m.Groups[1].Value.ToLowerInvariant()] = m.Groups[2].Value.Trim();
            return d;
        }

        public static bool IsHighPerf(string guid, string name)
        {
            guid = (guid ?? "").ToLowerInvariant();
            name = (name ?? "").ToLowerInvariant();
            return guid == HighPerf || guid == Ultimate || name.Contains("high performance") || name.Contains("высокая производительность") ||
                   name.Contains("ultimate") || name.Contains("максимальная производительность") || name.Contains("poe2 optimizer");
        }

        public static bool QueryBoost(string scheme, out int ac, out int dc)
        {
            ac = dc = -1;
            string o = Util.Run("powercfg", "/query " + scheme + " SUB_PROCESSOR PERFBOOSTMODE");
            var ms = Regex.Matches(o, "0x([0-9a-fA-F]{8})");
            if (ms.Count < 2) return false;
            ac = Convert.ToInt32(ms[ms.Count - 2].Groups[1].Value, 16);
            dc = Convert.ToInt32(ms[ms.Count - 1].Groups[1].Value, 16);
            return true;
        }
    }

    public class Tweak
    {
        public string Id = "";
        public string Title = "";
        public string Description = "";
        public bool RequiresAdmin;
        public bool Recommended;
        public bool Reversible = true;
        public bool Available = true;
        public string UnavailableReason = "";
        public Action<BackupSession> Apply;
    }

    public static class SystemTweaks
    {
        public static List<Tweak> Build(SystemReport r, PlanOptions o, Plan plan)
        {
            var list = new List<Tweak>();
            var exes = r.Game.Exes.ToList();
            var names = GameLocator.ExeNames(r);
            bool anti = o.AntiThrottle || r.CpuThrottleDetected || r.LastBottleneck == Bottleneck.Thermal;

            // 1. Высокопроизводительный GPU
            var t1 = new Tweak
            {
                Id = "gpu_pref",
                Title = "Игре — высокопроизводительная видеокарта",
                Description = "Прописывает PoE 2 в «Настройки графики» Windows как приложение для мощного GPU. Критично для ноутбуков с двумя видеокартами, на ПК — просто гарантия.",
                Recommended = true
            };
            if (exes.Count == 0) { t1.Available = false; t1.UnavailableReason = "папка игры не найдена"; }
            t1.Apply = s =>
            {
                foreach (var exe in exes)
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", exe, "GpuPreference=2;", RegistryValueKind.String);
            };
            list.Add(t1);

            // 2. Game Mode
            list.Add(new Tweak
            {
                Id = "game_mode",
                Title = "Включить игровой режим Windows",
                Description = r.GameModeOn ? "Уже включён (будет просто подтверждён)." : "Сейчас выключен. Игровой режим отдаёт приоритет игре и не даёт Windows Update мешать во время игры.",
                Recommended = !r.GameModeOn,
                Apply = s =>
                {
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, RegistryValueKind.DWord);
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1, RegistryValueKind.DWord);
                }
            });

            // 3. Game DVR
            list.Add(new Tweak
            {
                Id = "game_dvr",
                Title = "Отключить фоновую запись Xbox Game Bar",
                Description = r.GameDvrBackgroundOn ? "Сейчас включена: постоянно пишет видео и нагружает GPU. Сам Game Bar (и распознавание игр для X3D) остаётся." : "Уже выключена.",
                Recommended = r.GameDvrBackgroundOn,
                Apply = s =>
                {
                    s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0, RegistryValueKind.DWord);
                    s.SetReg(RegistryHive.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 0, RegistryValueKind.DWord);
                }
            });

            // 4. Схема питания
            var t4 = new Tweak { Id = "power", Title = "Схема питания под игру" };
            bool curHigh = PowerUtil.IsHighPerf(r.PowerSchemeGuid, r.PowerSchemeName);
            if (r.CpuDualCcdX3D)
            {
                t4.Title = "Схема питания: «Сбалансированная» (для X3D)";
                t4.Description = curHigh ? "Сейчас высокая производительность — для двухчиплетного X3D это мешает драйверу парковать ядра без V-Cache. Переключаем на «Сбалансированную»." : "Уже «Сбалансированная» — оптимально для вашего X3D.";
                t4.Recommended = curHigh;
                t4.Available = curHigh;
                if (!curHigh) t4.UnavailableReason = "уже оптимально";
                t4.Apply = s => s.SetActiveScheme(r.PowerSchemeGuid, PowerUtil.Balanced);
            }
            else if (r.IsLaptop)
            {
                t4.Description = "Ноутбук: схему питания не трогаем — производительность задаёт фирменная утилита (Armoury Crate, Vantage, Omen Hub и т.п.). Выберите в ней «Производительность» и играйте от сети.";
                t4.Available = false; t4.UnavailableReason = "ноутбук";
            }
            else
            {
                t4.Title = "Схема питания: «Высокая производительность»";
                t4.Description = curHigh ? "Уже активна схема высокой производительности." : "Процессор не будет сбрасывать частоты в моменты, когда PoE 2 подгружает зону или считает толпу монстров. Нагрев не растёт: лимиты мощности и температуры CPU не меняются.";
                t4.Recommended = !curHigh;
                t4.Available = !curHigh;
                if (curHigh) t4.UnavailableReason = "уже активна (" + r.PowerSchemeName + ")";
                t4.Apply = s =>
                {
                    var schemes = PowerUtil.ListSchemes();
                    string target = null;
                    if (schemes.ContainsKey(PowerUtil.HighPerf)) target = PowerUtil.HighPerf;
                    else
                    {
                        foreach (var kv in schemes) if (kv.Value.IndexOf("POE2 Optimizer", StringComparison.OrdinalIgnoreCase) >= 0) target = kv.Key;
                    }
                    if (target == null)
                    {
                        string outp = Util.Run("powercfg", "/duplicatescheme " + PowerUtil.HighPerf);
                        var m = Regex.Match(outp, "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
                        if (!m.Success) throw new Exception("Схема «Высокая производительность» недоступна на этой системе (Modern Standby). Пропущено.");
                        target = m.Groups[1].Value.ToLowerInvariant();
                        Util.Run("powercfg", "/changename " + target + " \"" + PowerUtil.OurName + "\"");
                        s.CreatedSchemes.Add(target);
                    }
                    s.SetActiveScheme(r.PowerSchemeGuid, target);
                };
            }
            list.Add(t4);

            // 5. Анти-троттлинг: эффективный Turbo Boost
            list.Add(new Tweak
            {
                Id = "boost",
                Title = "Анти-троттлинг: «эффективный» режим Turbo Boost",
                Description = "Процессор разгоняется менее агрессивно: заметно холоднее, частоты не «пилят» из-за перегрева. Максимальная частота сохраняется, когда реально нужна. Рекомендуется для ноутбуков и при обнаруженном троттлинге.",
                RequiresAdmin = true,
                Recommended = anti,
                Apply = s =>
                {
                    string scheme = null;
                    var m = Regex.Match(Util.Run("powercfg", "/getactivescheme"), "([0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})");
                    if (m.Success) scheme = m.Groups[1].Value.ToLowerInvariant();
                    if (scheme == null) throw new Exception("Не удалось определить активную схему питания.");
                    s.SetBoost(scheme, 3);
                }
            });

            // 6. Приоритет процесса
            list.Add(new Tweak
            {
                Id = "priority",
                Title = "Приоритет игры «Выше среднего» (постоянно)",
                Description = "Windows будет запускать PoE 2 с повышенным приоритетом CPU (через стандартный механизм IFEO PerfOptions). Помогает, когда в фоне браузер, Discord, стрим. «Высокий»/«Реального времени» намеренно не ставится: это может вредить системе.",
                RequiresAdmin = true,
                Recommended = r.CpuTier <= 3,
                Apply = s =>
                {
                    foreach (var n in names)
                        s.SetReg(RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + n + @"\PerfOptions", "CpuPriorityClass", 6, RegistryValueKind.DWord);
                }
            });

            // 7. Оптимизация оконных игр (Win11, DX11)
            bool dx11 = plan != null && plan.Renderer == "DirectX11";
            var t7 = new Tweak
            {
                Id = "swap_effect",
                Title = "Оптимизация оконных игр (Windows 11)",
                Description = "Включает flip-model для оконного/безрамочного режима DX11: ниже задержка и работает VRR. Для DX12/Vulkan не нужно.",
                Recommended = dx11,
                Available = r.IsWin11
            };
            if (!r.IsWin11) t7.UnavailableReason = "только Windows 11";
            t7.Apply = s =>
            {
                string cur = Util.RegRead(RegistryHive.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings") as string ?? "";
                string nv;
                if (Regex.IsMatch(cur, "SwapEffectUpgradeEnable=\\d;")) nv = Regex.Replace(cur, "SwapEffectUpgradeEnable=\\d;", "SwapEffectUpgradeEnable=1;");
                else nv = cur + "SwapEffectUpgradeEnable=1;";
                if (nv != cur) s.SetReg(RegistryHive.CurrentUser, @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", nv, RegistryValueKind.String);
            };
            list.Add(t7);

            // 8. Очистка кэша шейдеров PoE 2 (очищаем только содержимое, папки сохраняем)
            var dirs = r.Game.ShaderCacheDirs.ToList();
            list.Add(new Tweak
            {
                Id = "shader_cache",
                Title = "Очистить кэш шейдеров PoE 2 (" + Util.Bytes(r.Game.ShaderCacheBytes) + ")",
                Description = "Только после патча или при вылетах и статтерах на загрузках. Удаляет файлы внутри папок ShaderCache*, сохраняя сами каталоги. Кэш пересоздастся сам, но первые 1–2 карты возможны подлагивания.",
                Recommended = false,
                Reversible = false,
                Available = dirs.Count > 0 && r.Game.ShaderCacheBytes > 0,
                UnavailableReason = dirs.Count == 0 ? "кэш не найден" : "кэш уже пуст",
                Apply = s =>
                {
                    foreach (var d in dirs)
                    {
                        long freed; int failed;
                        int removed = Util.ClearDirContents(d, out freed, out failed);
                        s.Log.Add(string.Format("Очищен кэш шейдеров {0}: удалено {1} ({2}){3}",
                            Path.GetFileName(d), Util.Plural(removed, "файл", "файла", "файлов"), Util.Bytes(freed),
                            failed > 0 ? ", пропущено " + Util.Plural(failed, "занятый файл", "занятых файла", "занятых файлов") : ""));
                    }
                }
            });

            // 9. Необязательная очистка кэша шейдеров NVIDIA DXCache
            if (!string.IsNullOrEmpty(r.Game.NvidiaCacheDir))
            {
                string nvDir = r.Game.NvidiaCacheDir;
                list.Add(new Tweak
                {
                    Id = "nvidia_dxcache",
                    Title = "Очистить кэш шейдеров NVIDIA DXCache (" + Util.Bytes(r.Game.NvidiaCacheBytes) + ")",
                    Description = "Общий кэш драйвера NVIDIA (%LocalAppData%\\NVIDIA\\DXCache). Занятые системой файлы безопасно пропускаются. Используйте только при сильных статтерах после обновления драйвера или патча игры.",
                    Recommended = false,
                    Reversible = false,
                    Available = r.Game.NvidiaCacheBytes > 0,
                    UnavailableReason = "кэш уже пуст",
                    Apply = s =>
                    {
                        long freed; int failed;
                        int removed = Util.ClearDirContents(nvDir, out freed, out failed);
                        s.Log.Add(string.Format("Очищен кэш NVIDIA DXCache: удалено {0} ({1}){2}",
                            Util.Plural(removed, "файл", "файла", "файлов"), Util.Bytes(freed),
                            failed > 0 ? ", пропущено " + Util.Plural(failed, "занятый файл", "занятых файла", "занятых файлов") : ""));
                    }
                });
            }

            if (!r.IsAdmin)
                foreach (var t in list)
                    if (t.RequiresAdmin && t.Available) { t.Available = false; t.UnavailableReason = "нужны права администратора"; }
            return list;
        }
    }
}
