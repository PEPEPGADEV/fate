using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// What Lancelot leaves on others: marks of a coming rip and of a bomb, the rip and the blast themselves, a torn page.
    /// They are seen by whoever sees the enemy, even while Lancelot himself is in the fog, so they have their own layer.
    /// </summary>
    sealed class LancelotMarks
    {
        const string Rohan = "Rohan/Sfx/", Bruno = "Bruno/Sfx/", Kira = "Kira/Sfx/";
        const float RiftBeat = 0.16f, SlowBeat = 0.55f, FastBeat = 0.14f, PageTime = 0.6f, PageHeight = 1.05f;

        struct Page
        {
            public Vector3 From, Swing;
            public Quaternion Turn;
            public Vector3 Spin;
            public float Age, Size, Life;
            /// <summary>The page itself goes to the hand, the scraps just fly apart.</summary>
            public bool ToHand;
        }

        static Material paper;
        static Mesh sheet;

        readonly List<Page> pages = new List<Page>();
        LancelotFx fx;
        float beatWait;

        /// <summary>The layer that does not hide together with him: whoever draws here checks first that the place itself is seen.</summary>
        public LancelotFx Fx(UnitViews owner) => fx ??= new LancelotFx(owner.transform);

        public void Clear()
        {
            fx?.Clear();
            pages.Clear();
        }

        public void Dispose()
        {
            fx?.Dispose();
            fx = null;
            pages.Clear();
        }

        public void Rip(UnitViews owner, UnitViews.Entry e, Vector3 at)
        {
            var camera = Camera.main;
            var toCamera = camera != null ? -camera.transform.forward : Vector3.back;
            toCamera.y = 0f;
            Fx(owner).Rip(at, toCamera.sqrMagnitude > 1e-4f ? toCamera.normalized : Vector3.back);
            Sound(owner, e, at, Bruno + "S_5bct_zipper3", 0.8f);
            Sound(owner, e, at, Kira + "S_gim_thunder_hit", 0.7f);
        }

        public void Blast(UnitViews owner, UnitViews.Entry e, Vector3 at, float radius)
        {
            Fx(owner).Blast(at, radius);
            Sound(owner, e, at, Kira + "S_kira", 0.9f);
            Sound(owner, e, at, Kira + "S_fireHit", 0.9f);
            Sound(owner, e, at, Kira + "S_fire2", 0.8f);
        }

        /// <summary>It sounds where it happens, not where he stands: he may be in the fog.</summary>
        public static void Sound(UnitViews owner, UnitViews.Entry e, Vector3 at, string clip, float volume) =>
            owner.PlayPositionalSound(clip, at, e.CurrentUnit?.TimeScale ?? 1f, e.CurrentUnit?.Id ?? -1, volume);

        public void Tear(UnitViews.Entry e, Vector3 at, Vector3 direction)
        {
            var chest = at + Vector3.up * 1.3f;
            pages.Add(new Page { From = chest, Swing = Vector3.up * 0.7f, Turn = Quaternion.LookRotation(-direction), Spin = new Vector3(60f, 260f, 90f), Size = 1f, Life = PageTime, ToHand = true });
            for (int i = 0; i < 7; i++)
                pages.Add(new Page
                {
                    From = chest + Random.insideUnitSphere * 0.25f, Swing = (Random.insideUnitSphere - direction * 0.6f + Vector3.up * 0.5f) * 1.6f, Turn = Random.rotation,
                    Spin = Random.insideUnitSphere * 500f, Size = Random.Range(0.18f, 0.4f), Life = Random.Range(0.45f, 0.8f),
                });
            UnitViews.PlaySound(e, Rohan + "S_page_rip", 1f);
        }

        /// <summary>Beats of the marks that live on enemies now.</summary>
        public void StepMarks(UnitViews owner, Simulation world, Unit unit, Unit viewer)
        {
            beatWait -= owner.wasWorldPaused ? 0f : Time.deltaTime;
            if (beatWait > 0f || world == null) return;
            beatWait = RiftBeat;
            for (int i = 0; i < world.Units.Count; i++)
            {
                var enemy = world.Units[i];
                if (enemy.Team == unit.Team || !enemy.IsAlive) continue;
                for (int m = 0; m < enemy.Modifiers.Count; m++)
                {
                    var mark = enemy.Modifiers[m];
                    if (mark.Caster == null || mark.Caster.Id != unit.Id || !(mark is LancelotRiftModifier || mark is LancelotBombModifier)) continue;
                    if (viewer != null && !world.IsVisibleToTeam(enemy, viewer.Team)) continue;
                    float hurry = Mathf.Clamp01(1f - mark.Remaining / 3f);
                    Fx(owner).Mark(WorldScale.ToWorld(enemy.Position), mark is LancelotBombModifier ? 0.35f + 0.65f * hurry : 0.2f);
                    if (mark is LancelotBombModifier) beatWait = Mathf.Lerp(SlowBeat, FastBeat, hurry);
                }
            }
        }

        /// <param name="seen">His body is seen: otherwise the page must not show the way to his hand.</param>
        public void Step(float dt, Vector3 hand, Quaternion rotation, Camera camera, bool seen)
        {
            fx?.Step(dt, hand, rotation, camera, dashing: false, visible: camera != null && !FollowCamera.BlackBackdropActive);
            if (pages.Count == 0 || !EnsurePaper()) return;
            for (int i = pages.Count - 1; i >= 0; i--)
            {
                var page = pages[i];
                page.Age += dt;
                if (page.ToHand && !seen)
                {
                    pages.RemoveAt(i);
                    continue;
                }
                if (page.Age >= page.Life)
                {
                    if (page.ToHand) fx?.Crumble(hand);
                    pages.RemoveAt(i);
                    continue;
                }
                pages[i] = page;
                float t = page.Age / page.Life;
                var at = page.ToHand
                    ? Vector3.Lerp(page.From, hand, t * t) + page.Swing * (4f * t * (1f - t))
                    : page.From + page.Swing * (1f - (1f - t) * (1f - t)) + Vector3.down * (1.2f * t * t);
                float size = page.Size * PageHeight * (page.ToHand ? 1f - 0.35f * t : 1f - t);
                var matrix = Matrix4x4.TRS(at, page.Turn * Quaternion.Euler(page.Spin * t), new Vector3(size * 0.72f, size, size));
                Graphics.RenderMesh(new RenderParams(paper) { worldBounds = new Bounds(at, Vector3.one * 2f) }, sheet, 0, matrix);
            }
        }

        static bool EnsurePaper()
        {
            if (sheet == null) sheet = BuildSheet();
            if (paper != null) return true;
            var source = Resources.Load<Material>("Vfx/RohanPage2Ref");
            if (source == null) return false;
            paper = new Material(source) { name = "Lancelot torn page", hideFlags = HideFlags.HideAndDontSave };
            paper.SetColor("_PaperTint", new Color(0.95f, 0.20f, 0.18f));
            paper.SetColor("_BackTint", new Color(0.55f, 0.08f, 0.09f));
            paper.SetColor("_TearRimColor", new Color(2.6f, 0.35f, 0.28f));
            paper.SetColor("_GlowColor", new Color(2.4f, 0.25f, 0.22f));
            paper.SetColor("_GoldGlow", new Color(2.2f, 0.3f, 0.2f));
            paper.SetVector("_TearMask", new Vector4(1f, 0f, 1f, 1f));
            return true;
        }

        // A sheet one metre wide and high, bent like paper in the wind.
        static Mesh BuildSheet()
        {
            const int n = 9;
            var v = new Vector3[n * 2];
            var uv = new Vector2[n * 2];
            var tris = new int[(n - 1) * 6];
            for (int i = 0; i < n; i++)
            {
                float f = i / (n - 1f);
                for (int s = 0; s < 2; s++)
                {
                    v[i * 2 + s] = new Vector3(s - 0.5f, f - 0.5f, 0.16f * Mathf.Sin(f * Mathf.PI * 1.4f));
                    uv[i * 2 + s] = new Vector2(s, f);
                }
                if (i == n - 1) break;
                int a = i * 2, t = i * 6;
                tris[t] = a; tris[t + 1] = a + 2; tris[t + 2] = a + 1;
                tris[t + 3] = a + 1; tris[t + 4] = a + 2; tris[t + 5] = a + 3;
            }
            var mesh = new Mesh { name = "Lancelot torn page", hideFlags = HideFlags.HideAndDontSave, vertices = v, uv = uv, triangles = tris };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static void DisposeSharedAssets()
        {
            ViewRuntimeUtils.DestroySafe(ref paper);
            ViewRuntimeUtils.DestroySafe(ref sheet);
        }

#if UNITY_EDITOR
        [UnityEditor.InitializeOnLoadMethod]
        static void HookEditorCleanup() => UnityEditor.AssemblyReloadEvents.beforeAssemblyReload += DisposeSharedAssets;
#endif
    }
}