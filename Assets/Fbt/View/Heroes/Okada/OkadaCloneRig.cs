using Fbt.Core;
using UnityEngine;
using static Fbt.View.UnitViews;

namespace Fbt.View
{
    /// <summary>
    /// Reusable pool of spectral Okada Izo clones split into dedicated channels:
    /// - 3 persistent W/Q/E/T iaido decoy slots (Red 12 PhantomIaido supports up to 3 standing clones at once)
    /// - 3 synchronized iaido dash-lunge slots (animated clone lunges on E/trap/T trigger)
    /// - 3 transient action slots for F Pincers, Q flanking clones, and Shimatsuken DashSlash.
    /// Uses <see cref="ViewRuntimeUtils.DestroySafe"/> on teardown and strictly respects fog visibility.
    /// </summary>
    internal sealed class OkadaCloneRig
    {
        const string DashRedVfx = "particles/_2okada/okada_dash_red.vpcf";
        const string DashBlueVfx = "particles/okada/okada_dash.vpcf";

        sealed class Slot
        {
            public GameObject Root;
            public Animation Anim;
            public VfxPlayer.Effect TrailFx;
            public string LastClip;
            public bool Visible;
            public bool LastManslayer;
        }

        readonly Slot[] decoySlots = { new Slot(), new Slot(), new Slot() };
        readonly Slot[] syncDashSlots = { new Slot(), new Slot(), new Slot() };
        readonly Slot[] actionSlots = { new Slot(), new Slot(), new Slot() };
        bool initialized;
        MaterialPropertyBlock tintBlock;

        static readonly int IdBaseColor = Shader.PropertyToID("_BaseColor");
        static readonly Color SpectralManslayerTint = new Color(0.95f, 0.38f, 0.38f, 0.85f);
        static readonly Color SpectralNormalTint = new Color(0.78f, 0.85f, 0.96f, 0.85f);

        void EnsureSlots(UnitViews owner)
        {
            if (initialized) return;
            initialized = true;
            var prefab = owner.GetPreviewPrefab(Loadouts.Okada);
            if (prefab == null) return;

            InitPool(prefab, decoySlots, "OkadaDecoy");
            InitPool(prefab, syncDashSlots, "OkadaSyncDash");
            InitPool(prefab, actionSlots, "OkadaClone");
        }

        static void InitPool(GameObject prefab, Slot[] pool, string prefix)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                var go = Object.Instantiate(prefab);
                go.name = $"{prefix}_{i}";
                go.SetActive(false);
                pool[i].Root = go;
                pool[i].Anim = go.GetComponentInChildren<Animation>();
            }
        }

        public void Sync(UnitViews owner, Unit unit, bool hidden, bool manslayer)
        {
            if (unit == null || !unit.IsAlive || hidden)
            {
                HideAll();
                return;
            }

            // 1. Persistent W / Q / E / T iaido decoys (up to 3 simultaneously under Red 12 PhantomIaido)
            var w = OkadaW.Of(unit);
            int decoyCount = w != null ? Mathf.Min(decoySlots.Length, w.DecoyCount) : 0;
            if (decoyCount > 0) EnsureSlots(owner);
            for (int i = 0; i < decoySlots.Length; i++)
            {
                if (i < decoyCount)
                {
                    var d = w.GetDecoy(i);
                    ShowSlot(decoySlots[i], unit.Id, d.Position, d.Facing, "idiot_jump1", 0.35f, showTrail: false, manslayer: d.Manslayer);
                }
                else
                {
                    HideSlot(decoySlots[i]);
                }
            }

            // 2. Synchronized iaido clone lunges (E / trap-chain / T emerge under Red 12)
            int syncCount = w != null ? Mathf.Min(syncDashSlots.Length, w.SyncDashCount) : 0;
            if (syncCount > 0) EnsureSlots(owner);
            for (int i = 0; i < syncDashSlots.Length; i++)
            {
                if (i < syncCount)
                {
                    var sd = w.GetSyncDash(i);
                    float dur = Mathf.Max(0.01f, sd.TotalDuration);
                    float t = Mathf.Clamp01(1f - sd.Remaining / dur);
                    var pos = System.Numerics.Vector2.Lerp(sd.Start, sd.End, t);
                    var dir = OkadaCommon.SafeDir(sd.End - sd.Start, unit.Facing);
                    ShowSlot(syncDashSlots[i], unit.Id, pos, dir, "pierce_jump", 1.5f, showTrail: true, manslayer: sd.Manslayer);
                }
                else
                {
                    HideSlot(syncDashSlots[i]);
                }
            }

            // 3. Transient action clones: F Pincers (2 or 3) -> Q Flanking (2) -> Shimatsuken DashClone (1)
            var f = OkadaF.Of(unit);
            if (f != null && f.CloneStage != OkadaFCloneStage.None && f.PhantomCount > 0)
            {
                EnsureSlots(owner);
                float t = 0f;
                string clip = f.CloneStage == OkadaFCloneStage.Charging ? "idiot_jump1" : "dash_run";
                float speed = f.CloneStage == OkadaFCloneStage.Charging ? 0.6f : 1.8f;
                if (f.CloneStage == OkadaFCloneStage.Dashing)
                {
                    float dur = Mathf.Max(0.01f, f.ClonesDashTime);
                    t = Mathf.Clamp01(1f - f.CloneTimer / dur);
                }
                bool showTrail = f.CloneStage == OkadaFCloneStage.Dashing;
                int count = Mathf.Min(3, f.PhantomCount);
                for (int i = 0; i < actionSlots.Length; i++)
                {
                    if (i < count)
                    {
                        var start = f.GetPhantomStart(i);
                        var end = f.GetPhantomEnd(i);
                        var pos = System.Numerics.Vector2.Lerp(start, end, t);
                        var dir = OkadaCommon.SafeDir(end - start, unit.Facing);
                        ShowSlot(actionSlots[i], unit.Id, pos, dir, clip, speed, showTrail, f.CloneManslayer);
                    }
                    else
                    {
                        HideSlot(actionSlots[i]);
                    }
                }
                return;
            }

            var q = OkadaQ.Of(unit);
            if (q != null && q.ClonesActive)
            {
                EnsureSlots(owner);
                float progress = Mathf.Clamp01(1f - q.ClonesRemaining / 0.34f);
                var posL = System.Numerics.Vector2.Lerp(q.CloneLeftStart, q.CloneLeftEnd, progress);
                var posR = System.Numerics.Vector2.Lerp(q.CloneRightStart, q.CloneRightEnd, progress);
                var dirL = OkadaCommon.SafeDir(q.CloneLeftEnd - q.CloneLeftStart, unit.Facing);
                var dirR = OkadaCommon.SafeDir(q.CloneRightEnd - q.CloneRightStart, unit.Facing);
                ShowSlot(actionSlots[0], unit.Id, posL, dirL, "pierce_jump", 1.1f, showTrail: true, manslayer: q.ClonesManslayer);
                ShowSlot(actionSlots[1], unit.Id, posR, dirR, "pierce_jump", 1.1f, showTrail: true, manslayer: q.ClonesManslayer);
                HideSlot(actionSlots[2]);
                return;
            }

            var shim = OkadaShimatsuken.Of(unit);
            if (shim != null && shim.DashCloneActive)
            {
                EnsureSlots(owner);
                float t = Mathf.Clamp01(1f - shim.DashCloneTimer / 0.22f);
                var pos = System.Numerics.Vector2.Lerp(shim.DashCloneStart, shim.DashCloneEnd, t);
                var dir = OkadaCommon.SafeDir(shim.DashCloneEnd - shim.DashCloneStart, unit.Facing);
                ShowSlot(actionSlots[0], unit.Id, pos, dir, "dash_run", 1.4f, showTrail: true, manslayer: manslayer);
                HideSlot(actionSlots[1]);
                HideSlot(actionSlots[2]);
                return;
            }

            HidePool(actionSlots);
        }

        void ShowSlot(Slot slot, int unitId, System.Numerics.Vector2 simPos, System.Numerics.Vector2 simDir,
            string clip, float speed, bool showTrail, bool manslayer)
        {
            if (slot.Root == null) return;

            var worldPos = WorldScale.ToWorld(simPos);
            var mw = MapWorld.Current;
            if (mw != null && mw.TrySampleVisualGroundY(worldPos.x, worldPos.z, worldPos.y, out float visY) && visY > worldPos.y)
                worldPos.y = visY;
            var rot = WorldScale.ToRotation(simDir, Quaternion.identity);

            if (!slot.Visible || slot.LastManslayer != manslayer)
            {
                slot.Root.SetActive(true);
                slot.Visible = true;
                slot.LastManslayer = manslayer;
                ApplyTint(slot.Root, manslayer ? SpectralManslayerTint : SpectralNormalTint);
            }
            slot.Root.transform.SetPositionAndRotation(worldPos, rot);

            if (slot.Anim != null && !string.IsNullOrEmpty(clip) && slot.Anim[clip] != null)
            {
                var st = slot.Anim[clip];
                st.speed = speed;
                if (slot.LastClip != clip || !slot.Anim.IsPlaying(clip))
                {
                    st.time = 0f;
                    slot.Anim.Play(clip);
                    slot.LastClip = clip;
                }
            }

            string trailPath = manslayer ? DashRedVfx : DashBlueVfx;
            SyncLoopEffect(ref slot.TrailFx, showTrail, trailPath, unitId, worldPos + Vector3.up * 0.9f, rot);
        }

        void ApplyTint(GameObject root, Color tint)
        {
            tintBlock ??= new MaterialPropertyBlock();
            tintBlock.SetColor(IdBaseColor, tint);
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
                renderers[i].SetPropertyBlock(tintBlock);
        }

        static void HideSlot(Slot slot)
        {
            if (slot.Visible && slot.Root != null)
            {
                slot.Root.SetActive(false);
                slot.Visible = false;
                slot.LastClip = null;
            }
            if (slot.TrailFx != null)
            {
                if (slot.TrailFx.IsAlive) slot.TrailFx.Stop();
                slot.TrailFx = null;
            }
        }

        static void HidePool(Slot[] pool)
        {
            for (int i = 0; i < pool.Length; i++)
                HideSlot(pool[i]);
        }

        public void HideAll()
        {
            HidePool(decoySlots);
            HidePool(syncDashSlots);
            HidePool(actionSlots);
        }

        static void DisposePool(Slot[] pool)
        {
            for (int i = 0; i < pool.Length; i++)
            {
                HideSlot(pool[i]);
                if (pool[i].Root != null)
                {
                    ViewRuntimeUtils.DestroySafe(pool[i].Root);
                    pool[i].Root = null;
                }
                pool[i].Anim = null;
                pool[i].LastClip = null;
                pool[i].Visible = false;
            }
        }

        public void Dispose()
        {
            DisposePool(decoySlots);
            DisposePool(syncDashSlots);
            DisposePool(actionSlots);
            initialized = false;
        }

        internal static string FastSlashClip(int index) => (index & 3) switch
        {
            0 => "horizontal_fast1",
            1 => "attack_double1",
            2 => "attack_horizontal1",
            _ => "attack_horizontal_3",
        };
    }
}
