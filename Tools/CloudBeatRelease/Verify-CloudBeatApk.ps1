#requires -Version 7.0
<#
.SYNOPSIS
Проверка Cloud Beat APK до установки или передачи в RuStore.
.EXAMPLE
./Verify-CloudBeatApk.ps1 -Mode Preview -Apk ./preview.apk -VersionCode 2 -ReferenceApk ./previous.apk -ReportPath ./preview.json
.EXAMPLE
./Verify-CloudBeatApk.ps1 -Mode TestAds -Apk ./demo.apk -VersionCode 7 -ReferenceApk ./previous.apk -ReportPath ./demo.json
.EXAMPLE
./Verify-CloudBeatApk.ps1 -Mode Release -Apk ./release.apk -VersionCode 3 -CertificateSha256 $publicCertFingerprint -ReportPath ./release.json
.NOTES
TestAds использует тестовую подпись Preview и проверяет оба демоблока Яндекса.
Наличие литерала 8.7.0 не подтверждает разрешённую Gradle версию. Сверьте её отдельно.
Проверяются один подписант, отпечаток сертификата, выравнивание, манифест и признаки известных рекламных SDK.
Поиск строк не исключает обфускацию или неизвестные SDK. Дополнительно проверяйте зависимости Gradle.
Результат — JSON в stdout и, если указан путь, в файле. При ошибке отчёт не обновляется.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $Apk,
    [Parameter(Mandatory)][ValidateSet('Preview','Release','TestAds')][string] $Mode,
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
$testAds = $Mode -eq 'TestAds'
if ($testAds) {
    $expectedPermissions += @('android.permission.INTERNET', 'android.permission.ACCESS_NETWORK_STATE')
}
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

function Get-CloudBeatTestAdsMetadata([string] $Manifest, [string] $Resources) {
    # In aapt xmltree a string resource may appear as @0x7f... rather than its name.
    $ageIds = @([regex]::Matches($Resources, '(?m)^[ \t]*(?:spec )?resource (0x[\da-fA-F]+)\s+(?:[^\s:]+:)?string/yandex_mobileads_age_restricted_user\s*:') |
        ForEach-Object { '@' + $_.Groups[1].Value } | Sort-Object -Unique)
    $flags = @{}
    $appIndent = $childIndent = -1
    $nodes = [regex]::Matches($Manifest, '(?m)^([ \t]*)E: (\S+)[^\r\n]*\r?\n((?:[ \t]*A:[^\r\n]*(?:\r?\n|\z))*)')
    foreach ($node in $nodes) {
        $indent = $node.Groups[1].Length
        $tag = $node.Groups[2].Value
        if ($tag -ceq 'application') { $appIndent = $indent; continue }
        if ($appIndent -lt 0) { continue }
        if ($indent -le $appIndent) { break }
        if ($childIndent -lt 0) { $childIndent = $indent }
        if ($indent -ne $childIndent -or $tag -cne 'meta-data') { continue }
        $attributes = $node.Groups[3].Value
        $name = Get-CloudBeatField $attributes '^[ \t]*A: android:name(?:\(0x[\da-fA-F]+\))?=(".*?"|@(?:0x[\da-fA-F]+|string/[\w.]+))(?=\s|$)' 'meta-data name'
        $name = $name.Trim('"')
        if ($name -ceq 'com.yandex.mobile.ads.AUTOMATIC_SDK_INITIALIZATION') { $key = 'automaticInitialization' }
        elseif ($name -ceq '@string/yandex_mobileads_age_restricted_user' -or $name -in $ageIds) { $key = 'ageRestricted' }
        else { continue }
        if ($flags.ContainsKey($key)) { throw "Повторяющийся параметр Яндекс Рекламы — $key" }
        $flags[$key] = Get-CloudBeatBoolean $attributes 'value' $true
    }
    if ($flags['automaticInitialization'] -ne $false -or $flags['ageRestricted'] -ne $true) {
        throw 'Для TestAds требуется явное отключение автоинициализации Яндекс Рекламы и включение возрастного ограничения.'
    }
    return [pscustomobject]$flags
}

function Get-CloudBeatDexDefinitions([IO.Compression.ZipArchiveEntry] $Entry) {
    # DEX 035–040: class_defs -> type_ids -> string_ids. A reference in type_ids
    # or a provider name in an AppMetrica adapter is not a class definition.
    # https://source.android.com/docs/core/runtime/dex-format
    $stream = $Entry.Open()
    try {
        $data = [byte[]]::new($Entry.Length)
        for ($read = 0; $read -lt $data.Length; $read += $n) {
            $n = $stream.Read($data, $read, $data.Length - $read)
            if (!$n) { throw "Обрыв DEX — $($Entry.Name)" }
        }
    } finally { $stream.Dispose() }
    if ($data.Length -lt 112 -or [Text.Encoding]::ASCII.GetString($data,0,8) -cnotmatch '^dex\n0(?:35|37|38|39|40)\x00$' -or
        [BitConverter]::ToUInt32($data,32) -ne $data.Length -or [BitConverter]::ToUInt32($data,36) -ne 112 -or
        [BitConverter]::ToUInt32($data,40) -ne 0x12345678) { throw "Неподдерживаемый заголовок DEX — $($Entry.Name)" }

    $strings = [BitConverter]::ToUInt32($data,56)
    $stringOffset = [BitConverter]::ToUInt32($data,60)
    $types = [BitConverter]::ToUInt32($data,64)
    $typeOffset = [BitConverter]::ToUInt32($data,68)
    $classes = [BitConverter]::ToUInt32($data,96)
    $classOffset = [BitConverter]::ToUInt32($data,100)
    if ($stringOffset + 4L*$strings -gt $data.Length -or $typeOffset + 4L*$types -gt $data.Length -or
        $classOffset + 32L*$classes -gt $data.Length) { throw 'Повреждены таблицы DEX' }

    $yandex = $appMetrica = $false
    $startupClasses = [Collections.Generic.List[string]]::new()
    $identifierCount = 0
    $other = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    for ($i=0; $i -lt $classes; $i++) {
        $type = [BitConverter]::ToUInt32($data,$classOffset + 32*$i)
        if ($type -ge $types) { throw 'Некорректный индекс типа DEX' }
        $index = [BitConverter]::ToUInt32($data,$typeOffset + 4*$type)
        if ($index -ge $strings) { throw 'Некорректный индекс дескриптора DEX' }
        $offset = [BitConverter]::ToUInt32($data,$stringOffset + 4*$index)
        # Skip the ULEB128 length before reading the NUL-terminated descriptor.
        $start = $offset
        do {
            if ($start -ge $data.Length -or $start - $offset -ge 5) { throw 'Некорректная длина строки DEX' }
            $start++
        } while ($data[$start-1] -band 0x80)
        $end = [Array]::IndexOf($data,[byte]0,[int]$start)
        if ($end -le $start -or $data[$start] -ne 76 -or $data[$end-1] -ne 59) { throw 'Повреждён дескриптор класса DEX' }
        $name = [Text.Encoding]::ASCII.GetString($data,$start+1,$end-$start-2)
        if ($name -cin @('com/google/android/play/core/assetpacks/AssetPackManager',
                'com/google/android/play/core/assetpacks/AssetPackManagerFactory','com/unity3d/player/PlayAssetDeliveryUnityWrapper')) {
            $startupClasses.Add($name.Substring($name.LastIndexOf('/')+1))
        }
        if ($name -ceq 'com/yandex/mobile/ads/common/YandexAds') { $yandex = $true }
        if ($name -ceq 'io/appmetrica/analytics/AppMetrica') { $appMetrica = $true }
        if ($name -cmatch '^com/google/android/gms/(?:ads/identifier/|ads_identifier/R(?:\$.*)?$)') {
            $identifierCount++
        } elseif ($name -match '^(com/google/android/gms/(?:internal/)?ads|com/google/ads|com/applovin|com/facebook/ads|com/ironsource|com/admob|com/unity3d/(?:services/)?ads|com/my/target|com/bytedance/sdk/openadsdk|com/inmobi/ads|com/chartboost|com/vungle)/') {
            [void]$other.Add($Matches[1].Replace('/','.'))
        }
    }
    # Unity's optional ClassLoader lookup uses a dotted string. Normal symbolic
    # type references have slashes and are harmless when the manager is absent.
    $probe = [Text.Encoding]::ASCII.GetString($data).Contains('com.google.android.play.core.assetpacks.AssetPackManager')
    return [pscustomobject]@{
        file = $Entry.FullName
        assetPackProbe = $probe
        classDefinitions = $classes
        startupClasses = $startupClasses.ToArray()
        yandex = $yandex
        appMetrica = $appMetrica
        adsIdentifierClasses = $identifierCount
        otherAdPackages = @($other | Sort-Object)
    }
}

function Test-CloudBeatPayload([string] $Path, [string] $Manifest, [bool] $TestAds) {
    # DEX class descriptors use slashes, XML and IL2CPP metadata usually use dots.
    $yandexMarkers = @(
        'com.yandex.mobile.ads','com.yandex.mobileads','YandexMobileAds','YandexAds',
        'libyandexmobileads','yandex-mobile-ads','io.appmetrica.analytics','io.appmetrica.adrevenueadapter'
    )
    $markers = $yandexMarkers + @(
        'com.google.android.gms.ads','com.google.ads','GoogleMobileAds','AdMob',
        'com.unity3d.ads','com.unity3d.services.ads','UnityEngine.Advertisements.',
        'com.ironsource','com.applovin','com.facebook.ads','com.my.target',
        'com.bytedance.sdk.openadsdk','com.inmobi.ads','com.chartboost','com.vungle',
        'libunityads','play-services-ads'
    )
    $pattern = ($markers | ForEach-Object { [regex]::Escape($_).Replace('\.','[./]') }) -join '|'
    $search = [regex]::new($pattern, 'IgnoreCase, CultureInvariant, Compiled')
    $hits = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    $references = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $optionalId = 'com.google.android.gms.ads.identifier.AdvertisingIdClient'
    $optionalUnity = 'UnityEngine.Advertisements'
    # Restrict the optional adapter references to DEX only. The same markers
    # in the manifest, libraries and Unity metadata remain disallowed.
    $adapterStrings = @('AdMob','com.applovin','com.facebook.ads','com.google.android.gms.ads','com.ironsource')
    $strongHits = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    foreach ($match in $search.Matches($Manifest)) {
        [void]$hits.Add($match.Value)
        if ($TestAds) { [void]$strongHits.Add($match.Value) }
    }
    # The demo unit IDs are C# constants. Require both in the actual IL2CPP payload,
    # not a copy in an SDK sample, XML or the native DEX. Never log live unit IDs.
    $units = @('demo-interstitial-yandex','demo-rewarded-yandex')
    $demo = [ordered]@{
        yandexDex = $false
        appMetricaDex = $false
        unityPluginVersionLiteral = $false
        androidVersionLiteral = $false
        demoUnits = @()
        productionUnitFound = $false
        dexFiles = @()
    }
    $metadataCount = 0
    $startup = @()
    $externalProbe = $false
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
            $dex = $entry.Name -like '*.dex'
            $identifierFile = $entry.FullName -ceq 'play-services-ads-identifier.properties'
            foreach ($match in $search.Matches($entry.FullName)) {
                [void]$hits.Add($match.Value)
                if ($TestAds -and $identifierFile) { [void]$references.Add($entry.FullName) }
                elseif ($TestAds) { [void]$strongHits.Add($match.Value) }
            }
            $rootDex = $entry.FullName -cmatch '^classes(?:[2-9]|[1-9][0-9]+)?\.dex$'
            if ($rootDex -or ($TestAds -and $dex)) {
                $definitions = Get-CloudBeatDexDefinitions $entry
                if ($rootDex) {
                    $startup += $definitions.startupClasses
                    $externalProbe = $externalProbe -or $definitions.assetPackProbe
                }
            }
            if ($TestAds -and $dex) {
                $demo.dexFiles += $definitions
                foreach ($other in $definitions.otherAdPackages) { [void]$strongHits.Add($other) }
                if ($rootDex) {
                    if ($definitions.yandex) { $demo.yandexDex = $true }
                    if ($definitions.appMetrica) { $demo.appMetricaDex = $true }
                }
            }
            if ($entry.FullName -notmatch '\.(dex|so|dll|xml|json|arsc|properties)$|(^|/)global-metadata\.dat$') { continue }
            $checked++
            $metadata = $entry.Name -ceq 'global-metadata.dat'
            if ($metadata) { $metadataCount++ }
            $stream = $entry.Open()
            try {
                $tail = ''
                $position = 0L
                while (($n = $stream.Read($buffer,0,$buffer.Length)) -gt 0) {
                    $position += $n
                    $chunk = $tail + [Text.Encoding]::ASCII.GetString($buffer,0,$n)
                    # The stock Unity player contains an optional reflection lookup in DEX
                    # and an assembly-name list in IL2CPP metadata. Neither is a loaded SDK.
                    # TestAds separately checks the actual class definitions in every DEX.
                    $tail = $chunk.Substring([Math]::Max(0,$chunk.Length-128))
                    if ($TestAds -and $metadata) {
                        foreach ($id in $units) {
                            if ($chunk.Contains($id) -and $id -cnotin $demo.demoUnits) { $demo.demoUnits += $id }
                        }
                        if ($chunk.Contains('8.7.0')) { $demo.unityPluginVersionLiteral = $true }
                        # ASCII literals (including UTF-8) and UTF-16LE. The tail covers split matches.
                        if ($chunk -cmatch 'R-M-[0-9]+-[0-9]+|R\x00-\x00M\x00-\x00(?:[0-9]\x00)+-\x00[0-9]') {
                            $demo.productionUnitFound = $true
                        }
                    }
                    if ($TestAds -and $dex -and $chunk.Contains('8.7.0')) { $demo.androidVersionLiteral = $true }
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
                        if (!$TestAds) { continue }
                        $marker = $match.Value.Replace('/','.')
                        if ($dex -and $marker -in $adapterStrings) {
                            [void]$references.Add($match.Value)
                        } elseif (($dex -or $identifierFile) -and $marker -ceq 'play-services-ads' -and
                            $chunk.IndexOf('play-services-ads-identifier',$match.Index,[StringComparison]::Ordinal) -eq $match.Index) {
                            [void]$references.Add('play-services-ads-identifier')
                        } else { [void]$strongHits.Add($match.Value) }
                    }
                }
            } finally { $stream.Dispose() }
        }
        $scan = [ordered]@{
            abis = $abis
            unityStartupClasses = $startup
            assetPackProbe = $externalProbe
            scannedEntries = $checked
            sdkMarkers = $markers
            optionalReferences = @($references | Sort-Object)
            matches = @($hits | Sort-Object)
        }
        if ($TestAds) {
            if ($metadataCount -ne 1 -or $demo.demoUnits.Count -ne $units.Count -or $demo.productionUnitFound) {
                throw 'TestAds требует один global-metadata.dat с обоими демоблоками Яндекса и без боевых ID.'
            }
            if (!$demo.yandexDex -or !$demo.appMetricaDex -or !$demo.unityPluginVersionLiteral) {
                throw 'Не найдены обязательные признаки Android SDK Яндекс Рекламы, AppMetrica или Unity-плагина 8.7.0.'
            }
            $scan.testAds = $demo
            $scan.unexpected = @($strongHits | Where-Object { $_.Replace('/','.') -notin $yandexMarkers } | Sort-Object)
        }
        return [pscustomobject]$scan
    } finally { $zip.Dispose() }
}

$target = Get-Item -LiteralPath $Apk
if ($target.PSIsContainer -or $target.Extension -ne '.apk') { throw 'Укажите файл APK' }
if ($ReportPath -and [IO.Path]::GetExtension($ReportPath) -ne '.json') { throw 'Отчёт должен иметь расширение .json' }
$preview = $Mode -eq 'Preview' -or $testAds
if ($preview) {
    if (!$ReferenceApk) { throw "В режиме $Mode нужен предыдущий APK в -ReferenceApk" }
    $reference = Get-Item -LiteralPath $ReferenceApk
    if ($reference.PSIsContainer -or $target.FullName -eq $reference.FullName) { throw 'Укажите отдельный предыдущий APK' }
    $referenceInfo = Invoke-CloudBeatTool $aapt @('dump','badging',$reference.FullName)
    $referencePackage = Get-CloudBeatField $referenceInfo "^package: name='([^']+)'" 'package эталона'
    if ($referencePackage -cne $package) { throw "Эталон $Mode относится к другому приложению" }
    $priorSignature = Get-CloudBeatSignature $reference.FullName
    if (!$priorSignature.androidDebug) { throw "Для $Mode ожидается эталон с подписью Android Debug" }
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
    $payload = Test-CloudBeatPayload $target.FullName $manifest $testAds
    if ($testAds) {
        $resources = Invoke-CloudBeatTool $aapt @('dump','resources',$target.FullName)
        $payload.testAds['manifest'] = Get-CloudBeatTestAdsMetadata $manifest $resources
    }
    $errors = @(
        if ($actualPackage -cne $package) { "пакет $actualPackage вместо $package" }
        if ($code -ne $VersionCode) { "versionCode $code вместо $VersionCode" }
        if ($version -cne $VersionName) { "versionName $version вместо $VersionName" }
        # A standalone RuStore APK must load its own data without probing Play.
        if ($payload.assetPackProbe -or ($payload.unityStartupClasses -join ',') -cne 'PlayAssetDeliveryUnityWrapper' -or
            $manifest.Contains('com.google.android.play.core.assetpacks.')) {
            'Проверьте автономную загрузку ресурсов Unity и отсутствие Play Asset Delivery в APK RuStore'
        }
        $expectedLabel = if ($Mode -eq 'Preview' -and $VersionCode -lt 4) { 'Ритм облаков' } else { 'Cloud Beat' }
        if ($label -cne $expectedLabel -or $defaultLabel -cne $expectedLabel) { "названия «$label» и «$defaultLabel» вместо «$expectedLabel»" }
        if ($native.Trim() -cne "'arm64-v8a'" -or ($payload.abis -join ',') -cne 'arm64-v8a') { "ожидается только ARM64, найдено $native" }
        if ($backup) { 'android:allowBackup включён' }
        if ($debuggable -or $badging -cmatch '(?m)^application-debuggable\b') { 'android:debuggable включён' }
        foreach ($value in $permissions) { if ($value -cnotin $expectedPermissions) { "лишнее разрешение $value" } }
        foreach ($value in $expectedPermissions) { if ($value -cnotin $permissions) { "отсутствует разрешение $value" } }
        if ($signature.androidDebug -ne $preview) { "подпись Android Debug не соответствует режиму $Mode" }
        if ($signature.certificateSha256 -cne $expectedDigest) { 'не совпадает SHA-256 сертификата' }
        if ($testAds) {
            if ($permissions -match '\.(?:AD_ID|ACCESS_ADSERVICES_AD_ID|ACCESS_\w*LOCATION\w*)$') {
                'TestAds запрещает доступ к рекламному идентификатору и местоположению'
            }
            if ($payload.unexpected.Count) { "посторонние рекламные SDK — $($payload.unexpected -join ', ')" }
        } elseif ($payload.matches.Count) { "обнаружены признаки рекламного SDK — $($payload.matches -join ', ')" }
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
