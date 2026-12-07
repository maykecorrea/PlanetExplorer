#!/bin/bash
# unity_batch.sh <name> <ids csv> : sincroniza pe_heropose -> pe_idles (arquivos do pipeline), captura AFTER dos ids + testes; grava em /var/tmp/hero_pose_caps/<name>
N=$1; IDS=$2; OUT=/var/tmp/hero_pose_caps/$N; mkdir -p $OUT
S=/var/tmp/pe_heropose/Game/Assets; D=/var/tmp/pe_idles/Game/Assets
for f in Scripts/Presentation/CharacterActionProfileCatalog.cs Scripts/Presentation/CharacterIdlePersonalityCatalog.cs Scripts/Presentation/CharacterIdlePersonalityDriver.cs \
         Scripts/Presentation/HeroAnimationController.cs Scripts/Editor/HeroModelAndAnimationImporter.cs \
         Scripts/Editor/HeroPoseStageCapture.cs Scripts/Editor/HeroAuthoredClipVerifier.cs Scripts/Editor/HeroFingerMapper.cs Scripts/Editor/CharacterLoadoutDump.cs Scripts/Editor/HeroAuthoredAvatarSync.cs \
         Tests/EditMode/HeroAuthoredPoseTests.cs Tests/EditMode/HeroAuthoredBatchTests.cs Tests/EditMode/CharacterIdlePersonalityTests.cs Editor/HeroAvatarStandardizer.cs; do
  cp $S/$f $D/$f; [ -f $S/$f.meta ] && cp $S/$f.meta $D/$f.meta
done
mkdir -p $D/Tests/EditMode/Data; cp $S/Tests/EditMode/Data.meta $D/Tests/EditMode/; cp $S/Tests/EditMode/Data/* $D/Tests/EditMode/Data/
cp $S/Resources/Animations/Hero/Idle_Authored_*.fbx* $S/Resources/Animations/Hero/Hero_HeroicIdle_Sword.fbx* $D/Resources/Animations/Hero/
echo synced > $OUT/sync.txt
rm -rf $OUT/cap
HPC_TAG=AFTER HPC_IDS=$IDS HPC_OUT=$OUT/cap bash /var/tmp/idles_caps/unity_run.sh ${N}_cap -executeMethod PlanetDiscover.Editor.HeroPoseStageCapture.Run > $OUT/cap.out 2>&1
bash /var/tmp/idles_caps/unity_run.sh ${N}_tests -runTests -testPlatform EditMode -testFilter "HeroAuthoredPoseTests;HeroAuthoredBatchTests;CharacterIdlePersonalityTests" -testResults $OUT/tests.xml > $OUT/tests.out 2>&1
# ruído de reserialização no banco de teste (pe_idles): reverte metas de modelos de Classes/Lendários
cd /var/tmp/pe_idles && git checkout -- Game/Assets/Resources/Models/Characters/Classes Game/Assets/Resources/Models/Characters/Legendaries 2>/dev/null
echo done > $OUT/done
