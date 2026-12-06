#!/bin/bash
# unity_weapon.sh <name>: sincroniza postprocessor/grips/captura/testes para pe_idles; 1) captura (reimporta os 2 modelos) 2) testes
N=$1; OUT=/var/tmp/monster_idles/runs/$N; mkdir -p $OUT/caps
S=/var/tmp/pe_heropose/Game/Assets; D=/var/tmp/pe_idles/Game/Assets
for f in Scripts/Presentation/MonsterAnimationController.cs Scripts/Editor/MonsterModelImportPostprocessor.cs Scripts/Presentation/PlanetSurfaceRenderer.cs \
         Scripts/Presentation/MonsterEmbeddedWeaponGrips.cs Scripts/Editor/MonsterWeaponGripCapture.cs Tests/EditMode/MonsterAuthoredIdleTests.cs Tests/EditMode/MonsterEmbeddedWeaponTests.cs Tests/EditMode/MonsterEmbeddedWeaponCatalogTests.cs Scripts/Presentation/MonsterWeaponRig.cs; do
  cp $S/$f $D/$f; [ -f $S/$f.meta ] && cp $S/$f.meta $D/$f.meta
done
cp $S/Resources/Animations/Monsters/Idle_Authored_monster_*.fbx $D/Resources/Animations/Monsters/
MWC_ARMED=1 MWC_OUT=$OUT/caps bash /var/tmp/idles_caps/unity_run.sh ${N}_cap -executeMethod PlanetDiscover.Editor.MonsterWeaponGripCapture.Run > $OUT/cap.out 2>&1
bash /var/tmp/idles_caps/unity_run.sh ${N}_tests -runTests -testPlatform EditMode -testFilter "MonsterEmbeddedWeaponCatalogTests;MonsterEmbeddedWeaponTests;MonsterAuthoredIdleTests;MonsterWeapon" -testResults $OUT/tests.xml > $OUT/tests.out 2>&1
cd /var/tmp/pe_idles && git checkout -- Game/Assets/Resources/Models/Monsters 2>/dev/null
echo done > $OUT/done
