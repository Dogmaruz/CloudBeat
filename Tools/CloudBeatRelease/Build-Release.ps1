#requires -Version 7.0
<#
.SYNOPSIS
Build and verify a signed Cloud Beat APK with production Yandex placements. No store upload.
.DESCRIPTION
Supply public configuration from New-Publication.ps1. Enter credentials only
in the interactive terminal. Never pass passwords in the command line.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PublisherConfig,
    [Parameter(Mandatory)][string]$Keystore,
    [Parameter(Mandatory)][string]$KeyAlias,
    [Parameter(Mandatory)][string]$CertificateSha256,
    [Parameter(Mandatory)][ValidateRange(0,2100000000)][int]$LastVersionCode,
    [Parameter(Mandatory)][ValidateRange(2,2100000000)][int]$VersionCode,
    [switch]$CheckOnly
)
Set-StrictMode -Version Latest
$ErrorActionPreference='Stop'
$repo=(Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).ProviderPath
$project=Join-Path $repo 'CloudBeat'
$unity=Join-Path $env:LOCALAPPDATA 'Unity/Editors/6000.5.5f1/Editor/Unity.exe'
$stageAds=Join-Path $PSScriptRoot 'Enable-CloudBeatAds.ps1'
if(!(Test-Path -LiteralPath $stageAds -PathType Leaf)){throw 'Missing Yandex SDK staging script'}
$settings=Get-Content -LiteralPath "$project/ProjectSettings/ProjectSettings.asset" -Raw
if($settings -notmatch '(?m)^  bundleVersion: (\d+\.\d+\.\d+)\s*$'){throw 'Invalid Unity version name'}
$version=$Matches[1]
if($VersionCode -le $LastVersionCode){throw 'VersionCode must exceed the most recent uploaded code'}
$signer=$CertificateSha256.Replace(':','').Trim()
if($signer -notmatch '^[a-fA-F0-9]{64}$'){throw 'Expected the SHA-256 fingerprint of the public certificate'}
$key=Get-Item -LiteralPath $Keystore
if($key.PSIsContainer -or $key.Name -eq 'debug.keystore' -or
    $key.FullName.StartsWith($repo+'\',[StringComparison]::OrdinalIgnoreCase) -or
    $KeyAlias -eq 'androiddebugkey' -or [string]::IsNullOrWhiteSpace($KeyAlias)){
    throw 'Select a release key outside the repository'
}
$publisher=Get-Content -LiteralPath $PublisherConfig -Raw -Encoding utf8|ConvertFrom-Json
if($publisher -isnot [pscustomobject] -or
    (Compare-Object @('publisher','privacyUrl','supportEmail') @($publisher.PSObject.Properties.Name) -CaseSensitive)){
    throw 'Supply only the three public fields generated in Publisher.json'
}
foreach($name in 'publisher','supportEmail','privacyUrl'){
    if($publisher.$name -isnot [string] -or [string]::IsNullOrWhiteSpace($publisher.$name) -or
        $publisher.$name -match '[\r\n\t<>]|\{\{|\}\}'){throw "Check public field $name"}
}
$uri=[uri]$publisher.privacyUrl
if(!$uri.IsAbsoluteUri -or $uri.Scheme -ne 'https' -or $uri.HostNameType -ne 'Dns' -or
    !$uri.IsDefaultPort -or $uri.UserInfo -or !$uri.Host.Contains('.') -or
    $uri.Host -match '(^|\.)example\.(com|net|org)$|\.(example|test|invalid)$' -or
    $publisher.supportEmail -notmatch '^[^@\s]+@[^@\s]+\.[^@\s]+$' -or
    $publisher.supportEmail -match '@example\.(com|net|org)$|\.(example|test|invalid)$'){
    throw 'Supply a real support address and HTTPS policy URL'
}
$output=Join-Path $project "Builds/CloudBeat1/Release/$version-$VersionCode"
if(Test-Path -LiteralPath $output){throw 'This release output exists. Select a new version code.'}
if(!(Test-Path -LiteralPath $unity)){throw 'Missing Unity 6000.5.5f1'}
if($CheckOnly){Write-Output "Public configuration and paths checked for $version ($VersionCode). Signing not attempted.";return}

$tempRoot=(Resolve-Path -LiteralPath $env:TEMP).ProviderPath
$job=[guid]::NewGuid().ToString('N')
$work=Join-Path $tempRoot "CloudBeatRelease-$job"
New-Item -Path $work -ItemType Directory | Out-Null
Set-Content -LiteralPath "$work/.cloudbeat-build" -Value $job -NoNewline
Write-Output "Isolated project and private build logs: $work"
foreach($part in 'Assets','Packages','ProjectSettings','Library/PackageCache','Library/PackageManager'){
    $source=Join-Path $project $part
    if($part.StartsWith('Library/') -and !(Test-Path -LiteralPath $source)){continue}
    & robocopy.exe $source (Join-Path $work $part) /E /R:2 /W:1 /XJ /MT:8 /NFL /NDL /NP /NJH /NJS
    if($LASTEXITCODE -ge 8){throw "Copy failed for $part"}
}
$copySettings="$work/ProjectSettings/ProjectSettings.asset"
$text=[IO.File]::ReadAllText($copySettings)
if([regex]::Matches($text,'(?m)^  AndroidBundleVersionCode: \d+').Count -ne 1){throw 'Missing Android version code'}
[IO.File]::WriteAllText($copySettings,($text -replace '(?m)^  AndroidBundleVersionCode: \d+', "  AndroidBundleVersionCode: $VersionCode"))
$publisher | ConvertTo-Json | Set-Content -LiteralPath "$work/Assets/Resources/CloudBeat/Legal/Publisher.json" -Encoding utf8
$ads=& $stageAds -ProjectPath $work -Mode Release
if($ads.AndroidDefine -cne 'CLOUDBEAT_YANDEX_RELEASE' -or $ads.Sdk -cne '8.7.0'){
    throw 'Release requires the pinned Yandex SDK and production ad mode'
}
$info=[Diagnostics.ProcessStartInfo]::new($unity)
$info.WorkingDirectory=$work
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$info.WindowStyle=[Diagnostics.ProcessWindowStyle]::Hidden
foreach($arg in '-batchmode','-nographics','-quit','-projectPath',$work,'-buildTarget','Android','-executeMethod',
    'RadioArchipelago.Editor.CloudBeatBuild.ReleaseAndroid','-logFile',"$work/Release.log"){ $info.ArgumentList.Add($arg) }
$info.Environment['CLOUDBEAT_ISOLATED_BUILD']='1'
$info.Environment['JAVA_TOOL_OPTIONS']=("$env:JAVA_TOOL_OPTIONS -Dorg.gradle.daemon=false").Trim()
$info.Environment['CLOUDBEAT_LAST_CODE']=[string]$LastVersionCode
$info.Environment['CLOUDBEAT_KEYSTORE']=$key.FullName
$info.Environment['CLOUDBEAT_ALIAS']=$KeyAlias
try {
    foreach($name in 'STORE','KEY'){
        $secret=Read-Host "Release $name password" -AsSecureString
        try {
            if(!$secret.Length){throw 'Password not supplied'}
            $info.Environment["CLOUDBEAT_${name}_PASSWORD"]=[Net.NetworkCredential]::new('',$secret).Password
        } finally { $secret.Dispose() }
    }
    $process=[Diagnostics.Process]::Start($info)
} finally {
    foreach($name in 'STORE','KEY'){[void]$info.Environment.Remove("CLOUDBEAT_${name}_PASSWORD")}
}
try {
    $process.WaitForExit()
    if($process.ExitCode -ne 0){throw "Unity build failed. See $work/Release.log"}
} finally {$process.Dispose()}
$stage="$work/Builds/CloudBeatRelease"
$apk="$stage/CloudBeat-release.apk"
$verify=Join-Path $PSScriptRoot 'Verify-CloudBeatApk.ps1'
$result=& $verify -Apk $apk -Mode Release -VersionName $version -VersionCode $VersionCode -CertificateSha256 $signer -ReportPath "$stage/verification.json"
$expected=($result|ConvertFrom-Json).sha256
New-Item -ItemType Directory -Path $output|Out-Null
Copy-Item -LiteralPath $apk,"$stage/sources.txt","$stage/verification.json" -Destination $output
if((Get-FileHash -LiteralPath "$output/CloudBeat-release.apk").Hash -ne $expected){throw 'APK copy mismatch'}
Write-Output "Verified local release at $output. No upload performed."

# Remove only this job's disposable Unity copy after export and verification.
try {
    $item=Get-Item -LiteralPath $work -Force
    if(!$item.PSIsContainer -or $item.Parent.FullName -ne $tempRoot -or
       $item.Name -cne "CloudBeatRelease-$job" -or $job -cnotmatch '^[a-f0-9]{32}$' -or
       $item.Attributes -band [IO.FileAttributes]::ReparsePoint -or
       (Get-ChildItem -LiteralPath $item.FullName -Force -Recurse -Attributes ReparsePoint | Select-Object -First 1) -or
       (Test-Path -LiteralPath "$work/.git") -or
       (Get-Content -LiteralPath "$work/.cloudbeat-build" -Raw) -cne $job){
        throw 'Unexpected build folder or link'
    }
    Remove-Item -LiteralPath $item.FullName -Recurse -ErrorAction Stop
} catch {
    Write-Warning "Release preserved. Temporary copy requires inspection: $work. $_"
}
