interface ImportMetaEnv {
  /** Domain của backend (Container App), vd https://api.phongdirects.com. Trống = cùng domain (dev qua proxy). */
  readonly PUBLIC_API_BASE?: string;
  /** URL public của snapshot.json trên R2. Trống = không dùng snapshot, gọi API. */
  readonly PUBLIC_SNAPSHOT_URL?: string;
}

interface ImportMeta {
  readonly env: ImportMetaEnv;
}
