<#
.SYNOPSIS
  Tests, builds and packages the sors Apskaita5 plugin on Windows.

.DESCRIPTION
  1. dotnet test (skip with -SkipTests)
  2. dotnet build of the net35 plugin -> artifacts\A5Plugin.dll
  3. optional Authenticode signing of A5Plugin.dll
  4. Inno Setup -> artifacts\sors-apskaita5-plugin-<version>.exe (signed with the same
     certificate, including its uninstaller, when signing is on)

  Signing is OFF unless one of these is given:
    -CertificatePath <file.pfx>     password in the environment variable named by
                                    -CertificatePasswordEnv (default SIGN_PFX_PASSWORD)
    -CertificateThumbprint <sha1>   a certificate in the CurrentUser/LocalMachine store
                                    (also covers EV/OV tokens whose CSP exposes the cert)
    -TrustedSigningDlib <Azure.CodeSigning.Dlib.dll> -TrustedSigningMetadata <metadata.json>
                                    Azure Trusted Signing (Artifact Signing); signtool authenticates
                                    through DefaultAzureCredential (az login, env vars, managed identity)

  -PluginDll <A5Plugin.dll> skips the test and build steps and packages that DLL as is. CI uses it
  to wrap a DLL that SignPath already signed; the setup is then signed by SignPath too.

.EXAMPLE
  .\build.ps1 -Version 1.0.1
  .\build.ps1 -Version 1.0.1 -CertificateThumbprint 0123456789ABCDEF0123456789ABCDEF01234567
#>
[CmdletBinding()]
param(
    [string]$Version = "",
    [string]$Configuration = "Release",
    [switch]$SkipTests,
    [switch]$SkipInstaller,
    [string]$CertificatePath = "",
    [string]$CertificatePasswordEnv = "SIGN_PFX_PASSWORD",
    [string]$CertificateThumbprint = "",
    [string]$TrustedSigningDlib = "",
    [string]$TrustedSigningMetadata = "",
    [string]$TimestampUrl = "",
    [string]$SignToolPath = "",
    [string]$IsccPath = "",
    [string]$PluginDll = ""
)

$ErrorActionPreference = "Stop"
Set-StrictMode -Version Latest
$root = $PSScriptRoot
$artifacts = Join-Path $root "artifacts"

function Invoke-Checked([string]$File, [string[]]$Arguments) {
    & $File @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$File failed with exit code $LASTEXITCODE" }
}

function Find-Tool([string]$Explicit, [string]$Name, [string[]]$Candidates) {
    if ($Explicit) { return $Explicit }
    $cmd = Get-Command $Name -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    foreach ($pattern in $Candidates) {
        $found = Get-ChildItem -Path $pattern -ErrorAction SilentlyContinue | Sort-Object FullName -Descending | Select-Object -First 1
        if ($found) { return $found.FullName }
    }
    throw "$Name not found; pass its path explicitly."
}

$signMode = "none"
if ($CertificatePath) { $signMode = "pfx" }
elseif ($CertificateThumbprint) { $signMode = "thumbprint" }
elseif ($TrustedSigningDlib -or $TrustedSigningMetadata) {
    if (-not ($TrustedSigningDlib -and $TrustedSigningMetadata)) { throw "Trusted Signing needs both -TrustedSigningDlib and -TrustedSigningMetadata." }
    $signMode = "trusted"
}

$signArgs = @()
if ($signMode -ne "none") {
    $SignToolPath = Find-Tool $SignToolPath "signtool.exe" @(
        "${env:ProgramFiles(x86)}\Windows Kits\10\bin\*\x64\signtool.exe",
        "${env:ProgramFiles(x86)}\Windows Kits\10\App Certification Kit\signtool.exe")
    if (-not $TimestampUrl) {
        $TimestampUrl = if ($signMode -eq "trusted") { "http://timestamp.acs.microsoft.com" } else { "http://timestamp.digicert.com" }
    }
    $signArgs = @("sign", "/fd", "SHA256", "/tr", $TimestampUrl, "/td", "SHA256")
    switch ($signMode) {
        "pfx" {
            $password = [Environment]::GetEnvironmentVariable($CertificatePasswordEnv)
            if (-not $password) { throw "Set the PFX password in the environment variable $CertificatePasswordEnv." }
            $signArgs += @("/f", (Resolve-Path $CertificatePath).Path, "/p", $password)
        }
        "thumbprint" { $signArgs += @("/sha1", $CertificateThumbprint) }
        "trusted" { $signArgs += @("/dlib", (Resolve-Path $TrustedSigningDlib).Path, "/dmdf", (Resolve-Path $TrustedSigningMetadata).Path) }
    }
    Write-Host "Signing: $signMode" -ForegroundColor Green
} else {
    Write-Warning "UNSIGNED BUILD: no certificate given. Windows SmartScreen will warn when the setup is run."
}

function Invoke-Sign([string]$File) {
    if ($signMode -eq "none") { return }
    Invoke-Checked $SignToolPath ($signArgs + @($File))
    Invoke-Checked $SignToolPath @("verify", "/pa", "/v", $File)
}

New-Item -ItemType Directory -Force -Path $artifacts | Out-Null
$dll = Join-Path $artifacts "A5Plugin.dll"

if ($PluginDll) {
    $source = (Resolve-Path $PluginDll).Path
    if ($source -ne $dll) { Copy-Item $source $dll -Force }
} else {
    if (-not $SkipTests) {
        Invoke-Checked "dotnet" @("test", (Join-Path $root "tests\Sors.Apskaita5.Tests\Sors.Apskaita5.Tests.csproj"), "-c", $Configuration)
    }

    $buildArgs = @("build", (Join-Path $root "src\A5Plugin\A5Plugin.csproj"), "-c", $Configuration)
    if ($Version) { $buildArgs += "-p:Version=$Version" }
    Invoke-Checked "dotnet" $buildArgs

    Copy-Item (Join-Path $root "src\A5Plugin\bin\$Configuration\net35\A5Plugin.dll") $dll -Force
    Invoke-Sign $dll
}
Write-Host "Plugin: $dll ($((Get-Item $dll).VersionInfo.FileVersion))"

if (-not $SkipInstaller) {
    $IsccPath = Find-Tool $IsccPath "ISCC.exe" @(
        "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
        "$env:ProgramFiles\Inno Setup 6\ISCC.exe",
        "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
    $isccArgs = @("/DSourceDll=$dll")
    if ($signMode -ne "none") {
        # Inno substitutes $f with the file to sign and $q with a double quote.
        $quoted = ($signArgs | ForEach-Object { if ($_ -match '\s') { '$q' + $_ + '$q' } else { $_ } }) -join ' '
        $isccArgs += @("/DSignToolName=sorssign", ('/Ssorssign=$q' + $SignToolPath + '$q ' + $quoted + ' $q$f$q'))
    }
    $isccArgs += (Join-Path $root "installer\sors-apskaita5-plugin.iss")
    Invoke-Checked $IsccPath $isccArgs
    Get-ChildItem $artifacts -Filter "sors-apskaita5-plugin-*.exe" | ForEach-Object {
        if ($signMode -ne "none") { Invoke-Checked $SignToolPath @("verify", "/pa", $_.FullName) }
        Write-Host "Installer: $($_.FullName)"
    }
}
