// Trang credits dùng chung cho Editor và 1st AD.
// Mỗi trang khai báo: <body data-category="Editor"> (đúng tên Vai trò / Category trong admin).
(() => {
  const $ = id => document.getElementById(id);
  const CATEGORY = document.body.dataset.category || 'Editor';
  const pad = n => String(n).padStart(2, '0');
  // Mỗi dự án: video nền chiếu 3 giây = thời gian dự án đó đi qua giữa màn hình
  const CLIP = 3;

  const SECTIONS = [
    { key: 'film',       name: 'FILM',                       who: 'Đạo diễn' },
    { key: 'mv',         name: 'MUSIC VIDEO',                who: 'Đạo diễn' },
    { key: 'commercial', name: 'COMMERCIAL / SOCIAL MEDIA',  who: 'Nhãn hàng' },
  ];

  // Chưa có video thật: 10 ô đánh số 1 → 10 (Film 1–4, MV 5–7, Commercial 8–10)
  const PLACEHOLDER = [
    ...[1, 2, 3, 4].map(n => ({ section: 'film', n })),
    ...[5, 6, 7].map(n => ({ section: 'mv', n })),
    ...[8, 9, 10].map(n => ({ section: 'commercial', n })),
  ].map(p => ({
    section: p.section,
    title: 'Tên dự án ' + pad(p.n),
    client: p.section === 'commercial' ? 'Tên nhãn hàng' : 'Tên đạo diễn',
    role: CATEGORY,
  }));

  function sectionOf(projectType) {
    const t = (projectType || '').toLowerCase();
    if (/music|mv/.test(t)) return 'mv';
    if (/commercial|social|tvc|quảng cáo|ads?\b/.test(t)) return 'commercial';
    return 'film';
  }

  // ---------- Dữ liệu ----------
  async function loadProjects() {
    try {
      const cats = await fetch('/api/videos/categories').then(r => r.ok ? r.json() : []);
      const norm = s => (s || '').toLowerCase().replace(/[^a-z0-9]/g, '');
      const cat = cats.find(c => norm(c) === norm(CATEGORY)) || CATEGORY;
      const r = await fetch(`/api/videos?category=${encodeURIComponent(cat)}&pageSize=60`);
      const items = r.ok ? ((await r.json()).items || []) : [];
      if (!items.length) return PLACEHOLDER;
      return items.map(v => {
        const created = v.createdAt ? new Date(v.createdAt) : null;
        return {
          id: v.id,
          section: sectionOf(v.projectType),
          title: v.title,
          client: v.client || '',
          poster: v.thumbnailUrl,
          start: v.previewStartSeconds || 0,
          // cho trình xem toàn màn hình
          role: v.category || CATEGORY,
          genre: v.genre || (v.tags || []).join(', '),
          time: v.productionPeriod
            || (created ? created.toLocaleDateString('vi-VN', { month: '2-digit', year: 'numeric' }) : ''),
          duration: v.durationText,
          description: v.description,
          credits: v.credits,
          youTubeUrl: v.youTubeUrl,
        };
      });
    } catch {
      return PLACEHOLDER;
    }
  }

  // ---------- Dựng credits + nền ----------
  const bg = $('bg'), sectionsBox = $('sections');
  let projects = [], items = [], slides = [];

  const PH_SVG = `<svg viewBox="0 0 100 100" preserveAspectRatio="none"><line x1="0" y1="0" x2="100" y2="100" vector-effect="non-scaling-stroke"/><line x1="100" y1="0" x2="0" y2="100" vector-effect="non-scaling-stroke"/></svg>`;

  function build() {
    // Sắp theo thứ tự mục rồi đánh số liên tục 1, 2, 3…
    projects = SECTIONS.flatMap(s => projects.filter(p => p.section === s.key));
    projects.forEach((p, i) => { p.no = i + 1; });

    sectionsBox.replaceChildren();
    for (const s of SECTIONS) {
      const list = projects.filter(p => p.section === s.key);
      if (!list.length) continue;
      const sec = document.createElement('section');
      sec.className = 'section'; sec.id = 'sec-' + s.key;
      const h = document.createElement('h2'); h.textContent = s.name;
      sec.appendChild(h);
      for (const p of list) {
        const b = document.createElement('button');
        b.type = 'button'; b.className = 'item'; b.dataset.i = p.no - 1;
        b.innerHTML = `<span class="pname"></span><span class="role"></span><span class="who"></span>`;
        b.querySelector('.pname').textContent = p.title;
        b.querySelector('.role').textContent = s.who;
        b.querySelector('.who').textContent = p.client || '—';
        b.addEventListener('click', () => openFilm(p.no - 1));
        sec.appendChild(b);
      }
      sectionsBox.appendChild(sec);
    }
    items = [...sectionsBox.querySelectorAll('.item')];

    bg.replaceChildren();
    slides = projects.map(p => {
      const d = document.createElement('div');
      if (p.id) {
        d.className = 'slide';
        const v = document.createElement('video');
        v.muted = true; v.playsInline = true; v.preload = 'none';
        if (p.poster) v.poster = p.poster;
        clip(v, p);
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
  const progress = $('progress'), bar = progress.querySelector('i');
  function clip(v, p) {
    let start = p.start;
    const seek = () => { try { v.currentTime = start; } catch {} };
    v.addEventListener('loadedmetadata', () => { if (start >= (v.duration || 0)) start = 0; seek(); });
    v.addEventListener('timeupdate', () => {
      const end = Math.min(start + CLIP, v.duration || Infinity);
      if (v.currentTime >= end - 0.05 || v.currentTime < start - 0.5) seek();
      if (projects[active] === p) {
        const t = Math.max(0, v.currentTime - start), len = end - start;
        bar.style.width = Math.min(100, t / len * 100) + '%';
        $('sec').textContent = `0:${pad(Math.floor(t))} / 0:${pad(Math.round(len))}`;
      }
    });
    v.addEventListener('ended', () => { seek(); v.play().catch(() => {}); });
  }

  const detailCache = new Map();
  const videoUrl = id => {
    if (!detailCache.has(id)) {
      detailCache.set(id, fetch(`/api/videos/${id}`).then(r => r.ok ? r.json() : null)
        .then(d => d && d.videoUrl).catch(() => null));
    }
    return detailCache.get(id);
  };

  let active = -1;
  async function setActive(i) {
    if (i === active || i < 0) return;
    active = i;
    const p = projects[i];
    allItems.forEach(el => el.classList.toggle('on', +el.dataset.i === i));
    slides.forEach((s, k) => s.classList.toggle('on', k === i));

    const sec = SECTIONS.find(s => s.key === p.section);
    $('now').innerHTML = '';
    $('now').append(`${pad(p.no)} / ${pad(projects.length)}`);
    const span = document.createElement('span'); span.textContent = sec.name;
    $('now').appendChild(span);

    // Thanh thời gian CLIP giây
    bar.style.width = '0';
    progress.classList.remove('demo');
    $('sec').textContent = CLIP + 's';

    slides.forEach((s, k) => { const v = s.querySelector('video'); if (v && k !== i) v.pause(); });
    const v = slides[i].querySelector('video');
    if (v) {
      if (!v.src) { const url = await videoUrl(p.id); if (url) v.src = url; }
      if (active === i && !viewerOpen()) v.play().catch(() => {});
    } else {
      void progress.offsetWidth;          // chạy lại animation thanh thời gian
      progress.classList.add('demo');
    }
  }

  // ---------- Khung credits ----------
  const win = $('window'), roll = $('roll');
  const header = document.querySelector('header');
  let winH = 0, offset = 0, loopStart = 0, period = 0, allItems = [];

  // Chạy vòng: nhân bản danh sách nối liền phía sau bản gốc.
  // Khi bản gốc đã trôi hết lên trên, lùi lại đúng 1 vòng → nhìn liền mạch,
  // sau sản phẩm cuối là sản phẩm đầu.
  function makeLoop() {
    roll.querySelectorAll('.loop-copy').forEach(c => c.remove());
    loopStart = sectionsBox.offsetTop;
    period = sectionsBox.offsetHeight;
    const copies = period > 0 ? 1 + Math.ceil(winH / period) : 0;
    let after = sectionsBox;
    for (let c = 0; c < copies; c++) {
      const copy = sectionsBox.cloneNode(true);
      copy.removeAttribute('id');
      copy.className = 'loop-copy';
      copy.setAttribute('aria-hidden', 'true');
      copy.querySelectorAll('[id]').forEach(el => el.removeAttribute('id'));
      copy.querySelectorAll('.item').forEach(el => {
        el.tabIndex = -1;
        el.addEventListener('click', () => openFilm(+el.dataset.i));
      });
      after.after(copy);
      after = copy;
    }
    allItems = [...roll.querySelectorAll('.item')];
  }

  // Đặt khung ngay dưới menu; chừa khoảng trống phía trên bằng chiều cao khung
  // để credits bắt đầu từ mép dưới đi lên.
  function layout() {
    win.style.setProperty('--win-top', Math.ceil(header.getBoundingClientRect().bottom + 16) + 'px');
    winH = win.clientHeight;
    roll.style.paddingTop = winH + 'px';
    makeLoop();
    clampWrap();
  }

  function clampWrap() {
    if (period <= 0) return;
    while (offset < loopStart) offset += period;
    while (offset >= loopStart + period) offset -= period;
  }

  function apply() { roll.style.transform = 'translate3d(0, ' + (-offset) + 'px, 0)'; }

  // Dự án nằm gần giữa khung nhất là dự án đang chiếu
  function pickActive() {
    const mid = offset + winH / 2;
    let best = 0, dist = Infinity;
    allItems.forEach(el => {
      const d = Math.abs(el.offsetTop + el.offsetHeight / 2 - mid);
      if (d < dist) { dist = d; best = +el.dataset.i; }
    });
    setActive(best);
  }

  // ---------- Tự chạy như credits cuối phim, vẫn dùng được chuột ----------
  const reduced = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const autoRoll = !reduced;
  let last = 0, target = null;

  // Tốc độ: mỗi dự án đi qua giữa khung trong đúng CLIP giây
  const speed = () => (items[0] ? items[0].offsetHeight : 120) / CLIP;

  // Lăn chuột / vuốt chỉ đẩy credits đi; credits vẫn tự chạy tiếp ngay, không dừng chờ
  function nudge(dy) {
    target = null;
    offset += dy;
    clampWrap();
  }

  // Con lăn chuột / bàn di chuột: tua credits, KHÔNG cuộn trang
  const viewerOpen = () => window.FilmViewer && window.FilmViewer.isOpen();

  addEventListener('wheel', e => {
    if (viewerOpen()) return;
    if (e.target.closest && e.target.closest('.bar')) return;
    e.preventDefault();
    const unit = e.deltaMode === 1 ? 16 : e.deltaMode === 2 ? winH : 1;
    nudge(e.deltaY * unit);
  }, { passive: false });

  // Vuốt trên điện thoại
  let touchY = null;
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
    const steps = { ArrowDown: 60, ArrowUp: -60, PageDown: winH * 0.8, PageUp: -winH * 0.8 };
    if (e.key === ' ' && e.target === document.body) { e.preventDefault(); nudge(winH * 0.8); }
    else if (e.key in steps) { e.preventDefault(); nudge(steps[e.key]); }
    else if (e.key === 'Home') { e.preventDefault(); focusItem(0); }
  });


  // Bấm vào một dự án / mục lục → trượt dự án đó ra giữa khung
  // (chọn bản gần vị trí hiện tại nhất để không phải trượt ngược cả vòng)
  function focusItem(i) {
    const el = items[i];
    if (!el) return;
    const base = el.offsetTop + el.offsetHeight / 2 - winH / 2;
    let best = base;
    for (let k = 1; period > 0 && k <= 2; k++) {
      const c = base + k * period;
      if (Math.abs(c - offset) < Math.abs(best - offset)) best = c;
    }
    target = best;
    if (reduced) { offset = target; target = null; clampWrap(); }
  }

  // Bấm vào một sản phẩm → kéo nó ra giữa khung và mở trình xem toàn màn hình (giống trang Director)
  function openFilm(i) {
    const p = projects[i];
    if (!p) return;
    focusItem(i);
    slides.forEach(s => { const v = s.querySelector('video'); if (v) v.pause(); });
    window.FilmViewer.open({
      index: p.no, id: p.id, title: p.title,
      kicker: CATEGORY, role: p.role || CATEGORY, time: p.time,
      genre: p.genre, duration: p.duration, description: p.description,
      credits: p.credits, youTubeUrl: p.youTubeUrl,
      previewStart: p.start, poster: p.poster, ratio: 16 / 9,
    }, {
      onClose() {
        const v = slides[active] && slides[active].querySelector('video');
        if (v && v.src) v.play().catch(() => {});
      },
    });
  }

  function tick(now) {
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

  loadProjects().then(list => {
    projects = list;
    build();
    layout();
    // Vào trang là thấy ngay mục FILM: sản phẩm đầu tiên nằm giữa khung
    if (items[0]) offset = items[0].offsetTop + items[0].offsetHeight / 2 - winH / 2;
    clampWrap();
    apply();
    addEventListener('resize', layout);
    requestAnimationFrame(tick);

    // Link chia sẻ dạng #film-3 → mở sẵn phim đó
    const n = window.FilmViewer.hashIndex();
    if (n && projects[n - 1]) openFilm(n - 1);
  });
})();
