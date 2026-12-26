param(
    [string]$OutDir=(Join-Path $PSScriptRoot '../artifacts'),
    [string]$Signer='rcodesign',
    [switch]$Offline
)
$ErrorActionPreference='Stop'
$OutDir=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutDir)
$project=Join-Path $PSScriptRoot 'SoraCopy.csproj'
$zipper=Join-Path $PSScriptRoot 'zip-mac.cjs'
$verifier=Join-Path $PSScriptRoot 'verify.cjs'
foreach($tool in @('dotnet','node',$Signer)){Get-Command -Name $tool -ErrorAction Stop | Out-Null}
$stage=Join-Path $OutDir ('build-'+[guid]::NewGuid().ToString('N'))
[IO.Directory]::CreateDirectory($stage) | Out-Null
$runtime='-p:RuntimeFrameworkVersion=8.0.34'
$restore=@('restore',$project,$runtime)
if($Offline) {
    if(-not $env:NUGET_PACKAGES){throw 'For -Offline set NUGET_PACKAGES to a previously populated NuGet cache.'}
    $config=Join-Path $stage 'NuGet.Config'
    [IO.File]::WriteAllText($config,'<configuration><packageSources><clear /></packageSources></configuration>')
    $restore+=@('--configfile',$config,'--source',$env:NUGET_PACKAGES,'-p:NuGetAudit=false')
}
& dotnet @restore
if($LASTEXITCODE -ne 0){throw 'Failed to restore NuGet packages.'}
$names=[ordered]@{arm64='Apple-Silicon';x64='Intel'}
foreach($arch in $names.Keys) {
    $src=Join-Path $stage "single-$arch/SoraCopy.app"
    $dir=Join-Path $src 'Contents'
    $release=Join-Path $stage "release-$arch"
    $app=Join-Path $release 'SoraCopy.app'
    $native=Join-Path $dir 'MacOS'
    $resources=Join-Path $dir 'Resources'
    [IO.Directory]::CreateDirectory($release) | Out-Null
    [IO.Directory]::CreateDirectory($resources) | Out-Null
    & dotnet publish $project --no-restore -c Release -r "osx-$arch" --self-contained true $runtime -p:PublishSingleFile=true -p:EnableSingleFileAnalyzer=false -p:DebugType=None -p:DebugSymbols=false -p:UseAppHost=true -p:EnableMacOSCodeSign=false -o $native -v:minimal
    if($LASTEXITCODE -ne 0){throw "Failed to publish for osx-$arch."}
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Info.plist') -Destination $dir
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../SoraCopy.icns') -Destination $resources
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ThirdPartyNotices.txt') -Destination $resources
    & $Signer sign $src $app
    if($LASTEXITCODE -ne 0){throw "Failed to sign for osx-$arch."}
}
& node $verifier $stage
if($LASTEXITCODE -ne 0){throw 'Mac bundle verification failed.'}
foreach($arch in $names.Keys) {
    $app=Join-Path $stage "release-$arch/SoraCopy.app"
    $zip=Join-Path $OutDir ('SoraCopy-Mac.V01.2.2-'+$names[$arch]+'.zip')
    & node $zipper $app $zip
    if($LASTEXITCODE -ne 0){throw "Failed to create $zip"}
}
Write-Output "Build directory $stage"
