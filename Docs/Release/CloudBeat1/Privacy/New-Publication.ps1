#requires -Version 5.1
<#
.SYNOPSIS
Готовит локальные index.html и Publisher.json. Параметр -TextCopy добавляет текст для Tilda.
Скрипт не изменяет игру и не публикует данные.
.EXAMPLE
.\New-Publication.ps1 -OwnerFile "$HOME\CloudBeat\owner.json" -OutputDirectory "$HOME\CloudBeat\prepared" -TextCopy
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$OwnerFile,
    [Parameter(Mandatory)][string]$OutputDirectory,
    [switch]$TextCopy
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$encoding = [Text.UTF8Encoding]::new($false, $true)

function ConvertTo-CloudBeatPolicyText([string]$Html) {
    # Only the controlled template is supported. Preserve links and list order.
    # Decode escaped owner input after removing markup so it remains plain text.
    $header = [regex]::Match($Html,'(?s)<header>(.*?)</header>')
    $sections = [regex]::Matches($Html,'(?s)<section id="[^"]+">(.*?)</section>')
    if (!$header.Success -or $sections.Count -eq 0) { throw 'Не удалось прочитать разделы политики.' }
    $blocks = @('Политика конфиденциальности игры Cloud Beat')
    $number = 0
    foreach ($section in @($header) + @($sections)) {
        $list = 0
        $ordered = $section.Value.Contains('<ol>')
        $rows = [regex]::Matches($section.Groups[1].Value, '(?s)<(h2|p|li)\b[^>]*>(.*?)</\1>')
        foreach ($row in $rows) {
            $content = $row.Groups[2].Value -replace '<br\s*/?>',"`n"
            $content = $content -replace '<a href="(https://[^"]+)">([^<]+)</a>',('$2' + "`n" + '$1')
            $content = [Net.WebUtility]::HtmlDecode(($content -replace '<[^>]*>', '')).Trim()
            if ($row.Groups[1].Value -eq 'h2') {
                $number++
                $blocks += "$number. $content"
            } elseif ($row.Groups[1].Value -eq 'li') {
                $list++
                if ($ordered) { $blocks += "$list) $content" } else { $blocks += "• $content" }
            } else {
                $blocks += $content
            }
        }
    }
    if ($number -ne $sections.Count) { throw 'В тексте не хватает заголовков политики.' }
    return ($blocks -join "`n`n") + "`n"
}

function Get-CloudBeatLocalPath([string]$Value) {
    $resolved = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Value)
    if (-not [IO.Path]::IsPathRooted($resolved) -or $resolved.StartsWith('\\')) {
        throw 'Используйте локальный путь на диске.'
    }
    return [IO.Path]::GetFullPath($resolved)
}

$source = Get-CloudBeatLocalPath $OwnerFile
$target = Get-CloudBeatLocalPath $OutputDirectory
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../../../..'))
if (Test-Path -LiteralPath (Join-Path $repository 'CloudBeat/Assets')) {
    $prefix = $repository + [IO.Path]::DirectorySeparatorChar
    if ($source.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Храните заполненный owner.json вне папки проекта.'
    }
    $project = Join-Path $repository 'CloudBeat'
    if ($target -eq $project -or $target.StartsWith($project + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Выберите папку вне проекта Unity.'
    }
}
if ($target -match '(^|[\\/])Resources([\\/]|$)') { throw 'Папка Resources не подходит для вывода.' }

# Файлы занимают отдельные пути. Готовая конфигурация не заменяет файлы на диске.
$pageFile = Join-Path $target 'index.html'
$publisherFile = Join-Path $target 'Publisher.json'
$textFile = Join-Path $target 'CloudBeat-privacy.ru.txt'
$destinations = @($pageFile, $publisherFile)
if ($TextCopy) { $destinations += $textFile }
foreach ($file in $destinations) {
    if (Test-Path -LiteralPath $file) { throw "Файл уже существует. Выберите другую папку. $file" }
}

$fields = @('publisher','supportEmail','privacyUrl','effectiveDate','operatorDetails',
    'supportProcessing','supportRetention','hostingDetails','webLogRetention','diagnostics')
$json = [IO.File]::ReadAllText($source, $encoding)
# Сохраняем дату строкой и в PowerShell 7.5+, где доступен параметр DateKind.
$jsonOptions = @{}
if ((Get-Command ConvertFrom-Json).Parameters.ContainsKey('DateKind')) { $jsonOptions.DateKind = 'String' }
$owner = ConvertFrom-Json -InputObject $json @jsonOptions
if ($owner -isnot [PSCustomObject] -or $json.TrimStart()[0] -ne '{' -or
    (Compare-Object -ReferenceObject $fields -DifferenceObject @($owner.PSObject.Properties.Name) -CaseSensitive)) {
    throw 'Состав полей должен совпадать с owner.example.json.'
}
foreach ($key in $fields) {
    $value = $owner.$key
    if ($value -isnot [string] -or [string]::IsNullOrWhiteSpace($value) -or $value -match '\{\{|\}\}|\x00') {
        throw "Заполните текстовое поле $key без шаблонных маркеров."
    }
    $owner.$key = $value.Trim()
}
foreach ($key in 'publisher','supportEmail','privacyUrl') {
    if ($owner.$key -match '[\r\n\t]') { throw "Поле $key должно занимать одну строку." }
}
$day = [datetime]::MinValue
if (-not [datetime]::TryParseExact($owner.effectiveDate, 'yyyy-MM-dd', [Globalization.CultureInfo]::InvariantCulture,
    [Globalization.DateTimeStyles]::None, [ref]$day)) {
    throw 'Укажите дату начала действия в формате ГГГГ-ММ-ДД.'
}
try { $email = [Net.Mail.MailAddress]::new($owner.supportEmail) }
catch { throw 'Проверьте адрес supportEmail.' }
if ($email.Address -cne $owner.supportEmail -or -not $email.Host.Contains('.')) {
    throw 'Укажите в supportEmail адрес с доменом без имени отправителя.'
}
$uri = $null
if (-not [Uri]::TryCreate($owner.privacyUrl, [UriKind]::Absolute, [ref]$uri) -or
    -not $uri.IsWellFormedOriginalString() -or $uri.Scheme -ne 'https' -or
    $uri.HostNameType -ne [UriHostNameType]::Dns -or -not $uri.Host.Contains('.') -or
    $uri.IsLoopback -or -not $uri.IsDefaultPort -or $uri.UserInfo.Length -gt 0) {
    throw 'Для privacyUrl необходим полный HTTPS-адрес публичного сайта без логина и нестандартного порта.'
}

$template = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'index.html'), $encoding)
$draftPattern = '(?s)<!-- DRAFT:BEGIN -->.*?<!-- DRAFT:END -->'
if ([regex]::Matches($template, $draftPattern).Count -ne 1) { throw 'Не удалось определить границы памятки издателю.' }
$page = [regex]::Replace($template, $draftPattern, '')
foreach ($key in $fields) {
    $marker = '{{' + $key + '}}'
    if (-not $page.Contains($marker)) { throw "В шаблоне отсутствует поле $key." }
    $text = if ($key -eq 'effectiveDate') { $day.ToString('dd.MM.yyyy') } else { $owner.$key }
    $page = $page.Replace($marker, [Net.WebUtility]::HtmlEncode($text))
}
if ($page -match '\{\{|\}\}|DRAFT:') { throw 'В странице остались незаполненные поля.' }
$publisher = [ordered]@{
    publisher = $owner.publisher
    supportEmail = $owner.supportEmail
    privacyUrl = $owner.privacyUrl
} | ConvertTo-Json

$outputs = @(@{Path=$pageFile; Text=$page}, @{Path=$publisherFile; Text=$publisher})
if ($TextCopy) {
    $outputs += @{Path=$textFile; Text=(ConvertTo-CloudBeatPolicyText $page)}
}
[void][IO.Directory]::CreateDirectory($target)
foreach ($item in $outputs) {
    $stream = [IO.File]::Open($item.Path, [IO.FileMode]::CreateNew, [IO.FileAccess]::Write)
    try {
        $bytes = $encoding.GetBytes($item.Text)
        $stream.Write($bytes, 0, $bytes.Length)
    }
    finally { $stream.Dispose() }
}
Write-Output "Страница для проверки — $pageFile"
if ($TextCopy) { Write-Output "Текст для Tilda — $textFile" }
Write-Output "Конфигурация игры — $publisherFile"
Write-Output 'Ничего не опубликовано. Файлы приложения не менялись.'
