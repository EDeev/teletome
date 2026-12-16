/* Макет: папки в списке чатов и избранное. Один экран, два вида (компьютер и телефон), состояние общее */
'use strict';
const ICON = {
  menu:'M4,7 H20 M4,12 H20 M4,17 H20', search:'M4,11 A7,7 0 1 0 18,11 A7,7 0 1 0 4,11 M20,20 L16.5,16.5', close:'M6,6 L18,18 M18,6 L6,18', back:'M15,5 L8,12 L15,19',
  folder:'M5.5,5.5 H9.5 L11.5,7.5 H18.5 A2,2 0 0 1 20.5,9.5 V17.5 A2,2 0 0 1 18.5,19.5 H5.5 A2,2 0 0 1 3.5,17.5 V7.5 A2,2 0 0 1 5.5,5.5 Z',
  folderopen:'M3.5,17.5 V7.5 A2,2 0 0 1 5.5,5.5 H9.5 L11.5,7.5 H17 A2,2 0 0 1 19,9.5 V10.5 M3.5,17.5 L6,11.6 A1.8,1.8 0 0 1 7.7,10.5 H20 A1.2,1.2 0 0 1 21.1,12.2 L18.9,18 A2.2,2.2 0 0 1 16.8,19.5 H5.5 A2,2 0 0 1 3.5,17.5 Z',
  zip:'M6,3.5 H14 L18,7.5 V20 A1,1 0 0 1 17,21 H6 A1,1 0 0 1 5,20 V4.5 A1,1 0 0 1 6,3.5 Z M10,4 V6 M10,8 V10 M10,12 V14 M9,15 H11.5 V18 H9 Z',
  right:'M9,6 L15,12 L9,18', star:'M12,3.8 L14.5,9 L20.2,9.8 L16.1,13.8 L17.1,19.5 L12,16.8 L6.9,19.5 L7.9,13.8 L3.8,9.8 L9.5,9 Z', pinned:'M9,4 H15 M10,4 V10 L7,14 H17 L14,10 V4 M12,14 V20',
  addfolder:'M5.5,5.5 H9.5 L11.5,7.5 H18.5 A2,2 0 0 1 20.5,9.5 V17.5 A2,2 0 0 1 18.5,19.5 H5.5 A2,2 0 0 1 3.5,17.5 V7.5 A2,2 0 0 1 5.5,5.5 Z M12,10.5 V16.5 M9,13.5 H15',
  edit:'M5,19 L6,15 L16,5 L19,8 L9,18 Z M14,7 L17,10', trash:'M5,7 H19 M9,7 V5 H15 V7 M7,7 L8,20 H16 L17,7 M10.5,10.5 V16.5 M13.5,10.5 V16.5', move:'M5.5,5.5 H9.5 L11.5,7.5 H18.5 A2,2 0 0 1 20.5,9.5 V17.5 A2,2 0 0 1 18.5,19.5 H5.5 A2,2 0 0 1 3.5,17.5 V7.5 A2,2 0 0 1 5.5,5.5 Z M8,13.5 H15.5 M13,11 L15.5,13.5 L13,16',
  copy:'M9,9 H19 V19 H9 Z M5,15 V5 H15', chat:'M6.5,4 H17.5 A2.5,2.5 0 0 1 20,6.5 V13.5 A2.5,2.5 0 0 1 17.5,16 H10 L5.5,20 V16 A2.5,2.5 0 0 1 4,13.5 V6.5 A2.5,2.5 0 0 1 6.5,4 Z', check:'M5,12.5 L10,17.5 L19,7',
};
Object.assign(ICON, {
  look:'M12,3.5 A8.5,8.5 0 1 0 12,20.5 C13.6,20.5 14,19.4 13.4,18.4 C12.7,17.2 13.5,15.8 15,15.8 H17 A3.5,3.5 0 0 0 20.5,12.3 C20.5,7.4 16.7,3.5 12,3.5 Z M7.5,11.5 V11.6 M10,7.8 V7.9 M14.2,7.8 V7.9 M16.8,11 V11.1',
  save:'M12,3.5 L19,6.2 V11.5 C19,16 16,19 12,20.5 C8,19 5,16 5,11.5 V6.2 Z M8.8,11.8 L11.2,14.2 L15.4,9.6', image:'M6,4.5 H18 A2.5,2.5 0 0 1 20.5,7 V17 A2.5,2.5 0 0 1 18,19.5 H6 A2.5,2.5 0 0 1 3.5,17 V7 A2.5,2.5 0 0 1 6,4.5 Z M7.4,10 A1.6,1.6 0 1 0 10.6,10 A1.6,1.6 0 1 0 7.4,10 M4,17 L9,12 L13,16 L15.5,13.5 L20,18',
  book:'M5,5.5 C8,4.5 10.5,5 12,6.5 C13.5,5 16,4.5 19,5.5 V18.5 C16,17.5 13.5,18 12,19.5 C10.5,18 8,17.5 5,18.5 Z M12,6.5 V19.5', cap:'M2.5,9.5 L12,5 L21.5,9.5 L12,14 Z M6.5,11.5 V16 C8,18 16,18 17.5,16 V11.5 M21.5,9.5 V15', work:'M4,8.5 H20 V19 H4 Z M9,8.5 V5.5 H15 V8.5 M4,13 H20', home:'M4,11 L12,4 L20,11 V20 H14 V14.5 H10 V20 H4 Z', heart:'M12,20 C5,15 3.5,11.5 3.5,9 A4.3,4.3 0 0 1 12,7.5 A4.3,4.3 0 0 1 20.5,9 C20.5,11.5 19,15 12,20 Z',
  game:'M7,8 H17 A4.5,4.5 0 0 1 21.5,12.5 C21.5,18 18.5,18.5 16.5,15.5 H7.5 C5.5,18.5 2.5,18 2.5,12.5 A4.5,4.5 0 0 1 7,8 Z M7.5,10.5 V13.5 M6,12 H9 M15.5,11 V11.1 M17.5,13 V13.1', music:'M9,17.5 V5.5 L19,3.5 V15.5 M4,17.5 A2.5,2.5 0 1 0 9,17.5 A2.5,2.5 0 1 0 4,17.5 M14,15.5 A2.5,2.5 0 1 0 19,15.5 A2.5,2.5 0 1 0 14,15.5', code:'M8,7 L3,12 L8,17 M16,7 L21,12 L16,17 M13.5,5 L10.5,19', plane:'M21,4 L3,11 L9.5,13.5 M21,4 L14,20 L9.5,13.5 M21,4 L9.5,13.5 V19 L12,16', news:'M4,5.5 H17 V19 H6 A2,2 0 0 1 4,17 Z M17,9 H20 V17 A2,2 0 0 1 18,19 H17 M7,9 H14 M7,12.5 H14 M7,16 H11',
});
const PICS = ['star','book','cap','work','home','heart','game','music','code','plane','news','chat'];
const ic = (n, c = '') => `<svg class="i ${c}" viewBox="0 0 24 24"><path d="${ICON[n]}"/></svg>`;
const esc = s => s.replace(/[&<>"]/g, c => ({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;'}[c]));
const plural = n => `${n} ${n % 10 === 1 && n % 100 !== 11 ? 'сообщение' : n % 10 >= 2 && n % 10 <= 4 && (n % 100 < 12 || n % 100 > 14) ? 'сообщения' : 'сообщений'}`;
const AC = ['linear-gradient(#FF885E,#FF516A)','linear-gradient(#FFCD6A,#FFA85C)','linear-gradient(#82B1FF,#665FFF)','linear-gradient(#A0DE7E,#54CB68)','linear-gradient(#53EDD6,#28C9B7)','linear-gradient(#72D5FD,#2A9EF1)','linear-gradient(#E0A2F3,#D669ED)'];
const FC = ['linear-gradient(#72D5FD,#2A9EF1)','linear-gradient(#FFCD6A,#F29B4B)','linear-gradient(#A0DE7E,#48B95B)','linear-gradient(#FF885E,#F0526A)','linear-gradient(#82B1FF,#665FFF)','linear-gradient(#E0A2F3,#C45FDB)'];
const LOGO = '<svg viewBox="0 0 120 120"><rect width="120" height="120" rx="28" fill="#3D9BEA"/><rect x="34" y="18" width="66" height="44" rx="14" fill="#fff" opacity=".35"/><rect x="26" y="32" width="66" height="44" rx="14" fill="#fff" opacity=".6"/><path d="M32,46 H84 A14,14 0 0 1 98,60 V82 A14,14 0 0 1 84,96 H46 L28,106 V95 A14,14 0 0 1 18,82 V60 A14,14 0 0 1 32,46 Z" fill="#fff"/><g fill="#2A8BE0"><circle cx="42" cy="71" r="5"/><circle cx="58" cy="71" r="5"/><circle cx="74" cy="71" r="5"/></g></svg>';

const CHATS = {
  g: {name:'Курсовой проект', ini:'КП', c:0, prev:'Вера: Добавила поиск по датам', date:'12 дек.', msgs:[
    ['Анна Ветрова',2,'Коллеги, защита 18 декабря в 14:20, аудитория 512. Нужны ноутбук и переходник','11 декабря','10:54'],
    ['Борис Ким',3,'Схема базы готова, положил в файлы. Посмотрите связи у таблицы заказов','11 декабря','11:10',{doc:'Схема БД.pdf · 1,2 МБ'}],
    ['Анна Ветрова',2,'Давайте каждый отрепетирует свою часть вслух, по 3 минуты','12 декабря','12:37'],
    ['Вера Соколова',4,'Добавила поиск по датам и шкалу по неделям','12 декабря','13:45']]},
  n: {name:'Новости факультета', ini:'НФ', c:4, prev:'Расписание зачётов на декабрь', date:'10 дек.', msgs:[['Новости факультета',4,'Расписание зачётов на декабрь. Проверьте аудитории, часть пар перенесли в корпус на Автозаводской','10 декабря','09:00',{img:'Расписание'}]]},
  m: {name:'Матанализ, вопросы', ini:'МВ', c:1, prev:'Тимур: А в билетах будут ряды?', date:'8 дек.', msgs:[['Тимур Ахмедов',1,'А в билетах будут ряды?','8 декабря','20:14'],['Ольга Павловна',5,'Да, один вопрос из пяти. Признаки сходимости повторите обязательно','8 декабря','20:31']]},
  p: {name:'Походы', ini:'П', c:3, prev:'Лёша: Список снаряжения в закрепе', date:'2 дек.', msgs:[['Лёша',3,'Список снаряжения в закрепе. Палатку берёт Катя, горелку я','2 декабря','18:02']]},
  f: {name:'Семья', ini:'С', c:6, prev:'Мама: Во сколько приедете?', date:'14 дек.', msgs:[['Мама',6,'Во сколько приедете?','14 декабря','17:40']]},
  s: {name:'Библиотека C#', ini:'БC', c:5, prev:'Чем record отличается от class', date:'30 окт.', msgs:[['Библиотека C#',5,'Чем record отличается от class: сравнение по значению, with и неизменяемость по умолчанию','30 октября','17:31']]},
};
const START = () => ({
  tree: [
    {t:'c', id:'f', pin:true},
    {t:'f', id:'f1', name:'Учёба', color:0, open:true, kids:[{t:'c', id:'g'}, {t:'c', id:'m'}, {t:'f', id:'f2', name:'Каналы вуза', color:4, open:false, kids:[{t:'c', id:'n'}]}]},
    {t:'f', id:'f3', name:'Отдых', color:2, open:false, kids:[{t:'c', id:'p'}]},
    {t:'c', id:'s'},
  ],
  opened: ['g','f'], cur: 'g', view: 'chat', screen: 'list', q: '', favq: '', favf: 'all', rename: null, jump: null, look: {}, saved: {m:'210 МБ'},
  favs: [{chat:'g', i:0}, {chat:'m', i:1}, {chat:'x', gone:true, name:'Старая группа 141-327', ini:'СГ', c:3, who:'Куратор', wc:3, text:'Ссылка на портфолио для стипендии: подаём до 25 числа, нужны грамоты и справка из деканата', day:'3 сентября 2025', time:'12:05'}, {chat:'g', i:1}],
});
let S = START(), UI = {theme:'dark', device:'desktop'}, over = null, drag = null;
const q = new URLSearchParams(location.search);
for (const k of ['theme','device']) if (q.get(k)) UI[k] = q.get(k);

const $ = (s, r = document) => r.querySelector(s);
function walk(list, f, parent = null) { for (let i = 0; i < list.length; i++) { const r = f(list[i], list, i, parent); if (r) return r; if (list[i].kids) { const x = walk(list[i].kids, f, list[i]); if (x) return x; } } return null; }
const find = id => walk(S.tree, (n, l, i, p) => n.id === id ? {n, l, i, p} : null);
const countOf = n => n.kids.reduce((a, k) => a + (k.t === 'f' ? countOf(k) : 1), 0);
const folders = () => { const r = []; (function go(l, d) { for (const n of l) if (n.t === 'f') { r.push([n, d]); go(n.kids, d + 1); } })(S.tree, 0); return r; };
const isFav = (chat, i) => S.favs.some(f => f.chat === chat && f.i === i);
const inside = (n, id) => n.id === id || (n.kids || []).some(k => inside(k, id));

function move(id, target, where) {
  if (id === target) return;
  const a = find(id); if (!a) return;
  if (target && a.n.t === 'f' && inside(a.n, target)) return toast('Папку нельзя положить внутрь неё самой');
  a.l.splice(a.i, 1);
  if (!target) S.tree.push(a.n);
  else {
    const b = find(target);
    if (where === 'into') { b.n.kids.push(a.n); b.n.open = true; }
    else b.l.splice(b.i + (where === 'after' ? 1 : 0), 0, a.n);
  }
  draw();
}

/* ---------- список ---------- */
/* Вид чата и папки: свой цвет, значок или картинка поверх обычного */
const bg = (l, base) => l?.color != null ? [...FC, 'linear-gradient(#7D8D9B,#56646F)', 'linear-gradient(#4B5A68,#2B3742)'][l.color] : base;
const face = (l, text) => l?.img ? `<img src="${l.img}" alt="">` : l?.icon ? ic(l.icon) : text;
const avatar = (id, sz) => { const c = CHATS[id], l = S.look[id]; return `<div class="ava s${sz}${l?.icon && !l.img ? ' pic' : ''}" style="background:${bg(l, AC[c.c])}">${face(l, c.ini)}</div>`; };
const folderFace = (n, icon) => `<div class="fi" style="background:${bg(S.look[n.id], FC[n.color])}">${face(S.look[n.id], ic(icon))}</div>`;

function chatRow(n, depth) {
  const c = CHATS[n.id], on = S.cur === n.id && S.view === 'chat' && UI.device === 'desktop', op = S.opened.includes(n.id);
  return `<div class="node" data-id="${n.id}" draggable="${UI.device === 'desktop'}"><div class="chat-row ${on ? 'on' : ''}" data-chat="${n.id}" tabindex="0">
    <div class="avw">${avatar(n.id, 46)}${op ? '<i class="openmark" title="Чат открыт"></i>' : ''}</div>
    <div class="grow"><div class="cr-top"><div class="cr-name">${esc(c.name)}</div>${S.saved[n.id] ? `<span class="pn" title="Копия хранится в Teletome">${ic('save')}</span>` : ''}${n.pin ? ic('pinned', 'pn') : ''}<div class="cr-date">${c.date}</div>${op && UI.device === 'desktop' ? `<button class="cr-x" data-closechat="${n.id}" title="Закрыть чат">${ic('close', 's16')}</button>` : ''}</div>
    <div class="cr-prev">${esc(c.prev)}</div></div></div></div>`;
}
function folderRow(n, depth) {
  const r = S.rename === n.id;
  return `<div class="node" data-id="${n.id}" data-folder="1" draggable="${!r && UI.device === 'desktop'}"><div class="frow ${n.open ? 'open' : ''}" data-toggle="${n.id}" tabindex="0">
    ${folderFace(n, n.open ? 'folderopen' : 'folder')}<div class="grow">
    <div class="f1">${r ? `<input data-rename="${n.id}" value="${esc(n.name)}" maxlength="40">` : `<div class="fn">${esc(n.name)}</div>${ic('right', 'tw')}<i class="sp"></i>`}<div class="cnt">${countOf(n)}</div></div>
    <div class="f2"><div class="fp">${n.kids.length ? esc(n.kids.map(k => k.t === 'f' ? k.name : CHATS[k.id].name).join(', ')) : 'Пусто'}</div></div></div></div>
    ${n.open ? `<div class="kids">${n.kids.length ? n.kids.map(k => node(k, depth + 1)).join('') : '<div class="fempty">Пусто. Перетащите сюда чат</div>'}</div>` : ''}</div>`;
}
const node = (n, d = 0) => n.t === 'f' ? folderRow(n, d) : chatRow(n, d);

function sideHtml() {
  let rows;
  if (S.q) {
    const hits = []; walk(S.tree, (n, l, i, p) => { if ((n.t === 'f' ? n.name : CHATS[n.id].name).toLowerCase().includes(S.q.toLowerCase())) hits.push(n); });
    rows = hits.length ? hits.map(n => n.t === 'f' ? folderRow(n, 0) : chatRow(n, 0)).join('') : '<div class="empty">Ничего не нашлось</div>';
  } else rows = [...S.tree].sort((a, b) => !!b.pin - !!a.pin).map(n => node(n)).join('') + '<div class="rootdrop" data-root="1">Вынести из папки</div>';
  return `<div class="hdr"><button class="ib">${ic('menu')}</button><div class="brand"><span class="logo">${LOGO}</span><span class="title">Teletome</span></div><button class="ib" data-newfolder title="Новая папка">${ic('addfolder')}</button></div>
    <div class="sfind">${ic('search', 's18')}<input data-q placeholder="Найти чат или папку" value="${esc(S.q)}"></div>
    <div class="list scroll"><div class="chat-row favrow ${S.view === 'fav' && UI.device === 'desktop' ? 'on' : ''}" data-fav tabindex="0"><div class="ava s46">${ic('star')}</div><div class="grow"><div class="cr-top"><div class="cr-name">Избранное</div><div class="cnt">${S.favs.length}</div></div><div class="cr-prev">Сообщения из всех чатов</div></div></div>
    <div class="lh">Чаты</div>${rows}</div>
    <div class="side-foot"><button class="btn ghost wide">${ic('folder', 's18')}Папка</button><button class="btn ghost wide">${ic('zip', 's18')}Архив</button></div>`;
}

/* ---------- чат ---------- */
function chatHtml() {
  const c = CHATS[S.cur], ph = UI.device === 'phone';
  if (!c) return `<div class="feedwrap"><div class="wall-dots"></div><div class="empty" style="position:absolute;inset:0"><div>Выберите чат слева</div></div></div>`;
  let day = '';
  return `<div class="hdr">${ph ? `<button class="ib" data-backlist>${ic('back')}</button>` : ''}${avatar(S.cur, 40)}<div class="grow" style="padding-left:8px"><div class="title">${esc(c.name)}</div><div class="sub">частная группа · ${plural(c.msgs.length)}</div></div><button class="ib">${ic('search')}</button></div>
    <div class="feedwrap"><div class="wall-dots"></div><div class="feed scroll"><div class="col-msgs">${c.msgs.map((m, i) => `${m[3] !== day ? `<div class="daysep"><span class="pill">${day = m[3]}</span></div>` : ''}
    <div class="row gs"><div class="avcol"><div class="ava s34 a${m[1]}">${m[0][0]}</div></div><div class="bub tail ${S.jump === i ? 'hl' : ''}" data-msg="${i}">${isFav(S.cur, i) ? `<span class="st" title="В избранном">${ic('star')}</span>` : ''}<div class="who n${m[1]}">${esc(m[0])}</div>${att(m[5])}<div class="txt">${esc(m[2])}<span class="meta">${m[4]}</span></div><div class="clear"></div></div></div>`).join('')}</div></div></div>`;
}
const att = a => !a ? '' : a.doc ? `<div class="filebox"><div class="ficon">PDF</div><div><div class="fname">${a.doc.split(' · ')[0]}</div><div class="fsize">${a.doc.split(' · ')[1]}</div></div></div>` : `<div class="thumb" style="height:130px;border-radius:10px;margin-bottom:6px;display:grid;place-items:center;color:#fff;font-weight:700;background:${FC[4]}">${a.img}</div>`;

/* ---------- избранное ---------- */
function favData(f) { if (f.gone) return f; const c = CHATS[f.chat], m = c.msgs[f.i]; return {chat:f.chat, i:f.i, name:c.name, ini:c.ini, c:c.c, who:m[0], wc:m[1], text:m[2], day:m[3], time:m[4], att:m[5]}; }
function favHtml() {
  const all = S.favs.map((f, k) => ({...favData(f), k})), ph = UI.device === 'phone';
  const chats = [...new Map(all.map(f => [f.chat, f])).values()];
  const list = all.filter(f => (S.favf === 'all' || f.chat === S.favf) && (!S.favq || (f.text + f.who + f.name).toLowerCase().includes(S.favq.toLowerCase())));
  return `<div class="hdr">${ph ? `<button class="ib" data-backlist>${ic('back')}</button>` : ''}<div class="grow" style="padding-left:4px"><div class="title">Избранное</div><div class="sub">${plural(S.favs.length)}${ph ? '' : ' · хранятся отдельно от выгрузок'}</div></div></div>
    <div style="background:var(--Bg);padding-top:8px"><div class="sfind" style="margin:0 16px 2px">${ic('search', 's18')}<input data-favq placeholder="Найти в избранном" value="${esc(S.favq)}"></div></div>
    <div class="fchips"><button class="chip ${S.favf === 'all' ? 'on' : ''}" data-ff="all">Все чаты</button>${chats.map(c => `<button class="chip ${S.favf === c.chat ? 'on' : ''}" data-ff="${c.chat}">${esc(c.name)}</button>`).join('')}</div>
    <div class="favs scroll"><div class="wrap">${list.length ? list.map(f => `<div class="fav" data-open="${f.k}" tabindex="0"><div class="fsrc">${f.gone ? `<div class="ava s24 a${f.c}">${f.ini}</div>` : avatar(f.chat, 24)}<b>${esc(f.name)}</b>${f.gone ? '<span class="gone">чат удалён</span>' : ''}<span class="d">${f.day}, ${f.time}</span></div>
      <div class="who2 n${f.wc}">${esc(f.who)}</div>${att(f.att)}<div class="tx">${esc(f.text)}</div>
      ${f.gone ? '<div class="go no">Чата уже нет, но сообщение сохранилось</div>' : `<div class="go">${ic('chat')}Показать в чате</div>`}<button class="star" data-unfav="${f.k}" title="Убрать из избранного">${ic('star')}</button></div>`).join('') : '<div class="empty"><div>Здесь пусто.<br>Добавляйте сообщения через их меню: пункт "В избранное"</div></div>'}</div></div>`;
}

/* ---------- отрисовка ---------- */
function draw() {
  const st = document.querySelector('.list')?.scrollTop || 0, ph = UI.device === 'phone', main = S.view === 'fav' ? favHtml() : chatHtml();
  const app = ph
    ? `<div class="phone"><div class="scr t-${UI.theme}"><div class="bar"><span>9:41</span><span>100 %</span></div><div class="app">${S.screen === 'list' ? `<div class="col side">${sideHtml()}</div>` : `<div class="col center">${main}</div>`}<div id="over"></div></div></div></div>`
    : `<div class="win t-${UI.theme}" style="width:1180px"><div class="win-title">Teletome<div class="win-btns"><span><svg viewBox="0 0 12 12"><path d="M2 9h8"/></svg></span><span><svg viewBox="0 0 12 12"><path d="M2 2h8v8H2z"/></svg></span><span><svg viewBox="0 0 12 12"><path d="M2 2l8 8M10 2l-8 8"/></svg></span></div></div><div class="app" style="height:740px"><div class="col side">${sideHtml()}</div><div class="col center">${main}</div><div id="over"></div></div></div>`;
  $('#stage').innerHTML = app;
  const l = document.querySelector('.list'); if (l) l.scrollTop = st;
  document.querySelectorAll('.mk [data-set]').forEach(b => b.classList.toggle('on', UI[b.dataset.set] === b.dataset.v));
  const r = $('[data-rename]'); if (r) { r.focus(); r.select(); }
  S.jump = null;
}
let tt;
function toast(text, act) { $('.toast')?.remove(); const d = document.createElement('div'); d.className = 'toast'; d.innerHTML = `<span>${text}</span>${act ? `<button>${act[0]}</button>` : '<span style="width:6px"></span>'}`; $('.app').append(d); if (act) d.querySelector('button').onclick = () => { d.remove(); act[1](); }; clearTimeout(tt); tt = setTimeout(() => d.remove(), 5000); }

/* ---------- меню ---------- */
function menu(items, x, y, title) {
  const html = items.map((m, i) => m === '-' ? '<div class="msep"></div>' : `<button class="mi ${m.danger ? 'danger' : ''}" data-mi="${i}" style="${m.depth ? `padding-left:${14 + m.depth * 20}px` : ''}">${m.folder ? folderFace(m.folder, 'folder') : ic(m.icon)}<span>${esc(m.text)}</span>${m.k ? `<span class="k">${m.k}</span>` : ''}</button>`).join('');
  const o = $('#over');
  if (UI.device === 'phone') o.innerHTML = `<div class="sheet"><div><div class="grab"></div><div class="sh">${esc(title)}</div>${html}</div></div>`;
  else { o.innerHTML = `<div style="position:absolute;inset:0;z-index:39" data-shut></div><div class="ctx">${html}</div>`; const c = $('.ctx'), a = $('.app').getBoundingClientRect(); c.style.left = Math.min(x - a.left, a.width - c.offsetWidth - 8) + 'px'; c.style.top = Math.min(y - a.top, a.height - c.offsetHeight - 8) + 'px'; }
  o.onclick = e => { const b = e.target.closest('[data-mi]'); if (b) { const m = items[+b.dataset.mi]; shut(); m.run(); return; } if (e.target.matches('[data-shut],.sheet')) shut(); };
  o.oncontextmenu = e => { e.preventDefault(); shut(); };
}
const shut = () => { const o = $('#over'); if (o) { o.innerHTML = ''; o.onclick = null; } };
function moveMenu(id, x, y) {
  const a = find(id), list = folders().filter(([f]) => !(a.n.t === 'f' && inside(a.n, f.id)) && a.p !== f);
  menu([...(a.p ? [{icon:'back', text:'Вынести из папки', run:() => move(id, null)}, '-'] : []), ...list.map(([f, d]) => ({folder:f, depth:d, text:f.name, run:() => move(id, f.id, 'into')})), ...(list.length ? ['-'] : []), {icon:'addfolder', text:'В новую папку', run:() => newFolder(id)}], x, y, 'Переместить в папку');
}
function newFolder(withId) { const f = {t:'f', id:'f' + Date.now(), name:'Новая папка', color:folders().length % FC.length, open:true, kids:[]}; if (withId) { const a = find(withId); a.l.splice(a.i, 1, f); f.kids.push(a.n); } else S.tree.splice(S.tree.filter(n => n.pin).length, 0, f); S.q = ''; S.rename = f.id; draw(); }
function chatMenu(id, x, y) {
  const a = find(id), n = a.n;
  menu([{icon:'chat', text:'Открыть', run:() => open(id)}, {icon:'move', text:'Переместить в папку…', run:() => moveMenu(id, x, y)}, ...(a.p ? [] : [{icon:'pinned', text:n.pin ? 'Открепить' : 'Закрепить сверху', run:() => { n.pin = !n.pin; draw(); }}]),
    {icon:'look', text:'Изменить вид…', run:() => lookDlg(id, CHATS[id].name)}, S.saved[id] ? {icon:'save', text:'Копия в Teletome', k:S.saved[id], run:() => copyDlg(id)} : {icon:'save', text:'Сохранить копию в Teletome', run:() => saveCopy(id)},
    ...(S.opened.includes(id) ? [{icon:'close', text:'Закрыть чат', run:() => closeChat(id)}] : []), '-', {icon:'trash', danger:true, text:'Убрать из списка', run:() => { a.l.splice(a.i, 1); S.opened = S.opened.filter(o => o !== id); if (S.cur === id) S.cur = null; const k = S.favs.filter(f => f.chat === id).length; S.favs = S.favs.map(f => f.chat === id ? {...favData(f), gone:true} : f); draw(); toast(k ? 'Чат убран. Его избранное осталось' : 'Чат убран из списка'); }}], x, y, CHATS[id].name);
}
/* ---------- свой вид ---------- */
function dialog(html, on) { const o = $('#over'); o.innerHTML = `<div class="scrim" data-shut><div class="panel dlg">${html}</div></div>`; o.oncontextmenu = e => e.preventDefault(); o.onclick = e => { if (e.target.matches('[data-shut]')) return shut(); on(e.target.closest('button,[data-x]')); }; }
function lookDlg(id, name) {
  const isF = !CHATS[id], was = S.look[id] ? {...S.look[id]} : null, l = {...(S.look[id] || {})};
  const paint = () => {
    S.look[id] = l;
    dialog(`<div class="lk-top">${isF ? `<div class="frow" style="margin:0;padding:0">${folderFace(find(id).n, 'folder')}</div>` : avatar(id, 72)}<div><h3>${esc(name)}</h3><span class="muted">${isF ? 'вид папки' : 'вид чата в Teletome, в самом Telegram ничего не изменится'}</span></div></div>
      <div class="lk-h">Цвет</div><div class="lk-c">${[...FC, 'linear-gradient(#7D8D9B,#56646F)', 'linear-gradient(#4B5A68,#2B3742)'].map((c, k) => `<button data-c="${k}" style="background:${c}" class="${l.color === k ? 'on' : ''}"></button>`).join('')}</div>
      <div class="lk-h">Значок</div><div class="lk-i"><button data-i="" class="${!l.icon && !l.img ? 'on' : ''}">${isF ? ic('folder') : `<b>${CHATS[id].ini}</b>`}</button>${PICS.map(p => `<button data-i="${p}" class="${l.icon === p && !l.img ? 'on' : ''}">${ic(p)}</button>`).join('')}</div>
      <button class="btn ghost" style="width:100%;margin-top:14px" data-file>${ic('image', 's18')}${l.img ? 'Другая картинка' : 'Своя картинка'}</button><input type="file" accept="image/*" hidden>
      <div class="bs" style="margin-top:10px"><button class="btn ghost" data-reset2>Как было вначале</button><button class="btn primary" data-ok>Готово</button></div>`, b => {
      if (!b) return; const d = b.dataset;
      if (d.c) { l.color = +d.c; l.img = null; } else if (d.i !== undefined) { l.icon = d.i || null; l.img = null; }
      else if ('file' in d) { const f = $('#over input[type=file]'); f.onchange = () => { const r = new FileReader(); r.onload = () => { l.img = r.result; paint(); }; if (f.files[0]) r.readAsDataURL(f.files[0]); }; return f.click(); }
      else if ('reset2' in d) { delete S.look[id]; shut(); return draw(); } else if ('ok' in d) { shut(); return draw(); }
      paint();
    });
    $('#over').firstChild.addEventListener('click', e => { if (e.target.matches('[data-shut]')) { was ? S.look[id] = was : delete S.look[id]; draw(); } }, {once:true});
  };
  paint();
}

/* ---------- копия чата в приложении ---------- */
function saveCopy(id) {
  let p = 0; const c = CHATS[id];
  const show = () => dialog(`<div class="lk-top">${avatar(id, 46)}<div><h3>Сохраняю копию</h3><span class="muted">${esc(c.name)}</span></div></div><div class="pbar"><i style="width:${p}%"></i></div><p style="margin:10px 0 16px">${Math.round(p * 1.8)} из 180 МБ. После этого исходную папку можно перенести или удалить: чат останется.</p><div class="bs"><button class="btn ghost" data-stop>Остановить</button></div>`, b => { if (b) { clearInterval(t); shut(); } });
  const t = setInterval(() => { p += 7; if (p >= 100) { clearInterval(t); S.saved[id] = '180 МБ'; shut(); draw(); toast('Копия сохранена. Чат теперь открывается из неё'); } else if ($('#over .pbar')) show(); else clearInterval(t); }, 110);
  show();
}
function copyDlg(id) {
  dialog(`<div class="lk-top">${avatar(id, 46)}<div><h3>Копия хранится в Teletome</h3><span class="muted">${esc(CHATS[id].name)} · ${S.saved[id]}</span></div></div><p style="margin-top:12px">Чат открывается из копии и не зависит от папки, откуда его взяли.</p><div class="bs"><button class="btn ghost" data-del>Удалить копию</button><button class="btn primary" data-ok>Оставить</button></div>`, b => { if (!b) return; if ('del' in b.dataset) { delete S.saved[id]; shut(); draw(); toast('Копия удалена, чат снова открывается из исходной папки'); } else shut(); });
}
function folderMenu(id, x, y) {
  const a = find(id), n = a.n;
  menu([{icon:'edit', text:'Переименовать', run:() => { S.rename = id; draw(); }}, {icon:'addfolder', text:'Папка внутри', run:() => { const f = {t:'f', id:'f' + Date.now(), name:'Новая папка', color:n.color, open:true, kids:[]}; n.kids.unshift(f); n.open = true; S.rename = f.id; draw(); }}, {icon:'move', text:'Переместить…', run:() => moveMenu(id, x, y)}, {icon:'look', text:'Изменить вид…', run:() => lookDlg(id, n.name)}, '-',
    {icon:'trash', danger:true, text:'Удалить папку', run:() => { a.l.splice(a.i, 1, ...n.kids); draw(); toast('Папка удалена, чаты остались в списке', ['Вернуть', () => { a.l.splice(a.i, n.kids.length, n); draw(); }]); }}], x, y, n.name);
}
function toggleFav(i) {
  if (isFav(S.cur, i)) { S.favs = S.favs.filter(v => !(v.chat === S.cur && v.i === i)); draw(); return; }
  S.favs.unshift({chat:S.cur, i}); draw(); toast('Добавлено в избранное', ['Открыть', () => { S.view = 'fav'; S.screen = 'main'; draw(); }]);
}
function msgMenu(i, x, y) {
  const f = isFav(S.cur, i);
  menu([{icon:'star', text:f ? 'Убрать из избранного' : 'В избранное', k:UI.device === 'desktop' ? 'Ctrl+D' : '', run:() => toggleFav(i)}, {icon:'copy', text:'Копировать текст', run:() => toast('Текст скопирован')}], x, y, 'Сообщение');
}
function open(id, jump = null) { if (!S.opened.includes(id)) S.opened.push(id); S.cur = id; S.view = 'chat'; S.screen = 'main'; S.jump = jump; draw(); }
function closeChat(id) { S.opened = S.opened.filter(o => o !== id); if (S.cur === id) S.cur = S.opened.at(-1) ?? null; draw(); }

/* ---------- события ---------- */
document.addEventListener('click', e => {
  const t = s => e.target.closest(s); let b;
  if (held) { held = false; return; }
  if (b = t('[data-set]')) { UI[b.dataset.set] = b.dataset.v; S.screen = 'list'; return draw(); }
  if (t('[data-reset]')) { S = START(); return draw(); }
  if (t('#over') || t('[data-rename]') || t('.toast')) return;
  if (b = t('[data-closechat]')) return closeChat(b.dataset.closechat);
  if (t('[data-newfolder]')) return newFolder();
  if (t('[data-backlist]')) { S.screen = 'list'; return draw(); }
  if (t('[data-fav]')) { S.view = 'fav'; S.screen = 'main'; return draw(); }
  if (b = t('[data-ff]')) { S.favf = b.dataset.ff; return draw(); }
  if (b = t('[data-unfav]')) { const [f] = S.favs.splice(+b.dataset.unfav, 1), k = +b.dataset.unfav; draw(); return toast('Убрано из избранного', ['Вернуть', () => { S.favs.splice(k, 0, f); draw(); }]); }
  if (b = t('[data-open]')) { const f = S.favs[+b.dataset.open]; return f.gone ? toast('Этого чата больше нет в списке') : open(f.chat, f.i); }
  if (b = t('[data-chat]')) return open(b.dataset.chat);
  if (b = t('[data-toggle]')) { const n = find(b.dataset.toggle).n; n.open = !n.open; return draw(); }
});
function ctx(target, x, y) {
  const c = target.closest('[data-chat]'), f = target.closest('[data-toggle]'), m = target.closest('[data-msg]');
  if (c) chatMenu(c.dataset.chat, x, y); else if (f) folderMenu(f.dataset.toggle, x, y); else if (m) msgMenu(+m.dataset.msg, x, y); else return false;
  return true;
}
document.addEventListener('contextmenu', e => { if (e.target.closest('#stage') && !e.target.closest('#over')) { e.preventDefault(); if (UI.device === 'desktop') ctx(e.target, e.clientX, e.clientY); } });
let hold, held = false;   // телефон: долгое нажатие
document.addEventListener('pointerdown', e => { if (UI.device !== 'phone' || e.target.closest('#over')) return; const [x, y, t] = [e.clientX, e.clientY, e.target]; hold = setTimeout(() => { held = ctx(t, x, y); }, 450); });
for (const n of ['pointerup','pointercancel']) document.addEventListener(n, () => { clearTimeout(hold); if (held) setTimeout(() => held = false, 50); });
document.addEventListener('pointermove', e => { if (Math.abs(e.movementY) + Math.abs(e.movementX) > 6) clearTimeout(hold); });
document.addEventListener('input', e => { for (const [a, k] of [['q','q'],['favq','favq']]) if (e.target.matches(`[data-${a}]`)) { S[k] = e.target.value; const p = e.target.selectionStart; draw(); const i = $(`[data-${a}]`); i.focus(); i.setSelectionRange(p, p); } });
const endRename = (i, save) => { const n = find(i.dataset.rename)?.n; if (!n || S.rename !== n.id) return; if (save && i.value.trim()) n.name = i.value.trim(); S.rename = null; draw(); };
document.addEventListener('keydown', e => { if (e.target.matches('[data-rename]')) { if (e.key === 'Enter') endRename(e.target, true); if (e.key === 'Escape') endRename(e.target, false); } else if (e.key === 'Escape') shut(); else if (e.key === 'F2') { const f = e.target.closest?.('[data-toggle]'); if (f) { S.rename = f.dataset.toggle; draw(); } } });
/* Ctrl+D - в избранное сообщение под указателем (раньше ставил закладку) */
let under = null;
document.addEventListener('mouseover', e => { under = e.target.closest?.('[data-msg]')?.dataset.msg ?? null; });
document.addEventListener('keydown', e => { if ((e.ctrlKey || e.metaKey) && e.code === 'KeyD' && under !== null) { e.preventDefault(); toggleFav(+under); } });
document.addEventListener('focusout', e => { if (e.target.matches?.('[data-rename]')) setTimeout(() => endRename(e.target, true), 0); });

/* перетаскивание: верхняя и нижняя четверть строки - поставить рядом, середина папки - положить внутрь */
const clearMarks = () => document.querySelectorAll('.into,.line-a,.line-b,.hot').forEach(x => x.classList.remove('into', 'line-a', 'line-b', 'hot'));
function place(e) {
  const r = e.target.closest('[data-root]'); if (r) return {root:r};
  const el = e.target.closest('.node'); if (!el || !drag || inside(find(drag).n, el.dataset.id)) return null;
  const row = el.firstElementChild, b = row.getBoundingClientRect(), k = (e.clientY - b.top) / b.height;
  if (el.dataset.folder) return k < .25 ? {el, row, w:'before'} : k > .75 && !find(el.dataset.id).n.open ? {el, row, w:'after'} : {el, row, w:'into'};
  return {el, row, w:k < .5 ? 'before' : 'after'};
}
document.addEventListener('dragstart', e => { const n = e.target.closest?.('.node'); if (!n) return; drag = n.dataset.id; e.dataTransfer.effectAllowed = 'move'; e.dataTransfer.setData('text/plain', drag); setTimeout(() => { n.classList.add('drag'); if (find(drag).p) $('.list').classList.add('dragging'); }, 0); });
document.addEventListener('dragover', e => { if (!drag) return; const p = place(e); clearMarks(); if (!p) return; e.preventDefault(); if (p.root) p.root.classList.add('hot'); else if (p.w === 'into') p.row.classList.add('into'); else p.row.classList.add(p.w === 'before' ? 'line-b' : 'line-a'); });
document.addEventListener('drop', e => { if (!drag) return; const p = place(e), id = drag; drag = null; if (p) { e.preventDefault(); p.root ? move(id, null) : move(id, p.el.dataset.id, p.w); } else draw(); });
document.addEventListener('dragend', () => { drag = null; clearMarks(); draw(); });
draw();
if (q.get('view')) { S.view = q.get('view'); S.screen = 'main'; draw(); }
