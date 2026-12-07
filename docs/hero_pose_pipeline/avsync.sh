#!/bin/bash
# avsync.sh <name>: copia importador + HeroAuthoredAvatarSync para pe_idles, roda o sync (descrição humana = avatar do próprio modelo)
# e traz de volta os .meta dos Idle_Authored_* para pe_heropose. Resultado em /var/tmp/hero_pose_caps/<name>
N=$1; OUT=/var/tmp/hero_pose_caps/$N; mkdir -p $OUT
S=/var/tmp/pe_heropose/Game/Assets; D=/var/tmp/pe_idles/Game/Assets
for f in Scripts/Editor/HeroModelAndAnimationImporter.cs Scripts/Editor/HeroAuthoredAvatarSync.cs Editor/HeroAvatarStandardizer.cs; do cp $S/$f $D/$f; [ -f $S/$f.meta ] && cp $S/$f.meta $D/$f.meta; done
cp $S/Resources/Animations/Hero/Idle_Authored_*.fbx* $D/Resources/Animations/Hero/
HAS_OUT=$OUT/sync.txt bash /var/tmp/idles_caps/unity_run.sh ${N}_sync -executeMethod PlanetDiscover.Editor.HeroAuthoredAvatarSync.Run -quit > $OUT/unity.out 2>&1
cp $D/Resources/Animations/Hero/Idle_Authored_*.fbx.meta $S/Resources/Animations/Hero/
[ -f $S/Scripts/Editor/HeroAuthoredAvatarSync.cs.meta ] || cp $D/Scripts/Editor/HeroAuthoredAvatarSync.cs.meta $S/Scripts/Editor/ 2>/dev/null
cd /var/tmp/pe_idles && git checkout -- Game/Assets/Resources/Models/Characters/Classes Game/Assets/Resources/Models/Characters/Legendaries 2>/dev/null
echo done > $OUT/done
