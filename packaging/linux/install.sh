#!/bin/sh
# Installs NtcWT for the current user only (no sudo): binary in ~/.local/bin, menu entry + icon under ~/.local/share.
# Run from the extracted NtcWT-linux-x64 folder:  ./install.sh      Remove again with:  ./install.sh --uninstall
set -eu
here=$(cd "$(dirname "$0")" && pwd)
bin="$HOME/.local/bin"
apps="${XDG_DATA_HOME:-$HOME/.local/share}/applications"
icons="${XDG_DATA_HOME:-$HOME/.local/share}/icons/hicolor/256x256/apps"

if [ "${1:-}" = "--uninstall" ]; then
    rm -f "$bin/NtcWT" "$apps/ntcwt.desktop" "$icons/ntcwt.png"
    echo "NtcWT removed (your patterns and settings in ~/.local/share/NtcWT are kept)."
    exit 0
fi

mkdir -p "$bin" "$apps" "$icons"
install -m 755 "$here/NtcWT" "$bin/NtcWT"
install -m 644 "$here/ntcwt.png" "$icons/ntcwt.png"
sed "s|@BIN@|$bin/NtcWT|" "$here/ntcwt.desktop" > "$apps/ntcwt.desktop"
chmod 644 "$apps/ntcwt.desktop"
command -v update-desktop-database >/dev/null 2>&1 && update-desktop-database "$apps" 2>/dev/null || true
command -v gtk-update-icon-cache >/dev/null 2>&1 && gtk-update-icon-cache -q "${icons%/256x256/apps}" 2>/dev/null || true
echo "NtcWT installed: $bin/NtcWT — find 'NtcWT Pattern Studio' in the applications menu."
