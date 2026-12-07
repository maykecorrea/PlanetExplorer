#!/bin/bash
# unity_diag.sh <name>: copia o MonsterIdleDiag (só bancada) + clips de out/, roda o diagnóstico; remove o teste depois
N=$1; OUT=/var/tmp/monster_idles/runs/$N; mkdir -p $OUT; D=/var/tmp/pe_idles/Game/Assets
cp /var/tmp/monster_idles/MonsterIdleDiag.cs $D/Tests/EditMode/MonsterIdleDiag.cs
cp ${MI_SRC:-/var/tmp/monster_idles/out}/Idle_Authored_monster_*.fbx $D/Resources/Animations/Monsters/
bash /var/tmp/idles_caps/unity_run.sh ${N}_diag -runTests -testPlatform EditMode -testFilter "MonsterIdleDiag" -testResults $OUT/diag.xml > $OUT/diag.out 2>&1
rm -f $D/Tests/EditMode/MonsterIdleDiag.cs $D/Tests/EditMode/MonsterIdleDiag.cs.meta
cd /var/tmp/pe_idles && git checkout -- Game/Assets/Resources/Models/Monsters 2>/dev/null
echo done > $OUT/done
