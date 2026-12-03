import { Link } from 'react-router-dom';
import { ApiError } from '../api/client';
import { SAMPLE_SERIES_ID } from '../config';

/** Skeleton screen matching the series page layout. */
export function SeriesSkeleton() {
  return (
    <main className="page" aria-busy="true">
      <p className="visually-hidden" role="status">
        Loading series…
      </p>
      <div className="skeleton skeleton-hero" aria-hidden="true" />
      <div className="container details-grid" aria-hidden="true">
        <div className="skeleton skeleton-poster" />
        <div className="skeleton-lines">
          <div className="skeleton skeleton-line" style={{ width: '55%', height: '2rem' }} />
          <div className="skeleton skeleton-line" />
          <div className="skeleton skeleton-line" />
          <div className="skeleton skeleton-line" style={{ width: '70%' }} />
          <div className="skeleton-chips">
            {Array.from({ length: 4 }, (_, index) => (
              <div key={index} className="skeleton skeleton-chip" />
            ))}
          </div>
        </div>
      </div>
      <div className="container players-grid" aria-hidden="true">
        <div className="skeleton skeleton-video" />
        <div className="skeleton skeleton-video" />
      </div>
    </main>
  );
}

export function ErrorState({ error, onRetry }: { error: Error | null; onRetry: () => void }) {
  const status = error instanceof ApiError ? error.status : null;
  const heading =
    status === 400
      ? 'That series ID looks wrong'
      : status === 404
        ? 'Series not found'
        : status === 504
          ? 'ARY Plus is taking too long to respond'
          : "We couldn't load this series";

  return (
    <main className="page container error-state">
      <div role="alert">
        <h1>{heading}</h1>
        <p className="muted">{error?.message ?? 'Unknown error.'}</p>
        {status !== null && <p className="muted small">HTTP {status}</p>}
      </div>
      <div className="error-actions">
        {status !== 400 && status !== 404 && (
          <button type="button" className="button" onClick={onRetry}>
            Retry
          </button>
        )}
        <Link className="button button-ghost" to={`/series/${SAMPLE_SERIES_ID}`}>
          Open the sample series
        </Link>
      </div>
    </main>
  );
}
