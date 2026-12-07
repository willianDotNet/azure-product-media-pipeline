import { useCallback, useEffect, useState } from 'react';
import {
  getSystemInfo,
  listDeadLetters,
  listMedia,
  reprocessMedia,
  simulateInvalidMessage,
  uploadMedia,
} from './api/mediaClient';
import type { DeadLetterEntry, MediaAsset, SystemInfo } from './types/media';

const SAMPLE_SVGS: Record<string, string> = {
  'product-sneaker.svg': `<svg xmlns="http://www.w3.org/2000/svg" width="400" height="400" viewBox="0 0 400 400"><rect width="400" height="400" rx="24" fill="#eff6ff"/><path d="M70 250 Q150 170 250 220 L330 240 L330 280 L70 280 Z" fill="#2563eb"/><rect x="70" y="280" width="260" height="22" rx="8" fill="#1e293b"/><text x="200" y="95" text-anchor="middle" font-family="sans-serif" font-size="22" font-weight="bold" fill="#1e3a8a">Synthetic Sneaker</text></svg>`,
  'product-headset.svg': `<svg xmlns="http://www.w3.org/2000/svg" width="400" height="400" viewBox="0 0 400 400"><rect width="400" height="400" rx="24" fill="#f5f3ff"/><path d="M110 220 A90 90 0 0 1 290 220" fill="none" stroke="#7c3aed" stroke-width="18"/><rect x="85" y="210" width="45" height="90" rx="16" fill="#4c1d95"/><rect x="270" y="210" width="45" height="90" rx="16" fill="#4c1d95"/><text x="200" y="95" text-anchor="middle" font-family="sans-serif" font-size="22" font-weight="bold" fill="#4c1d95">Synthetic Headset</text></svg>`,
};

export default function App() {
  const [systemInfo, setSystemInfo] = useState<SystemInfo | null>(null);
  const [assets, setAssets] = useState<MediaAsset[]>([]);
  const [deadLetters, setDeadLetters] = useState<DeadLetterEntry[]>([]);
  const [selectedFile, setSelectedFile] = useState<File | null>(null);
  const [banner, setBanner] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const refresh = useCallback(async () => {
    try {
      const [mediaList, dlqList] = await Promise.all([listMedia(), listDeadLetters()]);
      setAssets(mediaList);
      setDeadLetters(dlqList);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load pipeline state.');
    }
  }, []);

  useEffect(() => {
    getSystemInfo().then(setSystemInfo).catch(() => {});
    refresh();
  }, [refresh]);

  useEffect(() => {
    const hasActive = assets.some((a) => a.status === 'Pending' || a.status === 'Processing');
    const interval = setInterval(refresh, hasActive ? 600 : 3000);
    return () => clearInterval(interval);
  }, [assets, refresh]);

  const handleUpload = async (file: File) => {
    setBusy(true);
    setError(null);
    setBanner(null);
    try {
      const res = await uploadMedia(file);
      if (res.deduplicated) {
        setBanner(
          `SHA-256 deduplication hit! Reused existing asset ${res.asset.id} (${res.asset.sha256Hash.slice(0, 12)}...).`,
        );
      } else {
        setBanner(
          `Accepted ${res.asset.originalFileName} for async processing (CorrelationId: ${res.asset.correlationId}).`,
        );
      }
      await refresh();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Upload failed.');
    } finally {
      setBusy(false);
    }
  };

  const handleSampleUpload = async (name: string) => {
    const svg = SAMPLE_SVGS[name];
    const file = new File([svg], name, { type: 'image/svg+xml' });
    await handleUpload(file);
  };

  const handleReprocess = async (id: string) => {
    setError(null);
    try {
      await reprocessMedia(id);
      setBanner(`Reprocess enqueued for asset ${id}.`);
      await refresh();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Reprocess failed.');
    }
  };

  const handleSimulateInvalid = async () => {
    setError(null);
    try {
      const res = await simulateInvalidMessage();
      setBanner(`${res.message} (CorrelationId: ${res.correlationId})`);
      await refresh();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Simulation failed.');
    }
  };

  return (
    <div className="container">
      <header className="header">
        <div>
          <h1 className="title">Azure Product Media Pipeline</h1>
          <p className="subtitle">
            Upload assíncrono, deduplicação SHA-256, variantes de resolução e dead-lettering
          </p>
        </div>
        <div className="badge">
          Modo: {systemInfo ? `${systemInfo.mode} (${systemInfo.queue})` : 'Conectando...'}
        </div>
      </header>

      {banner && <div className="alert alert-info">{banner}</div>}
      {error && <div className="alert alert-error">{error}</div>}

      <section className="card">
        <h2 style={{ marginTop: 0, fontSize: '1.1rem' }}>Enviar imagem de produto</h2>
        <div className="upload-zone">
          <input
            type="file"
            accept="image/png,image/jpeg,image/webp,image/svg+xml"
            onChange={(e) => setSelectedFile(e.target.files?.[0] ?? null)}
          />
          <button
            className="btn"
            disabled={!selectedFile || busy}
            onClick={() => selectedFile && handleUpload(selectedFile)}
          >
            {busy ? 'Enviando...' : 'Upload'}
          </button>
          <button
            className="btn btn-secondary"
            disabled={busy}
            onClick={() => handleSampleUpload('product-sneaker.svg')}
          >
            Testar Tênis Sintético
          </button>
          <button
            className="btn btn-secondary"
            disabled={busy}
            onClick={() => handleSampleUpload('product-headset.svg')}
          >
            Testar Headset Sintético
          </button>
          <button className="btn btn-danger" onClick={handleSimulateInvalid}>
            Simular Mensagem Inválida (DLQ)
          </button>
        </div>
      </section>

      <section>
        <h2 style={{ fontSize: '1.1rem' }}>Ativos no Pipeline ({assets.length})</h2>
        {assets.length === 0 ? (
          <div className="card" style={{ color: '#64748b' }}>
            Nenhuma mídia enviada ainda. Use os botões acima para testar o fluxo assíncrono.
          </div>
        ) : (
          assets.map((asset) => (
            <div key={asset.id} className="card">
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: '1rem', flexWrap: 'wrap' }}>
                <div>
                  <strong>{asset.originalFileName}</strong>{' '}
                  <span className={`status-pill status-${asset.status}`}>{asset.status}</span>
                  <div style={{ fontSize: '0.8rem', color: '#475569', marginTop: '0.25rem' }}>
                    ID: <code>{asset.id}</code> | SHA-256: <code>{asset.sha256Hash.slice(0, 16)}...</code> | Tentativas extra:{' '}
                    {asset.retryCount} | Correlation: <code>{asset.correlationId}</code>
                  </div>
                </div>
                <button
                  className="btn btn-secondary"
                  disabled={asset.status === 'Processing'}
                  onClick={() => handleReprocess(asset.id)}
                >
                  Reprocessar
                </button>
              </div>

              {asset.errorMessage && (
                <div className="alert alert-error" style={{ marginTop: '0.75rem', marginBottom: 0 }}>
                  {asset.errorMessage}
                </div>
              )}

              {asset.variants.length > 0 && (
                <div className="variants-grid">
                  {asset.variants.map((v) => (
                    <div key={v.type} className="variant-card">
                      <div style={{ fontWeight: 600, fontSize: '0.85rem' }}>
                        {v.type} ({v.width}×{v.height})
                      </div>
                      <div style={{ fontSize: '0.75rem', color: '#64748b' }}>
                        {(v.sizeBytes / 1024).toFixed(1)} KB · {v.contentType}
                      </div>
                      <img src={v.url} alt={`${asset.originalFileName} ${v.type}`} className="variant-preview" />
                    </div>
                  ))}
                </div>
              )}

              <div className="logs">
                {asset.processingLogs.map((log, idx) => (
                  <div key={idx}>{log}</div>
                ))}
              </div>
            </div>
          ))
        )}
      </section>

      <section className="card">
        <h2 style={{ marginTop: 0, fontSize: '1.1rem' }}>Dead-Letter Queue ({deadLetters.length})</h2>
        {deadLetters.length === 0 ? (
          <p style={{ color: '#64748b', margin: 0 }}>Nenhuma mensagem na fila de dead-letter.</p>
        ) : (
          deadLetters.map((dlq) => (
            <div key={dlq.id} style={{ borderTop: '1px solid #e2e8f0', paddingTop: '0.5rem', marginTop: '0.5rem', fontSize: '0.85rem' }}>
              <strong>{dlq.reason}</strong> — Correlation: <code>{dlq.correlationId}</code> — {dlq.deadLetteredAt}
            </div>
          ))
        )}
      </section>
    </div>
  );
}
