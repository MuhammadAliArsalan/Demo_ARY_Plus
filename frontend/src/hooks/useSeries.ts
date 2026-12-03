import { useCallback, useEffect, useState } from 'react';
import { isAbortError } from '../api/client';
import { getSeries } from '../api/series';
import type { SeriesDto } from '../api/types';

export interface UseSeriesResult {
  data: SeriesDto | null;
  loading: boolean;
  error: Error | null;
  reload: () => void;
}

/** Loads a series from our API. The in-flight request is aborted when `id` changes or the component unmounts. */
export function useSeries(id: string): UseSeriesResult {
  const [data, setData] = useState<SeriesDto | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<Error | null>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    const controller = new AbortController();
    setLoading(true);
    setError(null);

    getSeries(id, controller.signal)
      .then((series) => {
        setData(series);
        setLoading(false);
      })
      .catch((caught: unknown) => {
        if (isAbortError(caught)) {
          return;
        }
        setData(null);
        setError(caught instanceof Error ? caught : new Error(String(caught)));
        setLoading(false);
      });

    return () => controller.abort();
  }, [id, attempt]);

  const reload = useCallback(() => setAttempt((value) => value + 1), []);

  return { data, loading, error, reload };
}
