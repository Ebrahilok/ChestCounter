#!/usr/bin/env bash
# Compila ChestCounter para Linux (un solo archivo, sin necesitar .NET instalado) en dist-linux/.
set -euo pipefail
cd "$(dirname "$0")"
if ! command -v dotnet >/dev/null; then
  echo "Falta el SDK de .NET 10: https://dotnet.microsoft.com/download/dotnet/10.0 (o el paquete dotnet-sdk de tu distro)." >&2
  exit 1
fi
dotnet publish src/ChestCounter.Linux/ChestCounter.Linux.csproj -c Release -r linux-x64 --self-contained true \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o dist-linux
echo "Listo: dist-linux/chestcounter"
