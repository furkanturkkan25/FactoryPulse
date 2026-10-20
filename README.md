# FactoryPulse — Endüstriyel Üretim Takip ve MES Platformu

Bir dolum hattını simüle eden; makine verilerini toplayan, alarm üreten ve kaydeden mini bir **MES / üretim takip sistemi**. Gerçek PLC olmadan, gerçek fabrika mimarisiyle: veri kaynağı bir arayüzün (`ITagReader`) arkasında — bugün simülatör, yarın OPC UA ile Siemens PLC.

> Oskon tarzı endüstriyel yazılım projeleri için portföy projesi: PLC/SCADA mantığı + C#/.NET + SQL + alarm yönetimi.

## Şu an ne çalışıyor? (Faz 0 + Faz 1)

- ✅ Katmanlı çözüm: `Core` / `Simulator` / `Collector`
- ✅ Dolum hattı simülatörü: sıcaklık, basınç, hız, titreşim, üretim/fire adedi, motor durumu
- ✅ 60 saniyelik tekrarlayan senaryo: normal → aşırı ısınma (alarm) → motor arızası → toparlanma
- ✅ Eşik bazlı alarm motoru (warning/critical, raise/clear takibi)
- ✅ CSV'ye kayıt: `data/readings.csv`, `data/alarms.csv`
- ✅ SQL Server şeması hazır (`database/schema.sql`) — Faz 2'de bağlanacak

## Çalıştırma

Gereksinim: .NET 10 SDK

```bash
# Sürekli çalıştır (Ctrl+C ile durdur)
dotnet run --project src/FactoryPulse.Collector

# 30 saniyelik demo
dotnet run --project src/FactoryPulse.Collector -- --seconds 30

# Sadece simülatörü izle
dotnet run --project src/FactoryPulse.Simulator
```

Örnek çıktı:

```
[14:02:11] RUNNING | Temp  68.4 °C | Basınç 5.21 bar | Hız 119/dk | Titreşim 3.5 mm/s | Şişe    42 (fire 0)
  ALARM [Critical] Tank Sıcaklığı kritik yüksek: 91.2 °C (limit 90.0)
  OK    Tank Sıcaklığı normale döndü
```

## Mimari

Bkz. [docs/architecture.md](docs/architecture.md)

```
Simulator (ITagReader) ──► Collector ──► AlarmEvaluator
                                │
                                └──► IReadingSink ──► CSV (Faz 1) / SQL Server (Faz 2)
```

## Yol Haritası

- **Faz 2:** SQL Server sink + ASP.NET Core Web API (makineler, alarmlar, iş emirleri)
- **Faz 3:** Blazor dashboard + SignalR canlı ekran, trend grafikleri
- **Faz 4:** OEE hesaplama, duruş nedenleri, raporlama
- **Faz 5:** JWT + rol bazlı yetki, Excel rapor

## Teknolojiler

C# / .NET 10 · Katmanlı mimari · Arayüz tabanlı veri kaynağı soyutlaması (OPC UA'ya hazır) · SQL Server (şema hazır) · (Yolda: ASP.NET Core, Blazor, SignalR, EF Core)
