const $ = s => document.querySelector(s);
const preview = location.hash.includes('preview');      // true inside the settings window
const key = decodeURIComponent((location.hash.match(/key=([^&]*)/) || [])[1] || 'all');
let S = merge(DEFAULT_SCENE, {}), G = merge(DEFAULT_GLOBAL, {}), running = true, painted = '';
const layers = [...document.querySelectorAll('#layers canvas'), $('#near')];
const weather = new Weather($('#fx'));

/* ---------- background ---------- */
function paintScene(){
  const show = S.type === 'scene'; layers.forEach(l => l.style.display = show ? '' : 'none'); if (!show) return;
  const k = Math.min(1.25, devicePixelRatio), w = Math.round(innerWidth * 1.06 * k), h = Math.round(innerHeight * 1.06 * k), id = S.scene + w + 'x' + h;
  if (id === painted || !w || !h) return; painted = id; const photo = photoOf(S.scene);
  layers.forEach((l, i) => { l.width = i ? 1 : w; l.height = i ? 1 : h; }); const i = new Image();
  i.onload = () => { if (painted !== id) return; const k = Math.max(w / i.naturalWidth, h / i.naturalHeight), g = layers[0].getContext('2d'); g.imageSmoothingQuality = 'high'; g.drawImage(i, (w - i.naturalWidth * k) / 2, (h - i.naturalHeight * k) / 2, i.naturalWidth * k, i.naturalHeight * k); baseId = ''; look(); }; i.src = photo + '.jpg';
}
let vids = [], cur = 0, vsrc = '', lastT = -1, stuck = 0;
const say = t => { const m = $('#msg'); m.textContent = t || ''; m.style.display = t ? 'block' : 'none'; };
function media(){
  const box = $('#media'), src = S.type === 'video' ? S.video : S.type === 'image' ? S.image : '', id = S.type + '|' + src + '|' + S.smoothLoop;
  if (id !== vsrc){
    vsrc = id; vids.forEach(v => { v.pause(); v.removeAttribute('src'); v.load(); }); vids = []; cur = 0; if (gif) gif.free(); gif = null; if (enh) enh.free(); enh = null; photo = null; box.textContent = ''; say('');
    if (S.type === 'image' && src && isGif(src)) gif = new GifPlayer(src, () => { render(); if (gif.frame && !gif.seen){ gif.seen = true; look(); } }, () => { gif = null; plainPicture(src); });
    else if (S.type === 'image' && src) plainPicture(src);
    function plainPicture(src){ const i = new Image(); i.onload = () => { photo = i; render(); look(); }; i.onerror = () => say("Can't find that picture. Was it moved or deleted?"); i.src = src; box.append(i); }
    if (S.type === 'video' && src) for (let n = 0; n < (S.smoothLoop ? 2 : 1); n++){
      const v = document.createElement('video'); v.muted = true; v.playsInline = true; v.disablePictureInPicture = true; v.preload = n ? 'metadata' : 'auto'; v.style.opacity = n ? 0 : 1; if (n) v.style.zIndex = 1;
      v.onerror = () => { if (v.getAttribute('src')) say("Can't play that video. MP4 (H.264) or WebM works best."); };
      v.onloadedmetadata = () => { v.currentTime = S.trimStart; if (n === cur){ if (preview) parent.postMessage({ t:'duration', d:v.duration, w:v.videoWidth, h:v.videoHeight }, '*'); if (running) play(v); } }; v.onloadeddata = () => { if (n === cur) look(); };
      v.src = src; box.append(v); vids.push(v); const onFrame = () => { if (!vids.includes(v)) return; if (enh && !v.paused) render(); v.requestVideoFrameCallback(onFrame); }; v.requestVideoFrameCallback(onFrame);
    }
  }
  enhanceSetup(box);
  const f = `brightness(${S.bright}%) contrast(${S.contrast}%) saturate(${S.sat}%) hue-rotate(${S.hue}deg)` + (S.blur ? ` blur(${S.blur / 5}px)` : '');
  const plain = S.bright === 100 && S.contrast === 100 && S.sat === 100 && !S.hue && !S.blur;
  $('#media').style.filter = plain ? '' : f; layers.forEach(l => l.style.filter = plain ? '' : f);
  [...box.children].forEach(e => { e.style.objectFit = S.fit; e.style.objectPosition = `${S.posX}% ${S.posY}%`; e.style.transformOrigin = `${S.posX}% ${S.posY}%`; e.style.transform = S.zoom === 100 ? '' : `scale(${S.zoom / 100})`; });
  vids.forEach((v, i) => { v.playbackRate = S.speed / 100; v.volume = S.volume / 100; v.muted = preview || !S.volume || i !== cur; });
  $('#shade').style.opacity = S.dim / 100;
}
/* ---------- enhance ---------- */
let enh = null, gif = null, photo = null, compare = false, fadeAt = 0;
const OFF = { sharp:0, clarity:0, clean:0, vivid:0 };
function enhanceSetup(box){
  const need = gif || (S.enh.on && S.type !== 'scene');
  if (need && (!enh || !enh.ok)){ if (enh) enh.free(); enh = new Enhancer(); if (enh.ok) box.append(enh.cv); }
  if (!need && enh){ enh.free(); enh = null; }
  if (gif){ gif.speed = S.speed / 100; gif.run(running); }
  if (enh) render();
}
function render(){
  if (!enh || !enh.ok) return; let list = [];
  if (gif && gif.frame) list = [[gif.frame, gif.frame.displayWidth, gif.frame.displayHeight, 1]];
  else if (photo) list = [[shrink(photo), photo.sw, photo.sh, 1]];
  else if (vids[cur] && vids[cur].readyState > 1){ const v = vids[cur], o = vids[1 - cur], a = fading ? Math.min(1, (performance.now() - fadeAt) / 1000) : 1, it = (x, k) => [x, x.videoWidth, x.videoHeight, k]; list = a < 1 && o && o.readyState > 1 ? [it(o, 1), it(v, a)] : [it(v, 1)]; }
  if (!list.length) return;
  try { const k = devicePixelRatio, on = enh.draw(list, S.enh.on && !compare ? (gif ? { ...S.enh, dots:true, clean:Math.min(100, S.enh.clean * 1.6), sharp:S.enh.sharp * .6 } : S.enh) : OFF, { w:innerWidth * k, h:innerHeight * k, fit:S.fit, zoom:S.zoom / 100 }); enh.cv.style.display = on && !(compare && !gif) ? '' : 'none'; }
  catch (e) { console.warn('Enhance is off for this file: ' + e); enh.cv.style.display = 'none'; }
}
function shrink(i){ if (i.small) return i.small; const k = Math.min(1, 3840 / Math.max(i.naturalWidth, i.naturalHeight)), c = document.createElement('canvas'); i.sw = c.width = Math.round(i.naturalWidth * k); i.sh = c.height = Math.round(i.naturalHeight * k); c.getContext('2d').drawImage(i, 0, 0, c.width, c.height); return i.small = c; }

const play = v => v.play().catch(() => {});
const endOf = v => S.trimEnd > S.trimStart + .2 ? Math.min(S.trimEnd, v.duration || 1e9) : (v.duration || 1e9);
let fading = false;
function loopVideo(){                                    // runs 10 times a second, only for videos
  const v = vids[cur]; if (!v || !running || v.readyState < 1) return;
  const end = endOf(v), len = end - S.trimStart, left = (end - v.currentTime) / v.playbackRate;
  if (v.currentTime < S.trimStart - .3) v.currentTime = S.trimStart;
  if (vids.length > 1 && len > 4){
    if (left < 1.15 && !fading){ fading = true; fadeAt = performance.now(); const o = vids[1 - cur]; if (Math.abs(o.currentTime - S.trimStart) > .05) o.currentTime = S.trimStart; play(o);
      v.style.zIndex = 0; o.style.zIndex = 1; o.style.opacity = 1; cur = 1 - cur; o.muted = preview || !S.volume; v.muted = true;
      setTimeout(() => { v.pause(); v.style.transition = 'none'; v.style.opacity = 0; v.currentTime = S.trimStart; v.offsetWidth; v.style.transition = ''; fading = false; }, 1080); }
  } else if (left < .06 || v.ended){ v.currentTime = S.trimStart; play(v); }
}
setInterval(() => { if (S.type === 'video') loopVideo(); }, 100);
setInterval(() => {                                      // watchdog: if a video freezes, nudge it, then reload it
  const v = vids[cur]; if (S.type !== 'video' || !running || !v || fading) { stuck = 0; return; }
  if (v.currentTime === lastT){ stuck++; if (stuck === 2) play(v); if (stuck === 4){ vsrc = ''; media(); stuck = 0; } } else stuck = 0; lastT = v.currentTime;
}, 1500);

/* ---------- widgets ---------- */
// Looks at the wallpaper once (24 x 14 pixels) to learn its brightness and main color.
let seen = null, lookId = '';
function look(){
  const c = look.c || (look.c = document.createElement('canvas')), g = c.getContext('2d', { willReadFrequently:true }); c.width = 24; c.height = 14; seen = null;
  try {
    const src = S.type === 'scene' ? layers : [gif ? gif.frame : photo || vids[cur]]; if (!src[0]) return;
    src.forEach(s => { const w = s.videoWidth || s.displayWidth || s.naturalWidth || s.width, h = s.videoHeight || s.displayHeight || s.naturalHeight || s.height; if (!w) return; const k = Math.max(24 / w, 14 / h); g.drawImage(s, (24 - w * k) / 2, (14 - h * k) / 2, w * k, h * k); });
    const d = g.getImageData(0, 0, 24, 14).data, bins = Array(12).fill(0); let any = 0;
    for (let i = 0; i < d.length; i += 4){ any += d[i + 3]; const mx = Math.max(d[i], d[i + 1], d[i + 2]), mn = Math.min(d[i], d[i + 1], d[i + 2]), q = mx - mn; if (q > 18){ const h = mx === d[i] ? ((d[i + 1] - d[i + 2]) / q + 6) % 6 : mx === d[i + 1] ? (d[i + 2] - d[i]) / q + 2 : (d[i] - d[i + 1]) / q + 4; bins[Math.floor(h * 2) % 12] += q * q / 255; } }
    if (any) seen = { d, hue:bins.indexOf(Math.max(...bins)) * 30 + 15 };
  } catch (e) { console.warn(String(e)); }
  widgets(); if (glass.on){ baseId = ''; next(); if (!running) drawFx(); }
  if (preview && seen){ const t = document.createElement('canvas'); t.width = 240; t.height = 150; const q = t.getContext('2d'); baseId = ''; const b = S.type === 'scene' || photo || gif || vids[cur] ? behindOnly() : null; if (b){ q.drawImage(b, 0, 0, 240, 150); try { parent.postMessage({ t:'thumb', id:S.save, data:t.toDataURL('image/jpeg', .72) }, '*'); } catch {} } }
}
function behindOnly(){ const a = weather.active; weather.active = false; behind.fresh = true; const b = behind(); weather.active = a; behind.fresh = true; return b; }
function brightAt(o){ if (!seen) return 0; let s = 0, n = 0; const x = o.x / 100 * 24 | 0, y = o.y / 100 * 14 | 0; for (let j = y - 1; j <= y + 1; j++) for (let i = x - 2; i <= x + 2; i++) if (i >= 0 && i < 24 && j >= 0 && j < 14){ const k = (j * 24 + i) * 4; s += seen.d[k] * .299 + seen.d[k + 1] * .587 + seen.d[k + 2] * .114; n++; } return s / n / 255 * (1 - S.dim / 100) * S.bright / 100; }
const lum = c => { const m = /^#(..)(..)(..)/.exec(c); return m ? (parseInt(m[1], 16) * .299 + parseInt(m[2], 16) * .587 + parseInt(m[3], 16) * .114) / 255 : c.includes('%,2') || c.includes('%,3') ? .3 : .8; };
function widgets(){ WIDGETS.forEach(k => place($('#' + k), S[k])); viz.also = S.np.on; viz.set(S.viz); $('#viz canvas').style.filter = S.viz.on && S.viz.glow ? `drop-shadow(0 0 ${S.viz.glow / 45}vh ${viz.a})` : ''; $('#pulse').style.display = S.viz.on && S.viz.pulse ? '' : 'none'; $('#pulse').style.background = `radial-gradient(circle at ${S.viz.x}% ${S.viz.y}%, color-mix(in srgb, ${viz.a} 55%, transparent), transparent 62%)`; Desk.refresh(); music(0); next(); clearInterval(widgets.id); const shift = WIDGETS.some(k => S[k].on && S[k].color === 'shift'); if (shift && running) widgets.id = setInterval(() => WIDGETS.forEach(k => { if (S[k].color === 'shift') place($('#' + k), S[k]); if (k === 'viz' && S.viz.color === 'shift') viz.set(S.viz); }), 1000); }
function place(el, o){ el.hidden = !o.on; el.style.left = o.x + '%'; el.style.top = o.y + '%'; el.style.setProperty('--z', o.size / 100); const dk = brightAt(o) > .6, hue = o.color === 'shift' ? Date.now() / 1000 * 3 % 360 | 0 : seen ? seen.hue : 215;
  const c = o.color === 'auto' ? (dk ? '#232444' : '#eaf2ff') : o.color === 'match' || o.color === 'shift' ? (dk ? `hsl(${hue},60%,26%)` : `hsl(${hue},85%,84%)`) : o.color;
  const a = !o.accent || o.accent === 'auto' ? c : o.accent, darkText = lum(c) < .5, set = (k, v) => el.style.setProperty(k, v);
  set('--c', c); set('--a', a); set('--on', lum(a) > .5 ? '#0b1430' : '#fff'); set('--sh', darkText ? '#fff' : '#040816'); set('--g', o.glow * 1.5 > 100 ? 100 : o.glow * 1.5); set('--o', o.opacity / 100);
  set('--pc', !o.panelColor || o.panelColor === 'auto' ? (darkText ? '#fff' : '#080e20') : o.panelColor); set('--r', (o.radius || 0) / 32 + 'em'); el.style.setProperty('--p', (o.panel || 0) / 100); el.style.fontFamily = fontOf(o.font) + ',Zen,sans-serif'; }
function tick(){
  const d = new Date(), c = S.clock, p = n => String(n).padStart(2, '0'); clearTimeout(tick.id);
  if (c.on){ let h = d.getHours(); const t = $('#clock .time'); t.textContent = `${c.h24 ? p(h) : h % 12 || 12}:${p(d.getMinutes())}`; const s = [c.seconds ? p(d.getSeconds()) : '', c.h24 ? '' : h < 12 ? 'AM' : 'PM'].filter(Boolean).join(' '); if (s){ const e = document.createElement('small'); e.textContent = s; t.append(e); }
    const e = $('#clock .date'); e.style.display = c.date ? '' : 'none'; e.textContent = d.toLocaleDateString('en-GB', { weekday:'long', day:'numeric', month:'long' }); }
  const day = d.toDateString() + S.calendar.monday; if (tick.day !== day){ tick.day = day; calendar(d); }
  tick.id = setTimeout(tick, c.on && c.seconds ? 1005 - d.getMilliseconds() : 60020 - d.getSeconds() * 1000 - d.getMilliseconds());
}
function calendar(d){
  const y = d.getFullYear(), m = d.getMonth(), mon = S.calendar.monday, first = (new Date(y, m, 1).getDay() + (mon ? 6 : 0)) % 7, n = new Date(y, m + 1, 0).getDate(); const names = ['Su','Mo','Tu','We','Th','Fr','Sa']; if (mon) names.push(names.shift());
  $('#calendar .cal').innerHTML = `<h2>${d.toLocaleDateString('en-GB', { month:'long' })}<b>${y}</b></h2><div class="grid">` + names.map(x => `<i>${x}</i>`).join('') + '<span></span>'.repeat(first) + Array.from({ length:n }, (_, i) => `<span${i + 1 === d.getDate() ? ' class="t"' : ''}>${i + 1}</span>`).join('') + '</div>';
}
let lastStats = {}, lastOwn = null;
function stats(m){ lastStats = m; const row = (n, v, t) => `<div class="stat">${n}<div><i style="transform:scaleX(${Math.min(1, v / 100)})"></i></div><em>${t || Math.round(v) + '%'}</em></div>`, o = S.stats.own && lastOwn;
  $('#stats .panel').innerHTML = [['CPU', m.cpu], ['Memory', m.ram], ['Battery', m.bat]].filter(r => r[1] >= 0).map(r => row(...r)).join('') + (S.stats.own ? '<div class="stat" style="display:block;opacity:.65;margin-top:.4em">Lunar Wall uses</div>' + (o ? row('CPU', o.cpu, o.cpu.toFixed(1) + '%') + (o.gpu >= 0 ? row('Graphics', o.gpu) : '') + row('Memory', o.ram / 20, Math.round(o.ram) + ' MB') : '<div class="stat" style="display:block">Measuring…</div>') : ''); }
function own(m){ lastOwn = { cpu:+m.cpu, ram:+m.ram, gpu:+m.gpu }; stats(lastStats); }
stats({ cpu:12, ram:48, bat:100 });

/* ---------- parallax: glides to the mouse, then stops working completely ---------- */
const viz = new Visualizer($('#viz')); viz.ready = () => { music(0); next(); };
const glass = new Glass($('#glass')), ripple = new Ripple($('#ripple'));
const touch = (x, y) => { if (glass.on && S.glass.wipe) glass.wipe(x, y); if (ripple.on) ripple.move(x, y); next(); };
let mx = 0, my = 0, px = 0, py = 0;
function parallax(){
  const k = S.parallax / 100, W = innerWidth * .022 * k, H = innerHeight * .018 * k;
  [.25, .55, 1].forEach((d, i) => layers[i].style.transform = `translate(${-px * W * d}px,${-py * H * d}px)`);
  $('#char').style.marginLeft = -px * W * .8 + 'px'; $('#char').style.marginTop = -py * H * .8 + 'px';
}
function applyChar(){ const c = S.char, e = $('#char'), i = $('#char img'); e.style.display = c.on && c.path ? 'block' : 'none'; if (c.path && i.getAttribute('src') !== c.path) i.src = c.path; e.style.left = c.x + '%'; e.style.top = c.y + '%'; e.style.height = c.size + 'vh'; e.style.setProperty('--s', c.sway / 60); e.classList.toggle('sway', c.sway > 0); }

/* ---------- frame loop: sleeps whenever nothing needs drawing ---------- */
let loopId = 0, clockT = 40, prev = 0;
function frame(now){
  loopId = 0; if (now - prev < 1000 / rate() - 3) return next();
  const dt = Math.min(.1, (now - prev) / 1000 || 0); prev = now; clockT += dt; if (clockT > 7200) clockT = 40;
  const moving = Math.abs(mx - px) + Math.abs(my - py) > .002; if (moving){ const e = 1 - Math.exp(-dt * 5); px += (mx - px) * e; py += (my - py) * e; parallax(); }
  if (weather.active || glass.on) drawFx(); if (ripple.on) ripple.draw(dt, S.type === 'scene' ? [-px * .0055 * S.parallax / 100, py * .0045 * S.parallax / 100] : [0, 0]); music(dt); if (running && (weather.active || moving || glass.busy() || ripple.busy() || viz.busy())) next();
}
function music(dt){ if (S.np.on){ if (!S.viz.on){ viz.step(dt); viz.dirty = false; } if (viz.moving || dt === 0) Desk.wave(); } if (!S.viz.on) return; viz.draw(dt); const p = (viz.beat * S.viz.pulse / 100 * .8).toFixed(3); if (p !== music.p) $('#pulse').style.opacity = music.p = p; }
const rate = () => ripple.busy() && G.fps >= 30 ? 60 : G.fps;   // water needs to look smooth, but only for a moment
function drawFx(){ weather.draw(clockT); if (glass.on) glass.draw(clockT); }
// The wallpaper as one flat picture: background, character and dimming, without weather or widgets.
function paintBack(c, W, H, blur = 0){
    c.width = W; c.height = H; const g = c.getContext('2d'); g.fillStyle = '#0a0f1c'; g.fillRect(0, 0, W, H); g.filter = `brightness(${S.bright}%) contrast(${S.contrast}%) saturate(${S.sat}%) hue-rotate(${S.hue}deg)` + (blur ? ` blur(${blur}px)` : '');
    const src = S.type === 'scene' ? null : gif ? gif.frame : photo ? shrink(photo) : vids[cur], layer = i => g.drawImage(layers[i], -W * .03, -H * .03, W * 1.06, H * 1.06);
    if (S.type === 'scene'){ layer(0); layer(1); } else if (src){ const w = src.videoWidth || src.displayWidth || src.width, h = src.videoHeight || src.displayHeight || src.height; if (w){ let kx = W / w, ky = H / h; if (S.fit !== 'fill') kx = ky = Math[S.fit === 'contain' ? 'min' : 'max'](kx, ky); kx *= S.zoom / 100; ky *= S.zoom / 100; g.drawImage(src, (W - w * kx) * S.posX / 100, (H - h * ky) * S.posY / 100, w * kx, h * ky); } }
    g.filter = 'none'; const ch = $('#char img'); if (S.char.on && S.char.path && ch.complete && ch.naturalWidth){ const h = H * S.char.size / 100, w = h * ch.naturalWidth / ch.naturalHeight; g.drawImage(ch, W * S.char.x / 100 - w / 2, H * S.char.y / 100 - h / 2, w, h); }
    if (S.type === 'scene') layer(2); if (S.dim){ g.fillStyle = `rgba(0,0,0,${S.dim / 100})`; g.fillRect(0, 0, W, H); }
}
let wet = null;                                          // sharper copy for the ripples, made only when they start
function wetBack(have){ const W = Math.min(moves() ? 1280 : 2560, Math.round(innerWidth * devicePixelRatio)), H = Math.max(2, Math.round(W * innerHeight / innerWidth)), id = backId(W, H); if (!moves() && have === id) return null; wet = wet || document.createElement('canvas'); paintBack(wet, W, H, S.blur / 5 * W / innerWidth); return { canvas:wet, id }; }
// Everything behind the glass, drawn small: the glass blurs and bends it.
const back = document.createElement('canvas'), base = document.createElement('canvas'); let baseId = '';
const moves = () => S.type === 'video' || !!gif;
const backId = (W, H) => [W, H, painted, vsrc, !!photo, JSON.stringify([S.fit, S.zoom, S.posX, S.posY, S.bright, S.contrast, S.sat, S.hue, S.blur, S.dim, S.char]), $('#char img').complete].join();
function behind(){
  const W = moves() ? 640 : 960, H = Math.max(2, Math.round(W * innerHeight / innerWidth)), id = backId(W, H), paint = c => paintBack(c, W, H);
  if (moves()){ paint(back); baseId = ''; } else { if (id !== baseId){ baseId = id; paint(base); behind.fresh = true; } if (!behind.fresh && !weather.active) return null; behind.fresh = false; back.width = W; back.height = H; back.getContext('2d').drawImage(base, 0, 0); }
  if (weather.active) back.getContext('2d').drawImage($('#fx'), 0, 0, W, H);
  return back;
}
function next(){ if (!loopId && running) loopId = setTimeout(() => requestAnimationFrame(frame), Math.max(0, prev + 1000 / rate() - 6 - performance.now())); }
function resize(){ document.body.style.setProperty('--u', Math.min(innerHeight / 67.5, innerWidth / 90) + 'px'); const k = G.scale / 100 * (preview ? .8 : 1) * devicePixelRatio; weather.size(Math.max(2, Math.round(innerWidth * k)), Math.max(2, Math.round(innerHeight * k))); glass.size($('#fx').width, $('#fx').height); { const q = Math.min(1, 1920 / Math.max(innerWidth, innerHeight) / devicePixelRatio) * devicePixelRatio; ripple.size(Math.max(2, Math.round(innerWidth * q)), Math.max(2, Math.round(innerHeight * q))); } paintScene(); if (enh) render(); parallax(); drawFx(); }
let rz; addEventListener('resize', () => { clearTimeout(rz); rz = setTimeout(resize, 120); });

let hidden = false;                                      // stream mode hides every widget, clock included
function apply(cfg, k){ S = sceneOf(cfg, k || key); if (hidden) WIDGETS.forEach(w => S[w].on = false); if (cfg && cfg.mini && cfg.mini.on) S.np.on = false; Desk.set(cfg);   // one player at a time: pinned, or here
  G = globalOf(cfg); if (!S.parallax) mx = my = 0; media(); applyChar(); weather.set(S.weather, S.wind); glass.set(S.glass, () => behind(), () => moves() || weather.active); ripple.set({ ...S.ripple, on:S.ripple.on && !glass.on }, wetBack); behind.fresh = true; resize(); const id = S.type + S.scene + S.video + S.image + S.save + innerWidth; if (id !== lookId){ lookId = id; look(); } widgets(); tick(); next(); }
function run(on){ running = on; if (!on) ripple.still(); document.body.classList.toggle('still', !on); if (on){ prev = performance.now(); const v = vids[cur]; if (v) play(v); tick(); next(); } else vids.forEach(v => v.pause()); if (gif) gif.run(on); widgets(); }
let waiting = null;
function change(m){ hidden = !!m.stream;                                      // timed changes fade; your own edits show at once
  if (waiting){ waiting = m; return; } if (!m.fade || !running) return apply(m.config, m.key);
  waiting = m; $('#veil').style.opacity = 1; setTimeout(() => { const w = waiting; waiting = null; apply(w.config, w.key); setTimeout(() => $('#veil').style.opacity = 0, 250); }, 600);
}
function onMsg(m){ if (m.t === 'config') change(m); if (m.t === 'mouse' && m.d && running) touch((m.x + 1) / 2, (m.y + 1) / 2); if (m.t === 'run') run(m.on); if (m.t === 'mouse' && S.parallax){ mx = m.x; my = m.y; next(); } if (m.t === 'stats') stats(m); if (m.t === 'np') Desk.song(m); if (m.t === 'songs') Desk.songs(m); if (m.t === 'loved') Desk.loved(m.on); if (m.t === 'focus') Desk.focus(m); if (m.t === 'click') Desk.press(m.x, m.y); if (m.t === 'mouse') Desk.hover(m.h ? Desk.at((m.x + 1) / 2, (m.y + 1) / 2) : null);
  if (m.t === 'own') own(m); if (m.t === 'audio' && (S.viz.on || S.np.on) && running){ viz.hear(m.b); viz.moving = true; next(); } if (m.t === 'compare'){ compare = m.on; render(); } if (m.t === 'seek' && vids[cur]) { vids[cur].currentTime = m.at; } }
if (host && !preview) host.addEventListener('message', e => onMsg(typeof e.data === 'string' ? JSON.parse(e.data) : e.data));

/* ---------- drag widgets around, only in the settings preview ---------- */
if (preview){
  addEventListener('message', e => { if (e.source === parent) onMsg(e.data); }); document.body.classList.add('edit');
  for (const id of [...WIDGETS, 'char']) $('#' + id).addEventListener('pointerdown', e => {
    const el = $('#' + id), o = S[id], sx = e.clientX, sy = e.clientY, ox = o.x, oy = o.y; el.setPointerCapture(e.pointerId); el.classList.add('drag'); e.preventDefault();
    const mv = q => { let x = ox + (q.clientX - sx) / innerWidth * 100, y = oy + (q.clientY - sy) / innerHeight * 100; if (Math.abs(x - 50) < 1.2) x = 50; o.x = Math.round(Math.max(0, Math.min(100, x)) * 10) / 10; o.y = Math.round(Math.max(0, Math.min(100, y)) * 10) / 10; el.style.left = o.x + '%'; el.style.top = o.y + '%'; };
    el.onpointermove = mv; el.onpointerup = el.onpointercancel = () => { el.onpointermove = el.onpointerup = el.onpointercancel = null; el.classList.remove('drag'); if (id !== 'char') widgets(); parent.postMessage({ t:'moved', id, x:o.x, y:o.y }, '*'); };
  });
  addEventListener('pointermove', e => { mx = e.clientX / innerWidth * 2 - 1; my = e.clientY / innerHeight * 2 - 1; touch(e.clientX / innerWidth, e.clientY / innerHeight); }); parent.postMessage({ t:'ready' }, '*');
}
Desk.build(); apply({}, key); toHost({ t:'ready' });
