[CmdletBinding()]
param(
    [string]$FFmpegFolder,
    [string]$Makensis = 'makensis.exe',
    [string]$Dotnet = 'dotnet.exe',
    [string]$Artifacts
)
if (!$Artifacts) { $Artifacts = Join-Path $PSScriptRoot '.build' }
$ErrorActionPreference = 'Stop'
$nsis = (Get-Command $Makensis -CommandType Application | Select-Object -First 1).Source
$sdk = (Get-Command $Dotnet -CommandType Application | Select-Object -First 1).Source
$base = [IO.Path]::GetFullPath($Artifacts)
$work = Join-Path $base ([Guid]::NewGuid().ToString('N'))
$app = Join-Path $work 'app'
$licenses = Join-Path $app 'licenses'
$engine = Join-Path $app 'engine'
New-Item -ItemType Directory -Force -Path $work,$app,$licenses,$engine | Out-Null
if (!$FFmpegFolder) {
    $zip = Join-Path $work 'ffmpeg.zip'
    $url = 'https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.1-essentials_build.zip'
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $zip
    if ((Get-FileHash -LiteralPath $zip).Hash -ne 'B9BBBB3ACECE000CBEEC994F856649354E52C773807841E78908374B24D658FD') {
        throw 'FFmpeg archive hash mismatch'
    }
    Expand-Archive -LiteralPath $zip -DestinationPath (Join-Path $work 'ffmpeg')
    $FFmpegFolder = (Get-ChildItem (Join-Path $work 'ffmpeg') -Filter ffmpeg.exe -File -Recurse | Select-Object -First 1).Directory.Parent.FullName
}
$ffmpeg = Join-Path $FFmpegFolder 'bin\ffmpeg.exe'
if ((Get-FileHash -LiteralPath $ffmpeg).Hash -ne 'ED8F66CB877087A96F5BBB40A2944F0E764F2AD8870D5CB647360D912E62BC07') {
    throw 'Expected the pinned FFmpeg 9.1 Essentials binary'
}
$project = Join-Path $PSScriptRoot 'src\REVO.csproj'
& $sdk publish $project -c Release -r win-x64 --self-contained true '-p:SelfTest=false' -o $app
if ($LASTEXITCODE) {throw 'REVO publish failed'}
Copy-Item -LiteralPath $ffmpeg -Destination $engine
Copy-Item -LiteralPath "$FFmpegFolder\LICENSE" -Destination "$licenses\FFmpeg-GPLv3.txt"
Copy-Item -LiteralPath "$FFmpegFolder\README.txt" -Destination "$licenses\FFmpeg-build-and-source.txt"
Copy-Item -LiteralPath "$PSScriptRoot\NAudio-LICENSE.txt" -Destination $licenses
Copy-Item -LiteralPath "$PSScriptRoot\LICENSE" -Destination "$licenses\REVO.txt"
Copy-Item -LiteralPath "$PSScriptRoot\docs\Памятка.txt" -Destination $app
$assets = Get-Content -LiteralPath "$PSScriptRoot\src\obj\project.assets.json" -Raw -Encoding UTF8 | ConvertFrom-Json
$packages = @($assets.packageFolders.PSObject.Properties.Name)[0]
foreach ($dep in $assets.project.frameworks.PSObject.Properties.Value.downloadDependencies) {
    $version = $dep.version.TrimStart('[').Split(',')[0]
    $path = Join-Path $packages "$($dep.name)\$version"
    if ($dep.name -eq 'Microsoft.NETCore.App.Runtime.win-x64') {
        Copy-Item -LiteralPath "$path\LICENSE.TXT" -Destination "$licenses\dotnet.txt"
        Copy-Item -LiteralPath "$path\THIRD-PARTY-NOTICES.TXT" -Destination "$licenses\dotnet-notices.txt"
    }
    if ($dep.name -eq 'Microsoft.WindowsDesktop.App.Runtime.win-x64') {
        Copy-Item -LiteralPath "$path\LICENSE" -Destination "$licenses\windowsdesktop.txt"
    }
}
foreach ($name in 'windowsdesktop.txt','dotnet.txt','dotnet-notices.txt') {
    if (!(Test-Path -LiteralPath "$licenses\$name")) {throw "Missing runtime notice $name"}
}
$files = @(Get-ChildItem -LiteralPath $app -File -Recurse)
$list = Join-Path $work 'payload.nsh'
$deletes = foreach ($file in $files) {
    $relative = $file.FullName.Substring($app.Length+1)
    if ($relative -match '["$!]' ) {throw "Unsupported payload name $relative"}
    'Delete "$INSTDIR\' + $relative + '"'
}
[IO.File]::WriteAllLines($list,[string[]]$deletes,[Text.UTF8Encoding]::new($true))
$kb = [Math]::Ceiling(($files | Measure-Object -Property Length -Sum).Sum / 1024)
& $nsis '/V2' "/DPAYLOAD=$app" "/DOUTDIR=$base" "/DFILELIST=$list" "/DSIZEKB=$kb" "$PSScriptRoot\packaging\REVO.nsi"
if ($LASTEXITCODE) {throw 'NSIS failed'}
Get-FileHash -LiteralPath "$base\REVO-1.4-Setup.exe" | Format-List Path,Hash
