# SPDX-License-Identifier: GPL-3.0-only
# Copyright (c) 2026 Lorea contributors
param([string]$HeicSample)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$viewer = Join-Path $root 'dist\Lorea.exe'
$fixtureRoot = [IO.Path]::GetFullPath((Join-Path $root 'tmp'))
$fixture = Join-Path $fixtureRoot ('core-tests-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $fixture | Out-Null

try {
    foreach ($name in 'CoreSmoke', 'NavigationSmoke') {
        $exe = Join-Path $root "dist\$name.exe"
        & (Join-Path $framework 'csc.exe') /nologo /platform:x64 "/out:$exe" "/win32manifest:$root\Lorea.manifest" "/reference:$viewer" "/reference:$wpf\PresentationCore.dll" "/reference:$wpf\PresentationFramework.dll" "/reference:$wpf\WindowsBase.dll" /reference:System.Xaml.dll (Join-Path $PSScriptRoot "$name.cs")
        if ($LASTEXITCODE -ne 0) { throw "No se pudo compilar la prueba $name." }
        Copy-Item -LiteralPath (Join-Path $root 'Lorea.config') -Destination "$exe.config" -Force
    }
    $codec = Join-Path $root 'dist\codecs\magick.exe'
    $sample = Join-Path $fixture 'sample.webp'
    $first = Join-Path $fixture 'navigation-first.webp'
    $second = Join-Path $fixture 'navigation-second.webp'
    $last = Join-Path $fixture 'navigation-last.png'
    & $codec -size 640x480 xc:steelblue $sample
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo preparar la imagen de prueba.' }
    Copy-Item -LiteralPath $sample -Destination $first
    Copy-Item -LiteralPath $sample -Destination $second
    & $codec -size 5000x800 xc:white $last
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo preparar la imagen de detalle.' }
    & $codec -size 8x8 xc:black ('MIFF:' + (Join-Path $fixture 'unlisted.webp'))
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo preparar el formato fuera de la lista.' }
    & (Join-Path $root 'dist\CoreSmoke.exe') $fixture
    if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas del visor.' }

    $originalTemp = $env:TEMP
    $originalTmp = $env:TMP
    try {
        $env:TEMP = $fixture
        $env:TMP = $fixture
        & (Join-Path $root 'dist\NavigationSmoke.exe') $first $second $last
        if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas de navegación y zoom.' }
    } finally {
        $env:TEMP = $originalTemp
        $env:TMP = $originalTmp
    }
} finally {
    $directory = Get-Item -LiteralPath $fixture
    $parent = Get-Item -LiteralPath $fixtureRoot
    if ($directory.Parent.FullName -ne $fixtureRoot -or $directory.Name -notmatch '^core-tests-[0-9a-f]{32}$' -or
        (($directory.Attributes -bor $parent.Attributes) -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'La ruta de pruebas no es segura para limpiar.'
    }
    for ($attempt = 0; $attempt -lt 3; $attempt++) {
        try {
            if (Test-Path -LiteralPath $fixture) { Remove-Item -LiteralPath $fixture -Recurse -Force }
            break
        } catch {
            if ($attempt -eq 2) { throw }
            Start-Sleep -Milliseconds 250
        }
    }
}
& (Join-Path $PSScriptRoot 'Test-Thumbnails.ps1') -HeicSample $HeicSample
