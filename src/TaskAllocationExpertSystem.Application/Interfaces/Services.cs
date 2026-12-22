using TaskAllocationExpertSystem.Domain;

namespace TaskAllocationExpertSystem.Application;

public interface IDataService
{
    Task<Snapshot> LoadAsync(CancellationToken ct = default);
    Task SaveAsync<T>(T entity, CancellationToken ct = default) where T : class;
    Task DeleteAsync<T>(T entity, CancellationToken ct = default) where T : class;
    Task InitializeAsync(bool seed, CancellationToken ct = default);
    Task AcceptAsync(PlanningPreview preview, CancellationToken ct = default);
}

public interface IPrologInferenceService
{
    Task<InferenceResult> InferAsync(Snapshot data, int planId, CancellationToken ct = default);
}

public interface IPlanningService
{
    Task<PlanningPreview> CalculateAsync(int planId, CancellationToken ct = default);
    Task AcceptAsync(PlanningPreview preview, CancellationToken ct = default);
}

public interface IExplanationService
{
    string Explain(IEnumerable<string> reasons);
}

public interface IProblemAnalysisService
{
    List<Problem> Analyze(Snapshot snapshot);
}
