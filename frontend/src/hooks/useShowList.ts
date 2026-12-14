import { useCallback, useEffect, useState } from 'react';
import { getShowList } from '../api/series';
import type { ShowListItem } from '../api/types';

export interface UseShowListResult {
  shows: ShowListItem[] | null;
  loading: boolean;
  error: Error | null;
  retry: () => void;
}

// Module-level cache: the list is fetched once per page load and shared by every picker,
// so going back to "/" or switching shows never refetches it.
let cachedShows: ShowListItem[] | null = null;
let pendingRequest: Promise<ShowListItem[]> | null = null;

function loadShowList(): Promise<ShowListItem[]> {
  if (!pendingRequest) {
    // Not tied to a component's AbortSignal: the request is shared, so one unmount must not cancel it for others.
    pendingRequest = getShowList()
      .then((shows) => {
        cachedShows = shows;
        return shows;
      })
      .finally(() => {
        pendingRequest = null;
      });
  }
  return pendingRequest;
}

export function useShowList(): UseShowListResult {
  const [shows, setShows] = useState<ShowListItem[] | null>(cachedShows);
  const [loading, setLoading] = useState(cachedShows === null);
  const [error, setError] = useState<Error | null>(null);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    if (cachedShows) {
      setShows(cachedShows);
      setLoading(false);
      return;
    }

    let active = true;
    setLoading(true);
    setError(null);

    loadShowList()
      .then((result) => {
        if (active) {
          setShows(result);
          setLoading(false);
        }
      })
      .catch((caught: unknown) => {
        if (active) {
          setError(caught instanceof Error ? caught : new Error(String(caught)));
          setLoading(false);
        }
      });

    return () => {
      active = false;
    };
  }, [attempt]);

  const retry = useCallback(() => setAttempt((value) => value + 1), []);

  return { shows, loading, error, retry };
}
