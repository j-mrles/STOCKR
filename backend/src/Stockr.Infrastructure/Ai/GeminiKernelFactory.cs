using System.Net;
using System.Runtime.CompilerServices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.Google;

namespace Stockr.Infrastructure.Ai;

/// <summary>
/// Builds Semantic Kernel instances backed by Gemini with automatic model fallback.
/// Individual Gemini models regularly return 503 "high demand" or get retired (404),
/// so every call tries the configured models in order until one succeeds.
/// Override the order with GEMINI_MODELS (comma-separated).
/// </summary>
public static class GeminiKernelFactory
{
    public static readonly IReadOnlyList<string> DefaultModels = new[]
    {
        "gemini-3.5-flash-lite",
        "gemini-flash-lite-latest",
        "gemini-3.1-flash-lite",
    };

    private static readonly TimeSpan PerModelTimeout = TimeSpan.FromSeconds(45);

    public static IReadOnlyList<string> Models
    {
        get
        {
            var configured = Environment.GetEnvironmentVariable("GEMINI_MODELS");
            if (string.IsNullOrWhiteSpace(configured)) return DefaultModels;
            var list = configured.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return list.Length > 0 ? list : DefaultModels;
        }
    }

    public static Kernel Build(string apiKey, ILogger? logger = null)
    {
        var builder = Kernel.CreateBuilder();
        builder.Services.AddSingleton<IChatCompletionService>(
            new FallbackChatCompletionService(apiKey, Models, logger ?? NullLogger.Instance));
        return builder.Build();
    }

    private sealed class FallbackChatCompletionService : IChatCompletionService
    {
        private readonly IReadOnlyList<(string Model, IChatCompletionService Service)> _services;
        private readonly ILogger _logger;

        public FallbackChatCompletionService(string apiKey, IReadOnlyList<string> models, ILogger logger)
        {
            _logger = logger;
#pragma warning disable SKEXP0070
            _services = models
                .Select(m => (m, (IChatCompletionService)new GoogleAIGeminiChatCompletionService(
                    modelId: m,
                    apiKey: apiKey,
                    httpClient: new HttpClient(new HttpClientHandler { CheckCertificateRevocationList = false })
                    {
                        Timeout = PerModelTimeout,
                    })))
                .ToList();
#pragma warning restore SKEXP0070
        }

        public IReadOnlyDictionary<string, object?> Attributes => _services[0].Service.Attributes;

        public async Task<IReadOnlyList<ChatMessageContent>> GetChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            CancellationToken cancellationToken = default)
        {
            Exception? last = null;
            foreach (var (model, service) in _services)
            {
                try
                {
                    return await service.GetChatMessageContentsAsync(chatHistory, executionSettings, kernel, cancellationToken);
                }
                catch (Exception ex) when (IsTransient(ex, cancellationToken))
                {
                    last = ex;
                    _logger.LogWarning("Gemini model {Model} unavailable ({Reason}); trying next model", model, Describe(ex));
                }
                catch (HttpOperationException ex)
                {
                    _logger.LogError("Gemini model {Model} rejected request ({Status}): {Body}",
                        model, ex.StatusCode, ex.ResponseContent?[..Math.Min(ex.ResponseContent.Length, 1000)]);
                    throw;
                }
            }

            throw new InvalidOperationException("All configured Gemini models failed.", last);
        }

        public async IAsyncEnumerable<StreamingChatMessageContent> GetStreamingChatMessageContentsAsync(
            ChatHistory chatHistory,
            PromptExecutionSettings? executionSettings = null,
            Kernel? kernel = null,
            [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            // Not used by the app; buffer the non-streaming result so fallback still applies.
            var results = await GetChatMessageContentsAsync(chatHistory, executionSettings, kernel, cancellationToken);
            foreach (var r in results)
                yield return new StreamingChatMessageContent(r.Role, r.Content, modelId: r.ModelId);
        }

        private static bool IsTransient(Exception ex, CancellationToken ct)
        {
            if (ct.IsCancellationRequested) return false;
            for (var e = ex; e is not null; e = e.InnerException)
            {
                switch (e)
                {
                    case HttpOperationException { StatusCode: { } code }:
                        return code is HttpStatusCode.ServiceUnavailable or HttpStatusCode.TooManyRequests
                            or HttpStatusCode.NotFound or HttpStatusCode.InternalServerError
                            or HttpStatusCode.BadGateway or HttpStatusCode.GatewayTimeout;
                    case TaskCanceledException or TimeoutException or HttpRequestException:
                        return true;
                }
            }
            return false;
        }

        private static string Describe(Exception ex) =>
            ex is HttpOperationException { StatusCode: { } code } ? ((int)code).ToString() : ex.GetType().Name;
    }
}
