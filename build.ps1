param(
    # Versão semântica (ex: 1.2.0). Builds locais usam 0.0.0 = "dev" (sem auto-update).
    [string]$Version = "0.0.0",
    # Pasta de saída dos executáveis (padrão: .\dist)
    [string]$OutDir = ""
)
$ErrorActionPreference = 'Stop'
$Version = $Version.TrimStart('v', 'V')
if ($Version -notmatch '^\d+\.\d+\.\d+$') { throw "Versão inválida '$Version'. Use o formato X.Y.Z (ex: 1.2.0)." }

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$netDir = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319"
$wpfDir = "$netDir\WPF"
$distDir = if ($OutDir) { $OutDir } else { Join-Path $root "dist" }
$icoFile = Join-Path $root "assets\PROTech.ico"
$pngFile = Join-Path $root "assets\PROTech.png"
$appExe = Join-Path $distDir "PROTech.exe"
$setupExe = Join-Path $distDir "PROTech-Setup.exe"

if (-not (Test-Path $csc)) {
    throw "Compilador C# (.NET Framework 4.8) não encontrado em $csc"
}
if (-not (Test-Path $icoFile) -or -not (Test-Path $pngFile)) {
    Write-Host "Gerando assets PROTech (.png e .ico)..." -ForegroundColor Yellow
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "generate_icon.ps1")
}
if (-not (Test-Path $distDir)) { New-Item -ItemType Directory -Path $distDir | Out-Null }

# Arquivo de versão gerado (compartilhado por app e instalador)
$objDir = Join-Path $root "obj"
if (-not (Test-Path $objDir)) { New-Item -ItemType Directory -Path $objDir | Out-Null }
$versionFile = Join-Path $objDir "VersionInfo.cs"
@"
using System.Reflection;
[assembly: AssemblyVersion("$Version.0")]
[assembly: AssemblyFileVersion("$Version.0")]
[assembly: AssemblyInformationalVersion("$Version")]
"@ | Set-Content -Path $versionFile -Encoding UTF8
Write-Host "Versão: $Version" -ForegroundColor Yellow

# Remove legacy filename if present
$legacyExe = Join-Path $root "WinDevOptimizer.exe"
if (Test-Path $legacyExe) { Remove-Item $legacyExe -Force -ErrorAction SilentlyContinue }

# 1. Build main application: PROTech.exe
Write-Host "1/2 Compilando PROTech.exe (C# WPF Native, x64)..." -ForegroundColor Cyan
$appArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/utf8output",
    "/win32icon:`"$icoFile`"",
    "/win32manifest:`"$root\app.manifest`"",
    "/resource:`"$root\src\MainWindow.xaml`",WinDevOptimizer.MainWindow.xaml",
    "/resource:`"$pngFile`",PROTech.png",
    "/reference:`"$wpfDir\PresentationCore.dll`"",
    "/reference:`"$wpfDir\PresentationFramework.dll`"",
    "/reference:`"$wpfDir\WindowsBase.dll`"",
    "/reference:`"$netDir\System.Xaml.dll`"",
    "/reference:`"$netDir\System.Management.dll`"",
    "/reference:`"$netDir\System.Windows.Forms.dll`"",
    "/reference:`"$netDir\System.Drawing.dll`"",
    "/reference:`"$netDir\System.ServiceProcess.dll`"",
    "/reference:`"$netDir\System.Web.Extensions.dll`"",
    "/out:`"$appExe`"",
    "`"$root\src\AssemblyInfo.cs`"",
    "`"$versionFile`"",
    "`"$root\src\NativeWin32.cs`"",
    "`"$root\src\HardwareSensors.cs`"",
    "`"$root\src\OptimizationModels.cs`"",
    "`"$root\src\OptimizationEngine.cs`"",
    "`"$root\src\AutoUpdater.cs`"",
    "`"$root\src\AppMain.cs`""
)

& $csc $appArgs
if ($LASTEXITCODE -ne 0) {
    throw "Falha na compilação do PROTech.exe (código $LASTEXITCODE)."
}

# 2. Build standalone installer: PROTech-Setup.exe (embeds PROTech.exe + assets + README)
Write-Host "2/2 Compilando PROTech-Setup.exe (Instalador Oficial Standalone)..." -ForegroundColor Cyan
$setupArgs = @(
    "/nologo",
    "/target:winexe",
    "/platform:x64",
    "/optimize+",
    "/utf8output",
    "/win32icon:`"$icoFile`"",
    "/win32manifest:`"$root\app.manifest`"",
    "/resource:`"$root\installer\SetupWindow.xaml`",PROTechSetup.SetupWindow.xaml",
    "/resource:`"$appExe`",PROTech.exe",
    "/resource:`"$icoFile`",PROTech.ico",
    "/resource:`"$pngFile`",PROTech.png",
    "/resource:`"$root\README.md`",README.md",
    "/reference:`"$wpfDir\PresentationCore.dll`"",
    "/reference:`"$wpfDir\PresentationFramework.dll`"",
    "/reference:`"$wpfDir\WindowsBase.dll`"",
    "/reference:`"$netDir\System.Xaml.dll`"",
    "/reference:`"$netDir\System.Windows.Forms.dll`"",
    "/out:`"$setupExe`"",
    "`"$root\installer\SetupAssemblyInfo.cs`"",
    "`"$versionFile`"",
    "`"$root\installer\SetupMain.cs`""
)

& $csc $setupArgs
if ($LASTEXITCODE -ne 0) {
    throw "Falha na compilação do PROTech-Setup.exe (código $LASTEXITCODE)."
}

# Hash SHA-256 usado pelo auto-updater para validar o download
foreach ($f in @($appExe, $setupExe)) {
    $h = (Get-FileHash -Algorithm SHA256 -Path $f).Hash.ToLower()
    "$h  $(Split-Path $f -Leaf)" | Set-Content -Path "$f.sha256" -Encoding ASCII -NoNewline
}

Write-Host "`nBuild PROTech concluído com sucesso! (Developed by Carlos Batista)" -ForegroundColor Green
Get-Item $appExe, $setupExe | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
