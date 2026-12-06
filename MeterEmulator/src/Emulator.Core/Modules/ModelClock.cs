namespace Emulator.Core.Modules;

public class ModelClock
{
    private DateTime modelStart;
    private DateTime realStart;
    private double speed;

    public ModelClock(DateTime modelStart, double speed)
    {
        this.modelStart = modelStart;
        this.realStart = DateTime.UtcNow;
        this.speed = speed;
    }

    public DateTime Now() =>
        this.modelStart + (DateTime.UtcNow - this.realStart) * this.speed;

    public void SetSpeed(double speed)
    {
        this.modelStart = Now();
        this.realStart = DateTime.UtcNow;
        this.speed = speed;
    }
}
