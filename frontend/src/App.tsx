import { Link, Navigate, Route, Routes } from 'react-router-dom';
import { SAMPLE_SERIES_ID } from './config';
import { SeriesPage } from './pages/SeriesPage';

export function App() {
  return (
    <>
      <a className="skip-link" href="#main-content">
        Skip to content
      </a>
      <nav className="topbar" aria-label="Primary">
        <div className="container topbar-inner">
          <Link to={`/series/${SAMPLE_SERIES_ID}`} className="brand">
            ARY<span>Plus</span> <small>series viewer</small>
          </Link>
        </div>
      </nav>
      <div id="main-content">
        <Routes>
          <Route path="/" element={<Navigate to={`/series/${SAMPLE_SERIES_ID}`} replace />} />
          <Route path="/series/:id" element={<SeriesPage />} />
          <Route path="*" element={<NotFound />} />
        </Routes>
      </div>
    </>
  );
}

function NotFound() {
  return (
    <main className="page container error-state">
      <h1>Page not found</h1>
      <Link className="button" to={`/series/${SAMPLE_SERIES_ID}`}>
        Open the sample series
      </Link>
    </main>
  );
}
