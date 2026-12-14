import { Link, Route, Routes } from 'react-router-dom';
import { HomePage } from './pages/HomePage';
import { SeriesPage } from './pages/SeriesPage';

export function App() {
  return (
    <>
      <a className="skip-link" href="#main-content">
        Skip to content
      </a>
      <nav className="topbar" aria-label="Primary">
        <div className="container topbar-inner">
          <Link to="/" className="brand">
            ARY<span>Plus</span> <small>series viewer</small>
          </Link>
        </div>
      </nav>
      <div id="main-content">
        <Routes>
          <Route path="/" element={<HomePage />} />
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
      <Link className="button" to="/">
        ← All shows
      </Link>
    </main>
  );
}
