# Copies ready\TidyBuffs.tmod into the Mods folder of tModLoader. Runs when "УСТАНОВИТЬ МОД.bat" is opened and after every "Pull origin".
param([switch]$FromPull, [switch]$Hidden, [string]$Mods = "$([Environment]::GetFolderPath('MyDocuments'))\My Games\Terraria\tModLoader\Mods")
$ErrorActionPreference = 'Stop'
if ($env:TIDYBUFFS_TEST_MODS) { $Mods = $env:TIDYBUFFS_TEST_MODS } # for tests: another folder, no windows
if ($FromPull) {
    # GitHub Desktop waits for the end of this script, so the work is done by a second, hidden one
    Start-Process powershell.exe -WindowStyle Hidden -ArgumentList "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Hidden -Mods `"$Mods`""
    exit 0
}
function Say([string]$text, [int]$buttons = 0, [int]$icon = 64) {
    if ($env:TIDYBUFFS_TEST_MODS) { Write-Host $text; return 2 }
    return (New-Object -ComObject WScript.Shell).Popup($text, 0, 'Tidy Buffs', $buttons + $icon + 0x40000)
}
try {
    $root = Split-Path $PSScriptRoot
    # from now on every pull installs the update (in a folder downloaded as ZIP there is nothing to pull)
    $canPull = Test-Path -LiteralPath "$root\.git" -PathType Container
    if ($canPull) {
        New-Item -ItemType Directory -Force "$root\.git\hooks" | Out-Null
        $hook = "$root\.git\hooks\post-merge"
        $text = "#!/bin/sh`n# installs the mod after every pull`n`"`$SYSTEMROOT/System32/WindowsPowerShell/v1.0/powershell.exe`" -NoProfile -ExecutionPolicy Bypass -File ready/install.ps1 -FromPull`nexit 0`n"
        if (-not (Test-Path -LiteralPath $hook) -or (Get-Content -LiteralPath $hook -Raw) -match 'ready/install\.ps1') { [IO.File]::WriteAllText($hook, $text) }
    }
    if (-not (Test-Path -LiteralPath (Split-Path $Mods))) { [void](Say 'Папка tModLoader не найдена. Запусти игру через tModLoader один раз, закрой её и открой установщик ещё раз.' 0 48); exit 1 }
    New-Item -ItemType Directory -Force $Mods | Out-Null

    $source = "$PSScriptRoot\TidyBuffs.tmod"; $target = "$Mods\TidyBuffs.tmod"
    $version = [regex]::Match((Get-Content -LiteralPath "$root\build.txt" -Raw), '(?m)^version\s*=\s*(\S+)').Groups[1].Value
    $auto = if ($canPull) { "`n`nДальше обновления ставятся сами: в GitHub Desktop нажми «Fetch origin», потом «Pull origin»." } else { '' }
    if ((Test-Path -LiteralPath $target) -and (Get-FileHash -LiteralPath $target).Hash -eq (Get-FileHash -LiteralPath $source).Hash) {
        if (-not $Hidden) { [void](Say "Последняя версия ($version) уже стоит.$auto") }
        exit 0
    }
    $new = "$target.new"
    Copy-Item -LiteralPath $source -Destination $new -Force
    while ($true) {
        try { Move-Item -LiteralPath $new -Destination $target -Force; break }
        catch { if ((Say 'Пришло обновление мода, но tModLoader сейчас открыт. Закрой игру и нажми «Повторить».' 5 48) -ne 4) { Remove-Item -LiteralPath $new; exit 1 } }
    }
    $note = "Мод установлен, версия $version. Можно запускать tModLoader."
    $list = "$Mods\enabled.json"
    if (-not (Test-Path -LiteralPath $list) -or (Get-Content -LiteralPath $list -Raw) -notmatch '"TidyBuffs"') { $note += "`n`nВключи мод в игре: «Мастерская» → «Управление модами»." }
    if (-not $Hidden) { $note += $auto }
    [void](Say $note)
} catch { [void](Say "Не получилось установить мод.`n`n$($_.Exception.Message)" 0 16); exit 1 }
