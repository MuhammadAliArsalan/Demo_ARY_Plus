import { useEffect, useState, type CSSProperties } from 'react';
import type { ImageDto } from '../api/types';
import { ENABLE_IMAGE_PROXY, imageProxyUrl } from '../config';
import styles from './SmartImage.module.css';

type Stage = 'direct' | 'proxy' | 'failed';

export interface ImageSource {
  /** Media query, e.g. "(min-width: 768px)". */
  media: string;
  image: ImageDto | null;
}

export interface SmartImageProps {
  image: ImageDto | null | undefined;
  alt: string;
  /** Used for width/height when the DTO has no size (the filename had no "WxH"). */
  fallbackWidth: number;
  fallbackHeight: number;
  /** Defaults to "lazy". Use "eager" only for the hero. */
  loading?: 'lazy' | 'eager';
  fetchPriority?: 'high' | 'low' | 'auto';
  /** Art-direction sources rendered in a <picture> before the <img>. */
  sources?: ImageSource[];
  className?: string;
  imgClassName?: string;
  /** Small slot (e.g. an icon): the placeholder shows only a glyph. */
  compact?: boolean;
  /** Called once the image finally fails (after the proxy retry). */
  onFinalError?: () => void;
}

/**
 * <img> with a two-step fallback:
 *   1. Direct load from the absolute URL our API returned. referrerPolicy="no-referrer" because
 *      images.aryplus.tv answers 403 to any Referer other than aryplus.tv.
 *   2. If that fails and the image proxy is enabled, retry once through our /api/image.
 *   3. Otherwise show a placeholder with the same aspect ratio.
 */
export function SmartImage({
  image,
  alt,
  fallbackWidth,
  fallbackHeight,
  loading = 'lazy',
  fetchPriority,
  sources,
  className,
  imgClassName,
  compact = false,
  onFinalError,
}: SmartImageProps) {
  const url = image?.url ?? null;
  const [stage, setStage] = useState<Stage>(url ? 'direct' : 'failed');

  // Reset when the URL changes (e.g. navigating to another series).
  useEffect(() => {
    setStage(url ? 'direct' : 'failed');
  }, [url]);

  const width = image?.width ?? fallbackWidth;
  const height = image?.height ?? fallbackHeight;

  if (!url || stage === 'failed') {
    const placeholderStyle: CSSProperties = { aspectRatio: `${width} / ${height}` };
    return (
      <div
        className={[styles.placeholder, compact && styles.compact, className, imgClassName].filter(Boolean).join(' ')}
        style={placeholderStyle}
        role="img"
        aria-label={`${alt} (image unavailable)`}
      >
        <svg aria-hidden="true" viewBox="0 0 24 24" width="28" height="28">
          <path
            fill="currentColor"
            d="M21 5v14H3V5h18m0-2H3a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h18a2 2 0 0 0 2-2V5a2 2 0 0 0-2-2zm-7.14 8.86-3 3.87L8.71 13.1 6 17h12l-4.14-5.14z"
          />
        </svg>
        <span className={styles.placeholderText}>Image unavailable</span>
      </div>
    );
  }

  const resolve = (sourceUrl: string) => (stage === 'proxy' ? imageProxyUrl(sourceUrl) : sourceUrl);

  const handleError = () => {
    if (stage === 'direct' && ENABLE_IMAGE_PROXY) {
      setStage('proxy');
      return;
    }
    setStage('failed');
    onFinalError?.();
  };

  const img = (
    <img
      key={stage}
      src={resolve(url)}
      alt={alt}
      width={width}
      height={height}
      loading={loading}
      decoding="async"
      fetchPriority={fetchPriority}
      referrerPolicy="no-referrer"
      className={sources ? imgClassName : [className, imgClassName].filter(Boolean).join(' ') || undefined}
      onError={handleError}
    />
  );

  if (!sources || sources.length === 0) {
    return img;
  }

  return (
    <picture className={className}>
      {sources.map((source) =>
        source.image ? (
          <source
            key={`${stage}-${source.media}`}
            media={source.media}
            srcSet={resolve(source.image.url)}
            width={source.image.width ?? undefined}
            height={source.image.height ?? undefined}
          />
        ) : null,
      )}
      {img}
    </picture>
  );
}
