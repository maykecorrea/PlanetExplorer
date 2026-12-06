#!/bin/bash
# build_batch.sh <log> <ids...> : build_scene p/ cada id (sequencial), grava log e .done
LOG=$1; shift; R=/var/tmp/hero_pose_authored; cd $R; : > $LOG
for id in "$@"; do
  avail=$(awk '/MemAvailable/{print int($2/1048576)}' /proc/meminfo)
  echo "== $id mem=${avail}G" >> $LOG
  timeout 600 /home/box/.local/bin/blender -b --python build_scene.py -- $id 2>&1 | grep -E "^SCENE|Error|Traceback" >> $LOG
done
touch $LOG.done
