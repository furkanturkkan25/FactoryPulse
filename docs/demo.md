# FactoryPulse — 2 Dakikalık Demo Akışı

> Amaç: Oskon staj görüşmesinde projeyi canlı anlatmak. Her adımda "ne gösteriyorum + hangi endüstri karşılığı" birlikte.

## Hazırlık (demo öncesi, 2 dk)

```bash
cd ~/FactoryPulse
dotnet src/FactoryPulse.Collector/bin/Debug/net10.0/FactoryPulse.Collector.dll --sink db --seconds 180 &
cd src/FactoryPulse.Api   && ASPNETCORE_URLS=http://127.0.0.1:5080 dotnet bin/Debug/net10.0/FactoryPulse.Api.dll &
cd ../FactoryPulse.Web    && ASPNETCORE_URLS=http://127.0.0.1:5290 dotnet bin/Debug/net10.0/FactoryPulse.Web.dll &
```

Tarayıcıda `http://127.0.0.1:5290` açık olsun.

## Senaryo

1. **Dashboard canlı ekran** — "Bu bir dolum hattının SCADA benzeri izleme ekranı.
   Değerler SignalR ile saniyede bir, sayfa yenilemeden güncelleniyor. Kaynak şu an
   bir simülatör; `ITagReader` arayüzü arkasında olduğu için gerçek hatta
   OPC UA ile Siemens S7‑1500'e birebir aynı kodla bağlanır."
2. **Alarm paneli** — Sıcaklık 80 °C'yi aşınca Warning, 90 °C'de Critical alarm üretildiğini,
   alarmın kim tarafından onaylandığının (`acknowledgedBy`) kaydedildiğini göster.
   "Bu, SCADA alarm yönetiminin ve denetim izinin (audit trail) temel mantığı."
3. **Raporlar / OEE** — `/reports` sayfasında OEE'nin A×P×Q bileşenlerini anlat:
   "Kullanılabilirlik, performans, kalite çarpımı. Window'u büyüttükçe otomatik tespit
   edilen arıza süresi ve manuel duruş nedenleri Pareto'da birleşiyor; kayıpların
   nereden geldiğini gösteriyor. Excel/CSV ile yönetime rapor çıkıyor."
4. **Rol bazlı yetki** — `/login` ile `operator/operator123` giriş yap, ürün ekleme
   işleminin 403 vereceğini, admin ile aynı işlemin geçeceğini API seviyesinde söyle.
   "Gerçek MES projelerinde (örn. Opcenter) rol bazlı yetkilendirme ve kim ne yaptı
   kaydı zorunludur; burada JWT + politika (policy) tabanlı kurdum."
5. **Mimari cümlesi ile kapat** — "Katmanlar: Core'da saf iş kuralları (OEE hesabı,
   alarm değerlendirici — ikisi de birim testli), Infrastructure'da EF Core
   (SQLite ↔ SQL Server tek satırla değişiyor), API'de Minimal API + SignalR,
   sunumda Blazor. Aynı yapı TIA Portal'dan OPC UA okuyan bir Collector ile
   gerçek PLC'ye taşınabilir."

## Muhtemel sorulara hazır cevaplar

- **"Gerçek PLC'ye nasıl bağlanırsın?"** — `ITagReader`'ın OPC UA implementasyonu
  yazılır (örn. `OPCFoundation.NetStandard.Opc.Ua` istemcisi, subscription ile
  node değişimi dinlenir). Collector ve sonrası hiç değişmez.
- **"Veriyi neden EF Core?"** — Tip güvenli sorgu + provider soyutlaması; üretimde
  SQL Server'a geçiş connection string + provider bayrağı işi. Şema `database/schema.sql`
  içinde ayrıca T‑SQL olarak da duruyor.
- **"OEE formülü doğru mu?"** — Evet: Availability = çalışma/planlanan,
  Performance = gerçekleşen ÷ (çalışma ÷ ideal çevrim), Quality = sağlam/toplam.
  `OeeCalculator` Core'da saf fonksiyon, 6 birim testi var.
- **"Güvenlik?"** — Şifreler PBKDF2‑SHA256 (100k iterasyon + tuz), JWT 8 saatlik,
  yazma endpoint'leri rol politikalarıyla korunuyor; okuma anonim (demo kolaylığı —
  üretimde o da kapatılır).

## Bilinen sınırlar (dürüst ol)

- Token tarayıcı belleğinde (scoped), sayfa yenilenince gider — üretimde cookie/refresh token.
- SQLite tek dosya; gerçek tesiste SQL Server/PostgreSQL ve EF migration'ları kullanılır.
- Alarm motoru eşik tabanlı; gerçekte hysteresis (ölü bant) ve on/off delay eklenir.
