using System;
using UnityEngine;

namespace PlanetDiscover.Presentation.Audio
{
    /// <summary>
    /// Barramento de eventos de som para pontos que não têm evento público (UI, save, baú, toast).
    /// Cada ponto de origem chama UMA linha (Raise*); quem toca é o SfxEventRouter. Sem ouvinte = não faz nada.
    /// </summary>
    public static class SfxBus
    {
        /// <summary>(nome do painel, true = abriu / false = fechou).</summary>
        public static event Action<string, bool> PanelChanged;
        /// <summary>Texto do toast/aviso do HUD.</summary>
        public static event Action<string> Toast;
        /// <summary>Save manual (F5 / SALVAR AQUI): true = gravou.</summary>
        public static event Action<bool> Saved;
        /// <summary>Baú aberto: (posição, super baú).</summary>
        public static event Action<Vector3, bool> ChestOpened;
        /// <summary>Banner de checkpoint apareceu (ativação do disco, save no disco, nave-mãe): texto do banner.</summary>
        public static event Action<string> CheckpointBanner;

        public static void RaisePanel(string panelName, bool open)
        {
            try { PanelChanged?.Invoke(panelName ?? string.Empty, open); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseToast(string message)
        {
            try { Toast?.Invoke(message ?? string.Empty); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseSaved(bool ok)
        {
            try { Saved?.Invoke(ok); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseCheckpointBanner(string text)
        {
            try { CheckpointBanner?.Invoke(text ?? string.Empty); }
            catch (Exception ex) { Debug.LogException(ex); }
        }

        public static void RaiseChestOpened(Vector3 position, bool super)
        {
            try { ChestOpened?.Invoke(position, super); }
            catch (Exception ex) { Debug.LogException(ex); }
        }
    }
}
