using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>A stolen harpoon or dagger that has left the hand: in flight, stuck, or on its way back, with the black cable that ties it to him.</summary>
    sealed class LancelotLine
    {
        const float ChestHeight = 1.1f, GroundDip = 0.12f, StuckPitch = 48f, ReturnTime = 0.14f, FollowTime = 0.32f, HarpoonDepth = 0.35f, HazeGap = 0.03f;
        const float CableWidth = 0.022f, SagShare = 0.05f, MaxSag = 0.45f;
        const int Links = 14, Sides = 6;

        static Mesh tube;
        static Material cable;

        GameObject model;
        Vector3 tip, forward = Vector3.forward, returnFrom;
        float follow, back, hazeWait, wave;
        int flyFrame = -10, victimId = -1;
        bool isOut, inGround, isAnchored;
        Vector3 anchor;
        float anchorAge, anchorTime, embedLeft;

        /// <summary>R left it in a body: it is not the weapon of the hand any more.</summary>
        public bool IsEmbedded => embedLeft > 0f;

        /// <summary>He throws the end to a point and goes after it; it holds there until he arrives. Without a model only the point is corrected.</summary>
        public void Anchor(GameObject weapon, Vector3 point, float seconds)
        {
            anchor = point;
            if (weapon == null && isAnchored) return;
            model = weapon;
            isAnchored = true;
            anchorAge = 0f;
            anchorTime = Mathf.Max(0.01f, seconds);
            follow = back = embedLeft = 0f;
            wave = 1f;
        }

        public void Embed(GameObject weapon, int unitId, Vector3 direction, float seconds)
        {
            model = weapon;
            victimId = unitId;
            forward = direction;
            embedLeft = seconds;
            isAnchored = false;
        }

        /// <summary>The weapon is gone: it does not come back to the hand.</summary>
        public void Unembed(LancelotFx fx)
        {
            fx.Crumble(tip);
            Clear();
        }

        /// <summary>The weapon is not in his hand.</summary>
        public bool IsOut => isOut;

        /// <summary>He throws the weapon of the hero drawn with this model.</summary>
        public void Throw(GameObject weapon)
        {
            model = weapon;
            follow = back = 0f;
            victimId = -1;
            wave = 1f;
        }

        /// <summary>Called by the drawing of the projectile.</summary>
        public void Fly(Vector3 position, Quaternion rotation)
        {
            tip = position;
            forward = rotation * Vector3.forward;
            flyFrame = Time.frameCount;
            isOut = true;
            inGround = false;
        }

        /// <summary>The caught one is yanked: the dagger stays in them on the way.</summary>
        public void Pull(int unitId)
        {
            victimId = unitId;
            follow = FollowTime;
        }

        public void Clear()
        {
            isOut = false;
            model = null;
            follow = back = embedLeft = 0f;
            isAnchored = false;
        }

        /// <param name="seen">His own body is seen: only then the cable shows where he is.</param>
        public void Step(UnitViews owner, Unit unit, Simulation world, Vector3 hand, float dt, bool seen, bool canDraw, LancelotFx fx)
        {
            if (unit == null || !unit.IsAlive)
            {
                Clear();
                return;
            }
            var harpoon = unit.FindAbility<LancelotHarpoon>();
            var hold = LancelotWire.HoldOf(unit);
            follow = Mathf.Max(0f, follow - dt);
            wave = Mathf.MoveTowards(wave, 0f, dt * 3f);
            bool flies = Time.frameCount - flyFrame <= 1;
            bool goesToIt = harpoon != null && unit.Dash != null && unit.Dash.AbilityIndex >= 0 && unit.Dash.AbilityIndex < unit.Abilities.Count && unit.Abilities[unit.Dash.AbilityIndex] == harpoon;
            if (embedLeft > 0f)
            {
                embedLeft -= dt;
                if (embedLeft <= 0f || world?.GetUnit(victimId)?.IsAlive != true)
                {
                    Unembed(fx);
                    return;
                }
            }
            if (isAnchored)
            {
                bool reels = unit.Casting is LancelotReel || (unit.Dash != null && unit.Dash.AbilityIndex >= 0 && unit.Dash.AbilityIndex < unit.Abilities.Count && unit.Abilities[unit.Dash.AbilityIndex] is LancelotReel);
                anchorAge += dt;
                isAnchored = reels || anchorAge < anchorTime;
            }
            var pulled = follow > 0f ? world?.GetUnit(victimId) : null;
            if (flies) back = 0f;
            else if (embedLeft > 0f)
            {
                inGround = false;
                StayIn(owner, world, world.GetUnit(victimId), dt);
            }
            else if (isAnchored)
            {
                isOut = true;
                inGround = false;
                back = 0f;
                tip = Vector3.Lerp(hand, anchor, anchorAge / anchorTime);
                var way = anchor - hand;
                way.y = 0f;
                if (way.sqrMagnitude > 0.5f) forward = way.normalized;
            }
            else if (harpoon != null && harpoon.IsStuck)
            {
                inGround = harpoon.StuckUnitId < 0;
                Stay(WorldScale.ToWorld(harpoon.StuckPoint) + Vector3.up * (inGround ? -GroundDip : ChestHeight), dt);
            }
            else if (goesToIt && isOut) { }
            else if (hold != null || pulled != null) StayIn(owner, world, hold?.Parent ?? pulled, dt);
            else if (isOut && !seen) isOut = false; // the way back would point at the hidden one
            else if (isOut)
            {
                if (back <= 0f) returnFrom = tip;
                back += dt;
                tip = Vector3.Lerp(returnFrom, hand, back / ReturnTime);
                if (back >= ReturnTime || goesToIt)
                {
                    isOut = false;
                    back = 0f;
                    fx.Veins(hand, 6);
                }
            }
            if (!isOut || !canDraw) return;
            var copy = LancelotTrophies.Of(model != null ? model : owner.GetUnitModelPrefab(LancelotD.Of(unit)?.TrophyOwnerId ?? -1));
            float length = copy?.Hold.Length ?? 1f;
            var look = inGround && !flies && back <= 0f ? Pitched(forward) : forward;
            // In flight the point is the middle of the weapon, stuck it is its head a little inside.
            var middle = flies || back > 0f ? tip : tip - look * (length * 0.5f - HarpoonDepth * Mathf.Min(1f, length));
            if (!seen && !owner.IsPointVisible(new System.Numerics.Vector2(tip.x, tip.z) / WorldScale.MetersPerUnit)) return;
            if (copy != null) copy.Shape.Draw(middle, Quaternion.LookRotation(look) * copy.Hold.ToHand);
            else LancelotHands.DrawThrown(false, middle, Quaternion.LookRotation(look), 0f);
            for (hazeWait -= dt; hazeWait <= 0f; hazeWait += HazeGap)
            {
                fx.Haze(middle + look * (Random.Range(-0.5f, 0.4f) * length), Random.Range(0.14f, 0.24f));
                if (Random.value < 0.35f) fx.Veins(middle, 1);
            }
            if (seen) DrawCable(hand, middle - look * (length * 0.48f), hold != null || goesToIt || pulled != null || (isAnchored && anchorAge >= anchorTime));
        }

        // A victim who went out of sight is not followed: the weapon is drawn where they were seen last.
        void StayIn(UnitViews owner, Simulation world, Unit victim, float dt)
        {
            bool inSight = UnitViews.IsUnitVisibleInView(world, victim, owner.ActiveOwnUnit);
            if (inSight || isOut) Stay(inSight ? WorldScale.ToWorld(victim.Position) + Vector3.up * ChestHeight : tip, dt);
        }

        void Stay(Vector3 goal, float dt)
        {
            if (!isOut) tip = goal; // he came into sight with the weapon already there
            isOut = true;
            back = 0f;
            // The simulation moves it once a tick; between ticks it glides.
            tip = Vector3.Lerp(tip, goal, 1f - Mathf.Exp(-30f * dt));
        }

        static Vector3 Pitched(Vector3 flat)
        {
            flat.y = 0f;
            return Quaternion.LookRotation(flat.sqrMagnitude > 1e-4f ? flat : Vector3.forward) * Quaternion.Euler(StuckPitch, 0f, 0f) * Vector3.forward;
        }

        // Sagging while it is loose, straight while somebody is pulled; right after the throw it still swings.
        void DrawCable(Vector3 from, Vector3 to, bool taut)
        {
            if (!EnsureAssets()) return;
            float length = Vector3.Distance(from, to);
            if (length < 0.05f) return;
            float sag = taut ? 0f : Mathf.Min(MaxSag, length * SagShare);
            var side = Vector3.Cross(to - from, Vector3.up).normalized;
            var last = from;
            var parameters = new RenderParams(cable) { worldBounds = new Bounds((from + to) * 0.5f, Vector3.one * (length + 2f)), shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On };
            for (int i = 1; i <= Links; i++)
            {
                float f = i / (float)Links, arch = 4f * f * (1f - f);
                var next = Vector3.Lerp(from, to, f) + Vector3.down * (sag * arch) + side * (Mathf.Sin(f * 14f - Time.time * 30f) * 0.12f * wave * arch);
                var step = next - last;
                float run = step.magnitude;
                if (run > 1e-4f) Graphics.RenderMesh(parameters, tube, 0, Matrix4x4.TRS(last, Quaternion.LookRotation(step), new Vector3(CableWidth, CableWidth, run * 1.03f)));
                last = next;
            }
        }

        static bool EnsureAssets()
        {
            if (cable == null)
            {
                var shader = ViewRuntimeUtils.ResolveShader(null, "Universal Render Pipeline/Lit");
                if (shader == null) return false;
                cable = new Material(shader) { name = "Lancelot cable", hideFlags = HideFlags.HideAndDontSave };
                if (cable.HasProperty("_BaseColor")) cable.SetColor("_BaseColor", new Color(0.05f, 0.03f, 0.04f));
                if (cable.HasProperty("_Smoothness")) cable.SetFloat("_Smoothness", 0.55f);
                if (cable.HasProperty("_EmissionColor"))
                {
                    cable.EnableKeyword("_EMISSION");
                    cable.SetColor("_EmissionColor", new Color(0.42f, 0.02f, 0.03f));
                }
            }
            if (tube == null) tube = BuildTube();
            return true;
        }

        // Radius 1, from 0 to 1 along +Z.
        static Mesh BuildTube()
        {
            var points = new Vector3[Sides * 2];
            var normals = new Vector3[Sides * 2];
            var triangles = new int[Sides * 6];
            for (int i = 0; i < Sides; i++)
            {
                float a = i * Mathf.PI * 2f / Sides;
                normals[i] = normals[i + Sides] = points[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                points[i + Sides] = points[i] + Vector3.forward;
                int next = (i + 1) % Sides, t = i * 6;
                triangles[t] = i; triangles[t + 1] = next; triangles[t + 2] = i + Sides;
                triangles[t + 3] = next; triangles[t + 4] = next + Sides; triangles[t + 5] = i + Sides;
            }
            var mesh = new Mesh { name = "Lancelot cable link", hideFlags = HideFlags.HideAndDontSave, vertices = points, normals = normals, triangles = triangles };
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref cable);
            ViewRuntimeUtils.DestroySafe(ref tube);
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void HookEditorCleanup() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
    }
}