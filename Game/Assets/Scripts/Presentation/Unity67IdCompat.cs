using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Unity 6.7: Object.GetInstanceID() e as conversões implícitas SceneHandle&lt;-&gt;int viraram erro (CS0619).
    /// Estes helpers preservam exatamente a semântica antiga de chave int (32 bits baixos do dado bruto).
    /// </summary>
    public static class Unity67IdCompat
    {
        public static int LegacyInstanceId(this Object obj)
        {
            // Sem checagem de null: igual ao GetInstanceID antigo, objeto destruído mantém seu id e referência nula lança exceção.
            return unchecked((int)EntityId.ToULong(obj.GetEntityId()));
        }

        public static int LegacyHandle(this SceneHandle handle)
        {
            return unchecked((int)handle.GetRawData());
        }
    }
}
