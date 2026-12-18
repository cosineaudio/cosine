namespace Cosine.Core.Interfaces;

public interface IListeningInsightsService
{
    Task<ListeningInsights> GetAsync(Guid userId, InsightsQuery query, CancellationToken ct = default);
}
