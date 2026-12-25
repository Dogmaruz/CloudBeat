#requires -Version 7.0
<#
.SYNOPSIS
Проверка кандидата Cloud Beat или его локальная подпись для RuStore.
.EXAMPLE
./Sign-RuStoreCandidate.ps1 -Candidate $apk -CheckOnly
.EXAMPLE
./Sign-RuStoreCandidate.ps1 -Candidate $apk -Keystore $store -KeyAlias $alias -CertificateSha256 $fingerprint -VersionCode 12 -LastVersionCode 0
.NOTES
Укажите SHA-256 публичного сертификата издателя. Пароли вводятся только
в скрытых приглашениях терминала. При совпадении паролей во втором
приглашении нажмите Enter. Скрипт ничего не отправляет в магазин.
#>
[CmdletBinding(DefaultParameterSetName='Sign')]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $Candidate,
    [Parameter(Mandatory, ParameterSetName='Sign')][ValidateNotNullOrEmpty()][string] $Keystore,
    [Parameter(Mandatory, ParameterSetName='Sign')][ValidateNotNullOrEmpty()][string] $KeyAlias,
    [Parameter(Mandatory, ParameterSetName='Sign')][ValidateNotNullOrEmpty()][string] $CertificateSha256,
    [ValidateRange(1,2100000000)][int] $VersionCode = 12,
    [ValidateRange(0,2100000000)][int] $LastVersionCode = 0,
    [Parameter(Mandatory, ParameterSetName='Check')][switch] $CheckOnly
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$version = '1.0.0'
$package = 'com.dogmaruz.cloudbeat'
$repo = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").ProviderPath
$verify = Join-Path $PSScriptRoot 'Verify-CloudBeatApk.ps1'

function Assert-CloudBeatReport($Report, [string] $Mode, [string] $Digest) {
    if ($Report -isnot [pscustomobject] -or $Report.passed -isnot [bool] -or !$Report.passed -or
        $Report.mode -isnot [string] -or $Report.mode -cne $Mode -or
        $Report.package -isnot [string] -or $Report.package -cne $package -or
        $Report.versionName -isnot [string] -or $Report.versionName -cne $version -or
        ($Report.versionCode -isnot [long] -and $Report.versionCode -isnot [int]) -or $Report.versionCode -ne $VersionCode -or
        $Report.sha256 -isnot [string] -or $Report.sha256 -notmatch '^[0-9a-fA-F]{64}$' -or $Report.sha256 -ne $Digest) {
        throw "Отчёт $Mode не совпадает с пакетом, версией или SHA-256 файла APK."
    }
}

function Write-CloudBeatPassword([IO.StreamWriter] $Writer, [Security.SecureString] $Secret) {
    # apksigner reads one line per secret. Never put secrets in arguments or the environment.
    $chars = [char[]]::new($Secret.Length)
    $pointer = [Runtime.InteropServices.Marshal]::SecureStringToBSTR($Secret)
    try {
        [Runtime.InteropServices.Marshal]::Copy($pointer, $chars, 0, $chars.Length)
        if ($chars -contains [char]10 -or $chars -contains [char]13) { throw 'Пароль содержит перенос строки.' }
        $Writer.WriteLine($chars)
    } finally {
        [Array]::Clear($chars, 0, $chars.Length)
        [Runtime.InteropServices.Marshal]::ZeroFreeBSTR($pointer)
    }
}

function Invoke-CloudBeatLocalSigning([string] $Target) {
    $android = Join-Path $env:LOCALAPPDATA 'Unity/Editors/6000.5.5f1/Editor/Data/PlaybackEngines/AndroidPlayer'
    $java = Join-Path $android 'OpenJDK/bin/java.exe'
    $jar = Join-Path $android 'SDK/build-tools/36.0.0/lib/apksigner.jar'
    if (!(Test-Path -LiteralPath $java -PathType Leaf) -or !(Test-Path -LiteralPath $jar -PathType Leaf)) {
        throw 'Не найдены Java и apksigner из Android Build Support.'
    }
    if ([Console]::IsInputRedirected) { throw 'Для подписи запустите скрипт в интерактивном PowerShell.' }
    $info = [Diagnostics.ProcessStartInfo]::new($java)
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardInput = $info.RedirectStandardOutput = $info.RedirectStandardError = $true
    $info.StandardInputEncoding = [Text.UTF8Encoding]::new($false)
    foreach ($option in 'JAVA_TOOL_OPTIONS','_JAVA_OPTIONS','JDK_JAVA_OPTIONS') {
        [void]$info.Environment.Remove($option)
    }
    foreach ($arg in '-XX:-UsePerfData','-Dfile.encoding=UTF-8','-jar',$jar,'sign','--ks',$key.FullName,
        '--ks-key-alias',$KeyAlias,'--ks-pass','stdin','--key-pass','stdin','--v4-signing-enabled','false',
        '--out',$Target,$inputApk.FullName) {
        $info.ArgumentList.Add($arg)
    }
    $storePass = $keyPass = $null
    try {
        $storePass = Read-Host 'Пароль хранилища' -AsSecureString
        if (!$storePass.Length) { throw 'Пароль хранилища не введён.' }
        $keyPass = Read-Host 'Пароль ключа или Enter, если он такой же' -AsSecureString
        $process = [Diagnostics.Process]::Start($info)
        try {
            $stdout = $process.StandardOutput.BaseStream.CopyToAsync([IO.Stream]::Null)
            $stderr = $process.StandardError.BaseStream.CopyToAsync([IO.Stream]::Null)
            try {
                Write-CloudBeatPassword $process.StandardInput $storePass
                if ($keyPass.Length) { Write-CloudBeatPassword $process.StandardInput $keyPass }
                else { Write-CloudBeatPassword $process.StandardInput $storePass }
            } finally {
                $process.StandardInput.Close()
                $process.WaitForExit()
                [Threading.Tasks.Task]::WaitAll([Threading.Tasks.Task[]]@($stdout,$stderr))
            }
            if ($process.ExitCode) { throw 'apksigner не смог подписать APK. Проверьте хранилище, псевдоним и пароли.' }
        } finally { $process.Dispose() }
    } finally {
        if ($null -ne $storePass) { $storePass.Dispose() }
        if ($null -ne $keyPass) { $keyPass.Dispose() }
    }
}

if ($VersionCode -le $LastVersionCode) { throw 'Код должен превышать последний номер в RuStore.' }
$inputApk = Get-Item -LiteralPath $Candidate -Force
if ($inputApk -isnot [IO.FileInfo] -or $inputApk.Extension -ine '.apk' -or $inputApk.LinkType) {
    throw 'Укажите исходный файл APK кандидата.'
}
$reportPath = Join-Path $inputApk.DirectoryName 'verification.json'
if (!(Test-Path -LiteralPath $reportPath -PathType Leaf)) { throw 'Рядом с кандидатом отсутствует verification.json.' }
$expected = Get-Content -LiteralPath $reportPath -Raw -Encoding utf8 | ConvertFrom-Json
# Hold a read-only share on the exact candidate through validation and signing.
$lock = [IO.File]::Open($inputApk.FullName, 'Open', 'Read', 'Read')
try {
    $hash = (Get-FileHash -LiteralPath $inputApk.FullName -Algorithm SHA256).Hash
    Assert-CloudBeatReport $expected 'Candidate' $hash
    $checked = & $verify -Mode Candidate -Apk $inputApk.FullName -VersionCode $VersionCode -VersionName $version | ConvertFrom-Json
    Assert-CloudBeatReport $checked 'Candidate' $hash
    if ($PSCmdlet.ParameterSetName -eq 'Check') {
        Write-Output "Проверен кандидат $package $version ($VersionCode), SHA-256 $hash. Подпись не выполнялась."
        return
    }

    $digest = ($CertificateSha256 -replace '[:\s-]','').ToUpperInvariant()
    if ($digest -cnotmatch '^[A-F0-9]{64}$') { throw 'Нужен SHA-256 публичного сертификата издателя.' }
    if (!(Test-Path -LiteralPath $Keystore -PathType Leaf)) { throw 'Не найдено хранилище издателя.' }
    $key = Get-Item -LiteralPath $Keystore -Force
    if ($key.LinkType -or $key.Name -ieq 'debug.keystore' -or
        $key.FullName.StartsWith($repo+'\',[StringComparison]::OrdinalIgnoreCase) -or
        [string]::IsNullOrWhiteSpace($KeyAlias) -or $KeyAlias -ieq 'androiddebugkey') {
        throw 'Нужны хранилище издателя за пределами проекта и релизный псевдоним.'
    }

    $release = $repo
    foreach ($segment in 'CloudBeat','Builds','CloudBeat1','Release') {
        $release = Join-Path $release $segment
        if ((Test-Path -LiteralPath $release) -and
            ((Get-Item -LiteralPath $release -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Папка выпуска не должна проходить через ссылку.'
        }
    }
    $output = Join-Path $release "$version-$VersionCode"
    if (Test-Path -LiteralPath $output) { throw 'Итоговый каталог уже существует. Перезапись запрещена.' }
    [void][IO.Directory]::CreateDirectory($release)
    $stage = Join-Path $release ('.signing-' + [guid]::NewGuid().ToString('N'))
    [void](New-Item -ItemType Directory -Path $stage)
    $signed = Join-Path $stage 'CloudBeat-release.apk'
    $receipt = Join-Path $stage 'verification.json'
    try {
        Invoke-CloudBeatLocalSigning $signed
        $null = & $verify -Mode Release -Apk $signed -VersionCode $VersionCode -VersionName $version -CertificateSha256 $digest -ReportPath $receipt
        $result = Get-Content -LiteralPath $receipt -Raw -Encoding utf8 | ConvertFrom-Json
        Assert-CloudBeatReport $result 'Release' (Get-FileHash -LiteralPath $signed -Algorithm SHA256).Hash
        if (!$result.signature.verified -or $result.signature.androidDebug -or $result.signature.certificateSha256 -cne $digest) {
            throw 'Не подтверждён сертификат издателя.'
        }
        # A same-volume directory rename publishes the verified pair atomically and refuses an existing version.
        [IO.Directory]::Move($stage, $output)
    } finally {
        if (Test-Path -LiteralPath $stage -PathType Container) {
            foreach ($file in $signed, $receipt) {
                if (Test-Path -LiteralPath $file -PathType Leaf) { Remove-Item -LiteralPath $file -Force }
            }
            [IO.Directory]::Delete($stage, $false)
        }
    }
    Write-Output "Подпись и проверка завершены. Файлы в $output. Загрузки в RuStore не было."
} finally { $lock.Dispose() }
