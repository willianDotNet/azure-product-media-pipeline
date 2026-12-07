# ADR 001 — Asynchronous Pipeline with Local Parity

- **Status:** Accepted
- **Context:** Product media processing requires durable storage, queue-based decoupling, and serverless workers (Azure Blob Storage, Service Bus, and Azure Functions). However, requiring an active Azure subscription prevents developers and evaluators from running and testing the complete flow locally.
- **Decision:** Isolate domain and orchestration logic in `MediaPipeline.Core` behind the `IMediaStorage`, `IMediaRepository`, and `IMediaQueue` abstractions. In `Mode=Local`, the API uses local disk storage (`LocalFileMediaStorage`), an in-memory queue (`InMemoryMediaQueue` over `System.Threading.Channels`), and `LocalMediaBackgroundWorker`. In `Mode=Azure`, it uses `AzureBlobMediaStorage`, `AzureServiceBusMediaQueue`, and the isolated `MediaPipeline.Functions` worker.
- **Consequences:**
  - Zero Azure account dependency to run, test, and demonstrate the end-to-end pipeline.
  - The same validation rules, SHA-256 deduplication, variant generation, and dead-lettering run both locally and in the cloud.
