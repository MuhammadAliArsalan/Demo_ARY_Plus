import type { ImageDto, SeriesDto } from '../api/types';
import { formatSize } from '../lib/media';
import { SmartImage } from './SmartImage';
import styles from './MediaGallery.module.css';

interface GalleryEntry {
  field: string;
  image: ImageDto | null;
  alt: string;
}

/** Every image in the DTO, captioned with its field name and size, so you can check that each one loads. */
export function MediaGallery({ series }: { series: SeriesDto }) {
  const { images, title } = series;

  const entries: GalleryEntry[] = [
    { field: 'images.poster', image: images.poster, alt: `${title} poster` },
    { field: 'images.coverMobile', image: images.coverMobile, alt: `${title} mobile cover` },
    { field: 'images.coverDesktop', image: images.coverDesktop, alt: `${title} desktop cover` },
    { field: 'images.coverBig', image: images.coverBig, alt: `${title} big cover` },
    { field: 'images.coverExtra', image: images.coverExtra, alt: `${title} extra banner` },
    { field: 'images.logo', image: images.logo, alt: `${title} logo` },
    ...series.genres.map((genre, index) => ({
      field: `genres[${index}].image (${genre.title})`,
      image: genre.image,
      alt: `${genre.title} genre icon`,
    })),
  ];

  return (
    <section className="section" aria-labelledby="gallery-heading">
      <h2 id="gallery-heading" className="section-title">
        Media gallery
      </h2>
      <ul className={styles.grid}>
        {entries.map((entry) => (
          <li key={entry.field}>
            <figure className={styles.item}>
              <div className={styles.frame}>
                <SmartImage
                  image={entry.image}
                  alt={entry.alt}
                  fallbackWidth={400}
                  fallbackHeight={300}
                  imgClassName={styles.img}
                />
              </div>
              <figcaption className={styles.caption}>
                <code>{entry.field}</code>
                <span>{entry.image ? formatSize(entry.image.width, entry.image.height) : 'not provided'}</span>
                {entry.image && (
                  <a className={styles.link} href={entry.image.url} target="_blank" rel="noreferrer noopener">
                    Open original
                  </a>
                )}
              </figcaption>
            </figure>
          </li>
        ))}
      </ul>
    </section>
  );
}
