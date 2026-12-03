const rawBaseUrl = import.meta.env.VITE_API_BASE_URL ?? '';

/** Base URL of our .NET API, without a trailing slash. Empty string means same origin. */
export const API_BASE_URL = rawBaseUrl.trim().replace(/\/+$/, '');

export const ENABLE_ADS = import.meta.env.VITE_ENABLE_ADS === 'true';
export const ENABLE_IMAGE_PROXY = import.meta.env.VITE_ENABLE_IMAGE_PROXY !== 'false';
export const ENABLE_STREAM_PROXY = import.meta.env.VITE_ENABLE_STREAM_PROXY !== 'false';

export const SAMPLE_SERIES_ID = '6aabeb956ff05a2ba20dc641';

export function apiUrl(path: string): string {
  return `${API_BASE_URL}${path}`;
}

export function imageProxyUrl(url: string): string {
  return apiUrl(`/api/image?url=${encodeURIComponent(url)}`);
}

export function streamProxyUrl(url: string): string {
  return apiUrl(`/api/stream?url=${encodeURIComponent(url)}`);
}
