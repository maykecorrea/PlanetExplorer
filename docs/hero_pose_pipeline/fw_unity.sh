#!/bin/bash
# fw_unity.sh <name> <id> <model rel (Resources/...fbx)> [novo.fbx] : testes de retarget/idle, locomoção e skills + captura do id,
# com o FBX do modelo original (sem 4º arg) ou o novo (copiado só no banco pe_idles). Resultado em /var/tmp/hero_pose_caps/<name>
N=$1; ID=$2; REL=$3; NEW=$4; OUT=/var/tmp/hero_pose_caps/$N; mkdir -p $OUT
S=/var/tmp/pe_heropose/Game/Assets; D=/var/tmp/pe_idles/Game/Assets
for f in Scripts/Presentation/CharacterActionProfileCatalog.cs Scripts/Presentation/CharacterIdlePersonalityCatalog.cs Scripts/Presentation/CharacterIdlePersonalityDriver.cs \
         Scripts/Presentation/HeroAnimationController.cs Scripts/Editor/HeroModelAndAnimationImporter.cs Scripts/Editor/HeroPoseStageCapture.cs \
         Scripts/Editor/HeroAuthoredClipVerifier.cs Scripts/Editor/HeroFingerMapper.cs Scripts/Editor/CharacterLoadoutDump.cs Scripts/Editor/HeroAuthoredAvatarSync.cs \
         Tests/EditMode/HeroAuthoredPoseTests.cs Tests/EditMode/HeroAuthoredBatchTests.cs Tests/EditMode/CharacterIdlePersonalityTests.cs Editor/HeroAvatarStandardizer.cs; do
  cp $S/$f $D/$f; [ -f $S/$f.meta ] && cp $S/$f.meta $D/$f.meta
done
cp $S/Resources/Animations/Hero/Idle_Authored_*.fbx* $D/Resources/Animations/Hero/
cp $S/$REL $D/$REL; cp $S/$REL.meta $D/$REL.meta
[ -n "$NEW" ] && cp $NEW $D/$REL
md5sum $D/$REL > $OUT/model_md5.txt
rm -rf $OUT/cap
HPC_TAG=FW HPC_IDS=$ID HPC_OUT=$OUT/cap bash /var/tmp/idles_caps/unity_run.sh ${N}_cap -executeMethod PlanetDiscover.Editor.HeroPoseStageCapture.Run > $OUT/cap.out 2>&1
bash /var/tmp/idles_caps/unity_run.sh ${N}_tests -runTests -testPlatform EditMode -testFilter "HeroAuthoredPoseTests;HeroAuthoredBatchTests;CharacterIdlePersonalityTests;HeroStanceYawAndStraightLocomotionTests;CharacterMovementMasteryTests;RosterRigAndMagicArtEffectTests;ClassSkillBarAndCooldownTests;FFXICombatSystemTests" -testResults $OUT/tests.xml > $OUT/tests.out 2>&1
cp $D/$REL.meta $OUT/model_meta_after_import.meta
cd /var/tmp/pe_idles && git checkout -- Game/Assets/Resources/Models/Characters/Classes Game/Assets/Resources/Models/Characters/Legendaries 2>/dev/null
echo done > $OUT/done
