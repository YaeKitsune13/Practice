using Emulator.Api.Models;
using Emulator.Core.Modules;
using Microsoft.AspNetCore.Mvc;

namespace Emulator.Api.Controllers;

[ApiController]
[Route("clock")]
public class ClockController : ControllerBase
{
    private readonly ModelClock clock;

    public ClockController(ModelClock clock)
    {
        this.clock = clock;
    }

    [HttpGet]
    public ClockDto Get() => new(this.clock.Now(), this.clock.Speed);

    [HttpPut]
    public IActionResult SetSpeed(SetSpeedRequest request)
    {
        if (double.IsNaN(request.Speed) || double.IsInfinity(request.Speed) || request.Speed < 0)
        {
            return BadRequest("Скорость должна быть числом не меньше нуля");
        }

        this.clock.SetSpeed(request.Speed);
        return Ok(new ClockDto(this.clock.Now(), this.clock.Speed));
    }
}
