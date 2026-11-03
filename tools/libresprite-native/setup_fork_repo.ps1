<#
.SYNOPSIS
    Automated Setup & Deployment Script for LibreSprite PaiLung NTC Edition.
.DESCRIPTION
    Clones/forks LibreSprite, injects the native NTC C++ Codec, sets up
    the native Export UI dialog and GitHub Actions CI/CD pipeline.
#>

param(
    [string]$TargetRepoUrl = "",
    [string]$WorkingDir = "$PSScriptRoot\..\..\LibreSprite-NTC"
)

$GitExe = "git"
if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
    # Fall back to the Git bundled with GitHub Desktop (any installed version)
    $Bundled = Get-ChildItem "$env:LOCALAPPDATA\GitHubDesktop\app-*\resources\app\git\cmd\git.exe" -ErrorAction SilentlyContinue |
        Sort-Object FullName -Descending | Select-Object -First 1
    if ($Bundled) { $GitExe = $Bundled.FullName }
}

Write-Host "==========================================================" -ForegroundColor Cyan
Write-Host "  LibreSprite PaiLung NTC Edition - Fork & Setup Script   " -ForegroundColor Cyan
Write-Host "==========================================================" -ForegroundColor Cyan

if (-not (Test-Path $WorkingDir)) {
    Write-Host "`n[1/4] Cloning LibreSprite upstream repository..." -ForegroundColor Yellow
    & $GitExe clone --recurse-submodules "https://github.com/LibreSprite/LibreSprite.git" $WorkingDir
} else {
    Write-Host "`n[1/4] Existing directory found at $WorkingDir. Using current workspace." -ForegroundColor Green
}

Write-Host "`n[2/4] Injecting PaiLung NTC C++ Codec & UI files..." -ForegroundColor Yellow

# Copy C++ files
Copy-Item -Path "$PSScriptRoot\src\app\file\ntc_codec.h" -Destination "$WorkingDir\src\app\file\ntc_codec.h" -Force
Copy-Item -Path "$PSScriptRoot\src\app\file\ntc_codec.cpp" -Destination "$WorkingDir\src\app\file\ntc_codec.cpp" -Force
Copy-Item -Path "$PSScriptRoot\src\app\file\ntc_format.cpp" -Destination "$WorkingDir\src\app\file\ntc_format.cpp" -Force
Write-Host "  + Copied ntc_codec.h, ntc_codec.cpp, ntc_format.cpp" -ForegroundColor Gray

# Copy UI dialog XML
Copy-Item -Path "$PSScriptRoot\data\widgets\ntc_options.xml" -Destination "$WorkingDir\data\widgets\ntc_options.xml" -Force
Write-Host "  + Copied data/widgets/ntc_options.xml" -ForegroundColor Gray

# Copy Palette
Copy-Item -Path "$PSScriptRoot\data\palettes\PaiLung_NTC.gpl" -Destination "$WorkingDir\data\palettes\PaiLung_NTC.gpl" -Force
Write-Host "  + Copied data/palettes/PaiLung_NTC.gpl" -ForegroundColor Gray

# Copy GitHub Actions Workflow
$WorkflowDest = "$WorkingDir\.github\workflows"
if (-not (Test-Path $WorkflowDest)) { New-Item -ItemType Directory -Path $WorkflowDest -Force | Out-Null }
Copy-Item -Path "$PSScriptRoot\.github\workflows\build-ntc-win64.yml" -Destination "$WorkflowDest\build-ntc-win64.yml" -Force
Write-Host "  + Copied .github/workflows/build-ntc-win64.yml" -ForegroundColor Gray

Write-Host "`n[3/4] Patching src/app/CMakeLists.txt..." -ForegroundColor Yellow
$CMakeFile = "$WorkingDir\src\app\CMakeLists.txt"
if (Test-Path $CMakeFile) {
    $content = Get-Content $CMakeFile -Raw
    if ($content -notmatch "ntc_codec.cpp") {
        $content = $content -replace "file/bmp_format.cpp", "file/bmp_format.cpp`n  file/ntc_codec.cpp`n  file/ntc_format.cpp"
        Set-Content -Path $CMakeFile -Value $content -NoNewline
        Write-Host "  + Successfully registered ntc_codec.cpp and ntc_format.cpp in CMakeLists.txt" -ForegroundColor Green
    } else {
        Write-Host "  * CMakeLists.txt already patched." -ForegroundColor Gray
    }
}

Write-Host "`n[4/4] Setup Complete!" -ForegroundColor Green
Write-Host "To trigger GitHub Actions build on the cloud:" -ForegroundColor Cyan
Write-Host "  1. Create a repository on GitHub (e.g. LibreSprite-NTC)"
Write-Host "  2. Run:"
Write-Host "     cd `"$WorkingDir`""
Write-Host "     git remote set-url origin https://github.com/<your-username>/LibreSprite-NTC.git"
Write-Host "     git add ."
Write-Host "     git commit -m `"feat: Add native PaiLung NTC (.md/.wac) file format and UI options`""
Write-Host "     git push -u origin master"
Write-Host "`nGitHub Actions will automatically build libresprite-ntc-win64.zip for download!" -ForegroundColor Green
