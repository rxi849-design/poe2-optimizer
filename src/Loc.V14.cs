namespace Poe2Optimizer
{
    public static partial class Loc
    {
        static void InitV14()
        {
            Reg("ru", new[,]
            {
                // Entry button & menu item
                { "btn.sys_scan", "Сканер ОС и предпросмотр" },
                { "btn.sys_scan_tip", "Открыть модальное окно архитектурного сканера: настройки Windows, правки игры и проверки драйверов/BIOS." },

                // HardwareDb architecture balance & strategy
                { "arch.bal_cpu", "упор в CPU — бережём процессор, текстуры оставляем чёткими" },
                { "arch.bal_gpu", "упор в GPU/VRAM — облегчаем графику и видеопамять" },
                { "arch.bal_even", "сбалансированная связка CPU и GPU" },

                { "arch.strat_bal", "БАЛАНС КАЧЕСТВА" },
                { "arch.strat_laptop", "ХОЛОДНЫЙ НОУТБУК" },
                { "arch.strat_smart_fps", "УМНЫЙ FPS (CPU)" },
                { "arch.strat_vram6", "РЕЖИМ 6 ГБ VRAM" },
                { "arch.strat_vram8", "РЕЖИМ 8 ГБ VRAM" },
                { "arch.strat_weak", "МАКС. ОБЛЕГЧЕНИЕ" },

                { "arch.summary", "Архитектура: {0} + {1} · API: {2} · текстуры: {3} ({4})." },

                // Smart texture reasons
                { "arch.tex_low_vram", "мало видеопамяти / встройка — Low исключает своп в ОЗУ" },
                { "arch.tex_keep_vram", "большой запас VRAM — Medium вместо мыльного Low без потери FPS" },
                { "arch.tex_low_weak", "режим для слабого ПК — минимальная нагрузка на память" },
                { "arch.tex_ultra_strong", "сильная GPU (11+ ГБ VRAM) — Medium сохраняет чёткость почти без потери FPS" },
                { "arch.tex_low_ultra", "режим Экстрим FPS — минимальный расход VRAM в густых пачках" },
                { "arch.tex_low_6gb", "6 ГБ VRAM — Low предотвращает перелив памяти и падение загрузки GPU в толпе" },
                { "arch.tex_med_6gb", "6 ГБ VRAM в сбалансированном профиле — при просадках опустите до Low" },
                { "arch.tex_high_8gb", "8 ГБ VRAM позволяют High до 1440p в профилях качества/баланса" },
                { "arch.tex_med_8gb", "8 ГБ VRAM — Medium убирает статтеры и оставляет запас под карты" },
                { "arch.tex_high_16gb", "16+ ГБ VRAM — High практически не снижает FPS на этой карте" },
                { "arch.tex_med_12gb", "10–12 ГБ VRAM — Medium даёт стабильный запас в эндгейме / 4K" },
                { "arch.tex_high_12gb", "10–12 ГБ VRAM — достаточно для чётких текстур High без статтеров" },
                { "arch.tex_drop_bn", "снижено на ступень из-за нехватки VRAM по данным мониторинга" },

                // Hardware / driver / BIOS checks
                { "chk.active", "Активен" },
                { "chk.ok", "В порядке" },
                { "chk.update", "Обновить" },
                { "chk.check_new", "Проверить" },
                { "chk.verify", "Уточнить" },
                { "chk.check_bios", "Проверить в BIOS" },
                { "chk.default_unk", "По умолчанию / неизв." },
                { "chk.synced", "Синхронизация ВКЛ" },
                { "chk.local_folder", "Локальная папка" },

                { "chk.drv", "Видеодрайвер" },
                { "chk.drv_old", "Драйверу около {0} дн. Обновление часто исправляет статтеры и утечки памяти в Path of Exile 2." },
                { "chk.drv_ok", "Установлен достаточно свежий драйвер GPU." },
                { "chk.drv_unk", "Дата драйвера не прочиталась — проверьте наличие обновлений в приложении NVIDIA / AMD / Intel." },

                { "chk.nv_cache", "Кэш шейдеров NVIDIA" },
                { "chk.nv_cache_off", "Кэш шейдеров отключён в драйвере! Включите в Панели управления NVIDIA (100 ГБ или Без ограничений), иначе будут постоянные фризы." },
                { "chk.nv_cache_tip", "В Панели управления NVIDIA → Управление параметрами 3D задайте «Размер кэша шейдеров» = 100 ГБ или «Без ограничений»." },
                { "chk.nv_cache_ok", "Лимит кэша шейдеров NVIDIA задан с достаточным запасом." },

                { "chk.amd_cache", "Кэш шейдеров AMD" },
                { "chk.amd_cache_rec", "AMD Optimized / On" },
                { "chk.amd_cache_tip", "В AMD Software: Adrenalin Edition → Графика убедитесь, что кэш шейдеров не отключён (рекомендуется AMD Optimized)." },

                { "chk.rebar_ok", "В системе виден крупный диапазон памяти PCIe (≥1 ГБ) — Above 4G / ReBAR вероятно активен." },
                { "chk.rebar_arc", "Для видеокарт Intel Arc включение Resizable BAR и Above 4G Decoding в BIOS критично — без них FPS может быть ниже на 20–40%." },
                { "chk.rebar_tip", "Включите Above 4G Decoding и Resizable BAR (AMD SAM) в BIOS для прироста FPS и 1% low на современных видеокартах." },

                { "chk.xmp_tip", "Память работает на пониженной частоте. Включите профиль XMP / DOCP / EXPO в BIOS — это напрямую поднимает 1% low в пачках мобов." },
                { "chk.xmp_ok", "Оперативная память работает выше базового JEDEC — XMP/EXPO активен." },

                { "chk.dualch", "Канальность ОЗУ" },
                { "chk.dualch_rec", "2 планки (Dual-Channel)" },
                { "chk.dualch_tip", "Установлена 1 планка ОЗУ. Одноканальный режим сильно режет пропускную способность и вызывает падения загрузки GPU в толпе." },

                { "chk.hz", "Частота монитора" },
                { "chk.hz_tip", "В параметрах дисплея Windows можно выбрать {0} Гц вместо текущей частоты." },

                { "chk.i13_bios", "Микрокод BIOS (Intel 13/14 Gen)" },
                { "chk.i13_tip", "Для настольных Intel Core 13/14-го поколения важно обновить BIOS материнской платы до версии с микрокодом 0x12B или новее (стабильность в DX12/шейдерах)." },

                { "chk.x3d_tip", "Для двухчиплетных Ryzen X3D держите схему питания «Сбалансированная» и Game Mode ВКЛ, чтобы Windows держал игру на кристалле с 3D V-Cache." },
                { "chk.onedrive_tip", "Папка Документы\\My Games синхронизируется с OneDrive — это может тормозить запись конфига и лут-фильтров. Исключите её из синхронизации." },
                { "chk.disk", "Накопитель игры" },
                { "chk.hdd_tip", "Path of Exile 2 установлена на HDD — перенос на SSD/NVMe радикально ускоряет загрузки и убирает фризы подгрузки текстур." },

                // SystemTweaks categories, tags & new OS tweaks
                { "tw.cat_pwr", "Питание" },
                { "tw.cat_net", "Сеть" },
                { "tw.cat_cache", "Кэш" },
                { "tw.risk_safe", "Безопасно · обратимо" },
                { "tw.risk_opt", "Опционально" },
                { "tw.val_auto", "Авто" },
                { "tw.val_def", "По умолч." },
                { "tw.val_keep", "Не менять" },
                { "tw.val_unavail", "Недоступно" },
                { "tw.imp_lat", "Задержка ↓" },
                { "tw.imp_var", "Зависит от игры" },
                { "tw.imp_stab", "Стабильность ↑" },
                { "tw.imp_heat", "Нагрев ↓" },
                { "tw.imp_ctrl", "Контроль ↑" },

                { "tw.hags.t", "Аппаратное планирование GPU (HAGS)" },
                { "tw.hags.d_rec", "Переносит очередь кадров на видеокарту ({0}). Снижает нагрузку на планировщик CPU и задержку вывода. Требуется перезагрузка. Полностью обратимо." },
                { "tw.hags.d_opt", "Для архитектуры {0} (или VRAM ≤6 ГБ) эффект HAGS нестабилен и может съедать лишнюю видеопамять — оставлено на ваш выбор. Требуется перезагрузка." },

                { "tw.park.t", "Отключить парковку ядер CPU (AC)" },
                { "tw.park.d", "Выставляет CPMINCORES = 100% от сети в активной схеме питания — все ядра остаются готовы к резким всплескам нагрузки при спавне мобов. Не применяется на ноутбуках и двухчиплетных X3D." },

                { "tw.aspm.t", "Отключить энергосбережение шины PCIe (ASPM)" },
                { "tw.aspm.d", "Запрещает Windows переводить линии PCIe видеокарты и NVMe в режим сна (ASPM = Off от сети), уменьшая случайные микрофризы. Только для настольных ПК." },

                { "tw.usb.t", "Отключить выборочное отключение USB" },
                { "tw.usb.d", "Убирает засыпание USB-портов от сети — исключает редкие подлагивания мыши, клавиатуры и USB-аудио во время игры. Только для настольных ПК." },

                { "tw.mmcss.t", "Планировщик игр Windows (MMCSS)" },
                { "tw.mmcss.d", "Снижает резерв фона SystemResponsiveness с 20% до 10% и повышает приоритет профиля Tasks\\Games (GPU Priority=8, Priority=6, High, SFIO=High). Требуется перезагрузка. Полностью обратимо." },

                { "tw.net.t", "Снять сетевой лимит мультимедиа" },
                { "tw.net.d", "Выставляет NetworkThrottlingIndex = 0xFFFFFFFF — отключает ограничение Windows 10 пакетов/мс во время активного мультимедиа/звука. Стабилизирует задержку в Lockstep/Predictive. Требуется перезагрузка." },

                { "tw.w32.t", "Приоритет активного окна (Win32PrioritySeparation)" },
                { "tw.w32.d", "Задаёт 0x26 (короткие переменные кванты с усилением активного окна) — помогает сгладить 1% low при высокой нагрузке на CPU. Требуется перезагрузка." },

                { "tw.mouse.t", "Отключить ускорение мыши Windows" },
                { "tw.mouse.d", "Снимает «Повышенную точность установки указателя» (MouseSpeed=0) для предсказуемого наведения курсора. По умолчанию выключено." },

                { "tw.fso.t", "Отключить полноэкранные оптимизации (Win 10)" },
                { "tw.fso.d", "Добавляет флаг DISABLEDXMAXIMIZEDWINDOWEDMODE для exe Path of Exile 2 (только Windows 10). Иногда снижает задержку на старых драйверах." },

                // SystemScanDialog modal UI
                { "scan.dlg_title", "Сканер системы и предпросмотр оптимизации" },
                { "scan.arch_head", "АРХИТЕКТУРА: {0}  +  {1}" },
                { "scan.arch_desc", "Профиль: {0}  ·  Текстуры: {1} ({2})  ·  Баланс: {3}" },
                { "scan.use_rec", "★ Выбрать: {0}" },
                { "scan.tab_os", "Система и ОС ({0}/{1})" },
                { "scan.tab_game", "Игра ({0}/{1})" },
                { "scan.tab_chk", "Драйверы и BIOS ({0})" },
                { "scan.tab_chk_w", "Драйверы и BIOS (⚠ {0})" },
                { "scan.col_cat", "Раздел" },
                { "scan.col_param", "Параметр" },
                { "scan.col_change", "Сейчас → Станет" },
                { "scan.col_now", "Сейчас" },
                { "scan.col_rec", "Рекомендуется" },
                { "scan.col_impact", "Эффект" },
                { "scan.col_status", "Статус" },
                { "scan.col_reason", "Зачем менять" },
                { "scan.det_head", "ОПИСАНИЕ ВЫБРАННОГО ПАРАМЕТРА" },
                { "scan.st_ok", "Уже оптимально" },
                { "scan.st_reboot", "После перезагрузки" },
                { "scan.st_info", "Совет" },
                { "scan.summary", "Выбрано к применению: ОС — {0} · игра — {1} · предупреждений BIOS/драйверов — {2}. Перед записью создастся бэкап." },
                { "scan.admin_hint", "⚠ Часть настроек ОС требует прав администратора — перезапустить" },
                { "scan.btn_safe", "Сбросить к рек." },
                { "scan.btn_cancel", "Отмена" },
                { "scan.btn_apply", "Применить" },
                { "scan.btn_apply_n", "Применить ({0})" }
            });

            Reg("en", new[,]
            {
                // Entry button & menu item
                { "btn.sys_scan", "OS Scanner & Preview" },
                { "btn.sys_scan_tip", "Open the hardware architecture scanner modal: Windows tweaks, game config changes, and driver/BIOS checks." },

                // HardwareDb architecture balance & strategy
                { "arch.bal_cpu", "CPU-leaning pairing — relieve CPU while keeping crisp textures" },
                { "arch.bal_gpu", "GPU/VRAM-leaning pairing — lighten graphics & video memory load" },
                { "arch.bal_even", "balanced CPU and GPU pairing" },

                { "arch.strat_bal", "BALANCED QUALITY" },
                { "arch.strat_laptop", "COOL LAPTOP" },
                { "arch.strat_smart_fps", "SMART FPS (CPU)" },
                { "arch.strat_vram6", "6 GB VRAM MODE" },
                { "arch.strat_vram8", "8 GB VRAM MODE" },
                { "arch.strat_weak", "MAX RELIEF" },

                { "arch.summary", "Architecture: {0} + {1} · API: {2} · textures: {3} ({4})." },

                // Smart texture reasons
                { "arch.tex_low_vram", "limited VRAM / iGPU — Low avoids spilling into system RAM" },
                { "arch.tex_keep_vram", "ample VRAM headroom — Medium avoids blurry Low with negligible FPS cost" },
                { "arch.tex_low_weak", "low-end preset — minimal video memory footprint" },
                { "arch.tex_ultra_strong", "strong GPU (11+ GB VRAM) — Medium keeps clarity with almost no FPS loss" },
                { "arch.tex_low_ultra", "Extreme FPS preset — minimum VRAM pressure in dense packs" },
                { "arch.tex_low_6gb", "6 GB VRAM — Low prevents spillover and GPU utilization drops in crowds" },
                { "arch.tex_med_6gb", "6 GB VRAM in balanced preset — lower to Low if GPU load drops" },
                { "arch.tex_high_8gb", "8 GB VRAM supports High up to 1440p in Quality/Balanced presets" },
                { "arch.tex_med_8gb", "8 GB VRAM — Medium eliminates stutters with safe map headroom" },
                { "arch.tex_high_16gb", "16+ GB VRAM — High costs virtually no FPS on this card" },
                { "arch.tex_med_12gb", "10–12 GB VRAM — Medium gives steady headroom for endgame / 4K" },
                { "arch.tex_high_12gb", "10–12 GB VRAM — plenty for sharp High textures without stutter" },
                { "arch.tex_drop_bn", "stepped down due to VRAM bottleneck detected by monitoring" },

                // Hardware / driver / BIOS checks
                { "chk.active", "Active" },
                { "chk.ok", "OK" },
                { "chk.update", "Update" },
                { "chk.check_new", "Check" },
                { "chk.verify", "Verify" },
                { "chk.check_bios", "Check BIOS" },
                { "chk.default_unk", "Default / unknown" },
                { "chk.synced", "Sync ON" },
                { "chk.local_folder", "Local folder" },

                { "chk.drv", "GPU Driver" },
                { "chk.drv_old", "Driver is about {0} days old. Updating often resolves Path of Exile 2 stutters and memory leaks." },
                { "chk.drv_ok", "Installed GPU driver is reasonably up to date." },
                { "chk.drv_unk", "Could not read driver date — check NVIDIA / AMD / Intel app for updates." },

                { "chk.nv_cache", "NVIDIA Shader Cache" },
                { "chk.nv_cache_off", "Shader cache is disabled in the driver! Enable it in NVIDIA Control Panel (100 GB or Unlimited) to stop constant hitching." },
                { "chk.nv_cache_tip", "In NVIDIA Control Panel → Manage 3D Settings, set Shader Cache Size to 100 GB or Unlimited." },
                { "chk.nv_cache_ok", "NVIDIA shader cache limit has plenty of headroom." },

                { "chk.amd_cache", "AMD Shader Cache" },
                { "chk.amd_cache_rec", "AMD Optimized / On" },
                { "chk.amd_cache_tip", "In AMD Software: Adrenalin Edition → Graphics, make sure shader cache is enabled (AMD Optimized recommended)." },

                { "chk.rebar_ok", "Large PCIe memory range (≥1 GB) detected — Above 4G / ReBAR appears active." },
                { "chk.rebar_arc", "Resizable BAR and Above 4G Decoding in BIOS are critical for Intel Arc — without them FPS can drop 20–40%." },
                { "chk.rebar_tip", "Enable Above 4G Decoding and Resizable BAR (AMD SAM) in BIOS for better FPS and 1% lows on modern GPUs." },

                { "chk.xmp_tip", "RAM is running below rated speed. Enable XMP / DOCP / EXPO in BIOS to directly improve 1% lows in dense combat." },
                { "chk.xmp_ok", "RAM is running above base JEDEC speed — XMP/EXPO is active." },

                { "chk.dualch", "RAM Channel Mode" },
                { "chk.dualch_rec", "2 sticks (Dual-Channel)" },
                { "chk.dualch_tip", "Single RAM stick detected. Single-channel bandwidth bottlenecks the CPU and causes GPU load drops in crowds." },

                { "chk.hz", "Monitor Refresh Rate" },
                { "chk.hz_tip", "Windows Display Settings supports {0} Hz on this monitor instead of the current rate." },

                { "chk.i13_bios", "BIOS Microcode (Intel 13/14th Gen)" },
                { "chk.i13_tip", "Update your motherboard BIOS to microcode 0x12B or newer on desktop Intel 13/14th Gen CPUs for DX12 and shader stability." },

                { "chk.x3d_tip", "On dual-CCD Ryzen X3D CPUs, keep Windows Power Plan on Balanced and Game Mode ON so games stay on the 3D V-Cache die." },
                { "chk.onedrive_tip", "Documents\\My Games is synced with OneDrive, which can delay config and loot filter reads. Exclude it from sync." },
                { "chk.disk", "Game Drive" },
                { "chk.hdd_tip", "Path of Exile 2 is installed on an HDD — moving it to an SSD/NVMe drastically cuts load times and texture streaming stutters." },

                // SystemTweaks categories, tags & new OS tweaks
                { "tw.cat_pwr", "Power" },
                { "tw.cat_net", "Network" },
                { "tw.cat_cache", "Cache" },
                { "tw.risk_safe", "Safe · reversible" },
                { "tw.risk_opt", "Optional" },
                { "tw.val_auto", "Auto" },
                { "tw.val_def", "Default" },
                { "tw.val_keep", "Keep" },
                { "tw.val_unavail", "Unavailable" },
                { "tw.imp_lat", "Latency ↓" },
                { "tw.imp_var", "Game-dependent" },
                { "tw.imp_stab", "Stability ↑" },
                { "tw.imp_heat", "Heat ↓" },
                { "tw.imp_ctrl", "Control ↑" },

                { "tw.hags.t", "Hardware-Accelerated GPU Scheduling (HAGS)" },
                { "tw.hags.d_rec", "Offloads frame scheduling to the GPU ({0}), reducing CPU scheduler load and latency. Reboot required. Fully reversible." },
                { "tw.hags.d_opt", "On {0} (or ≤6 GB VRAM), HAGS gains vary and it can use extra VRAM — left opt-in. Reboot required." },

                { "tw.park.t", "Disable CPU Core Parking (AC)" },
                { "tw.park.d", "Sets CPMINCORES = 100% on AC power in the active plan so all cores stay ready for sudden mob-pack spikes. Skipped on laptops and dual-CCD X3D." },

                { "tw.aspm.t", "Disable PCIe Link State Power Management (ASPM)" },
                { "tw.aspm.d", "Prevents Windows from sleeping GPU/NVMe PCIe lanes on AC power (ASPM = Off), cutting sporadic micro-stutters. Desktops only." },

                { "tw.usb.t", "Disable USB Selective Suspend" },
                { "tw.usb.d", "Keeps USB ports awake on AC power to prevent brief mouse, keyboard, or USB audio hiccups during gameplay. Desktops only." },

                { "tw.mmcss.t", "Windows Game Scheduler (MMCSS)" },
                { "tw.mmcss.d", "Lowers background reservation SystemResponsiveness from 20% to 10% and raises Tasks\\Games priority (GPU Priority=8, Priority=6, High, SFIO=High). Reboot required. Reversible." },

                { "tw.net.t", "Disable Multimedia Network Throttling" },
                { "tw.net.d", "Sets NetworkThrottlingIndex = 0xFFFFFFFF to remove Windows' 10 packets/ms cap during active audio/media playback. Stabilizes latency. Reboot required." },

                { "tw.w32.t", "Foreground Quantum Boost (Win32PrioritySeparation)" },
                { "tw.w32.d", "Sets 0x26 (short variable quantums favoring the foreground window) to help smooth 1% lows under heavy CPU load. Reboot required." },

                { "tw.mouse.t", "Disable Windows Mouse Acceleration" },
                { "tw.mouse.d", "Turns off Enhance Pointer Precision (MouseSpeed=0) for consistent cursor tracking. Unchecked by default." },

                { "tw.fso.t", "Disable Fullscreen Optimizations (Win 10)" },
                { "tw.fso.d", "Adds DISABLEDXMAXIMIZEDWINDOWEDMODE for the Path of Exile 2 executable (Windows 10 only). Can reduce latency on older drivers." },

                // SystemScanDialog modal UI
                { "scan.dlg_title", "System Scanner & Optimization Preview" },
                { "scan.arch_head", "ARCHITECTURE: {0}  +  {1}" },
                { "scan.arch_desc", "Profile: {0}  ·  Textures: {1} ({2})  ·  Balance: {3}" },
                { "scan.use_rec", "★ Use rec.: {0}" },
                { "scan.tab_os", "System & OS ({0}/{1})" },
                { "scan.tab_game", "Game ({0}/{1})" },
                { "scan.tab_chk", "Drivers & BIOS ({0})" },
                { "scan.tab_chk_w", "Drivers & BIOS (⚠ {0})" },
                { "scan.col_cat", "Section" },
                { "scan.col_param", "Setting" },
                { "scan.col_change", "Current → Target" },
                { "scan.col_now", "Current" },
                { "scan.col_rec", "Recommended" },
                { "scan.col_impact", "Impact" },
                { "scan.col_status", "Status" },
                { "scan.col_reason", "Why change" },
                { "scan.det_head", "SELECTED ITEM DETAILS" },
                { "scan.st_ok", "Already optimal" },
                { "scan.st_reboot", "After reboot" },
                { "scan.st_info", "Tip" },
                { "scan.summary", "Selected to apply: OS — {0} · game — {1} · driver/BIOS warnings — {2}. An automatic backup is created first." },
                { "scan.admin_hint", "⚠ Some OS tweaks require administrator rights — restart" },
                { "scan.btn_safe", "Reset to rec." },
                { "scan.btn_cancel", "Cancel" },
                { "scan.btn_apply", "Apply" },
                { "scan.btn_apply_n", "Apply ({0})" }
            });
        }
    }
}
