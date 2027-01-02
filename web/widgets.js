// The widgets with buttons: now playing, to-do list, focus timer and shortcuts.
// Text from songs, tasks and file names is always set with textContent, never as HTML.
const Desk = (() => {
  const q = (sel, el) => el.querySelector(sel), make = (tag, cls, text) => { const e = document.createElement(tag); if (cls) e.className = cls; if (text != null) e.textContent = text; return e; };
  const SVG = { pin:'M8 3h8v2l-1.300 1v5l2.800 3v2h-4.600V21L12 22l-.9-1v-5H6.500v-2l2.800-3V6L8 5z', heart:'M12 20.300 4.200 12.700a4.900 4.900 0 0 1 0-7 4.900 4.900 0 0 1 6.950 0l.85.86.85-.86a4.900 4.900 0 0 1 6.950 0 4.900 4.900 0 0 1 0 7z', play:'M8 5.2v13.6a1 1 0 0 0 1.5.9l11-6.8a1 1 0 0 0 0-1.8l-11-6.8A1 1 0 0 0 8 5.200z', pause:'M7 5h3.600v14H7zM13.400 5H17v14h-3.600z', next:'M4 6.300v11.400a.8.8 0 0 0 1.250.660L12 13.500v4.200a.8.8 0 0 0 1.250.660l8-5.700a.8.8 0 0 0 0-1.320l-8-5.700A.8.8 0 0 0 12 6.300v4.200L5.250 5.640A.8.8 0 0 0 4 6.300z', skip:'M6 5.500v13a1 1 0 0 0 1.550.830L16 13.500V19h2.500V5H16v5.500L7.550 4.670A1 1 0 0 0 6 5.500z', reset:'M12 5V2L7 6.500 12 11V8a5 5 0 1 1-5 5H4.500A7.500 7.500 0 1 0 12 5z', plus:'M10.800 5h2.400v5.800H19v2.400h-5.800V19h-2.400v-5.800H5v-2.400h5.800z' };
  const icon = n => { const s = document.createElementNS('http://www.w3.org/2000/svg', 'svg'), p = document.createElementNS('http://www.w3.org/2000/svg', 'path'); s.setAttribute('viewBox', '0 0 24 24'); p.setAttribute('d', SVG[n]); s.append(p); return s; };
  const button = (act, n, label, cls = '') => { const b = make('button', 'b ' + cls); b.dataset.act = act; b.ariaLabel = label; b.append(icon(n)); return b; };
  const mmss = s => { s = Math.max(0, Math.floor(s)); const h = s / 3600 | 0, m = (s % 3600) / 60 | 0, z = String(s % 60).padStart(2, '0'); return h ? `${h}:${String(m).padStart(2, '0')}:${z}` : `${m}:${z}`; };
  let song = { state:'none' }, songAt = 0, shape = [], arts = null, foc = { phase:'focus', on:false, left:1500, total:1500, round:1, rounds:4 }, focAt = 0;

  /* ---- now playing ---- */
  function buildSong(el){
    const p = make('div', 'panel npc'), art = make('div', 'art'), body = make('div', 'npb'), by = make('div', 'by'), bar = make('div', 'bar'), tm = make('div', 'tm'), ctl = make('div', 'ctl');
    art.append(make('i')); by.append(make('i'), make('span')); bar.dataset.act = 'seek'; bar.append(make('i'), make('b')); tm.append(make('span'), make('span')); ctl.append(button('heart', 'heart', 'Keep this song', 'hrt'), button('prev', 'next', 'Previous', 'back'), button('play', 'play', 'Play or pause', 'main'), button('next', 'next', 'Next'), button('pin', 'pin', 'Keep on top of other windows', 'pn'));
    body.append(make('div', 'ttl'), by, make('canvas', 'wv'), bar, tm, ctl); p.append(art, body); el.append(p);
  }
  const where = () => song.end ? Math.min(song.end, song.pos + (song.state === 'playing' ? (performance.now() - songAt) / 1000 : 0)) : 0;
  function setSong(m){
    const fresh = m.title !== song.title || m.artist !== song.artist; song = m; songAt = performance.now(); const el = $('#np'), none = m.state === 'none' || m.state === 'error';
    q('.ttl', el).textContent = none ? 'Nothing playing' : m.title || 'Unknown title'; q('.by span', el).textContent = m.state === 'error' ? "Windows didn't share it" : none ? 'Play something to begin' : [m.artist, m.source].filter(Boolean).join(' · '); el.classList.toggle('live', m.state === 'playing'); el.classList.toggle('timed', !!m.end);
    loved(!!m.loved); const b = q('.ctl .main', el); b.replaceChildren(icon(m.state === 'playing' ? 'pause' : 'play'));
    const a = q('.art', el); if (a.dataset.k !== (m.art || '')){ a.dataset.k = m.art || ''; a.style.backgroundImage = m.art ? `url("${m.art}")` : ''; a.classList.toggle('cover', !!m.art); arts = null; if (m.art) pickColors(m.art); else tint(); }
    if (fresh || !shape.length){ let h = 7; for (const c of (m.title || '') + (m.artist || '')) h = Math.imul(h ^ c.charCodeAt(0), 16777619); const r = rng(h); let v = .5; shape = Array.from({ length:58 }, (_, i) => { v += (r() - .5) * .42; v = Math.max(.12, Math.min(1, v)); return v * (.62 + .38 * Math.sin(i * .33 + h % 7)); }); }
    songTick();
  }
  // Takes two strong colors from the cover, so the card matches each album
  function pickColors(src){
    const i = new Image(); i.onload = () => { const c = document.createElement('canvas'); c.width = c.height = 20; const g = c.getContext('2d'); g.drawImage(i, 0, 0, 20, 20); const d = g.getImageData(0, 0, 20, 20).data, bins = Array(12).fill(0);
      for (let k = 0; k < d.length; k += 4){ const R = d[k], G = d[k + 1], B = d[k + 2], mx = Math.max(R, G, B), z = mx - Math.min(R, G, B); if (z > 26){ const h = mx === R ? ((G - B) / z + 6) % 6 : mx === G ? (B - R) / z + 2 : (R - G) / z + 4; bins[Math.floor(h * 2) % 12] += z; } }
      const top = bins.indexOf(Math.max(...bins)); if (bins[top] > 500){ const rest = bins.map((v, k) => Math.min((k - top + 12) % 12, (top - k + 12) % 12) > 1 ? v : 0), two = Math.max(...rest) > bins[top] * .2 ? rest.indexOf(Math.max(...rest)) : (top + 1) % 12; arts = [top, two].map(k => `hsl(${k * 30 + 15},85%,66%)`); } tint(); }; i.src = src;
  }
  function tint(){ const el = $('#np'), own = S.np.accent !== 'auto'; el.style.setProperty('--n1', own ? S.np.accent : arts ? arts[0] : '#38cfe8'); el.style.setProperty('--n2', own ? `color-mix(in srgb, ${S.np.accent} 45%, ${getComputedStyle(el).getPropertyValue('--c') || '#fff'})` : arts ? arts[1] : '#e8488f'); wave(); }
  function songTick(){ if (!S.np.on) return; const t = where(), el = $('#np'), f = song.end ? t / song.end : 0; q('.bar', el).style.setProperty('--f', f); const [a, b] = el.querySelectorAll('.tm span'); a.textContent = mmss(t); b.textContent = mmss(song.end || 0); wave(); }
  function wave(){
    if (!S.np.on) return; const el = $('#np'), c = q('.wv', el), k = Math.min(1.5, devicePixelRatio), W = Math.round(c.clientWidth * k), H = Math.round(c.clientHeight * k); if (!W || !H) return; if (c.width !== W || c.height !== H){ c.width = W; c.height = H; }
    const g = c.getContext('2d'), n = 58, w = W / n, css = getComputedStyle(el), done = song.end ? where() / song.end * n : song.state === 'playing' ? n : 0; g.clearRect(0, 0, W, H); const lit = g.createLinearGradient(0, 0, W, 0); lit.addColorStop(0, css.getPropertyValue('--n1')); lit.addColorStop(1, css.getPropertyValue('--n2'));
    for (const on of [false, true]){ g.fillStyle = on ? lit : css.getPropertyValue('--c'); g.globalAlpha = on ? 1 : .24; g.beginPath(); for (let i = 0; i < n; i++) if ((i < done) === on){ const live = viz.v[Math.min(47, i * 48 / n | 0)], h = Math.max(w * .6, (shape[i] || .3) * H * (song.state === 'playing' ? .42 + .58 * Math.min(1, live) : .3)); g.roundRect(i * w + w * .2, (H - h) / 2, w * .6, h, w * .3); } g.fill(); } g.globalAlpha = 1;
  }

  const loved = on => q('.hrt', $('#np')).classList.toggle('on', on);

  /* ---- my songs ---- */
  let tunes = { hot:[], hearts:[] };
  function buildSongs(el){ el.append(make('div', 'panel sg')); }
  function setSongs(m){
    tunes = m; const p = q('.panel', $('#songs')); p.replaceChildren(); const row = s => { const r = make('div', 'sr'), i = make('i'), t = make('div'); if (s.loved) i.append(icon('heart')); else i.textContent = '♪'; t.append(make('span', '', s.name)); if (s.artist) t.append(make('em', '', s.artist)); r.dataset.act = 'song'; r.dataset.id = s.id; r.append(i, t); return r; };
    const hot = m.hot.slice(0, 5), names = hot.map(s => s.name + s.artist), rest = m.hearts.filter(s => !names.includes(s.name + s.artist)).slice(0, 8 - hot.length);
    if (hot.length) p.append(make('h4', '', 'Obsessed right now'), ...hot.map(row)); if (rest.length) p.append(make('h4', '', 'Songs you love'), ...rest.map(row));
    if (!hot.length && !rest.length) p.append(make('h4', '', 'My songs'), make('p', 'no', 'Press the heart on a song,'), make('p', 'no', 'or Ctrl + Alt + F8, to keep it here.'));
  }

  /* ---- to-do ---- */
  function buildTodo(el){ const p = make('div', 'panel td'), h = make('div', 'hd'); h.append(make('span', '', 'To do'), make('em'), button('todo-add', 'plus', 'Add a task')); p.append(h, make('div', 'ls')); el.append(p); }
  function setTodo(list){
    const el = $('#todo'), ls = q('.ls', el), open = list.filter(t => !t.done), done = list.filter(t => t.done); q('.hd em', el).textContent = list.length ? `${done.length} of ${list.length} done` : ''; ls.replaceChildren(); const show = [...open, ...done].slice(0, 9);
    for (const t of show){ const r = make('div', 'tk' + (t.done ? ' ok' : '')); r.dataset.act = 'todo'; r.dataset.id = t.id; r.append(make('i'), make('span', '', t.text)); ls.append(r); }
    if (!list.length) ls.append(make('p', 'no', 'All clear. Press + to add a task.')); if (list.length > show.length) ls.append(make('p', 'no', `and ${list.length - show.length} more`));
    if (done.length){ const c = make('div', 'cl', 'Clear finished'); c.dataset.act = 'todo-clear'; ls.append(c); }
  }

  /* ---- focus timer ---- */
  const NAMES = { focus:'Focus', rest:'Short break', long:'Long break' };
  function buildFocus(el){
    const p = make('div', 'panel fc'), d = make('div', 'dial'), s = document.createElementNS('http://www.w3.org/2000/svg', 'svg'); s.setAttribute('viewBox', '0 0 100 100'); for (const c of ['bk', 'fr']){ const o = document.createElementNS('http://www.w3.org/2000/svg', 'circle'); o.setAttribute('class', c); o.setAttribute('cx', 50); o.setAttribute('cy', 50); o.setAttribute('r', 45); o.setAttribute('pathLength', 100); s.append(o); }
    const mid = make('div', 'mid'), ctl = make('div', 'ctl'); mid.append(make('b'), make('span')); d.append(s, mid); ctl.append(button('focus-reset', 'reset', 'Start over'), button('focus', 'play', 'Start or pause', 'main'), button('focus-skip', 'skip', 'Skip')); p.append(d, make('div', 'dots'), ctl); el.append(p);
  }
  function setFocus(m){ foc = m; focAt = performance.now(); const el = $('#focus'); q('.mid span', el).textContent = NAMES[m.phase]; q('.ctl .main', el).replaceChildren(icon(m.on ? 'pause' : 'play')); el.classList.toggle('rest', m.phase !== 'focus'); q('.dots', el).replaceChildren(...Array.from({ length:Math.min(12, m.rounds) }, (_, i) => make('i', i < m.round - (m.phase === 'focus' ? 1 : 0) ? 'on' : i === m.round - 1 ? 'now' : ''))); focusTick(); }
  function focusTick(){ if (!S.focus.on) return; const left = Math.max(0, foc.left - (foc.on ? (performance.now() - focAt) / 1000 : 0)), el = $('#focus'); q('.mid b', el).textContent = mmss(Math.ceil(left)); q('.fr', el).style.strokeDashoffset = 100 - left / foc.total * 100; }

  /* ---- shortcuts ---- */
  function buildApps(el){ el.append(make('div', 'panel ap')); }
  function setApps(list){
    const p = q('.panel', $('#apps')); p.replaceChildren(); p.style.gridTemplateColumns = `repeat(${Math.max(1, Math.min(S.apps.cols, list.length || 1))}, 5.6em)`; p.classList.toggle('bare', !S.apps.labels);
    for (const a of list){ const b = make('div', 'a'); b.dataset.act = 'app'; b.dataset.id = a.id; b.title = a.name; if (a.icon && a.icon.startsWith('data:image/')){ const i = new Image(); i.src = a.icon; i.draggable = false; b.append(i); } else b.append(make('u', '', (a.name || '?')[0].toUpperCase())); b.append(make('span', '', a.name)); p.append(b); }
    if (!list.length) p.append(make('p', 'no', 'Add shortcuts in settings')), p.style.gridTemplateColumns = 'auto';
  }

  let every = 0, hov = null;
  return {
    build(){ buildSong($('#np')); buildSongs($('#songs')); setSongs(tunes); buildTodo($('#todo')); buildFocus($('#focus')); buildApps($('#apps')); setSong(song); setFocus(foc); },
    song:setSong, songs:setSongs, loved, focus:setFocus, wave,
    set(cfg){ if (S.todo.on) setTodo((cfg && cfg.todo) || []); if (S.apps.on) setApps((cfg && cfg.apps) || []); },
    refresh(){ tint(); songTick(); focusTick(); clearInterval(every); every = 0; if (running && (S.np.on || S.focus.on)) every = setInterval(() => { if (S.np.on && song.state === 'playing') songTick(); if (S.focus.on && foc.on) focusTick(); }, 1000); },
    at(x, y){ const e = document.elementFromPoint(x * innerWidth, y * innerHeight); return e && e.closest('[data-act]'); },
    hover(e){ if (e === hov) return; if (hov) hov.classList.remove('hov'); hov = e; if (e) e.classList.add('hov'); },
    press(x, y){ const e = this.at(x, y); if (!e) return; const r = e.getBoundingClientRect(); e.classList.add('hit'); setTimeout(() => e.classList.remove('hit'), 180); toHost({ t:'act', act:e.dataset.act, id:e.dataset.id || '', v:Math.round((x * innerWidth - r.left) / r.width * 1000) / 1000 }); },
  };
})();
