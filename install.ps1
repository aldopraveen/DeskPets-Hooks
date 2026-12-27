# Builds the pet, installs it to %USERPROFILE%\.deskpet\app, and starts it.
#   .\install.ps1              app only
#   .\install.ps1 -Hooks       also connect Claude Code and Copilot (backs up your settings first)
#   .\install.ps1 -Uninstall   remove the hooks and the app; keeps your characters and settings
param([switch]$Hooks, [switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$app = Join-Path $env:USERPROFILE '.deskpet\app'
$notify = Join-Path $app 'pet-notify.exe'

function Stop-Pet {
    Get-Process DeskPet -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq "$app\DeskPet.exe" } | Stop-Process
    Start-Sleep -Milliseconds 500
}

if ($Uninstall) {
    Stop-Pet
    if (Test-Path $notify) {
        & $notify uninstall-hooks
        if ($LASTEXITCODE) { throw 'The hooks could not be removed, so the app was left in place.' }
    }
    Remove-ItemProperty 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run' -Name DeskPet -ErrorAction SilentlyContinue
    if (Test-Path $app) { Remove-Item $app -Recurse -Force }
    'Desk Pet is uninstalled.'
    return
}

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue) -or -not (@(dotnet --list-sdks) -match '^(9|[1-9]\d+)\.')) {
    throw 'The .NET SDK, version 9 or later, is needed. Install it with: winget install Microsoft.DotNet.SDK.10'
}
Stop-Pet
# Bundled characters only; your own live in .deskpet\characters.
if (Test-Path "$app\characters") { Remove-Item "$app\characters" -Recurse -Force }
foreach ($project in 'DeskPet', 'PetNotify') {
    dotnet publish "$PSScriptRoot\src\$project" -c Release -o $app --nologo -v q
    if ($LASTEXITCODE) { throw "Building $project failed." }
}
if ($Hooks) {
    & $notify install-hooks
    if ($LASTEXITCODE) { throw 'The hooks were not installed.' }
}
Start-Process "$app\DeskPet.exe"
"Desk Pet is running from $app"
