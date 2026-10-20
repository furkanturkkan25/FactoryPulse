#!/bin/zsh
# FactoryPulse Masaüstü — çift tıkla başlat.
# İlk seferde uygulamayı derleyip paketler (1-2 dk), sonra FactoryPulse.app'i açar.
cd "$(dirname "$0")"

APP="publish/FactoryPulse.app"
EXE="$APP/Contents/MacOS/FactoryPulse.Desktop"

if [ ! -x "$EXE" ]; then
  echo "İlk kurulum: uygulama derleniyor, lütfen bekleyin (1-2 dakika)..."
  dotnet publish src/FactoryPulse.Desktop -c Release -r osx-arm64 --self-contained true -o publish/desktop --disable-build-servers || exit 1
  mkdir -p "$APP/Contents/MacOS"
  cp -R publish/desktop/. "$APP/Contents/MacOS/"
  chmod +x "$EXE"
  cat > "$APP/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key><string>FactoryPulse</string>
    <key>CFBundleDisplayName</key><string>FactoryPulse</string>
    <key>CFBundleIdentifier</key><string>com.factorypulse.desktop</string>
    <key>CFBundleVersion</key><string>1.0</string>
    <key>CFBundleShortVersionString</key><string>1.0</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleExecutable</key><string>FactoryPulse.Desktop</string>
    <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST
  echo "Kurulum tamam."
fi

echo "FactoryPulse açılıyor..."
open "$APP"
sleep 2
