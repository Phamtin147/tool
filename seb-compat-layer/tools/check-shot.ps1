. .\lib\SebLab.ps1
[void][SebLab.Api]::SetProcessDpiAwarenessContext([IntPtr](-4))
"=== cửa sổ SEB + affinity ==="
$target=[IntPtr]::Zero; $area=0
foreach($h in [SebLab.Api]::TopWindows($false)){
  $t=[SebLab.Api]::Text($h); if(-not $t){continue}
  $p=[SebLab.Api]::Pid($h); $pr=Get-Process -Id $p -ErrorAction SilentlyContinue
  if($pr.Name -notmatch 'SafeExam'){continue}
  $aff=0; [void][SebLab.Api]::GetWindowDisplayAffinity($h,[ref]$aff)
  $r=New-Object SebLab.Api+RECT; [void][SebLab.Api]::GetWindowRect($h,[ref]$r)
  $a=($r.Right-$r.Left)*($r.Bottom-$r.Top)
  "  pid=$p '$t' affinity=$aff  $($r.Right-$r.Left)x$($r.Bottom-$r.Top)"
  if($a -gt $area){ $area=$a; $target=$h }
}
if($target -eq [IntPtr]::Zero){ "không có cửa sổ SEB (chưa mở đề?)"; return }
"=== chụp cửa sổ lớn nhất ==="
$r=New-Object SebLab.Api+RECT; [void][SebLab.Api]::GetWindowRect($target,[ref]$r)
$bmp=[SebLab.Api]::Screen($r.Left,$r.Top,($r.Right-$r.Left),($r.Bottom-$r.Top))
$d=0; $l=[SebLab.Api]::Luma($bmp,[ref]$d)
"luma=$([math]::Round($l,1))  colors=$d"
$out="$env:TEMP\sebshots\check_$(Get-Date -Format 'HHmmss').png"
[SebLab.Api]::SavePng($bmp,$out); $bmp.Dispose()
"saved: $out"
