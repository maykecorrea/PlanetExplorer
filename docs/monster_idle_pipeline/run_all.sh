#!/bin/bash
# run_all.sh : idles autorados (background). Monstros deste ramo -> out/, os 3 re-rigados (anim/locomotion-0612 via git show) -> out_loco/
cd /var/tmp/monster_idles; B=/home/box/.local/bin/blender; M=/var/tmp/pe_heropose/Game/Assets/Resources/Models/Monsters
for f in $M/*.fbx; do n=$(basename $f .fbx)
  case $n in monster_carnivore_plant|monster_crystal_wyvern) continue;; esac
  $B -b --python monster_idle.py -- $f $n out/Idle_Authored_$n.fbx > out/$n.log 2>&1
done
for f in src_loco/*.fbx; do n=$(basename $f .fbx); $B -b --python monster_idle.py -- $f $n out_loco/Idle_Authored_$n.fbx > out_loco/$n.log 2>&1; done
touch out/all.done
