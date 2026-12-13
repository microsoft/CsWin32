#!/usr/bin/env pwsh

<#
.SYNOPSIS
    Checks init.ps1 restore commands and immediate failure without downloading packages.
#>
[CmdletBinding()]
Param()

$ErrorActionPreference = 'Stop'
$initPath = Join-Path $PSScriptRoot '..\init.ps1'
$pwsh = (Get-Process -Id $PID).Path

function Test-Restore {
    Param(
        [string]$Name,
        [switch]$Tools,
        [switch]$Interactive,
        [switch]$Fail
    )

    $command = @'
function global:dotnet {
    Write-Output "DOTNET: $($args -join ' ')"
    if (FAIL_RESTORE) {
        Write-Output 'No local versions of package sample'
        $global:LASTEXITCODE = 1
    } else {
        $global:LASTEXITCODE = 0
    }
}
& 'INIT_PATH' -NoPrerequisites -NoRestore:SKIP_PACKAGES -NoToolRestore:SKIP_TOOLS -Interactive:INTERACTIVE_RESTORE
if (!$?) { exit 1 }
exit 0
'@
    $command = $command.Replace('INIT_PATH', $initPath.Replace("'", "''")).
        Replace('FAIL_RESTORE', "`$$($Fail.IsPresent)").
        Replace('SKIP_PACKAGES', "`$$($Tools.IsPresent)").
        Replace('SKIP_TOOLS', "`$$(!$Tools.IsPresent)").
        Replace('INTERACTIVE_RESTORE', "`$$($Interactive.IsPresent)")
    $encodedCommand = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
    $PSNativeCommandUseErrorActionPreference = $false
    $output = & $pwsh -NoLogo -NoProfile -NonInteractive -EncodedCommand $encodedCommand 2>&1
    $exitCode = $LASTEXITCODE
    $calls = @($output | Where-Object { "$_" -like 'DOTNET: *' })
    $expectedCommand = if ($Tools) { 'DOTNET: tool restore' } else { 'DOTNET: restore' }
    if ($Interactive) {
        $expectedCommand += ' --interactive'
    }

    if ($calls.Count -ne 1 -or $calls[0] -ne $expectedCommand) {
        throw "${Name}: expected one '$expectedCommand' call; got '$($calls -join '; ')'."
    }
    if (($exitCode -eq 0) -eq $Fail.IsPresent) {
        throw "${Name}: unexpected exit code $exitCode."
    }
    if ($Fail) {
        $expectedError = if ($Tools) { 'Failure while restoring dotnet CLI tools.' } else { 'Failure while restoring packages.' }
        if (($output -join "`n") -notlike "*$expectedError*") {
            throw "${Name}: missing restore error in output: $($output -join "`n")"
        }
    }

    Write-Host "PASS: $Name"
}

Test-Restore -Name 'Package restore'
Test-Restore -Name 'Interactive package restore' -Interactive
Test-Restore -Name 'Tool restore' -Tools
Test-Restore -Name 'Interactive tool restore' -Tools -Interactive
Test-Restore -Name 'Package restore fails without retrying' -Fail
Test-Restore -Name 'Tool restore fails without retrying' -Tools -Fail
Write-Host 'All restore checks passed.'
exit 0
