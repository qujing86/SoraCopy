param([switch]$Test,[switch]$Render,[string]$OutDir=$PSScriptRoot)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$net=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$sdk=Get-ChildItem -LiteralPath "$env:ProgramFiles\dotnet\sdk" -Directory | Where-Object { Test-Path -LiteralPath (Join-Path $_.FullName 'Roslyn\bincore\csc.dll') } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
$compiler=Join-Path $sdk.FullName 'Roslyn\bincore\csc.dll'
$refs=@('mscorlib','System','System.Core','System.Xml','System.Drawing','System.Windows.Forms','System.Xaml','WPF\PresentationCore','WPF\WindowsBase','WPF\PresentationFramework')|ForEach-Object { '/r:'+(Join-Path $net ($_+'.dll')) }
$opts=@('/nologo','/nostdlib+','/noconfig','/langversion:latest','/optimize+','/platform:x64','/codepage:65001','/resource:FX5Thumb.dll,FX5Thumb.dll','Thumb.cs','Engine.cs','Cards.cs','Link.cs','Metadata.cs','Archive.cs')
if($Test){$opts+=@('/target:exe','/out:Check.exe','Check.cs')}
else {
    $opts+=@('/resource:Shell.xaml,Shell.xaml','/resource:Avatar.png,Avatar.png','/resource:SoraCopy.ico,SoraCopy.ico','/win32manifest:SoraCopy.manifest','/win32icon:SoraCopy.ico','Window.cs','Fuse.cs','Folder.cs','CameraUI.cs','CopyLight.cs')
    if($Render){$opts+=@('/target:exe','/define:PROOF','/out:Render.exe')}
    else{$opts+=@('/target:winexe',('/out:'+(Join-Path $OutDir 'SoraCopy.exe')))}
}
& dotnet $compiler @refs @opts
if($LASTEXITCODE -ne 0){throw 'Build failed'}
