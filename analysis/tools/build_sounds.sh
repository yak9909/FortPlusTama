#!/bin/bash
# FORT_PLUS の音を MOD 用の ogg にする。CON は Windows の予約名でファイルにできないので CONTAINER にする。
A="$(cd "$(dirname "$0")/.." && pwd)"; O="$A/../FortPlusTama/Assets/Sounds"; mkdir -p "$O"
for f in "$A"/export/sound/*_WAV_*; do n=$(basename "${f%.*}"); n=${n#*_WAV_}; [ "$n" = CON ] && n=CONTAINER
  ffmpeg -v error -y -i "$f" -ac 1 -ar 44100 -c:a libvorbis -q:a 4 "$O/$n.ogg" < /dev/null; done
