using System.Numerics;
using Fbt.Vfx;
using NUnit.Framework;

namespace Fbt.Core.Tests
{
    [Category("AssetAudit")]
    public sealed class ZenitsuFParticleTests
    {
        // shortcut: dynamic particle lighting, projected decals, and particle camera shake await renderer/view integration.
        static readonly string[] AllPaths =
        {
            "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_strike.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_range.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_f/zenitsu_precast_a.vpcf",
            "particles/main/vfx/warning/zenitsu_f.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_shared/zenitsu_charge.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_f/stormspirit_orchid_ball_lightning_withtrails.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_g/zenitsu_g_release.vpcf",
            "particles/main/vfx/vfx_hit_impulse.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_shared/stormspirit_orchid_ball_lightning_simple.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_dash/stormspirit_orchid_ball_lightning.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_r/earthshaker_arcana_aftershock_v2.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_r/zen_dash_lightning.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_shared/4261000_seal.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_g/zen_blinkv2.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_g/zenitsu_lighting_strike.vpcf",
            "particles/main/heroes/zenitsu/zenitsu_dash/stormspirit_orchid_ball_lightning_big.vpcf",
        };

        [OneTimeSetUp]
        public void OneTimeSetUp() => VfxClosureAuditHelper.PreloadAll(AllPaths);

        [TestCaseSource(nameof(AllPaths))]
        public void OriginalEffect_HasEveryTexture_ReadsItsFields_AndStaysFinite(string path)
        {
            VfxClosureAuditHelper.AssertClosureTexturesAndFields(path);

            var system = new ParticleSystem(VfxClosureAuditHelper.GetDefinition(path), 42);
            system.SetControlPoint(0, ControlPoint.At(Vector3.Zero));
            system.SetControlPoint(1, ControlPoint.At(new Vector3(0f, 0f, 1400f)));
            system.SetControlPoint(2, ControlPoint.At(new Vector3(1000f, 0f, 0f)));
            system.SetControlPoint(4, ControlPoint.At(Vector3.One * 255f));
            system.SetControlPoint(6, ControlPoint.At(Vector3.UnitX));
            for (int i = 0; i < 30; i++) { system.Step(Simulation.TickDt); VfxClosureAuditHelper.CheckFinite(system); }
            system.EndCap();
            for (int i = 0; i < 30; i++) { system.Step(Simulation.TickDt); VfxClosureAuditHelper.CheckFinite(system); }
        }
    }
}
