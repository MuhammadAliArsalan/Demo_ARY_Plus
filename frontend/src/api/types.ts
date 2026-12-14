/**
 * Mirrors the backend view models in backend/AryPlus.Api/ViewModel exactly (camelCase JSON).
 *
 * To check these against the live OpenAPI document, run the API in Development and then
 * `npm run gen:api`. That writes src/api/schema.gen.ts; compare it with this file, or switch the
 * aliases below to `components['schemas'][...]` from the generated file.
 */

export type VideoType = 'hls' | 'youtube' | 'mp4';

export interface ImageDto {
  url: string;
  width: number | null;
  height: number | null;
}

export interface VideoDto {
  url: string;
  type: VideoType;
}

export interface GenreDto {
  id: string;
  title: string;
  description: string | null;
  image: ImageDto | null;
}

export interface SeriesImagesDto {
  poster: ImageDto | null;
  coverMobile: ImageDto | null;
  coverDesktop: ImageDto | null;
  coverBig: ImageDto | null;
  coverExtra: ImageDto | null;
  logo: ImageDto | null;
}

export interface SeriesVideosDto {
  trailer: VideoDto | null;
  stream: VideoDto | null;
  ost: VideoDto | null;
  youtube: VideoDto | null;
}

export interface SeriesDto {
  id: string;
  title: string;
  description: string | null;
  cast: string[];
  genres: GenreDto[];
  images: SeriesImagesDto;
  videos: SeriesVideosDto;
  streamUrl: string | null;
  youtubeUrl: string | null;
  adsTag: string | null;
  drmEnabled: boolean;
  isLive: boolean;
  episodeCount: number;
  episodeSortOrder: 'asc' | 'desc' | string;
  seriesType: string | null;
  day: string | null;
  time: string | null;
  releaseDate: string | null;
  duration: string | null;
  spriteUrl: string | null;
}

export interface EpisodeDto {
  id: string;
  number: number | null;
  title: string;
  thumbnail: ImageDto | null;
  video: VideoDto | null;
  durationSeconds: number | null;
  drmEnabled: boolean;
  adsTag: string | null;
  spriteUrl: string | null;
  nextEpisodeId: string | null;
}

export interface EpisodePageDto {
  items: EpisodeDto[];
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
  hasNextPage: boolean;
  hasPreviousPage: boolean;
  sort: 'asc' | 'desc' | string;
}

/** One entry of GET /api/series/lov (ShowListItemDto). */
export interface ShowListItem {
  id: string;
  name: string;
}

/** RFC 7807 body our API returns on errors. */
export interface ProblemDetails {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  instance?: string;
}
