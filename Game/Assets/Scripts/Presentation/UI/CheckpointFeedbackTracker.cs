using System.Collections.Generic;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Lembra quais discos de checkpoint já deram o aviso (banner + som) nesta partida, para o aviso tocar só na 1ª ativação de cada um.
    /// Presa a um "dono" (a GameSession): partida nova = lista nova. Pura e testável.
    /// </summary>
    public sealed class CheckpointFeedbackTracker
    {
        private readonly HashSet<string> _shown = new HashSet<string>();
        private object _owner;

        public int Count => _shown.Count;

        /// <summary>Verdadeiro só na 1ª vez que (dono, id) aparece.</summary>
        public bool TryMarkFirst(object owner, string checkpointId)
        {
            if (string.IsNullOrEmpty(checkpointId)) return false;
            if (!ReferenceEquals(_owner, owner))
            {
                _owner = owner;
                _shown.Clear();
            }
            return _shown.Add(checkpointId);
        }

        public void Reset()
        {
            _owner = null;
            _shown.Clear();
        }
    }
}
