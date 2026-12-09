// Trang credits chạy như cuối phim — dùng chung cho Editor và 1st AD.
import { byId, el, monthYear, pad, PH_SVG, q, reducedMotion } from './dom';
import * as SiteData from './site-data';
import * as FilmViewer from './viewer';

export interface CreditsOptions {
  /** Đúng tên Vai trò / Category trong admin, vd "Editor". */
  category: string;
  /** Mỗi dự án đi qua giữa khung trong CLIP giây; video nền chiếu đúng bấy nhiêu giây. */
  clip?: number;
  /** Chỉ hiện tên mục + tên phim (ẩn dòng Đạo diễn / Nhãn hàng). */
  minimal?: boolean;
}

type SectionKey = 'film' | 'mv' | 'commercial';

const SECTIONS: { key: SectionKey; name: string; who: string }[] = [
  { key: 'film',       name: 'FILM',                      who: 'Đạo diễn' },
  { key: 'mv',         name: 'MUSIC VIDEO',               who: 'Đạo diễn' },
  { key: 'commercial', name: 'COMMERCIAL / SOCIAL MEDIA', who: 'Nhãn hàng' },
];

function sectionOf(projectType?: string | null): SectionKey {
  const t = (projectType || '').toLowerCase();
  if (/music|mv/.test(t)) return 'mv';
  if (/commercial|social|tvc|quảng cáo|ads?\b/.test(t)) return 'commercial';
  return 'film';
}

interface Project {
  id: number;
  no: number;
  section: SectionKey;
  title: string;
  client: string;
  poster?: string | null;
  /** Bản preview nhẹ cho video nền; không có thì dùng file gốc (lấy qua SiteData.video). */
  preview?: string | null;
  /** Giây bắt đầu vòng lặp nền: 0 với bản preview (đã cắt sẵn), previewStartSeconds với file gốc. */
  start: number;
  /** Giây bắt đầu teaser trên file gốc — cho trình xem toàn màn hình. */
  teaserStart: number;
  role: string;
  genre: string;
  time: string;
  duration?: string;
  description?: string | null;
  credits?: string | null;
  youTubeUrl?: string | null;
}

export function initCredits({ category, clip = 3, minimal = false }: CreditsOptions): void {
  const bg = byId('bg'), sectionsBox = byId('sections');
  const progress = byId('progress'), bar = q<HTMLElement>('i', progress);
  const win = byId('window'), roll = byId('roll');
  const header = q<HTMLElement>('header');
  const viewerOpen = FilmViewer.isOpen;

  let projects: Project[] = [];
  let items: HTMLElement[] = [], slides: HTMLElement[] = [], allItems: HTMLElement[] = [];
  let active = -1;
  let winH = 0, offset = 0, loopStart = 0, period = 0, itemH = 120;
  let centers: { y: number; i: number }[] = [];

  // ---------- Dữ liệu ----------
  async function loadProjects(): Promise<Project[]> {
    try {
      const list = await SiteData.videos(category);
      return list.map(v => ({
        id: v.id,
        no: 0,
        section: sectionOf(v.projectType),
        title: v.title,
        client: v.client || '',
        poster: v.thumbnailUrl,
        preview: v.previewUrl,
        start: v.previewUrl ? 0 : v.previewStartSeconds || 0,
        teaserStart: v.previewStartSeconds || 0,
        // cho trình xem toàn màn hình
        role: v.category || category,
        genre: v.genre || (v.tags || []).join(', '),
        time: v.productionPeriod || monthYear(v.createdAt),
        duration: v.durationText,
        description: v.description,
        credits: v.credits,
        youTubeUrl: v.youTubeUrl,
      }));
    } catch {
      return [];
    }
  }

  // ---------- Dựng credits + nền ----------
  function build(): void {
    // Sắp theo thứ tự mục rồi đánh số liên tục 1, 2, 3…
    projects = SECTIONS.flatMap(s => projects.filter(p => p.section === s.key));
    projects.forEach((p, i) => { p.no = i + 1; });

    sectionsBox.replaceChildren();
    for (const s of SECTIONS) {
      const list = projects.filter(p => p.section === s.key);
      if (!list.length) continue;
      const sec = el('section', 'section');
      sec.id = 'sec-' + s.key;
      sec.appendChild(el('h2', null, s.name));
      for (const p of list) {
        const b = el('button', 'item');
        b.type = 'button'; b.dataset.i = String(p.no - 1);
        b.appendChild(el('span', 'pname', p.title));
        if (!minimal) {
          b.appendChild(el('span', 'role', s.who));
          b.appendChild(el('span', 'who', p.client || '—'));
        }
        b.addEventListener('click', () => openFilm(p.no - 1));
        sec.appendChild(b);
      }
      sectionsBox.appendChild(sec);
    }
    items = [...sectionsBox.querySelectorAll<HTMLElement>('.item')];

    bg.replaceChildren();
    slides = projects.map(p => {
      const d = el('div');
      if (p.id) {
        d.className = 'slide';
        const v = el('video');
        v.muted = true; v.playsInline = true; v.preload = 'none';
        if (p.poster) v.poster = p.poster;
        loopClip(v, p);
        d.appendChild(v);
      } else {
        d.className = 'slide ph';
        d.innerHTML = PH_SVG + `<span class="big">${pad(p.no)}</span>`;
      }
      bg.appendChild(d);
      return d;
    });
  }

  // ---------- Video nền: lặp đoạn CLIP giây ----------
  function loopClip(v: HTMLVideoElement, p: Project): void {
    let start = p.start;
    v.dataset.start = String(start);
    const seek = () => { try { v.currentTime = start; } catch { /* chưa có metadata */ } };
    v.addEventListener('loadedmetadata', () => {
      if (start >= (v.duration || 0)) { start = 0; v.dataset.start = '0'; }
      seek();
    });
    v.addEventListener('timeupdate', () => {
      const end = Math.min(start + clip, v.duration || Infinity);
      if (v.currentTime >= end - 0.05 || v.currentTime < start - 0.5) seek();
      if (projects[active] === p) {
        const t = Math.max(0, v.currentTime - start), len = end - start;
        bar.style.width = Math.min(100, (t / len) * 100) + '%';
        byId('sec').textContent = `0:${pad(Math.floor(t))} / 0:${pad(Math.round(len))}`;
      }
    });
    v.addEventListener('ended', () => { seek(); v.play().catch(() => {}); });
  }

  const videoUrlCache = new Map<number, Promise<string | null | undefined>>();
  const videoUrl = (id: number) => {
    let p = videoUrlCache.get(id);
    if (!p) { p = SiteData.video(id).then(d => d?.videoUrl); videoUrlCache.set(id, p); }
    return p;
  };

  // Gán src (và mức tải trước) cho video thứ k. 'auto' = tải sẵn để chuyển sang là có hình ngay.
  // Ưu tiên bản preview nhẹ (vài MB); chưa có thì dùng file gốc (rất nặng).
  async function prepare(k: number, preload: 'auto' | 'metadata'): Promise<HTMLVideoElement | null> {
    const v = slides[k]?.querySelector('video');
    if (!v) return null;
    if (preload === 'auto') v.preload = 'auto';
    else if (v.preload === 'none') v.preload = 'metadata';
    if (!v.getAttribute('src')) {
      const p = projects[k];
      const url = p.preview || await videoUrl(p.id);
      if (url && !v.getAttribute('src')) v.src = url;
    }
    return v;
  }

  // Trả bộ nhớ / bộ giải mã của video không còn cần (trình duyệt giới hạn số video chạy cùng lúc;
  // giữ quá nhiều thì nó tự ngắt bớt → quay lại video đó sẽ bị đen).
  function release(v: HTMLVideoElement): void {
    if (!v.getAttribute('src')) return;
    v.pause();
    v.removeAttribute('src');
    v.preload = 'none';
    v.load();
  }

  // Chỉ giữ video đang hiện, video đang chờ hiện (active) và 1 video kế tiếp
  function releaseOthers(): void {
    const n = slides.length;
    const keep = new Set([shown, active, (active + 1) % n]);
    slides.forEach((s, k) => {
      const v = s.querySelector('video');
      if (v && !keep.has(k)) release(v);
    });
  }

  // Đã có khung hình ở đúng điểm bắt đầu đoạn preview (không còn đang tua)
  const hasFrame = (v: HTMLVideoElement) =>
    v.readyState >= 2 && !v.seeking && v.currentTime >= Number(v.dataset.start || 0) - 0.5;

  // Chờ video có hình rồi mới gọi done(true). Lỗi (vd trình duyệt không giải mã được) hoặc quá lâu → done(false).
  function whenFrame(v: HTMLVideoElement, done: (ok: boolean) => void, timeoutMs = 8000): void {
    if (hasFrame(v)) { done(true); return; }
    const events = ['loadeddata', 'seeked', 'canplay', 'playing', 'timeupdate'] as const;
    const finish = (ok: boolean) => {
      clearTimeout(timer);
      events.forEach(ev => v.removeEventListener(ev, check));
      v.removeEventListener('error', fail);
      done(ok);
    };
    const check = () => { if (hasFrame(v)) finish(true); };
    const fail = () => finish(false);
    const timer = setTimeout(fail, timeoutMs);
    events.forEach(ev => v.addEventListener(ev, check));
    v.addEventListener('error', fail);
  }

  // Slide đang hiện trên màn hình; có thể chậm hơn `active` một nhịp trong lúc phim mới còn tải
  let shown = -1;
  function show(i: number): void {
    if (shown === i) return;
    shown = i;
    slides.forEach((s, k) => s.classList.toggle('on', k === i));
    slides.forEach((s, k) => { if (k !== i) s.querySelector('video')?.pause(); });
    releaseOthers();
  }

  async function setActive(i: number): Promise<void> {
    if (i === active || i < 0) return;
    active = i;
    releaseOthers();
    const p = projects[i];
    allItems.forEach(e => e.classList.toggle('on', +(e.dataset.i ?? -1) === i));

    const sec = SECTIONS.find(s => s.key === p.section);
    const now = byId('now');
    now.replaceChildren(`${pad(p.no)} / ${pad(projects.length)}`, el('span', null, sec?.name ?? ''));

    // Thanh thời gian CLIP giây
    bar.style.width = '0';
    progress.classList.remove('demo');
    byId('sec').textContent = clip + 's';

    const v = await prepare(i, 'auto');
    if (active !== i) return;             // đã lướt sang phim khác trong lúc chờ URL
    if (v) {
      // Phim cũ vẫn chạy tiếp cho tới khi phim mới có hình → cắt thẳng, không có khung đen
      if (!viewerOpen()) v.play().catch(() => {});
      whenFrame(v, ok => {
        if (active !== i) return;
        // Chưa có hình (mạng chậm / lỗi giải mã): chỉ chuyển nếu có ảnh bìa để hiện thay, còn không
        // thì giữ phim cũ trên màn hình — tuyệt đối không chuyển sang khung đen.
        if (ok || v.poster || shown < 0) show(i);
        if (!viewerOpen()) v.play().catch(() => {});
        preloadAround(i);
        // Phim này vẫn đang tải: có hình lúc nào thì hiện lúc đó (nếu credits vẫn đang ở phim này)
        if (!ok && shown !== i) whenFrame(v, ok2 => { if (ok2 && active === i) show(i); }, 30000);
      });
    } else {
      show(i);
      void progress.offsetWidth;          // chạy lại animation thanh thời gian
      progress.classList.add('demo');
      preloadAround(i);
    }
  }

  // Credits tự chạy xuống → tải sẵn phim kế tiếp. Bản preview nhẹ thì tải hết; file gốc (hàng trăm MB)
  // chỉ lấy metadata để không giành băng thông với phim đang chiếu.
  function preloadAround(i: number): void {
    const n = slides.length;
    if (n < 2) return;
    const next = (i + 1) % n;
    void prepare(next, projects[next].preview ? 'auto' : 'metadata');
  }

  // ---------- Khung credits ----------
  // Chạy vòng: nhân bản danh sách nối liền phía sau bản gốc. Khi bản gốc đã trôi hết lên trên,
  // lùi lại đúng 1 vòng → nhìn liền mạch, sau sản phẩm cuối là sản phẩm đầu.
  function makeLoop(): void {
    roll.querySelectorAll('.loop-copy').forEach(c => c.remove());
    loopStart = sectionsBox.offsetTop;
    period = sectionsBox.offsetHeight;
    const copies = period > 0 ? 1 + Math.ceil(winH / period) : 0;
    let after: Element = sectionsBox;
    for (let c = 0; c < copies; c++) {
      const copy = sectionsBox.cloneNode(true) as HTMLElement;
      copy.removeAttribute('id');
      copy.className = 'loop-copy';
      copy.setAttribute('aria-hidden', 'true');
      copy.querySelectorAll('[id]').forEach(e => e.removeAttribute('id'));
      copy.querySelectorAll<HTMLElement>('.item').forEach(e => {
        e.tabIndex = -1;
        e.addEventListener('click', () => openFilm(+(e.dataset.i ?? 0)));
      });
      after.after(copy);
      after = copy;
    }
    allItems = [...roll.querySelectorAll<HTMLElement>('.item')];
    // Đo 1 lần ở đây; mỗi khung hình chỉ so số (đọc offsetTop mỗi khung buộc trình duyệt tính lại layout)
    centers = allItems.map(e => ({ y: e.offsetTop + e.offsetHeight / 2, i: +(e.dataset.i ?? 0) }));
    itemH = items[0]?.offsetHeight || 120;
  }

  // Đặt khung ngay dưới menu; chừa khoảng trống phía trên bằng chiều cao khung
  // để credits bắt đầu từ mép dưới đi lên.
  function layout(): void {
    win.style.setProperty('--win-top', Math.ceil(header.getBoundingClientRect().bottom + 16) + 'px');
    winH = win.clientHeight;
    roll.style.paddingTop = winH + 'px';
    makeLoop();
    clampWrap();
  }

  function clampWrap(): void {
    if (period <= 0) return;
    while (offset < loopStart) offset += period;
    while (offset >= loopStart + period) offset -= period;
  }

  const apply = () => { roll.style.transform = `translate3d(0, ${-offset}px, 0)`; };

  // Dự án nằm gần giữa khung nhất là dự án đang chiếu
  function pickActive(): void {
    const mid = offset + winH / 2;
    let best = 0, dist = Infinity;
    for (const c of centers) {
      const d = Math.abs(c.y - mid);
      if (d < dist) { dist = d; best = c.i; }
    }
    void setActive(best);
  }

  // ---------- Tự chạy như credits cuối phim, vẫn dùng được chuột ----------
  const reduced = reducedMotion();
  const autoRoll = !reduced;
  let last = 0;
  let target: number | null = null;

  // Tốc độ: mỗi dự án đi qua giữa khung trong đúng CLIP giây
  const speed = () => itemH / clip;

  // Lăn chuột / vuốt chỉ đẩy credits đi; credits vẫn tự chạy tiếp ngay, không dừng chờ
  function nudge(dy: number): void {
    target = null;
    offset += dy;
    clampWrap();
  }

  // Con lăn chuột / bàn di chuột: tua credits, KHÔNG cuộn trang
  addEventListener('wheel', e => {
    if (viewerOpen()) return;
    if ((e.target as Element).closest?.('.bar')) return;
    e.preventDefault();
    const unit = e.deltaMode === 1 ? 16 : e.deltaMode === 2 ? winH : 1;
    nudge(e.deltaY * unit);
  }, { passive: false });

  // Vuốt trên điện thoại
  let touchY: number | null = null;
  addEventListener('touchstart', e => { touchY = viewerOpen() ? null : e.touches[0].clientY; }, { passive: true });
  addEventListener('touchmove', e => {
    if (touchY === null || viewerOpen()) return;
    e.preventDefault();
    const y = e.touches[0].clientY;
    nudge(touchY - y);
    touchY = y;
  }, { passive: false });
  addEventListener('touchend', () => { touchY = null; });

  // Bàn phím
  addEventListener('keydown', e => {
    if (viewerOpen()) return;
    const steps: Record<string, number> = { ArrowDown: 60, ArrowUp: -60, PageDown: winH * 0.8, PageUp: -winH * 0.8 };
    if (e.key === ' ' && e.target === document.body) { e.preventDefault(); nudge(winH * 0.8); }
    else if (e.key in steps) { e.preventDefault(); nudge(steps[e.key]); }
    else if (e.key === 'Home') { e.preventDefault(); focusItem(0); }
  });

  // Bấm vào một dự án → trượt dự án đó ra giữa khung
  // (chọn bản gần vị trí hiện tại nhất để không phải trượt ngược cả vòng)
  function focusItem(i: number): void {
    const e = items[i];
    if (!e) return;
    const base = e.offsetTop + e.offsetHeight / 2 - winH / 2;
    let best = base;
    for (let k = 1; period > 0 && k <= 2; k++) {
      const c = base + k * period;
      if (Math.abs(c - offset) < Math.abs(best - offset)) best = c;
    }
    target = best;
    if (reduced) { offset = target; target = null; clampWrap(); }
  }

  // Bấm vào một sản phẩm → kéo nó ra giữa khung và mở trình xem toàn màn hình
  function openFilm(i: number): void {
    const p = projects[i];
    if (!p) return;
    focusItem(i);
    slides.forEach(s => s.querySelector('video')?.pause());
    void FilmViewer.open({
      index: p.no, id: p.id, title: p.title,
      kicker: category, role: p.role || category, time: p.time,
      genre: p.genre, duration: p.duration, description: p.description,
      credits: p.credits, youTubeUrl: p.youTubeUrl,
      previewStart: p.teaserStart, poster: p.poster, ratio: 16 / 9,
    }, {
      onClose() {
        const v = slides[active]?.querySelector('video');
        if (v?.src) v.play().catch(() => {});
      },
    });
  }

  function tick(now: number): void {
    const dt = last ? Math.min(0.1, (now - last) / 1000) : 0;
    last = now;

    if (target !== null) {
      offset += (target - offset) * Math.min(1, dt * 7);
      if (Math.abs(target - offset) < 0.5) {
        offset = target; target = null;
        clampWrap();
      }
    } else if (autoRoll && !viewerOpen() && document.visibilityState === 'visible') {
      offset += speed() * dt;
      clampWrap();
    }
    apply();
    pickActive();
    requestAnimationFrame(tick);
  }

  void loadProjects().then(list => {
    // Chưa có video: chỉ hiện dòng thông báo, tắt credits chạy + thanh thời gian
    if (!list.length) {
      q<HTMLElement>('.bar').style.display = 'none';
      document.body.appendChild(el('p', 'empty-note', 'Hiện chưa có sản phẩm'));
      return;
    }

    projects = list;
    build();
    layout();
    // Vào trang là thấy ngay mục FILM: sản phẩm đầu tiên nằm giữa khung
    if (items[0]) offset = items[0].offsetTop + items[0].offsetHeight / 2 - winH / 2;
    clampWrap();
    apply();
    addEventListener('resize', layout);
    void document.fonts.ready.then(layout);   // font tải xong → chiều cao dòng đổi, tính lại vòng lặp
    requestAnimationFrame(tick);

    // Link chia sẻ dạng #film-3 → mở sẵn phim đó
    const n = FilmViewer.hashIndex();
    if (n && projects[n - 1]) openFilm(n - 1);
  });
}
