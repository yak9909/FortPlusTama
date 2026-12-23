#!/bin/bash
# 実機の自動テスト。使い方: run.sh <作業フォルダ> [玉の番号をカンマ区切り]
# 隔離した保存先でゲームを起動し、クラッシュ・停止をすぐ検知して、原因と結果を表示する。
W="$1"; export TAMA_IDS="$2"; H="$(cd "$(dirname "$0")" && pwd -W)"; T="E:/SteamLibrary/steamapps/common/tModLoader"; L="$T/tModLoader-Logs/client.log"
stop() { pwsh -NoProfile -File "$H/stop.ps1" "$W/save"; }
stop; trap stop EXIT
mkdir -p "$W/empty" "$W/src" "$W/out" "$W/save/Mods"; rm -rf "$W/src/FortPlusTama" "$W/out"/*
cp -r "$H/../../FortPlusTama" "$W/src/"; rm -rf "$W/src/FortPlusTama/obj" "$W/src/FortPlusTama/bin"; cp "$H/SelfTest.cs" "$W/src/FortPlusTama/"
( cd "$W/src/FortPlusTama" && dotnet build -c Release "-p:ExtraBuildModFlags=-tmlsavedirectory $W/save" > "$W/build.txt" 2>&1 ) || { echo "ビルド失敗"; grep -E 'error' "$W/build.txt" | sort -u; exit 1; }
# 初回起動は設定がないと画面が出るまでに止まることがあるので、一度動いた設定（TAMA_CONFIG）を写しておく
[ -n "$TAMA_CONFIG" ] && cp "$TAMA_CONFIG" "$W/save/config.json"
echo '["FortPlusTama"]' > "$W/save/Mods/enabled.json"
cd "$T"; A=$(date +%s)
TAMA_TEST_OUT="$W/out" ./dotnet/dotnet.exe tModLoader.dll -tmlsavedirectory "$W/save" -steamworkshopfolder "$W/empty" > "$W/console.txt" 2>&1 &
G=$!; last=""; still=0; end=""
while kill -0 $G 2>/dev/null; do
  sleep 1; now=$(cat "$W/out/heartbeat.txt" 2>/dev/null)
  if grep -qs 'Fatal Error\|FATAL' "$W/console.txt"; then end="クラッシュ"; break; fi
  if [ "$now" = "$last" ]; then still=$((still+1)); else still=0; last="$now"; fi
  lim=30; [ -z "$now" ] && lim=120
  if [ $still -ge $lim ]; then end="停止（${lim}秒進まない）"; break; fi
  if [ $(( $(date +%s) - A )) -gt 400 ]; then end="時間切れ"; break; fi
done
if [ -n "$end" ]; then stop; fi
[ -z "$end" ] && ! grep -qs "^DONE" "$W/out/result.txt" && end="途中で終了（DONE がない）"
echo "== ${end:-正常終了} $(( $(date +%s) - A ))秒  最後の状態: $last"
[ -n "$end" ] && { grep -n -m1 -A14 'Fatal Error' "$W/console.txt" || tail -5 "$W/console.txt"; } | cut -c1-260
echo "== MOD 内の例外"; grep -A6 'Exception' "$W/console.txt" | grep -B3 -A3 'FortPlusTama\.' | sort | uniq -c | sort -rn | head -20 | cut -c1-260
echo "== 結果"; cat "$W/out/result.txt"
