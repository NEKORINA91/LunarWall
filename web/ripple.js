// Water over the wallpaper: moving the mouse makes rings that spread, bounce off the edges and settle.
// The waves are worked out on a small grid. Once the water is still, nothing is drawn at all.
class Ripple {
  constructor(canvas){ this.cv = canvas; this.on = false; this.live = false; this.acc = 0; }
  init(){
    const gl = this.gl = this.cv.getContext('webgl2', { alpha:true, premultipliedAlpha:true, antialias:false, depth:false, powerPreference:'low-power' }); if (!gl) return;
    this.cv.addEventListener('webglcontextlost', e => e.preventDefault()); this.cv.addEventListener('webglcontextrestored', () => { this.setup(); this.grid(); }); this.setup();
  }
  setup(){
    const gl = this.gl, p = gl.createProgram(); this.id = null;
    for (const [t, s] of [[gl.VERTEX_SHADER, '#version 300 es\nin vec2 a;out vec2 u;void main(){u=a*.5+.5;gl_Position=vec4(a,0.,1.);}'], [gl.FRAGMENT_SHADER, Ripple.FS]]){ const o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) console.error(gl.getShaderInfoLog(o)); gl.attachShader(p, o); }
    gl.bindAttribLocation(p, 0, 'a'); gl.linkProgram(p); gl.useProgram(p); gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1,-1,3,-1,-1,3]), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    const tex = () => { const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); [[gl.TEXTURE_WRAP_S, gl.MIRRORED_REPEAT], [gl.TEXTURE_WRAP_T, gl.MIRRORED_REPEAT], [gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR]].forEach(([k, v]) => gl.texParameteri(gl.TEXTURE_2D, k, v)); return t; };
    this.tb = tex(); this.th = tex(); this.l = {}; ['B','H','S','G','O','k'].forEach(n => this.l[n] = gl.getUniformLocation(p, n)); gl.pixelStorei(gl.UNPACK_ALIGNMENT, 4);
  }
  // back(id) returns a picture of the wallpaper, or null when the one with that id is still right
  set(o, back){ this.o = o; this.back = back; if (o.on && !this.gl) this.init(); const on = o.on && !!this.gl; if (on !== this.on || !on) this.still(); this.on = on; }
  size(w, h){ if (this.cv.width !== w || this.cv.height !== h){ this.cv.width = w; this.cv.height = h; this.grid(); } }
  grid(){ const k = 320 / Math.max(this.cv.width, this.cv.height); this.w = Math.max(8, Math.round(this.cv.width * k)); this.h = Math.max(8, Math.round(this.cv.height * k)); this.a = new Float32Array(this.w * this.h); this.v = new Float32Array(this.w * this.h); this.still(); }
  still(){ if (this.a){ this.a.fill(0); this.v.fill(0); } this.live = false; this.px = null; this.id = null; this.cv.style.display = 'none'; }
  busy(){ return this.on && this.live; }
  drop(x, y, r, f){
    const X = x * this.w, Y = (1 - y) * this.h, R = Math.ceil(r * 2.2); for (let j = Math.max(1, Y - R | 0); j <= Math.min(this.h - 2, Y + R | 0); j++) for (let i = Math.max(1, X - R | 0); i <= Math.min(this.w - 2, X + R | 0); i++){ const d = ((i - X) ** 2 + (j - Y) ** 2) / (r * r); this.v[j * this.w + i] -= f * (1 - d) * Math.exp(-d); }
    if (!this.live){ this.live = true; this.acc = 0; this.cv.style.display = 'block'; }
  }
  move(x, y){
    if (!this.on || !this.a) return; const now = performance.now(); if (this.px === null || now - this.at > 400){ this.px = x; this.py = y; this.at = now; this.drop(x, y, 4, .22 * this.o.power / 50); return; } this.at = now;
    const dx = (x - this.px) * this.w, dy = (y - this.py) * this.h, d = Math.hypot(dx, dy); if (d < 1.5) return; const n = Math.min(40, Math.ceil(d / 4)), f = Math.min(.17, .05 + d * .008) * this.o.power / 50 / Math.max(1, n * .35); for (let i = 1; i <= n; i++) this.drop(this.px + (x - this.px) * i / n, this.py + (y - this.py) * i / n, 3.4, f); this.px = x; this.py = y;
  }
  step(){
    const { a, v, w, h } = this, keep = 1 - .034 * (1.35 - this.o.last / 100); let top = 0;
    for (let y = 1; y < h - 1; y++) for (let i = y * w + 1, e = y * w + w - 1; i < e; i++) v[i] = (v[i] + ((a[i - 1] + a[i + 1] + a[i - w] + a[i + w]) * .2 + (a[i - w - 1] + a[i - w + 1] + a[i + w - 1] + a[i + w + 1]) * .05 - a[i]) * .55) * keep;
    for (let i = 0; i < a.length; i++){ a[i] = (a[i] + v[i]) * .9985; const q = a[i] < 0 ? -a[i] : a[i]; if (q > top) top = q; }
    return top;
  }
  draw(dt, off){
    if (!this.on || !this.live || this.gl.isContextLost()) return; this.acc = Math.min(this.acc + dt, .1); let top = 1; while (this.acc >= 1 / 60){ this.acc -= 1 / 60; top = this.step(); } if (top < .0035) return this.still();
    const gl = this.gl, l = this.l, b = this.back(this.id); gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, this.tb); if (b){ gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, b.canvas); gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, false); this.id = b.id; }
    gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D, this.th); gl.texImage2D(gl.TEXTURE_2D, 0, gl.R16F, this.w, this.h, 0, gl.RED, gl.FLOAT, this.a);
    gl.viewport(0, 0, this.cv.width, this.cv.height); gl.uniform1i(l.B, 0); gl.uniform1i(l.H, 1); gl.uniform2f(l.G, this.w, this.h); gl.uniform2f(l.S, this.h / this.w, 1); gl.uniform2f(l.O, off[0], off[1]); gl.uniform1f(l.k, Math.min(1, top / .02)); gl.drawArrays(gl.TRIANGLES, 0, 3);
  }
}
Ripple.FS = `#version 300 es
precision highp float; in vec2 u; out vec4 o; uniform sampler2D B,H; uniform vec2 S,G,O; uniform float k;
float hq(vec2 p){ p=p*G-.5; vec2 i=floor(p),f=p-i; vec2 a=(1.-f)*(1.-f)*(1.-f)/6.,b=(4.-6.*f*f+3.*f*f*f)/6.,d=f*f*f/6.,c=1.-a-b-d; vec2 s0=a+b,s1=c+d,p0=i-.5+b/s0,p1=i+1.5+d/s1; p0=(p0)/G; p1=(p1)/G;
  return (texture(H,p0).r*s0.x+texture(H,vec2(p1.x,p0.y)).r*s1.x)*s0.y+(texture(H,vec2(p0.x,p1.y)).r*s0.x+texture(H,p1).r*s1.x)*s1.y; }
void main(){
  vec2 e=1.2/G; vec2 g=vec2(hq(u+vec2(e.x,0.))-hq(u-vec2(e.x,0.)),hq(u+vec2(0.,e.y))-hq(u-vec2(0.,e.y)));
  float s=length(g); vec2 q=g*S*.14; vec3 c=vec3(texture(B,u+q*1.04-O).r,texture(B,u+q-O).g,texture(B,u+q*.96-O).b);
  vec3 n=normalize(vec3(-g*7.,1.)); float hi=pow(max(dot(n,normalize(vec3(-.45,.62,.75))),0.),26.); float lit=dot(g,vec2(-.55,.83));
  c=c*(1.+clamp(lit*2.4,-.32,.42))+vec3(.88,.95,1.)*max(hi-.11,0.)*.55; float a=smoothstep(.0012,.012,s)*k; o=vec4(clamp(c,0.,1.)*a,a);
}`;
