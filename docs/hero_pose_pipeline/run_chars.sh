#!/bin/bash
# run_chars.sh <log> <ids...> : run_char.sh em sequência
LOG=$1; shift; : > $LOG
for id in "$@"; do rm -f work/$id/run.done; ./run_char.sh $id; echo "$id $(tail -1 work/$id/run.log)" >> $LOG; done
touch $LOG.done
