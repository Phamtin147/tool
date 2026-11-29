# Shared loader for SebLab.cs (C# 5 / .NET Framework 4.8 compatible)
if (-not ('SebLab.Api' -as [type])) {
    $src = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'SebLab.cs') -Raw -Encoding UTF8
    Add-Type -TypeDefinition $src -Language CSharp -ReferencedAssemblies System.Drawing
}
