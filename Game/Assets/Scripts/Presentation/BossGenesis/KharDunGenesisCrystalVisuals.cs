using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Ponte visual limpa do 1º Boss (Colosso Caranguejo Cósmico das Espadas):
    /// preserva 100% do modelo original AAA (carapaça obsidiana, espadas cravadas e pinças cósmicas ametista)
    /// SEM acoplar cristais verdes procedurais, placas soltas, raízes no casco ou pinças falsas sobre a malha.
    ///
    /// Mantém a API pública usada por <see cref="KharDunWorldCombatController"/> (posições reais das pinças
    /// e do núcleo para zonas de acerto, e intensidade de brilho/telegraph natural encaminhada para a
    /// iluminação cósmica AAA de <see cref="KharDunCrabBossController"/>).
    /// </summary>
    public sealed class KharDunGenesisCrystalVisuals : MonoBehaviour
    {
        private CrabBossCombatBrain _brain;
        private Transform _spine;
        private readonly Transform[] _clawBone = new Transform[2];
        private readonly GameObject[] _weakPointFx = new GameObject[2];
        private readonly Light[] _weakPointLight = new Light[2];
        private readonly Transform[] _weakPointRing = new Transform[2];
        private readonly ParticleSystem[] _weakPointMotes = new ParticleSystem[2];
        private float _bodyScale = 1f;

        private float _telegraph01, _phase01, _core01, _dead01, _time;

        public Vector3 CoreWorldPos => _spine != null
            ? _spine.position + Vector3.up * (0.65f * _bodyScale)
            : transform.position + Vector3.up * 2.2f;

        public Vector3 ClawWorldPos(int i) =>
            (i >= 0 && i < 2 && _clawBone[i] != null) ? _clawBone[i].position : transform.position;

        public bool HasClaw(int i) => i >= 0 && i < 2 && _clawBone[i] != null;
        public bool IsWeakPointVisualActive(int i) => i >= 0 && i < 2 && _weakPointFx[i] != null && _weakPointFx[i].activeSelf;
        public float BodyScale => _bodyScale;

        /// <summary>Sinal 0..1 de telegraph / ataque pesado para pulsar a emissão natural do Boss.</summary>
        public float NaturalTelegraph01 => _telegraph01;
        /// <summary>Sinal 0..1 de escalada de fase (fases 2 e 3) para intensificar o brilho ametista natural.</summary>
        public float NaturalPhase01 => _phase01;
        /// <summary>Sinal 0..1 de núcleo exposto / janela crítica para o brilho estelar da carapaça.</summary>
        public float NaturalCore01 => _core01;

        public static KharDunGenesisCrystalVisuals Attach(KharDunCrabBossController ctrl)
        {
            if (ctrl == null) return null;
            var v = ctrl.GetComponent<KharDunGenesisCrystalVisuals>() ?? ctrl.gameObject.AddComponent<KharDunGenesisCrystalVisuals>();
            v.Init(ctrl.Brain);
            return v;
        }

        public void Init(CrabBossCombatBrain brain)
        {
            _brain = brain;
            RemoveLegacyCrystalAttachments();

            _spine = FindBone("Spine2") ?? FindBone("Spine1") ?? FindBone("Spine") ?? transform;
            _clawBone[0] = FindBone("LeftFrontFoot") ?? FindBone("LeftForeArm");
            _clawBone[1] = FindBone("RightFrontFoot") ?? FindBone("RightForeArm");

            // Escala aproximada relativa à altura de referência (~4.0m–5.8m) sem depender de bounds poluídos por clips.
            _bodyScale = Mathf.Clamp(transform.lossyScale.y / 3.8f, 0.45f, 1.5f);
            EnsureWeakPointIndicators();
            UpdateWeakPointIndicators(0f);
        }

        private void RemoveLegacyCrystalAttachments()
        {
            // Remove qualquer resto de cristais verdes / placas / pinças falsas se existirem na hierarquia.
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == null || t == transform) continue;
                string n = t.name;
                if (n == "GenesisCrystal" || n == "GenesisShellCracks" ||
                    n == "GenesisClawFx_L" || n == "GenesisClawFx_R" ||
                    n.StartsWith("ShellPlate_") || n == "CrystalOuterCluster" || n == "CrystalInnerLayer")
                {
                    if (Application.isPlaying) Destroy(t.gameObject);
                    else DestroyImmediate(t.gameObject);
                }
            }
        }

        private void EnsureWeakPointIndicators()
        {
            for (int i = 0; i < 2; i++)
            {
                if (_clawBone[i] == null || _weakPointFx[i] != null) continue;
                string side = i == 0 ? "L" : "R";
                var existing = _clawBone[i].Find("GenesisWeakPointFx_" + side);
                if (existing != null)
                {
                    _weakPointFx[i] = existing.gameObject;
                    _weakPointLight[i] = existing.GetComponentInChildren<Light>(true);
                    _weakPointRing[i] = existing.Find("EmeraldHaloRing");
                    _weakPointMotes[i] = existing.GetComponentInChildren<ParticleSystem>(true);
                    continue;
                }

                // Raiz fora de escala poluída do osso para manter tamanho real legível (~1.15m de aro).
                var root = new GameObject("GenesisWeakPointFx_" + side);
                root.transform.SetParent(_clawBone[i], false);
                float invS = 1f / Mathf.Max(0.05f, _clawBone[i].lossyScale.x);
                root.transform.localPosition = Vector3.zero;
                root.transform.localScale = Vector3.one * invS;

                var lightGo = new GameObject("EmeraldWeakPointLight");
                lightGo.transform.SetParent(root.transform, false);
                var light = lightGo.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = GenesisVfxKit.Emerald;
                light.range = 6.2f;
                light.intensity = 6.0f;
                light.shadows = LightShadows.None;

                // Aro duplo esmeralda fino (legível em qualquer ângulo de câmera, sem poluir a silhueta AAA do Boss).
                var haloGo = new GameObject("EmeraldHaloRing");
                haloGo.transform.SetParent(root.transform, false);
                var lr = haloGo.AddComponent<LineRenderer>();
                lr.useWorldSpace = false;
                lr.loop = true;
                lr.positionCount = 32;
                lr.widthMultiplier = 0.085f;
                lr.sharedMaterial = GenesisVfxKit.GlowMaterial();
                lr.startColor = lr.endColor = GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 2.2f);
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                const float r = 0.92f;
                for (int k = 0; k < 32; k++)
                {
                    float a = (k / 32f) * Mathf.PI * 2f;
                    lr.SetPosition(k, new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f));
                }

                var motes = GenesisVfxKit.Motes(
                    root.transform,
                    "EmeraldWeakPointMotes",
                    GenesisVfxKit.Hdr(GenesisVfxKit.Emerald, 2.8f),
                    18f, 0.11f, 0.9f, 0.95f, 0.55f, 36);

                root.SetActive(false);
                _weakPointFx[i] = root;
                _weakPointLight[i] = light;
                _weakPointRing[i] = haloGo.transform;
                _weakPointMotes[i] = motes;
            }
        }

        private void UpdateWeakPointIndicators(float dt)
        {
            var g = _brain != null ? _brain.Genesis : null;
            bool dead = _brain == null || _brain.IsDead;
            bool vanished = _brain != null && _brain.IsVanishedInSpecial;
            float pulse = 0.85f + 0.30f * Mathf.Sin(_time * 8.5f);
            Camera cam = Camera.main;

            for (int i = 0; i < 2; i++)
            {
                var fx = _weakPointFx[i];
                if (fx == null) continue;
                bool show = g != null && CrabBossCombatFixRules.ShouldDisplayWeakPointEmerald(g.Claws[i].IsWeakPoint, dead, vanished);
                if (fx.activeSelf != show) fx.SetActive(show);
                if (!show) continue;

                float invS = 1f / Mathf.Max(0.05f, _clawBone[i] != null ? _clawBone[i].lossyScale.x : 1f);
                fx.transform.localScale = Vector3.one * (invS * (0.94f + 0.10f * Mathf.Sin(_time * 7f)));
                if (_weakPointLight[i] != null) _weakPointLight[i].intensity = 5.5f * pulse;
                if (_weakPointRing[i] != null)
                {
                    if (cam != null) _weakPointRing[i].rotation = cam.transform.rotation * Quaternion.Euler(0f, 0f, _time * 120f * (i == 0 ? 1f : -1f));
                    else _weakPointRing[i].Rotate(0f, 0f, dt * 120f * (i == 0 ? 1f : -1f));
                }
                if (_weakPointMotes[i] != null)
                {
                    var em = _weakPointMotes[i].emission;
                    em.rateOverTime = 18f * pulse;
                }
            }
        }

        private Transform FindBone(string n)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
                if (t.name == n) return t;
            return null;
        }

        private void LateUpdate()
        {
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            if (_brain == null) return;
            _time += dt;
            var g = _brain.Genesis;
            bool dead = _brain.IsDead;

            _telegraph01 = Approach(_telegraph01, g != null && g.IsTelegraphing && !dead ? 1f : 0f, dt * 6f);
            _phase01 = Approach(_phase01, g != null && (g.IsInnerTreeLit || g.IsShellHardened) && !dead ? 1f : 0f, dt * 1.5f);
            _core01 = Approach(_core01, g != null && g.IsCoreExposed && !dead ? 1f : 0f, dt * 2.0f);
            _dead01 = Approach(_dead01, dead ? 1f : 0f, dt * 1.2f);
            UpdateWeakPointIndicators(dt);
        }

        private static float Approach(float cur, float target, float step) =>
            Mathf.MoveTowards(cur, target, Mathf.Max(0f, step));

        /// <summary>Compatibilidade com harnesses/capturas: atualiza os sinais naturais imediatamente.</summary>
        public void ForceSettle(float seconds = 2f)
        {
            for (float t = 0f; t < seconds; t += 0.05f) Tick(0.05f);
        }
    }
}
