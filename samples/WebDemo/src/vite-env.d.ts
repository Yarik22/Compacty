/// <reference types="vite/client" />

interface ImportMetaEnv {
  readonly VITE_DESKTOP_WINDOWS_DOWNLOAD_URL?: string;
  readonly VITE_DESKTOP_DOWNLOAD_URL?: string;
  readonly VITE_DESKTOP_LINUX_DOWNLOAD_URL?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
