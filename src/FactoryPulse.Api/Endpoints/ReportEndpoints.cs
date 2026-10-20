using System.Text;
using ClosedXML.Excel;
using FactoryPulse.Core.Services;
using FactoryPulse.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Api.Endpoints;

// Phase 4 DTOs
public sealed record OeeReportDto(string MachineCode, DateTime From, DateTime To,
    double PlannedSeconds, double RunSeconds, double FaultSeconds, double StoppedSeconds,
    double Availability, double Performance, double Quality, double Oee,
    int TotalCount, int RejectCount, int GoodCount, double IdealCycleTimeSeconds);

public sealed record ParetoItemDto(string Reason, string Source, double DurationMinutes, int EventCount, double Percentage);
public sealed record DowntimeDto(int Id, string MachineCode, string Reason, DateTime StartTime, DateTime? EndTime, bool IsActive);
public sealed record CreateDowntimeRequest(string MachineCode, string Reason, DateTime? StartTime);
public sealed record DailyReportDto(DateTime Date, int Produced, int Rejects, double QualityPercent,
    int Readings, int Alarms, int CriticalAlarms, double RunMinutes, double FaultMinutes,
    double AvgTemperature, double AvgPressure, double AvgSpeed);

public static class ReportEndpoints
{
    public static WebApplication MapReportEndpoints(this WebApplication app)
    {
        MapOee(app);
        MapDowntimes(app);
        MapDaily(app);
        return app;
    }

    // ---------- helpers ----------

    private sealed record Window(DateTime From, DateTime To);

    /// <summary>
    /// Resolve the analysis window. If from/to are not given, the window ends at
    /// the latest reading (demo data is rarely "today, right now").
    /// </summary>
    private static async Task<Window?> ResolveWindowAsync(
        FactoryPulseDbContext db, DateTime? from, DateTime? to, int windowMinutes)
    {
        var end = to ?? await db.SensorReadings.MaxAsync(r => (DateTime?)r.Timestamp);
        if (end is null)
        {
            return null;
        }

        var start = from ?? end.Value.AddMinutes(-Math.Clamp(windowMinutes, 1, 24 * 60));
        return new Window(start, end.Value);
    }

    private static async Task<List<SensorReadingEntity>> TagReadingsAsync(
        FactoryPulseDbContext db, string machineCode, string tagSuffix, Window window)
    {
        var tagName = $"{machineCode}.{tagSuffix}";
        return await db.SensorReadings.AsNoTracking()
            .Where(r => r.Tag!.TagName == tagName && r.Timestamp >= window.From && r.Timestamp <= window.To)
            .OrderBy(r => r.Timestamp)
            .ToListAsync();
    }

    /// <summary>
    /// Total produced in a window. The simulator (and a real counter after a PLC
    /// restart) resets its counter, so a naive last-minus-first undercounts badly
    /// across restarts. Sum only the positive increments; ignore reset drops.
    /// </summary>
    private static int Delta(IReadOnlyList<SensorReadingEntity> readings)
    {
        var total = 0d;
        for (var i = 1; i < readings.Count; i++)
        {
            var diff = readings[i].Value - readings[i - 1].Value;
            if (diff > 0)
            {
                total += diff;
            }
        }

        return (int)total;
    }

    // ---------- OEE ----------

    private static void MapOee(WebApplication app)
    {
        app.MapGet("/api/reports/oee", async (
            string? machineCode, DateTime? from, DateTime? to, int? windowMinutes,
            FactoryPulseDbContext db) =>
        {
            var code = string.IsNullOrWhiteSpace(machineCode) ? "LINE01" : machineCode;
            var window = await ResolveWindowAsync(db, from, to, windowMinutes ?? 60);
            if (window is null)
            {
                return Results.NotFound(new { error = "No readings yet. Is the Collector running?" });
            }

            var motor = await TagReadingsAsync(db, code, "MotorStatus", window);
            var bottles = await TagReadingsAsync(db, code, "BottleCount", window);
            var rejects = await TagReadingsAsync(db, code, "RejectCount", window);

            // Collector samples at ~1 Hz, so one reading ~= one second.
            var runSeconds = motor.Count(r => r.Value == 1);
            var faultSeconds = motor.Count(r => r.Value == 2);
            var stoppedSeconds = motor.Count(r => r.Value == 0);
            var plannedSeconds = Math.Max(motor.Count, 1);

            var product = await db.Products.OrderBy(p => p.Id).FirstOrDefaultAsync();
            var idealCycle = product?.IdealCycleTimeSeconds ?? 0.5;

            var totalCount = Delta(bottles);
            var rejectCount = Delta(rejects);

            var result = OeeCalculator.Calculate(new OeeInput(
                PlannedSeconds: plannedSeconds,
                RunSeconds: runSeconds,
                IdealCycleTimeSeconds: idealCycle,
                TotalCount: totalCount,
                RejectCount: rejectCount));

            return Results.Ok(new OeeReportDto(
                code, window.From, window.To,
                plannedSeconds, runSeconds, faultSeconds, stoppedSeconds,
                result.Availability, result.Performance, result.Quality, result.Oee,
                totalCount, rejectCount, result.GoodCount, idealCycle));
        });
    }

    // ---------- Downtimes + Pareto ----------

    private static void MapDowntimes(WebApplication app)
    {
        var group = app.MapGroup("/api/downtimes");

        group.MapGet("/", async (string? machineCode, int? limit, FactoryPulseDbContext db) =>
        {
            // DowntimeEntity has no Machine navigation; resolve codes via a lookup:
            var list = await db.Downtimes.OrderByDescending(d => d.StartTime)
                .Take(Math.Clamp(limit ?? 20, 1, 200)).ToListAsync();
            var machines = await db.Machines.ToDictionaryAsync(m => m.Id, m => m.Code);
            var filtered = string.IsNullOrWhiteSpace(machineCode)
                ? list
                : list.Where(d => machines.GetValueOrDefault(d.MachineId) == machineCode).ToList();
            return Results.Ok(filtered.Select(d => ToDto(d, machines.GetValueOrDefault(d.MachineId, ""))));
        });

        group.MapPost("/", async (CreateDowntimeRequest request, FactoryPulseDbContext db) =>
        {
            var machine = await db.Machines.FirstOrDefaultAsync(m => m.Code == request.MachineCode);
            if (machine is null)
            {
                return Results.BadRequest(new { error = "Unknown MachineCode." });
            }

            if (string.IsNullOrWhiteSpace(request.Reason))
            {
                return Results.BadRequest(new { error = "Reason is required." });
            }

            var downtime = new DowntimeEntity
            {
                MachineId = machine.Id,
                Reason = request.Reason.Trim(),
                StartTime = request.StartTime ?? DateTime.Now,
            };
            db.Downtimes.Add(downtime);
            await db.SaveChangesAsync();
            return Results.Created($"/api/downtimes/{downtime.Id}", ToDto(downtime, machine.Code));
        }).RequireAuthorization("OperatorOrAbove");

        group.MapPost("/{id:int}/end", async (int id, FactoryPulseDbContext db) =>
        {
            var downtime = await db.Downtimes.FirstOrDefaultAsync(d => d.Id == id);
            if (downtime is null)
            {
                return Results.NotFound();
            }

            downtime.EndTime ??= DateTime.Now;
            await db.SaveChangesAsync();
            var code = await db.Machines.Where(m => m.Id == downtime.MachineId)
                .Select(m => m.Code).FirstOrDefaultAsync() ?? "";
            return Results.Ok(ToDto(downtime, code));
        }).RequireAuthorization("OperatorOrAbove");

        // Pareto: which reasons eat the most time? Manual entries + auto-detected faults.
        app.MapGet("/api/reports/downtime-pareto", async (
            string? machineCode, DateTime? from, DateTime? to, int? windowMinutes,
            FactoryPulseDbContext db) =>
        {
            var code = string.IsNullOrWhiteSpace(machineCode) ? "LINE01" : machineCode;
            var window = await ResolveWindowAsync(db, from, to, windowMinutes ?? 240);
            if (window is null)
            {
                return Results.Ok(Array.Empty<ParetoItemDto>());
            }

            var items = new List<(string Reason, string Source, double Minutes, int Count)>();

            var machine = await db.Machines.FirstOrDefaultAsync(m => m.Code == code);
            if (machine is not null)
            {
                var manual = await db.Downtimes.AsNoTracking()
                    .Where(d => d.MachineId == machine.Id && d.StartTime <= window.To
                        && (d.EndTime == null || d.EndTime >= window.From))
                    .ToListAsync();

                foreach (var g in manual.GroupBy(d => d.Reason))
                {
                    var minutes = g.Sum(d =>
                    {
                        var s = d.StartTime < window.From ? window.From : d.StartTime;
                        var e = (d.EndTime ?? window.To) > window.To ? window.To : (d.EndTime ?? window.To);
                        return Math.Max(0, (e - s).TotalMinutes);
                    });
                    if (minutes > 0)
                    {
                        items.Add((g.Key, "Manuel", minutes, g.Count()));
                    }
                }
            }

            // Auto-detected: seconds where MotorStatus == Fault (~1 reading = 1 s).
            var motor = await TagReadingsAsync(db, code, "MotorStatus", window);
            var faultMinutes = motor.Count(r => r.Value == 2) / 60d;
            if (faultMinutes > 0)
            {
                items.Add(("Arıza (Otomatik Tespit)", "Otomatik", faultMinutes, 0));
            }

            var total = items.Sum(i => i.Minutes);
            var result = items
                .OrderByDescending(i => i.Minutes)
                .Select(i => new ParetoItemDto(i.Reason, i.Source, Math.Round(i.Minutes, 1), i.Count,
                    total <= 0 ? 0 : Math.Round(i.Minutes / total * 100, 1)))
                .ToList();
            return Results.Ok(result);
        });
    }

    // ---------- Daily report ----------

    private static void MapDaily(WebApplication app)
    {
        app.MapGet("/api/reports/daily", async (DateTime? date, FactoryPulseDbContext db) =>
        {
            var report = await BuildDailyAsync(db, date);
            return report is null
                ? Results.NotFound(new { error = "No readings yet." })
                : Results.Ok(report);
        });

        app.MapGet("/api/reports/daily/export.csv", async (DateTime? date, FactoryPulseDbContext db) =>
        {
            var report = await BuildDailyAsync(db, date);
            if (report is null)
            {
                return Results.NotFound(new { error = "No readings yet." });
            }

            // Invariant culture: a Turkish decimal comma would corrupt CSV columns.
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var csv = new StringBuilder()
                .AppendLine("Date,Produced,Rejects,QualityPercent,Readings,Alarms,CriticalAlarms,RunMinutes,FaultMinutes,AvgTemperature,AvgPressure,AvgSpeed")
                .AppendLine(string.Join(',',
                    report.Date.ToString("yyyy-MM-dd"),
                    report.Produced.ToString(inv), report.Rejects.ToString(inv),
                    report.QualityPercent.ToString(inv), report.Readings.ToString(inv),
                    report.Alarms.ToString(inv), report.CriticalAlarms.ToString(inv),
                    report.RunMinutes.ToString(inv), report.FaultMinutes.ToString(inv),
                    report.AvgTemperature.ToString(inv), report.AvgPressure.ToString(inv),
                    report.AvgSpeed.ToString(inv)))
                .ToString();

            return Results.File(Encoding.UTF8.GetBytes(csv), "text/csv", $"daily-report-{report.Date:yyyy-MM-dd}.csv");
        });

        // Excel workbook: summary sheet + that day's alarms (Phase 5).
        app.MapGet("/api/reports/daily/export.xlsx", async (DateTime? date, FactoryPulseDbContext db) =>
        {
            var report = await BuildDailyAsync(db, date);
            if (report is null)
            {
                return Results.NotFound(new { error = "No readings yet." });
            }

            var dayStart = report.Date;
            var alarms = await db.Alarms.AsNoTracking().Include(a => a.Tag)
                .Where(a => a.TriggeredAt >= dayStart && a.TriggeredAt < dayStart.AddDays(1))
                .OrderBy(a => a.TriggeredAt)
                .ToListAsync();

            using var workbook = new XLWorkbook();

            var summary = workbook.Worksheets.Add("Gunluk Ozet");
            summary.Cell(1, 1).Value = "FactoryPulse — Günlük Üretim Raporu";
            summary.Cell(1, 1).Style.Font.Bold = true;
            summary.Cell(1, 1).Style.Font.FontSize = 14;
            (string Label, object Value)[] rows =
            [
                ("Tarih", report.Date.ToString("dd.MM.yyyy")),
                ("Üretilen (şişe)", report.Produced),
                ("Fire", report.Rejects),
                ("Kalite %", report.QualityPercent),
                ("Çalışma (dk)", report.RunMinutes),
                ("Arıza (dk)", report.FaultMinutes),
                ("Alarm sayısı", report.Alarms),
                ("Kritik alarm", report.CriticalAlarms),
                ("Ort. Sıcaklık (°C)", report.AvgTemperature),
                ("Ort. Basınç (bar)", report.AvgPressure),
                ("Ort. Hız (adet/dk)", report.AvgSpeed),
                ("Toplam okuma", report.Readings),
            ];
            var row = 3;
            foreach (var (label, value) in rows)
            {
                summary.Cell(row, 1).Value = label;
                summary.Cell(row, 1).Style.Font.Bold = true;
                summary.Cell(row, 2).Value = value?.ToString();
                row++;
            }
            summary.Columns().AdjustToContents();

            var alarmSheet = workbook.Worksheets.Add("Alarmlar");
            string[] headers = ["Saat", "Tag", "Şiddet", "Değer", "Mesaj", "Çözüldü"];
            for (var c = 0; c < headers.Length; c++)
            {
                var cell = alarmSheet.Cell(1, c + 1);
                cell.Value = headers[c];
                cell.Style.Font.Bold = true;
            }

            var r = 2;
            foreach (var alarm in alarms)
            {
                alarmSheet.Cell(r, 1).Value = alarm.TriggeredAt.ToString("HH:mm:ss");
                alarmSheet.Cell(r, 2).Value = alarm.Tag?.TagName ?? "";
                alarmSheet.Cell(r, 3).Value = alarm.Severity;
                alarmSheet.Cell(r, 4).Value = alarm.Value;
                alarmSheet.Cell(r, 5).Value = alarm.Message;
                alarmSheet.Cell(r, 6).Value = alarm.ResolvedAt?.ToString("HH:mm:ss") ?? "Aktif";
                r++;
            }
            alarmSheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return Results.File(stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"daily-report-{report.Date:yyyy-MM-dd}.xlsx");
        });
    }

    private static async Task<DailyReportDto?> BuildDailyAsync(FactoryPulseDbContext db, DateTime? date)
    {
        var day = date?.Date ?? await db.SensorReadings.MaxAsync(r => (DateTime?)r.Timestamp);
        if (day is null)
        {
            return null;
        }

        var start = day.Value.Date;
        var window = new Window(start, start.AddDays(1).AddTicks(-1));

        var bottles = await TagReadingsAsync(db, "LINE01", "BottleCount", window);
        var rejects = await TagReadingsAsync(db, "LINE01", "RejectCount", window);
        var motor = await TagReadingsAsync(db, "LINE01", "MotorStatus", window);
        var temps = await TagReadingsAsync(db, "LINE01", "Temperature", window);
        var pressures = await TagReadingsAsync(db, "LINE01", "Pressure", window);
        var speeds = await TagReadingsAsync(db, "LINE01", "Speed", window);

        var produced = Delta(bottles);
        var rejectCount = Delta(rejects);

        var dayReadings = await db.SensorReadings.CountAsync(r => r.Timestamp >= window.From && r.Timestamp <= window.To);
        var alarms = await db.Alarms.CountAsync(a => a.TriggeredAt >= window.From && a.TriggeredAt <= window.To);
        var critical = await db.Alarms.CountAsync(a => a.TriggeredAt >= window.From && a.TriggeredAt <= window.To && a.Severity == "Critical");

        double Avg(List<SensorReadingEntity> xs) => xs.Count == 0 ? 0 : Math.Round(xs.Average(x => x.Value), 2);

        return new DailyReportDto(
            start, produced, rejectCount,
            produced <= 0 ? 100 : Math.Round((double)(produced - rejectCount) / produced * 100, 1),
            dayReadings, alarms, critical,
            Math.Round(motor.Count(r => r.Value == 1) / 60d, 1),
            Math.Round(motor.Count(r => r.Value == 2) / 60d, 1),
            Avg(temps), Avg(pressures), Avg(speeds));
    }

    private static DowntimeDto ToDto(DowntimeEntity d, string machineCode) =>
        new(d.Id, machineCode, d.Reason, d.StartTime, d.EndTime, d.EndTime is null);
}
