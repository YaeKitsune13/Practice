using Emulator.Core.Modules;

namespace Emulator.Api.Models;

public record CreateMeterRequest(string SerialNumber, string? Model, string ConsumerType, long? Seed, int? Port);

public record SetFaultRequest(string Fault, bool Enabled);

public record SetSpeedRequest(double Speed);

public record MeterDto(
    int Id, string SerialNumber, string Model, string ConsumerType,
    double TotalEnergyKwh, DateTime LastTime, string[] Faults)
{
    public static MeterDto From(int id, VirtualMeter m) => new(
        id, m.SerialNumber, m.Model, m.ConsumerType.ToString(), m.TotalEnergyKwh, m.LastTime,
        m.Faults.Active == FaultType.None ? Array.Empty<string>() : m.Faults.Active.ToString().Split(", "));
}

public record ReadingsDto(DateTime Time, double TotalEnergyKwh);

public record ProfileEntryDto(DateTime Time, double PowerKw, double TotalEnergyKwh);

public record EventDto(DateTime Time, string Type);

public record ClockDto(DateTime Time, double Speed);
