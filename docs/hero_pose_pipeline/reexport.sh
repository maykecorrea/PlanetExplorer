#!/bin/bash
# reexport.sh <log> <ids...> : só re-exporta o FBX do clip a partir do approved.blend (pose de ligação = T-pose do modelo); grava log
LOG=$1; shift; R=/var/tmp/hero_pose_authored; cd $R; : > $LOG
for ID in "$@"; do
  ACT=$(python3 -c "import json;print(json.load(open('characters.json'))['characters']['$ID']['action'])")
  /home/box/.local/bin/blender -b work/$ID/approved.blend --python export_idle.py -- "$ACT" "$R/work/$ID/$ACT.fbx" > work/$ID/reexport.log 2>&1
  echo "$ID $(grep -c EXPORTED work/$ID/reexport.log)" >> $LOG
done
touch $LOG.done
