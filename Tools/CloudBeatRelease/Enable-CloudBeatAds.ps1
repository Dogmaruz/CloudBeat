#requires -Version 7.0
# Stage the pinned Unity Lite bridge in exactly one kind of temporary project.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $ProjectPath,
    [Parameter(Mandatory)][ValidateSet('TestAds','Release')][string] $Mode
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$temp = (Resolve-Path -LiteralPath $env:TEMP).ProviderPath
$root = Get-Item -LiteralPath $ProjectPath -Force
if (!$root.PSIsContainer -or $root.Parent.FullName -ne $temp -or
    ($root.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw 'Only an isolated project directly under TEMP can be staged.'
}
function Assert-PlainPath([string] $Path) {
    $file = Get-Item -LiteralPath $Path -Force
    if (($file.Attributes -band [IO.FileAttributes]::ReparsePoint) -or $file.LinkType) {
        throw "Links are not allowed in the staging path: $Path"
    }
}
if ($Mode -eq 'Release') {
    if ($root.Name -cnotmatch '^CloudBeatRelease-([a-f0-9]{32})$') { throw 'Expected an isolated release project.' }
    $job = $Matches[1]
    $marker = Join-Path $root.FullName '.cloudbeat-build'
    Assert-PlainPath $marker
    if ([IO.File]::ReadAllText($marker) -cne $job) { throw 'Release marker mismatch.' }
    $define = 'CLOUDBEAT_YANDEX_RELEASE'
    $code = '[1-9][0-9]*'
} else {
    if ($root.Name -cnotmatch '^CloudBeatV([1-9][0-9]*)-[a-zA-Z0-9]{10}$') { throw 'Expected an isolated demo project.' }
    $code = $Matches[1]
    $marker = Join-Path $root.FullName ".cloudbeat-v$code"
    Assert-PlainPath $marker
    if ([IO.File]::ReadAllText($marker).TrimEnd([char[]]"`r`n") -cnotmatch "^CloudBeat-1\.0\.0-$code-[a-z0-9]+$") {
        throw 'Invalid Cloud Beat ownership marker.'
    }
    $define = 'CLOUDBEAT_YANDEX_DEMO'
}
$assets = Join-Path $root.FullName 'Assets'
$settings = Join-Path $root.FullName 'ProjectSettings/ProjectSettings.asset'
foreach ($location in @($assets,(Split-Path -Parent $settings),$settings)) { Assert-PlainPath $location }
$config = [IO.File]::ReadAllText($settings)
if ($config -cnotmatch '(?m)^    Android: com\.dogmaruz\.cloudbeat\r?$' -or
    $config -cnotmatch "(?m)^  AndroidBundleVersionCode: $code\r?$" -or
    $config -cnotmatch '(?m)^  bundleVersion: 1\.0\.0\r?$') {
    throw 'Unexpected application identifier or version in temporary project.'
}

# Preserve other modes and unrelated defines.
$eol = if ($config.Contains("`r`n")) { "`r`n" } else { "`n" }
foreach ($flag in 'useCustomMainGradleTemplate','useCustomGradlePropertiesTemplate','useCustomGradleSettingsTemplate') {
    $pattern = "(?m)^  $($flag): [01](?=\r?$)"
    if ([regex]::Matches($config,$pattern).Count -ne 1) { throw "Cannot locate $flag exactly once." }
    $config = $config -creplace $pattern, "  $($flag): 1"
}
$empty = '(?m)^  scriptingDefineSymbols: \{\}(?=\r?$)'
if ([regex]::Matches($config,$empty).Count -eq 1) {
    $config = $config -creplace $empty, "  scriptingDefineSymbols:$($eol)    Android: $define"
} elseif ($config -cnotmatch "(?m)^  scriptingDefineSymbols:\r?\n    Android: $define\r?$") {
    throw 'Expected an empty scriptingDefineSymbols map or the same Android ad mode.'
}

$source = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'YandexDemo/Assets')).ProviderPath
$bridge = Join-Path $source 'Plugins/Android/yandex-ads-unity-plugin.aar'
if ((Get-FileHash -LiteralPath $bridge).Hash -ne '0839F3EB5A23982626D40D484EED7F0EF3E688B6A52B134BA92337822805135D') {
    throw 'Unexpected Yandex Unity Android bridge.'
}
$items = @(Get-ChildItem -LiteralPath $source -Force -Recurse)
# Check every existing destination before adding files or editing ProjectSettings.
foreach ($item in $items) {
    Assert-PlainPath $item.FullName
    $relative = [IO.Path]::GetRelativePath($source,$item.FullName)
    $target = Join-Path $assets $relative
    if (Test-Path -LiteralPath $target) {
        Assert-PlainPath $target
        if ($item.PSIsContainer -ne (Get-Item -LiteralPath $target -Force).PSIsContainer) {
            throw "Destination type conflict: $relative"
        }
        if (!$item.PSIsContainer -and (Get-FileHash -LiteralPath $target).Hash -ne (Get-FileHash -LiteralPath $item.FullName).Hash) {
            throw "Refusing to overwrite an unrelated file: $relative"
        }
    }
}
$files = @($items | Where-Object { !$_.PSIsContainer })
foreach ($item in $files) {
    $target = Join-Path $assets ([IO.Path]::GetRelativePath($source,$item.FullName))
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($target))
    if (![IO.File]::Exists($target)) { [IO.File]::Copy($item.FullName,$target,$false) }
}
[IO.File]::WriteAllText($settings,$config,[Text.UTF8Encoding]::new($false))
[pscustomobject]@{ Project = $root.FullName; AndroidDefine = $define; Sdk = '8.7.0'; StagedFiles = $files.Count }
