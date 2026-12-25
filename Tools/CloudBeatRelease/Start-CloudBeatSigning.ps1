#requires -Version 7.0
# Interactive local signing. Keep the keystore outside this repository.
[CmdletBinding()]
param([switch]$CreateKey,[int]$VersionCode=12,[int]$LastVersionCode=0)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
$folder="$root/CloudBeat/Builds/CloudBeat1"
$apk="$folder/Candidate/1.0.0-$VersionCode/CloudBeat-unsigned.apk"
$sign="$PSScriptRoot/Sign-RuStoreCandidate.ps1"
$keys=Join-Path $env:LOCALAPPDATA 'Dogmaruz/Signing'
$store=Join-Path $keys 'CloudBeat.p12'
$keyAlias='cloudbeat-release'
$keytool="$env:LOCALAPPDATA/Unity/Editors/6000.5.5f1/Editor/Data/PlaybackEngines/AndroidPlayer/OpenJDK/bin/keytool.exe"
$cert=Join-Path $keys 'CloudBeat-public.cer'
if([Console]::IsInputRedirected){throw 'Запустите в отдельном интерактивном окне PowerShell.'}
$Host.UI.RawUI.WindowTitle='Cloud Beat | Подпись для RuStore'
Write-Host 'Cloud Beat  ·  Локальная подпись для RuStore' -ForegroundColor Cyan
if(!(Test-Path $apk) -or !(Test-Path $keytool) -or (Test-Path "$folder/Release/1.0.0-$VersionCode")){throw 'Проверьте кандидата, Android SDK и каталог выпуска.'}
if($CreateKey){
    if((Test-Path $store) -or (Test-Path $cert)){throw 'Ключ или сертификат уже есть. Перезапись запрещена.'}
    [void][IO.Directory]::CreateDirectory($keys)
    Write-Host 'Придумайте длинный пароль, сохраните его и введите дважды. Символы скрыты.' -ForegroundColor Yellow
    & $keytool -genkeypair -storetype PKCS12 -keystore $store -alias $keyAlias -keyalg RSA -keysize 3072 -validity 10000 -dname 'CN=Dogmaruz'
    if($LASTEXITCODE -ne 0 -or !(Test-Path $store)){throw 'Ключ не создан.'}
}
if(!(Test-Path $store)){throw 'Не найден постоянный ключ Cloud Beat.'}
if(!(Test-Path $cert)){
    Write-Host 'Для сохранения публичного сертификата повторите тот же пароль.' -ForegroundColor Yellow
    & $keytool -exportcert -alias $keyAlias -keystore $store -storetype PKCS12 -file $cert
    if($LASTEXITCODE -ne 0 -or !(Test-Path $cert)){throw 'Не удалось экспортировать публичный сертификат.'}
}
$digest=(Get-FileHash $cert -Algorithm SHA256).Hash
Write-Host 'Проверяю APK. Затем введите тот же пароль хранилища. На вопрос о пароле ключа нажмите Enter.' -ForegroundColor Yellow
& $sign -Candidate $apk -VersionCode $VersionCode -LastVersionCode $LastVersionCode -Keystore $store -KeyAlias $keyAlias -CertificateSha256 $digest
Write-Host 'Подписано. Сохраните резервную копию CloudBeat.p12 и пароль отдельно.' -ForegroundColor Green
Write-Host $store
