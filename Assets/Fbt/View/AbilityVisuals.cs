using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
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
            change(v);
            return v;
        }

        const string Slash = "particles/main/heroes/ikki/ikki_q/ikki_slash.vpcf";

        // ikki_q.lua PlaySlashParticle: CP2 = (facing angle in degrees, 0, variant); W uses variant 0.1.
        static System.Action<VfxPlayer.Effect, Unit> SlashPoints(float variant) => (effect, caster) =>
        {
            float angle = Mathf.Atan2(caster.Facing.Y, caster.Facing.X) * Mathf.Rad2Deg;
            VfxPlayer.SetControlPointValue(effect, 2, new Vector3((angle % 360f + 360f) % 360f, 0f, variant));
        };

        // Staging from WC3 Trig_YH_Q: attack 2 at 1.25 from the cast, held through the 0.14 s pause, then
        // at rate 1 until an order (SetUnitTimeScale 1 at unpause); camera shake 10.5 for 0.3 s; ikki_slash.
        static readonly AbilityVisual IkkiQ = new AbilityVisual
        {
            Icon = "Hud/ikki_q",
            Title = "Удар",
            Describe = a => a is Core.IkkiQ q
                ? $"Удар перед Икки на {q.HitRadius:0}: ловкость × {q.DamageMultiplier:0.##} урона, оглушение {q.StunDuration:0.##} с " +
                  $"и отталкивание. Направление — по взгляду героя."
                : null,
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
            Describe = a => a is Core.IkkiW w
                ? $"Защитная стойка {w.CastTime:0.##} с, затем рывок на {w.DashDistance:0} вперёд: ловкость × {w.DamageMultiplier:0.##} " +
                  $"и оглушение {w.StunDuration:0.##} с. Парирование в стойке разворачивает рывок на атакующего, LVL +1."
                : null,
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
            Describe = a => a is Core.IkkiEE ee
                ? $"Икки появляется на метке и бьёт вокруг клинка на {ee.HitRadius:0}: ловкость × {ee.DamageMultiplier:0.##} " +
                  $"и оглушение {ee.StunDuration:0.##} с. Защита врага того же LVL блокирует удар."
                : null,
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

        // Staging from WC3 Trig_YH_F: paused 1.5 s in the stance (Dota clip spell_channel at 1), then a camera
        // noise of 30 for 0.7 s. Effects are the user's own Unity particles (DECISIONS.md): Effect at the
        // stance end, BoostEffect while the buff lasts, BlinkEffect per blink; none exist yet.
        // shortcut: WC3's end-of-buff 0.5 s pause and cripple are a mechanic the Dota copy dropped; not staged.
        static readonly AbilityVisual IkkiF = new AbilityVisual
        {
            Icon = "Hud/ikki_f",
            Title = "Шура",
            Describe = a => a is Core.IkkiF f
                ? $"Стойка {f.CastTime:0.##} с, затем на {f.Duration:0} с: +{f.BonusAgility:0} ловкости, скорость {f.MoveSpeed:0}, " +
                  $"LVL способностей +{f.LevelBonus}, быстрее Q, W и E. A + ЛКМ — блинк до {f.TeleportRange:0} к курсору " +
                  $"раз в {f.TeleportCooldown:0} с; попадание Q сразу перезаряжает блинк."
                : null,
            Clip = "spell_channel",
            Rate = 1f,
            Shake = 30f,
            ShakeSeconds = 0.7f,
            ExecuteSound = "ikki_F",
            BlinkSound = "YY-EXG",
        };

        // Created by ChatGPT/Codex: F-F phases keep one clip; particles are from the Dota addon.
        static readonly AbilityVisual IkkiFF = new AbilityVisual
        {
            Icon = "Hud/ikki_f2", Title = "Последний рывок",
            Describe = a => a is Core.IkkiFF f
                ? $"Подготовка {Core.IkkiFF.WindupDuration:0.##} с с движением вперёд и защитой от ненаправленных эффектов; затем рывок на {f.Distance:0} к курсору со скоростью {f.Speed:0}. " +
                  $"Каждому врагу на пути: ловкость × {f.DamageMultiplier:0.##} + {f.LostHealthPercent:0}% недостающего здоровья Икки. LVL {f.CombatLevel}. Расходует F. " +
                  $"Промах: потеря {f.MissHealthPercent:0}% текущего здоровья (минимум 1 HP) и оглушение {f.MissStunDuration:0.##} с."
                : null,
        };
        public const string IkkiFFSwordEffect = "particles/main/heroes/ikki/ikki_f/ikki_f_pin_rays.vpcf";
        public const string IkkiFFRopeEffect = "particles/main/heroes/ikki/ikki_f/ikki_f_rope.vpcf";

        // Created by ChatGPT/Codex: T's later stages are drawn from its serialized sequence.
        static readonly AbilityVisual IkkiT = new AbilityVisual
        {
            Icon = "Hud/ikki_t", Title = "Тяжёлый удар", Clip = "spell_channel_one", Rate = 0.75f,
            SetControlPoints = SlashPoints(0f),
            Describe = a => a is Core.IkkiT t
                ? $"Подготовка {t.CastTime:0.##} с: враги в секторе {t.HitAngle:0}° радиусом {t.HitRadius:0} теряют {t.MoveSlowPercent:0}% скорости движения и {t.TurnSlowPercent:0}% скорости поворота на {t.SlowDuration:0.##} с. " +
                  $"Затем замах {Core.IkkiT.Windup:0.##} с и удар через {Core.IkkiT.HitDelay:0.##} с: ловкость × {t.DamageMultiplier:0.##}, стан {t.StunDuration:0.##} с и фронтальная защита. " +
                  $"Через секунду выжившие получают ловкость × {t.SecondDamageMultiplier:0.##} и стан {t.SecondStunDuration:0.##} с, даже вдали от Икки. Оба удара обходят защиту. " +
                  $"Вражеский каст в радиусе {t.ReactionRadius:0} во время подготовки или замаха немедленно вызывает удар. Восстановление {Core.IkkiT.Recovery:0.##} с. Под F замах {Core.IkkiT.BoostedWindup:0.##} с, восстановление {Core.IkkiT.BoostedRecovery:0.##} с."
                : null,
        };
        public const string IkkiTSwordEffect = "particles/main/heroes/ikki/ikki_t/ikki_t_slash.vpcf";
        public const string IkkiTSlashEffect = "particles/main/heroes/ikki/ikki_t/blade_slash.vpcf";
        public const string IkkiTHitEffect = "particles/main/vfx/vfx_hit_red.vpcf";

        // Created by ChatGPT/Codex: D uses the imported Dota rings.
        static readonly AbilityVisual IkkiD = new AbilityVisual
        {
            Icon = "Hud/ikki_d", Title = "Первый уровень",
            Describe = a => a is Core.IkkiD d
                ? $"Пассивно: первый вражеский рывок или снаряд в радиусе {d.Radius:0} замедляется на {d.SlowPercent:0}% на {d.SlowDuration:0.##} с. Другие действия врага не замедляются. Все боевые способности Икки имеют базовый LVL 1; маркер E — LVL 0."
                : null,
        };
        public const string IkkiDRingEffect = "particles/main/heroes/ikki/ikki_d_passive/ikki_ring_always.vpcf";
        public const string IkkiDProcEffect = "particles/main/heroes/ikki/ikki_d_passive/ikki_ring.vpcf";

        // Created by ChatGPT/Codex: Dota book clips/icons; particles will be made by the user in Unity.
        static readonly AbilityVisual IkkiR = new AbilityVisual
        {
            Icon = "Hud/ikki_r", Title = "Книга",
            Describe = _ => "R открывает и закрывает книгу: Q — рывок вперёд, W — назад, E — к союзнику или врагу под курсором. F остаётся доступной.",
        };
        static readonly AbilityVisual IkkiRQ = new AbilityVisual
        {
            Icon = "Hud/ikki_rq", Title = "Вперёд", DashClip = "spell_one",
            DashSound = "YH-R-Q",
            Describe = a => $"Рывок вперёд на {((IkkiBookDash)a).Distance:0}. Повторный Q останавливает рывок, закрывает книгу и запускает обычный Q, сбрасывая его перезарядку.",
        };
        static readonly AbilityVisual IkkiRW = new AbilityVisual
        {
            Icon = "Hud/ikki_rw", Title = "Отступление", DashClip = "spell_ready",
            DashSound = "YH-R-W",
            Describe = a => $"Рывок назад на {((IkkiBookDash)a).Distance:0} с ускорением. Удары по площади не попадают. Отражает рывки своего LVL и ниже; равный LVL завершает отступление. Новый приказ прерывает его, R — переключает книгу.",
        };
        static readonly AbilityVisual IkkiRE = new AbilityVisual
        {
            Icon = "Hud/ikki_re", Title = "Сближение", DashClip = "walk",
            DashSound = "YH-R-Q",
            Describe = a => $"Рывок к выбранному герою в радиусе {((IkkiBookDash)a).CastRange:0}, без урона. Закрывает книгу, сбрасывает обычный Q и даёт невидимость на {((IkkiBookDash)a).InvisibilityDuration:0.##} с.",
        };

        // Combat Boost staging from WC3 (B00A branches): Q at 1.5 with a 0.12 s pause (Trig_YH_Q); W's dash
        // end resumes at 2 with a 0.06 s pause (Trig_YH_W_Duang); E2 at 1.75 (Trig_YH_E2).
        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_q",
            Title = "Громовой рывок",
            Describe = a => a is Core.ZenitsuQ q
                ? $"Q выбирает направление и начинает зарядку. Повторное Q выпускает рывок досрочно, " +
                  $"через {q.CastTime:0.##} с он запускается автоматически. Дальность до {q.Distance:0}. " +
                  $"Заряд увеличивает скорость {q.MinSpeed:0}–{q.MaxSpeed:0}, урон ({q.MinDamageMultiplier:0.##}–{q.MaxDamageMultiplier:0.##} × ловкость), LVL и оглушение до {q.MaxStunDuration:0.##} с. " +
                  "От 1 единицы заряда попадания ставят метки D. Полный заряд даёт чистый урон и защиту от ненаправленных ударов; атаки LVL3 и выше могут столкнуться с рывком."
                : null,
            DashSound = "Zenitsu/zenitsu_q",
            DashSoundAlt = "Zenitsu/zenitsu_q2",
        };

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuW = new AbilityVisual
        {
            Icon = "Hud/zenitsu_w",
            Title = "Громовой зигзаг",
            DashSound = "Zenitsu/zenitsu_w",
            Describe = a => a is Core.ZenitsuW w
                ? $"Удерживай W для прицеливания. Отпусти W, чтобы зафиксировать точку и начать зарядку до {w.CastTime:0.##} с. " +
                  "Повторное нажатие выпускает рывок досрочно. " +
                  $"Заряд даёт до {w.MaxJumps} прыжков, повышает скорость, LVL, урон и оглушение до {w.MaxStunDuration:0.##} с. " +
                  $"Дальность при полном заряде {w.MinDistance:0}–{w.Distance:0}. " +
                  $"Урон {w.MinDamageMultiplier:0.##}–{w.MaxDamageMultiplier:0.##} × ловкость, плюс {w.DamagePerJump:0.##} × ловкость за каждый пройденный прыжок. " +
                  "От 1 единицы заряда попадания ставят метки D. Полный заряд даёт чистый урон и защиту от ненаправленных ударов."
                : null,
        };

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuE = new AbilityVisual
        {
            Icon = "Hud/zenitsu_e",
            Title = "Громовой подброс",
            Describe = a => a is Core.ZenitsuE e
                ? $"E фиксирует направление и заряжается до {e.CastTime:0.##} с. Повторное E выпускает рывок досрочно. " +
                  $"Дальность до {e.Distance:0}, скорость {e.MinSpeed:0}–{e.MaxSpeed:0}. " +
                  $"Урон {e.MinDamageMultiplier:0.##}–{e.MaxDamageMultiplier:0.##} × ловкость, оглушение {e.MinStunDuration:0.##}–{e.MaxStunDuration:0.##} с. " +
                  $"Полный заряд поражает и тащит первого врага, затем подбрасывает обоих на {Core.ZenitsuE.AirDuration:0.##} с. " +
                  $"При приземлении враг получает ещё {e.LandingDamageMultiplier:0.##} × ловкость чистого урона и взрыв метки D. " +
                  "Неполный заряд бьёт всех на пути магическим уроном. Стан Зеницу в воздухе отменяет урон приземления и взрыв метки."
                : null,
        };

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuR = new AbilityVisual
        {
            Icon = "Hud/zenitsu_r", Title = "Громовой запуск",
            DashSound = "Zenitsu/zenitsu_R",
            Describe = a => a is Core.ZenitsuR r
                ? $"R фиксирует направление и заряжается до {r.CastTime:0.##} с, используя запас D. Повторное R выпускает рывок досрочно. " +
                  $"Дальность {r.Distance:0}, урон {r.MinDamageMultiplier:0.##}–{r.MaxDamageMultiplier:0.##} × ловкость. " +
                  $"От {r.KnockupCharge:0.##} заряда первый враг подлетает на {r.AirHeight:0}; Зеницу останавливается в {r.StopDistance:0} за ним, обходит круг и после подготовки бьёт снова. " +
                  $"Скорость серии {r.KnockupMinSpeed:0}–{r.KnockupMaxSpeed:0}. Второй рывок поражает всех на пути, оглушает на {r.FinalStun:0.##} с и ставит метки D. " +
                  "От половины заряда модель скрыта во время рывков и действует защита от ненаправленных ударов. Полный заряд даёт чистый урон. Стан или смерть Зеницу прерывают серию."
                : null,
        };

        // Created by ChatGPT/Codex.
        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuT = new AbilityVisual
        {
            Icon = "Hud/zenitsu_t", Title = "Громовой танец",
            Describe = a => a is Core.ZenitsuT t
                ? $"Выбери врага в радиусе {t.CastRange:0}. Заряд до {t.CastTime:0.#}, повторная T выпускает его. " +
                  $"От {t.PulseStart:0.#} заряда каждые {t.PulseInterval:0.##} с: {t.PulseDamage:0.##} × ЛОВ и оглушение {t.PulseStun:0.#} с в радиусе {t.PulseRadius:0}. " +
                  $"До {t.CloseRange:0}: 4–8 проходов по {t.InitialDamage:0.##} × ЛОВ, от {t.ChargedTime:0.#} — подготовка и финальный рывок с уроном 3 × ЛОВ. " +
                  $"Дальше: безопасный зигзаг при необходимости, затем рывок на {t.FinalRange:0} с уроном {t.MinDamageMultiplier:0.##}–{t.MaxDamageMultiplier:0.##} × ЛОВ. " +
                  "Неполный заряд наносит магический урон, полный — чистый. Финальные попадания ставят метки D."
                : null,
        };

        static readonly AbilityVisual ZenitsuD = new AbilityVisual
        {
            Icon = "Hud/zenitsu_d",
            Title = "Громовое добивание",
            Clip = "spell7",
            CastSound = "Zenitsu/zenitsu_D",
            Describe = a => a is Core.ZenitsuD d
                ? $"За {d.CastTime:0.##} с добавляет {d.ChargeGain:0.##} заряда в запас до {d.MaxCharge:0}. Один раз за матч. Q, W, E и F начинают зарядку из запаса.\n\n" +
                  $"Пассивно: попадания Q, W, E и финала R с зарядом от {d.MarkMinCharge:0.##} ставят метки. Через {Core.ZenitsuD.FinisherDelay:0.##} с после завершения рывка (у полного E — при приземлении) они взрываются, " +
                  $"нанося {d.DamageMultiplier:0.##} × ловкость магического урона и оглушая на {d.StunDuration:0.##} с. Прерывание отменяет добивание."
                : null,
        };

        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuF = new AbilityVisual
        {
            Icon = "Hud/zenitsu_f", Title = "Божественная скорость",
            Describe = a => a is Core.ZenitsuF f
                ? $"F начинает зарядку до {f.CastTime:0.##} с, расходуя до {f.MaxCharge:0} запаса D. " +
                  $"Q добавляет точку маршрута: по одному отрезку на целую единицу заряда, максимум {f.MaxSegments}, каждый до {f.RouteRange:0}. " +
                  "W выпускает маршрут досрочно. Приказ движения или другой навык отменяет зарядку и возвращает накопленное в запас. " +
                  $"Выпуск отталкивает ближайших врагов без урона, затем за {Core.ZenitsuF.ReleaseDuration:0.##} с готовит рывок LVL3. " +
                  $"Скорость {f.MinSpeed:0}–{f.MaxSpeed:0}, урон до {f.DamageMultiplier:0.##} × ловкость, стан {f.MinStun:0.##}–{f.MaxStun:0.##} с. " +
                  "Полный заряд даёт чистый урон; неполный — магический. Попадания ставят метки D. Во время рывка модель скрыта, защиты от ударов по площади нет."
                : null,
        };
        // Created by ChatGPT/Codex.
        static readonly AbilityVisual ZenitsuRouteQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_f", Title = "Точка маршрута",
            Describe = a => $"Q добавляет следующий отрезок до {((ZenitsuRouteOrder)a).Owner.RouteRange:0}. Количество отрезков ограничено накопленным зарядом F.",
        };
        static readonly AbilityVisual ZenitsuRouteW = new AbilityVisual
        {
            Icon = "Hud/zenitsu_start", Title = "Выпустить маршрут",
            Describe = a => "W завершает зарядку F и запускает записанный маршрут после взрыва и подготовки. Без точек рывка не будет.",
        };

        static AbilityVisual()
        {
            IkkiQ.Boosted = IkkiQ.With(v => { v.Rate = 1.5f; v.Tail = Core.IkkiQ.BoostedPostCastLock; });
            IkkiW.Boosted = IkkiW.With(v => { v.RecoveryRate = 2f; v.PlayOutRate = 2f; v.RecoveryLock = Core.IkkiW.BoostedPostCastLock; });
            IkkiEE.Boosted = IkkiEE.With(v => { v.Rate = 1.75f; v.PlayOutRate = 1.75f; });
        }

        /// <summary>DashManager:Parry's burst at the deflected dasher.</summary>
        public const string ParryEffect = "particles/main/vfx/parry/parry_ember.vpcf";

        // Created by ChatGPT/Codex: combo staging follows the serialized launch/flight stages in UnitViews.
        static readonly AbilityVisual ZenitsuCombo = new AbilityVisual
        {
            Icon = "Hud/zenitsu_g", Title = "Громовое комбо", Clip = "spell9",
            Describe = a => a is Core.ZenitsuCombo g ? $"Зарядка {g.CastTime:0.#} с без оглушения и сдвига. Затем взрыв, неуязвимость и полёт на {g.FlightDuration:0} с. " +
                $"Q — рывок через арену за {g.DashCost:0} заряда; колесо поворачивает линию. Молнии бьют по арене. Бонус заряда от меток D пополняет полёт." : null,
        };
        static readonly AbilityVisual ZenitsuComboQ = new AbilityVisual
        {
            Icon = "Hud/zenitsu_start", Title = "Громовая линия",
            Describe = a => a is ZenitsuComboDash q ? $"Рывок от края до края за {q.Duration:0.##} с: ловкость × {q.DamageMultiplier:0.#}, оглушение {q.StunDuration:0.#} с и метки D. " +
                "Направьте линию курсором, поверните колесом и нажмите Q. При малом остатке заряда последний рывок завершает комбо." : null,
        };

        public static AbilityVisual For(Ability ability, bool boosted = false)
        {
            var visual = ability switch
            {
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
                Core.IkkiD _ => IkkiD,
                Core.IkkiT _ => IkkiT,
                Core.IkkiR _ => IkkiR,
                IkkiBookDash b => b.Name == IkkiBookDash.Q ? IkkiRQ : b.Name == IkkiBookDash.W ? IkkiRW : IkkiRE,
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

    /// <summary>A hero's HUD look by loadout: display name and portrait texture under Resources.</summary>
    public sealed class HeroVisual
    {
        public string Name;
        public string Portrait;

        static readonly HeroVisual Ikki = new HeroVisual { Name = "КУРОГАНЭ ИККИ", Portrait = "Hud/ikki_portrait" };
        // Created by ChatGPT/Codex.
        static readonly HeroVisual Zenitsu = new HeroVisual { Name = "АГАЦУМА ЗЕНИЦУ", Portrait = "Hud/zenitsu_portrait" };
        static readonly HeroVisual Unknown = new HeroVisual { Name = "ГЕРОЙ" };

        // Created by ChatGPT/Codex.
        public static HeroVisual For(string loadout) => loadout switch
        {
            Loadouts.Ikki => Ikki,
            Loadouts.Zenitsu => Zenitsu,
            _ => Unknown,
        };
    }
}
