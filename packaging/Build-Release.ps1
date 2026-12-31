[CmdletBinding()]
param(
    [string]$Dotnet = 'dotnet',
    [string]$Wix,
    [string]$Version,
    [string]$NuGetSource = 'https://api.nuget.org/v3/index.json'
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src\Obsidian.Desktop\Obsidian.Desktop.csproj'
$build = Join-Path $root 'artifacts\release'
$schema = 'http://wixtoolset.org/schemas/v4/wxs'
if (-not $Version) { $Version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version }
if ($Version -notmatch '^(0|[1-9][0-9]{0,2})\.(0|[1-9][0-9]{0,2})\.(0|[1-9][0-9]{0,4})$') {
    throw 'Version must contain three numeric parts, such as 0.1.0.'
}
if (-not $Wix) { $Wix = Join-Path $build 'tools\wix.exe' }

function Invoke-BuildTool([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command exited with code $LASTEXITCODE." }
}

$number = [version]$Version
if ($number.Major -gt 255 -or $number.Minor -gt 255 -or $number.Build -gt 65535) {
    throw 'Windows Installer accepts version parts up to 255.255.65535.'
}

if (-not (Test-Path -LiteralPath $Wix -PathType Leaf)) {
    $tools = Split-Path -Parent $Wix
    if ($Wix -ne (Join-Path $build 'tools\wix.exe')) { throw "Could not find WiX at $Wix." }
    Invoke-BuildTool $Dotnet @('tool', 'install', 'wix', '--version', '5.0.2', '--tool-path', $tools, '--source', $NuGetSource)
}

# Keep publish inputs isolated so a previous build cannot add files to a later MSI.
$working = Join-Path $build ('build-' + [Guid]::NewGuid().ToString('N'))
$publish = Join-Path $working 'publish'
New-Item -ItemType Directory -Path $working -Force | Out-Null
Invoke-BuildTool $Dotnet @('publish', $project, '-c', 'Release', '-r', 'win-x64', '--self-contained', 'true',
    '--source', $NuGetSource, '-p:DebugType=None', "-p:Version=$Version", '-o', $publish)

$runtimeConfig = Get-Content -LiteralPath (Join-Path $publish 'Obsidian.runtimeconfig.json') -Raw | ConvertFrom-Json
$restore = Get-Content -LiteralPath (Join-Path (Split-Path -Parent $project) 'obj\project.assets.json') -Raw | ConvertFrom-Json
$licenses = Join-Path $publish 'Third Party Notices'
New-Item -ItemType Directory -Path $licenses -Force | Out-Null
foreach ($framework in $runtimeConfig.runtimeOptions.includedFrameworks) {
    $package = $framework.name.ToLowerInvariant() + '.runtime.win-x64\' + $framework.version
    $pack = $restore.packageFolders.PSObject.Properties.Name | ForEach-Object { Join-Path $_ $package } |
        Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
    if (-not $pack) { throw "Could not locate the notice files for $package." }
    $noticeFiles = @(Get-ChildItem -LiteralPath $pack -File | Where-Object Name -Match '^(LICENSE|THIRD-PARTY-NOTICES)(\.|$)')
    if (-not $noticeFiles) { throw "No license or notice file in $package." }
    foreach ($notice in $noticeFiles) {
        $name = $framework.name + '-' + $notice.BaseName + '.txt'
        Copy-Item -LiteralPath $notice.FullName -Destination (Join-Path $licenses $name)
    }
}

# The product code is stable for a version and changes with each upgrade.
$encodedVersion = '{0:X2}{1:X2}{2:X4}' -f $number.Major, $number.Minor, $number.Build
$productCode = "A1C8DC67-CD0B-4A95-8872-7C46$encodedVersion"
$payload = Join-Path $working 'Files.wxs'
$settings = [System.Xml.XmlWriterSettings]::new()
$settings.Indent = $true
$hasher = [Security.Cryptography.SHA256]::Create()
$componentIds = [System.Collections.Generic.List[string]]::new()
$writer = [System.Xml.XmlWriter]::Create($payload, $settings)
try {
    $writer.WriteStartElement('Wix', $schema)
    $writer.WriteStartElement('Fragment', $schema)
    $writer.WriteStartElement('DirectoryRef', $schema)
    $writer.WriteAttributeString('Id', 'INSTALLFOLDER')

    function Get-PayloadId([string]$RelativePath) {
        $bytes = [Text.Encoding]::UTF8.GetBytes($RelativePath.ToUpperInvariant())
        return [BitConverter]::ToString($hasher.ComputeHash($bytes)).Replace('-', '')
    }

    function Write-Payload([string]$Path, [string]$DirectoryId, [string]$RelativePath) {
        $files = @(Get-ChildItem -LiteralPath $Path -File | Sort-Object Name)
        $subdirectories = @(Get-ChildItem -LiteralPath $Path -Directory | Sort-Object Name)

        # Use separate registry key paths for per-user components as required by Windows Installer.
        foreach ($file in $files) {
            $relative = $RelativePath + $file.Name
            $digest = Get-PayloadId ('OBSIDIAN:' + $relative)
            $id = 'F' + $digest
            $componentIds.Add("C$id")
            $writer.WriteStartElement('Component', $schema)
            $writer.WriteAttributeString('Id', "C$id")
            $writer.WriteAttributeString('Guid', [Guid]::ParseExact($digest.Substring(0, 32), 'N').ToString())
            $writer.WriteStartElement('RegistryValue', $schema)
            $writer.WriteAttributeString('Root', 'HKCU')
            $writer.WriteAttributeString('Key', 'Software\Obsidian Desktop\Installer')
            $writer.WriteAttributeString('Name', $relative)
            $writer.WriteAttributeString('Type', 'integer')
            $writer.WriteAttributeString('Value', '1')
            $writer.WriteAttributeString('KeyPath', 'yes')
            $writer.WriteEndElement()
            if ($relative -eq 'Obsidian.exe') {
                $writer.WriteStartElement('RegistryValue', $schema)
                $writer.WriteAttributeString('Root', 'HKCU')
                $writer.WriteAttributeString('Key', 'Software\Obsidian Desktop\Installer')
                $writer.WriteAttributeString('Name', 'InstallFolder')
                $writer.WriteAttributeString('Type', 'string')
                $writer.WriteAttributeString('Value', '[INSTALLFOLDER]')
                $writer.WriteEndElement()
            }
            $writer.WriteStartElement('File', $schema)
            $writer.WriteAttributeString('Id', $id)
            $writer.WriteAttributeString('Source', $file.FullName)
            if ($relative -eq 'Obsidian.exe') {
                $writer.WriteStartElement('Shortcut', $schema)
                $writer.WriteAttributeString('Id', 'DesktopStartMenu')
                $writer.WriteAttributeString('Directory', 'ProgramMenuFolder')
                $writer.WriteAttributeString('Name', 'OBSIDIAN')
                $writer.WriteAttributeString('WorkingDirectory', 'INSTALLFOLDER')
                $writer.WriteEndElement()
            }
            $writer.WriteEndElement()
            if ($file -eq $files[0]) {
                $writer.WriteStartElement('RemoveFolder', $schema)
                $writer.WriteAttributeString('Id', "R$DirectoryId")
                $writer.WriteAttributeString('On', 'uninstall')
                $writer.WriteEndElement()
            }
            $writer.WriteEndElement()
        }

        foreach ($directory in $subdirectories) {
            $relative = $RelativePath + $directory.Name + '\'
            $id = 'D' + (Get-PayloadId $relative)
            $writer.WriteStartElement('Directory', $schema)
            $writer.WriteAttributeString('Id', $id)
            $writer.WriteAttributeString('Name', $directory.Name)
            Write-Payload $directory.FullName $id $relative
            $writer.WriteEndElement()
        }
    }

    Write-Payload $publish 'INSTALLFOLDER' ''
    $writer.WriteEndElement()
    $writer.WriteStartElement('ComponentGroup', $schema)
    $writer.WriteAttributeString('Id', 'DesktopFiles')
    foreach ($id in $componentIds) {
        $writer.WriteStartElement('ComponentRef', $schema)
        $writer.WriteAttributeString('Id', $id)
        $writer.WriteEndElement()
    }
    $writer.WriteEndElement()
    $writer.WriteEndElement()
    $writer.WriteEndElement()
}
finally { $writer.Dispose(); $hasher.Dispose() }

$installer = Join-Path $build "Obsidian-$Version-win-x64.msi"
Invoke-BuildTool $Wix @('build', '-arch', 'x64', '-pdbtype', 'none', '-d', "ReleaseVersion=$Version", '-d', "ProductCode=$productCode", '-o',
    $installer, (Join-Path $PSScriptRoot 'Package.wxs'), $payload)

$checksum = (Get-FileHash -LiteralPath $installer -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$installer.sha256" -Value "$checksum  $(Split-Path -Leaf $installer)" -Encoding ascii
Write-Output "Installer: $installer"
