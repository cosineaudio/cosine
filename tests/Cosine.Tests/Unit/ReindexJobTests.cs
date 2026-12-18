using Cosine.Api.Controllers;
using Cosine.Infrastructure.Jobs;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Quartz;

namespace Cosine.Tests.Unit;

/// <summary>
/// #43: <c>POST /api/admin/reindex</c> awaited the whole rebuild inside the request, so a large
/// library outlived the proxy timeout (and the aborted request's cancellation token then killed
/// the rebuild). It queues a job instead.
/// </summary>
public class ReindexJobTests
{
    // A standalone RAM-backed scheduler that is never started, so TriggerAsync's scheduling is
    // observable without the job actually running.
    private static async Task<IScheduler> CreateSchedulerAsync()
    {
        var factory = QuartzSchedulerBuilder.Create(q => q
            .ConfigureScheduler(o => o.InstanceName = $"test-{Guid.NewGuid():N}")
            .UseDefaultThreadPool(1)
            .UseInMemoryStore())
            .Build();
        return await factory.GetScheduler();
    }

    private static AdminController CreateController()
        => new(null!, null!, null!, null!, null!, null!, NullLogger<AdminController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() },
        };

    [Fact]
    public async Task Reindex_QueuesTheJobAndReturnsImmediately()
    {
        var scheduler = await CreateSchedulerAsync();
        var controller = CreateController();

        var result = await controller.RebuildSearchIndex(new StubSchedulerFactory(scheduler), default);

        Assert.IsType<AcceptedResult>(result);
        Assert.True(await scheduler.Exists(new JobKey(ReindexJob.JobKey, ReindexJob.JobGroup)));
    }

    [Fact]
    public async Task Reindex_QueuedTwice_LeavesOneJob()
    {
        var scheduler = await CreateSchedulerAsync();
        var factory = new StubSchedulerFactory(scheduler);

        await CreateController().RebuildSearchIndex(factory, default);
        await CreateController().RebuildSearchIndex(factory, default);

        // Two impatient clicks used to mean two concurrent full rebuilds racing on the same rows.
        var jobs = await scheduler.QueryJobs(new JobQuery(), default);
        Assert.Single(jobs.Items);
    }

    private sealed class StubSchedulerFactory(IScheduler scheduler) : ISchedulerFactory
    {
        public ValueTask<List<IScheduler>> GetAllSchedulers(CancellationToken ct = default)
            => ValueTask.FromResult(new List<IScheduler> { scheduler });

        public ValueTask<IScheduler> GetScheduler(CancellationToken ct = default)
            => ValueTask.FromResult(scheduler);

        public ValueTask<IScheduler?> LookupScheduler(string schedName, CancellationToken ct = default)
            => ValueTask.FromResult<IScheduler?>(scheduler);
    }
}
