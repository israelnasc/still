param([string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Programs\Still'), [string]$PreviousInstallDirectory = '')
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'install-security.ps1')
$target = [IO.Path]::GetFullPath($InstallDirectory)
Assert-StillInstallParent $target
Assert-StillNoReparse $target
$binary = Join-Path $PSScriptRoot 'artifacts\build\Still.exe'
if (!(Test-Path -LiteralPath $binary)) { throw 'Run build.ps1 first.' }
$exe = Join-Path $target 'Still.exe'
$programs = Join-Path ([Environment]::GetFolderPath('Programs')) 'Still'
$links = @((Join-Path ([Environment]::GetFolderPath('Desktop')) 'Still.lnk'), (Join-Path $programs 'Still.lnk'))
$wsh = New-Object -ComObject WScript.Shell
$previousExe = if ($PreviousInstallDirectory) { Join-Path ([IO.Path]::GetFullPath($PreviousInstallDirectory)) 'Still.exe' } else { '' }
foreach ($link in $links) {
    if (Test-Path -LiteralPath $link) {
        $existing = $wsh.CreateShortcut($link)
        if ($existing.TargetPath -ne $exe -and $existing.TargetPath -ne $previousExe) { throw "A shortcut named Still already points somewhere else: $link" }
    }
}
$documents = @('README.md','RESEARCH.md','AUDIT.md','SECURITY.md','SECURITY-REVIEW.md')
$known = @('Still.exe','Still.ico') + $documents
if (Test-Path -LiteralPath $target) {
    foreach ($item in Get-ChildItem -LiteralPath $target -Force) { if ($item.Name -notin $known -or $item.PSIsContainer) { throw 'Choose a dedicated Still folder without unrelated files.' }; Assert-StillNoReparse $item.FullName }
}
Protect-StillDirectory $target
New-Item -ItemType Directory -Path $programs -Force | Out-Null
Copy-Item -LiteralPath $binary -Destination $exe -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'still.ico') -Destination (Join-Path $target 'Still.ico') -Force
foreach ($document in $documents) { Copy-Item -LiteralPath (Join-Path $PSScriptRoot $document) -Destination (Join-Path $target $document) -Force }
foreach ($file in $known) { Protect-StillFile (Join-Path $target $file) }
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
