# Architecture — Azure Product Media Pipeline

## Overview

The **Azure Product Media Pipeline** decouples HTTP ingestion of product images from heavy resolution variant processing (`thumbnail`, `catalog`, `storefront`), enabling fast client responses (`202 Accepted`) and queue-based resilience with dead-lettering.

## Component Diagram

```mermaid
flowchart LR
    Web["React + TypeScript (Vite)"] -->|POST /api/media/upload| Api["MediaPipeline.Api (.NET 10 / App Service)"]
    Api -->|SHA-256 Deduplication| Repo["IMediaRepository"]
    Api -->|Original Asset| Storage["IMediaStorage (Local FS / Azure Blob)"]
    Api -->|MediaProcessingMessage| Queue["IMediaQueue (In-Memory Channel / Service Bus)"]
    Queue -->|Trigger| Worker["LocalBackgroundWorker / Azure Functions (ProcessMediaFunction)"]
    Worker -->|Read Original & Save Variants| Storage
    Worker -->|Update Status| Repo
    Worker -->|Invalid/Corrupt| DLQ["Dead-Letter Queue (DeadLetterMediaFunction)"]
    Api -.->|Traces & Metrics| OTel["OpenTelemetry / Application Insights"]
    Worker -.->|Traces & Metrics| OTel
```

## Asynchronous Flow (Sequence Diagram)

```mermaid
sequenceDiagram
    participant U as React Frontend
    participant A as MediaPipeline.Api
    participant S as Blob / Local Storage
    participant Q as Service Bus / Channel
    participant W as Functions / Local Worker

    U->>A: POST /api/media/upload (image)
    A->>A: Validate MIME, size, and compute SHA-256
    alt SHA-256 already exists
        A-->>U: 200 OK (deduplicated: true)
    else New asset
        A->>S: Save original file
        A->>Q: Enqueue MediaProcessingMessage
        A-->>U: 202 Accepted (status: Pending)
        Q->>W: Consume message
        W->>A: Update status -> Processing
        W->>S: Read original and generate Thumbnail, Catalog, Storefront
        W->>A: Update status -> Completed
        U->>A: GET /api/media/{id} (polling)
        A-->>U: 200 OK (status: Completed, variants[])
    end
```

## Asset State Machine (`MediaAsset`)

```mermaid
stateDiagram-v2
    [*] --> Pending: Upload validated
    Pending --> Processing: Worker starts processing
    Processing --> Completed: 3 variants generated
    Pending --> DeadLettered: Invalid/corrupted message
    Processing --> DeadLettered: Unrecoverable error
    Completed --> Pending: Manual reprocessing
    DeadLettered --> Pending: Manual reprocessing
```
