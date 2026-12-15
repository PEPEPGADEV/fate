using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        sealed partial class MasterLoadoutView
        {
            public Transform Hand;
            public bool HandSearched;
            public VfxPlayer.Effect ShiroCastFx;
            public int SeenShiroHomingTarget = -1;
            public byte SeenShiroHomingSeq;
            public float ShiroHomingSummonTime = -10f;
            public readonly HashSet<byte> SeenShiroMatSeqs = new HashSet<byte>();

            public void CleanupShiro()
            {
                ShiroCastFx?.Destroy();
                ShiroCastFx = null;
                SeenShiroHomingTarget = -1;
                SeenShiroHomingSeq = 0;
                ShiroHomingSummonTime = -10f;
                SeenShiroMatSeqs.Clear();
            }

            public void OnAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                if (ev.AbilityIndex < 0 || ev.AbilityIndex >= unit.Abilities.Count) return;
                if (TryHandleSealAbilityCue(owner, unit, in ev)) return;
                if (unit.Abilities[ev.AbilityIndex] is RinBoundedField rf)
                {
                    HandleRinFieldCue(owner, this, e, unit, rf, in ev, own, hidden);
                    return;
                }
                if (unit.Abilities[ev.AbilityIndex] is LenSleepOrb)
                {
                    HandleLenOrbCue(owner, e, unit, in ev, own, hidden);
                    return;
                }
                if (!(unit.Abilities[ev.AbilityIndex] is ShiroSwordBarrage sb)) return;
                if (ev.Position != default && !owner.IsPointVisible(ev.Position)) return;

                var worldPos = ev.Position != default ? WorldScale.ToWorld(ev.Position) : e.Transform.position;
                var hitPos = worldPos + Vector3.up * ShiroWeaponHeight;
                switch (ev.SecondaryId)
                {
                    case ShiroSwordBarrage.CueSwordHit:
                    {
                        var rot = Quaternion.LookRotation(owner.ResolveShiroImpactDir(e, sb, hitPos, isHoming: false), Vector3.up);
                        float seed = owner.shiroVisualTime * 7.3f + (ev.Id & 31) * 0.41f;
                        owner.SpawnShiroFxBurst(hitPos, rot, 0.82f, 0.22f, ShiroWeaponMeshes.FxModeImpactBurst, seed + 1.3f, warmTint: false, horizontal: true);
                        owner.SpawnShiroFxBurst(hitPos, rot, 0.84f, 0.22f, ShiroWeaponMeshes.FxModeLaunchRing, seed, warmTint: false, horizontal: false);
                        owner.PlayShiroSound("Vespa/vespa_r_hit", worldPos, unit, ref owner.shiroLastImpactSoundTime, 0.09f, 0.24f);
                        break;
                    }
                    case ShiroSwordBarrage.CueHomingSwordHit:
                    {
                        var homingPos = hitPos + Vector3.up * 0.04f;
                        var rot = Quaternion.LookRotation(owner.ResolveShiroImpactDir(e, sb, homingPos, isHoming: true), Vector3.up);
                        float seed = owner.shiroVisualTime * 11.1f + (ev.Id & 31) * 0.57f;
                        owner.SpawnShiroFxBurst(homingPos, rot, 0.94f, 0.24f, ShiroWeaponMeshes.FxModePierceSlash, seed, warmTint: true, horizontal: false);
                        owner.SpawnShiroFxBurst(homingPos, rot, 0.88f, 0.24f, ShiroWeaponMeshes.FxModeImpactBurst, seed + 1.7f, warmTint: true, horizontal: true);
                        owner.SpawnShiroFxBurst(homingPos, rot, 0.70f, 0.20f, ShiroWeaponMeshes.FxModeLaunchRing, seed + 2.9f, warmTint: true, horizontal: false);
                        owner.PlayShiroSound("Vespa/vespa_r_hit", worldPos, unit, ref owner.shiroLastImpactSoundTime, 0.09f, 0.24f);
                        break;
                    }
                    case ShiroSwordBarrage.CuePipeHit:
                    {
                        var rot = Quaternion.LookRotation(owner.ResolveShiroImpactDir(e, sb, hitPos, isHoming: false), Vector3.up);
                        float seed = owner.shiroVisualTime * 5.9f + (ev.Id & 31) * 0.37f;
                        owner.SpawnShiroFxBurst(hitPos, rot, 0.74f, 0.20f, ShiroWeaponMeshes.FxModeImpactBurst, seed, warmTint: false, horizontal: true);
                        owner.PlayShiroSound("LiShuwen/K-UW-HitDuang", worldPos, unit, ref owner.shiroLastImpactSoundTime, 0.09f, 0.28f);
                        break;
                    }
                    case ShiroSwordBarrage.CueSwordClashLatch:
                    {
                        var rot = Quaternion.LookRotation(owner.ResolveShiroImpactDir(e, sb, hitPos, isHoming: false), Vector3.up);
                        float seed = owner.shiroVisualTime * 9.7f + (ev.Id & 31) * 0.49f;
                        owner.SpawnShiroFxBurst(hitPos, rot, 0.64f, 0.13f, ShiroWeaponMeshes.FxModeImpactBurst, seed, warmTint: false, horizontal: true);
                        owner.SpawnShiroFxBurst(hitPos, rot, 0.84f, 0.16f, ShiroWeaponMeshes.FxModeLaunchRing, seed + 1.1f, warmTint: false, horizontal: false);
                        owner.PlayShiroSound("Vespa/vespa_slash_2", worldPos, unit, ref owner.shiroLastClashSoundTime, 0.09f, 0.24f);
                        break;
                    }
                    case ShiroSwordBarrage.CueSelfOrbit:
                    case ShiroSwordBarrage.CueEnemyHoming:
                        owner.PlayShiroSound("Masters/rin_f_gem", worldPos, unit, ref owner.shiroLastTraceSoundTime, 0.16f, 0.30f);
                        break;
                }
            }
        }

        sealed class ShiroWeaponSlot
        {
            public GameObject Go;
            public Transform Transform;
            public MeshFilter Filter;
            public MeshRenderer Renderer;
            public bool HasBlock;
        }

        struct ShiroFxBurst
        {
            public Vector3 Position;
            public Quaternion Rotation;
            public float Age;
            public float Duration;
            public float Scale;
            public float Mode;
            public float Seed;
            public bool WarmTint;
            public bool Horizontal;
        }

        readonly List<ShiroWeaponSlot> shiroWeaponPool = new List<ShiroWeaponSlot>(48);
        readonly List<ShiroFxBurst> shiroFxBursts = new List<ShiroFxBurst>(48);

        Mesh shiroPipeMesh;
        Mesh shiroSwordMesh;
        Mesh shiroFxQuadXY;
        Mesh shiroSpeedWakeMesh;
        Mesh shiroTraceMotesMesh;
        Mesh shiroClashSparksMesh;
        Mesh shiroImpactConeMesh;
        Material shiroPipeMat;
        Material shiroSwordMat;
        Material shiroHomingSwordMat;
        Material shiroTraceFxMat;
        MaterialPropertyBlock shiroPropBlock;
        const float ShiroSoundMinDist = 7f;
        const float ShiroSoundMaxDist = 42f;
        float shiroVisualTime;
        float shiroLastTraceSoundTime = -10f;
        float shiroLastImpactSoundTime = -10f;
        float shiroLastClashSoundTime = -10f;

        void PlayShiroSound(string clipPath, Vector3 worldPos, Unit unit, ref float lastTime, float minGap, float volumeScale)
        {
            if (shiroVisualTime - lastTime < minGap && shiroVisualTime >= lastTime) return;
            lastTime = shiroVisualTime;
            PlayPositionalSound(clipPath, worldPos, unit.TimeScale, unit.Id, volumeScale, ShiroSoundMinDist, ShiroSoundMaxDist);
        }

        Vector3 ResolveShiroImpactDir(Entry masterEntry, ShiroSwordBarrage sb, Vector3 hitPos, bool isHoming)
        {
            float bestDistSq = 20f;
            int bestIndex = -1;
            for (int i = 0; i < shiroProjHistory.Count; i++)
            {
                var tr = shiroProjHistory[i];
                if (tr.CueConsumed || tr.IsHoming != isHoming) continue;
                var delta = tr.Position - hitPos;
                delta.y = 0f;
                float d2 = delta.sqrMagnitude;
                if (d2 < bestDistSq) { bestDistSq = d2; bestIndex = i; }
            }
            if (bestIndex >= 0)
            {
                var tr = shiroProjHistory[bestIndex];
                tr.CueConsumed = true;
                shiroProjHistory[bestIndex] = tr;
                if (tr.Direction.sqrMagnitude > 1e-4f) return tr.Direction.normalized;
            }

            var latched = sb.LatchedSwords;
            if (!isHoming && latched.Count > 0)
            {
                var last = latched[latched.Count - 1];
                return new Vector3(Mathf.Cos(last.PushAngle), 0f, Mathf.Sin(last.PushAngle)).normalized;
            }
            if (masterEntry?.Transform != null)
            {
                var fromMaster = hitPos - masterEntry.Transform.position;
                fromMaster.y = 0f;
                if (fromMaster.sqrMagnitude > 1e-4f) return fromMaster.normalized;
                var fwd = masterEntry.Transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude > 1e-4f) return fwd.normalized;
            }
            return Vector3.forward;
        }

        void SpawnShiroFxBurst(Vector3 pos, Quaternion rot, float scale, float duration, float mode, float seed, bool warmTint, bool horizontal)
        {
            if (shiroFxBursts.Count >= 48) shiroFxBursts.RemoveAt(0);
            shiroFxBursts.Add(new ShiroFxBurst
            {
                Position = pos,
                Rotation = rot,
                Age = 0f,
                Duration = duration,
                Scale = scale,
                Mode = mode,
                Seed = seed,
                WarmTint = warmTint,
                Horizontal = horizontal,
            });
        }

        void StepAndDrawShiroFxBursts(bool worldPaused, ref int used)
        {
            if (shiroFxBursts.Count == 0) return;
            EnsureShiroWeaponAssets();
            for (int i = shiroFxBursts.Count - 1; i >= 0; i--)
            {
                var b = shiroFxBursts[i];
                if (!worldPaused) b.Age += frameDt;
                if (b.Age >= b.Duration)
                {
                    shiroFxBursts.RemoveAt(i);
                    continue;
                }
                shiroFxBursts[i] = b;

                float u = Mathf.Clamp01(b.Age / b.Duration);
                float easeOut = 1f - (1f - u) * (1f - u);

                if (b.Mode < 0.5f)
                {
                    float alpha = u < 0.18f ? (u / 0.18f) : Mathf.Pow(1f - (u - 0.18f) / 0.82f, 1.5f);
                    float scale = b.Scale * Mathf.Lerp(0.45f, 1.12f, easeOut);
                    var col = b.WarmTint
                        ? new Color(1.0f, 0.78f, 0.34f, alpha * 0.88f)
                        : new Color(0.14f, 0.96f, 0.88f, alpha * 0.88f);
                    var sealRot = b.Horizontal
                        ? Quaternion.Euler(90f, b.Age * 45f, 0f)
                        : b.Rotation * Quaternion.Euler(0f, 0f, b.Age * 90f);
                    PlaceShiroShaderFx(ref used, shiroFxQuadXY, b.Position, sealRot, scale, b.Mode, u, b.Seed, col);
                }
                else if (b.Mode < 1.5f)
                {
                    float alpha = (1f - u) * 0.88f;
                    var col = b.WarmTint
                        ? new Color(1.0f, 0.82f, 0.42f, alpha)
                        : new Color(0.32f, 0.98f, 1.0f, alpha);
                    PlaceShiroShaderFx(ref used, shiroFxQuadXY, b.Position, b.Rotation, b.Scale * Mathf.Lerp(0.70f, 1.32f, easeOut), b.Mode, u, b.Seed, col);
                }
                else if (b.Mode < 5.5f)
                {
                    float alpha = (1f - u * 0.88f) * 0.92f;
                    var col = b.WarmTint
                        ? new Color(1.0f, 0.78f, 0.32f, alpha)
                        : new Color(0.24f, 0.96f, 1.0f, alpha);
                    var burstRot = b.Horizontal ? Quaternion.Euler(90f, b.Seed * 40f, 0f) : b.Rotation;
                    PlaceShiroShaderFx(ref used, shiroFxQuadXY, b.Position, burstRot, b.Scale * Mathf.Lerp(0.80f, 1.20f, easeOut), b.Mode, u, b.Seed, col);
                }
                else
                {
                    float alpha = (1f - u * 0.86f) * 0.92f;
                    var col = b.WarmTint
                        ? new Color(1.0f, 0.76f, 0.30f, alpha)
                        : new Color(0.26f, 0.96f, 1.0f, alpha);
                    PlaceShiroShaderFx(ref used, shiroImpactConeMesh, b.Position, b.Rotation, b.Scale, b.Mode, u, b.Seed, col);
                }
            }
        }

        void PlaceShiroSpeedWake(ref int used, Vector3 pos, Quaternion rot, float scale, bool warmTint, float thrustPulse, float seed, float alphaScale = 1f)
        {
            float baseAlpha = Mathf.Lerp(0.46f, 0.68f, Mathf.Clamp01(thrustPulse * 0.65f)) * alphaScale;
            var col = warmTint
                ? new Color(1.0f, 0.76f, 0.28f, baseAlpha)
                : new Color(0.22f, 0.92f, 1.0f, baseAlpha);
            PlaceShiroShaderFx(ref used, shiroSpeedWakeMesh, pos, rot, scale,
                ShiroWeaponMeshes.FxModeSpeedWake, thrustPulse, seed, col);
        }

        void PlaceShiroShaderFx(ref int used, Mesh mesh, Vector3 pos, Quaternion rot, float scale, float mode, float progress, float seed, Color color)
        {
            if (color.a <= 0.01f) return;
            var slot = AcquireShiroSlot(ref used);
            if (slot.Filter.sharedMesh != mesh) slot.Filter.sharedMesh = mesh;
            if (slot.Renderer.sharedMaterial != shiroTraceFxMat) slot.Renderer.sharedMaterial = shiroTraceFxMat;
            shiroPropBlock ??= new MaterialPropertyBlock();
            shiroPropBlock.Clear();
            shiroPropBlock.SetColor(ShiroWeaponMeshes.IdColor, color);
            shiroPropBlock.SetFloat(ShiroWeaponMeshes.IdMode, mode);
            shiroPropBlock.SetFloat(ShiroWeaponMeshes.IdProgress, progress);
            shiroPropBlock.SetFloat(ShiroWeaponMeshes.IdSeed, seed);
            slot.Renderer.SetPropertyBlock(shiroPropBlock);
            slot.HasBlock = true;
            slot.Transform.SetPositionAndRotation(pos, rot);
            slot.Transform.localScale = Vector3.one * scale;
            if (!slot.Go.activeSelf) slot.Go.SetActive(true);
        }

        ShiroWeaponSlot AcquireShiroSlot(ref int used)
        {
            if (used < shiroWeaponPool.Count) return shiroWeaponPool[used++];
            var go = new GameObject("ShiroProjectedWeapon") { hideFlags = HideFlags.DontSave };
            var mf = go.AddComponent<MeshFilter>();
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            var slot = new ShiroWeaponSlot { Go = go, Transform = go.transform, Filter = mf, Renderer = mr };
            shiroWeaponPool.Add(slot);
            used++;
            return slot;
        }

        void PlaceShiroWeapon(ref int used, Mesh mesh, Material mat, Vector3 pos, Quaternion rot, float scale, float materializeProgress = 1f)
        {
            var slot = AcquireShiroSlot(ref used);
            if (slot.Filter.sharedMesh != mesh) slot.Filter.sharedMesh = mesh;
            if (slot.Renderer.sharedMaterial != mat) slot.Renderer.sharedMaterial = mat;
            if (materializeProgress < 0.999f || materializeProgress > 1.001f)
            {
                shiroPropBlock ??= new MaterialPropertyBlock();
                shiroPropBlock.Clear();
                shiroPropBlock.SetFloat(ShiroWeaponMeshes.IdProgress, materializeProgress);
                slot.Renderer.SetPropertyBlock(shiroPropBlock);
                slot.HasBlock = true;
            }
            else if (slot.HasBlock)
            {
                slot.Renderer.SetPropertyBlock(null);
                slot.HasBlock = false;
            }
            slot.Transform.SetPositionAndRotation(pos, rot);
            slot.Transform.localScale = Vector3.one * scale;
            if (!slot.Go.activeSelf) slot.Go.SetActive(true);
        }

        void HideShiroWorldVisuals()
        {
            shiroFxBursts.Clear();
            shiroProjHistory.Clear();
            shiroSeenProjIds.Clear();
            shiroLatchVisuals.Clear();
            shiroLastTraceSoundTime = -10f;
            shiroLastImpactSoundTime = -10f;
            shiroLastClashSoundTime = -10f;
            for (int i = 0; i < shiroWeaponPool.Count; i++)
                if (shiroWeaponPool[i].Go != null && shiroWeaponPool[i].Go.activeSelf)
                    shiroWeaponPool[i].Go.SetActive(false);
        }

        void DisposeShiroWorldVisuals()
        {
            HideShiroWorldVisuals();
            for (int i = 0; i < shiroWeaponPool.Count; i++)
                if (shiroWeaponPool[i].Go != null) Destroy(shiroWeaponPool[i].Go);
            shiroWeaponPool.Clear();
            if (shiroPipeMesh != null) { Destroy(shiroPipeMesh); shiroPipeMesh = null; }
            if (shiroSwordMesh != null) { Destroy(shiroSwordMesh); shiroSwordMesh = null; }
            if (shiroFxQuadXY != null) { Destroy(shiroFxQuadXY); shiroFxQuadXY = null; }
            if (shiroSpeedWakeMesh != null) { Destroy(shiroSpeedWakeMesh); shiroSpeedWakeMesh = null; }
            if (shiroTraceMotesMesh != null) { Destroy(shiroTraceMotesMesh); shiroTraceMotesMesh = null; }
            if (shiroClashSparksMesh != null) { Destroy(shiroClashSparksMesh); shiroClashSparksMesh = null; }
            if (shiroImpactConeMesh != null) { Destroy(shiroImpactConeMesh); shiroImpactConeMesh = null; }
            if (shiroPipeMat != null) { Destroy(shiroPipeMat); shiroPipeMat = null; }
            if (shiroSwordMat != null) { Destroy(shiroSwordMat); shiroSwordMat = null; }
            if (shiroHomingSwordMat != null) { Destroy(shiroHomingSwordMat); shiroHomingSwordMat = null; }
            if (shiroTraceFxMat != null) { Destroy(shiroTraceFxMat); shiroTraceFxMat = null; }
        }

        void EnsureShiroWeaponAssets()
        {
            if (shiroPipeMesh == null) shiroPipeMesh = ShiroWeaponMeshes.BuildPipeMesh();
            if (shiroSwordMesh == null) shiroSwordMesh = ShiroWeaponMeshes.BuildSwordMesh();
            if (shiroFxQuadXY == null) shiroFxQuadXY = ShiroWeaponMeshes.BuildUnitQuadXY(0.75f);
            if (shiroSpeedWakeMesh == null) shiroSpeedWakeMesh = ShiroWeaponMeshes.BuildCrossedBladeQuad("ShiroSpeedWakeQuad", 0.19f, -1.75f, 0.72f);
            if (shiroTraceMotesMesh == null) shiroTraceMotesMesh = ShiroWeaponMeshes.BuildCrossedBladeQuad("ShiroTraceMotesQuad", 0.42f, -0.68f, 1.16f);
            // Tip-anchored braking bow-shock & sparks (tip z=1.08 sits at uv.y=0.891): cone & sparks stream strictly backward off the tip.
            if (shiroClashSparksMesh == null) shiroClashSparksMesh = ShiroWeaponMeshes.BuildCrossedBladeQuad("ShiroClashSparksQuad", 0.78f, -0.55f, 1.28f);
            if (shiroImpactConeMesh == null) shiroImpactConeMesh = ShiroWeaponMeshes.BuildCrossedBladeQuad("ShiroImpactConeQuad", 0.72f, -1.05f, 0.95f);
            if (shiroPipeMat == null)
                shiroPipeMat = ShiroWeaponMeshes.CreateWeaponMaterial("ShiroPipeMat",
                    new Color(0.58f, 0.63f, 0.70f), new Color(0.32f, 0.36f, 0.42f),
                    new Color(0.08f, 0.20f, 0.28f), new Color(0.12f, 0.96f, 0.88f));
            if (shiroSwordMat == null)
                shiroSwordMat = ShiroWeaponMeshes.CreateWeaponMaterial("ShiroSwordMat",
                    new Color(0.76f, 0.84f, 0.94f), new Color(0.28f, 0.38f, 0.54f),
                    new Color(0.12f, 0.46f, 0.76f), new Color(0.10f, 0.96f, 0.88f));
            if (shiroHomingSwordMat == null)
                shiroHomingSwordMat = ShiroWeaponMeshes.CreateWeaponMaterial("ShiroHomingSwordMat",
                    new Color(0.88f, 0.84f, 0.76f), new Color(0.76f, 0.52f, 0.18f),
                    new Color(0.78f, 0.44f, 0.12f), new Color(0.24f, 0.98f, 0.86f));
            if (shiroTraceFxMat == null)
                shiroTraceFxMat = ShiroWeaponMeshes.CreateTraceFxMaterial();
        }
    }
}
