#!/bin/bash
# unity_monsters.sh <name> : sincroniza controlador/pós-processador/teste + clips (out/) para a bancada pe_idles e roda MonsterAuthoredIdleTests
# (+ testes de monstro existentes). Resultado em /var/tmp/monster_idles/runs/<name>. Sem build, sem push.
N=$1; OUT=/var/tmp/monster_idles/runs/$N; mkdir -p $OUT
S=/var/tmp/pe_heropose/Game/Assets; D=/var/tmp/pe_idles/Game/Assets
for f in Scripts/Presentation/MonsterAnimationController.cs Scripts/Editor/MonsterModelImportPostprocessor.cs Scripts/Presentation/PlanetSurfaceRenderer.cs Tests/EditMode/MonsterAuthoredIdleTests.cs; do
  cp $S/$f $D/$f; [ -f $S/$f.meta ] && cp $S/$f.meta $D/$f.meta
done
mkdir -p $D/Resources/Animations/Monsters
SRC=${MI_SRC:-$S/Resources/Animations/Monsters}
cp $SRC/Idle_Authored_monster_*.fbx $D/Resources/Animations/Monsters/
ls -la $D/Resources/Animations/Monsters > $OUT/synced.txt
bash /var/tmp/idles_caps/unity_run.sh ${N}_tests -runTests -testPlatform EditMode -testFilter "MonsterAuthoredIdleTests;CombatSystemOverhaulTests;FFXICombatSystemTests" -testResults $OUT/tests.xml > $OUT/tests.out 2>&1
cd /var/tmp/pe_idles && git checkout -- Game/Assets/Resources/Models/Monsters 2>/dev/null
echo done > $OUT/done
