$ErrorActionPreference = 'Stop'

$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$artifacts = Join-Path $repoRoot '.artifacts'
$publishDir = Join-Path $artifacts 'distribution\GhostEdit-win-x64'
$archivePath = Join-Path $artifacts 'GhostEdit-win-x64.zip'
New-Item -ItemType Directory -Path $artifacts -Force | Out-Null
$artifactRoot = [System.IO.Path]::GetFullPath($artifacts).TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
$publishFullPath = [System.IO.Path]::GetFullPath($publishDir)
if (-not $publishFullPath.StartsWith($artifactRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
    throw "Refusing to clean publish path outside the artifacts directory: $publishFullPath"
}
if (Test-Path -LiteralPath $publishFullPath) { Remove-Item -LiteralPath $publishFullPath -Recurse -Force }

dotnet restore (Join-Path $repoRoot 'src\GhostEdit.App\GhostEdit.App.csproj') --locked-mode
if ($LASTEXITCODE -ne 0) { throw "Locked restore failed with exit code $LASTEXITCODE" }

dotnet publish (Join-Path $repoRoot 'src\GhostEdit.App\GhostEdit.App.csproj') `
    --configuration Release --runtime win-x64 --self-contained true --no-restore `
    --output $publishDir -p:PublishReadyToRun=false -p:DebugType=None -p:DebugSymbols=false
if ($LASTEXITCODE -ne 0) { throw "Publish failed with exit code $LASTEXITCODE" }

Copy-Item -LiteralPath (Join-Path $repoRoot 'THIRD_PARTY_NOTICES.md') -Destination $publishDir -Force
$packageDocs = Join-Path $publishDir 'docs'
$licenseDir = Join-Path $packageDocs 'third_party\licenses'
New-Item -ItemType Directory -Path $licenseDir -Force | Out-Null
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\M3_SERVICE_MATRIX.md') -Destination $packageDocs -Force
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\M2_VISUAL_QA.md') -Destination $packageDocs -Force
$licenseSource = Join-Path $repoRoot 'docs\third_party\licenses'
Get-ChildItem -LiteralPath $licenseSource -File -Recurse | ForEach-Object {
    $relativePath = [System.IO.Path]::GetRelativePath($licenseSource, $_.FullName)
    $destination = Join-Path $licenseDir $relativePath
    New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
    Copy-Item -LiteralPath $_.FullName -Destination $destination -Force
}
$vendorRoot = Join-Path $repoRoot 'src\ThirdParty\EasyDict'
$sourceRoot = Join-Path $publishDir 'Source\ThirdParty\EasyDict'
Get-ChildItem -LiteralPath $vendorRoot -File -Recurse |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj)[\\/]' } |
    ForEach-Object {
        $relativePath = [System.IO.Path]::GetRelativePath($vendorRoot, $_.FullName)
        $destination = Join-Path $sourceRoot $relativePath
        New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
        Copy-Item -LiteralPath $_.FullName -Destination $destination -Force
    }
Copy-Item -LiteralPath (Join-Path $repoRoot 'docs\TEST_PACKAGE_README.md') -Destination (Join-Path $publishDir 'PACKAGE_README.md') -Force
if (Test-Path -LiteralPath $archivePath) { Remove-Item -LiteralPath $archivePath -Force }
Compress-Archive -Path (Join-Path $publishDir '*') -DestinationPath $archivePath -CompressionLevel Optimal
Write-Output "Created portable test package: $archivePath"
