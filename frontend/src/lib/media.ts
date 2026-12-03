/** Accepts a full YouTube URL (watch, youtu.be, embed, shorts, live) or a bare 11-char video ID. */
export function extractYoutubeId(value: string): string | null {
  const trimmed = value.trim();
  const idPattern = /^[A-Za-z0-9_-]{11}$/;

  if (idPattern.test(trimmed)) {
    return trimmed;
  }

  let url: URL;
  try {
    url = new URL(trimmed);
  } catch {
    return null;
  }

  const host = url.hostname.replace(/^www\.|^m\./, '');
  let candidate: string | null = null;

  if (host === 'youtu.be') {
    candidate = url.pathname.split('/')[1] ?? null;
  } else if (host.endsWith('youtube.com') || host.endsWith('youtube-nocookie.com')) {
    const fromQuery = url.searchParams.get('v');
    if (fromQuery) {
      candidate = fromQuery;
    } else {
      const match = url.pathname.match(/^\/(?:embed|shorts|live|v)\/([^/?#]+)/);
      candidate = match?.[1] ?? null;
    }
  }

  return candidate && idPattern.test(candidate) ? candidate : null;
}

/** 2413 -> "40:13", 3725 -> "1:02:05" */
export function formatDuration(totalSeconds: number): string {
  const hours = Math.floor(totalSeconds / 3600);
  const minutes = Math.floor((totalSeconds % 3600) / 60);
  const seconds = Math.floor(totalSeconds % 60);
  const pad = (value: number) => String(value).padStart(2, '0');
  return hours > 0 ? `${hours}:${pad(minutes)}:${pad(seconds)}` : `${minutes}:${pad(seconds)}`;
}

export function formatSize(width: number | null, height: number | null): string {
  return width && height ? `${width}×${height}` : 'size unknown';
}
