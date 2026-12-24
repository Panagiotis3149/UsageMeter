$kit="$env:LOCALAPPDATA\loonghao\msvc-kit\data"
if(Test-Path $kit){
$vc="$kit\VC\Tools\MSVC\14.40.33807"
$sdk="$kit\Windows Kits\10"
$env:PATH="$vc\bin\Hostx64\x64;$sdk\bin\10.0.19041.0\x64;$env:PATH"
$env:LIB="$vc\lib\x64;$sdk\Lib\10.0.19041.0\um\x64;$sdk\Lib\10.0.19041.0\ucrt\x64"
$env:WindowsSdkDir="$sdk\"
}
dotnet restore Meter.csproj
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
dotnet restore Host/Host.csproj
if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
dotnet publish Meter.csproj -p:IlcUseEnvironmentalTools=true -c Release -o release --no-restore *> build.log
Get-Content build.log -Tail 8
if($LASTEXITCODE -eq 0){Get-ChildItem bin/x64/Release -Recurse -Include Meter.Panel.pri,App.xbf | Copy-Item -Destination release}

if($LASTEXITCODE -ne 0){exit $LASTEXITCODE}
dotnet publish Host/Host.csproj -p:IlcUseEnvironmentalTools=true -c Release -o release --no-restore

