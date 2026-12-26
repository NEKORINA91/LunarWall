// Enhance: cleans, upscales and sharpens your own videos, GIFs and photos on the GPU.
// Step 1 smooths noise and compression blocks, step 2 upscales, step 3 sharpens and adds depth and color.
// A photo is processed once. A video or GIF is processed once per frame.
class Enhancer {
  constructor(){
    this.cv = document.createElement('canvas'); const gl = this.gl = this.cv.getContext('webgl2', { alpha:true, premultipliedAlpha:true, antialias:false, depth:false, powerPreference:'low-power' });
    this.ok = !!gl; if (!gl) return;
    this.cv.addEventListener('webglcontextlost', () => { this.ok = false; });
    const V = '#version 300 es\nin vec2 a;out vec2 u;void main(){u=a*.5+.5;gl_Position=vec4(a,0.,1.);}';
    const H = '#version 300 es\nprecision highp float;in vec2 u;out vec4 o;uniform sampler2D t,m;uniform vec2 px;uniform float k,sharp,clarity,vivid,alpha,dn;const vec3 Y=vec3(.299,.587,.114);\n';
    this.clean = this.prog(V, H + `void main(){vec4 c=texture(t,u);vec3 s=vec3(0.);float w=0.;float r=mix(.02,.11,k)*(1.+dn*2.6);
      for(int y=-2;y<=2;y++)for(int x=-2;x<=2;x++){vec3 q=texture(t,u+vec2(x,y)*px).rgb;vec3 d=q-c.rgb;float g=exp(-float(x*x+y*y)/4.5-dot(d,d)/(2.*r*r));s+=q*g;w+=g;}o=vec4(mix(c.rgb,s/w,min(1.,k*1.6)),c.a);}`);
    this.up = this.prog(V, H + `vec4 cr(vec2 uv){vec2 z=1./px,p=uv*z,b=floor(p-.5)+.5,f=p-b;vec2 w0=f*(-.5+f*(1.-.5*f)),w1=1.+f*f*(-2.5+1.5*f),w2=f*(.5+f*(2.-1.5*f)),w3=f*f*(-.5+.5*f);vec2 w=w1+w2,a=(b-1.)*px,c=(b+w2/w)*px,d=(b+2.)*px;
      vec4 s=texture(t,vec2(c.x,a.y))*w.x*w0.y+texture(t,vec2(a.x,c.y))*w0.x*w.y+texture(t,c)*w.x*w.y+texture(t,vec2(d.x,c.y))*w3.x*w.y+texture(t,vec2(c.x,d.y))*w.x*w3.y;return s/(w.x*w0.y+w0.x*w.y+w.x*w.y+w3.x*w.y+w.x*w3.y);}
      void main(){o=dn>.5?texture(t,u):clamp(cr(u),0.,1.);}`);
    this.fin = this.prog(V, H + `void main(){vec4 e=texture(t,u);vec3 c=e.rgb;
      vec3 n=texture(t,u+vec2(0,px.y)).rgb,s=texture(t,u-vec2(0,px.y)).rgb,l=texture(t,u-vec2(px.x,0)).rgb,r=texture(t,u+vec2(px.x,0)).rgb;
      vec3 lo=min(c,min(min(n,s),min(l,r))),hi=max(c,max(max(n,s),max(l,r)));vec3 am=sqrt(clamp(min(lo,1.-hi)/max(hi,.001),0.,1.));float ga=dot(am,Y);
      vec3 b=(n+s+l+r)*.25;vec3 q=c+(c-b)*ga*sharp*2.6;vec3 room=(hi-lo)*.34*sharp;c=clamp(q,lo-room,hi+room);
      vec2 z=vec2(textureSize(m,0));float L=clamp(log2(z.y/34.),0.,9.);vec2 j=exp2(L)/z*.7;vec3 g=(textureLod(m,u+j,L).rgb+textureLod(m,u-j,L).rgb+textureLod(m,u+vec2(j.x,-j.y),L).rgb+textureLod(m,u+vec2(-j.x,j.y),L).rgb)*.25;
      float y=dot(c,Y),d=clamp(y-dot(g,Y),-.3,.3);c+=d*clarity*.75*(1.-abs(2.*y-1.)*.75);
      y=dot(c,Y);float sat=max(c.r,max(c.g,c.b))-min(c.r,min(c.g,c.b));c=mix(vec3(y),c,1.+vivid*.85*(1.-clamp(sat,0.,1.)));
      c+=(fract(sin(dot(gl_FragCoord.xy,vec2(12.9898,78.233)))*43758.5453)-.5)/255.;o=vec4(clamp(c,0.,1.)*e.a,e.a)*alpha;}`);
    gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array([-1,-1,3,-1,-1,3]), gl.STATIC_DRAW); gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 2, gl.FLOAT, false, 0, 0);
    this.src = this.tex(gl.LINEAR_MIPMAP_LINEAR); this.a = this.target(); this.b = this.target(); gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
  }
  prog(v, f){ const gl = this.gl, p = gl.createProgram(); for (const [t, s] of [[gl.VERTEX_SHADER, v], [gl.FRAGMENT_SHADER, f]]){ const o = gl.createShader(t); gl.shaderSource(o, s); gl.compileShader(o); if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) console.error(gl.getShaderInfoLog(o)); gl.attachShader(p, o); } gl.bindAttribLocation(p, 0, 'a'); gl.linkProgram(p); p.u = {}; ['t','m','px','k','sharp','clarity','vivid','alpha','dn'].forEach(n => p.u[n] = gl.getUniformLocation(p, n)); return p; }
  tex(min){ const gl = this.gl, t = gl.createTexture(); gl.bindTexture(gl.TEXTURE_2D, t); [[gl.TEXTURE_WRAP_S, gl.CLAMP_TO_EDGE], [gl.TEXTURE_WRAP_T, gl.CLAMP_TO_EDGE], [gl.TEXTURE_MIN_FILTER, min], [gl.TEXTURE_MAG_FILTER, gl.LINEAR]].forEach(([k, v]) => gl.texParameteri(gl.TEXTURE_2D, k, v)); return t; }
  target(){ const gl = this.gl; return { t:this.tex(gl.LINEAR), f:gl.createFramebuffer(), w:0, h:0 }; }
  into(q, w, h){ const gl = this.gl; if (!q){ gl.bindFramebuffer(gl.FRAMEBUFFER, null); gl.viewport(0, 0, w, h); return; }
    if (q.w !== w || q.h !== h){ q.w = w; q.h = h; gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, q.t); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA8, w, h, 0, gl.RGBA, gl.UNSIGNED_BYTE, null); gl.bindFramebuffer(gl.FRAMEBUFFER, q.f); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, q.t, 0); }
    gl.bindFramebuffer(gl.FRAMEBUFFER, q.f); gl.viewport(0, 0, w, h); }
  pass(p, t, vals){ const gl = this.gl; gl.useProgram(p); gl.activeTexture(gl.TEXTURE1); gl.bindTexture(gl.TEXTURE_2D, this.src); gl.uniform1i(p.u.m, 1); gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, t); gl.uniform1i(p.u.t, 0); for (const n in vals) Array.isArray(vals[n]) ? gl.uniform2f(p.u[n], ...vals[n]) : gl.uniform1f(p.u[n], vals[n]); gl.drawArrays(gl.TRIANGLES, 0, 3); }
  /** Draw one or two pictures (two while a loop is fading). list = [[source, width, height, alpha]] */
  draw(list, e, box){
    const gl = this.gl; if (!this.ok || !list.length) return false; const [, sw, sh] = list[0]; if (!sw || !sh) return false;
    let k = (box.fit === 'contain' ? Math.min : Math.max)(box.w / sw, box.h / sh) * box.zoom; k = Math.min(k, Math.sqrt(4.2e6 / (sw * sh))); const W = Math.max(2, Math.round(sw * k)), H = Math.max(2, Math.round(sh * k));
    if (this.cv.width !== W || this.cv.height !== H){ this.cv.width = W; this.cv.height = H; }
    gl.pixelStorei(gl.UNPACK_FLIP_Y_WEBGL, true);
    list.forEach(([s, w, h, alpha], i) => {
      gl.disable(gl.BLEND); gl.activeTexture(gl.TEXTURE0); gl.bindTexture(gl.TEXTURE_2D, this.src); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, s); gl.generateMipmap(gl.TEXTURE_2D);
      let t = this.src; if (e.clean > 0 && k > .6){ this.into(this.a, w, h); this.pass(this.clean, t, { px:[1 / w, 1 / h], k:e.clean / 100, dn:e.dots ? 1 : 0 }); t = this.a.t; }
      this.into(this.b, W, H); this.pass(this.up, t, { px:[1 / w, 1 / h], dn:k < 1 ? 1 : 0 });
      this.into(null, W, H); if (i) gl.enable(gl.BLEND); this.pass(this.fin, this.b.t, { px:[Math.max(1, k * .62) / W, Math.max(1, k * .62) / H], sharp:e.sharp / 100, clarity:e.clarity / 100, vivid:e.vivid / 100, alpha });
    }); return true;
  }
  free(){ const x = this.gl && this.gl.getExtension('WEBGL_lose_context'); if (x) x.loseContext(); this.cv.remove(); }
}

/** Plays a GIF frame by frame, so it can be paused, sped up and enhanced (a normal <img> can't). */
class GifPlayer {
  constructor(url, onFrame, onFail){ this.on = true; this.speed = 1; this.i = 0; this.onFrame = onFrame;
    const x = new XMLHttpRequest(); x.open('GET', url); x.responseType = 'arraybuffer'; x.onerror = onFail;
    x.onload = async () => { try { const d = this.d = new ImageDecoder({ data:x.response, type:'image/gif' }); await d.tracks.ready; await d.completed; this.n = d.tracks.selectedTrack.frameCount; if (this.dead) return d.close(); this.step(); } catch (e) { console.warn(String(e)); if (!this.dead) onFail(); } }; x.send(); }
  async step(){ if (this.busy || this.dead || !this.d || !this.n) return; this.busy = true; clearTimeout(this.id); const t = performance.now(); let ms = 100;
    try { const { image } = await this.d.decode({ frameIndex:this.i }); if (!this.dead){ if (this.frame) this.frame.close(); this.frame = image; ms = Math.max(20, (image.duration || 1e5) / 1000); this.onFrame(); } else image.close(); } catch (e) { if (!this.dead) console.warn(String(e)); }
    this.busy = false; this.i = (this.i + 1) % this.n; if (this.on && this.n > 1 && !this.dead) this.id = setTimeout(() => this.step(), Math.max(4, ms / this.speed - (performance.now() - t))); }
  run(on){ if (this.on === on) return; this.on = on; clearTimeout(this.id); if (on) this.step(); }
  free(){ this.dead = true; clearTimeout(this.id); if (this.frame) this.frame.close(); this.frame = null; if (this.d) try { this.d.close(); } catch {} }
}
