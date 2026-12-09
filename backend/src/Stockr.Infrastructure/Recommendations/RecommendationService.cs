using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.SemanticKernel;
using Stockr.Infrastructure.Ai;
using Stockr.Application.Orders.Abstractions;
using Stockr.Application.Recommendations.Abstractions;
using Stockr.Application.Recommendations.Dtos;
using Stockr.Application.Watchlist.Abstractions;
using Stockr.Domain.Trading;
using Stockr.Infrastructure.Data;

namespace Stockr.Infrastructure.Recommendations;

public class RecommendationService : IRecommendationService
{
    private readonly ISignalServiceClient _signalClient;
    private readonly IRecommendationRepository _repository;
    private readonly IWatchlistRepository _watchlistRepository;
    private readonly ILogger<RecommendationService> _logger;
    private readonly string _apiKey;
    private readonly IPythonOrderService _orderService;
    private readonly IOrderAttemptRepository _orderAttemptRepository;
    private readonly StockrDbContext _dbContext;

    private const string SystemPrompt = """
        You are a financial signal analyst. Given technical indicator data for a stock,
        return ONLY a valid JSON object — no markdown, no explanation, no code fences.

        Required JSON structure:
        {
          "action": "Buy" | "Hold" | "Sell",
          "strength": "Strong" | "Moderate" | "Weak",
          "evidence": "string quoting at least one specific numeric indicator value",
          "reasoning": "one sentence plain-English explanation for a non-technical investor",
          "risk_level": "Low" | "Medium" | "High"
        }

        Rules:
        - action MUST be exactly one of: Buy, Hold, Sell
        - strength MUST be exactly one of: Strong, Moderate, Weak
        - risk_level MUST be exactly one of: Low, Medium, High
        - evidence MUST quote at least one specific number from the input (e.g., "RSI at 34.2")
        - reasoning MUST be a single sentence with no line breaks
        """;

    private const string EvidenceCorrectionHint =
        "\n\nIMPORTANT: Your previous evidence field contained no numeric values. " +
        "You MUST quote at least one specific number from the indicator data above (e.g., \"RSI at 34.2\" or \"MACD at -0.0123\").";

    public RecommendationService(
        ISignalServiceClient signalClient,
        IRecommendationRepository repository,
        IWatchlistRepository watchlistRepository,
        IConfiguration configuration,
        ILogger<RecommendationService> logger,
        IPythonOrderService orderService,
        IOrderAttemptRepository orderAttemptRepository,
        StockrDbContext dbContext)
    {
        _signalClient = signalClient;
        _repository = repository;
        _watchlistRepository = watchlistRepository;
        _logger = logger;
        _apiKey = configuration.GetNonEmpty("GoogleAI:ApiKey")
            ?? Environment.GetEnvironmentVariable("GOOGLE_AI_API_KEY")
            ?? throw new InvalidOperationException("GOOGLE_AI_API_KEY is not configured.");
        _orderService = orderService ?? throw new ArgumentNullException(nameof(orderService));
        _orderAttemptRepository = orderAttemptRepository ?? throw new ArgumentNullException(nameof(orderAttemptRepository));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
    }

    public async Task<IReadOnlyList<TradeRecommendation>> AnalyzeAsync(int userId, CancellationToken ct = default)
    {
        var symbols = await _watchlistRepository.GetSymbolsAsync(userId, ct);

        if (symbols.Count == 0)
        {
            _logger.LogInformation("No symbols in watchlist for user {UserId}, skipping analysis", userId);
            return Array.Empty<TradeRecommendation>();
        }

        if (symbols.Count > 50)
        {
            throw new ArgumentException("Maximum 50 symbols supported");
        }

        var signalResponse = await _signalClient.ComputeSignalsAsync(symbols, ct);

        var validSignals = signalResponse.Symbols.Where(s => s.Signal == "ok").ToList();
        var skippedCount = signalResponse.Symbols.Count - validSignals.Count;

        _logger.LogInformation("Skipped {Count} symbols with insufficient data", skippedCount);

        if (validSignals.Count == 0)
        {
            return Array.Empty<TradeRecommendation>();
        }

        var kernel = BuildKernel();
        var recommendations = new List<TradeRecommendation>();

        foreach (var signal in validSignals)
        {
            var geminiResult = await InvokeGeminiAsync(kernel, signal, ct);
            if (geminiResult is null)
            {
                _logger.LogWarning("Skipping symbol {Symbol} — Gemini returned invalid or null response", signal.Symbol);
                continue;
            }

            var side = geminiResult.Action switch
            {
                "Buy" => "buy",
                "Sell" => "sell",
                _ => "hold"
            };

            var now = DateTime.UtcNow;
            var rec = new TradeRecommendation
            {
                UserId = userId,
                Symbol = signal.Symbol,
                Side = side,
                Quantity = 0,
                Status = "Active",
                Action = geminiResult.Action!,
                Strength = geminiResult.Strength!,
                Evidence = geminiResult.Evidence!,
                Reasoning = geminiResult.Reasoning!,
                RiskLevel = geminiResult.RiskLevel!,
                CompositeScore = signal.CompositeScore,
                GeneratedAt = now,
                ExpiresAt = TradeRecommendation.GetExpiresAt(now),
                CreatedAt = now,
                UpdatedAt = now
            };
            rec.IndicatorsJson = JsonSerializer.Serialize(signal.Indicators);

            await _repository.AddAsync(rec, ct);
            recommendations.Add(rec);
        }

        await _repository.SaveChangesAsync(ct);
        return recommendations;
    }

    public async Task<IReadOnlyList<RecommendationResponse>> GetActiveRecommendationsAsync(int userId, CancellationToken ct = default)
    {
        var entities = await _repository.GetActiveAsync(userId, ct);
        return entities.Select(RecommendationResponse.FromEntity).ToList();
    }

    public async Task<bool> SetStatusAsync(int id, int userId, string status, CancellationToken ct)
    {
        var allowed = new[] { "Approved", "Rejected" };
        if (!allowed.Contains(status))
            throw new ArgumentException($"Invalid status: '{status}'", nameof(status));

        var rec = await _repository.GetByIdAndUserAsync(id, userId, ct);
        if (rec == null) return false;

        // Only allow transitioning from Active; ignore re-submissions on already-actioned records.
        if (rec.Status != "Active") return false;

        rec.Status = status;
        await _repository.SaveChangesAsync(ct);
        return true;
    }

    public async Task<ApproveResult> ApproveAndExecuteAsync(int id, int userId, CancellationToken ct)
    {
        var rec = await _repository.GetByIdAndUserAsync(id, userId, ct);
        if (rec == null)
            return new ApproveResult(Success: false, NotFound: true, AlreadyExecuted: false, OrderId: null, ErrorMessage: null);

        // If not Active and no OrderId: not approvable
        if (rec.Status != "Active" && rec.OrderId == null)
            return new ApproveResult(Success: false, NotFound: true, AlreadyExecuted: false, OrderId: null, ErrorMessage: null);

        // Idempotency guard: already executed
        if (rec.OrderId != null)
            return new ApproveResult(Success: false, NotFound: false, AlreadyExecuted: true, OrderId: rec.OrderId, ErrorMessage: null);

        // Resolve the order side from the recommendation. Only buy/sell are executable —
        // a "hold" recommendation must never reach the brokerage.
        var side = ResolveOrderSide(rec);
        if (!OrderSides.IsExecutable(side))
        {
            _logger.LogWarning(
                "Refusing to execute recommendation {Id} for {Symbol}: side '{Side}' is not executable",
                rec.Id, rec.Symbol, rec.Side);
            return new ApproveResult(
                Success: false, NotFound: false, AlreadyExecuted: false, OrderId: null,
                ErrorMessage: $"{rec.Symbol} is a Hold recommendation — there is no order to place. Reject it instead.");
        }

        // Call Python order service — use the recommendation's quantity, floor of 1.
        // For sells the sidecar verifies the user holds at least qty shares before placing the order.
        var qty = rec.Quantity > 0 ? rec.Quantity : 1m;
        var result = await _orderService.ExecuteOrderAsync(rec.Symbol, side!, qty, userId, ct);

        // Build audit attempt
        var attempt = new OrderAttempt
        {
            RecommendationId = rec.Id,
            UserId = userId,
            Symbol = rec.Symbol,
            AttemptedAt = DateTime.UtcNow
        };

        if (result.Success)
        {
            attempt.Outcome = OrderAttempt.Outcomes.Placed;
            attempt.OrderId = result.OrderId;
        }
        else if (result.IsTradabilityFailure)
        {
            attempt.Outcome = OrderAttempt.Outcomes.PreflightFailed;
            attempt.RejectionReason = result.ErrorMessage;
        }
        else if (result.IsBrokerageRejection)
        {
            attempt.Outcome = OrderAttempt.Outcomes.RobinhoodRejected;
            attempt.RejectionReason = result.ErrorMessage;
        }
        else
        {
            attempt.Outcome = OrderAttempt.Outcomes.Error;
            attempt.RejectionReason = result.ErrorMessage;
        }

        // Write audit log regardless of outcome
        await _orderAttemptRepository.AddAsync(attempt, ct);
        await _orderAttemptRepository.SaveChangesAsync(ct);

        if (!result.Success)
            return new ApproveResult(Success: false, NotFound: false, AlreadyExecuted: false, OrderId: null, ErrorMessage: result.ErrorMessage);

        // Persist OrderId and status — with optimistic concurrency on OrderId
        rec.OrderId = result.OrderId;
        rec.Status = "Approved";

        try
        {
            await _repository.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another concurrent request already set OrderId — reload and return idempotent response
            await _dbContext.Entry(rec).ReloadAsync(ct);
            return new ApproveResult(Success: false, NotFound: false, AlreadyExecuted: true, OrderId: rec.OrderId, ErrorMessage: null);
        }

        return new ApproveResult(Success: true, NotFound: false, AlreadyExecuted: false, OrderId: result.OrderId, ErrorMessage: null);
    }

    /// <summary>
    /// Maps a recommendation to an order side ("buy"/"sell"), or null when it is not executable.
    /// Falls back to Action when Side is empty (legacy rows).
    /// </summary>
    private static string? ResolveOrderSide(TradeRecommendation rec)
    {
        var raw = !string.IsNullOrWhiteSpace(rec.Side) ? rec.Side : rec.Action;
        var normalized = raw?.Trim().ToLowerInvariant();
        return OrderSides.IsExecutable(normalized) ? normalized : null;
    }

    public async Task<MarketSummaryDto> GetMarketSummaryAsync(int userId, CancellationToken ct = default)
    {
        var recs = await GetActiveRecommendationsAsync(userId, ct);
        var bullish = recs.Count(r => r.Action == "Buy");
        var bearish = recs.Count(r => r.Action == "Sell");
        var hold = recs.Count(r => r.Action == "Hold");

        if (recs.Count == 0)
            return new MarketSummaryDto("No active recommendations yet. Run an analysis on the Approvals page to generate signals.", DateTime.UtcNow.ToString("o"), 0, 0, 0);

        var recLines = string.Join("\n", recs.Select(r =>
            $"- {r.Symbol}: {r.Action} ({r.Strength}, Risk: {r.RiskLevel}) — {r.Reasoning}"));

        var prompt = $"""
            You are a senior financial analyst writing a brief market brief for a retail investor.
            Based on these AI trading signals, write exactly 2–3 sentences summarizing the overall
            market outlook for this portfolio. Be direct, specific, mention key themes or risks.
            Do NOT use bullet points, headers, or markdown. Plain prose only.

            Signals:
            {recLines}

            Portfolio breakdown: {bullish} Buy, {bearish} Sell, {hold} Hold.
            """;

        var kernel = BuildKernel();
        try
        {
            var result = await kernel.InvokePromptAsync(prompt, cancellationToken: ct);
            var text = result?.GetValue<string>()?.Trim() ?? "Market analysis unavailable.";
            return new MarketSummaryDto(text, DateTime.UtcNow.ToString("o"), bullish, bearish, hold);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to generate market summary for user {UserId}", userId);
            return new MarketSummaryDto("Market analysis temporarily unavailable.", DateTime.UtcNow.ToString("o"), bullish, bearish, hold);
        }
    }

    private async Task<GeminiRecommendation?> InvokeGeminiAsync(Kernel kernel, SymbolSignalDto signal, CancellationToken ct)
    {
        var indicators = signal.Indicators;
        var userPrompt = $"""
            Symbol: {signal.Symbol}
            Composite Score: {signal.CompositeScore:F3}
            RSI: {indicators?.Rsi:F2}
            MACD: {indicators?.Macd:F4} (histogram: {indicators?.MacdHistogram:F4}, signal: {indicators?.MacdSignal:F4})
            Bollinger Bands: Upper {indicators?.BbUpper:F2}, Middle {indicators?.BbMiddle:F2}, Lower {indicators?.BbLower:F2}
            EMA-20: {indicators?.Ema20:F2}, EMA-50: {indicators?.Ema50:F2}
            SMA-50: {indicators?.Sma50:F2}, SMA-200: {indicators?.Sma200:F2}
            Volume Z-Score: {indicators?.VolumeZscore:F2}
            Momentum 5-day: {indicators?.Momentum5d:F4}, 20-day: {indicators?.Momentum20d:F4}
            Sentiment Score: {indicators?.SentimentScore:F3}
            """;

        var geminiRec = await CallGeminiAsync(kernel, SystemPrompt + "\n\n" + userPrompt, ct);
        if (geminiRec is null)
        {
            return null;
        }

        // Check evidence quality — retry once if no numeric values
        if (!TradeRecommendation.HasNumericEvidence(geminiRec.Evidence ?? string.Empty))
        {
            _logger.LogWarning("Symbol {Symbol}: evidence lacks numeric values, retrying with correction hint", signal.Symbol);
            var retryPrompt = SystemPrompt + "\n\n" + userPrompt + EvidenceCorrectionHint;
            geminiRec = await CallGeminiAsync(kernel, retryPrompt, ct);
            if (geminiRec is null)
            {
                return null;
            }
        }

        // Validate all enum fields
        if (!TradeRecommendation.IsValidAction(geminiRec.Action ?? string.Empty))
        {
            _logger.LogWarning("Symbol {Symbol}: invalid Action '{Action}' from Gemini, skipping", signal.Symbol, geminiRec.Action);
            return null;
        }

        if (!TradeRecommendation.IsValidStrength(geminiRec.Strength ?? string.Empty))
        {
            _logger.LogWarning("Symbol {Symbol}: invalid Strength '{Strength}' from Gemini, skipping", signal.Symbol, geminiRec.Strength);
            return null;
        }

        if (!TradeRecommendation.IsValidRiskLevel(geminiRec.RiskLevel ?? string.Empty))
        {
            _logger.LogWarning("Symbol {Symbol}: invalid RiskLevel '{RiskLevel}' from Gemini, skipping", signal.Symbol, geminiRec.RiskLevel);
            return null;
        }

        if (!TradeRecommendation.IsValidReasoning(geminiRec.Reasoning ?? string.Empty))
        {
            _logger.LogWarning("Symbol {Symbol}: invalid Reasoning from Gemini (null/empty/multiline), skipping", signal.Symbol);
            return null;
        }

        return geminiRec;
    }

    private async Task<GeminiRecommendation?> CallGeminiAsync(Kernel kernel, string prompt, CancellationToken ct)
    {
        try
        {
            var result = await kernel.InvokePromptAsync(prompt, cancellationToken: ct);
            var raw = result?.GetValue<string>();

            if (string.IsNullOrWhiteSpace(raw))
            {
                return null;
            }

            // Strip markdown fences
            raw = Regex.Replace(raw, @"```[a-z]*\n?|```", "").Trim();

            var geminiRec = JsonSerializer.Deserialize<GeminiRecommendation>(
                raw,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return geminiRec;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Gemini invocation failed");
            return null;
        }
    }

    private Kernel BuildKernel() => GeminiKernelFactory.Build(_apiKey, _logger);

    private record GeminiRecommendation(
        string? Action,
        string? Strength,
        string? Evidence,
        string? Reasoning,
        [property: JsonPropertyName("risk_level")] string? RiskLevel);
}
