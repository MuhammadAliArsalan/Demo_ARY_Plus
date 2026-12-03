import { getJson } from './client';
import type { EpisodePageDto, SeriesDto } from './types';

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
