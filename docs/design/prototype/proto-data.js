/* Teletome, макет: разбор result.json и расчёты (то же, что делает Teletome.Core, упрощённо) */
'use strict';
const RU = 'ru-RU';
const fmt = {
  d: new Intl.DateTimeFormat(RU, {day: 'numeric', month: 'long'}),
  dy: new Intl.DateTimeFormat(RU, {day: 'numeric', month: 'long', year: 'numeric'}),
  ds: new Intl.DateTimeFormat(RU, {day: 'numeric', month: 'short'}),
  dsy: new Intl.DateTimeFormat(RU, {day: 'numeric', month: 'short', year: 'numeric'}),
  my: new Intl.DateTimeFormat(RU, {month: 'long', year: 'numeric'}),
  m: new Intl.DateTimeFormat(RU, {month: 'long'}),
  ms: new Intl.DateTimeFormat(RU, {month: 'short'}),
  t: new Intl.DateTimeFormat(RU, {hour: '2-digit', minute: '2-digit'}),
  n: new Intl.NumberFormat(RU),
};
const N = n => fmt.n.format(n);
const cap = s => s ? s[0].toUpperCase() + s.slice(1) : s;
const monthTitle = d => cap(fmt.my.format(d).replace(' г.', ''));
function plural(n, one, few, many) {
  const a = Math.abs(n) % 100, b = a % 10;
  const w = a >= 11 && a <= 14 ? many : b === 1 ? one : b >= 2 && b <= 4 ? few : many;
  return `${N(n)} ${w}`;
}
const dayKey = d => `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`;
const sameDay = (a, b) => dayKey(a) === dayKey(b);
function dur(s) { s = Math.round(s); return `${Math.floor(s / 60)}:${String(s % 60).padStart(2, '0')}`; }
function size(b) {
  if (b == null) return '';
  if (b < 1024) return `${b} Б`;
  if (b < 1024 * 1024) return `${(b / 1024).toFixed(b < 10240 ? 1 : 0).replace('.', ',')} КБ`;
  if (b < 1024 ** 3) return `${(b / 1024 / 1024).toFixed(1).replace('.', ',')} МБ`;
  return `${(b / 1024 ** 3).toFixed(1).replace('.', ',')} ГБ`;
}
function span(ms) {
  const m = Math.round(ms / 60000);
  if (m < 60) return `${m} мин`;
  const h = Math.floor(m / 60);
  if (h < 48) return `${h} ч ${m % 60 ? (m % 60) + ' мин' : ''}`.trim();
  return `${Math.floor(h / 24)} д ${h % 24} ч`;
}
const esc = s => String(s).replace(/[&<>"]/g, c => ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;'}[c]));
const isMissing = p => typeof p === 'string' && p.startsWith('(File');
function missingReason(p) {
  return /exceeds maximum size/i.test(p) ? 'больше предела размера, заданного при экспорте' : 'не выбран при экспорте';
}
function initials(name) {
  const w = name.replace(/[^\p{L}\p{N}\s]/gu, ' ').trim().split(/\s+/).filter(Boolean);
  return ((w[0]?.[0] || '?') + (w.length > 1 ? w[1][0] : '')).toUpperCase();
}
function colorOf(id) { const n = parseInt(String(id).replace(/\D/g, '') || '0', 10); return n % 7; }

const KIND_TITLE = {text: 'Сообщение', photo: 'Фото', video: 'Видео', round: 'Видеосообщение', voice: 'Голосовое сообщение', audio: 'Аудио',
  file: 'Файл', sticker: 'Стикер', gif: 'GIF', poll: 'Опрос', geo: 'Место', contact: 'Контакт', service: 'Служебное'};

function plainOf(m) { return (m.ents || []).map(e => e.text).join(''); }

function describeService(m, chatName) {
  const a = m.actor || chatName, list = (m.members || []).join(', ');
  switch (m.action) {
    case 'create_group': return `${a} создаёт группу «${m.title}»`;
    case 'create_channel': return `Канал «${m.title || chatName}» создан`;
    case 'invite_members': return m.members?.length === 1 && m.members[0] === a ? `${a} возвращается в группу` : `${a} добавляет: ${list}`;
    case 'join_group_by_link': return `${a} вступает в группу по ссылке`;
    case 'remove_members': return m.members?.[0] === a ? `${a} покидает группу` : `${a} удаляет: ${list}`;
    case 'pin_message': return `${a} закрепляет сообщение`;
    case 'edit_group_title': return `${a} меняет название на «${m.title}»`;
    default: return `${a}: ${m.action}`;
  }
}

/* Разбор одного экспорта в модель чата */
function parseChat(raw, base, key) {
  const isChannel = /channel/.test(raw.type);
  const kindTitle = {private_supergroup: 'частная группа', public_supergroup: 'публичная группа', private_group: 'группа',
    public_channel: 'публичный канал', private_channel: 'частный канал', personal_chat: 'личный чат'}[raw.type] || 'чат';
  const people = new Map();
  const person = (id, name) => {
    if (!id) return null;
    let p = people.get(id);
    if (!p) { p = {id, name, color: colorOf(id), ini: initials(name), count: 0, first: null, last: null}; people.set(id, p); }
    return p;
  };
  const msgs = [];
  for (const r of raw.messages) {
    const m = {id: r.id, date: new Date(r.date), ents: r.text_entities || [], raw: r};
    if (r.edited) m.edited = new Date(r.edited);
    if (r.type === 'service') {
      m.kind = 'service'; m.text = describeService(r, raw.name); m.person = person(r.actor_id, r.actor); m.pinId = r.message_id;
    } else {
      m.person = person(r.from_id, r.from || raw.name);
      m.fwd = r.forwarded_from; m.replyId = r.reply_to_message_id;
      m.reactions = (r.reactions || []).map(x => ({e: x.emoji || '⭐', n: x.count}));
      m.buttons = (r.inline_bot_buttons || []).flat().map(b => ({text: b.text, url: b.data}));
      const file = r.photo ?? r.file;
      if (r.photo !== undefined) m.kind = 'photo';
      else if (r.media_type) m.kind = {video_file: 'video', video_message: 'round', voice_message: 'voice', audio_file: 'audio', sticker: 'sticker', animation: 'gif'}[r.media_type] || 'file';
      else if (r.file !== undefined) m.kind = 'file';
      else if (r.poll) m.kind = 'poll';
      else if (r.location_information) m.kind = 'geo';
      else if (r.contact_information) m.kind = 'contact';
      else m.kind = 'text';
      if (file !== undefined) {
        m.missing = isMissing(file) ? missingReason(file) : null;
        m.src = m.missing ? null : base + file;
        m.thumb = r.thumbnail && !isMissing(r.thumbnail) ? base + r.thumbnail : (m.kind === 'photo' && !m.missing ? base + file.replace(/\.jpg$/, '_thumb.jpg') : null);
        m.size = r.photo_file_size ?? r.file_size; m.w = r.width; m.h = r.height; m.dur = r.duration_seconds;
        m.fileName = r.file_name || (m.kind === 'audio' ? file.split('/').pop() : null) || (m.kind === 'file' ? file.split('/').pop() : null);
        m.performer = r.performer; m.title = r.title; m.emoji = r.sticker_emoji;
      }
      if (r.poll) m.poll = r.poll;
      if (r.location_information) m.geo = {...r.location_information, name: r.place_name, address: r.address};
      if (r.contact_information) m.contact = r.contact_information;
      if (m.person) { m.person.count++; m.person.first ??= m.date; m.person.last = m.date; }
    }
    m.plain = plainOf(m);
    msgs.push(m);
  }
  msgs.sort((a, b) => a.date - b.date);
  msgs.forEach((m, i) => m.idx = i);
  const byId = new Map(msgs.map(m => [m.id, m]));
  for (const m of msgs) if (m.replyId) m.reply = byId.get(m.replyId) || null;
  const list = [...people.values()].filter(p => p.count > 0).sort((a, b) => b.count - a.count);
  const chat = {key, name: raw.name, type: raw.type, isChannel, kindTitle, base, messages: msgs, byId, people: list,
    real: msgs.filter(m => m.kind !== 'service'), first: msgs[0]?.date, last: msgs.at(-1)?.date, sources: null, gaps: [], seams: []};
  chat.sources = [{id: 0, name: key === 'group' ? 'ChatExport_2026-12-02' : 'ChatExport_2026-11-29', from: chat.first, to: chat.last, count: msgs.length}];
  chat.parts = [0];
  index(chat);
  return chat;
}

/* Выгрузки группы, из которых можно собрать склеенный чат: части за разные периоды, одна — повтор без медиа */
const PARTS = [
  {id: 0, name: 'ChatExport_2026-12-02', from: '2026-09-01T00:00:00', to: '2026-12-01T23:59:00', note: 'вся история'},
  {id: 1, name: 'ChatExport_2026-09-20', from: '2026-09-01T00:00:00', to: '2026-09-20T23:59:00', note: 'начало семестра'},
  {id: 2, name: 'ChatExport_2026-10-15', from: '2026-09-14T00:00:00', to: '2026-10-15T15:26:00', note: 'сентябрь — середина октября'},
  {id: 3, name: 'ChatExport_2026-11-18', from: '2026-10-20T09:54:00', to: '2026-11-18T16:14:00', note: 'после перерыва, с телефона'},
  {id: 4, name: 'ChatExport_2026-12-01', from: '2026-11-10T09:43:00', to: '2026-12-01T23:59:00', note: 'последняя, с медиа'},
  {id: 5, name: 'ChatExport_2026-12-01 (2)', from: '2026-11-20T00:00:00', to: '2026-12-01T23:59:00', note: 'повтор без медиа', noMedia: true},
].map(p => ({...p, from: new Date(p.from), to: new Date(p.to)}));

/* Склеенный чат из выбранных частей: повторы убраны, пропуски — промежутки, которых нет ни в одной части */
function buildMerged(group, ids) {
  const parts = PARTS.filter(p => ids.includes(p.id)).sort((a, b) => a.from - b.from);
  const inAny = d => parts.some(p => d >= p.from && d <= p.to);
  const keep = group.messages.filter(m => inAny(m.date));
  const msgs = keep.map((m, i) => ({...m, idx: i}));
  const chat = {...group, key: 'm:' + ids.slice().sort().join(','), messages: msgs, byId: new Map(msgs.map(m => [m.id, m])), real: msgs.filter(m => m.kind !== 'service'), parts: ids.slice()};
  for (const m of msgs) if (m.replyId) m.reply = chat.byId.get(m.replyId) || null;
  chat.first = msgs[0]?.date; chat.last = msgs.at(-1)?.date;
  const cnt = p => group.messages.filter(m => m.date >= p.from && m.date <= p.to).length;
  chat.sources = parts.map(p => ({id: p.id, name: p.name, from: p.from, to: p.to, count: cnt(p), note: p.note, noMedia: p.noMedia}));
  const total = chat.sources.reduce((s, x) => s + x.count, 0);
  // покрытие: объединение отрезков; пропуски — дыры между ними
  const cover = [];
  for (const p of parts) { const last = cover.at(-1); if (last && p.from <= last.to) last.to = new Date(Math.max(last.to, p.to)); else cover.push({from: p.from, to: p.to}); }
  chat.gaps = [];
  for (let i = 1; i < cover.length; i++) chat.gaps.push({from: cover[i - 1].to, to: cover[i].from});
  const overlaps = [];
  for (let i = 0; i < parts.length; i++) for (let j = i + 1; j < parts.length; j++) {
    const f = new Date(Math.max(parts[i].from, parts[j].from)), t = new Date(Math.min(parts[i].to, parts[j].to));
    if (f < t) overlaps.push({from: f, to: t, a: i + 1, b: j + 1, full: +f === +parts[j].from && +t === +parts[j].to});
  }
  chat.merge = {total, dup: total - msgs.length, edited: Math.min(3, overlaps.length * 2), filled: parts.some(p => p.noMedia) ? 0 : Math.min(2, overlaps.length), overlaps};
  chat.seams = parts.slice(1).map((p, i) => ({at: p.from, text: `Дальше — выгрузка ${i + 2} · ${p.name}${overlaps.some(o => o.b === i + 2) ? ' (перекрывается, повторы убраны)' : ''}`}));
  index(chat);
  return chat;
}

/* Указатели: дни, недели, разделы медиа, ссылки */
function index(chat) {
  const days = new Map();
  for (const m of chat.messages) { const k = dayKey(m.date); if (!days.has(k)) days.set(k, m.idx); }
  chat.days = days;
  const media = {photos: [], videos: [], files: [], voice: [], audio: [], links: [], polls: []};
  for (const m of chat.messages) {
    if (m.kind === 'photo') media.photos.push(m);
    else if (m.kind === 'video' || m.kind === 'gif' || m.kind === 'round') media.videos.push(m);
    else if (m.kind === 'file') media.files.push(m);
    else if (m.kind === 'voice') media.voice.push(m);
    else if (m.kind === 'audio') media.audio.push(m);
    else if (m.kind === 'poll') media.polls.push(m);
    for (const e of m.ents) {
      if (e.type === 'link') media.links.push({m, url: e.text, text: e.text});
      else if (e.type === 'text_link') media.links.push({m, url: e.href, text: e.text});
    }
  }
  chat.media = media;
  // недели от понедельника первой недели
  const start = new Date(chat.first); start.setHours(0, 0, 0, 0); start.setDate(start.getDate() - ((start.getDay() + 6) % 7));
  chat.weekStart = start;
  const weeks = [];
  for (const m of chat.messages) {
    const w = Math.floor((m.date - start) / (7 * 864e5));
    weeks[w] = (weeks[w] || 0) + 1;
  }
  chat.weeks = Array.from({length: weeks.length}, (_, i) => weeks[i] || 0);
  chat.missing = chat.messages.filter(m => m.missing).length;
}

const STOP = new Set('и в во не что он на я с со как а то все она так его но да ты к у же вы за бы по только ее мне было вот от меня еще нет о из ему теперь когда даже ну вдруг ли если уже или ни быть был него до вас нибудь опять уж вам ведь там потом себя ничего ей может они тут где есть надо ней для мы тебя их чем была сам чтоб без будто чего раз тоже себе под будет ж тогда кто этот того потому этого какой совсем ним здесь этом один почти мой тем чтобы нее сейчас были куда зачем всех никогда можно при наконец два об другой хоть после над больше тот через эти нас про всего них какая много разве три эту моя впрочем хорошо свою этой перед иногда лучше чуть том нельзя такой им более всегда конечно всю между это давай вроде просто ещё всё'.split(' '));

/* Статистика: чат целиком или один участник, за период */
function computeStats(chat, {person = null, from = null, to = null} = {}) {
  let ms = chat.messages.filter(m => (!from || m.date >= from) && (!to || m.date <= to));
  const service = ms.filter(m => m.kind === 'service').length;
  const all = ms.filter(m => m.kind !== 'service');
  ms = person ? all.filter(m => m.person === person) : all;
  const S = {total: ms.length, service: person ? 0 : service};
  if (!ms.length) return S;
  const first = ms[0].date, last = ms.at(-1).date;
  const dayCount = new Map();
  for (const m of ms) { const k = dayKey(m.date); dayCount.set(k, (dayCount.get(k) || 0) + 1); }
  const pStart = new Date(from || chat.first); pStart.setHours(0, 0, 0, 0);
  const pEnd = new Date(to || chat.last); pEnd.setHours(0, 0, 0, 0);
  S.periodDays = Math.round((pEnd - pStart) / 864e5) + 1;
  S.activeDays = dayCount.size;
  S.avg = ms.length / dayCount.size;
  // серия подряд
  let best = null, cur = null;
  for (let d = new Date(pStart); d <= pEnd; d.setDate(d.getDate() + 1)) {
    if (dayCount.has(dayKey(d))) { cur = cur ? {...cur, to: new Date(d), n: cur.n + 1} : {from: new Date(d), to: new Date(d), n: 1}; if (!best || cur.n > best.n) best = cur; }
    else cur = null;
  }
  S.streak = best;
  const pauses = [];
  for (let i = 1; i < all.length; i++) pauses.push({a: all[i - 1].date, b: all[i].date, ms: all[i].date - all[i - 1].date});
  S.pauses = pauses.sort((x, y) => y.ms - x.ms).slice(0, 5);
  // ответы
  const replies = ms.filter(m => m.reply && m.reply.person && m.reply.person !== m.person);
  const times = replies.map(m => m.date - m.reply.date).filter(x => x >= 0).sort((a, b) => a - b);
  S.repliesN = replies.length; S.medianReply = times.length ? times[Math.floor(times.length / 2)] : null;
  // недели, часы, тепловая карта
  const ws = new Date(from || chat.first); ws.setHours(0, 0, 0, 0); ws.setDate(ws.getDate() - ((ws.getDay() + 6) % 7));
  const nW = Math.max(1, Math.ceil((pEnd - ws) / (7 * 864e5)) + 1);
  S.weeks = Array.from({length: nW}, (_, i) => ({start: new Date(ws.getTime() + i * 7 * 864e5), n: 0}));
  S.heat = Array.from({length: 7}, () => Array(24).fill(0));
  S.hours = Array(24).fill(0);
  S.months = new Map();
  for (const m of ms) {
    const w = Math.floor((m.date - ws) / (7 * 864e5)); if (S.weeks[w]) S.weeks[w].n++;
    const dow = (m.date.getDay() + 6) % 7, h = m.date.getHours();
    S.heat[dow][h]++; S.hours[h]++;
    const mk = `${m.date.getFullYear()}-${m.date.getMonth()}`; S.months.set(mk, (S.months.get(mk) || 0) + 1);
  }
  S.dayCount = dayCount; S.pStart = pStart; S.pEnd = pEnd;
  // кто сколько
  const by = new Map();
  for (const m of ms) if (m.person) by.set(m.person, (by.get(m.person) || 0) + 1);
  S.writers = [...by.entries()].sort((a, b) => b[1] - a[1]);
  const chars = ms.reduce((s, m) => s + m.plain.length, 0);
  S.avgLen = Math.round(chars / Math.max(1, ms.filter(m => m.plain).length));
  // кто начинает разговор: первое сообщение после 3 ч тишины
  const open = new Map();
  for (let i = 0; i < all.length; i++) if (i === 0 || all[i].date - all[i - 1].date > 3 * 3600e3) { const p = all[i].person; if (p && (!person || p === person)) open.set(p, (open.get(p) || 0) + 1); }
  S.openers = [...open.entries()].sort((a, b) => b[1] - a[1]);
  // кто кому отвечает
  const pairs = new Map();
  for (const m of replies) { const k = m.person.name + '→' + m.reply.person.name; pairs.set(k, {from: m.person, to: m.reply.person, n: (pairs.get(k)?.n || 0) + 1}); }
  S.pairs = [...pairs.values()].sort((a, b) => b.n - a.n).slice(0, 6);
  // скорость ответа по людям
  const sp = new Map();
  for (const m of replies) { const arr = sp.get(m.person) || []; arr.push(m.date - m.reply.date); sp.set(m.person, arr); }
  S.speed = [...sp.entries()].filter(([, a]) => a.length >= 2).map(([p, a]) => { a.sort((x, y) => x - y); return [p, a[Math.floor(a.length / 2)]]; }).sort((a, b) => a[1] - b[1]);
  // жаворонки и совы
  const lark = new Map(), owl = new Map();
  for (const m of ms) if (m.person) { const h = m.date.getHours(); if (h < 10) lark.set(m.person, (lark.get(m.person) || 0) + 1); if (h >= 21) owl.set(m.person, (owl.get(m.person) || 0) + 1); }
  S.larks = [...lark.entries()].sort((a, b) => b[1] - a[1]).slice(0, 3);
  S.owls = [...owl.entries()].sort((a, b) => b[1] - a[1]).slice(0, 3);
  // рекордные дни
  S.records = [...dayCount.entries()].sort((a, b) => b[1] - a[1]).slice(0, 5).map(([k, n]) => ({d: new Date(k + 'T12:00:00'), n}));
  // реакции
  const re = new Map(); let reTotal = 0;
  for (const m of ms) for (const r of m.reactions || []) { re.set(r.e, (re.get(r.e) || 0) + r.n); reTotal += r.n; }
  S.reactions = [...re.entries()].sort((a, b) => b[1] - a[1]); S.reTotal = reTotal;
  S.topReacted = ms.filter(m => m.reactions?.length).map(m => ({m, n: m.reactions.reduce((s, r) => s + r.n, 0)})).sort((a, b) => b.n - a.n).slice(0, 3);
  // слова
  const words = new Map();
  for (const m of ms) for (const w of m.plain.toLowerCase().replace(/ё/g, 'е').match(/[\p{L}]{3,}/gu) || []) if (!STOP.has(w)) words.set(w, (words.get(w) || 0) + 1);
  S.words = [...words.entries()].sort((a, b) => b[1] - a[1]).slice(0, 24);
  // виды
  const kinds = new Map();
  for (const m of ms) kinds.set(m.kind, (kinds.get(m.kind) || 0) + 1);
  S.kinds = [...kinds.entries()].sort((a, b) => b[1] - a[1]);
  // сайты и рубрики
  const sites = new Map(), tags = new Map();
  for (const m of ms) for (const e of m.ents) {
    const url = e.type === 'link' ? e.text : e.type === 'text_link' ? e.href : null;
    if (url) { try { const h = new URL(url).hostname.replace(/^www\./, ''); sites.set(h, (sites.get(h) || 0) + 1); } catch { } }
    if (e.type === 'hashtag') tags.set(e.text, (tags.get(e.text) || 0) + 1);
  }
  S.sites = [...sites.entries()].sort((a, b) => b[1] - a[1]).slice(0, 7);
  S.tags = [...tags.entries()].sort((a, b) => b[1] - a[1]).slice(0, 8);
  // длина сообщений
  const lens = [['до 10 знаков', 0], ['10–50', 0], ['50–200', 0], ['больше 200', 0]];
  for (const m of ms) { const l = m.plain.length; if (!l) continue; lens[l < 10 ? 0 : l < 50 ? 1 : l < 200 ? 2 : 3][1]++; }
  S.lens = lens;
  S.fwd = ms.filter(m => m.fwd).length; S.edited = ms.filter(m => m.edited).length; S.withReply = ms.filter(m => m.replyId).length;
  S.first = first; S.last = last;
  return S;
}

async function loadAll() {
  const [g, c] = await Promise.all(['data/group/result.json', 'data/channel/result.json'].map(u => fetch(u).then(r => r.json())));
  const group = parseChat(g, 'data/group/', 'group');
  const channel = parseChat(c, 'data/channel/', 'channel');
  return {group, channel};
}
