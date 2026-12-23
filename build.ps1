$ErrorActionPreference = 'Stop'
$project = $PSScriptRoot
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'The .NET Framework 4.x C# compiler is required.' }
$output = Join-Path $project 'artifacts\build'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$source = @(Get-ChildItem -LiteralPath (Join-Path $project 'src') -Filter '*.cs' -File | Select-Object -ExpandProperty FullName)
$args = @('/nologo','/target:winexe','/optimize+','/platform:anycpu','/langversion:5',('/out:' + (Join-Path $output 'Still.exe')),('/win32manifest:' + (Join-Path $project 'app.manifest')),'/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Runtime.Serialization.dll')
$icon = Join-Path $project 'still.ico'
$args += '/r:System.Xml.dll'; $args += '/highentropyva+'
if (Test-Path -LiteralPath $icon) { $args += '/win32icon:' + $icon; $args += '/resource:' + $icon + ',Still.AppIcon' }
$args += '/resource:' + (Join-Path $project 'still-icon.png') + ',Still.AppLogo'
& $compiler @args @source
if ($LASTEXITCODE -ne 0) { throw 'Application compilation failed.' }
$testArgs = @('/nologo','/target:exe','/optimize+','/langversion:5',('/out:' + (Join-Path $output 'Still.Tests.exe')),'/r:System.dll','/r:System.Core.dll','/r:System.Runtime.Serialization.dll',(Join-Path $project 'src\Core.cs'),(Join-Path $project 'tests\CoreTests.cs'))
$testArgs += '/r:System.Xml.dll'
& $compiler @testArgs
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
$integrationArgs = @('/nologo','/target:exe','/optimize+','/langversion:5','/main:Still.IntegrationTests',('/out:' + (Join-Path $output 'Still.IntegrationTests.exe')),'/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Runtime.Serialization.dll')
$integrationArgs += '/r:System.Xml.dll'; $integrationArgs += '/resource:' + $icon + ',Still.AppIcon'; $integrationArgs += '/resource:' + (Join-Path $project 'still-icon.png') + ',Still.AppLogo'
& $compiler @integrationArgs @source (Join-Path $project 'tests\IntegrationTests.cs')
if ($LASTEXITCODE -ne 0) { throw 'Integration test compilation failed.' }
Write-Output (Join-Path $output 'Still.exe')
