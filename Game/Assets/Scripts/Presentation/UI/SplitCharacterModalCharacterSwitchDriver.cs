using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Driver leve e persistente que garante a atualização periódica do aviso de troca de personagem
    /// e do atalho de tecla Tab na ficha (<see cref="SplitCharacterModalPanel"/>), sem exigir alterações em cenas ou prefabs.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class SplitCharacterModalCharacterSwitchDriver : MonoBehaviour
    {
        /// <summary>Nome do objeto persistente criado automaticamente em runtime.</summary>
        public const string ObjectName = "SplitCharacterModalCharacterSwitchDriver";
        private static SplitCharacterModalCharacterSwitchDriver _instance;

        private SplitCharacterModalPanel _cachedModal;
        private float _nextFindTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsureBootstrapped()
        {
            if (_instance != null) return;
            var existing = FindFirstObjectByType<SplitCharacterModalCharacterSwitchDriver>(FindObjectsInactive.Include);
            if (existing != null)
            {
                _instance = existing;
                return;
            }
            var go = new GameObject(ObjectName);
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SplitCharacterModalCharacterSwitchDriver>();
        }

        private void Awake()
        {
            if (_instance != null && !ReferenceEquals(_instance, this))
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        private void OnDestroy()
        {
            if (ReferenceEquals(_instance, this))
                _instance = null;
        }

        private void Update()
        {
            if (_cachedModal == null && Time.unscaledTime >= _nextFindTime)
            {
                _cachedModal = FindFirstObjectByType<SplitCharacterModalPanel>(FindObjectsInactive.Include);
                _nextFindTime = Time.unscaledTime + 0.5f;
            }
            _cachedModal?.TickCharacterSwitchBannerAndTabKey();
        }
    }
}
