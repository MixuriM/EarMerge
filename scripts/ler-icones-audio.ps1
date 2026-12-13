$base='HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\MMDevices\Audio'
$r = foreach($f in 'Render','Capture'){
  foreach($d in Get-ChildItem "$base\$f"){
    $s=Get-ItemProperty $d.PSPath
    if($s.DeviceState -ne 1){continue}
    $p=Get-ItemProperty "$($d.PSPath)\Properties"
    [pscustomobject]@{Fluxo=$f; Nome=$p.'{a45c254e-df1c-4efd-8020-67d146a850e0},2'; Placa=$p.'{b3f8fa53-0004-438e-9003-51a46e139bfc},6'; IconPath=$p.'{259abffc-50a7-47ce-af08-68c9a7d73366},12'; FormFactor=$p.'{1da5d803-d492-4edd-8c23-e0c0ffee7f0e},0'}
  }
}
$r | Format-List
