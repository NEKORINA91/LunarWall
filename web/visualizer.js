// Draws the music visualizer. The Windows app sends 48 bar heights about 30 times a second;
// they glide here, and when the music stops everything settles and drawing stops too.
class Visualizer {
  constructor(el){ this.el = el; this.cv = el.querySelector('canvas'); this.g = this.cv.getContext('2d'); this.v = new Float32Array(48); this.to = new Float32Array(48); this.beat = 0; this.avg = 0; }
  hear(b){ for (let i = 0; i < 48; i++) this.to[i] = (b[i] || 0) / 100; this.heard = performance.now(); const low = (b[1] + b[2] + b[3] + b[4] + b[5]) / 500; if (low > this.avg * 1.12 + .04) this.beat = Math.min(1, this.beat + (low - this.avg) * 1.6); this.avg += (low - this.avg) * .12; }
  /** Your own picture, bouncing on the beat: inside the ring, or on its own. */
  picture(g, W, H, R){
    const i = this.img; if (!i || !i.complete || !i.naturalWidth) return; const low = (this.v[1] + this.v[2] + this.v[3] + this.v[4]) / 4, d = R * 2 * this.o.picSize / 100 * (1 + this.beat * .1 + low * .06), round = this.o.picRound, k = d / Math[round ? 'min' : 'max'](i.naturalWidth, i.naturalHeight), w = i.naturalWidth * k, h = i.naturalHeight * k;
    g.save(); if (round){ g.beginPath(); g.arc(W / 2, H / 2, d / 2, 0, 7); g.clip(); } g.imageSmoothingQuality = 'high'; g.drawImage(i, (W - w) / 2, (H - h) / 2, w, h); g.restore();
  }
  set(o){ this.o = o; if (o.pic !== this.src){ this.src = o.pic; this.img = null; if (o.pic){ const i = this.img = new Image(); i.onload = () => { this.dirty = true; if (this.ready) this.ready(); }; i.src = o.pic; } }
    const wide = o.style === 'ring' || o.style === 'picture' ? [44, 44] : o.style === 'wave' ? [120, 22] : [96, 20]; this.el.style.width = wide[0] * o.size / 100 + 'vh'; this.el.style.height = wide[1] * o.size / 100 + 'vh'; const css = getComputedStyle(this.el); this.c = css.getPropertyValue('--c').trim() || '#fff'; this.a = css.getPropertyValue('--a').trim() || this.c; this.dirty = true; }
  busy(){ return this.o && (this.o.on || this.also) && (this.dirty || this.moving); }
  step(dt){
    if (performance.now() - (this.heard || 0) > 250) this.to.fill(0); let sum = 0;
    for (let i = 0; i < 48; i++){ const t = Math.min(1.15, this.to[i] * this.o.power / 50), k = t > this.v[i] ? 26 : 7; this.v[i] += (t - this.v[i]) * (1 - Math.exp(-dt * k)); if (this.v[i] < .002) this.v[i] = 0; sum += this.v[i]; }
    this.beat *= Math.exp(-dt * 5); if (this.beat < .004) this.beat = 0; this.moving = sum > 0 || this.beat > 0;
  }
  draw(dt){
    if (!this.o || !this.o.on) return; this.step(dt); this.dirty = false; const k = Math.min(1.5, devicePixelRatio), W = Math.round(this.el.clientWidth * k), H = Math.round(this.el.clientHeight * k), g = this.g, v = this.v; if (!W || !H) return;
    if (this.cv.width !== W || this.cv.height !== H){ this.cv.width = W; this.cv.height = H; } g.clearRect(0, 0, W, H);
    const fill = (x0, y0, x1, y1) => { const q = g.createLinearGradient(x0, y0, x1, y1); q.addColorStop(0, this.a); q.addColorStop(1, this.c); return q; }; g.lineCap = g.lineJoin = 'round';
    const near = i => v[i] * .6 + (v[Math.max(0, i - 1)] + v[Math.min(47, i + 1)]) * .2;
    if (this.o.style === 'ring'){
      const R = H * .345 * (1 + this.beat * .035), max = H * .5 - R - H * .012, n = 96, q = g.createRadialGradient(W / 2, H / 2, R, W / 2, H / 2, H / 2); q.addColorStop(0, this.a); q.addColorStop(.75, this.c); g.strokeStyle = q; g.lineWidth = H * .0125; g.beginPath();
      for (let i = 0; i < n; i++){ const s = i < 48 ? i : 95 - i, a = Math.PI / 2 + (i + .5) / n * Math.PI * 2, l = Math.max(.001, near(s)) * max, x = Math.cos(a), y = Math.sin(a); g.moveTo(W / 2 + x * R, H / 2 + y * R); g.lineTo(W / 2 + x * (R + l), H / 2 + y * (R + l)); } g.stroke();
      this.picture(g, W, H, R * .93);
    } else if (this.o.style === 'picture'){ this.picture(g, W, H, H * .4);
    } else if (this.o.style === 'wave'){
      for (const [amp, al] of [[1, .28], [.72, .5], [.45, .95]]){ g.globalAlpha = al; g.fillStyle = fill(0, H, 0, 0); g.beginPath(); g.moveTo(0, H); const pt = i => [i / 47 * W, H - H * .02 - near(i) * amp * H * .93 * Math.min(1, Math.min(i, 47 - i) / 4)]; let [px, py] = pt(0); g.lineTo(px, py); for (let i = 1; i < 48; i++){ const [x, y] = pt(i); g.quadraticCurveTo(px, py, (px + x) / 2, (py + y) / 2); px = x; py = y; } g.lineTo(W, H); g.closePath(); g.fill(); } g.globalAlpha = 1;
    } else {
      const mid = this.o.style === 'mirror', w = W / 48, r = w * .3; g.fillStyle = mid ? fill(0, 0, W, 0) : fill(0, H, 0, 0);
      g.beginPath(); for (let i = 0; i < 48; i++){ const s = mid ? Math.abs(i - 23.5) * 2 | 0 : i, h = Math.max(r * 2, v[s] * (H - r * 2)), x = i * w + w * .2; g.roundRect(x, mid ? (H - h) / 2 : H - h, w * .6, h, r); } g.fill();
    }
  }
}
