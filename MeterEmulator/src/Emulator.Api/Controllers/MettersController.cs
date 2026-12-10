using Emulator.Api.Data;
using Emulator.Api.Models;
using Emulator.Api.Services;
using Emulator.Core.Modules;
using Microsoft.AspNetCore.Mvc;

namespace Emulator.Api.Controllers;

[ApiController]
[Route("meters")]
public class MetersController : ControllerBase
{
    private readonly MeterRegistry registry;
    private readonly ModelClock clock;
    private readonly EmulatorDb db;

    public MetersController(MeterRegistry registry, ModelClock clock, EmulatorDb db)
    {
        this.registry = registry;
        this.clock = clock;
        this.db = db;
    }

    // ---- управление счётчиками (работает всегда, даже если прибор «молчит») ----

    [HttpGet]
    public IEnumerable<MeterDto> List() =>
        this.registry.Snapshot().Select(kv => MeterDto.From(kv.Key, kv.Value));

    [HttpGet("{id:int}")]
    public IActionResult Get(int id) =>
        this.registry.Find(id) is { } meter ? Ok(MeterDto.From(id, meter)) : NotFound();

    [HttpPost]
    public IActionResult Create(CreateMeterRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.SerialNumber))
        {
            return BadRequest("Не указан серийный номер");
        }
        if (!Enum.TryParse<ConsumerType>(request.ConsumerType, ignoreCase: true, out var type))
        {
            return BadRequest("Тип потребителя: Office или Factory");
        }
        if (this.db.Meters.Any(m => m.SerialNumber == request.SerialNumber))
        {
            return Conflict("Счётчик с таким серийным номером уже есть");
        }
        var period = request.ProfilePeriodMinutes ?? 30;
        if (period <= 0 || period > 1440)
        {
            return BadRequest("Период записи профиля должен быть от 1 до 1440 минут");
        }

        var now = this.clock.Now();
        var entity = new MeterEntity
        {
            SerialNumber = request.SerialNumber,
            Model = string.IsNullOrWhiteSpace(request.Model) ? "Emulator" : request.Model,
            Port = request.Port ?? 0,
            ConsumerType = (int)type,
            Seed = request.Seed ?? Random.Shared.NextInt64(),
            ProfilePeriodMinutes = period,
            StartTime = now,
            LastTime = now
        };

        this.db.Meters.Add(entity);
        this.db.SaveChanges();

        var meter = MeterRegistry.FromEntity(entity);
        this.registry.Add(entity.Id, meter);

        return Created($"/meters/{entity.Id}", MeterDto.From(entity.Id, meter));
    }

    [HttpDelete("{id:int}")]
    public IActionResult Delete(int id)
    {
        var row = this.db.Meters.Find(id);
        if (row is null)
        {
            return NotFound();
        }

        this.registry.Remove(id);
        this.db.Meters.Remove(row);
        this.db.SaveChanges();
        return NoContent();
    }

    [HttpPut("{id:int}/faults")]
    public IActionResult SetFault(int id, SetFaultRequest request)
    {
        var meter = this.registry.Find(id);
        if (meter is null)
        {
            return NotFound();
        }
        if (!Enum.TryParse<FaultType>(request.Fault, ignoreCase: true, out var fault)
            || fault == FaultType.None
            || !Enum.IsDefined(fault))
        {
            return BadRequest("Неисправность: NoResponse, Delay, Error, ProfileGap, TimeShift или ReverseEnergy");
        }

        meter.SetFault(fault, request.Enabled, this.clock.Now());
        return Ok(MeterDto.From(id, meter));
    }

    [HttpPost("{id:int}/time-sync")]
    public IActionResult SyncTime(int id)
    {
        var meter = this.registry.Find(id);
        if (meter is null)
        {
            return NotFound();
        }

        meter.SyncTime(this.clock.Now());
        return Ok(MeterDto.From(id, meter));
    }

    // ---- данные прибора (на них действуют неисправности «нет ответа», «задержка», «ошибка») ----

    [HttpGet("{id:int}/readings")]
    public async Task<IActionResult> Readings(int id, CancellationToken ct)
    {
        var meter = this.registry.Find(id);
        if (meter is null)
        {
            return NotFound();
        }

        return await ApplyResponseFaults(meter, ct)
            ?? Ok(new ReadingsDto(meter.DeviceTime, meter.TotalEnergyKwh));
    }

    [HttpGet("{id:int}/profile")]
    public async Task<IActionResult> Profile(
            int id,
            DateTime? from,
            DateTime? to,
            int? limit,
            int? bucketMinutes,
            CancellationToken ct)
    {
        var meter = this.registry.Find(id);
        if (meter is null)
        {
            return NotFound();
        }

        var end = to ?? meter.LastTime.AddTicks(1);
        var begin = from ?? end.AddDays(-1);
        if (begin >= end)
        {
            return BadRequest("Начало интервала должно быть раньше конца");
        }
        if (bucketMinutes is <= 0)
        {
            return BadRequest("Интервал агрегации должен быть больше нуля");
        }

        var fault = await ApplyResponseFaults(meter, ct);
        if (fault is not null)
        {
            return fault;
        }

        if (bucketMinutes is { } step && step > 0)
        {
            var stepTicks = TimeSpan.FromMinutes(step).Ticks;
            var raw = this.db.ProfileRecords
                .Where(r => r.MeterId == id && r.Time >= begin && r.Time < end)
                .OrderBy(r => r.Time)
                .Select(r => new { r.Time, r.PowerKw, r.TotalEnergyKwh })
                .ToList();

            var takeBuckets = Math.Clamp(limit ?? 2000, 1, 10000);
            var grouped = raw
                .GroupBy(r => r.Time.Ticks / stepTicks)
                .Take(takeBuckets)
                .Select(g => new ProfileEntryDto(
                    new DateTime(g.Key * stepTicks, DateTimeKind.Unspecified),
                    g.Average(x => x.PowerKw),
                    g.Last().TotalEnergyKwh))
                .ToList();

            return Ok(grouped);
        }

        var take = Math.Clamp(limit ?? 1000, 1, 10000);
        var rows = this.db.ProfileRecords
            .Where(r => r.MeterId == id && r.Time >= begin && r.Time < end)
            .OrderBy(r => r.Time)
            .Take(take)
            .Select(r => new ProfileEntryDto(r.Time, r.PowerKw, r.TotalEnergyKwh))
            .ToList();

        return Ok(rows);
    }

    [HttpGet("{id:int}/events")]
    public async Task<IActionResult> Events(int id, DateTime? from, DateTime? to, int? limit, CancellationToken ct)
    {
        var meter = this.registry.Find(id);
        if (meter is null)
        {
            return NotFound();
        }

        var begin = from ?? DateTime.MinValue;
        var end = to ?? DateTime.MaxValue;
        if (begin >= end)
        {
            return BadRequest("Начало интервала должно быть раньше конца");
        }

        var fault = await ApplyResponseFaults(meter, ct);
        if (fault is not null)
        {
            return fault;
        }

        var take = Math.Clamp(limit ?? 1000, 1, 10000);
        var rows = this.db.Events
            .Where(e => e.MeterId == id && e.Time >= begin && e.Time < end)
            .OrderBy(e => e.Time)
            .ThenBy(e => e.Id)
            .Take(take)
            .Select(e => new EventDto(e.Time, e.Type))
            .ToList();

        return Ok(rows);
    }

    private async Task<IActionResult?> ApplyResponseFaults(VirtualMeter meter, CancellationToken ct)
    {
        // «нет ответа»: прибор молчит, клиент получает таймаут шлюза
        if (meter.Faults.Has(FaultType.NoResponse))
        {
            return StatusCode(StatusCodes.Status504GatewayTimeout);
        }

        if (meter.Faults.Has(FaultType.Delay))
        {
            await Task.Delay(meter.Faults.ResponseDelay, ct);
        }

        if (meter.Faults.Has(FaultType.Error))
        {
            return Problem("Прибор вернул ошибку", statusCode: StatusCodes.Status500InternalServerError);
        }

        return null;
    }
    [HttpPut("{id:int}")]
    public IActionResult Update(int id, UpdateMeterRequest request)
    {
        var row = this.db.Meters.Find(id);
        if (row is null)
        {
            return NotFound();
        }
        if (string.IsNullOrWhiteSpace(request.SerialNumber))
        {
            return BadRequest("Не указан серийный номер");
        }
        if (!Enum.TryParse<ConsumerType>(request.ConsumerType, ignoreCase: true, out var type))
        {
            return BadRequest("Тип потребителя: Office или Factory");
        }

        var period = request.ProfilePeriodMinutes ?? row.ProfilePeriodMinutes;
        if (period <= 0 || period > 1440)
        {
            return BadRequest("Период записи профиля должен быть от 1 до 1440 минут");
        }
        if (this.db.Meters.Any(m => m.SerialNumber == request.SerialNumber && m.Id != id))
        {
            return Conflict("Счётчик с таким серийным номером уже есть");
        }

        // Сохраняем актуальное состояние из памяти перед пересозданием объекта
        if (this.registry.Find(id) is { } current)
        {
            row.LastTime = current.LastTime;
            row.TotalEnergyKwh = current.TotalEnergyKwh;
            row.ActiveFaults = (int)current.Faults.Active;
        }

        row.SerialNumber = request.SerialNumber;
        row.Model = string.IsNullOrWhiteSpace(request.Model) ? "Emulator" : request.Model;
        row.Port = request.Port ?? row.Port;
        row.ConsumerType = (int)type;
        row.Seed = request.Seed ?? row.Seed;
        row.ProfilePeriodMinutes = period;

        this.db.SaveChanges();

        var updated = MeterRegistry.FromEntity(row);
        this.registry.Add(id, updated);

        return Ok(MeterDto.From(id, updated));
    }
}
