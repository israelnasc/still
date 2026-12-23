$ErrorActionPreference = 'Stop'
. (Join-Path (Split-Path $PSScriptRoot) 'install-security.ps1')
$root = 'D:\Still-security-audit-' + [Guid]::NewGuid().ToString('N')
$link = Join-Path $root 'junction'
$passed = 0
function Assert([bool]$Value, [string]$Message) { if (!$Value) { throw $Message }; $script:passed++; Write-Output "PASS $Message" }
function Refused([scriptblock]$Action, [string]$Message) { $blocked = $false; try { & $Action } catch { $blocked = $true }; Assert $blocked $Message }
try {
    Assert-StillInstallParent $root
    Protect-StillDirectory $root
    $trusted = @([Security.Principal.WindowsIdentity]::GetCurrent().User.Value, 'S-1-5-18', 'S-1-5-32-544')
    $acl = Get-Acl -LiteralPath $root
    Assert $acl.AreAccessRulesProtected 'Private application folder blocks inherited broad permissions'
    foreach ($rule in $acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])) { Assert ($rule.IdentityReference.Value -in $trusted) 'Only owner, SYSTEM, and Administrators have an application-folder grant' }
    $file = Join-Path $root 'example.exe'; [IO.File]::WriteAllText($file, 'permission test, not an executable')
    Protect-StillFile $file
    Assert (Get-Acl -LiteralPath $file).AreAccessRulesProtected 'Application file permissions are protected explicitly'
    Assert-StillInstallParent (Join-Path $root 'safe-child')
    $unsafe = Join-Path $root 'unsafe'; $null = New-Item -ItemType Directory -Path $unsafe
    $unsafeAcl = Get-Acl -LiteralPath $unsafe
    $everyone = New-Object Security.Principal.SecurityIdentifier 'S-1-1-0'
    $unsafeAcl.AddAccessRule((New-Object Security.AccessControl.FileSystemAccessRule($everyone, 'Modify', 'Allow')))
    Set-Acl -LiteralPath $unsafe -AclObject $unsafeAcl
    Refused { Assert-StillInstallParent (Join-Path $unsafe 'app') } 'Writable and replaceable ancestor folders are refused'
    Refused { Assert-StillInstallParent 'D:\' } 'A drive root cannot be used as the application folder'
    Refused { Assert-StillInstallParent '\\invalid-test-server\share\Still' } 'Network installation paths are refused before filesystem access'
    $destination = Join-Path $root 'junction-target'; $null = New-Item -ItemType Directory -Path $destination
    $null = New-Item -ItemType Junction -Path $link -Target $destination
    Refused { Assert-StillNoReparse $link } 'A linked application directory is refused'
    Refused { Assert-StillInstallParent (Join-Path $link 'nested') } 'A linked ancestor directory is refused'
    Write-Output "RESULT: $passed installer security checks passed"
}
finally {
    if (Test-Path -LiteralPath $link) { [IO.Directory]::Delete($link) }
    $full = [IO.Path]::GetFullPath($root)
    if ([IO.Path]::GetDirectoryName($full) -ne 'D:\' -or !$full.StartsWith('D:\Still-security-audit-', [StringComparison]::OrdinalIgnoreCase)) { throw 'Refusing unsafe test cleanup.' }
    if (Test-Path -LiteralPath $full) { Remove-Item -LiteralPath $full -Recurse -Force }
}
