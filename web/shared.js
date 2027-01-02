// Settings shared by the wallpaper page and the settings window.
// Built-in photos. They belong to their photographers, who gave them away for free: see licenses/photos.txt
const SCENES = [
  { id:'pier',  name:'Sunset Pier', weather:{ mist:20 }, photo:'photos/pier', title:'Sunset by the Pier', by:'Paul Carmona', user:'@sydneylens', place:'Strahan, Tasmania, Australia' },
  { id:'peaks', name:'Snowy Peaks', weather:{ snow:30, mist:20 }, photo:'photos/peaks', title:'Canazei Granite Ridges', by:'Benjamin Voros', user:'@vorosbenisop', place:'Canazei, Italy' },
];
const known = id => SCENES.some(x => x.id === id) ? id : id === 'sunny' || id === 'snow' ? 'peaks' : 'pier';   // the painted scenes from 0.6 are gone
function rng(seed){ return () => { seed |= 0; seed = seed + 0x6D2B79F5 | 0; let t = Math.imul(seed ^ seed >>> 15, 1 | seed);
  t = t + Math.imul(t ^ t >>> 7, 61 | t) ^ t; return ((t ^ t >>> 14) >>> 0) / 4294967296; }; }
const NO_WEATHER = { fog:0, mist:0, rain:0, storm:0, snow:0, petals:0, leaves:0, sun:0 };
const FONTS = {
  mincho:['Mincho','Mincho'], zen:['Zen','Zen Gothic'], chakra:['Chakra','Techno'],
  mochiy:['Mochiy','Mochiy Pop, playful'],
  unica:['Unica','Tall'], nunito:['Nunito','Rounded'],
  'cinzel':['Cinzel','Cinzel, fantasy'],
  'playfair-display':['Playfair','Playfair, elegant'],
  'cormorant-garamond':['Cormorant','Cormorant, storybook'],
  'josefin-sans':['Josefin','Josefin, vintage'],
  'quicksand':['Quicksand','Quicksand, soft'],
  'comfortaa':['Comfortaa','Comfortaa, bubbly'],
  'bebas-neue':['Bebas','Bebas, poster'],
  'righteous':['Righteous','Righteous, retro'],
  'orbitron':['Orbitron','Orbitron, sci-fi'],
  'vt323':['VT323','VT323, old terminal'],
  'press-start-2p':['PressStart','Press Start, pixel'],
  'major-mono-display':['MajorMono','Major Mono, odd'],
  'great-vibes':['GreatVibes','Great Vibes, calligraphy'],
  'dancing-script':['Dancing','Dancing Script, handwritten'],
  'pacifico':['Pacifico','Pacifico, brush'],
  'caveat':['Caveat','Caveat, notebook'],
};
const fontOf = f => f.startsWith('pc:') ? JSON.stringify(f.slice(3)) : (FONTS[f] || FONTS.zen)[0];   // pc: = a font installed on this PC
const DEFAULT_SCENE = {
  save:'',                                  // id of the saved wallpaper this belongs to, if any
  type:'scene', scene:'pier',              // type: scene | video | image
  video:'', image:'',
  fit:'cover', zoom:100, posX:50, posY:50,
  trimStart:0, trimEnd:0, speed:100, volume:0, smoothLoop:true,
  bright:100, contrast:100, sat:100, hue:0, blur:0, dim:0,
  weather:{ ...NO_WEATHER, mist:20 }, wind:30, parallax:35,
  viz:{ on:false, style:'ring', x:50, y:50, size:100, power:50, pulse:40, pic:'', picSize:100, picRound:false, font:'zen', color:'auto', accent:'auto', glow:30, opacity:90 },
  glass:{ on:false, fog:65, drops:45, wipe:true, refog:40 },
  ripple:{ on:false, power:50, last:50 },   // water rings that follow the mouse
  enh:{ on:false, sharp:50, clarity:30, clean:25, vivid:20 },
  char:{ on:false, path:'', x:75, y:58, size:80, sway:30 },
  clock:{ on:true, x:50, y:16, size:100, font:'mincho', color:'auto', h24:true, seconds:false, date:true, glow:40, opacity:100 },
  calendar:{ on:true, x:87, y:27, size:100, font:'zen', color:'auto', panel:35, monday:true, accent:'auto', panelColor:'auto', radius:35, glow:40, opacity:100 },
  stats:{ on:false, x:87, y:58, size:100, font:'zen', color:'auto', panel:35, accent:'auto', panelColor:'auto', radius:35, glow:40, opacity:100, own:false },
  np:{ on:false, x:50, y:80, size:100, panel:82, radius:45, font:'zen', color:'auto', accent:'auto', panelColor:'auto', glow:20, opacity:100 },
  songs:{ on:false, x:12, y:47, size:100, panel:55, radius:35, font:'zen', color:'auto', accent:'auto', panelColor:'auto', glow:20, opacity:100 },
  todo:{ on:false, x:12, y:27, size:100, panel:55, radius:35, font:'zen', color:'auto', accent:'auto', panelColor:'auto', glow:20, opacity:100 },
  focus:{ on:false, x:12, y:68, size:100, panel:55, radius:35, font:'zen', color:'auto', accent:'auto', panelColor:'auto', glow:20, opacity:100 },
  apps:{ on:false, x:87, y:80, size:100, cols:4, labels:true, panel:35, radius:35, font:'zen', color:'auto', accent:'auto', panelColor:'auto', glow:20, opacity:100 },
};
const VIZ_SPOT = { ring:[50, 50], picture:[50, 50], bars:[50, 88], mirror:[50, 82], wave:[50, 89] };
const DEFAULT_FOCUS = { work:25, rest:5, long:15, rounds:4, auto:true, sound:true };
const DEFAULT_MINI = { on:false, size:100, see:35, songs:true }, DEFAULT_DISCORD = { on:false, id:'' }, DEFAULT_MOON = { on:false, soft:false };   // the pinned player, the song on your Discord profile, and the moon button
const DEFAULT_GLOBAL = { sameAll:true, gpu:'', fps:30, scale:75, pauseCovered:true, pauseGame:true, pauseBattery:false,
  screens:{},                              // per screen: off, and whether it takes part in Cycle
  stream:{ hide:true, freeze:true, obs:false },
  cycle:{ on:false, mode:'every', every:30, what:'saves', order:'order', times:[{ at:'06:00', id:'scene:peaks' }, { at:'18:00', id:'scene:pier' }] } };

const photoOf = id => (SCENES.find(x => x.id === id) || {}).photo;
const ENHANCE = { Natural:{ sharp:35, clarity:15, clean:15, vivid:10 }, Crisp:{ sharp:70, clarity:40, clean:20, vivid:20 }, Vivid:{ sharp:50, clarity:50, clean:25, vivid:60 }, 'Fix old video':{ sharp:55, clarity:25, clean:75, vivid:20 } };
// Ready-made widget colors: text, accent, panel
const PALETTES = [
  ['Moonlight','#eaf2ff','#a9cdf5','#0a1230'], ['Eclipse','#ffe3d0','#f0a27c','#2a1020'], ['Sakura','#ffe6ef','#f58fb5','#4a1c36'], ['Mint','#e2fff4','#6fe0b5','#0b2c2a'],
  ['Lavender','#f1eaff','#b79cff','#1f1640'], ['Gold','#fff3d2','#f5c451','#2b210c'], ['Neon','#d9fbff','#ff5fd2','#0a0f2c'], ['Ink','#1d2140','#c2456f','#ffffff'],
];
const WEB_VERSION = '0.10';                         // must match AssemblyVersion in src/LunarWall.cs
const WIDGETS = ['clock', 'calendar', 'stats', 'viz', 'np', 'songs', 'todo', 'focus', 'apps'];
const isGif = u => /\.gif([?#]|$)/i.test(u) || u.includes('#gif');
const isObj = o => o && typeof o === 'object' && !Array.isArray(o);
function merge(base, over){
  const out = {};
  for (const k in base) out[k] = isObj(base[k]) ? merge(base[k], (over && over[k]) || {}) : (over && over[k] != null ? over[k] : base[k]);
  return out;
}
const globalOf = cfg => { const g = merge(DEFAULT_GLOBAL, (cfg && cfg.global) || {}); g.screens = JSON.parse(JSON.stringify((cfg && cfg.global && cfg.global.screens) || {})); g.cycle.times = g.cycle.times.map(t => ({ ...t, id:t.id.startsWith('scene:') ? 'scene:' + known(t.id.slice(6)) : t.id })); return g; };
function sceneOf(cfg, key){
  const all = (cfg && cfg.scenes) || {};
  const own = !globalOf(cfg).sameAll && all[key];
  const s = merge(DEFAULT_SCENE, own || all.all || {}); s.scene = known(s.scene); return s;
}
const host = window.chrome && window.chrome.webview;
const toHost = m => { if (host) host.postMessage(JSON.stringify(m)); };
