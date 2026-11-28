using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    public enum HudBuffKind : byte
    {
        Buff,
        Shield,
        Parry,
        Ready,
        Cooldown,
        Debuff,
    }

    public struct HudBuffInfo
    {
        public string Key;
        public HudBuffKind Kind;
        public Texture2D Icon;
        public string Glyph;
        public string Badge;
        public float Remaining;
        public float Fraction;
        public int CombatLevel;
        public string Title;
        public string Description;
    }

    /// <summary>
    /// Maps active <see cref="Unit"/> modifiers, stances, and enemy target marks to HUD buff/debuff descriptors
    /// so HUD widgets stay completely hero-agnostic.
    /// </summary>
    public static class HudModifiers
    {
        public static void Collect(Simulation world, Unit unit, List<HudBuffInfo> results)
        {
            results.Clear();
            if (world == null || unit == null || !unit.IsAlive) return;

            if (unit.IsComboProtected)
            {
                Texture2D icon = null;
                for (int i = 0; i < unit.Abilities.Count; i++)
                {
                    if (unit.Abilities[i].IsCombo)
                    {
                        icon = AbilityVisual.For(unit.Abilities[i])?.IconTexture;
                        break;
                    }
                }
                results.Add(new HudBuffInfo
                {
                    Key = "combo-invuln",
                    Kind = HudBuffKind.Parry,
                    Icon = icon,
                    Glyph = icon == null ? "КОМБО" : null,
                    Badge = "НЕУЯЗВ",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Неуязвимость комбо",
                    Description = "Герой неуязвим для вражеского урона и эффектов контроля во время комбо.",
                });
            }

            for (int i = 0; i < unit.Modifiers.Count; i++)
            {
                var mod = unit.Modifiers[i];
                switch (mod)
                {
                    case CombatBoostModifier boost:
                    {
                        var fVis = boost.SourceAbility >= 0 && boost.SourceAbility < unit.Abilities.Count
                            ? AbilityVisual.For(unit.Abilities[boost.SourceAbility])
                            : null;
                        var icon = fVis?.IconTexture;
                        results.Add(new HudBuffInfo
                        {
                            Key = "combat-boost",
                            Kind = HudBuffKind.Buff,
                            Icon = icon,
                            Glyph = icon == null ? "F" : null,
                            Badge = $"+{Mathf.RoundToInt(boost.AgilityBonus)}",
                            Remaining = boost.Remaining,
                            Fraction = boost.TotalDuration > 0f ? Mathf.Clamp01(boost.Remaining / boost.TotalDuration) : -1f,
                            Title = fVis?.Title ?? "Усиление",
                            Description = $"+{boost.AgilityBonus:0} ловкости, скорость движения {boost.MoveSpeedAbsolute:0}, LVL боевых способностей +{boost.LevelBonus}.",
                        });

                        bool ready = boost.BlinkReady;
                        float blinkRem = boost.BlinkCooldownRemaining;
                        float blinkDur = boost.BlinkCooldownDuration;
                        results.Add(new HudBuffInfo
                        {
                            Key = "combat-boost-blink",
                            Kind = ready ? HudBuffKind.Ready : HudBuffKind.Cooldown,
                            Icon = icon,
                            Glyph = icon == null ? "БЛК" : null,
                            Badge = ready ? "A+ЛКМ" : "БЛИНК",
                            Remaining = ready ? 0f : blinkRem,
                            Fraction = !ready && blinkDur > 0f ? Mathf.Clamp01(blinkRem / blinkDur) : -1f,
                            Title = ready ? "Блинк Шуры — Готов" : "Блинк Шуры — Перезарядка",
                            Description = ready
                                ? $"A + ЛКМ мгновенно переносит до {boost.TeleportRange:0} к курсору. Перезарядка {blinkDur:0.#} с."
                                : $"До готовности: {blinkRem:0.0} с. Попадание Q мгновенно сбрасывает перезарядку блинка.",
                        });
                        break;
                    }
                    case IkkiComboTimeSlowModifier timeSlow:
                    {
                        var gVis = timeSlow.SourceAbility >= 0 && timeSlow.SourceAbility < unit.Abilities.Count
                            ? AbilityVisual.For(unit.Abilities[timeSlow.SourceAbility])
                            : null;
                        var icon = gVis?.IconTexture;
                        results.Add(new HudBuffInfo
                        {
                            Key = "ikki-combo-slow",
                            Kind = HudBuffKind.Parry,
                            Icon = icon,
                            Glyph = icon == null ? "G" : null,
                            Badge = $"-{timeSlow.SlowPercentRounded}%",
                            Remaining = timeSlow.Remaining,
                            Fraction = timeSlow.TotalDuration > 0f ? Mathf.Clamp01(timeSlow.Remaining / timeSlow.TotalDuration) : -1f,
                            Title = gVis?.Title ?? "Замедление времени",
                            Description = $"Мир замедлен на {timeSlow.SlowPercentRounded}%. Потеря {timeSlow.Combo.HealthLossPctPerSecond:0.#}% макс. HP/с (не смертельно), исцеление отключено. Попадание Q сокращает КД других умений.",
                        });
                        break;
                    }
                    case DefenseModifier def:
                    {
                        var srcVis = def.SourceAbility >= 0 && def.SourceAbility < unit.Abilities.Count
                            ? AbilityVisual.For(unit.Abilities[def.SourceAbility])
                            : null;
                        bool parry = def.Parry != ParryKind.None;
                        results.Add(new HudBuffInfo
                        {
                            Key = $"defense-{def.SourceAbility}",
                            Kind = parry ? HudBuffKind.Parry : HudBuffKind.Shield,
                            Icon = srcVis?.IconTexture,
                            Glyph = srcVis?.IconTexture == null ? (parry ? "ПАРИР" : "ЩИТ") : null,
                            Badge = def.Level > 0 ? $"LVL {def.Level}" : "ЩИТ",
                            Remaining = def.Remaining,
                            Fraction = -1f,
                            CombatLevel = def.Level,
                            Title = parry ? "Стойка парирования" : "Защитная стойка",
                            Description = $"Сектор {def.Angle:0}°: {(parry ? "парирует и разворачивает" : "блокирует")} входящие атаки до LVL {def.Level}. Более высокий LVL пробивает защиту.",
                        });
                        break;
                    }
                    case InvisibleModifier inv:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "invisible",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.InvisibilityIcon,
                            Glyph = AbilityVisual.InvisibilityIcon == null ? "ИНВИЗ" : null,
                            Badge = "ИНВИЗ",
                            Remaining = inv.Remaining,
                            Fraction = -1f,
                            Title = "Невидимость",
                            Description = "Враги не видят юнита. Раскрывается при начале применения способности или нанесении урона.",
                        });
                        break;
                    }
                    case RecoveryStatsModifier stats:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "seal-recovery-stats",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.SealEIcon,
                            Glyph = AbilityVisual.SealEIcon == null ? "+СТАТ" : null,
                            Badge = $"+{Mathf.RoundToInt(stats.Bonus)}",
                            Remaining = stats.Remaining,
                            Fraction = stats.TotalDuration > 0f ? Mathf.Clamp01(stats.Remaining / stats.TotalDuration) : -1f,
                            Title = "Всплеск восстановления",
                            Description = $"+{stats.Bonus:0} к Силе, Ловкости и Интеллекту героя.",
                        });
                        break;
                    }
                    case ProtectionModifier prot:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "seal-protection",
                            Kind = HudBuffKind.Parry,
                            Icon = AbilityVisual.SealDIcon,
                            Glyph = AbilityVisual.SealDIcon == null ? "ЗАЩИТА" : null,
                            Badge = "ЗАЩИТА",
                            Remaining = prot.Remaining,
                            Fraction = prot.TotalDuration > 0f ? Mathf.Clamp01(prot.Remaining / prot.TotalDuration) : -1f,
                            Title = "Защита Командной Печати",
                            Description = "Герой неуязвим для вражеского урона и контроля; полоска здоровья скрыта.",
                        });
                        break;
                    }
                    case IlyasvielBlessingModifier bless:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "ilya-blessing",
                            Kind = HudBuffKind.Buff,
                            Icon = AbilityVisual.IlyaFIcon,
                            Glyph = AbilityVisual.IlyaFIcon == null ? "LVL+1" : null,
                            Badge = "LVL +1",
                            Remaining = bless.Remaining,
                            Fraction = bless.TotalDuration > 0f ? Mathf.Clamp01(bless.Remaining / bless.TotalDuration) : -1f,
                            Title = "Благословение Иллии",
                            Description = $"Боевой уровень способностей +1 (до LVL 5), исходящий урон +{bless.DamagePct:0}%, прирост заряда и ресурсов +{bless.GainPct:0}%.",
                        });
                        break;
                    }
                    case KiritsuguBulletModifier bullet:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "kiritsugu-bullet",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.KiritsuguFIcon,
                            Glyph = AbilityVisual.KiritsuguFIcon == null ? "ПУЛЯ" : null,
                            Badge = "ПУЛЯ",
                            Remaining = bullet.Remaining,
                            Fraction = bullet.TotalDuration > 0f ? Mathf.Clamp01(bullet.Remaining / bullet.TotalDuration) : -1f,
                            Title = "Пуля Истока",
                            Description = "Безмолвие, отключение пассивных способностей, скорость движения и поворота −99%.",
                        });
                        break;
                    }
                    case RevokeModifier revoke:
                    {
                        results.Add(new HudBuffInfo
                        {
                            Key = "seal-revoke",
                            Kind = HudBuffKind.Debuff,
                            Icon = AbilityVisual.SealQIcon,
                            Glyph = AbilityVisual.SealQIcon == null ? "БЛОК" : null,
                            Badge = "ПЕЧАТЬ✕",
                            Remaining = revoke.Remaining,
                            Fraction = revoke.TotalDuration > 0f ? Mathf.Clamp01(revoke.Remaining / revoke.TotalDuration) : -1f,
                            Title = "Блокировка печатей",
                            Description = revoke.BlocksMasterAbilities
                                ? "Командные печати и способности мастера заблокированы."
                                : "Командные печати Q / W / E / D заблокированы.",
                        });
                        break;
                    }
                    case AntiStunModifier antiStun:
                    {
                        var icon = ItemVisual.IconOf(ItemId.HolyGrailAntiStun);
                        results.Add(new HudBuffInfo
                        {
                            Key = "grail-anti-stun",
                            Kind = HudBuffKind.Parry,
                            Icon = icon,
                            Glyph = icon == null ? "АНТИ" : null,
                            Badge = "АНТИСТАН",
                            Remaining = antiStun.Remaining,
                            Fraction = antiStun.TotalDuration > 0f ? Mathf.Clamp01(antiStun.Remaining / antiStun.TotalDuration) : -1f,
                            Title = "Осколок анти-магии",
                            Description = "Новые эффекты оглушения отклоняются. Уже наложенное оглушение не снимается.",
                        });
                        break;
                    }
                }
            }

            if (unit.Kind == UnitKind.Master)
            {
                if (unit.MasterUpgraded)
                {
                    var pTex = HeroVisual.For(unit.Loadout).PortraitTexture;
                    results.Add(new HudBuffInfo
                    {
                        Key = "master-upgraded",
                        Kind = HudBuffKind.Parry,
                        Icon = pTex,
                        Glyph = pTex == null ? "АПГР" : null,
                        Badge = "АПГР",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Улучшение мастера",
                        Description = "Персональные способности мастера усилены.",
                    });
                }
                if (unit.MasterEmpowered)
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = "seals-empowered",
                        Kind = HudBuffKind.Buff,
                        Icon = AbilityVisual.ManaRestoreIcon,
                        Glyph = AbilityVisual.ManaRestoreIcon == null ? "ПЕЧАТИ" : null,
                        Badge = "-1 ПЕЧ",
                        Remaining = 0f,
                        Fraction = -1f,
                        Title = "Усиленные печати",
                        Description = "Стоимость печатей Q/W/E/D снижена на 1; дальность, исцеление, статы и длительность усилены вдвое, диспел усилен до сильного.",
                    });
                }
            }

            if (unit.IsDirectOnly && !unit.IsComboProtected)
            {
                results.Add(new HudBuffInfo
                {
                    Key = "direct-only",
                    Kind = HudBuffKind.Shield,
                    Glyph = "УКЛОН",
                    Badge = "УКЛОН",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Защита от ударов по площади",
                    Description = "Ненаправленные атаки и способности по площади не поражают героя во время маневра.",
                });
            }

            for (int i = 0; i < unit.Abilities.Count; i++)
            {
                var ability = unit.Abilities[i];
                if (!ability.IsToggleOn(unit)) continue;
                var vis = AbilityVisual.For(ability);
                results.Add(new HudBuffInfo
                {
                    Key = $"toggle-{i}",
                    Kind = HudBuffKind.Buff,
                    Icon = vis?.IconTexture,
                    Glyph = vis?.IconTexture == null ? "СТОЙКА" : null,
                    Badge = "СТОЙКА",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = vis?.Title ?? "Активная стойка",
                    Description = vis?.GetDescription(ability, unit) ?? "Альтернативный набор способностей активен.",
                });
            }

            if (unit.IsStunned)
            {
                float stunRem = unit.MaxStunRemaining;
                results.Add(new HudBuffInfo
                {
                    Key = "stun",
                    Kind = HudBuffKind.Debuff,
                    Glyph = "СТАН",
                    Badge = "СТАН",
                    Remaining = stunRem,
                    Fraction = -1f,
                    Title = "Оглушение",
                    Description = "Герой не может двигаться, поворачиваться и применять способности.",
                });
            }

            if (world.GlobalTimeScale < 0.999f && IkkiComboTimeSlowModifier.Of(unit) == null)
            {
                int slowPct = Mathf.RoundToInt((1f - world.GlobalTimeScale) * 100f);
                results.Add(new HudBuffInfo
                {
                    Key = "global-time-slow",
                    Kind = HudBuffKind.Debuff,
                    Icon = AbilityVisual.IkkiComboIcon,
                    Glyph = AbilityVisual.IkkiComboIcon == null ? "ВРЕМЯ" : null,
                    Badge = $"-{slowPct}%",
                    Remaining = 0f,
                    Fraction = -1f,
                    Title = "Замедление времени",
                    Description = $"Скорость течения времени для героя снижена на {slowPct}%.",
                });
            }

            for (int i = 0; i < unit.Modifiers.Count; i++)
            {
                if (unit.Modifiers[i] is HeavySlashSlowModifier slow)
                {
                    results.Add(new HudBuffInfo
                    {
                        Key = $"slash-slow-{slow.CastId}",
                        Kind = HudBuffKind.Debuff,
                        Icon = AbilityVisual.HeavySlashIcon,
                        Glyph = AbilityVisual.HeavySlashIcon == null ? "ЗАМЕДЛ" : null,
                        Badge = $"-{Mathf.RoundToInt(slow.MovePercent)}%",
                        Remaining = slow.Remaining,
                        Fraction = -1f,
                        Title = "Тяжёлое замедление",
                        Description = $"Скорость движения снижена на {slow.MovePercent:0}%, скорость поворота — на {slow.TurnPercent:0}%.",
                    });
                }
            }

            for (int u = 0; u < world.Units.Count; u++)
            {
                var other = world.Units[u];
                if (other == null || other.Team == unit.Team) continue;
                for (int a = 0; a < other.Abilities.Count; a++)
                {
                    var ability = other.Abilities[a];
                    if (!ability.HasTargetMark(other, unit.Id, out float markRem)) continue;
                    var vis = AbilityVisual.For(ability);
                    results.Add(new HudBuffInfo
                    {
                        Key = $"mark-{other.Id}-{a}",
                        Kind = HudBuffKind.Debuff,
                        Icon = vis?.IconTexture,
                        Glyph = vis?.IconTexture == null ? "МЕТКА" : null,
                        Badge = "МЕТКА",
                        Remaining = markRem,
                        Fraction = -1f,
                        CombatLevel = ability.EffectiveCombatLevel(other),
                        Title = vis != null ? $"Метка: {vis.Title}" : "Вражеская метка",
                        Description = markRem > 0f
                            ? $"Отложенный удар сработает через {markRem:0.0} с."
                            : "На герое активна боевая метка врага — при завершении серии последует детонация.",
                    });
                }
            }
        }
    }

    /// <summary>
    /// What an ability looks like, from its Lua: the cast clip and its rate (CustomCastVisual), how long
    /// the clip keeps playing after the cast (keep_on_complete tail), the effect on completion; for a
    /// dash, its clip (CustomModel:PlaySequence) and the effects of its hit and finish.
    /// </summary>
    public sealed class AbilityVisual
    {
        /// <summary>HUD: icon texture under Resources, slot name, and the tooltip text from the ability's own numbers.</summary>
        public string Icon;
        public string Title;
        public System.Func<Ability, string> Describe;
        public System.Func<Ability, Unit, string> DescribeWithUnit;

        Texture2D cachedIcon;
        bool iconLoaded;

        public Texture2D IconTexture
        {
            get
            {
                if (!iconLoaded)
                {
                    iconLoaded = true;
                    if (!string.IsNullOrEmpty(Icon)) cachedIcon = Resources.Load<Texture2D>(Icon);
                }
                return cachedIcon;
            }
        }

        public string GetDescription(Ability ability, Unit caster) =>
            DescribeWithUnit != null ? DescribeWithUnit(ability, caster) : Describe?.Invoke(ability);

        public string Clip;
        public float Rate = 1f;
        /// <summary>Seconds (caster's clock) the clip keeps playing after the cast completes.</summary>
        public float Tail;
        /// <summary>
        /// After the tail (or the dash recovery) the clip plays on at this rate until the unit gets an
        /// order or the clip ends, as a WC3 animation runs until the next order; negative: it stops.
        /// </summary>
        public float PlayOutRate = -1f;
        /// <summary>Camera shake for the caster's own player at completion (WC3 CameraSetEQNoiseForPlayer magnitude, seconds).</summary>
        public float Shake, ShakeSeconds;
        public string Effect;
        /// <summary>The completion effect's CP0 follows the caster (PATTACH_ABSORIGIN_FOLLOW).</summary>
        public bool EffectFollows;
        /// <summary>The completion effect starts this many game units ahead of the caster.</summary>
        public float EffectAhead;
        /// <summary>Drawn on each projectile this ability launches (Lua particle_name: CP0/CP3 position, CP1 ahead, CP2 speed).</summary>
        public string ProjectileEffect;
        public float ProjectileHeight;
        public float ProjectileVisualSpeed;
        public bool ProjectileStopOnDestroy;
        /// <summary>Sets the effect's control points beyond CP0 (position and facing).</summary>
        public System.Action<VfxPlayer.Effect, Unit> SetControlPoints;

        /// <summary>Clip from the dash start; frozen at DashFreezeAt seconds of the dash (negative: never).</summary>
        public string DashClip;
        public float DashRate = 1f;
        public float DashFreezeAt = -1f;
        /// <summary>After a dash that completed or hit: clip rate during the recovery lock, then PlayOutRate.</summary>
        public float RecoveryRate = 1f;
        public float RecoveryLock;
        /// <summary>Camera shake for the caster's own player when the dash completed or hit.</summary>
        public float FinishShake, FinishShakeSeconds;
        /// <summary>On the dash's hit, following the caster.</summary>
        public string HitEffect;
        /// <summary>When the dash completed or hit, at the caster.</summary>
        public string FinishEffect;
        public System.Action<VfxPlayer.Effect, Unit> SetFinishControlPoints;

        /// <summary>Used instead while the caster is under Ikki's Combat Boost (F).</summary>
        public AbilityVisual Boosted;
        /// <summary>Kept on the unit while its Combat Boost lasts, following it (null: none yet).</summary>
        public string BoostEffect;
        /// <summary>At the departure point of each Combat Boost blink, facing the blink (null: none yet).</summary>
        public string BlinkEffect;

        // Created by ChatGPT/Codex: names default to Audio/Ikki; explicit paths start below Audio.
        public string CastSound, ExecuteSound, DashSound, FinishSound, BlinkSound;
        // Created by ChatGPT/Codex: an alternative sample from the same Dota dash event.
        public string DashSoundAlt;

        AbilityVisual With(System.Action<AbilityVisual> change)
        {
            var v = (AbilityVisual)MemberwiseClone();
            v.Boosted = null;
            v.iconLoaded = false;
            v.cachedIcon = null;
            change(v);
            return v;
        }

        static string Dmg(Unit u, float mult) =>
            u != null && u.Agility > 0f ? $" ({Mathf.RoundToInt(u.Agility * mult)})" : "";

        static string DmgRange(Unit u, float minMult, float maxMult) =>
            u != null && u.Agility > 0f ? $" ({Mathf.RoundToInt(u.Agility * minMult)}–{Mathf.RoundToInt(u.Agility * maxMult)})" : "";

        const string Slash = "particles/main/heroes/ikki/ikki_q/ikki_slash.vpcf";

        // ikki_q.lua PlaySlashParticle: CP2 = (facing angle in degrees, 0, variant); W uses variant 0.1.
        static System.Action<VfxPlayer.Effect, Unit> SlashPoints(float variant) => (effect, caster) =>
        {
            float angle = Mathf.Atan2(caster.Facing.Y, caster.Facing.X) * Mathf.Rad2Deg;
            VfxPlayer.SetControlPointValue(effect, 2, new Vector3((angle % 360f + 360f) % 360f, 0f, variant));
        };

        static readonly AbilityVisual ProtoDash = new AbilityVisual
        {
            Icon = "Hud/ikki_w",
            Title = "Рывок",
            Describe = a => a is LinearDash d
                ? $"Рывок до {d.Range:0} к курсору со скоростью {d.Speed:0}: {d.Damage:0} урона каждому врагу на пути."
                : null,
        };

        // Staging from WC3 Trig_YH_Q: attack 2 at 1.25 from the cast, held through the 0.14 s pause, then
        // at rate 1 until an order (SetUnitTimeScale 1 at unpause); camera shake 10.5 for 0.3 s; ikki_slash.
        static readonly AbilityVisual IkkiQ = new AbilityVisual
        {
            Icon = "Hud/ikki_q",
            Title = "Удар",
            Describe = a => DescribeIkkiQ(a, null),
            DescribeWithUnit = DescribeIkkiQ,
            Clip = "attack_2",
            Rate = 1.25f,
            Tail = Core.IkkiQ.PostCastLock,
            PlayOutRate = 1f,
            Shake = 10.5f,
            ShakeSeconds = 0.3f,
            Effect = Slash,
            SetControlPoints = SlashPoints(0f),
            ExecuteSound = "YH-Q",
        };
        static string DescribeIkkiQ(Ability a, Unit u) => a is Core.IkkiQ q
            ? $"Удар перед Икки на {q.HitRadius:0}: ловкость × {q.DamageMultiplier:0.##}{Dmg(u, q.DamageMultiplier)} урона, оглушение {q.StunDuration:0.##} с " +
              "и отталкивание. Направление — по взгляду героя."
            : null;

        // Staging from WC3 Trig_YH_W: spell ready at 1.5 for the 0.40 s stance, spell two at 2 for the dash.
        // ikki_w.lua: spell_ready for the stance (no keep_on_complete: CustomCastVisual stops it when the cast
        // ends, so its duration's recovery part never plays); at the dash, ikki_w_maybe following
        // Ikki and spell_two, frozen after ANIMATION_FREEZE_DELAY 0.2 s of the dash; a dash that
        // completed or hit resumes it at 1.5 (WC3 Trig_YH_W_Duang) and plays it on until an order, with
        // ikki_slash and a camera shake of 8.5 for 0.3 s; a hit adds ikki_w_hit. Any other end drops the clip.
        static readonly AbilityVisual IkkiW = new AbilityVisual
        {
            Icon = "Hud/ikki_w",
            Title = "Рывок",
            Describe = a => DescribeIkkiW(a, null),
            DescribeWithUnit = DescribeIkkiW,
            Clip = "spell_ready",
            Rate = 1.5f,
            Effect = "particles/main/heroes/ikki/ikki_w/ikki_w_maybe.vpcf",
            EffectFollows = true,
            DashClip = "spell_two",
            DashRate = 2f,
            DashFreezeAt = 0.2f,
            RecoveryRate = 1.5f,
            RecoveryLock = Core.IkkiW.PostCastLock,
            PlayOutRate = 1.5f,
            FinishShake = 8.5f,
            FinishShakeSeconds = 0.3f,
            HitEffect = "particles/main/heroes/ikki/ikki_w/ikki_w_hit.vpcf",
            FinishEffect = Slash,
            SetFinishControlPoints = SlashPoints(0.1f),
            DashSound = "ikki_W",
            FinishSound = "YH-Q",
        };
        static string DescribeIkkiW(Ability a, Unit u) => a is Core.IkkiW w
            ? $"Защитная стойка {w.CastTimeFor(u ?? default):0.##} с, затем рывок на {w.DashDistance:0} вперёд: ловкость × {w.DamageMultiplier:0.##}{Dmg(u, w.DamageMultiplier)} " +
              $"и оглушение {w.StunDuration:0.##} с. Парирование в стойке разворачивает рывок на атакующего, LVL +1."
            : null;

        // ikki_e.lua: no cast animation (ACT_DOTA_DISABLED, no CustomCastVisual); the marker draws ikki_e_main.
        // shortcut: WC3's ghost clone running the line is not drawn.
        static readonly AbilityVisual IkkiE = new AbilityVisual
        {
            Icon = "Hud/ikki_e",
            Title = "Метка",
            Describe = a => a is Core.IkkiE e
                ? $"Метка летит к курсору на {e.ProjectileDistance + e.SlowSpeed * e.SlowDuration:0}, Икки невидим {e.InvisibilityDuration:0.##} с. " +
                  "Пока метка летит, нажмите E ещё раз, чтобы прыгнуть к ней и ударить."
                : null,
            ProjectileEffect = "particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf",
            ExecuteSound = "YH-E",
        };

        // Staging from WC3 Trig_YH_E2: animation at 1.5 from the landing, strike at 0.28 with a camera shake
        // of 8.5 for 0.4 s, pause to 0.40, the clip runs on (no time scale reset). Clip spell_four and the
        // ikki_e_hit burst from ikki_e.lua; the burst sits at the strike centre (Lua: the sword attachment).
        // shortcut: WC3's afterimage at the landing is not drawn.
        static readonly AbilityVisual IkkiEE = new AbilityVisual
        {
            Icon = "Hud/ikki_e",
            Title = "Прыжок",
            Describe = a => DescribeIkkiEE(a, null),
            DescribeWithUnit = DescribeIkkiEE,
            Clip = "spell_four",
            Rate = 1.5f,
            Tail = Core.IkkiEE.PostCastLock,
            PlayOutRate = 1.5f,
            Shake = 8.5f,
            ShakeSeconds = 0.4f,
            Effect = "particles/main/heroes/ikki/ikki_e/ikki_e_hit.vpcf",
            EffectAhead = Core.IkkiEE.StrikeOffset,
            CastSound = "YH-E2",
            ExecuteSound = "YH-Q",
        };
        static string DescribeIkkiEE(Ability a, Unit u) => a is Core.IkkiEE ee
            ? $"Икки появляется на метке и бьёт вокруг клинка на {ee.HitRadius:0}: ловкость × {ee.DamageMultiplier:0.##}{Dmg(u, ee.DamageMultiplier)} " +
              $"и оглушение {ee.StunDuration:0.##} с. Защита врага того же LVL блокирует удар."
            : null;

        // Staging from WC3 Trig_YH_F: paused 1.5 s in the stance (Dota clip spell_channel at 1), then a camera
        // noise of 30 for 0.7 s. Effects are the user's own Unity particles (DECISIONS.md): Effect at the
        // stance end, BoostEffect while the buff lasts, BlinkEffect per blink; none exist yet.
        // shortcut: WC3's end-of-buff 0.5 s pause and cripple are a mechanic the Dota copy dropped; not staged.
        static readonly AbilityVisual IkkiF = new AbilityVisual
        {
            Icon = "Hud/ikki_f",
            Title = "Шура",
            Describe = a => DescribeIkkiF(a, null),
            DescribeWithUnit = DescribeIkkiF,
            Clip = "spell_channel",
            Rate = 1f,
            Shake = 30f,
            ShakeSeconds = 0.7f,
            ExecuteSound = "ikki_F",
            BlinkSound = "YY-EXG",
        };
        static string DescribeIkkiF(Ability a, Unit u) => a is Core.IkkiF f
            ? $"Раз за раунд. Стойка {f.CastTime:0.##} с, затем на {f.EffectiveDuration(u):0} с: +{f.EffectiveBonusAgility(u):0} ловкости, скорость {f.MoveSpeed:0}, " +
              $"LVL способностей +{f.LevelBonus}, быстрее Q, W и E. A + ЛКМ — блинк до {f.TeleportRange:0} к курсору " +
              $"раз в {f.TeleportCooldown:0} с; попадание Q сразу перезаряжает блинк."
            : null;

        // Created by ChatGPT/Codex: F-F phases keep one clip; particles are from the Dota addon.
        static readonly AbilityVisual IkkiFF = new AbilityVisual
        {
            Icon = "Hud/ikki_f2",
            Title = "Последний рывок",
            Describe = a => DescribeIkkiFF(a, null),
            DescribeWithUnit = DescribeIkkiFF,
        };
        static string DescribeIkkiFF(Ability a, Unit u) => a is Core.IkkiFF f
            ? $"Подготовка {Core.IkkiFF.WindupDuration:0.##} с с движением вперёд и защитой от ненаправленных эффектов; затем рывок на {f.Distance:0} к курсору со скоростью {f.Speed:0}. " +
              $"Каждому врагу на пути: ловкость × {f.DamageMultiplier:0.##}{Dmg(u, f.DamageMultiplier)} + {f.LostHealthPercent:0}% недостающего здоровья Икки. Расходует Шуру. " +
              $"Промах: потеря {f.MissHealthPercent:0}% текущего здоровья (минимум 1 HP) и оглушение {f.MissStunDuration:0.##} с."
            : null;

        public const string IkkiFFSwordEffect = "particles/main/heroes/ikki/ikki_f/ikki_f_pin_rays.vpcf";
        public const string IkkiFFRopeEffect = "particles/main/heroes/ikki/ikki_f/ikki_f_rope.vpcf";
        public const string IkkiComboRingsEffect = "particles/main/heroes/ikki/ikki_g/ikki_g_rings2.vpcf";
        public const string IkkiComboRedOverlayEffect = "particles/main/heroes/ikki/ikki_g/ikki_g_red_overlay.vpcf";

        static readonly AbilityVisual IkkiCombo = new AbilityVisual
        {
            Icon = "Hud/ikki_g",
            Title = "Итто Шура",
            Clip = "spell_channel",
            Rate = 1f,
            CastSound = "YH-G",
            Describe = a => a is Core.IkkiCombo g
                ? $"Требует активную Шуру (F) и обновляет её длительность. Каст {g.CastTime:0.#} с с иммунитетом к контролю и отталкиванием врагов в радиусе {g.PushRadius:0}. " +
                  $"Затем на {g.BuffDuration:0} с замедляет время для всех остальных до {g.MaxSlowPct:0}% (пропорционально потерянному HP Икки), тратит {g.HealthLossPctPerSecond:0.#}% макс. HP/с (до 1 HP) и отключает лечение. " +
                  "Попадание Q сокращает КД остальных способностей на 3 с. По окончании снимает Шуру."
                : null,
        };

        // Created by ChatGPT/Codex: T's later stages are drawn from its serialized sequence.
        static readonly AbilityVisual IkkiT = new AbilityVisual
        {
            Icon = "Hud/ikki_t",
            Title = "Тяжёлый удар",
            Clip = "spell_channel_one",
            Rate = 0.75f,
            SetControlPoints = SlashPoints(0f),
            Describe = a => DescribeIkkiT(a, null),
            DescribeWithUnit = DescribeIkkiT,
        };
        static string DescribeIkkiT(Ability a, Unit u) => a is Core.IkkiT t
            ? $"Подготовка {t.CastTime:0.##} с: враги в секторе {t.HitAngle:0}° радиусом {t.HitRadius:0} теряют {t.MoveSlowPercent:0}% скорости движения и {t.TurnSlowPercent:0}% скорости поворота на {t.SlowDuration:0.##} с. " +
              $"Затем замах {Core.IkkiT.Windup:0.##} с и удар через {Core.IkkiT.HitDelay:0.##} с: ловкость × {t.DamageMultiplier:0.##}{Dmg(u, t.DamageMultiplier)}, стан {t.StunDuration:0.##} с и фронтальная защита. " +
              $"Через секунду выжившие получают ловкость × {t.SecondDamageMultiplier:0.##}{Dmg(u, t.SecondDamageMultiplier)} и стан {t.SecondStunDuration:0.##} с. Оба удара обходят защиту. " +
              $"Вражеский каст в радиусе {t.ReactionRadius:0} мгновенно вызывает удар."
            : null;

        public const string IkkiTSwordEffect = "particles/main/heroes/ikki/ikki_t/ikki_t_slash.vpcf";
        public const string IkkiTSlashEffect = "particles/main/heroes/ikki/ikki_t/blade_slash.vpcf";
        public const string IkkiTHitEffect = "particles/main/vfx/vfx_hit_red.vpcf";

        // Created by ChatGPT/Codex: D uses the imported Dota rings.
        static readonly AbilityVisual IkkiD = new AbilityVisual
        {
            Icon = "Hud/ikki_d",
            Title = "Первый уровень",
            Describe = a => a is Core.IkkiD d
                ? $"Пассивно: первый вражеский рывок или снаряд в радиусе {d.Radius:0} замедляется на {d.SlowPercent:0}% на {d.SlowDuration:0.##} с. Все боевые способности Икки имеют базовый LVL 1; маркер E — LVL 0."
                : null,
        };
        public const string IkkiDRingEffect = "particles/main/heroes/ikki/ikki_d_passive/ikki_ring_always.vpcf";
        public const string IkkiDProcEffect = "particles/main/heroes/ikki/ikki_d_passive/ikki_ring.vpcf";

        // Created by ChatGPT/Codex: Dota book clips/icons; particles will be made by the user in Unity.
        static readonly AbilityVisual IkkiR = new AbilityVisual
        {
            Icon = "Hud/ikki_r",
            Title = "Книга",
            Describe = _ => "R открывает и закрывает книгу: Q — рывок вперёд, W — отступление с отражением, E — сближение к герою под курсором. F и T остаются доступными.",
        };
        static readonly AbilityVisual IkkiRQ = new AbilityVisual
        {
            Icon = "Hud/ikki_rq",
            Title = "Вперёд",
            DashClip = "spell_one",
            DashSound = "YH-R-Q",
            Describe = a => a is IkkiBookDash bd
                ? $"Рывок вперёд на {bd.Distance:0}. Повторный Q останавливает рывок, закрывает книгу и запускает обычный Q, сбрасывая его перезарядку."
                : null,
        };
        static readonly AbilityVisual IkkiRW = new AbilityVisual
        {
            Icon = "Hud/ikki_rw",
            Title = "Отступление",
            DashClip = "spell_ready",
            DashSound = "YH-R-W",
            Describe = a => a is IkkiBookDash bd
                ? $"Рывок назад на {bd.Distance:0} с ускорением. Удары по площади не попадают. Отражает рывки и снаряды своего LVL и ниже; равный LVL завершает отступление."
                : null,
        };
        static readonly AbilityVisual IkkiRE = new AbilityVisual
        {
            Icon = "Hud/ikki_re",
            Title = "Сближение",
            DashClip = "walk",
            DashSound = "YH-R-Q",
            Describe = a => a is IkkiBookDash bd
                ? $"Рывок к выбранному герою в радиусе {bd.CastRange:0}, без урона. Закрывает книгу, сбрасывает обычный Q и даёт невидимость на {bd.InvisibilityDuration:0.##} с."
                : null,
        };

        // Combat Boost staging from WC3 (B00A branches): Q at 1.5 with a 0.12 s pause (Trig_YH_Q); W's dash
        // end resumes at 2 with a 0.06 s pause (Trig_YH_W_Duang); E2 at 1.75 (Trig_YH_E2).
        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_q",
            Title = "Громовой рывок",
            Describe = a => DescribeZenitsuQ(a, null),
            DescribeWithUnit = DescribeZenitsuQ,
            DashSound = "Zenitsu/zenitsu_q",
            DashSoundAlt = "Zenitsu/zenitsu_q2",
        };
        static string DescribeZenitsuQ(Ability a, Unit u) => a is Core.ZenitsuQ q
            ? $"Q выбирает направление и начинает зарядку до {q.CastTime:0.##} с; повторное Q выпускает рывок досрочно. Дальность до {q.Distance:0}. " +
              $"Заряд повышает скорость {q.MinSpeed:0}–{q.MaxSpeed:0}, урон {q.MinDamageMultiplier:0.##}–{q.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, q.MinDamageMultiplier, q.MaxDamageMultiplier)}, LVL и оглушение до {q.MaxStunDuration:0.##} с. " +
              "От 1 ед. заряда ставит метки D. Полный заряд даёт чистый урон и защиту от ударов по площади."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuW = new AbilityVisual
        {
            Icon = "Hud/zenitsu_w",
            Title = "Громовой зигзаг",
            DashSound = "Zenitsu/zenitsu_w",
            Describe = a => DescribeZenitsuW(a, null),
            DescribeWithUnit = DescribeZenitsuW,
        };
        static string DescribeZenitsuW(Ability a, Unit u) => a is Core.ZenitsuW w
            ? $"Удерживайте W для прицеливания и отпустите для зарядки до {w.CastTime:0.##} с; повторное W выпускает зигзаг досрочно. " +
              $"Заряд даёт до {w.MaxJumps} прыжков, дальность {w.MinDistance:0}–{w.Distance:0}, урон {w.MinDamageMultiplier:0.##}–{w.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, w.MinDamageMultiplier, w.MaxDamageMultiplier)} " +
              $"(+{w.DamagePerJump:0.##} × ЛОВ за прыжок) и оглушение до {w.MaxStunDuration:0.##} с. От 1 ед. ставит метки D; полный заряд — чистый урон."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuE = new AbilityVisual
        {
            Icon = "Hud/zenitsu_e",
            Title = "Громовой подброс",
            Describe = a => DescribeZenitsuE(a, null),
            DescribeWithUnit = DescribeZenitsuE,
        };
        static string DescribeZenitsuE(Ability a, Unit u) => a is Core.ZenitsuE e
            ? $"Зарядка до {e.CastTime:0.##} с по направлению; повторное E выпускает рывок на {e.Distance:0}. " +
              $"Урон {e.MinDamageMultiplier:0.##}–{e.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, e.MinDamageMultiplier, e.MaxDamageMultiplier)}, стан {e.MinStunDuration:0.##}–{e.MaxStunDuration:0.##} с. " +
              $"Полный заряд тащит и подбрасывает первого врага на {Core.ZenitsuE.AirDuration:0.##} с, нанося при приземлении {e.LandingDamageMultiplier:0.##} × ЛОВ{Dmg(u, e.LandingDamageMultiplier)} чистого урона и взрывая метку D."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuR = new AbilityVisual
        {
            Icon = "Hud/zenitsu_r",
            Title = "Громовой запуск",
            DashSound = "Zenitsu/zenitsu_R",
            Describe = a => DescribeZenitsuR(a, null),
            DescribeWithUnit = DescribeZenitsuR,
        };
        static string DescribeZenitsuR(Ability a, Unit u) => a is Core.ZenitsuR r
            ? $"Зарядка до {r.CastTime:0.##} с из запаса D; повторное R выпускает рывок на {r.Distance:0}. " +
              $"Урон {r.MinDamageMultiplier:0.##}–{r.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, r.MinDamageMultiplier, r.MaxDamageMultiplier)}. " +
              $"От {r.KnockupCharge:0.##} заряда подбрасывает первого врага, заходит за спину и вторым рывком оглушает всех на пути на {r.FinalStun:0.##} с, ставя метки D. Полный заряд — чистый урон."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuT = new AbilityVisual
        {
            Icon = "Hud/zenitsu_t",
            Title = "Громовой танец",
            Describe = a => DescribeZenitsuT(a, null),
            DescribeWithUnit = DescribeZenitsuT,
        };
        static string DescribeZenitsuT(Ability a, Unit u) => a is Core.ZenitsuT t
            ? $"Выбор врага в радиусе {t.CastRange:0}, заряд до {t.CastTime:0.#} с (повторная T выпускает). " +
              $"От {t.PulseStart:0.#} заряда каждые {t.PulseInterval:0.##} с бьёт вокруг на {t.PulseDamage:0.##} × ЛОВ{Dmg(u, t.PulseDamage)}. " +
              $"Вблизи ({t.CloseRange:0}): 4–8 проходов по {t.InitialDamage:0.##} × ЛОВ{Dmg(u, t.InitialDamage)} и финал 3 × ЛОВ{Dmg(u, 3f)} от {t.ChargedTime:0.#} заряда. " +
              $"Издалека: рывок на {t.FinalRange:0} с уроном {t.MinDamageMultiplier:0.##}–{t.MaxDamageMultiplier:0.##} × ЛОВ{DmgRange(u, t.MinDamageMultiplier, t.MaxDamageMultiplier)}."
            : null;

        static readonly AbilityVisual ZenitsuD = new AbilityVisual
        {
            Icon = "Hud/zenitsu_d",
            Title = "Громовое добивание",
            Clip = "spell7",
            CastSound = "Zenitsu/zenitsu_D",
            Describe = a => DescribeZenitsuD(a, null),
            DescribeWithUnit = DescribeZenitsuD,
        };
        static string DescribeZenitsuD(Ability a, Unit u) => a is Core.ZenitsuD d
            ? $"Активно (раз за раунд): за {d.CastTime:0.##} с пополняет запас на {d.ChargeGain:0.##} заряда (макс. {d.MaxCharge:0}).\n\n" +
              $"Пассивно: попадания Q, W, E, F и финала R с зарядом от {d.MarkMinCharge:0.##} ставят метки. Через {Core.ZenitsuD.FinisherDelay:0.##} с после рывка они взрываются: " +
              $"{d.DamageMultiplier:0.##} × ЛОВ{Dmg(u, d.DamageMultiplier)} магического урона, стан {d.StunDuration:0.##} с и +{d.EffectiveMarkChargeGain(u):0.#} заряда."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuF = new AbilityVisual
        {
            Icon = "Hud/zenitsu_f",
            Title = "Божественная скорость",
            Describe = a => DescribeZenitsuF(a, null),
            DescribeWithUnit = DescribeZenitsuF,
        };
        static string DescribeZenitsuF(Ability a, Unit u) => a is Core.ZenitsuF f
            ? $"Зарядка до {f.CastTime:0.##} с (до {f.MaxCharge:0} заряда с учётом запаса D). " +
              $"Q добавляет точку маршрута (до {f.MaxSegments} отрезков по {f.RouteRange:0}), W выпускает маршрут. ПКМ отменяет и возвращает запас. " +
              $"Рывок LVL 3: скорость {f.MinSpeed:0}–{f.MaxSpeed:0}, урон до {f.DamageMultiplier:0.##} × ЛОВ{Dmg(u, f.DamageMultiplier)}, стан {f.MinStun:0.##}–{f.MaxStun:0.##} с и метки D."
            : null;

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuRouteQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_f",
            Title = "Точка маршрута",
            Describe = a => a is ZenitsuRouteOrder ro
                ? $"Q добавляет следующий отрезок до {ro.Owner.RouteRange:0}. Доступно по одному отрезку на каждую целую единицу накопленного заряда F."
                : null,
        };
        static readonly AbilityVisual ZenitsuRouteW = new AbilityVisual
        {
            Icon = "Hud/zenitsu_start",
            Title = "Выпустить маршрут",
            Describe = _ => "W завершает планирование F и запускает записанный маршрут после импульса и подготовки. Без точек рывка не будет.",
        };

        static AbilityVisual()
        {
            IkkiQ.Boosted = IkkiQ.With(v => { v.Rate = 1.5f; v.Tail = Core.IkkiQ.BoostedPostCastLock; });
            IkkiW.Boosted = IkkiW.With(v => { v.RecoveryRate = 2f; v.PlayOutRate = 2f; v.RecoveryLock = Core.IkkiW.BoostedPostCastLock; });
            IkkiEE.Boosted = IkkiEE.With(v => { v.Rate = 1.75f; v.PlayOutRate = 1.75f; });
        }

        internal static Texture2D InvisibilityIcon => IkkiE.IconTexture;
        internal static Texture2D HeavySlashIcon => IkkiT.IconTexture;
        internal static Texture2D IkkiComboIcon => IkkiCombo.IconTexture;
        internal static Texture2D SealQIcon => SealQ.IconTexture;
        internal static Texture2D SealEIcon => SealE.IconTexture;
        internal static Texture2D SealDIcon => SealD.IconTexture;
        internal static Texture2D ManaRestoreIcon => ManaRestore.IconTexture;
        internal static Texture2D KiritsuguFIcon => KiritsuguF.IconTexture;
        internal static Texture2D IlyaFIcon => IlyaF.IconTexture;

        /// <summary>DashManager:Parry's burst at the deflected dasher.</summary>
        public const string ParryEffect = "particles/main/vfx/parry/parry_ember.vpcf";

        public const string SealQPreviewEffect = "particles/main/masters/q_seal_fadein.vpcf";
        public const string SealQWEffect = "particles/main/masters/q_w_seal.vpcf";
        public const string SealEEffect = "particles/main/masters/e_seal_release.vpcf";
        public const string SealDEffect = "particles/valve/abaddon/abaddon_death_coil_explosion.vpcf";

        public const string KiritsuguDashEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_dash.vpcf";
        public const string KiritsuguBulletStartEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet_start.vpcf";
        public const string KiritsuguBulletEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_bullet.vpcf";
        public const string KiritsuguHitEffect = "particles/main/masters/kiritsugu/kiritsugu_f/kiritsugu_hit_main.vpcf";
        public const string KiritsuguMarkEffect = "particles/main/masters/kiritsugu/kiritsugu_f/phantom_assassin_mark_overhead.vpcf";

        public const string RinShotStartEffect = "particles/main/masters/rin/rin_f/rin_projectile_start.vpcf";
        public const string RinShotEffect = "particles/main/masters/rin/rin_f/rin_projectile.vpcf";
        public const string RinStoneEffect = "particles/main/masters/rin/rin_f/rin_explosion_explode_cracker_intact.vpcf";

        public const string IlyaCastEffect = "particles/main/masters/ilyasviel/ilyasviel_f/illya_buff_v2.vpcf";
        public const string IlyaCompleteEffect = "particles/units/heroes/hero_obsidian_destroyer/obsidian_destroyer_loadout.vpcf";
        public const string HeraclesAppearEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_fire_appereance.vpcf";
        public const string HeraclesRoarEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_roar.vpcf";
        public const string HeraclesChargeEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_ground_charge.vpcf";
        public const string HeraclesHitEffect = "particles/main/masters/ilyasviel/ilyasviel_q/heracles_hit.vpcf";

        public const string LenDashEffect = "particles/main/masters/len/len_f/len_dash.vpcf";
        public const string LenSweepEffect = "particles/main/masters/len/len_f/ursa_fury_sweep_right.vpcf";
        public const string LenCloneEffect = "particles/main/masters/len/len_f/len_clone.vpcf";
        public const string LenHitImpulseEffect = "particles/main/vfx/vfx_hit_impulse.vpcf";

        static readonly AbilityVisual SealQ = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_1",
            Title = "Отложенный возврат",
            DescribeWithUnit = (a, u) => a is SealDelayedTeleport q
                ? $"Через {q.Delay:0.#} с переносит героя в выбранную точку{(u?.MasterEmpowered == true ? " в любом месте карты" : $" в пределах {q.MaxDistance:0}")}. " +
                  "Любое оглушение героя во время подготовки отменяет перенос."
                : null,
        };

        static readonly AbilityVisual SealW = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_2",
            Title = "Короткий перенос",
            DescribeWithUnit = (a, u) => a is SealShortTeleport w
                ? $"Мгновенно снимает {(u?.MasterEmpowered == true ? "сильным диспелом все негативные эффекты и метки" : "оглушение и замедления")}, " +
                  $"прерывает текущее действие героя и переносит его до {w.RangeHintFor(u):0} к курсору. Разрешено в стане."
                : null,
        };

        static readonly AbilityVisual SealE = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_3",
            Title = "Всплеск восстановления",
            DescribeWithUnit = (a, u) => a is SealRecoveryBurst e
                ? $"Снимает оглушение и дебаффы{(u?.MasterEmpowered == true ? " (сильный диспел)" : "")}, исцеляет {e.MissingHealthPct * (u?.MasterEmpowered == true ? 2f : 1f):0}% " +
                  $"недостающего здоровья, даёт +{e.StatBonus * (u?.MasterEmpowered == true ? 2f : 1f):0} ко всем атрибутам на {e.StatDuration:0} с и отталкивает врагов в радиусе {e.Radius:0} со станом {e.StunDuration:0.##} с."
                : null,
        };

        static readonly AbilityVisual SealD = new AbilityVisual
        {
            Icon = "Hud/master_intervention",
            Title = "Защита печати",
            DescribeWithUnit = (a, u) => a is SealProtection d
                ? $"Дарует герою полную неуязвимость и скрывает полоску здоровья на {d.Duration * (u?.MasterEmpowered == true ? 2f : 1f):0.##} с. Разрешено в стане."
                : null,
        };

        static readonly AbilityVisual ManaRestore = new AbilityVisual
        {
            Icon = "Hud/cmd_seal_4",
            Title = "Цикл Командных Печатей",
            DescribeWithUnit = (a, _) => $"Каждые {a.Cooldown:0} с по часам героя восстанавливает 1 Командную Печать (не ускоряется режимом WTF).",
        };

        static readonly AbilityVisual KiritsuguProvision = new AbilityVisual
        {
            Icon = "Hud/kiritsugu_passive",
            Title = "Подготовка Кирицугу",
            Describe = _ => "Запас 5 Командных Печатей, восстановление 1 печати каждые 90 с.",
        };
        static readonly AbilityVisual RinProvision = new AbilityVisual
        {
            Icon = "Hud/rin_passive",
            Title = "Подготовка Рин",
            Describe = _ => "Увеличенный запас 7 Командных Печатей, восстановление 1 печати каждые 90 с.",
        };
        static readonly AbilityVisual IlyaProvision = new AbilityVisual
        {
            Icon = "Hud/iliya_passive",
            Title = "Подготовка Иллии",
            Describe = _ => "Запас 10 Командных Печатей, ускоренное восстановление каждые 45 с и снижение перезарядки общих печатей Q/W/E/D на 50%.",
        };
        static readonly AbilityVisual LenProvision = new AbilityVisual
        {
            Icon = "Hud/len_passive",
            Title = "Подготовка Лен",
            Describe = _ => "Позволяет герою отменять обычные касты (не комбо) движением или новой способностью без запуска КД (заряд Зеницу возвращается в запас). При падении здоровья Лен до 1 HP активируется «Последний сон» на 1.5 с.",
        };

        static readonly AbilityVisual KiritsuguF = new AbilityVisual
        {
            Icon = "Hud/kiritsugu_f",
            Title = "Выстрел Истока",
            ProjectileEffect = KiritsuguBulletEffect,
            ProjectileHeight = 160f,
            ProjectileVisualSpeed = 3500f,
            ProjectileStopOnDestroy = true,
            DescribeWithUnit = (a, u) => a is KiritsuguShot s
                ? u?.MasterUpgraded == true
                    ? $"Пуля LVL ∞ пробивает защиту D, снимает сильным диспелом баффы, наносит {s.IntMultiplier:0.#} × ИНТ маг. урона + {s.UpgradedMaxHealthPct:0}% макс. HP чистым уроном и на {s.UpgradedRevokeDuration:0.#} с накладывает безмолвие, истощение, −99% скорости и блок печатей. При клике рядом с видимым вражеским мастером — засада за спину на 100% его HP."
                    : $"Кирицугу появляется позади героя и выпускает пулю LVL ∞ на {KiritsuguShot.BulletDistance:0}: сильный диспел баффов, {s.IntMultiplier:0.#} × ИНТ маг. урона, оглушение {s.StunDuration:0.#} с и на {s.RevokeDuration:0.#} с безмолвие, истощение и блок печатей."
                : null,
        };

        static readonly AbilityVisual RinF = new AbilityVisual
        {
            Icon = "Hud/rin_f",
            Title = "Шквал Гандра",
            ProjectileEffect = RinShotEffect,
            ProjectileHeight = 160f,
            ProjectileVisualSpeed = 2500f,
            ProjectileStopOnDestroy = true,
            DescribeWithUnit = (a, u) => a is RinBarrage r
                ? $"Рин отпрыгивает назад и выпускает 4 изогнутых выстрела LVL {(u?.MasterUpgraded == true ? r.UpgradedCombatLevel : r.CombatLevel)} по {r.IntMultiplier:0.#} × ИНТ маг. урона с отталкиванием." +
                  (u?.MasterUpgraded == true
                      ? $" При клике ближе {r.StonesRange:0} от героя за {r.StonesCastTime:0.##} с бросает веер из {r.StonesCount} самоцветов LVL 1 по {r.StonesIntMultiplier:0.#} × ИНТ маг. урона."
                      : "")
                : null,
        };

        static readonly AbilityVisual IlyaF = new AbilityVisual
        {
            Icon = "Hud/iliya_f",
            Title = "Благословение Иллии",
            DescribeWithUnit = (a, u) => a is IlyasvielBlessing b
                ? $"Каст {b.CastTime:0.#} с (доступно даже когда герой оглушён). На {IlyasvielBlessing.BuffDuration:0} с даёт герою LVL +1 (до 5), " +
                  $"+{(u?.MasterUpgraded == true ? b.UpgradedBonusDamagePct : b.BonusDamagePct):0}% урона и +{(u?.MasterUpgraded == true ? b.UpgradedGainPct : b.GainPct):0}% прироста заряда." +
                  (u?.MasterUpgraded == true ? " Мгновенно снимает с героя оглушение и дебаффы сильным диспелом." : "")
                : null,
        };

        static readonly AbilityVisual IlyaUpgradedQ = new AbilityVisual
        {
            Icon = "Hud/iliya_q",
            Title = "Натиск Геракла",
            DescribeWithUnit = (a, _) => a is HeraclesCharge h
                ? $"Призывает неуязвимого Геракла (1 печать, КД {h.Cooldown:0} с): {h.PulseCount} импульсов рёва по {h.PulseStrMultiplier:0.#} × СИЛ в радиусе {h.PulseRadius:0}, " +
                  $"затем рывок LVL {h.CombatLevel} до {h.MaxDistance:0} с захватом первого врага и сокрушающий удар в радиусе {h.AoeRadius:0} на {h.StrMultiplier:0.#} × СИЛ " +
                  $"(+{h.GrabBonusStrMultiplier:0.#} × СИЛ захваченному и стан {h.GrabStunDuration:0.#} с при захвате)."
                : null,
        };

        static readonly AbilityVisual LenF = new AbilityVisual
        {
            Icon = "Hud/len_f",
            Title = "Сон Лен",
            DescribeWithUnit = (a, u) => a is LenDream d
                ? $"Призывает невидимую кошку Лен на {(u?.MasterUpgraded == true ? d.UpgradedManifestDuration : d.ManifestDuration):0} с. " +
                  $"Приказ атаки (A + ЛКМ) запускает рывок LVL 1 на {d.DashDistance:0} ({d.DashAgiMultiplier:0.#} × ЛОВ и стан {d.DashStunDuration:0.#} с)." +
                  (u?.MasterUpgraded == true
                      ? $" При попадании продолжает рывком LVL {d.SecondDashCombatLevel} с 3 клонами-ловушками по {d.CloneAgiMultiplier:0.#} × ЛОВ и подбросом; повторная F меняет героя и кошку местами."
                      : "")
                : null,
        };

        static readonly AbilityVisual LenCatDashVis = new AbilityVisual
        {
            Icon = "Hud/len_f2",
            Title = "Кошачий бросок",
            ProjectileEffect = LenCloneEffect,
            ProjectileHeight = 0f,
            ProjectileVisualSpeed = 100f,
            ProjectileStopOnDestroy = true,
            Describe = _ => "Стремительный прыжок кошки Лен к точке атаки.",
        };

        static readonly AbilityVisual LenSwapVis = new AbilityVisual
        {
            Icon = "Hud/len_f2",
            Title = "Подмена Лен",
            DescribeWithUnit = (a, _) => a is LenSwap s
                ? $"Оставляет на месте героя приманку на {s.DecoyDuration:0.#} с (продолжающую анимацию каста или бег), переносит героя к кошке с невидимостью на {s.InvisibilityDuration:0.#} с. Если приманка выжила, на её месте проявляется Лен в «Последнем сне»."
                : null,
        };

        // Created by ChatGPT/Codex: combo staging follows the serialized launch/flight stages in UnitViews.
        static readonly AbilityVisual ZenitsuCombo = new AbilityVisual
        {
            Icon = "Hud/zenitsu_g",
            Title = "Громовое комбо",
            Clip = "spell9",
            Describe = a => a is Core.ZenitsuCombo g
                ? $"Зарядка {g.CastTime:0.#} с с защитой от контроля, затем взрыв, неуязвимость и полёт на {g.FlightDuration:0} с. " +
                  $"Q — рывок через всю арену за {g.DashCost:0} заряда; колесо мыши поворачивает линию. Бонус от меток D продлевает полёт."
                : null,
        };
        static readonly AbilityVisual ZenitsuComboQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_start",
            Title = "Громовая линия",
            Describe = a => DescribeZenitsuComboQ(a, null),
            DescribeWithUnit = DescribeZenitsuComboQ,
        };
        static string DescribeZenitsuComboQ(Ability a, Unit u) => a is ZenitsuComboDash q
            ? $"Рывок от края до края арены за {q.Duration:0.##} с: ловкость × {q.DamageMultiplier:0.#}{Dmg(u, q.DamageMultiplier)} чистого урона, стан {q.StunDuration:0.#} с и метки D. " +
              "Направьте линию курсором, поверните колесом мыши и нажмите Q."
            : null;

        public static AbilityVisual For(Ability ability, bool boosted = false)
        {
            var visual = ability switch
            {
                LinearDash _ => ProtoDash,
                // Created by ChatGPT/Codex.
                Core.ZenitsuCombo _ => ZenitsuCombo,
                ZenitsuComboDash _ => ZenitsuComboQ,
                Core.IkkiQ _ => IkkiQ,
                // Created by ChatGPT/Codex.
                Core.ZenitsuQ _ => ZenitsuQ,
                // Created by ChatGPT/Codex.
                Core.ZenitsuW _ => ZenitsuW,
                // Created by ChatGPT/Codex.
                Core.ZenitsuE _ => ZenitsuE,
                // Created by ChatGPT/Codex.
                Core.ZenitsuR _ => ZenitsuR,
                // Created by ChatGPT/Codex.
                Core.ZenitsuT _ => ZenitsuT,
                // Created by ChatGPT/Codex.
                Core.ZenitsuF _ => ZenitsuF,
                ZenitsuRouteOrder route => route.IsRelease ? ZenitsuRouteW : ZenitsuRouteQ,
                // Created by ChatGPT/Codex.
                Core.ZenitsuD _ => ZenitsuD,
                Core.IkkiW _ => IkkiW,
                Core.IkkiE _ => IkkiE,
                Core.IkkiEE _ => IkkiEE,
                Core.IkkiF _ => IkkiF,
                // Created by ChatGPT/Codex.
                Core.IkkiFF _ => IkkiFF,
                Core.IkkiCombo _ => IkkiCombo,
                Core.IkkiD _ => IkkiD,
                Core.IkkiT _ => IkkiT,
                Core.IkkiR _ => IkkiR,
                IkkiBookDash b => b.Name == IkkiBookDash.Q ? IkkiRQ : b.Name == IkkiBookDash.W ? IkkiRW : IkkiRE,
                SealDelayedTeleport _ => SealQ,
                SealShortTeleport _ => SealW,
                SealRecoveryBurst _ => SealE,
                SealProtection _ => SealD,
                ManaRestoreAbility _ => ManaRestore,
                MasterProvisionPassive p => p.MasterType switch
                {
                    Loadouts.Rin => RinProvision,
                    Loadouts.Ilyasviel => IlyaProvision,
                    Loadouts.Len => LenProvision,
                    _ => KiritsuguProvision,
                },
                KiritsuguShot _ => KiritsuguF,
                RinBarrage _ => RinF,
                IlyasvielBlessing _ => IlyaF,
                HeraclesCharge _ => IlyaUpgradedQ,
                LenDream _ => LenF,
                LenCatDash _ => LenCatDashVis,
                LenSwap _ => LenSwapVis,
                _ => null,
            };
            return boosted && visual?.Boosted != null ? visual.Boosted : visual;
        }

        /// <summary>The look of the ability a slot casts now (E's slot shows the recast while the marker flies).</summary>
        public static AbilityVisual ForSlot(Simulation world, Unit unit, int index, out Ability shown)
        {
            shown = world.ActiveForm(unit, index);
            return For(shown);
        }

        /// <summary>The Combat Boost look of a unit (its F's visual), or null.</summary>
        public static AbilityVisual BoostOf(Unit unit)
        {
            foreach (var a in unit.Abilities) if (a is Core.IkkiF) return IkkiF;
            return null;
        }
    }

    /// <summary>A hero's HUD look and precacheable effects by loadout.</summary>
    public sealed class HeroVisual
    {
        public string Name;
        public string ShortName;
        public string Portrait;
        public string TopBanner;
        public string[] Effects = System.Array.Empty<string>();

        Texture2D cachedPortrait, cachedTopBanner;
        bool portraitLoaded, topBannerLoaded;

        public Texture2D PortraitTexture
        {
            get
            {
                if (!portraitLoaded)
                {
                    portraitLoaded = true;
                    if (!string.IsNullOrEmpty(Portrait)) cachedPortrait = Resources.Load<Texture2D>(Portrait);
                }
                return cachedPortrait;
            }
        }

        public Texture2D TopBannerTexture
        {
            get
            {
                if (!topBannerLoaded)
                {
                    topBannerLoaded = true;
                    if (!string.IsNullOrEmpty(TopBanner)) cachedTopBanner = Resources.Load<Texture2D>(TopBanner);
                }
                return cachedTopBanner;
            }
        }

        static readonly HeroVisual Ikki = new HeroVisual
        {
            Name = "КУРОГАНЭ ИККИ",
            ShortName = "ИККИ",
            Portrait = "Hud/ikki_portrait",
            TopBanner = "Hud/ikki_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                "particles/main/heroes/ikki/ikki_q/ikki_slash.vpcf",
                "particles/main/heroes/ikki/ikki_w/ikki_w_maybe.vpcf",
                "particles/main/heroes/ikki/ikki_w/ikki_w_hit.vpcf",
                "particles/main/heroes/ikki/ikki_e/ikki_e_main.vpcf",
                "particles/main/heroes/ikki/ikki_e/ikki_e_hit.vpcf",
                AbilityVisual.IkkiFFSwordEffect,
                AbilityVisual.IkkiFFRopeEffect,
                AbilityVisual.IkkiTSwordEffect,
                AbilityVisual.IkkiTSlashEffect,
                AbilityVisual.IkkiTHitEffect,
                AbilityVisual.IkkiDRingEffect,
                AbilityVisual.IkkiDProcEffect,
                AbilityVisual.IkkiComboRingsEffect,
                AbilityVisual.IkkiComboRedOverlayEffect,
            },
        };
        // Created by ChatGPT/Codex.
        static readonly HeroVisual Zenitsu = new HeroVisual
        {
            Name = "АГАЦУМА ЗЕНИЦУ",
            ShortName = "ЗЕНИЦУ",
            Portrait = "Hud/zenitsu_portrait",
            TopBanner = "Hud/zenitsu_top",
            Effects = new[]
            {
                AbilityVisual.ParryEffect,
                "particles/main/heroes/zenitsu/zenitsu_d/zen_breath.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_d/zenitsu_burst_futurework.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_e/kez_katana_impale.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_dash/zen_lighting_impale_strike.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_e/zen_e_dust.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_dash/zen_aftershock_crack.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_range.vpcf",
                "particles/main/vfx/warning/zenitsu_f.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_precast_a.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_strike.vpcf",
                "particles/main/vfx/vfx_hit_impulse.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_r/earthshaker_arcana_aftershock_v2.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_shared/4261000_seal.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_g/zenitsu_g_release.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_g/zen_blinkv2.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_g/zenitsu_lighting_strike.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_shared/zenitsu_charge.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_dash/stormspirit_orchid_ball_lightning_big.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_r/zen_dash_lightning.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_f/stormspirit_orchid_ball_lightning_withtrails.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_dash/stormspirit_orchid_ball_lightning.vpcf",
                "particles/main/heroes/zenitsu/zenitsu_shared/stormspirit_orchid_ball_lightning_simple.vpcf",
            },
        };
        static readonly HeroVisual Kiritsugu = new HeroVisual
        {
            Name = "ЭМИЯ КИРИЦУГУ",
            ShortName = "КИРИЦУГУ",
            Portrait = "Hud/kiritsugu_portrait",
            Effects = new[]
            {
                AbilityVisual.SealQPreviewEffect,
                AbilityVisual.SealQWEffect,
                AbilityVisual.SealEEffect,
                AbilityVisual.SealDEffect,
                AbilityVisual.KiritsuguDashEffect,
                AbilityVisual.KiritsuguBulletStartEffect,
                AbilityVisual.KiritsuguBulletEffect,
                AbilityVisual.KiritsuguHitEffect,
                AbilityVisual.KiritsuguMarkEffect,
            },
        };
        static readonly HeroVisual Rin = new HeroVisual
        {
            Name = "ТОСАКА РИН",
            ShortName = "РИН",
            Portrait = "Hud/rin_portrait",
            Effects = new[]
            {
                AbilityVisual.SealQPreviewEffect,
                AbilityVisual.SealQWEffect,
                AbilityVisual.SealEEffect,
                AbilityVisual.SealDEffect,
                AbilityVisual.RinShotStartEffect,
                AbilityVisual.RinShotEffect,
                AbilityVisual.RinStoneEffect,
                "particles/items2_fx/refresher.vpcf",
            },
        };
        static readonly HeroVisual Ilyasviel = new HeroVisual
        {
            Name = "ИЛЛИЯСФИЛЬ",
            ShortName = "ИЛЛИЯ",
            Portrait = "Hud/ilyasviel_portrait",
            Effects = new[]
            {
                AbilityVisual.SealQPreviewEffect,
                AbilityVisual.SealQWEffect,
                AbilityVisual.SealEEffect,
                AbilityVisual.SealDEffect,
                AbilityVisual.IlyaCastEffect,
                AbilityVisual.IlyaCompleteEffect,
                AbilityVisual.HeraclesAppearEffect,
                AbilityVisual.HeraclesRoarEffect,
                AbilityVisual.HeraclesChargeEffect,
                AbilityVisual.HeraclesHitEffect,
            },
        };
        static readonly HeroVisual Len = new HeroVisual
        {
            Name = "ЛЕН",
            ShortName = "ЛЕН",
            Portrait = "Hud/len_portrait",
            Effects = new[]
            {
                AbilityVisual.SealQPreviewEffect,
                AbilityVisual.SealQWEffect,
                AbilityVisual.SealEEffect,
                AbilityVisual.SealDEffect,
                AbilityVisual.LenDashEffect,
                AbilityVisual.LenSweepEffect,
                AbilityVisual.LenCloneEffect,
                AbilityVisual.LenHitImpulseEffect,
            },
        };
        static readonly HeroVisual Unknown = new HeroVisual { Name = "ГЕРОЙ", ShortName = "ГЕРОЙ" };

        // Created by ChatGPT/Codex.
        public static HeroVisual For(string loadout) => loadout switch
        {
            Loadouts.Ikki => Ikki,
            Loadouts.Zenitsu => Zenitsu,
            Loadouts.Kiritsugu => Kiritsugu,
            Loadouts.Rin => Rin,
            Loadouts.Ilyasviel => Ilyasviel,
            Loadouts.Len => Len,
            _ => Unknown,
        };
    }

    // Created by ChatGPT/Codex: HUD icons, titles and tooltips for items and Holy Grail boons.
    public static class ItemVisual
    {
        static readonly Dictionary<string, Texture2D> iconCache = new Dictionary<string, Texture2D>();

        static Texture2D LoadIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (!iconCache.TryGetValue(path, out var tex))
            {
                tex = Resources.Load<Texture2D>(path);
                iconCache[path] = tex;
            }
            return tex;
        }

        public static Texture2D RelicTokenIcon => LoadIcon("Hud/item_hero_relic");

        public static Texture2D IconOf(ItemId id) => id switch
        {
            ItemId.IkkiRelic => LoadIcon("Hud/item_ikki_relic"),
            ItemId.ZenitsuRelic => LoadIcon("Hud/item_zenitsu_relic"),
            ItemId.ZelretchSword => LoadIcon("Hud/item_zelretch_sword"),
            ItemId.HolyGrailAntiStun => LoadIcon("Hud/item_holy_grail_anti_stun") ?? LoadIcon("Hud/grail_anti_magic"),
            _ => null,
        };

        public static string TitleOf(ItemId id) => id switch
        {
            ItemId.IkkiRelic => "Реликвия Икки",
            ItemId.ZenitsuRelic => "Реликвия Зеницу",
            ItemId.ZelretchSword => "Меч Зельретча",
            ItemId.HolyGrailAntiStun => "Осколок анти-магии",
            _ => "Предмет",
        };

        public static string DescribeItem(ItemId id, Simulation world, Unit hero)
        {
            switch (id)
            {
                case ItemId.IkkiRelic:
                    return $"Открывает комбо Итто Шура (G) и Последний рывок (F-F). Шура (F) длится {ItemCatalog.IkkiRelicDuration:0} с и даёт +{ItemCatalog.IkkiRelicBonusAgility:0} ловкости. Не передаётся.";
                case ItemId.ZenitsuRelic:
                    return $"Открывает Божественную скорость (F) и комбо Восхождение грома (G). Срабатывание метки D даёт {ItemCatalog.ZenitsuRelicMarkChargeGain:0.#} заряда (или заряда полёта в комбо). Не передаётся.";
                case ItemId.ZelretchSword:
                {
                    bool upg = world?.GetMaster(hero)?.MasterUpgraded == true;
                    return upg
                        ? $"Улучшенная Рин: сбрасывает КД всех способностей и предметов (включая комбо) и восстанавливает умения «раз за раунд». Свой КД равен сумме сброшенных КД (или {ItemCatalog.ZelretchEmptyCooldown:0} с, если КД не было)."
                        : $"Сбрасывает КД всех способностей и предметов героя, кроме комбо и самого меча. Перезарядка {ItemCatalog.ZelretchCooldown:0} с.";
                }
                case ItemId.HolyGrailAntiStun:
                    return $"Активно: защищает героя от новых оглушений на {ItemCatalog.AntiStunDuration:0} с (КД {ItemCatalog.AntiStunCooldown:0} с). Не снимает уже наложенный стан. Последний заряд удаляет предмет.";
                default:
                    return "";
            }
        }

        public static Texture2D GrailBoonIcon(int boon) => boon switch
        {
            RoundState.BoonStats => LoadIcon("Hud/grail_avarice"),
            RoundState.BoonAntiStun => LoadIcon("Hud/grail_anti_magic"),
            RoundState.BoonEmpoweredSeals => LoadIcon("Hud/grail_replenishment"),
            RoundState.BoonMasterUpgrade => LoadIcon("Hud/grail_prosperity"),
            _ => null,
        };

        public static string GrailBoonTitle(int boon) => boon switch
        {
            RoundState.BoonStats => "Осколок алчности",
            RoundState.BoonAntiStun => "Осколок анти-магии",
            RoundState.BoonEmpoweredSeals => "Осколок наполнения",
            RoundState.BoonMasterUpgrade => "Осколок процветания",
            _ => "Дар Грааля",
        };

        public static string GrailBoonDescription(int boon) => boon switch
        {
            RoundState.BoonStats => $"1 осколок: навсегда +{RoundState.GrailStatBonus:0} ко всем атрибутам героя (Сила, Ловкость, Интеллект).",
            RoundState.BoonAntiStun => $"1 осколок: предмет на {ItemCatalog.AntiStunCharges} заряда. Активация защищает от новых оглушений на {ItemCatalog.AntiStunDuration:0} с (КД {ItemCatalog.AntiStunCooldown:0} с).",
            RoundState.BoonEmpoweredSeals => "1 осколок: усиливает Командные Печати (стоимость −1, Q без лимита дальности, W вдвое дальше, E вдвое сильнее, D длится 1 с, сильный диспел).",
            RoundState.BoonMasterUpgrade => "1 осколок: открывает улучшение вашего Мастера.",
            _ => "",
        };
    }
}
