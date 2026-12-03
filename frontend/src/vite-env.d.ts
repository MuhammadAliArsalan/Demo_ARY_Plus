/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_API_BASE_URL?: string;
  readonly VITE_ENABLE_ADS?: string;
  readonly VITE_ENABLE_IMAGE_PROXY?: string;
  readonly VITE_ENABLE_STREAM_PROXY?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
