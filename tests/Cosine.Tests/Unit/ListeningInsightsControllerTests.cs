using System.Security.Claims;
using Cosine.Api.WebApi.Controllers;
using Cosine.Core.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Cosine.Tests.Unit;

public class ListeningInsightsControllerTests
{
    [Fact]
    public async Task Get_UsesAuthenticatedUserAndDefaultsToCurrentUtcMonth()
    {
        var service = new RecordingInsights();
        var userId = Guid.NewGuid();
        var controller = Authenticated(service, userId);

        var before = DateTimeOffset.UtcNow;
        var result = await controller.Get(null, null, null, null, default);
        var after = DateTimeOffset.UtcNow;

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(userId, service.UserId);
        Assert.Equal(InsightsRange.Month, service.Query!.Range);
        Assert.True(
            (service.Query.Year == before.Year && service.Query.Month == before.Month)
            || (service.Query.Year == after.Year && service.Query.Month == after.Month));
        Assert.Equal(0, service.Query.UtcOffsetMinutes);
    }

    [Fact]
    public async Task Get_PassesRangeYearMonthAndClampedTimezone()
    {
        var service = new RecordingInsights();
        var controller = Authenticated(service, Guid.NewGuid());

        await controller.Get("year", 2025, 4, 1200, default);

        Assert.Equal(InsightsRange.Year, service.Query!.Range);
        Assert.Equal(2025, service.Query.Year);
        Assert.Equal(1, service.Query.Month);
        Assert.Equal(840, service.Query.UtcOffsetMinutes);
    }

    [Fact]
    public async Task Get_AllRangeDoesNotValidateMonth()
    {
        var service = new RecordingInsights();
        var controller = Authenticated(service, Guid.NewGuid());

        var result = await controller.Get("all", 1900, 99, null, default);

        Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(InsightsRange.All, service.Query!.Range);
    }

    [Theory]
    [InlineData("week", null, null)]
    [InlineData("month", 1969, 1)]
    [InlineData("month", 2020, 0)]
    [InlineData("month", 2020, 13)]
    [InlineData("year", 1969, null)]
    [InlineData("year", 9999, null)]
    public async Task Get_RejectsInvalidRangeWithoutCallingService(string range, int? year, int? month)
    {
        var service = new RecordingInsights();
        var result = await new ListeningInsightsController(service).Get(range, year, month, null, default);
        Assert.IsType<BadRequestObjectResult>(result.Result);
        Assert.Null(service.Query);
    }

    private static ListeningInsightsController Authenticated(RecordingInsights service, Guid userId)
        => new(service)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        [new Claim(ClaimTypes.NameIdentifier, userId.ToString())], "test")),
                },
            },
        };

    private sealed class RecordingInsights : IListeningInsightsService
    {
        public Guid UserId;
        public InsightsQuery? Query;

        public Task<ListeningInsights> GetAsync(Guid userId, InsightsQuery query, CancellationToken ct = default)
        {
            UserId = userId;
            Query = query;
            return Task.FromResult(Empty());
        }

        private static ListeningInsights Empty()
        {
            var day = new InsightsDay("2026-01-01", 0, 0);
            var summary = new InsightsSummary(
                0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, null, null, null, null, 0, 0);
            return new ListeningInsights(
                0,
                "January 2026",
                false,
                summary,
                new InsightsHistorySpan(null, 0),
                new InsightsActivity([day], [], [], [], [], [], [], []),
                new InsightsTop([], [], []),
                new InsightsGenres([], [], [], 0, 0, 0),
                new InsightsExploration(0, 0, 0, 0, 0, [], [], [], [], []),
                new InsightsAudio(false, 0, 0, 0, null, null, null, [], [], [], [], [], []),
                new InsightsSources([]),
                new InsightsRecords(null, null, null, null, null, null, null, null, null, null));
        }
    }
}
