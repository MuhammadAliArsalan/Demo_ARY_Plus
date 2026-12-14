import { useEffect, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import type { SeriesDto, VideoDto } from '../api/types';
import { EpisodesSection } from '../components/EpisodesSection';
import { MediaGallery } from '../components/MediaGallery';
import { ShowPicker } from '../components/ShowPicker';
import { SmartImage } from '../components/SmartImage';
import { ErrorState, SeriesSkeleton } from '../components/StatusViews';
import { VideoPlayer } from '../components/VideoPlayer';
import { YouTubeEmbed } from '../components/YouTubeEmbed';
import { useSeries } from '../hooks/useSeries';
import { useShowList } from '../hooks/useShowList';
import styles from './SeriesPage.module.css';

export function SeriesPage() {
  const { id = '' } = useParams();

  return (
    <>
      <SeriesHeader currentId={id.toLowerCase()} />
      {/* Keyed by ID: switching shows unmounts the old content, which aborts its requests and
          resets the video players and the episode list. */}
      <SeriesContent key={id} id={id} />
    </>
  );
}

/** "← All shows" plus a compact picker to switch shows without going back. */
function SeriesHeader({ currentId }: { currentId: string }) {
  const navigate = useNavigate();
  const { shows, loading, error } = useShowList();

  return (
    <div className={styles.subnav}>
      <div className={`container ${styles.subnavInner}`}>
        <Link to="/" className={styles.backLink}>
          ← All shows
        </Link>
        {!error && (
          <ShowPicker
            shows={shows ?? []}
            selectedId={currentId}
            onSelect={(nextId) => navigate(`/series/${nextId}`)}
            label="Switch show"
            hideLabel
            placeholder={loading ? 'Loading shows…' : 'Switch show…'}
            disabled={loading}
            compact
          />
        )}
      </div>
    </div>
  );
}

function SeriesContent({ id }: { id: string }) {
  const { data, loading, error, reload } = useSeries(id);

  useEffect(() => {
    document.title = data ? `${data.title} · ARY Plus` : 'ARY Plus Series';
  }, [data]);

  if (loading && !data) {
    return <SeriesSkeleton />;
  }
  if (error || !data) {
    return <ErrorState error={error} onRetry={reload} />;
  }
  return <SeriesView series={data} />;
}

function SeriesView({ series }: { series: SeriesDto }) {
  const { images, videos } = series;
  const [logoFailed, setLogoFailed] = useState(false);
  const showLogo = Boolean(images.logo) && !logoFailed;

  return (
    <main className="page">
      {/* Hero: coverMobile below 768px, coverDesktop at 768px and wider. Not lazy. */}
      <header className={styles.hero}>
        <SmartImage
          image={images.coverMobile ?? images.coverDesktop}
          sources={[{ media: '(min-width: 768px)', image: images.coverDesktop }]}
          alt={`${series.title} cover art`}
          fallbackWidth={1240}
          fallbackHeight={1748}
          loading="eager"
          fetchPriority="high"
          className={styles.heroMedia}
          imgClassName={styles.heroImg}
        />
        <div className={styles.heroShade} aria-hidden="true" />
        <div className={`container ${styles.heroContent}`}>
          <h1 className={styles.heroTitle}>
            {showLogo ? (
              <SmartImage
                image={images.logo}
                alt={series.title}
                fallbackWidth={480}
                fallbackHeight={200}
                imgClassName={styles.logo}
                onFinalError={() => setLogoFailed(true)}
              />
            ) : (
              series.title
            )}
          </h1>
          <Badges series={series} />
          {(videos.stream || videos.trailer) && (
            <a className="button" href="#videos">
              ▶ Watch now
            </a>
          )}
        </div>
      </header>

      <div className={`container ${styles.details}`}>
        <SmartImage
          image={images.poster}
          alt={`${series.title} poster`}
          fallbackWidth={280}
          fallbackHeight={400}
          className={styles.posterCard}
          imgClassName={styles.posterImg}
        />

        <section className={styles.info} aria-labelledby="about-heading">
          <h2 id="about-heading" className={styles.infoTitle}>
            {series.title}
          </h2>
          {series.description && <p className={styles.description}>{series.description}</p>}
          <Schedule series={series} />

          {series.cast.length > 0 && (
            <div className={styles.group}>
              <h3 className={styles.groupTitle}>Cast</h3>
              <ul className="chips">
                {series.cast.map((name) => (
                  <li key={name} className="chip">
                    {name}
                  </li>
                ))}
              </ul>
            </div>
          )}

          {series.genres.length > 0 && (
            <div className={styles.group}>
              <h3 className={styles.groupTitle}>Genres</h3>
              <ul className="chips">
                {series.genres.map((genre) => (
                  <li key={genre.id} className="chip chip-icon" title={genre.description ?? undefined}>
                    <SmartImage
                      image={genre.image}
                      alt=""
                      fallbackWidth={24}
                      fallbackHeight={24}
                      compact
                      imgClassName={styles.genreIcon}
                    />
                    {genre.title}
                  </li>
                ))}
              </ul>
            </div>
          )}
        </section>
      </div>

      {images.coverExtra && (
        <div className={`container ${styles.bannerWrap}`}>
          <SmartImage
            image={images.coverExtra}
            alt={`${series.title} banner`}
            fallbackWidth={570}
            fallbackHeight={270}
            className={styles.banner}
            imgClassName={styles.bannerImg}
          />
        </div>
      )}

      <div className="container">
        <section id="videos" className="section" aria-labelledby="videos-heading">
          <h2 id="videos-heading" className="section-title">
            Videos
          </h2>
          <Players series={series} />
        </section>

        <EpisodesSection
          seriesId={series.id}
          seriesTitle={series.title}
          episodeCount={series.episodeCount}
          defaultSort={series.episodeSortOrder}
        />

        <MediaGallery series={series} />
      </div>
    </main>
  );
}

function Badges({ series }: { series: SeriesDto }) {
  return (
    <ul className={`chips ${styles.badges}`} aria-label="Series facts">
      {series.isLive && <li className="badge badge-live">LIVE</li>}
      {series.seriesType && <li className="badge">{series.seriesType}</li>}
      <li className="badge">
        {series.episodeCount} {series.episodeCount === 1 ? 'Episode' : 'Episodes'}
      </li>
      {series.drmEnabled && <li className="badge">DRM</li>}
    </ul>
  );
}

function Schedule({ series }: { series: SeriesDto }) {
  const rows: Array<[string, string]> = [];
  if (series.day) rows.push(['Day', series.day]);
  if (series.time) rows.push(['Time', series.time]);
  if (series.releaseDate) rows.push(['Release date', formatDate(series.releaseDate)]);
  if (series.duration) rows.push(['Duration', series.duration]);

  if (rows.length === 0) {
    return null;
  }

  return (
    <dl className={styles.schedule}>
      {rows.map(([term, value]) => (
        <div key={term}>
          <dt>{term}</dt>
          <dd>{value}</dd>
        </div>
      ))}
    </dl>
  );
}

function formatDate(value: string): string {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? value : date.toLocaleDateString(undefined, { dateStyle: 'medium' });
}

/** Renders one player per video; each is labelled, even when two share the same URL. */
function Players({ series }: { series: SeriesDto }) {
  const { videos, images } = series;

  const players: Array<{ label: string; video: VideoDto; adsTag?: string | null }> = [];
  if (videos.trailer) players.push({ label: 'Trailer', video: videos.trailer });
  if (videos.stream) players.push({ label: 'Watch', video: videos.stream, adsTag: series.adsTag });
  if (videos.ost) players.push({ label: 'OST', video: videos.ost });
  if (videos.youtube) players.push({ label: 'YouTube', video: videos.youtube });

  if (players.length === 0) {
    return <p className="muted">No videos are available for this series.</p>;
  }

  return (
    <div className="players-grid">
      {players.map(({ label, video, adsTag }) =>
        video.type === 'youtube' ? (
          <YouTubeEmbed key={label} label={label} title={series.title} value={video.url} />
        ) : (
          <VideoPlayer
            key={`${label}:${video.url}`}
            label={label}
            title={series.title}
            video={video}
            poster={images.coverBig}
            drmEnabled={series.drmEnabled}
            adsTag={adsTag}
          />
        ),
      )}
    </div>
  );
}
