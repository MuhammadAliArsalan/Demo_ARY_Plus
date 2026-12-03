# ARY Plus series viewer

A .NET 9 Web API that wraps the ARY Plus API, plus a React (Vite + TypeScript) app that renders a series page with every image and video in it.

The browser only ever talks to **our** API. It never calls `be.aryplus.tv`.

```
                 dev:  Vite proxy (:5173)      compose: nginx (:8080)
                              │                          │
 browser (React) ── /api/* ───┴──────────────────────────┴──►  .NET API (:5080 / :8080)
     │                                                            │  x-api-key, retries, timeouts,
     │                                                            │  circuit breaker, 5-min cache
     │                                                            ▼
     │                                              https://be.aryplus.tv/api/series/:id
     │                                              https://be.aryplus.tv/api/v2/cdn/pg/:id
     │
     ├── images:  https://images.aryplus.tv/...   (direct, no Referer)   ─ fallback ─► /api/image?url=
     └── video:   https://vod.aryzap.com/...m3u8  (direct, CORS: *)      ─ fallback ─► /api/stream?url=
```

---

## What the upstream looks like (verified 2026-11-29)

| Topic | Finding |
|---|---|
| **Auth** | `be.aryplus.tv` returns `401 {"message":"Unauthorized Client"}` without an `x-api-key` header. The key is the public web-client key hard-coded in the aryplus.tv JS bundle. Configure it as `AryApi:ApiKey`. |
| **Image base URL** | `https://images.aryplus.tv/`. It's the `appImagePath` value in the aryplus.tv bundle config, and the site builds URLs as `` `https://images.aryplus.tv/${imagePoster}` ``. All six series images return `200 image/webp` from it. |
| **Genre images** | Same host and root: `https://images.aryplus.tv/genre-icon-13_1693676673964.jpg` returns 200. `/genre/…`, `/genres/…` and `/images/…` return 404. |
| **Hotlink protection** | `images.aryplus.tv` returns **403** for any `Referer` other than `aryplus.tv`, and **200** when there's no Referer. The frontend uses `referrerPolicy="no-referrer"` and falls back to `/api/image` (which sends no Referer). |
| **HLS** | `vod.aryzap.com` sends `Access-Control-Allow-Origin: *` on playlists and `.ts` segments, so direct playback works. `/api/stream` is a fallback only. |
| **Episodes** | `GET /api/v2/cdn/pg/{seriesId}?page=N&limit=10&sort=asc|desc`, the same call the aryplus.tv web app makes. Upstream ignores `limit` and always returns 10 per page. `/api/episodes?seriesId=` hangs, and `/api/series/{id}/episodes` returns 404. |
| **Unknown series** | `404 {"message":"Series not found"}`. Our API maps it to a 404 ProblemDetails. |

---

## Running locally

Prerequisites: .NET SDK 9, Node 20+ (tested on 22).

### 1. API

```bash
cd backend/AryPlus.Api
dotnet run            # http://localhost:5080
```

`appsettings.Development.json` already has the `x-api-key`. In other environments, set `AryApi__ApiKey`.

- API reference (Scalar): http://localhost:5080/scalar/v1 (Development only)
- OpenAPI JSON: http://localhost:5080/openapi/v1.json
- Health: http://localhost:5080/health

### 2. Frontend

```bash
cd frontend
cp .env.example .env.local   # optional; the defaults work
npm install
npm run dev                  # http://localhost:5173  ->  redirects to /series/6aabeb956ff05a2ba20dc641
```

Vite forwards `/api` to `http://localhost:5080`, so the browser stays same-origin.

### 3. Regenerate the API types (optional)

With the API running in Development:

```bash
cd frontend
npm run gen:api     # writes src/api/schema.gen.ts from /openapi/v1.json
```

`src/api/types.ts` is hand-written to mirror the C# view models. Use the generated file to check for drift.

### Docker Compose

```bash
cp .env.example .env
docker compose up --build    # http://localhost:8080
```

- `backend`: multi-stage .NET image, port 8080, not published to the host.
- `frontend`: Vite build served by nginx. nginx proxies `/api` and `/health` to the backend, so production needs no CORS setup.

---

## Configuration

### Backend (`appsettings.json`; any key can be overridden with an env var, e.g. `AryApi__CacheMinutes=1`)

| Key | Default | Notes |
|---|---|---|
| `AryApi:BaseUrl` | `https://be.aryplus.tv` | Required, must be a URL. |
| `AryApi:ApiKey` | *(empty; set in Development)* | **Required.** Sent as `x-api-key`. Startup fails validation if it's empty. |
| `AryApi:ImageBaseUrl` | `https://images.aryplus.tv/` | If empty, a warning is logged at startup and images become `null`. |
| `AryApi:GenreImageBaseUrl` | `https://images.aryplus.tv/` | Falls back to `ImageBaseUrl` when empty. |
| `AryApi:TimeoutSeconds` | `10` | Per-attempt timeout. The total timeout is 3×. Up to 2 retries. |
| `AryApi:CacheMinutes` | `5` | `IMemoryCache` lifetime and `Cache-Control: max-age`. |
| `Cors:AllowedOrigins` | `["http://localhost:5173"]` | |
| `StreamProxy:Enabled` / `AllowedHosts` | `true` / `["vod.aryzap.com"]` | SSRF allowlist. Subdomains of an entry are also allowed. |
| `ImageProxy:Enabled` / `AllowedHosts` | `true` / `["images.aryplus.tv"]` | |
| `RateLimit:PermitLimit` / `WindowSeconds` | `600` / `60` | Fixed window per client IP, applied to `/api/stream` and `/api/image`. |
| `ReverseProxy:TrustForwardedHeaders` | `false` | Set to `true` only behind a proxy you control (compose does this). |

### Frontend (`frontend/.env.example`)

| Var | Default | Notes |
|---|---|---|
| `VITE_API_BASE_URL` | *(empty)* | Empty means same-origin `/api` (the Vite proxy or nginx). |
| `VITE_ENABLE_ADS` | `false` | `true` plays the series' VMAP `adsTag` as a pre-roll on the Watch player via the Google IMA SDK. |
| `VITE_ENABLE_IMAGE_PROXY` | `true` | Retry failed images once through `/api/image`. |
| `VITE_ENABLE_STREAM_PROXY` | `true` | Retry failed playback once through `/api/stream`. |
| `VITE_DEV_API_TARGET` | `http://localhost:5080` | Dev proxy target. |

---

## API

| Endpoint | Description |
|---|---|
| `GET /api/series/{id}` | `SeriesDto`. `id` must be 24 hex chars, otherwise 400. Sends `ETag` and `Cache-Control`, and answers `If-None-Match` with 304. |
| `GET /api/series/{id}/episodes?page=1&sort=desc` | `EpisodePageDto` (10 per page), mapped from `/api/v2/cdn/pg/{id}`. |
| `GET /api/stream?url=` | HLS proxy. Rewrites playlist URIs (variants, segments, `URI="…"` attributes, relative paths) back to `/api/stream`. Streams segments without buffering. Forwards `Range`. Re-checks the allowlist on every redirect. Rate limited. |
| `GET /api/image?url=` | Image proxy. No Referer, `image/*` responses only, allowlisted. Rate limited. |
| `GET /health` | Health check. |

Errors are `application/problem+json`: upstream 404 → 404, timeout → 504, other upstream failures and an open circuit breaker → 502, unexpected errors → 500. Upstream bodies and stack traces are logged, never returned. Upstream calls are logged with their URL, status code and duration.

### `SeriesDto` mapping

| Upstream | DTO |
|---|---|
| `_id` | `id` |
| `seiresCDNWebLink` ?? `seiresCDN` | `streamUrl`, `videos.stream` |
| `seriesYT` | `youtubeUrl`, `videos.youtube` |
| `trailer`, `ost` | `videos.trailer`, `videos.ost` (each `{ url, type: "hls" \| "youtube" \| "mp4" }`) |
| `genreId[]` | `genres[]` `{ id, title, description, image }` (unpublished genres dropped) |
| `imagePoster`, `imageCover*`, `logo` | `images.{poster, coverMobile, coverDesktop, coverBig, coverExtra, logo}` `{ url, width, height }` (size parsed from `280x400`-style filenames, otherwise `null`) |
| `adsManager.tag` | `adsTag` |

`""`, whitespace, `null` and the string `"false"` all become `null`.

---

## Project layout

```
backend/
  AryPlus.sln
  AryPlus.Api/
    Clients/        IAryApiClient, AryApiClient (typed HttpClient + resilience), upstream exceptions
    Controllers/    Series, Stream (HLS proxy), Image (image proxy)
    Infrastructure/ UpstreamExceptionHandler (exception -> ProblemDetails)
    Models/         raw upstream records ([JsonPropertyName], lenient converters)
    Options/        options classes, validated at startup
    Services/       SeriesMapper, SeriesService (cache + ETag), MediaUrlBuilder,
                    HlsPlaylistRewriter, ProxyUrlGuard, ProxyFetcher
    ViewModel/      SeriesDto, EpisodePageDto
  Dockerfile
frontend/
  src/api/          client, series, types
  src/hooks/        useSeries, useEpisodes (AbortController)
  src/components/   SmartImage, VideoPlayer (hls.js), YouTubeEmbed, EpisodesSection, MediaGallery, StatusViews
  src/pages/        SeriesPage
  src/lib/          ima (ads), media helpers
  nginx.conf, Dockerfile
docker-compose.yml
```

## Acceptance checks

1. Open http://localhost:5173/series/6aabeb956ff05a2ba20dc641. In DevTools → Network, filter for `aryplus`. The only matches should be `images.aryplus.tv` (images) and **none** for `be.aryplus.tv`.
2. The **Media gallery** section lists every image with its field name and size. Each one shows either the picture or a striped "Image unavailable" placeholder.
3. Press play on **Trailer**. The caption reads `HLS`, or `HLS · via proxy` if the player fell back to `/api/stream`.
