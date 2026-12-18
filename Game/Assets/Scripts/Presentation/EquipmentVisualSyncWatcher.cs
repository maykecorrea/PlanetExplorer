using System;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Mantém o modelo 3D do líder igual ao equipamento REAL. Antes, o visual só era refeito quando a ficha avisava
    /// (<c>SplitCharacterModalPanel.OnUnitEquipmentChanged</c>): se o item sumia por outro caminho — principalmente o rewind da morte,
    /// que restaura o save do checkpoint e remove o que foi pego/equipado depois dele — a espada continuava na mão.
    /// O watcher compara <see cref="EquipmentLoadoutSignature"/> (barato, 4×/s) e chama o re-sync da cena quando muda; também
    /// reage na hora ao evento do Core (<see cref="EquipmentManager.EquipmentChanged"/>) e à morte do jogador.
    /// </summary>
    public sealed class EquipmentVisualSyncWatcher : MonoBehaviour
    {
        public const float PollSeconds = 0.25f;

        private Func<CombatUnitState> _resolveLeader;
        private Action<CombatUnitState> _resync;
        private string _shownSignature;
        private string _shownBodyPresetId;
        private CombatUnitState _shownUnit;
        private bool _baselined;
        private bool _dirty;
        private float _nextPoll;

        /// <summary>Anexa (uma vez por host) o watcher: <paramref name="resolveLeader"/> devolve o líder atual e <paramref name="resync"/> refaz o 3D.</summary>
        public static EquipmentVisualSyncWatcher Attach(GameObject host, Func<CombatUnitState> resolveLeader, Action<CombatUnitState> resync)
        {
            if (host == null) return null;
            var w = host.GetComponent<EquipmentVisualSyncWatcher>();
            if (w == null) w = host.AddComponent<EquipmentVisualSyncWatcher>();
            w._resolveLeader = resolveLeader;
            w._resync = resync;
            return w;
        }

        /// <summary>A cena acabou de refazer o visual por conta própria: registra a assinatura para não repetir.</summary>
        public void MarkSynced(CombatUnitState unit)
        {
            _shownUnit = unit;
            _shownSignature = EquipmentLoadoutSignature.Compute(unit);
            _shownBodyPresetId = unit?.BodyPresetId ?? "";
            _baselined = true;
            _dirty = false;
        }

        public void RequestResync() => _dirty = true;

        private void OnEnable()
        {
            EquipmentManager.EquipmentChanged += OnCoreEquipmentChanged;
            GameSession.AnyPlayerRewoundFromDeath += OnPlayerRewound;
        }

        private void OnDisable()
        {
            EquipmentManager.EquipmentChanged -= OnCoreEquipmentChanged;
            GameSession.AnyPlayerRewoundFromDeath -= OnPlayerRewound;
        }

        private void OnCoreEquipmentChanged(CombatUnitState unit, EquipmentSlot slot) => _dirty = true;
        private void OnPlayerRewound(GameSession session, DeathRewindReport report) => _dirty = true;

        private void Update()
        {
            if (_resolveLeader == null || _resync == null) return;
            if (!_dirty && Time.unscaledTime < _nextPoll) return;
            _nextPoll = Time.unscaledTime + PollSeconds;

            var leader = _resolveLeader();
            if (leader == null) return;
            if (!_baselined) { MarkSynced(leader); return; } // a cena já montou o visual no spawn

            _dirty = false;
            string currentBodyPreset = leader.BodyPresetId ?? "";
            bool bodyChanged = !string.Equals(_shownBodyPresetId, currentBodyPreset, StringComparison.OrdinalIgnoreCase);

            // Rewind/load troca as instâncias do esquadrão: instância nova com o MESMO loadout e MESMO corpo não precisa re-montar o modelo.
            if (!bodyChanged && !EquipmentLoadoutSignature.NeedsVisualResync(_shownSignature, leader))
            {
                _shownUnit = leader;
                return;
            }
            MarkSynced(leader);
            _resync(leader);
        }
    }
}
