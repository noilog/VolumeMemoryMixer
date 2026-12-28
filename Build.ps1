param([switch]$Test,[string]$Compiler)
$ErrorActionPreference='Stop'
if(!$Compiler){
    $find=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if(Test-Path -LiteralPath $find){
        $Compiler=& $find -latest -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\Roslyn\csc.exe' | Select-Object -First 1
    }
    if(!$Compiler -and $env:VSINSTALLDIR){$Compiler=Join-Path $env:VSINSTALLDIR 'MSBuild\Current\Bin\Roslyn\csc.exe'}
}
if(!$Compiler -or !(Test-Path -LiteralPath $Compiler -PathType Leaf)){throw 'Install Visual Studio Build Tools with .NET desktop build tools or specify -Compiler path\to\Roslyn\csc.exe'}
$Compiler=(Resolve-Path -LiteralPath $Compiler).Path
$wpf="$env:windir\Microsoft.NET\Framework64\v4.0.30319\WPF"
if(!(Test-Path "$wpf\PresentationCore.dll")){throw 'Windows x64 and .NET Framework 4.8 required'}
$opts=@('/nologo','/optimize+','/platform:x64','/codepage:65001','/win32manifest:app.manifest','/win32icon:Mix.ico',"/lib:$wpf",'/r:System.Web.Extensions.dll,System.IO.Compression.dll,WindowsBase.dll,PresentationFramework.dll,PresentationCore.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,Microsoft.CSharp.dll,System.Xml.dll,System.Core.dll')
$opts+='/deterministic+'
$out=Join-Path $PSScriptRoot artifacts
[IO.Directory]::CreateDirectory($out) | Out-Null
Push-Location (Join-Path $PSScriptRoot src)
try {
    $files=@(Get-ChildItem -File -Filter *.cs | Sort-Object Name | ForEach-Object Name)
    $exe=Join-Path $out VolumeMemoryMixer.exe
    & $Compiler @opts /target:winexe /main:Program "/out:$exe" @files
    if($LASTEXITCODE){throw 'Application build failed'}
    $package=@($exe)
    foreach($name in '使い方.txt','利用規約.txt'){
        Copy-Item -LiteralPath "../docs/$name" -Destination $out -Force
        $package+=Join-Path $out $name
    }
    Compress-Archive -LiteralPath $package -DestinationPath "$out\VolumeMemoryMixer-win-x64.zip" -Force
    if($Test){
        $checks=@(Get-ChildItem ../tests -File -Filter *.cs | Sort-Object Name | ForEach-Object FullName)
        & $Compiler @opts /target:exe /main:Check /define:TEST "/out:$out\Check.exe" @files @checks
        if($LASTEXITCODE){throw 'Test build failed'}
    }
} finally { Pop-Location }
