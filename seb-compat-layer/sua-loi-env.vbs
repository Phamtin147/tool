Option Explicit
Dim sh, fso, base, inner
Set sh  = CreateObject("Shell.Application")
Set fso = CreateObject("Scripting.FileSystemObject")
base  = fso.GetParentFolderName(WScript.ScriptFullName)
inner = base & "\sua-loi-env-inner.cmd"
sh.ShellExecute "cmd.exe", "/c """ & inner & """", "", "runas", 1
