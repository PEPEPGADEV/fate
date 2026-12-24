using System;

namespace Fbt.Core
{
    /// <summary>
    /// F10 Sandbox preset catalog and mutation handlers for <see cref="TohnoShikiD"/>.
    /// </summary>
    internal static class TohnoSandboxPresets
    {
        public static int GetPresets(TohnoShikiD d, Unit caster, Span<SandboxPresetInfo> presets, bool isSoloSandbox)
        {
            if (d == null || caster == null) return 0;
            if (isSoloSandbox && !Simulation.AllowSoloSecretShowcase)
            {
                if (presets.Length < 5) return 0;
                presets[0] = new SandboxPresetInfo("Сброс 0/0", "Сбросить стаки, эволюцию и потерю обзора глаз", d.Evolution == TohnoEvolution.None && d.TohnoStacks == 0 && d.NanayaBaseStacks == 0, presetId: 0);
                presets[1] = new SandboxPresetInfo("+10 Тоно", $"Добавить +10 зарядов Тоно (эволюция в Истинного Тоно при отрыве ≥{d.EvolutionStackDiff} или на {d.AutoEvolutionRound} раунде)", presetId: 1);
                presets[2] = new SandboxPresetInfo("+10 Наная", $"Добавить +10 зарядов Нанаи (эволюция в Чистого Нанаю при отрыве ≥{d.EvolutionStackDiff} или на {d.AutoEvolutionRound} раунде)", presetId: 2);
                presets[3] = new SandboxPresetInfo("Чистый Наная", "Пробуждение в Чистого Нанаю (F — Сэнса, G — контрстойка Кёкся · Наная)", d.Evolution == TohnoEvolution.PureNanaya, presetId: 5);
                presets[4] = new SandboxPresetInfo("Истинный Тоно", "Мгновенная эволюция в Истинного Тоно (D — Разлом Смерти, F — Глаза, T — Рассечение, G — Смертельный выпад)", d.Evolution == TohnoEvolution.TrueTohno, presetId: 6);
                return 5;
            }
            if (presets.Length < 7) return 0;
            presets[0] = new SandboxPresetInfo("Сброс 0/0", "Сбросить стаки, эволюцию, шизофрению, мувик и потерю обзора глаз", d.Evolution == TohnoEvolution.None && d.TohnoStacks == 0 && d.NanayaBaseStacks == 0 && !d.QteTrial.Active, presetId: 0);
            presets[1] = new SandboxPresetInfo("+10 Тоно", $"Добавить +10 зарядов Тоно (эволюция в Истинного Тоно при отрыве ≥{d.EvolutionStackDiff} или на {d.AutoEvolutionRound} раунде)", presetId: 1);
            presets[2] = new SandboxPresetInfo("+10 Наная", $"Добавить +10 зарядов Нанаи (эволюция в Чистого Нанаю при отрыве ≥{d.EvolutionStackDiff} или на {d.AutoEvolutionRound} раунде)", presetId: 2);
            presets[3] = new SandboxPresetInfo("50 / 50 (Шизо)", "Выставить 50 Тоно / 50 Наная и активировать 3-й рут шизофреника", d.SchizoRouteActive && d.Evolution == TohnoEvolution.None, presetId: 3);
            presets[4] = new SandboxPresetInfo("Сацудзинки", "Переход в Сацудзинки (ускоряющиеся проки сердцебиения, Глаз и шизофрении 50→99 · F — Разлом / Глаза, T — Рассечение, G — оба комбо по стойке)", d.Evolution == TohnoEvolution.Satsujinki, presetId: 4);
            presets[5] = new SandboxPresetInfo("Чистый Наная", "Пробуждение в Чистого Нанаю (сцена jo_fbt QY_G · F — Сэнса, G — контр Кёкся · Наная)", d.Evolution == TohnoEvolution.PureNanaya, presetId: 5);
            presets[6] = new SandboxPresetInfo("Истинный Тоно", "Мгновенная эволюция в Истинного Тоно (D — Разлом Смерти, F — Глаза, T — Рассечение, G — Смертельный выпад)", d.Evolution == TohnoEvolution.TrueTohno, presetId: 6);
            return 7;
        }

        public static int GetExtraPresets(TohnoShikiD d, Unit caster, Span<SandboxPresetInfo> presets, bool isSoloSandbox)
        {
            if ((isSoloSandbox && !Simulation.AllowSoloSecretShowcase) || d == null || caster == null || presets.Length < 18) return 0;
            var s = d.Schizophrenia;
            presets[0] = new SandboxPresetInfo("Стулья", $"Все объекты и здания на карте становятся стульями ({s.ChairMaxDuration:0.#} с, +1 стак Нанаи/с рядом, откат после {s.ChairMaxStacks})", s.ActiveKind == TohnoSchizoKind.Chairs, isChoice: true);
            presets[1] = new SandboxPresetInfo("Фантом Наная (QTE)", "Призвать фантомного Нанаю с быстрым QTE (отражение без штрафа / +3 Нанаи, урон и оглушение при ошибке; с 75+ Нанаи — двойной выпад с двух сторон с 2 кнопками и двойным уроном/оглушением)", s.ActiveKind == TohnoSchizoKind.PhantomNanaya, isChoice: true);
            presets[2] = new SandboxPresetInfo("Сердцебиение", "Приглушить все звуки и включить сердцебиение (отойди от всех и замри, иначе +2 стака Нанаи)", s.ActiveKind == TohnoSchizoKind.Heartbeat, isChoice: true);
            presets[3] = new SandboxPresetInfo("Мнимая угроза", $"Фальшивый враг выходит из тумана войны и делает выпад (выдержка без штрафа / +{s.FakeGankBaitPenaltyStacks} Нанаи за удар по фантому)", s.ActiveKind == TohnoSchizoKind.FakeGank, isChoice: true);
            presets[4] = new SandboxPresetInfo("17 кусков (союзник)", "Паранойя: союзник выглядит как враг (красный HP-бар и контур, +1..+4 Нанаи рядом; разрыв дистанции снимает видение)", s.ActiveKind == TohnoSchizoKind.AllyParanoia, isChoice: true);
            presets[5] = new SandboxPresetInfo("Кабачки (в тумане)", "Незаметно расставить фейковые вражеские кабачки в тумане войны (рандомно с 50+; без глаз впритык проступает тёмный силуэт, полностью видны и слышны с Мистическими Глазами, +3 Нанаи при попадании)", s.HasActiveFakeSquashes, isChoice: true);
            presets[6] = new SandboxPresetInfo("Все иконки = D", "Все иконки способностей, портрет и предметы заменяются на D: 1 с защита от случайного нажатия, затем нельзя нажимать способности и предметы (выдержка без штрафа / +4 Нанаи за нажатие)", s.ActiveKind == TohnoSchizoKind.SkillObsession, isChoice: true);
            presets[7] = new SandboxPresetInfo("Зеркало (80+)", "На высоком безумии (80+ Нанаи) после 1 с предупреждения на 3,5 с инвертирует направление движения, направленных способностей и предметов с фиолетово-алым сдвигом экрана", s.ActiveKind == TohnoSchizoKind.MirrorControls, isChoice: true);
            presets[8] = new SandboxPresetInfo("Раунд: разворот 180°", "Вкл/выкл постоянный раундовый ивент шизофрении: камера развёрнута вокруг Фуюки на 180° (топ/бот и лево/право поменялись местами; прокает на 1 полный раунд за матч)", s.RoundCameraFlipped, isChoice: true);
            presets[9] = new SandboxPresetInfo("Силуэты (камера)", "Герои постепенно превращаются в тёмные силуэты, а камеру тянет к ним — отведи камеру подальше на 1,8 с (иначе +1..+4 Нанаи)", s.ActiveKind == TohnoSchizoKind.SilhouetteGaze, isChoice: true);
            presets[10] = new SandboxPresetInfo("Вспышка поместья", "Галлюцинация переноса в случайную комнату тёмного поместья Тоно без миникарты (реальный Тоно остаётся на Фуюки)", s.ActiveKind == TohnoSchizoKind.MansionFlashback, isChoice: true);
            presets[11] = new SandboxPresetInfo("Кровавое затмение (65+)", "Локальное затмение Фуюки: глухая алая ночь, сжатый обзор и 3 бегущих фантомных силуэта на кромке темноты", s.ActiveKind == TohnoSchizoKind.BloodEclipse, isChoice: true);
            presets[12] = new SandboxPresetInfo("Приступ анемии (очки)", "Экран сжимается туннельной дымкой (+1..+3 Нанаи); сними очки (F), если надеты, или надень (F), если сняты", s.ActiveKind == TohnoSchizoKind.AnemiaAttack, isChoice: true);
            presets[13] = new SandboxPresetInfo("Блэкаут квартала (65+)", "Фонари Фуюки по очереди гаснут вокруг Тоно, оставляя один островок света — постой под последним фонарём (1,45 с) или сними очки (F), иначе +2 Нанаи", s.ActiveKind == TohnoSchizoKind.StreetBlackout, isChoice: true);
            presets[14] = new SandboxPresetInfo("Все — враги (огонь по своим)", $"После {s.HostileAlliesGraceDuration:0.#} с предупреждения (защита от миссклика) на {s.HostileAlliesDuration:0.#} с все союзники отображаются как враги (красные полоски здоровья, кольца, миникарта, мелькание моделей в алый силуэт), а Тоно может бить их атаками и способностями (+1 Наная за удар, до +{s.HostileAlliesMaxGain})", s.ActiveKind == TohnoSchizoKind.HostileAllies, isChoice: true);
            presets[15] = new SandboxPresetInfo("Невидимый Боб (60+)", "Призвать невидимого Большого Боба, идущего за Тоно (появляется каждый раунд с 60+ Нанаи; виден и слышен только с Мистическими Глазами)", s.HasActiveBigBob, isChoice: true);
            presets[16] = new SandboxPresetInfo("Выкл. шизу", "Немедленно завершить текущее видение шизофрении, убрать кабачков/Боба, сбросить разворот раунда или выйти из Пустоты", !s.IsActive && !s.RoundCameraFlipped && !s.HasActiveFakeSquashes && !s.HasActiveBigBob && !d.VoidTrial.IsActive);
            presets[17] = new SandboxPresetInfo("Пустота (8 раунд)", "Перенести Тоно в заброшенный особняк Пустоты (вижен 500 без очков, фейк-двери, 10 осколков воспоминаний +1,75%, ключ к выходу, фантомы Нанаи +3, 2D-преследователь с хоровым воем и Кабачок с 60+ Нанаи)", d.VoidTrial.IsActive);
            return 18;
        }

        public static void ApplyExtraPreset(TohnoShikiD d, Simulation sim, Unit caster, int presetIndex)
        {
            if (d == null || sim == null || !sim.IsAuthority || sim.HideSecretSoloSandboxContent || caster == null) return;
            var s = d.Schizophrenia;
            if (presetIndex == 16)
            {
                s.Reset(sim: sim, caster: caster, resetRoundFlags: true);
                s.BigBobSpawnedThisRound = true;
                if (d.VoidTrial.IsActive) d.VoidTrial.ExitImmediate(sim, caster);
                return;
            }
            if (presetIndex == 17)
            {
                if (d.VoidTrial.IsActive)
                    d.VoidTrial.ExitImmediate(sim, caster);
                else
                    d.VoidTrial.TryEnter(sim, caster, d, forceSandbox: true);
                return;
            }
            if (presetIndex == 15)
            {
                if (s.HasActiveBigBob)
                {
                    s.StopInvisibleBigBob(sim, caster);
                    return;
                }
                if (d.VoidTrial.IsActive) d.VoidTrial.ExitImmediate(sim, caster);
                d.QteTrial.Reset();
                d.Evolution = TohnoEvolution.None;
                if (!sim.Rounds.TohnoMansionEvent.Active) d.MansionEventReached = false;
                TohnoShikiTalents.SyncEvolutionTalents(caster, d.Evolution);
                if (d.NanayaStacks(caster) < s.BigBobMinNanayaStacks)
                    d.NanayaBaseStacks = Math.Max(0, s.BigBobMinNanayaStacks - d.NanayaFloor(caster));
                if (Math.Abs(d.TohnoStacks - d.NanayaStacks(caster)) >= d.EvolutionStackDiff)
                    d.TohnoStacks = d.NanayaStacks(caster);
                s.TryStartInvisibleBigBob(sim, caster, d, forceSandbox: true);
                return;
            }
            if (presetIndex == 8)
            {
                if (d.VoidTrial.IsActive) d.VoidTrial.ExitImmediate(sim, caster);
                d.QteTrial.Reset();
                d.Evolution = TohnoEvolution.None;
                if (!sim.Rounds.TohnoMansionEvent.Active) d.MansionEventReached = false;
                TohnoShikiTalents.SyncEvolutionTalents(caster, d.Evolution);
                s.SetRoundCameraFlipped(!s.RoundCameraFlipped);
                return;
            }
            if (presetIndex < 0 || presetIndex > 14) return;

            if (d.VoidTrial.IsActive) d.VoidTrial.ExitImmediate(sim, caster);
            d.QteTrial.Reset();
            d.Evolution = TohnoEvolution.None;
            if (!sim.Rounds.TohnoMansionEvent.Active) d.MansionEventReached = false;
            TohnoShikiTalents.SyncEvolutionTalents(caster, d.Evolution);
            int minStacks = presetIndex == 7
                ? s.MirrorControlsMinNanayaStacks
                : (presetIndex == 11 ? s.BloodEclipseMinNanayaStacks
                    : (presetIndex == 13 ? s.StreetBlackoutMinNanayaStacks
                        : (presetIndex == 14 ? s.HostileAlliesMinNanayaStacks : s.MinNanayaStacks)));
            if (d.NanayaStacks(caster) < minStacks)
                d.NanayaBaseStacks = Math.Max(0, Math.Max(60, minStacks) - d.NanayaFloor(caster));
            if (Math.Abs(d.TohnoStacks - d.NanayaStacks(caster)) >= d.EvolutionStackDiff)
                d.TohnoStacks = d.NanayaStacks(caster);
            if (sim.Rounds.Enabled && sim.Rounds.RoundNumber >= d.AutoEvolutionRound && !d.SchizoRouteActive)
                d.EnterSchizoRoute(sim, caster);
            TohnoSchizoKind kind = presetIndex switch
            {
                9 => TohnoSchizoKind.SilhouetteGaze,
                10 => TohnoSchizoKind.MansionFlashback,
                11 => TohnoSchizoKind.BloodEclipse,
                12 => TohnoSchizoKind.AnemiaAttack,
                13 => TohnoSchizoKind.StreetBlackout,
                14 => TohnoSchizoKind.HostileAllies,
                _ => (TohnoSchizoKind)(presetIndex + 1),
            };
            s.TryStartVision(sim, caster, d, kind, ignoreAloneCheck: true, forceSandbox: true);
        }

        public static void ApplyPreset(TohnoShikiD d, Simulation sim, Unit caster, int presetIndex)
        {
            if (d == null || sim == null || !sim.IsAuthority || caster == null) return;
            var combo = TohnoShikiCombo.Of(caster);

            switch (presetIndex)
            {
                case 0: // Reset 0/0
                    if (d.VoidTrial.IsActive) d.VoidTrial.ExitImmediate(sim, caster);
                    if (combo != null)
                    {
                        combo.PutGlassesOn(sim, caster, startCooldown: false);
                        combo.ResetSnapshotState();
                    }
                    if (TrueTohnoCombo.Of(caster) is TrueTohnoCombo ttg)
                    {
                        ttg.CancelActive(sim, caster);
                        ttg.ResetSnapshotState();
                    }
                    if (TrueTohnoT.Of(caster) is TrueTohnoT tttReset)
                    {
                        tttReset.CancelActive(sim, caster);
                        tttReset.ResetSnapshotState();
                    }
                    if (PureNanayaCombo.Of(caster) is PureNanayaCombo png)
                    {
                        png.CancelActive(sim, caster);
                        png.ResetSnapshotState();
                    }
                    d.Schizophrenia.Reset(sim: sim, caster: caster, resetRoundFlags: true, resetMatchFlags: true);
                    d.ResetSnapshotState();
                    TohnoShikiTalents.SyncEvolutionTalents(caster, d.Evolution);
                    NanayaF.Of(caster)?.CancelActive(sim, caster);
                    caster.modifiers.RemoveAll(m => m is TohnoMysticEyesModifier || m is TohnoResonanceModifier);
                    for (int i = 0; i < sim.Units.Count; i++)
                        sim.Units[i].modifiers.RemoveAll(m => m is TohnoDeferredDamageModifier dm && (dm.Caster == null || dm.Caster == caster));
                    if (sim.GetMaster(caster) is Unit resetMaster
                        && (MasterCore.IsPermanentlyDead(resetMaster) || MasterCore.IsExecutionLocked(resetMaster)))
                    {
                        MasterCore.RevivePermanentDeath(sim, resetMaster);
                    }
                    break;

                case 1: // +10 Tohno
                    d.ModifyTohnoStacks(10);
                    d.CheckAutoEvolution(sim, caster);
                    break;

                case 2: // +10 Nanaya
                    d.ModifyNanayaStacks(caster, 10);
                    d.CheckAutoEvolution(sim, caster);
                    break;

                case 3: // 50 / 50 (Schizophrenic Route; disabled in Solo Polygon unless showcase enabled)
                    if (sim.HideSecretSoloSandboxContent) break;
                    if (d.VoidTrial.IsActive) d.VoidTrial.ExitImmediate(sim, caster);
                    d.QteTrial.Reset();
                    d.PureNanayaAwakeningTicks = 0;
                    d.SatsujinkiAwakeningTicks = 0;
                    d.PendingSatsujinkiAwakening = false;
                    d.Evolution = TohnoEvolution.None;
                    d.MansionEventReached = false;
                    TohnoShikiTalents.SyncEvolutionTalents(caster, d.Evolution);
                    d.TohnoStacks = 50;
                    d.NanayaBaseStacks = Math.Max(0, 50 - d.NanayaFloor(caster));
                    if (!d.SchizoRouteActive)
                        d.EnterSchizoRoute(sim, caster);
                    else
                        d.Schizophrenia.AutoTriggersEnabled = !sim.Rounds.TohnoMansionEvent.Active;
                    break;

                case 4: // Satsujinki (disabled in Solo Polygon unless showcase enabled; plays full awakening + Master G execution staging)
                    if (sim.HideSecretSoloSandboxContent) break;
                    if (d.VoidTrial.IsActive) d.VoidTrial.ExitImmediate(sim, caster);
                    d.QteTrial.Reset();
                    if (!caster.IsComboProtected && !caster.IsComboAnchored && !caster.IsHiddenFromMap)
                        CancelTohnoActiveSkills(sim, caster);
                    d.NanayaStance = false;
                    d.TohnoStacks = d.MaxStacks;
                    d.NanayaBaseStacks = Math.Max(0, d.MaxStacks - d.NanayaFloor(caster));
                    d.CompleteEvolution(sim, caster, TohnoEvolution.Satsujinki,
                        playAwakening: !caster.IsComboProtected && !caster.IsComboAnchored && !caster.IsHiddenFromMap);
                    break;

                case 5: // Pure Nanaya (with jo_fbt QY_G awakening visual)
                    if (d.VoidTrial.IsActive) d.VoidTrial.ExitImmediate(sim, caster);
                    d.QteTrial.Reset();
                    if (!caster.IsComboProtected && !caster.IsComboAnchored && !caster.IsHiddenFromMap)
                        CancelTohnoActiveSkills(sim, caster);
                    d.NanayaBaseStacks = Math.Max(0, d.MaxStacks - d.NanayaFloor(caster));
                    d.CompleteEvolution(sim, caster, TohnoEvolution.PureNanaya,
                        playAwakening: !caster.IsComboProtected && !caster.IsComboAnchored && !caster.IsHiddenFromMap);
                    break;

                case 6: // True Tohno (instant)
                    if (d.VoidTrial.IsActive) d.VoidTrial.ExitImmediate(sim, caster);
                    d.QteTrial.Reset();
                    d.NanayaStance = false;
                    d.TohnoStacks = d.MaxStacks;
                    d.CompleteEvolution(sim, caster, TohnoEvolution.TrueTohno);
                    break;
            }
        }

        static void CancelTohnoActiveSkills(Simulation sim, Unit caster)
        {
            if (caster.Casting != null) sim.CancelCast(caster, startCooldown: false);
            if (caster.Dash != null) sim.EndDash(caster, DashEnd.Interrupted);
            caster.Knockback = null;
            caster.LockRemaining = 0f;
            TohnoShikiW.Of(caster)?.CancelActive(sim, caster);
            TohnoShikiE.Of(caster)?.CancelActive(sim, caster);
            TohnoShikiR.Of(caster)?.CancelActive(sim, caster);
            NanayaW.Of(caster)?.CancelActive(sim, caster);
            NanayaE.Of(caster)?.CancelActive(sim, caster);
            NanayaR.Of(caster)?.CancelActive(sim, caster);
            NanayaF.Of(caster)?.CancelActive(sim, caster);
            NanayaQ2.Of(caster)?.CancelActive(sim, caster);
            NanayaE2.Of(caster)?.CancelActive(sim, caster);
            PureNanayaCombo.Of(caster)?.CancelActive(sim, caster);
            SatsujinkiF.Of(caster)?.CancelActive(sim, caster);
            TrueTohnoT.Of(caster)?.CancelActive(sim, caster);
        }
    }
}
