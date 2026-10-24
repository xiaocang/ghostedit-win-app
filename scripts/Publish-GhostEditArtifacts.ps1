[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $VersionTag,
    [Parameter(Mandatory)] [string] $OutputDirectory,
    [ValidateSet('Development', 'Store')] [string] $IdentityMode = 'Development',
    [string] $StoreIdentityName = $env:GHOSTEDIT_STORE_IDENTITY_NAME,
    [string] $StorePublisher = $env:GHOSTEDIT_STORE_PUBLISHER,
    [string] $StorePublisherDisplayName = $env:GHOSTEDIT_STORE_PUBLISHER_DISPLAY_NAME,
    [string] $WindowsKitsRoot
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
Import-Module (Join-Path $PSScriptRoot 'GhostEdit.Build.psm1') -Force

function Copy-VendoredEasyDictSources([string] $DestinationRoot) {
    New-Item -ItemType Directory -Path $DestinationRoot -Force | Out-Null
    Get-ChildItem -LiteralPath $script:vendorSourceRoot -File -Recurse |
        Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
        ForEach-Object {
            $relative = [IO.Path]::GetRelativePath($script:vendorSourceRoot, $_.FullName)
            $destination = Join-Path $DestinationRoot $relative
            New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
            Copy-Item -LiteralPath $_.FullName -Destination $destination -Force
        }
}

function Copy-LicenseFiles([string] $DestinationRoot) {
    New-Item -ItemType Directory -Path $DestinationRoot -Force | Out-Null
    Get-ChildItem -LiteralPath $script:licenseRoot -File -Recurse | ForEach-Object {
        $relative = [IO.Path]::GetRelativePath($script:licenseRoot, $_.FullName)
        $destination = Join-Path $DestinationRoot $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
        Copy-Item -LiteralPath $_.FullName -Destination $destination -Force
    }
}

function Assert-StrictDescendant([string] $Candidate, [string] $Parent, [string] $Description) {
    $parentPath = [IO.Path]::GetFullPath($Parent).TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar)
    $candidatePath = [IO.Path]::GetFullPath($Candidate).TrimEnd([IO.Path]::DirectorySeparatorChar, [IO.Path]::AltDirectorySeparatorChar)
    $prefix = $parentPath + [IO.Path]::DirectorySeparatorChar
    if (-not $candidatePath.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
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

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$script:repoRoot = $repoRoot
$script:vendorSourceRoot = Join-Path $repoRoot 'src\ThirdParty\EasyDict'
$script:licenseRoot = Join-Path $repoRoot 'docs\third_party\licenses'
$version = Resolve-GhostEditVersion -Tag $VersionTag
$identity = Resolve-GhostEditPackageIdentity -Mode $IdentityMode -Name $StoreIdentityName `
    -Publisher $StorePublisher -PublisherDisplayName $StorePublisherDisplayName
$outputCandidate = if ([IO.Path]::IsPathRooted($OutputDirectory)) { $OutputDirectory } else { Join-Path $repoRoot $OutputDirectory }
$outputFullPath = [IO.Path]::GetFullPath($outputCandidate)
$artifactsRoot = [IO.Path]::GetFullPath((Join-Path $repoRoot '.artifacts'))
Assert-StrictDescendant -Candidate $outputFullPath -Parent $artifactsRoot -Description 'OutputDirectory'
Assert-NoReparsePoints -Path $outputFullPath
$makeAppx = Find-GhostEditMakeAppx -WindowsKitsRoot $WindowsKitsRoot
New-Item -ItemType Directory -Path $outputFullPath -Force | Out-Null
$resolvedOutput = (Resolve-Path -LiteralPath $outputFullPath).Path
Assert-StrictDescendant -Candidate $resolvedOutput -Parent $artifactsRoot -Description 'Resolved OutputDirectory'
Assert-NoReparsePoints -Path $resolvedOutput
$outputFullPath = $resolvedOutput
$versionSlug = $version.Tag
$portableZip = Join-Path $outputFullPath "GhostEdit-win-x64-$versionSlug-portable.zip"
$msixPath = Join-Path $outputFullPath "GhostEdit-win-x64-$versionSlug.msix"
$msixUpload = Join-Path $outputFullPath "GhostEdit-win-x64-$versionSlug.msixupload"
$portableChecksums = Join-Path $outputFullPath "GhostEdit-win-x64-$versionSlug-portable.sha256"
$storeChecksums = Join-Path $outputFullPath "GhostEdit-win-x64-$versionSlug-msixupload.sha256"
foreach ($outputFile in @($portableZip, $msixPath, $msixUpload, $portableChecksums, $storeChecksums)) {
    Assert-StrictDescendant -Candidate $outputFile -Parent $outputFullPath -Description 'Artifact output file'
    Assert-NoReparsePoints -Path $outputFile
    if (Test-Path -LiteralPath $outputFile -PathType Container) { throw "Artifact output path is a directory: $outputFile" }
    if (Test-Path -LiteralPath $outputFile) { Remove-Item -LiteralPath $outputFile -Force }
}

$stageRoot = Join-Path $outputFullPath '_stage'
$publishDirectory = Join-Path $stageRoot 'publish'
$portableStage = Join-Path $stageRoot 'portable'
$msixStage = Join-Path $stageRoot 'msix'
$symbolsStage = Join-Path $stageRoot 'symbols'
$unpackDirectory = Join-Path $stageRoot 'msix-verified'
$uploadRoot = Join-Path $stageRoot 'upload'
$verifiedUploadDirectory = Join-Path $stageRoot 'upload-verified'
$stageTargets = @($stageRoot, $publishDirectory, $portableStage, $msixStage, $symbolsStage, $unpackDirectory, $uploadRoot, $verifiedUploadDirectory)
foreach ($target in $stageTargets) {
    Assert-StrictDescendant -Candidate $target -Parent $outputFullPath -Description 'Staging target'
}
Assert-NoReparsePoints -Path $stageRoot -IncludeDescendants
if (Test-Path -LiteralPath $stageRoot) { Remove-Item -LiteralPath $stageRoot -Recurse -Force }
foreach ($target in $stageTargets) {
    New-Item -ItemType Directory -Path $target -Force | Out-Null
}

$appProject = Join-Path $repoRoot 'src\GhostEdit.App\GhostEdit.App.csproj'
& dotnet restore $appProject --locked-mode --runtime win-x64
if ($LASTEXITCODE -ne 0) { throw "Locked app restore failed with exit code $LASTEXITCODE." }
& dotnet publish $appProject --configuration Release --runtime win-x64 --self-contained true `
    --no-restore --output $publishDirectory -p:Version=$($version.Version) `
    -p:DebugType=portable -p:DebugSymbols=true -p:PublishReadyToRun=false
if ($LASTEXITCODE -ne 0) { throw "Release publish failed with exit code $LASTEXITCODE." }

$appExe = Join-Path $publishDirectory 'GhostEdit.App.exe'
$appPdb = Join-Path $publishDirectory 'GhostEdit.App.pdb'
if (-not (Test-Path -LiteralPath $appExe -PathType Leaf)) { throw "Publish output lacks GhostEdit.App.exe: $publishDirectory" }
if (-not (Test-Path -LiteralPath $appPdb -PathType Leaf)) { throw "Publish output lacks GhostEdit.App.pdb required for the MSIX symbols upload: $publishDirectory" }

$sourceDestination = Join-Path $portableStage 'Source\ThirdParty\EasyDict'
Copy-VendoredEasyDictSources -DestinationRoot $sourceDestination
Copy-Item -LiteralPath (Join-Path $repoRoot 'THIRD_PARTY_NOTICES.md') -Destination $portableStage -Force
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\TEST_PACKAGE_README.md') -Destination (Join-Path $portableStage 'PACKAGE_README.md') -Force
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\M3_SERVICE_MATRIX.md') -Destination $portableStage -Force
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\M2_VISUAL_QA.md') -Destination $portableStage -Force
$licenseDestination = Join-Path $portableStage 'docs\third_party\licenses'
Copy-LicenseFiles -DestinationRoot $licenseDestination
Get-ChildItem -LiteralPath $publishDirectory -Force | Copy-Item -Destination $portableStage -Recurse -Force
Get-ChildItem -LiteralPath $portableStage -Filter '*.pdb' -File -Recurse |
    ForEach-Object { Remove-Item -LiteralPath $_.FullName -Force }

$manifestXml = @'
<?xml version="1.0" encoding="utf-8"?>
<Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
         xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10"
         xmlns:desktop="http://schemas.microsoft.com/appx/manifest/desktop/windows10"
         xmlns:rescap="http://schemas.microsoft.com/appx/manifest/foundation/windows10/restrictedcapabilities"
         IgnorableNamespaces="uap desktop rescap">
  <Identity Name="" Publisher="" Version="" ProcessorArchitecture="x64" />
  <Properties>
    <DisplayName>GhostEdit</DisplayName>
    <PublisherDisplayName></PublisherDisplayName>
    <Logo>Assets\Square150x150Logo.png</Logo>
  </Properties>
  <Dependencies>
    <TargetDeviceFamily Name="Windows.Desktop" MinVersion="10.0.19041.0" MaxVersionTested="10.0.26100.0" />
  </Dependencies>
  <Resources><Resource Language="en-us" /></Resources>
  <Applications>
    <Application Id="GhostEdit" Executable="GhostEdit.App.exe" EntryPoint="Windows.FullTrustApplication">
      <uap:VisualElements DisplayName="GhostEdit" Description="Selected-text correction with GhostEdit"
                          BackgroundColor="transparent" Square150x150Logo="Assets\Square150x150Logo.png"
                          Square44x44Logo="Assets\Square44x44Logo.png">
        <uap:DefaultTile ShortName="GhostEdit" />
      </uap:VisualElements>
      <Extensions>
        <desktop:Extension Category="windows.fullTrustProcess" Executable="GhostEdit.App.exe" />
      </Extensions>
    </Application>
  </Applications>
  <Capabilities><rescap:Capability Name="runFullTrust" /></Capabilities>
</Package>
'@
$manifest = [xml]$manifestXml
$ns = [Xml.XmlNamespaceManager]::new($manifest.NameTable)
$ns.AddNamespace('f', 'http://schemas.microsoft.com/appx/manifest/foundation/windows10')
$identityNode = $manifest.SelectSingleNode('/f:Package/f:Identity', $ns)
$identityNode.SetAttribute('Name', $identity.Name)
$identityNode.SetAttribute('Publisher', $identity.Publisher)
$identityNode.SetAttribute('Version', $version.PackageVersion)
$manifest.SelectSingleNode('/f:Package/f:Properties/f:PublisherDisplayName', $ns).InnerText = $identity.PublisherDisplayName
$msixAssets = Join-Path $msixStage 'Assets'
New-Item -ItemType Directory -Path $msixAssets -Force | Out-Null
$iconPath = Join-Path $repoRoot 'src\GhostEdit.App\assets\ghostedit.png'
Add-Type -AssemblyName System.Drawing
$icon = [Drawing.Image]::FromFile($iconPath)
try {
    foreach ($size in @(150, 44)) {
        $bitmap = [Drawing.Bitmap]::new($size, $size)
        try {
            $graphics = [Drawing.Graphics]::FromImage($bitmap)
            try {
                $graphics.Clear([Drawing.Color]::Transparent)
                $graphics.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
                $graphics.DrawImage($icon, 0, 0, $size, $size)
                $bitmap.Save((Join-Path $msixAssets "Square${size}x${size}Logo.png"), [Drawing.Imaging.ImageFormat]::Png)
            } finally { $graphics.Dispose() }
        } finally { $bitmap.Dispose() }
    }
} finally { $icon.Dispose() }
$manifestPath = Join-Path $msixStage 'AppxManifest.xml'
$manifest.Save($manifestPath)
Copy-Item -LiteralPath (Join-Path $repoRoot 'THIRD_PARTY_NOTICES.md') -Destination $msixStage -Force
Copy-LicenseFiles -DestinationRoot (Join-Path $msixStage 'docs\third_party\licenses')
Copy-VendoredEasyDictSources -DestinationRoot (Join-Path $msixStage 'Source\ThirdParty\EasyDict')
Get-ChildItem -LiteralPath $publishDirectory -File -Recurse |
    Where-Object { $_.Extension -ne '.pdb' } |
    ForEach-Object {
        $relative = [IO.Path]::GetRelativePath($publishDirectory, $_.FullName)
        $destination = Join-Path $msixStage $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
        Copy-Item -LiteralPath $_.FullName -Destination $destination -Force
    }

$symbolArchive = Join-Path $stageRoot 'GhostEdit.appxsym'
Assert-StrictDescendant -Candidate $symbolArchive -Parent $outputFullPath -Description 'Symbol staging archive'
Assert-NoReparsePoints -Path $symbolArchive
Compress-Archive -Path (Join-Path $portableStage '*') -DestinationPath $portableZip -CompressionLevel Optimal
& $makeAppx pack /d $msixStage /p $msixPath /o
if ($LASTEXITCODE -ne 0) { throw "MakeAppx pack failed with exit code $LASTEXITCODE." }
& $makeAppx unpack /p $msixPath /d $unpackDirectory /o
if ($LASTEXITCODE -ne 0) { throw "MakeAppx unpack/semantic validation failed with exit code $LASTEXITCODE." }
foreach ($required in @('AppxManifest.xml', 'GhostEdit.App.exe', 'Assets\Square150x150Logo.png', 'Assets\Square44x44Logo.png')) {
    if (-not (Test-Path -LiteralPath (Join-Path $unpackDirectory $required) -PathType Leaf)) {
        throw "MakeAppx could not reopen the package payload '$required'."
    }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$msixArchive = [IO.Compression.ZipFile]::OpenRead($msixPath)
try {
    $entries = @($msixArchive.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
    foreach ($required in @(
        'AppxManifest.xml', 'GhostEdit.App.exe', 'Assets/Square150x150Logo.png', 'Assets/Square44x44Logo.png',
        'THIRD_PARTY_NOTICES.md', 'docs/third_party/licenses/EasyDict-LICENSE.txt',
        'docs/third_party/licenses/MAGPIE-MIT-LICENSE.txt',
        'Source/ThirdParty/EasyDict/Easydict.TranslationService/Easydict.TranslationService.csproj'
    )) {
        if ($required -notin $entries) { throw "Validated MSIX is missing required entry '$required'." }
    }
    if ($entries | Where-Object { $_ -match '\.pdb$' }) { throw 'PDB files must remain in .appxsym, not in the MSIX payload.' }
    $manifestEntry = $msixArchive.GetEntry('AppxManifest.xml')
    $reader = [IO.StreamReader]::new($manifestEntry.Open())
    try { $packagedManifest = [xml]$reader.ReadToEnd() } finally { $reader.Dispose() }
    $packagedNs = [Xml.XmlNamespaceManager]::new($packagedManifest.NameTable)
    $packagedNs.AddNamespace('f', 'http://schemas.microsoft.com/appx/manifest/foundation/windows10')
    $packagedIdentity = $packagedManifest.SelectSingleNode('/f:Package/f:Identity', $packagedNs)
    if ($packagedIdentity.GetAttribute('Name') -ne $identity.Name -or
        $packagedIdentity.GetAttribute('Publisher') -ne $identity.Publisher -or
        $packagedIdentity.GetAttribute('Version') -ne $version.PackageVersion -or
        $packagedIdentity.GetAttribute('ProcessorArchitecture') -ne 'x64') {
        throw 'MSIX identity does not match the requested x64 package identity/version.'
    }
} finally { $msixArchive.Dispose() }

New-Item -ItemType Directory -Path (Join-Path $symbolsStage 'x64') -Force | Out-Null
Copy-Item -LiteralPath $appPdb -Destination (Join-Path $symbolsStage 'x64\GhostEdit.App.pdb') -Force
[IO.Compression.ZipFile]::CreateFromDirectory($symbolsStage, $symbolArchive)
$symbolZip = [IO.Compression.ZipFile]::OpenRead($symbolArchive)
try {
    if (@($symbolZip.Entries | ForEach-Object { $_.FullName }) -notcontains 'x64/GhostEdit.App.pdb') {
        throw '.appxsym archive does not contain x64/GhostEdit.App.pdb.'
    }
} finally { $symbolZip.Dispose() }
Copy-Item -LiteralPath $msixPath -Destination $uploadRoot
Copy-Item -LiteralPath $symbolArchive -Destination $uploadRoot
[IO.Compression.ZipFile]::CreateFromDirectory($uploadRoot, $msixUpload)
$uploadArchive = [IO.Compression.ZipFile]::OpenRead($msixUpload)
try {
    $uploadEntries = @($uploadArchive.Entries | ForEach-Object { $_.FullName })
    if ($uploadEntries.Count -ne 2 -or 'GhostEdit.Appxsym' -notin $uploadEntries -or
        (Split-Path $msixPath -Leaf) -notin $uploadEntries) {
        throw '.msixupload must contain exactly the MSIX and GhostEdit.Appxsym.'
    }
    foreach ($entryName in $uploadEntries) {
        $entry = $uploadArchive.GetEntry($entryName)
        $entryPath = Join-Path $verifiedUploadDirectory $entryName
        $stream = $entry.Open()
        $file = [IO.File]::Create($entryPath)
        try { $stream.CopyTo($file) } finally { $file.Dispose(); $stream.Dispose() }
    }
} finally { $uploadArchive.Dispose() }
$nestedMsixHash = (Get-FileHash -LiteralPath (Join-Path $verifiedUploadDirectory (Split-Path $msixPath -Leaf)) -Algorithm SHA256).Hash
$originalMsixHash = (Get-FileHash -LiteralPath $msixPath -Algorithm SHA256).Hash
if ($nestedMsixHash -ne $originalMsixHash) { throw 'Nested MSIX bytes changed while creating .msixupload.' }
$nestedSymbols = [IO.Compression.ZipFile]::OpenRead((Join-Path $verifiedUploadDirectory 'GhostEdit.appxsym'))
try {
    $pdbEntry = $nestedSymbols.GetEntry('x64/GhostEdit.App.pdb')
    if ($null -eq $pdbEntry) { throw '.appxsym in .msixupload lacks x64/GhostEdit.App.pdb.' }
    $pdbHash = [Security.Cryptography.SHA256]::Create()
    $pdbStream = $pdbEntry.Open()
    try { $nestedPdbHash = [Convert]::ToHexString($pdbHash.ComputeHash($pdbStream)) } finally { $pdbStream.Dispose(); $pdbHash.Dispose() }
} finally { $nestedSymbols.Dispose() }
if ($nestedPdbHash -ne (Get-FileHash -LiteralPath $appPdb -Algorithm SHA256).Hash) {
    throw 'PDB in .appxsym does not match the application PDB from this build.'
}

$portableChecksums = Join-Path $outputFullPath "GhostEdit-win-x64-$versionSlug-portable.sha256"
$portableHash = (Get-FileHash -LiteralPath $portableZip -Algorithm SHA256).Hash.ToLowerInvariant()
"$portableHash  $(Split-Path $portableZip -Leaf)" | Set-Content -LiteralPath $portableChecksums -Encoding ascii
$storeChecksums = Join-Path $outputFullPath "GhostEdit-win-x64-$versionSlug-msixupload.sha256"
$storeHash = (Get-FileHash -LiteralPath $msixUpload -Algorithm SHA256).Hash.ToLowerInvariant()
"$storeHash  $(Split-Path $msixUpload -Leaf)" | Set-Content -LiteralPath $storeChecksums -Encoding ascii
if (Test-Path -LiteralPath $portableStage -PathType Container) {
    $portablePdbs = @(Get-ChildItem -LiteralPath $portableStage -Filter '*.pdb' -File -Recurse)
    if ($portablePdbs.Count -gt 0) { throw 'Portable ZIP staging contains PDBs.' }
}
Write-Output "Portable ZIP: $portableZip"
Write-Output "MSIXUpload: $msixUpload"
Write-Output "Portable SHA256 manifest: $portableChecksums"
Write-Output "MSIXUpload SHA256 manifest: $storeChecksums"
Write-Output "Identity mode: $IdentityMode; Store identity: $($identity.IsStoreIdentity)"
Assert-StrictDescendant -Candidate $stageRoot -Parent $outputFullPath -Description 'Cleanup staging target'
Assert-NoReparsePoints -Path $stageRoot -IncludeDescendants
Remove-Item -LiteralPath $stageRoot -Recurse -Force
