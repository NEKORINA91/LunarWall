const $ = s => document.querySelector(s), frame = $('iframe').contentWindow;
let cfg = {}, monitors = [], startup = false, pcFonts = [], key = 'all', tab = 'Picture', dur = 0, res = '';
let songs = { t:'songs', track:false, hot:[], hearts:[] }, S, G, check = null, link = 'off', linkBuiltIn = false, version = WEB_VERSION, sound = '', heard = 0;
function soundText(){ return !host ? '' : sound.startsWith('error') ? "Can't listen to your sound output: " + sound.slice(7) : Date.now() - heard < 1500 ? 'Hearing your music now.' : sound === 'listening' ? 'Listening. Play a song on this PC.' : 'Starting to listen…'; }
setInterval(() => { const n = document.getElementById('sound'); if (n) n.textContent = soundText(); }, 500);
const el = (tag, props = {}, ...kids) => { const e = Object.assign(document.createElement(tag), props); e.append(...kids); return e; };
const slot = () => globalOf(cfg).sameAll ? 'all' : key;
function load(){ G = globalOf(cfg); if (G.sameAll) key = 'all'; else if (!monitors.some(m => m.key === key)) key = (monitors[0] || {}).key || 'all'; S = sceneOf(cfg, slot()); }
const show = () => frame.postMessage({ t:'config', config:{ global:cfg.global, scenes:cfg.scenes, todo:cfg.todo, apps:cfg.apps, mini:cfg.mini }, key:slot() }, '*');
const wallsOnly = (scene, widgetsFrom) => { const n = copy(scene); WIDGETS.forEach(k => { if (widgetsFrom && widgetsFrom[k]) n[k] = copy(widgetsFrom[k]); else delete n[k]; }); return n; };   // with separate screens, widgets belong to the screen
const num = m => m.n || monitors.indexOf(m) + 1, byNum = () => [...monitors].sort((a, b) => num(a) - num(b));
const saves = () => cfg.saves || (cfg.saves = []), copy = o => JSON.parse(JSON.stringify(o));
function keep(name){ const id = 's' + Date.now().toString(36) + Math.floor(Math.random() * 1e4); S.save = id; saves().push({ id, name, scene:copy(S), thumb:'' }); }
function nameOf(u){ let n = 'My wallpaper'; if (!u.startsWith('blob:')) try { n = decodeURIComponent(u.split('/').pop()).replace(/\.[^.]+$/, ''); } catch {} return n.slice(0, 40); }
// A video or photo chosen before saving existed, or from the tray, joins the saved list too
function adopt(){ if (S.type !== 'scene' && S[S.type] && !saves().some(x => x.id === S.save)){ keep(nameOf(S[S.type])); return true; } }
let st; function save(){ cfg.global = G; cfg.scenes = cfg.scenes || {}; cfg.scenes[slot()] = S; const mine = saves().find(x => x.id === S.save); if (mine) mine.scene = G.sameAll ? copy(S) : wallsOnly(S, mine.scene); cfg = JSON.parse(JSON.stringify(cfg)); G = globalOf(cfg); S = sceneOf(cfg, slot()); show(); clearTimeout(st); st = setTimeout(flush, 250); }
function flush(){ clearTimeout(st); st = 0; toHost({ t:'save', config:cfg }); }
addEventListener('pagehide', () => { if (st) flush(); });

/* controls: `o` returns the object that owns the value, so a control never holds a stale copy */
function range(label, o, k, min, max, unit = '%', step = 1){
  const out = el('output'), i = el('input', { type:'range', min, max, step, value:o()[k], ariaLabel:label }); const paint = () => { out.textContent = i.value + unit; i.style.setProperty('--f', (i.value - min) / (max - min) * 100 + '%'); };
  i.oninput = () => { o()[k] = +i.value; paint(); save(); }; i.ondblclick = () => { const d = k in DEFAULT_SCENE ? DEFAULT_SCENE[k] : null; if (typeof d === 'number'){ i.value = d; i.oninput(); } }; paint(); return el('label', { className:'r' }, label, i, out);
}
function toggle(label, get, set, note){ const i = el('input', { type:'checkbox', checked:get() }); i.onchange = () => set(i.checked); const t = el('span', {}, label); if (note) t.append(el('small', { textContent:note })); return el('label', { className:'r two' }, t, i); }
function choose(label, o, k, opts, after){ const s = el('select'); opts.forEach(([v, n]) => { const q = el('option', { value:v, textContent:n, selected:String(o()[k]) === String(v) }); if (k === 'font') q.style.fontFamily = fontOf(v); s.append(q); }); s.onchange = () => { o()[k] = typeof opts[0][0] === 'number' ? +s.value : s.value; save(); if (after) after(); }; return el('label', { className:'r' }, label, s); }
function color(o, label = 'Text color'){
  const own = o().color[0] === '#', s = el('select', { ariaLabel:'Text color' }), c = el('input', { type:'color', value:own ? o().color : '#eaf2ff', ariaLabel:'Pick the text color', hidden:!own });
  [['auto','Automatic'],['match','Match wallpaper'],['shift','Slowly change'],['own','My color']].forEach(([v, n]) => s.append(el('option', { value:v, textContent:n, selected:own ? v === 'own' : v === o().color })));
  s.onchange = () => { o().color = s.value === 'own' ? c.value : s.value; c.hidden = s.value !== 'own'; save(); }; c.oninput = () => { o().color = c.value; save(); }; return el('div', { className:'r' }, label, el('div', { className:'col' }, s, c));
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
function picked(kind, url){ if (kind === 'viz'){ S.viz.pic = url; if (S.viz.style !== 'picture' && S.viz.style !== 'ring'){ S.viz.style = 'ring'; [S.viz.x, S.viz.y] = VIZ_SPOT.ring; } } else if (kind === 'char'){ S.char.path = url; S.char.on = true; } else { if (S.type === 'scene') S.weather = { ...NO_WEATHER }; S.type = kind; S[kind] = url; dur = 0; res = ''; ['trimStart','trimEnd','fit','zoom','posX','posY','speed','bright','contrast','sat','hue','blur','dim'].forEach(k => S[k] = DEFAULT_SCENE[k]); keep(nameOf(url)); } save(); draw(); }

function trim(){
  const bar = el('div', { id:'trim' }), zone = el('div', { className:'in' }), a = el('button', { className:'h', ariaLabel:'Start of the clip' }), b = el('button', { className:'h', ariaLabel:'End of the clip' }), tt = el('div', { className:'tt' }); bar.append(zone, a, b);
  const end = () => S.trimEnd || dur, paint = () => { const x = S.trimStart / dur * 100, y = end() / dur * 100; a.style.left = x + '%'; b.style.left = y + '%'; zone.style.left = x + '%'; zone.style.width = y - x + '%'; tt.textContent = ''; tt.append(el('span', { textContent:time(S.trimStart) }), el('span', { textContent:`plays ${(end() - S.trimStart).toFixed(1)} s` }), el('span', { textContent:time(end()) })); };
  const set = (first, v) => { v = Math.round(v * 10) / 10; if (first) S.trimStart = Math.max(0, Math.min(v, end() - .5)); else { S.trimEnd = Math.max(S.trimStart + .5, Math.min(v, dur)); if (S.trimEnd >= dur - .05) S.trimEnd = 0; } paint(); save(); frame.postMessage({ t:'seek', at:first ? S.trimStart : Math.max(S.trimStart, end() - 2) }, '*'); };
  [[a, true], [b, false]].forEach(([h, first]) => { h.onpointerdown = e => { h.setPointerCapture(e.pointerId); h.onpointermove = q => { const r = bar.getBoundingClientRect(); set(first, (q.clientX - r.left) / r.width * dur); }; h.onpointerup = h.onpointercancel = () => h.onpointermove = null; }; h.onkeydown = e => { const d = { ArrowLeft:-.1, ArrowRight:.1 }[e.key]; if (d) set(first, (first ? S.trimStart : end()) + d); }; });
  paint(); return [bar, tt];
}
function ripplePart(){
  const r = () => S.ripple, on = toggle('Water ripples', () => S.ripple.on, v => { S.ripple.on = v; save(); draw(); }, 'Move over the empty desktop to touch the water. Try it in the preview.');
  return sec('Water', on, ...(S.ripple.on ? [range('Strength', r, 'power', 10, 100), range('Keeps moving', r, 'last', 0, 100)] : []), ...(S.ripple.on && S.glass.on ? [el('p', { className:'note', textContent:'The water rests while Foggy window is on.' })] : []));
}
function glassPart(){
  const g = () => S.glass, on = toggle('Foggy window', () => S.glass.on, v => { S.glass.on = v; save(); draw(); }, 'Puts wet, fogged glass in front of the wallpaper'); if (!S.glass.on) return sec('Glass', on);
  return sec('Glass', on, range('Fog on glass', g, 'fog', 0, 100), range('Moisture', g, 'drops', 0, 100), toggle('Wipe with the mouse', () => S.glass.wipe, v => { S.glass.wipe = v; save(); draw(); }, 'Move over the empty desktop to clear it. Try it in the preview.'), ...(S.glass.wipe ? [range('Fogs up again in', g, 'refog', 5, 300, ' s', 5)] : []));
}
// For things kept once for the whole app (tasks, shortcuts, focus times), not per wallpaper
const keepApp = again => { cfg = copy(cfg); show(); clearTimeout(st); st = setTimeout(flush, 250); if (again) draw(); };
const widget = (title, k, note, ...more) => { const o = () => S[k]; return sec(title, toggle('Show', () => o().on, v => { o().on = v; save(); draw(); }, note), ...(o().on ? more : [])); };
const styleOf = k => { const o = () => S[k]; return [range('Size', o, 'size', 40, 220), choose('Font', o, 'font', allFonts()), ...looks(o, true)]; };
const allFonts = () => [...Object.entries(FONTS).map(([k, v]) => [k, v[1]]), ...pcFonts.map(n => ['pc:' + n, n + ' (on this PC)'])];
const folded = (t, k) => { const d = el('details', { open:!!folded.open[k] }, el('summary', { textContent:t }), ...styleOf(k)); d.ontoggle = () => folded.open[k] = d.open; return d; }; folded.open = {};
function todoPart(){
  const l = cfg.todo || [], i = el('input', { className:'txt', maxLength:120, placeholder:'New task', ariaLabel:'New task' }), add = () => { const t = i.value.trim(); if (!t || l.length >= 50) return; cfg.todo = [...l, { id:'i' + Date.now().toString(36), text:t, done:false }]; keepApp(true); const n = document.querySelector('[aria-label="New task"]'); if (n) n.focus(); }; i.onkeydown = e => { if (e.key === 'Enter') add(); };
  const rows = l.map((t, k) => { const c = el('input', { type:'checkbox', checked:t.done, ariaLabel:'Done' }), n = el('input', { className:'txt', value:t.text, maxLength:120, ariaLabel:'Task' }), x = btn('×', () => { cfg.todo = l.filter(q => q !== t); keepApp(true); }); x.ariaLabel = 'Remove ' + t.text; c.onchange = () => { cfg.todo[k].done = c.checked; keepApp(); }; n.onchange = () => { cfg.todo[k].text = n.value.trim() || t.text; keepApp(); }; return el('div', { className:'row' }, c, n, x); });
  return widget('To-do list', 'todo', 'Tick tasks off right on your desktop', el('div', { className:'add' }, i, btn('Add', add)), ...rows, folded('Look', 'todo'));
}
function focusPart(){
  const f = () => cfg.focus, r = (l, k, a, b, u) => { const e = range(l, f, k, a, b, u), i = e.querySelector('input'), o = i.oninput; i.oninput = () => { o(); keepApp(); }; return e; }; cfg.focus = merge(DEFAULT_FOCUS, cfg.focus);
  return widget('Focus timer', 'focus', 'Work in rounds with breaks between them', r('Focus', 'work', 5, 90, ' min'), r('Short break', 'rest', 1, 30, ' min'), r('Long break', 'long', 5, 60, ' min'), r('Rounds', 'rounds', 1, 8, ''), toggle('Start the next part by itself', () => cfg.focus.auto, v => { cfg.focus.auto = v; keepApp(); }), toggle('Sound when time is up', () => cfg.focus.sound, v => { cfg.focus.sound = v; keepApp(); }), folded('Look', 'focus'));
}
function appsPart(){
  const l = cfg.apps || [], ask = (kind, id) => { flush(); toHost({ t:'pick', kind, id }); };
  const rows = l.map((a, k) => { const n = el('input', { className:'txt', value:a.name, maxLength:24, ariaLabel:'Shortcut name' }), up = btn('↑', () => { if (k){ cfg.apps = [...l]; [cfg.apps[k - 1], cfg.apps[k]] = [l[k], l[k - 1]]; keepApp(true); } }), x = btn('×', () => { cfg.apps = l.filter(q => q !== a); keepApp(true); }), i = btn('', () => ask('icon', a.id)); up.ariaLabel = 'Move up'; x.ariaLabel = 'Remove ' + a.name; i.ariaLabel = i.title = 'Use my own PNG'; i.append(a.icon ? el('img', { src:a.icon, alt:'' }) : el('u', { textContent:a.name[0] || '?' })); n.onchange = () => { cfg.apps[k].name = n.value.trim() || a.name; keepApp(); }; return el('div', { className:'row' }, i, n, up, x); });
  return widget('Shortcuts', 'apps', 'Open games and apps from your wallpaper', ...rows, btn('Add an app or game', () => ask('app', '')), el('p', { className:'note', textContent:'Press a picture to swap it for your own PNG.' }), range('Per row', () => S.apps, 'cols', 1, 12, ''), toggle('Show names', () => S.apps.labels, v => { S.apps.labels = v; save(); }), folded('Look', 'apps'));
}
const appOf = (k, d) => cfg[k] = merge(d, cfg[k]);
const pinned = () => !!(cfg.mini && cfg.mini.on), spot = v => { appOf('mini', DEFAULT_MINI); cfg.mini.on = v === 'top'; if (v !== 'top') S.np.on = v === 'wall'; save(); draw(); };
function songPart(){
  appOf('mini', DEFAULT_MINI); const m = () => cfg.mini, at = pinned() ? 'top' : S.np.on ? 'wall' : 'off', s = el('select', { ariaLabel:'Where the music player is' }), note = t => el('p', { className:'note', textContent:t }), r = (...a) => { const e = range(...a), i = e.querySelector('input'), o = i.oninput; i.oninput = () => { o(); keepApp(); }; return e; };
  [['off','Off'],['wall','On the wallpaper'],['top','On top of my windows']].forEach(([v, n]) => s.append(el('option', { value:v, textContent:n, selected:v === at }))); s.onchange = () => spot(s.value);
  return sec('Music player', el('label', { className:'r' }, 'Show it', s), ...(at === 'top' ? [r('Size', m, 'size', 70, 180), r('See-through', m, 'see', 0, 75), note('Press the speaker to change only the volume of the app playing your music. In a browser, that means all its tabs.'), note('Drag it anywhere, even to another screen. It hides over games and full-screen videos, and in stream mode.')] : at === 'wall' ? [note('The colors follow each cover. Pick an accent to use your own.'), folded('Look', 'np')] : []), ...(at === 'off' ? [] : [toggle('Songs only', () => m().songs, v => { m().songs = v; keepApp(); }, 'Leaves out videos over 15 minutes, and video editors like Clipchamp')]), note('Works with Spotify, YouTube and more. Ctrl + Alt + F7 moves it to the top of your windows and back.'));
}
function moonPart(){
  appOf('moon', DEFAULT_MOON); const m = () => cfg.moon;
  return sec('Moon button', toggle('Keep a little moon on screen', () => m().on, v => { m().on = v; keepApp(true); }, 'Press it for brightness, volume and quick switches. Drag it anywhere.'), ...(m().on ? [toggle('Use soft dimming on monitors', () => m().soft, v => { m().soft = v; keepApp(); }, 'Turn this on if a slider moves but the monitor stays the same')] : []), el('p', { className:'note', textContent:'Ctrl + Alt + F6 opens it. "Soft" means the monitor or its adapter doesn\'t take commands, so the picture is made darker instead. It hides over games.' }));
}
const LINK = { off:'', noid:'Paste the Application ID to connect.', waiting:'Waiting for the Discord app to open on this PC.', bad:"Discord doesn't know that ID. Check it and paste it again.", on:'Connected. Play a song and look at your profile.' };
function discordPart(){
  appOf('discord', DEFAULT_DISCORD); const d = () => cfg.discord, id = el('input', { className:'txt', value:d().id, maxLength:24, inputMode:'numeric', placeholder:'Application ID', ariaLabel:'Discord Application ID', spellcheck:false }); id.style.margin = '8px 0 2px'; id.onchange = () => { d().id = id.value = id.value.replace(/\D/g, ''); keepApp(); };
  return sec('Discord', toggle('Show my music on Discord', () => d().on, v => { d().on = v; if (!v) link = 'off'; keepApp(true); }, 'Adds "Listening to" with the song to your profile'), ...(d().on ? [...(linkBuiltIn ? [] : [id]), el('p', { className:'note', id:'link', textContent:LINK[link] })] : []),
    el('p', { className:'note', textContent:"People who can see your Discord profile will see the title and artist. Short browser videos can show up too, because Windows doesn't say what is music. Livestreams and anything over 15 minutes stay private." }));
}
function songsPart(){
  const say = (act, id = '', on = false) => toHost({ t:'song', act, id, on }), row = (s, hot) => {
    const play = btn(s.name, () => say('open', s.id)), x = btn('×', () => say(hot ? 'forget' : 'remove', s.id)), h = btn(s.loved ? '♥' : '♡', () => say('love', s.id)); play.className = 'txt song'; play.title = 'Find it on YouTube'; if (s.artist) play.append(el('small', { textContent:s.artist })); x.ariaLabel = 'Remove ' + s.name; h.ariaLabel = 'Keep ' + s.name; h.disabled = s.loved;
    return el('div', { className:'row tune' }, play, ...(hot ? [h] : []), x); };
  return [sec('Songs you love', el('p', { className:'note', textContent:'Press the heart on the now playing card, or Ctrl + Alt + F8 from anywhere, even in a game. Press a song here to find it on YouTube.' }), ...(songs.hearts.length ? songs.hearts.map(s => row(s)) : [el('p', { className:'note', textContent:'Nothing here yet.' })])),
    sec('Obsessed right now', toggle('Notice what I play a lot', () => songs.track, v => say('track', '', v), 'Songs played 3 times in a week show up here, then fade away'), ...(songs.track || songs.hot.length ? [...songs.hot.map(s => row(s, true)), ...(songs.hot.length ? [] : [el('p', { className:'note', textContent:'Just play music as usual. The first ones appear after 3 plays.' })]), btn('Forget what I played', () => say('clear'))] : []), el('p', { className:'note', textContent:'Both lists stay on this PC. Short videos can count too, because Windows only shares a title.' })),
    widget('Songs on your desktop', 'songs', 'Both lists as a widget you can click', folded('Look', 'songs'))];
}
function meterPart(){
  const c = check, box = (n, v) => el('div', {}, el('b', { textContent:v }), n), k = [el('p', { className:'note', textContent:'Closes this window, watches your wallpaper for 20 seconds, then opens again with the result. Leave the desktop showing.' }), btn('Check now', () => { flush(); toHost({ t:'check' }); })];
  if (c && !c.ok) k.unshift(el('p', { textContent:'The wallpaper was paused, so there was nothing to measure. Try again with the desktop showing.' }));
  else if (c){ const level = c.cpu > 8 || c.gpu > 35 ? 2 : c.cpu > 3 || c.gpu > 15 ? 1 : 0, tips = [S.glass.on && 'lower Moisture or turn off the foggy window', S.enh.on && S.type !== 'scene' && 'turn off Enhance', S.type === 'video' && 'use a 1080p video', G.fps > 30 && 'set the frame rate to 30', G.scale > 75 && 'set weather detail to 75%', S.viz.on && 'turn off the visualizer glow'].filter(Boolean);
    k.unshift(el('p', { textContent:['Light. Nothing to worry about.', 'Medium. Fine for daily use, and it still pauses for games.', 'Heavy for a wallpaper.'][level] + (level && tips.length ? ' To ease it, ' + tips.slice(0, 2).join(', or ') + '.' : '') }), el('div', { className:'meter' }, box('Processor', c.cpu.toFixed(1) + '%'), box('Graphics', c.gpu < 0 ? 'Unknown' : c.gpu.toFixed(1) + '%'), box('Memory', Math.round(c.ram) + ' MB'))); }
  return sec('Performance check', ...k);
}
/* ---------- screens ---------- */
const scrOf = k => G.screens[k] || (G.screens[k] = {});
function split(){ const was = copy(S); G.sameAll = false; cfg.global = G; cfg.scenes = cfg.scenes || {}; monitors.forEach(m => cfg.scenes[m.key] = cfg.scenes[m.key] || copy(was)); }
function useScreen(k){ if (st) flush(); if (G.sameAll) split(); key = k; dur = 0; res = ''; load(); save(); draw(); }
function setSame(on){ const was = copy(S); if (on){ G.sameAll = true; cfg.global = G; cfg.scenes = cfg.scenes || {}; cfg.scenes.all = was; } else split(); dur = 0; load(); save(); draw(); }
function useWall(id){ if (id.startsWith('scene:')){ const x = SCENES.find(q => q.id === id.slice(6)); S.save = ''; S.type = 'scene'; S.scene = x.id; S.weather = { ...NO_WEATHER, ...x.weather }; } else { const x = saves().find(q => q.id === id), was = S; S = merge(DEFAULT_SCENE, G.sameAll ? copy(x.scene) : wallsOnly(x.scene, was)); S.save = id; dur = 0; res = ''; } save(); draw(); }
function screenMap(){
  const L = Math.min(...monitors.map(m => m.x || 0)), T = Math.min(...monitors.map(m => m.y || 0)), W = Math.max(...monitors.map(m => (m.x || 0) + m.w)) - L, H = Math.max(...monitors.map(m => (m.y || 0) + m.h)) - T, map = el('div', { className:'map' }); map.style.cssText = `aspect-ratio:${W}/${H};width:min(100%, ${Math.round(210 * W / H)}px)`;
  byNum().forEach(m => {
    const s = sceneOf(cfg, m.key), off = scrOf(m.key).off, sv = saves().find(x => x.id === s.save), b = el('button', { className:'scr' + (off ? ' off' : ''), ariaPressed:G.sameAll || m.key === key, ariaLabel:`Screen ${num(m)}, ${m.w} by ${m.h}${m.primary ? ', main' : ''}${off ? ', off' : ''}` }, el('b', { textContent:num(m) }), el('span', { textContent:off ? 'Off' : `${m.w} × ${m.h}` }), ...(m.primary && !off ? [el('span', { textContent:'Main' })] : []));
    const pic = s.type === 'scene' ? photoOf(s.scene) + '-small.jpg' : sv && sv.thumb; if (pic) b.style.backgroundImage = `url("${pic}")`; b.style.left = `calc(${((m.x || 0) - L) / W * 100}% + 3px)`; b.style.top = `calc(${((m.y || 0) - T) / H * 100}% + 3px)`; b.style.width = `calc(${m.w / W * 100}% - 6px)`; b.style.height = `calc(${m.h / H * 100}% - 6px)`; b.onclick = () => useScreen(m.key); map.append(b); });
  return map;
}
const CHIPS = [['clock','Clock'],['calendar','Calendar'],['stats','PC monitor'],['viz','Visualizer'],['np','Now playing'],['songs','My songs'],['todo','To-do list'],['focus','Focus timer'],['apps','Shortcuts']];
const allWalls = () => [...SCENES.map(x => ['scene:' + x.id, x.name]), ...saves().map(x => [x.id, x.name])];
// Which graphics chip is really drawing. The web engine uses one chip for everything, so asking here answers for the wallpaper too.
let chips = null, chipSet = ''; const chipNow = (() => { try { const g = document.createElement('canvas').getContext('webgl'), x = g.getExtension('WEBGL_debug_renderer_info'), n = String(g.getParameter(x ? x.UNMASKED_RENDERER_WEBGL : g.RENDERER)); g.getExtension('WEBGL_lose_context').loseContext(); const m = n.match(/^ANGLE \([^,]*, (.*?)(?: \(0x[^)]*\))? (?:Direct3D|OpenGL|Vulkan)/); return m ? m[1] : n.replace(/^ANGLE \(|\)$/g, ''); } catch { return ''; } })();
function gpuPart(){
  const now = chipNow && el('p', { className:'note', textContent:'Drawing with: ' + chipNow });
  if (!chips) return sec('Graphics chip', ...(now ? [now] : []), el('p', { className:'note', textContent:'This PC has one graphics chip, so there is nothing to choose.' }));
  const again = btn('Restart Lunar Wall to use it', () => { flush(); again.disabled = true; toHost({ t:'restart' }); }); again.classList.add('go'); again.hidden = G.gpu === chipSet;
  return sec('Graphics chip', ...(now ? [now] : []), choose('Use', () => G, 'gpu', [['','Automatic'],['save','Save battery: ' + chips.save],['fast','Fastest: ' + chips.fast]], () => { again.hidden = G.gpu === chipSet; }), again, el('p', { className:'note', textContent:'On a laptop, the battery-saving chip is enough for wallpapers. A monitor plugged into the fast chip can still keep that one a little busy.' }));
}
const TABS = {
  Screens(){
    const me = monitors.find(m => m.key === key), id = btn('Show the numbers', () => toHost({ t:'identify' })), top = sec('Your screens', screenMap(), el('div', { className:'chips' }, id), toggle('Same on every screen', () => G.sameAll, setSame), el('p', { className:'note', textContent:G.sameAll ? 'Press a screen to give it its own wallpaper, effects and widgets.' : 'Press a screen to choose what is on it. Every tab then changes only that screen.' })); if (G.sameAll || !me) return [top];
    const n = num(me), x = scrOf(key), now = S.save || 'scene:' + S.scene, walls = allWalls(), chips = el('div', { className:'chips' }), others = byNum().filter(m => m.key !== key), pick = el('select', { ariaLabel:'Wallpaper' }); if (!walls.some(w => w[0] === now)) walls.unshift([now, 'Current picture']); walls.forEach(([v, t]) => pick.append(el('option', { value:v, textContent:t, selected:v === now }))); pick.onchange = () => useWall(pick.value);
    CHIPS.forEach(([k, t]) => { const on = S[k].on && !(k === 'np' && pinned()), b = btn(t, () => { if (k === 'np' && pinned()) cfg.mini.on = false; S[k].on = !on; save(); draw(); }); b.ariaPressed = on; chips.append(b); });
    const off = toggle('Use this screen', () => !x.off, v => { scrOf(key).off = !v; save(); draw(); }, 'Off shows your normal Windows wallpaper there'); if (x.off) return [top, sec('Screen ' + n, off)];
    return [top, sec('Screen ' + n, off, el('label', { className:'r' }, 'Wallpaper', pick), ...(G.cycle.on ? [toggle('Change by itself', () => x.cycle !== false, v => { scrOf(key).cycle = v; save(); }, 'Follows the Cycle tab')] : [])),
      sec('Widgets on screen ' + n, chips, el('p', { className:'note', textContent:'Drag them in the preview to place them. They stay on this screen when its wallpaper changes.' })),
      sec('Copy this setup', el('div', { className:'chips' }, ...others.map(m => { const b = btn('To screen ' + num(m), () => { cfg.scenes[m.key] = copy(S); save(); draw(); }); return b; })), el('p', { className:'note', textContent:'Replaces the wallpaper, effects and widgets on that screen.' }))]; },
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
  Weather(){ const w = () => S.weather; return [ sec('Sky', range('Sunlight', w, 'sun', 0, 100), range('Mist', w, 'mist', 0, 100), range('Fog', w, 'fog', 0, 100)), sec('Falling', range('Rain', w, 'rain', 0, 100), range('Lightning', w, 'storm', 0, 100), range('Snow', w, 'snow', 0, 100), range('Sakura petals', w, 'petals', 0, 100), range('Autumn leaves', w, 'leaves', 0, 100), el('p', { className:'note', textContent:'Lightning needs some rain.' })), sec('Movement', range('Wind', () => S, 'wind', 0, 100), range('Follow mouse', () => S, 'parallax', 0, 100)), ripplePart(), glassPart(), sec('Reset', btn('Clear all weather', () => { S.weather = { ...NO_WEATHER }; save(); draw(); })) ]; },
  Widgets(){
    const fonts = [...Object.entries(FONTS).map(([k, v]) => [k, v[1]]), ...pcFonts.map(n => ['pc:' + n, n + ' (on this PC)'])], W = (title, k, ...more) => { const o = () => S[k]; const on = toggle('Show', () => o().on, v => { o().on = v; save(); draw(); }); return sec(title, on, ...(o().on ? more : [])); };
    const c = () => S.clock, d = () => S.calendar, s = () => S.stats, h = () => S.char, T = (l, o, k) => toggle(l, () => o()[k], v => { o()[k] = v; save(); });
    const pals = el('div', { className:'pals' }); PALETTES.forEach(([n, t, a, p]) => { const b = el('button', { className:'pal', textContent:n }); b.style.setProperty('--t', t); b.style.setProperty('--a', a); b.style.setProperty('--p', p); b.onclick = () => { WIDGETS.forEach(k => Object.assign(S[k], { color:t, glow:Math.max(67, S[k].glow) }, k === 'clock' ? {} : k === 'np' ? { accent:'auto', panelColor:p } : k === 'viz' ? { accent:a } : { accent:a, panelColor:p, panel:Math.max(72, S[k].panel) })); save(); draw(); }; pals.append(b); });
    const reset = btn('Back to automatic', () => { WIDGETS.forEach(k => ['color','accent','panelColor','panel','radius','glow','opacity'].forEach(q => { if (q in DEFAULT_SCENE[k]) S[k][q] = DEFAULT_SCENE[k][q]; })); save(); draw(); }); reset.style.marginTop = '12px';
    const every = btn('Use these widgets on every saved wallpaper', () => { saves().forEach(x => WIDGETS.forEach(k => x.scene[k] = copy(S[k]))); save(); every.textContent = 'Done'; every.disabled = true; });
    return [ sec('Color themes', pals, reset), ...(saves().length > 1 && G.sameAll ? [sec('Saved wallpapers', el('p', { className:'note', textContent:'Each saved wallpaper remembers its own widgets.' }), every)] : []), W('Clock', 'clock', range('Size', c, 'size', 40, 260), choose('Font', c, 'font', fonts), ...looks(c), T('24-hour time', c, 'h24'), T('Seconds', c, 'seconds'), T('Date', c, 'date')),
      W('Calendar', 'calendar', range('Size', d, 'size', 50, 220), choose('Font', d, 'font', fonts), ...looks(d, true), T('Week starts on Monday', d, 'monday')),
      W('PC monitor', 'stats', T('Show what Lunar Wall uses', s, 'own'), range('Size', s, 'size', 50, 220), choose('Font', s, 'font', fonts), ...looks(s, true)),
      sec('Character', el('p', { className:'note', textContent:'A see-through PNG that stands in the scene, behind the weather.' }), btn(S.char.path ? 'Change picture' : 'Choose picture', () => pick('char')), ...(S.char.path ? [toggle('Show', () => h().on, v => { h().on = v; save(); }), range('Size', h, 'size', 10, 160), range('Sway', h, 'sway', 0, 100)] : [])) ]; },
  Music(){
    const v = () => S.viz, on = toggle('Music visualizer', () => S.viz.on, x => { S.viz.on = x; save(); draw(); }, 'Moves with whatever your PC is playing'); if (!S.viz.on) return [songPart(), discordPart(), ...songsPart(), sec('Music', on, el('p', { className:'note', textContent:'It only measures how loud each note is. Nothing is recorded, and the microphone is never used.' }))];
    return [songPart(), discordPart(), ...songsPart(), sec('Music', on, el('p', { className:'note', id:'sound', textContent:soundText() }), choose('Style', v, 'style', [['ring','Ring'],['picture','Picture only'],['bars','Bars'],['mirror','Mirror'],['wave','Wave']], () => { [S.viz.x, S.viz.y] = VIZ_SPOT[S.viz.style]; save(); }), range('Size', v, 'size', 30, 200), range('Strength', v, 'power', 10, 100), range('Pulse on beats', v, 'pulse', 0, 100), el('p', { className:'note', textContent:'Play a song to see it move, and drag it in the preview to place it.' })),
      sec('Your picture', el('p', { className:'note', textContent:'Pick any PNG, like your logo or character. It sits in the ring and bounces on the beat.' }), el('div', { className:'chips' }, btn(S.viz.pic ? 'Change PNG' : 'Choose PNG', () => pick('viz')), ...(S.viz.pic ? [btn('Remove', () => { S.viz.pic = ''; if (S.viz.style === 'picture') S.viz.style = 'ring'; save(); draw(); })] : [])), ...(S.viz.pic ? [range('Picture size', v, 'picSize', 30, 200), toggle('Cut to a circle', () => S.viz.picRound, x => { S.viz.picRound = x; save(); })] : [])),
      sec('Colors', color(v, 'Color'), tint('Accent', v, 'accent', '#a9cdf5'), range('Glow', v, 'glow', 0, 100), range('Visibility', v, 'opacity', 15, 100)), sec('Privacy', el('p', { className:'note', textContent:'It listens to all sound your PC plays, calls included, but keeps only bar heights for a split second. Nothing is recorded, and the microphone is never used.' }))]; },
  Desk(){ return [moonPart(), todoPart(), focusPart(), appsPart(), el('p', { className:'note', textContent:'Buttons work on the empty desktop. If a desktop icon sits on top of a widget, move one of them.' })]; },
  Cycle(){
    const c = () => G.cycle, on = toggle('Change by itself', () => c().on, v => { c().on = v; save(); draw(); }, 'Waits while this window is open'), k = [sec('Change wallpaper', on, ...(!G.sameAll && monitors.length > 1 ? [el('p', { className:'note', textContent:'You can leave a screen out of this in the Screens tab.' })] : []), ...(c().on ? [choose('When', c, 'mode', [['every','After some time'],['times','At set times']], draw)] : []))]; if (!c().on) return k;
    if (c().mode === 'every') k.push(sec('Take turns', choose('Every', c, 'every', [[1,'1 minute'],[5,'5 minutes'],[10,'10 minutes'],[15,'15 minutes'],[30,'30 minutes'],[60,'1 hour'],[180,'3 hours'],[720,'12 hours'],[1440,'1 day']]), choose('Use', c, 'what', [['saves','My saved wallpapers'],['scenes','Built-in photos'],['all','Everything']]), choose('Order', c, 'order', [['order','One after another'],['shuffle','Random']]), ...(c().what === 'saves' && saves().length < 2 ? [el('p', { className:'note', textContent:'Save at least two wallpapers so there is something to switch between.' })] : [])));
    else { const rows = c().times.map((t, i) => { const a = el('input', { type:'time', value:t.at, ariaLabel:'Time' }), s = el('select', { ariaLabel:'Wallpaper' }), x = el('button', { className:'btn', textContent:'×', ariaLabel:'Remove this time' }), walls = allWalls(); if (!walls.some(w => w[0] === t.id)) walls.unshift([t.id, 'Deleted, pick another']); walls.forEach(([v, n]) => s.append(el('option', { value:v, textContent:n, selected:v === t.id }))); a.onchange = () => { if (a.value){ c().times[i].at = a.value; save(); } }; s.onchange = () => { c().times[i].id = s.value; save(); }; x.onclick = () => { c().times.splice(i, 1); save(); draw(); }; return el('div', { className:'slot' }, a, s, x); });
      k.push(sec('Set times', ...rows, btn('Add a time', () => { c().times.push({ at:'12:00', id:allWalls()[0][0] }); save(); draw(); }), el('p', { className:'note', textContent:'Each wallpaper stays until the next time on the list.' }))); }
    if (host && c().mode === 'every') k.push(sec('Try it', btn('Next wallpaper now', () => { if (st) flush(); toHost({ t:'next' }); }))); return k; },
  System(){ const g = () => G, T = (l, k, n) => toggle(l, () => G[k], v => { G[k] = v; save(); }, n);
    return [meterPart(), gpuPart(), sec('Quality', choose('Frame rate', g, 'fps', [[15,'15 fps, lightest'],[24,'24 fps'],[30,'30 fps'],[60,'60 fps, smoothest']]), choose('Weather detail', g, 'scale', [[50,'50%, lightest'],[75,'75%'],[100,'100%, sharpest']]), el('p', { className:'note', textContent:'Frame rate affects weather and movement. Videos play at their own rate.' })),
      sec('Pausing', T('When a window covers it', 'pauseCovered', 'Each screen pauses separately'), T('When a game is full screen', 'pauseGame', 'Pauses every screen'), T('On battery', 'pauseBattery'), el('p', { className:'note', textContent:'Ctrl + Alt + F9 freezes or unfreezes it at any time.' })),
      sec('Stream mode', el('p', { className:'note', textContent:'Turn it on with Ctrl + Alt + F10 or from the tray icon.' }), ...[['hide','Hide widgets','The clock can give away your time zone'],['freeze','Freeze the wallpaper','Leaves more power for the game and OBS'],['obs','Turn on when OBS opens','And off again when OBS closes']].map(([k, l, n]) => toggle(l, () => G.stream[k], v => { G.stream[k] = v; save(); }, n))),
      sec('Startup', toggle('Start with Windows', () => startup, v => { startup = v; toHost({ t:'startup', on:v }); })) ]; },
  About(){
    const link = (t, what, c = '') => { const b = btn(t, () => toHost({ t:'open', what })); b.className = 'btn ' + c; return b; }, p = t => el('p', { textContent:t }), li = t => el('li', { textContent:t });
    return [el('section', { className:'about' }, el('div', { className:'big', textContent:'Lunar Wall' }), el('p', { className:'note', textContent:'Version ' + version }),
        p("I'm nekorina91, and this is a fun project. I made it because I didn't like the usual wallpaper tools. I just wanted a pretty desktop with a clock on it, without the fuss."), p('So I built my own. It is free and always will be.')),
      el('section', { className:'about' }, el('h2', { textContent:'Enjoying it?' }), p('If you stumbled on this and like it, hey, come check out my YouTube channel. I go live with games and whatever chaos I find fun. Zero pressure. Thanks for being here!'),
        el('div', { className:'links' }, link('Visit my YouTube channel', 'youtube', 'yt'), link('Source on GitHub', 'source'), link('Report a problem', 'issues'), btn('Show the tour again', () => Tour.start()))),
      el('section', { className:'about' }, el('h2', { textContent:'Photo credits and thanks' }), p("I don't own the built-in photos. These photographers gave them to everyone for free, and I'm really thankful. If you like their work, please visit and support them."),
        ...SCENES.map(x => el('div', { className:'credit' }, el('img', { src:x.photo + '-small.jpg', alt:'' }), el('div', {}, el('b', { textContent:x.title }), el('span', { textContent:'by ' + x.by }), el('small', { textContent:x.place }), el('div', { className:'two' }, link('See their work', 'by-' + x.id), link('This photo', 'photo-' + x.id))))),
        el('p', { className:'note', textContent:'Both photos are free for everyone to use under CC0 1.0 (public domain). They were cropped and resized to fit.' }), link('Read the CC0 terms', 'cc0')),
      el('section', { className:'about' }, el('h2', { textContent:'Your privacy' }), el('ul', {}, li('No account, ads, tracking or analytics.'), li('The wallpaper is blocked from going online.'), li('Your settings stay on this PC, and your own files are never changed.'), li('No microphone, camera or keyboard logging.')),
        el('div', { className:'links' }, link('Privacy statement', 'privacy'), link('Security', 'security'), link('License', 'license'), link('Open my settings folder', 'folder'))),
      el('section', { className:'about' }, el('p', { className:'note', textContent:'© 2026 NEKORINA91. MIT License. Provided as is, without warranty. Not affiliated with Microsoft or any other wallpaper app.' }))]; },
};
function draw(){
  const nav = $('nav'); nav.textContent = ''; $('#about').onclick = () => { tab = 'About'; $('#body').scrollTop = 0; draw(); }; if (tab === 'Screens' && monitors.length < 2) tab = 'Picture'; Object.keys(TABS).filter(n => n !== 'About' && (n !== 'Screens' || monitors.length > 1)).forEach(n => { const b = el('button', { textContent:n, role:'tab', ariaSelected:n === tab }); b.onclick = () => { tab = n; $('#body').scrollTop = 0; draw(); }; nav.append(b); });
  const y = $('#body').scrollTop; $('#body').replaceChildren(...TABS[tab]()); $('#body').scrollTop = y; shelf();
  const cur = monitors.find(x => x.key === key) || monitors[0]; $('#view').style.setProperty('--ar', cur ? Math.max(.5, Math.min(3.6, cur.w / cur.h)) : 16 / 9);
  const m = $('#mon'); m.hidden = G.sameAll || monitors.length < 2; m.replaceChildren(...byNum().map(x => el('option', { value:x.key, textContent:`Screen ${num(x)}, ${x.w} × ${x.h}${x.primary ? ' (main)' : ''}`, selected:x.key === key }))); m.onchange = () => { if (st) flush(); key = m.value; dur = 0; load(); show(); draw(); };
}
const thumbs = {};
function shelf(){
  const s = $('#shelf'); if (!s.children.length){
    SCENES.forEach(x => { const c = el('img', { src:x.photo + '-small.jpg', alt:'', draggable:false }), b = el('button', { className:'card' }, c, x.name); b.dataset.id = x.id; b.onclick = () => useWall('scene:' + x.id); s.append(b); });
    [['video','Video'],['image','Photo or GIF']].forEach(([k, n]) => { const b = el('button', { className:'card' }, el('span', { className:'add', textContent:'Add' }), n); b.dataset.id = k; b.onclick = () => pick(k); s.append(b); });
  }
  [...s.children].forEach(b => { const id = b.dataset.id; b.ariaPressed = !S.save && S.type === 'scene' && id === S.scene; });
  const now = S.type === 'scene' && SCENES.find(x => x.id === S.scene), cr = $('#credit'); cr.hidden = !now; if (now){ const b = el('button', { className:'lnk', textContent:'See their work' }); b.onclick = () => toHost({ t:'open', what:'by-' + now.id }); cr.replaceChildren(`Photo: ${now.title} by ${now.by}. `, b); }
  $('#keep').onclick = () => { keep(S.type === 'scene' ? SCENES.find(x => x.id === S.scene).name + ' look' : nameOf(S[S.type])); save(); draw(); };
  const v = $('#saves'); v.replaceChildren(...saves().map(x => {
    const b = el('button', { className:'card', ariaLabel:'Use ' + x.name, ariaPressed:x.id === S.save }, x.thumb ? el('img', { src:x.thumb, alt:'' }) : el('span', { className:'add', textContent:'Open' })), n = el('input', { value:x.name, ariaLabel:'Name', maxLength:40, spellcheck:false }), d = el('button', { className:'x', textContent:'×', ariaLabel:'Remove ' + x.name });
    b.onclick = () => useWall(x.id); n.onchange = () => { const q = saves().find(z => z.id === x.id); if (q){ q.name = n.value.trim() || x.name; save(); } }; n.onkeydown = e => { if (e.key === 'Enter') n.blur(); };
    d.onclick = () => { if (!d.classList.contains('sure')){ d.classList.add('sure'); d.textContent = 'Remove?'; d.onblur = d.onpointerleave = () => { d.classList.remove('sure'); d.textContent = '×'; }; return; } cfg.saves = saves().filter(z => z.id !== x.id); if (S.save === x.id){ S.save = ''; S.type = 'scene'; } save(); draw(); };
    return el('div', { className:'save' }, b, n, d); }));
  if (!saves().length) v.append(el('p', { className:'note', style:'grid-column:1/-1', textContent:'Videos, photos and GIFs you add are kept here. Use "Save this look" to keep a scene with its weather and widgets.' }));
}
// A small thank-you under About. It waits until the second visit, never takes over the keyboard, shows on three visits at most, and once closed it stays gone.
let visited = false;
function hey(first){
  if (visited) return; visited = true; if (cfg.heyDone || first) return; cfg.visits = (cfg.visits || 1) + 1; if (cfg.visits > 4) return; clearTimeout(st); st = setTimeout(flush, 250);
  setTimeout(() => {
    if (Tour.on || cfg.heyDone) return; const done = () => { cfg.heyDone = true; box.remove(); flush(); }, yes = btn('Take me there', () => { toHost({ t:'open', what:'youtube' }); done(); }), no = btn('No thanks', done); no.className = 'quiet';
    const box = el('div', { className:'hey', role:'status' }, el('b', { textContent:'Hey, enjoying the app?' }), el('p', { textContent:'Come find my YouTube channel. No pressure, and thanks for being here!' }), el('div', {}, yes, no)); $('#aboutBox').append(box); $('#about').addEventListener('click', done, { once:true });
  }, 4000);
}
addEventListener('message', e => { if (e.source !== frame) return; const m = e.data; if (m.t === 'ready'){ show(); if (resting) frame.postMessage({ t:'run', on:false }, '*'); frame.postMessage(songs, '*'); } if (m.t === 'thumb'){ const x = m.id && saves().find(z => z.id === m.id); if (x && x.thumb !== m.data){ x.thumb = m.data; shelf(); clearTimeout(st); st = setTimeout(flush, 250); } } if (m.t === 'moved'){ S[m.id].x = m.x; S[m.id].y = m.y; save(); } if (m.t === 'duration'){ const nr = `${m.w} × ${m.h}` + (m.h > 1440 ? '. That is bigger than your screen needs, so a 1080p version would run lighter.' : ''); if (dur !== m.d || res !== nr){ dur = m.d; res = nr; if (tab === 'Picture') draw(); } } });
if (host) host.addEventListener('message', e => { const m = typeof e.data === 'string' ? JSON.parse(e.data) : e.data; if (m.t === 'init'){ cfg = m.config || {}; monitors = m.monitors || []; startup = m.startup; pcFonts = m.fonts || []; version = m.version || 'older than ' + WEB_VERSION; sound = m.sound || ''; linkBuiltIn = !!m.discordId; $('#stale').hidden = m.version === WEB_VERSION; Look.set((cfg.look || {}).day, (cfg.look || {}).season); chips = m.gpus || null; chipSet = globalOf(cfg).gpu; if (m.check){ check = m.check; tab = 'System'; } load(); if (adopt()) save(); else show(); draw(); const first = !cfg.tour; if (first && m.version === WEB_VERSION && !Tour.on) Tour.start(); hey(first); } if (m.t === 'audio'){ if (m.b.some(x => x > 0)) heard = Date.now(); frame.postMessage(m, '*'); } if (m.t === 'np' || m.t === 'focus' || m.t === 'loved') frame.postMessage(m, '*'); if (m.t === 'songs'){ songs = m; frame.postMessage(m, '*'); if (tab === 'Music') draw(); } if (m.t === 'sound') sound = m.state; if (m.t === 'discord'){ link = m.state; const n = document.getElementById('link'); if (n) n.textContent = LINK[link] || ''; } if (m.t === 'picked') picked(m.kind, m.url); });
// The headline says what is really on the desktop right now
const saying = () => {
  const w = S.weather, l = []; if (!G.sameAll && scrOf(key).off) return ['taking a nap']; if (S.glass.on) l.push('fogged up'); if (w.snow > 4) l.push(w.snow > 60 ? 'snowing hard' : 'snowing'); if (w.petals > 4) l.push('full of petals'); if (w.leaves > 4) l.push('dropping leaves'); if (w.rain > 4) l.push(w.storm > 4 ? 'stormy' : 'raining'); if (w.fog > 15 || w.mist > 45) l.push('misty'); if (w.sun > 25) l.push('sunny');
  if (S.ripple.on && !S.glass.on) l.push('made of water'); if (S.viz.on) l.push('dancing'); if (S.np.on || pinned()) l.push('playing music'); if (S.focus.on) l.push('helping you focus'); if (S.type === 'video' && S.video) l.push('playing your video'); return l.length ? l : ['nice and quiet'];
};
let nth = 0, now = '', erase = false; const still = matchMedia('(prefers-reduced-motion:reduce)').matches;
function type(){
  const l = saying(), w = l[nth % l.length]; let ms = 70; if (still) now = w, nth++, ms = 4000; else if (!w.startsWith(now)) erase = true;
  if (!still){ if (erase){ now = now.slice(0, -1); ms = 32; if (!now){ erase = false; if (l.length > 1) nth++; ms = 200; } } else if (now.length < w.length) now = w.slice(0, now.length + 1); else { ms = 2400; erase = l.length > 1; } }
  $('#word').textContent = now; setTimeout(type, document.hidden ? 1000 : ms);
}
// The preview rests while the moon rolls, and while you are in another window
let resting = false; const rest = () => { const r = Look.rolling || !document.hasFocus(); if (r !== resting){ resting = r; frame.postMessage({ t:'run', on:!r }, '*'); } };
setInterval(rest, 400); addEventListener('focus', rest); addEventListener('blur', () => setTimeout(rest, 50)); Look.onRoll = rest;
Look.start((day, season) => { cfg.look = { day, season }; clearTimeout(st); st = setTimeout(flush, 250); });
load(); draw(); type(); toHost({ t:'ready' });
