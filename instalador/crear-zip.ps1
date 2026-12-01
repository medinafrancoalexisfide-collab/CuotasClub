# Arma el ZIP que se sube a Releases: salida\Instalar-CuotasClub-<version>.zip
# La version sale de src\CuotasClub\CuotasClub.csproj (<Version>1.1.0</Version> -> Instalar-CuotasClub-1.1.zip).
# Estructura (la que explica docs\INSTALAR.md):
#   Instalar-CuotasClub-1.1\
#     Instalar CuotasClub.bat
#     LEEME - Como instalar.txt    (docs\INSTALAR.md sin la parte para programadores)
#     programa\                    (publicacion self-contained win-x64 + instalar.ps1 y desinstalar.ps1)
# Uso:  powershell -NoProfile -ExecutionPolicy Bypass -File instalador\crear-zip.ps1
# Solo ASCII en este archivo: Windows PowerShell 5.1 lee los .ps1 sin BOM como ANSI.
param([string]$Salida)

$ErrorActionPreference = 'Stop'
$raiz = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
if (-not $Salida) { $Salida = Join-Path $raiz 'salida' }
$csproj = Join-Path $raiz 'src\CuotasClub\CuotasClub.csproj'

$version = ([xml](Get-Content $csproj -Raw)).Project.PropertyGroup |
    ForEach-Object { $_.Version } | Where-Object { $_ } | Select-Object -First 1
if (-not $version) { throw "No se encontro <Version> en $csproj" }
$corta = (($version -split '\.')[0..1]) -join '.'
$nombre = "Instalar-CuotasClub-$corta"

$tmp = Join-Path ([IO.Path]::GetTempPath()) ("cuotasclub-zip-" + [guid]::NewGuid().ToString('N'))
$carpeta = Join-Path $tmp $nombre
$programa = Join-Path $carpeta 'programa'
try {
    Write-Host "=== 1/2 Publicando CuotasClub $version (puede tardar un par de minutos) ==="
    dotnet publish $csproj -c Release -r win-x64 --self-contained true -o $programa
    if ($LASTEXITCODE -ne 0) { throw 'Fallo dotnet publish.' }

    Write-Host '=== 2/2 Armando el ZIP ==='
    Copy-Item (Join-Path $PSScriptRoot 'instalar.ps1'), (Join-Path $PSScriptRoot 'desinstalar.ps1') $programa
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'Instalar CuotasClub.bat') -Destination $carpeta

    # LEEME: la guia de instalacion sin la seccion para programadores ni marcas de Markdown.
    $md = [IO.File]::ReadAllText((Join-Path $raiz 'docs\INSTALAR.md'), [Text.Encoding]::UTF8)
    $md = ($md -split "\r?\n---")[0]
    $md = ($md -replace '\*\*', '' -replace '`', '').TrimEnd() + "`r`n"
    $leeme = Join-Path $carpeta ('LEEME - C' + [char]0x00F3 + 'mo instalar.txt')
    [IO.File]::WriteAllText($leeme, ($md -replace "(?<!\r)\n", "`r`n"), (New-Object Text.UTF8Encoding $true))

    New-Item -ItemType Directory -Force -Path $Salida | Out-Null
    $zip = Join-Path $Salida "$nombre.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    # Archivo por archivo y con "/": en Windows PowerShell 5.1, CreateFromDirectory guarda las rutas con "\",
    # que no es el estandar ZIP y otros programas lo descomprimen mal.
    Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem
    $archivo = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
    try {
        Get-ChildItem -LiteralPath $carpeta -Recurse -File | ForEach-Object {
            $entrada = $nombre + '/' + $_.FullName.Substring($carpeta.Length + 1).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archivo, $_.FullName, $entrada, [IO.Compression.CompressionLevel]::Optimal)
        }
    }
    finally {
        $archivo.Dispose()
    }
    Write-Host ''
    Write-Host "Listo: $zip" -ForegroundColor Green
}
finally {
    if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
}
