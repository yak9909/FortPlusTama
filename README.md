# FORT_PLUSの玉（FortPlusTama）

FORT_PLUS の玉48種類と要塞壁8種類を、Sentry として Terraria に追加する tModLoader の MOD です。

## 遊び方

- 「要塞デザイン」（木材10、ジェル5）を持って左クリックすると、玉と壁を選ぶメニューが開きます。
- 選んだ玉を左クリックで置き、向けたい方向をもう一度左クリックすると、向きが決まります。Shift を押している間は45度刻みです。玉は決めた向きへ撃ち続けます。
- 置いた玉を左クリックすると向きを決め直せます。右クリックで片付けます。
- Ctrl を押しながら置いた物を掴むと、離した所にコピーします。
- 要塞壁は、上に乗れて、下にすり抜けられます。敵弾を受け止めます。
- ボスを倒すたびに、使える玉と壁が増えます。解禁の有無や Sentry 枠の消費量は、設定で変えられます。

## ビルド

tModLoader の場所が違う場合は、`FortPlusTama/FortPlusTama.csproj` の `TMLPath` を変えてください。

```
cd FortPlusTama
dotnet build -c Release
```

`analysis/tools` は、原作から取り出した素材を MOD 用に変換するスクリプトです。原作のデータは、このリポジトリに含まれていません。`analysis/selftest` は、実機の自動試験です。
