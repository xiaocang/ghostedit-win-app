Set-StrictMode -Version Latest

function Resolve-GhostEditVersion {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory)]
        [ValidateNotNullOrEmpty()]
        [string] $Tag,

        [switch] $ForReleaseTag
    )

    $match = [regex]::Match($Tag, '\Av(?<major>0|[1-9][0-9]*)\.(?<minor>0|[1-9][0-9]*)\.(?<patch>0|[1-9][0-9]*)(?:-(?<pre>(?:0|[1-9][0-9]*|[0-9A-Za-z-]*[A-Za-z-][0-9A-Za-z-]*)(?:\.(?:0|[1-9][0-9]*|[0-9A-Za-z-]*[A-Za-z-][0-9A-Za-z-]*))*))?\z')
    if (-not $match.Success) {
        throw "Invalid version tag '$Tag'. Expected vMAJOR.MINOR.PATCH with an optional SemVer prerelease suffix."
    }

    $prerelease = $match.Groups['pre']
    if ($ForReleaseTag -and $prerelease.Success -and $prerelease.Value -cnotmatch '\Arc[0-9]+\z') {
        throw "Invalid release tag '$Tag'. Expected vMAJOR.MINOR.PATCH or vMAJOR.MINOR.PATCH-rcN."
    }

    $partStrings = @($match.Groups['major'].Value, $match.Groups['minor'].Value, $match.Groups['patch'].Value)
    if ($partStrings | Where-Object { $_.Length -gt 5 -or [int]$_ -gt 65535 }) {
        throw "Version tag '$Tag' exceeds the Windows version limit (each numeric component must be 0–65535)."
    }
    $parts = @($partStrings | ForEach-Object { [int]::Parse($_, [Globalization.CultureInfo]::InvariantCulture) })

    [pscustomobject]@{
        Tag = $Tag
        Version = $Tag.Substring(1)
        BaseVersion = "$($parts[0]).$($parts[1]).$($parts[2])"
        IsPrerelease = $prerelease.Success
    }
}

function Find-GhostEditIscc {
    [CmdletBinding()]
    param([string] $IsccPath)

    if (-not [string]::IsNullOrWhiteSpace($IsccPath)) {
        if (-not (Test-Path -LiteralPath $IsccPath -PathType Leaf)) {
            throw "Inno Setup 6 compiler (ISCC.exe) was not found at the explicit -IsccPath '$IsccPath'."
        }
        return (Resolve-Path -LiteralPath $IsccPath).Path
    }

    $candidates = [Collections.Generic.List[string]]::new()
    if (-not [string]::IsNullOrWhiteSpace($env:INNO_SETUP_ISCC)) { $candidates.Add($env:INNO_SETUP_ISCC) }
    if (-not [string]::IsNullOrWhiteSpace($env:ProgramFiles)) {
        $candidates.Add((Join-Path $env:ProgramFiles 'Inno Setup 6\ISCC.exe'))
    }
    if (-not [string]::IsNullOrWhiteSpace(${env:ProgramFiles(x86)})) {
        $candidates.Add((Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6\ISCC.exe'))
    }
    $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
    if ($null -ne $command) { $candidates.Add($command.Source) }

    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) {
            return (Resolve-Path -LiteralPath $candidate).Path
        }
    }
    throw "Inno Setup 6 compiler (ISCC.exe) was not found. Install Inno Setup 6 or pass -IsccPath / set INNO_SETUP_ISCC; no software was installed automatically."
}

Export-ModuleMember -Function Resolve-GhostEditVersion, Find-GhostEditIscc
