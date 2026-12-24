#requires -Version 7.0
<#
.SYNOPSIS
Проверка автономного Cloud Beat APK до установки или передачи в RuStore.
.EXAMPLE
./Verify-CloudBeatApk.ps1 -Mode Preview -Apk ./preview.apk -VersionCode 2 -ReferenceApk ./previous.apk -ReportPath ./preview.json
.EXAMPLE
./Verify-CloudBeatApk.ps1 -Mode Release -Apk ./release.apk -VersionCode 3 -CertificateSha256 $publicCertFingerprint -ReportPath ./release.json
.NOTES
Проверяются один подписант, отпечаток сертификата, выравнивание, манифест и признаки известных рекламных SDK.
Поиск строк не исключает обфускацию или неизвестные SDK. Дополнительно проверяйте зависимости Gradle.
Результат — JSON в stdout и, если указан путь, в файле. При ошибке отчёт не обновляется.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $Apk,
    [Parameter(Mandatory)][ValidateSet('Preview','Release')][string] $Mode,
    [Parameter(Mandatory)][ValidateRange(1,2100000000)][int] $VersionCode,
    [ValidateNotNullOrEmpty()][string] $VersionName = '1.0.0',
    [string] $ReferenceApk,
    [string] $CertificateSha256,
    [string] $ReportPath
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$package = 'com.dogmaruz.cloudbeat'
$expectedPermissions = @('android.permission.VIBRATE', "$package.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION")
$android = Join-Path $env:LOCALAPPDATA 'Unity/Editors/6000.5.5f1/Editor/Data/PlaybackEngines/AndroidPlayer'
$buildTools = Join-Path $android 'SDK/build-tools/36.0.0'
$aapt = Join-Path $buildTools 'aapt.exe'
$zipalign = Join-Path $buildTools 'zipalign.exe'
$java = Join-Path $android 'OpenJDK/bin/java.exe'
$signer = Join-Path $buildTools 'lib/apksigner.jar'
foreach ($file in @($aapt, $zipalign, $java, $signer)) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Не найден инструмент Unity Android SDK — $file" }
}

# Read both pipes concurrently. A Java or SDK warning on stderr is not an exit status.
function Invoke-CloudBeatTool([string] $File, [string[]] $Arguments) {
    $info = [Diagnostics.ProcessStartInfo]::new($File)
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    $info.StandardOutputEncoding = $info.StandardErrorEncoding = [Text.Encoding]::UTF8
    foreach ($argument in $Arguments) { $info.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($info)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        $process.WaitForExit()
        $result = $stdout.GetAwaiter().GetResult()
        $diagnostic = $stderr.GetAwaiter().GetResult()
        if ($process.ExitCode -ne 0) {
            $reason = ($diagnostic + [Environment]::NewLine + $result).Trim()
            throw "$([IO.Path]::GetFileName($File)) завершился с кодом $($process.ExitCode). $($reason.Substring(0,[Math]::Min(800,$reason.Length)))"
        }
        if ($diagnostic.Trim()) { Write-Verbose "$([IO.Path]::GetFileName($File)) отправил диагностическое сообщение в stderr" }
        return $result
    } finally { $process.Dispose() }
}

function Get-CloudBeatField([string] $Text, [string] $Pattern, [string] $Label) {
    $found = [regex]::Matches($Text, $Pattern, [Text.RegularExpressions.RegexOptions]::Multiline)
    if ($found.Count -ne 1) { throw "Не удалось однозначно определить поле $Label" }
    return $found[0].Groups[1].Value
}

function Get-CloudBeatSignature([string] $Path) {
    $raw = Invoke-CloudBeatTool $java @(
        '-XX:-UsePerfData','-Duser.language=en','-Duser.country=US','-Dfile.encoding=UTF-8',
        '-jar', $signer, 'verify', '--verbose', '--print-certs', $Path
    )
    if ($raw -cnotmatch '(?m)^Number of signers: 1\s*$') { throw 'Ожидается один подписант APK' }
    $digest = Get-CloudBeatField $raw '^Signer #1 certificate SHA-256 digest: ([0-9A-Fa-f]{64})\s*$' 'SHA-256 сертификата'
    $subject = Get-CloudBeatField $raw '^Signer #1 certificate DN: ([^\r\n]+)' 'DN сертификата'
    $schemes = @([regex]::Matches($raw,'(?m)^Verified using (v[\d.]+) scheme [^\r\n]+: true\s*$') |
        ForEach-Object { $_.Groups[1].Value })
    if ($schemes.Count -eq 0) { throw 'Не определена подтверждённая схема подписи APK' }
    # The report deliberately omits the certificate subject and all key material.
    return [pscustomobject]@{
        verified = $true
        schemes = $schemes
        certificateSha256 = $digest.ToUpperInvariant()
        androidDebug = $subject -match '(?:^|,\s*)CN\s*=\s*"?Android Debug"?(?:\s*,|\s*$)'
    }
}

function Get-CloudBeatBoolean([string] $Attributes, [string] $Name, [bool] $Required) {
    $values = [regex]::Matches($Attributes, "(?m)^\s*A: android:$Name(?:\(0x[\da-fA-F]+\))?=([^\r\n]+)")
    if ($values.Count -eq 0 -and !$Required) { return $false }
    if ($values.Count -ne 1) { throw "Манифест должен явно задавать android:$Name" }
    switch -Regex ($values[0].Groups[1].Value.Trim()) {
        '^(\(type 0x12\)0x0+|false)$' { return $false }
        '^(\(type 0x12\)0x[0-9a-f]+|true)$' { return $true }
        default { throw "Не удалось проверить значение android:$Name" }
    }
}

function Test-CloudBeatPayload([string] $Path, [string] $Manifest) {
    # DEX class descriptors use slashes, XML and IL2CPP metadata usually use dots.
    $markers = @(
        'com.yandex.mobile.ads','com.yandex.mobileads','YandexMobileAds','YandexAds',
        'com.google.android.gms.ads','com.google.ads','GoogleMobileAds','AdMob',
        'com.unity3d.ads','com.unity3d.services.ads','UnityEngine.Advertisements.',
        'com.ironsource','com.applovin','com.facebook.ads','com.my.target',
        'com.bytedance.sdk.openadsdk','com.inmobi.ads','com.chartboost','com.vungle',
        'libunityads','libyandexmobileads','play-services-ads','yandex-mobile-ads'
    )
    $pattern = ($markers | ForEach-Object { [regex]::Escape($_).Replace('\.','[./]') }) -join '|'
    $search = [regex]::new($pattern, 'IgnoreCase, CultureInvariant, Compiled')
    $hits = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $references = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $optionalId = 'com.google.android.gms.ads.identifier.AdvertisingIdClient'
    $optionalUnity = 'UnityEngine.Advertisements'
    foreach ($match in $search.Matches($Manifest)) { [void]$hits.Add($match.Value) }
    $checked = 0
    $zip = [IO.Compression.ZipFile]::OpenRead($Path)
    try {
        $abis = @($zip.Entries | ForEach-Object {
            if ($_.FullName -cmatch '^lib/([^/]+)/[^/]+\.so$') { $Matches[1] }
        } | Sort-Object -Unique)
        if (!$zip.GetEntry('classes.dex') -or !$zip.GetEntry('lib/arm64-v8a/libil2cpp.so')) {
            throw 'В APK отсутствуют classes.dex или IL2CPP для ARM64'
        }
        $buffer = [byte[]]::new(1MB)
        foreach ($entry in $zip.Entries) {
            foreach ($match in $search.Matches($entry.FullName)) { [void]$hits.Add($match.Value) }
            if ($entry.FullName -notmatch '\.(dex|so|dll|xml|json|arsc|properties)$|(^|/)global-metadata\.dat$') { continue }
            $checked++
            $stream = $entry.Open()
            try {
                $tail = ''
                $position = 0L
                while (($n = $stream.Read($buffer,0,$buffer.Length)) -gt 0) {
                    $position += $n
                    $chunk = $tail + [Text.Encoding]::ASCII.GetString($buffer,0,$n)
                    # The stock Unity player contains an optional reflection lookup in DEX
                    # and an assembly-name list in IL2CPP metadata. Neither is a loaded SDK.
                    # Actual DEX class descriptors (Lcom/google/.../ads/...) still fail.
                    $tail = $chunk.Substring([Math]::Max(0,$chunk.Length-128))
                    if ($entry.Name -eq 'global-metadata.dat' -and $chunk.Contains($optionalUnity)) {
                        [void]$references.Add($optionalUnity)
                    }
                    if ($entry.Name -like '*.dex' -and $chunk.Contains($optionalId)) {
                        [void]$references.Add($optionalId)
                        $chunk = $chunk.Replace($optionalId, (' ' * $optionalId.Length))
                    }
                    foreach ($match in $search.Matches($chunk)) {
                        # Reconsider a possible partial reflection string with the next chunk.
                        if ($position -lt $entry.Length -and $match.Index -gt $chunk.Length-128) { continue }
                        [void]$hits.Add($match.Value)
                    }
                }
            } finally { $stream.Dispose() }
        }
        return [pscustomobject]@{
            abis = $abis
            scannedEntries = $checked
            sdkMarkers = $markers
            optionalReferences = @($references | Sort-Object)
            matches = @($hits | Sort-Object)
        }
    } finally { $zip.Dispose() }
}

$target = Get-Item -LiteralPath $Apk
if ($target.PSIsContainer -or $target.Extension -ne '.apk') { throw 'Укажите файл APK' }
if ($ReportPath -and [IO.Path]::GetExtension($ReportPath) -ne '.json') { throw 'Отчёт должен иметь расширение .json' }
$preview = $Mode -eq 'Preview'
if ($preview) {
    if (!$ReferenceApk) { throw 'В режиме Preview нужен предыдущий APK в -ReferenceApk' }
    $reference = Get-Item -LiteralPath $ReferenceApk
    if ($reference.PSIsContainer -or $target.FullName -eq $reference.FullName) { throw 'Укажите отдельный предыдущий APK' }
    $referenceInfo = Invoke-CloudBeatTool $aapt @('dump','badging',$reference.FullName)
    $referencePackage = Get-CloudBeatField $referenceInfo "^package: name='([^']+)'" 'package эталона'
    if ($referencePackage -cne $package) { throw 'Эталон Preview относится к другому приложению' }
    $priorSignature = Get-CloudBeatSignature $reference.FullName
    if (!$priorSignature.androidDebug) { throw 'Для Preview ожидается эталон с подписью Android Debug' }
    $expectedDigest = $priorSignature.certificateSha256
} else {
    $expectedDigest = ($CertificateSha256 -replace '[:\s-]','').ToUpperInvariant()
    if ($expectedDigest -cnotmatch '^[A-F0-9]{64}$') {
        throw 'Для Release укажите -CertificateSha256 с SHA-256 публичного сертификата подписи APK'
    }
}

$guard = [IO.File]::Open($target.FullName, 'Open', 'Read', 'Read')
try {
    $badging = Invoke-CloudBeatTool $aapt @('dump','badging',$target.FullName)
    $manifest = Invoke-CloudBeatTool $aapt @('dump','xmltree',$target.FullName,'AndroidManifest.xml')
    $actualPackage = Get-CloudBeatField $badging "^package: name='([^']+)'" 'package'
    $code = [long](Get-CloudBeatField $badging "^package: .* versionCode='([0-9]+)'" 'versionCode')
    $version = Get-CloudBeatField $badging "^package: .* versionName='([^']+)'" 'versionName'
    $label = Get-CloudBeatField $badging "^application-label-ru:'([^']+)'" 'название для русской локали'
    $defaultLabel = Get-CloudBeatField $badging "^application-label:'([^']+)'" 'название по умолчанию'
    $native = Get-CloudBeatField $badging '^native-code:\s*([^\r\n]+)' 'native-code'
    $application = Get-CloudBeatField $manifest '^\s*E: application(?:\s[^\r\n]*)?\r?\n((?:[ \t]*A:[^\r\n]*\r?\n)+)' 'application'
    $backup = Get-CloudBeatBoolean $application 'allowBackup' $true
    $debuggable = Get-CloudBeatBoolean $application 'debuggable' $false
    # Include permissions qualified by API level, even when omitted from badging.
    $permissions = @(
        foreach ($node in [regex]::Matches($manifest,'(?m)^\s*E: uses-permission(?:-sdk-\w+)?\b[^\r\n]*\r?\n((?:[ \t]*A:[^\r\n]*\r?\n)+)')) {
            Get-CloudBeatField $node.Groups[1].Value '^\s*A: android:name(?:\(0x[\da-fA-F]+\))?="([^"]+)"' 'разрешение'
        }
        foreach ($match in [regex]::Matches($badging,"(?m)^uses-permission[^:]*: name='([^']+)'")) { $match.Groups[1].Value }
    ) | Sort-Object -Unique -CaseSensitive
    $permissions = @($permissions)
    $signature = Get-CloudBeatSignature $target.FullName
    $null = Invoke-CloudBeatTool $zipalign @('-c','-P','16','4',$target.FullName)
    $payload = Test-CloudBeatPayload $target.FullName $manifest
    $errors = @(
        if ($actualPackage -cne $package) { "пакет $actualPackage вместо $package" }
        if ($code -ne $VersionCode) { "versionCode $code вместо $VersionCode" }
        if ($version -cne $VersionName) { "versionName $version вместо $VersionName" }
        $expectedLabel = if ($preview -and $VersionCode -lt 4) { 'Ритм облаков' } else { 'Cloud Beat' }
        if ($label -cne $expectedLabel -or $defaultLabel -cne $expectedLabel) { "названия «$label» и «$defaultLabel» вместо «$expectedLabel»" }
        if ($native.Trim() -cne "'arm64-v8a'" -or ($payload.abis -join ',') -cne 'arm64-v8a') { "ожидается только ARM64, найдено $native" }
        if ($backup) { 'android:allowBackup включён' }
        if ($debuggable -or $badging -cmatch '(?m)^application-debuggable\b') { 'android:debuggable включён' }
        foreach ($value in $permissions) { if ($value -cnotin $expectedPermissions) { "лишнее разрешение $value" } }
        foreach ($value in $expectedPermissions) { if ($value -cnotin $permissions) { "отсутствует разрешение $value" } }
        if ($signature.androidDebug -ne $preview) { "подпись Android Debug не соответствует режиму $Mode" }
        if ($signature.certificateSha256 -cne $expectedDigest) { 'не совпадает SHA-256 сертификата' }
        if ($payload.matches.Count) { "обнаружены признаки рекламного SDK — $($payload.matches -join ', ')" }
    )
    if ($errors.Count) { throw "Проверка APK не пройдена. $($errors -join '. ')" }

    $report = [ordered]@{
        passed = $true
        mode = $Mode
        verifiedUtc = [DateTime]::UtcNow.ToString('o')
        apk = $target.Name
        bytes = $guard.Length
        sha256 = (Get-FileHash -LiteralPath $target.FullName -Algorithm SHA256).Hash
        package = $actualPackage
        versionCode = $code
        versionName = $version
        labelRu = $label
        labelDefault = $defaultLabel
        minSdk = [int](Get-CloudBeatField $badging "^sdkVersion:'(\d+)'" 'minSdk')
        targetSdk = [int](Get-CloudBeatField $badging "^targetSdkVersion:'(\d+)'" 'targetSdk')
        allowBackup = $backup
        debuggable = $debuggable
        permissions = $permissions
        nativeCode = $payload.abis
        zipalign16KiB = $true
        signature = $signature
        expectedCertificateSha256 = $expectedDigest
        adSdkScan = $payload
        buildTools = '36.0.0'
    } | ConvertTo-Json -Depth 6
} finally { $guard.Dispose() }

if ($ReportPath) {
    $destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($ReportPath)
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
    [IO.File]::WriteAllText($destination, $report + [Environment]::NewLine, [Text.UTF8Encoding]::new($false))
}
$report
