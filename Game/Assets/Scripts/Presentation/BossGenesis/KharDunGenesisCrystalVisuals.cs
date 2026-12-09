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
        private float _bodyScale = 1f;

        private float _telegraph01, _phase01, _core01, _dead01, _time;

        public Vector3 CoreWorldPos => _spine != null
            ? _spine.position + Vector3.up * (0.65f * _bodyScale)
            : transform.position + Vector3.up * 2.2f;

        public Vector3 ClawWorldPos(int i) =>
            (i >= 0 && i < 2 && _clawBone[i] != null) ? _clawBone[i].position : transform.position;

        public bool HasClaw(int i) => i >= 0 && i < 2 && _clawBone[i] != null;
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
