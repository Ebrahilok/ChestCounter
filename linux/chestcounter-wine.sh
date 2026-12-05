#!/usr/bin/env bash
# ChestCounter con su ventana de Windows en Linux (Wine), con los datos en ~/.config/ChestCounter.
#
#   chestcounter-wine.sh [ruta/a/ChestCounter.exe]
#
# La primera vez prepara un prefijo de Wine propio (~/.local/share/chestcounter-wine) con fuentes que
# tienen los símbolos de la app (★ ✓ ◆ …): Wine no trae Segoe UI.
set -euo pipefail

EXE="${1:-${CHESTCOUNTER_EXE:-$HOME/.local/opt/chestcounter-win/ChestCounter.exe}}"
export WINEPREFIX="${CHESTCOUNTER_WINEPREFIX:-$HOME/.local/share/chestcounter-wine}"
export WINEDEBUG=-all
DATA="${CHESTCOUNTER_DATA:-$HOME/.config/ChestCounter}"

command -v wine >/dev/null || { echo "Falta Wine (pacman -S wine / apt install wine)." >&2; exit 1; }
[ -f "$EXE" ] || { echo "No encuentro ChestCounter.exe en $EXE (descárgalo de las releases)." >&2; exit 1; }

# Nunca dos contadores sobre los mismos datos (el de terminal, si está instalado como servicio).
systemctl --user stop chestcounter 2>/dev/null || true
if pgrep -x chestcounter-de >/dev/null; then
  echo "La versión nativa (chestcounter-desktop) ya está abierta: ciérrala antes, o contarían las dos." >&2
  exit 1
fi

winpath() { echo "Z:${1//\//\\}"; }

setup_fonts() {
  # Wine no trae Segoe UI: se usa DejaVu Sans, que tiene los símbolos de la app (★ ✓ ● ◆ ⟳ ♛ …).
  # Los emojis fuera del plano básico (💎 🏆 🎯) los cambia la propia app al detectar Wine.
  local fonts="$WINEPREFIX/drive_c/windows/Fonts" dejavu dejavub
  mkdir -p "$fonts"
  dejavu=$(fc-match -f '%{file}' 'DejaVu Sans' 2>/dev/null || true)
  dejavub=$(fc-match -f '%{file}' 'DejaVu Sans:bold' 2>/dev/null || true)
  if [ ! -f "$dejavu" ]; then
    echo "Instala la fuente DejaVu Sans (ttf-dejavu / fonts-dejavu) para que se vean los símbolos." >&2
  else
    cp -f "$dejavu" "$fonts/DejaVuSans.ttf"
    [ -f "$dejavub" ] && cp -f "$dejavub" "$fonts/DejaVuSans-Bold.ttf"
  fi
  local reg; reg=$(mktemp --suffix=.reg)
  cat > "$reg" <<'REG'
Windows Registry Editor Version 5.00

[HKEY_LOCAL_MACHINE\Software\Microsoft\Windows NT\CurrentVersion\Fonts]
"DejaVu Sans (TrueType)"="DejaVuSans.ttf"
"DejaVu Sans Bold (TrueType)"="DejaVuSans-Bold.ttf"

[HKEY_CURRENT_USER\Software\Wine\Fonts\Replacements]
"Segoe UI"="DejaVu Sans"
"Segoe UI Semibold"="DejaVu Sans"
"Segoe UI Symbol"="DejaVu Sans"
"Segoe UI Emoji"="DejaVu Sans"
REG
  wine regedit /S "$(winpath "$reg")" 2>/dev/null
  rm -f "$reg"
  touch "$WINEPREFIX/.chestcounter-fonts-v2"
}

if [ ! -f "$WINEPREFIX/.chestcounter-fonts-v2" ]; then
  echo "Preparando Wine para ChestCounter (solo la primera vez)…"
  mkdir -p "$WINEPREFIX"
  wineboot -i >/dev/null 2>&1 || true
  setup_fonts
fi

# Replays de Fortnite dentro del prefijo de Proton/Wine (Epic, Heroic, Lutris, Steam).
DEMOS="${CHESTCOUNTER_DEMOS:-}"
if [ -z "$DEMOS" ]; then
  for root in "$HOME/.local/share/com.epicgames.eglv2" "$HOME/Games" "$HOME/.var/app/com.heroicgameslauncher.hgl" \
              "$HOME/.local/share/lutris" "$HOME/.local/share/Steam/steamapps/compatdata"; do
    [ -d "$root" ] || continue
    DEMOS=$(find "$root" -maxdepth 12 -type d -path "*FortniteGame/Saved/Demos" -printf '%T@ %p\n' 2>/dev/null | sort -rn | head -1 | cut -d' ' -f2-)
    [ -n "$DEMOS" ] && break
  done
fi
args=(--data "$(winpath "$DATA")")
[ -n "$DEMOS" ] && args+=(--demos "$(winpath "$DEMOS")")

mkdir -p "$DATA"
exec nice -n 10 wine "$EXE" "${args[@]}"
