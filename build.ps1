<#
.SYNOPSIS
    Build/publish script for the EverythingMcp server (approved C1 packaging strategy).

.DESCRIPTION
    Steps (idempotent):
      1. Downloads the official Everything SDK from voidtools (C1 primary source)
         and caches it under artifacts\cache (network needed only on first run).
      2. Publishes src/EverythingMcp.Server (NativeAOT win-x64 per the approved
         publish strategy).
      3. Provisions Everything64.dll from the downloaded official SDK into the
         output (the official copy prevails over the dev-link vendored copy).
      4. Generates LICENSES.txt: MIT notice of the Everything SDK wrapper
         (extracted from the SDK source headers), Apache-2.0 notice/text for the
         ModelContextProtocol NuGet package, and .NET runtime components note.
      5. Removes debug symbols from the package (not distributed).
      6. Optional deploy: copies the package to the path given via -DeployTo or
         the EVERYTHING_MCP_DEPLOY_TO environment variable. The deploy path is
         never stored in the repository.

    Fallbacks: -SkipSdkDownload (or no network without cache) uses the vendored
    sdk\dll\Everything64.dll when present; otherwise the script fails loudly.

.EXAMPLE
    .\build.ps1
    .\build.ps1 -Configuration Release -OutputPath .\artifacts\publish
    .\build.ps1 -DeployTo "C:\ruta\a\tu\carpeta"
#>
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$OutputPath = '',
    [string]$DeployTo = '',
    [switch]$SkipSdkDownload
)

$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$root = $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputPath)) {
    $OutputPath = Join-Path $root 'artifacts\publish'
}

$cache = Join-Path $root 'artifacts\cache'
New-Item -ItemType Directory -Path $cache -Force | Out-Null
New-Item -ItemType Directory -Path $OutputPath -Force | Out-Null

$utf8NoBom = New-Object System.Text.UTF8Encoding $false

# --- 1. Official SDK download (C1 primary source) -------------------------------

$sdkZip = Join-Path $cache 'Everything-SDK.zip'
$sdkExtracted = Join-Path $cache 'sdk-extracted'
$officialDll = Join-Path $sdkExtracted 'dll\Everything64.dll'

if (-not $SkipSdkDownload -and -not (Test-Path $sdkZip)) {
    Write-Host 'Downloading official Everything SDK from voidtools (C1)...'
    Invoke-WebRequest -Uri 'https://www.voidtools.com/Everything-SDK.zip' -OutFile $sdkZip -UseBasicParsing
}

if ((Test-Path $sdkZip) -and -not (Test-Path $officialDll)) {
    Write-Host 'Extracting official SDK cache...'
    Expand-Archive -Path $sdkZip -DestinationPath $sdkExtracted -Force
}

# --- 2. Publish (NativeAOT win-x64) ---------------------------------------------
# The ILCompiler native link step locates the VC toolchain through vswhere; make
# sure it is resolvable even when the Visual Studio Installer directory is not on
# PATH (standard location, discovered via environment variables — no hardcoded paths).
if (-not (Get-Command vswhere.exe -ErrorAction SilentlyContinue)) {
    $installerDir = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
    if (Test-Path (Join-Path $installerDir 'vswhere.exe')) {
        $env:Path = "$installerDir;$env:Path"
    }
}

$project = Join-Path $root 'src\EverythingMcp.Server\EverythingMcp.Server.csproj'
dotnet publish $project -c $Configuration -o $OutputPath
if ($LASTEXITCODE -ne 0) {
    throw "dotnet publish failed with exit code $LASTEXITCODE"
}

# --- 3. DLL provisioning: official copy prevails over the dev-link copy ---------

$targetDll = Join-Path $OutputPath 'Everything64.dll'
if (Test-Path $officialDll) {
    Copy-Item $officialDll $targetDll -Force
} else {
    $vendored = Join-Path $root 'sdk\dll\Everything64.dll'
    if (Test-Path $vendored) {
        Write-Warning 'Official SDK unavailable; using vendored sdk/dll/Everything64.dll (development fallback).'
        Copy-Item $vendored $targetDll -Force
    } elseif (-not (Test-Path $targetDll)) {
        throw 'Everything64.dll missing: no official SDK cache and no vendored sdk/dll fallback.'
    }
}

# --- 4. LICENSES.txt -------------------------------------------------------------

$licensesPath = Join-Path $OutputPath 'LICENSES.txt'
$lines = New-Object System.Collections.Generic.List[string]
$lines.Add('EverythingMcp.Server - third-party licenses and notices')
$lines.Add('')
$lines.Add('================================================================================')
$lines.Add('Everything SDK wrapper (Everything64.dll) - MIT License')
$lines.Add('Source: official Everything SDK (voidtools / David Carpenter), src/Everything.c header')
$lines.Add('================================================================================')

$everythingSource = if (Test-Path $officialDll) { Join-Path $sdkExtracted 'src\Everything.c' } else { Join-Path $root 'sdk\src\Everything.c' }
if (Test-Path $everythingSource) {
    foreach ($line in (Get-Content $everythingSource -TotalCount 40)) {
        if ($line -notmatch '^\s*//') { break }
        $lines.Add($line)
    }
} else {
    $lines.Add('(MIT notice source not available at build time.)')
}

$lines.Add('')
$lines.Add('================================================================================')
$lines.Add('ModelContextProtocol (official MCP C# SDK, NuGet) - Apache License 2.0')
$lines.Add('================================================================================')

$apacheTxt = Join-Path $cache 'LICENSE-2.0.txt'
if (-not (Test-Path $apacheTxt)) {
    try {
        Invoke-WebRequest -Uri 'https://www.apache.org/licenses/LICENSE-2.0.txt' -OutFile $apacheTxt -UseBasicParsing
    } catch {
        Write-Warning "Could not cache Apache-2.0 text: $($_.Exception.Message)"
        $apacheTxt = $null
    }
}

if ($apacheTxt -and (Test-Path $apacheTxt)) {
    $lines.Add('Full license text (cached from https://www.apache.org/licenses/LICENSE-2.0.txt):')
    $lines.Add('')
    foreach ($line in (Get-Content $apacheTxt)) { $lines.Add($line) }
} else {
    $lines.Add('Full license text: https://www.apache.org/licenses/LICENSE-2.0 (not cached at build time).')
}

$lines.Add('')
$lines.Add('================================================================================')
$lines.Add('.NET runtime components (Microsoft.Extensions.Hosting and platform libraries)')
$lines.Add('================================================================================')
$lines.Add('Distributed under the MIT License as part of the .NET platform:')
$lines.Add('https://licenses.nuget.org/MIT')

[System.IO.File]::WriteAllLines($licensesPath, $lines, $utf8NoBom)

# --- 5. Strip debug symbols (not distributed) ------------------------------------

Get-ChildItem $OutputPath -Filter '*.pdb' -ErrorAction SilentlyContinue | Remove-Item -Force

# --- 6. Optional deploy ------------------------------------------------------------
# The deploy path is NEVER stored in the repository: pass it per run via -DeployTo
# or the EVERYTHING_MCP_DEPLOY_TO environment variable.

if ([string]::IsNullOrWhiteSpace($DeployTo)) {
    $DeployTo = $env:EVERYTHING_MCP_DEPLOY_TO
}

if (-not [string]::IsNullOrWhiteSpace($DeployTo)) {
    if (-not (Test-Path $DeployTo)) {
        New-Item -ItemType Directory -Path $DeployTo -Force | Out-Null
    }

    Copy-Item (Join-Path $OutputPath '*') $DeployTo -Force
    Write-Host "Package deployed to $DeployTo"
}

Write-Host "Published to $OutputPath"
