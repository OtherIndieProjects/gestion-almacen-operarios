# Compila la consola PC (WPF).
$ErrorActionPreference = "Stop"
Set-Location $PSScriptRoot

Write-Host "Limpiando bin/obj del proyecto PC..."
Remove-Item -Recurse -Force "src\GestionAlmacenOperarios.PC\bin","src\GestionAlmacenOperarios.PC\obj" -ErrorAction SilentlyContinue

Write-Host "Build PC Release -> dist\pc ..."
Remove-Item -Recurse -Force dist\pc -ErrorAction SilentlyContinue
dotnet build "src\GestionAlmacenOperarios.PC\GestionAlmacenOperarios.PC.csproj" -c Release -o dist\pc --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host ""
Write-Host "OK. EXE:"
Write-Host "  dist\pc\GestionAlmacenOperarios.PC.exe"
Write-Host "Login: usuarios de Logi Compass (API :5088)"
