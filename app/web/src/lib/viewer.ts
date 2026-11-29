// Điều khiển trình xem phim toàn màn hình (markup ở components/FilmViewer.astro).
import { byId, el, pad, PH_SVG, renderCreditLines } from './dom';
import * as SiteData from './site-data';
import type { Video } from './types';

export const TEASER_SECONDS = 15;

/** Thông tin một phim để hiện trong trình xem. id trống → khung tượng trưng thay cho video. */
export interface Film {
  index: number;
  id?: number;
  title: string;
  kicker?: string;
  role?: string | null;
  time?: string;
  genre?: string | null;
  duration?: string;
  description?: string | null;
  credits?: string | null;
  youTubeUrl?: string | null;
  previewStart?: number | null;
  poster?: string | null;
  ratio?: number | string;
}

export interface OpenOptions {
  onClose?: () => void;
}

const fmt = (s: number): string => `0:${pad(Math.floor(s))}`;

/** Chi tiết video: lấy từ snapshot.json trên R2, không có thì gọi API. */
export const getDetail = (id?: number): Promise<Video | null> => SiteData.video(id);

/** Cho <video> chỉ chạy vòng lặp trong [start, start + len]. */
export function teaser(
  v: HTMLVideoElement, startAt: number | null | undefined, len = TEASER_SECONDS,
  onTick?: (t: number, len: number) => void,
): void {
  let start = startAt || 0;
  const seek = () => { try { v.currentTime = start; } catch { /* chưa có metadata */ } };
  v.addEventListener('loadedmetadata', () => {
    if (start >= (v.duration || 0)) start = 0;   // mốc vượt quá độ dài video → chạy từ đầu
    seek();
  });
  v.addEventListener('timeupdate', () => {
    const end = Math.min(start + len, v.duration || Infinity);
    if (v.currentTime >= end - 0.05 || v.currentTime < start - 0.5) seek();
    onTick?.(Math.max(0, v.currentTime - start), end - start);
  });
  v.addEventListener('ended', () => { seek(); v.play().catch(() => {}); });
}

/** Số phim trong link chia sẻ (#film-3), null nếu không có. */
export function hashIndex(): number | null {
  const m = location.hash.match(/^#film-(\d+)$/);
  return m ? +m[1] : null;
}

// ---------------------------------------------------------------------------
//  Trạng thái + phần tử (nạp lười ở lần dùng đầu)
// ---------------------------------------------------------------------------

let ui: ReturnType<typeof bind> | null = null;
let isOpenNow = false;
let current: Film | null = null;
let lastFocus: Element | null = null;
let closing = false;
let onCloseCb: (() => void) | null = null;

export const isOpen = (): boolean => isOpenNow;

function bind() {
  const root = byId('viewer');
  const $ = <T extends HTMLElement = HTMLElement>(id: string) => byId<T>(id, root);
  const progress = $('v-progress');
  const refs = {
    root,
    $,
    stage: $('v-stage'),
    linkBtn: $('v-link-btn'), linkPop: $('v-link'),
    infoBtn: $('v-info-btn'), detail: $('detail'),
    soundBtn: $('v-sound'),
    progress, bar: progress.querySelector('i') as HTMLElement,
  };
  wire(refs);
  return refs;
}

type Ui = ReturnType<typeof bind>;
const getUi = (): Ui => (ui ??= bind());

const shareUrl = (film: Film) => `${location.origin}${location.pathname}#film-${film.index}`;

// ---------------------------------------------------------------------------
//  Mở / đóng
// ---------------------------------------------------------------------------

export async function open(film: Film, opts: OpenOptions = {}): Promise<void> {
  const u = getUi();
  const { $, root, stage, progress, bar, soundBtn } = u;
  current = film;
  onCloseCb = opts.onClose ?? null;
  lastFocus = document.activeElement;
  isOpenNow = true;

  $('v-title').textContent = film.title;
  $('v-sub').textContent = [film.role, film.time].filter(Boolean).join(' · ').toUpperCase();
  closeLink(u); closeDetail(u);
  history.replaceState(null, '', '#film-' + film.index);

  // Sân khấu: video thật hoặc khung tượng trưng
  stage.replaceChildren();
  progress.classList.remove('demo');
  bar.style.width = '0';
  $('v-time').textContent = `TEASER · ${TEASER_SECONDS}s`;

  root.classList.add('show');
  document.body.style.overflow = 'hidden';
  $('v-close').focus();
  if (root.requestFullscreen && !document.fullscreenElement) {
    root.requestFullscreen().catch(() => {});   // không được thì vẫn phủ kín cửa sổ
  }

  if (film.id) {
    const v = document.createElement('video');
    v.playsInline = true; v.preload = 'auto';
    if (film.poster) v.poster = film.poster;
    v.muted = soundBtn.getAttribute('aria-pressed') !== 'true';
    teaser(v, film.previewStart, TEASER_SECONDS, (t, len) => {
      bar.style.width = Math.min(100, (t / len) * 100) + '%';
      $('v-time').textContent = `${fmt(t)} / ${fmt(len)}`;
    });
    stage.appendChild(v);
    const d = await getDetail(film.id);
    if (current !== film) return;
    if (d?.videoUrl) {
      v.src = d.videoUrl;
      v.play().catch(() => { v.muted = true; setSound(u, false); v.play().catch(() => {}); });
    }
  } else {
    const ph = el('div', 'v-ph');
    ph.style.setProperty('--r', String(film.ratio ?? 16 / 9));
    ph.innerHTML = PH_SVG + `<span>TEASER ${TEASER_SECONDS}s · ${pad(film.index)}</span>`;
    stage.appendChild(ph);
    progress.classList.add('demo');
  }
}

export function close(): void {
  if (!isOpenNow || !ui) return;
  const { root, stage } = ui;
  isOpenNow = false; current = null;
  const v = stage.querySelector('video');
  if (v) { v.pause(); v.removeAttribute('src'); v.load(); }
  root.classList.remove('show');
  document.body.style.overflow = '';
  history.replaceState(null, '', location.pathname);
  if (document.fullscreenElement) { closing = true; document.exitFullscreen().catch(() => {}); }
  const cb = onCloseCb; onCloseCb = null;
  cb?.();
  if (lastFocus instanceof HTMLElement) lastFocus.focus();
}

// ---------------------------------------------------------------------------
//  Âm thanh, popup link, popup thông tin
// ---------------------------------------------------------------------------

function setSound(u: Ui, on: boolean): void {
  u.soundBtn.setAttribute('aria-pressed', String(on));
  u.soundBtn.setAttribute('aria-label', on ? 'Tắt tiếng' : 'Bật tiếng');
  const v = u.stage.querySelector('video');
  if (v) v.muted = !on;
}

function closeLink(u: Ui): void {
  u.linkPop.classList.remove('open');
  u.linkBtn.setAttribute('aria-expanded', 'false');
}

function closeDetail(u: Ui): void {
  u.detail.classList.remove('open');
  u.infoBtn.setAttribute('aria-expanded', 'false');
}

function galleryPlaceholders(n: number): HTMLElement[] {
  return Array.from({ length: n }, (_, i) => {
    const f = el('figure');
    f.innerHTML = `<div class="pic">${PH_SVG}<span class="num">${pad(i + 1)}</span></div>`;
    return f;
  });
}

async function openDetail(u: Ui): Promise<void> {
  const film = current;
  if (!film) return;
  const { $ } = u;
  closeLink(u);
  $('d-kicker').textContent = [film.kicker || film.role, film.time].filter(Boolean).join(' · ');
  $('d-title').textContent = film.title;
  $('d-genre').textContent = film.genre || '—';
  $('d-role').textContent = film.role || '—';
  $('d-time').textContent = film.time || '—';
  $('d-duration').textContent = film.duration || '—';
  $('d-desc').textContent = film.description || '—';
  $('d-credits').replaceChildren(...renderCreditLines(film.credits, 'names'));

  // Ảnh: hiện ô tượng trưng trước, có ảnh thật thì thay vào
  const gallery = $('d-gallery');
  gallery.replaceChildren(...galleryPlaceholders(3));
  gallery.scrollTop = 0;
  $('d-count').textContent = '';
  u.detail.classList.add('open');
  u.infoBtn.setAttribute('aria-expanded', 'true');
  $('d-close').focus();

  const d = await getDetail(film.id);
  const images = d?.images ?? [];
  if (current !== film || !images.length) return;
  $('d-count').textContent = pad(images.length);
  gallery.replaceChildren(...images.map(img => {
    const f = el('figure');
    const pic = el('div', 'pic');
    const im = el('img');
    im.src = img.url; im.alt = img.caption || film.title; im.loading = 'lazy';
    pic.appendChild(im);
    f.appendChild(pic);
    if (img.caption) f.appendChild(el('figcaption', null, img.caption));
    return f;
  }));
}

function wire(u: Ui): void {
  const { $, root, linkBtn, linkPop, infoBtn, detail, soundBtn } = u;

  // Thoát toàn màn hình bằng phím Esc → đóng luôn trình xem
  document.addEventListener('fullscreenchange', () => {
    if (!document.fullscreenElement && isOpenNow && !closing) close();
    closing = false;
  });

  soundBtn.addEventListener('click', () => setSound(u, soundBtn.getAttribute('aria-pressed') !== 'true'));

  linkBtn.addEventListener('click', () => {
    if (!current) return;
    if (linkPop.classList.contains('open')) { closeLink(u); return; }
    closeDetail(u);
    const watch = $('v-link-watch');
    if (current.youTubeUrl) {
      const a = el('a', 'watch', current.youTubeUrl.replace(/^https?:\/\/(www\.)?/, '') + ' ↗');
      a.href = current.youTubeUrl; a.target = '_blank'; a.rel = 'noopener';
      watch.replaceChildren(a);
    } else {
      watch.replaceChildren(el('p', 'none', 'Chưa có link phim đầy đủ.'));
    }
    $<HTMLInputElement>('v-link-share').value = shareUrl(current);
    $('v-link-copy').textContent = 'SAO CHÉP';
    linkPop.classList.add('open');
    linkBtn.setAttribute('aria-expanded', 'true');
  });

  $('v-link-copy').addEventListener('click', async () => {
    const input = $<HTMLInputElement>('v-link-share');
    try { await navigator.clipboard.writeText(input.value); }
    catch { input.select(); document.execCommand('copy'); }
    $('v-link-copy').textContent = 'ĐÃ CHÉP ✓';
  });

  infoBtn.addEventListener('click', () => (detail.classList.contains('open') ? closeDetail(u) : void openDetail(u)));
  $('d-close').addEventListener('click', () => { closeDetail(u); infoBtn.focus(); });
  detail.addEventListener('click', e => { if (e.target === detail) closeDetail(u); });
  $('v-close').addEventListener('click', close);

  // Bấm ra ngoài popup link thì đóng
  root.addEventListener('click', e => {
    const t = e.target as Node;
    if (linkPop.classList.contains('open') && !linkPop.contains(t) && !linkBtn.contains(t)) closeLink(u);
  });

  document.addEventListener('keydown', e => {
    if (!isOpenNow || e.key !== 'Escape') return;
    e.preventDefault();
    if (detail.classList.contains('open')) closeDetail(u);
    else if (linkPop.classList.contains('open')) closeLink(u);
    else close();
  });
}
