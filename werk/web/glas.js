// Vloeibaar glas: tekent alle glazen vlakken in één keer op de grafische kaart.
// Het glas buigt en vervaagt het echte beeld van Wallpaper Engine dat erachter ligt.
import { klem } from './motor.js';

const KOP = '#version 300 es\nprecision highp float;\n';

const V_VLAK = KOP + `
const vec2 P[3]=vec2[3](vec2(-1.,-1.),vec2(3.,-1.),vec2(-1.,3.));
out vec2 uv; void main(){ gl_Position=vec4(P[gl_VertexID],0.,1.); uv=P[gl_VertexID]*.5+.5; }`;

// Nieuw beeld + vorig beeld + eventueel gamebeeld samenvoegen (bron is BGRA en staat ondersteboven)
const F_MENG = KOP + `
in vec2 uv; out vec4 o; uniform sampler2D a,b,held; uniform float t,heldA; uniform vec4 heldVak;
void main(){ vec2 p=vec2(uv.x,1.-uv.y); vec3 k=mix(texture(a,p).bgr,texture(b,p).bgr,t);
 if(heldA>.001){ vec2 q=heldVak.xy+p*heldVak.zw; float m=heldA*(1.-smoothstep(.42,.92,p.y)); k=mix(k,texture(held,q).rgb*.82,m); }
 o=vec4(k,1.); }`;

const F_NEER = KOP + `
in vec2 uv; out vec4 o; uniform sampler2D a; uniform vec2 h;
void main(){ vec4 s=texture(a,uv)*4.; s+=texture(a,uv-h)+texture(a,uv+h)+texture(a,uv+vec2(h.x,-h.y))+texture(a,uv-vec2(h.x,-h.y)); o=s/8.; }`;

const F_OP = KOP + `
in vec2 uv; out vec4 o; uniform sampler2D a; uniform vec2 h;
void main(){ vec4 s=texture(a,uv+vec2(-h.x*2.,0.))+texture(a,uv+vec2(0.,h.y*2.))+texture(a,uv+vec2(h.x*2.,0.))+texture(a,uv+vec2(0.,-h.y*2.));
 s+=(texture(a,uv+vec2(-h.x,h.y))+texture(a,uv+h)+texture(a,uv+vec2(h.x,-h.y))+texture(a,uv-h))*2.; o=s/12.; }`;

const RUIS = `float ruis(vec2 p){ return fract(sin(dot(p,vec2(12.9898,78.233)))*43758.5453)-.5; }
vec4 korrel(vec2 p,float a){ return vec4(ruis(p),ruis(p+17.3),ruis(p+41.7),ruis(p+73.1))/255.*smoothstep(0.,.012,a); }`; // fijne korrel tegen zichtbare randjes in donkere verlopen

// Achterlaag: leesbaarheid, waas achter panelen en gamebeeld
const F_ACHTER = KOP + RUIS + `
in vec2 uv; out vec4 o; uniform sampler2D zwaar,held; uniform float waas,vignet,heldA,dim,helder,boven; uniform vec4 heldVak; uniform vec3 tint; uniform vec2 maat;
void main(){ vec2 p=vec2(uv.x,1.-uv.y); vec4 k=vec4(0.);
 if(heldA>.001){ vec2 q=heldVak.xy+p*heldVak.zw; float m=heldA*(1.-smoothstep(.42,.92,p.y))*smoothstep(0.,.06,p.x+.05); k=vec4(texture(held,q).rgb*.9*m,m); }
 float v=vignet*max(smoothstep(.30,1.05,p.y)*.62,(1.-smoothstep(.0,.46,length((p-vec2(.0,.0))*vec2(1.,maat.y/maat.x*2.2))))*.42);
 v=min(.88,v*(1.+.85*smoothstep(.10,.42,helder))); v=max(v,boven*(1.-smoothstep(.02,.17,p.y))*(.34+.40*smoothstep(.08,.40,helder)));
 k=vec4(mix(k.rgb,tint*.35*k.a,v),k.a); k=k+vec4(tint*.16*v,v)*(1.-k.a);
 if(waas>.001){ vec3 z=texture(zwaar,uv).rgb; float l=dot(z,vec3(.2126,.7152,.0722)); z=mix(vec3(l),z,1.25)*mix(1.,.56,dim)+tint*.05; k=mix(k,vec4(z,1.),waas); }
 o=k+korrel(gl_FragCoord.xy,k.a); }`;

const V_GLAS = KOP + `
layout(location=0) in vec2 hoek; layout(location=1) in vec4 iVak; layout(location=2) in vec4 iVorm;
layout(location=3) in vec4 iStijl; layout(location=4) in vec4 iLicht; layout(location=5) in vec4 iKleur;
uniform vec2 maat; out vec2 p; flat out vec4 vak; flat out vec4 vorm; flat out vec4 stijl; flat out vec4 licht; flat out vec4 kleur;
void main(){
 p=hoek*(iVak.zw+84.); vec2 q=p*iVorm.y;
 float cz=cos(iLicht.w),sz=sin(iLicht.w); q=vec2(q.x*cz-q.y*sz,q.x*sz+q.y*cz);
 float sx=sin(iVorm.z),cx=cos(iVorm.z),sy=sin(iVorm.w),cy=cos(iVorm.w);
 float x1=q.x*cy,z1=-q.x*sy,y2=q.y*cx-z1*sx,z2=q.y*sx+z1*cx,w=1.-z2/1400.;
 vec2 s=iVak.xy+vec2(x1,y2)/w; vec2 n=vec2(s.x/maat.x*2.-1.,1.-s.y/maat.y*2.);
 gl_Position=vec4(n*w,0.,w); vak=iVak; vorm=iVorm; stijl=iStijl; licht=iLicht; kleur=iKleur; }`;

const F_GLAS = KOP + RUIS + `
in vec2 p; flat in vec4 vak; flat in vec4 vorm; flat in vec4 stijl; flat in vec4 licht; flat in vec4 kleur; out vec4 o;
uniform sampler2D scherp,midden,zwaar; uniform vec2 maat; uniform float schaal,helder; uniform vec3 tint;
float N=2.55;
float vorming(vec2 q,vec2 b,float r){ q=abs(q)-b+r; vec2 m=max(q,0.)+1e-4; float l=pow(pow(m.x,N)+pow(m.y,N),1./N); return min(max(q.x,q.y),0.)+l-r; }
void main(){
 vec2 b=vak.zw; float r=min(vorm.x,min(b.x,b.y)); if(vorm.x>min(b.x,b.y)-1.) N=2.; float d=vorming(p,b,r); float aa=max(fwidth(d),.0001);
 float binnen=clamp(.5-d/aa,0.,1.); float foc=licht.z, alfa=stijl.w;
 // schaduw en kleurgloed buiten het glas
 float ds=vorming(p-vec2(0.,8.+12.*foc),b,r); float sch=(.26+.16*foc)*exp(-max(ds,0.)/(15.+17.*foc));
 float gl=kleur.a*exp(-max(d,0.)/(16.+20.*foc)); vec4 buiten=vec4(kleur.rgb*gl*.55,min(1.,sch+gl*.30));
 buiten*=1.-smoothstep(56.,82.,d);
 if(binnen<.002){ o=buiten*alfa; o+=korrel(gl_FragCoord.xy,o.a); return; }
 vec2 e=vec2(.75,0.); vec2 n=vec2(vorming(p+e,b,r)-vorming(p-e,b,r),vorming(p+e.yx,b,r)-vorming(p-e.yx,b,r)); n/=max(length(n),1e-4);
 // lenswerking: aan de rand wordt het beeld naar binnen gebogen
 float rand=min(r,30.); float t=clamp(-d/rand,0.,1.); float bol=pow(1.-t,2.4);
 vec2 scr=vec2(gl_FragCoord.x,maat.y*schaal-gl_FragCoord.y)/schaal; vec2 buig=-n*bol*42.*vorm.y;
 vec2 u0=scr/maat; vec2 ub=(scr+buig)/maat; vec2 dk=buig/maat*.11;
 #define T(s,u) texture(s,vec2((u).x,1.-(u).y)).rgb
 vec3 k=mix(T(midden,ub),T(zwaar,ub),stijl.z);
 if(bol>.015){ vec3 f=vec3(T(scherp,ub+dk).r,T(scherp,ub).g,T(scherp,ub-dk).b); k=mix(k,f,bol*.62); }
 float l=dot(k,vec3(.2126,.7152,.0722)); k=mix(vec3(l),k,1.32);
 // het glas past zich aan: waar het beeld erachter licht is, wordt het glas donkerder zodat witte letters leesbaar blijven
 float lz=max(dot(T(zwaar,u0),vec3(.2126,.7152,.0722)),l*.80); float ld=lz<.27?lz:.27+(lz-.27)*.20; k*=mix(ld/max(lz,.001),1.,bol*.45); k*=1.+.20*foc;
 k=mix(k,tint,stijl.y); k+=stijl.x*(1.-k*.45);
 float hy=clamp(.5+p.y/(2.*b.y),0.,1.); k+=(1.-hy)*(1.-hy)*.035;
 // licht op de randen
 vec2 L=normalize(vec2(-.55-licht.x*.5,-.84-licht.y*.4)); float ndl=dot(n,L);
 float ring=smoothstep(1.7,.45,abs(d+.95)); float g1=pow(max(ndl,0.),1.6),g2=pow(max(-ndl,0.),2.4);
 k+=ring*(.13+.52*g1+.30*g2)*(.85+.55*foc);
 k+=exp(d/7.)*(g1*.10+g2*.06)*(1.+foc);
 vec2 sp=p/b-licht.xy*vec2(.55,.75)+vec2(0.,.55); k+=foc*.13*exp(-dot(sp,sp)*1.5);
 k+=kleur.rgb*kleur.a*.10*(1.-t*.6);
 k+=ruis(gl_FragCoord.xy)/255.;
 vec4 g=vec4(clamp(k,0.,1.),1.)*binnen; o=(g+buiten*(1.-binnen))*alfa; }`;

const PER = 20; // getallen per vlak

export class Glas {
  constructor(canvas) {
    this.c = canvas;
    const g = this.g = canvas.getContext('webgl2', {
      alpha: true,
      premultipliedAlpha: true,
      antialias: false,
      depth: false,
      stencil: false,
      powerPreference: 'high-performance',
      preserveDrawingBuffer: false
    });
    if (!g) throw new Error('geen 3D-videokaart');
    const inf = g.getExtension('WEBGL_debug_renderer_info'),
      naam = String(g.getParameter(inf ? inf.UNMASKED_RENDERER_WEBGL : g.RENDERER)),
      traag = /swiftshader|basic render|llvmpipe/i.test(naam);
    this.zwak = traag || /intel|iris|vega|radeon\(tm\) graphics|adreno/i.test(naam);
    this.kwal = traag ? .5 : 1;
    this.data = new Float32Array(PER * 96);
    this.n = 0;
    this.waas = 0;
    this.dim = 1;
    this.vignet = 1;
    this.boven = 0;
    this.heldA = 0;
    this.heldVerhouding = 1;
    this.tint = [.05, .08, .13];
    this.helder = .2;
    this.mat = 0;
    this.mengT = 1;
    this.vers = false;
    this.heeftBeeld = false;
    this.p = {
      meng: this.prog(V_VLAK, F_MENG), neer: this.prog(V_VLAK, F_NEER), op: this.prog(V_VLAK, F_OP),
      achter: this.prog(V_VLAK, F_ACHTER), glas: this.prog(V_GLAS, F_GLAS)
    };
    this.leeg = g.createVertexArray();
    this.vao = g.createVertexArray();
    g.bindVertexArray(this.vao);
    const h = g.createBuffer();
    g.bindBuffer(g.ARRAY_BUFFER, h);
    g.bufferData(g.ARRAY_BUFFER, new Float32Array([-1, -1, 1, -1, -1, 1, 1, 1]), g.STATIC_DRAW);
    g.enableVertexAttribArray(0);
    g.vertexAttribPointer(0, 2, g.FLOAT, false, 0, 0);
    this.buf = g.createBuffer();
    g.bindBuffer(g.ARRAY_BUFFER, this.buf);
    g.bufferData(g.ARRAY_BUFFER, this.data.byteLength, g.DYNAMIC_DRAW);
    for (let i = 0; i < 5; i++) {
      g.enableVertexAttribArray(1 + i);
      g.vertexAttribPointer(1 + i, 4, g.FLOAT, false, PER * 4, i * 16);
      g.vertexAttribDivisor(1 + i, 1);
    }
    g.bindVertexArray(null);
    this.beeldA = this.tex(1, 1, new Uint8Array([26, 18, 12, 255]));
    this.beeldB = this.tex(1, 1, new Uint8Array([26, 18, 12, 255]));
    this.heldTex = this.tex(1, 1, new Uint8Array([0, 0, 0, 255]));
    this.bw = this.bh = 0;
    this.lagen = [];
    g.disable(g.DEPTH_TEST);
    g.disable(g.CULL_FACE);
  }

  prog(v, f) {
    const g = this.g, p = g.createProgram();
    for (const [s, t] of [[g.VERTEX_SHADER, v], [g.FRAGMENT_SHADER, f]]) {
      const x = g.createShader(s);
      g.shaderSource(x, t);
      g.compileShader(x);
      if (!g.getShaderParameter(x, g.COMPILE_STATUS)) throw new Error('Glas: ' + g.getShaderInfoLog(x));
      g.attachShader(p, x);
    }
    g.linkProgram(p);
    if (!g.getProgramParameter(p, g.LINK_STATUS)) throw new Error('Glas: ' + g.getProgramInfoLog(p));
    const u = {};
    const n = g.getProgramParameter(p, g.ACTIVE_UNIFORMS);
    for (let i = 0; i < n; i++) {
      const a = g.getActiveUniform(p, i);
      u[a.name] = g.getUniformLocation(p, a.name);
    }
    return { p, u };
  }

  tex(w, h, data = null) {
    const g = this.g, t = g.createTexture();
    g.bindTexture(g.TEXTURE_2D, t);
    g.texImage2D(g.TEXTURE_2D, 0, g.RGBA8, w, h, 0, g.RGBA, g.UNSIGNED_BYTE, data);
    for (const [k, v] of [
      [g.TEXTURE_MIN_FILTER, g.LINEAR],
      [g.TEXTURE_MAG_FILTER, g.LINEAR],
      [g.TEXTURE_WRAP_S, g.CLAMP_TO_EDGE],
      [g.TEXTURE_WRAP_T, g.CLAMP_TO_EDGE]
    ])
      g.texParameteri(g.TEXTURE_2D, k, v);
    return t;
  }

  laag(w, h) {
    const g = this.g, t = this.tex(w, h), f = g.createFramebuffer();
    g.bindFramebuffer(g.FRAMEBUFFER, f);
    g.framebufferTexture2D(g.FRAMEBUFFER, g.COLOR_ATTACHMENT0, g.TEXTURE_2D, t, 0);
    return { t, f, w, h };
  }

  maat(w, h, schaal) {
    schaal *= this.kwal;
    this.w = w;
    this.h = h;
    this.schaal = schaal;
    const W = Math.round(w * schaal), H = Math.round(h * schaal);
    if (this.c.width !== W || this.c.height !== H) {
      this.c.width = W;
      this.c.height = H;
    }
  }

  bouwLagen(w, h) {
    const g = this.g;
    for (const l of this.lagen) {
      g.deleteTexture(l.t);
      g.deleteFramebuffer(l.f);
    }
    this.lagen = [];
    let a = w, b = h;
    for (let i = 0; i < 6; i++) {
      this.lagen.push(this.laag(Math.max(2, Math.round(a)), Math.max(2, Math.round(b))));
      a /= 2;
      b /= 2;
    }
    this.midden = this.laag(this.lagen[1].w, this.lagen[1].h);
    this.zwaar = this.laag(this.lagen[2].w, this.lagen[2].h);
    this.hulp = [
      null,
      null,
      this.laag(this.lagen[2].w, this.lagen[2].h),
      this.laag(this.lagen[3].w, this.lagen[3].h),
      this.laag(this.lagen[4].w, this.lagen[4].h)
    ];
  }

  // Nieuw beeld van de achtergrond (ruwe BGRA-punten)
  beeld(u8, w, h) {
    const g = this.g;
    if (w !== this.bw || h !== this.bh) {
      g.deleteTexture(this.beeldA);
      g.deleteTexture(this.beeldB);
      this.beeldA = this.tex(w, h, u8);
      this.beeldB = this.tex(w, h, u8);
      this.bw = w;
      this.bh = h;
      this.bouwLagen(w, h);
      this.mengT = 1;
    } else {
      const t = this.beeldA;
      this.beeldA = this.beeldB;
      this.beeldB = t;
      g.bindTexture(g.TEXTURE_2D, this.beeldB);
      g.texSubImage2D(g.TEXTURE_2D, 0, 0, 0, w, h, g.RGBA, g.UNSIGNED_BYTE, u8);
      this.mengT = this.heeftBeeld ? 0 : 1;
    }
    this.heeftBeeld = true;
    this.vers = true;
  }

  held(img) {
    const g = this.g;
    g.bindTexture(g.TEXTURE_2D, this.heldTex);
    g.texImage2D(g.TEXTURE_2D, 0, g.RGBA8, g.RGBA, g.UNSIGNED_BYTE, img);
    this.heldVerhouding = img.width / img.height;
    this.vers = true;
  }

  heldVak() { // beeldvullend, iets naar boven uitgelijnd
    const s = this.w / this.h, v = this.heldVerhouding;
    return v > s ? [(1 - s / v) * .5, 0, s / v, 1] : [0, (1 - v / s) * .3, 1, v / s];
  }

  begin() { this.n = 0; }

  vlak(x, y, w, h, r, o = {}) {
    if ((o.alfa ?? 1) < .004) return;
    if ((this.n + 1) * PER > this.data.length) {
      const d = new Float32Array(this.data.length * 2);
      d.set(this.data);
      this.data = d;
      const g = this.g;
      g.bindBuffer(g.ARRAY_BUFFER, this.buf);
      g.bufferData(g.ARRAY_BUFFER, d.byteLength, g.DYNAMIC_DRAW);
    }
    const d = this.data, i = this.n++ * PER, k = o.gloed;
    d[i] = x + w / 2;
    d[i + 1] = y + h / 2;
    d[i + 2] = w / 2;
    d[i + 3] = h / 2;
    d[i + 4] = r;
    d[i + 5] = o.schaal ?? 1;
    d[i + 6] = o.kx || 0;
    d[i + 7] = o.ky || 0;
    d[i + 8] = o.wit ?? .07;
    d[i + 9] = o.tint ?? .16;
    d[i + 10] = klem((o.waas ?? .25) + this.mat, 0, 1);
    d[i + 11] = o.alfa ?? 1;
    d[i + 12] = o.lx || 0;
    d[i + 13] = o.ly || 0;
    d[i + 14] = o.focus || 0;
    d[i + 15] = o.draai || 0;
    d[i + 16] = k ? k[0] / 255 : 0;
    d[i + 17] = k ? k[1] / 255 : 0;
    d[i + 18] = k ? k[2] / 255 : 0;
    d[i + 19] = k ? (o.gloedkracht ?? .5) : 0;
  }

  pas(p, doel, bron, u = {}) {
    const g = this.g;
    g.bindFramebuffer(g.FRAMEBUFFER, doel.f);
    g.viewport(0, 0, doel.w, doel.h);
    g.useProgram(p.p);
    g.activeTexture(g.TEXTURE0);
    g.bindTexture(g.TEXTURE_2D, bron.t);
    g.uniform1i(p.u.a, 0);
    g.uniform2f(p.u.h, .5 / bron.w * (u.ruim || 1), .5 / bron.h * (u.ruim || 1));
    g.drawArrays(g.TRIANGLES, 0, 3);
  }

  waasKeten() {
    const g = this.g, L = this.lagen, P = this.p;
    g.disable(g.BLEND);
    g.bindVertexArray(this.leeg);
    const m = P.meng, v = this.heldVak();
    g.bindFramebuffer(g.FRAMEBUFFER, L[0].f);
    g.viewport(0, 0, L[0].w, L[0].h);
    g.useProgram(m.p);
    [this.beeldA, this.beeldB, this.heldTex].forEach((t, i) => {
      g.activeTexture(g.TEXTURE0 + i);
      g.bindTexture(g.TEXTURE_2D, t);
    });
    g.uniform1i(m.u.a, 0);
    g.uniform1i(m.u.b, 1);
    g.uniform1i(m.u.held, 2);
    g.uniform1f(m.u.t, this.mengT);
    g.uniform1f(m.u.heldA, this.heldA);
    g.uniform4f(m.u.heldVak, ...v);
    g.drawArrays(g.TRIANGLES, 0, 3);
    for (let i = 1; i < 6; i++) this.pas(P.neer, L[i], L[i - 1]);
    this.pas(P.op, this.midden, L[2]);
    this.pas(P.op, this.hulp[4], L[5]);
    this.pas(P.op, this.hulp[3], this.hulp[4]);
    this.pas(P.op, this.zwaar, this.hulp[3]);
  }

  teken() {
    const g = this.g;
    if (g.isContextLost()) return;
    if (!this.lagen.length) {
      this.bw = this.bh = 8;
      this.bouwLagen(8, 8);
      this.vers = true;
    }
    if (this.vers) {
      this.waasKeten();
      this.vers = false;
    }
    g.bindFramebuffer(g.FRAMEBUFFER, null);
    g.viewport(0, 0, this.c.width, this.c.height);
    g.clearColor(0, 0, 0, 0);
    g.clear(g.COLOR_BUFFER_BIT);
    g.enable(g.BLEND);
    g.blendFunc(g.ONE, g.ONE_MINUS_SRC_ALPHA);
    const a = this.p.achter, v = this.heldVak(), T = this.tint;
    if (this.waas > .001 || this.vignet > .001 || this.heldA > .001 || this.boven > .001) {
      g.bindVertexArray(this.leeg);
      g.useProgram(a.p);
      g.activeTexture(g.TEXTURE0);
      g.bindTexture(g.TEXTURE_2D, this.zwaar.t);
      g.activeTexture(g.TEXTURE1);
      g.bindTexture(g.TEXTURE_2D, this.heldTex);
      g.uniform1i(a.u.zwaar, 0);
      g.uniform1i(a.u.held, 1);
      g.uniform1f(a.u.waas, this.waas);
      g.uniform1f(a.u.dim, this.dim);
      g.uniform1f(a.u.vignet, this.vignet);
      g.uniform1f(a.u.helder, this.helder);
      g.uniform1f(a.u.boven, this.boven);
      g.uniform1f(a.u.heldA, this.heldA);
      g.uniform4f(a.u.heldVak, ...v);
      g.uniform3f(a.u.tint, ...T);
      g.uniform2f(a.u.maat, this.w, this.h);
      g.drawArrays(g.TRIANGLES, 0, 3);
    }
    if (this.n) {
      const p = this.p.glas;
      g.useProgram(p.p);
      g.bindVertexArray(this.vao);
      g.bindBuffer(g.ARRAY_BUFFER, this.buf);
      g.bufferSubData(g.ARRAY_BUFFER, 0, this.data, 0, this.n * PER);
      [this.lagen[0].t, this.midden.t, this.zwaar.t].forEach((t, i) => {
        g.activeTexture(g.TEXTURE0 + i);
        g.bindTexture(g.TEXTURE_2D, t);
      });
      g.uniform1i(p.u.scherp, 0);
      g.uniform1i(p.u.midden, 1);
      g.uniform1i(p.u.zwaar, 2);
      g.uniform2f(p.u.maat, this.w, this.h);
      g.uniform1f(p.u.schaal, this.schaal);
      g.uniform1f(p.u.helder, this.helder);
      g.uniform3f(p.u.tint, ...T);
      g.drawArraysInstanced(g.TRIANGLE_STRIP, 0, 4, this.n);
    }
    g.bindVertexArray(null);
  }
}

// Zonder bruikbare 3D-videokaart (oude pc, op afstand bediend) tekent dit een eenvoudige versie van hetzelfde glas,
// zonder breking
class GlasPlat {
  constructor(c, fout) {
    this.c = c;
    this.x = c.getContext('2d');
    this.fout = fout;
    this.zwak = false;
    this.kwal = 1;
    this.v = [];
    this.img = null;
    Object.assign(this, {
      waas: 0,
      dim: 1,
      vignet: 1,
      boven: 0,
      heldA: 0,
      tint: [.05, .08, .13],
      helder: .2,
      mat: 0,
      mengT: 1,
      vers: false,
      heeftBeeld: false
    });
  }

  maat(w, h, s) {
    this.w = w;
    this.h = h;
    this.schaal = s;
    const W = Math.round(w * s), H = Math.round(h * s);
    if (this.c.width !== W || this.c.height !== H) {
      this.c.width = W;
      this.c.height = H;
    }
  }

  beeld() { this.heeftBeeld = true; }
  held(i) { this.img = i; }
  begin() { this.v.length = 0; }

  vlak(x, y, w, h, r, o = {}) {
    if ((o.alfa ?? 1) >= .004) this.v.push([x, y, w, h, r, o]);
  }

  teken() {
    const x = this.x, k = this.tint.map(v => Math.round(v * 255)).join(',');
    x.setTransform(this.schaal, 0, 0, this.schaal, 0, 0);
    x.globalAlpha = 1;
    x.clearRect(0, 0, this.w, this.h);
    if (this.img && this.heldA > .001) {
      const s = Math.max(this.w / this.img.width, this.h / this.img.height),
        b = this.img.width * s,
        h = this.img.height * s;
      x.globalAlpha = this.heldA;
      x.drawImage(this.img, (this.w - b) / 2, (this.h - h) * .3, b, h);
      x.globalAlpha = 1;
    }
    const don = Math.max(this.waas * .86, this.vignet * .14);
    if (don > .001) {
      x.fillStyle = `rgba(${k},${don})`;
      x.fillRect(0, 0, this.w, this.h);
    }
    for (const [a, b, w, h, r, o] of this.v) {
      const f = o.focus || 0, vorm = () => {
        x.beginPath();
        x.roundRect(-w / 2, -h / 2, w, h, Math.min(r, w / 2, h / 2));
      };
      x.save();
      x.globalAlpha = klem(o.alfa ?? 1, 0, 1);
      x.translate(a + w / 2, b + h / 2);
      x.rotate(o.draai || 0);
      x.scale(o.schaal ?? 1, o.schaal ?? 1);
      vorm();
      x.fillStyle =
        `rgba(${k},${klem(.44 + .36 * klem((o.waas ?? .25) + this.mat, 0, 1) + .2 * this.helder, 0, .92).toFixed(3)}`
          + `)`;
      x.fill();
      x.fillStyle = `rgba(255,255,255,${((o.wit ?? .07) + .045).toFixed(3)})`;
      x.fill();
      if (o.gloed) {
        x.fillStyle = `rgba(${o.gloed.map(v => v | 0).join(',')},${((o.gloedkracht ?? .5) * .3).toFixed(3)})`;
        x.fill();
      }
      const l = x.createLinearGradient(0, -h / 2, 0, h / 2);
      l.addColorStop(0, `rgba(255,255,255,${(.36 + .3 * f).toFixed(2)})`);
      l.addColorStop(.5, 'rgba(255,255,255,.08)');
      l.addColorStop(1, `rgba(255,255,255,${(.16 + .2 * f).toFixed(2)})`);
      x.strokeStyle = l;
      x.lineWidth = 1.3;
      x.stroke();
      x.restore();
    }
  }
}

export function maakGlas(canvas) {
  try {
    return new Glas(canvas);
  } catch (e) {
    const n = canvas.cloneNode();
    canvas.replaceWith(n);
    return new GlasPlat(n, e.message);
  }
}
