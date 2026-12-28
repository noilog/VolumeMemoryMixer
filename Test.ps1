param([string]$Compiler)
$ErrorActionPreference='Stop'
& "$PSScriptRoot\Build.ps1" -Test -Compiler $Compiler
Push-Location "$PSScriptRoot\artifacts"
try {
    foreach($case in 'recovery','updates','shortcut','languages','guide','menus','traymenus','settings','menus --english','settings --english'){
        $params=$case.Split(' ')
        & .\Check.exe @params
        if($LASTEXITCODE){throw "Failed: $case"}
        Write-Output "Completed $case"
    }
} finally {Pop-Location}
