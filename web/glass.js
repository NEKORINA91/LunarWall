// A window pane in front of the wallpaper: it fogs up, collects drops, and you can wipe it with the mouse.
class Glass {
  constructor(canvas){ this.cv = canvas; this.on = false; this.w = 2; this.h = 2; this.drips = []; this.last = 0; this.wet = 0;
    const m = this.mask = document.createElement('canvas'); m.width = 384; m.height = 216; this.mg = m.getContext('2d', { willReadFrequently:true }); this.mg.lineCap = this.mg.lineJoin = 'round'; }
  init(){
    const gl = this.gl = this.cv.getContext('webgl2', { alpha:true, premultipliedAlpha:true, antialias:false, depth:false, powerPreference:'low-power' }); if (!gl) return;
    this.cv.addEventListener('webglcontextlost', e => e.preventDefault()); this.cv.addEventListener('webglcontextrestored', () => { this.setup(); this.redo = true; }); this.setup();
  }
  setup(){
    const gl = this.gl, p = this.p = gl.createProgram();
    for (const [t, s] of [[gl.VERTEX_SHADER, '#version 300 es\nin vec2 a;out vec2 u;void main(){u=a*.5+.5;gl_Position=vec4(a,0.,1.);}'], [gl.FRAGMENT_SHADER, Glass.FS]]){ const o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) console.error(gl.getShaderInfoLog(o)); gl.attachShader(p, o); }
    gl.bindAttribLocation(p, 0, 'a'); gl.linkProgram(p); gl.useProgram(p); gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1,-1,3,-1,-1,3]), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    const tex = min => { const t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); [[gl.TEXTURE_WRAP_S, gl.MIRRORED_REPEAT], [gl.TEXTURE_WRAP_T, gl.MIRRORED_REPEAT], [gl.TEXTURE_MIN_FILTER, min], [gl.TEXTURE_MAG_FILTER, gl.LINEAR]].forEach(([k, v]) => gl.texParameteri(gl.TEXTURE_2D, k, v)); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, null); return t; };
    this.tb = tex(gl.LINEAR_MIPMAP_LINEAR); this.tm = tex(gl.LINEAR); this.l = {}; ['B','M','T','A','fog','drops','D','nd'].forEach(n => this.l[n] = gl.getUniformLocation(p, n)); gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true); this.maskNew = true;
  }
  set(o, behind, live){ this.o = o; this.behind = behind; this.live = live; if (o.on && !this.gl) this.init(); this.on = o.on && !!this.gl; this.cv.style.display = this.on ? 'block' : 'none'; this.redo = true; if (!this.on || !o.wipe) this.clear(); }
  clear(){ this.mg.clearRect(0, 0, 384, 216); this.drips = []; this.wet = 0; this.maskNew = true; }
  size(w, h){ if (this.cv.width !== w || this.cv.height !== h){ this.cv.width = w; this.cv.height = h; } }
  busy(){ return this.on && (this.o.drops > 0 || this.wet > 0 || this.live()); }
  wipe(x, y){
    const now = performance.now(), g = this.mg, X = x * 384, Y = y * 216; if (now - this.last > 350) this.px = null; this.last = now;
    if (this.px === null || this.px === undefined){ this.px = X; this.py = Y; } const d = Math.hypot(X - this.px, Y - this.py); if (d < .5 && this.wet) return;
    g.globalCompositeOperation = 'source-over'; g.filter = 'blur(2px)'; g.strokeStyle = '#fff'; g.lineWidth = 19; g.beginPath(); g.moveTo(this.px, this.py); g.lineTo(X + .01, Y); g.stroke(); g.filter = 'none';
    if (d > 3 && Math.random() < .13 && this.drips.length < 14) this.drips.push({ x:X + (Math.random() - .5) * 12, y:Y + 9, v:0, r:1.3 + Math.random() * 1.5, w:.4 + Math.random() * 1.5 });
    this.px = X; this.py = Y; this.wet = this.o.refog * 1.3; this.maskNew = true;
  }
  step(dt){
    const g = this.mg; if (this.wet <= 0) return; this.wet -= dt; if (this.wet <= 0) return this.clear();
    this.acc = (this.acc || 0) + dt; const every = this.o.refog / 62;
    if (this.acc > every){ const n = Math.min(20, this.acc / every | 0); this.acc -= n * every; g.globalCompositeOperation = 'destination-out'; g.fillStyle = `rgba(0,0,0,${1 - Math.pow(.97, n)})`; g.fillRect(0, 0, 384, 216); this.maskNew = true; }
    if (this.drips.length){ g.globalCompositeOperation = 'source-over'; g.fillStyle = 'rgba(255,255,255,.8)';
      for (const q of this.drips){ if ((q.w -= dt) > 0) continue; q.v += ((Math.random() < .03 ? 0 : 10 + q.r * 9) - q.v) * Math.min(1, dt * 1.5); const from = q.y; q.y += q.v * dt; q.x += Math.sin(q.y * .35 + q.r * 9) * dt * 1.6; q.r -= dt * .05; for (let y = from; y < q.y; y += .7){ g.beginPath(); g.arc(q.x, y, q.r * .75, 0, 7); g.fill(); } }
      this.drips = this.drips.filter(q => q.y < 222 && q.r > .7); this.maskNew = true; }
  }
  draw(t){
    const gl = this.gl; if (!this.on || gl.isContextLost()) return; this.step(Math.max(0, Math.min(.2, t - (this.t || t)))); this.t = t; const l = this.l;
    const b = this.behind(); gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, this.tb); if (b){ gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, b); gl.generateMipmap(gl.TEXTURE_2D); }
    gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D, this.tm); if (this.maskNew){ gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, this.mask); this.maskNew = false; }
    gl.viewport(0, 0, this.cv.width, this.cv.height); gl.uniform1i(l.B, 0); gl.uniform1i(l.M, 1); gl.uniform1f(l.T, t); gl.uniform1f(l.A, this.cv.width / this.cv.height); gl.uniform1f(l.fog, this.o.fog / 100); gl.uniform1f(l.drops, this.o.drops / 100);
    const D = new Float32Array(42); this.drips.forEach((q, i) => { D[i * 3] = q.x / 384; D[i * 3 + 1] = 1 - q.y / 216; D[i * 3 + 2] = q.r / 216 * 1.25; }); gl.uniform3fv(l.D, D); gl.uniform1i(l.nd, this.drips.length); gl.drawArrays(gl.TRIANGLES, 0, 3);
  }
}
Glass.FS = `#version 300 es
precision highp float; in vec2 u; out vec4 o; uniform sampler2D B,M; uniform float T,A,fog,drops; uniform vec3 D[14]; uniform int nd;
float h(vec2 p){ vec3 q=fract(vec3(p.xyx)*.1031); q+=dot(q,q.yzx+33.33); return fract((q.x+q.y)*q.z); }
float vn(vec2 p){ vec2 i=floor(p),f=fract(p); f=f*f*(3.-2.*f); return mix(mix(h(i),h(i+vec2(1,0)),f.x),mix(h(i+vec2(0,1)),h(i+1.),f.x),f.y); }
vec3 soft(vec2 p){ float L=4.2; vec2 j=exp2(L)/vec2(textureSize(B,0))*.75; return (textureLod(B,p+j,L).rgb+textureLod(B,p-j,L).rgb+textureLod(B,p+vec2(j.x,-j.y),L).rgb+textureLod(B,p+vec2(-j.x,j.y),L).rgb+textureLod(B,p,L).rgb)*.2; }
vec3 best=vec3(0.,0.,2.);                       // lens direction x,y and distance from the drop's centre (1 = edge)
float size=0.;
void lens(vec2 d,float r){ float q=length(d)/r; if(r>0.&&q<best.z){ best=vec3(d/r,q); size=r; } }
void main(){
  vec2 p=vec2(u.x*A,u.y); float clear=smoothstep(.12,.62,texture(M,u).a);
  if(drops>0.){
    for(int i=0;i<3;i++){ float f=float(i),s=i==0?11.:i==1?24.:46.; vec2 q=p*s+f*7.7,id=floor(q),g=fract(q)-.5; float k=h(id+f*31.),life=fract(T*(.012+.02*k)+k*9.);
      float r=(.11+.19*h(id+5.))*smoothstep(0.,.25,life)*smoothstep(1.,.93,life)*step(1.-drops*(i==0?.45:.85),h(id+17.+floor(T*(.012+.02*k)+k*9.)));
      vec2 c=(vec2(h(id+2.),h(id+9.))-.5)*.32; vec2 d=g-c; d.y*=.86; d.x*=1.+.25*sin(d.y*9.+k*20.); lens(d,r*(i==2?.8:1.)); }
    for(int i=0;i<2;i++){ float f=float(i),s=9.+f*6.; float x=p.x*s+f*3.3,col=floor(x),k=h(vec2(col,f+3.)); float sp=.035+.06*k; float y=u.y*1.15+T*sp+k*13.; float cell=floor(y),a=h(vec2(col,cell+f*50.));
      if(a>1.-drops*.62){ float yy=fract(y),wig=sin(u.y*17.+k*40.)*.07+sin(u.y*41.+a*30.)*.025; float gx=fract(x)-.5-(a-.5)*.26-wig; float stick=sin(T*(.5+k)+a*40.); float hy=.28+.13*stick+.05*sin(T*1.7+k*9.); float asp=s/1.15; float dy=(yy-hy)*asp; float r=.15+.07*a;
        lens(vec2(gx,dy*(dy>0.?.62:1.)),r);
        float above=yy-hy; if(above>0.){ float fade=smoothstep(.62,.0,above); clear=max(clear,smoothstep(r*.85,r*.35,abs(gx))*fade*.95);
          vec2 bq=vec2(gx,fract(yy*asp*1.7+a*7.)-.5); bq.y/=1.7; float br=.05*fade*step(.45,h(vec2(floor(yy*asp*1.7+a*7.),col))); lens(bq,br); } } }
  }
  for(int i=0;i<nd;i++){ vec2 d=vec2((u.x-D[i].x)*A,u.y-D[i].y); d.y*=d.y>0.?.6:1.; lens(d,D[i].z); }
  float mist=fog*(.74+.36*vn(p*2.3)+.10*vn(p*9.)+.14*(1.-u.y)); float a=clamp(mist*1.6,0.,1.)*(1.-clear);
  vec3 s=soft(u); float grain=(h(gl_FragCoord.xy)-.5)*.022; vec3 fogc=mix(s,vec3(.80,.86,.92)*(.42+.62*dot(s,vec3(.3,.59,.11))),.34*fog+.10)+grain;
  vec4 c=vec4(fogc*a,a);
  if(best.z<1.){ float q=best.z,b=q*q; vec2 n=best.xy; vec3 r=textureLod(B,u-n*vec2(1./A,1.)*(.05+.16*b)*1.5,1.).rgb; r*=1.12-.55*smoothstep(.55,1.,q)*(.55+.45*n.y); r+=.55*smoothstep(.34,.05,length(n-vec2(-.34,.42)))+.10*smoothstep(.2,.95,-n.y)*(1.-b);
    float e=smoothstep(1.,.86,q); c=vec4(r*e,e)+c*(1.-e); }
  o=c;
}`;
