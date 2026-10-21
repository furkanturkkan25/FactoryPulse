#!/bin/zsh
# FactoryPulse Masaüstü — çift tıkla başlat.
# İlk seferde uygulamayı derleyip paketler (1-2 dk), sonra FactoryPulse.app'i açar.
cd "$(dirname "$0")"

APP="publish/FactoryPulse.app"
EXE="$APP/Contents/MacOS/FactoryPulse.Desktop"

if [ ! -x "$EXE" ]; then
  echo "İlk kurulum: uygulama derleniyor, lütfen bekleyin (1-2 dakika)..."
  dotnet publish src/FactoryPulse.Desktop -c Release -r osx-arm64 --self-contained true -o publish/desktop --disable-build-servers || exit 1
  mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
  cp -R publish/desktop/. "$APP/Contents/MacOS/"
  cp src/FactoryPulse.Desktop/Assets/FactoryPulse.icns "$APP/Contents/Resources/"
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
    <key>CFBundleIconFile</key><string>FactoryPulse.icns</string>
    <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST
  echo "Kurulum tamam."
fi

# İkonu her açılışta güncelle (eski kurulumlara da ikon gelsin)
mkdir -p "$APP/Contents/Resources"
cp src/FactoryPulse.Desktop/Assets/FactoryPulse.icns "$APP/Contents/Resources/" 2>/dev/null
/usr/libexec/PlistBuddy -c "Set :CFBundleIconFile FactoryPulse.icns" "$APP/Contents/Info.plist" 2>/dev/null \
  || /usr/libexec/PlistBuddy -c "Add :CFBundleIconFile string FactoryPulse.icns" "$APP/Contents/Info.plist" 2>/dev/null
touch "$APP"

echo "FactoryPulse açılıyor..."
open "$APP"
sleep 2
