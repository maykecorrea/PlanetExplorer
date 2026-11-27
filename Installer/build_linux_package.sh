#!/usr/bin/env bash
set -euo pipefail

VERSION="${1:-1.0.0}"
SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
BUILD_DIR="$SCRIPT_DIR/../Game/Builds/Linux64"
OUT_DIR="$SCRIPT_DIR/output"
mkdir -p "$OUT_DIR"

if [ ! -f "$BUILD_DIR/PlanetDiscover.x86_64" ]; then
  echo "Erro: Build Linux x64 não encontrado em $BUILD_DIR/PlanetDiscover.x86_64"
  exit 1
fi

chmod +x "$BUILD_DIR/PlanetDiscover.x86_64"
PKG_PATH="$OUT_DIR/PlanetDiscover_${VERSION}_Linux64.tar.gz"
tar -czf "$PKG_PATH" -C "$BUILD_DIR" --exclude='*_DoNotShip*' --exclude='*.debug' .
sha256sum "$PKG_PATH" >> "$OUT_DIR/SHA256SUMS.txt"
echo "Pacote Linux gerado com sucesso: $PKG_PATH"
