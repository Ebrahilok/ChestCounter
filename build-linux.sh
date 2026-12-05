#!/usr/bin/env bash
# Compila ChestCounter para Linux (archivos únicos, sin necesitar .NET instalado) en dist-linux/.
set -euo pipefail
cd "$(dirname "$0")"
if ! command -v dotnet >/dev/null; then
  echo "Falta el SDK de .NET 10: https://dotnet.microsoft.com/download/dotnet/10.0 (o el paquete dotnet-sdk de tu distro)." >&2
  exit 1
fi
# Con ventana (Avalonia) y sin ventana (terminal), los dos en dist-linux/.
for proj in ChestCounter.Desktop ChestCounter.Linux; do
  dotnet publish "src/$proj/$proj.csproj" -c Release -r linux-x64 --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
    -p:DebugType=none -o dist-linux
done
echo "Listo: dist-linux/chestcounter-desktop (con ventana) y dist-linux/chestcounter (terminal)"
