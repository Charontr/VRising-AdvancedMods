param(
    [Parameter(Mandatory = $true)]
    [string]$GameRoot,
    [string]$CoreDirectory,
    [string]$InteropDirectory
)

$ErrorActionPreference = 'Stop'
$encoding = New-Object System.Text.UTF8Encoding($false)
[Console]::OutputEncoding = $encoding
$OutputEncoding = $encoding

if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw 'The dotnet SDK was not found. Install an SDK that can build net6.0 projects.'
}
if (-not $CoreDirectory) {
    $CoreDirectory = Join-Path $GameRoot 'BepInEx\core'
}
if (-not $InteropDirectory) {
    $InteropDirectory = Join-Path $GameRoot 'BepInEx\interop'
}
$CoreDirectory = (Resolve-Path -LiteralPath $CoreDirectory).Path
$InteropDirectory = (Resolve-Path -LiteralPath $InteropDirectory).Path
if (-not (Test-Path -LiteralPath (Join-Path $CoreDirectory 'BepInEx.Core.dll'))) {
    throw 'BepInEx.Core.dll was not found in the supplied core directory.'
}
if (-not (Test-Path -LiteralPath (Join-Path $InteropDirectory 'ProjectM.dll'))) {
    throw 'ProjectM.dll was not found. Generate interop references from your compatible game installation first.'
}

$stamp = [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fffffff')
$run = Join-Path $PSScriptRoot ('Artifacts\' + $stamp)
New-Item -ItemType Directory -Path $run -Force | Out-Null
$combined = Join-Path $run 'Combined'
New-Item -ItemType Directory -Path $combined -Force | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
$checksums = New-Object 'System.Collections.Generic.List[string]'
$modules = @('AdvancedAssist', 'AdvancedBosses', 'AdvancedFollowers', 'AdvancedLevelHUD', 'AdvancedLevelSystem', 'AdvancedLoot')

foreach ($name in $modules) {
    $project = Join-Path $PSScriptRoot ($name + '\' + $name + '.csproj')
    $binaryDirectory = Join-Path $run ('Binaries\' + $name)
    $arguments = @('build', $project, '-c', 'Release', '-v', 'minimal', '-o', $binaryDirectory,
        ('-p:BepInExCoreDir=' + $CoreDirectory), ('-p:InteropDir=' + $InteropDirectory),
        '-p:UseSharedCompilation=false', '-maxcpucount:1', '-nodeReuse:false')
    & dotnet @arguments
    if ($LASTEXITCODE -ne 0) {
        throw ('Build failed for ' + $name + '. No installation was changed.')
    }
    $dll = Join-Path $binaryDirectory ($name + '.dll')
    if (-not (Test-Path -LiteralPath $dll)) {
        throw ('Expected output missing: ' + $dll)
    }
    $stage = Join-Path $run ('Staging\' + $name)
    $destinations = @('BepInEx\plugins')
    if ($name -ne 'AdvancedLevelHUD') {
        $destinations += 'BepInEx_Server\plugins'
    }
    foreach ($relative in $destinations) {
        foreach ($root in @($stage, $combined)) {
            $destination = Join-Path $root $relative
            New-Item -ItemType Directory -Path $destination -Force | Out-Null
            Copy-Item -LiteralPath $dll -Destination (Join-Path $destination ($name + '.dll'))
        }
    }
    $zip = Join-Path $run ($name + '.zip')
    [System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip)
    $checksums.Add((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $name + '.zip')
}

$bundle = Join-Path $run 'Multilingual.zip'
[System.IO.Compression.ZipFile]::CreateFromDirectory($combined, $bundle)
$checksums.Add((Get-FileHash -LiteralPath $bundle -Algorithm SHA256).Hash.ToLowerInvariant() + '  Multilingual.zip')
[System.IO.File]::WriteAllLines((Join-Path $run 'Checksums.txt'), $checksums, $encoding)
Write-Output ('Build and packaging complete: ' + $run)
Write-Output 'No mods were installed and no game or server process was started or restarted.'
