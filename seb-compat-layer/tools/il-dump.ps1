# il-dump.ps1 - dump IL of methods whose name matches a pattern inside a SEB assembly.
param(
    [string]$Assembly = 'C:\Program Files\SafeExamBrowser\Application\SafeExamBrowser.Monitoring.dll',
    [string]$TypeMatch = 'Remote',
    [string]$MethodMatch = 'IsRemoteSession'
)
$ErrorActionPreference = 'Stop'
$dir = Split-Path $Assembly
$onResolve = [System.ResolveEventHandler]{
    param($s, $e)
    $n = ($e.Name -split ',')[0] + '.dll'
    $p = Join-Path $dir $n
    if (Test-Path $p) { return [Reflection.Assembly]::LoadFrom($p) }
    return $null
}
[AppDomain]::CurrentDomain.add_AssemblyResolve($onResolve)
$asm = [Reflection.Assembly]::LoadFrom($Assembly)

$types = $null
try { $types = $asm.GetTypes() } catch [Reflection.ReflectionTypeLoadException] { $types = $_.Exception.Types | Where-Object { $_ } }

$targets = $types | Where-Object { $_.FullName -match $TypeMatch }
foreach ($t in $targets) {
    "TYPE $($t.FullName)"
    $flags = [Reflection.BindingFlags]'Public,NonPublic,Instance,Static,DeclaredOnly'
    foreach ($m in $t.GetMethods($flags)) {
        if ($m.Name -notmatch $MethodMatch) { continue }
        "  METHOD $($m.Name) : $($m.ReturnType.Name)"
        $body = $m.GetMethodBody()
        if (-not $body) { "    (no body)"; continue }
        $il = $body.GetILAsByteArray()
        "    IL bytes: " + (($il | ForEach-Object { $_.ToString('X2') }) -join ' ')
        # resolve member tokens referenced by call/callvirt/newobj/ldsfld/ldfld
        for ($i = 0; $i -lt $il.Length - 4; $i++) {
            $op = $il[$i]
            if ($op -in 0x28,0x6F,0x73,0x7B,0x7E,0x28,0x72) {
                $tok = [BitConverter]::ToInt32($il, $i + 1)
                try {
                    $mem = $t.Module.ResolveMember($tok, $t.GetGenericArguments(), $null)
                    if ($mem) {
                        $kind = $mem.MemberType
                        $decl = if ($mem.DeclaringType) { $mem.DeclaringType.Name } else { '' }
                        "    [$($i.ToString('X3'))] op=0x$($op.ToString('X2')) -> $kind : $decl.$($mem.Name)"
                    }
                } catch { }
            }
        }
    }
}
[AppDomain]::CurrentDomain.remove_AssemblyResolve($onResolve)
