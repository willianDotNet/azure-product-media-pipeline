export type MediaStatus = 'Pending' | 'Processing' | 'Completed' | 'DeadLettered';

export interface MediaVariant {
  type: 'Thumbnail' | 'Catalog' | 'Storefront';
  width: number;
  height: number;
  contentType: string;
  sizeBytes: number;
  generatedAt: string;
  url: string;
}

export interface MediaAsset {
  id: string;
  originalFileName: string;
  contentType: string;
  sizeBytes: number;
  sha256Hash: string;
  correlationId: string;
  status: MediaStatus;
  errorMessage?: string | null;
  retryCount: number;
  createdAt: string;
  updatedAt: string;
  processingLogs: string[];
  variants: MediaVariant[];
}

export interface DeadLetterEntry {
  id: string;
  assetId?: string | null;
  correlationId: string;
  reason: string;
  rawPayload: string;
  attempt: number;
  deadLetteredAt: string;
}

export interface SystemInfo {
  mode: string;
  service: string;
  queue: string;
  storage: string;
}

export interface UploadResponse {
  deduplicated: boolean;
  asset: MediaAsset;
}
