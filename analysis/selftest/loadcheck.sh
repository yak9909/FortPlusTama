#!/bin/bash
# 普段の Mods に入れた MOD が、今有効な MOD と一緒に読み込めるかを、隔離した保存先で確かめる（セーブには触れない）。
# 使い方: loadcheck.sh <作業フォルダ> [workshop フォルダ]
# 依存 MOD が足りない確認画面で止まるときは、原因の MOD を除いた workshop フォルダを2つ目に渡す。
H="$(cd "$(dirname "$0")" && pwd -W)"; V="$1/save"; C="$1/console.txt"
R="$(cygpath -m "$USERPROFILE")/Documents/My Games/Terraria/tModLoader"; T="E:/SteamLibrary/steamapps/common/tModLoader"
mkdir -p "$V/Mods"; cp "$R/Mods/"*.tmod "$R/Mods/enabled.json" "$V/Mods/"; cp "$H/config_menu.json" "$V/config.json"
stop() { pwsh -NoProfile -File "$H/stop.ps1" "$V"; }; trap stop EXIT
cd "$T"; A=$(date +%s); opt=(); [ -n "$2" ] && opt=(-steamworkshopfolder "$2")
./dotnet/dotnet.exe tModLoader.dll -tmlsavedirectory "$V" "${opt[@]}" > "$C" 2>&1 &
G=$!; r="時間切れ"; size=0; still=0
while [ $(( $(date +%s) - A )) -lt 400 ]; do
  sleep 1; n=$(stat -c %s "$C"); if [ "$n" = "$size" ]; then still=$((still+1)); else still=0; size=$n; fi
  if grep -qi 'Mod Load Completed' "$C"; then sleep 5; r="読み込み完了"; kill -0 $G 2>/dev/null || r="完了後に終了"; break; fi
  if grep -qE 'Fatal Error|FATAL|Abnormal Mod States|An error occurred while loading|Disabling Mod' "$C"; then sleep 2; r="エラーまたは確認画面"; break; fi
  kill -0 $G 2>/dev/null || { r="途中で終了"; break; }
  [ $still -ge 75 ] && { r="75秒間ログが進まない"; break; }
done
echo "== $r $(( $(date +%s) - A ))秒"
grep -nE 'Selected FortPlusTama|Mod Load Completed|Fatal|/ERROR|Disabling|Abnormal' "$C" | cut -c1-240 | head -30
