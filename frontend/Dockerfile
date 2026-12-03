# ---------- build ----------
FROM node:22-alpine AS build
WORKDIR /app

COPY package.json package-lock.json* ./
RUN if [ -f package-lock.json ]; then npm ci; else npm install; fi

COPY . .

# Empty base URL = same-origin /api, which nginx proxies to the backend.
ARG VITE_API_BASE_URL=
ARG VITE_ENABLE_ADS=false
ARG VITE_ENABLE_IMAGE_PROXY=true
ARG VITE_ENABLE_STREAM_PROXY=true
ENV VITE_API_BASE_URL=$VITE_API_BASE_URL \
    VITE_ENABLE_ADS=$VITE_ENABLE_ADS \
    VITE_ENABLE_IMAGE_PROXY=$VITE_ENABLE_IMAGE_PROXY \
    VITE_ENABLE_STREAM_PROXY=$VITE_ENABLE_STREAM_PROXY

RUN npm run build

# ---------- serve ----------
FROM nginx:1.27-alpine AS runtime
COPY nginx.conf /etc/nginx/conf.d/default.conf
COPY --from=build /app/dist /usr/share/nginx/html
EXPOSE 80
