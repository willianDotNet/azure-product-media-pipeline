# Project Evolution

## MVP (Implemented)
- Secure image upload with MIME type, maximum size (10 MB), and byte signature validation.
- Immediate response (`202 Accepted`) with `CorrelationId` and decoupled asynchronous processing.
- Real-time status polling in the React frontend.

## Evolution (Implemented in This Repository)
- **SHA-256 Deduplication:** prevents reprocessing and blob duplication when identical files are uploaded.
- **Resolution Variants:** automatic generation of `Thumbnail` (200×200), `Catalog` (800×800), and `Storefront` (1600×1600).
- **Reprocessing:** `POST /api/media/{id}/reprocess` endpoint to resubmit completed or dead-lettered items.
- **Dead-Letter Queue (DLQ):** explicit routing of invalid/corrupted messages for auditing and reprocessing.
- **End-to-End Observability:** `ActivitySource` and `Meter` via OpenTelemetry ready for Application Insights / OTLP.

## Suggested Next Steps
- Metadata persistence in Azure Cosmos DB or PostgreSQL.
- Push notifications via Azure SignalR Service to eliminate polling.
- CDN (Azure Front Door) in front of the public variants container.
