import Hls, { type Level } from 'hls.js';
import { useEffect, useId, useRef, useState, type ChangeEvent } from 'react';
import type { ImageDto, VideoDto } from '../api/types';
import { ENABLE_ADS, ENABLE_STREAM_PROXY, streamProxyUrl } from '../config';
import { loadImaSdk, playPreroll } from '../lib/ima';
import { SmartImage } from './SmartImage';
import styles from './VideoPlayer.module.css';

type Status = 'loading' | 'ready' | 'error' | 'unsupported';
type Route = 'direct' | 'proxy';

interface QualityOption {
  index: number;
  label: string;
}

export interface VideoPlayerProps {
  /** Visible label, e.g. "Trailer" or "Watch". */
  label: string;
  /** Series title, used for accessible names. */
  title: string;
  /** hls or mp4. YouTube videos go through <YouTubeEmbed>. */
  video: VideoDto;
  poster?: ImageDto | null;
  drmEnabled?: boolean;
  /** VMAP tag for a pre-roll. Only used when VITE_ENABLE_ADS=true. */
  adsTag?: string | null;
}

function buildQualityOptions(levels: Level[]): QualityOption[] {
  const options = levels.map((level, index) => {
    const label = level.height ? `${level.height}p` : `${Math.round(level.bitrate / 1000)} kbps`;
    return { index, label, height: level.height || 0, bitrate: level.bitrate };
  });
  options.sort((a, b) => b.height - a.height || b.bitrate - a.bitrate);
  return options.map(({ index, label }) => ({ index, label }));
}

/**
 * HLS/MP4 player.
 *  - hls.js where Hls.isSupported(); native HLS on Safari/iOS; native <video> for mp4.
 *  - The manifest loads on mount (to build the quality list); segments load only after "Play".
 *  - Direct playback first. On a network/CORS failure it retries once through /api/stream,
 *    then shows an error with a Retry button.
 *  - The Hls instance is destroyed on unmount and whenever the source changes.
 * Parents should pass `key={video.url}` so a new video gets a fresh player.
 */
export function VideoPlayer({ label, title, video, poster, drmEnabled = false, adsTag }: VideoPlayerProps) {
  const videoRef = useRef<HTMLVideoElement>(null);
  const adContainerRef = useRef<HTMLDivElement>(null);
  const hlsRef = useRef<Hls | null>(null);
  const manifestReadyRef = useRef(false);
  const segmentLoadingStartedRef = useRef(false);
  const playRequestedRef = useRef(false);
  const adsPlayedRef = useRef(false);

  const [route, setRoute] = useState<Route>('direct');
  const [attempt, setAttempt] = useState(0);
  const [status, setStatus] = useState<Status>('loading');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [started, setStarted] = useState(false);
  const [buffering, setBuffering] = useState(false);
  const [adPlaying, setAdPlaying] = useState(false);
  const [qualityOptions, setQualityOptions] = useState<QualityOption[]>([]);
  const [selectedLevel, setSelectedLevel] = useState(-1);
  const [activeLevel, setActiveLevel] = useState<number | null>(null);

  const captionId = useId();
  const qualityId = useId();
  const adsEnabled = ENABLE_ADS && Boolean(adsTag);
  const sourceUrl = route === 'proxy' ? streamProxyUrl(video.url) : video.url;

  // Preload the IMA SDK so the ad request can start inside the Play click.
  useEffect(() => {
    if (adsEnabled) {
      loadImaSdk().catch(() => undefined);
    }
  }, [adsEnabled]);

  // Attach the source. Re-runs when switching to the proxy route or on Retry.
  useEffect(() => {
    const element = videoRef.current;
    if (drmEnabled || !element) {
      return;
    }

    setStatus('loading');
    setErrorMessage(null);
    setQualityOptions([]);
    setSelectedLevel(-1);
    setActiveLevel(null);
    manifestReadyRef.current = false;
    segmentLoadingStartedRef.current = false;

    const failOrFallback = (reason: string, canRetryViaProxy: boolean) => {
      if (route === 'direct' && canRetryViaProxy && ENABLE_STREAM_PROXY) {
        console.warn(`[player:${label}] direct playback failed (${reason}); retrying through /api/stream`);
        setRoute('proxy');
        return;
      }
      console.error(`[player:${label}] playback failed via ${route}: ${reason}`);
      setStatus('error');
      setErrorMessage(reason);
      setBuffering(false);
    };

    const isHls = video.type === 'hls';

    if (isHls && Hls.isSupported()) {
      const hls = new Hls({ autoStartLoad: false, enableWorker: true });
      hlsRef.current = hls;
      let mediaRecoveryUsed = false;

      hls.on(Hls.Events.MANIFEST_PARSED, (_event, data) => {
        manifestReadyRef.current = true;
        setQualityOptions(buildQualityOptions(data.levels));
        setStatus('ready');
        if (playRequestedRef.current) {
          segmentLoadingStartedRef.current = true;
          hls.startLoad(-1);
          element.play().catch(() => undefined);
        }
      });

      hls.on(Hls.Events.LEVEL_SWITCHED, (_event, data) => setActiveLevel(data.level));

      hls.on(Hls.Events.ERROR, (_event, data) => {
        if (!data.fatal) {
          return;
        }
        if (data.type === Hls.ErrorTypes.NETWORK_ERROR) {
          hls.destroy();
          hlsRef.current = null;
          failOrFallback(`Network error (${data.details})`, true);
          return;
        }
        if (data.type === Hls.ErrorTypes.MEDIA_ERROR && !mediaRecoveryUsed) {
          mediaRecoveryUsed = true;
          hls.recoverMediaError();
          return;
        }
        hls.destroy();
        hlsRef.current = null;
        failOrFallback(`Playback error (${data.details})`, false);
      });

      hls.loadSource(sourceUrl);
      hls.attachMedia(element);

      return () => {
        hls.destroy();
        if (hlsRef.current === hls) {
          hlsRef.current = null;
        }
      };
    }

    const supportsNativeHls = element.canPlayType('application/vnd.apple.mpegurl') !== '';
    if (isHls && !supportsNativeHls) {
      setStatus('unsupported');
      setErrorMessage('This browser cannot play HLS video.');
      return;
    }

    // Native path: HLS on Safari/iOS, or progressive MP4 anywhere.
    const handleLoadedMetadata = () => {
      manifestReadyRef.current = true;
      setStatus('ready');
    };
    const handleError = () => {
      const mediaError = element.error;
      // Native players report CORS/403/unreachable sources as NETWORK (2) or SRC_NOT_SUPPORTED (4).
      const looksLikeNetwork = !mediaError || mediaError.code === 2 || mediaError.code === 4;
      failOrFallback(mediaError?.message || 'The video could not be loaded.', looksLikeNetwork);
    };

    element.addEventListener('loadedmetadata', handleLoadedMetadata);
    element.addEventListener('error', handleError);
    element.preload = 'metadata';
    element.src = sourceUrl;
    if (playRequestedRef.current) {
      element.play().catch(() => undefined);
    }

    return () => {
      element.removeEventListener('loadedmetadata', handleLoadedMetadata);
      element.removeEventListener('error', handleError);
      element.removeAttribute('src');
      element.load();
    };
    // `route` and `label` are read inside failOrFallback; `route` is already reflected in sourceUrl.
  }, [sourceUrl, attempt, drmEnabled, video.type]);

  // Buffering spinner state.
  useEffect(() => {
    const element = videoRef.current;
    if (!element) {
      return;
    }
    const onWaiting = () => setBuffering(true);
    const onPlaying = () => setBuffering(false);
    const onPause = () => setBuffering(false);
    element.addEventListener('waiting', onWaiting);
    element.addEventListener('playing', onPlaying);
    element.addEventListener('canplay', onPlaying);
    element.addEventListener('pause', onPause);
    return () => {
      element.removeEventListener('waiting', onWaiting);
      element.removeEventListener('playing', onPlaying);
      element.removeEventListener('canplay', onPlaying);
      element.removeEventListener('pause', onPause);
    };
  }, []);

  const handleStart = async () => {
    const element = videoRef.current;
    if (!element) {
      return;
    }

    playRequestedRef.current = true;
    setStarted(true);
    setBuffering(true);

    const hls = hlsRef.current;
    if (hls && manifestReadyRef.current && !segmentLoadingStartedRef.current) {
      segmentLoadingStartedRef.current = true;
      hls.startLoad(-1);
    }

    if (adsEnabled && adsTag && adContainerRef.current && !adsPlayedRef.current) {
      adsPlayedRef.current = true;
      setAdPlaying(true);
      await playPreroll({ adTagUrl: adsTag, adContainer: adContainerRef.current, video: element });
      setAdPlaying(false);
    }

    try {
      await element.play();
    } catch (error) {
      // NotAllowedError (autoplay policy) or AbortError (source swapped); the user can press play again.
      console.debug(`[player:${label}] play() was interrupted`, error);
      setBuffering(false);
    }
  };

  const handleRetry = () => {
    setRoute('direct');
    setAttempt((value) => value + 1);
  };

  const handleQualityChange = (event: ChangeEvent<HTMLSelectElement>) => {
    const level = Number(event.target.value);
    setSelectedLevel(level);
    if (hlsRef.current) {
      hlsRef.current.currentLevel = level;
    }
  };

  if (drmEnabled) {
    return (
      <figure className={styles.player} aria-labelledby={captionId}>
        <figcaption id={captionId} className={styles.caption}>
          <span className={styles.label}>{label}</span>
        </figcaption>
        <div className={`${styles.stage} ${styles.notice}`} role="note">
          <p>This video is DRM-protected. DRM playback isn't supported in this app.</p>
        </div>
      </figure>
    );
  }

  const activeLabel = qualityOptions.find((option) => option.index === activeLevel)?.label;
  const showSpinner = status === 'loading' || (started && buffering && !adPlaying);
  const isBroken = status === 'error' || status === 'unsupported';

  return (
    <figure className={styles.player} aria-labelledby={captionId}>
      <figcaption id={captionId} className={styles.caption}>
        <span className={styles.label}>{label}</span>
        <span className={styles.meta}>
          {video.type.toUpperCase()}
          {route === 'proxy' && <span className={styles.via}> · via proxy</span>}
        </span>
      </figcaption>

      <div className={styles.stage}>
        <video
          ref={videoRef}
          className={styles.video}
          controls={started && !adPlaying}
          playsInline
          aria-label={`${label}: ${title}`}
        />

        {!started && !isBroken && (
          <button type="button" className={styles.posterButton} onClick={handleStart} aria-label={`Play ${label}: ${title}`}>
            <SmartImage
              image={poster}
              alt={`${title} – ${label} poster`}
              fallbackWidth={1280}
              fallbackHeight={720}
              className={styles.poster}
              imgClassName={styles.posterImg}
            />
            <span className={styles.playIcon} aria-hidden="true" />
          </button>
        )}

        <div
          ref={adContainerRef}
          className={styles.adContainer}
          data-active={adPlaying || undefined}
          aria-hidden={!adPlaying}
        />

        {showSpinner && !isBroken && (
          <div className={styles.spinnerWrap} role="status" aria-live="polite">
            <span className={styles.spinner} aria-hidden="true" />
            <span className="visually-hidden">Loading {label}…</span>
          </div>
        )}

        {isBroken && (
          <div className={styles.errorOverlay} role="alert">
            <p className={styles.errorTitle}>Couldn't play the {label.toLowerCase()}.</p>
            {errorMessage && <p className={styles.errorDetail}>{errorMessage}</p>}
            {status === 'error' && (
              <button type="button" className="button" onClick={handleRetry}>
                Retry
              </button>
            )}
          </div>
        )}
      </div>

      {qualityOptions.length > 1 && !isBroken && (
        <div className={styles.toolbar}>
          <label htmlFor={qualityId}>Quality</label>
          <select id={qualityId} className={styles.select} value={selectedLevel} onChange={handleQualityChange}>
            <option value={-1}>Auto{selectedLevel === -1 && activeLabel ? ` (${activeLabel})` : ''}</option>
            {qualityOptions.map((option) => (
              <option key={option.index} value={option.index}>
                {option.label}
              </option>
            ))}
          </select>
        </div>
      )}
    </figure>
  );
}
