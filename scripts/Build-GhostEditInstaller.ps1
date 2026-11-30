[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $VersionTag,
    [string] $OutputDirectory = '.artifacts\release',
    [string] $Publisher = $env:GHOSTEDIT_PUBLISHER,
    [string] $IsccPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'GhostEdit.Build.psm1') -Force

function Assert-StrictDescendant([string] $Candidate, [string] $Parent, [string] $Description) {
    $parentPath = [IO.Path]::GetFullPath($Parent).TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar)
    $candidatePath = [IO.Path]::GetFullPath($Candidate).TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar)
    if (-not $candidatePath.StartsWith($parentPath + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw "$Description must be a strict child of '$parentPath'; refusing '$candidatePath'."
    }
}

function Assert-NoReparsePoints([string] $Path, [switch] $IncludeDescendants) {
    $fullPath = [IO.Path]::GetFullPath($Path)
    $cursor = $fullPath
    while ($true) {
        if (Test-Path -LiteralPath $cursor) {
            $item = Get-Item -LiteralPath $cursor -Force
            if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0) {
                throw "Refusing a reparse point in a path that may be cleaned or written: $cursor"
            }
        }
        if ($cursor.Equals($script:repoRoot, [StringComparison]::OrdinalIgnoreCase)) { break }
        $parent = [IO.Directory]::GetParent($cursor)
        if ($null -eq $parent -or -not $cursor.StartsWith($script:repoRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
            throw "Path escaped the repository root during safety validation: $cursor"
        }
        $cursor = $parent.FullName
    }
    if ($IncludeDescendants -and (Test-Path -LiteralPath $fullPath -PathType Container)) {
        $links = @(Get-ChildItem -LiteralPath $fullPath -Force -Recurse -ErrorAction Stop |
            Where-Object { ($_.Attributes -band [IO.FileAttributes]::ReparsePoint) -ne 0 })
        if ($links.Count -gt 0) { throw "Refusing to recursively clean a tree containing reparse points: $fullPath" }
    }
}

function Copy-TreeFiles([string] $SourceRoot, [string] $DestinationRoot) {
    New-Item -ItemType Directory -Path $DestinationRoot -Force | Out-Null
    Get-ChildItem -LiteralPath $SourceRoot -File -Recurse -Force |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
        ForEach-Object {
            $relative = [IO.Path]::GetRelativePath($SourceRoot, $_.FullName)
            $destination = Join-Path $DestinationRoot $relative
            New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
            Copy-Item -LiteralPath $_.FullName -Destination $destination -Force
        }
}

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$script:repoRoot = $repoRoot
$version = Resolve-GhostEditVersion -Tag $VersionTag
$outputCandidate = if ([IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory } else { Join-Path $repoRoot $OutputDirectory }
$artifactsRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot '.artifacts'))
$outputFullPath = [IO.Path]::GetFullPath($outputCandidate)
Assert-StrictDescendant -Candidate $outputFullPath -Parent $artifactsRoot -Description 'OutputDirectory'
Assert-NoReparsePoints -Path $outputFullPath
$iscc = Find-GhostEditIscc -IsccPath $IsccPath
New-Item -ItemType Directory -Path $outputFullPath -Force | Out-Null
$outputFullPath = (Resolve-Path -LiteralPath $outputFullPath).Path
Assert-StrictDescendant -Candidate $outputFullPath -Parent $artifactsRoot -Description 'Resolved OutputDirectory'
Assert-NoReparsePoints -Path $outputFullPath

$tagSlug = $version.Tag
$setupPath = Join-Path $outputFullPath "GhostEdit-$tagSlug-x64-setup.exe"
$checksumPath = "$setupPath.sha256"
$stageRoot = Join-Path $outputFullPath '_installer-stage'
$publishDirectory = Join-Path $stageRoot 'publish'
$payloadDirectory = Join-Path $stageRoot 'payload'
foreach ($target in @($setupPath, $checksumPath, $stageRoot, $publishDirectory, $payloadDirectory)) {
    Assert-StrictDescendant -Candidate $target -Parent $outputFullPath -Description 'Installer output/staging path'
    Assert-NoReparsePoints -Path $target
}
if (Test-Path -LiteralPath $stageRoot -PathType Container) {
    Assert-NoReparsePoints -Path $stageRoot -IncludeDescendants
    Remove-Item -LiteralPath $stageRoot -Recurse -Force
}
foreach ($outputFile in @($setupPath, $checksumPath)) {
    if (Test-Path -LiteralPath $outputFile -PathType Container) { throw "Artifact output path is a directory: $outputFile" }
    if (Test-Path -LiteralPath $outputFile) { Remove-Item -LiteralPath $outputFile -Force }
}
New-Item -ItemType Directory -Path $publishDirectory, $payloadDirectory -Force | Out-Null

try {
    $appProject = Join-Path $repoRoot 'src\GhostEdit.App\GhostEdit.App.csproj'
    & dotnet restore $appProject --locked-mode --runtime win-x64
    if ($LASTEXITCODE -ne 0) { throw "Locked app restore failed with exit code $LASTEXITCODE." }
    & dotnet publish $appProject --configuration Release --runtime win-x64 --self-contained true `
        --no-restore --output $publishDirectory -p:Version=$($version.Version) `
        -p:DebugType=None -p:DebugSymbols=false -p:PublishReadyToRun=false
    if ($LASTEXITCODE -ne 0) { throw "Release publish failed with exit code $LASTEXITCODE." }

    $appExe = Join-Path $publishDirectory 'GhostEdit.App.exe'
    if (-not (Test-Path -LiteralPath $appExe -PathType Leaf)) { throw "Publish output lacks GhostEdit.App.exe: $publishDirectory" }
    Assert-NoReparsePoints -Path $publishDirectory -IncludeDescendants
    Assert-NoReparsePoints -Path (Join-Path $repoRoot 'docs\third_party\licenses') -IncludeDescendants
    Assert-NoReparsePoints -Path (Join-Path $repoRoot 'src\ThirdParty\EasyDict') -IncludeDescendants
    Get-ChildItem -LiteralPath $publishDirectory -Force | Copy-Item -Destination $payloadDirectory -Recurse -Force
    Copy-Item -LiteralPath (Join-Path $repoRoot 'THIRD_PARTY_NOTICES.md') -Destination $payloadDirectory -Force
    $payloadDocs = Join-Path $payloadDirectory 'docs'
    New-Item -ItemType Directory -Path $payloadDocs -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\M3_SERVICE_MATRIX.md') -Destination $payloadDocs -Force
    Copy-TreeFiles -SourceRoot (Join-Path $repoRoot 'docs\third_party\licenses') `
        -DestinationRoot (Join-Path $payloadDirectory 'docs\third_party\licenses')
    Copy-TreeFiles -SourceRoot (Join-Path $repoRoot 'src\ThirdParty\EasyDict') `
        -DestinationRoot (Join-Path $payloadDirectory 'Source\ThirdParty\EasyDict')

    $payloadFiles = @(Get-ChildItem -LiteralPath $payloadDirectory -File -Recurse -Force)
    if ($payloadFiles.Count -eq 0) { throw 'Installer payload is empty.' }
    if ($payloadFiles | Where-Object {
        $_.Extension -in @('.pdb', '.user', '.suo') -or
        $_.Name -match '^(settings\.json|\.env(?:\..*)?|.*\.(?:secret|credentials?)\.(?:json|txt))$' -or
        $_.FullName -match '[\\/](?:tests?|tools[\\/]GhostEdit\.UiPreview|previews?)[\\/]'
    }) { throw 'Payload contains symbols, IDE state, tests/previews, settings, or credential files.' }
    foreach ($required in @(
        'GhostEdit.App.exe', 'THIRD_PARTY_NOTICES.md', 'docs\third_party\licenses\EasyDict-LICENSE.txt',
        'docs\third_party\licenses\MAGPIE-MIT-LICENSE.txt',
        'Source\ThirdParty\EasyDict\Easydict.TranslationService\Easydict.TranslationService.csproj'
    )) {
        if (-not (Test-Path -LiteralPath (Join-Path $payloadDirectory $required) -PathType Leaf)) {
            throw "Installer payload is missing required file '$required'."
        }
    }
    if (-not (Test-Path -LiteralPath (Join-Path $payloadDirectory 'GhostEdit.App.runtimeconfig.json') -PathType Leaf)) {
        throw 'Self-contained publish is missing its runtime configuration.'
    }

    $issPath = Join-Path $repoRoot 'installer\GhostEdit.iss'
    if (-not (Test-Path -LiteralPath $issPath -PathType Leaf)) { throw "Installer definition is missing: $issPath" }
    if ($Publisher -match '[\r\n"]') { throw 'Publisher cannot contain line breaks or quotes.' }
    & $iscc /Q "/DAppVersion=$($version.Version)" "/DAppNumericVersion=$($version.BaseVersion).0" `
        "/DVersionTag=$($version.Tag)" "/DAppPublisher=$Publisher" `
        "/DPayloadDir=$payloadDirectory" "/DOutputDir=$outputFullPath" `
        "/DSetupIconPath=$(Join-Path $repoRoot 'src\GhostEdit.App\assets\ghostedit.ico')" $issPath
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed with exit code $LASTEXITCODE." }
    if (-not (Test-Path -LiteralPath $setupPath -PathType Leaf)) { throw "ISCC did not create expected installer: $setupPath" }
    if ((Get-Item -LiteralPath $setupPath).Length -lt 1MB) { throw 'Installer output is unexpectedly small.' }
    $signature = Get-AuthenticodeSignature -LiteralPath $setupPath
    if ($signature.Status.ToString() -ne 'NotSigned') {
        throw "Installer must remain explicitly unsigned; Authenticode status is $($signature.Status)."
    }

    $sha256 = (Get-FileHash -LiteralPath $setupPath -Algorithm SHA256).Hash.ToLowerInvariant()
    "$sha256  $(Split-Path $setupPath -Leaf)`n" | Set-Content -LiteralPath $checksumPath -Encoding ascii -NoNewline
    $checksumText = (Get-Content -LiteralPath $checksumPath -Raw).Trim()
    if ($checksumText -ne "$sha256  $(Split-Path $setupPath -Leaf)") { throw 'Installer SHA256 manifest does not match the setup executable.' }
    Write-Output "Inno Setup x64 installer: $setupPath"
    Write-Output "SHA256: $checksumPath ($sha256)"
} finally {
    if (Test-Path -LiteralPath $stageRoot -PathType Container) {
        Assert-NoReparsePoints -Path $stageRoot -IncludeDescendants
        Remove-Item -LiteralPath $stageRoot -Recurse -Force
    }
}
