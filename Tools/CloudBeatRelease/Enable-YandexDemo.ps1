#requires -Version 7.0
# Compatibility entry point for existing phone test builds.
[CmdletBinding()]
param([Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $ProjectPath)
& "$PSScriptRoot/Enable-CloudBeatAds.ps1" -ProjectPath $ProjectPath -Mode TestAds
