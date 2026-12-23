# テスト用の保存先で起動したゲームだけを閉じる。普段の tModLoader には触れない。
param([string]$Save)
$k = $Save.Replace('\','/')
Get-CimInstance Win32_Process -Filter "Name='dotnet.exe'" |
  Where-Object { $_.CommandLine -and $_.CommandLine.Replace('\','/').Contains("-tmlsavedirectory $k") -and $_.CommandLine -notmatch ' -build ' } |
  ForEach-Object { Stop-Process -Id $_.ProcessId -Force -Confirm:$false; "閉じた: $($_.ProcessId)" }
