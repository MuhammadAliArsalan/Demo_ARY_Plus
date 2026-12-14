import { useEffect } from 'react';
import { useNavigate } from 'react-router-dom';
import { ShowPicker } from '../components/ShowPicker';
import { useShowList } from '../hooks/useShowList';
import styles from './HomePage.module.css';

export function HomePage() {
  const navigate = useNavigate();
  const { shows, loading, error, retry } = useShowList();

  useEffect(() => {
    document.title = 'All shows · ARY Plus';
  }, []);

  const openShow = (id: string) => navigate(`/series/${id}`);

  return (
    <main className={`page container ${styles.home}`}>
      <h1 className={styles.title}>Pick an ARY drama</h1>
      <p className="muted">Search the list, then choose a show to open its page.</p>

      <div className={styles.pickerArea} aria-busy={loading}>
        {loading && (
          <ShowPicker shows={[]} onSelect={() => {}} label="Show" placeholder="Loading shows…" disabled />
        )}

        {!loading && error && (
          <div className="inline-error" role="alert">
            <p>Couldn't load the list of shows. {error.message}</p>
            <button type="button" className="button" onClick={retry}>
              Retry
            </button>
          </div>
        )}

        {!loading && !error && shows && shows.length === 0 && (
          <p className="muted" role="status">
            No shows are available right now.
          </p>
        )}

        {!loading && !error && shows && shows.length > 0 && (
          <>
            <ShowPicker shows={shows} onSelect={openShow} label="Show" />
            <p className="muted small">
              {shows.length} {shows.length === 1 ? 'show' : 'shows'}
            </p>
          </>
        )}
      </div>
    </main>
  );
}
