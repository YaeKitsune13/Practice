using Emulator.Core.Modules;

namespace Emulator.Api.Models;

public record CreateMeterRequest(
    string SerialNumber,
    string? Model,
    string ConsumerType,
    long? Seed,
    int? Port,
    int? ProfilePeriodMinutes);

public record UpdateMeterRequest(
    string SerialNumber,
    string? Model,
    string ConsumerType,
    long? Seed,
    int? Port,
    int? ProfilePeriodMinutes);

public record SetFaultRequest(string Fault, bool Enabled);

public record SetSpeedRequest(double Speed);

public record MeterDto(
    int Id,
    string SerialNumber,
    string Model,
    int Port,
    string ConsumerType,
    long Seed,
    int ProfilePeriodMinutes,
    double TotalEnergyKwh,
    DateTime LastTime,
    string[] Faults)
{
    public static MeterDto From(int id, VirtualMeter m) => new(
        id,
        m.SerialNumber,
        m.Model,
        m.Port,
        m.ConsumerType.ToString(),
        unchecked((long)m.Seed),
        (int)m.SlotStep.TotalMinutes,
        m.TotalEnergyKwh,
        m.LastTime,
        m.Faults.Active == FaultType.None ? Array.Empty<string>() : m.Faults.Active.ToString().Split(", "));
}

public record ReadingsDto(DateTime Time, double TotalEnergyKwh);

public record ProfileEntryDto(DateTime Time, double PowerKw, double TotalEnergyKwh);

public record EventDto(DateTime Time, string Type);

public record ClockDto(DateTime Time, double Speed);

public record RequestLogDto(
    int Id,
    DateTime Time,
    string Method,
    string Path,
    int StatusCode,
    int DurationMs,
    string ClientAddress);
