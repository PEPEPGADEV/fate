using Fbt.Core;
using UnityEngine;

namespace Fbt.View
{
    /// <summary>
    /// Presentation for Pepsiman Race vending machines (8 Pepsi/Cola neutral dispensers + 2 finish-line target machines).
    /// Machine positions remain visible through fog of war, while the 15 s cooldown bar above each dispenser
    /// is shown strictly when the local player's team currently has direct vision of that machine.
    /// </summary>
    internal sealed class PepsimanVendingView : UnitViews.IUnitLoadoutView
    {
        const string PepsiVendingPath = "Events/Pepsiman/Vending/pepsi_vending";
        const string ColaVendingPath = "Events/Pepsiman/Vending/cola_vending";

        static GameObject cachedPepsiPrefab;
        static GameObject cachedColaPrefab;

        GameObject cdRoot;
        Transform cdFill;
        Material cdBgMat;
        Material cdFillMat;
        GameObject beaconPillar;
        Material beaconMat;
        float lastKnownCd;
        float shakeRemaining;

        public GameObject ResolveModelPrefab(UnitViews owner, Simulation world, Unit unit)
        {
            bool isCola = unit != null && unit.Loadout == Loadouts.ColaVending;
            if (isCola)
            {
                if (cachedColaPrefab == null) cachedColaPrefab = Resources.Load<GameObject>(ColaVendingPath);
                return cachedColaPrefab;
            }
            if (cachedPepsiPrefab == null) cachedPepsiPrefab = Resources.Load<GameObject>(PepsiVendingPath);
            return cachedPepsiPrefab;
        }

        public void MarkSeen(Simulation drawnWorld, Unit unit, UnitViews.Entry e, bool resetActive) { }

        public bool StepHeroView(UnitViews owner, UnitViews.Entry e, int entryIndex, Simulation drawnWorld,
            Unit unit, bool hidden, bool ownHeroUnit, Unit ownUnit, float unitSpeed)
        {
            if (unit == null || !unit.IsAlive || e?.Transform == null)
            {
                HideOverlays();
                return false;
            }

            if (unit.Loadout == Loadouts.PepsimanTargetMachine)
            {
                UpdateFinishBeacon(e, unit, ownUnit);
                return false;
            }

            var vmMod = PepsimanVendingModifier.Of(unit);
            if (vmMod == null)
            {
                HideOverlays();
                return false;
            }

            // Detect fresh dispense trigger for a crisp cabinet bump animation.
            if (vmMod.CooldownRemaining > lastKnownCd + 1f)
                shakeRemaining = 0.28f;
            lastKnownCd = vmMod.CooldownRemaining;

            Transform modelRoot = e.Renderers != null && e.Renderers.Length > 0 && e.Renderers[0] != null
                ? e.Renderers[0].transform : null;
            if (modelRoot == e.Transform) modelRoot = null;
            if (shakeRemaining > 0f && modelRoot != null)
            {
                shakeRemaining = Mathf.Max(0f, shakeRemaining - Time.deltaTime);
                float bump = Mathf.Sin((1f - shakeRemaining / 0.28f) * Mathf.PI) * 0.16f;
                modelRoot.localPosition = new Vector3(0f, bump, 0f);
                modelRoot.localScale = new Vector3(1f + bump * 0.45f, 1f + bump * 0.7f, 1f + bump * 0.45f);
            }
            else if (modelRoot != null)
            {
                modelRoot.localPosition = Vector3.zero;
                modelRoot.localScale = Vector3.one;
            }

            // Cooldown indicator is visible ONLY when the local team currently has direct fog-of-war vision!
            int viewerTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : -1);
            bool hasDirectVision = viewerTeam < 0 || drawnWorld.HasDirectTeamVisionOfPoint(unit.Position, viewerTeam);
            UpdateCooldownBar(e, vmMod, hasDirectVision);
            return false;
        }

        void UpdateFinishBeacon(UnitViews.Entry e, Unit unit, Unit ownUnit)
        {
            if (beaconPillar == null)
            {
                beaconPillar = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beaconPillar.name = "PepsimanFinishBeacon";
                Object.Destroy(beaconPillar.GetComponent<Collider>());
                beaconPillar.transform.SetParent(e.Transform, false);
                beaconPillar.transform.localPosition = new Vector3(0f, 3.8f, 0f);
                beaconPillar.transform.localScale = new Vector3(0.55f, 3.8f, 0.55f);
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                beaconMat = new Material(shader);
                var r = beaconPillar.GetComponent<Renderer>();
                r.sharedMaterial = beaconMat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            beaconPillar.SetActive(true);
            int localTeam = ownUnit != null ? ownUnit.Team : (HudChrome.SpectatorTeam >= 0 ? HudChrome.SpectatorTeam : 0);
            bool isAllied = unit.Team == localTeam;
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 4f);
            beaconMat.color = isAllied
                ? new Color(0.15f * pulse, 0.72f * pulse, 1f * pulse, 0.55f)
                : new Color(1f * pulse, 0.28f * pulse, 0.22f * pulse, 0.55f);
            beaconPillar.transform.localScale = new Vector3(0.45f + 0.1f * pulse, 3.8f, 0.45f + 0.1f * pulse);
        }

        void UpdateCooldownBar(UnitViews.Entry e, PepsimanVendingModifier vmMod, bool hasDirectVision)
        {
            if (!hasDirectVision)
            {
                if (cdRoot != null) cdRoot.SetActive(false);
                return;
            }

            if (cdRoot == null)
            {
                cdRoot = new GameObject("VendingCdBar");
                cdRoot.transform.SetParent(e.Transform, false);
                cdRoot.transform.localPosition = new Vector3(0f, 2.38f, 0f);

                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Sprites/Default");
                cdBgMat = new Material(shader) { color = new Color(0.06f, 0.08f, 0.12f, 0.9f) };
                cdFillMat = new Material(shader) { color = new Color(0.2f, 0.75f, 1f, 1f) };

                var bg = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(bg.GetComponent<Collider>());
                bg.transform.SetParent(cdRoot.transform, false);
                bg.transform.localScale = new Vector3(1.36f, 0.22f, 1f);
                bg.GetComponent<Renderer>().sharedMaterial = cdBgMat;

                var fill = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.Destroy(fill.GetComponent<Collider>());
                fill.transform.SetParent(cdRoot.transform, false);
                fill.transform.localPosition = new Vector3(0f, 0f, -0.01f);
                fill.GetComponent<Renderer>().sharedMaterial = cdFillMat;
                cdFill = fill.transform;
            }

            cdRoot.SetActive(true);
            var cam = Camera.main;
            if (cam != null) cdRoot.transform.rotation = cam.transform.rotation;

            float cd = vmMod.CooldownRemaining;
            bool ready = cd <= 0.01f;
            float frac = ready ? 1f : Mathf.Clamp01(1f - cd / PepsimanRaceState.VendingCooldown);
            float w = Mathf.Max(0.02f, 1.28f * frac);
            cdFill.localScale = new Vector3(w, 0.14f, 1f);
            cdFill.localPosition = new Vector3(-0.64f + w * 0.5f, 0f, -0.01f);
            cdFillMat.color = ready
                ? (vmMod.IsPepsi ? new Color(0.18f, 0.74f, 1f, 1f) : new Color(1f, 0.26f, 0.28f, 1f))
                : new Color(0.55f, 0.58f, 0.64f, 0.9f);
        }

        void HideOverlays()
        {
            if (cdRoot != null) cdRoot.SetActive(false);
            if (beaconPillar != null) beaconPillar.SetActive(false);
        }

        public void Cleanup(UnitViews owner, UnitViews.Entry e, int entryIndex, bool dropTimed)
        {
            if (cdRoot != null) { Object.Destroy(cdRoot); cdRoot = null; }
            if (cdBgMat != null) { Object.Destroy(cdBgMat); cdBgMat = null; }
            if (cdFillMat != null) { Object.Destroy(cdFillMat); cdFillMat = null; }
            if (beaconPillar != null) { Object.Destroy(beaconPillar); beaconPillar = null; }
            if (beaconMat != null) { Object.Destroy(beaconMat); beaconMat = null; }
        }
    }
}
