// Trình xem phim toàn màn hình — dùng chung cho Director, Editor, 1st AD.
//
//   FilmViewer.open(film, { onClose })   mở trình xem
//   FilmViewer.isOpen()                  đang mở hay không
//   FilmViewer.getDetail(id)             lấy /api/videos/{id} (có cache)
//   FilmViewer.teaser(video, start, len) cho <video> chỉ lặp đoạn [start, start + len]
//
// film = { index, id, title, kicker, role, time, genre, duration, description,
//          credits, youTubeUrl, previewStart, poster, ratio }
// film.id trống → hiện khung tượng trưng thay cho video.
(() => {
  const TEASER = 15;
  const pad = n => String(n).padStart(2, '0');
  const fmt = s => `0:${pad(Math.floor(s))}`;

  // ---------- Tiện ích ----------
  const detailCache = new Map();
  function getDetail(id) {
    if (!id) return Promise.resolve(null);
    if (!detailCache.has(id)) {
      detailCache.set(id, fetch(`/api/videos/${id}`).then(r => r.ok ? r.json() : null).catch(() => null));
    }
    return detailCache.get(id);
  }

  // Cho video chỉ chạy vòng lặp trong [start, start + len]
  function teaser(v, start, len = TEASER, onTick) {
    start = start || 0;
    const seek = () => { try { v.currentTime = start; } catch {} };
    v.addEventListener('loadedmetadata', () => {
      if (start >= (v.duration || 0)) start = 0;   // mốc vượt quá độ dài video → chạy từ đầu
      seek();
    });
    v.addEventListener('timeupdate', () => {
      const end = Math.min(start + len, v.duration || Infinity);
      if (v.currentTime >= end - 0.05 || v.currentTime < start - 0.5) seek();
      if (onTick) onTick(Math.max(0, v.currentTime - start), end - start);
    });
    v.addEventListener('ended', () => { seek(); v.play().catch(() => {}); });
  }

  const PH_SVG = `<svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
      <line x1="0" y1="0" x2="100" y2="100" vector-effect="non-scaling-stroke"/>
      <line x1="100" y1="0" x2="0" y2="100" vector-effect="non-scaling-stroke"/></svg>`;

  // ---------- Giao diện ----------
  const root = document.createElement('div');
  root.className = 'viewer';
  root.id = 'viewer';
  root.setAttribute('role', 'dialog');
  root.setAttribute('aria-modal', 'true');
  root.setAttribute('aria-labelledby', 'v-title');
  root.innerHTML = `
  <div class="v-stage" id="v-stage"></div>

  <div class="v-top">
    <div>
      <h2 id="v-title"></h2>
      <small id="v-sub"></small>
    </div>
    <button class="v-btn" id="v-close" type="button" aria-label="Đóng">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6 6 18"/></svg>
    </button>
  </div>

  <div class="v-bottom">
    <div class="v-progress" id="v-progress" aria-hidden="true"><i></i></div>
    <span class="v-time" id="v-time">TEASER · ${TEASER}s</span>
    <div class="v-actions">
      <button class="v-btn" id="v-sound" type="button" aria-pressed="true" aria-label="Tắt tiếng">
        <svg class="alt" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M11 5 6 9H3v6h3l5 4z"/><path d="M15.5 8.5a5 5 0 0 1 0 7M19 5a10 10 0 0 1 0 14"/></svg>
        <svg class="main" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M11 5 6 9H3v6h3l5 4z"/><path d="m22 9-6 6M16 9l6 6"/></svg>
      </button>
      <button class="v-btn" id="v-link-btn" type="button" aria-expanded="false" aria-controls="v-link" aria-label="Link phim">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M10 13a5 5 0 0 0 7.07 0l3-3a5 5 0 0 0-7.07-7.07l-1.5 1.5"/><path d="M14 11a5 5 0 0 0-7.07 0l-3 3a5 5 0 0 0 7.07 7.07l1.5-1.5"/></svg>
      </button>
      <button class="v-btn" id="v-info-btn" type="button" aria-expanded="false" aria-controls="detail" aria-label="Thông tin chi tiết phim">
        <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M12 11v6"/><circle cx="12" cy="7.5" r=".6" fill="currentColor"/><circle cx="12" cy="12" r="10"/></svg>
      </button>

      <div class="v-link" id="v-link" role="region" aria-label="Link phim">
        <span class="lbl">Xem phim đầy đủ</span>
        <div id="v-link-watch"></div>
        <span class="lbl">Chia sẻ link</span>
        <div class="copy-row">
          <input id="v-link-share" type="text" readonly aria-label="Link chia sẻ">
          <button id="v-link-copy" type="button">SAO CHÉP</button>
        </div>
      </div>
    </div>
  </div>

  <div class="detail" id="detail">
    <article class="detail-card" role="document" aria-labelledby="d-title">
      <button class="x" id="d-close" type="button" aria-label="Đóng thông tin">×</button>
      <div class="d-info">
        <p class="kicker" id="d-kicker"></p>
        <h3 id="d-title"></h3>
        <dl>
          <div><dt>Thể loại</dt><dd id="d-genre"></dd></div>
          <div><dt>Vai trò</dt><dd id="d-role"></dd></div>
          <div><dt>Thời gian</dt><dd id="d-time"></dd></div>
          <div><dt>Thời lượng</dt><dd id="d-duration"></dd></div>
        </dl>
        <section><h4>Mô tả</h4><p class="text" id="d-desc"></p></section>
        <section><h4>Ê-kíp</h4><div class="credits" id="d-credits"></div></section>
        <p class="end" aria-hidden="true">— THE END —</p>
      </div>
      <div class="d-media" aria-label="Hình ảnh phim">
        <h4>Hình ảnh <span id="d-count"></span></h4>
        <div class="gallery" id="d-gallery"></div>
      </div>
    </article>
  </div>`;
  document.body.appendChild(root);

  const $ = id => root.querySelector('#' + id);
  const stage = $('v-stage');
  const linkBtn = $('v-link-btn'), linkPop = $('v-link');
  const infoBtn = $('v-info-btn'), detail = $('detail');
  const soundBtn = $('v-sound');
  const progress = $('v-progress'), bar = progress.querySelector('i');
  let open = false, current = null, lastFocus = null, closing = false, onClose = null;

  const shareUrl = film => `${location.origin}${location.pathname}#film-${film.index}`;

  // ---------- Mở / đóng ----------
  async function openViewer(film, opts = {}) {
    current = film;
    onClose = opts.onClose || null;
    lastFocus = document.activeElement;
    open = true;

    $('v-title').textContent = film.title;
    $('v-sub').textContent = [film.role, film.time].filter(Boolean).join(' · ').toUpperCase();
    closeLink(); closeDetail();
    history.replaceState(null, '', '#film-' + film.index);

    // Sân khấu: video thật hoặc khung tượng trưng
    stage.replaceChildren();
    progress.classList.remove('demo');
    bar.style.width = '0';
    $('v-time').textContent = `TEASER · ${TEASER}s`;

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
      teaser(v, film.previewStart, TEASER, (t, len) => {
        bar.style.width = Math.min(100, t / len * 100) + '%';
        $('v-time').textContent = `${fmt(t)} / ${fmt(len)}`;
      });
      stage.appendChild(v);
      const d = await getDetail(film.id);
      if (current !== film) return;
      if (d && d.videoUrl) {
        v.src = d.videoUrl;
        v.play().catch(() => { v.muted = true; setSound(false); v.play().catch(() => {}); });
      }
    } else {
      const ph = document.createElement('div');
      ph.className = 'v-ph';
      ph.style.setProperty('--r', film.ratio || 16 / 9);
      ph.innerHTML = PH_SVG + `<span>TEASER ${TEASER}s · ${pad(film.index)}</span>`;
      stage.appendChild(ph);
      progress.classList.add('demo');
    }
  }

  function closeViewer() {
    if (!open) return;
    open = false; current = null;
    const v = stage.querySelector('video');
    if (v) { v.pause(); v.removeAttribute('src'); v.load(); }
    root.classList.remove('show');
    document.body.style.overflow = '';
    history.replaceState(null, '', location.pathname);
    if (document.fullscreenElement) { closing = true; document.exitFullscreen().catch(() => {}); }
    const cb = onClose; onClose = null;
    if (cb) cb();
    if (lastFocus && lastFocus.focus) lastFocus.focus();
  }

  // Thoát toàn màn hình bằng phím Esc → đóng luôn trình xem
  document.addEventListener('fullscreenchange', () => {
    if (!document.fullscreenElement && open && !closing) closeViewer();
    closing = false;
  });

  // ---------- Âm thanh ----------
  function setSound(on) {
    soundBtn.setAttribute('aria-pressed', String(on));
    soundBtn.setAttribute('aria-label', on ? 'Tắt tiếng' : 'Bật tiếng');
    const v = stage.querySelector('video');
    if (v) v.muted = !on;
  }
  soundBtn.addEventListener('click', () => setSound(soundBtn.getAttribute('aria-pressed') !== 'true'));

  // ---------- Popup link ----------
  function closeLink() { linkPop.classList.remove('open'); linkBtn.setAttribute('aria-expanded', 'false'); }
  linkBtn.addEventListener('click', () => {
    if (linkPop.classList.contains('open')) { closeLink(); return; }
    closeDetail();
    const watch = $('v-link-watch');
    if (current.youTubeUrl) {
      const a = document.createElement('a');
      a.className = 'watch'; a.href = current.youTubeUrl; a.target = '_blank'; a.rel = 'noopener';
      a.textContent = current.youTubeUrl.replace(/^https?:\/\/(www\.)?/, '') + ' ↗';
      watch.replaceChildren(a);
    } else {
      const p = document.createElement('p');
      p.className = 'none'; p.textContent = 'Chưa có link phim đầy đủ.';
      watch.replaceChildren(p);
    }
    $('v-link-share').value = shareUrl(current);
    $('v-link-copy').textContent = 'SAO CHÉP';
    linkPop.classList.add('open');
    linkBtn.setAttribute('aria-expanded', 'true');
  });
  $('v-link-copy').addEventListener('click', async () => {
    const input = $('v-link-share');
    try { await navigator.clipboard.writeText(input.value); }
    catch { input.select(); document.execCommand('copy'); }
    $('v-link-copy').textContent = 'ĐÃ CHÉP ✓';
  });

  // ---------- Popup thông tin chi tiết (giữa màn hình) ----------
  function closeDetail() {
    detail.classList.remove('open');
    infoBtn.setAttribute('aria-expanded', 'false');
  }

  function galleryPlaceholders(n) {
    return Array.from({ length: n }, (_, i) => {
      const f = document.createElement('figure');
      f.innerHTML = `<div class="pic">${PH_SVG}<span class="num">${pad(i + 1)}</span></div>`;
      return f;
    });
  }

  // "Quay phim: Trần B" → chức danh "Quay phim" + tên "Trần B".
  // Dòng không có dấu ":" thì hiện như một tên.
  function renderCredits(text) {
    const box = $('d-credits');
    const lines = (text || '').split(/\r?\n/).map(l => l.trim()).filter(Boolean);
    if (!lines.length) {
      const p = document.createElement('p');
      p.className = 'names'; p.textContent = '—';
      box.replaceChildren(p);
      return;
    }
    box.replaceChildren(...lines.map(line => {
      const item = document.createElement('div');
      const i = line.indexOf(':');
      if (i > 0) {
        const role = document.createElement('span');
        role.className = 'role'; role.textContent = line.slice(0, i).trim();
        item.appendChild(role);
      }
      const names = document.createElement('span');
      names.className = 'names'; names.textContent = (i > 0 ? line.slice(i + 1) : line).trim();
      item.appendChild(names);
      return item;
    }));
  }

  async function openDetail() {
    closeLink();
    const film = current;
    $('d-kicker').textContent = [film.kicker || film.role, film.time].filter(Boolean).join(' · ');
    $('d-title').textContent = film.title;
    $('d-genre').textContent = film.genre || '—';
    $('d-role').textContent = film.role || '—';
    $('d-time').textContent = film.time || '—';
    $('d-duration').textContent = film.duration || '—';
    $('d-desc').textContent = film.description || '—';
    renderCredits(film.credits);

    // Ảnh: hiện ô tượng trưng trước, có ảnh thật thì thay vào
    const gallery = $('d-gallery');
    gallery.replaceChildren(...galleryPlaceholders(3));
    gallery.scrollTop = 0;
    $('d-count').textContent = '';
    detail.classList.add('open');
    infoBtn.setAttribute('aria-expanded', 'true');
    $('d-close').focus();

    const d = await getDetail(film.id);
    if (current !== film || !d || !(d.images || []).length) return;
    $('d-count').textContent = pad(d.images.length);
    gallery.replaceChildren(...d.images.map(img => {
      const f = document.createElement('figure');
      const pic = document.createElement('div');
      pic.className = 'pic';
      const im = document.createElement('img');
      im.src = img.url; im.alt = img.caption || film.title; im.loading = 'lazy';
      pic.appendChild(im);
      f.appendChild(pic);
      if (img.caption) {
        const c = document.createElement('figcaption');
        c.textContent = img.caption;
        f.appendChild(c);
      }
      return f;
    }));
  }

  infoBtn.addEventListener('click', () => detail.classList.contains('open') ? closeDetail() : openDetail());
  $('d-close').addEventListener('click', () => { closeDetail(); infoBtn.focus(); });
  detail.addEventListener('click', e => { if (e.target === detail) closeDetail(); });
  $('v-close').addEventListener('click', closeViewer);

  // Bấm ra ngoài popup link thì đóng
  root.addEventListener('click', e => {
    if (linkPop.classList.contains('open') && !linkPop.contains(e.target) && !linkBtn.contains(e.target)) closeLink();
  });

  document.addEventListener('keydown', e => {
    if (!open || e.key !== 'Escape') return;
    e.preventDefault();
    if (detail.classList.contains('open')) closeDetail();
    else if (linkPop.classList.contains('open')) closeLink();
    else closeViewer();
  });

  window.FilmViewer = {
    open: openViewer,
    close: closeViewer,
    isOpen: () => open,
    getDetail,
    teaser,
    // Số phim trong link chia sẻ (#film-3), null nếu không có
    hashIndex: () => { const m = location.hash.match(/^#film-(\d+)$/); return m ? +m[1] : null; },
  };
})();
