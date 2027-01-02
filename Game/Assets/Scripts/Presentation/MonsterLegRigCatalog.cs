using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>Cadeias de perna de um FBX de monstro (round 5): o IK + trava de pé dirigem só essas pernas.</summary>
    public sealed class MonsterLegRigSpec
    {
        /// <summary>Nome de um nó exclusivo do FBX (malha/armature) que identifica o modelo.</summary>
        public string Key;
        public string[] Upper, Lower;
        /// <summary>Osso do pé/tornozelo; null/"" = sem osso (a sola é a ponta da canela: nó IKTip em <see cref="TipLocal"/>).</summary>
        public string[] Foot;
        /// <summary>Ponta da canela no espaço local do osso da canela (vértice mais baixo com peso dominante nela; medido no editor).</summary>
        public Vector3[] TipLocal;
        /// <summary>Altura do tornozelo (osso do pé/ponta) acima da sola de cada perna na pose de bind, em unidades do modelo
        /// (× escala Y da raiz). Medida no editor (vértice mais baixo da cadeia): os bounds do renderer não servem (o
        /// anti-culling os expande).</summary>
        public float[] AnkleH;
        public string Pelvis;
        /// <summary>Round 6: ossos (separados por vírgula) que acompanham o pé mas não são filhos dele (robôs: Foot.L/R direto na armature, alvo de IK do
        /// Blender; cão de obsidiana: dedo irmão do pé). Depois do IK copia a pose do pé com o offset da pose de bind.</summary>
        public string[] FootFollow;
        /// <summary>Round 6: coxa/canela voltam à pose de bind antes do IK em todo quadro (o plano do joelho vem da pose de
        /// repouso). Para clips exportados sem o IK do Blender assado (robôs): a rotação da perna no clip é FK quebrado.</summary>
        public bool BindPoseLegs;
        /// <summary>&gt;0 = pernas-lâmina rígidas (escorpião): ilhas da malha que tocam o chão viram ossos novos filhos de
        /// <see cref="SpikeParent"/> (skin 100% no osso novo); IK de 1 osso (mira + estica ±25% no eixo da lâmina).</summary>
        public int SpikeLegs;
        public string SpikeParent;
        public float RunCrouchFrac = ProceduralQuadrupedRig.SkeletalRunCrouchFrac;
        /// <summary>Sola com peso da canela: refaz SÓ o peso dos vértices da sola (faixa <see cref="SoleBandFrac"/> da altura
        /// acima do ponto mais baixo da perna) para o osso do pé (ou um osso novo na ponta da canela), numa cópia da malha.
        /// Precisa de Read/Write no .fbx.meta.</summary>
        public bool ReweightSole;
        public float SoleBandFrac = 0.05f;
        /// <summary>Liga no jogo só depois de medido (round 5: um monstro por vez).</summary>
        public bool Enabled;
    }

    /// <summary>
    /// Round 5: rigs dos FBX do pack 2 (Walk quase no lugar: as pernas do clip não acompanham a velocidade de combate).
    /// Pés pelo QuadrupedFootPlanner (trava de apoio com passagem direta, pin de guinada, passo ao passar do limite),
    /// IK analítico de 2 ossos. Ordem das pernas: 4 = FL, FR, BL, BR (pares diagonais); 2 = E, D (um pé por vez).
    /// </summary>
    public static class MonsterLegRigCatalog
    {
        public static readonly MonsterLegRigSpec[] Specs =
        {
            // Rift Reaper (bípede): coxa Bone.031/053, canela .032/.054, pé .033/.055 (garra até a sola)
            new MonsterLegRigSpec { Key = "Esqueleto.004", Enabled = true, AnkleH = new[] { 0.3758f, 0.3758f }, RunCrouchFrac = 0.15f, Pelvis = "Esqueleto.004",
                Upper = new[] { "Bone.031", "Bone.053" }, Lower = new[] { "Bone.032", "Bone.054" }, Foot = new[] { "Bone.033", "Bone.055" } },
            // Shadow Inquisitor: o rig tem 4 patas de aranha até o chão (frente .013-.020/.040-.047, trás .022-.029/.031-.038)
            new MonsterLegRigSpec { Key = "Ghhhhk LOW", Enabled = true, RunCrouchFrac = 0.15f, AnkleH = new[] { 0.1694f, 0.1690f, 0.1829f, 0.1834f }, Pelvis = "Esqueleto.001",
                Upper = new[] { "Bone.014", "Bone.041", "Bone.023", "Bone.032" }, Lower = new[] { "Bone.015", "Bone.042", "Bone.024", "Bone.033" },
                Foot = new[] { "Bone.016", "Bone.043", "Bone.025", "Bone.034" } },
            // Shroom Warden (bípede): Thigh→Shin, sola na ponta da canela
            new MonsterLegRigSpec { Key = "ShroomWarden_Armature", Enabled = true, AnkleH = new[] { 0f, 0f }, TipLocal = new[] { new Vector3(0.000133f, 0.001665f, 0.003745f), new Vector3(-0.000276f, 0.003706f, 0.000381f) }, ReweightSole = true, Pelvis = "Pelvis",
                Upper = new[] { "Thigh.L", "Thigh.R" }, Lower = new[] { "Shin.L", "Shin.R" }, Foot = new string[2] },
            // Slag Hound: 4 patas (cotovelo .010/.012/.016/.018 → ponta .011/.013/.017/.019), sola na ponta
            new MonsterLegRigSpec { Key = "houjix Low", Enabled = true, AnkleH = new[] { 0f, 0f, 0f, 0f }, TipLocal = new[] { new Vector3(0.002139f, 0.011184f, -0.001921f), new Vector3(0.002352f, 0.011185f, -0.001794f), new Vector3(0.000237f, 0.012515f, -0.000968f), new Vector3(-0.001297f, 0.012510f, 0.000023f) }, ReweightSole = true, Pelvis = "Esqueleto.005",
                Upper = new[] { "Bone.012", "Bone.018", "Bone.010", "Bone.016" }, Lower = new[] { "Bone.013", "Bone.019", "Bone.011", "Bone.017" },
                Foot = new string[4] },
            // Venom Stalker: o rig anda em 2 pernas (Bone.006→.007→.008 / .030→.031→.032) + cauda
            new MonsterLegRigSpec { Key = "ngokLOW", Enabled = true, AnkleH = new[] { 0.0632f, 0.0629f }, ReweightSole = true, Pelvis = "Esqueleto.006",
                Upper = new[] { "Bone.006", "Bone.030" }, Lower = new[] { "Bone.007", "Bone.031" }, Foot = new[] { "Bone.008", "Bone.032" } },
            // Photon Scorpion: 4 lâminas rígidas até o chão (skin original misturado em Pincer/Head/Tail1/LegsBack) →
            // ossos novos filhos do Thorax, IK de 1 osso
            new MonsterLegRigSpec { Key = "PhotonScorpion_Armature", Enabled = true, SpikeLegs = 4, SpikeParent = "Thorax", RunCrouchFrac = 0f },
            // Abyssal Paladin (round 6, bípede digitígrado): l/r.thigh → shin → foot (tornozelo alto), dedo (toe) abaixo do pé
            new MonsterLegRigSpec { Key = "abdomen1.001", Enabled = true, AnkleH = new[] { 0.5856f, 0.5856f }, RunCrouchFrac = 0.15f, Pelvis = "base.hip",
                Upper = new[] { "l.thigh", "r.thigh" }, Lower = new[] { "l.shin", "r.shin" }, Foot = new[] { "l.foot", "r.foot" } },
            // Obsidian Hound (round 6): anda em 2 pernas (Bone.009 → .010 → .011, dedo irmão .012 no mesmo ponto)
            new MonsterLegRigSpec { Key = "ropa blend2", Enabled = true, AnkleH = new[] { 0.0857f, 0.0859f }, RunCrouchFrac = 0.15f, Pelvis = "Esqueleto.003",
                Upper = new[] { "Bone.009", "Bone.035" }, Lower = new[] { "Bone.010", "Bone.036" }, Foot = new[] { "Bone.011", "Bone.037" },
                FootFollow = new[] { "Bone.012", "Bone.038" } },
            // Mecha Bee (round 6, robô): UpperLeg → LowerLeg → LowerLeg_end; o pé (Foot.L/R) é osso solto na armature (alvo de
            // IK do Blender) e segue a ponta da canela (FootFollow); o Walk traz FK sem o IK assado → pernas a partir do bind
            new MonsterLegRigSpec { Key = "BarbaraTheBee", Enabled = true, AnkleH = new[] { 0.0664f, 0.0664f }, BindPoseLegs = true, RunCrouchFrac = 0.15f, Pelvis = "Body",
                Upper = new[] { "UpperLeg.L", "UpperLeg.R" }, Lower = new[] { "LowerLeg.L", "LowerLeg.R" }, Foot = new[] { "LowerLeg.L_end", "LowerLeg.R_end" },
                FootFollow = new[] { "Foot.L", "Foot.R" } },
            // Mecha Flamingo (round 6, robô): UpperLeg → LowerLeg → LowerLeg_end; o pé (Foot.L/R) é osso solto na armature (alvo de
            // IK do Blender) e segue a ponta da canela (FootFollow); o Walk traz FK sem o IK assado → pernas a partir do bind
            new MonsterLegRigSpec { Key = "FernandoTheFlamingo", Enabled = true, AnkleH = new[] { 0.0329f, 0.0329f }, BindPoseLegs = true, RunCrouchFrac = 0.15f, Pelvis = "Body",
                Upper = new[] { "UpperLeg.L", "UpperLeg.R" }, Lower = new[] { "LowerLeg.L", "LowerLeg.R" }, Foot = new[] { "LowerLeg.L_end", "LowerLeg.R_end" },
                FootFollow = new[] { "Foot.L", "Foot.R" } },
            // Mecha Raccoon (panda-vermelho) (round 6, robô): UpperLeg → LowerLeg → LowerLeg_end; o pé (Foot.L/R) é osso solto na armature (alvo de
            // IK do Blender) e segue a ponta da canela (FootFollow); o Walk traz FK sem o IK assado → pernas a partir do bind
            new MonsterLegRigSpec { Key = "RaeTheRedPanda", Enabled = true, AnkleH = new[] { 0.0473f, 0.0473f }, BindPoseLegs = true, RunCrouchFrac = 0.15f, Pelvis = "Body",
                Upper = new[] { "UpperLeg.L", "UpperLeg.R" }, Lower = new[] { "LowerLeg.L", "LowerLeg.R" }, Foot = new[] { "LowerLeg.L_end", "LowerLeg.R_end" },
                FootFollow = new[] { "Foot.L", "Foot.R" } },
            // Anu Titan (round 6): .016/.041 → asa do quadril .017/.042 → coxa .018/.043 → canela .019/.044 → pé .020/.045
            // (+ 3 dedos irmãos no mesmo ponto)
            new MonsterLegRigSpec { Key = "GrimtaashLOW", Enabled = true, AnkleH = new[] { 0.0535f, 0.0525f }, RunCrouchFrac = 0.15f, Pelvis = "Esqueleto.007",
                Upper = new[] { "Bone.018", "Bone.043" }, Lower = new[] { "Bone.019", "Bone.044" }, Foot = new[] { "Bone.020", "Bone.045" },
                FootFollow = new[] { "Bone.021,Bone.022,Bone.023", "Bone.046,Bone.047,Bone.048" } },
            // Iron General (round 6): coxa .006/.027 → canela .007/.028 → pé .008/.029 (dedos .009–.011 / .030–.032 filhos)
            new MonsterLegRigSpec { Key = "KintanLOW.001", Enabled = true, AnkleH = new[] { 0.1998f, 0.1998f }, RunCrouchFrac = 0.15f, Pelvis = "Esqueleto",
                Upper = new[] { "Bone.006", "Bone.027" }, Lower = new[] { "Bone.007", "Bone.028" }, Foot = new[] { "Bone.008", "Bone.029" } },
            // Void Beetle (round 6): 6 patas (FL, FR, ML, MR, BL, BR → trípodes) coxa → tíbia → ponta (+ irmã no mesmo ponto)
            new MonsterLegRigSpec { Key = "Esqueleto.002", Enabled = true, AnkleH = new[] { 0.0367f, 0.0370f, 0.0302f, 0.0300f, 0.0368f, 0.0367f }, RunCrouchFrac = 0.15f, Pelvis = "Esqueleto.002",
                Upper = new[] { "Bone.030", "Bone.053", "Bone.026", "Bone.049", "Bone.034", "Bone.057" },
                Lower = new[] { "Bone.031", "Bone.054", "Bone.027", "Bone.050", "Bone.035", "Bone.058" },
                Foot = new[] { "Bone.032", "Bone.055", "Bone.028", "Bone.051", "Bone.036", "Bone.059" },
                FootFollow = new[] { "Bone.033", "Bone.056", "Bone.029", "Bone.052", "Bone.037", "Bone.060" } },
            // Eclipse Hollow Knight (round 6): Thigh → Shin, sola na ponta da canela (sem osso de pé)
            new MonsterLegRigSpec { Key = "EclipseHollowKnight_Armature", Enabled = true, AnkleH = new[] { 0f, 0f }, TipLocal = new[] { new Vector3(0.000338f, 0.004110f, -0.002187f), new Vector3(-0.000338f, 0.004110f, -0.002187f) }, RunCrouchFrac = 0.15f, Pelvis = "Pelvis",
                Upper = new[] { "Thigh.L", "Thigh.R" }, Lower = new[] { "Shin.L", "Shin.R" }, Foot = new string[2] },
            // Mechanical Dragon / Hidra (round 7): pesos da pata traseira esquerda refeitos no Blender (antes 15–36% da pata de trás na
            // dianteira esquerda) + ossos novos Leg_X_Lower (joelho→tornozelo) e Leg_X_Foot (tornozelo→dedo) filhos de Leg_X
            new MonsterLegRigSpec { Key = "Leg_FL_Lower", Enabled = true, AnkleH = new[] { 0.09f, 0.09f, 0.09f, 0.09f }, RunCrouchFrac = 0.15f, Pelvis = "Torso",
                Upper = new[] { "Leg_FL", "Leg_FR", "Leg_BL", "Leg_BR" }, Lower = new[] { "Leg_FL_Lower", "Leg_FR_Lower", "Leg_BL_Lower", "Leg_BR_Lower" },
                Foot = new[] { "Leg_FL_Foot", "Leg_FR_Foot", "Leg_BL_Foot", "Leg_BR_Foot" } },
            // Colosso Subterrâneo (round 7): malha estática ganhou rig por script no Blender (Hips → Spine → Chest → Neck → Head,
            // UpperLeg → LowerLeg → Foot .L/.R; UpperArm/LowerArm/Hand .L/.R sob Chest, Batch C); 6 clips embutidos (idle, walk, attack, skill, hit, death @ 30fps)
            new MonsterLegRigSpec { Key = "ColossoSubterraneo_Armature", Enabled = true, AnkleH = new[] { 0.13f, 0.13f }, RunCrouchFrac = 0.15f, Pelvis = "Hips",
                Upper = new[] { "UpperLeg.L", "UpperLeg.R" }, Lower = new[] { "LowerLeg.L", "LowerLeg.R" }, Foot = new[] { "Foot.L", "Foot.R" } },
        };

        public static MonsterLegRigSpec Find(Transform root)
        {
            if (root == null || MonsterLegRigCatalogEditorHook.Disabled) return null;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                foreach (var s in Specs)
                    if (t.name == s.Key && (s.Enabled || MonsterLegRigCatalogEditorHook.IncludeDisabled)) return s;
            return null;
        }
    }

    /// <summary>Captura "antes" (editor): desliga o catálogo para medir o clip sem IK.</summary>
    public static class MonsterLegRigCatalogEditorHook { public static bool Disabled, IncludeDisabled; }
}
