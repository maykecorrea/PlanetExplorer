using System;
using System.Collections.Generic;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Qualidade dos VFX conforme o modo leve (PerformanceProfile): contagem de partículas, luzes e camadas extras.
    /// ForceLowSpec existe para os testes EditMode (o PerformanceProfile nunca liga o modo leve fora do Play).
    /// </summary>
    public static class VfxQuality
    {
        public const float LowSpecCountScale = 0.45f;
        public static bool? ForceLowSpec;

        public static bool LowSpec => ForceLowSpec ?? PerformanceProfile.IsReducedQuality;

        /// <summary>Contagem escalada (mínimo 1 quando a original é ≥ 1).</summary>
        public static int Count(int n) => n <= 0 ? 0 : (LowSpec ? Mathf.Max(1, Mathf.RoundToInt(n * LowSpecCountScale)) : n);
        public static float Rate(float r) => LowSpec ? r * LowSpecCountScale : r;

        /// <summary>Teto de luzes pontuais curtas dos VFX vivas ao mesmo tempo.</summary>
        public static int MaxTransientLights => LowSpec ? 1 : 3;

        /// <summary>Camadas só de acabamento (luz de carga, resíduo, marca no chão) ficam fora no modo leve.</summary>
        public static bool ExtraLayers => !LowSpec;

        /// <summary>Teto de fumaças residuais vivas ao mesmo tempo (a mais antiga é reciclada). Modo leve = 0 (desligada).</summary>
        public const int ResidueSmokeMaxNormal = 6;
        public static int MaxResidueSmoke => LowSpec ? 0 : ResidueSmokeMaxNormal;

        /// <summary>Luz do feixe canalizado: só fora do modo leve (e ainda dentro do teto de luzes transitórias).</summary>
        public static bool ChannelBeamLight => !LowSpec;
    }

    /// <summary>
    /// Pool de VFX por chave: o combate reaproveita GameObjects (SetActive) em vez de Instantiate/Destroy.
    /// Quem pega: <see cref="Acquire"/> (cria pela fábrica só se a pilha estiver vazia). Quem devolve:
    /// <see cref="PooledVfx"/> sozinho, quando as partículas acabam, ou <see cref="Release"/>.
    /// </summary>
    public static class VfxPool
    {
        public const int MaxFreePerKey = 48;

        private static readonly Dictionary<string, Stack<PooledVfx>> _free = new Dictionary<string, Stack<PooledVfx>>();
        private static Transform _root;

        /// <summary>Objetos criados pela fábrica (só cresce no aquecimento).</summary>
        public static int Created { get; private set; }
        /// <summary>Vezes que um objeto do pool foi reaproveitado.</summary>
        public static int Reused { get; private set; }
        /// <summary>Objetos ativos (pegos e ainda não devolvidos).</summary>
        public static int Active { get; private set; }

        public static int FreeCount(string key) => _free.TryGetValue(key, out var s) ? s.Count : 0;

        private static Transform Root
        {
            get
            {
                if (_root == null)
                {
                    var go = new GameObject("_PlanetDiscover_VfxPool");
                    if (Application.isPlaying) UnityEngine.Object.DontDestroyOnLoad(go);
                    _root = go.transform;
                }
                return _root;
            }
        }

        /// <summary>Pega um objeto ativo da chave. A fábrica monta o objeto na primeira vez (sem configurar cor/tamanho:
        /// quem pega reconfigura sempre).</summary>
        public static PooledVfx Acquire(string key, Func<GameObject> factory)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("key");
            PooledVfx p = null;
            if (_free.TryGetValue(key, out var stack))
            {
                while (stack.Count > 0 && p == null) p = stack.Pop();
            }
            if (p != null)
            {
                Reused++;
            }
            else
            {
                var go = factory != null ? factory() : new GameObject(key);
                p = go.GetComponent<PooledVfx>() ?? go.AddComponent<PooledVfx>();
                p.Key = key;
                Created++;
            }
            p.InPool = false;
            p.transform.SetParent(null, false);
            p.gameObject.SetActive(true);
            p.ResetLifetime();
            Active++;
            return p;
        }

        /// <summary>Devolve ao pool (desativa). Acima do teto da chave, destrói.</summary>
        public static void Release(PooledVfx p)
        {
            if (p == null || p.InPool) return;
            p.InPool = true;
            Active = Mathf.Max(0, Active - 1);
            var cb = p.OnReleased;
            p.OnReleased = null; // cada uso registra o seu
            cb?.Invoke();
            if (!_free.TryGetValue(p.Key, out var stack)) { stack = new Stack<PooledVfx>(); _free[p.Key] = stack; }
            if (stack.Count >= MaxFreePerKey)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(p.gameObject); else UnityEngine.Object.DestroyImmediate(p.gameObject);
                return;
            }
            p.gameObject.SetActive(false);
            p.transform.SetParent(Root, false);
            stack.Push(p);
        }

        /// <summary>Aquece a chave com n objetos livres (fora do combate: carregamento da cena).</summary>
        /// <summary>Objeto ativo destruído por fora (troca de cena): corrige o contador.</summary>
        internal static void NotifyDestroyedWhileActive() { Active = Mathf.Max(0, Active - 1); }

        public static void Prewarm(string key, int n, Func<GameObject> factory)
        {
            var tmp = new List<PooledVfx>(n);
            for (int i = FreeCount(key); i < n; i++) tmp.Add(Acquire(key, factory));
            for (int i = 0; i < tmp.Count; i++) Release(tmp[i]);
        }

        /// <summary>Esvazia o pool (troca de cena / testes).</summary>
        public static void Clear()
        {
            foreach (var kv in _free)
                foreach (var p in kv.Value)
                    if (p != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(p.gameObject); else UnityEngine.Object.DestroyImmediate(p.gameObject); }
            _free.Clear();
            Created = 0; Reused = 0; Active = 0;
            if (_root != null) { if (Application.isPlaying) UnityEngine.Object.Destroy(_root.gameObject); else UnityEngine.Object.DestroyImmediate(_root.gameObject); }
            _root = null;
        }
    }

    /// <summary>
    /// Objeto de VFX do pool. Devolve-se quando: (1) o ParticleSystem principal para (stopAction = Callback),
    /// (2) o prazo de <see cref="ReleaseAfter"/> vence, ou (3) o prazo de segurança (vida máxima) vence.
    /// </summary>
    public sealed class PooledVfx : MonoBehaviour
    {
        public string Key;
        public bool InPool;
        /// <summary>Chamado ao devolver (limpa rastros, luzes, estado do dono).</summary>
        public Action OnReleased;

        private float _age;
        private float _releaseAt = -1f;
        private float _safetyAt = 8f;

        public void ResetLifetime() { _age = 0f; _releaseAt = -1f; _safetyAt = 8f; }

        /// <summary>Devolve ao pool depois de <paramref name="seconds"/> (tempo de jogo).</summary>
        public void ReleaseAfter(float seconds) => _releaseAt = _age + Mathf.Max(0f, seconds);

        /// <summary>Prazo máximo de vida (nada fica pendurado se o sistema não parar).</summary>
        public void SetSafetyLifetime(float seconds) => _safetyAt = _age + Mathf.Max(0.1f, seconds);

        /// <summary>Avança o relógio (Update; os testes chamam direto).</summary>
        public void Tick(float dt)
        {
            if (InPool) return;
            _age += dt;
            if ((_releaseAt >= 0f && _age >= _releaseAt) || _age >= _safetyAt) VfxPool.Release(this);
        }

        private void Update() => Tick(Time.deltaTime);

        private void OnDestroy() { if (!InPool) VfxPool.NotifyDestroyedWhileActive(); }

        // stopAction = Callback no ParticleSystem deste GameObject
        private void OnParticleSystemStopped()
        {
            if (!InPool && _releaseAt < 0f) VfxPool.Release(this);
        }
    }
}
