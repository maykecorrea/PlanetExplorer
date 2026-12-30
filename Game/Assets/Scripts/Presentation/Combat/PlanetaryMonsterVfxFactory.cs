using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Fabrica de VFX 3D URP auto-destrutivos para os Monstros Planetarios AAA (Mapas 3 e 4).
    /// Usa apenas malhas procedurais limpas + shaders URP validos (Unlit / Particles/Unlit / Lit)
    /// e MaterialPropertyBlock para evitar vazamentos de material e artefatos de textura quadrada.
    /// </summary>
    public static class PlanetaryMonsterVfxFactory
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int SrcBlendAlphaId = Shader.PropertyToID("_SrcBlendAlpha");
        private static readonly int DstBlendAlphaId = Shader.PropertyToID("_DstBlendAlpha");
        private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
        private static readonly int CullId = Shader.PropertyToID("_Cull");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");

        private static readonly Color WardCyan = new Color(0.24f, 0.90f, 1.00f, 1f);
        private static readonly Color WardGold = new Color(1.00f, 0.84f, 0.38f, 1f);
        private const float ConeBreathHalfAngleDeg = 22.0f;

        private static Material _sharedAdditiveMat;
        private static Material _sharedAdditiveRingMat;
        private static Material _sharedAlphaMat;
        private static Material _sharedLitCrystalMat;

        private static Texture2D _softGlowTex;
        private static Texture2D _softRingTex;

        private static Mesh _ringMesh;
        private static Mesh _discMesh;
        private static Mesh _sphereMesh;
        private static Mesh _coneMesh;
        private static Mesh _beamMesh;
        private static Mesh _shardMesh;

        public static void SpawnEmergenceRing(Transform parent, Vector3 worldPos, float radius, Color accent)
        {
            float r = Mathf.Max(0.6f, radius);
            GameObject root = CreateRoot("PM_Vfx_Emergence", parent, worldPos);
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(0.95f);

            MeshRenderer groundRing = CreateMeshNode(
                root.transform,
                "Ring_Ground",
                GetRingMesh(),
                GetAdditiveRingMaterial(),
                Vector3.up * 0.02f,
                Quaternion.identity,
                Vector3.one * (r * 0.3f));
            runner.AddItem(groundRing, accent, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * 0.02f,
                EndPos = Vector3.up * 0.06f,
                StartScale = Vector3.one * (r * 0.25f),
                EndScale = Vector3.one * (r * 2.15f),
                SpinY = 95f,
                PeakAlpha = 0.92f
            });

            MeshRenderer riseRing = CreateMeshNode(
                root.transform,
                "Ring_Rise",
                GetRingMesh(),
                GetAdditiveRingMaterial(),
                Vector3.up * 0.04f,
                Quaternion.identity,
                Vector3.one * (r * 0.8f));
            Color secondary = Color.Lerp(accent, Color.white, 0.45f);
            runner.AddItem(riseRing, secondary, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * 0.04f,
                EndPos = Vector3.up * (r * 0.95f),
                StartScale = Vector3.one * (r * 0.75f),
                EndScale = Vector3.one * (r * 1.45f),
                SpinY = -120f,
                PeakAlpha = 0.65f
            });

            MeshRenderer coreFlash = CreateMeshNode(
                root.transform,
                "Core_Flash",
                GetSphereMesh(),
                GetAdditiveMaterial(),
                Vector3.up * 0.15f,
                Quaternion.identity,
                Vector3.one * (r * 0.35f));
            runner.AddItem(coreFlash, secondary, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * 0.15f,
                EndPos = Vector3.up * 0.35f,
                StartScale = Vector3.one * (r * 0.22f),
                EndScale = Vector3.one * (r * 1.20f),
                PeakAlpha = 0.55f
            });

            const int moteCount = 10;
            for (int i = 0; i < moteCount; i++)
            {
                float angle = (i / (float)moteCount) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float startR = r * (0.45f + (i % 3) * 0.14f);
                Vector3 startP = dir * startR;
                Vector3 endP = dir * (startR * 1.25f) + Vector3.up * (r * (0.9f + (i % 4) * 0.25f));
                float shardScale = Mathf.Clamp(r * 0.12f, 0.08f, 0.32f);
                float delay01 = (i % 4) * 0.06f;

                MeshRenderer shard = CreateMeshNode(
                    root.transform,
                    "Mote_" + i,
                    GetShardMesh(),
                    GetAdditiveMaterial(),
                    startP,
                    Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f),
                    Vector3.one * shardScale);
                runner.AddItem(shard, Color.Lerp(accent, Color.white, (i % 2) * 0.35f), new VfxTrack
                {
                    Kind = VfxMotionKind.DriftFade,
                    StartPos = startP,
                    EndPos = endP,
                    StartScale = Vector3.one * shardScale,
                    EndScale = Vector3.one * (shardScale * 0.15f),
                    SpinY = 240f + i * 22f,
                    Delay01 = delay01,
                    DurationScale01 = 1f - delay01,
                    PeakAlpha = 0.85f
                });
            }
        }

        public static GameObject SpawnWardDome(
            Transform followTarget,
            float radius,
            Color accent,
            float durationSec,
            float domeCenterYOverride = -1f)
        {
            float r = Mathf.Max(0.75f, radius);
            float dur = Mathf.Max(0.35f, durationSec);
            Vector3 origin = followTarget != null ? followTarget.position : Vector3.zero;
            float domeCenterY = domeCenterYOverride >= 0f ? domeCenterYOverride : (r * 0.52f);

            // Sem parenting direto para evitar distorcao por escala nao-uniforme durante Spawn/Death.
            GameObject root = CreateRoot("PM_Vfx_WardDome", null, origin);
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(dur, followTarget, Vector3.zero, destroyWhenTargetLost: followTarget != null);

            PopulateWardDomeItems(root.transform, runner, r, accent, domeCenterY: domeCenterY);
            return root;
        }

        private static void PopulateWardDomeItems(
            Transform container,
            PlanetaryMonsterVfxRunner runner,
            float r,
            Color accent,
            float domeCenterY)
        {
            Color cyanGold = Color.Lerp(WardCyan, WardGold, 0.32f);
            Color shellColor = Color.Lerp(cyanGold, accent, 0.25f);
            Vector3 domeCenter = Vector3.up * domeCenterY;

            MeshRenderer dome = CreateMeshNode(
                container,
                "Ward_Shell",
                GetSphereMesh(),
                GetAlphaMaterial(),
                domeCenter,
                Quaternion.identity,
                Vector3.one * (r * 2.0f));
            runner.AddItem(dome, shellColor, new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = domeCenter,
                EndPos = domeCenter,
                StartScale = Vector3.one * (r * 1.92f),
                EndScale = Vector3.one * (r * 2.08f),
                SpinY = 36f,
                PeakAlpha = 0.26f,
                PulseFreq = 5.2f
            });

            MeshRenderer bandA = CreateMeshNode(
                container,
                "Ward_HexBandA",
                GetRingMesh(),
                GetAdditiveRingMaterial(),
                domeCenter,
                Quaternion.Euler(14f, 0f, 0f),
                Vector3.one * (r * 2.05f));
            runner.AddItem(bandA, WardCyan, new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = domeCenter,
                EndPos = domeCenter,
                StartScale = Vector3.one * (r * 2.02f),
                EndScale = Vector3.one * (r * 2.12f),
                SpinY = 115f,
                SpinX = 24f,
                PeakAlpha = 0.72f,
                PulseFreq = 6.5f
            });

            MeshRenderer bandB = CreateMeshNode(
                container,
                "Ward_HexBandB",
                GetRingMesh(),
                GetAdditiveRingMaterial(),
                domeCenter,
                Quaternion.Euler(-22f, 45f, 18f),
                Vector3.one * (r * 1.96f));
            runner.AddItem(bandB, WardGold, new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = domeCenter,
                EndPos = domeCenter,
                StartScale = Vector3.one * (r * 1.94f),
                EndScale = Vector3.one * (r * 2.04f),
                SpinY = -98f,
                SpinZ = 18f,
                PeakAlpha = 0.68f,
                PulseFreq = 4.6f
            });

            Vector3 basePos = Vector3.up * 0.03f;
            MeshRenderer baseRing = CreateMeshNode(
                container,
                "Ward_BaseRing",
                GetRingMesh(),
                GetAdditiveRingMaterial(),
                basePos,
                Quaternion.identity,
                Vector3.one * (r * 2.10f));
            runner.AddItem(baseRing, Color.Lerp(WardGold, accent, 0.25f), new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = basePos,
                EndPos = basePos,
                StartScale = Vector3.one * (r * 2.05f),
                EndScale = Vector3.one * (r * 2.18f),
                SpinY = -48f,
                PeakAlpha = 0.70f,
                PulseFreq = 4.0f
            });
        }

        public static void SpawnHitSpark(Transform parent, Vector3 worldPos, Color accent)
        {
            GameObject root = CreateRoot("PM_Vfx_HitSpark", parent, worldPos);
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(0.28f);

            Color hotCore = Color.Lerp(accent, Color.white, 0.70f);
            MeshRenderer core = CreateMeshNode(
                root.transform,
                "Spark_Core",
                GetSphereMesh(),
                GetAdditiveMaterial(),
                Vector3.zero,
                Quaternion.identity,
                Vector3.one * 0.22f);
            runner.AddItem(core, hotCore, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.zero,
                EndPos = Vector3.zero,
                StartScale = Vector3.one * 0.14f,
                EndScale = Vector3.one * 0.78f,
                PeakAlpha = 0.95f
            });

            MeshRenderer ring = CreateMeshNode(
                root.transform,
                "Spark_Ring",
                GetRingMesh(),
                GetAdditiveRingMaterial(),
                Vector3.zero,
                Quaternion.Euler(Random.Range(-35f, 35f), Random.Range(0f, 360f), Random.Range(-35f, 35f)),
                Vector3.one * 0.3f);
            runner.AddItem(ring, accent, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.zero,
                EndPos = Vector3.zero,
                StartScale = Vector3.one * 0.22f,
                EndScale = Vector3.one * 1.15f,
                SpinY = 180f,
                PeakAlpha = 0.85f
            });

            const int shardCount = 7;
            for (int i = 0; i < shardCount; i++)
            {
                float yaw = (i / (float)shardCount) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
                float pitch = Random.Range(-0.35f, 0.75f);
                Vector3 dir = new Vector3(
                    Mathf.Cos(yaw) * Mathf.Cos(pitch),
                    Mathf.Sin(pitch),
                    Mathf.Sin(yaw) * Mathf.Cos(pitch)).normalized;

                MeshRenderer shard = CreateMeshNode(
                    root.transform,
                    "Shard_" + i,
                    GetShardMesh(),
                    GetAdditiveMaterial(),
                    Vector3.zero,
                    Quaternion.LookRotation(dir),
                    new Vector3(0.06f, 0.06f, 0.22f));
                runner.AddItem(shard, i % 2 == 0 ? hotCore : accent, new VfxTrack
                {
                    Kind = VfxMotionKind.DriftFade,
                    StartPos = dir * 0.05f,
                    EndPos = dir * Random.Range(0.75f, 1.35f),
                    StartScale = new Vector3(0.07f, 0.07f, 0.26f),
                    EndScale = new Vector3(0.015f, 0.015f, 0.05f),
                    PeakAlpha = 0.95f
                });
            }
        }

        public static void SpawnSkillPayload(
            Transform parent,
            PlanetaryMonsterSkillDelivery delivery,
            Vector3 origin,
            Vector3 targetPos,
            float rangeMeters,
            Color primary,
            Color secondary,
            float durationSec)
        {
            SpawnSkillPayload(
                parent,
                delivery,
                origin,
                targetPos,
                rangeMeters,
                primary,
                secondary,
                durationSec,
                PlanetaryMonsterThreatTier.Normal);
        }

        public static void SpawnSkillPayload(
            Transform parent,
            PlanetaryMonsterSkillDelivery delivery,
            Vector3 origin,
            Vector3 targetPos,
            float rangeMeters,
            Color primary,
            Color secondary,
            float durationSec,
            PlanetaryMonsterThreatTier threatTier,
            float coneHalfAngleDeg = ConeBreathHalfAngleDeg,
            float coneLengthScale = 0.88f,
            float coneMaxLength = 10.5f,
            float overrideRadius = -1f)
        {
            float range = Mathf.Max(1.4f, rangeMeters);
            float dur = Mathf.Max(0.45f, durationSec);

            switch (delivery)
            {
                case PlanetaryMonsterSkillDelivery.GroundNova:
                    BuildGroundNova(parent, origin, range, primary, secondary, dur, overrideRadius);
                    break;
                case PlanetaryMonsterSkillDelivery.ProjectileVolley:
                    BuildProjectileVolley(parent, origin, targetPos, range, primary, secondary, dur, overrideRadius);
                    break;
                case PlanetaryMonsterSkillDelivery.ConeBreath:
                    BuildConeBreath(parent, origin, targetPos, range, primary, secondary, dur, coneHalfAngleDeg, coneLengthScale, coneMaxLength);
                    break;
                case PlanetaryMonsterSkillDelivery.LungeRush:
                    BuildLungeRush(parent, origin, targetPos, range, primary, secondary, dur, threatTier, overrideRadius);
                    break;
                case PlanetaryMonsterSkillDelivery.HazardZone:
                    BuildHazardZone(parent, targetPos, range, primary, secondary, dur, overrideRadius);
                    break;
                case PlanetaryMonsterSkillDelivery.WardBastion:
                    BuildWardBastion(parent, origin, range, primary, secondary, dur);
                    break;
                case PlanetaryMonsterSkillDelivery.MultiBeam:
                    BuildMultiBeam(parent, origin, targetPos, range, primary, secondary, dur, overrideRadius);
                    break;
                case PlanetaryMonsterSkillDelivery.VortexPull:
                    BuildVortexPull(parent, targetPos, range, primary, secondary, dur, overrideRadius);
                    break;
                default:
                    BuildGroundNova(parent, origin, range, primary, secondary, dur, overrideRadius);
                    break;
            }
        }

        public static void SpawnDeathDissolveBurst(Transform parent, Vector3 worldPos, float radius, Color primary, Color secondary)
        {
            float r = Mathf.Max(0.8f, radius);
            GameObject root = CreateRoot("PM_Vfx_DeathDissolve", parent, worldPos);
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(1.35f);

            MeshRenderer flash = CreateMeshNode(
                root.transform,
                "Death_Flash",
                GetSphereMesh(),
                GetAdditiveMaterial(),
                Vector3.up * (r * 0.25f),
                Quaternion.identity,
                Vector3.one * (r * 0.4f));
            runner.AddItem(flash, Color.Lerp(primary, Color.white, 0.45f), new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * (r * 0.25f),
                EndPos = Vector3.up * (r * 0.6f),
                StartScale = Vector3.one * (r * 0.35f),
                EndScale = Vector3.one * (r * 1.9f),
                PeakAlpha = 0.78f
            });

            MeshRenderer shockRing = CreateMeshNode(
                root.transform,
                "Death_ShockRing",
                GetRingMesh(),
                GetAdditiveRingMaterial(),
                Vector3.up * 0.03f,
                Quaternion.identity,
                Vector3.one * (r * 0.5f));
            runner.AddItem(shockRing, primary, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * 0.03f,
                EndPos = Vector3.up * 0.08f,
                StartScale = Vector3.one * (r * 0.3f),
                EndScale = Vector3.one * (r * 2.8f),
                SpinY = 110f,
                PeakAlpha = 0.90f
            });

            MeshRenderer mistHalo = CreateMeshNode(
                root.transform,
                "Death_MistHalo",
                GetDiscMesh(),
                GetAlphaMaterial(),
                Vector3.up * 0.08f,
                Quaternion.identity,
                Vector3.one * (r * 0.9f));
            runner.AddItem(mistHalo, secondary, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * 0.08f,
                EndPos = Vector3.up * (r * 1.55f),
                StartScale = Vector3.one * (r * 0.75f),
                EndScale = Vector3.one * (r * 1.85f),
                SpinY = -65f,
                Delay01 = 0.12f,
                DurationScale01 = 0.85f,
                PeakAlpha = 0.42f
            });

            const int shardCount = 18;
            for (int i = 0; i < shardCount; i++)
            {
                float angle = (i / (float)shardCount) * Mathf.PI * 2f + Random.Range(-0.18f, 0.18f);
                float ringDist = r * Random.Range(0.22f, 0.78f);
                Vector3 startP = new Vector3(Mathf.Cos(angle) * ringDist, Random.Range(0.1f, r * 0.45f), Mathf.Sin(angle) * ringDist);
                Vector3 endP = new Vector3(
                    Mathf.Cos(angle) * (ringDist + r * Random.Range(0.45f, 1.35f)),
                    r * Random.Range(1.05f, 2.35f),
                    Mathf.Sin(angle) * (ringDist + r * Random.Range(0.45f, 1.35f)));
                float s = Mathf.Clamp(r * Random.Range(0.08f, 0.19f), 0.08f, 0.42f);
                float delay01 = (i % 6) * 0.05f;

                Color c = Color.Lerp(primary, secondary, i / (float)(shardCount - 1));
                MeshRenderer shard = CreateMeshNode(
                    root.transform,
                    "DissolveShard_" + i,
                    GetShardMesh(),
                    i % 3 == 0 ? GetLitCrystalMaterial() : GetAdditiveMaterial(),
                    startP,
                    Random.rotation,
                    Vector3.one * s);
                runner.AddItem(shard, c, new VfxTrack
                {
                    Kind = VfxMotionKind.DriftFade,
                    StartPos = startP,
                    EndPos = endP,
                    StartScale = Vector3.one * s,
                    EndScale = Vector3.one * (s * 0.12f),
                    SpinX = Random.Range(-180f, 180f),
                    SpinY = Random.Range(120f, 340f),
                    SpinZ = Random.Range(-160f, 160f),
                    Delay01 = delay01,
                    DurationScale01 = 1f - delay01,
                    PeakAlpha = 0.92f
                });
            }
        }

        private static void BuildGroundNova(
            Transform parent,
            Vector3 origin,
            float range,
            Color primary,
            Color secondary,
            float dur,
            float overrideRadius = -1f)
        {
            float visualRadius = overrideRadius > 0f ? overrideRadius : Mathf.Clamp(range * 0.72f, 2.2f, 9.5f);
            GameObject root = CreateRoot("PM_Vfx_GroundNova", parent, origin);
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(Mathf.Clamp(dur, 0.65f, 1.65f));

            MeshRenderer outerRing = CreateMeshNode(
                root.transform, "Nova_OuterRing", GetRingMesh(), GetAdditiveRingMaterial(),
                Vector3.up * 0.03f, Quaternion.identity, Vector3.one * 0.5f);
            runner.AddItem(outerRing, primary, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * 0.03f,
                EndPos = Vector3.up * 0.06f,
                StartScale = Vector3.one * 0.45f,
                EndScale = Vector3.one * (visualRadius * 2.0f),
                SpinY = 90f,
                PeakAlpha = 0.95f
            });

            MeshRenderer innerPulse = CreateMeshNode(
                root.transform, "Nova_InnerPulse", GetDiscMesh(), GetAdditiveMaterial(),
                Vector3.up * 0.05f, Quaternion.identity, Vector3.one * 0.4f);
            runner.AddItem(innerPulse, secondary, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * 0.05f,
                EndPos = Vector3.up * 0.12f,
                StartScale = Vector3.one * 0.35f,
                EndScale = Vector3.one * (visualRadius * 1.65f),
                SpinY = -75f,
                Delay01 = 0.12f,
                DurationScale01 = 0.85f,
                PeakAlpha = 0.62f
            });

            MeshRenderer secondWave = CreateMeshNode(
                root.transform, "Nova_SecondWave", GetRingMesh(), GetAdditiveRingMaterial(),
                Vector3.up * 0.08f, Quaternion.identity, Vector3.one * 0.4f);
            runner.AddItem(secondWave, Color.Lerp(secondary, Color.white, 0.4f), new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * 0.08f,
                EndPos = Vector3.up * 0.55f,
                StartScale = Vector3.one * 0.4f,
                EndScale = Vector3.one * (visualRadius * 1.45f),
                SpinY = -140f,
                Delay01 = 0.22f,
                DurationScale01 = 0.76f,
                PeakAlpha = 0.78f
            });

            const int spikes = 12;
            for (int i = 0; i < spikes; i++)
            {
                float ang = (i / (float)spikes) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                MeshRenderer spike = CreateMeshNode(
                    root.transform, "Nova_Shard_" + i, GetShardMesh(), GetAdditiveMaterial(),
                    dir * 0.35f, Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f), Vector3.one * 0.25f);
                runner.AddItem(spike, i % 2 == 0 ? primary : secondary, new VfxTrack
                {
                    Kind = VfxMotionKind.DriftFade,
                    StartPos = dir * 0.3f,
                    EndPos = dir * (visualRadius * 0.96f) + Vector3.up * (0.45f + (i % 3) * 0.22f),
                    StartScale = new Vector3(0.24f, 0.46f, 0.24f),
                    EndScale = new Vector3(0.06f, 0.14f, 0.06f),
                    SpinY = 200f,
                    PeakAlpha = 0.88f
                });
            }
        }

        private static void BuildProjectileVolley(
            Transform parent,
            Vector3 origin,
            Vector3 targetPos,
            float range,
            Color primary,
            Color secondary,
            float dur,
            float overrideRadius = -1f)
        {
            float runDur = Mathf.Clamp(dur, 0.75f, 1.85f);
            GameObject root = CreateRoot("PM_Vfx_ProjectileVolley", parent, origin, Quaternion.identity);
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(runDur);

            Vector3 forward = targetPos - origin;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.04f)
            {
                forward = Vector3.forward;
                targetPos = origin + forward * Mathf.Clamp(range * 0.6f, 2.0f, 8.0f);
            }
            else
            {
                forward.Normalize();
            }
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            float impactClusterRadius = overrideRadius > 0f ? overrideRadius : Mathf.Clamp(range * 0.30f, 1.8f, 4.5f);
            float impactRingScale = Mathf.Clamp(impactClusterRadius * 0.65f, 1.6f, 2.6f);

            const int count = 5;
            for (int i = 0; i < count; i++)
            {
                float frac = (i / (float)(count - 1)) * 2f - 1f;
                float spread = frac * (impactClusterRadius * 0.68f);
                Vector3 startWorld = origin + Vector3.up * (0.35f + (i % 2) * 0.18f) + right * (spread * 0.42f);
                Vector3 impactWorld = targetPos + Vector3.up * 0.03f + right * spread + forward * ((i % 2 == 0 ? 1f : -1f) * impactClusterRadius * 0.16f);
                Vector3 startP = root.transform.InverseTransformPoint(startWorld);
                Vector3 endP = root.transform.InverseTransformPoint(impactWorld);
                float arcHeight = 1.25f + (i % 3) * 0.42f;
                float delay = i * 0.06f;

                MeshRenderer bolt = CreateMeshNode(
                    root.transform, "Bolt_" + i, GetSphereMesh(), GetAdditiveMaterial(),
                    startP, Quaternion.identity, Vector3.one * 0.34f);
                runner.AddItem(bolt, i % 2 == 0 ? primary : secondary, new VfxTrack
                {
                    Kind = VfxMotionKind.ArcProjectile,
                    StartPos = startP,
                    EndPos = endP + Vector3.up * 0.10f,
                    ArcHeight = arcHeight,
                    StartScale = Vector3.one * 0.32f,
                    EndScale = Vector3.one * 0.58f,
                    Delay01 = delay,
                    DurationScale01 = 0.48f,
                    PeakAlpha = 0.96f
                });

                MeshRenderer impact = CreateMeshNode(
                    root.transform, "BoltImpact_" + i, GetRingMesh(), GetAdditiveRingMaterial(),
                    endP, Quaternion.identity, Vector3.one * 0.2f);
                runner.AddItem(impact, Color.Lerp(secondary, Color.white, 0.35f), new VfxTrack
                {
                    Kind = VfxMotionKind.ExpandFade,
                    StartPos = endP,
                    EndPos = endP + Vector3.up * 0.08f,
                    StartScale = Vector3.one * 0.2f,
                    EndScale = Vector3.one * impactRingScale,
                    SpinY = 160f,
                    Delay01 = delay + 0.46f,
                    DurationScale01 = 0.28f,
                    PeakAlpha = 0.88f
                });
            }
        }

        private static void BuildConeBreath(
            Transform parent,
            Vector3 origin,
            Vector3 targetPos,
            float range,
            Color primary,
            Color secondary,
            float dur,
            float coneHalfAngleDeg = ConeBreathHalfAngleDeg,
            float coneLengthScale = 0.88f,
            float coneMaxLength = 10.5f)
        {
            Vector3 delta = targetPos - origin;
            Vector3 horiz = new Vector3(delta.x, 0f, delta.z);
            float horizLen = horiz.magnitude;
            if (horizLen < 0.01f)
            {
                horiz = Vector3.forward;
                horizLen = 1f;
            }
            else
            {
                horiz /= horizLen;
            }
            float pitchDeg = Mathf.Clamp(Mathf.Atan2(delta.y, horizLen) * Mathf.Rad2Deg, -22f, 22f);
            Quaternion coneRot = Quaternion.LookRotation(horiz, Vector3.up) * Quaternion.Euler(-pitchDeg, 0f, 0f);

            float runDur = Mathf.Clamp(dur, 0.70f, 2.10f);
            float safeHalfAngle = Mathf.Clamp(coneHalfAngleDeg, 5f, 75f);
            float coneLen = Mathf.Clamp(range * coneLengthScale, 2.4f, Mathf.Max(2.4f, coneMaxLength));
            float widthRatio = 2f * Mathf.Tan(safeHalfAngle * Mathf.Deg2Rad);
            float coneWidth = coneLen * widthRatio;
            float coneHeight = Mathf.Clamp(coneLen * 0.36f, 1.4f, 3.8f);
            GameObject root = CreateRoot("PM_Vfx_ConeBreath", parent, origin, coneRot);
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(runDur);

            MeshRenderer outerCone = CreateMeshNode(
                root.transform, "Breath_OuterCone", GetConeMesh(), GetAlphaMaterial(),
                Vector3.zero, Quaternion.identity, new Vector3(coneWidth * 0.85f, coneHeight * 0.82f, coneLen));
            runner.AddItem(outerCone, secondary, new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = Vector3.zero,
                EndPos = Vector3.forward * 0.30f,
                StartScale = new Vector3(coneWidth * 0.46f, coneHeight * 0.54f, coneLen * 0.4f),
                EndScale = new Vector3(coneWidth * 1.02f, coneHeight, coneLen * 1.02f),
                PeakAlpha = 0.36f,
                PulseFreq = 8.0f
            });

            MeshRenderer innerCone = CreateMeshNode(
                root.transform, "Breath_InnerPlume", GetConeMesh(), GetAdditiveMaterial(),
                Vector3.zero, Quaternion.identity, new Vector3(coneWidth * 0.56f, coneHeight * 0.55f, coneLen * 0.88f));
            runner.AddItem(innerCone, primary, new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = Vector3.zero,
                EndPos = Vector3.forward * 0.38f,
                StartScale = new Vector3(coneWidth * 0.28f, coneHeight * 0.32f, coneLen * 0.35f),
                EndScale = new Vector3(coneWidth * 0.64f, coneHeight * 0.64f, coneLen * 0.90f),
                PeakAlpha = 0.68f,
                PulseFreq = 11.0f
            });

            const int streams = 10;
            for (int i = 0; i < streams; i++)
            {
                float yaw = Random.Range(-safeHalfAngle, safeHalfAngle) * Mathf.Deg2Rad;
                float pitch = Random.Range(-6f, 8f) * Mathf.Deg2Rad;
                Vector3 streamDir = new Vector3(Mathf.Sin(yaw), Mathf.Sin(pitch), Mathf.Cos(yaw)).normalized;
                MeshRenderer mote = CreateMeshNode(
                    root.transform, "BreathStream_" + i, GetShardMesh(), GetAdditiveMaterial(),
                    Vector3.zero, Quaternion.LookRotation(streamDir), new Vector3(0.14f, 0.14f, 0.45f));
                runner.AddItem(mote, i % 2 == 0 ? Color.Lerp(primary, Color.white, 0.35f) : secondary, new VfxTrack
                {
                    Kind = VfxMotionKind.DriftFade,
                    StartPos = streamDir * 0.45f,
                    EndPos = streamDir * (coneLen * Random.Range(0.75f, 1.04f)),
                    StartScale = new Vector3(0.14f, 0.14f, 0.50f),
                    EndScale = new Vector3(0.28f, 0.28f, 0.22f),
                    Delay01 = (i % 5) * 0.10f,
                    DurationScale01 = 0.55f,
                    PeakAlpha = 0.85f
                });
            }
        }

        private static float ResolveLungeSlamRadius(PlanetaryMonsterThreatTier threatTier)
        {
            float baseR = threatTier == PlanetaryMonsterThreatTier.Apex ? 3.8f
                : (threatTier == PlanetaryMonsterThreatTier.Elite ? 3.2f : 2.6f);
            return Mathf.Clamp(baseR, 2.4f, 4.2f);
        }

        private static void BuildLungeRush(
            Transform parent,
            Vector3 origin,
            Vector3 targetPos,
            float range,
            Color primary,
            Color secondary,
            float dur,
            PlanetaryMonsterThreatTier threatTier = PlanetaryMonsterThreatTier.Normal,
            float overrideRadius = -1f)
        {
            Vector3 delta = targetPos - origin;
            delta.y = 0f;
            if (delta.sqrMagnitude < 0.04f)
                delta = Vector3.forward * Mathf.Max(2.5f, range * 0.7f);
            float dist = delta.magnitude;
            Vector3 dir = delta / dist;

            float runDur = Mathf.Clamp(dur, 0.55f, 1.35f);
            float slamRadius = overrideRadius > 0f ? overrideRadius : ResolveLungeSlamRadius(threatTier);
            GameObject root = CreateRoot("PM_Vfx_LungeRush", parent, origin, Quaternion.LookRotation(dir));
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(runDur);

            Vector3 streakPos = Vector3.up * 0.15f;
            MeshRenderer streak = CreateMeshNode(
                root.transform, "Rush_Streak", GetBeamMesh(), GetAdditiveMaterial(),
                streakPos, Quaternion.identity, new Vector3(0.42f, 0.42f, dist));
            runner.AddItem(streak, primary, new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = streakPos,
                EndPos = streakPos + Vector3.forward * (dist * 0.15f),
                StartScale = new Vector3(0.58f, 0.58f, dist * 0.85f),
                EndScale = new Vector3(0.12f, 0.12f, dist * 1.02f),
                PeakAlpha = 0.78f,
                PulseFreq = 9.0f
            });

            const int wakes = 4;
            for (int i = 0; i < wakes; i++)
            {
                float z = (i / (float)wakes) * dist;
                Vector3 wakePos = Vector3.forward * z + Vector3.up * 0.15f;
                MeshRenderer wake = CreateMeshNode(
                    root.transform, "Rush_Wake_" + i, GetRingMesh(), GetAdditiveRingMaterial(),
                    wakePos, Quaternion.Euler(90f, 0f, 0f), Vector3.one * 0.8f);
                runner.AddItem(wake, i % 2 == 0 ? secondary : primary, new VfxTrack
                {
                    Kind = VfxMotionKind.ExpandFade,
                    StartPos = wakePos,
                    EndPos = wakePos + Vector3.forward * 0.5f,
                    StartScale = Vector3.one * 0.55f,
                    EndScale = Vector3.one * 2.15f,
                    SpinY = 180f,
                    Delay01 = i * 0.11f,
                    DurationScale01 = 0.48f,
                    PeakAlpha = 0.86f
                });
            }

            Vector3 slamPos = Vector3.forward * dist + Vector3.up * 0.03f;
            MeshRenderer slamRing = CreateMeshNode(
                root.transform, "Rush_SlamRing", GetRingMesh(), GetAdditiveRingMaterial(),
                slamPos, Quaternion.identity, Vector3.one * 0.5f);
            runner.AddItem(slamRing, Color.Lerp(primary, Color.white, 0.4f), new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = slamPos,
                EndPos = slamPos + Vector3.up * 0.05f,
                StartScale = Vector3.one * 0.5f,
                EndScale = Vector3.one * (slamRadius * 2.0f),
                SpinY = -120f,
                Delay01 = 0.38f,
                DurationScale01 = 0.55f,
                PeakAlpha = 0.92f
            });
        }

        private static void BuildHazardZone(
            Transform parent,
            Vector3 centerPos,
            float range,
            Color primary,
            Color secondary,
            float dur,
            float overrideRadius = -1f)
        {
            float runDur = Mathf.Clamp(dur, 1.4f, 6.0f);
            float radius = overrideRadius > 0f ? overrideRadius : Mathf.Clamp(range * 0.72f, 2.0f, 9.5f);
            GameObject root = CreateRoot("PM_Vfx_HazardZone", parent, centerPos);
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(runDur);

            Vector3 poolPos = Vector3.up * 0.02f;
            MeshRenderer pool = CreateMeshNode(
                root.transform, "Hazard_Pool", GetDiscMesh(), GetAlphaMaterial(),
                poolPos, Quaternion.identity, Vector3.one * (radius * 1.96f));
            runner.AddItem(pool, secondary, new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = poolPos,
                EndPos = poolPos,
                StartScale = Vector3.one * (radius * 1.90f),
                EndScale = Vector3.one * (radius * 2.00f),
                SpinY = 26f,
                PeakAlpha = 0.44f,
                PulseFreq = 3.2f
            });

            Vector3 borderPos = Vector3.up * 0.04f;
            MeshRenderer border = CreateMeshNode(
                root.transform, "Hazard_Border", GetRingMesh(), GetAdditiveRingMaterial(),
                borderPos, Quaternion.identity, Vector3.one * (radius * 2.02f));
            runner.AddItem(border, primary, new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = borderPos,
                EndPos = borderPos,
                StartScale = Vector3.one * (radius * 1.96f),
                EndScale = Vector3.one * (radius * 2.06f),
                SpinY = -42f,
                PeakAlpha = 0.85f,
                PulseFreq = 4.5f
            });

            const int motes = 9;
            for (int i = 0; i < motes; i++)
            {
                float ang = (i / (float)motes) * Mathf.PI * 2f;
                float dist = radius * Random.Range(0.25f, 0.88f);
                Vector3 p = new Vector3(Mathf.Cos(ang) * dist, 0.08f, Mathf.Sin(ang) * dist);
                MeshRenderer mote = CreateMeshNode(
                    root.transform, "Hazard_Mote_" + i, GetShardMesh(), GetAdditiveMaterial(),
                    p, Quaternion.identity, Vector3.one * 0.16f);
                runner.AddItem(mote, i % 2 == 0 ? primary : secondary, new VfxTrack
                {
                    Kind = VfxMotionKind.DriftFade,
                    StartPos = p,
                    EndPos = p + Vector3.up * Random.Range(1.0f, 2.2f),
                    StartScale = Vector3.one * 0.18f,
                    EndScale = Vector3.one * 0.04f,
                    SpinY = 190f,
                    Delay01 = (i % 5) * 0.13f,
                    DurationScale01 = 0.45f,
                    PeakAlpha = 0.80f
                });
            }
        }

        private static void BuildWardBastion(Transform parent, Vector3 origin, float range, Color primary, Color secondary, float dur)
        {
            float domeRadius = Mathf.Clamp(range * 0.45f, 1.8f, 3.6f);
            float runDur = Mathf.Clamp(dur, 1.1f, 3.5f);

            GameObject anchor = CreateRoot("PM_Vfx_WardBastion", parent, origin);
            var anchorRunner = anchor.AddComponent<PlanetaryMonsterVfxRunner>();
            anchorRunner.Initialize(runDur);

            Color accent = Color.Lerp(WardCyan, Color.Lerp(primary, secondary, 0.4f), 0.4f);
            PopulateWardDomeItems(anchor.transform, anchorRunner, domeRadius, accent, domeCenterY: domeRadius * 0.45f);

            MeshRenderer sigilRing = CreateMeshNode(
                anchor.transform, "Bastion_GroundRing", GetRingMesh(), GetAdditiveRingMaterial(),
                Vector3.up * 0.05f, Quaternion.identity, Vector3.one * (domeRadius * 2.4f));
            anchorRunner.AddItem(sigilRing, WardGold, new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = Vector3.up * 0.05f,
                EndPos = Vector3.up * 0.09f,
                StartScale = Vector3.one * (domeRadius * 1.4f),
                EndScale = Vector3.one * (domeRadius * 2.65f),
                SpinY = 64f,
                PeakAlpha = 0.88f,
                PulseFreq = 4.2f
            });

            const int plates = 6;
            for (int i = 0; i < plates; i++)
            {
                float ang = (i / (float)plates) * Mathf.PI * 2f;
                Vector3 startP = new Vector3(Mathf.Cos(ang) * domeRadius * 1.05f, domeRadius * 0.45f, Mathf.Sin(ang) * domeRadius * 1.05f);
                MeshRenderer plate = CreateMeshNode(
                    anchor.transform, "Bastion_Sigil_" + i, GetShardMesh(), GetAdditiveMaterial(),
                    startP, Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f), new Vector3(0.28f, 0.48f, 0.12f));
                anchorRunner.AddItem(plate, i % 2 == 0 ? WardCyan : WardGold, new VfxTrack
                {
                    Kind = VfxMotionKind.OrbitFade,
                    OrbitRadius = domeRadius * 1.12f,
                    OrbitHeight = domeRadius * 0.55f,
                    OrbitStartAngleRad = ang,
                    OrbitSpeedRad = 2.0f,
                    StartScale = new Vector3(0.26f, 0.46f, 0.12f),
                    EndScale = new Vector3(0.16f, 0.30f, 0.08f),
                    SpinY = 140f,
                    PeakAlpha = 0.85f
                });
            }
        }

        private static void BuildMultiBeam(
            Transform parent,
            Vector3 origin,
            Vector3 targetPos,
            float range,
            Color primary,
            Color secondary,
            float dur,
            float overrideRadius = -1f)
        {
            float runDur = Mathf.Clamp(dur, 0.65f, 1.85f);
            GameObject root = CreateRoot("PM_Vfx_MultiBeam", parent, origin, Quaternion.identity);
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(runDur);

            Vector3 baseForward = targetPos - origin;
            baseForward.y = 0f;
            if (baseForward.sqrMagnitude < 0.01f) baseForward = Vector3.forward;
            else baseForward.Normalize();
            Vector3 right = Vector3.Cross(Vector3.up, baseForward).normalized;

            float zoneRadius = overrideRadius > 0f ? overrideRadius : Mathf.Clamp(range * 0.32f, 2.0f, 4.8f);
            float spreadStep = Mathf.Clamp(zoneRadius * 0.32f, 0.7f, 1.25f);
            float impactRingScale = Mathf.Clamp(zoneRadius * 0.85f, 1.8f, 3.6f);

            const int beamCount = 3;
            for (int i = 0; i < beamCount; i++)
            {
                float offset = (i - 1) * spreadStep;
                Vector3 beamOriginWorld = origin + Vector3.up * (0.25f + (i == 1 ? 0.20f : 0f)) + right * offset;
                Vector3 beamTargetWorld = targetPos + Vector3.up * 0.03f + right * (offset * 0.35f);
                Vector3 beamOrigin = root.transform.InverseTransformPoint(beamOriginWorld);
                Vector3 beamTarget = root.transform.InverseTransformPoint(beamTargetWorld);
                Vector3 deltaWorld = beamTargetWorld - beamOriginWorld;
                float length = Mathf.Max(0.8f, deltaWorld.magnitude);
                Quaternion rot = deltaWorld.sqrMagnitude > 0.001f ? Quaternion.LookRotation(deltaWorld.normalized) : Quaternion.LookRotation(baseForward);

                MeshRenderer coreBeam = CreateMeshNode(
                    root.transform, "Beam_Core_" + i, GetBeamMesh(), GetAdditiveMaterial(),
                    beamOrigin, rot, new Vector3(0.18f, 0.18f, length));
                runner.AddItem(coreBeam, Color.Lerp(primary, Color.white, 0.50f), new VfxTrack
                {
                    Kind = VfxMotionKind.PulseHoldFade,
                    StartPos = beamOrigin,
                    EndPos = beamOrigin,
                    StartScale = new Vector3(0.20f, 0.20f, length),
                    EndScale = new Vector3(0.06f, 0.06f, length),
                    Delay01 = i * 0.07f,
                    DurationScale01 = 0.78f,
                    PeakAlpha = 0.96f,
                    PulseFreq = 16.0f
                });

                MeshRenderer haloBeam = CreateMeshNode(
                    root.transform, "Beam_Halo_" + i, GetBeamMesh(), GetAlphaMaterial(),
                    beamOrigin, rot, new Vector3(0.46f, 0.46f, length));
                runner.AddItem(haloBeam, i == 1 ? secondary : primary, new VfxTrack
                {
                    Kind = VfxMotionKind.PulseHoldFade,
                    StartPos = beamOrigin,
                    EndPos = beamOrigin,
                    StartScale = new Vector3(0.50f, 0.50f, length),
                    EndScale = new Vector3(0.18f, 0.18f, length),
                    Delay01 = i * 0.07f,
                    DurationScale01 = 0.78f,
                    PeakAlpha = 0.46f,
                    PulseFreq = 10.0f
                });

                MeshRenderer impactRing = CreateMeshNode(
                    root.transform, "Beam_Impact_" + i, GetRingMesh(), GetAdditiveRingMaterial(),
                    beamTarget, Quaternion.identity, Vector3.one * 0.35f);
                runner.AddItem(impactRing, secondary, new VfxTrack
                {
                    Kind = VfxMotionKind.ExpandFade,
                    StartPos = beamTarget,
                    EndPos = beamTarget + Vector3.up * 0.08f,
                    StartScale = Vector3.one * 0.3f,
                    EndScale = Vector3.one * impactRingScale,
                    SpinY = 220f,
                    Delay01 = i * 0.07f + 0.05f,
                    DurationScale01 = 0.65f,
                    PeakAlpha = 0.88f
                });
            }
        }

        private static void BuildVortexPull(
            Transform parent,
            Vector3 centerPos,
            float range,
            Color primary,
            Color secondary,
            float dur,
            float overrideRadius = -1f)
        {
            float runDur = Mathf.Clamp(dur, 0.95f, 2.60f);
            float radius = overrideRadius > 0f ? overrideRadius : Mathf.Clamp(range * 0.72f, 2.2f, 9.5f);
            GameObject root = CreateRoot("PM_Vfx_VortexPull", parent, centerPos);
            var runner = root.AddComponent<PlanetaryMonsterVfxRunner>();
            runner.Initialize(runDur);

            MeshRenderer core = CreateMeshNode(
                root.transform, "Vortex_Core", GetSphereMesh(), GetAlphaMaterial(),
                Vector3.up * 0.35f, Quaternion.identity, Vector3.one * 0.8f);
            runner.AddItem(core, Color.Lerp(secondary, Color.black, 0.35f), new VfxTrack
            {
                Kind = VfxMotionKind.PulseHoldFade,
                StartPos = Vector3.up * 0.35f,
                EndPos = Vector3.up * 0.35f,
                StartScale = Vector3.one * 0.65f,
                EndScale = Vector3.one * 1.15f,
                SpinY = 240f,
                PeakAlpha = 0.68f,
                PulseFreq = 8.0f
            });

            MeshRenderer swirlOuter = CreateMeshNode(
                root.transform, "Vortex_SwirlOuter", GetRingMesh(), GetAdditiveRingMaterial(),
                Vector3.up * 0.03f, Quaternion.identity, Vector3.one * (radius * 2f));
            runner.AddItem(swirlOuter, primary, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * 0.03f,
                EndPos = Vector3.up * 0.12f,
                StartScale = Vector3.one * (radius * 2.0f),
                EndScale = Vector3.one * 0.45f,
                SpinY = 380f,
                PeakAlpha = 0.92f
            });

            MeshRenderer swirlInner = CreateMeshNode(
                root.transform, "Vortex_SwirlInner", GetRingMesh(), GetAdditiveRingMaterial(),
                Vector3.up * 0.12f, Quaternion.identity, Vector3.one * (radius * 1.5f));
            runner.AddItem(swirlInner, secondary, new VfxTrack
            {
                Kind = VfxMotionKind.ExpandFade,
                StartPos = Vector3.up * 0.12f,
                EndPos = Vector3.up * 0.35f,
                StartScale = Vector3.one * (radius * 1.65f),
                EndScale = Vector3.one * 0.3f,
                SpinY = -460f,
                Delay01 = 0.12f,
                DurationScale01 = 0.85f,
                PeakAlpha = 0.86f
            });

            const int motes = 14;
            for (int i = 0; i < motes; i++)
            {
                float ang = (i / (float)motes) * Mathf.PI * 2f;
                float delay01 = (i % 5) * 0.04f;
                MeshRenderer mote = CreateMeshNode(
                    root.transform, "Vortex_Shard_" + i, GetShardMesh(), GetAdditiveMaterial(),
                    Vector3.zero, Quaternion.identity, Vector3.one * 0.18f);
                runner.AddItem(mote, i % 2 == 0 ? primary : secondary, new VfxTrack
                {
                    Kind = VfxMotionKind.InwardSpiral,
                    OrbitRadius = radius * Random.Range(0.75f, 1.02f),
                    OrbitHeight = Random.Range(0.1f, 0.95f),
                    OrbitStartAngleRad = ang,
                    OrbitSpeedRad = 5.4f + (i % 3) * 0.9f,
                    StartScale = Vector3.one * 0.22f,
                    EndScale = Vector3.one * 0.04f,
                    Delay01 = delay01,
                    DurationScale01 = 1f - delay01,
                    PeakAlpha = 0.90f
                });
            }
        }

        private static GameObject CreateRoot(string name, Transform parent, Vector3 worldPos, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, worldPositionStays: true);
            go.transform.position = worldPos;
            if (rotation.HasValue)
                go.transform.rotation = rotation.Value;
            return go;
        }

        private static MeshRenderer CreateMeshNode(
            Transform parent,
            string name,
            Mesh mesh,
            Material material,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, worldPositionStays: false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = material;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return mr;
        }

        private static Shader FindValidUnlitShader(bool particlePreferred)
        {
            Shader s;
            if (particlePreferred)
            {
                s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!IsBrokenShader(s)) return s;
                s = Shader.Find("Universal Render Pipeline/Unlit");
                if (!IsBrokenShader(s)) return s;
            }
            else
            {
                s = Shader.Find("Universal Render Pipeline/Unlit");
                if (!IsBrokenShader(s)) return s;
                s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!IsBrokenShader(s)) return s;
            }

            s = Shader.Find("Universal Render Pipeline/Lit");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("Sprites/Default");
            if (!IsBrokenShader(s)) return s;
            return null;
        }

        private static Shader FindValidLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("Universal Render Pipeline/Unlit");
            if (!IsBrokenShader(s)) return s;
            s = Shader.Find("Sprites/Default");
            if (!IsBrokenShader(s)) return s;
            return null;
        }

        private static bool IsBrokenShader(Shader s)
        {
            return s == null
                || !s.isSupported
                || string.IsNullOrEmpty(s.name)
                || s.name == "Hidden/InternalErrorShader";
        }

        private static Material GetAdditiveMaterial()
        {
            if (_sharedAdditiveMat != null) return _sharedAdditiveMat;
            Shader s = FindValidUnlitShader(particlePreferred: true);
            _sharedAdditiveMat = BuildTransparentMaterial("PM_VFX_Additive", s, GetSoftGlowTexture(), additive: true);
            return _sharedAdditiveMat;
        }

        private static Material GetAdditiveRingMaterial()
        {
            if (_sharedAdditiveRingMat != null) return _sharedAdditiveRingMat;
            Shader s = FindValidUnlitShader(particlePreferred: true);
            _sharedAdditiveRingMat = BuildTransparentMaterial("PM_VFX_AdditiveRing", s, GetSoftRingTexture(), additive: true);
            return _sharedAdditiveRingMat;
        }

        private static Material GetAlphaMaterial()
        {
            if (_sharedAlphaMat != null) return _sharedAlphaMat;
            Shader s = FindValidUnlitShader(particlePreferred: false);
            _sharedAlphaMat = BuildTransparentMaterial("PM_VFX_Alpha", s, GetSoftGlowTexture(), additive: false);
            return _sharedAlphaMat;
        }

        private static Material GetLitCrystalMaterial()
        {
            if (_sharedLitCrystalMat != null) return _sharedLitCrystalMat;
            Shader s = FindValidLitShader();
            if (s == null) return null;
            var m = new Material(s)
            {
                name = "PM_VFX_LitCrystal",
                hideFlags = HideFlags.DontSave
            };
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, Color.white);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, Color.white);
            if (m.HasProperty(SurfaceId)) m.SetFloat(SurfaceId, 1f);
            if (m.HasProperty(BlendId)) m.SetFloat(BlendId, 0f);
            if (m.HasProperty(AlphaClipId)) m.SetFloat(AlphaClipId, 0f);
            if (m.HasProperty(ZWriteId)) m.SetFloat(ZWriteId, 0f);
            if (m.HasProperty(CullId)) m.SetInt(CullId, (int)CullMode.Off);
            if (m.HasProperty(SrcBlendId)) m.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);
            if (m.HasProperty(DstBlendId)) m.SetInt(DstBlendId, (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty(SrcBlendAlphaId)) m.SetInt(SrcBlendAlphaId, (int)BlendMode.One);
            if (m.HasProperty(DstBlendAlphaId)) m.SetInt(DstBlendAlphaId, (int)BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, 0.78f);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, 0.25f);
            if (m.HasProperty(EmissionColorId))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, Color.white * 0.75f);
            }
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_BLENDMODE_ADD");
            m.DisableKeyword("_BLENDMODE_MULTIPLY");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("SHADOWCASTER", false);
            m.renderQueue = (int)RenderQueue.Transparent + 5;
            _sharedLitCrystalMat = m;
            return _sharedLitCrystalMat;
        }

        private static Material BuildTransparentMaterial(string name, Shader shader, Texture2D tex, bool additive)
        {
            if (shader == null) return null;
            var m = new Material(shader)
            {
                name = name,
                hideFlags = HideFlags.DontSave
            };
            if (tex != null)
            {
                if (m.HasProperty(BaseMapId)) m.SetTexture(BaseMapId, tex);
                if (m.HasProperty(MainTexId)) m.SetTexture(MainTexId, tex);
            }
            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, Color.white);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, Color.white);
            if (m.HasProperty(SurfaceId)) m.SetFloat(SurfaceId, 1f);
            if (m.HasProperty(BlendId)) m.SetFloat(BlendId, additive ? 2f : 0f);
            if (m.HasProperty(AlphaClipId)) m.SetFloat(AlphaClipId, 0f);
            if (m.HasProperty(ZWriteId)) m.SetFloat(ZWriteId, 0f);
            if (m.HasProperty(CullId)) m.SetInt(CullId, (int)CullMode.Off);
            if (m.HasProperty(SrcBlendId)) m.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);
            if (m.HasProperty(DstBlendId))
                m.SetInt(DstBlendId, (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty(SrcBlendAlphaId)) m.SetInt(SrcBlendAlphaId, (int)BlendMode.One);
            if (m.HasProperty(DstBlendAlphaId))
                m.SetInt(DstBlendAlphaId, (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_BLENDMODE_ADD");
            m.DisableKeyword("_BLENDMODE_MULTIPLY");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("SHADOWCASTER", false);
            m.renderQueue = (int)RenderQueue.Transparent + (additive ? 10 : 0);
            return m;
        }

        private static Texture2D GetSoftGlowTexture()
        {
            if (_softGlowTex != null) return _softGlowTex;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "PM_VFX_SoftGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float a = Mathf.Clamp01(1f - d);
                    a = a * a * (3f - 2f * a);
                    byte ab = (byte)Mathf.RoundToInt(a * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _softGlowTex = tex;
            return _softGlowTex;
        }

        private static Texture2D GetSoftRingTexture()
        {
            if (_softRingTex != null) return _softRingTex;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "PM_VFX_SoftRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y / (float)(size - 1)) * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x / (float)(size - 1)) * 2f - 1f;
                    float d = Mathf.Sqrt(nx * nx + ny * ny);
                    float ring = Mathf.Exp(-Mathf.Pow((d - 0.78f) / 0.14f, 2f));
                    if (d >= 0.99f) ring = 0f;
                    byte ab = (byte)Mathf.RoundToInt(Mathf.Clamp01(ring) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _softRingTex = tex;
            return _softRingTex;
        }

        private static Mesh GetRingMesh()
        {
            if (_ringMesh != null) return _ringMesh;
            const int seg = 32;
            const float innerR = 0.34f;
            const float outerR = 0.50f;
            var verts = new Vector3[(seg + 1) * 2];
            var uvs = new Vector2[(seg + 1) * 2];
            var tris = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float u = i / (float)seg;
                float a = u * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                verts[i * 2] = new Vector3(ca * innerR, 0f, sa * innerR);
                verts[i * 2 + 1] = new Vector3(ca * outerR, 0f, sa * outerR);
                // Mapeia coordenadas UV radiais para casar com _softRingTex sem costura
                uvs[i * 2] = new Vector2(0.5f + ca * 0.31f, 0.5f + sa * 0.31f);
                uvs[i * 2 + 1] = new Vector2(0.5f + ca * 0.49f, 0.5f + sa * 0.49f);
            }
            for (int i = 0; i < seg; i++)
            {
                int v = i * 2;
                int t = i * 6;
                tris[t] = v;
                tris[t + 1] = v + 3;
                tris[t + 2] = v + 1;
                tris[t + 3] = v;
                tris[t + 4] = v + 2;
                tris[t + 5] = v + 3;
            }
            _ringMesh = FinalizeMesh("PM_VFX_RingMesh", verts, uvs, tris);
            return _ringMesh;
        }

        private static Mesh GetDiscMesh()
        {
            if (_discMesh != null) return _discMesh;
            const int seg = 28;
            const float radius = 0.5f;
            var verts = new Vector3[seg + 1];
            var uvs = new Vector2[seg + 1];
            var tris = new int[seg * 3];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < seg; i++)
            {
                float a = (i / (float)seg) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                verts[i + 1] = new Vector3(ca * radius, 0f, sa * radius);
                uvs[i + 1] = new Vector2(0.5f + ca * 0.5f, 0.5f + sa * 0.5f);
                int next = i + 2 <= seg ? i + 2 : 1;
                int t = i * 3;
                tris[t] = 0;
                tris[t + 1] = next;
                tris[t + 2] = i + 1;
            }
            _discMesh = FinalizeMesh("PM_VFX_DiscMesh", verts, uvs, tris);
            return _discMesh;
        }

        private static Mesh GetSphereMesh()
        {
            if (_sphereMesh != null) return _sphereMesh;
            const int rings = 12;
            const int slices = 18;
            var verts = new Vector3[(rings + 1) * (slices + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[rings * slices * 6];
            int vi = 0;
            for (int r = 0; r <= rings; r++)
            {
                float v = r / (float)rings;
                float phi = v * Mathf.PI;
                float sp = Mathf.Sin(phi);
                float cp = Mathf.Cos(phi);
                for (int s = 0; s <= slices; s++)
                {
                    float u = s / (float)slices;
                    float theta = u * Mathf.PI * 2f;
                    verts[vi] = new Vector3(sp * Mathf.Cos(theta) * 0.5f, cp * 0.5f, sp * Mathf.Sin(theta) * 0.5f);
                    uvs[vi] = new Vector2(0.5f, 0.5f);
                    vi++;
                }
            }
            int ti = 0;
            int stride = slices + 1;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < slices; s++)
                {
                    int a = r * stride + s;
                    int b = a + stride;
                    tris[ti++] = a;
                    tris[ti++] = a + 1;
                    tris[ti++] = b;
                    tris[ti++] = b;
                    tris[ti++] = a + 1;
                    tris[ti++] = b + 1;
                }
            }
            _sphereMesh = FinalizeMesh("PM_VFX_SphereMesh", verts, uvs, tris);
            return _sphereMesh;
        }

        private static Mesh GetConeMesh()
        {
            if (_coneMesh != null) return _coneMesh;
            const int seg = 20;
            var verts = new Vector3[seg + 1];
            var uvs = new Vector2[seg + 1];
            var tris = new int[seg * 3];
            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < seg; i++)
            {
                float a = (i / (float)seg) * Mathf.PI * 2f;
                verts[i + 1] = new Vector3(Mathf.Cos(a) * 0.5f, Mathf.Sin(a) * 0.5f, 1.0f);
                uvs[i + 1] = new Vector2(0.5f + Mathf.Cos(a) * 0.45f, 0.5f + Mathf.Sin(a) * 0.45f);
                int next = i + 2 <= seg ? i + 2 : 1;
                int t = i * 3;
                tris[t] = 0;
                tris[t + 1] = next;
                tris[t + 2] = i + 1;
            }
            _coneMesh = FinalizeMesh("PM_VFX_ConeMesh", verts, uvs, tris);
            return _coneMesh;
        }

        private static Mesh GetBeamMesh()
        {
            if (_beamMesh != null) return _beamMesh;
            const int seg = 10;
            var verts = new Vector3[(seg + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[seg * 6];
            for (int i = 0; i <= seg; i++)
            {
                float a = (i / (float)seg) * Mathf.PI * 2f;
                float cx = Mathf.Cos(a) * 0.5f;
                float sy = Mathf.Sin(a) * 0.5f;
                verts[i * 2] = new Vector3(cx, sy, 0f);
                verts[i * 2 + 1] = new Vector3(cx, sy, 1f);
                uvs[i * 2] = new Vector2(0.5f, 0.5f);
                uvs[i * 2 + 1] = new Vector2(0.5f, 0.5f);
            }
            for (int i = 0; i < seg; i++)
            {
                int v = i * 2;
                int t = i * 6;
                tris[t] = v;
                tris[t + 1] = v + 2;
                tris[t + 2] = v + 1;
                tris[t + 3] = v + 1;
                tris[t + 4] = v + 2;
                tris[t + 5] = v + 3;
            }
            _beamMesh = FinalizeMesh("PM_VFX_BeamMesh", verts, uvs, tris);
            return _beamMesh;
        }

        private static Mesh GetShardMesh()
        {
            if (_shardMesh != null) return _shardMesh;
            var verts = new Vector3[]
            {
                new Vector3(0f, 0.5f, 0f),
                new Vector3(0f, -0.5f, 0f),
                new Vector3(0.32f, 0f, 0f),
                new Vector3(0f, 0f, 0.32f),
                new Vector3(-0.32f, 0f, 0f),
                new Vector3(0f, 0f, -0.32f)
            };
            var uvs = new Vector2[verts.Length];
            for (int i = 0; i < uvs.Length; i++)
                uvs[i] = new Vector2(0.5f, 0.5f);
            var tris = new int[]
            {
                0, 3, 2,  0, 4, 3,  0, 5, 4,  0, 2, 5,
                1, 2, 3,  1, 3, 4,  1, 4, 5,  1, 5, 2
            };
            _shardMesh = FinalizeMesh("PM_VFX_ShardMesh", verts, uvs, tris);
            return _shardMesh;
        }

        private static Mesh FinalizeMesh(string name, Vector3[] verts, Vector2[] uvs, int[] tris)
        {
            var mesh = new Mesh
            {
                name = name,
                hideFlags = HideFlags.DontSave
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private enum VfxMotionKind
        {
            ExpandFade = 0,
            DriftFade = 1,
            PulseHoldFade = 2,
            ArcProjectile = 3,
            OrbitFade = 4,
            InwardSpiral = 5
        }

        private struct VfxTrack
        {
            public VfxMotionKind Kind;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public Vector3 StartScale;
            public Vector3 EndScale;
            public float ArcHeight;
            public float OrbitRadius;
            public float OrbitHeight;
            public float OrbitStartAngleRad;
            public float OrbitSpeedRad;
            public float SpinX;
            public float SpinY;
            public float SpinZ;
            public float Delay01;
            public float DurationScale01;
            public float PeakAlpha;
            public float PulseFreq;
        }

        private sealed class PlanetaryMonsterVfxRunner : MonoBehaviour
        {
            private struct TrackedItem
            {
                public MeshRenderer Renderer;
                public Transform Transform;
                public Color BaseColor;
                public VfxTrack Track;
            }

            private readonly List<TrackedItem> _items = new List<TrackedItem>(16);
            private MaterialPropertyBlock _mpb;
            private float _duration = 1f;
            private float _elapsed;
            private Transform _followTarget;
            private Vector3 _followOffset;
            private bool _destroyWhenTargetLost;

            public void Initialize(
                float durationSec,
                Transform followTarget = null,
                Vector3 followOffset = default,
                bool destroyWhenTargetLost = false)
            {
                _duration = Mathf.Max(0.10f, durationSec);
                _elapsed = 0f;
                _followTarget = followTarget;
                _followOffset = followOffset;
                _destroyWhenTargetLost = destroyWhenTargetLost;
                _mpb = new MaterialPropertyBlock();
            }

            public void AddItem(MeshRenderer renderer, Color color, VfxTrack track)
            {
                if (renderer == null) return;
                track.Delay01 = Mathf.Clamp(track.Delay01, 0f, 0.90f);
                float maxDur = Mathf.Max(0.05f, 1f - track.Delay01);
                if (track.DurationScale01 <= 0.01f)
                    track.DurationScale01 = maxDur;
                else
                    track.DurationScale01 = Mathf.Clamp(track.DurationScale01, 0.05f, maxDur);
                if (track.PeakAlpha <= 0f)
                    track.PeakAlpha = 1f;

                _items.Add(new TrackedItem
                {
                    Renderer = renderer,
                    Transform = renderer.transform,
                    BaseColor = color,
                    Track = track
                });
                ApplyItem(_items[_items.Count - 1], 0f, 0f);
            }

            private void Update()
            {
                if (_destroyWhenTargetLost && (_followTarget == null || !_followTarget.gameObject.activeInHierarchy))
                {
                    Destroy(gameObject);
                    return;
                }

                float dt = Time.deltaTime;
                _elapsed += dt;
                float global01 = Mathf.Clamp01(_elapsed / _duration);

                for (int i = 0; i < _items.Count; i++)
                    ApplyItem(_items[i], global01, dt);

                if (_elapsed >= _duration)
                    Destroy(gameObject);
            }

            private void LateUpdate()
            {
                if (_followTarget != null)
                    transform.position = _followTarget.position + _followOffset;
            }

            private void ApplyItem(TrackedItem item, float global01, float dt)
            {
                if (item.Renderer == null || item.Transform == null) return;

                VfxTrack tr = item.Track;
                float local01 = (global01 - tr.Delay01) / Mathf.Max(0.05f, tr.DurationScale01);
                if (local01 < 0f || local01 > 1f)
                {
                    item.Renderer.enabled = false;
                    return;
                }

                item.Renderer.enabled = true;
                float easeOut = 1f - (1f - local01) * (1f - local01);
                float alpha;

                switch (tr.Kind)
                {
                    case VfxMotionKind.ExpandFade:
                        item.Transform.localPosition = Vector3.Lerp(tr.StartPos, tr.EndPos, easeOut);
                        item.Transform.localScale = Vector3.Lerp(tr.StartScale, tr.EndScale, easeOut);
                        alpha = (1f - local01) * tr.PeakAlpha;
                        break;

                    case VfxMotionKind.DriftFade:
                        item.Transform.localPosition = Vector3.Lerp(tr.StartPos, tr.EndPos, easeOut);
                        item.Transform.localScale = Vector3.Lerp(tr.StartScale, tr.EndScale, local01);
                        alpha = Mathf.Sin(Mathf.Clamp01(local01) * Mathf.PI) * tr.PeakAlpha;
                        break;

                    case VfxMotionKind.PulseHoldFade:
                    {
                        float env = Mathf.Min(1f, local01 * 6f) * Mathf.Min(1f, (1f - local01) * 4f);
                        float pulse = 0.72f + 0.28f * Mathf.Sin(_elapsed * Mathf.Max(1f, tr.PulseFreq));
                        item.Transform.localPosition = Vector3.Lerp(tr.StartPos, tr.EndPos, local01);
                        item.Transform.localScale = Vector3.Lerp(tr.StartScale, tr.EndScale, 0.5f + 0.5f * Mathf.Sin(_elapsed * Mathf.Max(1f, tr.PulseFreq * 0.75f)));
                        alpha = env * pulse * tr.PeakAlpha;
                        break;
                    }

                    case VfxMotionKind.ArcProjectile:
                    {
                        Vector3 p = Vector3.Lerp(tr.StartPos, tr.EndPos, local01);
                        p.y += Mathf.Sin(local01 * Mathf.PI) * tr.ArcHeight;
                        item.Transform.localPosition = p;
                        item.Transform.localScale = Vector3.Lerp(tr.StartScale, tr.EndScale, local01);
                        alpha = tr.PeakAlpha * (1f - Mathf.Pow(local01, 4f));
                        break;
                    }

                    case VfxMotionKind.OrbitFade:
                    {
                        float ang = tr.OrbitStartAngleRad + _elapsed * tr.OrbitSpeedRad;
                        item.Transform.localPosition = new Vector3(
                            Mathf.Cos(ang) * tr.OrbitRadius,
                            tr.OrbitHeight + Mathf.Sin(_elapsed * 3.5f + tr.OrbitStartAngleRad) * 0.14f,
                            Mathf.Sin(ang) * tr.OrbitRadius);
                        item.Transform.localScale = Vector3.Lerp(tr.StartScale, tr.EndScale, local01);
                        float env = Mathf.Min(1f, local01 * 6f) * Mathf.Min(1f, (1f - local01) * 4f);
                        alpha = env * tr.PeakAlpha;
                        break;
                    }

                    case VfxMotionKind.InwardSpiral:
                    {
                        float ang = tr.OrbitStartAngleRad + _elapsed * tr.OrbitSpeedRad;
                        float rad = tr.OrbitRadius * (1f - easeOut * 0.90f);
                        item.Transform.localPosition = new Vector3(
                            Mathf.Cos(ang) * rad,
                            tr.OrbitHeight * (1f - local01 * 0.55f),
                            Mathf.Sin(ang) * rad);
                        item.Transform.localScale = Vector3.Lerp(tr.StartScale, tr.EndScale, local01);
                        alpha = Mathf.Sin(local01 * Mathf.PI) * tr.PeakAlpha;
                        break;
                    }

                    default:
                        alpha = (1f - local01) * tr.PeakAlpha;
                        break;
                }

                if (dt > 0f && (Mathf.Abs(tr.SpinX) > 0.01f || Mathf.Abs(tr.SpinY) > 0.01f || Mathf.Abs(tr.SpinZ) > 0.01f))
                    item.Transform.Rotate(tr.SpinX * dt, tr.SpinY * dt, tr.SpinZ * dt, Space.Self);

                float clampedAlpha = Mathf.Clamp01(alpha);
                Color c = item.BaseColor;
                c.a = clampedAlpha;
                Color emissive = new Color(
                    item.BaseColor.r * clampedAlpha * 1.15f,
                    item.BaseColor.g * clampedAlpha * 1.15f,
                    item.BaseColor.b * clampedAlpha * 1.15f,
                    clampedAlpha);
                item.Renderer.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(ColorId, c);
                _mpb.SetColor(EmissionColorId, emissive);
                item.Renderer.SetPropertyBlock(_mpb);
            }
        }
    }
}
