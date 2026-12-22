$e = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
$perfil = Join-Path $env:TEMP 'minharede-previa'
$i = 1
foreach ($s in 'certo','confirmar','ficha','vermelho','falhou') {
  $out = "$PSScriptRoot\$i-$s.png"
  Start-Process $e -Wait -ArgumentList '--headless','--disable-gpu',"--user-data-dir=$perfil",'--force-device-scale-factor=1.5','--window-size=1280,820','--hide-scrollbars',"--screenshot=$out","file:///C:/Dev/minharede/previas/previa.html#$s,print"
  $i++
}
Get-ChildItem $PSScriptRoot\*.png | Select-Object Name,Length
