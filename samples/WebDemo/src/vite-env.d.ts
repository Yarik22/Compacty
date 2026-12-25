/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_DESKTOP_DOWNLOAD_URL?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
