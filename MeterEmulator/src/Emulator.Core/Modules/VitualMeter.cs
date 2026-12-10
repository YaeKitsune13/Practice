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

    private readonly object sync = new();
    private DateTime lastTime;
    private DateTime nextSlot;
    private double totalEnergyKwh;
    private int savedProfileCount;
    private int savedEventCount;

    public string SerialNumber { get; }
    public string Model { get; }
    public int Port { get; }
    public ConsumerType ConsumerType { get; }
    public ulong Seed { get; }
    public MeterFaults Faults { get; } = new();

    public double TotalEnergyKwh { get { lock (this.sync) { return this.totalEnergyKwh; } } }
    public DateTime LastTime { get { lock (this.sync) { return this.lastTime; } } }

    public IReadOnlyList<LoadProfileEntry> LoadProfile { get { lock (this.sync) { return this.loadProfile.ToList(); } } }
    public IReadOnlyList<MeterEvent> Events { get { lock (this.sync) { return this.events.ToList(); } } }
    public TimeSpan SlotStep => this.slotStep;

    public DateTime DeviceTime
    {
        get
        {
            lock (this.sync)
            {
                return this.Faults.Has(FaultType.TimeShift)
                    ? this.lastTime + this.Faults.TimeOffset
                    : this.lastTime;
            }
        }
    }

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
        if (slotStep is { } step && step <= TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(slotStep), "Шаг профиля должен быть больше нуля");
        }

        this.SerialNumber = serialNumber;
        this.Model = model;
        this.Port = port;
        this.ConsumerType = consumerType;
        this.Seed = seed;
        this.totalEnergyKwh = initialEnergyKwh;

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
        lock (this.sync)
        {
            TickCore(now);
        }
    }

    public void LogEvent(DateTime time, string type)
    {
        lock (this.sync)
        {
            this.events.Add(new MeterEvent(time, type));
        }
    }

    public void SetFault(FaultType fault, bool enabled, DateTime time)
    {
        lock (this.sync)
        {
            TickCore(time);
            var at = time > this.lastTime ? time : this.lastTime;
            this.Faults.Set(fault, enabled);
            this.events.Add(new MeterEvent(at, enabled ? $"FaultOn:{fault}" : $"FaultOff:{fault}"));
        }
    }

    public void SyncTime(DateTime time)
    {
        lock (this.sync)
        {
            TickCore(time);
            var at = time > this.lastTime ? time : this.lastTime;
            var correction = this.Faults.Has(FaultType.TimeShift) ? this.Faults.TimeOffset : TimeSpan.Zero;

            this.Faults.Set(FaultType.TimeShift, false);                       // часы выровнены
            this.events.Add(new MeterEvent(at, $"TimeSync:{correction}"));     // в журнал: величина коррекции
        }
    }

    public (IReadOnlyList<LoadProfileEntry> Profile, IReadOnlyList<MeterEvent> Events) TakeUnsaved()
    {
        lock (this.sync)
        {
            var profile = this.loadProfile.Skip(this.savedProfileCount).ToList();
            var events = this.events.Skip(this.savedEventCount).ToList();
            this.savedProfileCount = this.loadProfile.Count;
            this.savedEventCount = this.events.Count;
            return (profile, events);
        }
    }

    public void RestoreFaults(FaultType active)
    {
        lock (this.sync)
        {
            foreach (FaultType f in Enum.GetValues<FaultType>())
            {
                if (f != FaultType.None)
                {
                    this.Faults.Set(f, (active & f) != 0);
                }
            }
        }
    }

    public IReadOnlyList<LoadProfileEntry> GetProfile(DateTime from, DateTime to)
    {
        lock (this.sync)
        {
            return this.loadProfile.Where(e => e.Time >= from && e.Time < to).ToList();
        }
    }

    private void TickCore(DateTime now)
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
                    this.totalEnergyKwh));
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

    private void IntegrateEnergy(DateTime from, DateTime to)
    {
        var cursor = from;
        while (cursor < to)
        {
            long minuteEndTicks = cursor.Ticks - cursor.Ticks % TimeSpan.TicksPerMinute + TimeSpan.TicksPerMinute;
            var minuteEnd = new DateTime(minuteEndTicks, cursor.Kind);
            var segmentEnd = minuteEnd < to ? minuteEnd : to;
            double sign = this.Faults.Has(FaultType.ReverseEnergy) ? -1.0 : 1.0;
            this.totalEnergyKwh += sign * this.generator.PowerAt(cursor) * (segmentEnd - cursor).TotalHours;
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
