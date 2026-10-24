Set-StrictMode -Version Latest

function Resolve-GhostEditVersion {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [ValidateNotNullOrEmpty()]
        [string] $Tag
    )

    $match = [regex]::Match($Tag, '\Av(?<major>0|[1-9][0-9]*)\.(?<minor>0|[1-9][0-9]*)\.(?<patch>0|[1-9][0-9]*)(?:-(?<pre>(?:0|[1-9][0-9]*|[0-9A-Za-z-]*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9A-Za-z-]*[A-Za-z-][0-9A-Za-z-]*))*))?\z')
    if (-not $match.Success) {
        throw "Invalid version tag '$Tag'. Expected vMAJOR.MINOR.PATCH with an optional SemVer prerelease suffix."
    }

    $partStrings = @($match.Groups['major'].Value, $match.Groups['minor'].Value, $match.Groups['patch'].Value)
    if ($partStrings | Where-Object { $_.Length -gt 5 -or [int]$_ -gt 65535 }) {
        throw "Version tag '$Tag' exceeds the Windows package version limit (each numeric component must be 0–65535)."
    }
    $parts = @($partStrings | ForEach-Object { [int]::Parse($_, [Globalization.CultureInfo]::InvariantCulture) })

    $baseVersion = "$($parts[0]).$($parts[1]).$($parts[2])"
    [pscustomobject]@{
        Tag = $Tag
        Version = $Tag.Substring(1)
        BaseVersion = $baseVersion
        PackageVersion = "$baseVersion.0"
        IsPrerelease = $match.Groups['pre'].Success
    }
}

function Resolve-GhostEditPackageIdentity {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [ValidateSet('Development', 'Store')]
        [string] $Mode,
        [string] $Name,
        [string] $Publisher,
        [string] $PublisherDisplayName
    )

    if ($Mode -eq 'Development') {
        return [pscustomobject]@{
            Name = 'GhostEdit.Windows.Development'
            Publisher = 'CN=GhostEdit Development'
            PublisherDisplayName = 'GhostEdit Development (unsigned, local validation only)'
            IsStoreIdentity = $false
        }
    }

    $missing = @()
    if ([string]::IsNullOrWhiteSpace($Name)) { $missing += 'GHOSTEDIT_STORE_IDENTITY_NAME' }
    if ([string]::IsNullOrWhiteSpace($Publisher)) { $missing += 'GHOSTEDIT_STORE_PUBLISHER' }
    if ([string]::IsNullOrWhiteSpace($PublisherDisplayName)) { $missing += 'GHOSTEDIT_STORE_PUBLISHER_DISPLAY_NAME' }
    if ($missing.Count -gt 0) {
        throw "Store package identity is incomplete. Configure: $($missing -join ', '). No Store upload was created."
    }
    if ($Name -notmatch '^[A-Za-z0-9.-]{3,50}$') {
        throw 'Store identity Name must contain 3–50 letters, digits, dots, or hyphens.'
    }
    if ($Publisher -notmatch '^CN=.+$') {
        throw 'Store Publisher must match the Publisher value assigned to this app in Partner Center (for example, CN=...).'
    }

    [pscustomobject]@{
        Name = $Name
        Publisher = $Publisher
        PublisherDisplayName = $PublisherDisplayName
        IsStoreIdentity = $true
    }
}

function Find-GhostEditMakeAppx {
    [CmdletBinding()]
    param([string] $WindowsKitsRoot)

    if ([string]::IsNullOrWhiteSpace($WindowsKitsRoot)) {
        $WindowsKitsRoot = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    }
    if (-not (Test-Path -LiteralPath $WindowsKitsRoot -PathType Container)) {
        throw "Windows SDK MakeAppx was not found. Install the Windows 10/11 SDK or provide -WindowsKitsRoot. Checked: $WindowsKitsRoot"
    }

    $candidates = @(Get-ChildItem -LiteralPath $WindowsKitsRoot -Directory -ErrorAction SilentlyContinue |
        Where-Object { $_.Name -match '^10\.' } |
        Sort-Object { try { [version]$_.Name } catch { [version]'0.0' } } -Descending |
        ForEach-Object { Join-Path $_.FullName 'x64\makeappx.exe' } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Leaf })
    if ($candidates.Count -eq 0) {
        throw "Windows SDK MakeAppx was not found under '$WindowsKitsRoot'. Install the Windows SDK with x64 packaging tools."
    }
    $candidates[0]
}

Export-ModuleMember -Function Resolve-GhostEditVersion, Resolve-GhostEditPackageIdentity, Find-GhostEditMakeAppx
