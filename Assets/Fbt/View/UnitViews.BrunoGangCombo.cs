using System.Collections.Generic;
using Fbt.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Fbt.View
{
    public sealed partial class UnitViews
    {
        const string BrunoLaunchHitSfx = "Bruno/Sfx/S_hit_std_L";
        const string BrunoLaunchVoiceSfx = "Bruno/Voice/Combat/S_PL_atkGL_01";
        const string BrunoStompHitSfxA = "Bruno/Sfx/S_hit_L";
        const string BrunoStompHitSfxB = "Bruno/Sfx/S_hit_M";
        const string BrunoFinisherHitSfx = "Bruno/Sfx/S_doubleHit";

        static readonly string[] MistaKickVoices =
        {
            "Bruno/Gang/mista_kick_1",
            "Bruno/Gang/mista_kick_2",
            "Bruno/Gang/mista_kick_3",
            "Bruno/Gang/mista_kick_4",
            "Bruno/Gang/mista_kick_5",
            "Bruno/Gang/mista_kick_6",
        };
        static readonly string[] NaranciaKickVoices =
        {
            "Bruno/Gang/narancia_kick_1",
            "Bruno/Gang/narancia_kick_2",
            "Bruno/Gang/narancia_kick_3",
            "Bruno/Gang/narancia_kick_4",
            "Bruno/Gang/narancia_kick_5",
            "Bruno/Gang/narancia_kick_6",
            "Bruno/Gang/narancia_kick_7",
            "Bruno/Gang/narancia_kick_8",
        };
        static readonly string[] AbbacchioKickVoices =
        {
            "Bruno/Gang/abbacchio_kick_1",
            "Bruno/Gang/abbacchio_kick_2",
            "Bruno/Gang/abbacchio_kick_3",
            "Bruno/Gang/abbacchio_kick_4",
            "Bruno/Gang/abbacchio_kick_5",
            "Bruno/Gang/abbacchio_kick_6",
        };

        const string MistaPhraseSfx = "Bruno/Gang/mista_phrase_1";
        const string NaranciaPhraseSfx = "Bruno/Gang/narancia_phrase_1";
        const string AbbacchioPhraseSfx = "Bruno/Gang/abbacchio_phrase_1";

        [SerializeField] GameObject abbacchioModel;
        [SerializeField] GameObject mistaModel;
        [SerializeField] GameObject naranciaModel;

        GameObject ResolveGangPrefab(int memberIndex)
        {
            switch (memberIndex)
            {
                case 0:
                    if (mistaModel != null) return mistaModel;
#if UNITY_EDITOR
                    mistaModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/bruno/gang/mista.fbx");
                    return mistaModel;
#else
                    return null;
#endif
                case 1:
                    if (naranciaModel != null) return naranciaModel;
#if UNITY_EDITOR
                    naranciaModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/bruno/gang/narancia.fbx");
                    return naranciaModel;
#else
                    return null;
#endif
                default:
                    if (abbacchioModel != null) return abbacchioModel;
#if UNITY_EDITOR
                    abbacchioModel = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Heroes/bruno/gang/abbacchio.fbx");
                    return abbacchioModel;
#else
                    return null;
#endif
            }
        }

        sealed class BrunoGangActor
        {
            public GameObject Root;
            public Animation Anim;
            public Renderer[] Renderers;
            public Material[][] OpaqueMats;
            public Material[][] FadeMats;
            public Color[][] FadeBaseColors;
            public bool UsingFade;
            public float AppliedAlpha = 1f;
            public string CurrentClip;
            public float ActionHold;
            public int KickCount;
            public int LastVoiceIndex = -1;
            public float VoiceCooldown;

            static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
            static readonly int ColorId = Shader.PropertyToID("_Color");

            public static BrunoGangActor Spawn(GameObject prefab, string actorName, Transform parent = null)
            {
                if (prefab == null) return null;
                var go = parent != null ? Instantiate(prefab, parent) : Instantiate(prefab);
                go.name = actorName;
                go.hideFlags = HideFlags.DontSave;
                var anim = go.GetComponentInChildren<Animation>();
                if (anim != null)
                {
                    anim.playAutomatically = false;
                    anim.Stop();
                    anim.cullingType = AnimationCullingType.AlwaysAnimate;
                }
                var renderers = go.GetComponentsInChildren<Renderer>(true);
                var opaque = new Material[renderers.Length][];
                for (int i = 0; i < renderers.Length; i++)
                    opaque[i] = renderers[i] != null ? renderers[i].sharedMaterials : null;
                var actor = new BrunoGangActor
                {
                    Root = go,
                    Anim = anim,
                    Renderers = renderers,
                    OpaqueMats = opaque,
                };
                actor.EnsureFadeMaterials();
                return actor;
            }

            public void SetPoseDir(Vector3 pos, Vector3 facingDir)
            {
                if (Root == null) return;
                pos.y = WorldScale.GroundY(pos.x, pos.z);
                Root.transform.position = pos;
                facingDir.y = 0f;
                if (facingDir.sqrMagnitude > 1e-4f)
                    Root.transform.rotation = Quaternion.LookRotation(facingDir.normalized, Vector3.up);
            }

            public void SetPoseLookAt(Vector3 pos, Vector3 lookTarget)
            {
                SetPoseDir(pos, lookTarget - pos);
            }

            public void PlayLoop(string clipName, float rate, float fade = 0.14f)
            {
                if (Anim == null || string.IsNullOrEmpty(clipName)) return;
                var st = Anim[clipName];
                if (st == null) return;
                st.wrapMode = WrapMode.Loop;
                st.speed = rate;
                if (CurrentClip != clipName || !Anim.IsPlaying(clipName))
                {
                    CurrentClip = clipName;
                    if (fade > 0.001f) Anim.CrossFade(clipName, fade);
                    else Anim.Play(clipName);
                }
            }

            public void PlayAction(string clipName, float rate, float startTime, float holdDuration, float fade = 0.06f, WrapMode wrap = WrapMode.ClampForever)
            {
                if (Anim == null || string.IsNullOrEmpty(clipName)) return;
                var st = Anim[clipName];
                if (st == null) return;
                st.wrapMode = wrap;
                CurrentClip = clipName;
                ActionHold = holdDuration;
                if (fade > 0.001f) Anim.CrossFade(clipName, fade);
                else Anim.Play(clipName);
                st.time = Mathf.Clamp(startTime, 0f, Mathf.Max(0f, st.length - 0.02f));
                st.speed = rate;
            }

            public void SetAlpha(float alpha)
            {
                alpha = Mathf.Clamp01(alpha);
                if (Root == null || Renderers == null) return;
                if (Mathf.Abs(alpha - AppliedAlpha) < 0.005f) return;
                AppliedAlpha = alpha;

                bool needFade = alpha < 0.985f;
                if (needFade)
                {
                    EnsureFadeMaterials();
                    if (!UsingFade)
                    {
                        UsingFade = true;
                        for (int i = 0; i < Renderers.Length; i++)
                        {
                            if (Renderers[i] == null || FadeMats[i] == null) continue;
                            Renderers[i].sharedMaterials = FadeMats[i];
                            Renderers[i].shadowCastingMode = ShadowCastingMode.Off;
                        }
                    }
                    for (int i = 0; i < FadeMats.Length; i++)
                    {
                        var mats = FadeMats[i];
                        var cols = FadeBaseColors[i];
                        if (mats == null) continue;
                        for (int m = 0; m < mats.Length; m++)
                        {
                            var mat = mats[m];
                            if (mat == null) continue;
                            var c = cols[m];
                            c.a *= alpha;
                            if (mat.HasProperty(BaseColorId)) mat.SetColor(BaseColorId, c);
                            else if (mat.HasProperty(ColorId)) mat.SetColor(ColorId, c);
                        }
                    }
                }
                else if (UsingFade)
                {
                    UsingFade = false;
                    for (int i = 0; i < Renderers.Length; i++)
                    {
                        if (Renderers[i] == null || OpaqueMats[i] == null) continue;
                        Renderers[i].sharedMaterials = OpaqueMats[i];
                        Renderers[i].shadowCastingMode = ShadowCastingMode.On;
                    }
                }
            }

            public void EnsureFadeMaterials()
            {
                if (FadeMats != null) return;
                FadeMats = new Material[Renderers.Length][];
                FadeBaseColors = new Color[Renderers.Length][];
                for (int i = 0; i < Renderers.Length; i++)
                {
                    var src = OpaqueMats[i];
                    if (src == null) continue;
                    var dst = new Material[src.Length];
                    var cols = new Color[src.Length];
                    for (int m = 0; m < src.Length; m++)
                    {
                        if (src[m] == null) continue;
                        var mat = new Material(src[m]) { hideFlags = HideFlags.DontSave };
                        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
                        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
                        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                        mat.DisableKeyword("_ALPHATEST_ON");
                        mat.renderQueue = 3000;
                        dst[m] = mat;
                        cols[m] = mat.HasProperty(BaseColorId) ? mat.GetColor(BaseColorId)
                            : mat.HasProperty(ColorId) ? mat.GetColor(ColorId) : Color.white;
                    }
                    FadeMats[i] = dst;
                    FadeBaseColors[i] = cols;
                }
            }

            public void WarmMaterials()
            {
                EnsureFadeMaterials();
                if (OpaqueMats != null)
                {
                    for (int i = 0; i < OpaqueMats.Length; i++)
                    {
                        var mats = OpaqueMats[i];
                        if (mats == null) continue;
                        for (int m = 0; m < mats.Length; m++)
                            VfxPlayer.EnqueueMaterialWarmup(mats[m]);
                    }
                }
                if (FadeMats != null)
                {
                    for (int i = 0; i < FadeMats.Length; i++)
                    {
                        var mats = FadeMats[i];
                        if (mats == null) continue;
                        for (int m = 0; m < mats.Length; m++)
                            VfxPlayer.EnqueueMaterialWarmup(mats[m]);
                    }
                }
            }

            public void ResetForUse(bool worldPaused)
            {
                CurrentClip = null;
                ActionHold = 0f;
                KickCount = 0;
                LastVoiceIndex = -1;
                VoiceCooldown = 0f;
                if (Root != null && !Root.activeSelf)
                    Root.SetActive(true);
                if (Anim != null)
                {
                    Anim.Stop();
                    Anim.enabled = !worldPaused;
                }
            }

            public void DeactivateForPool()
            {
                SetAlpha(1f);
                CurrentClip = null;
                ActionHold = 0f;
                KickCount = 0;
                LastVoiceIndex = -1;
                VoiceCooldown = 0f;
                if (Anim != null)
                {
                    Anim.Stop();
                    Anim.enabled = false;
                }
                if (Root != null && Root.activeSelf)
                    Root.SetActive(false);
            }

            public void SetPaused(bool paused)
            {
                if (Anim != null) Anim.enabled = !paused;
            }

            static void DestroyObj(Object obj)
            {
                if (obj == null) return;
                if (Application.isPlaying) Object.Destroy(obj);
                else Object.DestroyImmediate(obj);
            }

            public void DestroyActor()
            {
                if (FadeMats != null)
                {
                    for (int i = 0; i < FadeMats.Length; i++)
                    {
                        var mats = FadeMats[i];
                        if (mats == null) continue;
                        for (int m = 0; m < mats.Length; m++)
                            DestroyObj(mats[m]);
                    }
                    FadeMats = null;
                    FadeBaseColors = null;
                }
                if (Root != null)
                {
                    DestroyObj(Root);
                    Root = null;
                }
                Anim = null;
                Renderers = null;
                OpaqueMats = null;
            }
        }

        sealed partial class BrunoLoadoutView
        {
            // 0 = Mista, 1 = Narancia, 2 = Abbacchio.
            public readonly BrunoGangActor[] Gang = new BrunoGangActor[3];
            public BrunoComboStage LastGangStage;
            public int GangHeldVictimId = -1;
            public int GangPoseCheckedVictimId = -1;
            public string GangPoseClip;
            public float GangPoseNormTime = 0.94f;
            public float GangVictimFlinchRemaining;
            public float GangVictimFlinchSign = 1f;
            public float GangCamPunch;
            public int GangCamCutId = -1;
            public int GangRushSoundSeq;
            public float GangRushCamSideSign = 1f;
            public bool GangRushCamSidePicked;
            public bool GangPlayedRushEndAnim;
            public bool PlayedMistaPhrase;
            public bool PlayedNaranciaPhrase;
            public bool PlayedAbbacchioPhrase;
            public float GangMenacingTimer;
            public uint GangVoiceSeed = 0x5A17C3u;

            public void MarkGangComboSeen(bool resetActive)
            {
                if (resetActive)
                    CleanupGangCombo();
            }

            public void CleanupGangCombo()
            {
                if (LastGangStage == BrunoComboStage.StandRush)
                    StopManagedRushVoice();
                for (int i = 0; i < Gang.Length; i++)
                {
                    if (Gang[i] != null)
                    {
                        ReleaseGangActor(i, Gang[i]);
                        Gang[i] = null;
                    }
                }
                LastGangStage = BrunoComboStage.None;
                GangHeldVictimId = -1;
                GangPoseCheckedVictimId = -1;
                GangPoseClip = null;
                GangVictimFlinchRemaining = 0f;
                GangCamPunch = 0f;
                GangCamCutId = -1;
                GangRushSoundSeq = 0;
                GangRushCamSideSign = 1f;
                GangRushCamSidePicked = false;
                GangPlayedRushEndAnim = false;
                PlayedMistaPhrase = false;
                PlayedNaranciaPhrase = false;
                PlayedAbbacchioPhrase = false;
                GangMenacingTimer = 0f;
            }

            public void OnPauseChanged(UnitViews owner, Entry e, bool paused)
            {
                for (int i = 0; i < Gang.Length; i++)
                    Gang[i]?.SetPaused(paused);
            }

            public int PickNonRepeatingVoice(BrunoGangActor actor, int poolLen)
            {
                if (poolLen <= 1) return 0;
                GangVoiceSeed ^= GangVoiceSeed << 13;
                GangVoiceSeed ^= GangVoiceSeed >> 17;
                GangVoiceSeed ^= GangVoiceSeed << 5;
                int last = actor != null ? actor.LastVoiceIndex : -1;
                int idx = (int)(GangVoiceSeed % (uint)poolLen);
                if (idx == last)
                    idx = (idx + 1 + (int)((GangVoiceSeed >> 8) % (uint)(poolLen - 1))) % poolLen;
                if (actor != null) actor.LastVoiceIndex = idx;
                return idx;
            }

            public void OnGangComboAbilityCue(UnitViews owner, Entry e, Unit unit, in SimEvent ev, bool own, bool hidden)
            {
                var combo = BrunoCombo.Of(unit);
                if (combo == null) return;
                int cIdx = IndexOfAbility(unit, combo);
                if (ev.AbilityIndex != cIdx) return;

                Vector3 worldPos = WorldScale.ToWorld(ev.Position);
                bool posVisible = !hidden || owner.IsPointVisible(ev.Position);
                bool viewerIsVictim = owner.boundUnitId >= 0 && owner.boundUnitId == combo.VictimId;
                Vector3 fwd = new Vector3(combo.LaunchDir.X, 0f, combo.LaunchDir.Y);
                if (fwd.sqrMagnitude < 1e-4f) fwd = e.Transform != null ? e.Transform.forward : Vector3.forward;
                else fwd.Normalize();
                EnsureVfx();

                switch (ev.SecondaryId)
                {
                    case BrunoCombo.CueDashStart:
                        GangCamCutId = -1;
                        GangRushCamSidePicked = false;
                        GangRushSoundSeq = 0;
                        GangPlayedRushEndAnim = false;
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoStandRushSfx, worldPos + Vector3.up * 0.85f, unit.TimeScale, unit.Id, volumeScale: 1.04f);
                            owner.PlayPositionalSound(BrunoRushLaunchVoiceSfx, e.Transform != null ? e.Transform.position : worldPos, unit.TimeScale, unit.Id, volumeScale: 0.90f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.78f, Vector3.up, fwd, 14, 1.12f);
                            KatakanaVfx.SpawnZipperCue(worldPos + Vector3.up * 0.70f, fwd, count: 2, scale: 1.00f);
                        }
                        if (own) FollowCamera.Shake(1.8f, 0.09f);
                        break;

                    case BrunoCombo.CueRushStart:
                        GangRushSoundSeq = 0;
                        GangCamCutId = -1;
                        GangRushCamSidePicked = false;
                        GangPlayedRushEndAnim = false;
                        PlayedMistaPhrase = false;
                        PlayedNaranciaPhrase = false;
                        PlayedAbbacchioPhrase = false;
                        GangVictimFlinchRemaining = 0.13f;
                        GangVictimFlinchSign = -GangVictimFlinchSign;
                        GangCamPunch = 0.68f;
                        if (combo.VictimId >= 0 && combo.VictimId < owner.entries.Count && owner.entries[combo.VictimId] != null)
                            owner.entries[combo.VictimId].HitFlashRemaining = Mathf.Max(owner.entries[combo.VictimId].HitFlashRemaining, 0.14f);
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoOramudaSfx, worldPos + Vector3.up * 1.0f, unit.TimeScale, unit.Id, volumeScale: 0.98f);
                            owner.PlayPositionalSound(BrunoBarrageHitMedSfx, worldPos + Vector3.up * 1.05f, unit.TimeScale, unit.Id, volumeScale: 0.98f);
                            string voice = (ev.Id & 1u) == 0u ? BrunoRushAriVoice1Sfx : BrunoRushAriVoice2Sfx;
                            PlayManagedRushVoice(voice, e.Transform != null ? e.Transform.position + Vector3.up * 1.1f : worldPos, unit.TimeScale, 1.08f, owner.wasWorldPaused);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.0f, Vector3.up, fwd, 18, 1.22f);
                            KatakanaVfx.SpawnAriBarrage(worldPos + Vector3.up * 0.35f, fwd, count: 3, scale: 1.00f);
                        }
                        if (own) FollowCamera.Shake(2.0f, 0.09f);
                        else if (viewerIsVictim) FollowCamera.Shake(1.6f, 0.08f);
                        break;

                    case BrunoCombo.CueRushHit:
                    {
                        GangVictimFlinchRemaining = 0.11f;
                        GangVictimFlinchSign = -GangVictimFlinchSign;
                        GangCamPunch = Mathf.Max(GangCamPunch, 0.48f);
                        if (combo.VictimId >= 0 && combo.VictimId < owner.entries.Count && owner.entries[combo.VictimId] != null)
                            owner.entries[combo.VictimId].HitFlashRemaining = Mathf.Max(owner.entries[combo.VictimId].HitFlashRemaining, 0.10f);
                        int seq = GangRushSoundSeq++;
                        if (posVisible)
                        {
                            Vector3 hitW = worldPos + Vector3.up * (0.95f + ((seq % 3) - 1) * 0.22f);
                            owner.PlayPositionalSound((seq & 1) == 0 ? BrunoBarrageHitSmallSfx : BrunoBarrageHitMedSfx,
                                hitW, unit.TimeScale, unit.Id, volumeScale: 0.88f);
                            if (seq % 3 == 0)
                                owner.PlayPositionalSound(BrunoStandSwingSfx, hitW, unit.TimeScale, unit.Id, volumeScale: 0.70f);
                            ZipperVfx.SpawnBurstSparks(hitW, Vector3.up, fwd, 7, 0.90f);
                            if (seq % 2 == 0)
                                KatakanaVfx.SpawnAriBarrage(hitW - Vector3.up * 0.52f, fwd, count: 2, scale: 0.90f);
                        }
                        if (own) FollowCamera.Shake(0.9f, 0.045f);
                        else if (viewerIsVictim) FollowCamera.Shake(0.8f, 0.04f);
                        break;
                    }

                    case BrunoCombo.CueRushLaunchWindup:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoSlamSwingSfx, worldPos + Vector3.up * 1.0f, unit.TimeScale, unit.Id, volumeScale: 0.98f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.85f, Vector3.up, fwd, 12, 1.12f);
                        }
                        break;

                    case BrunoCombo.CueClash:
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoStandGuardSfx, worldPos + Vector3.up * 0.9f, unit.TimeScale, unit.Id, volumeScale: 1.08f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 0.95f, Vector3.up, fwd, 20, 1.24f);
                            if (own) FollowCamera.Shake(2.4f, 0.11f);
                        }
                        break;

                    case BrunoCombo.CueLaunch:
                        StopManagedRushVoice();
                        PlayedMistaPhrase = false;
                        PlayedNaranciaPhrase = false;
                        PlayedAbbacchioPhrase = false;
                        GangCamPunch = 0.95f;
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoLaunchHitSfx, worldPos + Vector3.up * 1.0f, unit.TimeScale, unit.Id, volumeScale: 1.18f);
                            owner.PlayPositionalSound(BrunoLaunchVoiceSfx, e.Transform != null ? e.Transform.position : worldPos, unit.TimeScale, unit.Id, volumeScale: 0.96f);
                            ZipperVfx.SpawnBurstSparks(worldPos + Vector3.up * 1.05f, Vector3.up, fwd, 24, 1.35f);
                            KatakanaVfx.SpawnImpactBurst(worldPos + Vector3.up * 0.95f, heavy: true, scale: 1.15f);
                        }
                        if (own) FollowCamera.Shake(5.5f, 0.16f);
                        else if (viewerIsVictim) FollowCamera.Shake(3.2f, 0.14f);
                        break;

                    case BrunoCombo.CueVictimLand:
                        GangCamPunch = 0.85f;
                        if (posVisible)
                        {
                            owner.PlayPositionalSound(BrunoGroundHitSfx, worldPos, unit.TimeScale, unit.Id, volumeScale: 1.10f);
                            owner.SpawnGangDust(unit, worldPos, 0.72f, 0.75f);
                            owner.SpawnGangRing(unit, worldPos, 0.55f, 0.45f);
                            KatakanaVfx.SpawnImpactBurst(worldPos + Vector3.up * 0.35f, heavy: false, scale: 0.88f);
                        }
                        if (owner.boundUnitId >= 0 && owner.boundUnitId == combo.VictimId)
                            FollowCamera.Shake(4.2f, 0.14f);
                        break;

                    case BrunoCombo.CueApproachStart:
                        PlayedMistaPhrase = false;
                        PlayedNaranciaPhrase = false;
                        PlayedAbbacchioPhrase = false;
                        GangMenacingTimer = 0.20f;
                        break;

                    case BrunoCombo.CueStompMista:
                        owner.TriggerGangStomp(this, unit, combo, memberIndex: 0, worldPos, posVisible, own);
                        break;

                    case BrunoCombo.CueStompNarancia:
                        owner.TriggerGangStomp(this, unit, combo, memberIndex: 1, worldPos, posVisible, own);
                        break;

                    case BrunoCombo.CueAbbacchioJoin:
                        owner.EnsureGangActors(this, unit);
                        GangCamPunch = 0.90f;
                        if (posVisible)
                        {
                            KatakanaVfx.SpawnImpactBurst(worldPos + Vector3.up * 1.15f, heavy: false, scale: 0.96f);
                        }
                        if (Gang[2] != null)
                        {
                            // Abbacchio enters FAST with his 3-hit right-boot combo (1.36x speed -> crisp rapid kicks!).
                            Gang[2].PlayAction("kick_combo", rate: 1.36f * unit.TimeScale, startTime: 0f, holdDuration: 1.06f, fade: 0.05f, wrap: WrapMode.ClampForever);
                            Gang[2].KickCount = 0;
                        }
                        break;

                    case BrunoCombo.CueStompAbbacchio:
                        owner.TriggerGangStomp(this, unit, combo, memberIndex: 2, worldPos, posVisible, own);
                        break;

                    case BrunoCombo.CueFinisher:
                        owner.TriggerGangFinisher(this, unit, combo, worldPos, posVisible, own);
                        break;
                }
            }

            public void OnGangComboLateUpdate(UnitViews owner, Entry e)
            {
                var unit = e?.CurrentUnit;
                var combo = unit != null ? BrunoCombo.Of(unit) : null;
                if (combo == null || !combo.IsVictimHeld)
                {
                    if (GangHeldVictimId >= 0)
                    {
                        owner.ReleaseGangHeldVictim(GangHeldVictimId);
                        GangHeldVictimId = -1;
                        GangPoseCheckedVictimId = -1;
                        GangPoseClip = null;
                    }
                    return;
                }

                GangHeldVictimId = combo.VictimId;
                owner.PoseGangHeldVictim(this, combo);
            }
        }

        void SpawnGangDust(Unit owner, Vector3 worldPos, float scale, float duration)
        {
            var fx = SpawnTimed(ItemVisual.SquashDustMdx, owner, -1, null, duration, worldPos + Vector3.up * 0.06f, Quaternion.identity);
            if (fx != null) { fx.SetUniformScale(scale); fx.Stop(); }
        }

        void SpawnGangRing(Unit owner, Vector3 worldPos, float scale, float duration)
        {
            var fx = SpawnTimed(AbilityVisual.HeiWSlamRingFx, owner, -1, null, duration, worldPos + Vector3.up * 0.10f, Quaternion.identity);
            if (fx != null) { fx.SetUniformScale(scale); fx.Stop(); }
        }

        void TriggerGangStomp(BrunoLoadoutView bv, Unit bruno, BrunoCombo combo, int memberIndex,
            Vector3 worldPos, bool posVisible, bool own)
        {
            EnsureGangActors(bv, bruno);
            bool isTrio = combo.Stage == BrunoComboStage.TrioBeatdown;
            float frenzy = isTrio ? Mathf.Clamp01(combo.StageElapsed / Mathf.Max(0.25f, combo.TrioDuration)) : 0f;

            bv.GangVictimFlinchRemaining = isTrio ? Mathf.Lerp(0.15f, 0.10f, frenzy) : 0.18f;
            bv.GangVictimFlinchSign = -bv.GangVictimFlinchSign;
            bv.GangCamPunch = Mathf.Max(bv.GangCamPunch, isTrio ? Mathf.Lerp(0.60f, 0.95f, frenzy) : 0.45f);

            if (combo.VictimId >= 0 && combo.VictimId < entries.Count)
            {
                var ve = entries[combo.VictimId];
                if (ve != null) ve.HitFlashRemaining = Mathf.Max(ve.HitFlashRemaining, 0.12f);
            }

            var actor = bv.Gang[memberIndex];
            if (actor != null)
            {
                int k = actor.KickCount++;
                if (memberIndex == 0)
                {
                    // Mista: slow heavy stomp in DuoBeatdown (0.90x), accelerating to frantic stomping in Trio (1.28x -> 1.72x).
                    float rate = isTrio ? Mathf.Lerp(1.28f, 1.72f, frenzy) : 0.90f;
                    string clip = (k % 3 == 2) ? "kick_alt" : "kick_stomp";
                    float start = clip == "kick_stomp" ? (isTrio ? 0.16f : 0.06f) : 0.06f;
                    float hold = isTrio ? Mathf.Lerp(0.42f, 0.28f, frenzy) : 0.62f;
                    actor.PlayAction(clip, rate: rate * bruno.TimeScale, startTime: start, holdDuration: hold, fade: 0.05f);
                }
                else if (memberIndex == 1)
                {
                    // Narancia: slow dramatic overhead axe-kick in Duo (0.95x), accelerating hard in Trio (1.35x -> 1.80x).
                    float rate = isTrio ? Mathf.Lerp(1.35f, 1.80f, frenzy) : 0.95f;
                    string clip = (k % 2 == 0) ? "kick_axe" : "kick_front";
                    float start = clip == "kick_axe" ? (isTrio ? 0.36f : 0.22f) : (isTrio ? 0.16f : 0.08f);
                    float hold = isTrio ? Mathf.Lerp(0.42f, 0.26f, frenzy) : 0.64f;
                    actor.PlayAction(clip, rate: rate * bruno.TimeScale, startTime: start, holdDuration: hold, fade: 0.05f);
                }
                else
                {
                    // Abbacchio hits FASTER: hits 0..2 ride his initial 1.36x kick_combo; hit 3 = crisp 1.50x kick_heavy;
                    // hits 4..6 = 2nd 1.54x kick_combo; hit 7+ = 1.66x rapid kick_heavy!
                    if (k == 3)
                    {
                        actor.PlayAction("kick_heavy", rate: 1.50f * bruno.TimeScale, startTime: 0.06f, holdDuration: 0.44f, fade: 0.04f);
                    }
                    else if (k == 4)
                    {
                        actor.PlayAction("kick_combo", rate: 1.56f * bruno.TimeScale, startTime: 0.02f, holdDuration: 0.92f, fade: 0.04f);
                    }
                    else if (k >= 7)
                    {
                        actor.PlayAction("kick_heavy", rate: 1.66f * bruno.TimeScale, startTime: 0.08f, holdDuration: 0.38f, fade: 0.04f);
                    }
                }
            }

            if (posVisible)
            {
                // Play varied, non-repeating physical melee shouts with a natural per-kicker cooldown so voices never spam!
                if (actor == null || actor.VoiceCooldown <= 0f)
                {
                    string[] voicePool = memberIndex == 0 ? MistaKickVoices
                        : memberIndex == 1 ? NaranciaKickVoices : AbbacchioKickVoices;
                    int vIdx = bv.PickNonRepeatingVoice(actor, voicePool.Length);
                    PlayPositionalSound(voicePool[vIdx], worldPos, bruno.TimeScale, bruno.Id, volumeScale: 0.84f);
                    if (actor != null) actor.VoiceCooldown = isTrio ? 0.40f : 0.46f;
                }

                PlayPositionalSound((combo.NextKickIndex & 1) == 0 ? BrunoStompHitSfxA : BrunoStompHitSfxB,
                    worldPos, bruno.TimeScale, bruno.Id, volumeScale: isTrio ? 0.92f : 0.84f);
                SpawnGangDust(bruno, worldPos, isTrio ? 0.48f : 0.38f, 0.48f);

                var glyph = memberIndex == 0 ? BrunoKatakanaVfx.Glyph.Do
                    : memberIndex == 1 ? BrunoKatakanaVfx.Glyph.Ba
                    : BrunoKatakanaVfx.Glyph.Zu;
                var pal = memberIndex == 2 ? BrunoKatakanaVfx.Palette.MenacingPurple
                    : memberIndex == 0 ? BrunoKatakanaVfx.Palette.StickyCobalt
                    : BrunoKatakanaVfx.Palette.ZipperGold;
                Vector3 gOff = new Vector3(
                    (memberIndex - 1) * 0.48f + bv.GangVictimFlinchSign * 0.22f,
                    0.62f + (memberIndex % 2) * 0.26f,
                    bv.GangVictimFlinchSign * 0.24f);
                bv.KatakanaVfx.SpawnGlyph(glyph, worldPos + gOff,
                    new Vector3(gOff.x * 1.15f, 1.45f, gOff.z * 1.15f),
                    palette: pal, size: isTrio ? 0.68f : 0.58f, duration: 0.50f,
                    tiltDeg: bv.GangVictimFlinchSign * 14f, tremorAmp: 0.030f, outerRimAlpha: 0.96f,
                    gravity: 0.5f, drag: 2.4f);
            }

            if (boundUnitId >= 0 && boundUnitId == combo.VictimId)
                FollowCamera.Shake(isTrio ? Mathf.Lerp(2.4f, 3.6f, frenzy) : 1.8f, 0.08f);
        }

        void TriggerGangFinisher(BrunoLoadoutView bv, Unit bruno, BrunoCombo combo,
            Vector3 worldPos, bool posVisible, bool own)
        {
            bv.GangVictimFlinchRemaining = 0.24f;
            bv.GangCamPunch = 1.0f;
            if (combo.VictimId >= 0 && combo.VictimId < entries.Count)
            {
                var ve = entries[combo.VictimId];
                if (ve != null) ve.HitFlashRemaining = Mathf.Max(ve.HitFlashRemaining, 0.22f);
            }

            if (bv.Gang[0] != null) bv.Gang[0].PlayAction("kick_stomp", 1.25f * bruno.TimeScale, 0.16f, 0.60f, 0.04f);
            if (bv.Gang[1] != null) bv.Gang[1].PlayAction("kick_axe", 1.45f * bruno.TimeScale, 0.36f, 0.60f, 0.04f);
            if (bv.Gang[2] != null) bv.Gang[2].PlayAction("kick_heavy", 1.38f * bruno.TimeScale, 0.08f, 0.60f, 0.04f);

            if (posVisible)
            {
                PlayPositionalSound(BrunoFinisherHitSfx, worldPos, bruno.TimeScale, bruno.Id, volumeScale: 1.08f);
                PlayPositionalSound(BrunoGroundHitSfx, worldPos, bruno.TimeScale, bruno.Id, volumeScale: 1.02f);
                SpawnGangDust(bruno, worldPos, 0.95f, 0.85f);
                SpawnGangRing(bruno, worldPos, 1.00f, 0.60f);
                bv.KatakanaVfx.SpawnImpactBurst(worldPos + Vector3.up * 0.72f, heavy: true, scale: 1.28f);
            }
            if (boundUnitId >= 0 && boundUnitId == combo.VictimId)
                FollowCamera.Shake(7.5f, 0.24f);
        }

        bool SyncBrunoGangCombo(BrunoLoadoutView bv, Entry e, Simulation drawnWorld, Unit bruno, bool hidden, bool ownHeroUnit)
        {
            var viewer = boundUnitId >= 0 ? drawnWorld?.GetUnit(boundUnitId) : null;
            float dt = wasWorldPaused ? 0f : frameDt * bruno.TimeScale;
            if (bv.GangVictimFlinchRemaining > 0f)
                bv.GangVictimFlinchRemaining = Mathf.Max(0f, bv.GangVictimFlinchRemaining - dt);
            if (bv.GangCamPunch > 0f)
                bv.GangCamPunch = Mathf.Max(0f, bv.GangCamPunch - dt * 5.8f);

            var combo = BrunoCombo.Of(bruno);
            if (combo == null || !combo.Active)
            {
                if (bv.LastGangStage != BrunoComboStage.None)
                    bv.CleanupGangCombo();
                return false;
            }

            var stage = combo.Stage;
            bool stageChanged = stage != bv.LastGangStage;
            if (stageChanged && bv.LastGangStage == BrunoComboStage.StandRush && stage != BrunoComboStage.Launching)
                bv.StopManagedRushVoice();
            bv.LastGangStage = stage;

            bool heroActing = SyncBrunoComboHeroAnims(bv, e, bruno, combo, stage, stageChanged, hidden);
            if (stage == BrunoComboStage.StandDash)
                return heroActing;

            Vector3 center = WorldScale.ToWorld(combo.LandPos);
            Vector3 fwd = new Vector3(combo.LaunchDir.X, 0f, combo.LaunchDir.Y);
            if (fwd.sqrMagnitude < 1e-4f) fwd = Vector3.forward;
            else fwd.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, fwd).normalized;

            bool sceneVisible = !hidden || IsPointVisible(combo.LandPos);

            // Initial back-turned positions behind LandPos (+fwd side), arranged so Mista & Narancia walk
            // cleanly forward-inward (~1.30 m at matched 1.44 m/s foot stride) with zero sideways crab-sliding!
            Vector3 mistaStartPos = center + fwd * 1.24f - right * 1.78f;
            Vector3 naranciaStartPos = center + fwd * 1.24f + right * 1.78f;
            Vector3 abcStartPos = center + fwd * 2.75f + right * 0.34f;

            // Wider final kicking formation so all 3 silhouettes + downed victim read clearly!
            Vector3 dirMistaEnd = (0.06f * fwd - 0.998f * right).normalized;
            Vector3 dirNaranciaEnd = (0.06f * fwd + 0.998f * right).normalized;
            Vector3 dirAbcEnd = (0.985f * fwd + 0.16f * right).normalized;
            Vector3 mistaEndPos = center + dirMistaEnd * 1.16f;
            Vector3 naranciaEndPos = center + dirNaranciaEnd * 1.16f;
            Vector3 abcEndPos = center + dirAbcEnd * 1.20f;

            Vector3 mistaWalkDir = (mistaEndPos - mistaStartPos).normalized;
            Vector3 naranciaWalkDir = (naranciaEndPos - naranciaStartPos).normalized;
            Vector3 abcWalkDir = (abcEndPos - abcStartPos).normalized;

            // Back-turned facing vectors matched to each character's native aurafarm pose orientation so ALL THREE
            // show their backs cleanly toward the downed victim before turning around!
            // - Mista ('appeal' = dem_appeal_01_lp) & Narancia ('appeal' = dem_appeal_01_lp) face +Z -> back-turned = +fwd.
            // - Abbacchio ('appeal' = dem_appeal_01_lp) faces -Z natively -> back-turned in appeal = -fwd; turns in 'walk' from +fwd -> victim.
            Vector3 mistaBackFace = fwd;
            Vector3 naranciaBackFace = fwd;
            Vector3 abcAppealBackFace = -fwd;

            // Materialize the 3 back-turned guys already waiting behind LandPos during the second half of Launching!
            bool showGang = stage >= BrunoComboStage.Approach
                || (stage == BrunoComboStage.Launching && combo.StageElapsed >= combo.LaunchDuration * 0.30f);

            if (showGang)
            {
                EnsureGangActors(bv, bruno);
                for (int i = 0; i < bv.Gang.Length; i++)
                {
                    var actor = bv.Gang[i];
                    if (actor == null) continue;
                    if (actor.Root.activeSelf != sceneVisible)
                        actor.Root.SetActive(sceneVisible);
                    if (actor.ActionHold > 0f)
                        actor.ActionHold = Mathf.Max(0f, actor.ActionHold - dt);
                    if (actor.VoiceCooldown > 0f)
                        actor.VoiceCooldown = Mathf.Max(0f, actor.VoiceCooldown - dt);
                    actor.SetPaused(wasWorldPaused);
                }

                Vector3 mistaPos = mistaEndPos;
                Vector3 naranciaPos = naranciaEndPos;
                Vector3 abcPos = abcStartPos;
                Vector3 mistaFace = (center - mistaEndPos).normalized;
                Vector3 naranciaFace = (center - naranciaEndPos).normalized;
                Vector3 abcFace = abcAppealBackFace;

                float alpha = 1f;
                bool mistaWalking = false;
                bool naranciaWalking = false;
                bool abcWalking = false;
                bool abcAppealPose = false;
                bool duoPosing = false;
                float mistaWalkRate = 1.08f;
                float naranciaWalkRate = 1.12f;
                float abcWalkRate = 0.90f;

                switch (stage)
                {
                    case BrunoComboStage.Launching:
                    {
                        float fadeStart = combo.LaunchDuration * 0.30f;
                        float fadeDur = Mathf.Max(0.15f, combo.LaunchDuration - fadeStart);
                        alpha = Mathf.Clamp01((combo.StageElapsed - fadeStart) / fadeDur);
                        mistaPos = mistaStartPos;
                        naranciaPos = naranciaStartPos;
                        abcPos = abcStartPos;
                        mistaFace = mistaBackFace;
                        naranciaFace = naranciaBackFace;
                        abcFace = abcAppealBackFace;
                        duoPosing = true;
                        abcAppealPose = true;
                        break;
                    }
                    case BrunoComboStage.Approach:
                    {
                        // 0.00..0.38s: All 3 stand backs-turned right behind the downed victim in aurafarm poses.
                        // 0.38..0.64s: Mista & Narancia step-turn naturally (in 'walk', never frozen like statues!) toward walkDir.
                        // 0.64..1.55s: Mista & Narancia walk cleanly forward along walkDir (1.30 m in 0.91 s = 1.43 m/s),
                        //              pivoting smoothly onto the victim in the final 28% as they plant their feet!
                        const float holdBackEnd = 0.38f;
                        const float turnEnd = 0.64f;
                        float el = combo.StageElapsed;

                        abcPos = abcStartPos;
                        abcFace = abcAppealBackFace;
                        abcAppealPose = true;

                        if (sceneVisible && !bv.PlayedMistaPhrase && el >= 0.25f)
                        {
                            bv.PlayedMistaPhrase = true;
                            PlayPositionalSound(MistaPhraseSfx, mistaStartPos, bruno.TimeScale, bruno.Id, volumeScale: 0.92f);
                        }
                        if (sceneVisible && !bv.PlayedNaranciaPhrase && el >= 0.68f)
                        {
                            bv.PlayedNaranciaPhrase = true;
                            PlayPositionalSound(NaranciaPhraseSfx, naranciaStartPos, bruno.TimeScale, bruno.Id, volumeScale: 0.92f);
                        }

                        if (el < holdBackEnd)
                        {
                            mistaPos = mistaStartPos;
                            naranciaPos = naranciaStartPos;
                            mistaFace = mistaBackFace;
                            naranciaFace = naranciaBackFace;
                            duoPosing = true;
                        }
                        else if (el < turnEnd)
                        {
                            float tu = Mathf.SmoothStep(0f, 1f, (el - holdBackEnd) / (turnEnd - holdBackEnd));
                            // Begin subtle forward step during the last half of the pivot so transition into walk is seamless!
                            float stepIn = tu * tu * 0.08f;
                            mistaPos = Vector3.Lerp(mistaStartPos, mistaEndPos, stepIn);
                            naranciaPos = Vector3.Lerp(naranciaStartPos, naranciaEndPos, stepIn);
                            mistaFace = RotateYaw(mistaBackFace, mistaWalkDir, tu, clockwise: true);
                            naranciaFace = RotateYaw(naranciaBackFace, naranciaWalkDir, tu, clockwise: false);
                            mistaWalking = true;
                            naranciaWalking = true;
                            mistaWalkRate = 0.95f;
                            naranciaWalkRate = 0.98f;
                        }
                        else
                        {
                            float walkDur = Mathf.Max(0.20f, combo.ApproachDuration - turnEnd);
                            float rawU = Mathf.Clamp01((el - turnEnd) / walkDur);
                            float posU = Mathf.Lerp(0.08f, 1f, Mathf.SmoothStep(0f, 1f, rawU));
                            mistaPos = Vector3.Lerp(mistaStartPos, mistaEndPos, posU);
                            naranciaPos = Vector3.Lerp(naranciaStartPos, naranciaEndPos, posU);

                            // Face DEAD-STRAIGHT along movement vector during walk, then smoothly plant-turn onto victim!
                            float plantU = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((rawU - 0.72f) / 0.28f));
                            mistaFace = RotateYaw(mistaWalkDir, (center - mistaEndPos), plantU, clockwise: false);
                            naranciaFace = RotateYaw(naranciaWalkDir, (center - naranciaEndPos), plantU, clockwise: true);
                            mistaWalking = rawU < 0.96f;
                            naranciaWalking = rawU < 0.96f;
                        }
                        break;
                    }
                    case BrunoComboStage.DuoBeatdown:
                    {
                        mistaPos = mistaEndPos;
                        naranciaPos = naranciaEndPos;
                        mistaFace = (center - mistaEndPos).normalized;
                        naranciaFace = (center - naranciaEndPos).normalized;

                        // Abbacchio stays turned away in appeal for 0.65s, step-turns 180 deg in walk (0.65..0.98s), then walks straight in!
                        const float abcBackHold = 0.65f;
                        const float abcTurnEnd = 0.98f;
                        float el = combo.StageElapsed;

                        if (el < abcBackHold)
                        {
                            abcPos = abcStartPos;
                            abcFace = abcAppealBackFace;
                            abcAppealPose = true;
                        }
                        else if (el < abcTurnEnd)
                        {
                            if (sceneVisible && !bv.PlayedAbbacchioPhrase)
                            {
                                bv.PlayedAbbacchioPhrase = true;
                                PlayPositionalSound(AbbacchioPhraseSfx, abcStartPos, bruno.TimeScale, bruno.Id, volumeScale: 0.96f);
                            }
                            float tu = Mathf.SmoothStep(0f, 1f, (el - abcBackHold) / (abcTurnEnd - abcBackHold));
                            abcPos = Vector3.Lerp(abcStartPos, abcEndPos, tu * tu * 0.05f);
                            abcFace = RotateYaw(fwd, abcWalkDir, tu, clockwise: false);
                            abcWalking = true;
                            abcWalkRate = 0.85f;
                        }
                        else
                        {
                            float walkDur = Mathf.Max(0.25f, combo.DuoDuration - abcTurnEnd);
                            float rawU = Mathf.Clamp01((el - abcTurnEnd) / walkDur);
                            float posU = Mathf.Lerp(0.05f, 1f, Mathf.SmoothStep(0f, 1f, rawU));
                            abcPos = Vector3.Lerp(abcStartPos, abcEndPos, posU);
                            abcFace = abcWalkDir;
                            abcWalking = rawU < 0.97f;
                            abcWalkRate = 0.92f;
                        }
                        break;
                    }
                    case BrunoComboStage.TrioBeatdown:
                        mistaPos = mistaEndPos;
                        naranciaPos = naranciaEndPos;
                        abcPos = abcEndPos;
                        mistaFace = (center - mistaEndPos).normalized;
                        naranciaFace = (center - naranciaEndPos).normalized;
                        abcFace = (center - abcEndPos).normalized;
                        break;

                    case BrunoComboStage.Outro:
                    {
                        mistaPos = mistaEndPos;
                        naranciaPos = naranciaEndPos;
                        abcPos = abcEndPos;
                        mistaFace = (center - mistaEndPos).normalized;
                        naranciaFace = (center - naranciaEndPos).normalized;
                        abcFace = (center - abcEndPos).normalized;
                        float outU = Mathf.Clamp01(combo.StageElapsed / Mathf.Max(0.15f, combo.OutroDuration));
                        alpha = 1f - outU;
                        break;
                    }
                }

                float trioFrenzy = stage == BrunoComboStage.TrioBeatdown
                    ? Mathf.Clamp01(combo.StageElapsed / Mathf.Max(0.25f, combo.TrioDuration))
                    : 0f;

                if (bv.Gang[0] is BrunoGangActor mista)
                {
                    mista.SetPoseDir(mistaPos, mistaFace);
                    mista.SetAlpha(alpha);
                    if (mistaWalking) mista.PlayLoop("walk", mistaWalkRate * bruno.TimeScale, 0.10f);
                    else if (duoPosing) mista.PlayLoop("appeal", 0.92f * bruno.TimeScale, 0.14f);
                    else if (mista.ActionHold <= 0f)
                    {
                        if (stage == BrunoComboStage.DuoBeatdown)
                            mista.PlayLoop("stand", 0.95f * bruno.TimeScale, 0.14f);
                        else if (stage == BrunoComboStage.TrioBeatdown)
                            mista.PlayLoop("kick_stomp", Mathf.Lerp(1.25f, 1.65f, trioFrenzy) * bruno.TimeScale, 0.08f);
                        else
                            mista.PlayLoop("stand", 0.95f * bruno.TimeScale, 0.16f);
                    }
                }

                if (bv.Gang[1] is BrunoGangActor narancia)
                {
                    narancia.SetPoseDir(naranciaPos, naranciaFace);
                    narancia.SetAlpha(alpha);
                    if (naranciaWalking) narancia.PlayLoop("walk", naranciaWalkRate * bruno.TimeScale, 0.10f);
                    else if (duoPosing) narancia.PlayLoop("appeal", 0.92f * bruno.TimeScale, 0.14f);
                    else if (narancia.ActionHold <= 0f)
                    {
                        if (stage == BrunoComboStage.DuoBeatdown)
                            narancia.PlayLoop("stand", 0.95f * bruno.TimeScale, 0.14f);
                        else if (stage == BrunoComboStage.TrioBeatdown)
                            narancia.PlayLoop("kick_axe", Mathf.Lerp(1.30f, 1.72f, trioFrenzy) * bruno.TimeScale, 0.08f);
                        else
                            narancia.PlayLoop("stand", 0.95f * bruno.TimeScale, 0.16f);
                    }
                }

                if (bv.Gang[2] is BrunoGangActor abbacchio)
                {
                    abbacchio.SetPoseDir(abcPos, abcFace);
                    abbacchio.SetAlpha(alpha);
                    if (abcAppealPose)
                    {
                        abbacchio.PlayLoop("appeal", 0.92f * bruno.TimeScale, 0.16f);
                        if (sceneVisible && !wasWorldPaused && stage != BrunoComboStage.Launching)
                        {
                            bv.GangMenacingTimer -= dt;
                            if (bv.GangMenacingTimer <= 0f)
                            {
                                bv.GangMenacingTimer = 0.62f;
                                bv.KatakanaVfx.SpawnMenacingAura(abcPos, radius: 0.72f, count: 2, scale: 0.74f);
                            }
                        }
                    }
                    else if (abcWalking)
                    {
                        abbacchio.PlayLoop("walk", abcWalkRate * bruno.TimeScale, 0.10f);
                    }
                    else if (abbacchio.ActionHold <= 0f)
                    {
                        if (stage == BrunoComboStage.TrioBeatdown)
                            abbacchio.PlayLoop("kick_combo", Mathf.Lerp(1.42f, 1.68f, trioFrenzy) * bruno.TimeScale, 0.08f);
                        else
                            abbacchio.PlayLoop("stand", 0.95f * bruno.TimeScale, 0.16f);
                    }
                }

                if (stageChanged && stage == BrunoComboStage.TrioBeatdown && bv.Gang[2] != null && bv.Gang[2].ActionHold <= 0f)
                    bv.Gang[2].PlayAction("kick_combo", 1.36f * bruno.TimeScale, 0f, 1.06f, 0.05f);
            }

            QueueBrunoGangComboCamera(bv, drawnWorld, bruno, combo, center, fwd, right, abcStartPos, ownHeroUnit, viewer);
            return heroActing;
        }

        static Vector3 RotateYaw(Vector3 fromDir, Vector3 toDir, float t, bool clockwise)
        {
            fromDir.y = 0f;
            toDir.y = 0f;
            if (fromDir.sqrMagnitude < 1e-4f) fromDir = Vector3.forward;
            else fromDir.Normalize();
            if (toDir.sqrMagnitude < 1e-4f) toDir = -fromDir;
            else toDir.Normalize();

            float a0 = Mathf.Atan2(fromDir.x, fromDir.z) * Mathf.Rad2Deg;
            float a1 = Mathf.Atan2(toDir.x, toDir.z) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(a0, a1);
            // Force a crisp full 180 deg turn in the preferred direction when directly opposite.
            if (Mathf.Abs(Mathf.Abs(delta) - 180f) < 12f)
                delta = clockwise ? 180f : -180f;
            float ang = (a0 + delta * Mathf.Clamp01(t)) * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
        }

        const int MaxPooledGangActorsPerMember = 2;
        static readonly string[] BrunoGangActorNames = { "Passione_Mista", "Passione_Narancia", "Passione_Abbacchio" };
        static readonly List<BrunoGangActor>[] s_brunoGangPool =
        {
            new List<BrunoGangActor>(MaxPooledGangActorsPerMember),
            new List<BrunoGangActor>(MaxPooledGangActorsPerMember),
            new List<BrunoGangActor>(MaxPooledGangActorsPerMember),
        };
        static bool s_brunoGangPrewarmed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetBrunoGangPoolStatics()
        {
            s_brunoGangPrewarmed = false;
            for (int i = 0; i < s_brunoGangPool.Length; i++)
                s_brunoGangPool[i].Clear();
        }

        BrunoGangActor AcquireGangActor(int memberIndex)
        {
            if ((uint)memberIndex >= (uint)s_brunoGangPool.Length) return null;
            var pool = s_brunoGangPool[memberIndex];
            while (pool.Count > 0)
            {
                int last = pool.Count - 1;
                var cached = pool[last];
                pool.RemoveAt(last);
                if (cached != null && cached.Root != null)
                {
                    cached.ResetForUse(wasWorldPaused);
                    return cached;
                }
                cached?.DestroyActor();
            }

            var prefab = ResolveGangPrefab(memberIndex);
            if (prefab == null) return null;
            var spawned = BrunoGangActor.Spawn(prefab, BrunoGangActorNames[memberIndex], transform);
            spawned?.ResetForUse(wasWorldPaused);
            return spawned;
        }

        static void ReleaseGangActor(int memberIndex, BrunoGangActor actor)
        {
            if (actor == null) return;
            if (actor.Root == null || (uint)memberIndex >= (uint)s_brunoGangPool.Length)
            {
                actor.DestroyActor();
                return;
            }
            var pool = s_brunoGangPool[memberIndex];
            if (pool.Count < MaxPooledGangActorsPerMember)
            {
                actor.DeactivateForPool();
                pool.Add(actor);
            }
            else
            {
                actor.DestroyActor();
            }
        }

        internal void PrewarmBrunoGangCombo()
        {
            if (s_brunoGangPrewarmed) return;
            s_brunoGangPrewarmed = true;
            for (int i = 0; i < s_brunoGangPool.Length; i++)
            {
                var pool = s_brunoGangPool[i];
                for (int j = pool.Count - 1; j >= 0; j--)
                {
                    if (pool[j] == null || pool[j].Root == null)
                    {
                        pool[j]?.DestroyActor();
                        pool.RemoveAt(j);
                    }
                }
                if (pool.Count > 0)
                {
                    pool[0].WarmMaterials();
                    continue;
                }
                var prefab = ResolveGangPrefab(i);
                if (prefab == null) continue;
                var actor = BrunoGangActor.Spawn(prefab, BrunoGangActorNames[i], transform);
                if (actor == null) continue;
                actor.WarmMaterials();
                actor.DeactivateForPool();
                pool.Add(actor);
            }
        }

        static void DisposeSharedBrunoGangPool()
        {
            s_brunoGangPrewarmed = false;
            for (int i = 0; i < s_brunoGangPool.Length; i++)
            {
                var pool = s_brunoGangPool[i];
                for (int j = 0; j < pool.Count; j++)
                    pool[j]?.DestroyActor();
                pool.Clear();
            }
        }

        void EnsureGangActors(BrunoLoadoutView bv, Unit bruno)
        {
            for (int i = 0; i < 3; i++)
            {
                if (bv.Gang[i] != null) continue;
                bv.Gang[i] = AcquireGangActor(i);
                if (bv.Gang[i] != null) bv.Gang[i].SetAlpha(0.01f);
            }
        }
    }
}
