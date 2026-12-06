#!/bin/bash
# run_some.sh <id...> : refaz só esses idles (background); ids dos 3 re-rigados vão para out_loco/
cd /var/tmp/monster_idles; B=/home/box/.local/bin/blender; M=/var/tmp/pe_heropose/Game/Assets/Resources/Models/Monsters
for n in "$@"; do
  if [ -f src_loco/$n.fbx ]; then f=src_loco/$n.fbx; o=out_loco; else f=$M/$n.fbx; o=out; fi
  $B -b --python monster_idle.py -- $f $n $o/Idle_Authored_$n.fbx > $o/$n.log 2>&1
done; touch out/some.done
