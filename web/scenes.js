// The built-in scenes. Each one is painted ONCE into three layers (far, mid, near),
// so it costs nothing while the wallpaper is running.
function rng(seed){ return () => { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed);
  t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }

const Paint = (() => {
  const vgrad = (c, y0, y1, stops) => { const g = c.createLinearGradient(0, y0, 0, y1); stops.forEach(([p, col]) => g.addColorStop(p, col)); return g; };
  function glow(c, x, y, r, stops){ const g = c.createRadialGradient(x, y, 0, x, y, r); stops.forEach(([p, col]) => g.addColorStop(p, col)); c.fillStyle = g; c.fillRect(x - r, y - r, r * 2, r * 2); }
  function sky(c, w, h, stops){ c.fillStyle = vgrad(c, 0, h, stops); c.fillRect(0, 0, w, h); }
  function stars(c, w, h, n, r, tint){
    for (let i = 0; i < n; i++){ const s = Math.pow(r(), 3) * h * .0018 + h * .0005; c.globalAlpha = .25 + r() * .75; c.fillStyle = r() < .2 ? '#ffe3d0' : tint; c.beginPath(); c.arc(r() * w, Math.pow(r(), 1.3) * h * .75, s, 0, 7); c.fill(); }
    c.globalAlpha = 1;
  }
  // Rough ridge line by midpoint displacement
  function ridge(r, n, rough){ let a = [r() * .4, r() * .4]; let amp = 1; while (a.length < n){ const b = []; for (let i = 0; i < a.length - 1; i++) b.push(a[i], (a[i] + a[i + 1]) / 2 + (r() - .5) * amp); b.push(a[a.length - 1]); a = b; amp *= rough; } return a; }
  function hill(c, w, h, y, amp, rough, fill, r){
    const p = ridge(r, 260, rough); c.beginPath(); c.moveTo(0, h);
    p.forEach((v, i) => c.lineTo(i / (p.length - 1) * w, y - v * amp)); c.lineTo(w, h); c.closePath(); c.fillStyle = fill; c.fill();
    return x => { const f = Math.max(0, Math.min(.9999, x / w)) * (p.length - 1), i = f | 0; return y - (p[i] + (p[i + 1] - p[i]) * (f - i)) * amp; };
  }
  function pine(c, x, y, s, col, r, snow){
    const tiers = 7; c.fillStyle = col; c.fillRect(x - s * .018, y - s * .15, s * .036, s * .17);
    for (let i = 0; i < tiers; i++){
      const t = i / tiers, ty = y - s * (.08 + t * .78), half = s * .23 * (1 - t * .86), th = s * .27 * (1 - t * .4), lean = (r() - .5) * s * .02;
      c.beginPath(); c.moveTo(x + lean, ty - th);
      const jag = 5; for (let k = 0; k <= jag; k++){ const q = k / jag; c.lineTo(x + half * q * (.92 + r() * .16), ty - th + th * q + (k % 2 ? -th * .07 : th * .04)); }
      c.quadraticCurveTo(x, ty - th * .16, x - half, ty + th * .04);
      for (let k = jag; k >= 0; k--){ const q = k / jag; c.lineTo(x - half * q * (.92 + r() * .16), ty - th + th * q + (k % 2 ? -th * .07 : th * .04)); }
      c.closePath(); c.fillStyle = col; c.fill();
      if (snow){ c.beginPath(); c.moveTo(x + lean, ty - th); c.lineTo(x + half * .62, ty - th * .32); c.quadraticCurveTo(x + half * .2, ty - th * .42, x, ty - th * .28); c.quadraticCurveTo(x - half * .35, ty - th * .5, x - half * .7, ty - th * .22); c.closePath(); c.fillStyle = snow; c.fill(); }
    }
  }
  function pines(c, w, at, n, smin, smax, col, r, snow){
    const t = []; for (let i = 0; i < n; i++) t.push([(i + r() * .9) / n * w * 1.04 - w * .02, smin + Math.pow(r(), 1.6) * (smax - smin)]);
    t.sort((a, b) => a[1] - b[1]).forEach(([x, s]) => pine(c, x, at(x) + s * .17, s, typeof col === 'function' ? col(r()) : col, r, snow));
  }
  function haze(c, w, y0, y1, col, a){ const m = (y0 + y1) / 2; const g = c.createLinearGradient(0, y0, 0, y1); g.addColorStop(0, `rgba(${col},0)`); g.addColorStop(.6, `rgba(${col},${a})`); g.addColorStop(1, `rgba(${col},0)`); c.fillStyle = g; c.fillRect(0, y0, w, y1 - y0); }
  function grass(c, w, h, at, n, len, cols, r){ c.lineCap = 'round';
    for (let i = 0; i < n; i++){ const x = r() * w, y = at(x) + r() * h * .14, l = len * (.5 + r() * .8), b = (r() - .35) * l * .7; c.strokeStyle = cols[r() * cols.length | 0]; c.lineWidth = Math.max(1, h * .0016); c.beginPath(); c.moveTo(x, y + l * .2); c.quadraticCurveTo(x, y - l * .5, x + b, y - l); c.stroke(); } }
  function cloud(c, x, y, s, r, col){ for (let i = 0; i < 26; i++){ const a = (r() - .5) * 2, px = x + a * s, rr = s * (.12 + .26 * (1 - a * a) * (.5 + r() * .5)), py = y - rr * .55 - r() * s * .12 * (1 - a * a); const g = c.createRadialGradient(px, py - rr * .3, rr * .1, px, py, rr); g.addColorStop(0, `rgba(${col},.55)`); g.addColorStop(.6, `rgba(${col},.28)`); g.addColorStop(1, `rgba(${col},0)`); c.fillStyle = g; c.beginPath(); c.arc(px, py, rr, 0, 7); c.fill(); } }
  function branch(c, x, y, a, len, wd, r, tips){
    if (len < wd * .9 || wd < 1){ tips.push([x, y]); return; }
    const nx = x + Math.cos(a) * len, ny = y + Math.sin(a) * len, b = (r() - .5) * len * .35;
    c.lineWidth = wd; c.beginPath(); c.moveTo(x, y); c.quadraticCurveTo((x + nx) / 2 + b, (y + ny) / 2 - b, nx, ny); c.stroke();
    if (wd < len * .2) tips.push([nx, ny]);
    branch(c, nx, ny, a + (r() - .5) * .5, len * .82, wd * .74, r, tips);
    if (r() < .92) branch(c, nx, ny, a + (r() < .5 ? -1 : 1) * (.45 + r() * .5), len * .7, wd * .56, r, tips);
  }
  function blossoms(c, tips, s, r){
    const cols = ['#ffd9e6', '#ffc3d8', '#f7a5c3', '#fff0f5', '#ee8fb3'];
    for (let pass = 0; pass < 3; pass++) tips.forEach(([x, y]) => { const n = 9; for (let i = 0; i < n; i++){ const d = Math.pow(r(), .7) * s, a = r() * 7; c.globalAlpha = .55 + r() * .45; c.fillStyle = cols[pass === 0 ? 4 - (r() * 2 | 0) : r() * 4 | 0]; c.beginPath(); c.arc(x + Math.cos(a) * d, y + Math.sin(a) * d * .8, s * (.1 + r() * .14), 0, 7); c.fill(); } });
    c.globalAlpha = 1;
  }

  const art = {
    lunar(c, w, h, L){ const r = rng(11 + L);
      if (L === 0){
        sky(c, w, h, [[0, '#04060f'], [.45, '#0d1530'], [.72, '#2b2546'], [1, '#5a3346']]);
        stars(c, w, h, 520, r, '#dbe7ff');
        const x = w * .5, y = h * .47, m = h * .155;
        glow(c, x, y, m * 4.6, [[0, 'rgba(255,150,105,.42)'], [.22, 'rgba(236,112,88,.3)'], [.5, 'rgba(130,80,130,.12)'], [1, 'rgba(60,60,120,0)']]);
        c.save(); c.beginPath(); c.arc(x, y, m, 0, 7); c.clip();
        let g = c.createRadialGradient(x + m * .5, y - m * .55, m * .1, x - m * .15, y + m * .1, m * 1.35); g.addColorStop(0, '#f3b48b'); g.addColorStop(.28, '#c4643f'); g.addColorStop(.62, '#6b2a26'); g.addColorStop(1, '#250f18'); c.fillStyle = g; c.fillRect(x - m, y - m, m * 2, m * 2);
        for (let i = 0; i < 46; i++){ const a = r() * 7, d = Math.sqrt(r()) * m, q = m * (.03 + Math.pow(r(), 2) * .26); const px = x + Math.cos(a) * d, py = y + Math.sin(a) * d; const k = c.createRadialGradient(px, py, 0, px, py, q); k.addColorStop(0, 'rgba(45,14,20,.3)'); k.addColorStop(.75, 'rgba(45,14,20,.16)'); k.addColorStop(1, 'rgba(45,14,20,0)'); c.fillStyle = k; c.fillRect(px - q, py - q, q * 2, q * 2); }
        c.restore();
        c.save(); c.shadowColor = '#ffd9b8'; c.shadowBlur = m * .22; c.strokeStyle = 'rgba(255,232,208,.95)'; c.lineWidth = m * .022; c.beginPath(); c.arc(x, y, m, -1.55, .35); c.stroke(); c.restore();
        hill(c, w, h, h * .74, h * .2, .52, vgrad(c, h * .5, h * .85, [[0, '#2a2745'], [1, '#573a52']]), rng(5));
      } else if (L === 1){
        const a = hill(c, w, h, h * .8, h * .22, .5, vgrad(c, h * .55, h * .95, [[0, '#161730'], [1, '#2e2340']]), rng(29)); haze(c, w, h * .66, h * .95, '190,120,130', .22);
      } else {
        const a = hill(c, w, h, h * .95, h * .1, .5, '#070915', rng(77)); pines(c, w, a, 58, h * .1, h * .3, '#070915', r);
      } },
    snow(c, w, h, L){ const r = rng(21 + L);
      if (L === 0){
        sky(c, w, h, [[0, '#0f2142'], [.4, '#31588a'], [.68, '#8fb4d4'], [1, '#e6e4ea']]); stars(c, w, h * .55, 160, r, '#fff');
        const x = w * .74, y = h * .2; glow(c, x, y, h * .42, [[0, 'rgba(235,245,255,.6)'], [.2, 'rgba(210,230,255,.22)'], [1, 'rgba(200,225,255,0)']]);
        c.save(); c.beginPath(); c.arc(x, y, h * .06, 0, 7); c.clip(); c.fillStyle = '#f6faff'; c.fillRect(0, 0, w, h); c.globalCompositeOperation = 'source-atop'; for (let i = 0; i < 9; i++){ c.fillStyle = 'rgba(150,180,215,.25)'; c.beginPath(); c.arc(x + (r() - .5) * h * .1, y + (r() - .5) * h * .1, h * (.006 + r() * .014), 0, 7); c.fill(); } c.restore();
        hill(c, w, h, h * .66, h * .26, .56, vgrad(c, h * .4, h * .75, [[0, '#e8f1fb'], [.35, '#9dbbd8'], [1, '#a9c4dc']]), rng(4));
        hill(c, w, h, h * .7, h * .13, .55, vgrad(c, h * .52, h * .76, [[0, '#7fa1c2'], [1, '#b8cfe2']]), rng(61));
      } else if (L === 1){
        const a = hill(c, w, h, h * .78, h * .07, .42, vgrad(c, h * .68, h, [[0, '#cfe0ef'], [1, '#a3bfdb']]), rng(8)); pines(c, w, a, 60, h * .06, h * .17, '#3f6488', r, 'rgba(232,242,252,.85)'); haze(c, w, h * .64, h * .9, '225,236,248', .5);
      } else {
        const a = hill(c, w, h, h * .93, h * .09, .36, vgrad(c, h * .82, h, [[0, '#f4f9ff'], [1, '#b5cde5']]), rng(15));
        [[.03, .5], [.1, .36], [.165, .25], [.9, .42], [.975, .56], [.835, .24]].sort((p, q) => p[1] - q[1]).forEach(([x, s]) => pine(c, x * w, a(x * w) + h * .02, s * h, '#1c3a58', r, '#f1f7ff'));
      } },
    sakura(c, w, h, L){ const r = rng(33 + L);
      if (L === 0){
        sky(c, w, h, [[0, '#7fa6d8'], [.38, '#c3bfe4'], [.66, '#f9cfd6'], [1, '#ffe8d2']]);
        glow(c, w * .34, h * .58, h * .6, [[0, 'rgba(255,246,220,.95)'], [.12, 'rgba(255,236,205,.6)'], [1, 'rgba(255,215,200,0)']]);
        for (let i = 0; i < 6; i++) cloud(c, r() * w, h * (.14 + r() * .28), h * (.14 + r() * .16), r, '255,240,245');
        hill(c, w, h, h * .72, h * .24, .5, vgrad(c, h * .46, h * .76, [[0, '#a79bc9'], [1, '#e9c2d2']]), rng(12));
      } else if (L === 1){
        const a = hill(c, w, h, h * .8, h * .1, .4, vgrad(c, h * .68, h, [[0, '#c597b8'], [1, '#8f86ae']]), rng(19));
        for (let i = 0; i < 26; i++){ const x = r() * w, s = h * (.03 + r() * .035); blossoms(c, [[x, a(x) - s * .7], [x - s, a(x) - s * .35], [x + s, a(x) - s * .35]], s, r); } haze(c, w, h * .7, h * .96, '255,225,225', .42);
      } else {
        const a = hill(c, w, h, h * .95, h * .07, .34, vgrad(c, h * .86, h, [[0, '#6f7f86'], [1, '#3c4a5c']]), rng(23)); grass(c, w, h, a, 1500, h * .035, ['#6d8583', '#879c8d', '#54697a', '#a4aa9b'], r);
        c.strokeStyle = '#42303f'; c.lineCap = 'round'; const tips = []; branch(c, w * .9, h * 1.0, -1.72, h * .19, h * .045, r, tips); branch(c, w * .905, h * .82, -2.45, h * .16, h * .024, r, tips); blossoms(c, tips, h * .036, r);
        const t2 = []; branch(c, -w * .02, h * .02, .32, h * .13, h * .014, r, t2); blossoms(c, t2, h * .026, r);
      } },
    city(c, w, h, L){ const r = rng(44 + L);
      const block = (y, n, hmin, hmax, body, lit, cell) => { for (let i = 0; i < n; i++){ const bw = w / n * (.75 + r() * .6), x = i / n * w + (r() - .5) * w / n * .3, bh = h * (hmin + Math.pow(r(), 1.5) * (hmax - hmin)); c.fillStyle = body; c.fillRect(x, y - bh, bw, h); if (r() < .3){ c.fillRect(x + bw * .48, y - bh - h * .045, Math.max(1, w * .001), h * .05); c.fillStyle = '#ff5a6a'; c.fillRect(x + bw * .48 - 1, y - bh - h * .047, h * .004, h * .004); }
          const s = h * cell; const hue = r(); for (let yy = y - bh + s * 1.3; yy < h; yy += s * 2) for (let xx = x + s; xx < x + bw - s * 1.4; xx += s * 1.9) if (r() < lit){ c.globalAlpha = .3 + r() * .7; c.fillStyle = hue < .55 ? '#ffcf8a' : hue < .8 ? '#9fd8ff' : '#ffb3cf'; c.fillRect(xx, yy, s, s * 1.15); } c.globalAlpha = 1; } };
      if (L === 0){ sky(c, w, h, [[0, '#0a0f1f'], [.5, '#1c2a45'], [.8, '#454a6b'], [1, '#7d5f78']]); for (let i = 0; i < 9; i++) cloud(c, r() * w, h * (.1 + r() * .35), h * (.2 + r() * .2), r, '58,68,98'); block(h * .86, 34, .12, .42, '#26314d', .16, .0045); haze(c, w, h * .45, h, '110,110,150', .4); }
      else if (L === 1){ block(h * .95, 19, .12, .5, '#151d33', .24, .0075); haze(c, w, h * .6, h * 1.05, '150,110,140', .28); }
      else { for (let i = 0; i < 70; i++){ const x = r() * w, y = h * (.86 + r() * .14), q = h * (.008 + r() * .024); c.globalAlpha = .1 + r() * .22; c.fillStyle = ['#ffb765', '#ff6f86', '#7ecbff', '#ffe2ae'][r() * 4 | 0]; c.beginPath(); c.arc(x, y, q, 0, 7); c.fill(); } c.globalAlpha = 1;
        c.fillStyle = '#080c18'; c.fillRect(0, h * .955, w, h); c.fillRect(0, h * .9, w, h * .008); for (let x = 0; x < w; x += w * .018) c.fillRect(x, h * .9, w * .0016, h * .06); } },
    forest(c, w, h, L){ const r = rng(55 + L);
      if (L === 0){ sky(c, w, h, [[0, '#8fa9a6'], [.5, '#c4d2c8'], [1, '#e4e7d8']]); glow(c, w * .62, h * .26, h * .6, [[0, 'rgba(255,252,232,.85)'], [.3, 'rgba(250,246,222,.35)'], [1, 'rgba(240,240,220,0)']]);
        const a = hill(c, w, h, h * .62, h * .24, .5, vgrad(c, h * .36, h * .7, [[0, '#9fb8b3'], [1, '#cfdad0']]), rng(3)); pines(c, w, a, 110, h * .04, h * .09, '#9ab3ae', r); haze(c, w, h * .4, h * .8, '226,232,220', .6); }
      else if (L === 1){ let a = hill(c, w, h, h * .76, h * .2, .46, vgrad(c, h * .55, h * .85, [[0, '#6b8c86'], [1, '#a9bdb3']]), rng(9)); pines(c, w, a, 74, h * .09, h * .2, '#6b8c86', r); haze(c, w, h * .52, h * .95, '214,224,212', .62);
        a = hill(c, w, h, h * .9, h * .16, .44, vgrad(c, h * .7, h, [[0, '#3c5f5b'], [1, '#6f8f86']]), rng(31)); pines(c, w, a, 44, h * .14, h * .3, '#3c5f5b', r); haze(c, w, h * .7, h * 1.08, '196,212,202', .45); }
      else { const a = hill(c, w, h, h * 1.0, h * .07, .4, '#122e2d', rng(41)); [.0, .05, .115, .17, .235, .8, .85, .905, .96, 1.0].forEach((x, i) => pine(c, x * w, a(x * w) + h * .06, h * [.8, .6, .5, .34, .26, .28, .42, .58, .72, .85][i], '#122e2d', r)); } },
    sunny(c, w, h, L){ const r = rng(66 + L);
      if (L === 0){ sky(c, w, h, [[0, '#2f7fd0'], [.45, '#7cbcea'], [.75, '#d3ecf4'], [1, '#fdf3d6']]); glow(c, w * .84, h * .1, h * .7, [[0, 'rgba(255,253,235,1)'], [.09, 'rgba(255,248,215,.9)'], [.2, 'rgba(255,242,200,.35)'], [1, 'rgba(255,240,200,0)']]);
        [[.2, .3, .3], [.47, .2, .2], [.66, .42, .24], [.05, .48, .2], [.36, .48, .17]].forEach(([x, y, s]) => { cloud(c, x * w, y * h, s * h, r, '255,255,255'); cloud(c, x * w, y * h, s * h * .8, r, '255,255,255'); });
        hill(c, w, h, h * .7, h * .16, .48, vgrad(c, h * .5, h * .74, [[0, '#7fb0c4'], [1, '#b5d6c6']]), rng(6)); }
      else if (L === 1){ let a = hill(c, w, h, h * .76, h * .12, .36, vgrad(c, h * .64, h * .85, [[0, '#7fb878'], [1, '#a9cf85']]), rng(18)); for (let i = 0; i < 80; i++){ const x = r() * w, s = h * (.008 + r() * .017); c.fillStyle = r() < .5 ? '#4f8f5e' : '#5fa066'; c.beginPath(); c.arc(x, a(x) - s * .5, s, 0, 7); c.arc(x + s, a(x) - s * .2, s * .8, 0, 7); c.fill(); } }
      else { const a = hill(c, w, h, h * .88, h * .1, .32, vgrad(c, h * .76, h, [[0, '#7cbf55'], [1, '#2f7a45']]), rng(27)); grass(c, w, h, a, 3200, h * .035, ['#8fd05f', '#5da84c', '#3f8f48', '#b2dc72'], r);
        for (let i = 0; i < 240; i++){ const x = r() * w, y = a(x) + Math.pow(r(), .8) * h * .13, s = h * (.0025 + r() * .0035); c.fillStyle = ['#fff', '#ffe27a', '#ffb3c9', '#cdbcff'][r() * 4 | 0]; for (let k = 0; k < 5; k++){ c.beginPath(); c.arc(x + Math.cos(k * 1.257) * s, y + Math.sin(k * 1.257) * s, s * .7, 0, 7); c.fill(); } c.fillStyle = '#f2b42e'; c.beginPath(); c.arc(x, y, s * .55, 0, 7); c.fill(); } } },
  };
  return (canvas, id, layer, w, h) => { canvas.width = w; canvas.height = h; (art[id] || art.lunar)(canvas.getContext('2d'), w, h, layer); };
})();
