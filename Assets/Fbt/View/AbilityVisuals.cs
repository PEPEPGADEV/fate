using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// the clip keeps playing after the cast (keep_on_complete tail), the effect on completion; for a
    /// dash, its clip (CustomModel:PlaySequence) and the effects of its hit and finish.
    /// </summary>
    public sealed partial class AbilityVisual
    {
        /// <summary>HUD: icon texture under Resources, slot name, and the tooltip text from the ability's own numbers.</summary>
        public string Icon;
        internal string RoundRuleActiveMarkIcon;
        public string Title;
        public string UnavailableStatus;
        public System.Func<Simulation, Unit, Unit, Ability, string> RejectReason;
        public System.Func<Simulation, Unit, Unit, Ability, Unit, string> TargetRejectReason;
        public System.Func<Simulation, Unit, Ability, System.Numerics.Vector2, string> PointRejectReason;
        public System.Func<Ability, string> Describe;
        public System.Func<Ability, Unit, string> DescribeWithUnit;
        public System.Func<Ability, Simulation, Unit, string> DescribeWithWorld;
        public System.Func<Ability, Simulation, Unit, bool, string> DescribeWithViewer;
        /// <summary>Icon and text of the mark this ability keeps on its target; without it the HUD calls the mark a delayed strike.</summary>
        public AbilityVisual Mark;

        Texture2D cachedIcon;
        bool iconLoaded;
        Texture2D cachedRoundRuleActiveMarkIcon;
        bool roundRuleActiveMarkIconLoaded;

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

        internal Texture2D RoundRuleActiveMarkIconTexture
        {
            get
            {
                if (!roundRuleActiveMarkIconLoaded)
                {
                    roundRuleActiveMarkIconLoaded = true;
                    if (!string.IsNullOrEmpty(RoundRuleActiveMarkIcon))
                        cachedRoundRuleActiveMarkIcon = Resources.Load<Texture2D>(RoundRuleActiveMarkIcon);
                }
                return cachedRoundRuleActiveMarkIcon;
            }
        }

        public string GetDescription(Ability ability, Unit caster) =>
            GetDescription(ability, null, caster, isOwnerViewer: true);

        public string GetDescription(Ability ability, Simulation world, Unit caster, bool isOwnerViewer = true) =>
            DescribeWithViewer != null ? DescribeWithViewer(ability, world, caster, isOwnerViewer)
            : DescribeWithWorld != null ? DescribeWithWorld(ability, world, caster)
            : DescribeWithUnit != null ? DescribeWithUnit(ability, caster)
            : Describe?.Invoke(ability);

        public string Clip;
        public float Rate = 1f;
        /// <summary>Optional crossfade duration (seconds) into Clip at CastStart; negative keeps the outgoing clip's FadeOut.</summary>
        public float CastFadeIn = -1f;
        /// <summary>Freezes the cast clip during [CastFreezeAt, CastFreezeAt + CastFreezeDuration) seconds of the castpoint.</summary>
        public float CastFreezeAt = -1f;
        public float CastFreezeDuration;
        /// <summary>Seconds (caster's clock) the clip keeps playing after the cast completes.</summary>
        public float Tail;
        /// <summary>Clip rate during Tail after CastExecute (negative: keep cast Rate).</summary>
        public float TailRate = -1f;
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
        // Optional procedural geometry, drawn on the same interpolated trajectory and fog mask as effects.
        internal System.Action<Vector3, Quaternion, float> DrawProjectile;
        // The same for geometry that depends on who launched it.
        internal System.Action<UnitViews, Unit, Vector3, Quaternion, float> DrawOwnedProjectile;
        public float ProjectileHeight;
        public float ProjectileScale = 1f;
        public bool ProjectileStopOnDestroy;
        /// <summary>Sets the effect's control points beyond CP0 (position and facing).</summary>
        public System.Action<VfxPlayer.Effect, Unit> SetControlPoints;

        /// <summary>Clip from the dash start; frozen at DashFreezeAt seconds of the dash (negative: never).</summary>
        public string DashClip;
        public float DashRate = 1f;
        public float DashFreezeAt = -1f;
        /// <summary>When DashClip == Clip, continue from current cast time instead of restarting at 0.</summary>
        public bool DashContinuesClip;
        /// <summary>Minimum clip time (seconds) when the dash phase starts (negative: unchanged).</summary>
        public float DashMinStartTime = -1f;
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

        // Names default to Audio/Ikki; explicit paths start below Audio.
        public string CastSound, ExecuteSound, DashSound, FinishSound, BlinkSound;
        // An alternative sample from the same Dota dash event.
        public string DashSoundAlt;

        AbilityVisual With(System.Action<AbilityVisual> change)
        {
            var v = (AbilityVisual)MemberwiseClone();
            v.Boosted = null;
            v.iconLoaded = false;
            v.cachedIcon = null;
            v.roundRuleActiveMarkIconLoaded = false;
            v.cachedRoundRuleActiveMarkIcon = null;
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

        static readonly AbilityVisual ProtoDash = new AbilityVisual
        {
            Icon = "Hud/ikki_w",
            Title = "Рывок",
            Describe = a => a is LinearDash d
                ? $"Рывок до {d.Range:0} к курсору со скоростью {d.Speed:0}: {d.Damage:0} урона каждому врагу на пути."
                : null,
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
        internal static Texture2D LenFIcon => LenF.IconTexture;

        /// <summary>DashManager:Parry's burst at the deflected dasher.</summary>
        public const string ParryEffect = "particles/main/vfx/parry/parry_ember.vpcf";
        public const string StunEffect = "particles/main/vfx/vfx_stun.vpcf";


        public static AbilityVisual For(Ability ability, bool boosted = false)
        {
            var visual = ability switch
            {
                LinearDash _ => ProtoDash,
                Core.ZenitsuCombo _ => ZenitsuCombo,
                ZenitsuComboDash _ => ZenitsuComboQ,
                Core.IkkiQ _ => IkkiQ,
                Core.ZenitsuQ _ => ZenitsuQ,
                Core.ZenitsuW _ => ZenitsuW,
                Core.ZenitsuE _ => ZenitsuE,
                Core.ZenitsuR _ => ZenitsuR,
                Core.ZenitsuT _ => ZenitsuT,
                Core.ZenitsuF _ => ZenitsuF,
                ZenitsuRouteOrder route => route.IsRelease ? ZenitsuRouteW : ZenitsuRouteQ,
                Core.ZenitsuD _ => ZenitsuD,
                Core.VespaQ _ => VespaQ,
                Core.VespaQRecast _ => VespaQRecast,
                Core.VespaW _ => VespaW,
                Core.VespaE _ => VespaE,
                Core.VespaEStinger _ => VespaEStinger,
                Core.VespaD _ => VespaD,
                Core.VespaHwandoD _ => VespaHwandoD,
                Core.VespaF _ => VespaF,
                Core.VespaT _ => VespaT,
                Core.VespaTReturn _ => VespaTReturn,
                Core.VespaTDash _ => VespaTDash,
                Core.VespaGuard _ => VespaGuard,
                Core.VespaGuardRecast _ => VespaGuardRecast,
                Core.VespaCombo _ => VespaCombo,
                Core.LiShuwenQ _ => LiShuwenQ,
                Core.LiShuwenQRecast _ => LiShuwenQRecast,
                Core.LiShuwenW _ => LiShuwenW,
                Core.LiShuwenE _ => LiShuwenE,
                Core.LiShuwenR _ => LiShuwenR,
                Core.LiShuwenD _ => LiShuwenD,
                Core.LiShuwenF _ => LiShuwenF,
                Core.LiShuwenShadowF _ => LiShuwenShadowF,
                Core.LiShuwenT _ => LiShuwenT,
                Core.LiShuwenCombo _ => LiShuwenCombo,
                Core.LeiHengQ _ => LeiHengQ,
                Core.LeiHengQRecast _ => LeiHengQRecast,
                Core.LeiHengW _ => LeiHengW,
                Core.LeiHengWRecast _ => LeiHengWRecast,
                Core.LeiHengD _ => LeiHengD,
                Core.LeiHengE _ => LeiHengE,
                Core.LeiHengR _ => LeiHengR,
                Core.LeiHengF _ => LeiHengF,
                Core.LeiHengT _ => LeiHengT,
                Core.LeiHengCombo _ => LeiHengCombo,
                Core.MetalBatD _ => MetalBatD,
                Core.MetalBatDHeavyBall _ => MetalBatDHeavyBall,
                Core.MetalBatQ _ => MetalBatQ,
                Core.MetalBatW _ => MetalBatW,
                Core.MetalBatE _ => MetalBatE,
                Core.MetalBatF _ => MetalBatF,
                Core.MetalBatR _ => MetalBatR,
                Core.MetalBatTUnbroken _ => MetalBatTUnbroken,
                Core.MetalBatTCatch _ => MetalBatTCatch,
                Core.MetalBatCombo _ => MetalBatCombo,
                Core.HeiD _ => HeiD,
                Core.HeiQ _ => HeiQ,
                Core.HeiQRecast _ => HeiQRecast,
                Core.HeiW _ => HeiW,
                Core.HeiE _ => HeiE,
                Core.HeiF _ => HeiF,
                Core.HeiFAirVolley _ => HeiFAirVolley,
                Core.HeiR _ => HeiR,
                Core.HeiT _ => HeiT,
                Core.HeiTAirDrop _ => HeiTAirDrop,
                Core.HeiCombo _ => HeiCombo,
                Core.HeiDaggerNetwork _ => HeiDaggerNetworkVis,
                Core.BillyQ _ => BillyQ,
                Core.BillyW _ => BillyW,
                Core.BillyE _ => BillyE,
                Core.BillyD _ => BillyD,
                Core.BillyF _ => BillyF,
                Core.BillyR _ => BillyR,
                Core.BillyT _ => BillyT,
                Core.BillyCombo _ => BillyCombo,
                Core.BillyComboShot _ => BillyComboShot,
                Core.ValencinaQ _ => ValencinaQ,
                Core.ValencinaQRecast _ => ValencinaQRecast,
                Core.ValencinaW _ => ValencinaW,
                Core.ValencinaWRecast _ => ValencinaWRecast,
                Core.ValencinaF _ => ValencinaF,
                Core.ValencinaR _ => ValencinaR,
                Core.ValencinaG _ => ValencinaG,
                Core.ValencinaSeriesStrike s => (s.Series is Core.ValencinaF ? ValencinaFStrikes : s.Series is Core.ValencinaG ? ValencinaGStrikes : ValencinaRStrikes)[s.Number - 2],
                Core.ValencinaD _ => ValencinaD,
                Core.ValencinaE _ => ValencinaE,
                Core.IkkiW _ => IkkiW,
                Core.IkkiE _ => IkkiE,
                Core.IkkiEE _ => IkkiEE,
                Core.IkkiF _ => IkkiF,
                Core.IkkiFF _ => IkkiFF,
                Core.IkkiCombo _ => IkkiCombo,
                Core.IkkiD _ => IkkiD,
                Core.IkkiT _ => IkkiT,
                Core.IkkiR _ => IkkiR,
                Core.RicardoD _ => RicardoD,
                Core.RicardoDFamily _ => RicardoDFamily,
                Core.RicardoDMiddle _ => RicardoDMiddle,
                Core.RicardoQ _ => RicardoQ,
                Core.RicardoW _ => RicardoW,
                Core.RicardoE _ => RicardoE,
                Core.RicardoF _ => RicardoF,
                Core.RicardoR _ => RicardoR,
                Core.RicardoT _ => RicardoT,
                Core.RicardoCombo _ => RicardoCombo,
                Core.BrunoQ _ => BrunoQ,
                Core.BrunoW _ => BrunoW,
                Core.BrunoWRecast _ => BrunoWRecast,
                Core.BrunoWRideKick _ => BrunoWRideKick,
                Core.BrunoWRideReverse _ => BrunoWRideReverse,
                Core.BrunoE _ => BrunoE,
                Core.BrunoEUnzip _ => BrunoEUnzip,
                Core.BrunoStandBarrier _ => BrunoStandBarrier,
                Core.BrunoStandCore _ => BrunoStandBarrier,
                Core.BrunoD _ => BrunoD,
                Core.BrunoZipperExitQ _ => BrunoZipperExitQ,
                Core.BrunoZipperExitW _ => BrunoZipperExitW,
                Core.BrunoZipperExitE _ => BrunoZipperExitE,
                Core.BrunoR _ => BrunoR,
                Core.BrunoT _ => BrunoT,
                Core.BrunoTArrivederci _ => BrunoTArrivederci,
                Core.BrunoCombo _ => BrunoCombo,
                Core.RohanStandController _ or Core.RohanStandCore _ or Core.RohanE _ or Core.RohanPaperStack _
                    or Core.RohanR _ or Core.RohanF _ or Core.RohanFZealDash _ or Core.RohanW _ or Core.RohanT _
                    or Core.RohanQ _ or Core.RohanMeleeQ _ or Core.RohanCombo _ => ResolveRohanAbility(ability),
                Core.KiraStandController _ or Core.KiraStandCore _ or Core.KiraQ _ or Core.KiraW _ or Core.KiraE _
                    or Core.KiraD _ or Core.KiraF _ or Core.SheerHeartAttackAbility _ or Core.KiraR _ or Core.KiraT _
                    or Core.KiraCombo _ => ResolveKiraAbility(ability),
                Core.TohnoShikiQ _ => TohnoShikiQ,
                Core.TohnoShikiW _ => TohnoShikiW,
                Core.TohnoShikiE _ => TohnoShikiE,
                Core.TohnoShikiD _ => TohnoShikiD,
                Core.TohnoShikiR _ => TohnoShikiR,
                Core.NanayaQ _ => NanayaQ,
                Core.NanayaQ2 _ => NanayaQ2,
                Core.NanayaW _ => NanayaW,
                Core.NanayaE _ => NanayaE,
                Core.NanayaE2 _ => NanayaE2,
                Core.NanayaR _ => NanayaR,
                Core.NanayaF _ => NanayaF,
                Core.NanayaFRouteOrder nfr => nfr.IsRelease ? NanayaFRouteW : NanayaFRouteQ,
                Core.SatsujinkiF _ => SatsujinkiF,
                Core.TohnoShikiCombo _ => TohnoShikiCombo,
                Core.NanayaCombo _ => NanayaCombo,
                Core.TrueTohnoCombo _ => TrueTohnoCombo,
                Core.TrueTohnoT _ => TrueTohnoT,
                Core.PureNanayaCombo _ => PureNanayaCombo,
                Core.OkadaQ _ or Core.OkadaW _ or Core.OkadaE _ or Core.OkadaD _ or Core.OkadaF _ or Core.OkadaR _ or Core.OkadaShimatsuken _ or Core.OkadaCombo _ => ResolveOkadaAbility(ability),
                Core.RyougiShikiQ _ or Core.RyougiShikiW _ or Core.RyougiShikiE _ or Core.RyougiShikiD _ or Core.RyougiShikiT _ or Core.RyougiShikiR _ => ResolveRyougiShikiAbility(ability),
                Core.LancelotQ _ or Core.LancelotE _ or Core.LancelotD _ or Core.LancelotW _ or Core.LancelotWeaponAbility _ or Core.LancelotHurl _ or Core.LancelotReelIn _ or Core.LancelotArmory _ or Core.LancelotFog _ => ResolveLancelotAbility(ability),
                Core.LancelotMadness _ or Core.LancelotMadnessButton _ => ResolveLancelotMadness(ability),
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
                    Loadouts.Shiro => ShiroProvision,
                    Loadouts.DarkSakura => DarkSakuraProvision,
                    _ => KiritsuguProvision,
                },
                KiritsuguShot _ => KiritsuguF,
                RinBoundedField _ => RinF,
                IlyasvielBlessing _ => IlyaF,
                HeraclesCharge _ => IlyaUpgradedR,
                LenDream _ => LenF,
                LenCatDash _ => LenCatDashVis,
                LenSwap _ => LenSwapVis,
                LenSleepOrb _ => LenUpgradedR,
                LenSnowstorm _ => LenUpgradedR2,
                ShiroSwordBarrage _ => ShiroF,
                ShiroCaliburn _ => ShiroCaliburnF,
                ShiroAvalon _ => ShiroAvalonF,
                ShiroNineLives _ => ShiroNineLivesF,
                ShiroAzoth _ => ShiroAzothF,
                DarkSakuraShadowGiant _ => DarkSakuraF,
                DarkSakuraCorruption _ => DarkSakuraR,
                ShiroProjection _ => ShiroProjectionVis,
                BigPepsiCanDetonateAbility _ => BigPepsiCanQ,
                BigPepsiCanShrinkAbility _ => BigPepsiCanW,
                BigPepsiCanGrowAbility _ => BigPepsiCanE,
                _ => null,
            };
            return boosted && visual?.Boosted != null ? visual.Boosted : visual;
        }

        public static AbilityVisual For(Ability ability, Unit caster, bool isOwnerViewer = true)
        {
            if (ability == null) return null;
            if (ability is Core.VespaF && VespaTalents.HasMaximizeSpeed(caster))
                return VespaFMaximizeSpeed;
            if (ability is Core.VespaE && VespaTalents.HasHwando(caster))
                return VespaEHwando;
            if (ability is Core.LiShuwenD)
            {
                if (LiShuwenTalents.HasGrandmasterFlow(caster)) return LiShuwenDHarmony;
                if (LiShuwenTalents.HasLethalShadow(caster)) return LiShuwenDDestruction;
            }
            if (ability is MasterProvisionPassive mp && mp.MasterType == Loadouts.Shiro && ShiroEvolution.HasAllStages(caster))
                return ShiroProvisionComplete;
            if (ability is ShiroProjection && ShiroEvolution.HasAllStages(caster))
                return ShiroProjectionVisComplete;
            if (ability is Core.LeiHengD lhd && lhd.LoadedKind == LeiHengAmmoKind.Savage && lhd.Ammo > 0)
                return LeiHengDSavage;
            if (ability is Core.BillyD bd && bd.Armed)
                return BillyDActive;
            if (ability is Core.HeiD && Core.HeiTalents.HasFakeDeath(caster))
                return HeiDActive;
            if (ability is Core.RohanMeleeQ melee && melee.IsEmpoweredFor(caster))
                return RohanEmpoweredQ;
            if (caster != null && ability is Core.TohnoShikiD td)
            {
                if (td.Evolution == Core.TohnoEvolution.Satsujinki)
                    return td.NanayaStance ? TohnoShikiDSatsujinkiNanaya : TohnoShikiDSatsujinki;
                if (td.Evolution == Core.TohnoEvolution.PureNanaya) return TohnoShikiDPureNanaya;
                if (td.MansionEventReached)
                    return td.NanayaStance ? TohnoShikiDMansionNanaya : TohnoShikiDMansion;
                if (td.SchizoRouteActive && isOwnerViewer)
                    return td.NanayaStance ? TohnoShikiDSchizoNanaya : TohnoShikiDSchizo;
                if (td.NanayaStance) return TohnoShikiDNanaya;
            }
            return For(ability, caster != null && CombatBoostModifier.Of(caster) != null);
        }

        /// <summary>The look of the ability a slot casts now (E's slot shows the recast while the marker flies).</summary>
        public static AbilityVisual ForSlot(Simulation world, Unit unit, int index, out Ability shown, bool isOwnerViewer = true)
        {
            shown = world.ActiveForm(unit, index);
            if (shown is Core.LeiHengCombo g && g.CooldownRemaining <= 1e-4f && !g.UsedThisRound
                && (world == null || !g.IsLocked(world, unit)))
                return LeiHengComboReady;
            if (shown is Core.ValencinaG disposal && disposal.IsOpen(world, unit) && !disposal.IsLocked(world, unit)
                && (disposal.Running || Core.ValencinaD.Of(unit) is not Core.ValencinaD vd || (!vd.Overheated && vd.Eye > 0)))
                return ValencinaGReady;
            if (shown is Core.OkadaShimatsuken okadaShim)
                return ResolveOkadaShimatsukenSlot(world, unit, okadaShim);
            return For(shown, unit, isOwnerViewer);
        }

        public static readonly AbilityVisual BigPepsiCanQ = new AbilityVisual
        {
            Icon = "Hud/big_can_q",
            Title = "Взорвать банку",
            DescribeWithUnit = (_, u) =>
            {
                var vm = BigPepsiCanVehicleModifier.Of(u);
                float dmg = vm != null ? vm.CurrentExplodeDamage : BigPepsiCanVehicleModifier.ExplodePureDamage;
                return DescriptionBlocks.Create()
                    .Summary("Мгновенно подрывает банку Пепси и выбрасывает водителя наружу.")
                    .Stat("Урон взрыва", DescriptionBlocks.Damage(dmg, null, isPure: true))
                    .Stat("Радиус", DescriptionBlocks.Val(DescriptionBlocks.Num(BigPepsiCanVehicleModifier.ExplodeRadius, "0")))
                    .Note("Наносит урон всем живым существам в радиусе, включая союзников и самого водителя. В уменьшенной форме урон снижен вдвое.")
                    .ToString();
            },
        };

        public static readonly AbilityVisual BigPepsiCanW = new AbilityVisual
        {
            Icon = "Hud/big_can_w",
            Title = "Уменьшить банку",
            RejectReason = (_, _, caster, _) => BigPepsiCanVehicleModifier.Of(caster)?.IsSmall == true ? "УЖЕ УМЕНЬШЕНА" : null,
            Describe = _ => DescriptionBlocks.Create()
                .Summary("Сжимает банку Пепси вдвое: она гораздо манёвреннее, быстрее разгоняется и слабее теряет скорость в заносе, но наносит вдвое меньше урона.")
                .Stat("Размер и радиус наезда", DescriptionBlocks.Val("×0,5"))
                .Stat("Поворот и разгон", $"{DescriptionBlocks.Guard("+65% поворот")} · {DescriptionBlocks.Guard("+75% разгон")} · {DescriptionBlocks.Guard("−50% потеря скорости в заносе")}")
                .Stat("Урон наезда и взрыва", DescriptionBlocks.Ctrl("×0,5 (скорость / 4 и 500 чистого)"))
                .Stat("Перезарядка", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(BigPepsiCanVehicleModifier.SizeToggleCooldown, "0"))} {DescriptionBlocks.Muted("(общая с E)")}")
                .ToString(),
        };

        public static readonly AbilityVisual BigPepsiCanE = new AbilityVisual
        {
            Icon = "Hud/big_can_e",
            Title = "Увеличить банку",
            RejectReason = (_, _, caster, _) => BigPepsiCanVehicleModifier.Of(caster)?.IsSmall == false ? "УЖЕ УВЕЛИЧЕНА" : null,
            Describe = _ => DescriptionBlocks.Create()
                .Summary("Возвращает банку Пепси в стандартный гигантский размер с полным уроном от наезда и взрыва.")
                .Stat("Размер", DescriptionBlocks.Val("Стандартный (×1,0)"))
                .Stat("Движение", $"{DescriptionBlocks.Val($"{DescriptionBlocks.Num(BigPepsiCanVehicleModifier.MinSpeed, "0")} → {DescriptionBlocks.Num(BigPepsiCanVehicleModifier.MaxSpeed, "0")}")} за {DescriptionBlocks.Val(DescriptionBlocks.Sec(BigPepsiCanVehicleModifier.AccelDuration, "0.#"))} · поворот {DescriptionBlocks.Val("90° / 0,5 с")}")
                .Stat("Урон наезда и взрыва", $"{DescriptionBlocks.Damage(0, "скорость / 2", isPure: true)} и {DescriptionBlocks.Damage(BigPepsiCanVehicleModifier.ExplodePureDamage, null, isPure: true)}")
                .Stat("Перезарядка", $"{DescriptionBlocks.Val(DescriptionBlocks.Sec(BigPepsiCanVehicleModifier.SizeToggleCooldown, "0"))} {DescriptionBlocks.Muted("(общая с W)")}")
                .ToString(),
        };

        /// <summary>The Combat Boost look of a unit (its F's visual), or null.</summary>
        public static AbilityVisual BoostOf(Unit unit)
        {
            if (unit == null) return null;
            var list = unit.Abilities;
            if (unit.Loadout == Core.Loadouts.Ikki)
                return list.Count > 4 && list[4] is Core.IkkiF ? IkkiF : null;
            if (unit.Loadout != null) return null;
            for (int i = 0; i < list.Count; i++)
                if (list[i] is Core.IkkiF) return IkkiF;
            return null;
        }
    }
}
