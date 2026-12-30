using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Authored 3D wind-burst &amp; phantom-afterimage VFX for Hassan W — Flying with the Wind
    /// (<see cref="HassanW"/> / <see cref="HassanWRecast"/>):
    /// - <c>W1 Takeoff</c>: authored 3D anime sonic air-break cone (<c>li_shuwen_q_dash.mdx</c>),
    ///   sweeping desert pavement wind gusts (<c>dustwindfaster3.mdx</c>), flat grounded aerodynamic pressure ring
    ///   (<c>white-qiquan.mdx</c>), launch phantom silhouette, and fine racing wind needles.
    /// - <c>In-Flight</c>: live 3D aerodynamic wind-sheath cone (<c>metal_bat_proj_trail.mdx</c>) pitched to Hassan's
    ///   real 3D jump velocity, mid-air apex sonic air-break (<c>cf2.mdx</c>), and translucent 3D skinned shadow
    ///   afterimages trailing Hassan's exact parabolic pose.
    /// - <c>Wall Perch</c>: facade-aligned 3D pressure ring (<c>white-qiquan.mdx</c>) + crisp swirl (<c>az_airfloww12.mdx</c>).
    /// - <c>W2 Wall Rebound</c>: explosive wall-kick pressure ring, double diving sonic air-break
    ///   (<c>li_shuwen_q_dash.mdx</c> + <c>cf2.mdx</c>), wall-push phantom silhouette, and steel-rimmed dive ghosts.
    /// - <c>Ground Landing</c>: flat grounded wind-cushion pressure ring + sweeping pavement dust.
    /// Zero runtime GC allocations; no persistent procedural meshes or custom shaders.
    /// </summary>
    internal static class HassanLeapFx
    {
        internal const string MdxAirBreak = "war3mapimported/li_shuwen_q_dash.mdx";
        internal const string MdxGroundWind = "war3mapimported/dustwindfaster3.mdx";
        internal const string MdxPressureRing = "war3mapimported/white-qiquan.mdx";
        internal const string MdxFlightSheath = "war3mapimported/metal_bat_proj_trail.mdx";
        internal const string MdxSwirlWind = "war3mapimported/az_airfloww12.mdx";

        const float AfterimageSpacingW1 = 2.10f;
        const float AfterimageSpacingW2 = 1.80f;

        // Translucent shadow-cloth phantom silhouettes with cold silver rim (W1) & razor ice-steel rim (W2)
        static readonly Color W1GhostTint = new Color(0.14f, 0.18f, 0.28f, 1f);
        static readonly Color W1GhostGlow = new Color(0.46f, 0.62f, 0.86f, 1f);
        static readonly Color W2GhostTint = new Color(0.14f, 0.22f, 0.34f, 1f);
        static readonly Color W2GhostGlow = new Color(0.68f, 0.92f, 1.18f, 1f);

        // Cohesive wind-needle accents (calibrated HDR — crisp at night without bloom blowout)
        static readonly Color WindBone = SkillFxLayer.Ramp.Hdr(0xF2EEE6, 1.75f);
        static readonly Color WindSilver = SkillFxLayer.Ramp.Hdr(0x9AB4D2, 1.35f);
        static readonly Color WindSlate = SkillFxLayer.Ramp.Hdr(0x42526B, 1.00f);
        static readonly Color ReboundWhite = SkillFxLayer.Ramp.Hdr(0xE8F6FF, 2.05f);
        static readonly Color ReboundSteel = SkillFxLayer.Ramp.Hdr(0x7AB6E2, 1.55f);

        // Authored MDX tints (restrained desert-silver for W1, crisp cold-steel for W2)
        static readonly Color MdxW1AirTint = new Color(0.88f, 0.92f, 0.99f, 1f);
        static readonly Color MdxW1SheathTint = new Color(0.76f, 0.84f, 0.96f, 1f);
        static readonly Color MdxW1DustTint = new Color(0.76f, 0.80f, 0.88f, 1f);
        static readonly Color MdxW2AirTint = new Color(0.82f, 0.95f, 1.20f, 1f);
        static readonly Color MdxW2SheathTint = new Color(0.74f, 0.93f, 1.25f, 1f);

        // ── 1. W1 Takeoff ────────────────────────────────────────────────────

        public static void EmitLeapTakeoff(
            UnitViews owner,
            UnitViews.Entry e,
            Unit caster,
            int entryIndex,
            SkillFxLayer layer,
            Vector3 originGroundWorld,
            Vector3 launchDir)
        {
            Vector3 fwd = FlatDir(launchDir);
            Quaternion flatRot = Quaternion.LookRotation(fwd, Vector3.up);
            Quaternion launchRot = flatRot * Quaternion.Euler(-16f, 0f, 0f);
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            // A. Authored 3D anime sonic air-break cone bursting upward along Hassan's leap vector
            var airBreak = SpawnMdx(owner, MdxAirBreak, caster, originGroundWorld + Vector3.up * 0.78f + fwd * 0.42f, launchRot, lifetimeSec: 0.40f, scale: 0.74f, tint: MdxW1AirTint);
            airBreak?.SetSequence(0);

            // B. Flat grounded 3D aerodynamic pressure shockwave ring (white-qiquan is naturally flat in XZ!)
            SpawnMdx(owner, MdxPressureRing, caster, originGroundWorld + Vector3.up * 0.10f, flatRot, lifetimeSec: 0.46f, scale: 0.52f, tint: MdxW1AirTint, clockMult: 1.35f);

            // C. Sweeping 3D desert ground wind-gust fanning along the pavement behind takeoff
            var groundWind = SpawnMdx(owner, MdxGroundWind, caster, originGroundWorld + Vector3.up * 0.06f, flatRot, lifetimeSec: 0.65f, scale: 0.54f, tint: MdxW1DustTint);
            groundWind?.SetSequence(0);

            // D. Frozen launch silhouette left right at takeoff point
            if (owner != null && e != null && caster != null && e.ModelPrefab != null)
            {
                owner.SpawnIkkiAfterimage(
                    e.ModelPrefab,
                    originGroundWorld,
                    flatRot * Quaternion.Euler(-12f, 0f, 0f),
                    "dash_end",
                    clipTime: 0.14f,
                    ownerEntryIndex: entryIndex,
                    timeScale: caster.TimeScale,
                    animRate: 0f,
                    freezeDuration: 0.04f,
                    startAlpha: 0.58f,
                    fadeDelay: 0.02f,
                    fadeDuration: 0.24f,
                    tint: W1GhostTint,
                    glow: W1GhostGlow);
            }

            // E. Subtle velocity-stretched wind needles + short air flash
            if (layer == null) return;
            layer.Flash(originGroundWorld + Vector3.up * 0.85f, new Color(0.82f, 0.89f, 0.98f, 1f), 1.6f, 3.8f, 0.10f);
            for (int i = 0; i < 10; i++)
            {
                float sideOff = Random.Range(-0.65f, 0.65f);
                Vector3 vel = -fwd * Random.Range(5.2f, 10.4f)
                    + right * Random.Range(-2.2f, 2.2f)
                    + Vector3.up * Random.Range(0.20f, 1.55f);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = originGroundWorld + Vector3.up * Random.Range(0.18f, 0.92f) + right * sideOff,
                    Velocity = vel,
                    SizeFrom = new Vector2(0.040f, 0.42f),
                    SizeTo = new Vector2(0.010f, 0.06f),
                    Life = Random.Range(0.14f, 0.23f),
                    Drag = 5.4f,
                    Stretch = true,
                    From = (i & 1) == 0 ? WindBone : WindSilver,
                    To = WindSlate,
                    Cover = 0.30f,
                });
            }
        }

        // ── 2. Live In-Flight: 3D Aerodynamic Wind-Sheath + Skinned Afterimages ──

        public static void StepLeapFlight(
            UnitViews owner,
            UnitViews.Entry e,
            Unit caster,
            int entryIndex,
            SkillFxLayer layer,
            ref VfxPlayer.Effect windLoopFx,
            Vector3 heroPosWorld,
            Quaternion heroRotWorld,
            string activeClip,
            float activeClipTime,
            bool active,
            bool isRebound,
            float dt,
            ref bool hasPrevPos,
            ref Vector3 prevPos,
            ref float distAccum,
            ref int ghostIndex)
        {
            if (!active)
            {
                hasPrevPos = false;
                distAccum = 0f;
                ghostIndex = 0;
                UnitViews.SyncLoopEffect(
                    ref windLoopFx,
                    false,
                    MdxFlightSheath,
                    caster != null ? caster.Id : -1,
                    heroPosWorld,
                    heroRotWorld,
                    destroyOnEnd: true);
                return;
            }

            Vector3 bodyCenter = heroPosWorld + Vector3.up * 0.80f;

            if (!hasPrevPos)
            {
                prevPos = bodyCenter;
                hasPrevPos = true;
                distAccum = (isRebound ? AfterimageSpacingW2 : AfterimageSpacingW1) * 0.45f;
                ghostIndex = 0;

                // Spawn sleek 3D aerodynamic wind-sheath enveloping Hassan's leap
                SyncFlightSheath(ref windLoopFx, caster, bodyCenter, heroRotWorld, isRebound);
                return;
            }
            if (dt <= 1e-5f) return;

            Vector3 delta = bodyCenter - prevPos;
            float dist = delta.magnitude;
            prevPos = bodyCenter;

            if (dist > 4.8f)
            {
                windLoopFx?.BreakRibbons();
                return;
            }
            if (dist < 0.02f) return;

            Vector3 velDir = delta / dist;
            Quaternion velRot = Quaternion.LookRotation(velDir, Vector3.up);
            Vector3 sideAxis = Vector3.Cross(Vector3.up, velDir);
            if (sideAxis.sqrMagnitude < 1e-4f) sideAxis = Vector3.right;
            else sideAxis.Normalize();
            Vector3 upPerp = Vector3.Cross(velDir, sideAxis).normalized;

            // Keep 3D wind-sheath aligned cleanly to Hassan's true 3D velocity vector (pitches up on ascent, down on dive!)
            SyncFlightSheath(ref windLoopFx, caster, bodyCenter - velDir * 0.12f, velRot, isRebound);

            // Delicate razor-fine velocity-stretched airflow streaks off Hassan's cloak
            if (layer != null)
            {
                float sOff = Random.Range(-0.42f, 0.42f);
                float uOff = Random.Range(-0.22f, 0.28f);
                bool bright = (ghostIndex & 1) == 0;
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = bodyCenter - velDir * Random.Range(0.16f, 0.44f) + sideAxis * sOff + upPerp * uOff,
                    Velocity = -velDir * Random.Range(4.8f, 8.6f) + sideAxis * (sOff * 1.1f),
                    SizeFrom = new Vector2(isRebound ? 0.044f : 0.036f, isRebound ? 0.56f : 0.44f),
                    SizeTo = new Vector2(0.010f, 0.06f),
                    Life = Random.Range(0.13f, 0.20f),
                    Drag = 5.8f,
                    Stretch = true,
                    From = isRebound ? (bright ? ReboundWhite : ReboundSteel) : (bright ? WindBone : WindSilver),
                    To = WindSlate,
                    Cover = 0.28f,
                });
            }

            // Crisp translucent 3D shadow afterimages spaced cleanly along Hassan's parabolic arc
            float spacing = isRebound ? AfterimageSpacingW2 : AfterimageSpacingW1;
            distAccum += dist;
            if (distAccum < spacing) return;
            distAccum -= spacing;
            ghostIndex++;

            // Mid-flight crisp secondary sonic air-pop right around leap apex / mid-dive!
            if (ghostIndex == 2)
            {
                var pop = SpawnMdx(owner, HassanLoadoutView.MdxCloakAirBreak, caster, bodyCenter - velDir * 0.25f, velRot, lifetimeSec: 0.32f, scale: isRebound ? 0.56f : 0.46f, tint: isRebound ? MdxW2AirTint : MdxW1AirTint);
                pop?.SetSequence(0);
            }

            if (owner != null && e != null && caster != null && e.ModelPrefab != null)
            {
                owner.SpawnIkkiAfterimage(
                    e.ModelPrefab,
                    heroPosWorld,
                    heroRotWorld,
                    activeClip,
                    activeClipTime,
                    ownerEntryIndex: entryIndex,
                    timeScale: caster.TimeScale,
                    animRate: 0f,
                    freezeDuration: 0.04f,
                    startAlpha: isRebound ? 0.64f : 0.52f,
                    fadeDelay: 0.02f,
                    fadeDuration: isRebound ? 0.28f : 0.24f,
                    tint: isRebound ? W2GhostTint : W1GhostTint,
                    glow: isRebound ? W2GhostGlow : W1GhostGlow);
            }
        }

        static void SyncFlightSheath(ref VfxPlayer.Effect windLoopFx, Unit caster, Vector3 pos, Quaternion rot, bool isRebound)
        {
            float scale = isRebound ? 1.24f : 1.06f;
            Color tint = isRebound ? MdxW2SheathTint : MdxW1SheathTint;
            UnitViews.SyncLoopEffect(
                ref windLoopFx,
                true,
                MdxFlightSheath,
                caster != null ? caster.Id : -1,
                pos,
                rot,
                onSpawn: fx =>
                {
                    fx.SetUniformScale(scale);
                    fx.SetTint(tint);
                    if (caster != null)
                        fx.BindClock(caster.Id, isRebound ? 1.40f : 1.20f);
                });
        }

        // ── 3. Wall Perch: Facade-Aligned 3D Air-Pressure Impact ─────────────

        public static void EmitWallPerch(
            UnitViews owner,
            Unit caster,
            SkillFxLayer layer,
            Vector3 perchWorld,
            Vector3 wallNormal)
        {
            Vector3 n = FlatDir(wallNormal);
            // white-qiquan's ring normal is +Y; pitching +90 deg aligns +Y with wallNormal (+Z)
            Quaternion wallPlaneRot = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            Vector3 tangent = Vector3.Cross(Vector3.up, n).normalized;
            Vector3 anchor = perchWorld + n * 0.16f;

            SpawnMdx(owner, MdxPressureRing, caster, anchor, wallPlaneRot, lifetimeSec: 0.42f, scale: 0.46f, tint: MdxW1AirTint, clockMult: 1.40f);
            SpawnMdx(owner, MdxSwirlWind, caster, anchor + n * 0.08f, wallPlaneRot, lifetimeSec: 0.36f, scale: 0.42f, tint: MdxW1SheathTint, destroyImmediate: true);

            if (layer == null) return;
            for (int i = 0; i < 8; i++)
            {
                float a = (i / 8f) * Mathf.PI * 2f + Random.Range(-0.20f, 0.20f);
                Vector3 inWall = tangent * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = anchor + inWall * 0.18f,
                    Velocity = inWall * Random.Range(3.4f, 6.4f) + n * Random.Range(0.5f, 1.6f),
                    SizeFrom = new Vector2(0.036f, 0.30f),
                    SizeTo = new Vector2(0.010f, 0.05f),
                    Life = Random.Range(0.13f, 0.20f),
                    Drag = 6.2f,
                    Stretch = true,
                    From = (i & 1) == 0 ? WindBone : WindSilver,
                    To = WindSlate,
                    Cover = 0.28f,
                });
            }
        }

        // ── 4. W2 Wall Rebound: Explosive Wall-Kick + Double Sonic Break ─────

        public static void EmitWallRebound(
            UnitViews owner,
            UnitViews.Entry e,
            Unit caster,
            int entryIndex,
            SkillFxLayer layer,
            Vector3 wallKickPosWorld,
            Vector3 launchDir,
            Vector3 wallNormal)
        {
            Vector3 fwd = FlatDir(launchDir);
            Vector3 n = wallNormal.sqrMagnitude > 1e-4f ? FlatDir(wallNormal) : fwd;
            Quaternion flatRot = Quaternion.LookRotation(fwd, Vector3.up);
            Quaternion diveRot = flatRot * Quaternion.Euler(14f, 0f, 0f);
            Quaternion wallPlaneRot = Quaternion.LookRotation(n, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            Vector3 wallRight = Vector3.Cross(Vector3.up, n).normalized;
            Vector3 wallAnchor = wallKickPosWorld + n * 0.16f;

            // A. Explosive wall-kick 3D aerodynamic pressure ring flush against the wall facade
            SpawnMdx(owner, MdxPressureRing, caster, wallAnchor, wallPlaneRot, lifetimeSec: 0.48f, scale: 0.72f, tint: MdxW2AirTint, clockMult: 1.35f);

            // B. Double authored 3D sonic wind-break cones blasting off the wall along dive trajectory!
            var diveBreak = SpawnMdx(owner, MdxAirBreak, caster, wallKickPosWorld + fwd * 0.82f, diveRot, lifetimeSec: 0.40f, scale: 0.82f, tint: MdxW2AirTint);
            diveBreak?.SetSequence(0);
            var secondaryBreak = SpawnMdx(owner, HassanLoadoutView.MdxCloakAirBreak, caster, wallKickPosWorld + fwd * 1.38f, diveRot, lifetimeSec: 0.34f, scale: 0.62f, tint: MdxW2SheathTint);
            secondaryBreak?.SetSequence(0);

            // C. Crisp perched wall-push phantom silhouette left behind on the wall
            if (owner != null && e != null && caster != null && e.ModelPrefab != null)
            {
                owner.SpawnIkkiAfterimage(
                    e.ModelPrefab,
                    wallKickPosWorld - Vector3.up * 0.30f + n * 0.12f,
                    flatRot * Quaternion.Euler(-14f, 0f, 0f),
                    "dash_end",
                    clipTime: 0.25f,
                    ownerEntryIndex: entryIndex,
                    timeScale: caster.TimeScale,
                    animRate: 0f,
                    freezeDuration: 0.05f,
                    startAlpha: 0.68f,
                    fadeDelay: 0.03f,
                    fadeDuration: 0.28f,
                    tint: W2GhostTint,
                    glow: W2GhostGlow);
            }

            if (layer == null) return;
            layer.Flash(wallAnchor + fwd * 0.35f, new Color(0.74f, 0.90f, 1.00f, 1f), 2.1f, 4.4f, 0.11f);
            for (int i = 0; i < 12; i++)
            {
                float a = (i / 12f) * Mathf.PI * 2f + Random.Range(-0.18f, 0.18f);
                Vector3 inWall = wallRight * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = wallAnchor + inWall * 0.22f,
                    Velocity = inWall * Random.Range(3.2f, 6.4f) + fwd * Random.Range(3.0f, 7.2f),
                    SizeFrom = new Vector2(0.044f, 0.44f),
                    SizeTo = new Vector2(0.012f, 0.06f),
                    Life = Random.Range(0.14f, 0.24f),
                    Drag = 5.4f,
                    Stretch = true,
                    From = (i & 1) == 0 ? ReboundWhite : ReboundSteel,
                    To = WindSlate,
                    Cover = 0.30f,
                });
            }
        }

        // ── 5. Ground Touchdown ──────────────────────────────────────────────

        public static void EmitLeapLanding(
            UnitViews owner,
            Unit caster,
            SkillFxLayer layer,
            Vector3 landingGroundWorld,
            Vector3 facingDir,
            bool wasRebound)
        {
            Vector3 fwd = FlatDir(facingDir);
            Quaternion flatRot = Quaternion.LookRotation(fwd, Vector3.up);
            Color tint = wasRebound ? MdxW2AirTint : MdxW1AirTint;

            // Flat grounded 3D air-cushion pressure ring + sweeping pavement dust
            SpawnMdx(owner, MdxPressureRing, caster, landingGroundWorld + Vector3.up * 0.10f, flatRot, lifetimeSec: 0.42f, scale: wasRebound ? 0.50f : 0.42f, tint: tint, clockMult: 1.45f);
            var dust = SpawnMdx(owner, MdxGroundWind, caster, landingGroundWorld + Vector3.up * 0.05f, flatRot, lifetimeSec: 0.50f, scale: wasRebound ? 0.44f : 0.36f, tint: MdxW1DustTint);
            dust?.SetSequence(0);

            if (layer == null) return;
            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f + Random.Range(-0.22f, 0.22f);
                Vector3 radial = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                layer.Emit(new SkillFxLayer.Sprite
                {
                    Tile = SkillFxTile.Dot,
                    Position = landingGroundWorld + Vector3.up * 0.14f + radial * 0.24f,
                    Velocity = radial * Random.Range(2.8f, 5.2f) + fwd * 1.6f + Vector3.up * Random.Range(0.12f, 0.65f),
                    SizeFrom = new Vector2(0.036f, 0.28f),
                    SizeTo = new Vector2(0.010f, 0.05f),
                    Life = Random.Range(0.12f, 0.20f),
                    Drag = 6.0f,
                    Stretch = true,
                    From = wasRebound ? ReboundWhite : WindBone,
                    To = WindSlate,
                    Cover = 0.28f,
                });
            }
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        static VfxPlayer.Effect SpawnMdx(
            UnitViews owner,
            string path,
            Unit caster,
            Vector3 worldPos,
            Quaternion rot,
            float lifetimeSec,
            float scale,
            Color tint,
            float clockMult = 1f,
            bool destroyImmediate = false)
        {
            var fx = owner != null
                ? owner.SpawnTimed(path, caster, -1, null, lifetimeSec, worldPos, rot, destroyImmediate: destroyImmediate)
                : VfxPlayer.Play(path, worldPos, rot);
            if (fx == null) return null;
            if (scale > 0f && Mathf.Abs(scale - 1f) > 1e-3f)
                fx.Scale = scale; // Always fx.Scale for WC3 MDX (never SetUniformScale)
            fx.SetTint(tint);
            if (caster != null)
                fx.BindClock(caster.Id, clockMult);
            else if (Mathf.Abs(clockMult - 1f) > 1e-3f)
                fx.ClockMultiplier = clockMult;
            return fx;
        }

        static Vector3 FlatDir(Vector3 dir)
        {
            Vector3 f = new Vector3(dir.x, 0f, dir.z);
            return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward;
        }
    }
}
