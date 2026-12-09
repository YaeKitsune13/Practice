using Emulator.Api.Data;
using Emulator.Api.Services;
using Emulator.Core.Modules;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<EmulatorDb>(o => o.UseSqlite("Data Source=emulator.db"));

builder.Services.AddSingleton(sp =>
{
    using var scope = sp.CreateScope();
    return ClockStore.Load(scope.ServiceProvider.GetRequiredService<EmulatorDb>());
});

builder.Services.AddSingleton(sp =>
{
    var registry = new MeterRegistry();
    using var scope = sp.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<EmulatorDb>();
    foreach (var e in db.Meters.ToList())
    {
        registry.Add(e.Id, MeterRegistry.FromEntity(e));
    }
    return registry;
});

builder.Services.AddHostedService<SimulationService>();

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<EmulatorDb>().Database.EnsureCreated();
}

static MeterDto ToDto(int id, VirtualMeter m) => new(
    id, m.SerialNumber, m.Model, m.ConsumerType.ToString(), m.TotalEnergyKwh, m.LastTime,
    m.Faults.Active == FaultType.None ? Array.Empty<string>() : m.Faults.Active.ToString().Split(", "));

app.MapGet("/meters", (MeterRegistry registry) =>
    registry.Snapshot().Select(kv => ToDto(kv.Key, kv.Value)));

app.MapPost("/meters", (CreateMeterRequest req, EmulatorDb db, MeterRegistry registry, ModelClock clock) =>
{
    if (string.IsNullOrWhiteSpace(req.SerialNumber))
    {
        return Results.BadRequest("Не указан серийный номер");
    }
    if (!Enum.TryParse<ConsumerType>(req.ConsumerType, ignoreCase: true, out var type))
    {
        return Results.BadRequest("Тип потребителя: Office или Factory");
    }
    if (db.Meters.Any(m => m.SerialNumber == req.SerialNumber))
    {
        return Results.Conflict("Счётчик с таким серийным номером уже есть");
    }

    var now = clock.Now();
    var entity = new MeterEntity
    {
        SerialNumber = req.SerialNumber,
        Model = string.IsNullOrWhiteSpace(req.Model) ? "Emulator" : req.Model,
        Port = req.Port ?? 0,
        ConsumerType = (int)type,
        Seed = req.Seed ?? Random.Shared.NextInt64(),
        StartTime = now,
        LastTime = now
    };

    db.Meters.Add(entity);
    db.SaveChanges();

    var meter = MeterRegistry.FromEntity(entity);
    registry.Add(entity.Id, meter);

    return Results.Created($"/meters/{entity.Id}", ToDto(entity.Id, meter));
});

app.MapGet("/clock", (ModelClock clock) => new ClockDto(clock.Now(), clock.Speed));

app.MapPut("/clock", (SetSpeedRequest req, ModelClock clock) =>
{
    if (double.IsNaN(req.Speed) || double.IsInfinity(req.Speed) || req.Speed < 0)
    {
        return Results.BadRequest("Скорость должна быть числом не меньше нуля");
    }

    clock.SetSpeed(req.Speed);
    return Results.Ok(new ClockDto(clock.Now(), clock.Speed));
});

app.Run();

public record CreateMeterRequest(string SerialNumber, string? Model, string ConsumerType, long? Seed, int? Port);
public record MeterDto(int Id, string SerialNumber, string Model, string ConsumerType, double TotalEnergyKwh, DateTime LastTime, string[] Faults);
public record SetSpeedRequest(double Speed);
public record ClockDto(DateTime Time, double Speed);
