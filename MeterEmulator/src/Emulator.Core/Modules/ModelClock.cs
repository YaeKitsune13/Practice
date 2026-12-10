namespace Emulator.Core.Modules;

public class ModelClock
{
    private readonly Func<DateTime> realNow;
    private readonly object sync = new();
    private DateTime modelStart;
    private DateTime realStart;
    private double speed;

    public ModelClock(DateTime modelStart, double speed, Func<DateTime>? realNow = null)
    {
        ValidateSpeed(speed);
        this.realNow = realNow ?? (() => DateTime.UtcNow);
        this.modelStart = modelStart;
        this.realStart = this.realNow();
        this.speed = speed;
    }

    public DateTime Now()
    {
        lock (this.sync)
        {
            return this.modelStart + (this.realNow() - this.realStart) * this.speed;
        }
    }

    public double Speed
    {
        get
        {
            lock (this.sync)
            {
                return this.speed;
            }
        }
    }

    private static void ValidateSpeed(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(value), "Скорость должна быть числом не меньше нуля");
        }
    }

    public void SetSpeed(double newSpeed)
    {
        ValidateSpeed(newSpeed);
        lock (this.sync)
        {
            var real = this.realNow();
            this.modelStart += (real - this.realStart) * this.speed;
            this.realStart = real;
            this.speed = newSpeed;
        }
    }
}
