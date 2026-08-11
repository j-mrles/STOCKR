using Stockr.Application.Agent.Dtos;

namespace Stockr.Application.Agent.Abstractions;

public interface ITradingAgentService
{
    Task<AgentResponse> ChatAsync(string message, CancellationToken cancellationToken = default);
    Task<List<TradeSuggestion>> GetSuggestionsAsync(CancellationToken cancellationToken = default);
}
