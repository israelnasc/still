# Filesystem checks shared by the installer and its isolated tests.
function Get-StillPrivateAcl([bool]$Directory) {
    $acl = if ($Directory) { New-Object System.Security.AccessControl.DirectorySecurity } else { New-Object System.Security.AccessControl.FileSecurity }
    $acl.SetAccessRuleProtection($true, $false)
    $owner = [Security.Principal.WindowsIdentity]::GetCurrent().User
    $acl.SetOwner($owner)
    foreach ($sid in @($owner, (New-Object Security.Principal.SecurityIdentifier 'S-1-5-18'), (New-Object Security.Principal.SecurityIdentifier 'S-1-5-32-544'))) {
        if ($Directory) { $rule = New-Object Security.AccessControl.FileSystemAccessRule($sid, 'FullControl', 'ContainerInherit,ObjectInherit', 'None', 'Allow') }
        else { $rule = New-Object Security.AccessControl.FileSystemAccessRule($sid, 'FullControl', 'Allow') }
        $acl.AddAccessRule($rule)
    }
    return $acl
}

function Assert-StillNoReparse([string]$Path) {
    $item = Get-Item -LiteralPath $Path -Force -ErrorAction SilentlyContinue
    while ($null -ne $item) {
        if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) { throw "Linked installation paths are not supported: $($item.FullName)" }
        $item = if ($item -is [IO.DirectoryInfo]) { $item.Parent } else { $item.Directory }
    }
}

function Assert-StillInstallParent([string]$Target) {
    $full = [IO.Path]::GetFullPath($Target).TrimEnd('\')
    if ($full -eq [IO.Path]::GetPathRoot($full).TrimEnd('\')) { throw 'Choose a dedicated application folder, not a drive root.' }
    if ($full.StartsWith('\\')) { throw 'Network and device installation paths are not supported.' }
    $drive = New-Object IO.DriveInfo ([IO.Path]::GetPathRoot($full))
    if ($drive.DriveType -eq [IO.DriveType]::Network -or $drive.DriveFormat -ne 'NTFS') { throw 'A local NTFS installation drive is required.' }
    $parent = [IO.Directory]::GetParent($full)
    while ($null -ne $parent -and !(Test-Path -LiteralPath $parent.FullName)) { $parent = $parent.Parent }
    if ($null -eq $parent) { throw 'The installation parent could not be resolved.' }
    Assert-StillNoReparse $parent.FullName
    $trusted = @([Security.Principal.WindowsIdentity]::GetCurrent().User.Value, 'S-1-5-18', 'S-1-5-32-544')
    while ($null -ne $parent) {
        $acl = Get-Acl -LiteralPath $parent.FullName
        foreach ($rule in $acl.GetAccessRules($true, $true, [Security.Principal.SecurityIdentifier])) {
            if ($rule.AccessControlType -ne 'Allow' -or ($rule.PropagationFlags -band [Security.AccessControl.PropagationFlags]::InheritOnly) -ne 0 -or $rule.IdentityReference.Value -in $trusted) { continue }
            $mask = [int64]$rule.FileSystemRights -band 4294967295
            $danger = 0x000C0040 # Change permissions, take ownership, or delete children.
            if ($null -ne $parent.Parent) { $danger = $danger -bor 0x00010000 } # Rename/delete this ancestor.
            if (($mask -band $danger) -ne 0 -or ($mask -band 0x10000000) -ne 0) { throw "Another Windows account can replace this installation's parent. Choose a private folder or a protected folder directly under the drive root: $($parent.FullName)" }
        }
        $parent = $parent.Parent
    }
}

function Protect-StillDirectory([string]$Path) {
    Assert-StillNoReparse $Path
    $acl = Get-StillPrivateAcl $true
    if (!(Test-Path -LiteralPath $Path)) { $null = [IO.Directory]::CreateDirectory($Path, $acl) }
    else {
        $owner = (Get-Acl -LiteralPath $Path).GetOwner([Security.Principal.SecurityIdentifier]).Value
        if ($owner -ne [Security.Principal.WindowsIdentity]::GetCurrent().User.Value) { throw "The installation folder is not owned by your Windows account: $Path" }
        [IO.Directory]::SetAccessControl($Path, $acl)
    }
}

function Protect-StillFile([string]$Path) {
    Assert-StillNoReparse $Path
    [IO.File]::SetAccessControl($Path, (Get-StillPrivateAcl $false))
}
