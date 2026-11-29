using System;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Recebe o AnimationEvent "Impact" do clipe attack (0,45 s) no GameObject do Animator do caranguejo rigado.
    /// Sem este receptor a Unity reclama "AnimationEvent has no receiver". O dano continua cronometrado pelo
    /// combate (EnemyImpactSeconds); o evento serve para quem quiser sincronizar SFX/VFX com o clipe.
    /// </summary>
    public sealed class KharDunCrabAnimEventReceiver : MonoBehaviour
    {
        public event Action ImpactReceived;
        public int ImpactCount { get; private set; }

        public void Impact()
        {
            ImpactCount++;
            ImpactReceived?.Invoke();
        }
    }
}
