param([switch]$Test)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc)){$csc=Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'}
if(!(Test-Path -LiteralPath $csc)){throw 'Se necesita .NET Framework 4.8 y el compilador C# de Windows.'}
$null=New-Item -ItemType Directory -Force -Path build
if(Get-Command python -ErrorAction SilentlyContinue){& python tools\make_icon.py build\app.ico}else{& py -3 tools\make_icon.py build\app.ico}
if($LASTEXITCODE -ne 0){throw 'No se pudo generar el icono; instala Python 3.'}
$sources=@(Get-ChildItem -LiteralPath src -Filter '*.cs' -File | ForEach-Object FullName)
$refs=@('/r:System.dll','/r:System.Core.dll','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Xml.dll','/r:System.Management.dll')
& $csc /nologo /langversion:5 /optimize+ /target:winexe /win32icon:build\app.ico '/out:build\ClearDesk.exe' @refs @sources
if($LASTEXITCODE -ne 0){throw 'Error de compilación.'}
if($Test){
    & $csc /nologo /langversion:5 /target:exe '/out:build\UninstallFixture.exe' tests\UninstallFixture.cs
    if($LASTEXITCODE -ne 0){throw 'Error de compilación de fixture.'}
    & $csc /nologo /langversion:5 /target:exe /main:QARegression '/out:build\QARegression.exe' @refs @sources tests\QARegression.cs
    if($LASTEXITCODE -ne 0){throw 'Error de compilación de pruebas.'}
    & .\build\QARegression.exe (Join-Path $PSScriptRoot 'build\UninstallFixture.exe')
    if($LASTEXITCODE -ne 0){throw 'Fallaron pruebas sintéticas.'}
    & $csc /nologo /langversion:5 /target:exe /main:UiSmoke /win32icon:build\app.ico '/out:build\UiSmoke.exe' @refs @sources tests\UiSmoke.cs
    if($LASTEXITCODE -ne 0){throw 'Error de compilación de prueba de ventana.'}
    & .\build\UiSmoke.exe
    if($LASTEXITCODE -ne 0){throw 'Falló la prueba de ventana.'}
}
Write-Host 'Compilación terminada: build\ClearDesk.exe'
