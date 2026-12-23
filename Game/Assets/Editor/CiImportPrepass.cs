using System;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// CI: primeira passada só de importação. Abre o projeto no Unity em batchmode, importa/atualiza a Library
    /// e sai, liberando toda a memória antes da passada que monta o player (runner com 7,6 GB de RAM).
    /// Batch: -executeMethod PlanetDiscover.Editor.CiImportPrepass.Run
    /// </summary>
    public static class CiImportPrepass
    {
        public static void Run()
        {
            try
            {
                AssetDatabase.SaveAssets();
                Debug.Log("[CiImportPrepass] Importacao concluida; saindo para liberar memoria antes do build.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError("[CiImportPrepass] Falha: " + e);
                EditorApplication.Exit(1);
            }
        }
    }
}
