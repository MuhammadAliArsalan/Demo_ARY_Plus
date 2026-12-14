# ARY Plus series viewer

A .NET 9 Web API that wraps the ARY Plus API, plus a React (Vite + TypeScript) app with a show picker on `/` and a series page (`/series/:id`) that renders every image and video in a show.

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
     │                                              https://be.aryplus.tv/api/v2/homev2/v2/…/PK  (show list)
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
| **Show list** | `GET /api/v2/homev2/v2/669f5e353fe1bf91a6a4e273/{country}` is the aryplus.tv home page call (`669f5e…` is the site's `builderId`; the country segment makes no difference). It returns ~37 rails in `home.homeData[]`; the rail named `DRAMAS` holds ~20 `{ _id, title, … }` shows under `data.series` (no `status` field). Other list endpoints were rejected: `search/trending/…` returns only 6 shows, `genres/genreid/pg/{id}` is per genre and paginated, `series/byCatID/…` needs a category ID the site doesn't expose. |
| **Unknown series** | `404 {"message":"Series not found"}`. Our API maps it to a 404 ProblemDetails. |

---

## Running locally

Prerequisites: .NET SDK 9, Node 20+ (tested on 22).

### 1. API

```bash
cd backend/AryPlus.Api
dotnet run            # http://localhost:5080
```

`appsettings.Development.json` holds the `x-api-key` for local development. It is the public web-client key from the aryplus.tv JS bundle, never sent to the browser (only the backend adds it to upstream calls). In other environments set `AryApi__ApiKey` (environment variable, or `ARY_API_KEY` in `.env` for compose). Don't put it in frontend code or `VITE_*` variables: those are bundled into the public JS.

- API reference (Scalar): http://localhost:5080/scalar/v1 (Development only)
- OpenAPI JSON: http://localhost:5080/openapi/v1.json
- Health: http://localhost:5080/health

### 2. Frontend

```bash
cd frontend
cp .env.example .env.local   # optional; the defaults work
npm install
npm run dev                  # http://localhost:5173  ->  show picker; choose a show to open /series/:id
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
| `AryApi:TimeoutSeconds` | `30` | Per-attempt timeout. The total timeout is 3×. Up to 2 retries. |
| `AryApi:CacheMinutes` | `5` | `IMemoryCache` lifetime and `Cache-Control: max-age`. |
| `AryApi:LovCacheMinutes` | `45` | Server cache lifetime of `/api/series/lov` when the upstream rail answered. A fallback-only list is cached for `CacheMinutes`, so it recovers sooner. |
| `AryApi:LovHomePath` | `api/v2/homev2/v2/669f5e353fe1bf91a6a4e273/PK` | Home rails endpoint. Set it to something invalid (e.g. `api/nope`) to see the fallback list. |
| `AryApi:LovRailName` | `DRAMAS` | Rail the show list is read from (matched by name, case-insensitive). |
| `AryApi:FallbackShows` | 22 `{ Id, Label }` entries | Merged into the show list (see below). |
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
| `GET /api/series/lov` | `ShowListItemDto[]` (`{ id, name }`), sorted by name. Header `X-LOV-Source: upstream \| fallback`. See below. |
| `GET /api/series/{id}` | `SeriesDto`. `id` must be 24 hex chars, otherwise 400. Sends `ETag` and `Cache-Control`, and answers `If-None-Match` with 304. |
| `GET /api/series/{id}/episodes?page=1&sort=desc` | `EpisodePageDto` (10 per page), mapped from `/api/v2/cdn/pg/{id}`. |
| `GET /api/stream?url=` | HLS proxy. Rewrites playlist URIs (variants, segments, `URI="…"` attributes, relative paths) back to `/api/stream`. Streams segments without buffering. Forwards `Range`. Re-checks the allowlist on every redirect. Rate limited. |
| `GET /api/image?url=` | Image proxy. No Referer, `image/*` responses only, allowlisted. Rate limited. |
| `GET /health` | Health check. |

Errors are `application/problem+json`: upstream 404 → 404, timeout → 504, other upstream failures and an open circuit breaker → 502, unexpected errors → 500. Upstream bodies and stack traces are logged, never returned. Upstream calls are logged with their URL, status code and duration.

### Show list (`/api/series/lov`)

1. Read the `AryApi:LovRailName` rail from the home endpoint. Items need a 24-hex `_id` and a non-empty `title`; items whose `status` is present and not `published` are dropped.
2. Merge `AryApi:FallbackShows`. Fallback IDs the rail already has are skipped (upstream wins). Each remaining ID is checked against `/api/series/{id}`: a 404 or a non-`published` status drops it with a warning log; otherwise the upstream `title` is used. If the check itself fails (timeout, 5xx) the entry is kept with its configured `Label`.
3. If the home call failed without any response (timeout, network, open circuit), fallback IDs are not checked (those calls would fail the same way) and are added with their labels.
4. Deduplicate by ID, trim names, sort A to Z. `X-LOV-Source` is `upstream` when the rail contributed shows, `fallback` otherwise.
5. Only when the final list would be empty *and* upstream failed does the endpoint return ProblemDetails (502/504, same rules as above).

The literal route `lov` outranks the `{id}` parameter in attribute routing, so `/api/series/lov` never reaches the series handler.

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
    Services/       SeriesMapper, SeriesService (cache + ETag), ShowListService (show list), MediaUrlBuilder,
                    HlsPlaylistRewriter, ProxyUrlGuard, ProxyFetcher
    ViewModel/      SeriesDto, EpisodePageDto, ShowListItemDto
  Dockerfile
frontend/
  src/api/          client, series, types
  src/hooks/        useSeries, useEpisodes (AbortController), useShowList (module-level cache)
  src/components/   ShowPicker (combobox), SmartImage, VideoPlayer (hls.js), YouTubeEmbed, EpisodesSection, MediaGallery, StatusViews
  src/pages/        HomePage (show picker), SeriesPage
  src/lib/          ima (ads), media helpers
  nginx.conf, Dockerfile
docker-compose.yml
```

## Acceptance checks

1. Open http://localhost:5173/ and pick a show from the dropdown (type to filter; arrows, Enter, Escape work). On the series page, switch shows from the header picker or go back with "← All shows".
2. Open http://localhost:5173/series/6aabeb956ff05a2ba20dc641. In DevTools → Network, filter for `aryplus`. The only matches should be `images.aryplus.tv` (images) and **none** for `be.aryplus.tv`.
3. The **Media gallery** section lists every image with its field name and size. Each one shows either the picture or a striped "Image unavailable" placeholder.
4. Press play on **Trailer**. The caption reads `HLS`, or `HLS · via proxy` if the player fell back to `/api/stream`.
5. Set `AryApi__LovHomePath=api/nope` and restart the API: `/api/series/lov` still returns the checked fallback list with `X-LOV-Source: fallback`.
