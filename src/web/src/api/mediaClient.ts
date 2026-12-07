import type { DeadLetterEntry, MediaAsset, SystemInfo, UploadResponse } from '../types/media';

const API_BASE = import.meta.env.VITE_API_BASE || '';

async function handleJson<T>(res: Response): Promise<T> {
  if (!res.ok) {
    const body = await res.json().catch(() => ({ error: res.statusText }));
    throw new Error(body.error || `HTTP ${res.status}`);
  }
  return res.json() as Promise<T>;
}

export async function getSystemInfo(): Promise<SystemInfo> {
  const res = await fetch(`${API_BASE}/api/system/info`);
  return handleJson<SystemInfo>(res);
}

export async function listMedia(): Promise<MediaAsset[]> {
  const res = await fetch(`${API_BASE}/api/media`);
  return handleJson<MediaAsset[]>(res);
}

export async function listDeadLetters(): Promise<DeadLetterEntry[]> {
  const res = await fetch(`${API_BASE}/api/dead-letters`);
  return handleJson<DeadLetterEntry[]>(res);
}

export async function uploadMedia(file: File): Promise<UploadResponse> {
  const formData = new FormData();
  formData.append('file', file);
  const res = await fetch(`${API_BASE}/api/media/upload`, {
    method: 'POST',
    body: formData,
  });
  return handleJson<UploadResponse>(res);
}

export async function reprocessMedia(id: string): Promise<MediaAsset> {
  const res = await fetch(`${API_BASE}/api/media/${id}/reprocess`, {
    method: 'POST',
  });
  return handleJson<MediaAsset>(res);
}

export async function simulateInvalidMessage(): Promise<{ correlationId: string; message: string }> {
  const res = await fetch(`${API_BASE}/api/media/simulate-invalid`, {
    method: 'POST',
  });
  return handleJson<{ correlationId: string; message: string }>(res);
}
