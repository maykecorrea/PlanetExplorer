using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Garante UM EventSystem com InputSystemUIInputModule na cena. Sem EventSystem, nenhum botão uGUI recebe clique
    /// (o Canvas/GraphicRaycaster sozinhos não bastam); só teclas lidas direto do teclado (ESC) continuam funcionando.
    /// As cenas Scene_KharDun_* e PlanetDiscover.unity não trazem EventSystem no arquivo; Scene_MotherShip_Base.unity traz um.
    /// Nenhum EventSystem é DontDestroyOnLoad: ao trocar de cena com LoadScene (modo single) o da cena anterior some,
    /// e o Ensure da cena nova reaproveita o que já existir ou cria um. Assim, voltar de Khar-Dûn para PlanetDiscover
    /// não deixa 2 EventSystems (o de Khar-Dûn morre no LoadScene; o GameHUDController reusa ou cria um só).
    /// </summary>
    public static class UguiEventSystemBootstrap
    {
        /// <summary>Quantos EventSystems existem (incluindo inativos). Para diagnóstico e testes.</summary>
        public static int CountAll()
        {
            return Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        }

        /// <summary>
        /// Devolve o GameObject do EventSystem a usar: reaproveita o <see cref="EventSystem.current"/> ou qualquer
        /// outro já presente (até inativo, que é religado). Só cria se não houver nenhum. Se por algum caminho
        /// existirem dois, fica com um e desliga os outros (enabled = false).
        /// </summary>
        public static GameObject Ensure()
        {
            var all = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            EventSystem keep = EventSystem.current;
            if (keep == null)
            {
                for (int i = 0; i < all.Length; i++)
                {
                    if (all[i] != null) { keep = all[i]; break; }
                }
            }

            if (keep == null)
            {
                var go = new GameObject("EventSystem");
                keep = go.AddComponent<EventSystem>();
                // Projeto usa só o Input System novo (activeInputHandler = 1): nunca o StandaloneInputModule.
                // AddComponent em runtime já recebe as ações padrão no OnEnable (doc InputSystemUIInputModule 1.20).
                go.AddComponent<InputSystemUIInputModule>();
                UiSubmitKeyRules.StripSpaceFromUiSubmit(keep.GetComponent<InputSystemUIInputModule>());
                return keep.gameObject;
            }

            if (!keep.gameObject.activeSelf) keep.gameObject.SetActive(true);
            if (!keep.enabled) keep.enabled = true;
            if (keep.GetComponent<InputSystemUIInputModule>() == null)
                keep.gameObject.AddComponent<InputSystemUIInputModule>();

            // Espaço é ataque, não submit da UI (Enter / clique / F). Tira o binding padrão */{Submit}.
            UiSubmitKeyRules.StripSpaceFromUiSubmit(keep.GetComponent<InputSystemUIInputModule>());

            // Já existia mais de um (caminho antigo ou cena mal montada): desliga os extras para o Unity não processar dois.
            for (int i = 0; i < all.Length; i++)
            {
                var extra = all[i];
                if (extra != null && extra != keep && extra.enabled)
                    extra.enabled = false;
            }
            return keep.gameObject;
        }
    }
}
