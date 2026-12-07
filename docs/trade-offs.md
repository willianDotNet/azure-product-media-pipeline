# Technical Trade-offs

1. **Pure .NET Variant Generator vs. Native Libraries (`SkiaSharp` / `ImageSharp`):**
   - We chose a pure .NET generator (`SvgAndRasterVariantGenerator`) that scales SVGs directly and wraps raster images in sized SVGs (`200x200`, `800x800`, `1600x1600`).
   - **Pros:** Zero native dependencies (`libgdiplus`, `libSkiaSharp`), portable builds across macOS/Linux/Docker, and immediate browser rendering.
   - **Cons:** In production with high-resolution JPEG/WebP photos, replacing the `IMediaVariantGenerator` implementation with `SixLabors.ImageSharp` or a dedicated transcoding service is recommended for actual byte-size reduction.

2. **In-Memory Repository (`InMemoryMediaRepository`) vs. Relational DB / Cosmos DB:**
   - To keep the focus on queue mechanics and blob storage, metadata and the SHA-256 index live in memory in local mode.
   - **Evolution:** In multi-instance production, `IMediaRepository` should be implemented on Azure SQL or Cosmos DB with a unique index on `Sha256Hash`.

3. **Frontend Polling vs. SignalR / WebSockets:**
   - The React frontend performs adaptive polling (600ms while items are `Pending`/`Processing`, 3s when idle), simplifying infrastructure without losing visibility into asynchronous transitions.
