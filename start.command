#!/bin/zsh
# FactoryPulse tek tikla baslatici — Finder'da cift tikla.
# API + Web + Collector'i baslatir, tarayicida dashboard'i acar.
cd "$(dirname "$0")"
ROOT="$PWD"

echo "FactoryPulse baslatiliyor..."

# Eski surecleri temizle
pkill -f "FactoryPulse.Api.dll" 2>/dev/null
pkill -f "FactoryPulse.Web.dll" 2>/dev/null
pkill -f "FactoryPulse.Collector.dll" 2>/dev/null
sleep 1

# API (proje dizininden! appsettings.json oradan okunur)
(cd src/FactoryPulse.Api && ASPNETCORE_URLS=http://127.0.0.1:5080 nohup dotnet "$ROOT/src/FactoryPulse.Api/bin/Debug/net10.0/FactoryPulse.Api.dll" > /tmp/fp-api.log 2>&1 &)

# Web
(cd src/FactoryPulse.Web && ASPNETCORE_URLS=http://127.0.0.1:5290 nohup dotnet "$ROOT/src/FactoryPulse.Web/bin/Debug/net10.0/FactoryPulse.Web.dll" > /tmp/fp-web.log 2>&1 &)

# Veri uretici (collector zaten calisiyorsa ikinci kopyayi baslatma)
if ! pgrep -f "FactoryPulse.Collector.dll" > /dev/null; then
  nohup dotnet "$ROOT/src/FactoryPulse.Collector/bin/Debug/net10.0/FactoryPulse.Collector.dll" --sink db > /tmp/fp-collector.log 2>&1 &
fi

echo "Sunucular ayaga kalkiyor (ilk acilis ~20 sn surebilir)..."
for i in {1..30}; do
  if curl -s -o /dev/null http://127.0.0.1:5290/ && curl -s -o /dev/null http://127.0.0.1:5080/; then
    break
  fi
  sleep 2
done

open "http://127.0.0.1:5290"
echo ""
echo "Hazir! Dashboard: http://127.0.0.1:5290  (Giris: admin / admin123)"
echo "Durdurmak icin: pkill -f FactoryPulse"
echo "Bu pencereyi kapatabilirsin; sunucular arka planda calismaya devam eder."
sleep 3
