using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Poe2Optimizer
{
    /// <summary>Анализ системы: нюансы, предупреждения и подсказки.</summary>
    public static class Advisor
    {
        public static void Analyze(SystemReport r)
        {
            var g = r.MainGpu;
            var gm = r.Game;
            const string CPU = "Процессор", GPU = "Видеокарта", RAM = "Память", MON = "Монитор", WIN = "Windows", GAME = "Игра", PWR = "Питание/нагрев", DISK = "Диск";

            // ---------- Игра ----------
            if (gm.InstallDir == null) r.Add(Severity.Warning, GAME, "Папка Path of Exile 2 не найдена автоматически. Настройки конфига применить можно, но привязку GPU и приоритет программа пропишет на стандартные имена exe.");
            else r.Add(Severity.Ok, GAME, "Найдена игра (" + gm.Source + "): " + gm.InstallDir);
            if (!gm.ConfigExists) r.Add(Severity.Critical, GAME, "Не найден poe2_production_Config.ini. Запустите игру один раз, дойдите до выбора персонажа и закройте её — после этого конфиг появится.");
            if (gm.IsRunning) r.Add(Severity.Critical, GAME, "Path of Exile 2 сейчас запущена. Перед применением настроек закройте игру, иначе при выходе она перезапишет конфиг.");
            if (gm.DocumentsOnOneDrive) r.Add(Severity.Warning, GAME, "Папка «Документы» синхронизируется с OneDrive. Синхронизация может откатывать конфиг PoE 2 и вызывать подлагивания. Совет: исключите «My Games» из синхронизации.");
            if (gm.ShaderCacheBreakdown.Count > 0)
            {
                string parts = string.Join(", ", gm.ShaderCacheBreakdown.Select(kv => kv.Key + ": " + Util.Bytes(kv.Value)));
                if (gm.ShaderCacheBytes >= 4L * 1024 * 1024 * 1024)
                    r.Add(Severity.Warning, GAME, "Кэш шейдеров PoE 2 разросся до " + Util.Bytes(gm.ShaderCacheBytes) + " (" + parts + "). Если после патча есть статтеры или вылеты при загрузке — очистите содержимое папок во вкладке «Оптимизация».");
                else
                    r.Add(Severity.Ok, GAME, "Кэш шейдеров PoE 2: " + Util.Bytes(gm.ShaderCacheBytes) + " (" + parts + ").");
            }
            else if (gm.ShaderCacheBytes > 0)
            {
                r.Add(gm.ShaderCacheBytes >= 4L * 1024 * 1024 * 1024 ? Severity.Warning : Severity.Ok, GAME, "Кэш шейдеров PoE 2: " + Util.Bytes(gm.ShaderCacheBytes) + ".");
            }
            else
            {
                r.Add(Severity.Info, GAME, "Папки ShaderCacheD3D12 / ShaderCacheVulkan не найдены или ещё не созданы.");
            }
            if (gm.ConfigExists) AnalyzeConfig(r, gm.ConfigPath, GAME);

            // ---------- Диск ----------
            const long GB = 1024L * 1024 * 1024;
            if (gm.InstallDir != null)
            {
                if (gm.DriveType.Contains("HDD")) r.Add(Severity.Critical, DISK, "Игра стоит на HDD. PoE 2 постоянно подгружает ресурсы: на HDD будут долгие загрузки, позднее появление текстур и фризы. Перенесите игру на SSD — это самое сильное улучшение плавности.");
                else if (gm.DriveType.Contains("SSD")) r.Add(Severity.Ok, DISK, "Игра на " + gm.DriveType + " (" + gm.DriveLetter + ":).");
                if (gm.DriveFreeBytes >= 0)
                {
                    if (gm.DriveFreeBytes < 10L * GB)
                        r.Add(Severity.Critical, DISK, "На диске с игрой (" + gm.DriveLetter + ":) критически мало места: " + Util.Bytes(gm.DriveFreeBytes) + ". Освободите минимум 20 ГБ для патчей, кэша шейдеров и стабильной работы SSD.");
                    else if (gm.DriveFreeBytes < 20L * GB)
                        r.Add(Severity.Warning, DISK, "На диске с игрой (" + gm.DriveLetter + ":) свободно всего " + Util.Bytes(gm.DriveFreeBytes) + ". Для патчей и кэша шейдеров рекомендуется 20+ ГБ.");
                    else
                        r.Add(Severity.Ok, DISK, "На диске с игрой (" + gm.DriveLetter + ":) свободно " + Util.Bytes(gm.DriveFreeBytes) + ".");
                }
            }
            if (r.SystemDriveFreeBytes >= 0 && !string.Equals(r.SystemDriveLetter, gm.DriveLetter, StringComparison.OrdinalIgnoreCase))
            {
                if (r.SystemDriveFreeBytes < 10L * GB)
                    r.Add(Severity.Critical, DISK, "На системном диске (" + r.SystemDriveLetter + ":) критически мало места: " + Util.Bytes(r.SystemDriveFreeBytes) + ". Нужен запас для pagefile.sys и кэша шейдеров (минимум 15–20 ГБ).");
                else if (r.SystemDriveFreeBytes < 20L * GB)
                    r.Add(Severity.Warning, DISK, "На системном диске (" + r.SystemDriveLetter + ":) свободно " + Util.Bytes(r.SystemDriveFreeBytes) + ". Для pagefile.sys и кэша шейдеров желательно 20+ ГБ.");
                else
                    r.Add(Severity.Ok, DISK, "На системном диске (" + r.SystemDriveLetter + ":) свободно " + Util.Bytes(r.SystemDriveFreeBytes) + ".");
            }

            // ---------- CPU ----------
            r.Add(Severity.Info, CPU, string.Format("{0} — {1} / {2}, класс производительности для PoE: {3}/5.",
                r.CpuName,
                Util.Plural(r.CpuCores, "ядро", "ядра", "ядер"),
                Util.Plural(r.CpuThreads, "поток", "потока", "потоков"),
                r.CpuTier));
            if (r.CpuTier <= 2) r.Add(Severity.Warning, CPU, "PoE 2 в эндгейме упирается в процессор (сотни монстров, эффекты, логика). На вашем CPU основной прирост дадут: Dynamic Culling, ограничение FPS, XMP и закрытие фоновых программ, а не только снижение графики.");
            if (r.CpuX3D) r.Add(Severity.Ok, CPU, "Процессор с 3D V-Cache — отлично подходит для PoE 2 (игра очень чувствительна к кэшу).");
            if (r.CpuDualCcdX3D) r.Add(Severity.Warning, CPU, "Двухчиплетный X3D: игра должна работать на ядрах с V-Cache. Нужны: свежий чипсетный драйвер AMD, схема питания «Сбалансированная» (не «Высокая производительность»!), Xbox Game Bar включён и PoE 2 отмечена в нём как игра. Программа не будет ставить вам «Высокую производительность».");
            if (r.CpuVendor == Vendor.Intel && System.Text.RegularExpressions.Regex.IsMatch(r.CpuName, @"i[579]-1[34]\d{3}"))
                r.Add(Severity.Critical, CPU, "Intel Core 13/14 поколения: обязательно обновите BIOS до версии с микрокодом 0x12B или новее (защита от деградации). Вылеты PoE 2 при компиляции шейдеров или загрузке зон часто бывают первым симптомом нестабильности этих CPU.");
            if (r.CpuHybrid) r.Add(Severity.Info, CPU, "Гибридный CPU (P+E ядра): держите Windows 11 и Game Mode включённым — планировщик будет ставить игру на производительные ядра.");

            // ---------- GPU ----------
            r.Add(Severity.Info, GPU, string.Format("{0} — {1} видеопамяти, класс для PoE: {2}/5.", g.Name, g.VramMB > 0 ? Util.Bytes(g.VramMB * 1024L * 1024) : "?", g.Tier));
            if (g.VramMB > 0 && g.VramMB < 6000 && !g.IsIntegrated) r.Add(Severity.Warning, GPU, "Мало видеопамяти для PoE 2. Текстуры будут ограничены, чтобы не было фризов от выгрузки в ОЗУ.");
            if (g.IsIntegrated) r.Add(Severity.Warning, GPU, "Работа на встроенной графике. Ожидайте 30–60 FPS на минимальных настройках; обязательно двухканальная память — встроенная графика берёт её как видеопамять.");
            if (r.HybridGraphics) r.Add(Severity.Warning, GPU, "Две видеокарты (встроенная + дискретная). Программа пропишет игре «Высокопроизводительный GPU». На ноутбуке с MUX-переключателем включите в фирменной утилите режим «только дискретная» (dGPU/Ultimate) — это +10–25% FPS.");
            if (g.DriverDate.HasValue && (DateTime.Now - g.DriverDate.Value).TotalDays > 180)
                r.Add(Severity.Warning, GPU, "Драйвер видеокарты старше 6 месяцев (" + g.DriverDate.Value.ToString("dd.MM.yyyy") + "). Для PoE 2 важно обновлять драйвер: исправления DX12/Vulkan и шейдеров.");
            if (g.Vendor == Vendor.Nvidia) r.Add(Severity.Info, GPU, "NVIDIA: в Панели управления NVIDIA → Управление параметрами 3D поставьте «Размер кэша шейдеров» = 10–100 ГБ или «Без ограничений» (сильно уменьшает микрофризы), «Режим низкой задержки» = Вкл. Если у вас G-Sync — там же «Вертикальный синхроимпульс» = Вкл (в игре VSync выключен, FPS ограничен программой).");
            if (g.Vendor == Vendor.Amd) r.Add(Severity.Info, GPU, "AMD: в Adrenalin для PoE 2 отключите Radeon Boost и Chill (дают скачки времени кадра), Anti-Lag можно оставить. При вылетах на DX12 используйте Vulkan — и наоборот.");
            if (g.Vendor == Vendor.Intel && !g.IsIntegrated) r.Add(Severity.Info, GPU, "Intel Arc: нужен включённый Resizable BAR в BIOS — без него Arc теряет до 30–40% производительности.");

            // ---------- RAM ----------
            int sticks = r.Ram.Count;
            if (sticks > 0)
                r.Add(Severity.Info, RAM, string.Format("{0} {1}, {2} шт., работает на {3} MT/s{4}.", Util.Bytes(r.RamTotalMB * 1024L * 1024), r.RamType, sticks, r.RamConfigured, r.RamRated > r.RamConfigured ? " (заявлено модулем: " + r.RamRated + ")" : ""));
            else
                r.Add(Severity.Info, RAM, "Объём ОЗУ: " + Util.Bytes(r.RamTotalMB * 1024L * 1024) + ". Частоту и XMP определить не удалось (WMI недоступен). Проверьте частоту в Диспетчере задач → Производительность → Память.");
            if (r.RamTotalMB > 0 && r.RamTotalMB < 15000) r.Add(Severity.Critical, RAM, "Меньше 16 ГБ ОЗУ. PoE 2 в эндгейме занимает 10–14 ГБ — будут фризы и подкачка. Рекомендуется 16 ГБ, комфортно 32 ГБ.");
            if (r.RamAvailMB >= 0)
            {
                string availTxt = Util.Bytes(r.RamAvailMB * 1024L * 1024);
                string usageTxt;
                int usedPct = 0;
                if (r.RamTotalMB > 0)
                {
                    long usedMB = Math.Max(0, r.RamTotalMB - r.RamAvailMB);
                    usedPct = (int)Math.Round(100.0 * usedMB / r.RamTotalMB);
                    usageTxt = string.Format("занято {0} из {1} ({2}%), свободно {3}",
                        Util.Bytes(usedMB * 1024L * 1024),
                        Util.Bytes(r.RamTotalMB * 1024L * 1024),
                        usedPct,
                        availTxt);
                }
                else
                {
                    usageTxt = "свободно " + availTxt;
                }

                if (!gm.IsRunning && (r.RamAvailMB < 4096 || usedPct >= 85))
                    r.Add(Severity.Critical, RAM, "Высокая занятость ОЗУ без запущенной PoE 2: " + usageTxt + ". Закройте лишние фоновые программы, иначе в игре будут фризы и вылеты.");
                else if (!gm.IsRunning && (r.RamAvailMB < 6144 || usedPct >= 75))
                    r.Add(Severity.Warning, RAM, "Повышенная занятость ОЗУ перед запуском игры: " + usageTxt + ". Закройте лишние вкладки браузера и фоновый софт.");
                else if (gm.IsRunning && (r.RamAvailMB < 2048 || usedPct >= 92))
                    r.Add(Severity.Critical, RAM, "ОЗУ почти исчерпана во время игры: " + usageTxt + ".");
                else if (gm.IsRunning && (r.RamAvailMB < 4096 || usedPct >= 85))
                    r.Add(Severity.Warning, RAM, "Высокая занятость ОЗУ во время игры: " + usageTxt + ".");
                else
                    r.Add(Severity.Ok, RAM, "Занятость ОЗУ в норме: " + usageTxt + ".");
            }
            if (sticks == 1 && !r.RamType.StartsWith("LP")) r.Add(Severity.Critical, RAM, "Установлена одна планка памяти — одноканальный режим. Для PoE 2 это минус 15–30% FPS в тяжёлых сценах (а для встроенной графики — ещё больше). Добавьте вторую такую же планку.");
            if (sticks >= 2 && r.Ram.Select(x => x.CapacityMB).Distinct().Count() > 1) r.Add(Severity.Warning, RAM, "Планки разного объёма — часть памяти может работать в одноканальном режиме.");
            if (sticks == 4 && r.RamType == "DDR5") r.Add(Severity.Info, RAM, "4 планки DDR5: контроллер памяти часто не держит высокие частоты XMP с 4 модулями. Если есть вылеты — снизьте частоту или используйте 2 планки.");
            switch (r.XmpStatus)
            {
                case "off":
                    r.Add(Severity.Critical, RAM, string.Format("XMP/EXPO, скорее всего, ВЫКЛЮЧЕН: память работает на {0} MT/s, а модули рассчитаны на большее. Включите XMP (Intel) / EXPO или DOCP (AMD) в BIOS: раздел Ai Tweaker / OC / Extreme Tweaker. Для PoE 2 это +10–25% к минимальному FPS. Программа BIOS не трогает: это ваше ручное действие.", r.RamConfigured));
                    break;
                case "likely_off":
                    r.Add(Severity.Warning, RAM, string.Format("Частота памяти {0} MT/s похожа на стандартную JEDEC — XMP/EXPO, вероятно, не включён. Проверьте в BIOS, если модули поддерживают больше.", r.RamConfigured));
                    break;
                case "on":
                    r.Add(Severity.Ok, RAM, "XMP/EXPO включён или память работает на повышенной частоте (" + r.RamConfigured + " MT/s).");
                    break;
                case "n/a":
                    r.Add(Severity.Info, RAM, "Ноутбук или распаянная память — XMP обычно недоступен, частоту задаёт производитель.");
                    break;
            }

            // ---------- Монитор ----------
            var d = r.Display;
            r.Add(Severity.Info, MON, string.Format("{0}x{1} @ {2} Гц.", d.Width, d.Height, d.Refresh));
            if (d.MaxRefreshAtRes > d.Refresh + 5) r.Add(Severity.Critical, MON, string.Format("Монитор поддерживает {0} Гц, а в Windows выставлено {1} Гц! Параметры → Система → Дисплей → Расширенные параметры дисплея → Частота обновления. Бесплатный прирост плавности.", d.MaxRefreshAtRes, d.Refresh));
            if (d.Width >= 3800 && g.Tier <= 4) r.Add(Severity.Info, MON, "4K для вашей видеокарты тяжело: используйте апскейлинг (DLSS/FSR/XeSS) в режиме «Качество» или «Баланс».");

            // ---------- Питание / нагрев ----------
            if (r.IsLaptop)
            {
                r.Add(Severity.Info, PWR, "Ноутбук: играйте только от сети, в фирменной утилите выберите режим «Производительность» (не «Турбо», если корпус перегревается). Подставка с охлаждением реально снижает троттлинг.");
                if (r.OnBattery) r.Add(Severity.Critical, PWR, "Ноутбук сейчас работает от батареи — производительность урезана в 2–3 раза. Подключите зарядку.");
            }
            string pwrName = r.PowerSchemeName == "" ? "?" : r.PowerSchemeName;
            string pwrLower = pwrName.ToLowerInvariant();
            bool isPowerSaver = string.Equals(r.PowerSchemeGuid, "a1841308-3541-4fab-bc81-f71556f20b4a", StringComparison.OrdinalIgnoreCase)
                || pwrLower.Contains("power saver") || pwrLower.Contains("экономия энергии");
            bool isHighPerf = PowerUtil.IsHighPerf(r.PowerSchemeGuid, r.PowerSchemeName);
            if (r.PowerSchemeName == "")
                r.Add(Severity.Warning, PWR, "Не удалось определить активную схему питания Windows.");
            else if (isPowerSaver)
                r.Add(Severity.Critical, PWR, "Активна схема питания «" + pwrName + "» (экономия энергии) — частоты CPU занижены. Переключите схему на «Высокую производительность» (или «Сбалансированную» для X3D).");
            else if (r.CpuDualCcdX3D)
                r.Add(isHighPerf ? Severity.Warning : Severity.Ok, PWR, isHighPerf
                    ? "Схема питания «" + pwrName + "» — для двухчиплетного X3D рекомендуется «Сбалансированная»."
                    : "Схема питания: «" + pwrName + "» (оптимально для двухчиплетного X3D).");
            else if (!r.IsLaptop)
                r.Add(isHighPerf ? Severity.Ok : Severity.Warning, PWR, isHighPerf
                    ? "Схема питания: «" + pwrName + "»."
                    : "Схема питания: «" + pwrName + "». Для настольного ПК в PoE 2 рекомендуется «Высокая производительность» (вкладка «Оптимизация»).");
            else
                r.Add(Severity.Ok, PWR, "Активная схема питания ноутбука: «" + pwrName + "».");
            r.Add(Severity.Info, PWR, "Защита от троттлинга: программа ограничивает FPS чуть ниже частоты монитора и снижает FPS в фоне. Видеокарта не работает на 100% впустую, температура и шум ниже, частоты стабильнее. Запустите «Тест троттлинга» и «Мониторинг игры» на вкладке «Мониторинг».");

            // ---------- Windows ----------
            r.Add(Severity.Info, WIN, r.OsName + " (сборка " + r.OsBuild + ")" + (r.IsAdmin ? "" : " — программа запущена БЕЗ прав администратора: часть оптимизаций будет недоступна."));
            if (!r.GameModeOn) r.Add(Severity.Warning, WIN, "Игровой режим Windows выключен — программа его включит.");
            if (r.GameDvrBackgroundOn) r.Add(Severity.Warning, WIN, "Фоновая запись Xbox Game Bar (Game DVR) включена: она постоянно пишет видео и грузит GPU. Программа её отключит (сам Game Bar останется).");
            if (!r.PagefileEnabled)
            {
                r.Add(Severity.Critical, WIN, "Файл подкачки (pagefile.sys) ОТКЛЮЧЁН. PoE 2 известна вылетами без файла подкачки даже при 32 ГБ ОЗУ. Задайте минимум 8 ГБ или включите автовыбор (Система → Доп. параметры → Быстродействие → Виртуальная память).");
            }
            else if (r.PagefileAllocatedMB >= 0)
            {
                string pfCur = Util.Bytes(r.PagefileAllocatedMB * 1024L * 1024);
                string pfDetails = r.PagefileMaxMB > 0
                    ? pfCur + " (макс. " + Util.Bytes(r.PagefileMaxMB * 1024L * 1024) + ")"
                    : pfCur + (r.PagefileAuto ? ", автоуправление Windows" : "");
                bool cappedBelow8 = r.PagefileMaxMB > 0 && r.PagefileMaxMB < 8192;
                bool cappedBelow4 = r.PagefileMaxMB > 0 && r.PagefileMaxMB < 4096;
                if ((!r.PagefileAuto && r.PagefileAllocatedMB < 4096) || cappedBelow4)
                    r.Add(Severity.Critical, WIN, "Файл подкачки (pagefile.sys) слишком мал: " + pfDetails + ". Рекомендуемый минимум для PoE 2 — 8 ГБ (лучше 8–16 ГБ или автовыбор).");
                else if (r.PagefileAllocatedMB < 8192 && (!r.PagefileAuto || cappedBelow8))
                    r.Add(Severity.Warning, WIN, "Файл подкачки (pagefile.sys) меньше 8 ГБ: " + pfDetails + ". Для защиты от вылетов PoE 2 увеличьте минимум до 8 ГБ.");
                else if (r.PagefileAllocatedMB < 8192 && r.PagefileAuto)
                    r.Add(r.SystemDriveFreeBytes >= 0 && r.SystemDriveFreeBytes < 16L * GB ? Severity.Warning : Severity.Ok, WIN,
                        "Файл подкачки (pagefile.sys): " + pfDetails + ". Текущий объём меньше 8 ГБ, но Windows сможет расширить его автоматически при достаточном месте на диске.");
                else
                    r.Add(Severity.Ok, WIN, "Файл подкачки (pagefile.sys): " + pfDetails + " (соответствует минимуму 8 ГБ).");
            }
            if (r.Hags == 2) r.Add(Severity.Info, WIN, "Аппаратное планирование GPU (HAGS) включено. Обычно нейтрально; если есть статтеры — попробуйте выключить (Параметры → Дисплей → Графика).");
            if (r.HvciOn) r.Add(Severity.Info, WIN, "Включена «Целостность памяти» (HVCI/VBS). В некоторых играх она стоит 3–10% FPS. Отключение снижает защиту системы, поэтому программа её НЕ трогает: решать вам (Безопасность Windows → Безопасность устройства → Изоляция ядра).");
            if (r.ActiveBrowsersCount >= 2)
                r.Add(Severity.Warning, "Фон", "Открыто сразу " + Util.Plural(r.ActiveBrowsersCount, "браузер", "браузера", "браузеров") + " одновременно — закройте неиспользуемый перед запуском PoE 2, чтобы освободить ОЗУ и видеодекодер.");
            if (r.ActiveOverlays.Count > 0)
                r.Add(Severity.Warning, "Фон", "Обнаружены активные оверлеи (" + r.ActiveOverlays.Count + "): " + string.Join(", ", r.ActiveOverlays) + ". Оверлеи потребляют ОЗУ/GPU и могут вызывать микрофризы.");
            if (r.SqlExpressRunning)
                r.Add(Severity.Warning, "Фон", "Обнаружен фоновый SQL Server (" + r.SqlServiceInfo + (r.SqlRamBytes > 0 ? ", ОЗУ: " + Util.Bytes(r.SqlRamBytes) : "") + "). Если он не нужен во время игры — остановите службу вручную (services.msc).");
            if (r.ActiveBrowsersCount < 2 && r.ActiveOverlays.Count == 0 && !r.SqlExpressRunning && r.HeavyRamApps.Count == 0)
                r.Add(Severity.Ok, "Фон", "Лишних фоновых нагрузок (два браузера, оверлеи, MSSQL$SQLEXPRESS, тяжёлые процессы) не обнаружено.");
            foreach (var h in r.HeavyRamApps)
                r.Add(Severity.Info, "Фон", "Крупный потребитель ОЗУ: " + h + ".");
            foreach (var b in r.BackgroundApps) r.Add(Severity.Info, "Фон", b);
        }

        static void AnalyzeConfig(SystemReport r, string configPath, string cat)
        {
            try
            {
                if ((File.GetAttributes(configPath) & FileAttributes.ReadOnly) != 0)
                    r.Add(Severity.Info, cat, "На poe2_production_Config.ini стоит атрибут «Только чтение». При применении оптимизатор временно снимет его для записи выбранных параметров.");
            }
            catch { }

            IniFile ini;
            try { ini = IniFile.Load(configPath); }
            catch { return; }

            string sec, key, val;
            if (ini.Find(new[] { "renderer_type", "renderer" }, out sec, out key, out val))
            {
                string cur = val.Trim();
                string cl = cur.ToLowerInvariant();
                bool modernGpu = r.MainGpu != null && !r.MainGpu.IsIntegrated && r.MainGpu.PerfIndex >= 30 && (r.MainGpu.VramMB == 0 || r.MainGpu.VramMB >= 2500);
                if (cl == "directx11" && modernGpu)
                    r.Add(Severity.Warning, cat, "В конфиге выбран DirectX11 (" + key + "=" + cur + "). На вашей видеокарте лучше использовать DirectX12" + (r.MainGpu.Vendor == Vendor.Amd ? " или Vulkan" : "") + ".");
                else if (cl == "directx12" || cl == "vulkan" || cl == "directx11")
                    r.Add(Severity.Ok, cat, "Рендерер в конфиге: " + cur + ".");
            }
            if (r.MainGpu != null && r.MainGpu.VramMB > 0 && ini.Find(new[] { "texture_quality" }, out sec, out key, out val))
            {
                string cur = val.Trim();
                string vramTxt = Util.Bytes(r.MainGpu.VramMB * 1024L * 1024);
                var tm = System.Text.RegularExpressions.Regex.Match(cur, "(Low|Medium|High|Ultra|VeryHigh)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (tm.Success)
                {
                    string lvl = tm.Groups[1].Value.ToLowerInvariant();
                    bool isHigh = lvl == "high" || lvl == "ultra" || lvl == "veryhigh";
                    bool isMed = lvl == "medium";
                    if (isHigh && r.MainGpu.VramMB < 7000)
                        r.Add(Severity.Critical, cat, "texture_quality=" + cur + " слишком высоко для " + vramTxt + " VRAM — возможны сильные фризы и выгрузка текстур в ОЗУ. Снизьте до Medium/Low.");
                    else if (isHigh && r.MainGpu.VramMB < 10000)
                        r.Add(Severity.Warning, cat, "texture_quality=" + cur + " впритык для " + vramTxt + " VRAM — в эндгейме на картах надёжнее Medium.");
                    else if (isMed && r.MainGpu.VramMB < 4000)
                        r.Add(Severity.Warning, cat, "texture_quality=" + cur + " тяжело для " + vramTxt + " VRAM — рекомендуется Low.");
                    else
                        r.Add(Severity.Ok, cat, "Качество текстур (" + cur + ") соответствует объёму VRAM (" + vramTxt + ").");
                }
                else
                {
                    r.Add(Severity.Info, cat, "В конфиге задано texture_quality=" + cur + " (VRAM: " + vramTxt + "). Ориентир в меню игры: Low до 4 ГБ, Medium 6–8 ГБ, High от 10–12 ГБ.");
                }
            }
            if (ini.Find(new[] { "engine_multithreading_mode", "engine_multithreading", "multithreading" }, out sec, out key, out val))
            {
                string cl = val.Trim().ToLowerInvariant();
                if (cl == "disabled" || cl == "false" || cl == "0" || cl == "off")
                    r.Add(Severity.Critical, cat, "В конфиге отключена многопоточность движка (" + key + "=" + val.Trim() + ") — это резко снижает FPS на любом современном CPU. Включите во вкладке «Оптимизация».");
                else
                    r.Add(Severity.Ok, cat, "Многопоточность движка включена (" + key + "=" + val.Trim() + ").");
            }
            if (ini.Find(new[] { "vsync", "vertical_sync", "use_vsync" }, out sec, out key, out val))
            {
                string cl = val.Trim().ToLowerInvariant();
                if (cl == "true" || cl == "1" || cl == "on" || cl == "enabled")
                    r.Add(Severity.Warning, cat, "В конфиге включён VSync (" + key + "=" + val.Trim() + ") — повышает задержку ввода. Лучше выключить и использовать лимит FPS.");
                else if (cl == "false" || cl == "0" || cl == "off" || cl == "disabled")
                    r.Add(Severity.Ok, cat, "VSync в конфиге отключён.");
            }
            if (ini.Find(new[] { "use_dynamic_particle_culling2", "dynamic_culling", "use_dynamic_particle_culling" }, out sec, out key, out val))
            {
                string cl = val.Trim().ToLowerInvariant();
                if (cl == "false" || cl == "0" || cl == "off")
                    r.Add(Severity.Warning, cat, "В конфиге выключен Dynamic Culling (" + key + "=" + val.Trim() + ") — в плотных пачках и Breach экран перегружается частицами и проседает FPS.");
                else
                    r.Add(Severity.Ok, cat, "Dynamic Culling включён (" + key + "=" + val.Trim() + ").");
            }
            if (r.MainGpu != null && r.MainGpu.Tier <= 3 && ini.Find(new[] { "global_illumination_detail", "global_illumination" }, out sec, out key, out val))
            {
                int gi;
                if (int.TryParse(val.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out gi) && gi > 0)
                    r.Add(Severity.Warning, cat, "В конфиге включено Global Illumination (" + key + "=" + gi + ") на видеокарте класса " + r.MainGpu.Tier + "/5 — это самая тяжёлая настройка освещения в PoE 2.");
            }
            if (r.CpuTier <= 3 && ini.Find(new[] { "channel_count" }, out sec, out key, out val))
            {
                if (val.Trim().Equals("high", StringComparison.OrdinalIgnoreCase))
                    r.Add(Severity.Warning, cat, "Высокое число звуковых каналов (channel_count=high) при CPU класса " + r.CpuTier + "/5 — снижение до low уменьшает фризы в замесах.");
            }

            var noise = new List<string>();
            if (ini.Find(new[] { "bloom_strength" }, out sec, out key, out val))
            {
                double b;
                if (double.TryParse(val.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out b) && b > 0.15)
                    noise.Add("Bloom=" + b.ToString("0.00", CultureInfo.InvariantCulture));
            }
            if (ini.Find(new[] { "screenspace_effects" }, out sec, out key, out val) && val.Trim() == "1")
                noise.Add("Screen Space");
            if (ini.Find(new[] { "time_manipulation_effects" }, out sec, out key, out val) && val.Trim().Equals("true", StringComparison.OrdinalIgnoreCase))
                noise.Add("искажения времени");
            if (ini.Find(new[] { "runic_ward_screenspace_effects" }, out sec, out key, out val) && val.Trim().Equals("true", StringComparison.OrdinalIgnoreCase))
                noise.Add("Runic Ward");
            if (noise.Count >= 2)
                r.Add(Severity.Info, cat, "Активны эффекты визуального шума: " + string.Join(", ", noise) + ". Чтобы бой читался чище — отметьте «Чистый экран» во вкладке «Оптимизация».");

            if (ini.Find(new[] { "networking_type" }, out sec, out key, out val) && val.Trim().Equals("lockstep", StringComparison.OrdinalIgnoreCase))
                r.Add(Severity.Info, cat, "Сетевой режим: lockstep. Если при нормальном FPS персонаж «замирает» и затем ускоряется — попробуйте predictive в меню игры.");
        }
    }
}
