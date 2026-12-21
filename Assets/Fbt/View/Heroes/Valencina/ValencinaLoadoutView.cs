using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Valencina: base clips, skill clips tied to the kit's hit moments, the rhythm glint and the effects.
    /// The clips have more cuts than the kit has hits; the times below are the cuts that carry the damage.
    /// </summary>
    internal sealed class ValencinaLoadoutView : IUnitLoadoutView
    {
        const float WalkClipSpeed = 320f, RunClipSpeed = 450f, RunFrom = 385f;
        const string SpinClip = "skill_1_q1", PierceClip = "skill_1_q2", ConiglioClip = "skill_2_w", CervoClip = "skill_3_d", BlastClip = "skill_4_f",
            ElefanteClip = "skill_5_r", DisposalClip = "skill_6_g";
        const float SpinHit = 0.23f, SpinHold = 0.76f, SpinFollowThrough = 0.32f;
        const float PierceStart = 0.92f, PierceHit = 1.23f, PierceLock = 0.2f;
        // Coniglio: the first full turn is the windup, the low turn is the pass. The clip holds one pose between 0.365 and
        // 0.53 s, so the jump over it does not show. The thrust is the pass back.
        const float RingFrom = 0.17f, RingTo = 0.365f, LowRingFrom = 0.53f, LowRingHit = 0.68f, LowRingLock = 0.2f;
        const float ReturnFrom = 1.05f, ReturnHit = 1.30f;
        // Blast a Hole: the thrust stays in the target and holds until the trigger at 0.60. After each shot she slides side-on
        // and waits there for the next press. The second thrust is settled in the target at 1.20, the saber cuts at 2.13.
        const float DrawTo = 0.17f, BlastHold = 0.53f, TriggerFrom = 0.56f, BlastWait = 0.98f, BlastMissLock = 0.25f;
        const float Thrust2Hit = 1.20f, Thrust2Wait = 1.66f, FinishFrom = 1.69f, FinishHit = 2.13f;
        // Elefante: the saber to the floor (hit 1), the heavy thrust (2) and the round that drives it deeper while she waits, the
        // turn with the first cuts of the chain (3), the rest of the chain up to the heavy cut (4). The cuts between carry no damage.
        const float ElefanteHit = 0.33f, ElefanteHold = 0.50f, Elefante2From = 0.53f, Elefante2Hit = 0.63f, Elefante2Shot = 0.80f, Elefante2Hold = 1.50f;
        const float Elefante3Hit = 1.98f, Elefante3Hold = 2.12f, Elefante4Hit = 3.13f, ElefanteStance = 3.30f;
        // Disposal: its clip times live with its effects (ValencinaFx.DisposalStart, DisposalHit, DisposalHold). After the trigger
        // she stays in the pose for a moment.
        const float DisposalEndLock = 0.3f, DisposalShake = 18f, DisposalDryShake = 9f, DisposalShakeSeconds = 0.4f;
        const float ShotShake = 12f, ShotShakeSeconds = 0.3f;
        const float PoseSettleSeconds = 0.22f;
        // The clips end in a deep lunge: standing up from it takes longer than breaking into a run.
        const float StandUpSeconds = 0.28f;
        // Cervo: the lunge, then per hit the first windup frame, the cut and the clip's own held pose. The cuts at
        // 0.55 and 1.48 s carry nothing in the kit and are skipped.
        const float LungeFrom = 0.20f, LungeHold = 0.34f;
        static readonly float[] CervoFrom = { 0.60f, 0.93f, 1.84f };
        static readonly float[] CervoCut = { 0.79f, 1.08f, 1.98f };
        static readonly float[] CervoHold = { 0.88f, 1.38f, 2.10f };

        Transform hand;
        bool handSearched, walkedOff, shotFired, readSlashFelt;

        ValencinaFx fx;
        float fxRate = 1f;
        bool poseDrivingFxRate;
        ValencinaStrike lastStrike;
        bool lastSpent;
        int lastStreak; // counted by presses: the running strike is in it
        int cervoBlow;
        ValencinaCue pendingShot; // strike of F, R or G whose trigger or landing is not drawn yet
        bool shotDashSeen;
        float drumShare; // of the drum, what the last strike of G fires
        float tailFrom; // clip time at which the end of the last strike began
        bool cervoShown, deathShown;
        System.Numerics.Vector2 lastTearPos;
        int lastTearUnitId = -1;
        float tearFxTimer;

        ValencinaBones bones;
        bool bonesSearched;
        int seenEye;
        readonly ValencinaForesight foresight = new ValencinaForesight();
        readonly ValencinaAudio audio = new ValencinaAudio();

        public void MarkSeen(Simulation drawnWorld, Unit unit, Entry e, bool resetActive)
        {
            audio.MarkSeen(unit, resetActive);
            walkedOff = false;
            if (!resetActive) return;
            pendingShot = ValencinaCue.None;
            fxRate = 1f;
            poseDrivingFxRate = false;
            tearFxTimer = 0f;
            lastTearUnitId = -1;
            fx?.Clear();
        }

        public void Cleanup(UnitViews owner, Entry e, int entryIndex, bool dropTimed)
        {
            audio.Cleanup(e);
            fx?.Dispose();
            fx = null;
            hand = null;
            bones = null;
            handSearched = bonesSearched = walkedOff = poseDrivingFxRate = false;
            fxRate = 1f;
            tearFxTimer = 0f;
            lastTearUnitId = -1;
            pendingShot = ValencinaCue.None;
        }

        public bool IsComboMusicActive => audio.MusicActive;
        public bool IsPassiveHeroMusic => true;
        // Her clips are made at the real times of the two cuts; the saber is back in the scabbard and she stands at 0.92.
        public bool TryResolveBasicAttackAnim(Unit unit, Animation anim, bool toggle, out string clip, out float rate, out float duration)
        {
            clip = toggle ? "attack_1" : "attack_2";
            rate = 1f;
            duration = 0.92f;
            return true;
        }

        public void OnAttackStart(UnitViews owner, Unit unit, int variant, float pace)
        {
            if (ValencinaD.Of(unit) is not ValencinaD d) return;
            fxRate = pace;
            Fx(owner).PlayBasic(variant, d.Overheated);
        }

        public void OnPauseChanged(UnitViews owner, Entry e, bool paused) => audio.OnPauseChanged(paused);

        // The blades are out only during skills and attacks, also in combat.
        public string ResolveIdleClip(Simulation world, Unit unit, Animation anim) => "stand";

        public string ResolveWalkClip(Simulation world, Unit unit, Animation anim, out float speedMult)
        {
            float speed = unit != null ? unit.CurrentMoveSpeed : WalkClipSpeed;
            bool run = speed >= RunFrom;
            speedMult = Mathf.Clamp(speed / (run ? RunClipSpeed : WalkClipSpeed), 0.6f, 1.6f);
            return run ? "run" : "walk";
        }

        public bool SnapsTurn(Unit unit) =>
            unit.Casting is ValencinaQ or ValencinaPass || unit.Dash != null
            || (ValencinaD.Of(unit) is ValencinaD d && d.Stage != ValencinaCervoStage.None && d.Stage != ValencinaCervoStage.Open);

        public void OnCastStart(UnitViews owner, Entry e, Unit unit, int abilityIndex, bool hidden)
        {
            if (abilityIndex < 0 || abilityIndex >= unit.Abilities.Count) return;
            var ability = unit.Abilities[abilityIndex];
            audio.OnCastStart(owner, e, unit, ability, hidden);
            float cast = ability.CastTimeFor(unit);
            if (ability is ValencinaQ)
            {
                float rate = SpinHit / Mathf.Max(0.05f, cast);
                PlayActionClipAt(e, unit, SpinClip, 0f, cast + SpinFollowThrough, rate, -1f, fade: 0.05f);
                StartFx(owner, unit, rate, golden: false)?.PlayQ1(lastStrike, lastSpent);
            }
            else if (ability is ValencinaW)
            {
                float rate = (RingTo - RingFrom) / Mathf.Max(0.05f, cast);
                PlayActionClipAt(e, unit, ConiglioClip, RingFrom, cast, rate, -1f, fade: 0.05f);
                StartFx(owner, unit, rate, golden: false)?.PlayW(lastStrike, lastSpent, RingFrom);
            }
            else if (ability is ValencinaQRecast q2)
            {
                float rate = PlayThrust(e, unit, q2, cast, PierceClip, PierceStart, PierceHit);
                StartFx(owner, unit, rate, q2.Golden)?.PlayQ2(lastStrike, lastSpent);
            }
            else if (ability is ValencinaWRecast w2)
            {
                float rate = PlayThrust(e, unit, w2, cast, ConiglioClip, ReturnFrom, ReturnHit);
                StartFx(owner, unit, rate, w2.Golden)?.PlayWReturn(lastStrike, lastSpent, ReturnFrom);
            }
            else if (ability is ValencinaF)
            {
                fxRate = 1f;
                PlayActionClipAt(e, unit, BlastClip, 0f, cast, DrawTo / Mathf.Max(0.05f, cast), -1f, fade: 0.05f);
            }
            else if (ability is ValencinaR)
            {
                fxRate = 1f;
                PlayActionClipAt(e, unit, ElefanteClip, 0f, cast, DrawTo / Mathf.Max(0.05f, cast), -1f, fade: 0.05f);
            }
            else if (ability is ValencinaG)
            {
                float rate = (ValencinaFx.DisposalStart[0] - ValencinaFx.DisposalDrawStart) / Mathf.Max(0.05f, cast);
                PlayActionClipAt(e, unit, DisposalClip, ValencinaFx.DisposalDrawStart, cast, rate, -1f, fade: 0.05f);
                StartFx(owner, unit, rate, golden: false)?.PlayDisposalDraw(lastStrike);
            }
            else if (ability is ValencinaSeriesStrike { Series: ValencinaG } cut)
            {
                int i = cut.Number - 1;
                float rate = PlayThrust(e, unit, cut, cast, DisposalClip, ValencinaFx.DisposalStart[i], ValencinaFx.DisposalHit[i]);
                pendingShot = ValencinaCue.None;
                var effects = StartFx(owner, unit, rate, cut.Golden);
                if (!cut.EmptiesDrum) effects?.PlayDisposal(cut.Number, lastStrike, lastSpent);
                else if (ValencinaD.Of(unit) is ValencinaD d) drumShare = d.Drum / (float)Mathf.Max(1, d.DrumMax);
            }
            else if (ability is ValencinaSeriesStrike next)
            {
                bool blast = next.Series is ValencinaF;
                var (from, hit) = (blast, next.Number) switch
                {
                    (true, 2) => (BlastWait, Thrust2Hit),
                    (true, _) => (FinishFrom, FinishHit),
                    (false, 2) => (Elefante2From, Elefante2Hit),
                    (false, 3) => (Elefante2Hold, Elefante3Hit),
                    _ => (Elefante3Hold, Elefante4Hit),
                };
                float rate = PlayThrust(e, unit, next, cast, blast ? BlastClip : ElefanteClip, from, hit);
                pendingShot = ValencinaCue.None;
                var effects = StartFx(owner, unit, rate, next.Golden, next.Shoots);
                if (blast) effects?.PlayBlast(next.Number, lastStrike, lastSpent);
                else effects?.PlayElefante(next.Number, lastStrike, lastSpent);
            }
        }

        /// <summary>The thrust lands a third of the way into the pass; returns the rate of the clip.</summary>
        static float PlayThrust(Entry e, Unit unit, ValencinaPass ability, float cast, string clip, float from, float hit)
        {
            float pass = ability.DashDistance / ability.DashSpeed;
            float rate = (hit - from) / Mathf.Max(0.05f, cast + pass / 3f);
            PlayActionClipAt(e, unit, clip, from, cast + pass + PierceLock, rate, -1f, ignoresStun: ability.AlwaysUnbreakable, fade: 0.05f);
            return rate;
        }

        // The flash comes before the blow is struck, so the round it will spend is read from the drum. In overheat only shots fire, and for free.
        ValencinaFx StartFx(UnitViews owner, Unit unit, float rate, bool golden, bool shoots = false)
        {
            var d = ValencinaD.Of(unit);
            if (d == null) return null;
            fxRate = rate;
            NoteStrike(d, golden, d.Overheated ? shoots : (golden || shoots) && d.Drum > 0);
            return Fx(owner);
        }

        ValencinaFx Fx(UnitViews owner) => fx ??= new ValencinaFx(owner.transform) { Streak = lastStreak };

        void NoteStrike(ValencinaD d, bool golden, bool spent)
        {
            lastStrike = d.Overheated ? ValencinaStrike.Overheat : golden ? ValencinaStrike.Golden : ValencinaStrike.Normal;
            lastSpent = spent;
            lastStreak = d.Streak;
            if (fx != null) fx.Streak = lastStreak;
        }

        public void OnSimEvent(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (ev.Kind == SimEventKind.CastCancel)
            {
                pendingShot = ValencinaCue.None;
                fxRate = 1f;
                fx?.Cancel();
            }
            audio.OnSimEvent(owner, e, unit, in ev, hidden);
        }

        static Vector3 Chest(Vector3 ground, Vector3 direction) => ground + Vector3.up * 1.15f - direction * 0.35f;

        /// <summary>Every confirmed strike comes here, arcs included; the cross stays where it landed.</summary>
        public void OnDashHit(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count) return;
            var ability = unit.Abilities[ev.AbilityIndex];
            audio.OnDashHit(owner, e, unit, ability, in ev, hidden);
            // G flies on through a Master: its landings belong to the hero that stops it.
            bool flewThrough = ability is ValencinaG or ValencinaSeriesStrike { Series: ValencinaG }
                && !(ev.SecondaryId >= 0 && ev.SecondaryId < owner.entries.Count && owner.entries[ev.SecondaryId].CurrentUnit is { Kind: UnitKind.Hero });
            // The trigger is pulled in the target: both cameras feel the shot.
            if (!flewThrough && (own || (owner.boundClient != null && ev.SecondaryId == owner.boundClient.OwnUnitId)))
            {
                bool heavy = ability is ValencinaSeriesStrike { TremorBursts: > 0 };
                if (ability is ValencinaPass { EmptiesDrum: true }) FollowCamera.Shake(drumShare > 0f ? DisposalShake : DisposalDryShake, DisposalShakeSeconds);
                else if (shotFired && ability is ValencinaPass { Shoots: true }) FollowCamera.Shake(heavy ? 15f : ShotShake, ShotShakeSeconds);
                else if (heavy) FollowCamera.Shake(9f, 0.22f);
            }
            var blow = BlowOf(ability);
            if (!flewThrough && ability is ValencinaPass { EmptiesDrum: true })
                PlayActionClipAt(e, unit, DisposalClip, ValencinaFx.DisposalHit[4], DisposalEndLock, 1f, -1f, ignoresStun: true);
            if (!flewThrough && blow != ValencinaCue.None && blow == pendingShot) DrawShot(unit, hidden);
            if (hidden || fx == null || ability is ValencinaE) return; // the dash after a read marks its hit by its own cue
            var ground = WorldScale.ToWorld(ev.Position);
            var direction = ground - e.Transform.position;
            direction.y = 0f;
            direction = direction.sqrMagnitude > 1e-4f ? direction.normalized : e.Transform.forward;
            fx.Hit(Chest(ground, direction), ground.y, direction, lastStrike,
                blow >= ValencinaCue.Disposal1 ? ValencinaFx.DisposalPower[blow - ValencinaCue.Disposal1]
                    : blow >= ValencinaCue.Elefante1 ? ValencinaFx.ElefantePower[blow - ValencinaCue.Elefante1]
                    : blow >= ValencinaCue.Blast1 ? ValencinaFx.BlastPower[blow - ValencinaCue.Blast1]
                    : ability is ValencinaD ? ValencinaFx.CervoPower[cervoBlow] : 1f);
        }

        /// <summary>The cue of a strike of F, R or G; None = another ability.</summary>
        static ValencinaCue BlowOf(Ability ability) => ability switch
        {
            ValencinaF => ValencinaCue.Blast1,
            ValencinaR => ValencinaCue.Elefante1,
            ValencinaG => ValencinaCue.Disposal1,
            ValencinaSeriesStrike s => (ValencinaCue)((int)BlowOf(s.Series) + s.Number - 1),
            _ => ValencinaCue.None,
        };

        /// <summary>The trigger of F, R or G (for the first four strikes of G their landing), once per strike: on its hit, or at the end of one that met nobody.</summary>
        void DrawShot(Unit unit, bool hidden)
        {
            var blow = pendingShot;
            pendingShot = ValencinaCue.None;
            if (hidden || fx == null) return;
            fxRate = 1f;
            if (blow == ValencinaCue.Disposal5) fx.PlayDisposalShot(lastStrike, drumShare);
            else if (blow >= ValencinaCue.Disposal1)
            {
                // The rest of the piece runs with the scale, like the pose she holds meanwhile.
                fxRate = ValencinaD.Of(unit)?.RhythmRate ?? 1f;
                fx.LandDisposal(blow - ValencinaCue.Disposal1 + 1, lastStrike, lastSpent);
            }
            else if (blow >= ValencinaCue.Elefante1) fx.PlayElefanteShot(blow - ValencinaCue.Elefante1 + 1, lastStrike, shotFired);
            else fx.PlayBlastShot(blow - ValencinaCue.Blast1 + 1, lastStrike, shotFired);
        }

        // A thrust without a hit: the spent round still goes off where she stopped, unless she was stunned out of it. No stun
        // breaks a lunge of R or a strike of G, and their blows are finished by the same call with an empty drum too.
        void StepPendingShot(Unit unit, bool hidden)
        {
            if (pendingShot == ValencinaCue.None) return;
            bool unbroken = pendingShot >= ValencinaCue.Elefante1;
            if (!unit.IsAlive || (unit.IsStunned && !unbroken))
            {
                pendingShot = ValencinaCue.None;
                fx?.Cancel();
            }
            else if (unit.Dash != null) shotDashSeen = true;
            else if (shotDashSeen && pendingShot >= ValencinaCue.Disposal1 && pendingShot < ValencinaCue.Disposal5) pendingShot = ValencinaCue.None;
            else if (shotDashSeen && (shotFired || unbroken)) DrawShot(unit, hidden);
        }

        /// <summary>Cervo and the waits of F, R and G are posed by their own clocks; any other skill clip ends here: at once when she walks, softly when she stands.</summary>
        public bool StepHeroView(UnitViews owner, Entry e, int entryIndex, Simulation drawnWorld, Unit unit, bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed)
        {
            bool sameTeam = ownUnit != null && unit != null && unit.Team == ownUnit.Team;
            bool lenStealthEnemy = !sameTeam && unit != null && drawnWorld != null && drawnWorld.HasLenStealth(unit);
            audio.Step(owner, e, unit, hidden, lenStealthEnemy);
            poseDrivingFxRate = false;
            if (StepSkillPose(e, unit, unitSpeed, hidden))
            {
                poseDrivingFxRate = true;
                return true;
            }
            if (unit == null || !unit.IsAlive || unit.Casting != null || unit.Dash != null || e.Clip == null || !e.Clip.StartsWith("skill_", System.StringComparison.Ordinal)) return false;
            if (Walks(unit, unitSpeed)) ClearActionClip(e); // a held pose must not slide over the ground
            // After a missed press she stays open in the end of her strike.
            else if (e.ActionRemaining <= 0f && unit.LockRemaining <= 0f && unitSpeed <= RunThreshold && e.Animation != null && e.Animation["stand"] is { } stand)
            {
                e.Clip = "stand";
                e.Bodygroups?.ApplyAt(stand.clip, 0f);
                e.Animation.CrossFade("stand", ViewClock.ScaledCrossFade(StandUpSeconds, unit.TimeScale));
            }
            return false;
        }

        // Right after a pass the model still glides to its place, so speed alone is not walking: it takes an order.
        static bool Walks(Unit unit, float unitSpeed) =>
            unit.MoveTarget.HasValue && unitSpeed > RunThreshold && unit.Casting == null && unit.Dash == null && unit.LockRemaining <= 0f && !unit.IsStunned;

        bool StepSkillPose(Entry e, Unit unit, float unitSpeed, bool hidden)
        {
            var d = ValencinaD.Of(unit);
            bool cervo = d != null && unit.IsAlive && d.Stage != ValencinaCervoStage.None;
            if (cervoShown && !cervo && (!unit.IsAlive || unit.IsStunned)) fx?.Cancel();
            cervoShown = cervo;
            if (unit != null) StepPendingShot(unit, hidden);
            if (d == null || !unit.IsAlive)
            {
                // The rest of a strike must not play on over the body.
                if (!deathShown) fx?.Cancel();
                deathShown = true;
                walkedOff = false;
                return false;
            }
            deathShown = false;
            if (!cervo) return StepSeriesPose(e, unit, unitSpeed);
            if (d.Stage != ValencinaCervoStage.Open) walkedOff = false;
            int hit = Mathf.Clamp(d.CervoHit, 1, ValencinaD.CervoHits) - 1;
            float clipTime;
            switch (d.Stage)
            {
                case ValencinaCervoStage.Lunge:
                    clipTime = Mathf.Lerp(LungeFrom, LungeHold, d.CervoElapsed * d.LungeSpeed / d.LungeDistance);
                    break;
                case ValencinaCervoStage.Windup:
                    NoteStrike(d, d.PressGolden, d.PressGolden && d.Drum > 0);
                    fx?.Settle(lastStrike, lastSpent);
                    clipTime = Mathf.Lerp(CervoFrom[hit], CervoCut[hit],
                        1f - d.StageRemaining / Mathf.Max(0.01f, d.HitWindup(d.CervoHit)));
                    break;
                case ValencinaCervoStage.Open:
                    // The free pass of a read flies in its own clip; the series waits under it.
                    if (unit.Dash != null) return false;
                    float waited = d.ChainSeconds(d.ChainWindow) - d.StageRemaining;
                    walkedOff |= Walks(unit, unitSpeed) || unit.AttackSwingRemaining > 0f;
                    if (walkedOff) return false;
                    clipTime = hit == 0 ? LungeHold : Settle(CervoCut[hit - 1], CervoHold[hit - 1], waited / PoseSettleSeconds);
                    break;
                default:
                    clipTime = Settle(CervoCut[hit], CervoHold[hit], (d.StanceDuration - d.StageRemaining) / PoseSettleSeconds);
                    break;
            }
            fxRate = 1f; // a free pass of E inside the series leaves its own
            fx?.PoseCervo(clipTime);
            SampleClipAt(e, CervoClip, clipTime);
            return true;
        }

        // Between the presses of F, R and G: the shot, the slide after it, then the held stance; after the last lunge of R its low stance.
        bool StepSeriesPose(Entry e, Unit unit, float unitSpeed)
        {
            int index = unit.LastDashAbility;
            var last = index >= 0 && index < unit.Abilities.Count ? unit.Abilities[index] : null;
            var series = last as ValencinaSeries ?? (last as ValencinaSeriesStrike)?.Series;
            if (unit.Casting != null || unit.Dash != null)
            {
                walkedOff = false; // each strike is waited out in its own pose
                return false;
            }
            if (last is ValencinaSeriesStrike { StanceDuration: > 0f } ended && unit.LockRemaining > 0f)
            {
                fxRate = 1f;
                SampleClipAt(e, ElefanteClip, Settle(Elefante4Hit, ElefanteStance, (ended.StanceDuration - unit.LockRemaining) / PoseSettleSeconds));
                return true;
            }
            var d = ValencinaD.Of(unit);
            if (series == null || series.RecastRemaining <= 0f)
            {
                walkedOff = false;
                return StepPairPose(e, unit, unitSpeed, d);
            }
            float waited = d.ChainSeconds(series.RecastWindow) - series.RecastRemaining;
            walkedOff |= Walks(unit, unitSpeed) || unit.AttackSwingRemaining > 0f;
            if (walkedOff) return false;
            if (series is ValencinaG)
            {
                int struck = series.NextStrike - 2;
                PoseTail(e, d, DisposalClip, ValencinaFx.DisposalHit[struck], ValencinaFx.DisposalHold[struck], waited, series.NextZoneStart);
                fxRate = d.RhythmRate;
                return true;
            }
            bool blast = series is ValencinaF;
            var (from, hold) = (blast, series.NextStrike) switch
            {
                (true, 2) => (TriggerFrom, BlastWait),
                (true, _) => (Thrust2Hit, Thrust2Wait),
                (false, 2) => (ElefanteHit, ElefanteHold),
                (false, 3) => (Elefante2Shot, Elefante2Hold),
                _ => (Elefante3Hit, Elefante3Hold),
            };
            PoseTail(e, d, blast ? BlastClip : ElefanteClip, from, hold, waited, series.NextZoneStart);
            fxRate = 1f;
            return true;
        }

        // Q and W wait for their second press in the end of the first strike; any other clip (a step, an attack) ends the wait.
        bool StepPairPose(Entry e, Unit unit, float unitSpeed, ValencinaD d)
        {
            if (e.Clip != SpinClip && e.Clip != ConiglioClip) return false;
            if (Walks(unit, unitSpeed) || unit.AttackSwingRemaining > 0f || unit.IsStunned) return false;
            if (e.Clip == SpinClip && ValencinaQ.Of(unit) is ValencinaQ { RecastRemaining: > 0f } q)
                PoseTail(e, d, SpinClip, SpinHit, SpinHold, d.ChainSeconds(q.RecastWindow) - q.RecastRemaining, q.RecastZoneStart);
            else if (e.Clip == ConiglioClip && ValencinaW.Of(unit) is ValencinaW { RecastRemaining: > 0f } w)
                PoseTail(e, d, ConiglioClip, LowRingHit, ReturnFrom, d.ChainSeconds(w.RecastWindow) - w.RecastRemaining, w.RecastZoneStart);
            else return false;
            fxRate = d.RhythmRate;
            return true;
        }

        /// <summary>
        /// The end of a strike, up to the pose she waits in. It is over when the golden zone opens, so no golden press cuts it:
        /// a longer one plays faster. <paramref name="waited"/> runs with the scale, AF speeds both up alike.
        /// </summary>
        void PoseTail(Entry e, ValencinaD d, string clip, float from, float hold, float waited, float zoneStart)
        {
            var state = e.Animation != null ? e.Animation[clip] : null;
            // The strike itself may have played on past its blow: the end goes on from there, not back.
            if (state == null || e.Clip != clip) tailFrom = from;
            else if (e.ActionBaseRate > 0f) tailFrom = Mathf.Clamp(state.time, from, hold);
            float rate = d.Overheated ? 1f : Mathf.Max(1f, (hold - tailFrom) / Mathf.Max(0.05f, zoneStart));
            float clipTime = Mathf.Min(tailFrom + waited * rate, hold);
            fx?.PoseTail(clipTime);
            SampleClipAt(e, clip, clipTime);
        }

        static float Settle(float from, float to, float t)
        {
            t = 1f - Mathf.Clamp01(t);
            return Mathf.Lerp(from, to, 1f - t * t);
        }

        public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
        {
            if (ValencinaD.TryDecodeBurstCue(ev.SecondaryId, out int burstTargetId, out bool scorched))
            {
                var targetEntry = (uint)burstTargetId < (uint)owner.entries.Count ? owner.entries[burstTargetId] : null;
                bool visible = targetEntry?.Transform != null
                    ? (!targetEntry.HiddenByFog && !targetEntry.MeshHidden)
                    : owner.IsPointVisible(ev.Position);
                if (visible)
                {
                    var worldPos = targetEntry?.Transform != null ? targetEntry.Transform.position : WorldScale.ToWorld(ev.Position);
                    audio.OnTremorBurst(owner, targetEntry, worldPos, unit, scorched);
                    float head = targetEntry != null ? targetEntry.HeadHeight * 0.82f : 2.0f;
                    owner.AddCallout(burstTargetId, worldPos + Vector3.up * head, CombatCalloutKind.TremorBurst);
                }
                return;
            }
            var cue = ValencinaD.DecodeCue(ev.SecondaryId, out bool golden, out bool spent);
            audio.OnCue(owner, e, unit, cue, golden, spent, hidden);
            bool blast = cue == ValencinaCue.Blast1 || cue == ValencinaCue.Blast2, elefante = cue >= ValencinaCue.Elefante1 && cue <= ValencinaCue.Elefante4;
            bool disposal = cue >= ValencinaCue.Disposal1 && cue <= ValencinaCue.Disposal5;
            if (blast || elefante) shotFired = spent;
            if (blast || disposal || (elefante && cue != ValencinaCue.Elefante4))
            {
                pendingShot = cue;
                shotDashSeen = false;
            }
            bool pass = blast || elefante || disposal || cue == ValencinaCue.Blast3 || cue == ValencinaCue.Pierce || cue == ValencinaCue.Coniglio1 || cue == ValencinaCue.Coniglio2;
            if ((pass || cue == ValencinaCue.Spin) && ValencinaD.Of(unit) is ValencinaD d)
            {
                NoteStrike(d, golden, spent);
                if (!hidden) fx?.Settle(lastStrike, lastSpent);
            }
            else if ((cue == ValencinaCue.Lunge || (cue >= ValencinaCue.Cervo1 && cue <= ValencinaCue.Cervo3)) && ValencinaD.Of(unit) is ValencinaD cervo)
            {
                cervoBlow = cue == ValencinaCue.Lunge ? 0 : cue - ValencinaCue.Cervo1 + 1;
                NoteStrike(cervo, golden, spent);
                if (cervoBlow > 0 && !hidden) fx?.Settle(lastStrike, lastSpent);
            }
            if (own && cue == ValencinaCue.Cervo3) FollowCamera.Shake(golden ? 9f : 6f, 0.2f);
            else if (own && cue == ValencinaCue.Tear) FollowCamera.Shake(17f, 0.3f);
            else if (own && golden) FollowCamera.Shake(5f, 0.14f);
            // The clip runs in the fog too: she may come out of it inside the pass.
            var effects = hidden ? null : Fx(owner);
            if (cue == ValencinaCue.Coniglio1 && ValencinaW.Of(unit) is ValencinaW w)
            {
                // The free pass after a read is longer than a cast one.
                float seconds = unit.Dash?.Params.Duration ?? w.DashDistance / w.DashSpeed;
                float rate = (LowRingHit - LowRingFrom) / Mathf.Max(0.05f, seconds * 0.5f);
                PlayActionClipAt(e, unit, ConiglioClip, LowRingFrom, seconds + LowRingLock, rate, -1f);
                fxRate = rate;
                effects?.PlayW(lastStrike, lastSpent, LowRingFrom);
            }
            else if (cue == ValencinaCue.Blast1 && ValencinaF.Of(unit) is ValencinaF f)
            {
                float seconds = f.DashDistance / f.DashSpeed;
                float rate = (BlastHold - DrawTo) / seconds;
                PlayActionClipAt(e, unit, BlastClip, DrawTo, seconds + BlastMissLock, rate, -1f);
                fxRate = rate;
                effects?.PlayBlast(1, lastStrike, lastSpent);
            }
            else if (cue == ValencinaCue.Elefante1 && ValencinaR.Of(unit) is ValencinaR r)
            {
                float seconds = r.DashDistance / r.DashSpeed;
                fxRate = (ElefanteHit - DrawTo) / seconds;
                PlayActionClipAt(e, unit, ElefanteClip, DrawTo, seconds + BlastMissLock, fxRate, -1f, ignoresStun: true);
                effects?.PlayElefante(1, lastStrike, lastSpent);
            }
            else if (cue == ValencinaCue.Disposal1 && ValencinaG.Of(unit) is ValencinaG g)
            {
                float seconds = g.DashDistance / g.DashSpeed;
                fxRate = (ValencinaFx.DisposalHit[0] - ValencinaFx.DisposalStart[0]) / seconds;
                PlayActionClipAt(e, unit, DisposalClip, ValencinaFx.DisposalStart[0], seconds + g.EmptyStance, fxRate, -1f, ignoresStun: true);
                effects?.PlayDisposal(1, lastStrike, false);
            }
            else if (cue == ValencinaCue.ReadSlash && unit.FindAbility<ValencinaE>() is ValencinaE read)
            {
                // The piercing pass of Q2 at its own pace, entered so late that the thrust meets the target.
                float seconds = unit.Dash?.Params.Duration ?? read.SlashRange / read.SlashSpeed;
                float start = ValencinaFx.ReadSlashStart(seconds);
                readSlashFelt = false;
                fxRate = 1f;
                PlayActionClipAt(e, unit, PierceClip, start, seconds + PierceLock, fxRate, -1f, fade: 0.05f);
                effects?.PlayReadSlash(ValencinaD.Of(unit)?.Overheated == true, start);
            }
            else if (cue == ValencinaCue.ReadSlashMark)
            {
                // One per enemy in the way; the camera shakes once.
                if (own && !readSlashFelt) FollowCamera.Shake(9f, 0.22f);
                readSlashFelt = true;
                // Along the dash: drawn, she may already be past the target.
                var along = e.Transform.forward;
                effects?.HitReadSlash(Chest(WorldScale.ToWorld(ev.Position), along), along, ValencinaD.Of(unit)?.Overheated == true);
            }
            else if (cue == ValencinaCue.SlashMark1 || cue == ValencinaCue.SlashMark2 || cue == ValencinaCue.Again)
            {
                var ground = WorldScale.ToWorld(ev.Position);
                var toTarget = ground - e.Transform.position;
                toTarget.y = 0f;
                toTarget = toTarget.sqrMagnitude > 1e-4f ? toTarget.normalized : e.Transform.forward;
                effects?.HitBasic(Chest(ground, toTarget), toTarget, cue != ValencinaCue.SlashMark1, ValencinaD.Of(unit)?.Overheated == true);
            }
            else if (cue == ValencinaCue.Lunge)
            {
                fxRate = 1f;
                effects?.PlayCervo(lastStrike, lastSpent);
            }
            if (cue == ValencinaCue.Tear)
            {
                bool targetHidden = IsTargetHidden(owner, unit, ev.Position, out int tearTargetId);
                if (!targetHidden && !FollowCamera.BlackBackdropActive)
                {
                    lastTearPos = ev.Position;
                    lastTearUnitId = tearTargetId;
                    tearFxTimer = 0.55f;
                    var tearWorld = WorldScale.ToWorld(ev.Position);
                    Fx(owner).TearIncision(tearWorld + Vector3.up * 1.15f, Camera.main);
                    owner.AddCallout(unit.Id, tearWorld + Vector3.up * (e.HeadHeight * 0.78f), CombatCalloutKind.Incision);
                }
                return;
            }
            if (hidden) return;
            ShowStateCue(owner, e, unit, cue, in ev);
            if (golden && VfxPlayer.Play(AbilityVisual.ParryEffect, Hand(e).position, Quaternion.identity) is { } sparks)
            {
                // The golden strike has its own sound; the parry's bell is not hers.
                sparks.Muted = true;
                sparks.BindClock(unit.Id);
            }
            CombatCalloutKind? kind = cue switch
            {
                ValencinaCue.Evade or ValencinaCue.Slip => CombatCalloutKind.Evade,
                ValencinaCue.Graze => CombatCalloutKind.Graze,
                ValencinaCue.Read => CombatCalloutKind.Read,
                ValencinaCue.CounterWon => CombatCalloutKind.CounterHit,
                ValencinaCue.CounterTied => CombatCalloutKind.Clash,
                ValencinaCue.CounterLost => CombatCalloutKind.Pierce,
                ValencinaCue.Overheat => CombatCalloutKind.Overheat,
                ValencinaCue.Crit => CombatCalloutKind.Crit,
                _ => null,
            };
            // A crit is shown over the target, the rest over her.
            var under = cue == ValencinaCue.Crit ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
            if (kind is CombatCalloutKind shown)
                owner.AddCallout(unit.Id, under + Vector3.up * (e.HeadHeight * 0.78f), shown);
        }

        static bool IsTargetHidden(UnitViews owner, Unit caster, System.Numerics.Vector2 simPos, out int targetUnitId)
        {
            targetUnitId = -1;
            if (!owner.IsPointVisible(simPos)) return true;
            Entry nearest = null;
            float bestSq = 225f * 225f;
            for (int i = 0; i < owner.entries.Count; i++)
            {
                var entry = owner.entries[i];
                var u = entry?.CurrentUnit;
                if (u == null || u.Id == caster.Id || u.Kind != UnitKind.Hero) continue;
                float dx = u.Position.X - simPos.X, dy = u.Position.Y - simPos.Y;
                float sq = dx * dx + dy * dy;
                if (sq < bestSq) { bestSq = sq; nearest = entry; }
            }
            if (nearest?.CurrentUnit != null) targetUnitId = nearest.CurrentUnit.Id;
            return nearest != null && (nearest.HiddenByFog || nearest.MeshHidden);
        }

        /// <summary>Counter-hits and the flashes of the eye.</summary>
        void ShowStateCue(UnitViews owner, Entry e, Unit unit, ValencinaCue cue, in SimEvent ev)
        {
            switch (cue)
            {
                case ValencinaCue.CounterWon:
                case ValencinaCue.CounterTied:
                case ValencinaCue.CounterLost:
                    var outcome = cue == ValencinaCue.CounterWon ? ClashOutcome.Won : cue == ValencinaCue.CounterTied ? ClashOutcome.Tied : ClashOutcome.Lost;
                    var between = WorldScale.ToWorld(ev.Position);
                    bool overload = outcome != ClashOutcome.Lost && ValencinaD.Of(unit) is ValencinaD d && d.Eye < seenEye;
                    Fx(owner).Counter(between + Vector3.up * 1.2f, between - e.Transform.position, outcome, overload);
                    break;
                case ValencinaCue.Slip:
                    foresight.Slip(owner, e, unit);
                    Fx(owner).EyeFlash(true);
                    break;
                case ValencinaCue.Read:
                case ValencinaCue.OverheatEnd:
                case ValencinaCue.Foresight:
                    Fx(owner).EyeFlash(true);
                    break;
                case ValencinaCue.ReadMiss:
                case ValencinaCue.Overload:
                case ValencinaCue.RhythmMiss:
                    Fx(owner).EyeFlash(false);
                    break;
                case ValencinaCue.Overheat:
                    Fx(owner).EnterOverheat(e.Transform.position + Vector3.up * 1.15f);
                    break;
            }
        }

        /// <summary>Eye, momentum, overheat smoke and the images of Foresight, drawn from her state every frame while she lives and is visible.</summary>
        void StepStates(UnitViews owner, Entry e, int entryIndex, Unit unit, ValencinaD d, float dt)
        {
            if (!bonesSearched)
            {
                bonesSearched = true;
                bones = ValencinaBones.Find(e.Transform);
            }
            Fx(owner).States(bones, ValencinaMood.Of(d), dt);
            foresight.Step(owner, e, entryIndex, unit, d.Foreseeing, dt);
        }

        // The mark hangs on the prey, so it is drawn even while she herself is in the fog.
        void StepHunt(UnitViews owner, Unit unit, float frameDt, Camera cam, bool backdrop)
        {
            var hunt = ValencinaT.Of(unit);
            int id = hunt != null && hunt.MarkRemaining > 0f ? hunt.PreyId : -1;
            var prey = id >= 0 && id < owner.entries.Count ? owner.entries[id] : null;
            bool drawn = prey?.Transform != null && prey.CurrentUnit is { IsAlive: true };
            bool preyVisible = drawn && !backdrop && !prey.HiddenByFog && !prey.MeshHidden;
            if (!preyVisible && fx == null) return;
            float huntDt = frameDt * (drawn ? prey.CurrentTimeScale : ViewClock.GlobalTimeScale);
            var effects = preyVisible ? Fx(owner) : fx;
            effects?.Hunt(drawn ? prey.Transform.position + Vector3.up * 1.15f : Vector3.zero, drawn ? hunt.MarkRemaining : 0f, huntDt, cam, preyVisible);
        }

        // Like the hunt, the mark belongs to the one who carries it: she may be in the fog herself.
        void StepIncisions(UnitViews owner, Unit unit, float frameDt, Camera cam, bool backdrop)
        {
            bool anyVisible = false;
            float incisionScale = ViewClock.GlobalTimeScale;
            bool hasScale = false;
            for (int i = 0; unit != null && i < owner.entries.Count; i++)
            {
                var marked = owner.entries[i];
                if (marked?.Transform == null || !(marked.CurrentUnit is { IsAlive: true } target)) continue;
                if (ValencinaIncisionModifier.Of(target, unit) is not { } mark) continue;
                if (backdrop || marked.HiddenByFog || marked.MeshHidden) continue;
                anyVisible = true;
                if (!hasScale) { incisionScale = marked.CurrentTimeScale; hasScale = true; }
                float targetDt = frameDt * marked.CurrentTimeScale;
                var body = marked.Transform.position + Vector3.up * 1.15f;
                float age = mark.TotalDuration - mark.Remaining;
                if (mark.IsOpen) Fx(owner).Incision(body, age, mark.Remaining, targetDt, cam);
                else Fx(owner).IncisionStrokes(body, mark.Cuts, age, mark.Remaining, cam);
            }
            if (!hasScale && tearFxTimer > 0f && lastTearUnitId >= 0 && lastTearUnitId < owner.entries.Count
                && owner.entries[lastTearUnitId]?.CurrentUnit is { IsAlive: true })
                incisionScale = owner.entries[lastTearUnitId].CurrentTimeScale;
            float stepDt = frameDt * incisionScale;
            if (tearFxTimer > 0f) tearFxTimer = Mathf.Max(0f, tearFxTimer - stepDt);
            bool tearVisible = !backdrop && tearFxTimer > 0f && owner.IsPointVisible(lastTearPos);
            fx?.StepIncisions(stepDt, cam, !backdrop && (anyVisible || tearVisible));
        }

        Transform Hand(Entry e)
        {
            if (!handSearched && e.Transform != null)
            {
                handSearched = true;
                foreach (var t in e.Transform.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Hand.R") { hand = t; break; }
            }
            return hand != null ? hand : e.HitLocation != null ? e.HitLocation : e.Transform;
        }

        public void OnLateUpdate(UnitViews owner, Entry e, int entryIndex)
        {
            if (e.Transform == null) return;
            var cam = Camera.main;
            float frameDt = owner.wasWorldPaused ? 0f : Mathf.Min(Time.deltaTime, 0.05f);
            float dt = frameDt * e.CurrentTimeScale;
            bool backdrop = FollowCamera.BlackBackdropActive;
            bool visible = cam != null && !backdrop && !e.HiddenByFog && !e.MeshHidden && e.Transform.gameObject.activeSelf;
            bool clipDriving = e.CurrentUnit is { IsAlive: true } cur
                && (poseDrivingFxRate
                    || (e.ActionRemaining > 0f && (!cur.IsStunned || e.ActionIgnoresStun)
                        && e.Clip != null && (e.Clip.StartsWith("skill_", System.StringComparison.Ordinal) || e.Clip == "attack_1" || e.Clip == "attack_2")));
            if (!clipDriving) fxRate = 1f;
            if (e.CurrentUnit is { IsAlive: true } unit)
            {
                if (ValencinaD.Of(unit) is ValencinaD d)
                {
                    seenEye = d.Eye;
                    if (visible) StepStates(owner, e, entryIndex, unit, d, dt);
                    else foresight.Step(owner, e, entryIndex, unit, false, dt);
                }
                // The glint at her hand is the golden zone itself, seen by everyone.
                if (visible && RhythmScaleState.TryGet(unit, out var scale)) Fx(owner).Glint(Hand(e).position, scale.AsOneZone());
            }
            StepIncisions(owner, e.CurrentUnit, frameDt, cam, backdrop);
            StepHunt(owner, e.CurrentUnit, frameDt, cam, backdrop);
            if (fx == null) return;
            var her = e.CurrentUnit;
            fx.Moving(her?.Dash != null, her != null && her.Dash == null && her.Casting == null && e.Clip is "walk" or "run");
            fx.Step(dt * fxRate, e.Transform.position, e.Transform.rotation, cam, visible);
        }
    }
}
