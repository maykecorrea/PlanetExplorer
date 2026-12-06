#!/bin/bash
# pose_batch.sh <tag> <ids...> : rig_mixamo_biped em cada id; resumo em work/pose_<tag>.log
TAG=$1; shift; R=/var/tmp/hero_pose_authored; cd $R; LOG=$R/work/pose_$TAG.log; : > $LOG
for id in "$@"; do
  timeout 600 /home/box/.local/bin/blender -b work/$id/scene.blend --python rig_mixamo_biped.py -- $id $TAG 2>&1 | grep -E "^POSE|^SHEET|Error|Traceback|line [0-9]+," >> $LOG
done
touch $LOG.done
