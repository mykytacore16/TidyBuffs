# For the author: builds the mod and puts the file into this folder. .git\hooks\pre-commit runs it when the code has changed.
# The build runs in a neutral folder, because the path of the sources is written into the file.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot; $work = "$env:PUBLIC\TidyBuild-$([guid]::NewGuid().ToString('N').Substring(0, 8))"
try {
    New-Item -ItemType Directory "$work\TidyBuffs", "$work\save\Mods" | Out-Null
    Copy-Item -LiteralPath "$root\..\tModLoader.targets" $work
    Get-ChildItem -LiteralPath $root | Where-Object { $_.Name -notin '.git', '.vs', 'bin', 'obj', 'docs', 'ready' } | Copy-Item -Destination "$work\TidyBuffs" -Recurse
    $log = & dotnet build "$work\TidyBuffs\TidyBuffs.csproj" -c Release "-p:ExtraBuildModFlags=-tmlsavedirectory $($work -replace '\\', '/')/save"
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path "$work\save\Mods\TidyBuffs.tmod")) { $log | Select-Object -Last 15; 'ready: the build failed, nothing packed'; exit 1 }
    Copy-Item "$work\save\Mods\TidyBuffs.tmod" "$PSScriptRoot\TidyBuffs.tmod" -Force
    'ready: TidyBuffs.tmod is up to date'
} finally { Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue }
