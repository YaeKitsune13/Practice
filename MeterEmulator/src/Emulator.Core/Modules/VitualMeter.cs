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

        // Пока следующий слот профиля меньше или равен текущему модельному времени —
        // докручиваем энергию до границы слота и фиксируем запись в профиле
        while (this.nextSlot <= now)
        {
            IntegrateEnergy(this.lastTime, this.nextSlot);

            double slotPower = this.generator.PowerAt(this.nextSlot);
            this.loadProfile.Add(new LoadProfileEntry(
                this.nextSlot,
                slotPower,
                this.TotalEnergyKwh
            ));

            this.lastTime = this.nextSlot;
            this.nextSlot += this.slotStep;
        }

        // Досчитываем остаток энергии от последнего слота до текущего момента now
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

    private void IntegrateEnergy(DateTime from, DateTime to)
    {
        double hours = (to - from).TotalHours;
        if (hours <= 0)
        {
            return;
        }

        // Берём мощность в середине интервала (метод средних прямоугольников)
        DateTime mid = from + TimeSpan.FromTicks((to - from).Ticks / 2);
        double avgPowerKw = this.generator.PowerAt(mid);

        this.TotalEnergyKwh += avgPowerKw * hours;
    }

    private static DateTime AlignNextSlot(DateTime time, TimeSpan step)
    {
        long remainder = time.Ticks % step.Ticks;
        return remainder == 0
            ? time + step
            : new DateTime(time.Ticks - remainder + step.Ticks, time.Kind);
    }
}
