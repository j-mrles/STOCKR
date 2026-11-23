using Stockr.Application.Recommendations.Dtos;

namespace Stockr.Application.Recommendations.Abstractions;

public interface ISignalServiceClient
{
    Task<SignalResponse> ComputeSignalsAsync(IReadOnlyList<string> symbols, CancellationToken ct = default);
}
