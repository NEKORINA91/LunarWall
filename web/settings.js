const $ = s => document.querySelector(s), frame = $('iframe').contentWindow;
let cfg = {}, monitors = [], startup = false, key = 'all', tab = 'Picture', dur = 0, res = '';
let S, G;
const el = (tag, props = {}, ...kids) => { const e = Object.assign(document.createElement(tag), props); e.append(...kids); return e; };
const slot = () => globalOf(cfg).sameAll ? 'all' : key;
function load(){ G = globalOf(cfg); if (G.sameAll) key = 'all'; else if (!monitors.some(m => m.key === key)) key = (monitors[0] || {}).key || 'all'; S = sceneOf(cfg, slot()); }
const show = () => frame.postMessage({ t:'config', config:cfg, key:slot() }, '*');
let st; function save(){ cfg.global = G; cfg.scenes = cfg.scenes || {}; cfg.scenes[slot()] = S; cfg = JSON.parse(JSON.stringify(cfg)); G = globalOf(cfg); S = sceneOf(cfg, slot()); show(); clearTimeout(st); st = setTimeout(flush, 250); }
function flush(){ clearTimeout(st); st = 0; toHost({ t:'save', config:cfg }); }
addEventListener('pagehide', () => { if (st) flush(); });

/* controls: `o` returns the object that owns the value, so a control never holds a stale copy */
function range(label, o, k, min, max, unit = '%', step = 1){
  const out = el('output'), i = el('input', { type:'range', min, max, step, value:o()[k], ariaLabel:label }); const paint = () => { out.textContent = i.value + unit; i.style.setProperty('--f', (i.value - min) / (max - min) * 100 + '%'); };
  i.oninput = () => { o()[k] = +i.value; paint(); save(); }; i.ondblclick = () => { const d = k in DEFAULT_SCENE ? DEFAULT_SCENE[k] : null; if (typeof d === 'number'){ i.value = d; i.oninput(); } }; paint(); return el('label', { className:'r' }, label, i, out);
}
function toggle(label, get, set, note){ const i = el('input', { type:'checkbox', checked:get() }); i.onchange = () => set(i.checked); const t = el('span', {}, label); if (note) t.append(el('small', { textContent:note })); return el('label', { className:'r two' }, t, i); }
function choose(label, o, k, opts, after){ const s = el('select'); opts.forEach(([v, n]) => s.append(el('option', { value:v, textContent:n, selected:String(o()[k]) === String(v) }))); s.onchange = () => { o()[k] = typeof opts[0][0] === 'number' ? +s.value : s.value; save(); if (after) after(); }; return el('label', { className:'r' }, label, s); }
function color(o){
  const own = o().color[0] === '#', s = el('select', { ariaLabel:'Text color' }), c = el('input', { type:'color', value:own ? o().color : '#eaf2ff', ariaLabel:'Pick the text color', hidden:!own });
  [['auto','Automatic'],['match','Match wallpaper'],['shift','Slowly change'],['own','My color']].forEach(([v, n]) => s.append(el('option', { value:v, textContent:n, selected:own ? v === 'own' : v === o().color })));
  s.onchange = () => { o().color = s.value === 'own' ? c.value : s.value; c.hidden = s.value !== 'own'; save(); }; c.oninput = () => { o().color = c.value; save(); }; return el('div', { className:'r' }, 'Text color', el('div', { className:'col' }, s, c));
}
function tint(label, o, k, fallback){ const c = el('input', { type:'color', value:o()[k] === 'auto' ? fallback : o()[k], ariaLabel:label }), b = btn('Automatic', () => { o()[k] = 'auto'; save(); }); c.oninput = () => { o()[k] = c.value; save(); }; return el('div', { className:'r' }, label, el('div', { className:'col' }, c, b)); }
const looks = (o, panel) => [color(o), ...(panel ? [tint('Accent', o, 'accent', '#a9cdf5'), tint('Panel color', o, 'panelColor', '#0a1230'), range('Panel strength', o, 'panel', 0, 100), range('Round corners', o, 'radius', 0, 100)] : []), range('Glow', o, 'glow', 0, 100), range('Visibility', o, 'opacity', 15, 100)];
function enhance(){
  const e = () => S.enh, on = toggle('Enhance quality', () => S.enh.on, v => { S.enh.on = v; save(); draw(); }, 'Cleans, upscales and sharpens. Your file stays as it is.'); if (!S.enh.on) return sec('Enhance', on);
  const chips = el('div', { className:'chips' }); Object.entries(ENHANCE).forEach(([n, p]) => { const b = btn(n, () => { Object.assign(S.enh, p); save(); draw(); }); b.ariaPressed = Object.keys(p).every(k => p[k] === S.enh[k]); chips.append(b); });
  const cmp = btn('Hold to see the original', () => {}), say = on => frame.postMessage({ t:'compare', on }, '*'); cmp.onpointerdown = q => { cmp.setPointerCapture(q.pointerId); say(true); }; cmp.onpointerup = cmp.onpointercancel = () => say(false); cmp.onkeydown = q => { if (q.key === ' ') say(true); }; cmp.onkeyup = cmp.onblur = () => say(false);
  return sec('Enhance', on, chips, range('Sharpness', e, 'sharp', 0, 100), range('Depth', e, 'clarity', 0, 100), range('Clean up noise', e, 'clean', 0, 100), range('Richer color', e, 'vivid', 0, 100), cmp);
}
const sec = (title, ...k) => el('section', {}, el('h2', { textContent:title }), ...k);
const btn = (t, f) => { const b = el('button', { className:'btn', textContent:t }); b.onclick = f; return b; };
const time = s => `${s / 60 | 0}:${(s % 60).toFixed(1).padStart(4, '0')}`;

function pick(kind){ if (host) return toHost({ t:'pick', kind }); const i = el('input', { type:'file', accept:kind === 'video' ? 'video/*' : 'image/*' }); i.onchange = () => picked(kind, URL.createObjectURL(i.files[0]) + (/gif$/.test(i.files[0].type) ? '#gif' : '')); i.click(); }
function picked(kind, url){ if (kind === 'char'){ S.char.path = url; S.char.on = true; } else { if (S.type === 'scene') S.weather = { ...NO_WEATHER }; S.type = kind; S[kind] = url; if (kind === 'video'){ S.trimStart = S.trimEnd = 0; dur = 0; res = ''; } S.zoom = 100; } save(); draw(); }

function trim(){
  const bar = el('div', { id:'trim' }), zone = el('div', { className:'in' }), a = el('button', { className:'h', ariaLabel:'Start of the clip' }), b = el('button', { className:'h', ariaLabel:'End of the clip' }), tt = el('div', { className:'tt' }); bar.append(zone, a, b);
  const end = () => S.trimEnd || dur, paint = () => { const x = S.trimStart / dur * 100, y = end() / dur * 100; a.style.left = x + '%'; b.style.left = y + '%'; zone.style.left = x + '%'; zone.style.width = y - x + '%'; tt.textContent = ''; tt.append(el('span', { textContent:time(S.trimStart) }), el('span', { textContent:`plays ${(end() - S.trimStart).toFixed(1)} s` }), el('span', { textContent:time(end()) })); };
  const set = (first, v) => { v = Math.round(v * 10) / 10; if (first) S.trimStart = Math.max(0, Math.min(v, end() - .5)); else { S.trimEnd = Math.max(S.trimStart + .5, Math.min(v, dur)); if (S.trimEnd >= dur - .05) S.trimEnd = 0; } paint(); save(); frame.postMessage({ t:'seek', at:first ? S.trimStart : Math.max(S.trimStart, end() - 2) }, '*'); };
  [[a, true], [b, false]].forEach(([h, first]) => { h.onpointerdown = e => { h.setPointerCapture(e.pointerId); h.onpointermove = q => { const r = bar.getBoundingClientRect(); set(first, (q.clientX - r.left) / r.width * dur); }; h.onpointerup = h.onpointercancel = () => h.onpointermove = null; }; h.onkeydown = e => { const d = { ArrowLeft:-.1, ArrowRight:.1 }[e.key]; if (d) set(first, (first ? S.trimStart : end()) + d); }; });
  paint(); return [bar, tt];
}
const TABS = {
  Picture(){ const o = () => S, k = [];
    if (S.type === 'video'){
      const kids = dur ? trim() : [el('p', { className:'note', textContent:S.video ? 'Reading the video…' : 'No video chosen yet.' })]; if (res) kids.push(el('p', { className:'note', textContent:res }));
      k.push(sec('Trim', ...kids, toggle('Smooth loop', () => S.smoothLoop, v => { S.smoothLoop = v; save(); }, 'Fades the end into the start'), range('Speed', o, 'speed', 25, 200), range('Volume', o, 'volume', 0, 100)));
    }
    if (S.type !== 'scene') k.push(sec('Size and crop', choose('Fit', o, 'fit', [['cover','Fill the screen'],['contain','Show all of it'],['fill','Stretch']]), range('Zoom', o, 'zoom', 100, 300), range('Left / right', o, 'posX', 0, 100), range('Up / down', o, 'posY', 0, 100)));
    if (S.type === 'image' && isGif(S.image)) k.push(sec('GIF', range('Speed', o, 'speed', 25, 200)));
    if (S.type !== 'scene' && S[S.type]) k.unshift(enhance());
    k.push(sec('Colors', range('Brightness', o, 'bright', 30, 170), range('Contrast', o, 'contrast', 50, 150), range('Saturation', o, 'sat', 0, 200), range('Tint', o, 'hue', -180, 180, '°'), range('Blur', o, 'blur', 0, 100), range('Darken', o, 'dim', 0, 80), btn('Reset colors', () => { ['bright','contrast','sat','hue','blur','dim'].forEach(x => S[x] = DEFAULT_SCENE[x]); save(); draw(); })));
    return k; },
  Weather(){ const w = () => S.weather; return [ sec('Sky', range('Sunlight', w, 'sun', 0, 100), range('Mist', w, 'mist', 0, 100), range('Fog', w, 'fog', 0, 100)), sec('Falling', range('Rain', w, 'rain', 0, 100), range('Lightning', w, 'storm', 0, 100), range('Snow', w, 'snow', 0, 100), range('Sakura petals', w, 'petals', 0, 100), el('p', { className:'note', textContent:'Lightning needs some rain.' })), sec('Movement', range('Wind', () => S, 'wind', 0, 100), range('Follow mouse', () => S, 'parallax', 0, 100), btn('Clear all weather', () => { S.weather = { ...NO_WEATHER }; save(); draw(); })) ]; },
  Widgets(){
    const fonts = Object.entries(FONTS).map(([k, v]) => [k, v[1]]), W = (title, k, ...more) => { const o = () => S[k]; const on = toggle('Show', () => o().on, v => { o().on = v; save(); draw(); }); return sec(title, on, ...(o().on ? more : [])); };
    const c = () => S.clock, d = () => S.calendar, s = () => S.stats, h = () => S.char, T = (l, o, k) => toggle(l, () => o()[k], v => { o()[k] = v; save(); });
    const pals = el('div', { className:'pals' }); PALETTES.forEach(([n, t, a, p]) => { const b = el('button', { className:'pal', textContent:n }); b.style.setProperty('--t', t); b.style.setProperty('--a', a); b.style.setProperty('--p', p); b.onclick = () => { ['clock','calendar','stats'].forEach(k => Object.assign(S[k], { color:t, glow:Math.max(67, S[k].glow) }, k === 'clock' ? {} : { accent:a, panelColor:p, panel:Math.max(72, S[k].panel) })); save(); draw(); }; pals.append(b); });
    const reset = btn('Back to automatic', () => { ['clock','calendar','stats'].forEach(k => ['color','accent','panelColor','panel','radius','glow','opacity'].forEach(q => { if (q in DEFAULT_SCENE[k]) S[k][q] = DEFAULT_SCENE[k][q]; })); save(); draw(); }); reset.style.marginTop = '12px';
    return [ sec('Color themes', pals, reset), W('Clock', 'clock', range('Size', c, 'size', 40, 260), choose('Font', c, 'font', fonts), ...looks(c), T('24-hour time', c, 'h24'), T('Seconds', c, 'seconds'), T('Date', c, 'date')),
      W('Calendar', 'calendar', range('Size', d, 'size', 50, 220), choose('Font', d, 'font', fonts), ...looks(d, true), T('Week starts on Monday', d, 'monday')),
      W('PC monitor', 'stats', range('Size', s, 'size', 50, 220), choose('Font', s, 'font', fonts), ...looks(s, true)),
      sec('Character', el('p', { className:'note', textContent:'A see-through PNG that stands in the scene, behind the weather.' }), btn(S.char.path ? 'Change picture' : 'Choose picture', () => pick('char')), ...(S.char.path ? [toggle('Show', () => h().on, v => { h().on = v; save(); }), range('Size', h, 'size', 10, 160), range('Sway', h, 'sway', 0, 100)] : [])) ]; },
  System(){ const g = () => G, T = (l, k, n) => toggle(l, () => G[k], v => { G[k] = v; save(); }, n);
    return [ sec('Performance', choose('Frame rate', g, 'fps', [[15,'15 fps, lightest'],[24,'24 fps'],[30,'30 fps'],[60,'60 fps, smoothest']]), choose('Weather detail', g, 'scale', [[50,'50%, lightest'],[75,'75%'],[100,'100%, sharpest']]), el('p', { className:'note', textContent:'Frame rate affects weather and movement. Videos play at their own rate.' })),
      sec('Pausing', T('When a window covers it', 'pauseCovered', 'Each screen pauses separately'), T('When a game is full screen', 'pauseGame', 'Pauses every screen'), T('On battery', 'pauseBattery'), el('p', { className:'note', textContent:'Ctrl + Alt + F9 freezes or unfreezes it at any time.' })),
      sec('Screens and startup', toggle('Same wallpaper on every screen', () => G.sameAll, v => { const was = JSON.parse(JSON.stringify(S)); G.sameAll = v; cfg.global = G; cfg.scenes = cfg.scenes || {}; if (!v) monitors.forEach(m => cfg.scenes[m.key] = cfg.scenes[m.key] || JSON.parse(JSON.stringify(was))); load(); save(); draw(); }), toggle('Start with Windows', () => startup, v => { startup = v; toHost({ t:'startup', on:v }); })) ]; },
};
function draw(){
  const nav = $('nav'); nav.textContent = ''; Object.keys(TABS).forEach(n => { const b = el('button', { textContent:n, role:'tab', ariaSelected:n === tab }); b.onclick = () => { tab = n; $('#body').scrollTop = 0; draw(); }; nav.append(b); });
  const y = $('#body').scrollTop; $('#body').replaceChildren(...TABS[tab]()); $('#body').scrollTop = y; shelf();
  const m = $('#mon'); m.hidden = G.sameAll || monitors.length < 2; m.replaceChildren(...monitors.map((x, i) => el('option', { value:x.key, textContent:`Screen ${i + 1}, ${x.w} × ${x.h}${x.primary ? ' (main)' : ''}`, selected:x.key === key }))); m.onchange = () => { if (st) flush(); key = m.value; dur = 0; load(); show(); draw(); };
}
const thumbs = {};
function shelf(){
  const s = $('#shelf'); if (!s.children.length){
    SCENES.forEach(x => { const c = el('canvas', { width:240, height:150 }), b = el('button', { className:'card' }, c, x.name); b.dataset.id = x.id; b.onclick = () => { S.type = 'scene'; S.scene = x.id; S.weather = { ...NO_WEATHER, ...x.weather }; save(); draw(); }; s.append(b); const g = c.getContext('2d'), t = document.createElement('canvas'); for (let i = 0; i < 3; i++){ Paint(t, x.id, i, 480, 300); g.drawImage(t, 0, 0, 240, 150); } });
    [['video','My video','Choose'],['image','Photo or GIF','Choose']].forEach(([k, n]) => { const b = el('button', { className:'card' }, el('span', { className:'add' }), n); b.dataset.id = k; b.onclick = () => { if (S[k] && S.type !== k){ S.type = k; save(); draw(); } else pick(k); }; s.append(b); });
  }
  [...s.children].forEach(b => { const id = b.dataset.id; b.ariaPressed = S.type === 'scene' ? id === S.scene : id === S.type; const a = b.querySelector('.add'); if (a) a.textContent = !S[id] ? 'Choose' : S.type === id ? 'Change' : 'Use'; });
}
addEventListener('message', e => { if (e.source !== frame) return; const m = e.data; if (m.t === 'ready') show(); if (m.t === 'moved'){ S[m.id].x = m.x; S[m.id].y = m.y; save(); } if (m.t === 'duration'){ const nr = `${m.w} × ${m.h}` + (m.h > 1440 ? '. That is bigger than your screen needs, so a 1080p version would run lighter.' : ''); if (dur !== m.d || res !== nr){ dur = m.d; res = nr; if (tab === 'Picture') draw(); } } });
if (host) host.addEventListener('message', e => { const m = typeof e.data === 'string' ? JSON.parse(e.data) : e.data; if (m.t === 'init'){ cfg = m.config || {}; monitors = m.monitors || []; startup = m.startup; load(); show(); draw(); } if (m.t === 'picked') picked(m.kind, m.url); });
load(); draw(); toHost({ t:'ready' });
