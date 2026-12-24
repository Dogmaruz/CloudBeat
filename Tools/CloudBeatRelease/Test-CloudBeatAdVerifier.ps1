#requires -Version 7.0
<#
.SYNOPSIS
Проверяет правила отбора рекламных блоков и метаданных Яндекса без APK и ключей.
#>
[CmdletBinding()]
param()
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Load only the verifier functions. Its normal entry point requires a signed APK.
$parseErrors = $null
$source = [Management.Automation.Language.Parser]::ParseFile(
    (Join-Path $PSScriptRoot 'Verify-CloudBeatApk.ps1'), [ref]$null, [ref]$parseErrors)
if ($parseErrors.Count) { throw $parseErrors[0] }
foreach ($node in $source.EndBlock.Statements) {
    if ($node -is [Management.Automation.Language.FunctionDefinitionAst] -and
        $node.Name -in 'Get-CloudBeatAdUnits','Get-CloudBeatAdsMetadata','Get-CloudBeatField','Get-CloudBeatBoolean') {
        . ([scriptblock]::Create($node.Extent.Text))
    }
}

function New-CloudBeatMetadataSample([string[]]$Literals, [byte[]]$Extra = @()) {
    # Minimal v107 header, literal offsets, UTF-8 bytes and optional field data.
    $bytes = [IO.MemoryStream]::new()
    $writer = [IO.BinaryWriter]::new($bytes)
    try {
        $pool = [Text.Encoding]::UTF8.GetBytes(($Literals -join ''))
        $count = $Literals.Count + 1
        $writer.Write([uint32]4205910959L)
        foreach ($value in 107,32,(4*$count),$count,(32+4*$count),$pool.Length,$Literals.Count) {
            $writer.Write([int]$value)
        }
        $offset = 0
        $writer.Write($offset)
        foreach ($literal in $Literals) {
            $offset += [Text.Encoding]::UTF8.GetByteCount($literal)
            $writer.Write($offset)
        }
        $writer.Write($pool)
        $writer.Write($Extra)
        return ,$bytes.ToArray()
    } finally { $writer.Dispose(); $bytes.Dispose() }
}

function Assert-CloudBeatRejected([string]$Case, [scriptblock]$Action, [string]$Expected) {
    try { $null = & $Action }
    catch {
        if ($_.Exception.Message -notmatch $Expected) { throw }
        return
    }
    throw "Проверка должна была отклонить вариант «$Case»"
}

$live = @('R-M-20733122-1','R-M-20733122-2')
$demo = @('demo-interstitial-yandex','demo-rewarded-yandex')
$release = New-CloudBeatMetadataSample (@('Остров')+$live+'10')
$testAds = New-CloudBeatMetadataSample $demo
$offline = New-CloudBeatMetadataSample @('Музыка')
$info = Get-CloudBeatAdUnits $release Release
if (!$info.productionUnitFound -or $info.demoUnits.Count -or
    ($info.productionPlacements -join ',') -cne 'interstitial,rewarded') { throw 'Неверный отчёт Release' }
$info = Get-CloudBeatAdUnits $testAds TestAds
if ($info.productionUnitFound -or $info.demoUnits.Count -ne 2) { throw 'Неверный отчёт TestAds' }
$null = Get-CloudBeatAdUnits $offline Preview

Assert-CloudBeatRejected 'демо в релизе' { Get-CloudBeatAdUnits $testAds Release } 'недопустимый'
Assert-CloudBeatRejected 'релиз в демо' { Get-CloudBeatAdUnits $release TestAds } 'недопустимый'
Assert-CloudBeatRejected 'реклама без SDK' { Get-CloudBeatAdUnits $release Preview } 'недопустимый'
Assert-CloudBeatRejected 'нет блока' { Get-CloudBeatAdUnits (New-CloudBeatMetadataSample $live[0]) Release } 'нет обоих'
Assert-CloudBeatRejected 'суффикс' {
    Get-CloudBeatAdUnits (New-CloudBeatMetadataSample @($live[0],($live[1]+'0'))) Release
} 'недопустимый'
Assert-CloudBeatRejected 'чужой блок' {
    Get-CloudBeatAdUnits (New-CloudBeatMetadataSample ($live+'R-M-123-456')) Release
} 'недопустимый'
Assert-CloudBeatRejected 'оба режима' {
    Get-CloudBeatAdUnits (New-CloudBeatMetadataSample ($live+$demo)) Release
} 'недопустимый'
Assert-CloudBeatRejected 'боевой блок в соседних строках' {
    Get-CloudBeatAdUnits (New-CloudBeatMetadataSample ($demo+'R-M-'+'123-45')) TestAds
} 'недопустимый'
Assert-CloudBeatRejected 'ID только в полях' {
    Get-CloudBeatAdUnits (New-CloudBeatMetadataSample @('test') ([Text.Encoding]::UTF8.GetBytes($live -join ''))) Release
} 'нет обоих'
Assert-CloudBeatRejected 'демо в UTF-16' {
    Get-CloudBeatAdUnits (New-CloudBeatMetadataSample $live ([Text.Encoding]::Unicode.GetBytes($demo[0]))) Release
} 'посторонний'
$release[32] = 1
Assert-CloudBeatRejected 'битый индекс' { Get-CloudBeatAdUnits $release Release } 'таблица литералов'

$manifest = @'
E: application
  E: meta-data
    A: android:name="com.yandex.mobile.ads.AUTOMATIC_SDK_INITIALIZATION"
    A: android:value=false
  E: meta-data
    A: android:name="@string/yandex_mobileads_age_restricted_user"
    A: android:value=true
'@
$flags = Get-CloudBeatAdsMetadata $manifest ''
if (!$flags.ageRestricted -or $flags.automaticInitialization) { throw 'Неверные флаги Яндекса' }
Assert-CloudBeatRejected 'нет ограничения' {
    Get-CloudBeatAdsMetadata ($manifest.Replace('value=true','value=false')) ''
} 'возрастного ограничения'
Assert-CloudBeatRejected 'автоинициализация' {
    Get-CloudBeatAdsMetadata ($manifest.Replace('value=false','value=true')) ''
} 'автоинициализации'
'PASS — проверены режимы Preview, TestAds и Release, целостность таблицы IL2CPP и флаги Яндекса.'
