import { useRef, useState } from 'react';
import type { EpisodeDto } from '../api/types';
import { useEpisodes } from '../hooks/useEpisodes';
import { formatDuration } from '../lib/media';
import { SmartImage } from './SmartImage';
import { VideoPlayer } from './VideoPlayer';
import styles from './EpisodesSection.module.css';

export interface EpisodesSectionProps {
  seriesId: string;
  seriesTitle: string;
  episodeCount: number;
  defaultSort: string;
}

export function EpisodesSection({ seriesId, seriesTitle, episodeCount, defaultSort }: EpisodesSectionProps) {
  const [sort, setSort] = useState<'asc' | 'desc'>(defaultSort === 'asc' ? 'asc' : 'desc');
  const [selected, setSelected] = useState<EpisodeDto | null>(null);
  const playerRef = useRef<HTMLDivElement>(null);
  const { items, totalItems, loading, error, notImplemented, hasNextPage, loadMore, retry } = useEpisodes(seriesId, sort);

  const countLabel = `${episodeCount} ${episodeCount === 1 ? 'episode' : 'episodes'}`;

  const selectEpisode = (episode: EpisodeDto) => {
    setSelected(episode);
    // Wait for the player to render, then bring it into view and focus its caption region.
    requestAnimationFrame(() => {
      playerRef.current?.scrollIntoView({ behavior: 'smooth', block: 'start' });
      playerRef.current?.focus({ preventScroll: true });
    });
  };

  return (
    <section className="section" aria-labelledby="episodes-heading">
      <div className={styles.header}>
        <h2 id="episodes-heading" className="section-title">
          Episodes <span className={styles.count}>{totalItems ?? episodeCount}</span>
        </h2>
        {!notImplemented && (
          <button
            type="button"
            className="button button-ghost"
            onClick={() => setSort((value) => (value === 'desc' ? 'asc' : 'desc'))}
            aria-label={`Sort episodes: currently ${sort === 'desc' ? 'newest first' : 'oldest first'}`}
          >
            {sort === 'desc' ? 'Newest first' : 'Oldest first'} ⇅
          </button>
        )}
      </div>

      {notImplemented && (
        <div className={styles.placeholder} role="note">
          <p className={styles.placeholderTitle}>{countLabel}</p>
          <p>The episode list isn't available from the API yet.</p>
        </div>
      )}

      {selected && (
        <div ref={playerRef} className={styles.nowPlaying} tabIndex={-1}>
          {selected.video ? (
            <VideoPlayer
              key={selected.id}
              label={`Now playing: ${selected.title}`}
              title={seriesTitle}
              video={selected.video}
              poster={selected.thumbnail}
              drmEnabled={selected.drmEnabled}
              adsTag={selected.adsTag}
            />
          ) : (
            <p className={styles.placeholder}>This episode has no playable video.</p>
          )}
        </div>
      )}

      {!notImplemented && (
        <ol className={styles.grid}>
          {items.map((episode) => {
            const isSelected = selected?.id === episode.id;
            return (
              <li key={episode.id}>
                <button
                  type="button"
                  className={styles.card}
                  aria-current={isSelected ? 'true' : undefined}
                  onClick={() => selectEpisode(episode)}
                  disabled={!episode.video}
                >
                  <span className={styles.thumbWrap}>
                    <SmartImage
                      image={episode.thumbnail}
                      alt={`${seriesTitle} ${episode.title} thumbnail`}
                      fallbackWidth={320}
                      fallbackHeight={180}
                      imgClassName={styles.thumb}
                    />
                    {episode.durationSeconds !== null && (
                      <span className={styles.duration}>{formatDuration(episode.durationSeconds)}</span>
                    )}
                  </span>
                  <span className={styles.cardTitle}>{episode.title}</span>
                  {episode.drmEnabled && <span className="badge">DRM</span>}
                </button>
              </li>
            );
          })}
          {loading &&
            Array.from({ length: items.length === 0 ? 4 : 2 }, (_, index) => (
              <li key={`skeleton-${index}`} aria-hidden="true">
                <div className={`skeleton ${styles.skeletonCard}`} />
              </li>
            ))}
        </ol>
      )}

      {error && !notImplemented && (
        <div className="inline-error" role="alert">
          <p>Couldn't load episodes: {error.message}</p>
          <button type="button" className="button" onClick={retry}>
            Retry
          </button>
        </div>
      )}

      {hasNextPage && !loading && !error && (
        <div className={styles.more}>
          <button type="button" className="button" onClick={loadMore}>
            Load more episodes
          </button>
        </div>
      )}
      {loading && <p className="visually-hidden" role="status">Loading episodes…</p>}
    </section>
  );
}
