#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
arch="${1:?Pass arm64 or x64}"
case "$arch" in
  arm64) machine=arm64 ;;
  x64) machine=x86_64 ;;
  *) echo "Unsupported architecture: $arch" >&2; exit 2 ;;
esac
[[ "$(uname -s)" == Darwin && "$(uname -m)" == "$machine" ]]
app="$PWD/desktop/bin/osx-$arch/Relay.app"
out="$PWD/desktop/bin/artifacts/$arch"
stem="Relay-macOS-dev.1-$arch"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources" "$out"
dotnet publish desktop/Relay.Desktop -c Release -r "osx-$arch" --self-contained true \
  --configfile desktop/NuGet.Config -o "$app/Contents/MacOS"
file "$app/Contents/MacOS/Relay.Desktop" | grep "$machine"
cat > "$app/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleExecutable</key><string>Relay.Desktop</string>
<key>CFBundleIdentifier</key><string>com.relaydownloads.desktop</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleName</key><string>Relay</string>
<key>CFBundleDisplayName</key><string>Relay</string>
<key>CFBundleShortVersionString</key><string>9.2.0</string>
<key>CFBundleVersion</key><string>1</string>
<key>CFBundleIconFile</key><string>Relay.icns</string>
<key>LSMinimumSystemVersion</key><string>14.0</string>
<key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST
iconset="$PWD/desktop/bin/osx-$arch/Relay.iconset"
mkdir -p "$iconset"
for size in 16 32 128 256 512; do
  sips -z "$size" "$size" app/Browser/icon-128.png --out "$iconset/icon_${size}x${size}.png" >/dev/null
  twice=$((size * 2))
  sips -z "$twice" "$twice" app/Browser/icon-128.png --out "$iconset/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$iconset" -o "$app/Contents/Resources/Relay.icns"
plutil -lint "$app/Contents/Info.plist"
python3 desktop/tests/macos.py "$app"
ditto -c -k --keepParent "$app" "$out/$stem.zip"
cd "$out"
dmgRoot="$(mktemp -d)"
trap 'rm -rf "$dmgRoot"' EXIT
ditto "$app" "$dmgRoot/Relay.app"
if hdiutil create -ov -volname "Relay macOS Dev 1" -srcfolder "$dmgRoot" -format UDZO "$stem.dmg"; then
  shasum -a 256 "$stem.zip" "$stem.dmg" > SHA256SUMS.txt
else
  echo "DMG creation failed; preserving the tested application ZIP." >&2
  shasum -a 256 "$stem.zip" > SHA256SUMS.txt
fi
