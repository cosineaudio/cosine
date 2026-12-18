using Cosine.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace Cosine.Api.WebApi.Controllers;

[Route("api/me/insights")]
public sealed class ListeningInsightsController(IListeningInsightsService insights) : WebApiController
{
    [HttpGet]
    public async Task<ActionResult<ListeningInsights>> Get(
        [FromQuery] string? range,
        [FromQuery] int? year,
        [FromQuery] int? month,
        [FromQuery] int? tzOffsetMinutes,
        CancellationToken ct)
    {
        var offsetMinutes = Math.Clamp(tzOffsetMinutes ?? 0, -840, 840);
        var offset = TimeSpan.FromMinutes(offsetMinutes);
        var now = DateTimeOffset.UtcNow.ToOffset(offset);
        var y = year ?? now.Year;
        var m = month ?? now.Month;

        var parsedRange = (range ?? "month").ToLowerInvariant() switch
        {
            "month" => InsightsRange.Month,
            "year" => InsightsRange.Year,
            "all" => InsightsRange.All,
            _ => (InsightsRange?)null,
        };
        if (parsedRange is null)
            return BadRequestProblem("Choose a valid range: month, year or all");

        if (parsedRange == InsightsRange.Month)
        {
            if (y < 1970 || y > now.Year || m is < 1 or > 12 || (y == now.Year && m > now.Month))
                return BadRequestProblem("Choose a valid month up to the current month");
        }
        else if (parsedRange == InsightsRange.Year)
        {
            if (y < 1970 || y > now.Year)
                return BadRequestProblem("Choose a valid year up to the current year");
            m = 1;
        }

        return Ok(await insights.GetAsync(
            CurrentUserId, new InsightsQuery(parsedRange.Value, y, m, offsetMinutes), ct));
    }
}
