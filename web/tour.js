// The welcome tour: points at each part of the settings window and explains it.
// It opens by itself once, and again from the About page.
const Tour = (() => {
  const ALL = [
    { title:'Welcome to Lunar Wall', text:"Let's take a quick look around. It takes about a minute, and you can skip it any time.", moon:true },
    { at:'#roll', title:'Roll the moon', text:'Drag the moon across to turn night into day. It only changes the colors of this window, never your wallpaper.' },
    { at:'#view', title:'Your live preview', text:'This shows your wallpaper as it will look. Drag the clock or any other widget to move it.' },
    { at:'#shelf', title:'Pick a wallpaper', text:'Choose a photo, or use Add to bring in your own video, photo or GIF.' },
    { at:'#kept', title:'Keep the ones you like', text:'Save this look keeps the wallpaper with its weather and widgets. Your own videos and photos are kept here by themselves.' },
    { at:'aside', tab:'Picture', title:'Change the picture', text:'Adjust the colors here. With your own files you can also trim, crop and enhance.' },
    { at:'aside', tab:'Weather', title:'Add weather', text:'Mix rain, snow, petals and autumn leaves over any wallpaper. Try Water ripples and Foggy window with your mouse.' },
    { at:'aside', tab:'Widgets', title:'Clock and calendar', text:'Turn widgets on or off, and change their colors, fonts and size.' },
    { at:'aside', tab:'Music', title:'Music', text:'Turn on the song card, or keep it on top of your windows, keep songs you love with the heart, or add a visualizer that moves with your music.' },
    { at:'aside', tab:'Desk', title:'Things you can click', text:'A moon button for brightness and volume, a to-do list, a focus timer and shortcuts to your games and apps. Everything works right from your screen.' },
    { at:'aside', tab:'Screens', many:true, title:'A look for each screen', text:'Press a numbered screen to give it its own wallpaper, effects and widgets.' },
    { at:'aside', tab:'Cycle', title:'Change by itself', text:'Switch wallpapers every so often, or at times you choose, like a sunset at 6 PM.' },
    { at:'aside', tab:'System', title:'Keep it light', text:'Set the frame rate, choose when it pauses, and check how much power it uses.' },
    { title:'Look for the moon', text:'Lunar Wall lives near the clock on your taskbar, maybe under the ^ arrow. Left-click the moon to open this window. Right-click it for quick changes.', moon:true, keys:true },
  ];
  let STEPS = ALL, i = 0, back = '', box = null, hole, card, before = null;
  const put = () => {
    if (!box) return; const s = STEPS[i], t = s.at && document.querySelector(s.at), W = innerWidth, H = innerHeight, c = card.getBoundingClientRect(), gap = 16;
    if (!t){ hole.style.cssText = `left:${W / 2}px;top:${H / 2}px;width:0;height:0`; card.style.left = (W - c.width) / 2 + 'px'; card.style.top = (H - c.height) / 2 + 'px'; return; }
    const r = t.getBoundingClientRect(), p = s.at === 'aside' ? 0 : 8, x = Math.max(4, r.left - p), y = Math.max(4, r.top - p), w = Math.min(W - 4, r.right + p) - x, h = Math.min(H - 4, r.bottom + p) - y; hole.style.cssText = `left:${x}px;top:${y}px;width:${w}px;height:${h}px`;
    const left = v => Math.max(gap, Math.min(W - c.width - gap, v)), top = v => Math.max(gap, Math.min(H - c.height - gap, v)); let X, Y;
    if (x - gap - c.width > gap && s.at === 'aside'){ X = x - gap - c.width; Y = top(y + 90); } else if (y - gap - c.height > gap){ X = left(x + (w - c.width) / 2); Y = y - gap - c.height; } else if (y + h + gap + c.height < H - gap){ X = left(x + (w - c.width) / 2); Y = y + h + gap; } else if (x + w + gap + c.width < W - gap){ X = x + w + gap; Y = top(y); } else { X = left(x + (w - c.width) / 2); Y = top(H - c.height); }
    card.style.left = X + 'px'; card.style.top = Y + 'px';
  };
  function step(n){
    i = n; const s = STEPS[i], last = i === STEPS.length - 1; if (s.tab && tab !== s.tab){ tab = s.tab; $('#body').scrollTop = 0; draw(); } const t = s.at && document.querySelector(s.at); if (t && s.at !== 'aside') t.scrollIntoView({ block:'nearest' });
    const next = btn(last ? 'Start using it' : i ? 'Okay' : 'Show me', () => last ? end() : step(i + 1)), prev = btn('Back', () => step(i - 1)), skip = btn('Skip tour', end); next.className = 'btn go'; skip.className = 'quiet'; prev.hidden = !i;
    card.replaceChildren(...(s.moon ? [el('div', { className:'moon' })] : []), el('h2', { textContent:s.title, id:'tourTitle' }), el('p', { textContent:s.text, id:'tourText' }), ...(s.keys ? [el('p', { className:'note', textContent:'Ctrl + Alt + F9 freezes the wallpaper. Ctrl + Alt + F10 turns on stream mode.' })] : []), el('div', { className:'foot' }, last ? el('span') : skip, el('span', { className:'count', textContent:`${i + 1} of ${STEPS.length}` }), prev, next)); put(); next.focus({ preventScroll:true });
  }
  const keys = e => { if (e.key === 'Escape') end(); else if (e.key === 'ArrowRight' && i < STEPS.length - 1) step(i + 1); else if (e.key === 'ArrowLeft' && i) step(i - 1); else if (e.key === 'Tab'){ const b = [...card.querySelectorAll('button:not([hidden])')], at = b.indexOf(document.activeElement); b[(at + (e.shiftKey ? b.length - 1 : 1)) % b.length].focus(); } else return; e.preventDefault(); e.stopPropagation(); };
  function end(){ if (!box) return; box.remove(); box = null; removeEventListener('keydown', keys, true); removeEventListener('resize', put); tab = back; draw(); cfg.tour = true; flush(); if (before && before.isConnected) before.focus(); }
  function start(){ if (box) return; STEPS = ALL.filter(s => !s.many || monitors.length > 1); back = tab === 'About' ? 'Picture' : tab; before = document.activeElement; hole = el('div', { className:'hole' }); card = el('div', { className:'tip', role:'dialog', ariaModal:'true' }); card.setAttribute('aria-labelledby', 'tourTitle'); card.setAttribute('aria-describedby', 'tourText'); box = el('div', { id:'tour' }, hole, card); document.body.append(box); addEventListener('keydown', keys, true); addEventListener('resize', put); step(0); }
  return { start, get on(){ return !!box; } };
})();
