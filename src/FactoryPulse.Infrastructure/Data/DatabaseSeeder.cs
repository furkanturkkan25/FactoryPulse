using Microsoft.EntityFrameworkCore;

namespace FactoryPulse.Infrastructure.Data;

/// <summary>Creates tables (EnsureCreated) and seeds the filling line, its tags and a sample product.</summary>
public static class DatabaseSeeder
{
    public static async Task SeedAsync(FactoryPulseDbContext db, CancellationToken cancellationToken = default)
    {
        await db.Database.EnsureCreatedAsync(cancellationToken);

        if (!await db.Machines.AnyAsync(cancellationToken))
        {
            var machine = new MachineEntity { Code = "LINE01", Name = "Dolum Hattı 1", IsActive = true };
            machine.Tags.AddRange(
            [
                new TagEntity { TagName = "LINE01.Temperature", DisplayName = "Tank Sıcaklığı", Unit = "°C", WarningHigh = 80, CriticalHigh = 90 },
                new TagEntity { TagName = "LINE01.Pressure", DisplayName = "Hat Basıncı", Unit = "bar", WarningLow = 2.5, CriticalLow = 2.0, WarningHigh = 7.5, CriticalHigh = 8.0 },
                new TagEntity { TagName = "LINE01.Speed", DisplayName = "Hat Hızı", Unit = "adet/dk" },
                new TagEntity { TagName = "LINE01.BottleCount", DisplayName = "Üretilen Şişe", Unit = "adet" },
                new TagEntity { TagName = "LINE01.RejectCount", DisplayName = "Fire Şişe", Unit = "adet" },
                new TagEntity { TagName = "LINE01.MotorStatus", DisplayName = "Motor Durumu", Unit = "" },
                new TagEntity { TagName = "LINE01.Vibration", DisplayName = "Motor Titreşimi", Unit = "mm/s", WarningHigh = 7, CriticalHigh = 10 },
            ]);
            db.Machines.Add(machine);
        }

        if (!await db.Products.AnyAsync(cancellationToken))
        {
            db.Products.Add(new ProductEntity
            {
                Code = "PRD-500ML",
                Name = "500 ml Şişe",
                IdealCycleTimeSeconds = 0.5,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
