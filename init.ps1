#!/usr/bin/env pwsh

<#
.SYNOPSIS
    Installs dependencies required to build and test the projects in this repository.
.DESCRIPTION
    This MAY not require elevation, as the SDK and runtimes are installed to a per-user location,
    unless the `-InstallLocality` switch is specified directing to a per-repo or per-machine location.
    See detailed help on that switch for more information.

    The CmdEnvScriptPath environment variable may be optionally set to a path to a cmd shell script to be created (or appended to if it already exists) that will set the environment variables in cmd.exe that are set within the PowerShell environment.
    This is used by init.cmd in order to reapply any new environment variables to the parent cmd.exe process that were set in the powershell child process.
.PARAMETER InstallLocality
    A value indicating whether dependencies should be installed locally to the repo or at a per-user location.
    Per-user allows sharing the installed dependencies across repositories and allows use of a shared expanded package cache.
    Visual Studio will only notice and use these SDKs/runtimes if VS is launched from the environment that runs this script.
    Per-repo allows for high isolation, allowing for a more precise recreation of the environment within an Azure Pipelines build.
    When using 'repo', environment variables are set to cause the locally installed dotnet SDK to be used.
    Per-repo can lead to file locking issues when dotnet.exe is left running as a build server and can be mitigated by running `dotnet build-server shutdown`.
    Per-machine requires elevation and will download and install all SDKs and runtimes to machine-wide locations so all applications can find it.
.PARAMETER NoPrerequisites
    Skips the installation of prerequisite software (e.g. SDKs, tools).
.PARAMETER NoNuGetCredProvider
    Skips the installation of the NuGet credential provider. Useful in pipelines with the `NuGetAuthenticate` task, as a workaround for https://github.com/microsoft/artifacts-credprovider/issues/244.
    This switch is ignored and installation is skipped when -NoPrerequisites is specified.
.PARAMETER UpgradePrerequisites
    Takes time to install prerequisites even if they are already present in case they need to be upgraded.
    No effect if -NoPrerequisites is specified.
.PARAMETER NoRestore
    Skips the package restore step.
.PARAMETER NoToolRestore
    Skips the dotnet tool restore step.
.PARAMETER Signing
    Install the MicroBuild signing plugin for building test-signed builds on desktop machines.
.PARAMETER Localization
    Install the MicroBuild localization plugin for building loc builds on desktop machines.
    The environment is configured to build pseudo-loc for JPN only, but may be used to build
    all languages with shipping-style loc by using the `/p:loctype=full,loclanguages=vs`
    when building.
.PARAMETER Setup
    Install the MicroBuild setup plugin for building VSIXv3 packages.
.PARAMETER OptProf
    Install the MicroBuild OptProf plugin for building optimized assemblies on desktop machines.
.PARAMETER Sbom
    Install the MicroBuild SBOM plugin.
.PARAMETER AccessToken
    An optional access token for authenticating to Azure Artifacts authenticated feeds.
.PARAMETER Interactive
    Runs NuGet restore in interactive mode. This can turn authentication failures into authentication challenges.
.PARAMETER NuGetConfigFile
    Uses an alternate NuGet configuration without changing the checkout. Defaults to the RestoreConfigFile
    environment variable. The selection persists for subsequent MSBuild restores in this process.
.PARAMETER RestoreRetryCount
    The maximum number of restore attempts when Azure Artifacts explicitly reports an unsaved upstream package.
.PARAMETER RestoreRetryDelaySeconds
    The delay between restore attempts when a package is not yet available from the configured feed.
#>
[CmdletBinding(SupportsShouldProcess = $true)]
Param (
    [ValidateSet('repo', 'user', 'machine')]
    [string]$InstallLocality = 'user',
    [Parameter()]
    [switch]$NoPrerequisites,
    [Parameter()]
    [switch]$NoNuGetCredProvider,
    [Parameter()]
    [switch]$UpgradePrerequisites,
    [Parameter()]
    [switch]$NoRestore,
    [Parameter()]
    [switch]$NoToolRestore,
    [Parameter()]
    [switch]$Signing,
    [Parameter()]
    [switch]$Localization,
    [Parameter()]
    [switch]$Setup,
    [Parameter()]
    [switch]$OptProf,
    [Parameter()]
    [switch]$SBOM,
    [Parameter()]
    [string]$AccessToken,
    [Parameter()]
    [switch]$Interactive,
    [Parameter()]
    [string]$NuGetConfigFile = $(if ($env:RestoreConfigFile) { $env:RestoreConfigFile } else { $env:RESTORECONFIGFILE }),
    [Parameter()]
    [ValidateRange(1, 10)]
    [int]$RestoreRetryCount = 1,
    [Parameter()]
    [ValidateRange(0, 600)]
    [int]$RestoreRetryDelaySeconds = 60
)

function Invoke-RestoreWithRetry {
    [CmdletBinding()]
    Param (
        [Parameter(Mandatory = $true)]
        [scriptblock]$Restore,
        [Parameter(Mandatory = $true)]
        [string]$FailureMessage
    )

    for ($attempt = 1; $attempt -le $RestoreRetryCount; $attempt++) {
        if ($RestoreRetryCount -eq 1) {
            & $Restore
            $exitCode = $LASTEXITCODE
            $restoreOutput = $null
        } else {
            & $Restore 2>&1 | Tee-Object -Variable restoreOutput | Out-Host
            $exitCode = $LASTEXITCODE
        }

        if ($exitCode -eq 0) {
            return
        }

        $feedCacheMiss = ($restoreOutput -join "`n") -match 'No local versions of package'
        if (!$feedCacheMiss -or $attempt -eq $RestoreRetryCount) {
            throw $FailureMessage
        }

        Write-Warning "A dependency is not available from the package feed yet. Retrying in $RestoreRetryDelaySeconds seconds (attempt $($attempt + 1) of $RestoreRetryCount)."
        Start-Sleep -Seconds $RestoreRetryDelaySeconds
    }
}

$EnvVars = @{}
$PrependPath = @()

if ($NuGetConfigFile) {
    $NuGetConfigFile = (Resolve-Path -LiteralPath $NuGetConfigFile -ErrorAction Stop).Path
    $env:RestoreConfigFile = $NuGetConfigFile
}

if (!$NoPrerequisites) {
    if (!$NoNuGetCredProvider -and ($NuGetConfigFile -or $Signing -or $Localization -or $Setup -or $OptProf -or $SBOM)) {
        $credentialConfig = if ($NuGetConfigFile) { $NuGetConfigFile } else { Join-Path $PSScriptRoot 'nuget.config' }
        & "$PSScriptRoot\tools\Install-NuGetCredProvider.ps1" -AccessToken $AccessToken -Force:$UpgradePrerequisites -ConfigFile $credentialConfig
    }

    & "$PSScriptRoot\tools\Install-DotNetSdk.ps1" -InstallLocality $InstallLocality
    if ($LASTEXITCODE -eq 3010) {
        Exit 3010
    }

    # The procdump tool and env var is required for dotnet test to collect hang/crash dumps of tests.
    # But it only works on Windows.
    if ($env:OS -eq 'Windows_NT') {
        $EnvVars['PROCDUMP_PATH'] = & "$PSScriptRoot\tools\Get-ProcDump.ps1"
    }
}

# Workaround nuget credential provider bug that causes very unreliable package restores on Azure Pipelines
$env:NUGET_PLUGIN_HANDSHAKE_TIMEOUT_IN_SECONDS = 20
$env:NUGET_PLUGIN_REQUEST_TIMEOUT_IN_SECONDS = 20

Push-Location $PSScriptRoot
try {
    $HeaderColor = 'Green'

    $RestoreArguments = @()
    if ($Interactive) {
        $RestoreArguments += '--interactive'
    }
    if ($NuGetConfigFile) {
        $RestoreArguments += '--configfile', $NuGetConfigFile
    }

    # The NuGet SDK resolver ignores RestoreConfigFile. Populate its package cache using the selected feed
    # before evaluating projects with NuGet-based SDKs, so it never needs to query the public default.
    if ($NuGetConfigFile -and !$NoRestore -and $PSCmdlet.ShouldProcess("MSBuild SDK packages", "Restore")) {
        $globalJson = Get-Content (Join-Path $PSScriptRoot 'global.json') -Raw | ConvertFrom-Json
        $sdkRestoreDirectory = Join-Path ([IO.Path]::GetTempPath()) ("CsWin32-SdkRestore-" + [Guid]::NewGuid())
        New-Item -ItemType Directory -Path $sdkRestoreDirectory | Out-Null
        try {
            $sdkProject = Join-Path $sdkRestoreDirectory 'SdkRestore.csproj'
            $project = [xml]"<Project Sdk='Microsoft.NET.Sdk'><PropertyGroup><TargetFramework>net$(([version]$globalJson.sdk.version).Major).0</TargetFramework><NuGetAudit>false</NuGetAudit></PropertyGroup><ItemGroup /></Project>"
            foreach ($sdk in $globalJson.'msbuild-sdks'.PSObject.Properties) {
                $reference = $project.CreateElement('PackageReference')
                $reference.SetAttribute('Include', $sdk.Name)
                $reference.SetAttribute('Version', $sdk.Value)
                $project.SelectSingleNode('/Project/ItemGroup').AppendChild($reference) | Out-Null
            }
            $project.Save($sdkProject)
            Invoke-RestoreWithRetry -Restore {
                $PSNativeCommandUseErrorActionPreference = $false
                dotnet restore $sdkProject @RestoreArguments
            } -FailureMessage "Failure while restoring MSBuild SDK packages."
        }
        finally {
            Remove-Item -LiteralPath $sdkRestoreDirectory -Recurse -Force
        }
    }

    if (!$NoRestore -and $PSCmdlet.ShouldProcess("NuGet packages", "Restore")) {
        Write-Host "Restoring NuGet packages" -ForegroundColor $HeaderColor
        Invoke-RestoreWithRetry -Restore {
            $PSNativeCommandUseErrorActionPreference = $false
            dotnet restore @RestoreArguments
        } -FailureMessage "Failure while restoring packages."
    }

    if (!$NoToolRestore -and $PSCmdlet.ShouldProcess("dotnet tool", "restore")) {
        $ToolRestoreArguments = @($RestoreArguments)
        if ($RestoreRetryCount -gt 1) {
            # Default tool verbosity hides the underlying feed error behind a generic download failure.
            $ToolRestoreArguments += '--verbosity', 'detailed'
        }

        Invoke-RestoreWithRetry -Restore {
            $PSNativeCommandUseErrorActionPreference = $false
            dotnet tool restore @ToolRestoreArguments
        } -FailureMessage "Failure while restoring dotnet CLI tools."
    }

    $InstallNuGetPkgScriptPath = "$PSScriptRoot\tools\Install-NuGetPackage.ps1"
    $nugetVerbosity = 'quiet'
    if ($Verbose) { $nugetVerbosity = 'normal' }
    $MicroBuildPackageSource = 'https://pkgs.dev.azure.com/devdiv/_packaging/MicroBuildToolset%40Local/nuget/v3/index.json'
    if ($Signing) {
        Write-Host "Installing MicroBuild signing plugin" -ForegroundColor $HeaderColor
        & $InstallNuGetPkgScriptPath MicroBuild.Plugins.Signing -source $MicroBuildPackageSource -Verbosity $nugetVerbosity
        $EnvVars['SignType'] = "Test"
    }

    if ($Setup) {
        Write-Host "Installing MicroBuild SwixBuild plugin..." -ForegroundColor $HeaderColor
        & $InstallNuGetPkgScriptPath Microsoft.VisualStudioEng.MicroBuild.Plugins.SwixBuild -source $MicroBuildPackageSource -Verbosity $nugetVerbosity
    }

    if ($OptProf) {
        Write-Host "Installing MicroBuild OptProf plugin" -ForegroundColor $HeaderColor
        & $InstallNuGetPkgScriptPath MicroBuild.Plugins.OptProf -source $MicroBuildPackageSource -Verbosity $nugetVerbosity
        $EnvVars['OptProfEnabled'] = '1'
    }

    if ($Localization) {
        Write-Host "Installing MicroBuild localization plugin" -ForegroundColor $HeaderColor
        & $InstallNuGetPkgScriptPath MicroBuild.Plugins.Localization -source $MicroBuildPackageSource -Verbosity $nugetVerbosity
        $EnvVars['LocType'] = "Pseudo"
        $EnvVars['LocLanguages'] = "JPN"
    }

    if ($SBOM) {
        Write-Host "Installing MicroBuild SBOM plugin" -ForegroundColor $HeaderColor
        & $InstallNuGetPkgScriptPath MicroBuild.Plugins.Sbom -source $MicroBuildPackageSource -Verbosity $nugetVerbosity
        # The feed with the latest versions of the tool is at 'https://1essharedassets.pkgs.visualstudio.com/1esPkgs/_packaging/SBOMTool/nuget/v3/index.json',
        # but we'll use the feed that the SBOM task itself uses to install the tool for consistency.
        $PkgMicrosoft_ManifestTool_CrossPlatform = & $InstallNuGetPkgScriptPath Microsoft.ManifestTool.CrossPlatform -source $MicroBuildPackageSource -Verbosity $nugetVerbosity
        $EnvVars['GenerateSBOM'] = "true"
        $EnvVars['PkgMicrosoft_ManifestTool_CrossPlatform'] = $PkgMicrosoft_ManifestTool_CrossPlatform
    }

    & "$PSScriptRoot/tools/Set-EnvVars.ps1" -Variables $EnvVars -PrependPath $PrependPath | Out-Null
}
catch {
    $exitCode = if ($LASTEXITCODE) { $LASTEXITCODE } else { 1 }
    Write-Error $error[0]
    exit $exitCode
}
finally {
    Pop-Location
}
