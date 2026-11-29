using System.Collections.Generic;
using Fbt.Core;
using Fbt.Net;
using UnityEngine;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        void ShowIkkiCombo(Entry e, Unit unit, bool hidden, bool own)
        {
            var g = IkkiCombo.Of(unit);
            if (g == null) return;
            if (g.CastEvent < e.SeenIkkiComboCast) e.SeenIkkiComboCast = g.CastEvent;
            if (g.ActivateEvent < e.SeenIkkiComboActivate) e.SeenIkkiComboActivate = g.ActivateEvent;

            bool casting = !hidden && unit.IsAlive && unit.Casting == g;
            if (g.CastEvent > e.SeenIkkiComboCast)
            {
                e.SeenIkkiComboCast = g.CastEvent;
                if (e.IkkiComboMusicStarted)
                {
                    if (e.ComboMusic != null) e.ComboMusic.Stop();
                    e.IkkiComboMusicStarted = false;
                }
            }

            if (casting)
            {
                if (e.IkkiComboRings == null || !e.IkkiComboRings.IsAlive)
                {
                    e.IkkiComboRings = VfxPlayer.Play(AbilityVisual.IkkiComboRingsEffect, e.Transform.position, e.Transform.rotation);
                    e.IkkiComboRings?.BindClock(unit.Id);
                }
                if (e.IkkiComboRings != null)
                    e.IkkiComboRings.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
                if (e.Animation != null && e.Clip == "spell_channel" && e.Animation["spell_channel"] != null)
                    e.Animation["spell_channel"].speed = unit.TimeScale;
            }
            else if (e.IkkiComboRings != null)
            {
                bool abort = g.LastCastAborted || !unit.IsAlive || hidden;
                if (abort)
                {
                    e.IkkiComboRings.Destroy();
                    if (e.IkkiComboCasting && e.Audio != null) e.Audio.Stop();
                }
                else e.IkkiComboRings.Stop();
                e.IkkiComboRings = null;
            }
            e.IkkiComboCasting = casting;

            var slow = unit.IsAlive ? IkkiComboTimeSlowModifier.Of(unit) : null;
            bool music = GameSettings.Current.MusicEnabled && slow != null && !hidden;
            if (e.ComboMusic == null && music)
            {
                e.ComboMusic = e.Transform.gameObject.AddComponent<AudioSource>();
                e.ComboMusic.playOnAwake = false;
                e.ComboMusic.spatialBlend = 0f;
            }
            if (e.ComboMusic != null && e.IkkiComboMusicStarted)
                e.ComboMusic.volume = GameSettings.Current.MusicVolume;

            bool activated = g.ActivateEvent > e.SeenIkkiComboActivate;
            if (activated) e.SeenIkkiComboActivate = g.ActivateEvent;

            if (!music)
            {
                if (e.IkkiComboMusicStarted)
                {
                    if (e.ComboMusic != null) e.ComboMusic.Stop();
                    e.IkkiComboMusicStarted = false;
                }
            }
            else if (!e.IkkiComboMusicStarted || activated)
            {
                e.IkkiComboMusicStarted = true;
                string ostKey = Random.Range(0, 2) == 0 ? "Ikki/YH-G_ost" : "Ikki/YH_G_ost2";
                if (!soundClips.TryGetValue(ostKey, out var ostClip))
                    soundClips[ostKey] = ostClip = Resources.Load<AudioClip>("Audio/" + ostKey);
                if (ostClip != null)
                {
                    e.ComboMusic.clip = ostClip;
                    e.ComboMusic.volume = GameSettings.Current.MusicVolume;
                    e.ComboMusic.Play();
                }
            }

            bool showOverlay = own && slow != null;
            if (showOverlay)
            {
                if (activated && e.IkkiComboOverlay != null)
                {
                    e.IkkiComboOverlay.Destroy();
                    e.IkkiComboOverlay = null;
                }
                if (e.IkkiComboOverlay == null || !e.IkkiComboOverlay.IsAlive)
                {
                    e.IkkiComboOverlay = VfxPlayer.Play(AbilityVisual.IkkiComboRedOverlayEffect, Vector3.zero, Quaternion.identity);
                    if (e.IkkiComboOverlay != null)
                    {
                        e.IkkiComboOverlay.BindClock(unit.Id);
                        VfxPlayer.SetControlPointValue(e.IkkiComboOverlay, 1, Vector3.zero);
                        VfxPlayer.SetControlPointValue(e.IkkiComboOverlay, 2, new Vector3(Mathf.Max(slow.Remaining, 0.1f), 0f, 0f));
                    }
                }
            }
            else if (e.IkkiComboOverlay != null)
            {
                e.IkkiComboOverlay.Stop();
                e.IkkiComboOverlay = null;
            }
        }

        // Created by ChatGPT/Codex: one uninterrupted spell_channel_two, with a separate clock per dash stage.
        void ShowBoostDash(Entry e, Unit unit, bool hidden)
        {
            var ff = IkkiFF.Of(unit);
            if (ff == null) return;
            var stage = ff.Stage;
            const string clip = "spell_channel_two";
            // Reset high-water counters if a mispredicted cast was rolled back by the server.
            if (ff.SequenceId < e.SeenFFSequence) { e.SeenFFSequence = ff.SequenceId; e.HeardFFVictims.Clear(); }
            if (ff.StrikeEvent < e.SeenFFStrike) e.SeenFFStrike = ff.StrikeEvent;
            bool started = ff.SequenceId > e.SeenFFSequence;
            if (started)
            {
                e.SeenFFSequence = ff.SequenceId;
                e.HeardFFVictims.Clear();
                if (!hidden) PlaySound(e, "YH-F2");
            }
            float dashScale = unit.Dash?.Clock.Scale ?? 1f;
            if (stage != BoostDashStage.None && unit.IsAlive)
            {
                float rate = (stage == BoostDashStage.Windup ? IkkiFF.WindupAnimationRate
                    : stage == BoostDashStage.Strike ? IkkiFF.StrikeAnimationRate : 0f) * unit.TimeScale * dashScale;
                if (started || e.Clip != clip) PlayFromStart(e, clip, rate, unit.TimeScale);
                if (e.Animation != null && e.Animation[clip] != null)
                    e.Animation[clip].speed = rate;
                e.ActionRemaining = float.PositiveInfinity; e.PlayOutRate = -1f;
            }
            else if (e.FFStage != BoostDashStage.None && e.Clip == clip) e.ActionRemaining = 0f;
            bool sword = !hidden && (stage == BoostDashStage.Windup || stage == BoostDashStage.Strike);
            if (sword && e.BoostDashSword == null)
            {
                bool isBone = e.SwordTip != null;
                var at = isBone ? e.SwordTip : e.Transform;
                e.BoostDashSword = VfxPlayer.Play(AbilityVisual.IkkiFFSwordEffect, at.position, at.rotation, boneAttachment: isBone);
                if (e.BoostDashSword != null)
                {
                    e.BoostDashSword.BindClock(unit.Id, dashScale);
                    e.BoostDashSword.Attachment = at;
                    e.BoostDashSword.AttachmentIsBone = isBone;
                }
            }
            if (e.BoostDashSword != null)
            {
                if (!sword || !unit.IsAlive) { e.BoostDashSword.Destroy(); e.BoostDashSword = null; }
                else
                {
                    e.BoostDashSword.ClockMultiplier = dashScale;
                    e.BoostDashSword.SetControlPoint(1, e.Transform.position, e.Transform.rotation);
                }
            }
            if (ff.StrikeEvent > e.SeenFFStrike)
            {
                e.SeenFFStrike = ff.StrikeEvent;
                if (!hidden)
                {
                    // Created by ChatGPT/Codex: the attack phase shares the forward book dash cue.
                    PlaySound(e, "YH-R-Q");
                    var from = WorldScale.ToWorld(ff.StrikeOrigin) + Vector3.up * (128f * WorldScale.MetersPerUnit);
                    var forward = new Vector3(ff.Direction.X, 0f, ff.Direction.Y);
                    var rotation = Quaternion.LookRotation(forward);
                    var rope = SpawnTimed(AbilityVisual.IkkiFFRopeEffect, unit, -1, null, 1f, from, rotation);
                    if (rope != null)
                    {
                        rope.SetControlPoint(3, from + forward * (ff.Distance * WorldScale.MetersPerUnit), rotation);
                        timedEffects[timedEffects.Count - 1].BoostDash = ff;
                    }
                }
            }
            // Created by ChatGPT/Codex: new victims can arrive even after the dash has ended.
            if (ff.SequenceId == e.SeenFFSequence)
                foreach (int id in ff.HitTargetIds)
                    if (e.HeardFFVictims.Add(id)) PlayImpact(id);
            e.FFStage = stage;
        }

        // Created by ChatGPT/Codex: T replaces clips on stage changes, never at the strike itself.
        void ShowHeavySlash(Entry e, Unit unit, bool hidden)
        {
            var t = IkkiT.Of(unit);
            if (t == null) return;
            var stage = t.Stage;
            if (stage == HeavySlashStage.Tail && (unit.MoveTarget != null || unit.Dash != null || (unit.Casting != null && unit.Casting != t)))
                stage = HeavySlashStage.None;
            string clip = stage == HeavySlashStage.Windup ? "new_3"
                : stage >= HeavySlashStage.Swing ? "spell_channel_three" : null;
            if (clip != null)
            {
                if (e.Clip != clip) PlayFromStart(e, clip, 1.5f * unit.TimeScale, unit.TimeScale);
                if (e.Animation != null && e.Animation[clip] != null) e.Animation[clip].speed = 1.5f * unit.TimeScale;
                e.ActionRemaining = float.PositiveInfinity;
            }
            else if (e.TStage >= HeavySlashStage.Windup && (e.Clip == "new_3" || e.Clip == "spell_channel_three"))
                e.ActionRemaining = 0f;
            e.TStage = stage;
            if (t.SwingEvent < e.SeenTSwing) e.SeenTSwing = t.SwingEvent;
            if (t.StrikeEvent < e.SeenTStrike) e.SeenTStrike = t.StrikeEvent;
            if (t.SecondHitEvent < e.SeenTSecond) e.SeenTSecond = t.SecondHitEvent;
            if (t.SwingEvent > e.SeenTSwing)
            {
                e.SeenTSwing = t.SwingEvent;
                if (!hidden) SpawnTimed(AbilityVisual.IkkiTSwordEffect, unit, unit.Id, e.Sword, 2f, e.Transform.position, e.Transform.rotation, boneAttachment: e.Sword != null);
            }
            if (t.StrikeEvent > e.SeenTStrike)
            {
                e.SeenTStrike = t.StrikeEvent;
                if (!hidden)
                {
                    // Created by ChatGPT/Codex: first strike plays the T cue, the delayed strike has its own cue.
                    PlaySound(e, "ikki_T");
                    var slash = SpawnTimed(AbilityVisual.IkkiTSlashEffect, unit, -1, null, 1f, e.Transform.position, e.Transform.rotation);
                    if (slash != null) AbilityVisual.For(t).SetControlPoints?.Invoke(slash, unit);
                    ShowHeavySlashHits(unit, t.FirstHitIds);
                }
            }
            if (t.SecondHitEvent > e.SeenTSecond)
            {
                e.SeenTSecond = t.SecondHitEvent;
                if (!hidden)
                {
                    // Created by ChatGPT/Codex: the second strike cue also plays if its targets died in the meantime.
                    PlaySound(e, "YY-R2TR");
                    foreach (int id in t.SecondHitIds) PlayImpact(id);
                    ShowHeavySlashHits(unit, t.SecondHitIds);
                }
            }
        }

        // Created by ChatGPT/Codex: Dota attaches red impact particles to each actual victim's hit location.
        void ShowHeavySlashHits(Unit caster, IReadOnlyList<int> ids)
        {
            foreach (int id in ids)
            {
                if (id < 0 || id >= entries.Count) continue;
                var e = entries[id];
                if (e.Hidden) continue;
                SpawnTimed(AbilityVisual.IkkiTHitEffect, caster, id, e.HitLocation, 1f, e.Transform.position, e.Transform.rotation, boneAttachment: e.HitLocation != null);
            }
        }

        // Created by ChatGPT/Codex.

        void ShowPassive(Entry e, Unit unit, bool hidden)
        {
            var passive = IkkiD.Of(unit);
            if (passive == null || hidden)
            {
                ClearPassive(e);
                e.SeenPassiveProc = passive?.LastProcTick ?? -1;
                return;
            }
            if (e.PassiveRing == null)
            {
                e.PassiveRing = VfxPlayer.Play(AbilityVisual.IkkiDRingEffect, e.Transform.position, e.Transform.rotation);
                if (e.PassiveRing != null)
                {
                    e.PassiveRing.BindClock(unit.Id);
                    VfxPlayer.SetControlPointValue(e.PassiveRing, 1, new Vector3(passive.Radius, 0f, 0f));
                }
            }
            if (passive.LastProcTick > e.SeenPassiveProc)
            {
                bool shifted = e.SeenPassiveProc >= 0 && passive.LastProcTick - e.SeenPassiveProc
                    < passive.MinRecastTicks(unit.TimeScale, boundClient.World.Wtf);
                e.SeenPassiveProc = passive.LastProcTick;
                if (!shifted)
                {
                    // Created by ChatGPT/Codex: the D event has two samples in ikki_sounds.vsndevts.
                    PlaySound(e, Random.Range(0, 2) == 0 ? "YH-D" : "YH-D2");
                    e.PassiveProc?.Destroy();
                    e.PassiveProc = VfxPlayer.Play(AbilityVisual.IkkiDProcEffect, e.Transform.position, e.Transform.rotation);
                    e.PassiveProc?.BindClock(unit.Id);
                    e.PassiveProcRemaining = 2f;
                }
            }
            e.PassiveProcRemaining -= Time.deltaTime * unit.TimeScale;
            if (e.PassiveProcRemaining <= 0f) { e.PassiveProc?.Destroy(); e.PassiveProc = null; }
            if (e.PassiveRing != null)
                e.PassiveRing.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
            if (e.PassiveProc != null)
                e.PassiveProc.SetControlPoint(0, e.Transform.position, e.Transform.rotation);
        }

        // Created by ChatGPT/Codex.
        static void ClearPassive(Entry e)
        {
            e.PassiveRing?.Destroy(); e.PassiveRing = null;
            e.PassiveProc?.Destroy(); e.PassiveProc = null;
        }

        sealed class IkkiAfterimageClone
        {
            public GameObject Prefab;
            public GameObject Root;
            public Animation Animation;
            public Bodygroups Bodygroups;
            public Renderer[] Renderers;
            public string Clip;
            public float AnimTime;
            public float AnimRate;
            public float FreezeRemaining;
            public float Alpha;
            public float TimeScale = 1f;
            public int OwnerEntryIndex = -1;
            public bool Active;
        }

        static readonly int AfterimageTintId = Shader.PropertyToID("_Tint");
        static readonly int AfterimageAlphaId = Shader.PropertyToID("_Alpha");
        readonly List<IkkiAfterimageClone> ikkiAfterimagePool = new List<IkkiAfterimageClone>();
        readonly Dictionary<Material, Material> ikkiAfterimageMaterials = new Dictionary<Material, Material>();
        Shader ikkiAfterimageShader;
        int lastAfterimageStepFrame = -1;

        void ShowIkkiFCastStart(Entry e, Unit unit)
        {
            e.IkkiFCastHand?.Destroy();
            bool isBone = e.RightHand != null;
            var at = isBone ? e.RightHand : e.Transform;
            var fx = SpawnTimed(AbilityVisual.IkkiFCastHandEffect, unit, unit.Id, at, 1.8f, at.position, at.rotation, boneAttachment: isBone);
            if (fx != null)
            {
                fx.Scale = 0.75f;
                fx.Stop();
            }
            e.IkkiFCastHand = fx;
        }

        void ShowIkkiFExecute(Entry e, Unit unit)
        {
            e.IkkiFCastHand = null;
            e.IkkiAfterimageHasPos = false;
            var pos = e.Transform.position;
            // WC3 Trig_YH_F: YDWETimerDestroyEffect stops bbb at 1.00 s and tx_white2 / LDQS_tx at 0.40 s
            // (UnitApplyTimedLife kills 'e000', whose corpse stays during Death Time so effects play out their full fade/Death).
            var bbb = SpawnTimed(AbilityVisual.IkkiFBurstBbbEffect, unit, -1, null, 1.0f, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (bbb != null) bbb.Scale = 1.35f;
            var white = SpawnTimed(AbilityVisual.IkkiFBurstWhiteEffect, unit, -1, null, 0.4f, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (white != null) white.Scale = 2.25f;
            var erupt = SpawnTimed(AbilityVisual.IkkiFBurstEruptEffect, unit, -1, null, 0.4f, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            if (erupt != null) erupt.Scale = 1.55f;
            // shortcut: WC3 TerrainDeformationRippleBJ is skipped because Fuyuki uses static baked map meshes.
        }

        void ShowIkkiBlink(Entry e, Unit unit, System.Numerics.Vector2 departureSimPos)
        {
            e.IkkiSwordRibbon?.BreakStrip();
            e.IkkiAfterimageLastPos = e.Transform.position;
            e.IkkiAfterimageHasPos = false;
            var from = WorldScale.ToWorld(departureSimPos);
            var facing = new Vector3(unit.Facing.X, 0f, unit.Facing.Y);
            var rot = facing.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(facing) : e.Transform.rotation;
            // WC3 Trig_YH_F_Duang: YDWETimerDestroyEffect(1.00, ...) lets both non-looping departure bursts fade out to 0.
            var bbb = SpawnTimed(AbilityVisual.IkkiFBurstBbbEffect, unit, -1, null, 1.0f, from, rot);
            if (bbb != null)
            {
                bbb.Scale = 1.18f;
                bbb.SetSequence(0);
            }
            var ring = SpawnTimed(AbilityVisual.IkkiFBlinkRingEffect, unit, -1, null, 1.0f,
                from + Vector3.up * (5f * VfxPlayer.Wc3UnitScale * WorldScale.MetersPerUnit), rot);
            if (ring != null)
            {
                ring.Scale = 1.02f;
                ring.SetSequence(0);
            }
        }

        void ShowIkkiCombatBoost(Entry e, int entryIndex, Unit unit, bool hidden)
        {
            if (e.IkkiFCastHand != null)
            {
                bool castInterrupted = hidden || !unit.IsAlive || !(unit.Casting is Core.IkkiF);
                if (castInterrupted) { e.IkkiFCastHand.Destroy(); e.IkkiFCastHand = null; }
                else if (!e.IkkiFCastHand.IsAlive) e.IkkiFCastHand = null;
            }

            bool active = !hidden && unit.IsAlive && CombatBoostModifier.Of(unit) != null;
            if (!active)
            {
                EndIkkiBoostEffect(ref e.IkkiBoostLeftHand, unit, entryIndex, hidden);
                EndIkkiBoostEffect(ref e.IkkiBoostRightHand, unit, entryIndex, hidden);
                e.IkkiAfterimageAccum = 0f;
                e.IkkiAfterimageHasPos = false;
                return;
            }

            float dashScale = unit.Dash?.Clock.Scale ?? 1f;
            EnsureIkkiHandEffect(ref e.IkkiBoostLeftHand, e.LeftHand, e.Transform, unit.Id, dashScale);
            EnsureIkkiHandEffect(ref e.IkkiBoostRightHand, e.RightHand, e.Transform, unit.Id, dashScale);

            // WC3 Trig_YH_F (95001-95063): every 0.20 s while unpaused/unstunned and not dashing, spawn a walk afterimage
            // at alpha 130/255 if Ikki moved since the last check; it plays for 0.10 s, freezes, and fades -10/255 per 0.08 s.
            if (!e.IkkiAfterimageHasPos)
            {
                e.IkkiAfterimageLastPos = e.Transform.position;
                e.IkkiAfterimageHasPos = true;
                e.IkkiAfterimageAccum = 0.10f; // WC3 R_9444 starts at 0.10 so first check fires 0.10 s into boost, then every 0.20 s.
            }
            bool canTrail = !unit.IsStunned && unit.Dash == null && !unit.IsInvisible && !e.MeshHidden
                && unit.Casting == null && unit.LockRemaining <= 0f
                && (IkkiT.Of(unit)?.Stage ?? HeavySlashStage.None) == HeavySlashStage.None;
            if (canTrail)
            {
                e.IkkiAfterimageAccum += Time.deltaTime * unit.TimeScale;
                if (e.IkkiAfterimageAccum >= 0.20f)
                {
                    e.IkkiAfterimageAccum %= 0.20f;
                    var currPos = e.Transform.position;
                    var dx = currPos.x - e.IkkiAfterimageLastPos.x;
                    var dz = currPos.z - e.IkkiAfterimageLastPos.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq > 0.0025f && distSq <= 2.5f && e.Clip == "walk")
                    {
                        var walkState = e.Animation != null ? e.Animation["walk"] : null;
                        float clipTime = walkState != null && walkState.length > 0f ? Mathf.Repeat(walkState.time, walkState.length) : 0f;
                        SpawnIkkiAfterimage(e.ModelPrefab != null ? e.ModelPrefab : unitModel, currPos, e.Transform.rotation, "walk", clipTime, entryIndex, unit.TimeScale);
                    }
                    e.IkkiAfterimageLastPos = currPos;
                }
            }
            else
            {
                e.IkkiAfterimageLastPos = e.Transform.position;
            }
        }

        internal void SpawnIkkiAfterimage(GameObject prefab, Vector3 position, Quaternion rotation, string clipName, float clipTime, int ownerEntryIndex = -1, float timeScale = 1f)
        {
            if (prefab == null) return;
            if (ikkiAfterimageShader == null) ikkiAfterimageShader = Shader.Find("Fbt/ParticleModel");
            if (ikkiAfterimageShader == null) return;

            IkkiAfterimageClone clone = null;
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                if (!c.Active && c.Prefab == prefab && c.Root != null) { clone = c; break; }
            }
            if (clone == null)
            {
                var root = Instantiate(prefab, transform);
                root.name = "Ikki Afterimage";
                var anim = root.GetComponent<Animation>();
                if (anim != null) { anim.playAutomatically = false; anim.Stop(); anim.cullingType = AnimationCullingType.AlwaysAnimate; }
                var bg = root.GetComponent<Bodygroups>() ?? root.AddComponent<Bodygroups>();
                var renderers = root.GetComponentsInChildren<Renderer>(true);
                bg.Init(renderers);
                for (int r = 0; r < renderers.Length; r++)
                {
                    var mats = renderers[r].sharedMaterials;
                    for (int m = 0; m < mats.Length; m++) mats[m] = GetOrCreateAfterimageMaterial(mats[m]);
                    renderers[r].sharedMaterials = mats;
                    renderers[r].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
                clone = new IkkiAfterimageClone { Prefab = prefab, Root = root, Animation = anim, Bodygroups = bg, Renderers = renderers };
                ikkiAfterimagePool.Add(clone);
            }

            clone.Active = true;
            clone.OwnerEntryIndex = ownerEntryIndex;
            clone.Clip = clipName ?? "walk";
            clone.AnimTime = clipTime;
            clone.AnimRate = Random.Range(1.1f, 2.0f);
            clone.FreezeRemaining = 0.10f;
            clone.Alpha = 0.72f; // Perceptual Linear-space match for WC3 sRGB alpha 130/255.
            clone.TimeScale = timeScale;
            clone.Root.transform.SetPositionAndRotation(position, rotation);
            clone.Root.SetActive(true);
            SampleAfterimagePose(clone);
            ApplyAfterimageAlpha(clone);
        }

        void StepIkkiAfterimages()
        {
            if (lastAfterimageStepFrame == Time.frameCount) return;
            lastAfterimageStepFrame = Time.frameCount;
            const float fadePerSec = 0.72f / 0.95f; // ~0.95 s smooth fade matching WC3's 13 steps x 0.08 s.
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                if (!c.Active || c.Root == null) continue;

                if ((uint)c.OwnerEntryIndex < (uint)entries.Count)
                {
                    var ownerEntry = entries[c.OwnerEntryIndex];
                    if (!ownerEntry.Transform.gameObject.activeSelf)
                    {
                        c.Active = false;
                        c.Root.SetActive(false);
                        continue;
                    }
                }

                float scale = c.OwnerEntryIndex >= 0 ? ResolveUnitClock(c.OwnerEntryIndex) : c.TimeScale * ViewClock.GlobalTimeScale;
                float dt = Time.deltaTime * scale;
                if (c.FreezeRemaining > 0f)
                {
                    float animStep = Mathf.Min(dt, c.FreezeRemaining);
                    c.AnimTime += animStep * c.AnimRate;
                    c.FreezeRemaining -= dt;
                    SampleAfterimagePose(c);
                }
                c.Alpha -= fadePerSec * dt;
                if (c.Alpha <= 0.005f)
                {
                    c.Active = false;
                    c.Root.SetActive(false);
                    continue;
                }
                ApplyAfterimageAlpha(c);
            }
        }

        static void SampleAfterimagePose(IkkiAfterimageClone c)
        {
            if (c.Animation == null || string.IsNullOrEmpty(c.Clip)) return;
            var state = c.Animation[c.Clip] ?? c.Animation["walk"];
            if (state == null) return;
            float sampleTime = state.length > 0f ? Mathf.Repeat(c.AnimTime, state.length) : c.AnimTime;
            c.Bodygroups?.ApplyAt(state.clip, sampleTime);
            state.enabled = true;
            state.weight = 1f;
            state.time = sampleTime;
            c.Animation.Sample();
            state.enabled = false;
        }

        void ApplyAfterimageAlpha(IkkiAfterimageClone c)
        {
            if (block == null) block = new MaterialPropertyBlock();
            block.Clear();
            block.SetColor(AfterimageTintId, new Color(1.15f, 1.18f, 1.25f, 1f));
            block.SetFloat(AfterimageAlphaId, c.Alpha);
            for (int r = 0; r < c.Renderers.Length; r++)
                if (c.Renderers[r] != null) c.Renderers[r].SetPropertyBlock(block);
        }

        Material GetOrCreateAfterimageMaterial(Material source)
        {
            if (source == null) return null;
            if (ikkiAfterimageMaterials.TryGetValue(source, out var hit) && hit != null) return hit;
            var m = new Material(ikkiAfterimageShader) { name = "Ikki afterimage " + source.name };
            m.EnableKeyword("_MODE_TEXTURED");
            if (source.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", source.GetTexture("_BaseMap"));
            if (source.HasProperty("_BaseColor")) m.SetColor("_ColorTint", source.GetColor("_BaseColor"));
            m.SetFloat("_TexAlpha", 0f);
            m.SetShaderPassEnabled("SRPDefaultUnlit", true);
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.One);
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return ikkiAfterimageMaterials[source] = m;
        }

        void HideIkkiAfterimagesFor(int entryIndex)
        {
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                if (c.Active && c.OwnerEntryIndex == entryIndex && c.Root != null)
                {
                    c.Active = false;
                    c.Root.SetActive(false);
                }
            }
        }

        void HideAllIkkiAfterimages()
        {
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
            {
                var c = ikkiAfterimagePool[i];
                c.Active = false;
                if (c.Root != null && c.Root.activeSelf) c.Root.SetActive(false);
            }
        }

        void DisposeIkkiAfterimages()
        {
            for (int i = 0; i < ikkiAfterimagePool.Count; i++)
                if (ikkiAfterimagePool[i].Root != null) Destroy(ikkiAfterimagePool[i].Root);
            ikkiAfterimagePool.Clear();
            foreach (var m in ikkiAfterimageMaterials.Values) if (m != null) Destroy(m);
            ikkiAfterimageMaterials.Clear();
        }

        static void EnsureIkkiHandEffect(ref VfxPlayer.Effect fx, Transform handBone, Transform fallback, int unitId, float dashScale)
        {
            if (fx == null || !fx.IsAlive)
            {
                bool isBone = handBone != null;
                var at = isBone ? handBone : fallback;
                fx = VfxPlayer.Play(AbilityVisual.IkkiFHandEffect, at.position, at.rotation, boneAttachment: isBone);
                if (fx != null)
                {
                    fx.BindClock(unitId, dashScale);
                    fx.Scale = 1f;
                    fx.Attachment = at;
                    fx.AttachmentIsBone = isBone;
                }
            }
            if (fx != null) fx.ClockMultiplier = dashScale;
        }

        void EndIkkiBoostEffect(ref VfxPlayer.Effect fx, Unit unit, int targetId, bool destroyImmediate)
        {
            if (fx == null) return;
            if (fx.IsAlive)
            {
                if (destroyImmediate || unit == null) fx.Destroy();
                else
                {
                    fx.ClockMultiplier = 1f;
                    fx.Stop();
                    timedEffects.Add(new TimedEffect
                    {
                        Effect = fx,
                        Attachment = fx.Attachment,
                        ClockUnitId = unit.Id,
                        TargetId = targetId,
                        Remaining = 3.0f,
                        DestroyImmediate = false,
                    });
                }
            }
            fx = null;
        }

        void ClearIkkiCombatBoost(Entry e)
        {
            e.IkkiFCastHand?.Destroy(); e.IkkiFCastHand = null;
            e.IkkiBoostLeftHand?.Destroy(); e.IkkiBoostLeftHand = null;
            e.IkkiBoostRightHand?.Destroy(); e.IkkiBoostRightHand = null;
            e.IkkiAfterimageAccum = 0f;
            e.IkkiAfterimageHasPos = false;
        }

        // WC3 htyh2222.mdx RIBB on bone_weapon: RibbonBlur1.blp additive trail keyed by KRVS on swing clips.
        // shortcut: htyh2222.mdx stores LifeSpan=0; we use 0.25 s (matching other WC3 sword heroes' 0.30 s trails).
        void ShowIkkiSwordRibbon(Entry e, Unit unit, bool hidden)
        {
            if (e.Sword == null || e.SwordTip == null) return;
            if (unit.LastTeleportTick < e.SeenTeleportTick) e.SeenTeleportTick = unit.LastTeleportTick;
            if (unit.LastTeleportTick > e.SeenTeleportTick)
            {
                e.SeenTeleportTick = unit.LastTeleportTick;
                e.IkkiSwordRibbon?.BreakStrip();
            }
            if (hidden || e.MeshHidden)
            {
                if (e.IkkiSwordRibbon != null)
                {
                    e.IkkiSwordRibbon.Emitting = false;
                    e.IkkiSwordRibbon.Clear();
                }
                return;
            }
            if (e.IkkiSwordRibbon == null || !e.IkkiSwordRibbon.IsAlive)
                e.IkkiSwordRibbon = VfxPlayer.CreateBladeRibbon(e.Sword, e.SwordTip);
            if (e.IkkiSwordRibbon == null) return;

            if (!unit.IsAlive)
            {
                e.IkkiSwordRibbon.TimeScale = unit.TimeScale;
                e.IkkiSwordRibbon.Emitting = false;
                return;
            }

            float normTime = 0f;
            float animSpeed = 0f;
            if (e.Animation != null && !string.IsNullOrEmpty(e.Clip))
            {
                var state = e.Animation[e.Clip];
                if (state != null)
                {
                    if (state.length > 0f)
                    {
                        float t = state.wrapMode == WrapMode.Loop ? Mathf.Repeat(state.time, state.length) : state.time;
                        normTime = Mathf.Clamp01(t / state.length);
                    }
                    if (state.speed > 0f) animSpeed = state.speed;
                }
            }
            // WC3 SetUnitTimeScale speeds up the model's RIBB along with its animation (e.g. 1.5x Q under F);
            // keep unit/dash clock floor so frozen-pose dashes (W spell_two) still advance smoothly.
            float baseClock = unit.TimeScale * (unit.Dash?.Clock.Scale ?? 1f);
            e.IkkiSwordRibbon.TimeScale = Mathf.Max(baseClock, animSpeed);

            // IkkiFF reuses spell_channel_two at slow rates (windup 0.05, strike 0.70, hold 0): emit on the actual strike dash only.
            var ffStage = IkkiFF.Of(unit)?.Stage ?? BoostDashStage.None;
            e.IkkiSwordRibbon.Emitting = ffStage != BoostDashStage.None
                ? ffStage == BoostDashStage.Strike
                : ShouldEmitIkkiSwordRibbon(e.Clip, normTime);
        }

        internal static bool ShouldEmitIkkiSwordRibbon(string clip, float normalizedTime)
        {
            if (string.IsNullOrEmpty(clip)) return false;
            return clip switch
            {
                "attack_1" => normalizedTime >= 10f / 1210f && normalizedTime < 0.995f,
                "attack_2" or "spell_ready" or "spell_three" or "spell_four" or "spell_four_old" => normalizedTime < 0.995f,
                "spell_two" => normalizedTime < 468f / 1010f,
                "spell_channel_two" => normalizedTime >= 0.198f,
                "spell_one" or "spell_channel_three" or "new_3" => true,
                _ => false,
            };
        }
    }
}
