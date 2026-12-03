import { useCallback, useEffect, useRef, useState } from 'react';
import { ApiError, isAbortError } from '../api/client';
import { getEpisodes } from '../api/series';
import type { EpisodeDto } from '../api/types';

export interface UseEpisodesResult {
  items: EpisodeDto[];
  totalItems: number | null;
  loading: boolean;
  error: Error | null;
  /** True when our API answered 501: no episodes endpoint upstream. Show a placeholder. */
  notImplemented: boolean;
  hasNextPage: boolean;
  loadMore: () => void;
  retry: () => void;
}

/** Paged episode list. "Load more" appends the next page. Requests are aborted on change/unmount. */
export function useEpisodes(seriesId: string, sort: 'asc' | 'desc'): UseEpisodesResult {
  const [items, setItems] = useState<EpisodeDto[]>([]);
  const [page, setPage] = useState(1);
  const [totalItems, setTotalItems] = useState<number | null>(null);
  const [hasNextPage, setHasNextPage] = useState(false);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<Error | null>(null);
  const [notImplemented, setNotImplemented] = useState(false);
  const [attempt, setAttempt] = useState(0);
  const listKey = `${seriesId}:${sort}`;
  const lastListKey = useRef(listKey);

  // Start over when the series or sort order changes.
  if (lastListKey.current !== listKey) {
    lastListKey.current = listKey;
    setItems([]);
    setPage(1);
  }

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError(null);

    getEpisodes(seriesId, page, sort, controller.signal)
      .then((result) => {
        setItems((previous) => (page === 1 ? result.items : [...previous, ...result.items]));
        setTotalItems(result.totalItems);
        setHasNextPage(result.hasNextPage);
        setNotImplemented(false);
        setLoading(false);
      })
      .catch((caught: unknown) => {
        if (isAbortError(caught)) {
          return;
        }
        if (caught instanceof ApiError && caught.status === 501) {
          setNotImplemented(true);
        } else {
          setError(caught instanceof Error ? caught : new Error(String(caught)));
        }
        setLoading(false);
      });

    return () => controller.abort();
  }, [seriesId, sort, page, attempt]);

  const loadMore = useCallback(() => {
    if (!loading && hasNextPage) {
      setPage((value) => value + 1);
    }
  }, [loading, hasNextPage]);

  const retry = useCallback(() => setAttempt((value) => value + 1), []);

  return { items, totalItems, loading, error, notImplemented, hasNextPage, loadMore, retry };
}
