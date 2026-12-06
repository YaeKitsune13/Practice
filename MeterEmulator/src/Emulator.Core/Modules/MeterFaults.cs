namespace Emulator.Core.Modules;

[Flags]
public enum FaultType
{
    None = 0,
    NoResponse = 1,
    Delay = 2,
    Error = 4,
    ProfileGap = 8,
    TimeShift = 16,
    ReverseEnergy = 32
}

public class MeterFaults
{
    public FaultType Active { get; private set; } = FaultType.None;
    public TimeSpan ResponseDelay { get; set; } = TimeSpan.FromSeconds(2);
    public TimeSpan TimeOffset { get; set; } = TimeSpan.FromHours(1);

    public bool Has(FaultType fault) => (Active & fault) != 0;

    public void Set(FaultType fault, bool enabled) =>
        Active = enabled ? Active | fault : Active & ~fault;
}
