namespace Stockr.Application.Agent.Dtos;

public record AgentResponse(string Message, TradeProposal? TradeProposal);

public record TradeProposal(
    string Symbol,
    string Side,
    double Quantity,
    double EstimatedCost
);

public record TradeSuggestion(
    string Symbol,
    string Action,
    string Reasoning,
    double EstimatedAmount
);

public record ChatRequest(string Message);

public record TradeExecutionRequest(
    string Symbol,
    string Side,
    double Quantity,
    string Type,
    double? LimitPrice
);
