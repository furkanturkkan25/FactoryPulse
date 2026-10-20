using FactoryPulse.Api.Dtos;
using FactoryPulse.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Api.Endpoints;

public static class ApiEndpoints
{
    public static WebApplication MapFactoryPulseEndpoints(this WebApplication app)
    {
        app.MapGet("/", () => Results.Ok(new
        {
            name = "FactoryPulse API",
            phase = 5,
            auth = "POST /api/auth/login (admin/admin123, muhendis/muhendis123, operator/operator123)",
            docs = "/openapi/v1.json",
            hub = "/hubs/factory (SignalR, 'LiveUpdate' every 1s)",
            endpoints = new[]
            {
                "GET /api/machines", "GET /api/machines/{code}/latest",
                "GET /api/readings", "GET /api/alarms", "POST /api/alarms/{id}/acknowledge",
                "GET /api/products", "GET /api/workorders", "POST /api/workorders",
                "GET /api/stats/overview",
                "GET /api/reports/oee", "GET /api/reports/downtime-pareto",
                "GET /api/reports/daily", "GET /api/reports/daily/export.csv",
                "GET/POST /api/downtimes", "POST /api/downtimes/{id}/end",
            },
        }));

        MapMachines(app);
        MapReadingsAndAlarms(app);
        MapProductsAndWorkOrders(app);
        MapStats(app);
        app.MapReportEndpoints();
        return app;
    }

    private static void MapMachines(WebApplication app)
    {
        var group = app.MapGroup("/api/machines");

        group.MapGet("/", async (FactoryPulseDbContext db) =>
        {
            var machines = await db.Machines
                .Select(m => new MachineDto(m.Id, m.Code, m.Name, m.IsActive, m.Tags.Count))
                .ToListAsync();
            return Results.Ok(machines);
        });

        group.MapGet("/{code}", async (string code, FactoryPulseDbContext db) =>
        {
            var machine = await db.Machines
                .Where(m => m.Code == code)
                .Select(m => new MachineDto(m.Id, m.Code, m.Name, m.IsActive, m.Tags.Count))
                .FirstOrDefaultAsync();
            return machine is null ? Results.NotFound() : Results.Ok(machine);
        });

        group.MapGet("/{code}/tags", async (string code, FactoryPulseDbContext db) =>
        {
            var tags = await db.Tags
                .Where(t => t.Machine!.Code == code)
                .Select(t => ToDto(t))
                .ToListAsync();
            return Results.Ok(tags);
        });

        // Latest value of every tag on the machine — what a SCADA overview screen needs.
        group.MapGet("/{code}/latest", async (string code, FactoryPulseDbContext db) =>
        {
            var tags = await db.Tags.Where(t => t.Machine!.Code == code).ToListAsync();
            var latest = new List<ReadingDto>();
            foreach (var tag in tags)
            {
                var reading = await db.SensorReadings
                    .Where(r => r.TagId == tag.Id)
                    .OrderByDescending(r => r.Timestamp)
                    .FirstOrDefaultAsync();
                if (reading is not null)
                {
                    latest.Add(new ReadingDto(tag.TagName, tag.DisplayName, tag.Unit, reading.Value, reading.Timestamp));
                }
            }

            return Results.Ok(latest);
        });
    }

    private static void MapReadingsAndAlarms(WebApplication app)
    {
        app.MapGet("/api/readings", async (string? tag, int? limit, FactoryPulseDbContext db) =>
        {
            var take = Math.Clamp(limit ?? 100, 1, 1000);
            var query = db.SensorReadings.Include(r => r.Tag).AsQueryable();
            if (!string.IsNullOrWhiteSpace(tag))
            {
                query = query.Where(r => r.Tag!.TagName == tag);
            }

            var readings = await query
                .OrderByDescending(r => r.Timestamp)
                .Take(take)
                .Select(r => new ReadingDto(r.Tag!.TagName, r.Tag.DisplayName, r.Tag.Unit, r.Value, r.Timestamp))
                .ToListAsync();
            return Results.Ok(readings);
        });

        var alarms = app.MapGroup("/api/alarms");

        alarms.MapGet("/", async (bool? activeOnly, string? severity, int? limit, FactoryPulseDbContext db) =>
        {
            var take = Math.Clamp(limit ?? 50, 1, 500);
            var query = db.Alarms.Include(a => a.Tag).AsQueryable();
            if (activeOnly == true)
            {
                query = query.Where(a => a.ResolvedAt == null);
            }

            if (!string.IsNullOrWhiteSpace(severity))
            {
                query = query.Where(a => a.Severity == severity);
            }

            var list = await query
                .OrderByDescending(a => a.TriggeredAt)
                .Take(take)
                .Select(a => ToDto(a))
                .ToListAsync();
            return Results.Ok(list);
        });

        alarms.MapPost("/{id:int}/acknowledge", async (int id, AcknowledgeRequest request, FactoryPulseDbContext db) =>
        {
            var alarm = await db.Alarms.Include(a => a.Tag).FirstOrDefaultAsync(a => a.Id == id);
            if (alarm is null)
            {
                return Results.NotFound();
            }

            alarm.AcknowledgedAt = DateTime.Now;
            alarm.AcknowledgedBy = string.IsNullOrWhiteSpace(request.By) ? "operator" : request.By;
            await db.SaveChangesAsync();
            return Results.Ok(ToDto(alarm));
        }).RequireAuthorization("OperatorOrAbove");

        alarms.MapPost("/{id:int}/resolve", async (int id, FactoryPulseDbContext db) =>
        {
            var alarm = await db.Alarms.Include(a => a.Tag).FirstOrDefaultAsync(a => a.Id == id);
            if (alarm is null)
            {
                return Results.NotFound();
            }

            alarm.ResolvedAt ??= DateTime.Now;
            await db.SaveChangesAsync();
            return Results.Ok(ToDto(alarm));
        }).RequireAuthorization("OperatorOrAbove");
    }

    private static void MapProductsAndWorkOrders(WebApplication app)
    {
        app.MapGet("/api/products", async (FactoryPulseDbContext db) =>
            Results.Ok(await db.Products
                .Select(p => new ProductDto(p.Id, p.Code, p.Name, p.IdealCycleTimeSeconds))
                .ToListAsync()));

        app.MapPost("/api/products", async (CreateProductRequest request, FactoryPulseDbContext db) =>
        {
            if (string.IsNullOrWhiteSpace(request.Code) || string.IsNullOrWhiteSpace(request.Name))
            {
                return Results.BadRequest(new { error = "Code and Name are required." });
            }

            var product = new ProductEntity
            {
                Code = request.Code.Trim(),
                Name = request.Name.Trim(),
                IdealCycleTimeSeconds = request.IdealCycleTimeSeconds,
            };
            db.Products.Add(product);
            await db.SaveChangesAsync();
            return Results.Created($"/api/products/{product.Id}",
                new ProductDto(product.Id, product.Code, product.Name, product.IdealCycleTimeSeconds));
        }).RequireAuthorization("AdminOnly");

        var orders = app.MapGroup("/api/workorders");

        orders.MapGet("/", async (string? status, string? machineCode, FactoryPulseDbContext db) =>
        {
            var query = db.WorkOrders.Include(w => w.Product).Include(w => w.Machine).AsQueryable();
            if (!string.IsNullOrWhiteSpace(status))
            {
                query = query.Where(w => w.Status == status);
            }

            if (!string.IsNullOrWhiteSpace(machineCode))
            {
                query = query.Where(w => w.Machine!.Code == machineCode);
            }

            var list = await query.OrderByDescending(w => w.CreatedAt)
                .Select(w => ToDto(w)).ToListAsync();
            return Results.Ok(list);
        });

        orders.MapGet("/{id:int}", async (int id, FactoryPulseDbContext db) =>
        {
            var order = await db.WorkOrders.Include(w => w.Product).Include(w => w.Machine)
                .FirstOrDefaultAsync(w => w.Id == id);
            return order is null ? Results.NotFound() : Results.Ok(ToDto(order));
        });

        orders.MapPost("/", async (CreateWorkOrderRequest request, FactoryPulseDbContext db) =>
        {
            var product = await db.Products.FirstOrDefaultAsync(p => p.Code == request.ProductCode);
            var machine = await db.Machines.FirstOrDefaultAsync(m => m.Code == request.MachineCode);
            if (product is null || machine is null)
            {
                return Results.BadRequest(new { error = "Unknown ProductCode or MachineCode." });
            }

            if (request.TargetQty <= 0)
            {
                return Results.BadRequest(new { error = "TargetQty must be positive." });
            }

            var order = new WorkOrderEntity
            {
                ProductId = product.Id,
                MachineId = machine.Id,
                TargetQty = request.TargetQty,
                Status = "Planned",
                CreatedAt = DateTime.Now,
            };
            db.WorkOrders.Add(order);
            await db.SaveChangesAsync();

            order.Product = product;
            order.Machine = machine;
            return Results.Created($"/api/workorders/{order.Id}", ToDto(order));
        }).RequireAuthorization("EngineerOrAdmin");

        orders.MapPost("/{id:int}/start", async (int id, FactoryPulseDbContext db) =>
            await TransitionAsync(id, db, "Planned", o =>
            {
                o.Status = "Running";
                o.StartTime = DateTime.Now;
            })).RequireAuthorization("EngineerOrAdmin");

        orders.MapPost("/{id:int}/complete", async (int id, FactoryPulseDbContext db) =>
            await TransitionAsync(id, db, "Running", o =>
            {
                o.Status = "Completed";
                o.EndTime = DateTime.Now;
            })).RequireAuthorization("EngineerOrAdmin");

        orders.MapPost("/{id:int}/cancel", async (int id, FactoryPulseDbContext db) =>
            await TransitionAsync(id, db, null, o =>
            {
                o.Status = "Cancelled";
                o.EndTime = DateTime.Now;
            })).RequireAuthorization("EngineerOrAdmin");

        orders.MapPatch("/{id:int}/progress", async (int id, UpdateProgressRequest request, FactoryPulseDbContext db) =>
        {
            var order = await db.WorkOrders.Include(w => w.Product).Include(w => w.Machine)
                .FirstOrDefaultAsync(w => w.Id == id);
            if (order is null)
            {
                return Results.NotFound();
            }

            order.ProducedQty = Math.Max(0, request.ProducedQty);
            order.RejectQty = Math.Max(0, request.RejectQty);
            await db.SaveChangesAsync();
            return Results.Ok(ToDto(order));
        }).RequireAuthorization("EngineerOrAdmin");
    }

    private static async Task<IResult> TransitionAsync(
        int id, FactoryPulseDbContext db, string? requiredStatus, Action<WorkOrderEntity> apply)
    {
        var order = await db.WorkOrders.Include(w => w.Product).Include(w => w.Machine)
            .FirstOrDefaultAsync(w => w.Id == id);
        if (order is null)
        {
            return Results.NotFound();
        }

        if (requiredStatus is not null && order.Status != requiredStatus)
        {
            return Results.BadRequest(new { error = $"Work order must be {requiredStatus}, current: {order.Status}" });
        }

        if (order.Status is "Completed" or "Cancelled")
        {
            return Results.BadRequest(new { error = $"Work order already {order.Status}." });
        }

        apply(order);
        await db.SaveChangesAsync();
        return Results.Ok(ToDto(order));
    }

    private static void MapStats(WebApplication app)
    {
        app.MapGet("/api/stats/overview", async (FactoryPulseDbContext db) =>
        {
            var totalReadings = await db.SensorReadings.CountAsync();
            var totalAlarms = await db.Alarms.CountAsync();
            var activeAlarms = await db.Alarms.CountAsync(a => a.ResolvedAt == null);
            var criticalActive = await db.Alarms.CountAsync(a => a.ResolvedAt == null && a.Severity == "Critical");

            async Task<double?> Latest(string tagName) =>
                await db.SensorReadings.Where(r => r.Tag!.TagName == tagName)
                    .OrderByDescending(r => r.Timestamp).Select(r => (double?)r.Value).FirstOrDefaultAsync();

            return Results.Ok(new
            {
                machines = await db.Machines.CountAsync(),
                totalReadings,
                totalAlarms,
                activeAlarms,
                criticalActive,
                runningWorkOrders = await db.WorkOrders.CountAsync(w => w.Status == "Running"),
                latest = new
                {
                    temperature = await Latest("LINE01.Temperature"),
                    pressure = await Latest("LINE01.Pressure"),
                    speed = await Latest("LINE01.Speed"),
                    bottleCount = await Latest("LINE01.BottleCount"),
                    rejectCount = await Latest("LINE01.RejectCount"),
                },
            });
        });
    }

    private static TagDto ToDto(TagEntity t) =>
        new(t.Id, t.TagName, t.DisplayName, t.Unit, t.WarningLow, t.CriticalLow, t.WarningHigh, t.CriticalHigh);

    private static AlarmDto ToDto(AlarmEntity a) =>
        new(a.Id, a.Tag?.TagName ?? "", a.Severity, a.Message, a.Value,
            a.TriggeredAt, a.ResolvedAt, a.AcknowledgedAt, a.AcknowledgedBy, a.IsActive);

    private static WorkOrderDto ToDto(WorkOrderEntity w) =>
        new(w.Id, w.Product?.Code ?? "", w.Product?.Name ?? "", w.Machine?.Code ?? "",
            w.TargetQty, w.ProducedQty, w.RejectQty, w.Status, w.StartTime, w.EndTime, w.CreatedAt);
}
