#!/bin/bash
# メニュー・要塞壁・弾の消え方の試験を同時に流し、続けて玉の試験（前半・後半）を同時に流す。使い方: all.sh <作業フォルダ>
H="$(cd "$(dirname "$0")" && pwd -W)"; S="$1"; mkdir -p "$S"
TAMA_MENU=1 TAMA_CONFIG="$H/config_menu.json" bash "$H/run.sh" "$S/menu" > "$S/log_menu.txt" 2>&1 &
TAMA_MENU=2 TAMA_CONFIG="$H/config_menu.json" bash "$H/run.sh" "$S/wall" > "$S/log_wall.txt" 2>&1 &
TAMA_MENU=3 TAMA_CONFIG="$H/config_menu.json" bash "$H/run.sh" "$S/shot" > "$S/log_shot.txt" 2>&1 & wait
TAMA_CONFIG="$H/config_ok.json" bash "$H/run.sh" "$S/b1" 1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24 > "$S/log_b1.txt" 2>&1 &
TAMA_CONFIG="$H/config_ok.json" bash "$H/run.sh" "$S/b2" 31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54 > "$S/log_b2.txt" 2>&1 &
wait; for k in menu wall shot b1 b2; do echo "#### $k"; cat "$S/log_$k.txt"; done
