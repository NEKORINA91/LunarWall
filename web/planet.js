// The rolling planet: night with snow on one side, a sakura or autumn day on the other.
// Look.start(day or null, season, (day, season) => save it). It only draws while its window can be seen.
const Look = (() => {
  const R = document.documentElement, q = s => document.querySelector(s), calm = matchMedia('(prefers-reduced-motion:reduce)').matches, rnd = (a, b) => a + Math.random() * (b - a);
  const o = 'stroke="var(--line)" stroke-width="3" stroke-linejoin="round"', at = (a, s) => `<svg width="1" height="1" style="transform:rotate(${a}deg) translateY(-1098px)">${s}</svg>`;
  const pine = k => `<g transform="scale(${k})"><path d="M-5 6V-14H5V6Z" fill="#8b6a5c" ${o}/><path d="M-34-10L0-60L34-10Z" fill="#4d74a8" ${o}/><path d="M-27-38L0-84L27-38Z" fill="#5c86bd" ${o}/><path d="M-13-62L0-84L13-62Q6-56 0-62Q-6-56-13-62Z" fill="#fff"/></g>`;
  const tree = k => `<g transform="scale(${k})"><path d="M-6 6Q-2-20-7-40H7Q2-20 7 6Z" fill="#8a5f52" ${o}/><path d="M-40-42A24 24 0 0 1-24-76A28 28 0 0 1 24-78A24 24 0 0 1 40-42A18 18 0 0 1 14-32A22 22 0 0 1-16-32A18 18 0 0 1-40-42Z" fill="var(--leaf)" ${o}/><g fill="var(--leaf2)"><circle cx="-18" cy="-56" r="6"/><circle cx="6" cy="-72" r="5"/><circle cx="20" cy="-50" r="7"/></g></g>`;
  const cabin = `<g transform="scale(.85)"><path d="M-34 6V-30H34V6Z" fill="#a87a68" ${o}/><path d="M-44-28L0-62L44-28Z" fill="#fff" ${o}/><rect x="-10" y="-24" width="20" height="18" rx="3" fill="#ffd978" ${o}/></g>`, snowman = `<g transform="scale(.85)"><circle cy="-14" r="19" fill="#fff" ${o}/><circle cy="-42" r="13" fill="#fff" ${o}/><path d="M0-42L13-39L0-37Z" fill="#ff9d5c"/><circle cx="-5" cy="-46" r="2" fill="#231f4a"/><circle cx="4" cy="-46" r="2" fill="#231f4a"/></g>`, bench = `<path d="M-26-14H26M-26-25H26M-20-14V6M20-14V6" stroke="var(--line)" stroke-width="5" fill="none" stroke-linecap="round"/>`;
  const night = [[-29, pine(.8)], [-25, pine(.55)], [-15, cabin], [-11, pine(.6)], [-3, snowman], [2, pine(.8)], [14, pine(.6)], [18, pine(.85)], [26, pine(.65)], [30, pine(.85)]], sunny = [[-29, tree(.8)], [-23, tree(.6)], [-14, tree(.85)], [-6, bench], [-1, tree(.68)], [13, tree(.6)], [19, tree(.88)], [27, tree(.72)]];
  let goal = 0, t = 0, v = 0, held = false, season = 'sakura', tell = () => {}, last = 0, going = 0;
  // Turning the planet and the moon is cheap, so that happens on every frame. New colors repaint the whole window, so they change in a few steps.
  let shade = -1; const paint = () => {
    const d = Math.min(1, Math.max(0, t)), step = Math.round(d * 5) / 5; q('#world').style.transform = `rotate(${(t * 180).toFixed(2)}deg)`; q('#ball').style.transform = `translateX(${(d * 88).toFixed(1)}px) rotate(${(t * 360).toFixed(1)}deg)`;
    if (step !== shade){ shade = step; R.style.setProperty('--day', step); }
  };
  const marks = () => { R.classList.toggle('autumn', season === 'autumn'); q('#roll').ariaChecked = String(goal === 1); ['sakura', 'autumn'].forEach(k => q('#' + k).ariaPressed = String(goal === 1 && season === k)); };
  const go = (d, s = season) => { goal = d; season = s; marks(); if (calm){ t = d; v = 0; paint(); } wake(); tell(goal, season); };

  // a few snowflakes, petals or leaves in the sky
  const mk = n => Array.from({ length:n }, () => ({ x:Math.random(), y:Math.random(), z:rnd(.45, 1), a:rnd(0, 6), s:rnd(-1.5, 1.5) })), flakes = mk(30), leaves = mk(20), PET = ['#ffc2d6','#ffa9c6','#ffe0ea'], LEAF = ['#ff9d5c','#e8703a','#ffd15c'];
  function fall(c, p, kind, w, h, u, dt){
    p.y += .1 * (.5 + p.z * .7) * dt; p.x += (.03 + Math.sin(p.a) * .018) * dt; p.a += p.s * dt; if (p.y > 1.06){ p.y = -.06; p.x = Math.random(); } if (p.x > 1.05) p.x = -.05; const r = u * p.z; c.save(); c.translate(p.x * w, p.y * h);
    if (kind === 'snow'){ c.fillStyle = '#fff'; c.globalAlpha *= .5 + p.z * .5; c.beginPath(); c.arc(0, 0, r * .4, 0, 7); c.fill(); }
    else if (kind === 'sakura'){ c.rotate(p.a); c.scale(1, .45 + .5 * Math.abs(Math.sin(p.a * 1.3))); c.fillStyle = PET[(p.z * 30 | 0) % 3]; c.beginPath(); c.moveTo(0, r * .7); c.bezierCurveTo(-r * .9, 0, -r * .5, -r * .8, 0, -r * .45); c.bezierCurveTo(r * .5, -r * .8, r * .9, 0, 0, r * .7); c.fill(); }
    else { c.rotate(p.a); c.scale(1, .5 + .5 * Math.abs(Math.cos(p.a))); c.fillStyle = LEAF[(p.z * 30 | 0) % 3]; c.beginPath(); c.moveTo(0, -r); c.quadraticCurveTo(r * .9, -r * .1, 0, r * .8); c.quadraticCurveTo(-r * .9, -r * .1, 0, -r); c.fill(); }
    c.restore();
  }
  let was = false; const rolling = () => !held && (Math.abs(goal - t) > .0005 || Math.abs(v) > .0005);
  function frame(n){
    going = 0; if (document.hidden) return; const r = held || rolling(); if (r !== was){ was = r; api.onRoll(); } if (!r && !document.hasFocus()) return; const dt = Math.min(.05, (n - last) / 1000);
    if (rolling() || held || dt >= .048){ last = n; for (let k = 0; k < 2 && rolling(); k++){ v += ((goal - t) * 46 - v * 9.5) * dt / 2; t += v * dt / 2; if (Math.abs(goal - t) < .001 && Math.abs(v) < .01){ t = goal; v = 0; } paint(); }
      if (!calm && !held && !rolling()){ const F = q('#sky canvas'), c = F.getContext('2d'), w = F.clientWidth, h = F.clientHeight, m = Math.min(1, Math.max(0, t)); if (F.width !== w || F.height !== h){ F.width = w; F.height = h; } c.clearRect(0, 0, w, h); flakes.forEach((p, i) => i / 30 < 1 - m && fall(c, p, 'snow', w, h, 9, dt)); leaves.forEach((p, i) => i / 20 < m && fall(c, p, season, w, h, 11, dt)); } }
    if (!calm || rolling()) wake();
  }
  const wake = () => { if (!going && !document.hidden) going = requestAnimationFrame(frame); };
  addEventListener('focus', () => { last = performance.now(); wake(); });   // the snow in the sky rests while you are in another window
  document.addEventListener('visibilitychange', () => { last = performance.now(); wake(); });
  function set(d, s){ if (held) return; season = s === 'autumn' ? s : 'sakura'; const h = new Date().getHours(); goal = d === 0 || d === 1 ? d : h >= 6 && h < 18 ? 1 : 0; t = goal; v = 0; paint(); marks(); wake(); }   // follows the clock until you choose
  function start(cb){
    tell = cb; q('#sky').innerHTML = '<div id="stars"></div><i class="cloud" style="left:47%;top:44px"></i><i class="cloud" style="left:64%;top:104px;scale:.65"></i><div id="world"><div class="orb" id="moon"></div><div class="orb" id="suno"></div>' + night.map(x => at(...x)).join('') + sunny.map(([a, s]) => at(a + 180, s)).join('') + '<div id="land"></div></div><canvas></canvas>';
    const r = q('#roll'); r.innerHTML = '<span class="n">night</span><span class="y">day</span><div id="ball"><i style="left:7px;top:9px;width:10px;height:10px"></i><i style="left:21px;top:20px;width:12px;height:12px"></i><b>^^</b></div>'; let x0, t0, far;
    r.onpointerdown = e => { x0 = e.clientX; t0 = t; far = 0; held = true; wake(); r.setPointerCapture(e.pointerId); }; r.onpointermove = e => { if (!held) return; far = Math.max(far, Math.abs(e.clientX - x0)); t = Math.min(1, Math.max(0, t0 + (e.clientX - x0) / 88)); v = 0; paint(); };
    r.onpointerup = r.onpointercancel = () => { if (!held) return; held = false; go(far < 6 ? 1 - goal : t > .5 ? 1 : 0); }; r.onclick = e => { if (e.detail === 0) go(1 - goal); };   // detail 0: the keyboard
    ['sakura', 'autumn'].forEach(k => q('#' + k).onclick = () => go(1, k)); set(null, 'sakura');
  }
  const api = { start, set, onRoll(){}, get rolling(){ return held || rolling(); } }; return api;
})();
