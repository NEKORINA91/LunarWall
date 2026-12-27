// Weather drawn by the GPU on a see-through layer, so it works over scenes, images AND videos.
// Only the effects that are switched on get compiled in; with none on, nothing is drawn at all.
class Weather {
  constructor(canvas){ this.cv = canvas; this.key = null; this.lost = false; this.init();
    canvas.addEventListener('webglcontextlost', e => { e.preventDefault(); this.lost = true; });
    canvas.addEventListener('webglcontextrestored', () => { this.lost = false; this.key = null; this.init(); this.set(this.w, this.wind); }); }
  init(){
    const gl = this.gl = this.cv.getContext('webgl', { alpha:true, premultipliedAlpha:true, antialias:false, depth:false, powerPreference:'low-power' });
    if (!gl) return;
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1,-1,3,-1,-1,3]), gl.STATIC_DRAW);
    // soft tiling noise, used for fog and mist
    const N = 256, px = new Uint8Array(N * N), r = rng(9); const f = new Float32Array(N * N); let amp = 1, tot = 0;
    for (let cells = 4; cells <= 64; cells *= 2){ const g = Array.from({ length:cells * cells }, r), s = cells / N; tot += amp;
      for (let y = 0; y < N; y++) for (let x = 0; x < N; x++){ const X = x * s, Y = y * s, i = X | 0, j = Y | 0; let u = X - i, v = Y - j; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); const G = (a, b) => g[(b % cells) * cells + a % cells];
        f[y * N + x] += amp * ((G(i, j) * (1 - u) + G(i + 1, j) * u) * (1 - v) + (G(i, j + 1) * (1 - u) + G(i + 1, j + 1) * u) * v); } amp *= .5; }
    for (let i = 0; i < px.length; i++) px[i] = Math.max(0, Math.min(255, ((f[i] / tot - .5) * 1.7 + .5) * 255));
    gl.pixelStorei(gl.UNPACK_ALIGNMENT, 1); gl.bindTexture(gl.TEXTURE_2D, gl.createTexture()); gl.texImage2D(gl.TEXTURE_2D, 0, gl.LUMINANCE, N, N, 0, gl.LUMINANCE, gl.UNSIGNED_BYTE, px);
    [[gl.TEXTURE_WRAP_S, gl.REPEAT], [gl.TEXTURE_WRAP_T, gl.REPEAT], [gl.TEXTURE_MIN_FILTER, gl.LINEAR], [gl.TEXTURE_MAG_FILTER, gl.LINEAR]].forEach(([k, v]) => gl.texParameteri(gl.TEXTURE_2D, k, v));
  }
  set(w, wind){
    this.w = w; this.wind = wind; const gl = this.gl; if (!gl || this.lost) return;
    const on = ['fog','mist','rain','storm','snow','petals','leaves','sun'].filter(k => w[k] > 0 && !(k === 'storm' && !w.rain)); const key = on.join();
    if (key === this.key) return; this.key = key; this.active = on.length > 0;
    if (!this.active){ this.clear(); return; }
    const sh = (t, s) => { const o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) console.error(gl.getShaderInfoLog(o)); return o; };
    if (this.p) gl.deleteProgram(this.p);
    const p = this.p = gl.createProgram(); gl.attachShader(p, sh(gl.VERTEX_SHADER, 'attribute vec2 a;void main(){gl_Position=vec4(a,0.,1.);}'));
    gl.attachShader(p, sh(gl.FRAGMENT_SHADER, on.map(k => '#define ' + k.toUpperCase() + '\n').join('') + Weather.FS)); gl.bindAttribLocation(p, 0, 'a'); gl.linkProgram(p); gl.useProgram(p);
    gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    this.u = n => gl.getUniformLocation(p, n); this.loc = {}; ['R','T','W','fog','mist','rain','storm','snow','petals','leaves','sun'].forEach(n => this.loc[n] = this.u(n));
  }
  clear(){ const gl = this.gl; if (gl){ gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT); } }
  size(w, h){ if (this.cv.width !== w || this.cv.height !== h){ this.cv.width = w; this.cv.height = h; } }
  draw(t){
    const gl = this.gl, l = this.loc; if (!gl || this.lost || !this.active) return;
    gl.viewport(0, 0, this.cv.width, this.cv.height); gl.uniform2f(l.R, this.cv.width, this.cv.height); gl.uniform1f(l.T, t); gl.uniform1f(l.W, this.wind / 100);
    for (const k in NO_WEATHER) if (l[k]) gl.uniform1f(l[k], this.w[k] / 100);
    gl.drawArrays(gl.TRIANGLES, 0, 3);
  }
}
Weather.FS = `
precision highp float; uniform vec2 R; uniform float T,W,fog,mist,rain,storm,snow,petals,leaves,sun; uniform sampler2D N;
float h1(vec2 p){ p=fract(p*vec2(123.34,456.21)); p+=dot(p,p+45.32); return fract(p.x*p.y); }
float n(vec2 p){ return texture2D(N,p).r; }
vec4 o=vec4(0.);
void over(vec3 c,float a){ a=clamp(a,0.,1.); o=vec4(c*a,a)+o*(1.-a); }
void main(){
  vec2 uv=gl_FragCoord.xy/R; float A=R.x/R.y; vec2 p=vec2(uv.x*A,uv.y); float px=1./R.y;
#ifdef SUN
  { vec2 s=vec2(A*.86,1.08); vec2 d=p-s; float r=length(d); float a=atan(d.x,-d.y);
    float ray=n(vec2(a*.55+T*.004,.3+T*.003))*.6+n(vec2(a*1.3-T*.006,.7))*.4; ray=smoothstep(.42,.8,ray);
    over(vec3(1.,.93,.74),sun*(ray*.55*smoothstep(1.9,.15,r)+.5*exp(-r*2.2)));
    vec2 q=p*7.+vec2(T*.05*(1.+W),T*.03); vec2 id=floor(q); vec2 f=fract(q)-.5; float k=h1(id);
    f+=.3*vec2(sin(T*.3+k*40.),cos(T*.24+k*70.)); over(vec3(1.,.96,.82),step(.55,k)*sun*.75*smoothstep(.05,.0,length(f))*(.5+.5*sin(T*.8+k*50.))); }
#endif
#ifdef MIST
  { float w=T*(.004+.016*W); float m=n(vec2(p.x*.28-w,p.y*.5+T*.002))*.6+n(vec2(p.x*.6+w*.6,p.y*1.1-T*.003))*.4;
    float band=smoothstep(.0,.16,uv.y)*smoothstep(.85,.2,uv.y); over(vec3(.86,.91,.97),mist*(.12+.95*smoothstep(.38,.75,m))*band*.8); }
#endif
#ifdef FOG
  { float w=T*(.006+.03*W); vec2 q=vec2(p.x*.32-w,p.y*.55); float b=n(q*.7+vec2(w*.4,T*.002));
    float m=n(q+b*.16)*.55+n(q*2.1+vec2(-w*.7,b*.2))*.3+n(q*4.3-vec2(w,0.))*.15;
    float low=mix(1.,smoothstep(1.05,.0,uv.y),.72); over(vec3(.83,.87,.91),fog*(.3+1.1*smoothstep(.3,.72,m))*low); }
#endif
#ifdef SNOW
  for(int i=0;i<6;i++){ float f=float(i); float s=5.+f*3.6; float v=.34-.035*f; vec2 q=p*s; q.y+=T*v*s*.42; q.x-=T*W*.22*s*(1.-f*.09)+sin(T*.35+f*1.7+uv.y*3.)*.35; q+=f*7.31;
    vec2 id=floor(q),g=fract(q)-.5; float k=h1(id+f*13.); vec2 c=(vec2(h1(id+3.1),h1(id+7.7))-.5)*.62; float rad=(.035+.085*k)*(1.-f*.05); float soft=i==0?.09:.03;
    over(vec3(.96,.98,1.),step(1.-snow*.8,h1(id+21.))*smoothstep(rad+soft,rad-soft*.4,length(g-c))*(i==0?.45:.92-f*.09)); }
#endif
#ifdef RAIN
  { float sl=.06+W*.32; for(int i=0;i<4;i++){ float f=float(i); float s=17.+f*15.; vec2 q=vec2((p.x+p.y*sl)*s,p.y*(1.3+f*.55)); float col=floor(q.x); float k=h1(vec2(col,f*3.7)); q.y+=T*(2.5+k*.9+f*.15)+k*17.;
    float cell=floor(q.y); float z=h1(vec2(col+f*31.,cell)); float y=fract(q.y); float x=abs(fract(q.x)-.5-(k-.5)*.6);
    float line=smoothstep(.055,.0,x)*smoothstep(.0,.05,y)*smoothstep(.34,.05,y); over(vec3(.78,.87,1.),step(1.-rain*.85,z)*line*(.62-f*.1)); }
    over(vec3(.62,.71,.84),rain*.13*(1.-uv.y*.5)); }
#endif
#ifdef STORM
  { float b=floor(T/5.); float k=h1(vec2(b,4.)); float t=fract(T/5.)*5.-k*3.5; float fl=step(0.,t)*(exp(-t*9.)+.7*step(.13,t)*exp(-(t-.13)*7.)); over(vec3(.84,.89,1.),step(1.-storm*.85,h1(vec2(b,9.)))*fl*.6*(.35+.65*uv.y)); }
#endif
#ifdef PETALS
  for(int i=0;i<5;i++){ float f=float(i); float s=3.4+f*2.1; vec2 q=p*s; q.y+=T*(.055+.01*f)*s; q.x+=-T*(.03+W*.16)*s+sin(T*.5+f*2.+uv.y*4.)*.3; q+=f*5.17;
    vec2 id=floor(q),g=fract(q)-.5; float k=h1(id+f*9.); g-=(vec2(h1(id+2.3),h1(id+8.9))-.5)*.55; float a=k*6.28+T*(.5+k)*(k>.5?1.:-1.); g=mat2(cos(a),-sin(a),sin(a),cos(a))*g;
    float tw=.35+.65*abs(sin(T*(.7+k)+k*30.)); g.y/=tw; float sz=.06+.05*k; vec2 e=g/sz; e.x*=1.+.35*e.y; float notch=smoothstep(.0,.35,length((e-vec2(0.,1.05))*vec2(1.6,1.)));
    float d=smoothstep(1.,1.-(i==0?.6:.16)-px*s/sz,length(e*vec2(1.35,1.)))*notch; over(mix(vec3(1.,.66,.78),vec3(1.,.9,.94),clamp(.5+e.y*.5,0.,1.)),step(1.-petals*.75,h1(id+17.))*d*(i==0?.6:.95-f*.1)); }
#endif
#ifdef LEAVES
  for(int i=0;i<5;i++){ float f=float(i); float s=2.7+f*1.7; vec2 q=p*s; q.y+=T*(.062+.011*f)*s; q.x+=-T*(.02+W*.17)*s+sin(T*.62+f*2.3+uv.y*5.)*.36; q+=f*6.41;
    vec2 id=floor(q),g=fract(q)-.5; float k=h1(id+f*11.),k2=h1(id+4.4); g-=(vec2(h1(id+5.3),h1(id+1.9))-.5)*.42; float a=k*6.28+sin(T*(.7+k2)+k*20.)*1.1+T*.16*(k2-.5); g=mat2(cos(a),-sin(a),sin(a),cos(a))*g;
    float tw=.42+.58*abs(cos(T*(.5+k2*.6)+k*30.)); g.x/=tw; float sz=.095+.05*k2; vec2 e=g/sz; float d,v; float aa=(i==0?.34:.05)+px*s/sz*1.5;
    if(k2>.52){ float an=atan(e.x,e.y+.12),r=length(e+vec2(0.,.12)); float L=.50+.40*pow(abs(cos(an*2.5)),1.5)+.07*cos(an*15.); L*=mix(1.,.62,smoothstep(1.9,3.1,abs(an))); d=smoothstep(L+aa,L-aa,r); v=smoothstep(.10,.0,abs(sin(an*2.5))*r)*step(r,L*.86); }
    else { float w=.44*sin(clamp((e.y+1.)*.5,0.,1.)*3.1416)*(1.+.06*sin(e.y*34.)); d=smoothstep(w+aa,w-aa,abs(e.x))*step(abs(e.y),1.); v=max(smoothstep(.05,.0,abs(e.x)),smoothstep(.09,.0,abs(fract((e.y-abs(e.x)*.9)*3.2)-.5)*.3)*.55); }
    d=max(d,smoothstep(.055+aa*.6,.0,abs(e.x-e.y*.05))*step(-1.5,e.y)*step(e.y,-.55));
    vec3 c=k<.3?vec3(.80,.24,.10):k<.6?vec3(.93,.48,.12):k<.82?vec3(.95,.70,.20):vec3(.60,.31,.15); c*=.84+.26*tw+.14*e.y; c=mix(c,c*.64,v*(i==0?.3:.75));
    over(clamp(c,0.,1.),step(1.-leaves*.7,h1(id+23.))*d*(i==0?.62:.97-f*.07)); }
#endif
  gl_FragColor=o;
}`;
