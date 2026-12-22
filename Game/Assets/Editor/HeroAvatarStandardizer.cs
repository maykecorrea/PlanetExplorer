using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Padroniza automaticamente todas as animações Humanoid em Resources/Animations/Hero/
    /// para copiar o Avatar T-Pose limpo do Hero_Male_Base.fbx (evitando pé torto / tornozelo torcido
    /// causado por CreateFromThisModel usando frame 0 de corrida como T-Pose!).
    /// </summary>
    public class HeroAvatarStandardizer : AssetPostprocessor
    {
        private const string HeroBasePath = "Assets/Resources/Models/Characters/Hero_Male_Base.fbx";
        private const string HeroAnimsFolder = "Assets/Resources/Animations/Hero/";

        // Idle_Authored_<id>.fbx: posado no esqueleto do próprio personagem (T-pose do modelo como pose de ligação);
        // com o avatar do Hero_Male_Base o corpo retargeta com a proporção do Kael (pés afundados 5-12 cm, mãos fora do alvo).
        static bool IsAuthoredIdle(string path) =>
            System.IO.Path.GetFileName(path).StartsWith("Idle_Authored_", System.StringComparison.OrdinalIgnoreCase);

        // Mixamo_TPose_Avatar.fbx + Idle_Parado_Masculino/Feminino.fbx: rig puro Mixamo 65 ossos (0,00° de desvio em T-Pose);
        // copiar Hero_Male_Base ou Hero_TPose_Avatar injetaria desvio nos braços, punhos e pernas.
        static bool IsPureMixamoIdleOrTPose(string path)
        {
            string name = System.IO.Path.GetFileName(path);
            return string.Equals(name, "Mixamo_TPose_Avatar.fbx", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Idle_Parado_Masculino.fbx", System.StringComparison.OrdinalIgnoreCase)
                || string.Equals(name, "Idle_Parado_Feminino.fbx", System.StringComparison.OrdinalIgnoreCase);
        }

        private void OnPreprocessModel()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            if (!assetPath.Replace('\\', '/').StartsWith(HeroAnimsFolder)) return;
            if (IsAuthoredIdle(assetPath) || IsPureMixamoIdleOrTPose(assetPath)) return;

            var importer = assetImporter as ModelImporter;
            if (importer == null) return;

            // Migração Unity 6.7: animação que já tem .meta mantém o avatar de origem gravado nele
            // (Hero_TPose_Avatar / Mixamo_TPose_Avatar). Antes, o HeroModelAndAnimationImporter rodava depois e
            // sobrescrevia este Avatar do Hero_Male_Base; com a guarda de lá, este valor passava a vazar para o .meta.
            if (!importer.importSettingsMissing) return;

            var sourceAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(HeroBasePath);
            if (sourceAvatar == null) return;

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
            importer.sourceAvatar = sourceAvatar;
        }

        [MenuItem("Planet Discover/Fix Hero Animations Avatar (Corrigir Pé Torto)")]
        public static void FixAllHeroAnimationsAvatar()
        {
            var sourceAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(HeroBasePath);
            if (sourceAvatar == null)
            {
                Debug.LogError($"[HeroAvatarStandardizer] Avatar base não encontrado em {HeroBasePath}");
                return;
            }

            var guids = AssetDatabase.FindAssets("t:Model", new[] { HeroAnimsFolder.TrimEnd('/') });
            int updated = 0;
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var importer = AssetImporter.GetAtPath(path) as ModelImporter;
                if (importer == null || IsAuthoredIdle(path) || IsPureMixamoIdleOrTPose(path)) continue;

                if (importer.animationType != ModelImporterAnimationType.Human ||
                    importer.avatarSetup != ModelImporterAvatarSetup.CopyFromOther ||
                    importer.sourceAvatar != sourceAvatar)
                {
                    importer.animationType = ModelImporterAnimationType.Human;
                    importer.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    importer.sourceAvatar = sourceAvatar;
                    importer.SaveAndReimport();
                    updated++;
                }
            }
            Debug.Log($"[HeroAvatarStandardizer] {updated} animações padronizadas com o Avatar do Hero_Male_Base.");
        }
    }
}
