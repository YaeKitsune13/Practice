namespace Emulator.Core.Modules;

public enum ConsumerType
{
    Office,
    Factory
}

public record LoadProfileEntry(
    DateTime Time,
    double PowerKw,
    double TotalEnergyKwh
);

public record MeterEvent(
    DateTime Time,
    string Type
);

public class VirtualMeter
{
    private readonly PowerGenerator generator;
    private readonly TimeSpan slotStep;
    private readonly List<LoadProfileEntry> loadProfile = new();
    private readonly List<MeterEvent> events = new();

    private DateTime lastTime;
    private DateTime nextSlot;

    public string SerialNumber { get; }
    public string Model { get; }
    public int Port { get; }
    public ConsumerType ConsumerType { get; }
    public ulong Seed { get; }
    public double TotalEnergyKwh { get; private set; }
    public MeterFaults Faults { get; } = new();

    public IReadOnlyList<LoadProfileEntry> LoadProfile => this.loadProfile;
    public IReadOnlyList<MeterEvent> Events => this.events;

    public VirtualMeter(
        string serialNumber,
        string model,
        int port,
        ConsumerType consumerType,
        ulong seed,
        DateTime startTime,
        double initialEnergyKwh = 0.0,
        TimeSpan? slotStep = null)
    {
        this.SerialNumber = serialNumber;
        this.Model = model;
        this.Port = port;
        this.ConsumerType = consumerType;
        this.Seed = seed;
        this.TotalEnergyKwh = initialEnergyKwh;

        var profile = consumerType == ConsumerType.Factory
            ? Modules.LoadProfile.Factory
            : Modules.LoadProfile.Office;

        this.generator = new PowerGenerator(seed, profile);
        this.slotStep = slotStep ?? TimeSpan.FromMinutes(30);

        this.lastTime = startTime;
        this.nextSlot = AlignNextSlot(startTime, this.slotStep);

        this.events.Add(new MeterEvent(startTime, "PowerOn"));
    }

    public void Tick(DateTime now)
    {
        if (now <= this.lastTime)
        {
            return;
        }

        while (this.nextSlot <= now)
        {
            IntegrateEnergy(this.lastTime, this.nextSlot);

            if (!this.Faults.Has(FaultType.ProfileGap))
            {
                var recordTime = this.Faults.Has(FaultType.TimeShift)
                    ? this.nextSlot + this.Faults.TimeOffset
                    : this.nextSlot;

                this.loadProfile.Add(new LoadProfileEntry(
                    recordTime,
                    this.generator.PowerAt(this.nextSlot),
                    this.TotalEnergyKwh));
            }

            this.lastTime = this.nextSlot;
            this.nextSlot += this.slotStep;
        }

        if (now > this.lastTime)
        {
            IntegrateEnergy(this.lastTime, now);
            this.lastTime = now;
        }
    }

    public void LogEvent(DateTime time, string type)
    {
        this.events.Add(new MeterEvent(time, type));
    }

    public void SetFault(FaultType fault, bool enabled, DateTime time)
    {
        Tick(time);                              // сначала дойти до момента переключения
        this.Faults.Set(fault, enabled);
        LogEvent(time, enabled ? $"FaultOn:{fault}" : $"FaultOff:{fault}");
    }

    public IReadOnlyList<LoadProfileEntry> GetProfile(DateTime from, DateTime to) =>
        this.loadProfile.Where(e => e.Time >= from && e.Time < to).ToList();

    private void IntegrateEnergy(DateTime from, DateTime to)
    {
        var cursor = from;
        while (cursor < to)
        {
            long minuteEndTicks = cursor.Ticks - cursor.Ticks % TimeSpan.TicksPerMinute + TimeSpan.TicksPerMinute;
            var minuteEnd = new DateTime(minuteEndTicks, cursor.Kind);
            var segmentEnd = minuteEnd < to ? minuteEnd : to;
            double sign = this.Faults.Has(FaultType.ReverseEnergy) ? -1.0 : 1.0;
            this.TotalEnergyKwh += sign * this.generator.PowerAt(cursor) * (segmentEnd - cursor).TotalHours;
            cursor = segmentEnd;
        }
    }

    private static DateTime AlignNextSlot(DateTime time, TimeSpan step)
    {
        long remainder = time.Ticks % step.Ticks;
        return remainder == 0
            ? time + step
            : new DateTime(time.Ticks - remainder + step.Ticks, time.Kind);
    }
}
