using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Poe2Optimizer
{
    /// <summary>Rule engine: picks PoE 2 settings for detected hardware. Edits only keys already present in the config, preserving their format.</summary>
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
        static readonly string[] K_HideFilteredLoot = { "hide_all_filtered_ground_items" };
        static readonly string[] K_EnemyLifeBars = { "show_enemy_mini_life_bars" };
        static readonly string[] K_AllyLifeBars = { "show_ally_mini_life_bars" };
        static readonly string[] K_ScreenShake = { "screen_shake_v2" };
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

        static readonly string[] K_SndChannels = { "channel_count" };
        static readonly string[] K_SndReverb = { "reverb_enabled2", "reverb_enabled" };
        static readonly string[] K_SndEffects = { "sound_effects_volume2", "sound_effects_volume" };
        static readonly string[] K_SndAmbient = { "ambient_sound_volume2", "ambient_sound_volume" };
        static readonly string[] K_SndMusic = { "music_volume2", "music_volume" };

        static readonly string[] LvlKeys = { "lvl.off", "lvl.low", "lvl.med", "lvl.high" };
        static readonly string[] NumericZeroIsMin = { "global_illumination_detail", "antialias_mode", "light_quality", "water_detail", "screenspace_effects", "screenspace_effects_resolution" };

        static string LvlName(Lvl lvl) { return Loc.T(LvlKeys[(int)lvl]); }

        public static string ProfileRu(Profile p)
        {
            switch (p)
            {
                case Profile.UltraPerf: return Loc.T("prof.ultra");
                case Profile.Vram8Gb: return Loc.T("prof.vram8");
                case Profile.Balanced: return Loc.T("prof.bal");
                case Profile.LaptopCool: return Loc.T("prof.laptop");
                case Profile.Endgame: return Loc.T("prof.end");
                case Profile.Quality: return Loc.T("prof.qual");
                case Profile.WeakPc: return Loc.T("prof.weak");
                default: return Loc.T("prof.max_full");
            }
        }

        /// <summary>Подбирает стартовый рекомендуемый профиль по результатам сканирования железа.</summary>
        public static Profile RecommendProfile(SystemReport r)
        {
            if (r == null || r.MainGpu == null) return Profile.MaxFps;
            var g = r.MainGpu;
            if (r.IsLaptop || g.IsLaptopGpu) return Profile.LaptopCool;
            if (g.IsIntegrated || g.Tier <= 1 || (g.VramMB > 0 && g.VramMB < 5500)) return Profile.WeakPc;
            if (g.VramMB >= 5500 && g.VramMB <= 8500) return Profile.Vram8Gb;
            if (g.Tier >= 4 && g.VramMB >= 11500) return Profile.Balanced;
            return Profile.MaxFps;
        }

        public static Plan BuildPlan(SystemReport r, PlanOptions o)
        {
            var plan = new Plan();
            IniFile ini = null;
            if (r.Game.ConfigExists)
            {
                try { ini = IniFile.Load(r.Game.ConfigPath); }
                catch (Exception ex) { plan.Notes.Add(Loc.F("go.err_read", ex.Message)); }
            }
            if (ini == null) plan.Notes.Add(Loc.T("go.no_cfg"));

            var g = r.MainGpu;
            int R = r.Display.Refresh;
            bool ultraPerf = o.Profile == Profile.UltraPerf;
            bool vram8 = o.Profile == Profile.Vram8Gb;
            bool laptop = o.Profile == Profile.LaptopCool;
            bool balanced = o.Profile == Profile.Balanced;
            bool quality = o.Profile == Profile.Quality;
            bool endgame = o.Profile == Profile.Endgame;
            bool weakPc = o.Profile == Profile.WeakPc;
            bool anti = o.AntiThrottle || laptop || r.CpuThrottleDetected || r.LastBottleneck == Bottleneck.Thermal;
            bool cleanScreen = o.CleanScreen || ultraPerf || endgame || weakPc;
            bool crowdCpu = ultraPerf || endgame || weakPc;

            // Effective GPU tier
            int gpu = g.Tier;
            if (r.Display.Width >= 3800) gpu -= 1;
            else if (r.Display.Width >= 3400 && gpu < 5) gpu -= 1;
            if (r.LastBottleneck == Bottleneck.Gpu) gpu -= 1;
            if (anti) gpu -= 1;
            gpu = Clamp(gpu, 1, 5);
            int q = (weakPc || ultraPerf) ? 1
                  : endgame ? Math.Max(1, gpu - 2)
                  : vram8 ? Math.Min(3, Math.Max(1, gpu - 1))
                  : quality ? Math.Min(6, gpu + 2)
                  : balanced ? Math.Min(6, gpu + 1)
                  : Math.Max(1, gpu - 1);
            bool cpuWeak = ultraPerf || weakPc || endgame || r.CpuTier <= 2 || r.LastBottleneck == Bottleneck.Cpu;

            // FPS cap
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
            int bgCap = (anti || weakPc || ultraPerf) ? 15 : 30;

            // Renderer
            string renderer;
            string rendReason;
            bool oldGpu = !g.IsIntegrated && (g.PerfIndex < 30 || (g.VramMB > 0 && g.VramMB < 2500));
            if (oldGpu || (g.IsIntegrated && g.Vendor == Vendor.Intel)) { renderer = "DirectX11"; rendReason = Loc.T("go.rend.r_old"); }
            else if (g.Vendor == Vendor.Amd) { renderer = "Vulkan"; rendReason = Loc.T("go.rend.r_amd"); }
            else { renderer = "DirectX12"; rendReason = Loc.T("go.rend.r_mod"); }
            plan.Renderer = renderer;

            // Textures by VRAM (6 GB cards like GTX 1660 Super drop to Low in FPS-focused presets to avoid PCIe spill in dense packs)
            long vram = g.VramMB;
            Lvl tex;
            if (ultraPerf || weakPc || g.IsIntegrated || (vram > 0 && vram < 4000)) tex = Lvl.Low;
            else if (vram > 0 && vram < 6800 && (endgame || o.Profile == Profile.MaxFps)) tex = Lvl.Low;
            else if (vram8) tex = Lvl.Medium;
            else if (vram < 7000) tex = Lvl.Medium;
            else if (vram < 11000) tex = ((balanced || quality) && r.Display.Width <= 2560) ? Lvl.High : Lvl.Medium;
            else tex = endgame ? Lvl.Medium : Lvl.High;
            if (r.LastBottleneck == Bottleneck.Vram && tex > Lvl.Low) tex = tex - 1;

            // Quality tiers (1..6)
            Lvl shadows = Pick(q, Lvl.Off, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High, Lvl.High);
            if ((cpuWeak || vram8 || laptop) && shadows > Lvl.Low) shadows = Lvl.Low;
            Lvl gi = Pick(q, Lvl.Off, Lvl.Off, Lvl.Off, Lvl.Low, Lvl.Medium, Lvl.High);
            if (vram8 || laptop) gi = Lvl.Off;
            Lvl lights = Pick(q, Lvl.Low, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High, Lvl.High);
            Lvl ssFx = Pick(q, Lvl.Off, Lvl.Off, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High);
            Lvl ssRes = Pick(q, Lvl.Off, Lvl.Off, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High);
            Lvl aa = Pick(q, Lvl.Off, Lvl.Off, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High);
            Lvl water = Pick(q, Lvl.Low, Lvl.Low, Lvl.Low, Lvl.Medium, Lvl.High, Lvl.High);
            Lvl ao = Pick(q, Lvl.Off, Lvl.Off, Lvl.Off, Lvl.Low, Lvl.Medium, Lvl.High);
            if (vram8) ao = Lvl.Off;
            bool bloom = (quality || q >= 4) && !cleanScreen;
            bool dof = (balanced || quality) && q >= 6;
            bool timeFx = !cleanScreen;
            if (cleanScreen)
            {
                ssFx = Lvl.Off;
                ssRes = Lvl.Off;
            }
            bool dynRes = quality
                ? (g.Tier <= 2 || (r.Display.Width >= 3800 && g.Tier <= 3) || r.LastBottleneck == Bottleneck.Gpu)
                : (ultraPerf || weakPc || endgame || g.Tier - (r.Display.Width >= 3800 ? 1 : 0) <= 3 || r.LastBottleneck == Bottleneck.Gpu || (anti && g.Tier <= 3));
            int targetFps = weakPc ? Math.Min(cap, 60)
                          : ultraPerf ? Math.Min(cap, Math.Min(120, Math.Max(60, (int)Math.Round(cap * 0.75))))
                          : endgame ? Math.Min(cap, g.Tier <= 2 ? 60 : Math.Min(120, Math.Max(75, (int)Math.Round(cap * 0.70))))
                          : Math.Min(cap, g.Tier <= 2 ? 60 : g.Tier == 3 ? 90 : 120);
            bool culling = quality
                ? (cleanScreen || r.CpuTier <= 2 || r.LastBottleneck == Bottleneck.Cpu)
                : (cleanScreen || ultraPerf || vram8 || laptop || !balanced || r.CpuTier <= 3 || r.LastBottleneck == Bottleneck.Cpu);
            bool cutChannels = quality
                ? (r.CpuTier <= 2 || r.LastBottleneck == Bottleneck.Cpu)
                : (ultraPerf || weakPc || endgame || laptop || !balanced || r.CpuTier <= 3 || r.LastBottleneck == Bottleneck.Cpu);
            bool muteSfx = o.MuteSfxCpu || weakPc || ultraPerf;

            string impLat = Loc.T("imp.lat");
            string impHeat = Loc.T("imp.heat");
            string impClarity = Loc.T("imp.clarity");

            // Build plan
            AddRenderer(plan, ini, renderer, rendReason);
            AddBool(plan, ini, Loc.T("go.mt.t"), K_MT, true, "CPU ↓↓↓", Loc.T("go.mt.r"), false, false, true);
            AddBool(plan, ini, Loc.T("go.vsync.t"), K_VSync, false, impLat, Loc.T("go.vsync.r"));
            AddBool(plan, ini, Loc.T("go.tbuf.t"), K_TripleBuf, false, impLat, Loc.T("go.tbuf.r"), true);
            if (g.Vendor == Vendor.Nvidia && !g.IsIntegrated)
                AddToken(plan, ini, Loc.T("go.reflex.t"), K_Reflex, "LowLatency", impLat, Loc.T("go.reflex.r"));

            AddBool(plan, ini, Loc.T("go.fpson.t"), K_FpsLimitOn, true, impHeat, Loc.T("go.fpson.r"), true);
            AddNum(plan, ini, Loc.T("go.fpscap.t"), K_FpsCap, cap, impHeat, weakPc
                ? Loc.T("go.fpscap.r_weak")
                : anti
                    ? Loc.T("go.fpscap.r_anti")
                    : (R >= 100 ? Loc.T("go.fpscap.r_hr") : Loc.T("go.fpscap.r_eq")), true, false);
            AddBool(plan, ini, Loc.T("go.bgon.t"), K_BgLimitOn, true, impHeat, Loc.T("go.bgon.r"), true);
            AddNum(plan, ini, Loc.T("go.bgcap.t"), K_BgCap, bgCap, impHeat, Loc.T("go.bgcap.r"), true, false);

            AddBool(plan, ini, Loc.T("go.dyn.t"), K_DynRes, dynRes, "GPU ↓↓↓", dynRes
                ? Loc.T("go.dyn.r_on")
                : Loc.T("go.dyn.r_off"), false, false, true);
            if (dynRes)
                AddNum(plan, ini, Loc.T("go.tfps.t"), K_TargetFps, targetFps, "GPU ↓↓", Loc.T("go.tfps.r"), false, true);
            else if (culling)
                AddNum(plan, ini, Loc.T("go.cfps.t"), K_TargetFps, 120, impClarity, Loc.T("go.cfps.r"));

            AddBool(plan, ini, Loc.T("go.cull.t"), K_Culling, culling, "CPU ↓↓↓", culling
                ? Loc.T("go.cull.r_on")
                : Loc.T("go.cull.r_off"), false, false, true);

            AddLevel(plan, ini, Loc.T("go.shd.t"), K_Shadows, shadows, "GPU/CPU ↓↓", cpuWeak ? Loc.T("go.shd.r_cpu") : Loc.T("go.shd.r_gpu"));
            AddLevel(plan, ini, Loc.T("go.gi.t"), K_GI, gi, "GPU ↓↓↓", Loc.T("go.gi.r"));
            AddLevel(plan, ini, Loc.T("go.lights.t"), K_Lights, lights, "GPU ↓↓", Loc.T("go.lights.r"));
            AddLevel(plan, ini, Loc.T("go.ssfx.t"), K_ScreenSpace, ssFx, "GPU ↓↓", Loc.T("go.ssfx.r"), true, true);
            AddLevel(plan, ini, Loc.T("go.ssres.t"), K_ScreenSpaceRes, ssRes, "GPU ↓↓", Loc.T("go.ssres.r"), true, true);
            AddLevel(plan, ini, Loc.T("go.tex.t"), K_Textures, tex, "VRAM ↓↓↓", Loc.F("go.tex.r", vram > 0 ? Util.Bytes(vram * 1024L * 1024) : "?"), false);
            AddLevel(plan, ini, Loc.T("go.aa.t"), K_AA, aa, "GPU ↓", Loc.T("go.aa.r"), true, true);
            AddLevel(plan, ini, Loc.T("go.water.t"), K_Water, water, "GPU ↓", Loc.T("go.water.r"));
            AddLevel(plan, ini, Loc.T("go.ao.t"), K_AO, ao, "GPU ↓↓", Loc.T("go.ao.r"), true, true);
            AddBool(plan, ini, Loc.T("go.tfx.t"), K_TimeFx, timeFx, "GPU ↓", Loc.T("go.tfx.r"), true, true);
            AddBoolWhenTarget(plan, ini, Loc.T("go.rward.t"), K_RunicWardFx, cleanScreen, false, impClarity, Loc.T("go.rward.r"));
            AddBoolWhenTarget(plan, ini, Loc.T("go.uianim.t"), K_UiAnim, cleanScreen, true, impClarity, Loc.T("go.uianim.r"));
            AddBoolWhenTarget(plan, ini, Loc.T("go.hideloot.t"), K_HideFilteredLoot, crowdCpu, true, "CPU ↓↓", Loc.T("go.hideloot.r"));
            AddBoolWhenTarget(plan, ini, Loc.T("go.ehpbars.t"), K_EnemyLifeBars, crowdCpu, false, "CPU ↓↓", Loc.T("go.ehpbars.r"));
            AddBoolWhenTarget(plan, ini, Loc.T("go.ahpbars.t"), K_AllyLifeBars, crowdCpu, false, "CPU ↓", Loc.T("go.ahpbars.r"));
            AddBoolWhenTarget(plan, ini, Loc.T("go.shake.t"), K_ScreenShake, cleanScreen, false, impClarity, Loc.T("go.shake.r"));
            AddBool(plan, ini, Loc.T("go.bloom.t"), K_Bloom, bloom, "GPU ↓", bloom ? Loc.T("go.bloom.r_on") : Loc.T("go.bloom.r_off"), true, true);
            if (cleanScreen)
                AddFloatMin(plan, ini, Loc.T("go.blooms.t"), K_BloomStr, 0.00, impClarity, Loc.T("go.blooms.r_clean"));
            else if (!bloom)
                AddFloatMin(plan, ini, Loc.T("go.blooms.t"), K_BloomStr, 0.25, impClarity, Loc.T("go.blooms.r_off"));
            AddBool(plan, ini, Loc.T("go.dof.t"), K_Dof, dof, "GPU ↓", Loc.T("go.dof.r"), true, true);

            // Audio
            AddToken(plan, ini, Loc.T("go.sndch.t"), K_SndChannels, cutChannels ? "low" : "medium", "CPU ↓↓", Loc.T("go.sndch.r"));
            AddBool(plan, ini, Loc.T("go.sndrev.t"), K_SndReverb, false, "CPU ↓", Loc.T("go.sndrev.r"), true);
            AddSoundEngineDisable(plan, ini, Loc.T("go.sndfx.t"), K_SndEffects, muteSfx, "CPU ↓↓↓", Loc.T("go.sndfx.r"));
            AddSoundEngineDisable(plan, ini, Loc.T("go.sndamb.t"), K_SndAmbient, muteSfx || endgame, "CPU ↓", Loc.T("go.sndamb.r"));
            AddSoundEngineDisable(plan, ini, Loc.T("go.sndmus.t"), K_SndMusic, muteSfx, "CPU ↓", Loc.T("go.sndmus.r"));

            // Manual recommendations
            string upscale;
            string upMode;
            if (weakPc || ultraPerf) upMode = Loc.T("go.up_perf");
            else if (endgame || r.Display.Width >= 3800) upMode = Loc.T("go.up_bal");
            else upMode = Loc.T("go.up_qual");

            bool wantUpscale = ultraPerf || weakPc || endgame || vram8 || r.LastBottleneck == Bottleneck.Gpu || (r.Display.Width >= 2560 && g.Tier <= 4) || r.Display.Width >= 3800 || g.Tier <= 2;
            if (wantUpscale)
            {
                if (g.Vendor == Vendor.Nvidia && g.Name.ToUpperInvariant().Contains("RTX")) upscale = "DLSS — " + upMode;
                else if (g.Vendor == Vendor.Intel && !g.IsIntegrated) upscale = "XeSS — " + upMode;
                else upscale = "FSR — " + upMode;
            }
            else upscale = Loc.T("go.up_off");
            AddManual(plan, ini, Loc.T("go.up.t"), K_Upscale, upscale, "GPU ↓↓↓", Loc.T("go.up.r"));
            AddManual(plan, ini, Loc.T("go.af.t"), K_Filter, (weakPc || ultraPerf) ? "4x" : (g.Tier >= 2 ? "8x–16x" : "4x"), Loc.T("imp.sharp"), Loc.T("go.af.r"));
            plan.Sheet.Add(new Recommendation { Title = Loc.T("go.win.t"), Value = Loc.T("go.win.v"), Impact = Loc.T("imp.comfort"), Reason = Loc.T("go.win.r") });
            AddManual(plan, ini, Loc.T("go.net.t"), K_Networking, "networking_type=predictive", Loc.T("imp.smooth"), Loc.T("go.net.r"));
            plan.Sheet.Add(new Recommendation { Title = Loc.T("go.loot.t"), Value = Loc.T("go.loot.v"), Impact = impClarity, Reason = Loc.T("go.loot.r") });
            if (g.Vendor == Vendor.Nvidia || g.Vendor == Vendor.Unknown)
                plan.Sheet.Add(new Recommendation { Title = Loc.T("go.nvc.t"), Value = Loc.T("go.nvc.v"), Impact = Loc.T("imp.stab"), Reason = Loc.T("go.nvc.r") });
            plan.Sheet.Add(new Recommendation { Title = Loc.T("go.ls.t"), Value = (ultraPerf || weakPc || g.Tier <= 2) ? Loc.T("go.ls.v_rec") : Loc.T("go.ls.v_opt"), Impact = Loc.T("imp.smooth"), Reason = Loc.T("go.ls.r") });

            if (ini != null)
            {
                int found = 0; foreach (var s in plan.Sheet) if (s.Key != null) found++;
                plan.Notes.Add(Loc.F("go.note_plan", ProfileRu(o.Profile), Loc.Plural(ini.KeyCount, "pl.key"), found, plan.Changes.Count));
            }
            if (cleanScreen) plan.Notes.Add(Loc.T("go.note_clean"));
            if (muteSfx) plan.Notes.Add(Loc.T("go.note_sfx"));
            if (anti) plan.Notes.Add(Loc.F("go.note_anti", cap));
            if (r.LastBottleneck != Bottleneck.Unknown && r.LastBottleneck != Bottleneck.Balanced)
                plan.Notes.Add(Loc.F("go.note_bn", BottleneckRu(r.LastBottleneck)));
            return plan;
        }

        public static string BottleneckRu(Bottleneck b)
        {
            switch (b)
            {
                case Bottleneck.Cpu: return Loc.T("bn.cpu");
                case Bottleneck.Gpu: return Loc.T("bn.gpu");
                case Bottleneck.Vram: return Loc.T("bn.vram");
                case Bottleneck.Ram: return Loc.T("bn.ram");
                case Bottleneck.Thermal: return Loc.T("bn.thermal");
                case Bottleneck.Balanced: return Loc.T("bn.balanced");
                default: return Loc.T("bn.unknown");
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
            var rec = Rec(plan, Loc.T("go.rend.t"), renderer, "CPU/GPU", reason);
            string sec, key, val;
            if (ini == null || !ini.Find(K_Renderer, out sec, out key, out val)) { rec.Note = Loc.T("go.in_menu"); return; }
            string cur = val.Trim();
            string cl = cur.ToLowerInvariant();
            if (cl != "directx11" && cl != "directx12" && cl != "vulkan") { rec.Key = key; rec.Note = Loc.F("go.unk_val", cur); return; }
            if ((cl == "directx12" || cl == "vulkan") && renderer != "DirectX11" && cl != renderer.ToLowerInvariant())
            {
                rec.Key = key; rec.AlreadyOk = true;
                rec.Value = cur;
                rec.Note = Loc.F("go.kept", cur, renderer);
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
            string disp = v ? Loc.T("lvl.on") : Loc.T("lvl.off");
            if (!found)
            {
                if (!silentIfMissing) { var r0 = Rec(plan, title, disp, impact, reason); r0.Note = Loc.T("go.in_menu"); }
                return;
            }
            var rec = Rec(plan, title, disp, impact, reason);
            string nv = FormatBoolAny(val, v);
            if (nv == null) { rec.Key = key; rec.Note = Loc.F("go.fmt_menu", val); return; }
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
            string disp = target ? Loc.T("lvl.on") : Loc.T("lvl.off");
            if (!active)
            {
                if (string.Equals(cur, nv, StringComparison.OrdinalIgnoreCase))
                {
                    var rKeep = Rec(plan, title, disp, impact, reason);
                    rKeep.Key = key;
                    rKeep.AlreadyOk = true;
                }
                return;
            }
            var rec = Rec(plan, title, disp, impact, reason);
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
                if (isDisabled)
                {
                    var rKeep = Rec(plan, title, Loc.T("go.already_off"), impact, reason);
                    rKeep.Key = key;
                    rKeep.AlreadyOk = true;
                }
                return;
            }
            var rec = Rec(plan, title, Loc.T("go.off_cpu"), impact, reason);
            if (isDisabled) { rec.Key = key; rec.AlreadyOk = true; return; }
            Change(plan, rec, sec, key, cur, "false", impact, reason);
        }

        static void AddNum(Plan plan, IniFile ini, string title, string[] keys, int v, string impact, string reason, bool costWhenHigher = false, bool costWhenLower = false)
        {
            var rec = Rec(plan, title, v.ToString(CultureInfo.InvariantCulture), impact, reason);
            string sec, key, val;
            if (ini == null || !ini.Find(keys, out sec, out key, out val)) { rec.Note = Loc.T("go.in_menu"); return; }
            double d;
            if (!double.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) { rec.Key = key; rec.Note = Loc.F("go.fmt_menu", val); return; }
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
                if (!silentIfMissing) { var r0 = Rec(plan, title, LvlName(lvl), impact, reason); r0.Note = Loc.T("go.in_menu"); }
                return;
            }
            var rec = Rec(plan, title, LvlName(lvl), impact, reason);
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
                    if (lvl == Lvl.Off && w == "Low") rec.Value = LvlName(Lvl.Low);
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
            if (nv == null) { rec.Note = Loc.F("go.num_fmt", key, cur); return; }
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
            if (ini != null && ini.Find(keys, out sec, out key, out val)) { rec.Key = key; rec.Note = Loc.F("go.now", val.Trim()); }
            else rec.Note = Loc.T("go.in_menu");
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
