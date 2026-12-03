import { useId } from 'react';
import { extractYoutubeId } from '../lib/media';
import styles from './VideoPlayer.module.css';

export interface YouTubeEmbedProps {
  label: string;
  title: string;
  /** Full YouTube URL or a bare video ID. */
  value: string;
}

export function YouTubeEmbed({ label, title, value }: YouTubeEmbedProps) {
  const captionId = useId();
  const videoId = extractYoutubeId(value);

  return (
    <figure className={styles.player} aria-labelledby={captionId}>
      <figcaption id={captionId} className={styles.caption}>
        <span className={styles.label}>{label}</span>
        <span className={styles.meta}>YOUTUBE</span>
      </figcaption>
      {videoId ? (
        <div className={styles.stage}>
          <iframe
            className={styles.video}
            src={`https://www.youtube-nocookie.com/embed/${videoId}`}
            title={`${label}: ${title} (YouTube)`}
            loading="lazy"
            allow="accelerometer; autoplay; clipboard-write; encrypted-media; gyroscope; picture-in-picture; web-share"
            referrerPolicy="strict-origin-when-cross-origin"
            allowFullScreen
          />
        </div>
      ) : (
        <div className={`${styles.stage} ${styles.notice}`} role="note">
          <p>“{value}” isn't a recognisable YouTube URL or video ID.</p>
        </div>
      )}
    </figure>
  );
}
