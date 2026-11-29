// Lớp dữ liệu dùng chung cho mọi trang public.
//
// Ưu tiên đọc snapshot.json trên Cloudflare R2 (do backend dựng sẵn mỗi khi admin lưu) → người xem
// không cần gọi API, không phải chờ máy chủ / DB thức dậy. Không có snapshot → gọi API.
import type { PagedResult, Profile, SiteSnapshot, UpcomingProject, Video } from './types';

const API_BASE = (import.meta.env.PUBLIC_API_BASE || '').replace(/\/$/, '');
const SNAPSHOT_URL = import.meta.env.PUBLIC_SNAPSHOT_URL || '';
const SNAPSHOT_VERSION = 1;

/** URL đầy đủ tới backend. */
export const apiUrl = (path: string): string => API_BASE + path;

// Tên category không phân biệt hoa thường / dấu cách: "1st AD" = "1ST-AD"
const norm = (s?: string | null): string => (s || '').toLowerCase().replace(/[^a-z0-9]/g, '');

async function getJson<T>(path: string, init?: RequestInit): Promise<T> {
  const r = await fetch(apiUrl(path), init);
  if (!r.ok) throw new Error(String(r.status));
  return (await r.json()) as T;
}

// 'no-cache' = luôn hỏi lại R2 bằng ETag → có bản mới là thấy ngay, không đổi thì trả 304 rất nhẹ
let snapshotPromise: Promise<SiteSnapshot | null> | undefined;
export function snapshot(): Promise<SiteSnapshot | null> {
  snapshotPromise ??= !SNAPSHOT_URL
    ? Promise.resolve(null)
    : fetch(SNAPSHOT_URL, { cache: 'no-cache' })
        .then(r => (r.ok ? (r.json() as Promise<SiteSnapshot>) : null))
        .then(s => (s && s.version === SNAPSHOT_VERSION ? s : null))
        .catch(() => null);
  return snapshotPromise;
}

// Có snapshot → dùng; không có → gọi API (fallback)
async function pick<T>(fromSnap: (s: SiteSnapshot) => T, fromApi: () => Promise<T>): Promise<T> {
  const s = await snapshot();
  return s ? fromSnap(s) : fromApi();
}

export const profile = (): Promise<Profile | null> =>
  pick(s => s.profile ?? null, () => getJson<Profile>('/api/profile').catch(() => null));

export const lastUpdated = (): Promise<Date | null> =>
  pick(
    s => s.lastUpdatedAt ?? null,
    () => getJson<{ lastUpdatedAt?: string | null }>('/api/site/last-updated', { cache: 'no-store' })
      .then(x => x.lastUpdatedAt ?? null)
      .catch(() => null),
  ).then(d => (d ? new Date(d) : null));

export const categories = (): Promise<string[]> =>
  pick(s => s.categories ?? [], () => getJson<string[]>('/api/videos/categories').catch(() => []));

/** Video của một category (nổi bật trước, mới nhất). */
export const videos = (category: string): Promise<Video[]> =>
  pick(
    s => (s.videos ?? []).filter(v => norm(v.category) === norm(category)),
    async () => {
      const cats = await categories();
      const cat = cats.find(c => norm(c) === norm(category)) ?? category;
      const data = await getJson<PagedResult<Video>>(`/api/videos?category=${encodeURIComponent(cat)}&pageSize=100`);
      return data.items ?? [];
    },
  );

const detailCache = new Map<number, Promise<Video | null>>();

/** Chi tiết video (có videoUrl + ảnh). */
export function video(id: number | null | undefined): Promise<Video | null> {
  if (!id) return Promise.resolve(null);
  let p = detailCache.get(id);
  if (!p) {
    p = pick(
      s => (s.videos ?? []).find(v => v.id === id) ?? null,
      () => getJson<Video>(`/api/videos/${id}`).catch(() => null),
    );
    detailCache.set(id, p);
  }
  return p;
}

export const upcoming = (): Promise<UpcomingProject[]> =>
  pick(s => s.upcoming ?? [], () => getJson<UpcomingProject[]>('/api/upcoming').catch(() => []));

/** +1 lượt xem (gửi về backend, lỗi thì bỏ qua). */
export function countView(id: number): void {
  fetch(apiUrl(`/api/videos/${id}/views`), { method: 'POST', keepalive: true }).catch(() => {});
}
