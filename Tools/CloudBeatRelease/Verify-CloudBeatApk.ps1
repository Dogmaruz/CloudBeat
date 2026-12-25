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
Candidate проверяет неподписанный APK с рабочими блоками перед локальной подписью.
Release требует постоянную подпись, два рабочих блока Cloud Beat и отсутствие демоблоков в коде игры.
Проверка точных строк IL2CPP подтверждает набор ID. Назначение блоков и выдачу награды проверяйте отдельно.
Наличие литерала 8.7.0 не подтверждает разрешённую Gradle версию. Сверьте её отдельно.
Проверяются один подписант, отпечаток сертификата, выравнивание, манифест и признаки известных рекламных SDK.
Поиск строк не исключает обфускацию или неизвестные SDK. Дополнительно проверяйте зависимости Gradle.
Результат — JSON в stdout и, если указан путь, в файле. При ошибке отчёт не обновляется.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string] $Apk,
    [Parameter(Mandatory)][ValidateSet('Preview','Release','TestAds','Candidate')][string] $Mode,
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
$candidate = $Mode -eq 'Candidate'
$adsEnabled = $Mode -in 'TestAds','Release','Candidate'
if ($adsEnabled) {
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

function Assert-UnsignedCloudBeatApk([string] $Path) {
    # Check only Gradle's unsigned output. A signed APK or an arbitrary
    # verification failure is not an acceptable replacement for this input.
    try {
        $null = Get-CloudBeatSignature $Path
    } catch {
        if ($_.Exception.Message -match 'DOES NOT VERIFY' -and
            $_.Exception.Message -match 'Missing META-INF/MANIFEST.MF|No JAR signatures|No signatures found') {
            return
        }
        throw
    }
    throw 'Для Candidate нужен неподписанный APK до применения ключа издателя.'
}

function Get-CloudBeatAdsMetadata([string] $Manifest, [string] $Resources) {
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
        throw 'Для сборки с рекламой требуется явное отключение автоинициализации Яндекс Рекламы и включение возрастного ограничения.'
    }
    return [pscustomobject]$flags
}

function Read-CloudBeatArchiveBytes([IO.Compression.ZipArchiveEntry] $Entry) {
    $stream = $Entry.Open()
    try {
        $data = [byte[]]::new($Entry.Length)
        for ($read = 0; $read -lt $data.Length; $read += $n) {
            $n = $stream.Read($data, $read, $data.Length - $read)
            if (!$n) { throw "Обрыв файла — $($Entry.Name)" }
        }
    } finally { $stream.Dispose() }
    return ,$data
}

function Get-CloudBeatDexDefinitions([IO.Compression.ZipArchiveEntry] $Entry) {
    # DEX 035–040: class_defs -> type_ids -> string_ids. A reference in type_ids
    # or a provider name in an AppMetrica adapter is not a class definition.
    # https://source.android.com/docs/core/runtime/dex-format
    $data = Read-CloudBeatArchiveBytes $Entry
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

function Get-CloudBeatAdUnits([byte[]] $Data, [string] $Mode) {
    # Unity 6000.5.5f1: vm/GlobalMetadataFileInternals.h and GetStringLiteralFromIndex.
    # v107 stores consecutive UTF-8 literals without separators. The final index
    # marks the end of the last literal. Prefix matching would accept a different ID.
    if ($Data.Length -lt 32 -or [BitConverter]::ToUInt32($Data,0) -ne 4205910959L -or
        [BitConverter]::ToInt32($Data,4) -ne 107) {
        throw 'Неизвестный формат IL2CPP. Проверьте таблицу литералов после обновления Unity.'
    }
    $table = [BitConverter]::ToInt32($Data,8)
    $tableBytes = [BitConverter]::ToInt32($Data,12)
    $indices = [BitConverter]::ToInt32($Data,16)
    $pool = [BitConverter]::ToInt32($Data,20)
    $poolBytes = [BitConverter]::ToInt32($Data,24)
    if ($table -lt 32 -or $indices -lt 2 -or $tableBytes -ne 4L*$indices -or
        [BitConverter]::ToInt32($Data,28) -ne ($indices - 1) -or
        $pool -lt $table + 4L*$indices -or $poolBytes -lt 0 -or $poolBytes -gt $Data.Length - $pool -or
        [BitConverter]::ToInt32($Data,$table) -ne 0 -or
        [BitConverter]::ToInt32($Data,$table+$tableBytes-4) -ne $poolBytes) {
        throw 'Повреждена таблица литералов IL2CPP.'
    }

    $demo = @('demo-interstitial-yandex','demo-rewarded-yandex')
    $live = @('R-M-20733122-1','R-M-20733122-2')
    $expected = @(switch ($Mode) {
        'TestAds' { $demo }
        'Release' { $live }
        'Preview' { }
        default { throw 'Неизвестный режим проверки APK.' }
    })
    $found = [Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
    $pattern = 'R-[A-Z]-[0-9]+-[0-9]+|demo-[A-Za-z0-9._-]+?-yandex'
    $start = 0
    for ($i=1; $i -lt $indices; $i++) {
        $end = [BitConverter]::ToInt32($Data,$table + 4*$i)
        if ($end -lt $start -or $end -gt $poolBytes) { throw 'Некорректная граница литерала IL2CPP.' }
        $literal = [Text.Encoding]::UTF8.GetString($Data,$pool+$start,$end-$start)
        $start = $end
        if ($literal.Replace([string][char]0,'') -cmatch $pattern) {
            if ($literal -cnotin $expected) { throw "Обнаружен недопустимый рекламный блок в литералах $Mode." }
            [void]$found.Add($literal)
        }
    }
    # Reject even forbidden IDs split over adjacent strings. Check the family
    # only, since a numeric literal can directly follow a valid ID.
    $joined = [Text.Encoding]::ASCII.GetString($Data,$pool,$poolBytes).Replace([string][char]0,'')
    if (($Mode -ne 'Release' -and $joined -cmatch 'R-[A-Z]-[0-9]+-[0-9]+') -or
        ($Mode -ne 'TestAds' -and $joined -cmatch 'demo-[A-Za-z0-9._-]+?-yandex')) {
        throw "Обнаружен недопустимый рекламный блок в данных $Mode."
    }
    # Constants can also survive as field defaults. Inspect those bytes as
    # ASCII/UTF-16LE too, but never count them as evidence of actual code literals.
    $afterPool = $pool+$poolBytes
    $raw = [Text.Encoding]::ASCII.GetString($Data,$afterPool,$Data.Length-$afterPool)
    # IL2CPP v107 packs field defaults consecutively. A 26-byte string has
    # length prefix 0x34, which otherwise reads as a trailing "4" on the
    # previous unit. Separate only two confirmed, contiguous field records.
    if ($table -ge 116 -and $Mode -eq 'Release') {
        $fields = [BitConverter]::ToInt32($Data,92)
        $fieldBytes = [BitConverter]::ToInt32($Data,96)
        $fieldCount = [BitConverter]::ToInt32($Data,100)
        $defaults = [BitConverter]::ToInt32($Data,104)
        $defaultBytes = [BitConverter]::ToInt32($Data,108)
        if ($fields -lt $afterPool -or $fieldCount -le 0 -or $fieldBytes -ne 8L*$fieldCount -or
            $defaults -lt $fields+8L*$fieldCount -or $defaultBytes -lt 0 -or
            $defaultBytes -gt $Data.Length-$defaults) { throw 'Проверьте структуру полей IL2CPP v107.' }
        for ($i=0; $i -lt $fieldCount-1; $i++) {
            # The current title uses 16-bit field and type indices and a 32-bit data index.
            $record = $fields+8*$i
            $a = [BitConverter]::ToInt32($Data,$record+4)
            $b = [BitConverter]::ToInt32($Data,$record+12)
            if ($a -lt 0 -or $b -ge $defaultBytes -or $b -le $a+1 -or $b-$a -gt 64) { continue }
            if ($Data[$defaults+$b] -lt 48 -or $Data[$defaults+$b] -gt 57 -or
                $Data[$defaults+$a] -ne 2*($b-$a-1) -or
                [BitConverter]::ToUInt16($Data,$record+2) -ne [BitConverter]::ToUInt16($Data,$record+10)) { continue }
            $field = [Text.Encoding]::ASCII.GetString($Data,$defaults+$a+1,$b-$a-1)
            if ($field -cin $expected) {
                $boundary=$defaults+$b-$afterPool
                $raw=$raw.Insert($boundary,' ').Remove($boundary+1,1)
            }
        }
    }
    foreach ($text in $raw,$raw.Replace([string][char]0,'')) {
        foreach ($match in [regex]::Matches($text,$pattern)) {
            if ($match.Value -cnotin $expected) { throw "Обнаружен посторонний рекламный блок в метаданных $Mode." }
        }
    }
    if ($found.Count -ne $expected.Count) { throw "В IL2CPP нет обоих обязательных рекламных блоков $Mode." }
    # Keep unit IDs out of logs and exported reports for Release.
    return [pscustomobject]@{
        demoUnits = @($demo | Where-Object { $found.Contains($_) })
        productionUnitFound = $found.Contains($live[0]) -or $found.Contains($live[1])
        productionPlacements = @(
            if ($found.Contains($live[0])) { 'interstitial' }
            if ($found.Contains($live[1])) { 'rewarded' }
        )
    }
}

function Test-CloudBeatPayload([string] $Path, [string] $Manifest, [string] $Mode) {
    $adsEnabled = $Mode -in 'TestAds','Release'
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
        if ($adsEnabled) { [void]$strongHits.Add($match.Value) }
    }
    $ads = [ordered]@{
        yandexDex = $false
        appMetricaDex = $false
        unityPluginVersionLiteral = $false
        androidVersionLiteral = $false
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
                if ($adsEnabled -and $identifierFile) { [void]$references.Add($entry.FullName) }
                elseif ($adsEnabled) { [void]$strongHits.Add($match.Value) }
            }
            $rootDex = $entry.FullName -cmatch '^classes(?:[2-9]|[1-9][0-9]+)?\.dex$'
            if ($rootDex -or ($adsEnabled -and $dex)) {
                $definitions = Get-CloudBeatDexDefinitions $entry
                if ($rootDex) {
                    $startup += $definitions.startupClasses
                    $externalProbe = $externalProbe -or $definitions.assetPackProbe
                }
            }
            if ($adsEnabled -and $dex) {
                $ads.dexFiles += $definitions
                foreach ($other in $definitions.otherAdPackages) { [void]$strongHits.Add($other) }
                if ($rootDex) {
                    if ($definitions.yandex) { $ads.yandexDex = $true }
                    if ($definitions.appMetrica) { $ads.appMetricaDex = $true }
                }
            }
            if ($entry.FullName -notmatch '\.(dex|so|dll|xml|json|arsc|properties)$|(^|/)global-metadata\.dat$') { continue }
            $checked++
            $metadata = $entry.Name -ceq 'global-metadata.dat'
            if ($metadata) {
                $metadataCount++
                if ($metadataCount -gt 1 -or $entry.FullName -cne 'assets/bin/Data/Managed/Metadata/global-metadata.dat') {
                    throw 'Ожидается единственный основной файл global-metadata.dat.'
                }
                $units = Get-CloudBeatAdUnits (Read-CloudBeatArchiveBytes $entry) $Mode
                $ads.demoUnits = $units.demoUnits
                $ads.productionUnitFound = $units.productionUnitFound
                $ads.productionPlacements = $units.productionPlacements
            }
            $stream = $entry.Open()
            try {
                $tail = ''
                $position = 0L
                while (($n = $stream.Read($buffer,0,$buffer.Length)) -gt 0) {
                    $position += $n
                    $chunk = $tail + [Text.Encoding]::ASCII.GetString($buffer,0,$n)
                    # The stock Unity player contains an optional reflection lookup in DEX
                    # and an assembly-name list in IL2CPP metadata. Neither is a loaded SDK.
                    # Ad builds separately check the actual class definitions in every DEX.
                    $tail = $chunk.Substring([Math]::Max(0,$chunk.Length-128))
                    if ($adsEnabled -and $metadata -and $chunk.Contains('8.7.0')) { $ads.unityPluginVersionLiteral = $true }
                    if ($adsEnabled -and $dex -and $chunk.Contains('8.7.0')) { $ads.androidVersionLiteral = $true }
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
                        if (!$adsEnabled) { continue }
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
        if ($metadataCount -ne 1) { throw 'Отсутствует global-metadata.dat IL2CPP.' }
        if ($adsEnabled) {
            if (!$ads.yandexDex -or !$ads.appMetricaDex -or !$ads.unityPluginVersionLiteral -or !$ads.androidVersionLiteral) {
                throw 'Не найдены обязательные признаки Android SDK Яндекс Рекламы, AppMetrica или Unity-плагина 8.7.0.'
            }
            if ($Mode -eq 'Release') { $scan.releaseAds = $ads } else { $scan.testAds = $ads }
            $scan.unexpected = @($strongHits | Where-Object { $_.Replace('/','.') -notin $yandexMarkers } | Sort-Object)
        }
        return [pscustomobject]$scan
    } finally { $zip.Dispose() }
}

$target = Get-Item -LiteralPath $Apk
if ($target.PSIsContainer -or $target.Extension -ne '.apk') { throw 'Укажите файл APK' }
if ($ReportPath -and [IO.Path]::GetExtension($ReportPath) -ne '.json') { throw 'Отчёт должен иметь расширение .json' }
$preview = $Mode -eq 'Preview' -or $testAds
if ($candidate) {
    if ($CertificateSha256 -or $ReferenceApk) { throw 'Для кандидата сертификат и эталон не применяются.' }
    $expectedDigest = $null
} elseif ($preview) {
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
    if ($candidate) {
        Assert-UnsignedCloudBeatApk $target.FullName
        $signature = [pscustomobject]@{ verified=$false; pending=$true; certificateSha256=$null; androidDebug=$false }
    } else {
        $signature = Get-CloudBeatSignature $target.FullName
    }
    $null = Invoke-CloudBeatTool $zipalign @('-c','-P','16','4',$target.FullName)
    $payloadMode = if ($candidate) { 'Release' } else { $Mode }
    $payload = Test-CloudBeatPayload $target.FullName $manifest $payloadMode
    if ($adsEnabled) {
        $resources = Invoke-CloudBeatTool $aapt @('dump','resources',$target.FullName)
        $adsKey = if ($testAds) { 'testAds' } else { 'releaseAds' }
        $payload.$adsKey['manifest'] = Get-CloudBeatAdsMetadata $manifest $resources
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
        if (!$candidate) {
            if ($signature.androidDebug -ne $preview) { "подпись Android Debug не соответствует режиму $Mode" }
            if ($signature.certificateSha256 -cne $expectedDigest) { 'не совпадает SHA-256 сертификата' }
        }
        if ($adsEnabled) {
            if ($permissions -match '\.(?:AD_ID|ACCESS_ADSERVICES_AD_ID|ACCESS_\w*LOCATION\w*)$') {
                'Сборка с рекламой запрещает доступ к рекламному идентификатору и местоположению'
            }
            if ($payload.unexpected.Count) { "посторонние рекламные SDK — $($payload.unexpected -join ', ')" }
        } elseif ($payload.matches.Count) { "обнаружены признаки рекламного SDK — $($payload.matches -join ', ')" }
    )
    if ($errors.Count) { throw "Проверка APK не пройдена. $($errors -join '. ')" }

    $report = [ordered]@{
        passed = $true
        mode = $Mode
        signedRelease = $Mode -eq 'Release' -and $signature.verified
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
