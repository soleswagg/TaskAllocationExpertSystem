using System.Text.Json;
using TaskAllocationExpertSystem.Application;

namespace TaskAllocationExpertSystem.Infrastructure.Prolog;

public class PrologResultParser
{
    public InferenceResult Parse(string json) =>
        JsonSerializer.Deserialize<InferenceResult>(json,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true })
        ?? throw new InvalidOperationException("Prolog вернул пустой результат.");
}
