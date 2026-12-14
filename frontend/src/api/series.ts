import { getJson } from './client';
import type { EpisodePageDto, SeriesDto, ShowListItem } from './types';

/** Show picker list, sorted by name. The response header X-LOV-Source says "upstream" or "fallback". */
export function getShowList(signal?: AbortSignal): Promise<ShowListItem[]> {
  return getJson<ShowListItem[]>('/api/series/lov', signal);
}

export function getSeries(id: string, signal?: AbortSignal): Promise<SeriesDto> {
  return getJson<SeriesDto>(`/api/series/${encodeURIComponent(id)}`, signal);
}

export function getEpisodes(
  seriesId: string,
  page: number,
  sort: 'asc' | 'desc',
  signal?: AbortSignal,
): Promise<EpisodePageDto> {
  const query = new URLSearchParams({ page: String(page), sort });
  return getJson<EpisodePageDto>(`/api/series/${encodeURIComponent(seriesId)}/episodes?${query}`, signal);
}
