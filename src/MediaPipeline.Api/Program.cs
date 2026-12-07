using Azure.Messaging.ServiceBus;
using Azure.Storage.Blobs;
using MediaPipeline.Api.Adapters;
using MediaPipeline.Api.Endpoints;
using MediaPipeline.Api.Options;
using MediaPipeline.Api.Workers;
using MediaPipeline.Core.Abstractions;
using MediaPipeline.Core.Diagnostics;
using MediaPipeline.Core.Services;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<MediaPipelineOptions>(
    builder.Configuration.GetSection(MediaPipelineOptions.SectionName));

var pipelineOptions = builder.Configuration
    .GetSection(MediaPipelineOptions.SectionName)
    .Get<MediaPipelineOptions>() ?? new MediaPipelineOptions();

// Core domain services
builder.Services.AddSingleton<MediaValidationService>();
builder.Services.AddSingleton<IMediaVariantGenerator, SvgAndRasterVariantGenerator>();
builder.Services.AddSingleton<IMediaRepository, InMemoryMediaRepository>();
builder.Services.AddSingleton<MediaProcessingService>();

// Mode selection: Local (zero Azure subscription) vs Azure (Blob Storage + Service Bus)
if (pipelineOptions.Mode.Equals("Azure", StringComparison.OrdinalIgnoreCase))
{
    var blobConn = pipelineOptions.BlobConnectionString
        ?? throw new InvalidOperationException("MediaPipeline:BlobConnectionString is required in Azure mode.");
    var sbConn = pipelineOptions.ServiceBusConnectionString
        ?? throw new InvalidOperationException("MediaPipeline:ServiceBusConnectionString is required in Azure mode.");

    builder.Services.AddSingleton(_ => new BlobServiceClient(blobConn));
    builder.Services.AddSingleton<IMediaStorage>(sp =>
        new AzureBlobMediaStorage(sp.GetRequiredService<BlobServiceClient>(), pipelineOptions.BlobContainerName));

    builder.Services.AddSingleton(_ => new ServiceBusClient(sbConn));
    builder.Services.AddSingleton<IMediaQueue>(sp =>
        new AzureServiceBusMediaQueue(sp.GetRequiredService<ServiceBusClient>(), pipelineOptions.ServiceBusQueueName));
}
else
{
    builder.Services.AddSingleton<IMediaStorage>(_ => new LocalFileMediaStorage(pipelineOptions.LocalStoragePath));
    builder.Services.AddSingleton<InMemoryMediaQueue>();
    builder.Services.AddSingleton<IMediaQueue>(sp => sp.GetRequiredService<InMemoryMediaQueue>());
    builder.Services.AddHostedService<LocalMediaBackgroundWorker>();
}

// OpenTelemetry + Application Insights ready instrumentation
builder.Services.AddOpenTelemetry()
    .ConfigureResource(resource => resource.AddService(MediaPipelineTelemetry.ServiceName))
    .WithTracing(tracing =>
    {
        tracing
            .AddAspNetCoreInstrumentation()
            .AddSource(MediaPipelineTelemetry.ActivitySourceName);

        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT")))
        {
            tracing.AddOtlpExporter();
        }
        else if (builder.Environment.IsDevelopment())
        {
            tracing.AddConsoleExporter();
        }
    })
    .WithMetrics(metrics =>
    {
        metrics
            .AddAspNetCoreInstrumentation()
            .AddMeter(MediaPipelineTelemetry.MeterName);
    });

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader());
});

builder.Services.AddHealthChecks();

var app = builder.Build();

app.UseCors();
app.MapHealthChecks("/health");
app.MapMediaEndpoints();

app.Run();

public partial class Program;
