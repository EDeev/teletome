/* Teletome — интерактивный макет. Каждое окно (компьютер, телефон) — свой экземпляр UI со своим состоянием;
   тема и данные общие. Всё, что здесь есть, переносится в приложение один в один (размеры — в proto.css).
   На телефоне те же возможности, что на компьютере (решение владельца 03.12): шапка → «Информация», ⋮ — остальное. */
'use strict';
const ICON = {
  search: 'M4,11 A7,7 0 1 0 18,11 A7,7 0 1 0 4,11 M20,20 L16.5,16.5',
  calendar: 'M6,5 H18 A2.5,2.5 0 0 1 20.5,7.5 V17.5 A2.5,2.5 0 0 1 18,20 H6 A2.5,2.5 0 0 1 3.5,17.5 V7.5 A2.5,2.5 0 0 1 6,5 Z M8,3 V7 M16,3 V7 M3.5,10 H20.5',
  image: 'M6,4.5 H18 A2.5,2.5 0 0 1 20.5,7 V17 A2.5,2.5 0 0 1 18,19.5 H6 A2.5,2.5 0 0 1 3.5,17 V7 A2.5,2.5 0 0 1 6,4.5 Z M7.4,10 A1.6,1.6 0 1 0 10.6,10 A1.6,1.6 0 1 0 7.4,10 M4,17 L9,12 L13,16 L15.5,13.5 L20,18',
  more: 'M11.2,5.5 A0.8,0.8 0 1 0 12.8,5.5 A0.8,0.8 0 1 0 11.2,5.5 M11.2,12 A0.8,0.8 0 1 0 12.8,12 A0.8,0.8 0 1 0 11.2,12 M11.2,18.5 A0.8,0.8 0 1 0 12.8,18.5 A0.8,0.8 0 1 0 11.2,18.5',
  back: 'M15,5 L8,12 L15,19', close: 'M6,6 L18,18 M18,6 L6,18',
  folder: 'M5.5,5.5 H9.5 L11.5,7.5 H18.5 A2,2 0 0 1 20.5,9.5 V17.5 A2,2 0 0 1 18.5,19.5 H5.5 A2,2 0 0 1 3.5,17.5 V7.5 A2,2 0 0 1 5.5,5.5 Z',
  zip: 'M6,3.5 H14 L18,7.5 V20 A1,1 0 0 1 17,21 H6 A1,1 0 0 1 5,20 V4.5 A1,1 0 0 1 6,3.5 Z M10,4 V6 M10,8 V10 M10,12 V14 M9,15 H11.5 V18 H9 Z',
  play: 'M8,5.5 V18.5 L19,12 Z',
  file: 'M7,3.5 H14 L18.5,8 V20 A1,1 0 0 1 17.5,21 H7 A1,1 0 0 1 6,20 V4.5 A1,1 0 0 1 7,3.5 Z M14,3.5 V8 H18.5',
  info: 'M3.5,12 A8.5,8.5 0 1 0 20.5,12 A8.5,8.5 0 1 0 3.5,12 M12,11 V16 M12,8 V8.1',
  users: 'M5.8,8.5 A3.2,3.2 0 1 0 12.2,8.5 A3.2,3.2 0 1 0 5.8,8.5 M3.5,19 C4.1,15.8 6.3,14 9,14 C11.7,14 13.9,15.8 14.5,19 M14.6,9.5 A2.4,2.4 0 1 0 19.4,9.5 A2.4,2.4 0 1 0 14.6,9.5 M16,14.2 C18.3,14.3 20,15.9 20.5,18.5',
  chat: 'M6.5,4 H17.5 A2.5,2.5 0 0 1 20,6.5 V13.5 A2.5,2.5 0 0 1 17.5,16 H10 L5.5,20 V16 A2.5,2.5 0 0 1 4,13.5 V6.5 A2.5,2.5 0 0 1 6.5,4 Z',
  chart: 'M6,19 V13 M12,19 V5 M18,19 V9', menu: 'M4,7 H20 M4,12 H20 M4,17 H20',
  down: 'M6,9 L12,15 L18,9', up: 'M6,15 L12,9 L18,15', left: 'M15,6 L9,12 L15,18', right: 'M9,6 L15,12 L9,18',
  sliders: 'M4,7 H13 M17,7 H20 M4,17 H7 M11,17 H20 M15,4.5 V9.5 M9,14.5 V19.5',
  sun: 'M8.5,12 A3.5,3.5 0 1 0 15.5,12 A3.5,3.5 0 1 0 8.5,12 M12,3 V5 M12,19 V21 M3,12 H5 M19,12 H21 M5.6,5.6 L7,7 M17,17 L18.4,18.4 M5.6,18.4 L7,17 M17,7 L18.4,5.6',
  moon: 'M19.5,14.5 A8,8 0 1 1 9.5,4.5 A6.5,6.5 0 0 0 19.5,14.5 Z',
  help: 'M3.5,12 A8.5,8.5 0 1 0 20.5,12 A8.5,8.5 0 1 0 3.5,12 M9.6,9.5 A2.5,2.5 0 1 1 13,11.8 C12.4,12.1 12,12.6 12,13.3 V13.7 M12,16.5 V16.6',
  history: 'M4,12 A8,8 0 1 0 6.4,6.3 L4,8.5 M4,4 V8.5 H8.5 M12,8 V12 L15,14',
  link: 'M10,14 A4,4 0 0 0 15.6,14 L18.6,11 A4,4 0 0 0 13,5.4 L12,6.4 M14,10 A4,4 0 0 0 8.4,10 L5.4,13 A4,4 0 0 0 11,18.6 L12,17.6',
  bookmark: 'M7,4 H17 A1,1 0 0 1 18,5 V20 L12,16 L6,20 V5 A1,1 0 0 1 7,4 Z',
  mic: 'M9,6 A3,3 0 0 1 15,6 V11 A3,3 0 0 1 9,11 Z M5.5,11 A6.5,6.5 0 0 0 18.5,11 M12,17.5 V20.5',
  music: 'M9,17.5 V5.5 L19,3.5 V15.5 M4,17.5 A2.5,2.5 0 1 0 9,17.5 A2.5,2.5 0 1 0 4,17.5 M14,15.5 A2.5,2.5 0 1 0 19,15.5 A2.5,2.5 0 1 0 14,15.5',
  poll: 'M5,20 V12 M12,20 V5 M19,20 V9',
  pin: 'M12,21 C12,21 5,14.5 5,9.5 A7,7 0 0 1 19,9.5 C19,14.5 12,21 12,21 Z M9.5,9.5 A2.5,2.5 0 1 0 14.5,9.5 A2.5,2.5 0 1 0 9.5,9.5',
  pinned: 'M9,4 H15 M10,4 V10 L7,14 H17 L14,10 V4 M12,14 V20',
  external: 'M14,4 H20 V10 M20,4 L11,13 M18,14 V19 A1,1 0 0 1 17,20 H5 A1,1 0 0 1 4,19 V7 A1,1 0 0 1 5,6 H10',
  download: 'M12,4 V15 M7,10 L12,15 L17,10 M5,20 H19', save: 'M12,4 V15 M7,10 L12,15 L17,10 M5,20 H19',
  plus: 'M12,5 V19 M5,12 H19', user: 'M8.5,8 A3.5,3.5 0 1 0 15.5,8 A3.5,3.5 0 1 0 8.5,8 M5,20 C5.6,16.4 8.4,14.5 12,14.5 C15.6,14.5 18.4,16.4 19,20',
  merge: 'M6,4 V9 C6,12 12,12 12,15 V20 M18,4 V9 C18,12 12,12 12,15', copy: 'M9,9 H19 V19 H9 Z M5,15 V5 H15',
  filter: 'M4,6 H20 M7,12 H17 M10,18 H14', drop: 'M12,4 V14 M8,10 L12,14 L16,10 M5,15 V18 A2,2 0 0 0 7,20 H17 A2,2 0 0 0 19,18 V15',
  ret: 'M9,14 L4,9 L9,4 M4,9 H14 A6,6 0 0 1 14,21 H11', collapse: 'M11,6 L5,12 L11,18 M19,6 L13,12 L19,18', expand: 'M13,6 L19,12 L13,18 M5,6 L11,12 L5,18',
  warn: 'M12,4 L21,19 H3 Z M12,10 V14 M12,16.5 V16.6', hash: 'M9,4 L7,20 M17,4 L15,20 M4,9 H20 M4,15 H20',
};
const FILL = {play: 'M8,5.5 V18.5 L19,12 Z', pause: 'M7,5 H10.5 V19 H7 Z M13.5,5 H17 V19 H13.5 Z'};
const ic = (n, cls = '') => `<svg class="i ${cls}" viewBox="0 0 24 24"><path d="${ICON[n]}"/></svg>`;
const fi = n => `<svg viewBox="0 0 24 24"><path d="${FILL[n]}"/></svg>`;
/* Знак — «Стопка выгрузок», утверждён 04.12.2026 (docs/design/logo/teletome.svg) */
const BOOK = '<svg viewBox="0 0 120 120"><defs><linearGradient id="tlogo" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#5EB5F7"/><stop offset="1" stop-color="#2A8BE0"/></linearGradient></defs><rect width="120" height="120" rx="28" fill="url(#tlogo)"/><rect x="34" y="18" width="66" height="44" rx="14" fill="#fff" opacity=".35"/><rect x="26" y="32" width="66" height="44" rx="14" fill="#fff" opacity=".6"/><path fill="#fff" d="M32,46 H84 A14,14 0 0 1 98,60 V82 A14,14 0 0 1 84,96 H46 L28,106 V95 A14,14 0 0 1 18,82 V60 A14,14 0 0 1 32,46 Z"/><circle cx="42" cy="71" r="5" fill="#2A8BE0"/><circle cx="58" cy="71" r="5" fill="#2A8BE0"/><circle cx="74" cy="71" r="5" fill="#2A8BE0"/></svg>';
const ava = (p, sz, chat) => p ? `<div class="ava s${sz} a${p.color}">${esc(p.ini)}</div>` : `<div class="ava s${sz} a5">${esc(initials(chat?.name || '?'))}</div>`;
const chatAva = (chat, sz) => `<div class="ava s${sz} a${chat.isChannel ? 2 : 5}">${esc(initials(chat.name))}</div>`;
const T = 'tabindex="0"';

const PREFS = {themePref: 'dark', zoom: 100, text: 15, wall: true, h24: true, dateFmt: 'long', spoil: false, last: true, yo: true, forms: true, caseS: false, speed: 1, autoplay: true, warnRun: true, recent: true, session: true, savedir: '~/Документы/Teletome'};
const G = {theme: 'dark', device: 'desktop', size: 'wide', chat: 'group', data: null, apps: [], cache: new Map(), ...PREFS};
const ZOOMS = [80, 90, 100, 110, 125, 150];
// время в ленте: 24 или 12 часов, меняется в настройках
function applyClock() { fmt.t = G.h24 ? new Intl.DateTimeFormat('ru-RU', {hour: '2-digit', minute: '2-digit'}) : new Intl.DateTimeFormat('en-US', {hour: 'numeric', minute: '2-digit', hour12: true}); }
const MERGED_DEFAULT = 'm:2,3,4';
const idsOf = k => k === 'group' ? [0] : k?.startsWith('m:') ? k.slice(2).split(',').map(Number) : [];
const keyOf = ids => { ids = [...new Set(ids)].sort((a, b) => a - b); return ids.length === 1 && ids[0] === 0 ? 'group' : 'm:' + ids.join(','); };
const family = k => k === 'group' || !!k?.startsWith('m:');
function getChat(k) {
  if (!k) return null;
  if (k === 'group' || k === 'channel') return G.data[k];
  if (!G.cache.has(k)) G.cache.set(k, buildMerged(G.data.group, idsOf(k)));
  return G.cache.get(k);
}
const ERRORS = {
  html: {icon: 'file', t: 'В выгрузке нет result.json', d: 'Похоже, чат выгружен в формате HTML: в папке только messages.html. Teletome читает машиночитаемый JSON.', how: true},
  broken: {icon: 'zip', t: 'Архив повреждён', d: 'result.json оборвался на 63 % — архив скачан или скопирован не полностью. Откройте распакованную папку или скопируйте архив заново.'},
  empty: {icon: 'folder', t: 'Это не выгрузка Telegram', d: 'В папке «Документы» нет result.json и папок выгрузки (photos, files…). Выберите папку ChatExport_… или архив с ней.', how: true},
};

class UI {
  constructor(el, phone) {
    this.el = el; this.phone = phone;
    this.st = {chat: null, open: [], info: true, infoOver: false, infoTab: 0, profile: null, ptab: 0, stats: false, sPerson: null, sPeriod: 'all', sCmp: false, sFilt: false,
      search: null, cal: null, menu: false, settings: false, help: false, viewer: null, ctx: null, me: null, marks: new Set(), toast: null, loading: null,
      ask: null, other: false, picker: false, exp: null, error: null, drop: false, collapsed: false, srcOpen: false, hist: [], speed: 1};
    this.feedNode = null; this.feedKey = ''; this.audio = null; this.playing = null;
    el.addEventListener('click', e => this.click(e));
    // средняя кнопка мыши по чату в списке закрывает его, как вкладку в браузере
    el.addEventListener('auxclick', e => { const r = e.button === 1 && e.target.closest('.chat-row[data-act="chat"]'); if (!r) return; e.preventDefault(); const s = this.st, v = r.dataset.v; s.open = s.open.filter(k => k !== v); if (s.chat === v) s.chat = s.open[0] || null; this.feedKey = ''; this.render(); });
    el.addEventListener('contextmenu', e => this.context(e));
    el.addEventListener('input', e => this.input(e));
    el.addEventListener('change', e => this.change(e));
    el.addEventListener('mousedown', e => this.scrubStart(e));
    el.addEventListener('keydown', e => {
      if (e.target.matches('.sbox input')) return this.searchKey(e);
      // строки и плитки — с клавиатуры: Enter или пробел нажимают, как кнопку
      if ((e.key === 'Enter' || e.key === ' ') && e.target.matches('[data-act]:not(button):not(input)')) { e.preventDefault(); e.target.click(); }
    });
  }
  get chat() { return getChat(this.st.chat); }
  get W() { return this.phone ? 390 : G.size === 'wide' ? 1280 : 1000; }
  get H() { return this.phone ? 772 : G.size === 'wide' ? 800 : 700; }
  get wide() { return !this.phone && this.W * 100 / G.zoom >= 1100; }
  // список чатов свёрнут кнопкой или сам, когда при крупном масштабе на него не хватает ширины
  get mini() { return !this.phone && (this.st.collapsed || this.W * 100 / G.zoom < 900); }

  // ---------- открыть чат ----------
  openChat(key, {silent = false, replace = null} = {}) {
    const go = () => {
      const s = this.st;
      // склейка встаёт на место прежнего пункта списка; «открыть отдельно» добавляет второй пункт
      if (replace && s.open.includes(replace)) s.open = s.open.map(k => k === replace ? key : k).filter((k, i, a) => a.indexOf(k) === i);
      else if (!s.open.includes(key)) s.open.unshift(key);
      s.chat = key; s.search = null; s.stats = false; s.infoTab = 0; s.profile = null; s.ptab = 0; s.cal = null; s.loading = null; s.viewer = null; s.error = null; s.hist = [];
      this.feedKey = ''; this.render(); this.toEnd();
    };
    if (silent) return go();
    const c = getChat(key);
    this.st.loading = {name: c.sources.length > 1 ? `${plural(c.sources.length, 'выгрузка', 'выгрузки', 'выгрузок')}: ${c.name}` : c.name};
    this.st.error = null; this.render();
    const t0 = performance.now();
    const step = () => {
      const p = Math.min(100, (performance.now() - t0) / 7);
      const bar = this.el.querySelector('.progress i'), lab = this.el.querySelector('[data-lp]');
      if (bar) bar.style.width = p + '%';
      if (lab) lab.textContent = `Читаю result.json… ${Math.round(p)} %`;
      p < 100 ? requestAnimationFrame(step) : setTimeout(go, 120);
    };
    requestAnimationFrame(step);
  }
  toEnd() { requestAnimationFrame(() => { const f = this.el.querySelector('.feed'); if (f) { f.scrollTop = f.scrollHeight; this.onScroll(true); } }); }
  toast(t) { this.st.toast = t; this.render(); clearTimeout(this._tt); this._tt = setTimeout(() => { this.st.toast = null; this.render(); }, 2800); }

  // ---------- поиск ----------
  runSearch() {
    const s = this.st.search, c = this.chat;
    const q = s.q.trim().toLowerCase().replace(/ё/g, 'е');
    const num = q.match(/^(?:№|#)\s*(\d+)$/);
    s.jump = num ? c.byId.get(+num[1]) || null : null;
    const has = !!((q && !num) || s.author || s.period || s.type);
    s.hits = !has ? [] : c.messages.filter(m => {
      if (m.kind === 'service') return false;
      if (s.author && m.person !== s.author) return false;
      if (s.period && (m.date < s.period.from || m.date > s.period.to)) return false;
      if (s.type) {
        const t = s.type;
        if (t === 'link' ? !m.ents.some(e => e.type === 'link' || e.type === 'text_link') : t === 'video' ? !['video', 'gif', 'round'].includes(m.kind) : m.kind !== t) return false;
      }
      if (!q || num) return true;
      const hay = (m.plain + ' ' + (m.fileName || '') + ' ' + (m.poll?.question || '') + ' ' + (m.poll?.answers.map(a => a.text).join(' ') || '')).toLowerCase().replace(/ё/g, 'е');
      return hay.includes(q);
    });
    s.cur = s.hits.length - 1;
    s.list = s.hits.length > 0 || !!s.jump;
  }
  showHit(i) {
    const s = this.st.search; if (!s?.hits.length) return;
    s.cur = Math.max(0, Math.min(s.hits.length - 1, i)); s.list = false;
    this.feedKey = ''; this.render(); this.jump(s.hits[s.cur].idx);
  }
  /* переход с запоминанием места — для кнопки «вернуться» (Alt+←) */
  jump(idx, flash = true) {
    const f = this.el.querySelector('.feed');
    if (f) { this.st.hist.push(f.scrollTop); if (this.st.hist.length > 20) this.st.hist.shift(); }
    this.scrollTo(idx, flash);
  }
  goBack() {
    const f = this.el.querySelector('.feed'), t = this.st.hist.pop();
    if (f && t != null) { f.scrollTop = t; this.onScroll(true); }
  }
  scrollTo(idx, flash = true) {
    requestAnimationFrame(() => {
      const f = this.el.querySelector('.feed'), r = f?.querySelector(`[data-idx="${idx}"]`);
      if (!r) return;
      f.scrollTop = r.offsetTop - f.clientHeight / 2 + r.offsetHeight / 2;
      if (flash) { const b = r.querySelector('.bub,.round,.sticker,.pill'); if (b) { b.classList.remove('hl'); void b.offsetWidth; b.classList.add('hl'); } }
      this.onScroll(true);
    });
  }

  // ---------- шкала активности: шаг по длине чата, перетаскивание листает историю ----------
  scale() {
    const c = this.chat, days = (c.last - c.first) / 864e5;
    const unit = days <= 120 ? 'day' : days <= 1100 ? 'week' : 'month';
    const start = new Date(c.first); start.setHours(0, 0, 0, 0);
    if (unit === 'week') start.setDate(start.getDate() - ((start.getDay() + 6) % 7));
    if (unit === 'month') start.setDate(1);
    const binOf = d => unit === 'day' ? Math.floor((d - start) / 864e5) : unit === 'week' ? Math.floor((d - start) / (7 * 864e5)) : (d.getFullYear() - start.getFullYear()) * 12 + d.getMonth() - start.getMonth();
    const n = binOf(c.last) + 1, bins = Array(n).fill(0);
    for (const m of c.messages) bins[binOf(m.date)]++;
    const startOf = i => unit === 'day' ? new Date(+start + i * 864e5) : unit === 'week' ? new Date(+start + i * 7 * 864e5) : new Date(start.getFullYear(), start.getMonth() + i, 1);
    return {unit, bins, binOf, startOf};
  }
  scrubStart(e) {
    const bar = e.target.closest('.weeks'); if (!bar || e.button !== 0) return;
    e.preventDefault();
    const c = this.chat, tipEl = document.createElement('div'); tipEl.className = 'tip scrub'; document.body.appendChild(tipEl);
    let last = -1;
    const f = this.el.querySelector('.feed'); if (f) this.st.hist.push(f.scrollTop);
    const move = ev => {
      const r = bar.getBoundingClientRect(), fr = Math.max(0, Math.min(1, (ev.clientX - r.left) / r.width));
      const d = new Date(+c.first + fr * (c.last - c.first));
      const m = c.messages.find(x => x.date >= d) || c.messages.at(-1);
      tipEl.textContent = fmt.dy.format(m.date).replace(' г.', ''); tipEl.style.left = ev.clientX + 12 + 'px'; tipEl.style.top = r.top - 34 + 'px';
      if (m.idx !== last) { last = m.idx; this.scrollTo(m.idx, false); }
    };
    move(e);
    const up = () => { document.removeEventListener('mousemove', move); document.removeEventListener('mouseup', up); tipEl.remove(); this.onScroll(true); };
    document.addEventListener('mousemove', move); document.addEventListener('mouseup', up);
  }

  // ---------- события ----------
  click(e) {
    const a = e.target.closest('[data-act]');
    if (!a) { if (this.st.ctx && !e.target.closest('.ctx')) { this.st.ctx = null; this.render(); } else if (this.st.sFilt && !e.target.closest('.sf')) { this.st.sFilt = false; this.render(); } return; }
    if (a.classList.contains('scrim') && e.target !== a) return;   // фон диалога закрывает только щелчок по самому фону
    const act = a.dataset.act, v = a.dataset.v, s = this.st, c = this.chat;
    if (a.tagName === 'A') e.preventDefault();
    if (s.ctx && !act.startsWith('ctx')) s.ctx = null;
    switch (act) {
      case 'chat': if (s.chat !== v || s.error) this.openChat(v, {silent: s.open.includes(v)}); return;
      case 'close-cur': s.ctx = null; s.open = s.open.filter(k => k !== s.chat); s.chat = null; s.ptab = 0; s.stats = false; s.search = null; this.feedKey = ''; break;
      case 'close-chat': e.stopPropagation(); s.open = s.open.filter(k => k !== v); if (s.chat === v) s.chat = s.open[0] || null; this.feedKey = ''; break;
      case 'recent': this.openChat(v); return;
      case 'menu': s.menu = !s.menu; break;
      case 'menu-close': s.menu = false; break;
      case 'settings': s.menu = false; s.settings = true; break;
      case 'help': s.menu = false; s.help = true; break;
      case 'dlg-close': s.settings = s.help = s.picker = s.other = false; s.ask = null; s.exp = null; break;
      case 'theme': s.menu = false; setTheme(G.theme === 'dark' ? 'light' : 'dark'); return;
      case 'collapse': s.collapsed = !s.collapsed; break;
      case 'info': if (this.phone) { s.ptab = 4; s.infoTab = 0; s.profile = null; break; } if (!this.wide) s.infoOver = !s.infoOver; else s.info = !s.info; s.infoTab = 0; s.profile = null; break;
      case 'info-open': if (this.phone) { s.ptab = 4; s.infoTab = 0; s.profile = null; break; } if (!this.wide) s.infoOver = true; else s.info = true; s.infoTab = 0; s.profile = null; break;
      case 'info-close': s.info = false; s.infoOver = false; break;
      case 'stats': s.stats = true; s.search = null; s.menu = false; s.sPerson = null; s.sCmp = false; if (this.phone) s.ptab = 3; break;
      case 'stats-close': s.stats = false; if (this.phone) s.ptab = 0; this.feedKey = ''; this.render(); this.toEnd(); return;
      case 'search': s.search = {q: '', author: null, period: null, type: null, hits: [], cur: 0, list: false}; s.stats = false; if (this.phone) s.ptab = 0;
        this.render(); this.el.querySelector('.sbox input')?.focus(); return;
      case 'search-close': s.search = null; this.feedKey = ''; break;
      case 's-prev': return this.showHit(s.search.cur - 1);
      case 's-next': return this.showHit(s.search.cur + 1);
      case 's-list': s.search.list = !s.search.list; break;
      case 'res': return this.showHit(+v);
      case 's-jump': { const m = s.search.jump; s.search.list = false; this.render(); return this.jump(m.idx); }
      case 'chip-type': s.search.type = s.search.type === v ? null : v; this.runSearch(); this.feedKey = ''; break;
      case 'chip-author': if (s.search.author) { s.search.author = null; this.runSearch(); this.feedKey = ''; break; }
        return this.openCtx(e, c.people.slice(0, 12).map(p => ({t: p.name, act: 'ctx-author', v: p.id, ava: p})));
      case 'chip-period': if (s.search.period) { s.search.period = null; this.runSearch(); this.feedKey = ''; break; }
        return this.openCtx(e, this.months().map(m => ({t: m.t, act: 'ctx-period', v: m.k})));
      case 'ctx-author': s.search.author = c.people.find(p => p.id === v); s.ctx = null; this.runSearch(); this.feedKey = ''; break;
      case 'ctx-period': s.search.period = this.months().find(x => x.k === v); s.ctx = null; this.runSearch(); this.feedKey = ''; break;
      case 'cal': { const d = this.topDate() || c.last; s.cal = {y: d.getFullYear(), m: d.getMonth(), sel: dayKey(d)}; break; }
      case 'cal-prev': s.cal.m--; if (s.cal.m < 0) { s.cal.m = 11; s.cal.y--; } break;
      case 'cal-next': s.cal.m++; if (s.cal.m > 11) { s.cal.m = 0; s.cal.y++; } break;
      case 'cal-day': s.cal = null; if (this.phone) s.ptab = 0; this.render(); this.jump(c.days.get(v), false); return this.flashDay(v);
      case 'cal-first': s.cal = null; this.render(); return this.jump(0);
      case 'cal-close': s.cal = null; break;
      case 'goto': if (this.phone) s.ptab = 0; s.viewer = null; if (s.stats) { s.stats = false; this.feedKey = ''; } if (s.search) s.search.list = false; this.render(); return this.jump(+v);
      case 'down': return this.toEnd();
      case 'ret': return this.goBack();
      case 'photo': { const list = c.media.photos.filter(m => m.src); s.viewer = {type: 'photo', list, i: Math.max(0, list.findIndex(m => m.idx === +v))}; break; }
      case 'video': s.viewer = {type: 'video', m: c.messages[+v]}; break;
      case 'v-prev': s.viewer.i = Math.max(0, s.viewer.i - 1); break;
      case 'v-next': s.viewer.i = Math.min(s.viewer.list.length - 1, s.viewer.i + 1); break;
      case 'v-close': s.viewer = null; break;
      case 'v-goto': { const m = s.viewer.m || s.viewer.list[s.viewer.i]; s.viewer = null; if (this.phone) s.ptab = 0; this.render(); return this.jump(m.idx); }
      case 'v-ext': return this.toast('Откроется в системной программе просмотра');
      case 'v-play': { const vid = this.el.querySelector('.viewer video'); if (vid) vid.paused ? vid.play() : vid.pause(); return; }
      case 'v-seek': { const vid = this.el.querySelector('.viewer video'), r = a.getBoundingClientRect(); if (vid?.duration) vid.currentTime = (e.clientX - r.left) / r.width * vid.duration; return; }
      case 'round': return this.playRound(a);
      case 'voice': return this.playVoice(+v);
      case 'seek': return this.seekVoice(+v, e, a);
      case 'speed': e.stopPropagation(); s.speed = s.speed === 1 ? 1.5 : s.speed === 1.5 ? 2 : 1; if (this.audio) this.audio.playbackRate = s.speed; this.el.querySelectorAll('.spd').forEach(x => x.textContent = this.spdText()); return;
      case 'file': { const m = c.messages[+v]; return this.toast(m.missing ? `Файла нет в выгрузке: ${m.missing}` : `«${m.fileName}» откроется в программе по умолчанию`); }
      case 'link': return this.toast('Ссылка откроется в браузере: ' + a.getAttribute('href'));
      case 'spoiler': a.classList.toggle('open'); return;
      case 'person': s.profile = v; s.infoTab = 10; if (this.phone) s.ptab = 4; else if (!this.wide) s.infoOver = true; else s.info = true; s.stats = false; break;
      case 'p-only': case 'ctx-only': s.ctx = null; s.search = {q: '', author: c.people.find(p => p.id === v), period: null, type: null, hits: [], cur: 0}; s.stats = false; if (this.phone) s.ptab = 0; this.runSearch(); this.feedKey = ''; break;
      case 'psort': s.psort = v; break;
      case 'demo': this.openChat('group'); return;
      case 'p-me': s.me = s.me?.id === v ? null : c.people.find(p => p.id === v); this.feedKey = ''; break;
      case 'p-stats': s.stats = true; s.sPerson = v; s.search = null; if (this.phone) s.ptab = 3; break;
      case 'ctx-mark': s.ctx = null; s.marks.has(+v) ? s.marks.delete(+v) : s.marks.add(+v); this.feedKey = ''; this.toast(s.marks.has(+v) ? 'Закладка добавлена — «Информация» → Закладки' : 'Закладка убрана'); return;
      case 'ctx-copy': s.ctx = null; this.toast('Скопировано'); return;
      case 'sec': s.infoTab = +v; s.profile = null; if (this.phone && s.ptab === 0) s.ptab = 4; break;
      case 'sec-back': s.infoTab = 0; s.profile = null; break;
      case 'src-toggle': s.srcOpen = !s.srcOpen; break;
      case 'src-remove': { e.stopPropagation(); const ids = idsOf(c.key).filter(x => x !== +v), name = c.sources.find(x => x.id === +v)?.name;
        const key = keyOf(ids); s.open = s.open.map(k => k === c.key ? key : k); s.chat = key; this.feedKey = ''; s.infoTab = 0;
        this.render(); this.toEnd(); return this.toast(`Выгрузка ${name} убрана из склейки`); }
      case 'ptab': s.ptab = +v; s.infoTab = 0; s.profile = null; if (+v === 3) { s.stats = true; s.sPerson = null; } else s.stats = false; if (+v === 0) { this.feedKey = ''; this.render(); this.toEnd(); return; } break;
      case 'phone-back': if (s.error) { s.error = null; } else if (s.search) { s.search = null; this.feedKey = ''; } else if (s.infoTab) { s.infoTab = 0; s.profile = null; } else if (s.ptab) { s.ptab = 0; s.stats = false; this.feedKey = ''; this.render(); this.toEnd(); return; } else s.chat = null; break;
      case 'more': return this.openCtx(e, [
        {t: 'Информация', act: 'info-open', icon: 'info'}, {t: 'Поиск', act: 'search', icon: 'search'}, {t: 'Перейти к дате', act: 'cal', icon: 'calendar'},
        {t: 'Статистика', act: 'stats', icon: 'chart'}, {t: 'Добавить выгрузку', act: 'add-export', icon: 'plus'}, {t: 'Сохранить сообщения…', act: 'export', icon: 'save'},
        {t: 'Сохранить сессию', act: 'save', icon: 'bookmark'}, {t: 'Закрыть чат', act: 'close-cur', icon: 'close'}, {t: G.theme === 'dark' ? 'Светлая тема' : 'Тёмная тема', act: 'theme', icon: G.theme === 'dark' ? 'sun' : 'moon'},
        {t: 'Настройки', act: 'settings', icon: 'sliders'}, {t: 'Справка', act: 'help', icon: 'help'}]);
      case 'folder': case 'zip': s.menu = false; s.picker = act; break;
      case 'pick': s.picker = false; return this.pick(v);
      case 'add-export': s.menu = false; s.picker = 'folder'; break;
      case 'merge-yes': { const base = s.ask.base, key = keyOf([...idsOf(base), s.ask.add]); s.ask = null; this.openChat(key, {replace: base}); return; }
      case 'merge-no': { const key = keyOf([s.ask.add]); s.ask = null; this.openChat(key); return this.toast('Открыто отдельно: в списке два чата с одним названием'); }
      case 'err-retry': s.error = null; s.picker = 'folder'; break;
      case 'demo': { s.menu = false; const f = s.open.find(family); this.openChat(f || 'group', {silent: !!f}); return; }
      case 'save': s.menu = false; return this.toast('Сессия сохранена: курсовой.teletome — место в ленте, поиск, «кто я», закладки');
      case 'session': s.menu = false; return this.toast('Открыть сессию: выбор файла .teletome');
      case 'export': s.menu = false; s.exp = {scope: s.search?.hits.length ? 'search' : 'all', fmt: 'csv'}; break;
      case 'exp-fmt': s.exp.fmt = v; break;
      case 'exp-save': { const n = this.expCount(); const ext = {csv: 'csv', md: 'md', json: 'json'}[s.exp.fmt]; s.exp = null; return this.toast(`Сохранено ${plural(n, 'сообщение', 'сообщения', 'сообщений')} → курсовой-проект.${ext}`); }
      case 'csv': return this.toast('Статистика сохранена в CSV');
      case 'png': return this.toast('Статистика сохранена картинкой PNG');
      case 'cmp': if (a.closest('.dis')) { this.toast('Выберите месяц или последние 30 дней, и сравним с периодом перед ним'); return; } s.sCmp = !s.sCmp; break;
      case 'sf-toggle': s.sFilt = !s.sFilt; break;
      case 'sf-period': s.sPeriod = v; if (v === 'all') s.sCmp = false; break;
      case 'sf-person': s.sPerson = v || null; break;
      case 'sf-reset': s.sPeriod = 'all'; s.sPerson = null; s.sCmp = false; break;
      case 'tog': G[v] = !G[v]; if (v === 'h24') applyClock(); G.apps.forEach(x => x.feedKey = ''); renderAll(); return;
      case 'setv': { const [k, val] = v.split(':');
        if (k === 'themePref') return setThemePref(val);
        if (k === 'zoom') return setZoom(+val);
        G[k] = isNaN(+val) ? val : +val;
        if (k === 'speed') G.apps.forEach(x => x.st.speed = G.speed);
        G.apps.forEach(x => x.feedKey = ''); renderAll(); return; }
      case 'savedir': return this.toast('Откроется выбор папки');
      case 'clear-recent': return this.toast('Недавние выгрузки и места в чатах забыты');
      case 'reset-prefs': Object.assign(G, PREFS); applyClock(); G.apps.forEach(x => { x.feedKey = ''; x.st.speed = G.speed; }); setThemePref(G.themePref); return;
      case 'clear-me': s.me = null; this.feedKey = ''; break;
      case 'other-ok': s.other = false; break;
    }
    this.render();
  }
  pick(v) {
    const s = this.st;
    if (ERRORS[v]) { s.error = v; s.stats = false; s.search = null; return this.render(); }
    if (v === 'channel') return this.openChat('channel');
    if (v === 'other') { if (family(s.chat)) { s.other = true; return this.render(); } return this.toast('Это личный чат «Староста» — в макете его данных нет'); }
    const id = +v;
    // та же группа уже открыта (текущим чатом или в списке) — предложить склеить с ней
    const base = family(s.chat) ? s.chat : s.open.find(family);
    if (base) {
      if (idsOf(base).includes(id)) { if (s.chat !== base) this.openChat(base, {silent: true}); return this.toast('Эта выгрузка уже в чате'); }
      s.ask = {base, add: id}; return this.render();
    }
    this.openChat(keyOf([id]));
  }
  expCount() {
    const s = this.st, c = this.chat;
    if (s.exp.scope === 'search') return s.search?.hits.length || 0;
    if (s.exp.scope === 'all') return c.real.length;
    const m = this.months().find(x => x.k === s.exp.scope); return c.real.filter(x => x.date >= m.from && x.date <= m.to).length;
  }
  context(e) {
    const r = e.target.closest('[data-idx]'); if (!r || !this.chat) return;
    e.preventDefault();
    const m = this.chat.messages[+r.dataset.idx]; if (m.kind === 'service') return;
    this.openCtx(e, [
      ...(m.reply ? [{t: 'Перейти к исходному сообщению', act: 'goto', v: m.reply.idx, icon: 'back'}] : []),
      {t: this.st.marks.has(m.idx) ? 'Убрать закладку' : 'В закладки', act: 'ctx-mark', v: m.idx, icon: 'bookmark'},
      ...(m.plain ? [{t: 'Копировать текст', act: 'ctx-copy', icon: 'copy'}] : []),
      ...(m.person && !this.chat.isChannel ? [{t: 'Только сообщения: ' + m.person.name.split(' ')[0], act: 'ctx-only', v: m.person.id, icon: 'filter'}] : []),
      {t: `Копировать №${m.id}`, act: 'ctx-copy', icon: 'hash'},
    ]);
  }
  openCtx(e, items) {
    const box = this.el.querySelector('.app').getBoundingClientRect();
    let x = e.clientX - box.left, y = e.clientY - box.top;
    x = Math.max(8, Math.min(x, box.width - 262)); y = Math.max(8, Math.min(y, box.height - (items.length * 38 + 16)));
    this.st.ctx = {x, y, items}; this.render();
  }
  input(e) {
    if (e.target.matches('.sbox input')) {
      this.st.search.q = e.target.value; this.runSearch(); this.feedKey = '';
      this.render();
      const inp = this.el.querySelector('.sbox input'); inp.focus(); inp.setSelectionRange(inp.value.length, inp.value.length);
    }
  }
  change(e) {
    const t = e.target;
    if (!t.dataset.set) return;
    if (t.dataset.set === 'period') { this.st.sPeriod = t.value; if (t.value === 'all') this.st.sCmp = false; }
    else if (t.dataset.set === 'person') this.st.sPerson = t.value || null;
    else if (t.dataset.set === 'theme') return setTheme(t.value);
    else if (t.dataset.set === 'text') { G.text = +t.value; return renderAll(); }
    else if (t.dataset.set === 'exp') this.st.exp.scope = t.value;
    this.render();
  }
  searchKey(e) {
    if (e.key === 'Enter') { e.preventDefault(); if (this.st.search.jump) return this.click({target: fake('s-jump'), preventDefault() { }}); this.showHit(this.st.search.cur + (e.shiftKey ? 1 : -1)); }
    if (e.key === 'Escape') { this.st.search = null; this.feedKey = ''; this.render(); }
  }
  key(e) {
    const s = this.st, ctrl = e.ctrlKey || e.metaKey, k = e.key.toLowerCase();
    if (e.key === 'Escape') {
      if (s.viewer) s.viewer = null; else if (s.ctx) s.ctx = null; else if (s.cal) s.cal = null; else if (s.menu) s.menu = false;
      else if (s.settings || s.help || s.picker || s.ask || s.exp || s.other) { s.settings = s.help = s.picker = s.other = false; s.ask = null; s.exp = null; }
      else if (s.search) { s.search = null; this.feedKey = ''; } else if (s.stats && s.sFilt) s.sFilt = false; else if (s.stats) { s.stats = false; this.feedKey = ''; } else return;
      e.preventDefault(); this.render(); return;
    }
    if (e.key === 'F1') { e.preventDefault(); s.help = true; this.render(); return; }
    if (ctrl && ['=', '+', '-', '_', '0'].includes(e.key)) { e.preventDefault(); return stepZoom(e.key === '0' ? 0 : e.key === '-' || e.key === '_' ? -1 : 1); }
    if (e.altKey && e.key === 'ArrowLeft') { e.preventDefault(); return this.goBack(); }
    if (s.viewer?.type === 'photo' && (e.key === 'ArrowLeft' || e.key === 'ArrowRight')) { s.viewer.i = Math.max(0, Math.min(s.viewer.list.length - 1, s.viewer.i + (e.key === 'ArrowLeft' ? -1 : 1))); this.render(); return; }
    if (!this.chat) return;
    const hot = {f: 'search', 'а': 'search', g: 'cal', 'п': 'cal', i: 'info', 'ш': 'info', s: 'save', 'ы': 'save'};
    if (ctrl && hot[k]) { e.preventDefault(); this.click({target: fake(hot[k]), preventDefault() { }}); }
  }

  // ---------- звук и кружки ----------
  spdText() { return this.st.speed === 1 ? '1×' : this.st.speed === 1.5 ? '1,5×' : '2×'; }
  playVoice(idx) {
    const m = this.chat.messages[idx];
    if (!m.src) return this.toast(`Голосового нет в выгрузке: ${m.missing}`);
    if (this.playing === idx && this.audio) { this.audio.paused ? this.audio.play() : this.audio.pause(); this.syncVoice(); return; }
    this.audio?.pause();
    this.audio = new Audio(m.src); this.audio.playbackRate = this.st.speed; this.playing = idx;
    this.audio.addEventListener('timeupdate', () => this.syncVoice());
    this.audio.addEventListener('ended', () => { this.playing = null; this.syncVoice(true); });
    this.audio.play().catch(() => this.toast('Браузер не играет этот формат — в приложении играет libvlc'));
    this.syncVoice();
  }
  seekVoice(idx, e, el) {
    if (this.playing !== idx || !this.audio?.duration) return this.playVoice(idx);
    const r = el.getBoundingClientRect(); this.audio.currentTime = (e.clientX - r.left) / r.width * this.audio.duration;
  }
  syncVoice(reset) {
    this.el.querySelectorAll('[data-voice]').forEach(v => {
      const idx = +v.dataset.voice, on = idx === this.playing && !reset;
      const p = on && this.audio?.duration ? this.audio.currentTime / this.audio.duration : 0;
      v.querySelector('.pbtn').innerHTML = on && !this.audio.paused ? fi('pause') : fi('play');
      const bars = v.querySelectorAll('.wave i'); bars.forEach((b, i) => b.classList.toggle('done', i / bars.length < p));
      const t = v.querySelector('.vt'); if (t) t.textContent = on ? `${dur(this.audio.currentTime)} / ${dur(this.audio.duration || 0)}` : t.dataset.d;
      v.querySelector('.spd')?.classList.toggle('show', on);
    });
  }
  playRound(el) {
    const vid = el.querySelector('video'); if (!vid) return;
    if (vid.paused) { vid.muted = false; vid.play(); el.querySelector('.play')?.remove(); } else vid.pause();
  }

  // ---------- положение в ленте ----------
  topDate() {
    const f = this.el.querySelector('.feed'); if (!f) return null;
    const top = f.scrollTop + 60;
    let best = null;
    for (const r of f.querySelectorAll('[data-idx]')) { if (r.offsetTop > top) break; best = r; }
    return best ? this.chat.messages[+best.dataset.idx].date : this.chat.first;
  }
  onScroll(quiet) {
    const f = this.el.querySelector('.feed'); if (!f || !this.chat) return;
    const d = this.topDate() || this.chat.last;
    const lab = this.el.querySelector('.act .al b'); if (lab) lab.textContent = monthTitle(d);
    if (!this._sc) this._sc = this.scale();
    const b = this._sc.binOf(d);
    this.el.querySelectorAll('.weeks .bars-row i').forEach((x, i) => x.classList.toggle('cur', i === b));
    this.el.querySelector('.down')?.classList.toggle('hide', f.scrollHeight - f.scrollTop - f.clientHeight < 80);
    this.el.querySelector('.retb')?.classList.toggle('hide', !this.st.hist.length);
    // плавающая дата: видна, пока листают, потом гаснет — как в Telegram
    const fd = this.el.querySelector('.fdate');
    if (fd && !quiet) {
      fd.textContent = d.getFullYear() === new Date().getFullYear() ? fmt.d.format(d) : fmt.dy.format(d).replace(' г.', '');
      fd.classList.add('show'); clearTimeout(this._fd); this._fd = setTimeout(() => fd.classList.remove('show'), 900);
    }
  }
  flashDay(k) {
    requestAnimationFrame(() => { const p = this.el.querySelector(`[data-day="${k}"] .pill`); if (p) { p.classList.remove('hl'); void p.offsetWidth; p.classList.add('hl'); } });
  }
  months() {
    const c = this.chat, out = [], d = new Date(c.last.getFullYear(), c.last.getMonth(), 1);
    while (d >= new Date(c.first.getFullYear(), c.first.getMonth(), 1) && out.length < 30) {
      const from = new Date(d), to = new Date(d.getFullYear(), d.getMonth() + 1, 0, 23, 59, 59);
      out.push({k: dayKey(from), t: monthTitle(from), from, to}); d.setMonth(d.getMonth() - 1);
    }
    return out;
  }

  // =================== отрисовка ===================
  render() {
    if (this._busy) return;   // повторный вход (change/blur от удаляемого поля) — перерисовка уже идёт
    this._busy = true;
    try { this.renderNow(); } finally { this._busy = false; }
  }
  renderNow() {
    const s = this.st, c = this.chat;
    const keep = this.feedNode, f0 = this.el.querySelector('.feed'), scroll = f0?.scrollTop, anchor = f0 && c ? this.feedAnchor(f0) : null;
    this.el.innerHTML = this.phone ? this.phoneHtml() : this.deskHtml();
    const ph = this.el.querySelector('[data-feed]');
    let restore = null;
    if (ph && c) {
      const key = [c.key, s.me?.id, s.search ? s.search.q + s.search.cur + s.search.author?.id + s.search.type + s.search.period?.k : '', s.marks.size, G.text, this.phone, this.mini].join('|');
      if (keep && key === this.feedKey) { ph.replaceWith(keep); if (scroll != null) keep.scrollTop = scroll; }
      else {
        const div = document.createElement('div'); div.className = 'feed scroll'; div.innerHTML = this.feedHtml(c); ph.replaceWith(div);
        this.feedNode = div; this.feedKey = key; this._sc = null; div.addEventListener('scroll', () => this.onScroll(), {passive: true});
        if (scroll != null && f0 && keep === f0) { if (anchor?.chat === c.key) restore = () => this.restoreAnchor(div, anchor); else div.scrollTop = scroll; }
      }
      restore?.(); this.onScroll(true); this.syncVoice(); restore?.();   // второй раз: после onScroll шапка и шкала могли сдвинуть ленту
    } else this.feedNode = null;
    this.balance();
  }
  // перед перестройкой ленты (масштаб, размер текста, формат времени) запоминаем сообщение у верхнего края
  // и его отступ в пикселях интерфейса, после перестройки ставим его на то же место. Прокрутка в пикселях не годится:
  // при другом масштабе или шрифте высота сообщений другая, и лента уезжала к другим сообщениям.
  feedAnchor(f) {
    const fr = f.getBoundingClientRect(), k = fr.height / f.clientHeight || 1;
    if (f.scrollHeight - f.scrollTop - f.clientHeight < 4) return {chat: this.st.chat, end: true};
    for (const el of f.querySelectorAll('[data-idx]')) { const r = el.getBoundingClientRect(); if (r.bottom > fr.top + 1) return {chat: this.st.chat, idx: el.dataset.idx, off: (r.top - fr.top) / k}; }
    return null;
  }
  restoreAnchor(f, a) {
    if (a.end) { f.scrollTop = f.scrollHeight; return; }
    const el = f.querySelector(`[data-idx="${a.idx}"]`); if (!el) return;
    const fr = f.getBoundingClientRect(), k = fr.height / f.clientHeight || 1;
    f.scrollTop += (el.getBoundingClientRect().top - fr.top) / k - a.off;
  }
  // половинные карточки статистики: раскладываем по двум колонкам так, чтобы колонки кончались вровень.
  // Высоты меряются по факту (сетка в две колонки, align-items:start), перебираются все разбиения
  // с сохранением порядка внутри колонки; из почти равных (±6 px) берётся то, где карточки ближе к исходному порядку.
  // Остаток в несколько пикселей делится поровну между карточками короткой колонки (flex-grow).
  balance() {
    if (this.phone) return;
    for (const m of this.el.querySelectorAll('.board:not(.mid) .mas:not(.bal)')) {
      const cards = [...m.children], n = cards.length;
      if (n < 2 || n > 18) continue;
      const g = 16, h = cards.map(x => x.offsetHeight), total = h.reduce((a, b) => a + b, 0) + g * (n - 2);
      const opts = [];
      for (let mask = 0; mask < 1 << n; mask += 2) {   // первая карточка всегда слева
        let hl = 0, hr = 0, nl = 0, nr = 0, pen = 0;
        for (let i = 0; i < n; i++) {
          const right = mask >> i & 1, top = right ? hr + (nr ? g : 0) : hl + (nl ? g : 0);
          pen += Math.abs((top + h[i] / 2) / total * 2 - (i + .5) / n);
          if (right) { hr = top + h[i]; nr++; } else { hl = top + h[i]; nl++; }
        }
        if (nr) opts.push({mask, diff: Math.abs(hl - hr), pen});
      }
      const min = Math.min(...opts.map(o => o.diff));
      const best = opts.filter(o => o.diff <= min + 6).reduce((a, b) => b.pen < a.pen ? b : a);
      const cols = [document.createElement('div'), document.createElement('div')];
      cols.forEach(x => x.className = 'mcol');
      cards.forEach((x, i) => cols[best.mask >> i & 1].appendChild(x));
      m.append(...cols); m.classList.add('bal');
    }
  }
  frameStyle() { const z = G.zoom / 100; return `width:${this.W / z}px;height:${this.H / z}px;zoom:${z};--fs:${G.text}px`; }

  deskHtml() {
    const s = this.st, c = this.chat;
    const center = s.error ? this.errorHtml() : c ? (s.stats ? this.statsHtml() : this.chatHtml()) : this.welcomeHtml();
    const showInfo = c && !s.error && !s.stats && this.wide && s.info;
    return `<div class="app ${this.wide ? '' : 'narrow'} ${G.wall ? '' : 'nowall'} ${G.spoil ? 'spoil' : ''}" style="${this.frameStyle()}">
      ${this.sideHtml()}
      <div class="col center">${center}</div>
      ${showInfo ? `<div class="col info">${this.infoHtml()}</div>` : ''}
      ${c && !s.error && !s.stats && !this.wide && s.infoOver ? `<div class="col info over">${this.infoHtml()}</div>` : ''}
      ${this.overlays()}
    </div>`;
  }

  sideHtml(full) {
    const s = this.st, mini = this.mini;
    const row = (k, on, recent) => {
      const c = getChat(k), last = c.real.at(-1);
      const prev = recent ? `${cap(c.kindTitle)} · ${c.sources[0].name}` : last ? (c.isChannel || !last.person ? '' : last.person.name.split(' ')[0] + ': ') + (last.plain || KIND_TITLE[last.kind]) : '';
      if (mini) return `<div class="chat-row mini ${on ? 'on' : ''}" ${T} data-act="${recent ? 'recent' : 'chat'}" data-v="${k}" title="${esc(c.name)}">${chatAva(c, 46)}${c.sources.length > 1 ? `<span class="badge-n">${c.sources.length}</span>` : ''}</div>`;
      return `<div class="chat-row ${on ? 'on' : ''}" ${T} data-act="${recent ? 'recent' : 'chat'}" data-v="${k}">
        ${chatAva(c, 46)}<div class="grow"><div class="cr-top"><div class="cr-name">${esc(c.name)}</div><div class="cr-date">${recent ? 'вчера' : fmt.ds.format(c.last).replace('.', '')}</div>
          ${recent || this.phone ? '' : `<button class="cr-x" data-act="close-chat" data-v="${k}" title="Закрыть чат (средняя кнопка мыши)">${ic('close', 's16')}</button>`}</div>
        <div class="cr-prev">${c.sources.length > 1 ? `<span class="cr-src">${plural(c.sources.length, 'выгрузка', 'выгрузки', 'выгрузок')}</span> · ` : ''}${esc(prev.replace(/\s+/g, ' '))}</div></div>
      </div>`;
    };
    const open = s.open.map(k => row(k, s.chat === k && !s.error)).join('');
    const recent = ['group', 'channel'].filter(k => !s.open.includes(k) && !(k === 'group' && s.open.some(family))).map(k => row(k, false, true)).join('');
    if (mini) return `<div class="col side mini">
      <div class="hdr" style="justify-content:center;padding:0"><button class="ib" data-act="menu" title="Меню">${ic('menu')}</button></div>
      <div class="scroll" style="flex:1;padding-top:6px">${open}${recent ? '<div class="msep"></div>' + recent : ''}</div>
      <div class="side-foot col1"><button class="ib" data-act="folder" title="Папка выгрузки">${ic('folder')}</button><button class="ib" data-act="zip" title="Архив .zip">${ic('zip')}</button>
        <button class="ib" data-act="collapse" title="Развернуть список">${ic('expand')}</button></div></div>`;
    return `<div class="col side" ${full ? 'style="width:100%;border:0;flex:1;min-height:0"' : ''}>
      <div class="hdr"><button class="ib" data-act="menu" title="Меню">${ic('menu')}</button>
        <div class="brand"><div class="logo">${BOOK}</div><div class="title">Teletome</div></div>
        ${this.phone ? '' : `<button class="ib" data-act="collapse" title="Свернуть список">${ic('collapse')}</button>`}</div>
      <div class="scroll" style="flex:1">
        ${open ? `<div class="sec-h">Открытые</div>${open}` : ''}
        ${this.phone ? `<div class="ph-hero"><div class="logo">${BOOK}</div><b>Откройте выгрузку чата</b><small>Папка или архив .zip из Telegram Desktop. Несколько выгрузок одного чата склеятся в одну ленту</small>
          <div class="ph-hero-b"><button class="btn" data-act="folder">${ic('folder', 's18')}Папка</button><button class="btn ghost" data-act="zip">${ic('zip', 's18')}Архив .zip</button></div></div>` : ''}
        ${recent ? `<div class="sec-h">Недавние</div>${recent}` : ''}
        ${this.phone ? `<div class="ph-how"><div class="ph-sh"><span>Как выгрузить чат</span></div>
          <ol><li><span><b>Telegram Desktop</b> на компьютере: откройте чат, ⋮, «Экспорт истории чата»</span></li><li><span>Формат <b>JSON</b>, отметьте фото, видео и файлы, которые нужны</span></li><li><span>Перенесите папку или архив на телефон и откройте здесь</span></li></ol>
          <button class="ph-all" data-act="demo">Посмотреть на примере${ic('right', 's16')}</button></div>` : `<div class="drop ${s.drop ? 'hot' : ''}">${ic('drop')}Перетащите сюда папку выгрузки или архив .zip.<br>Несколько выгрузок одного чата склеятся в одну ленту.</div>`}
      </div>
      ${this.phone ? '' : `<div class="side-foot"><button class="btn ghost wide" data-act="folder" title="Открыть папку выгрузки (Ctrl+O)">${ic('folder', 's18')}Папка</button>
        <button class="btn ghost wide" data-act="zip" title="Открыть архив выгрузки">${ic('zip', 's18')}Архив .zip</button></div>`}
    </div>`;
  }

  welcomeHtml() {
    return `<div class="welcome"><div>
      <div class="logo big">${BOOK}</div>
      <h2>Откройте выгрузку чата Telegram</h2>
      <div class="muted">Папку <b style="color:var(--Text)">ChatExport_…</b> с файлом result.json или архив .zip</div>
      <div class="wbtns"><button class="btn primary" data-act="folder">${ic('folder', 's18')}Открыть папку</button>
        <button class="btn ghost" data-act="zip">${ic('zip', 's18')}Архив .zip</button>
        <button class="btn ghost" data-act="demo">${ic('chat', 's18')}Демо-чат</button></div>
      ${this.howHtml()}
    </div></div>`;
  }
  howHtml() {
    return `<div class="steps"><b>Как выгрузить чат</b><br>1. Telegram Desktop → откройте чат → ⋮ → «Экспорт истории чата».<br>
      2. Отметьте фото, видео, голосовые, файлы; формат — <b>JSON</b> (или «HTML и JSON»). Предел размера файла — побольше.<br>3. Откройте получившуюся папку здесь.</div>`;
  }
  errorHtml() {
    const er = ERRORS[this.st.error];
    return `${this.phone ? `<div class="hdr"><button class="ib" data-act="phone-back">${ic('back')}</button><div class="title">Не открылось</div></div>` : ''}
      <div class="welcome"><div><div class="errico">${ic(er.icon)}</div><h2>${er.t}</h2><div class="muted" style="max-width:440px;margin:0 auto;line-height:20px">${er.d}</div>
      <div class="wbtns"><button class="btn primary" data-act="err-retry">${ic('folder', 's18')}Выбрать другую</button></div>${er.how ? this.howHtml() : ''}</div></div>`;
  }

  chatHtml() {
    const s = this.st, c = this.chat;
    const pin = c.messages.filter(m => m.kind === 'service' && m.pinId).map(m => c.byId.get(m.pinId)).filter(Boolean).at(-1);
    const hdr = s.search ? this.searchHdr() : `
      ${this.phone ? `<button class="ib" data-act="phone-back">${ic('back')}</button>` : ''}
      <div class="hdr-who" ${T} data-act="info-open" title="Информация о чате">${chatAva(c, 40)}<div class="grow"><div class="title">${esc(c.name)}</div><div class="sub">${this.subtitle()}</div></div></div>
      <button class="ib" data-act="search" title="Поиск (Ctrl+F)">${ic('search')}</button>
      <button class="ib" data-act="cal" title="Перейти к дате (Ctrl+G)">${ic('calendar')}</button>
      ${this.phone ? `<button class="ib" data-act="more" title="Ещё">${ic('more')}</button>` : `<button class="ib" data-act="stats" title="Статистика">${ic('chart')}</button>
      <button class="ib ${(this.wide ? s.info : s.infoOver) ? 'on' : ''}" data-act="info" title="Информация (Ctrl+I)">${ic('info')}</button>`}`;
    return `<div class="hdr">${hdr}</div>
      ${s.search ? this.chipsHtml() : ''}
      ${!s.search && pin ? `<div class="pinbar" ${T} data-act="goto" data-v="${pin.idx}">${ic('pinned', 's20')}<div class="grow"><div class="pt">Закреплённое сообщение</div><div class="pv">${esc((pin.plain || KIND_TITLE[pin.kind]).replace(/\s+/g, ' '))}</div></div></div>` : ''}
      ${s.me ? `<div class="chips mebar"><span class="muted">Вы — ${esc(s.me.name)}: ваши сообщения справа</span><button class="chip" data-act="clear-me">${ic('close')}Сбросить</button></div>` : ''}
      <div class="feedwrap"><div class="wall-dots"></div><div data-feed></div><div class="fdate"></div>
        <div class="fabs"><button class="retb ${s.hist.length ? '' : 'hide'}" data-act="ret" title="Вернуться (Alt+←)">${ic('ret')}</button>
        <button class="down hide" data-act="down" title="К последнему сообщению (End)">${ic('down')}</button></div>
        ${s.search?.list ? this.resultsHtml() : ''}
      </div>
      ${this.actHtml()}`;
  }
  subtitle() {
    const c = this.chat, parts = [c.kindTitle];
    if (!c.isChannel) parts.push(plural(c.people.length, 'участник', 'участника', 'участников'));
    parts.push(plural(c.real.length, c.isChannel ? 'пост' : 'сообщение', c.isChannel ? 'поста' : 'сообщения', c.isChannel ? 'постов' : 'сообщений'));
    if (c.sources.length > 1) parts.push(plural(c.sources.length, 'выгрузка', 'выгрузки', 'выгрузок'));
    return parts.join(' · ');
  }
  searchHdr() {
    const s = this.st.search;
    const cnt = !s.hits.length ? (s.jump ? 'найдено' : s.q || s.author || s.type || s.period ? 'ничего' : '') : `${s.hits.length - s.cur} из ${s.hits.length}`;
    return `${this.phone ? `<button class="ib" data-act="search-close">${ic('back')}</button>` : ''}
      <div class="search"><div class="sbox">${ic('search', 's20')}<input value="${esc(s.q)}" placeholder="${this.phone ? 'Поиск или №' : 'Поиск по чату или №сообщения'}"></div>
      <span class="count">${cnt}</span>
      ${this.phone ? '' : `<button class="ib" data-act="s-list" title="Список совпадений">${ic('menu')}</button>`}
      <button class="ib" data-act="s-prev" title="Раньше (Shift+Enter)">${ic('up')}</button>
      <button class="ib" data-act="s-next" title="Позже (Enter)">${ic('down')}</button>
      ${this.phone ? '' : `<button class="ib" data-act="export" title="Сохранить найденное в CSV, Markdown или JSON">${ic('save')}</button><button class="ib" data-act="search-close" title="Закрыть (Esc)">${ic('close')}</button>`}</div>`;
  }
  chipsHtml() {
    const s = this.st.search, c = this.chat;
    const t = (k, n) => `<button class="chip ${s.type === k ? 'on' : ''}" data-act="chip-type" data-v="${k}">${n}</button>`;
    return `<div class="chips">
      ${this.phone && s.hits.length ? `<button class="chip" data-act="export">${ic('save')}Сохранить</button>` : ''}
      ${c.isChannel ? '' : `<button class="chip ${s.author ? 'on' : ''}" data-act="chip-author">${ic('user')}${s.author ? esc(s.author.name) + ' ×' : 'Автор'}</button>`}
      <button class="chip ${s.period ? 'on' : ''}" data-act="chip-period">${ic('calendar')}${s.period ? s.period.t + ' ×' : 'Период'}</button>
      ${t('photo', 'Фото')}${t('video', 'Видео')}${t('file', 'Файлы')}${c.isChannel ? '' : t('voice', 'Голосовые')}${t('link', 'Ссылки')}${t('poll', 'Опросы')}
    </div>`;
  }
  resultsHtml() {
    const s = this.st.search, c = this.chat, q = s.q.trim();
    const rows = [];
    if (s.jump) { const m = s.jump; rows.push(`<div class="res jumpres" ${T} data-act="s-jump"><div class="lnk">${ic('hash', 's20')}</div><div class="grow" style="min-width:0"><div class="rn">Перейти к сообщению №${m.id}<span class="rd">${fmt.dsy.format(m.date).replace(' г.', '')}</span></div><div class="rt">${esc(m.person?.name || c.name)}: ${esc((m.plain || KIND_TITLE[m.kind]).replace(/\s+/g, ' '))}</div></div></div>`); }
    for (let i = s.hits.length - 1; i >= 0 && rows.length < 300; i--) {
      const m = s.hits[i];
      const t = (m.plain || m.fileName || m.poll?.question || KIND_TITLE[m.kind]).replace(/\s+/g, ' ');
      let snip = esc(t);
      if (q && !s.jump) {
        const at = t.toLowerCase().replace(/ё/g, 'е').indexOf(q.toLowerCase().replace(/ё/g, 'е'));
        if (at >= 0) { const st = at < 28 ? 0 : t.lastIndexOf(' ', at - 20) + 1; snip = (st ? '…' : '') + esc(t.slice(st, at)) + '<mark>' + esc(t.slice(at, at + q.length)) + '</mark>' + esc(t.slice(at + q.length)); }
      }
      rows.push(`<div class="res" ${T} data-act="res" data-v="${i}">${c.isChannel ? chatAva(c, 40) : ava(m.person, 40, c)}
        <div class="grow" style="min-width:0"><div class="rn"><span class="ell">${esc(c.isChannel ? c.name : m.person?.name || '')}</span><span class="rd">${fmt.dsy.format(m.date).replace(' г.', '')}</span></div><div class="rt">${snip}</div></div></div>`);
    }
    return `<div class="results"><div class="res-h">${s.hits.length ? `Найдено ${N(s.hits.length)} · свежие сверху` : 'Номер сообщения'}</div><div class="scroll" style="flex:1">${rows.join('')}</div></div>`;
  }
  actHtml() {
    const c = this.chat, sc = this._sc = this.scale(), max = Math.max(...sc.bins);
    const unitT = {day: 'по дням', week: 'по неделям', month: 'по месяцам'}[sc.unit];
    const gapBins = new Set();
    for (const g of c.gaps) for (let t = +g.from; t <= +g.to; t += 864e5) gapBins.add(sc.binOf(new Date(t)));
    const bars = sc.bins.map((n, i) => `<i style="height:${n ? Math.max(10, n / max * 100) : 4}%" class="${gapBins.has(i) && n === 0 ? 'gap' : n ? '' : 'zero'}" data-tip="${sc.unit === 'day' ? fmt.d.format(sc.startOf(i)) : sc.unit === 'week' ? 'неделя с ' + fmt.d.format(sc.startOf(i)) : monthTitle(sc.startOf(i))}: ${gapBins.has(i) && !n ? 'нет ни в одной выгрузке' : plural(n, 'сообщение', 'сообщения', 'сообщений')}"></i>`).join('');
    const short = d => fmt.dsy.format(d).replace(' г.', '').replace('.', '');
    return `<div class="act"><div class="al"><b>${monthTitle(c.last)}</b><span>шкала ${unitT}</span></div>
      <div class="weeks" title="Щёлкните или потяните, чтобы листать историю"><div class="bars-row">${bars}</div><div class="edge"><span>${short(c.first)}</span><span>${short(c.last)}</span></div></div>
      <button class="ib" data-act="cal" title="Перейти к дате">${ic('calendar')}</button></div>`;
  }

  // ---------- лента ----------
  feedHtml(c) {
    const s = this.st, out = [], ms = c.messages;
    const hits = s.search ? new Set(s.search.hits.map(m => m.idx)) : null, cur = s.search?.hits[s.search.cur]?.idx;
    const q = s.search?.q.trim();
    let day = null, gapI = 0, seamI = 0;
    for (let i = 0; i < ms.length; i++) {
      const m = ms[i], k = dayKey(m.date);
      if (k !== day) {
        if (day) out.push('</section>');
        day = k; out.push(`<section data-day="${k}"><div class="daysep"><span class="pill">${m.date.getFullYear() === new Date().getFullYear() ? fmt.d.format(m.date) : fmt.dy.format(m.date).replace(' г.', '')}</span></div>`);
      }
      while (gapI < c.gaps.length && c.gaps[gapI].to <= m.date) {
        const g = c.gaps[gapI++];
        out.push(`<div class="seam hole"><span class="pill">${ic('close', 's16')}Пропуск ${fmt.ds.format(g.from)} — ${fmt.ds.format(g.to)}: этих дней нет ни в одной выгрузке</span></div>`);
      }
      while (seamI < c.seams.length && c.seams[seamI].at <= m.date) out.push(`<div class="seam"><span class="pill">${ic('merge', 's16')}${esc(c.seams[seamI++].text)}</span></div>`);
      if (m.kind === 'service') { out.push(`<div class="svc" data-idx="${i}"><span class="pill">${esc(m.text)}</span></div>`); continue; }
      const prev = ms[i - 1], next = ms[i + 1];
      const same = (a, b) => a && b && a.kind !== 'service' && b.kind !== 'service' && a.person === b.person && sameDay(a.date, b.date) && Math.abs(b.date - a.date) < 10 * 60e3;
      out.push(this.msgHtml(m, !same(prev, m), !same(m, next), hits?.has(i) ? (i === cur ? 'cur' : 'hit') : null, q));
    }
    if (day) out.push('</section>');
    return `<div class="col-msgs" style="--fs:${G.text}px">${out.join('')}</div>`;
  }

  msgHtml(m, first, last, hit, q) {
    const c = this.chat, s = this.st, chan = c.isChannel, out = !chan && s.me && m.person === s.me;
    const showName = !chan && !out && first, showAva = !chan && !out && last;
    const bare = m.kind === 'sticker' || m.kind === 'round';
    const maxW = this.phone ? 260 : 330, chanW = this.phone ? 330 : 520;
    const meta = `<span class="meta">${s.marks.has(m.idx) ? ic('bookmark', 's16') : ''}${m.edited ? '<i class="ed">изменено</i>' : ''}${fmt.t.format(m.date)}</span>`;
    const name = showName ? `<div class="who n${m.person.color}" data-act="person" data-v="${m.person.id}">${esc(m.person.name)}</div>` : '';
    const fwd = m.fwd ? `<div class="fwd">Переслано от <b>${esc(m.fwd)}</b></div>` : '';
    const reply = m.replyId ? (m.reply ? `<div class="reply q${m.reply.person?.color ?? 5}" data-act="goto" data-v="${m.reply.idx}"><div class="rn">${esc(m.reply.person?.name || c.name)}</div><div class="rt">${esc((m.reply.plain || m.reply.fileName || KIND_TITLE[m.reply.kind]).replace(/\s+/g, ' ').trim())}</div></div>`
      : `<div class="reply"><div class="rn">Сообщение</div><div class="rt">№${m.replyId} нет в выгрузке</div></div>`) : '';
    const text = m.ents.length ? `<div class="txt">${this.ents(m.ents, hit ? q : null, hit === 'cur')}${meta}</div>` : '';
    const reacts = m.reactions?.length ? `<div class="reacts">${m.reactions.map(r => `<span class="react"><span class="e">${r.e}</span>${N(r.n)}</span>`).join('')}</div>` : '';
    const buttons = m.buttons?.length ? `<div class="buttons">${m.buttons.map(b => `<a href="${esc(b.url)}" data-act="link">${esc(b.text)}</a>`).join('')}</div>` : '';
    const tailMeta = text ? '' : meta + '<div class="clear"></div>';
    const missingPlate = (what, icon) => `<div class="filebox" data-act="file" data-v="${m.idx}"><div class="ficon miss">${ic(icon, 's20')}</div>
      <div class="grow" style="min-width:0"><div class="fname">${what} не выгружено</div><div class="fsize">${m.size ? size(m.size) + ' · ' : ''}${esc(m.missing)}</div></div></div>`;
    let body = '', cls = '';
    switch (m.kind) {
      case 'photo': case 'video': case 'gif': {
        if (m.missing) { body = name + fwd + reply + missingPlate(m.kind === 'photo' ? 'Фото' : 'Видео', m.kind === 'photo' ? 'image' : 'play') + text + tailMeta + reacts; break; }
        const w0 = m.w || 4, h0 = m.h || 3;
        let w = chan ? chanW : Math.min(maxW, Math.max(160, w0)), h = Math.round(w * h0 / w0);
        h = Math.max(90, Math.min(chan ? 560 : 420, h));
        if (!chan && h === 420) w = Math.max(160, Math.round(420 * w0 / h0));
        const media = `<div class="ph" style="width:${w}px;height:${h}px" data-act="${m.kind === 'photo' ? 'photo' : 'video'}" data-v="${m.idx}">
          <img src="${m.kind === 'photo' ? m.src : m.thumb}" loading="lazy" alt="">${m.kind !== 'photo' ? `<span class="play">${fi('play')}</span><span class="badge">${m.kind === 'gif' ? 'GIF' : dur(m.dur || 0)}</span>` : ''}
          ${!text ? `<span class="meta over">${fmt.t.format(m.date)}</span>` : ''}</div>`;
        cls = 'media'; if (!text && !name && !fwd && !reply) cls += ' media-only';
        body = name + fwd + reply + media + (text ? `<div class="cap">${text}</div>` : '') + reacts;
        break;
      }
      case 'voice': case 'audio': {
        if (m.missing) { body = name + fwd + reply + missingPlate(m.kind === 'voice' ? 'Голосовое' : 'Аудио', 'mic') + text + tailMeta + reacts; break; }
        const bars = Array.from({length: 36}, (_, i) => { const x = Math.sin(m.id * 12.9898 + i * 78.233) * 43758.5453; return 4 + Math.round((x - Math.floor(x)) * 20); });
        const d = dur(m.dur || 0);
        body = name + fwd + reply + `<div class="voice" data-voice="${m.idx}"><button class="pbtn" data-act="voice" data-v="${m.idx}">${fi('play')}</button>
          <div class="grow">${m.kind === 'voice' ? `<div class="wave" data-act="seek" data-v="${m.idx}">${bars.map(b => `<i style="height:${b}px"></i>`).join('')}</div>`
            : `<div class="fname">${esc(m.title ? (m.performer ? m.performer + ' — ' : '') + m.title : m.fileName)}</div>`}
          <div class="vmeta"><span class="vt" data-d="${d}">${d}</span>${m.size ? ' · ' + size(m.size) : ''}${m.kind === 'voice' ? `<button class="spd" data-act="speed" title="Скорость воспроизведения">${this.spdText()}</button>` : ''}</div></div></div>` + text + tailMeta + reacts;
        break;
      }
      case 'file': {
        const ext = ((m.fileName || '').split('.').pop() || 'file').slice(0, 4).toUpperCase();
        body = name + fwd + reply + (m.missing ? `<div class="filebox" data-act="file" data-v="${m.idx}"><div class="ficon miss">${ic('download', 's20')}</div>
          <div class="grow" style="min-width:0"><div class="fname">${esc(m.fileName || 'Файл')}</div><div class="fsize">${size(m.size)} · не выгружен: ${esc(m.missing)}</div></div></div>`
          : `<div class="filebox" data-act="file" data-v="${m.idx}"><div class="ficon">${esc(ext)}</div><div class="grow" style="min-width:0"><div class="fname">${esc(m.fileName || 'Файл')}</div><div class="fsize">${size(m.size)}</div></div></div>`) + text + tailMeta + reacts;
        break;
      }
      case 'poll': {
        const p = m.poll, tot = Math.max(1, p.total_voters), zero = p.answers.every(a => !a.voters);
        body = name + fwd + reply + `<div class="poll"><div class="q">${esc(p.question)}</div><div class="kind">${p.closed ? 'Опрос завершён' : 'Опрос'}</div>
          ${p.answers.map(a => `<div class="opt"><div class="ol"><b>${zero ? '' : Math.round(a.voters / tot * 100) + '%'}</b><span>${esc(a.text)}${a.chosen ? ' ✓' : ''}</span></div>${zero ? '' : `<div class="bar" style="width:calc((100% - 46px) * ${a.voters / tot})"></div>`}</div>`).join('')}
          <div class="total">${zero ? 'Результаты не сохранены: Telegram записывает голоса, только если автор выгрузки голосовал' : plural(p.total_voters, 'голос', 'голоса', 'голосов')}</div></div>` + meta + '<div class="clear"></div>' + reacts;
        break;
      }
      case 'geo': body = name + reply + `<div class="geo"><div class="pin">${ic('pin')}</div></div><div style="font-weight:600">${esc(m.geo.name || 'Место')}</div><div class="fsize">${esc(m.geo.address || m.geo.latitude + ', ' + m.geo.longitude)}</div>` + meta + '<div class="clear"></div>' + reacts; break;
      case 'contact': { const ct = m.contact, nm = [ct.first_name, ct.last_name].filter(Boolean).join(' ');
        body = name + `<div class="contact"><div class="ava s46 a3">${esc(initials(nm))}</div><div><div style="font-weight:600">${esc(nm)}</div><div class="fsize">${esc(ct.phone_number || '')}</div></div></div>` + meta + '<div class="clear"></div>'; break; }
      case 'sticker': body = `<div class="sticker">${m.src ? `<img src="${m.src}" alt="${esc(m.emoji || '')}">` : `<div class="ph miss" style="height:160px;margin:0">${esc(m.emoji || 'Стикер')}</div>`}<span class="meta over">${fmt.t.format(m.date)}</span></div>` + reacts; break;
      case 'round': body = `<div class="round" data-act="round">${m.src ? `<video src="${m.src}" poster="${m.thumb || ''}" playsinline loop preload="none"></video><span class="play">${fi('play')}</span>` : ''}<div class="ring"></div><span class="meta over rmeta">${dur(m.dur || 0)} · ${fmt.t.format(m.date)}</span></div>` + reacts; break;
      default: body = name + fwd + reply + (text || meta) + '<div class="clear"></div>' + reacts + buttons;
    }
    if (m.kind !== 'text' && buttons) body += buttons;
    const pos = `${first ? '' : 'cont-top'} ${last ? 'tail' : 'cont-bot'}`;
    const avcol = chan || out ? '' : `<div class="avcol">${showAva ? `<div data-act="person" data-v="${m.person.id}" style="cursor:pointer">${ava(m.person, 34, c)}</div>` : ''}</div>`;
    const inner = bare ? `<div class="bare">${name ? `<div class="who-bare n${m.person.color}" data-act="person" data-v="${m.person.id}">${esc(m.person.name)}</div>` : ''}${body}</div>`
      : `<div class="bub ${cls} ${pos} ${chan ? 'chan' : ''} ${name ? 'has-name' : ''}">${body}</div>`;
    return `<div class="row ${first ? 'gs' : ''} ${out ? 'out' : ''} ${chan ? 'chanrow' : ''}" data-idx="${m.idx}">${avcol}${inner}</div>`;
  }

  ents(ents, q, cur) {
    const hl = t => {
      if (!q) return esc(t);
      const low = t.toLowerCase().replace(/ё/g, 'е'), ql = q.toLowerCase().replace(/ё/g, 'е');
      let out = '', i = 0, j;
      while ((j = low.indexOf(ql, i)) >= 0) { out += esc(t.slice(i, j)) + `<mark class="${cur ? 'cur' : ''}">${esc(t.slice(j, j + q.length))}</mark>`; i = j + q.length; }
      return out + esc(t.slice(i));
    };
    return ents.map((e, i) => {
      const txt = i > 0 && ['pre', 'blockquote'].includes(ents[i - 1].type) && e.text.startsWith('\n') ? e.text.slice(1) : e.text;
      const t = hl(txt);
      switch (e.type) {
        case 'bold': return `<b>${t}</b>`;
        case 'italic': return `<i>${t}</i>`;
        case 'underline': return `<u>${t}</u>`;
        case 'strikethrough': return `<s>${t}</s>`;
        case 'code': return `<code>${t}</code>`;
        case 'pre': return `<pre>${e.language ? `<span class="lang">${esc(e.language)}</span>` : ''}${t}</pre>`;
        case 'text_link': return `<a href="${esc(e.href)}" data-act="link">${t}</a>`;
        case 'link': return `<a href="${esc(e.text)}" data-act="link">${t}</a>`;
        case 'mention': case 'hashtag': case 'bot_command': case 'cashtag': case 'mention_name': return `<a href="#" data-act="link">${t}</a>`;
        case 'email': return `<a href="mailto:${esc(e.text)}" data-act="link">${t}</a>`;
        case 'phone': return `<a href="tel:${esc(e.text)}" data-act="link">${t}</a>`;
        case 'spoiler': return `<span class="spoiler" data-act="spoiler" title="Скрытый текст — щёлкните">${t}</span>`;
        case 'blockquote': return `<blockquote>${t}</blockquote>`;
        default: return t;
      }
    }).join('');
  }

  // ---------- «Информация» ----------
  infoHtml(mode = 'all') {
    const s = this.st, c = this.chat, tab = s.infoTab;
    const prof = tab === 10 ? c.people.find(p => p.id === s.profile) : null;
    const TT = ['Информация', 'Фотографии', 'Видео', 'Файлы', 'Голосовые сообщения', 'Аудио', 'Ссылки', 'Опросы', 'Закладки', 'Не выгружено', prof?.name || 'Участник'];
    const back = tab ? 'sec-back' : this.phone && mode === 'all' ? 'phone-back' : null;
    const hdr = `<div class="hdr ihdr">
      ${back ? `<button class="ib" data-act="${back}" title="Назад">${ic('back')}</button>` : ''}
      <div class="title grow" style="padding-left:${back ? 4 : 10}px;min-width:0">${tab ? esc(TT[tab]) : mode === 'media' ? 'Медиа' : mode === 'people' ? 'Участники' : 'Информация'}${!tab && (mode === 'media' || mode === 'people') ? `<div class="hsub">${esc(c.name)}</div>` : ''}</div>
      ${this.phone ? '' : `<button class="ib" data-act="info-close" title="Скрыть">${ic('close')}</button>`}</div>`;
    if (tab === 10 && prof) return hdr + `<div class="scroll" style="flex:1">${this.profileHtml(prof)}</div>`;
    if (tab) return hdr + `<div class="scroll" style="flex:1">${this.sectionHtml(tab)}</div>`;
    const md = c.media;
    const rows = [[1, 'image', md.photos.length, 'фотография', 'фотографии', 'фотографий'], [2, 'play', md.videos.length, 'видео', 'видео', 'видео'],
      [3, 'file', md.files.length, 'файл', 'файла', 'файлов'], [4, 'mic', md.voice.length, 'голосовое', 'голосовых', 'голосовых'],
      [5, 'music', md.audio.length, 'аудиофайл', 'аудиофайла', 'аудиофайлов'], [6, 'link', md.links.length, 'ссылка', 'ссылки', 'ссылок'],
      [7, 'poll', md.polls.length, 'опрос', 'опроса', 'опросов'], [8, 'bookmark', s.marks.size, 'закладка', 'закладки', 'закладок']]
      .filter(r => r[2] > 0).map(r => `<div class="irow" ${T} data-act="sec" data-v="${r[0]}">${ic(r[1])}<div class="v">${plural(r[2], r[3], r[4], r[5])}</div></div>`).join('')
      + (c.missing ? `<div class="irow" ${T} data-act="sec" data-v="9">${ic('download')}<div class="v">${plural(c.missing, 'файл', 'файла', 'файлов')} не выгружено</div></div>` : '');
    const form = (n, a, b, c2) => { const m = n % 10, h = n % 100; return m === 1 && h !== 11 ? a : m >= 2 && m <= 4 && (h < 12 || h > 14) ? b : c2; };
    const tiles = [[1, 'image', md.photos.length, 'фото', 'фото', 'фото'], [2, 'play', md.videos.length, 'видео', 'видео', 'видео'],
      [3, 'file', md.files.length, 'файл', 'файла', 'файлов'], [4, 'mic', md.voice.length, 'голосовое', 'голосовых', 'голосовых'],
      [5, 'music', md.audio.length, 'аудио', 'аудио', 'аудио'], [6, 'link', md.links.length, 'ссылка', 'ссылки', 'ссылок'],
      [7, 'poll', md.polls.length, 'опрос', 'опроса', 'опросов'], [8, 'bookmark', s.marks.size, 'закладка', 'закладки', 'закладок']]
      .filter(r => r[2] > 0).map(r => `<button class="mtile" data-act="sec" data-v="${r[0]}" title="Открыть: ${plural(r[2], r[3], r[4], r[5])}"><span class="mt-n">${ic(r[1])}<b>${N(r[2])}</b></span><span class="mt-l">${form(r[2], r[3], r[4], r[5])}</span></button>`);
    // ряды не длиннее трёх плиток, плитки поделены поровну (7 → 3 + 2 + 2), чтобы в последнем ряду не было пустоты
    const nT = tiles.length, nR = Math.ceil(nT / 3);
    let ti = 0;
    const tilesHtml = Array.from({length: nR}, (_, r) => { const k = Math.floor(nT / nR) + (r < nT % nR ? 1 : 0); return `<div class="mt-row">${tiles.slice(ti, ti += k).join('')}</div>`; }).join('');
    const head = `<div class="inf-head">${chatAva(c, 72)}<div class="t">${esc(c.name)}</div><div class="muted" style="font-size:14px">${cap(c.kindTitle)}</div>
        ${c.missing ? `<button class="linkish" data-act="sec" data-v="9">${plural(c.missing, 'файл', 'файла', 'файлов')} не выгружено — почему?</button>` : '<div class="muted" style="font-size:13px;margin-top:2px">все файлы на месте</div>'}</div>
      <div class="irow static">${ic('calendar')}<div><div class="v">${c.first.getFullYear() !== c.last.getFullYear() ? fmt.dsy.format(c.first).replace(' г.', '') + ' — ' + fmt.dsy.format(c.last).replace(' г.', '') : fmt.d.format(c.first) + ' — ' + fmt.dy.format(c.last).replace(' г.', '')}</div><div class="v2">${plural(c.days.size, 'день', 'дня', 'дней')} с сообщениями</div></div></div>
      <div class="irow" ${T} data-act="stats">${ic('chart')}<div class="v acc">Статистика ${c.isChannel ? 'канала' : 'чата'}</div></div>`;
    const people = c.isChannel ? '' : `<div class="ihd"><span class="h">${plural(c.people.length, 'участник', 'участника', 'участников')}</span></div>
      ${c.people.map(p => `<div class="prow" ${T} data-act="person" data-v="${p.id}">${ava(p, 40)}<div class="grow" style="min-width:0"><div class="pn">${esc(p.name)}${s.me === p ? '<span class="mine-tag">это вы</span>' : ''}</div>
        <div class="muted" style="font-size:13px">${fmt.ds.format(p.first)} — ${fmt.ds.format(p.last)}</div></div><div class="pc"><b>${N(p.count)}</b> сообщ.</div></div>`).join('')}<div style="height:10px"></div>`;
    if (mode === 'media') {
      const sec = (t, n, tabN, body) => `<div class="ph-sec"><div class="ph-sh"><span>${t}</span><button class="ph-all" data-act="sec" data-v="${tabN}">Все ${N(n)}${ic('right', 's16')}</button></div>${body}</div>`;
      const last = (list, n) => list.slice(-n).reverse();
      const out = [`<div class="mtiles ph-tiles">${tilesHtml}</div>`];
      if (md.photos.length) out.push(sec('Последние фото', md.photos.length, 1, `<div class="mgrid ph-grid">${last(md.photos, 6).map(this.mItem(1)).join('')}</div>`));
      if (md.videos.length) out.push(sec('Видео', md.videos.length, 2, `<div class="mgrid ph-grid">${last(md.videos, 3).map(this.mItem(2)).join('')}</div>`));
      if (md.links.length) out.push(sec('Ссылки', md.links.length, 6, `<div class="ph-card">${last(md.links, 3).map(this.mItem(6)).join('')}</div>`));
      if (md.files.length) out.push(sec('Файлы', md.files.length, 3, `<div class="ph-card">${last(md.files, 3).map(this.mItem(3)).join('')}</div>`));
      if (md.voice.length) out.push(sec('Голосовые', md.voice.length, 4, `<div class="ph-card">${last(md.voice, 2).map(this.mItem(4)).join('')}</div>`));
      if (c.missing) out.push(`<button class="ph-warn" data-act="sec" data-v="9">${ic('warn', 's20')}<span class="grow">${plural(c.missing, 'файл', 'файла', 'файлов')} не выгружено<small>что это значит и как дополнить выгрузку</small></span>${ic('right', 's16')}</button>`);
      return hdr + `<div class="scroll ph-scroll" style="flex:1">${out.join('')}<div style="height:14px"></div></div>`;
    }
    if (mode === 'people') {
      const total = c.people.reduce((a, p) => a + p.count, 0), max = Math.max(...c.people.map(p => p.count));
      const order = s.psort === 'name' ? [...c.people].sort((a, b) => a.name.localeCompare(b.name, 'ru')) : s.psort === 'recent' ? [...c.people].sort((a, b) => b.last - a.last) : [...c.people].sort((a, b) => b.count - a.count);
      const me = s.me ? `<div class="ph-me on">${ava(s.me, 40)}<div class="grow"><b>Вы — ${esc(s.me.name)}</b><small>ваши сообщения в ленте справа</small></div><button class="btn ghost sm" data-act="p-me" data-v="${s.me.id}">Сбросить</button></div>`
        : `<div class="ph-me"><b>Кто вы в этом чате?</b><small>Отметьте себя: ваши сообщения встанут справа, как в Telegram</small><div class="ph-me-list">${c.people.map(p => `<button data-act="p-me" data-v="${p.id}">${ava(p, 44)}<span>${esc(p.name.split(' ')[0])}</span></button>`).join('')}</div></div>`;
      const sortChip = (k, t) => `<button class="chip ${(s.psort || 'count') === k ? 'on' : ''}" data-act="psort" data-v="${k}">${t}</button>`;
      const list = order.map(p => `<div class="prow ph-prow" ${T} data-act="person" data-v="${p.id}">${ava(p, 44)}<div class="grow" style="min-width:0">
          <div class="ph-pt"><span class="pn">${esc(p.name)}${s.me === p ? '<span class="mine-tag">это вы</span>' : ''}</span><span class="pc"><b>${N(p.count)}</b> · ${Math.round(p.count / total * 100)} %</span></div>
          <span class="mb"><i style="width:${(p.count / max * 100).toFixed(1)}%"></i></span>
          <div class="muted" style="font-size:12.5px">${fmt.ds.format(p.first)} — ${fmt.ds.format(p.last)}</div></div></div>`).join('');
      return hdr + `<div class="scroll ph-scroll" style="flex:1">${me}<div class="ph-sort">${sortChip('count', 'Больше пишут')}${sortChip('recent', 'Недавно писали')}${sortChip('name', 'По имени')}</div><div class="ph-card">${list}</div><div style="height:14px"></div></div>`;
    }
    return hdr + `<div class="scroll" style="flex:1"><div class="band">${head}</div>${this.exportsHtml()}<div class="band mtiles">${tilesHtml || '<div class="irow static muted">Медиа в чате нет</div>'}</div>${people}</div>`;
  }
  /* Выгрузки: одна — строкой; несколько — свёрнуто (итог и общая полоса), по щелчку — каждая отдельно с «убрать» */
  exportsHtml() {
    const s = this.st, c = this.chat, many = c.sources.length > 1;
    const pos = d => (d - c.first) / Math.max(1, c.last - c.first) * 100;
    const add = `<button class="btn flat sm" data-act="add-export" title="Ещё одна выгрузка этого же чата — склеится в одну ленту">${ic('plus', 's16')}Добавить</button>`;
    if (!many) {
      const x = c.sources[0];
      return `<div class="band"><div class="ihd"><span class="h">Выгрузка</span>${add}</div><div class="src"><div class="sn"><b>${esc(x.name)}</b></div>
        <div class="muted sm">${fmt.ds.format(x.from)} — ${fmt.dsy.format(x.to).replace(' г.', '')} · ${plural(x.count, 'сообщение', 'сообщения', 'сообщений')}</div></div></div>`;
    }
    const mg = c.merge;
    const together = `<div class="cov big"><i style="left:0;width:100%"></i>${c.gaps.map(g => `<i class="hole" style="left:${pos(g.from)}%;width:${Math.max(1.2, pos(g.to) - pos(g.from))}%"></i>`).join('')}</div>`;
    const summary = [`${N(c.real.length)} в ленте`, mg.dup ? `повторов убрано ${N(mg.dup)}` : null, c.gaps.length ? plural(c.gaps.length, 'пропуск', 'пропуска', 'пропусков') : 'без пропусков'].filter(Boolean).join(' · ');
    const head = `<div class="ihd src-h" ${T} data-act="src-toggle"><span class="h">Выгрузки · ${c.sources.length}</span><span class="chev ${s.srcOpen ? 'open' : ''}">${ic('down', 's20')}</span><span class="grow"></span>${add}</div>`;
    if (!s.srcOpen) return `<div class="band">${head}<div class="src" data-act="src-toggle" style="cursor:pointer">${together}<div class="muted sm" style="margin-top:6px">${summary} · <span class="acc">подробнее</span></div></div></div>`;
    const list = c.sources.map((x, i) => `<div class="src"><div class="sn"><b>${i + 1}. ${esc(x.name)}</b><button class="rm" data-act="src-remove" data-v="${x.id}" title="Убрать из склейки">${ic('close', 's16')}</button></div>
      <div class="muted sm">${fmt.ds.format(x.from)} — ${fmt.dsy.format(x.to).replace(' г.', '')} · ${plural(x.count, 'сообщение', 'сообщения', 'сообщений')}${x.noMedia ? ' · без медиа' : ''}</div>
      <div class="cov"><i style="left:${pos(x.from)}%;width:${Math.max(1, pos(x.to) - pos(x.from))}%"></i></div></div>`).join('');
    const facts = [`${plural(c.messages.length, 'сообщение', 'сообщения', 'сообщений')} — ${N(mg.total)} во всех файлах, повторов убрано ${N(mg.dup)}`,
      ...mg.overlaps.map(o => `${o.full ? 'выгрузка ' + o.b + ' целиком внутри ' + o.a : 'перекрытие ' + o.a + ' и ' + o.b}: ${fmt.ds.format(o.from)} — ${fmt.ds.format(o.to)}`),
      ...(mg.edited ? [`у ${mg.edited} правленых сообщений взята поздняя версия`] : []),
      ...c.gaps.map(g => `<span class="holetxt">пропуск ${fmt.ds.format(g.from)} — ${fmt.ds.format(g.to)}: этих дней нет ни в одной выгрузке</span>`),
      ...(mg.filled ? [`${plural(mg.filled, 'файл дополнен', 'файла дополнено', 'файлов дополнено')} из другой выгрузки`] : [])];
    return `<div class="band">${head}${list}<div class="src"><div class="sn"><b style="font-weight:600">Вместе</b><span class="muted sm">пропуск — штриховкой</span></div>${together}</div><div class="facts">${facts.join('<br>')}</div></div>`;
  }
  profileHtml(p) {
    const s = this.st, c = this.chat, S = computeStats(c, {person: p});
    const rank = c.people.indexOf(p) + 1, share = Math.round(p.count / c.real.length * 100);
    let hp = [0, 0]; S.heat.forEach((r, d) => r.forEach((v, h) => { if (v > S.heat[hp[0]][hp[1]]) hp = [d, h]; }));
    const DOWL = ['по понедельникам', 'по вторникам', 'по средам', 'по четвергам', 'по пятницам', 'по субботам', 'по воскресеньям'];
    const wk = S.weeks.map(w => w.n), max = Math.max(1, ...wk);
    return `<div class="band"><div class="inf-head">${ava(p, 72)}<div class="t">${esc(p.name)}${s.me === p ? '<span class="mine-tag">это вы</span>' : ''}</div>
        <div class="muted" style="font-size:13.5px">${rank}-й по числу сообщений · ${share} % чата</div></div>
      <div class="pbtns"><button class="btn ghost" data-act="p-only" data-v="${p.id}">${ic('filter', 's18')}Только его</button><button class="btn ghost" data-act="p-me" data-v="${p.id}">${ic('user', 's18')}${s.me === p ? 'Это не я' : 'Это я'}</button><button class="btn ghost" data-act="p-stats" data-v="${p.id}">${ic('chart', 's18')}Статистика</button></div></div>
      <div class="band"><div class="irow static">${ic('chat')}<div><div class="v">${plural(S.total, 'сообщение', 'сообщения', 'сообщений')}</div><div class="v2">в среднем ${S.avgLen} знаков</div></div></div>
      <div class="irow static">${ic('calendar')}<div><div class="v">${fmt.ds.format(p.first)} — ${fmt.dsy.format(p.last).replace(' г.', '')}</div><div class="v2">${plural(S.activeDays, 'день', 'дня', 'дней')} с сообщениями</div></div></div>
      <div class="irow static">${ic('history')}<div><div class="v">Чаще всего ${DOWL[hp[0]]} в ${hp[1]}:00</div><div class="v2">${S.medianReply != null ? 'отвечает в среднем за ' + span(S.medianReply) : 'на чужие сообщения почти не отвечает'}</div></div></div>
      <div class="src"><div class="muted sm" style="margin-bottom:6px">По неделям</div><div class="spark">${wk.map(v => `<i style="height:${Math.max(2, v / max * 100)}%"></i>`).join('')}</div></div></div>
      <div class="ihd"><span class="h">Частые слова</span></div><div class="wordchips">${S.words.slice(0, 12).map(([w]) => `<span>${esc(w)}</span>`).join('')}</div>
      <div class="ihd"><span class="h">Чаще отвечает</span></div>${S.pairs.slice(0, 3).map(x => `<div class="prow" ${T} data-act="person" data-v="${x.to.id}">${ava(x.to, 34)}<div class="grow pn">${esc(x.to.name)}</div><div class="pc">${plural(x.n, 'ответ', 'ответа', 'ответов')}</div></div>`).join('') || '<div class="facts">ответов нет</div>'}<div style="height:12px"></div>`;
  }
  mItem(tab) {
    const c = this.chat, when = m => fmt.dy.format(m.date).replace(' г.', '') + ', ' + fmt.t.format(m.date);
    switch (tab) {
      case 1: return m => m.src ? `<div class="tile" ${T} data-act="photo" data-v="${m.idx}"><img src="${m.thumb}" loading="lazy"></div>` : `<div class="tile miss" ${T} title="Не выгружено: ${esc(m.missing)}" data-act="goto" data-v="${m.idx}">${ic('image')}</div>`;
      case 2: return m => `<div class="tile" ${T} data-act="${m.src ? 'video' : 'goto'}" data-v="${m.idx}">${m.thumb ? `<img src="${m.thumb}" loading="lazy">` : ic('play')}<span class="badge">${m.kind === 'gif' ? 'GIF' : m.kind === 'round' ? '◯ ' + dur(m.dur || 0) : dur(m.dur || 0)}</span></div>`;
      case 3: return m => { const ext = ((m.fileName || '').split('.').pop() || '').slice(0, 4).toUpperCase();
        return `<div class="mrow" ${T} data-act="goto" data-v="${m.idx}"><div class="ficon ${m.missing ? 'miss' : ''}">${m.missing ? ic('download', 's20') : esc(ext)}</div><div class="grow" style="min-width:0"><div class="mt">${esc(m.fileName || 'Файл')}</div><div class="ms">${size(m.size)}${m.missing ? ' · не выгружен' : ''} · ${when(m)}</div></div></div>`; };
      case 4: case 5: return m => `<div class="mrow" ${T} data-act="goto" data-v="${m.idx}"><div class="pbtn">${fi('play')}</div><div class="grow" style="min-width:0"><div class="mt">${esc(tab === 4 ? m.person?.name || c.name : (m.title || m.fileName))}</div><div class="ms">${dur(m.dur || 0)} · ${when(m)}</div></div></div>`;
      case 6: return l => { let host = l.url; try { host = new URL(l.url).hostname.replace(/^www\./, ''); } catch { }
        return `<div class="mrow" ${T} data-act="goto" data-v="${l.m.idx}"><div class="lnk">${esc(host[0].toUpperCase())}</div><div class="grow" style="min-width:0"><div class="mt">${esc(l.text === l.url ? host : l.text)}</div><div class="url">${esc(l.url)}</div></div></div>`; };
      case 7: return m => `<div class="mrow" ${T} data-act="goto" data-v="${m.idx}"><div class="lnk">${ic('poll', 's20')}</div><div class="grow" style="min-width:0"><div class="mt">${esc(m.poll.question)}</div><div class="ms">${plural(m.poll.total_voters, 'голос', 'голоса', 'голосов')} · ${when(m)}</div></div></div>`;
    }
  }
  sectionHtml(tab) {
    const c = this.chat, md = c.media;
    const byMonth = (list, fn, grid) => {
      const groups = new Map();
      for (const it of [...list].reverse()) { const d = (it.m || it).date, k = monthTitle(d); if (!groups.has(k)) groups.set(k, []); groups.get(k).push(it); }
      return [...groups.entries()].map(([k, items]) => `<div class="res-h" style="padding:12px 16px 6px">${k}</div>${grid ? `<div class="mgrid">${items.map(fn).join('')}</div>` : items.map(fn).join('')}`).join('') || '<div class="empty">Пусто</div>';
    };
    const when = m => fmt.dy.format(m.date).replace(' г.', '') + ', ' + fmt.t.format(m.date);
    const it = this.mItem(tab);
    switch (tab) {
      case 1: return byMonth(md.photos, it, true);
      case 2: return byMonth(md.videos, it, true);
      case 3: return byMonth(md.files, it);
      case 4: case 5: return byMonth(tab === 4 ? md.voice : md.audio, it);
      case 6: return byMonth(md.links, it);
      case 7: return byMonth(md.polls, it);
      case 8: { const list = [...this.st.marks].sort((a, b) => b - a).map(i => c.messages[i]);
        return list.length ? list.map(m => `<div class="mrow" ${T} data-act="goto" data-v="${m.idx}">${ava(m.person, 40, c)}<div class="grow" style="min-width:0"><div class="mt">${esc(m.plain || KIND_TITLE[m.kind])}</div><div class="ms">${esc(m.person?.name || '')} · ${when(m)}</div></div></div>`).join('')
          : '<div class="empty">Закладок нет.<br>Правая кнопка на сообщении → «В закладки» (Ctrl+D)</div>'; }
      case 9: { const list = c.messages.filter(m => m.missing);
        const big = list.filter(m => /предела/.test(m.missing)).length;
        return `<div class="hint">${ic('info', 's20')}<div>Telegram не сохранил эти файлы при экспорте${big ? `: ${plural(big, 'файл', 'файла', 'файлов')} больше предела размера` : ''}. Сообщения остались, файлов нет.
          <br><b>Как получить:</b> повторите экспорт с бо́льшим пределом размера (или отметьте нужные виды файлов) и добавьте новую выгрузку — недостающие файлы дополнятся при склейке.
          <div style="margin-top:8px"><button class="btn primary sm" data-act="add-export">${ic('plus', 's16')}Добавить выгрузку</button></div></div></div>` +
          list.slice().reverse().map(m => `<div class="mrow" ${T} data-act="goto" data-v="${m.idx}"><div class="ficon miss">${ic(m.kind === 'photo' ? 'image' : m.kind === 'voice' ? 'mic' : m.kind === 'file' ? 'file' : 'play', 's20')}</div><div class="grow" style="min-width:0"><div class="mt">${esc(m.fileName || KIND_TITLE[m.kind])}</div><div class="ms">${m.size ? size(m.size) + ' · ' : ''}${esc(m.missing)} · ${when(m)}</div></div></div>`).join(''); }
    }
    return '';
  }

  // ---------- статистика ----------
  statsHtml() {
    const s = this.st, c = this.chat;
    const person = s.sPerson ? c.people.find(p => p.id === s.sPerson) : null;
    const months = this.months();
    let from = null, to = null, pfrom = null, pto = null, cmpName = '';
    if (s.sPeriod === '30') { to = c.last; from = new Date(+c.last - 30 * 864e5); pto = from; pfrom = new Date(+from - 30 * 864e5); cmpName = 'прошлыми 30 днями'; }
    else if (s.sPeriod !== 'all') { const i = months.findIndex(x => x.k === s.sPeriod); const m = months[i]; if (m) { from = m.from; to = m.to; const pm = months[i + 1]; if (pm) { pfrom = pm.from; pto = pm.to; cmpName = ['январём', 'февралём', 'мартом', 'апрелем', 'маем', 'июнем', 'июлем', 'августом', 'сентябрём', 'октябрём', 'ноябрём', 'декабрём'][pm.from.getMonth()]; } } }
    const S = computeStats(c, {person, from, to});
    const P = s.sCmp && pfrom ? computeStats(c, {person, from: pfrom, to: pto}) : null;
    const sub = esc(c.name);
    const head = `<div class="st-h"><div class="r1"><button class="ib acc" data-act="stats-close" title="К ленте (Esc)">${ic('back')}</button>
        <div class="grow" style="margin-left:4px;min-width:0"><div class="title">${person ? 'Статистика: ' + esc(person.name) : 'Статистика'}</div><div class="sub">${sub}</div></div>
        <button class="ib" data-act="csv" title="Сохранить в CSV — для таблиц">${ic('file')}</button><button class="ib" data-act="png" title="Сохранить картинкой">${ic('download')}</button></div></div>`;
    // фильтры: плавающая кнопка в правом верхнем углу, раскрывается карточкой с периодом, участником и сравнением
    const allName = c.isChannel ? 'Весь канал' : 'Весь чат';
    const periodName = s.sPeriod === 'all' ? allName : s.sPeriod === '30' ? '30 дней' : (months.find(m => m.k === s.sPeriod)?.t || allName);
    const nOn = (s.sPeriod !== 'all') + !!person + !!(s.sCmp && pfrom);
    const MS = ['янв', 'фев', 'мар', 'апр', 'май', 'июн', 'июл', 'авг', 'сен', 'окт', 'ноя', 'дек'];
    const years = [...new Set(months.map(m => m.from.getFullYear()))];
    const chip = (on, act, v, body, cls = '') => `<button class="chip ${cls} ${on ? 'on' : ''}" data-act="${act}" data-v="${v}">${body}</button>`;
    const filt = !s.sFilt
      ? `<div class="sf"><button class="sf-pill ${nOn ? 'act' : ''}" data-act="sf-toggle" title="Период, участник, сравнение">${ic('filter')}<span>Фильтры</span>${nOn ? `<b class="sf-n">${nOn}</b>` : ''}${ic('down', 'sf-ar')}</button></div>`
      : `<div class="sf"><div class="sf-card">
          <div class="sf-h"><span class="grow">Фильтры</span>${nOn ? '<button class="sf-reset" data-act="sf-reset">Сбросить</button>' : ''}<button class="ib" data-act="sf-toggle" title="Свернуть (Esc)">${ic('up')}</button></div>
          <div class="sf-l">Период</div>
          <div class="sf-chips">${chip(s.sPeriod === 'all', 'sf-period', 'all', allName)}${chip(s.sPeriod === '30', 'sf-period', '30', 'Последние 30 дней')}</div>
          <div class="sf-months">${years.map(y => `<div class="sf-y"><span>${y}</span><div class="sf-chips">${months.filter(m => m.from.getFullYear() === y).reverse().map(m => chip(s.sPeriod === m.k, 'sf-period', m.k, MS[m.from.getMonth()], 'sm')).join('')}</div></div>`).join('')}</div>
          ${c.isChannel ? '' : `<div class="sf-l">Участник</div><div class="sf-chips">${chip(!person, 'sf-person', '', 'Все')}${c.people.map(p => chip(s.sPerson === p.id, 'sf-person', p.id, ava(p, 20) + esc(p.name.split(' ')[0]), 'pc')).join('')}</div>`}
          <div class="sf-cmp ${pfrom ? '' : 'dis'}"><div class="grow"><div>${pfrom ? 'Сравнить с ' + esc(cmpName) : 'Сравнить с прошлым периодом'}</div><div class="muted sm">${pfrom ? 'рядом будут цифры прошлого периода' : 'выберите месяц или 30 дней'}</div></div><div class="tog ${s.sCmp && pfrom ? 'on' : ''}" data-act="cmp"></div></div>
        </div></div>`;
    if (!S.total) return `<div class="stats col">${head}<div class="st-body"><div class="empty">За этот период сообщений нет</div>${filt}</div></div>`;
    const delta = (a, b) => { if (!P || !b) return ''; const d = Math.round((a - b) / b * 100); return `<div class="kd">${d > 0 ? '▲' : d < 0 ? '▼' : '='} ${Math.abs(d)} % · было ${N(Math.round(b))}</div>`; };
    const kpi = (v, t, n, d = '') => `<div class="kpi"><div class="kv">${v}</div><div class="kt">${t}</div><div class="kn" title="${esc(n)}">${n}</div>${d}</div>`;
    const k = [kpi(N(S.total), c.isChannel ? 'постов' : 'сообщений', S.service ? `+ ${S.service} служебных` : `с ${fmt.dsy.format(S.first).replace(' г.', '')}`, delta(S.total, P?.total)),
      kpi(`${N(S.activeDays)} / ${N(S.periodDays)}`, 'дней с сообщениями', `в среднем ${S.avg.toFixed(1).replace('.', ',')} в день`, delta(S.activeDays, P?.activeDays))];
    if (S.streak) k.push(kpi(plural(S.streak.n, 'день', 'дня', 'дней'), 'самая длинная серия', `подряд: ${fmt.ds.format(S.streak.from)} — ${fmt.ds.format(S.streak.to)}`));
    if (S.pauses[0]) k.push(kpi(span(S.pauses[0].ms), 'самая долгая тишина', `${fmt.ds.format(S.pauses[0].a)} — ${fmt.ds.format(S.pauses[0].b)}`));
    if (c.isChannel) k.push(kpi(N(S.reTotal), 'реакций', S.reactions.slice(0, 2).map(([e, n]) => `${e} ${N(n)}`).join(' · '), delta(S.reTotal, P?.reTotal)));
    else if (S.medianReply != null) k.push(kpi(span(S.medianReply), 'медиана ответа', `по ${plural(S.repliesN, 'ответу', 'ответам', 'ответам')}`));
    const card = (cls, h, sub, body) => `<div class="card ${cls}"><h5>${h}</h5><div class="cs">${sub}</div>${body}</div>`;
    const bars = (vals, tips, peakIdx, height = 140) => { const max = Math.max(1, ...vals);
      return `<div class="bars" style="height:${height}px">${vals.map((v, i) => `<i class="${i === peakIdx ? 'peak' : ''}" style="height:${v / max * 100}%" data-tip="${esc(tips[i])}">${i === peakIdx ? `<span class="pk" style="left:50%">${N(v)}</span>` : ''}</i>`).join('')}</div>`; };
    // полоса — бледная дорожка на всю ширину с заполненной долей; числа — отдельной колонкой у правого края
    const bar = (frac, label) => `<span class="mb"><i style="width:${(Math.max(0, Math.min(1, frac)) * 100).toFixed(2)}%"></i></span><span class="mv">${label}</span>`;
    const meter = (rows, total, nb) => `<div class="meters ${nb ? 'nb' : ''}">${rows.map(([who, v, label]) => `${nb ? '' : (who.ini ? ava(who, 24) : '<span></span>')}<span class="mn" title="${esc(who.name || who)}">${esc(who.name || who)}</span>${bar(v / total, label ?? N(v))}`).join('')}</div>`;
    const wk = S.weeks.map(w => w.n), wPeak = wk.indexOf(Math.max(...wk));
    const axis = list => `<div class="axis">${list.map(x => `<span>${x}</span>`).join('')}</div>`;
    const wAxis = () => { const n = S.weeks.length, pick = [0, Math.floor(n / 3), Math.floor(2 * n / 3), n - 1]; return axis([...new Set(pick)].map(i => fmt.ds.format(S.weeks[i].start).replace('.', ''))); };
    const heatMax = Math.max(1, ...S.heat.flat());
    let hp = [0, 0]; S.heat.forEach((r, d) => r.forEach((v, h) => { if (v > S.heat[hp[0]][hp[1]]) hp = [d, h]; }));
    const DOW = ['пн', 'вт', 'ср', 'чт', 'пт', 'сб', 'вс'], DOWL = ['понедельник', 'вторник', 'среду', 'четверг', 'пятницу', 'субботу', 'воскресенье'];
    const heat = `<div class="heat hw" style="grid-template-columns:20px repeat(24,minmax(0,1fr));grid-auto-rows:calc((100cqw - 20px - 24 * 3px) / 24)">${S.heat.map((r, d) => `<span class="hd">${DOW[d]}</span>` + r.map((v, h) => `<i style="opacity:${v ? .18 + .82 * v / heatMax : .07}" data-tip="${DOW[d]}, ${h}:00 — ${plural(v, 'сообщение', 'сообщения', 'сообщений')}"></i>`).join('')).join('')}</div><div style="margin-left:26px">${axis(['0', '6', '12', '18', '23'])}</div>`;
    const cs = new Date(S.pStart); cs.setDate(cs.getDate() - ((cs.getDay() + 6) % 7));
    const nw = Math.floor((S.pEnd - cs) / (7 * 864e5)) + 1, dmax = Math.max(...S.dayCount.values());
    const calCell = (dt, v, inR) => `<i style="opacity:${!inR ? 0 : v ? .2 + .8 * v / dmax : .07}" data-tip="${fmt.dy.format(dt).replace(' г.', '')}: ${plural(v, 'сообщение', 'сообщения', 'сообщений')}"></i>`;
    let calendar;
    if (nw > 8) {   // по неделям слева направо, как в GitHub: строки — дни недели; длинная история — блоками по году
      const per = this.phone || !this.wide ? 26 : 53, cols = Math.min(nw, per), blocks = [];
      for (let w0 = 0; w0 < nw; w0 += per) {
        const n = Math.min(per, nw - w0), rows = [];
        for (let d = 0; d < 7; d++) { rows.push(`<span class="hd">${d % 2 ? '' : DOW[d]}</span>`); for (let w = w0; w < w0 + n; w++) { const dt = new Date(+cs + (w * 7 + d) * 864e5); rows.push(calCell(dt, S.dayCount.get(dayKey(dt)) || 0, dt >= S.pStart && dt <= S.pEnd)); } for (let w = n; w < cols; w++) rows.push('<span></span>'); }
        const y0 = new Date(Math.max(+S.pStart, +cs + w0 * 7 * 864e5)), y1 = new Date(Math.min(+S.pEnd, +cs + (w0 + n) * 7 * 864e5 - 864e5));
        const label = nw > per ? `<div class="muted sm hcal-y">${fmt.ms.format(y0).replace('.', '')} ${y0.getFullYear()} — ${fmt.ms.format(y1).replace('.', '')} ${y1.getFullYear()}</div>` : '';
        blocks.push(label + `<div class="heat hw hcal" style="grid-template-columns:20px repeat(${cols},minmax(0,1fr));grid-auto-rows:calc((100cqw - 20px - ${cols} * 4px) / ${cols})">${rows.join('')}</div>`);
      }
      calendar = blocks.join('');
    } else {         // месяц и меньше: строки — недели, столбцы — дни недели
      const rows = [`<span></span>`, ...DOW.map(d => `<span class="hd c">${d}</span>`)];
      for (let w = 0; w < nw; w++) { rows.push(`<span class="hd">${fmt.ds.format(new Date(+cs + w * 7 * 864e5)).replace('.', '')}</span>`); for (let d = 0; d < 7; d++) { const dt = new Date(+cs + (w * 7 + d) * 864e5); rows.push(calCell(dt, S.dayCount.get(dayKey(dt)) || 0, dt >= S.pStart && dt <= S.pEnd)); } }
      calendar = `<div class="heat hw hcal wk" style="grid-template-columns:44px repeat(7,minmax(0,1fr));grid-template-rows:auto;grid-auto-rows:calc((min(100cqw, 460px) - 44px - 7 * 6px) / 7)">${rows.join('')}</div>`;
    }
    const tot = S.writers.reduce((a, b) => a + b[1], 0);
    const fullPeriod = s.sPeriod === 'all' ? `${fmt.d.format(c.first)}${c.first.getFullYear() !== c.last.getFullYear() ? ' ' + c.first.getFullYear() : ''} — ${fmt.dy.format(c.last).replace(' г.', '')}` : s.sPeriod === '30' ? 'Последние 30 дней' : periodName;
    const heroSub = [c.isChannel ? (s.sPeriod === 'all' ? 'весь канал' : '') : person ? esc(person.name) : 'все участники', s.sCmp && pfrom ? 'сравнение с ' + esc(cmpName) : ''].filter(Boolean).join(' · ');
    const html = [`<div class="st-hero"><div class="h">${fullPeriod}</div>${heroSub ? `<div class="hs">${heroSub}</div>` : ''}</div>`, `<div class="kpis">${k.join('')}</div>`], tail = [];   // tail — широкие карточки в конце доски
    if (P) {
      const row = (t, a, b, f = N) => { const d = b ? Math.round((a - b) / b * 100) : null; return `<div class="cmprow"><span>${t}</span><b>${f(a)}</b><span class="muted">${f(b)}</span><span class="muted">${d == null ? '—' : (d > 0 ? '▲ ' : d < 0 ? '▼ ' : '') + Math.abs(d) + ' %'}</span></div>`; };
      html.push(card('sp12', 'Сравнение периодов', `${fmt.d.format(from)} — ${fmt.d.format(to)} и ${fmt.d.format(pfrom)} — ${fmt.d.format(pto)}`,
        `<div class="cmprow hd"><span></span><span>этот</span><span>прошлый</span><span>изменение</span></div>` +
        row(c.isChannel ? 'Постов' : 'Сообщений', S.total, P.total || 0) + row('Дней с сообщениями', S.activeDays, P.activeDays || 0) + row('В среднем в день', S.avg, P.avg || 0, x => (x || 0).toFixed(1).replace('.', ',')) +
        (c.isChannel ? '' : row('Писали участников', S.writers.length, P.writers?.length || 0)) + row('Реакций', S.reTotal, P.reTotal || 0)));
    }
    if (c.isChannel) {
      const ms = [...S.months.entries()];
      const mName = k2 => { const [y, mo] = k2.split('-'); return new Date(+y, +mo, 1); };
      const top = ms.reduce((a, b) => b[1] > a[1] ? b : a);
      html.push(card('sp7', 'Посты по месяцам', `больше всего — ${monthTitle(mName(top[0])).toLowerCase()}, ${N(top[1])}`,
        bars(ms.map(x => x[1]), ms.map(([k2, v]) => monthTitle(mName(k2)) + ': ' + plural(v, 'пост', 'поста', 'постов')), ms.indexOf(top)) +
        axis([ms[0], ms[Math.floor(ms.length / 2)], ms.at(-1)].map(([k2]) => fmt.ms.format(mName(k2)).replace('.', '') + ' ' + String(mName(k2).getFullYear()).slice(2)))));
      const hPeak = S.hours.indexOf(Math.max(...S.hours));
      html.push(card('sp5', 'Во сколько публикуют', `чаще всего — в ${hPeak}:00`, bars(S.hours, S.hours.map((v, h) => `${h}:00 — ${plural(v, 'пост', 'поста', 'постов')}`), hPeak, 120) + axis(['0', '6', '12', '18', '23'])));
      html.push(card('sp12', 'Календарь активности', `рекорд — ${fmt.dy.format(S.records[0].d).replace(' г.', '')}, ${plural(S.records[0].n, 'пост', 'поста', 'постов')}`, calendar));
      html.push(card('sp6', 'Рубрики', 'хэштеги в постах', meter(S.tags.map(([t, v]) => [t, v]), S.tags[0]?.[1] || 1, true)));
      html.push(card('sp6', 'На какие сайты ссылаются', plural(S.sites.reduce((a, b) => a + b[1], 0), 'ссылка', 'ссылки', 'ссылок'), meter(S.sites, S.sites[0]?.[1] || 1, true)));
    } else {
      html.push(card('sp7', 'Сообщения по неделям', `больше всего — неделя с ${fmt.d.format(S.weeks[wPeak].start)}, ${N(wk[wPeak])}`, bars(wk, S.weeks.map(w => `неделя с ${fmt.d.format(w.start)}: ${plural(w.n, 'сообщение', 'сообщения', 'сообщений')}`), wPeak) + wAxis()));
      html.push(card('sp5', 'Когда пишут', `чаще всего — ${DOWL[hp[0]]} в ${hp[1]}:00`, heat));
      html.push(card('sp7', 'Календарь активности', `рекорд — ${fmt.d.format(S.records[0].d)}, ${plural(S.records[0].n, 'сообщение', 'сообщения', 'сообщений')}; без сообщений — ${plural(S.periodDays - S.activeDays, 'день', 'дня', 'дней')}`, calendar));
      if (!person) html.push(card('sp5', 'Кто сколько пишет', `в среднем ${S.avgLen} знаков в сообщении`, meter(S.writers.map(([p, v]) => [p, v, `${N(v)} · ${Math.round(v / tot * 100)} %`]), S.writers[0][1])));
      else html.push(card('sp5', 'Кому отвечает', `ответов — ${N(S.repliesN)}`, S.pairs.length ? meter(S.pairs.map(x => [x.to, x.n]), S.pairs[0].n) : '<div class="muted">Ответов нет</div>'));
      if (!person) {
        // каждый по неделям: маленькие графики на человека, одна шкала для всех
        const base = S.weeks[0].start, wsN = S.weeks.length;
        const per = S.writers.slice(0, 6).map(([p]) => { const arr = Array(wsN).fill(0); for (const m of c.real) if (m.person === p && (!from || m.date >= from) && (!to || m.date <= to)) { const w = Math.floor((m.date - base) / (7 * 864e5)); if (arr[w] != null) arr[w]++; } return [p, arr]; });
        const pm = Math.max(1, ...per.flatMap(x => x[1]));
        tail.push(card('sp12', 'Каждый по неделям', 'одна шкала для всех — видно, кто когда включался', `<div class="multi">${per.map(([p, arr]) => `<div class="mrowc">${ava(p, 24)}<span class="mn">${esc(p.name.split(' ')[0])}</span><div class="spark">${arr.map((v, i) => `<i style="height:${Math.max(2, v / pm * 100)}%" data-tip="${esc(p.name.split(' ')[0])}, неделя с ${fmt.d.format(new Date(+base + i * 7 * 864e5))}: ${v}"></i>`).join('')}</div></div>`).join('')}</div>`));
        html.push(card('sp6', 'Кто начинает разговор', 'первое сообщение после 3 часов тишины', meter(S.openers.slice(0, 6).map(([p, v]) => [p, v]), S.openers[0]?.[1] || 1)));
        if (S.speed.length) html.push(card('sp6', 'Как быстро отвечают', 'медиана времени до ответа — чем короче, тем длиннее полоса', meter(S.speed.slice(0, 6).map(([p, v]) => [p, Math.max(1, 1e7 / Math.max(v, 6e4)), span(v)]), Math.max(...S.speed.slice(0, 6).map(([, v]) => 1e7 / Math.max(v, 6e4))))));
        if (S.pairs.length) html.push(card('sp6', 'Кто кому отвечает', 'самые частые пары', `<div class="meters">${S.pairs.map(x => `${ava(x.from, 24)}<span class="mn">${esc(x.from.name.split(' ')[0])} → ${esc(x.to.name.split(' ')[0])}</span>${bar(x.n / S.pairs[0].n, N(x.n))}`).join('')}</div>`));
        const lsMax = Math.max(1, ...S.larks.map(x => x[1]), ...S.owls.map(x => x[1]));
        const lsList = (title, list) => `<div class="muted sm ls-h">${title}</div>` + (list.length ? `<div class="meters">${list.map(([p, v]) => `${ava(p, 24)}<span class="mn">${esc(p.name.split(' ')[0])}</span>${bar(v / lsMax, N(v))}`).join('')}</div>` : '<div class="muted sm">никого</div>');
        if (S.larks.length || S.owls.length) html.push(card('sp6', 'Жаворонки и совы', 'до 10 утра и после 21:00', lsList('☀ жаворонки', S.larks) + lsList('☾ совы', S.owls)));
      }
      html.push(card('sp6', 'Рекордные дни', 'больше всего сообщений', meter(S.records.map(r => [fmt.dy.format(r.d).replace(' г.', ''), r.n, plural(r.n, 'сообщение', 'сообщения', 'сообщений')]), S.records[0].n, true)));
      html.push(card('sp6', 'Самые долгие паузы', 'тишина между сообщениями', meter(S.pauses.map(p => [`${fmt.ds.format(p.a)} — ${fmt.ds.format(p.b)}`, p.ms, span(p.ms)]), S.pauses[0].ms, true)));
    }
    html.push(card('sp6', 'Реакции', `всего ${N(S.reTotal)}`, `<div class="words" style="font-size:20px;gap:10px 16px">${S.reactions.map(([e, n]) => `<span style="color:var(--Text);font-weight:400">${e} <b style="font-size:14px;color:var(--Muted);font-weight:600">${N(n)}</b></span>`).join('')}</div>
      ${S.topReacted.length ? `<div class="muted sm" style="margin:12px 0 4px">Больше всего реакций</div>${S.topReacted.map(x => `<div class="mrow" style="padding:5px 0" ${T} data-act="goto" data-v="${x.m.idx}"><div class="grow" style="min-width:0"><div class="mt" style="font-weight:400">${esc((x.m.plain || KIND_TITLE[x.m.kind]).replace(/\s+/g, ' '))}</div></div><span class="mv muted">${N(x.n)}</span></div>`).join('')}` : ''}`));
    html.push(card('sp6', 'Частые слова', 'без служебных слов', `<div class="words">${S.words.map(([w, n], i) => `<span style="font-size:${Math.max(13, 22 - i * 0.5)}px;opacity:${1 - i * 0.025}" data-tip="${N(n)} раз">${esc(w)}</span>`).join('')}</div>`));
    html.push(card('sp6', 'Что присылают', 'виды сообщений', meter(S.kinds.map(([k2, v]) => [KIND_TITLE[k2] === 'Сообщение' ? 'Текст' : KIND_TITLE[k2], v]), S.kinds[0][1], true)));
    if (!c.isChannel && S.sites.length) html.push(card('sp6', 'На какие сайты ссылаются', plural(S.sites.reduce((a, b) => a + b[1], 0), 'ссылка', 'ссылки', 'ссылок'), meter(S.sites, S.sites[0][1], true)));
    html.push(card('sp6', 'Длина сообщений', `в среднем ${S.avgLen} знаков`, meter(S.lens, Math.max(...S.lens.map(x => x[1])), true)));
    html.push(card('sp6', 'Ответы, пересылки, правки', 'доля от всех сообщений', meter([['с ответом', S.withReply], ['пересланные', S.fwd], ['изменённые', S.edited]].map(([t, v]) => [t, v, `${N(v)} · ${Math.round(v / S.total * 100)} %`]), S.total, true)));
    html.push(...tail);
    // полные карточки (KPI, sp12) — во всю ширину; остальные идут в две колонки, высота каждой — по её данным
    const out = []; let half = [];
    const flush = () => { if (half.length) out.push(`<div class="mas">${half.join('')}</div>`); half = []; };
    for (const h of html) { if (/^<div class="(kpis|st-hero|card sp12)/.test(h)) { flush(); out.push(h); } else half.push(h); }
    flush();
    return `<div class="stats col">${head}<div class="st-body"><div class="scroll" style="flex:1"><div class="board ${this.phone || !this.wide ? 'mid' : ''}">${out.join('')}</div></div>${filt}</div></div>`;
  }

  // ---------- поверх ----------
  overlays() {
    const s = this.st, c = this.chat, o = [];
    const W = (d, p) => this.phone ? p : d;
    if (s.loading) o.push(`<div class="scrim solid"><div style="text-align:center"><div class="logo big" style="width:64px;height:64px;border-radius:18px;margin:0 auto 14px">${BOOK}</div>
      <div class="title">${esc(s.loading.name)}</div><div class="progress"><i style="width:0"></i></div><div class="muted" data-lp style="font-size:13px">Читаю result.json…</div></div></div>`);
    if (s.cal && c) {
      const {y, m} = s.cal, first = new Date(y, m, 1), off = (first.getDay() + 6) % 7, days = new Date(y, m + 1, 0).getDate();
      const cells = [];
      for (let i = 0; i < off; i++) cells.push('<div class="d out"></div>');
      for (let d = 1; d <= days; d++) { const k = dayKey(new Date(y, m, d)), has = c.days.has(k); cells.push(`<div class="d ${has ? 'has' : ''} ${s.cal.sel === k ? 'pick' : ''}" ${has ? `${T} data-act="cal-day" data-v="${k}"` : ''}>${d}</div>`); }
      const canPrev = new Date(y, m, 1) > c.first, canNext = new Date(y, m + 1, 1) <= c.last;
      o.push(`<div class="scrim" data-act="cal-close"><div class="panel cal">
        <div class="ch"><button class="ib acc" ${canPrev ? 'data-act="cal-prev"' : 'style="opacity:.3"'}>${ic('left')}</button><div class="title">${monthTitle(first)}</div><button class="ib acc" ${canNext ? 'data-act="cal-next"' : 'style="opacity:.3"'}>${ic('right')}</button></div>
        <div class="grid">${['пн', 'вт', 'ср', 'чт', 'пт', 'сб', 'вс'].map(d => `<div class="wd">${d}</div>`).join('')}${cells.join('')}</div>
        <div class="cf"><button class="btn flat" data-act="cal-first">К первому сообщению</button><button class="btn flat" data-act="cal-close">Закрыть</button></div>
        <div class="muted" style="font-size:12.5px;text-align:center;margin-top:2px">Точка — день с сообщениями; щелчок переходит к нему</div></div></div>`);
    }
    if (s.menu) o.push(`<div class="menu"><div class="back" data-act="menu-close"></div><div class="drawer">
      <div class="dh"><div class="logo" style="width:54px;height:54px;border-radius:14px">${BOOK}</div><div class="title" style="font-size:18px;margin-top:10px">Teletome</div><div class="muted" style="font-size:13.5px">навигатор по выгрузкам чатов Telegram</div></div>
      <div class="scroll" style="flex:1;padding:8px 0">
        <button class="mi" data-act="folder">${ic('folder')}Открыть папку<span class="k">Ctrl+O</span></button>
        <button class="mi" data-act="zip">${ic('zip')}Открыть архив .zip</button>
        <button class="mi ${c ? '' : 'dis'}" data-act="add-export">${ic('plus')}Добавить выгрузку</button>
        <button class="mi ${c ? '' : 'dis'}" data-act="export">${ic('save')}Сохранить сообщения…</button>
        <button class="mi ${c ? '' : 'dis'}" data-act="stats">${ic('chart')}Статистика</button><div class="msep"></div>
        <button class="mi ${c ? '' : 'dis'}" data-act="save">${ic('bookmark')}Сохранить сессию<span class="k">Ctrl+S</span></button>
        <button class="mi" data-act="session">${ic('file')}Открыть сессию<span class="k">Ctrl+Shift+O</span></button>
        <button class="mi" data-act="demo">${ic('chat')}Демо-чат</button><div class="msep"></div>
        <button class="mi" data-act="theme">${ic(G.theme === 'dark' ? 'sun' : 'moon')}${G.theme === 'dark' ? 'Светлая тема' : 'Тёмная тема'}</button>
        <button class="mi" data-act="settings">${ic('sliders')}Настройки</button>
        <button class="mi" data-act="help">${ic('help')}Справка<span class="k">F1</span></button></div>
      <div class="muted" style="font-size:12.5px;padding:14px 20px">Teletome 0.1.0 · неофициальное приложение,<br>не связано с Telegram</div></div></div>`);
    if (s.settings) {
      const row = (t, d, ctl, cls = '') => `<div class="set-row ${cls}"><div class="st"><div>${t}</div>${d ? `<div>${d}</div>` : ''}</div>${ctl}</div>`;
      const tog = k => `<div class="tog ${G[k] ? 'on' : ''}" ${T} data-act="tog" data-v="${k}" role="switch" aria-checked="${!!G[k]}"></div>`;
      const sg = (k, opts) => `<div class="sg">${opts.map(([val, t]) => `<button class="${String(G[k]) === String(val) ? 'on' : ''}" data-act="setv" data-v="${k}:${val}">${t}</button>`).join('')}</div>`;
      const sec = t => `<div class="set-sec">${t}</div>`;
      const sample = new Date(2026, 11, 1, 18, 5);
      o.push(`<div class="scrim" data-act="dlg-close"><div class="panel set-panel" style="width:${W(600, 370)}px;max-height:${Math.round(this.H * 100 / G.zoom) - (this.phone ? 24 : 48)}px"><div class="dlg-h"><span class="grow">Настройки</span><button class="ib" data-act="dlg-close">${ic('close')}</button></div>
        <div class="set-body scroll">
        ${sec('Вид')}
        ${row('Тема', '', sg('themePref', [['light', 'Светлая'], ['dark', 'Тёмная'], ['system', 'Как в системе']]), 'stack')}
        ${row('Масштаб интерфейса', this.phone ? '' : 'Ctrl + колёсико мыши, Ctrl + «+» и «−», Ctrl + 0 возвращает 100 %', sg('zoom', ZOOMS.map(z => [z, z + ' %'])), 'stack')}
        ${row('Размер текста в ленте', '', sg('text', [[14, 'Мелкий'], [15, 'Обычный'], [17, 'Крупный'], [19, 'Огромный']]), 'stack')}
        ${row('Узор на фоне ленты', '', tog('wall'))}
        ${sec('Лента')}
        ${row('Время в 24-часовом формате', `в ленте: ${fmt.t.format(sample)}`, tog('h24'))}
        ${row('Формат даты', 'в поиске, «Информации» и при сохранении сообщений', sg('dateFmt', [['long', '1 декабря 2026'], ['short', '01.12.2026'], ['iso', '2026-12-01']]), 'stack')}
        ${row('Показывать скрытый текст сразу', 'без щелчка по каждому', tog('spoil'))}
        ${row('Открывать последний чат при запуске', 'и место, где остановились', tog('last'))}
        ${sec('Поиск')}
        ${row('Не различать «е» и «ё»', '«еще» находит и «ещё»', tog('yo'))}
        ${row('Искать другие формы слова', '«отчёт» находит «отчёта» и «отчёты»', tog('forms'))}
        ${row('Различать заглавные и строчные', '', tog('caseS'))}
        ${sec('Медиа и файлы')}
        ${row('Скорость голосовых', 'с какой начинать; в сообщении меняется кнопкой', sg('speed', [[1, '1×'], [1.5, '1,5×'], [2, '2×']]))}
        ${row('Воспроизводить кружки и GIF сами', 'без звука, пока они на экране', tog('autoplay'))}
        ${row('Спрашивать перед запуском файлов', 'программы и скрипты из выгрузки открываются только после подтверждения', tog('warnRun'))}
        ${row('Папка для сохранений', `<span class="path">${esc(G.savedir)}</span>`, `<button class="btn ghost sm" data-act="savedir">Изменить…</button>`)}
        ${sec('История')}
        ${row('Помнить недавние выгрузки', 'список на стартовом экране', tog('recent'))}
        ${row('Сохранять сессию при выходе', 'открытые чаты, закладки, «Это я»', tog('session'))}
        ${row('Забыть недавние и места в чатах', '', `<button class="btn ghost sm" data-act="clear-recent">Очистить</button>`)}
        <div class="set-foot"><span class="muted">«Кто я в чате»: нажмите на участника → «Это я». Ваши сообщения будут справа, как в Telegram.</span><button class="btn ghost sm" data-act="reset-prefs">Сбросить всё</button></div>
        </div></div></div>`);
    }
    if (s.help) {
      const keys = [['Открыть папку выгрузки', 'Ctrl+O'], ['Поиск по чату', 'Ctrl+F'], ['Перейти к дате', 'Ctrl+G'], ['Следующее совпадение', 'Enter'], ['Предыдущее совпадение', 'Shift+Enter'], ['Вернуться после перехода', 'Alt+←'],
        ['Начало / конец чата', 'Ctrl+Home / End'], ['Информация о чате', 'Ctrl+I'], ['Разделы медиа', 'Ctrl+1…7'], ['Закладка на сообщение', 'Ctrl+D'], ['Сохранить сессию', 'Ctrl+S'], ['Открыть сессию', 'Ctrl+Shift+O'],
        ['Фото: предыдущее / следующее', '← / →'], ['Закрыть окно, поиск, просмотр', 'Esc'], ['Справка', 'F1']];
      const cli = [['teletome <папка | архив.zip>', 'открыть выгрузку в окне'], ['teletome info | stats | members <папка>', 'кратко о чате, статистика, участники'], ['teletome search <папка> "текст" --from Анна --since 2026-10-01', 'поиск с фильтрами'],
        ['teletome sources <папка> --add <ещё выгрузка>', 'склейка нескольких выгрузок'], ['teletome export <папка> --format csv|md|json', 'выгрузка сообщений'], ['teletome --help', 'все команды и опции']];
      o.push(`<div class="scrim" data-act="dlg-close"><div class="panel" style="width:${W(720, 370)}px;max-height:${this.H - 60}px;display:flex;flex-direction:column"><div class="dlg-h"><span class="grow">Справка</span><button class="ib" data-act="dlg-close">${ic('close')}</button></div>
        <div class="scroll" style="padding:0 20px 18px">${this.phone ? `<div class="hd" style="margin-top:2px">КАК ПОЛЬЗОВАТЬСЯ</div><div class="muted" style="font-size:14px;line-height:21px">Нажмите на название чата — откроется «Информация»: выгрузки, медиа, участники. ⋮ — поиск, дата, статистика, сохранение. Долгое нажатие на сообщение — закладка и копирование.</div>`
          : `<div class="hd" style="margin-top:2px">КЛАВИШИ</div><div class="help-grid">${keys.map(([t, k]) => `<div><span>${t}</span><span class="key">${k}</span></div>`).join('')}</div>`}
        <div class="hd">КОМАНДНАЯ СТРОКА</div><div class="cli">${cli.map(([k, t]) => `<div><code>${esc(k)}</code><span>${t}</span></div>`).join('')}</div>
        <div class="muted" style="font-size:13px;margin-top:12px;line-height:18px">Teletome читает выгрузки Telegram Desktop (result.json). Работает без сети и без аккаунта; неофициальное приложение.</div></div></div></div>`);
    }
    if (s.picker) {
      const fam = PARTS.map(p => [String(p.id), s.picker === 'zip' ? 'zip' : 'folder', p.name + (s.picker === 'zip' ? '.zip' : ''), `Курсовой проект · защита — ${p.note}, ${fmt.ds.format(p.from)} — ${fmt.ds.format(p.to)}`]);
      const items = [...fam, ['channel', 'folder', 'ChatExport_2026-11-29', 'Заметки о C# — канал, 209 постов'],
        ['other', 'folder', 'ChatExport_2026-11-02', 'Староста — личный чат (другой чат)'], ['html', 'folder', 'ChatExport_2026-11-30 (HTML)', 'только messages.html — ошибка'],
        ['broken', 'zip', 'ChatExport_2026-11-05.zip', 'скачан не до конца — ошибка'], ['empty', 'folder', 'Документы', 'обычная папка — ошибка']];
      const inFam = family(s.chat) ? idsOf(s.chat) : [];
      o.push(`<div class="scrim" data-act="dlg-close"><div class="panel" style="width:${W(560, 360)}px;max-height:${this.H - 40}px;display:flex;flex-direction:column"><div class="dlg-h"><span class="grow">${s.picker === 'zip' ? 'Архив выгрузки' : 'Папка выгрузки'} <span class="muted" style="font-size:13px;font-weight:400">${this.phone ? '' : '— системный диалог, в макете упрощён'}</span></span><button class="ib" data-act="dlg-close">${ic('close')}</button></div>
        <div class="scroll" style="padding:0 8px 12px">${items.map(([v, icon, n, d]) => { const dim = /^\d+$/.test(v) && inFam.includes(+v);
          return `<div class="mrow pickrow ${dim ? 'dim' : ''}" ${T} data-act="pick" data-v="${v}"><div class="lnk">${ic(icon, 's20')}</div><div class="grow" style="min-width:0"><div class="mt">${n}</div><div class="ms">${d}${dim ? ' · уже в этом чате' : ''}</div></div></div>`; }).join('')}</div></div></div>`);
    }
    if (s.ask) { const p = PARTS.find(x => x.id === s.ask.add), base = getChat(s.ask.base);
      o.push(`<div class="scrim"><div class="panel" style="width:${W(460, 360)}px;padding:20px 22px 16px"><div class="title" style="font-size:17px">Склеить выгрузки?</div>
      <div style="margin:10px 0 6px;line-height:20px">${esc(p.name)} — та же группа «${esc(base.name)}» (${esc(p.note)}). Выгрузки за разные периоды склеятся в одну ленту: повторы уберутся, у правленых сообщений возьмётся поздняя версия, недостающие файлы дополнятся.</div>
      <div class="muted" style="font-size:13px;line-height:18px">Источники и пропуски будут видны в «Информации» и плашками в ленте; любую выгрузку можно потом убрать.</div>
      <div class="dlg-btns"><button class="btn flat" data-act="merge-no">Открыть отдельно</button><button class="btn primary" data-act="merge-yes">${ic('merge', 's18')}Склеить</button></div></div></div>`); }
    if (s.other) o.push(`<div class="scrim" data-act="dlg-close"><div class="panel" style="width:${W(460, 360)}px;padding:20px 22px 16px"><div class="errico sm">${ic('warn')}</div><div class="title" style="font-size:17px">Это выгрузка другого чата</div>
      <div style="margin:10px 0 6px;line-height:20px">«Староста» — личный чат, у него другой идентификатор. Склеивать можно только выгрузки одного и того же чата.</div>
      <div class="dlg-btns"><button class="btn flat" data-act="other-ok">Отмена</button><button class="btn primary" data-act="other-ok">Открыть отдельно</button></div></div></div>`);
    if (s.exp && c) {
      const n = this.expCount(), f = s.exp.fmt;
      const fmtBtn = (k, t, d) => `<button class="fmt ${f === k ? 'on' : ''}" data-act="exp-fmt" data-v="${k}"><b>${t}</b><span>${d}</span></button>`;
      o.push(`<div class="scrim" data-act="dlg-close"><div class="panel" style="width:${W(480, 360)}px;padding:0 0 16px"><div class="dlg-h"><span class="grow">Сохранить сообщения</span><button class="ib" data-act="dlg-close">${ic('close')}</button></div>
        <div style="padding:0 20px"><div class="muted sm" style="margin-bottom:6px">Какие</div>
        <select class="sel" data-set="exp" style="width:100%">${s.search?.hits.length ? `<option value="search" ${s.exp.scope === 'search' ? 'selected' : ''}>Найденные (${N(s.search.hits.length)})${s.search.q ? ' · «' + esc(s.search.q) + '»' : ''}</option>` : ''}
          <option value="all" ${s.exp.scope === 'all' ? 'selected' : ''}>${c.isChannel ? 'Весь канал' : 'Весь чат'} (${N(c.real.length)})</option>${this.months().map(m => `<option value="${m.k}" ${s.exp.scope === m.k ? 'selected' : ''}>${m.t}</option>`).join('')}</select>
        <div class="muted sm" style="margin:14px 0 6px">Формат</div><div class="fmts">${fmtBtn('csv', 'CSV', 'таблица: Excel, LibreOffice')}${fmtBtn('md', 'Markdown', 'текст с разметкой и ссылками на файлы')}${fmtBtn('json', 'JSON', 'для программ и скриптов')}</div>
        <div class="dlg-btns"><button class="btn flat" data-act="dlg-close">Отмена</button><button class="btn primary" data-act="exp-save">${ic('save', 's18')}Сохранить ${plural(n, 'сообщение', 'сообщения', 'сообщений')}</button></div></div></div></div>`);
    }
    if (s.viewer) o.push(this.viewerHtml());
    if (s.ctx) o.push(`<div class="ctx" style="left:${s.ctx.x}px;top:${s.ctx.y}px">${s.ctx.items.map(it => `<button class="mi" data-act="${it.act}" data-v="${it.v ?? ''}">${it.ava ? ava(it.ava, 24) : it.icon ? ic(it.icon, 's20') : ''}${esc(it.t)}</button>`).join('')}</div>`);
    if (s.toast) o.push(`<div class="toast">${esc(s.toast)}</div>`);
    return o.join('');
  }
  viewerHtml() {
    const v = this.st.viewer, c = this.chat;
    const m = v.type === 'photo' ? v.list[v.i] : v.m;
    const top = `<div class="vt">${ava(m.person, 40, c)}<div class="grow" style="min-width:0"><div style="font-weight:600">${esc(c.isChannel ? c.name : m.person?.name || '')}</div><div style="font-size:13px;opacity:.7">${fmt.dy.format(m.date).replace(' г.', '')}, ${fmt.t.format(m.date)}${v.type === 'photo' ? ` · ${v.i + 1} из ${v.list.length}` : ''}</div></div>
      <button class="ib" data-act="v-goto" title="Показать в ленте">${ic('chat')}</button><button class="ib" data-act="v-ext" title="${v.type === 'photo' ? 'Открыть в системе' : 'Открыть в системном плеере'}">${ic('external')}</button><button class="ib" data-act="v-close" title="Закрыть (Esc)">${ic('close')}</button></div>`;
    if (v.type === 'photo') return `<div class="viewer">${top}<div class="vb">${v.i > 0 ? `<button class="vnav" style="left:0" data-act="v-prev">${ic('left')}</button>` : ''}<img src="${m.src}">${v.i < v.list.length - 1 ? `<button class="vnav" style="right:0" data-act="v-next">${ic('right')}</button>` : ''}</div>
      <div class="vc">${esc(m.plain || '')}</div></div>`;
    setTimeout(() => {
      const vid = this.el.querySelector('.viewer video'); if (!vid || vid._wired) return; vid._wired = true;
      const upd = () => { const seek = this.el.querySelector('.viewer .seek i'), tm = this.el.querySelector('.viewer .tm'), pb = this.el.querySelector('.viewer .pbtn');
        if (seek && vid.duration) seek.style.width = vid.currentTime / vid.duration * 100 + '%'; if (tm) tm.textContent = `${dur(vid.currentTime)} / ${dur(vid.duration || m.dur || 0)}`; if (pb) pb.innerHTML = vid.paused ? fi('play') : fi('pause'); };
      vid.addEventListener('timeupdate', upd); vid.addEventListener('play', upd); vid.addEventListener('pause', upd); vid.play().catch(() => { });
    });
    return `<div class="viewer">${top}<div class="vb"><video src="${m.src}" poster="${m.thumb || ''}" ${m.kind === 'gif' ? 'loop muted' : ''} data-act="v-play"></video></div>
      <div class="player"><button class="pbtn" data-act="v-play">${fi('pause')}</button><div class="seek" data-act="v-seek"><i style="width:0"></i></div><span class="tm">0:00 / ${dur(m.dur || 0)}</span>
      <button class="btn ghost vext" data-act="v-ext">${ic('external', 's18')}${this.phone ? '' : 'Системный плеер'}</button></div>
      <div class="vc" style="padding-top:0">${esc(m.plain || '')}</div></div>`;
  }

  // ---------- телефон: те же возможности, что на компьютере ----------
  phoneHtml() {
    const s = this.st, c = this.chat;
    let body;
    if (s.error) body = `<div class="col center" style="flex:1;min-height:0">${this.errorHtml()}</div>`;
    else if (!c) body = `<div class="col" style="flex:1;min-height:0">${this.sideHtml(true)}</div>`;
    else if (s.ptab === 0) body = `<div class="col center" style="flex:1;min-height:0">${this.chatHtml()}</div>`;
    else if (s.ptab === 1) body = `<div class="col info" style="width:100%;border:0;flex:1;min-height:0">${this.infoHtml(s.infoTab ? 'all' : 'media')}</div>`;
    else if (s.ptab === 2) body = `<div class="col info" style="width:100%;border:0;flex:1;min-height:0">${this.infoHtml(s.infoTab ? 'all' : 'people')}</div>`;
    else if (s.ptab === 3) body = `<div class="col center" style="flex:1;min-height:0">${this.statsHtml()}</div>`;
    else body = `<div class="col info" style="width:100%;border:0;flex:1;min-height:0">${this.infoHtml('all')}</div>`;
    const tabs = [['chat', 'Лента', 0], ['image', 'Медиа', 1], ['users', 'Участники', 2], ['chart', 'Статистика', 3]].filter(x => !(x[2] === 2 && c?.isChannel));
    const nav = c && !s.error ? `<div class="nav">${tabs.map(([icn, t, i]) => `<button class="${s.ptab === i ? 'on' : ''}" data-act="ptab" data-v="${i}">${ic(icn, 's20')}${t}</button>`).join('')}</div>` : '';
    return `<div class="app mob ${G.wall ? '' : 'nowall'} ${G.spoil ? 'spoil' : ''}" style="${this.frameStyle()}">${body}${nav}${this.overlays()}</div>`;
  }
}
function fake(act) { const b = document.createElement('button'); b.dataset.act = act; return b; }

// ---------- общая обвязка ----------
function setThemePref(p) { G.themePref = p; setTheme(p === 'system' ? (matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light') : p, p); }
function setZoom(z) { G.zoom = z; G.apps.forEach(a => a.feedKey = ''); renderAll(); }
function stepZoom(d) { const i = ZOOMS.indexOf(G.zoom); const z = d === 0 ? 100 : ZOOMS[Math.max(0, Math.min(ZOOMS.length - 1, i + d))]; if (z === G.zoom) return; setZoom(z); (G.apps.find(a => !a.phone) || G.apps[0])?.toast(`Масштаб ${z} %`); }
function setTheme(t, pref = t) { G.theme = t; G.themePref = pref; document.querySelectorAll('[data-themed]').forEach(x => x.className = x.className.replace(/t-(light|dark)/, 't-' + t)); renderAll(); syncBar(); }
function renderAll() { for (const a of G.apps) a.render(); }
function syncBar() { document.querySelectorAll('.mk [data-g]').forEach(b => b.classList.toggle('on', G[b.dataset.g] === b.dataset.v)); }
const chatKeyOf = v => v === 'merged' ? MERGED_DEFAULT : v;
function build() {
  const st = document.querySelector('.stage');
  const prev = G.apps.map(a => a.st);
  st.innerHTML = '';
  G.apps = [];
  const list = G.device === 'both' ? [false, true] : [G.device === 'phone'];
  list.forEach(phone => {
    const wrap = document.createElement('div');
    wrap.innerHTML = `<div class="devcap">${phone ? 'ТЕЛЕФОН · 390 × 800' : `КОМПЬЮТЕР · ${G.size === 'wide' ? '1280 × 800' : '1000 × 700'}`}</div>`;
    const frame = document.createElement('div');
    frame.className = `${phone ? 'phone' : 'win'} t-${G.theme}`; frame.dataset.themed = '1';
    frame.innerHTML = phone ? `<div class="scr"><div class="bar"><span>16:20</span><span>●●● ▮</span></div><div data-ui></div></div>`
      : `<div class="win-title">Teletome<div class="win-btns"><span><svg viewBox="0 0 12 12"><path d="M2 6h8"/></svg></span><span><svg viewBox="0 0 12 12"><path d="M2.5 2.5h7v7h-7z"/></svg></span><span><svg viewBox="0 0 12 12"><path d="M3 3l6 6M9 3l-6 6"/></svg></span></div></div><div data-ui></div>`;
    wrap.appendChild(frame); st.appendChild(wrap);
    const ui = new UI(frame.querySelector('[data-ui]'), phone);
    G.apps.push(ui);
    const old = prev.find(p => p._phone === phone);
    if (old) Object.assign(ui.st, old);
    ui.st._phone = phone;
    if (!old && G.chat !== 'none') { const k = chatKeyOf(G.chat); ui.st.open = [k, k === 'channel' ? 'group' : 'channel']; ui.st.chat = k; }
    ui.feedKey = ''; ui.render(); if (ui.chat) ui.toEnd();
  });
}
document.addEventListener('keydown', e => { const a = G.apps.find(x => !x.phone) || G.apps[0]; if (!a) return; if (!e.target.matches('.sbox input,select') || e.key === 'Escape') a.key(e); });
document.addEventListener('wheel', e => { if ((e.ctrlKey || e.metaKey) && e.target.closest('.app')) { e.preventDefault(); stepZoom(e.deltaY < 0 ? 1 : -1); } }, {passive: false});
document.addEventListener('mousemove', e => {
  const t = e.target.closest?.('[data-tip]'); let tip = document.querySelector('.tip:not(.scrub)');
  if (!t) { tip?.remove(); return; }
  if (!tip) { tip = document.createElement('div'); tip.className = 'tip'; document.body.appendChild(tip); }
  tip.textContent = t.dataset.tip; tip.style.left = e.clientX + 12 + 'px'; tip.style.top = e.clientY - 30 + 'px';
});
['dragenter', 'dragover'].forEach(n => document.addEventListener(n, e => { e.preventDefault(); G.apps.forEach(a => { if (!a.st.drop) { a.st.drop = true; a.render(); } }); }));
document.addEventListener('dragleave', e => { if (e.relatedTarget) return; G.apps.forEach(a => { a.st.drop = false; a.render(); }); });
document.addEventListener('drop', e => { e.preventDefault(); G.apps.forEach(a => { a.st.drop = false; a.toast('В приложении папка откроется; в макете — только подсветка места'); }); });
document.querySelector('.mk').addEventListener('click', e => {
  const b = e.target.closest('[data-g]'); if (!b) return;
  const g = b.dataset.g, v = b.dataset.v;
  if (g === 'theme') return setTheme(v);
  G[g] = v; syncBar();
  if (g === 'chat') { G.apps.forEach(a => { if (v === 'none') { a.st.chat = null; a.st.open = []; a.st.error = null; a.feedKey = ''; a.render(); } else a.openChat(chatKeyOf(v)); }); return; }
  build();
});
(async () => {
  G.data = await loadAll();
  const p = new URLSearchParams(location.search);
  for (const k of ['theme', 'device', 'size', 'chat']) if (p.get(k)) G[k] = p.get(k);
  G.themePref = G.theme;
  syncBar(); build();
  window.__ready = true;
})();
