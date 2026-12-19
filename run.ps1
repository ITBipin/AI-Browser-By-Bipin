<#
.SYNOPSIS
    Root shortcut script to launch AI Browser By Bipin directly.
#>
param(
    [switch]$Private,
    [switch]$Rebuild
)

& (Join-Path $PSScriptRoot 'scripts\run.ps1') @PSBoundParameters
