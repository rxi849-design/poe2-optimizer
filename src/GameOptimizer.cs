using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Poe2Optimizer
{
    /// <summary>Движок правил: подбирает настройки PoE 2 под железо. Меняет только ключи, которые уже есть в конфиге, сохраняя их формат.</summary>
    public static class GameOptimizer
    {
        static readonly string[] K_Renderer = { "renderer_type", "renderer" };
        static readonly string[] K_MT = { "engine_multithreading_mode", "engine_multithreading", "multithreading", "use_engine_multithreading" };
        static readonly string[] K_VSync = { "vsync", "vertical_sync", "use_vsync" };
        static readonly string[] K_TripleBuf = { "triple_buffering" };
        static readonly string[] K_FpsLimitOn = { "framerate_limit_enabled", "limit_framerate", "limit_fps", "use_max_framerate", "limit_foreground_fps", "foreground_fps_limit_enabled" };
        static readonly string[] K_FpsCap = { "framerate_limit", "maximum_framerate", "max_framerate", "foreground_fps_cap", "foreground_fps", "max_fps", "foreground_framerate", "fps_limit" };
        static readonly string[] K_BgLimitOn = { "background_framerate_limit_enabled", "limit_background_fps", "limit_background_framerate", "limit_fps_in_background" };
        static readonly string[] K_BgCap = { "background_framerate_limit", "background_fps_cap", "background_fps", "maximum_background_framerate", "background_framerate" };
        static readonly string[] K_DynRes = { "use_dynamic_resolution", "dynamic_resolution" };
        static readonly string[] K_TargetFps = { "dynamic_resolution_fps", "target_framerate", "dynamic_resolution_target_framerate", "target_fps", "dynamic_resolution_target_fps" };
        static readonly string[] K_Culling = { "use_dynamic_particle_culling2", "dynamic_culling", "use_dynamic_particle_culling", "dynamic_particle_culling" };
        static readonly string[] K_Shadows = { "shadow_type", "shadow_quality", "shadows" };
        static readonly string[] K_GI = { "global_illumination_detail", "global_illumination", "gi_quality", "global_illumination_quality" };
        static readonly string[] K_Lights = { "light_quality", "lighting_quality" };
        static readonly string[] K_ScreenSpace = { "screenspace_effects" };
        static readonly string[] K_ScreenSpaceRes = { "screenspace_effects_resolution" };
        static readonly string[] K_TimeFx = { "time_manipulation_effects" };
        static readonly string[] K_RunicWardFx = { "runic_ward_screenspace_effects" };
        static readonly string[] K_UiAnim = { "reduce_user_interface_animations" };
        static readonly string[] K_Networking = { "networking_type" };
        static readonly string[] K_Textures = { "texture_quality" };
        static readonly string[] K_AA = { "antialias_mode", "antialiasing", "anti_aliasing", "antialiasing_mode" };
        static readonly string[] K_Bloom = { "bloom", "bloom_enabled", "use_bloom" };
        static readonly string[] K_BloomStr = { "bloom_strength" };
        static readonly string[] K_Dof = { "depth_of_field", "dof", "use_depth_of_field" };
        static readonly string[] K_Water = { "water_detail", "water_quality" };
        static readonly string[] K_AO = { "screen_space_ambient_occlusion", "ambient_occlusion", "ssao", "ambient_occlusion_quality" };
        static readonly string[] K_Reflex = { "reflex_mode" };
        static readonly string[] K_Filter = { "texture_filtering", "anisotropic_filtering" };
        static readonly string[] K_Upscale = { "upscale", "upscaling", "upscale_mode", "upscaler", "upscaling_mode", "upscaling_method" };

        // Звуковые ключи PoE 2: значение "false" полностью отключает декодирование канала на CPU (в отличие от громкости 0)
        static readonly string[] K_SndChannels = { "channel_count" };
        static readonly string[] K_SndReverb = { "reverb_enabled2", "reverb_enabled" };
        static readonly string[] K_SndEffects = { "sound_effects_volume2", "sound_effects_volume" };
        static readonly string[] K_SndAmbient = { "ambient_sound_volume2", "ambient_sound_volume" };
        static readonly string[] K_SndMusic = { "music_volume2", "music_volume" };

        static readonly string[] LvlRu = { "Выкл", "Низко", "Средне", "Высоко" };
        static readonly string[] NumericZeroIsMin = { "global_illumination_detail", "antialias_mode", "light_quality", "water_detail", "screenspace_effects", "screenspace_effects_resolution" };

        public static string ProfileRu(Profile p)
        {
            switch (p)
            {
                case Profile.Balanced: return "Баланс";
                case Profile.Endgame: return "Карты / Breach";
                case Profile.WeakPc: return "Слабый ПК";
                default: return "Максимум FPS";
            }
        }

        public static Plan BuildPlan(SystemReport r, PlanOptions o)
        {
            var plan = new Plan();
            IniFile ini = null;
            if (r.Game.ConfigExists)
            {
                try { ini = IniFile.Load(r.Game.ConfigPath); }
                catch (Exception ex) { plan.Notes.Add("Не удалось прочитать конфиг: " + ex.Message); }
            }
            if (ini == null) plan.Notes.Add("Конфиг игры не найден: ниже — лист настроек, которые нужно выставить вручную в меню игры (или запустите игру один раз и пересканируйте).");

            var g = r.MainGpu;
            int R = r.Display.Refresh;
            bool anti = o.AntiThrottle || r.CpuThrottleDetected || r.LastBottleneck == Bottleneck.Thermal;
            bool balanced = o.Profile == Profile.Balanced;
            bool endgame = o.Profile == Profile.Endgame;
            bool weakPc = o.Profile == Profile.WeakPc;
            bool cleanScreen = o.CleanScreen || endgame || weakPc;

            // ---------- Эффективный класс GPU ----------
            int gpu = g.Tier;
            if (r.Display.Width >= 3800) gpu -= 1;
            else if (r.Display.Width >= 3400 && gpu < 5) gpu -= 1;   // ultrawide 1440p
            if (r.LastBottleneck == Bottleneck.Gpu) gpu -= 1;
            if (anti) gpu -= 1;
            gpu = Clamp(gpu, 1, 5);
            int q = weakPc ? 1 : endgame ? Math.Max(1, gpu - 2) : balanced ? gpu + 1 : Math.Max(1, gpu - 1);
            bool cpuWeak = weakPc || endgame || r.CpuTier <= 2 || r.LastBottleneck == Bottleneck.Cpu;

            // ---------- Лимит FPS ----------
            int cap = R >= 100 ? R - 3 : R;
            if (weakPc) cap = Math.Min(cap, R >= 100 ? 60 : R);
            else if (anti)
            {
                int lim = g.Tier <= 2 ? 60 : g.Tier == 3 ? 90 : g.Tier == 4 ? 120 : 141;
                if (R >= 100) lim = Math.Min(lim, R - 3);
                cap = Math.Min(cap, lim);
            }
            if (cap < 30) cap = 60;
            plan.FpsCap = cap;
            int bgCap = (anti || weakPc) ? 15 : 30;

            // ---------- Рендерер ----------
            string renderer;
            string rendReason;
            bool oldGpu = !g.IsIntegrated && (g.PerfIndex < 30 || (g.VramMB > 0 && g.VramMB < 2500));
            if (oldGpu || (g.IsIntegrated && g.Vendor == Vendor.Intel)) { renderer = "DirectX11"; rendReason = "Слабая/старая видеокарта: DX11 стабильнее и меньше нагружает видеопамять."; }
            else if (g.Vendor == Vendor.Amd) { renderer = "Vulkan"; rendReason = "AMD: Vulkan обычно даёт более ровное время кадра. Если будут вылеты — попробуйте DirectX12."; }
            else { renderer = "DirectX12"; rendReason = "Современная видеокарта: DX12 лучше распределяет нагрузку на CPU в тяжёлых сценах."; }
            plan.Renderer = renderer;

            // ---------- Текстуры по VRAM ----------
            long vram = g.VramMB;
            Lvl tex;
            if (weakPc || g.IsIntegrated || vram < 4000) tex = Lvl.Low;
            else if (vram < 7000) tex = Lvl.Medium;
            else if (vram < 11000) tex = (balanced && r.Display.Width <= 2560) ? Lvl.High : Lvl.Medium;
            else tex = endgame ? Lvl.Medium : Lvl.High;
            if (r.LastBottleneck == Bottleneck.Vram && tex > Lvl.Low) tex = tex - 1;

            // ---------- Уровни графики (индекс 1..6) ----------
            Lvl shadows = Pick(q, Lvl.Off, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High, Lvl.High);
            if (cpuWeak && shadows > Lvl.Low) shadows = Lvl.Low;
            Lvl gi = Pick(q, Lvl.Off, Lvl.Off, Lvl.Off, Lvl.Low, Lvl.Medium, Lvl.High);
            Lvl lights = Pick(q, Lvl.Low, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High, Lvl.High);
            Lvl ssFx = Pick(q, Lvl.Off, Lvl.Off, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High);
            Lvl ssRes = Pick(q, Lvl.Off, Lvl.Off, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High);
            Lvl aa = Pick(q, Lvl.Off, Lvl.Off, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High);
            Lvl water = Pick(q, Lvl.Low, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High, Lvl.High);
            Lvl ao = Pick(q, Lvl.Off, Lvl.Off, Lvl.Off, Lvl.Low, Lvl.Medium, Lvl.High);
            bool bloom = q >= 4 && !cleanScreen;
            bool dof = balanced && q >= 6;
            bool timeFx = !cleanScreen;
            if (cleanScreen)
            {
                ssFx = Lvl.Off;
                ssRes = Lvl.Off;
            }
            bool dynRes = weakPc || endgame || g.Tier - (r.Display.Width >= 3800 ? 1 : 0) <= 3 || r.LastBottleneck == Bottleneck.Gpu || (anti && g.Tier <= 3);
            int targetFps = weakPc ? Math.Min(cap, 60) : Math.Min(cap, g.Tier <= 2 ? 60 : g.Tier == 3 ? 90 : 120);
            bool culling = cleanScreen || !balanced || r.CpuTier <= 3 || r.LastBottleneck == Bottleneck.Cpu;
            bool cutChannels = weakPc || endgame || !balanced || r.CpuTier <= 3 || r.LastBottleneck == Bottleneck.Cpu;
            bool muteSfx = o.MuteSfxCpu || weakPc;

            // ---------- Формирование плана ----------
            AddRenderer(plan, ini, renderer, rendReason);
            AddBool(plan, ini, "Многопоточность движка", K_MT, true, "CPU ↓↓↓", "Обязательно: распределяет работу движка по всем ядрам CPU.", false, false, true);
            AddBool(plan, ini, "Вертикальная синхронизация (VSync)", K_VSync, false, "Отклик ↓", "Вместо VSync — лимит FPS: меньше задержка ввода, нет падений до половины частоты.");
            AddBool(plan, ini, "Тройная буферизация", K_TripleBuf, false, "Отклик ↓", "Без VSync лишний буфер только добавляет задержку и занимает видеопамять.", true);
            if (g.Vendor == Vendor.Nvidia && !g.IsIntegrated)
                AddToken(plan, ini, "NVIDIA Reflex", K_Reflex, "LowLatency", "Отклик ↓", "Снижает задержку рендера, когда видеокарта загружена близко к 99%.");

            AddBool(plan, ini, "Ограничение FPS", K_FpsLimitOn, true, "Нагрев ↓", "Включаем лимит, чтобы система не работала на 100% впустую и держала ровный кадр.", true);
            AddNum(plan, ini, "Лимит FPS", K_FpsCap, cap, "Нагрев ↓", weakPc
                ? "Профиль «Слабый ПК»: фиксируем 60 FPS для максимальной плавности времени кадра без скачков."
                : anti
                    ? "Анти-троттлинг: лимит снижен, чтобы удерживать температуру и стабильные частоты."
                    : (R >= 100 ? "На 3 кадра ниже частоты монитора: стабильный кадр, работает G-Sync/FreeSync, GPU не перегревается." : "Равен частоте монитора."), true, false);
            AddBool(plan, ini, "Ограничение FPS в фоне", K_BgLimitOn, true, "Нагрев ↓", "Когда игра свернута — меньше нагрев и потребление.", true);
            AddNum(plan, ini, "FPS в фоне", K_BgCap, bgCap, "Нагрев ↓", "Свернутая игра не мешает браузеру и не греет ПК.", true, false);

            AddBool(plan, ini, "Динамическое разрешение", K_DynRes, dynRes, "GPU ↓↓↓", dynRes
                ? "В тяжёлых замесах кратковременно снижает внутреннее разрешение вместо обвала FPS."
                : "Мощности GPU хватает — держим чёткую картинку.", false, false, true);
            if (dynRes)
                AddNum(plan, ini, "Целевой FPS дин. разрешения", K_TargetFps, targetFps, "GPU ↓↓", "Ниже этого порога автоматически подключается снижение разрешения.", false, true);
            else if (culling)
            {
                AddNum(plan, ini, "Порог FPS для Dynamic Culling", K_TargetFps, 120, "Читаемость", "При выключенном дин. разрешении картинка не мылится, но ниже 120 FPS движок агрессивнее срезает лишние частицы скилов.");
            }
            AddBool(plan, ini, "Dynamic Culling (отсечение частиц)", K_Culling, culling, "CPU ↓↓↓", culling
                ? "Главная настройка для CPU в эндгейме: в толпе мобов отсекает лишние эффекты и частицы."
                : "Мощный CPU — эффекты оставлены полностью.", false, false, true);

            AddLevel(plan, ini, "Тени", K_Shadows, shadows, "GPU/CPU ↓↓", cpuWeak ? "Тени нагружают и GPU, и CPU (вызовы отрисовки); ставим минимум." : "Подобрано по классу видеокарты и разрешению.");
            AddLevel(plan, ini, "Глобальное освещение (GI)", K_GI, gi, "GPU ↓↓↓", "Одна из самых тяжёлых настроек PoE 2; сильно снижает нагрузку на видеокарту.");
            AddLevel(plan, ini, "Качество освещения", K_Lights, lights, "GPU ↓↓", "Количество динамических источников света в бою.");
            AddLevel(plan, ini, "Эффекты экрана (Screen Space)", K_ScreenSpace, ssFx, "GPU ↓↓", "Отражения и постобработка в экранном пространстве: заметный прирост на картах с водой и лужами.", true, true);
            AddLevel(plan, ini, "Разрешение эффектов экрана", K_ScreenSpaceRes, ssRes, "GPU ↓↓", "Снижает внутреннее разрешение экранных эффектов почти без потери читаемости.", true, true);
            AddLevel(plan, ini, "Качество текстур", K_Textures, tex, "VRAM ↓↓↓", "Подобрано под видеопамять (" + (vram > 0 ? Util.Bytes(vram * 1024L * 1024) : "?") + "): переполнение VRAM даёт жёсткие фризы.", false);
            AddLevel(plan, ini, "Сглаживание", K_AA, aa, "GPU ↓", "Сглаживание расходует GPU; при включённом DLSS/FSR/XeSS не требуется.", true, true);
            AddLevel(plan, ini, "Детализация воды", K_Water, water, "GPU ↓", "Отражения и физика воды дают просадки на отдельных локациях.");
            AddLevel(plan, ini, "Ambient Occlusion", K_AO, ao, "GPU ↓↓", "Затенение стыков: тяжело для слабых и средних GPU.", true, true);
            AddBool(plan, ini, "Эффекты искажения времени", K_TimeFx, timeFx, "GPU ↓", "Убирает тяжёлые искажения экрана в Breach/Delirium и при способностях времени.", true, true);
            AddBoolWhenTarget(plan, ini, "Экранный эффект Runic Ward", K_RunicWardFx, cleanScreen, false, "Читаемость", "Убирает экранный оверлей рунического щита в режиме «Чистый экран».");
            AddBoolWhenTarget(plan, ini, "Упрощение анимаций интерфейса", K_UiAnim, cleanScreen, true, "Читаемость", "Снижает лишние анимации элементов UI для более чистого и отзывчивого интерфейса.");
            AddBool(plan, ini, "Bloom (свечение)", K_Bloom, bloom, "GPU ↓", bloom ? "Дёшево для вашей видеокарты." : "Экономит GPU и делает бой заметно читаемее.", true, true);
            if (cleanScreen)
                AddFloatMin(plan, ini, "Сила Bloom (минимум)", K_BloomStr, 0.00, "Читаемость", "Убирает свечение и засвет от вспышек скилов. При последующей смене графики в меню игры PoE 2 вернёт порог свечения обратно.");
            else if (!bloom)
                AddFloatMin(plan, ini, "Сила Bloom (минимум)", K_BloomStr, 0.25, "Читаемость", "Минимальный порог свечения: меньше засветки от взрывов и эффектов.");
            AddBool(plan, ini, "Глубина резкости (DoF)", K_Dof, dof, "GPU ↓", "Размытие фона почти не заметно в изометрии, но расходует GPU.", true, true);

            // ---------- ЗВУК: главная CPU-оптимизация PoE 2 ----------
            AddToken(plan, ini, "Число звуковых каналов", K_SndChannels, cutChannels ? "low" : "medium", "CPU ↓↓",
                "В толпе мобов сотни одновременных звуков бьют по одному потоку CPU. «low» заметно снижает фризы.");
            AddBool(plan, ini, "Реверберация звука (Reverb)", K_SndReverb, false, "CPU ↓",
                "Убирает программное эхо в помещениях — экономит CPU без потери пользы в бою.", true);
            AddSoundEngineDisable(plan, ini, "Откл. декодирование SFX (=false)", K_SndEffects, muteSfx, "CPU ↓↓↓",
                "Неофициальный твик конфига (на свой страх и риск; не поддерживается GGG официально): значение «false» полностью отключает обсчёт звуков ударов на CPU. Лутфильтр, боссы и чат остаются.");
            AddSoundEngineDisable(plan, ini, "Откл. декодирование окружения (=false)", K_SndAmbient, muteSfx || endgame, "CPU ↓",
                "Отключает CPU-декодирование фонового шума локаций (ветер, дождь). Звук лутфильтра не затрагивается.");
            AddSoundEngineDisable(plan, ini, "Откл. декодирование музыки (=false)", K_SndMusic, muteSfx, "CPU ↓",
                "Отключает CPU-декодирование внутриигровой музыки. Звук лутфильтра, боссов и чата не затрагивается.");

            // ---------- Ручные рекомендации ----------
            string upscale;
            string upMode;
            if (weakPc) upMode = "Производительность (Performance)";
            else if (endgame || r.Display.Width >= 3800) upMode = "Баланс (Balanced)";
            else upMode = "Качество (Quality)";

            bool wantUpscale = weakPc || endgame || r.LastBottleneck == Bottleneck.Gpu || (r.Display.Width >= 2560 && g.Tier <= 4) || r.Display.Width >= 3800 || g.Tier <= 2;
            if (wantUpscale)
            {
                if (g.Vendor == Vendor.Nvidia && g.Name.ToUpperInvariant().Contains("RTX")) upscale = "DLSS — " + upMode;
                else if (g.Vendor == Vendor.Intel && !g.IsIntegrated) upscale = "XeSS — " + upMode;
                else upscale = "FSR — " + upMode;
            }
            else upscale = "Выкл (или DLSS Качество для запаса)";
            AddManual(plan, ini, "Апскейлинг", K_Upscale, upscale, "GPU ↓↓↓", "Рендер в меньшем разрешении с умным восстановлением — самый сильный рычаг при упоре в видеокарту.");
            AddManual(plan, ini, "Анизотропная фильтрация", K_Filter, weakPc ? "4x" : (g.Tier >= 2 ? "8x–16x" : "4x"), "Чёткость", "Почти не влияет на FPS, но убирает мыло на земле под углом.");
            plan.Sheet.Add(new Recommendation { Title = "Режим экрана", Value = "Оконный без рамки (borderless)", Impact = "Удобство", Reason = "В Windows 10/11 работает так же быстро, как полноэкранный, а Alt+Tab мгновенный." });
            AddManual(plan, ini, "Сетевой режим", K_Networking, "networking_type=predictive", "Плавность", "По умолчанию часто стоит lockstep/auto. Если при стабильном FPS персонаж «замирает» и ускоряется — переключите в меню игры или INI на networking_type=predictive (плавнее ценой редких рассинхронов).");
            plan.Sheet.Add(new Recommendation { Title = "Скрытие отфильтрованного лута", Value = "Вкл + строгий лутфильтр", Impact = "Читаемость", Reason = "В настройках игры включите скрытие отфильтрованных предметов на земле — убирает визуальный шум в плотных пачках и снижает нагрузку на рендер." });
            if (g.Vendor == Vendor.Nvidia || g.Vendor == Vendor.Unknown)
                plan.Sheet.Add(new Recommendation { Title = "Кэш шейдеров NVIDIA", Value = "100 ГБ / Без ограничений", Impact = "Стабильность", Reason = "В Панели управления NVIDIA → Управление параметрами 3D → Размер кэша шейдеров. Убирает повторную компиляцию и микрофризы на картах." });
            plan.Sheet.Add(new Recommendation { Title = "Lossless Scaling (Steam)", Value = (weakPc || g.Tier <= 2) ? "Рекомендуется (от 30–40 FPS)" : "Опционально (для 30–60 FPS)", Impact = "Плавность", Reason = "Внешнее масштабирование и генерация кадров поверх окна без рамки — не трогает файлы и память PoE 2 (добавляет небольшой инпут-лаг)." });

            if (ini != null)
            {
                int found = 0; foreach (var s in plan.Sheet) if (s.Key != null) found++;
                plan.Notes.Add(string.Format("Профиль «{0}»: в конфиге найдено {1}, распознано настроек: {2}, к изменению: {3}. Новые ключи не дописываются.",
                    ProfileRu(o.Profile), Util.Plural(ini.KeyCount, "ключ", "ключа", "ключей"), found, plan.Changes.Count));
            }
            if (cleanScreen) plan.Notes.Add("Активен режим «Чистый экран»: Bloom снижен до 0.00, отключены лишние экранные эффекты и анимации UI (архивы и память игры не затрагиваются).");
            if (muteSfx) plan.Notes.Add("Включено полное отключение SFX и музыки на CPU (=false). Громкость лутфильтра, диалогов боссов и шёпота торговли НЕ меняется.");
            if (anti) plan.Notes.Add("Активен анти-троттлинг: лимит FPS = " + cap + ", графика снижена на ступень.");
            if (r.LastBottleneck != Bottleneck.Unknown && r.LastBottleneck != Bottleneck.Balanced)
                plan.Notes.Add("Учтён мониторинг игры: узкое место — " + BottleneckRu(r.LastBottleneck) + ".");
            return plan;
        }

        public static string BottleneckRu(Bottleneck b)
        {
            switch (b)
            {
                case Bottleneck.Cpu: return "процессор";
                case Bottleneck.Gpu: return "видеокарта";
                case Bottleneck.Vram: return "видеопамять";
                case Bottleneck.Ram: return "оперативная память";
                case Bottleneck.Thermal: return "перегрев/троттлинг";
                case Bottleneck.Balanced: return "нет явного (система сбалансирована)";
                default: return "не определено";
            }
        }

        public static void Apply(string configPath, IEnumerable<PlannedChange> changes)
        {
            var ini = IniFile.Load(configPath);
            foreach (var c in changes) if (c.Enabled) ini.Set(c.Section, c.Key, c.NewValue);
            ini.Save(configPath);
        }

        // ================= helpers =================
        static int Clamp(int v, int lo, int hi) { return v < lo ? lo : v > hi ? hi : v; }
        static Lvl Pick(int idx, params Lvl[] byTier) { return byTier[Clamp(idx, 1, byTier.Length) - 1]; }

        static Recommendation Rec(Plan plan, string title, string value, string impact, string reason)
        {
            var rec = new Recommendation { Title = title, Value = value, Impact = impact ?? "", Reason = reason };
            plan.Sheet.Add(rec);
            return rec;
        }

        static void Change(Plan plan, Recommendation rec, string section, string key, string oldV, string newV, string impact, string reason, bool isUpgrade = false)
        {
            rec.Key = key;
            if (string.Equals(oldV, newV, StringComparison.Ordinal)) { rec.AlreadyOk = true; return; }
            rec.WillChange = true;
            string eff = impact ?? "";
            if (isUpgrade && eff.Contains("↓"))
            {
                eff = eff.Replace("↓", "↑");
                rec.Impact = eff;
            }
            plan.Changes.Add(new PlannedChange
            {
                Title = rec.Title,
                Section = section,
                Key = key,
                OldValue = oldV,
                NewValue = newV,
                Impact = eff,
                Reason = reason,
                IsUpgrade = isUpgrade
            });
        }

        static void AddRenderer(Plan plan, IniFile ini, string renderer, string reason)
        {
            var rec = Rec(plan, "Рендерер (API)", renderer, "CPU/GPU", reason);
            string sec, key, val;
            if (ini == null || !ini.Find(K_Renderer, out sec, out key, out val)) { rec.Note = "в меню игры"; return; }
            string cur = val.Trim();
            string cl = cur.ToLowerInvariant();
            if (cl != "directx11" && cl != "directx12" && cl != "vulkan") { rec.Key = key; rec.Note = "неизвестное значение «" + cur + "»"; return; }
            if ((cl == "directx12" || cl == "vulkan") && renderer != "DirectX11" && cl != renderer.ToLowerInvariant())
            {
                rec.Key = key; rec.AlreadyOk = true;
                rec.Value = cur;
                rec.Note = "оставлен " + cur + " (рекоменд. " + renderer + ")";
                return;
            }
            Change(plan, rec, sec, key, cur, renderer, "CPU/GPU", reason);
        }

        static string FormatBoolAny(string val, bool v)
        {
            string nv = FormatBool(val, v);
            if (nv != null) return nv;
            string tr = (val ?? "").Trim();
            if (tr == "0" || tr == "1") return v ? "1" : "0";
            if (tr.Equals("enabled", StringComparison.OrdinalIgnoreCase) || tr.Equals("disabled", StringComparison.OrdinalIgnoreCase))
                return MatchCase(tr, v ? "enabled" : "disabled");
            if (tr.Equals("on", StringComparison.OrdinalIgnoreCase) || tr.Equals("off", StringComparison.OrdinalIgnoreCase))
                return MatchCase(tr, v ? "on" : "off");
            return null;
        }

        static void AddBool(Plan plan, IniFile ini, string title, string[] keys, bool v, string impact, string reason, bool silentIfMissing = false, bool costWhenTrue = false, bool costWhenFalse = false)
        {
            string sec = null, key = null, val = null;
            bool found = ini != null && ini.Find(keys, out sec, out key, out val);
            if (!found)
            {
                if (!silentIfMissing) { var r0 = Rec(plan, title, v ? "Вкл" : "Выкл", impact, reason); r0.Note = "в меню игры"; }
                return;
            }
            var rec = Rec(plan, title, v ? "Вкл" : "Выкл", impact, reason);
            string nv = FormatBoolAny(val, v);
            if (nv == null) { rec.Key = key; rec.Note = "формат «" + val + "» — в меню игры"; return; }
            bool isUpgrade = ((costWhenTrue && v) || (costWhenFalse && !v)) && !string.Equals(val.Trim(), nv, StringComparison.OrdinalIgnoreCase);
            Change(plan, rec, sec, key, val.Trim(), nv, impact, reason, isUpgrade);
        }

        static void AddBoolWhenTarget(Plan plan, IniFile ini, string title, string[] keys, bool active, bool target, string impact, string reason)
        {
            string sec, key, val;
            if (ini == null || !ini.Find(keys, out sec, out key, out val)) return;
            string cur = val.Trim();
            string nv = FormatBoolAny(cur, target);
            if (nv == null) return;
            if (!active)
            {
                if (string.Equals(cur, nv, StringComparison.OrdinalIgnoreCase))
                {
                    var rKeep = Rec(plan, title, target ? "Вкл" : "Выкл", impact, reason);
                    rKeep.Key = key;
                    rKeep.AlreadyOk = true;
                }
                return;
            }
            var rec = Rec(plan, title, target ? "Вкл" : "Выкл", impact, reason);
            Change(plan, rec, sec, key, cur, nv, impact, reason);
        }

        static void AddToken(Plan plan, IniFile ini, string title, string[] keys, string target, string impact, string reason)
        {
            string sec, key, val;
            if (ini == null || !ini.Find(keys, out sec, out key, out val)) return;
            var rec = Rec(plan, title, target, impact, reason);
            string cur = val.Trim();
            if (string.Equals(cur, target, StringComparison.OrdinalIgnoreCase)) { rec.Key = key; rec.AlreadyOk = true; return; }
            string nv = MatchCase(cur, target);
            int curRank = ParseLevelRank(cur);
            int newRank = ParseLevelRank(nv);
            bool isUpgrade = curRank >= 0 && newRank > curRank;
            Change(plan, rec, sec, key, cur, nv, impact, reason, isUpgrade);
        }

        static void AddFloatMin(Plan plan, IniFile ini, string title, string[] keys, double target, string impact, string reason)
        {
            string sec, key, val;
            if (ini == null || !ini.Find(keys, out sec, out key, out val)) return;
            double cur;
            if (!double.TryParse(val.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out cur)) return;
            var rec = Rec(plan, title, target.ToString("0.00", CultureInfo.InvariantCulture), impact, reason);
            if (cur <= target + 0.01) { rec.Key = key; rec.AlreadyOk = true; return; }
            Change(plan, rec, sec, key, val.Trim(), target.ToString("0.00", CultureInfo.InvariantCulture), impact, reason);
        }

        static void AddSoundEngineDisable(Plan plan, IniFile ini, string title, string[] keys, bool disable, string impact, string reason)
        {
            string sec, key, val;
            if (ini == null || !ini.Find(keys, out sec, out key, out val)) return;
            string cur = val.Trim();
            bool isDisabled = cur.Equals("false", StringComparison.OrdinalIgnoreCase);
            if (!disable)
            {
                // Не включаем обратно принудительно, если пользователь сам держит false — только показываем в листе
                if (isDisabled)
                {
                    var rKeep = Rec(plan, title, "Уже отключено (false)", impact, reason);
                    rKeep.Key = key;
                    rKeep.AlreadyOk = true;
                }
                return;
            }
            var rec = Rec(plan, title, "false (выкл. на CPU)", impact, reason);
            if (isDisabled) { rec.Key = key; rec.AlreadyOk = true; return; }
            Change(plan, rec, sec, key, cur, "false", impact, reason);
        }

        static void AddNum(Plan plan, IniFile ini, string title, string[] keys, int v, string impact, string reason, bool costWhenHigher = false, bool costWhenLower = false)
        {
            var rec = Rec(plan, title, v.ToString(CultureInfo.InvariantCulture), impact, reason);
            string sec, key, val;
            if (ini == null || !ini.Find(keys, out sec, out key, out val)) { rec.Note = "в меню игры"; return; }
            double d;
            if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) { rec.Key = key; rec.Note = "формат «" + val + "» — в меню игры"; return; }
            string nv = val.Contains(".") ? v.ToString("0.0", CultureInfo.InvariantCulture) : v.ToString(CultureInfo.InvariantCulture);
            bool isUpgrade = (costWhenHigher && d > 0 && v > d) || (costWhenLower && v < d);
            Change(plan, rec, sec, key, val.Trim(), nv, impact, reason, isUpgrade);
        }

        static void AddLevel(Plan plan, IniFile ini, string title, string[] keys, Lvl lvl, string impact, string reason, bool allowOff = true, bool silentIfMissing = false)
        {
            if (!allowOff && lvl == Lvl.Off) lvl = Lvl.Low;
            string sec = null, key = null, val = null;
            bool found = ini != null && ini.Find(keys, out sec, out key, out val);
            if (!found)
            {
                if (!silentIfMissing) { var r0 = Rec(plan, title, LvlRu[(int)lvl], impact, reason); r0.Note = "в меню игры"; }
                return;
            }
            var rec = Rec(plan, title, LvlRu[(int)lvl], impact, reason);
            rec.Key = key;
            string cur = val.Trim();
            string nv = FormatBool(cur, lvl != Lvl.Off);
            if (nv == null)
            {
                var m = Regex.Match(cur, "^(?<pre>[A-Za-z_]*?)(?<w>Off|None|Disabled|Low|Medium|High|Ultra|VeryHigh)$", RegexOptions.IgnoreCase);
                if (m.Success)
                {
                    string w = lvl == Lvl.Off ? (Regex.IsMatch(m.Groups["w"].Value, "^(Off|None|Disabled)$", RegexOptions.IgnoreCase) ? m.Groups["w"].Value : "Low")
                             : lvl == Lvl.Low ? "Low" : lvl == Lvl.Medium ? "Medium" : "High";
                    if (lvl == Lvl.Off && w == "Low") rec.Value = "Низко";
                    nv = m.Groups["pre"].Value + MatchCase(m.Groups["w"].Value, w);
                }
            }
            if (nv == null && Array.IndexOf(NumericZeroIsMin, key.ToLowerInvariant()) >= 0 && Regex.IsMatch(cur, "^[0-9]$"))
            {
                int curN = int.Parse(cur, CultureInfo.InvariantCulture);
                string kl = key.ToLowerInvariant();
                if (kl == "water_detail")
                {
                    if (lvl <= Lvl.Low) nv = "0";
                    else { rec.AlreadyOk = curN <= 1; return; }
                }
                else
                {
                    int targetN = lvl == Lvl.Off ? 0 : lvl == Lvl.Low ? 0 : lvl == Lvl.Medium ? 1 : curN;
                    if (targetN < curN) nv = targetN.ToString(CultureInfo.InvariantCulture);
                    else { rec.AlreadyOk = true; return; }
                }
            }
            if (nv == null) { rec.Note = "числовой формат (" + key + "=" + cur + ") — в меню игры"; return; }
            int curRank = ParseLevelRank(cur);
            int newRank = ParseLevelRank(nv);
            bool isUpgrade = curRank >= 0 && newRank > curRank;
            Change(plan, rec, sec, key, cur, nv, impact, reason, isUpgrade);
        }

        static int ParseLevelRank(string value)
        {
            string s = (value ?? "").Trim();
            if (s.Equals("false", StringComparison.OrdinalIgnoreCase)) return 0;
            if (s.Equals("true", StringComparison.OrdinalIgnoreCase)) return 1;
            int n;
            if (Regex.IsMatch(s, "^[0-9]$") && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) return n;
            var m = Regex.Match(s, "(Off|None|Disabled|Low|Medium|High|Ultra|VeryHigh)$", RegexOptions.IgnoreCase);
            if (!m.Success) return -1;
            switch (m.Groups[1].Value.ToLowerInvariant())
            {
                case "off": case "none": case "disabled": return 0;
                case "low": return 1;
                case "medium": return 2;
                case "high": return 3;
                default: return 4;
            }
        }

        static void AddManual(Plan plan, IniFile ini, string title, string[] keys, string value, string impact, string reason)
        {
            var rec = Rec(plan, title, value, impact, reason);
            string sec, key, val;
            if (ini != null && ini.Find(keys, out sec, out key, out val)) { rec.Key = key; rec.Note = "сейчас " + val.Trim(); }
            else rec.Note = "в меню игры";
        }

        static string MatchCase(string template, string value)
        {
            if (string.IsNullOrEmpty(template) || string.IsNullOrEmpty(value)) return value;
            if (template == template.ToLowerInvariant()) return value.ToLowerInvariant();
            if (template == template.ToUpperInvariant() && template.Length > 1) return value.ToUpperInvariant();
            if (char.IsUpper(template[0]) && value == value.ToLowerInvariant())
                return char.ToUpperInvariant(value[0]) + value.Substring(1);
            return value;
        }

        static string FormatBool(string existing, bool v)
        {
            string e = (existing ?? "").Trim();
            if (e.Equals("true", StringComparison.OrdinalIgnoreCase) || e.Equals("false", StringComparison.OrdinalIgnoreCase))
            {
                string s = v ? "true" : "false";
                if (e == e.ToUpperInvariant()) return s.ToUpperInvariant();
                if (char.IsUpper(e[0])) return char.ToUpperInvariant(s[0]) + s.Substring(1);
                return s;
            }
            return null;
        }
    }
}
