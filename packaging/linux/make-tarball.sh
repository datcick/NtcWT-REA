#!/bin/sh
# Publishes NtcWT.Desktop for linux-x64 and packs NtcWT-linux-x64.tar.gz (binary with execute permission,
# .desktop entry, icon, install script, README) into dist/. Used by CI and for local releases.
set -eu
root=$(cd "$(dirname "$0")/../.." && pwd)
out="$root/dist/linux-x64"
stage="$root/dist/NtcWT-linux-x64"
rm -rf "$out" "$stage"
dotnet publish "$root/src/NtcWT.Desktop/NtcWT.Desktop.csproj" -c Release -r linux-x64 --self-contained true \
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true \
    -o "$out"
mkdir -p "$stage"
install -m 755 "$out/NtcWT" "$stage/NtcWT"
install -m 755 "$root/packaging/linux/install.sh" "$stage/install.sh"
install -m 644 "$root/packaging/linux/ntcwt.desktop" "$stage/ntcwt.desktop"
install -m 644 "$root/packaging/linux/README.txt" "$stage/README.txt"
install -m 644 "$root/src/NtcWT.Desktop/Assets/app.png" "$stage/ntcwt.png"
install -m 644 "$root/src/NtcWT.Desktop/Fonts/OFL-Sarabun.txt" "$root/src/NtcWT.Desktop/Fonts/OFL-IBMPlexMono.txt" "$stage/"
tar -C "$root/dist" -czf "$root/dist/NtcWT-linux-x64.tar.gz" NtcWT-linux-x64
echo "$root/dist/NtcWT-linux-x64.tar.gz"
