# Downloads the QPDF Windows build (Apache-2.0) used for lossless PDF merge/split
# and copies only the runtime files into third_party/qpdf.
# Used by both local builds and GitHub Actions. ASCII only: Windows PowerShell 5.1 reads BOM-less files as ANSI.
$ErrorActionPreference = 'Stop'

$version = '12.4.2'
$sha256 = 'db87077e683630c1217e0e8f9a20a9749d952ab676e881c3689187763a5de25d'
$root = Split-Path $PSScriptRoot -Parent
$target = Join-Path $root 'third_party\qpdf'

if (Test-Path (Join-Path $target 'qpdf.exe')) {
    Write-Host "qpdf already present: $target"
    return
}

$temp = Join-Path ([IO.Path]::GetTempPath()) "qpdf-$version-$([guid]::NewGuid().ToString('N'))"
New-Item -ItemType Directory -Force $temp | Out-Null
try {
    $zip = Join-Path $temp 'qpdf.zip'
    $url = "https://github.com/qpdf/qpdf/releases/download/v$version/qpdf-$version-msvc64.zip"
    Write-Host "Downloading $url"
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest $url -OutFile $zip -UseBasicParsing

    $actual = (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $sha256) { throw "qpdf checksum mismatch: $actual" }

    Expand-Archive $zip -DestinationPath $temp
    $bin = Join-Path $temp "qpdf-$version-msvc64\bin"
    New-Item -ItemType Directory -Force $target | Out-Null
    Copy-Item (Join-Path $bin 'qpdf.exe') $target
    Copy-Item (Join-Path $bin '*.dll') $target
    Write-Host "qpdf $version -> $target"
}
finally {
    Remove-Item -Recurse -Force $temp -ErrorAction SilentlyContinue
}
