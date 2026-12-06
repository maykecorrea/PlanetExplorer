#!/bin/bash
# probe.sh <name>: roda a sonda no código atual da bancada (antes da correção); remove a sonda depois
N=$1; OUT=/var/tmp/monster_idles/runs/$N; mkdir -p $OUT; D=/var/tmp/pe_idles/Game/Assets
cp /var/tmp/monster_idles/flail/MonsterCatalogWeaponProbe.cs $D/Tests/EditMode/
bash /var/tmp/idles_caps/unity_run.sh ${N}_probe -runTests -testPlatform EditMode -testFilter MonsterCatalogWeaponProbe -testResults $OUT/probe.xml > $OUT/probe.out 2>&1
rm -f $D/Tests/EditMode/MonsterCatalogWeaponProbe.cs $D/Tests/EditMode/MonsterCatalogWeaponProbe.cs.meta
cd /var/tmp/pe_idles && git checkout -- Game/Assets/Resources/Models/Monsters 2>/dev/null; echo done > $OUT/done
