param([string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\Still'))
$ErrorActionPreference = 'Stop'
$target = [IO.Path]::GetFullPath($InstallDirectory)
$binary = Join-Path $PSScriptRoot 'artifacts\build\Still.exe'
if (!(Test-Path -LiteralPath $binary)) { throw 'Run build.ps1 first.' }
$exe = Join-Path $target 'Still.exe'
$programs = Join-Path ([Environment]::GetFolderPath('Programs')) 'Still'
$links = @((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Still.lnk'), (Join-Path $programs 'Still.lnk'))
$wsh = New-Object -ComObject WScript.Shell
foreach ($link in $links) {
    if (Test-Path -LiteralPath $link) {
        $existing = $wsh.CreateShortcut($link)
        if ($existing.TargetPath -ne $exe) { throw "A shortcut named Still already points somewhere else: $link" }
    }
}
New-Item -ItemType Directory -Path $target -Force | Out-Null
New-Item -ItemType Directory -Path $programs -Force | Out-Null
Copy-Item -LiteralPath $binary -Destination $exe -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'still.ico') -Destination (Join-Path $target 'Still.ico') -Force
foreach ($document in @('README.md','RESEARCH.md','AUDIT.md')) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $document) -Destination (Join-Path $target $document) -Force }
if ((Get-FileHash -LiteralPath $binary).Hash -ne (Get-FileHash -LiteralPath $exe).Hash) { throw 'Installed binary verification failed.' }
foreach ($link in $links) {
    $shortcut = $wsh.CreateShortcut($link)
    $shortcut.TargetPath = $exe
    $shortcut.WorkingDirectory = $target
    $shortcut.IconLocation = (Join-Path $target 'Still.ico') + ',0'
    $shortcut.Description = 'Still - Focus Timer'
    $shortcut.Save()
}
Write-Output "Installed: $exe"
Write-Output $links
