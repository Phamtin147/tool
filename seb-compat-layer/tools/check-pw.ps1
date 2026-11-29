. .\lib\SebLab.ps1
[void][SebLab.Api]::SetProcessDpiAwarenessContext([IntPtr](-4))
$h=[IntPtr]::Zero
foreach($w in [SebLab.Api]::TopWindows($false)){
  if([SebLab.Api]::Text($w) -like '*FPT EDUCATION*'){ $h=$w; break }
}
if($h -eq [IntPtr]::Zero){ "không thấy cửa sổ đề"; return }
"target: '$([SebLab.Api]::Text($h))'"
$b1=[SebLab.Api]::PrintWin($h,$true)   # PW_RENDERFULLCONTENT
$d1=0; $l1=[SebLab.Api]::Luma($b1,[ref]$d1)
"printwindow-full: luma=$([math]::Round($l1,1)) colors=$d1"
$b2=[SebLab.Api]::PrintWin($h,$false)
$d2=0; $l2=[SebLab.Api]::Luma($b2,[ref]$d2)
"printwindow:      luma=$([math]::Round($l2,1)) colors=$d2"
$out="$env:TEMP\sebshots\pw_$(Get-Date -Format 'HHmmss').png"
if($d1 -ge $d2){ [SebLab.Api]::SavePng($b1,$out) } else { [SebLab.Api]::SavePng($b2,$out) }
$b1.Dispose(); $b2.Dispose()
"saved: $out"
