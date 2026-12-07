using MediaPipeline.Api.Adapters;
using MediaPipeline.Api.Options;
using MediaPipeline.Core.Services;
using Microsoft.Extensions.Options;

namespace MediaPipeline.Api.Workers;

/// <summary>
/// Local mode background worker consuming InMemoryMediaQueue so the full async pipeline
/// runs without an Azure Service Bus subscription.
/// </summary>
public sealed class LocalMediaBackgroundWorker : BackgroundService
{
    private readonly InMemoryMediaQueue _queue;
    private readonly MediaProcessingService _processingService;
    private readonly MediaPipelineOptions _options;
    private readonly ILogger<LocalMediaBackgroundWorker> _logger;

    public LocalMediaBackgroundWorker(
        InMemoryMediaQueue queue,
        MediaProcessingService processingService,
        IOptions<MediaPipelineOptions> options,
        ILogger<LocalMediaBackgroundWorker> logger)
    {
        _queue = queue;
        _processingService = processingService;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("LocalMediaBackgroundWorker started (simulated delay: {DelayMs}ms).",
            _options.SimulatedProcessingDelayMs);

        await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            if (_options.SimulatedProcessingDelayMs > 0)
            {
                await Task.Delay(_options.SimulatedProcessingDelayMs, stoppingToken);
            }

            await _processingService.ProcessMessageAsync(message, stoppingToken);
        }
    }
}
