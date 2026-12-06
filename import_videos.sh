#!/usr/bin/env bash
# import_videos.sh — valida (ffprobe), transcodifica (H.264 yuv420p, faststart, sem áudio, 6–10 Mbps) e coloca
# os vídeos de LOADING em Game/Assets/StreamingAssets/Videos/Loading/ com o nome que o jogo procura.
#
# Uso:
#   ./import_videos.sh <arquivo_de_entrada> <nome_destino>      ex.: ./import_videos.sh ~/Downloads/cratera.mov loading_khardun_surface
#   ./import_videos.sh --dir <pasta>                            importa todo arquivo cujo nome (sem extensão) já é um nome esperado
#   ./import_videos.sh --list                                   lista os nomes esperados e quais já existem
# Opções (variáveis de ambiente): BITRATE=8M (6M..10M)  FPS=30  WIDTH=1920 HEIGHT=1080  PRESET=slow  FORCE=1 (sobrescreve)
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DEST="$ROOT/Game/Assets/StreamingAssets/Videos/Loading"
BITRATE="${BITRATE:-8M}"; FPS="${FPS:-30}"; WIDTH="${WIDTH:-1920}"; HEIGHT="${HEIGHT:-1080}"; PRESET="${PRESET:-slow}"

EXPECTED=(
  loading_default
  loading_terra_nova loading_khardun_surface loading_khardun_cavern loading_vael_mora loading_ferrum_ix loading_no_zero
  loading_miragem_vidro loading_selva_vyr loading_fenda_destrocos loading_santuario_eclipse loading_mar_nevoa_omega
  loading_coracao_anu loading_cosmic_map loading_arena_combat loading_prologue_anu
  dream_errante dream_lucido dream_pesadelo dream_wake
)

die() { echo "ERRO: $*" >&2; exit 1; }
need() { command -v "$1" >/dev/null 2>&1 || die "'$1' não encontrado (instale o ffmpeg: https://ffmpeg.org)"; }
need ffmpeg; need ffprobe

is_expected() {
  local n="$1"
  for e in "${EXPECTED[@]}"; do [[ "$e" == "$n" ]] && return 0; done
  # aliases por mapa/cena também são aceitos (loading_<mapId>.mp4 / loading_<cena>.mp4 têm prioridade sobre a arte)
  [[ "$n" =~ ^loading_[a-z0-9_]+$ ]] && return 0
  return 1
}

mkmeta() {
  local f="$1"
  [[ -f "$f.meta" ]] && return 0
  local g; g="$(python3 -c 'import uuid;print(uuid.uuid4().hex)' 2>/dev/null || cat /proc/sys/kernel/random/uuid | tr -d '-')"
  printf 'fileFormatVersion: 2\nguid: %s\nDefaultImporter:\n  externalObjects: {}\n  userData: \n  assetBundleName: \n  assetBundleVariant: \n' "$g" > "$f.meta"
}

validate_input() {
  local in="$1"
  [[ -f "$in" ]] || die "arquivo não existe: $in"
  local v; v="$(ffprobe -v error -select_streams v:0 -show_entries stream=codec_name,width,height -of csv=p=0 "$in" || true)"
  [[ -n "$v" ]] || die "sem stream de vídeo (ou arquivo corrompido): $in"
  local dur; dur="$(ffprobe -v error -show_entries format=duration -of default=nw=1:nk=1 "$in" || echo 0)"
  awk -v d="$dur" 'BEGIN{exit !(d>=2.0)}' || die "duração muito curta (${dur}s, mínimo 2 s; ideal 6–12 s em loop): $in"
  echo "  entrada: $v, ${dur}s"
}

validate_output() {
  local out="$1"
  local v; v="$(ffprobe -v error -select_streams v:0 -show_entries stream=codec_name,pix_fmt,width,height -of csv=p=0 "$out")"
  local a; a="$(ffprobe -v error -select_streams a -show_entries stream=index -of csv=p=0 "$out" || true)"
  [[ "$v" == h264,*yuv420p* || "$v" == h264,*,*,yuv420p ]] || die "saída inesperada ($v): $out"
  [[ -z "$a" ]] || die "saída ainda tem áudio: $out"
  # faststart: o átomo moov precisa vir antes do mdat
  python3 - "$out" <<'PY' || die "faststart ausente (moov depois do mdat): $out"
import sys,struct
f=open(sys.argv[1],'rb'); order=[]
while True:
    h=f.read(8)
    if len(h)<8: break
    size,typ=struct.unpack('>I4s',h); typ=typ.decode('latin1')
    if size==1: size=struct.unpack('>Q',f.read(8))[0]; f.seek(size-16,1)
    elif size==0: order.append(typ); break
    else: f.seek(size-8,1)
    order.append(typ)
sys.exit(0 if ('moov' in order and 'mdat' in order and order.index('moov')<order.index('mdat')) else 1)
PY
  local br; br="$(ffprobe -v error -show_entries format=bit_rate -of default=nw=1:nk=1 "$out")"
  echo "  saída  : $v, $(( br / 1000 )) kbps, sem áudio, faststart OK"
}

import_one() {
  local in="$1" name="${2%.mp4}"
  name="$(echo "$name" | tr '[:upper:]' '[:lower:]' | tr ' .-' '___')"
  is_expected "$name" || die "nome '$name' não é esperado. Rode --list."
  mkdir -p "$DEST"
  local out="$DEST/$name.mp4"
  if [[ -f "$out" && "${FORCE:-0}" != "1" ]]; then echo "já existe: $out (FORCE=1 para sobrescrever)"; return 0; fi
  echo "→ $name.mp4"
  validate_input "$in"
  local tmp="$DEST/.$name.tmp.mp4"
  ffmpeg -hide_banner -loglevel error -y -i "$in" -an -sn -dn \
    -vf "scale=${WIDTH}:${HEIGHT}:force_original_aspect_ratio=increase,crop=${WIDTH}:${HEIGHT},fps=${FPS},format=yuv420p" \
    -c:v libx264 -preset "$PRESET" -profile:v high -level 4.1 -pix_fmt yuv420p \
    -b:v "$BITRATE" -minrate 6M -maxrate 10M -bufsize 16M -g $((FPS*2)) -keyint_min "$FPS" -sc_threshold 0 \
    -movflags +faststart "$tmp"
  validate_output "$tmp"
  mv -f "$tmp" "$out"
  mkmeta "$out"
  echo "  ok: $out"
}

case "${1:-}" in
  --list|"")
    echo "Pasta: $DEST"
    for e in "${EXPECTED[@]}"; do
      if [[ -f "$DEST/$e.mp4" ]]; then echo "  [x] $e.mp4"; else echo "  [ ] $e.mp4"; fi
    done
    echo "(sem arquivo → arte estática atual com zoom lento + véu de nebulosa procedural; telas do sonho → nebulosa onírica)"
    ;;
  --dir)
    [[ -d "${2:-}" ]] || die "uso: --dir <pasta>"
    shopt -s nullglob nocaseglob
    n=0
    for f in "$2"/*.{mp4,mov,mkv,webm,avi,m4v}; do
      base="$(basename "${f%.*}")"
      norm="$(echo "$base" | tr '[:upper:]' '[:lower:]' | tr ' .-' '___')"
      if is_expected "$norm"; then import_one "$f" "$norm"; n=$((n+1)); else echo "ignorado (nome não esperado): $f"; fi
    done
    echo "importados: $n"
    ;;
  -h|--help) sed -n 2,12p "$0" ;;
  *)
    [[ $# -eq 2 ]] || die "uso: $0 <entrada> <nome_destino>  |  --dir <pasta>  |  --list"
    import_one "$1" "$2"
    ;;
esac
