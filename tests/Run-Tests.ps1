# SPDX-License-Identifier: GPL-3.0-only
# Copyright (c) 2026 Lorea contributors
param([string]$HeicSample)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$wpf = Join-Path $framework 'WPF'
$viewer = Join-Path $root 'dist\Lorea.exe'
$exe = Join-Path $root 'dist\CoreSmoke.exe'
$fixture = Join-Path $root ('tmp\core-tests-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $fixture | Out-Null

& (Join-Path $framework 'csc.exe') /nologo /platform:x64 "/out:$exe" "/reference:$viewer" "/reference:$wpf\PresentationCore.dll" "/reference:$wpf\PresentationFramework.dll" "/reference:$wpf\WindowsBase.dll" /reference:System.Xaml.dll (Join-Path $PSScriptRoot 'CoreSmoke.cs')
if ($LASTEXITCODE -ne 0) { throw 'No se pudieron compilar las pruebas.' }
& (Join-Path $root 'dist\codecs\magick.exe') -size 64x48 xc:steelblue (Join-Path $fixture 'sample.webp')
if ($LASTEXITCODE -ne 0) { throw 'No se pudo preparar la imagen de prueba.' }
& $exe $fixture
if ($LASTEXITCODE -ne 0) { throw 'Fallaron las pruebas del visor.' }
& (Join-Path $PSScriptRoot 'Test-Thumbnails.ps1') -HeicSample $HeicSample
