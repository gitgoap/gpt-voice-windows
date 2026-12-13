param(
    [switch]$Installer,
    [string]$InnoCompiler
)

$ErrorActionPreference = 'Stop'
$src = Join-Path $PSScriptRoot 'src'
$dist = Join-Path $PSScriptRoot 'dist'
$version = (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'VERSION') -Raw).Trim()
if ($version -notmatch '^\d+\.\d+\.\d+$') { throw 'VERSION must contain three version numbers.' }
New-Item -ItemType Directory -Path $dist -Force | Out-Null
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $framework 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw 'Build on 64-bit Windows 10 or later with .NET Framework enabled.' }
$versionFile = Join-Path $dist 'Version.g.cs'
@"
[assembly: System.Reflection.AssemblyTitle("GPT Voice Windows")]
[assembly: System.Reflection.AssemblyProduct("GPT Voice Windows")]
[assembly: System.Reflection.AssemblyDescription("ChatGPT dictation in the Windows notification area")]
[assembly: System.Reflection.AssemblyCompany("gitgoap")]
[assembly: System.Reflection.AssemblyCopyright("Windows port copyright (c) 2026 gitgoap")]
[assembly: System.Reflection.AssemblyVersion("$version.0")]
[assembly: System.Reflection.AssemblyFileVersion("$version.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
"@ | Set-Content -LiteralPath $versionFile -Encoding ASCII

$references = 'System.Net.Http', 'System.Drawing', 'System.Windows.Forms', 'System.Web.Extensions',
    'System.IO.Compression', 'System.IO.Compression.FileSystem' | ForEach-Object { "/reference:$_.dll" }
$files = Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName
$exe = Join-Path $dist 'GPTVoiceWindows.exe'
$compilerFlags = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/warnaserror+', '/codepage:65001',
    "/win32manifest:$src\app.manifest", "/win32icon:$src\gptvoice.ico", "/out:$exe")
& $csc $compilerFlags $references $files $versionFile
if ($LASTEXITCODE -ne 0) { throw 'App build failed.' }
Write-Host "Built $exe"

if ($Installer) {
    if (!$InnoCompiler) {
        $command = Get-Command ISCC.exe -ErrorAction SilentlyContinue
        $candidates = @(
            $command.Source
            (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
            (Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Inno Setup 6\ISCC.exe')
            (Join-Path $env:ProgramFiles 'Inno Setup 7\ISCC.exe')
        )
        $InnoCompiler = $candidates | Where-Object { $_ -and (Test-Path -LiteralPath $_) } | Select-Object -First 1
    }
    if (!$InnoCompiler) { throw 'Install Inno Setup or provide -InnoCompiler with the path to ISCC.exe.' }
    & $InnoCompiler "/DAppVersion=$version" "/O$dist" (Join-Path $PSScriptRoot 'installer\GPTVoiceWindows.iss')
    if ($LASTEXITCODE -ne 0) { throw 'Installer build failed.' }
}
