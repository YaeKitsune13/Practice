using Emulator.Api.Data;
using Emulator.Core.Modules;

namespace Emulator.Api.Services;

public class SimulationService : BackgroundService
{
    private static readonly TimeSpan Period = TimeSpan.FromMilliseconds(300);
    private const int SaveClockEveryCycles = 17;

    private readonly IServiceScopeFactory scopes;
    private readonly MeterRegistry registry;
    private readonly ModelClock clock;
    private readonly ILogger<SimulationService> log;

    public SimulationService(
        IServiceScopeFactory scopes,
        MeterRegistry registry,
        ModelClock clock,
        ILogger<SimulationService> log)
    {
        this.scopes = scopes;
        this.registry = registry;
        this.clock = clock;
        this.log = log;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Period);
        int cycle = 0;

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                cycle++;
                RunCycleSafely(saveClock: cycle % SaveClockEveryCycles == 0);
            }
        }
        catch (OperationCanceledException)
        {
            // штатная остановка
        }
        finally
        {
            RunCycleSafely(saveClock: true);   // последнее сохранение состояния
        }
    }

    private void RunCycleSafely(bool saveClock)
    {
        try
        {
            RunCycle(saveClock);
        }
        catch (Exception ex)
        {
            this.log.LogError(ex, "Ошибка цикла симуляции");
        }
    }

    private void RunCycle(bool saveClock)
    {
        var now = this.clock.Now();

        using var scope = this.scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<EmulatorDb>();

        foreach (var (id, meter) in this.registry.Snapshot())
        {
            meter.Tick(now);
            var (profile, events) = meter.TakeUnsaved();

            var row = db.Meters.Find(id);
            if (row is null)
            {
                continue;
            }

            row.LastTime = meter.LastTime;
            row.TotalEnergyKwh = meter.TotalEnergyKwh;
            row.ActiveFaults = (int)meter.Faults.Active;

            db.ProfileRecords.AddRange(profile.Select(p => new ProfileRecordEntity
            {
                MeterId = id,
                Time = p.Time,
                PowerKw = p.PowerKw,
                TotalEnergyKwh = p.TotalEnergyKwh
            }));
            db.Events.AddRange(events.Select(e => new EventEntity
            {
                MeterId = id,
                Time = e.Time,
                Type = e.Type
            }));
        }

        if (saveClock)
        {
            ClockStore.Save(db, this.clock);
        }

        db.SaveChanges();
    }
}
