using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Garante um EventSystem com InputSystemUIInputModule na cena. Sem EventSystem, NENHUM botão uGUI recebe clique
    /// (o Canvas/GraphicRaycaster sozinhos não bastam); só teclas lidas direto do teclado (ESC) continuam funcionando.
    /// As cenas Scene_KharDun_* não trazem EventSystem e o criado pelo GameHUDController na cena PlanetDiscover é destruído
    /// no SceneManager.LoadScene (não é DontDestroyOnLoad).
    /// </summary>
    public static class UguiEventSystemBootstrap
    {
        /// <summary>Devolve o GameObject do EventSystem existente (criando um com o módulo do Input System só se faltar).</summary>
        public static GameObject Ensure()
        {
            var es = EventSystem.current;
            if (es == null) es = Object.FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                var go = new GameObject("EventSystem");
                es = go.AddComponent<EventSystem>();
            }
            // Projeto usa só o Input System novo (activeInputHandler = 1): módulo do Input System, nunca o StandaloneInputModule.
            // AddComponent em runtime já recebe as ações padrão no OnEnable (doc InputSystemUIInputModule).
            if (es.GetComponent<InputSystemUIInputModule>() == null)
                es.gameObject.AddComponent<InputSystemUIInputModule>();
            return es.gameObject;
        }
    }
}
