. .\lib\SebLab.ps1
[void][SebLab.Api]::SetProcessDpiAwarenessContext([IntPtr](-4))
$h=[IntPtr]::Zero
foreach($w in [SebLab.Api]::TopWindows($false)){
  $t=[SebLab.Api]::Text($w)
  if($t -like '*FPT EDUCATION*'){ $h=$w; break }
}
"target: '$([SebLab.Api]::Text($h))'"
$aff=0; [void][SebLab.Api]::GetWindowDisplayAffinity($h,[ref]$aff); "affinity=$aff"
$r=New-Object SebLab.Api+RECT; [void][SebLab.Api]::GetWindowRect($h,[ref]$r)
$bmp=[SebLab.Api]::Screen($r.Left,$r.Top,($r.Right-$r.Left),($r.Bottom-$r.Top))
$d=0; $l=[SebLab.Api]::Luma($bmp,[ref]$d)
"capture luma=$([math]::Round($l,1)) colors=$d"
$out="$env:TEMP\sebshots\prove_$(Get-Date -Format 'HHmmss').png"
[SebLab.Api]::SavePng($bmp,$out); $bmp.Dispose()
"saved: $out"
