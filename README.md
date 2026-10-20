# FactoryPulse — Endüstriyel Üretim Takip ve MES Platformu

Bir dolum hattını simüle eden; makine verilerini toplayan, alarm üreten ve kaydeden mini bir **MES / üretim takip sistemi**. Gerçek PLC olmadan, gerçek fabrika mimarisiyle: veri kaynağı bir arayüzün (`ITagReader`) arkasında — bugün simülatör, yarın OPC UA ile Siemens PLC.

> Oskon tarzı endüstriyel yazılım projeleri için portföy projesi: PLC/SCADA mantığı + C#/.NET + SQL + alarm yönetimi.

## 🖥️ Masaüstü Uygulaması (önerilen kullanım)

Artık birincil arayüz **tarayıcı değil, masaüstü uygulaması** (Avalonia). Sunucu/tarayıcı gerekmez: uygulama açılınca içindeki simülatör otomatik çalışır, her saniye ölçüm üretir, alarmları kaydeder.

**Açmak için (en kolay):** Finder'da **`FactoryPulse.Desktop.command`** dosyasına çift tıklayın. İlk seferde uygulama derlenir (1–2 dk), sonra `publish/FactoryPulse.app` açılır. Sonraki açılışlar doğrudan `.app` dosyasından da olur.

Ekranlar, sade dille:

| Sayfa | Ne işe yarıyor? |
|---|---|
| **Genel Bakış** | Hat çalışıyor mu/durdu mu/arıza mı — büyük renkli durum + sıcaklık, basınç, hız, üretilen, fire, aktif alarm kartları ve sıcaklık grafiği. Saniyede bir yenilenir. |
| **Alarmlar** | Sınır aşılınca düşen uyarılar. Sorunu giderince **Onayla** düğmesine basın; kim/ne zaman onayladı kaydedilir. |
| **Raporlar** | Verimlilik puanı (OEE) ve bileşenleri, bugün üretilen/hatalı şişe sayıları. |
| **Ayarlar ve Bilgi** | Uygulama nasıl çalışıyor, hat nasıl durdurulup başlatılır, veriler hangi dosyada saklanıyor. |

Veriler, web sürümüyle ortak olan `data/factorypulse.db` (SQLite) dosyasına yazılır. Geliştiriciler için: `dotnet run --project src/FactoryPulse.Desktop`.

## Şu an ne çalışıyor? (Faz 0 + 1 + 2 + 3)

- ✅ Katmanlı çözüm: `Core` / `Simulator` / `Collector` / `Infrastructure` / `Api` / `Web`
- ✅ Dolum hattı simülatörü: sıcaklık, basınç, hız, titreşim, üretim/fire adedi, motor durumu
- ✅ 60 saniyelik tekrarlayan senaryo: normal → aşırı ısınma (alarm) → motor arızası → toparlanma
- ✅ Eşik bazlı alarm motoru (warning/critical, raise/clear takibi)
- ✅ İki kayıt hedefi: CSV (`--sink csv`) ve **SQL / EF Core** (`--sink db`)
- ✅ **ASP.NET Core Web API**: makineler, anlık değerler, okumalar, alarmlar (onay/çöz), ürünler, iş emirleri, özet istatistik
- ✅ Alarm yaşam döngüsü: `TriggeredAt → AcknowledgedAt/By → ResolvedAt`
- ✅ **SignalR canlı yayın**: API her saniye son değerleri + aktif alarmları hub'dan basar (`/hubs/factory`)
- ✅ **Blazor dashboard**: canlı durum hapı (RUNNING/WARNING/FAULT), KPI kartları, SVG trend grafiği (eşik çizgili), alarm paneli (onayla), iş emri paneli (başlat/bitir)
- ✅ **OEE raporu**: Kullanılabilirlik × Performans × Kalite (`Core/Services/OeeCalculator`), sayaç sıfırlamalarına dayanıklı üretim hesabı
- ✅ **Duruş takibi + Pareto**: manuel duruş girişi (başlat/bitir) + otomatik arıza tespiti, en çok zaman yiyen nedenler
- ✅ **Günlük üretim raporu** + CSV export (`/api/reports/daily/export.csv`)
- ✅ **Raporlar sayfası** (`/reports`): OEE göstergesi, bileşen barları, Pareto, duruş formu, günlük özet

## Çalıştırma (web sürümü — ikincil)

> Not: Web sürümü artık ikincil/referans amaçlı. Günlük kullanım için yukarıdaki masaüstü uygulamasını açın.

Gereksinim: .NET 10 SDK

```bash
# 1) Veriyi SQL'e yaz (SQLite yerelde, SQL Server bkz. aşağı)
dotnet run --project src/FactoryPulse.Collector -- --sink db --seconds 60

# 2) API'yi başlat (REST + SignalR hub)
dotnet run --project src/FactoryPulse.Api
#    http://localhost:5247  (veya ASPNETCORE_URLS ile belirlediğin port)
#    OpenAPI: /openapi/v1.json · Hub: /hubs/factory

# 3) Dashboard (ayrı terminal)
dotnet run --project src/FactoryPulse.Web
#    appsettings.json > ApiBaseUrl API adresiyle aynı olmalı (varsayılan http://127.0.0.1:5080)

# CSV modu (Faz 1 davranışı)
dotnet run --project src/FactoryPulse.Collector -- --seconds 30
```

Örnek API çağrıları:

```bash
curl http://127.0.0.1:5080/api/machines
curl http://127.0.0.1:5080/api/machines/LINE01/latest
curl http://127.0.0.1:5080/api/stats/overview
curl "http://127.0.0.1:5080/api/alarms?activeOnly=true"
curl -X POST http://127.0.0.1:5080/api/workorders \
  -H "Content-Type: application/json" \
  -d '{"productCode":"PRD-500ML","machineCode":"LINE01","targetQty":1000}'
curl -X POST http://127.0.0.1:5080/api/workorders/1/start
```

| Endpoint | Açıklama |
|---|---|
| `GET /api/machines`, `GET /api/machines/{code}` | Makine listesi / detay |
| `GET /api/machines/{code}/tags` | Makinenin tag'leri ve alarm limitleri |
| `GET /api/machines/{code}/latest` | Her tag'in son değeri (SCADA özet ekranı) |
| `GET /api/readings?tag=&limit=` | Geçmiş okumalar |
| `GET /api/alarms?activeOnly=&severity=` | Alarmlar |
| `POST /api/alarms/{id}/acknowledge` · `/resolve` | Alarm onayla / kapat |
| `GET/POST /api/products` | Ürünler |
| `GET/POST /api/workorders`, `/{id}/start|complete|cancel`, `PATCH /{id}/progress` | İş emirleri |
| `GET /api/stats/overview` | Sayaçlar + son değerler |

## Veritabanı

Varsayılan **SQLite** (`data/factorypulse.db`) — Mac/Windows/Linux'ta kurulum gerektirmez.
Gerçek kurulumda **SQL Server**: `src/FactoryPulse.Api/appsettings.json` içinde
`Database:Provider = "SqlServer"` yap ve connection string'i ver; Collector için:

```bash
dotnet run --project src/FactoryPulse.Collector -- --sink db \
  --provider SqlServer --connection "Server=...;Database=FactoryPulse;..."
```

Şema referansı: `database/schema.sql` · EF modeli: `src/FactoryPulse.Infrastructure/Data/`

## Mimari

Bkz. [docs/architecture.md](docs/architecture.md)

```
Simulator (ITagReader) ──► Collector ──► AlarmEvaluator
                                │
                                └──► IReadingSink ──► CsvReadingSink (Faz 1)
                                                      └► EfReadingSink  (Faz 2, EF Core)
                                                                │
API (ASP.NET Core) ◄── FactoryPulseDbContext (SQLite / SQL Server)
   │  LiveBroadcastService: DB'den 1 sn'de bir okur
   └──► SignalR Hub (/hubs/factory) ──► Blazor Dashboard (canlı KPI + trend + alarmlar)
```

## Yol Haritası

- ✅ **Faz 0–1:** İskelet, simülatör, Collector, alarm motoru, CSV
- ✅ **Faz 2:** EF Core veri katmanı, SQL sink, Web API
- ✅ **Faz 3:** Blazor dashboard + SignalR canlı ekran, trend grafikleri
- ✅ **Faz 4:** OEE hesaplama, duruş nedenleri + Pareto, günlük rapor (CSV)
- ✅ **Faz 5:** JWT + rol bazlı yetki (Operator/Engineer/Admin), Excel (xlsx) rapor, birim testler (xUnit, 16 test)

## Demo Kullanıcılar

| Kullanıcı | Şifre | Rol | Yapabildikleri |
|---|---|---|---|
| `admin` | `admin123` | Admin | Her şey + ürün tanımlama |
| `muhendis` | `muhendis123` | Engineer | İş emri başlat/tamamla, alarm onayı, duruş kaydı |
| `operator` | `operator123` | Operator | Alarm onayı, duruş başlat/bitir |

> ⚠️ **Üretime çıkmadan önce:** bu şifreleri değiştirin ve `appsettings.json` içindeki `Jwt:Key` değerini ortam değişkeninden (`Jwt__Key`) gizli/uzun bir anahtarla verin. Şifreler veritabanında PBKDF2-SHA256 (100k iterasyon, rastgele tuz) ile saklanır, düz metin tutulmaz.

## Çalıştırma

```bash
# 1) Veri üret (ayrı terminalde, ~60 sn senaryo)
dotnet src/FactoryPulse.Collector/bin/Debug/net10.0/FactoryPulse.Collector.dll --sink db --seconds 70

# 2) API — mutlaka proje dizininden (appsettings.json oradan okunur)
cd src/FactoryPulse.Api && ASPNETCORE_URLS=http://127.0.0.1:5080 dotnet bin/Debug/net10.0/FactoryPulse.Api.dll

# 3) Dashboard
cd src/FactoryPulse.Web && ASPNETCORE_URLS=http://127.0.0.1:5290 dotnet bin/Debug/net10.0/FactoryPulse.Web.dll
# Tarayıcı: http://127.0.0.1:5290  ·  Giriş: http://127.0.0.1:5290/login
```

Demo akışı için: [docs/demo.md](docs/demo.md)

## Teknolojiler

C# / .NET 10 · ASP.NET Core Minimal API · Blazor Server · SignalR · EF Core 10 (SQLite / SQL Server) · JWT (Microsoft.AspNetCore.Authentication.JwtBearer) · ClosedXML · xUnit · Katmanlı mimari · Arayüz tabanlı veri kaynağı soyutlaması (OPC UA'ya hazır)
