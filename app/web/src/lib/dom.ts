/** getElementById, ném lỗi nếu thiếu (lỗi lập trình, không phải lỗi dữ liệu). */
export function byId<T extends HTMLElement = HTMLElement>(id: string, root: ParentNode = document): T {
  const el = root instanceof Document ? root.getElementById(id) : root.querySelector(`#${id}`);
  if (!el) throw new Error(`Thiếu phần tử #${id}`);
  return el as T;
}

/** querySelector, ném lỗi nếu thiếu. */
export function q<T extends Element = HTMLElement>(selector: string, root: ParentNode = document): T {
  const el = root.querySelector(selector);
  if (!el) throw new Error(`Thiếu phần tử ${selector}`);
  return el as T;
}

export function el<K extends keyof HTMLElementTagNameMap>(
  tag: K, className?: string | null, text?: string | null,
): HTMLElementTagNameMap[K] {
  const e = document.createElement(tag);
  if (className) e.className = className;
  if (text != null) e.textContent = text;
  return e;
}

export const pad = (n: number): string => String(n).padStart(2, '0');

export const reducedMotion = (): boolean => matchMedia('(prefers-reduced-motion: reduce)').matches;

/** Khung tượng trưng: 2 đường chéo như storyboard. */
export const PH_SVG = `<svg viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
  <line x1="0" y1="0" x2="100" y2="100" vector-effect="non-scaling-stroke"/>
  <line x1="100" y1="0" x2="0" y2="100" vector-effect="non-scaling-stroke"/></svg>`;

/**
 * "Quay phim: Trần B" → chức danh "Quay phim" + tên "Trần B".
 * Dòng không có dấu ":" thì hiện như một tên. Không có dòng nào → "—".
 */
export function renderCreditLines(text: string | null | undefined, emptyClass: string): HTMLElement[] {
  const lines = (text || '').split(/\r?\n/).map(l => l.trim()).filter(Boolean);
  if (!lines.length) return [el('p', emptyClass, '—')];
  return lines.map(line => {
    const item = el('div');
    const i = line.indexOf(':');
    if (i > 0) item.appendChild(el('span', 'role', line.slice(0, i).trim()));
    item.appendChild(el('span', 'names', (i > 0 ? line.slice(i + 1) : line).trim()));
    return item;
  });
}

/** Tháng/năm theo kiểu Việt Nam, vd "03/2025". */
export const monthYear = (iso?: string | null): string =>
  iso ? new Date(iso).toLocaleDateString('vi-VN', { month: '2-digit', year: 'numeric' }) : '';
