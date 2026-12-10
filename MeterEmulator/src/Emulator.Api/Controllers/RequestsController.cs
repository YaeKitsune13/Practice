using Emulator.Api.Data;
using Emulator.Api.Models;
using Microsoft.AspNetCore.Mvc;

namespace Emulator.Api.Controllers;

[ApiController]
[Route("requests")]
public class RequestsController : ControllerBase
{
    private readonly EmulatorDb db;

    public RequestsController(EmulatorDb db)
    {
        this.db = db;
    }

    [HttpGet]
    public IEnumerable<RequestLogDto> List(int? limit)
    {
        var take = Math.Clamp(limit ?? 100, 1, 1000);
        return this.db.RequestLog
            .OrderByDescending(r => r.Id)
            .Take(take)
            .Select(r => new RequestLogDto(
                r.Id, r.Time, r.Method, r.Path, r.StatusCode, r.DurationMs, r.ClientAddress))
            .ToList();
    }
}
