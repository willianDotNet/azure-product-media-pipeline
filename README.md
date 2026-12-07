# Azure Product Media Pipeline

Asynchronous product media processing pipeline built with **.NET 10**, **Azure Functions**, **Azure Blob Storage**, **Azure Service Bus**, **Azure App Service**, and **React + TypeScript**, featuring **OpenTelemetry / Application Insights** instrumentation and full support for **100% local execution (no Azure subscription required)**.

## What the Project Does

The system receives original or synthetic product photos, validates MIME type, byte signature, and maximum size (10 MB), applies **SHA-256** hash deduplication, stores the original file, and enqueues a message for asynchronous processing. In the background, a worker generates three resolution variants:

- **Thumbnail** (`200×200`) — listings and thumbnails
- **Catalog** (`800×800`) — catalog page
- **Storefront** (`1600×1600`) — high-resolution storefront

Each item follows an explicit state machine (`Pending` → `Processing` → `Completed` or `DeadLettered`), with support for **reprocessing**, **handling invalid/corrupted messages in a Dead-Letter Queue (DLQ)**, and **end-to-end tracing** via `CorrelationId`.

> **Note on demo images:** The images in [`samples/`](./samples/) (`product-sneaker.svg` and `product-headset.svg`) are synthetic vector assets created exclusively for this project (CC0-1.0 license).

## Why This Project and These Technologies?

Product media processing is a natural use case for queues and serverless functions: uploads return quickly (`202 Accepted`) while potentially long-running tasks happen outside the HTTP cycle.

- **Azure App Service (`MediaPipeline.Api`):** exposes the REST API for upload, status queries, variant downloads, and reprocessing.
- **Azure Blob Storage (`IMediaStorage`):** stores original files and generated variants.
- **Azure Service Bus (`IMediaQueue`):** decouples HTTP ingestion from asynchronous processing and isolates invalid messages in `$deadletterqueue`.
- **Azure Functions (`MediaPipeline.Functions`):** isolated .NET 10 worker triggered by `ServiceBusTrigger` to generate variants and audit dead-letters.
- **React + TypeScript (`src/web`):** displays real-time asynchronous operation states, SHA-256 deduplication, variant previews, and correlation logs.
- **OpenTelemetry & Application Insights:** end-to-end distributed tracing (`ActivitySource`) and metrics (`Meter`).
- **GitHub Actions (`.github/workflows/ci.yml`):** automated build and tests for .NET 10 and the React frontend.

## Local/Simulated Mode vs. Real Azure Resources

| Component | Local Mode (`MediaPipeline:Mode=Local`) | Azure Mode (`MediaPipeline:Mode=Azure`) |
| --- | --- | --- |
| **Storage** | Local filesystem (`data/media-storage`) | Azure Blob Storage (`AzureBlobMediaStorage`) / Azurite |
| **Message Queue** | `System.Threading.Channels` (`InMemoryMediaQueue`) | Azure Service Bus (`AzureServiceBusMediaQueue`) |
| **Async Worker** | `LocalMediaBackgroundWorker` (hosted in the API) | Azure Functions Isolated Worker (`ProcessMediaFunction` + `DeadLetterMediaFunction`) |
| **Observability** | Console Exporter / Local OTLP | Application Insights / OTLP |

Local mode eliminates the need for an Azure account to explore, run, and test the entire asynchronous flow.

## Repository Structure

- [`src/MediaPipeline.Core`](./src/MediaPipeline.Core): `MediaAsset` entity, state machine, MIME/size validation, SHA-256 hashing, variant generator, and `MediaProcessingService`.
- [`src/MediaPipeline.Api`](./src/MediaPipeline.Api): .NET 10 REST API ready for App Service with local and Azure adapters.
- [`src/MediaPipeline.Functions`](./src/MediaPipeline.Functions): Azure Functions Isolated Worker project with `ProcessMediaFunction` and `DeadLetterMediaFunction`.
- [`src/web`](./src/web): React + TypeScript + Vite frontend.
- [`tests/MediaPipeline.Tests`](./tests/MediaPipeline.Tests): xUnit unit and flow tests.
- [`docs/`](./docs/architecture.md): Mermaid diagrams, ADR-001, trade-offs, and evolution plan.
- [`samples/`](./samples/media-metadata.json): Synthetic images and demo metadata.

## Step-by-Step Local Execution

### Prerequisites
- [.NET 10 SDK](https://dotnet.microsoft.com/)
- [Node.js 20+](https://nodejs.org/)
- *(Optional)* Docker & Docker Compose to spin up Azurite + API + Functions + Web

### 1. Run automated tests (.NET 10)

```bash
dotnet test azure-product-media-pipeline.slnx
```

### 2. Start the API in Local Mode (no Azure account)

```bash
cd src/MediaPipeline.Api
dotnet run --urls http://localhost:5080
```

The API will start at `http://localhost:5080` with `LocalMediaBackgroundWorker` active.

### 3. Start the React Frontend

In another terminal:

```bash
cd src/web
npm install
npm run dev
```

Open `http://localhost:5173` in your browser:
1. Click **Test Synthetic Sneaker** or upload a PNG/JPEG/WebP/SVG image.
2. Observe the status transition (`Pending` → `Processing` → `Completed`) and inspect the `Thumbnail`, `Catalog`, and `Storefront` variants.
3. Upload the same file again to validate **SHA-256 deduplication**.
4. Click **Simulate Invalid Message (DLQ)** to follow routing to the dead-letter queue.
5. Use **Reprocess** on any asset to re-run the pipeline.

### 4. *(Optional)* Run with Docker Compose

```bash
docker compose up --build
```
