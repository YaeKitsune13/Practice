using Emulator.Api.Data;
using Emulator.Core.Modules;

namespace Emulator.Api.Services;

/// Хранит работающие в памяти счётчики по их номеру в базе данных
public class MeterRegistry
{
    private readonly object sync = new();
    private readonly Dictionary<int, VirtualMeter> meters = new();

    public void Add(int id, VirtualMeter meter)
    {
        lock (this.sync)
        {
            this.meters[id] = meter;
        }
    }

    public bool Remove(int id)
    {
        lock (this.sync)
        {
            return this.meters.Remove(id);
        }
    }

    public VirtualMeter? Find(int id)
    {
        lock (this.sync)
        {
            return this.meters.GetValueOrDefault(id);
        }
    }

    public IReadOnlyList<KeyValuePair<int, VirtualMeter>> Snapshot()
    {
        lock (this.sync)
        {
            return this.meters.ToList();
        }
    }

    public static VirtualMeter FromEntity(MeterEntity e)
    {
        var step = TimeSpan.FromMinutes(e.ProfilePeriodMinutes > 0 ? e.ProfilePeriodMinutes : 30);
        var meter = new VirtualMeter(
            e.SerialNumber,
            e.Model,
            e.Port,
            (ConsumerType)e.ConsumerType,
            unchecked((ulong)e.Seed),
            e.LastTime,
            e.TotalEnergyKwh,
            step);

        meter.RestoreFaults((FaultType)e.ActiveFaults);
        return meter;
    }
}
