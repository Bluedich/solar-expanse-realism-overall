param(
    [string]$Mode = "search",       # search | type | method | strings | callers
    [string]$Pattern = "",
    [string]$TypeName = "",
    [string]$MethodName = "",
    [string]$Assembly = ""          # other DLL to read (default: the game's Assembly-CSharp.dll)
)
$game = (Resolve-Path "$PSScriptRoot\..\..").Path   # tools\ -> BepInEx\ -> the game folder
[void][System.Reflection.Assembly]::Load([System.IO.File]::ReadAllBytes("$game\BepInEx\core\Mono.Cecil.dll"))
if (-not $Assembly) { $Assembly = "$game\Solar Expanse_Data\Managed\Assembly-CSharp.dll" }
$asm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($Assembly)
$types = New-Object System.Collections.Generic.List[object]
function Add-Types($t) { $types.Add($t); foreach ($n in $t.NestedTypes) { Add-Types $n } }
foreach ($t in $asm.MainModule.Types) { Add-Types $t }

function Dump-Method($m) {
    "  METHOD " + $m.FullName
    if ($m.HasBody) {
        foreach ($i in $m.Body.Instructions) {
            $op = $i.Operand
            if ($op -is [Mono.Cecil.Cil.Instruction]) { $op = "IL_" + $op.Offset.ToString("x4") }
            "    IL_{0:x4} {1} {2}" -f $i.Offset, $i.OpCode, $op
        }
    }
}

switch ($Mode) {
    "search" {
        # type / member names matching pattern
        foreach ($t in $types) {
            if ($t.FullName -match $Pattern) { "TYPE  " + $t.FullName }
            foreach ($f in $t.Fields) { if ($f.Name -match $Pattern) { "FIELD " + $t.FullName + " :: " + $f.FieldType.Name + " " + $f.Name } }
            foreach ($p in $t.Properties) { if ($p.Name -match $Pattern) { "PROP  " + $t.FullName + " :: " + $p.PropertyType.Name + " " + $p.Name } }
            foreach ($m in $t.Methods) { if ($m.Name -match $Pattern) { "METH  " + $t.FullName + " :: " + $m.Name + "(" + (($m.Parameters | ForEach-Object { $_.ParameterType.Name + " " + $_.Name }) -join ", ") + ")" } }
        }
    }
    "type" {
        foreach ($t in $types) {
            if ($t.FullName -eq $TypeName) {
                "TYPE " + $t.FullName + " : " + $t.BaseType
                foreach ($f in $t.Fields) { "  FIELD " + ($(if ($f.IsStatic) {"static "} else {""})) + $f.FieldType.FullName + " " + $f.Name }
                foreach ($p in $t.Properties) { "  PROP  " + $p.PropertyType.FullName + " " + $p.Name }
                foreach ($m in $t.Methods) { "  METH  " + $m.ReturnType.Name + " " + $m.Name + "(" + (($m.Parameters | ForEach-Object { $_.ParameterType.Name + " " + $_.Name }) -join ", ") + ")" }
            }
        }
    }
    "method" {
        foreach ($t in $types) {
            if ($t.FullName -eq $TypeName) {
                foreach ($m in $t.Methods) { if ($m.Name -match $MethodName) { Dump-Method $m } }
            }
        }
    }
    "strings" {
        # methods containing ldstr matching pattern
        foreach ($t in $types) { foreach ($m in $t.Methods) { if ($m.HasBody) {
            foreach ($i in $m.Body.Instructions) {
                if ($i.OpCode.Code -eq [Mono.Cecil.Cil.Code]::Ldstr -and ([string]$i.Operand) -match $Pattern) { $m.FullName + "  ->  " + $i.Operand }
            } } } }
    }
    "callers" {
        # methods whose IL references a member whose full name matches pattern
        foreach ($t in $types) { foreach ($m in $t.Methods) { if ($m.HasBody) {
            $hits = @()
            foreach ($i in $m.Body.Instructions) {
                if ($i.Operand -is [Mono.Cecil.MemberReference] -and $i.Operand.FullName -match $Pattern) { $hits += $i.Operand.FullName }
            }
            if ($hits.Count) { $m.FullName + "`n      " + (($hits | Sort-Object -Unique) -join "`n      ") }
        } } }
    }
}
