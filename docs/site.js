// The controller at the top: click it, drag the sticks, or press a button on a real one (Gamepad API).
// Nothing here is sent anywhere.
{
  const $ = s => document.querySelector(s), root = document.documentElement, svg = $('.pad'), out = $('#sees'), hint = $('#hint');
  const calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const parts = [...svg.querySelectorAll('[data-i]')].sort((a, b) => a.dataset.i - b.dataset.i);
  const caps = [...svg.querySelectorAll('.cap')], centre = [[145, 160], [255, 160]];
  let touched = false, plugged = false;

  const state = { level: new Float32Array(18), stick: new Float32Array(4) }; // what the 3D model follows
  const level = (i, v) => { state.level[i] = v; if (parts[i]) parts[i].style.setProperty('--p', v); };
  let said = [0];
  const say = list => { if (list.length) { said = list; out.textContent = list.slice(0, 3).map(i => parts[i].dataset.x).join(' + '); } };
  const stick = (n, x, y) => { const far = Math.max(1, Math.hypot(x, y)); state.stick[n * 2] = x / far; state.stick[n * 2 + 1] = y / far; caps[n].setAttribute('transform', `translate(${x / far * 9} ${y / far * 9})`); };

  // Mouse, touch and keyboard
  const press = i => { if (!touched) { touched = true; parts.forEach((p, k) => level(k, 0)); } level(i, 1); say([i]); };
  parts.forEach((p, i) => {
    p.addEventListener('pointerdown', () => press(i));
    for (const e of ['pointerup', 'pointerleave', 'pointercancel', 'blur']) p.addEventListener(e, () => { if (!p.drag) level(i, 0); });
    p.addEventListener('keydown', e => { if (e.key === 'Enter' || e.key === ' ') { e.preventDefault(); press(i); } });
    p.addEventListener('keyup', () => level(i, 0));
  });
  [10, 11].forEach((i, n) => {
    const p = parts[i];
    p.addEventListener('pointerdown', e => { p.drag = true; p.setPointerCapture(e.pointerId); });
    p.addEventListener('pointermove', e => {
      if (!p.drag) return;
      const at = new DOMPoint(e.clientX, e.clientY).matrixTransform(svg.getScreenCTM().inverse());
      stick(n, (at.x - centre[n][0]) / 24, (at.y - centre[n][1]) / 24);
    });
    for (const e of ['pointerup', 'pointercancel']) p.addEventListener(e, () => { p.drag = false; level(i, 0); stick(n, 0, 0); });
  });

  // The 3D model. If the graphics card drops it, the flat drawing takes over and the model is built again.
  let tries = 4;
  const build = () => {
    let model = null;
    try { if (tries-- > 0 && window.pad3d) model = pad3d(svg, state, { press, release: i => level(i, 0), stick, lost: () => { svg.classList.add('plain'); setTimeout(build, 1500); } }); } catch (e) { console.error(e); }
    svg.classList.toggle('plain', !model);
  };
  requestAnimationFrame(() => setTimeout(build)); // the text first

  // Light colour: the page follows it
  const shine = c => {
    const v = [1, 3, 5].map(i => parseInt(c.slice(i, i + 2), 16) / 255).map(x => x <= .04045 ? x / 12.92 : ((x + .055) / 1.055) ** 2.4);
    const l = v[0] * .2126 + v[1] * .7152 + v[2] * .0722;
    root.style.setProperty('--light', c);
    root.style.setProperty('--on', 1.05 / (l + .05) >= (l + .05) / .0589 ? '#ffffff' : '#15181c');
  };
  document.querySelectorAll('.tones input').forEach(r => r.addEventListener('change', () => shine(r.value)));
  const chosen = $('.tones input:checked'); // browsers keep the choice when the page is reloaded
  if (chosen) shine(chosen.value);

  // A real controller. When Kolvolt runs, the browser may see it twice, so all of them are merged.
  const poll = () => {
    const pads = [...navigator.getGamepads()].filter(p => p && p.connected);
    if (!pads.length) { plugged = false; parts.forEach((p, i) => level(i, 0)); stick(0, 0, 0); stick(1, 0, 0); hint.textContent = hint.dataset.off; return; }
    const now = parts.map((p, i) => Math.max(...pads.map(g => g.buttons[i] ? g.buttons[i].value : 0)));
    now.forEach((v, i) => level(i, v));
    say(parts.map((p, i) => i).filter(i => now[i] > .3));
    for (const n of [0, 1]) {
      const [x, y] = pads.map(g => [g.axes[n * 2] || 0, g.axes[n * 2 + 1] || 0]).sort((a, b) => Math.hypot(...b) - Math.hypot(...a))[0];
      stick(n, x, y);
    }
    requestAnimationFrame(poll);
  };
  addEventListener('gamepadconnected', () => { if (plugged || !navigator.getGamepads) return; touched = plugged = true; hint.textContent = hint.dataset.on; poll(); });

  addEventListener('language', () => { say(said); hint.textContent = plugged ? hint.dataset.on : hint.dataset.off; });

  // Until somebody touches it, it plays by itself
  if (!calm) {
    const tune = [0, 1, 3, 2, 12, 15, 13, 14, 4, 5, 6, 7];
    let k = 0;
    const next = () => {
      if (touched) return;
      const i = tune[k++ % tune.length];
      level(i, 1); say([i]);
      setTimeout(() => { if (!touched) level(i, 0); }, 520);
      setTimeout(next, 1100);
    };
    setTimeout(next, 900);
  }
}

// The parts further down that can be tried out
{
  const $ = (s, from = document) => from.querySelector(s), calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  const percent = p => document.documentElement.lang === 'tr' ? '%' + p : p + '%';
  const drawn = [];
  const seen = (el, change) => new IntersectionObserver(([e]) => change(e.isIntersecting)).observe(el);

  // Screens
  const tabs = [...document.querySelectorAll('[role=tab]')];
  const open = t => tabs.forEach(x => { const on = x === t; x.setAttribute('aria-selected', on); x.tabIndex = on ? 0 : -1; $('#' + x.getAttribute('aria-controls')).hidden = !on; });
  tabs.forEach((t, i) => {
    t.addEventListener('click', () => open(t));
    t.addEventListener('keydown', e => { if (e.key === 'ArrowRight' || e.key === 'ArrowLeft') { const n = tabs[(i + 1) % tabs.length]; open(n); n.focus(); } });
  });

  // Battery: the colours of the app, a little softer, and its notification
  const charge = $('.charge'), amount = $('input', charge), toast = $('.toast'), note = $('span', toast), cells = [...charge.querySelectorAll('.cells i')];
  const showCharge = () => {
    const p = +amount.value, red = p <= 50 ? 255 : Math.floor((100 - p) * 255 / 50), green = p >= 50 ? 255 : Math.floor(p * 255 / 50);
    charge.style.setProperty('--charge', `rgb(${red} ${green} 0)`);
    $('.big', charge).textContent = percent(p); amount.setAttribute('aria-valuetext', percent(p));
    cells.forEach((c, i) => c.style.setProperty('--f', Math.max(0, Math.min(1, (p - i * 10) / 10))));
    toast.classList.toggle('away', p > 20);
    if (p <= 20) note.textContent = note.dataset.say.replace('#', percent(p));
  };
  amount.addEventListener('input', showCharge); drawn.push(showCharge);

  // Touchpad: moves the pointer on the small desktop, a tap clicks
  const touch = $('.touch'), slab = $('.slab'), tip = $('.tip'), cur = $('.cur'), icons = [...document.querySelectorAll('.desk i')];
  let at = [50, 50], last = null, way = 0;
  const clamp = (v, a, b) => Math.max(a, Math.min(b, v));
  slab.addEventListener('pointermove', e => {
    const b = slab.getBoundingClientRect(), x = clamp((e.clientX - b.left) / b.width * 100, 0, 100), y = clamp((e.clientY - b.top) / b.height * 100, 0, 100);
    if (!touch.classList.contains('live')) { const d = $('.desk').getBoundingClientRect(), c = cur.getBoundingClientRect(); at = [(c.left - d.left) / d.width * 100, (c.top - d.top) / d.height * 100]; touch.classList.add('live'); }
    if (last) { at = [clamp(at[0] + (x - last[0]) * 1.15, 0, 95), clamp(at[1] + (y - last[1]) * 1.15, 0, 92)]; way += Math.abs(x - last[0]) + Math.abs(y - last[1]); }
    last = [x, y];
    tip.style.left = x + '%'; tip.style.top = y + '%'; cur.style.left = at[0] + '%'; cur.style.top = at[1] + '%';
  });
  slab.addEventListener('pointerdown', e => { if (e.pointerType !== 'mouse') last = null; way = 0; tip.classList.add('hit'); slab.setPointerCapture(e.pointerId); });
  slab.addEventListener('pointerup', () => {
    tip.classList.remove('hit');
    if (way > 8) return;
    const c = cur.getBoundingClientRect();
    icons.forEach(i => { const b = i.getBoundingClientRect(); i.classList.toggle('on', c.left > b.left - 6 && c.left < b.right + 4 && c.top > b.top - 6 && c.top < b.bottom + 4); });
  });
  for (const n of ['pointerleave', 'pointercancel']) slab.addEventListener(n, () => { last = null; tip.classList.remove('hit'); });

  // Stick drift: the same sum as in the app
  const drift = $('.drift'), centre = $('input', drift), says = $('.says'), [stickDot, gameDot] = drift.querySelectorAll('.dot');
  let running = false;
  const showDrift = (ms = 0) => {
    const t = ms / 1000, x = .15 + .012 * Math.sin(t * 5.1), y = -.07 + .012 * Math.sin(t * 3.7 + 1), far = Math.hypot(x, y), dead = centre.value / 100, k = far <= dead ? 0 : (far - dead) / (1 - dead) / far;
    stickDot.setAttribute('transform', `translate(${x * 66} ${y * 66})`); gameDot.setAttribute('transform', `translate(${x * k * 66} ${y * k * 66})`);
    $('.dead').setAttribute('r', Math.max(.01, dead * 66)); $('b', drift).textContent = percent(+centre.value); centre.setAttribute('aria-valuetext', percent(+centre.value));
    const text = k ? says.dataset.walk : says.dataset.stay; if (says.textContent !== text) says.textContent = text;
    says.classList.toggle('ok', !k);
  };
  const loop = ms => { if (running) { showDrift(ms); requestAnimationFrame(loop); } };
  centre.addEventListener('input', () => showDrift(performance.now())); drawn.push(() => showDrift(performance.now()));
  if (!calm) seen(drift, on => { const was = running; running = on; if (on && !was) requestAnimationFrame(loop); });

  const draw = () => drawn.forEach(f => f());
  draw(); addEventListener('language', draw);
}

// Changing the language swaps the words in place, so the controller, its colour and the scroll position stay as they are
{
  let shown = location.pathname, turn = 0;
  for (const l of document.querySelectorAll('link[rel=icon], link[rel=stylesheet]')) l.href = l.href; // the address changes later, these stay
  const keep = new Set(['class', 'style', 'open', 'hidden', 'tabindex', 'aria-selected', 'aria-valuetext', 'transform', 'checked', 'value']);
  const sync = (a, b) => {
    if (a.nodeType === 3) { if (a.data !== b.data) a.data = b.data; return; }
    if (a.nodeType !== 1 || a.tagName === 'SCRIPT') return;
    for (const { name, value } of b.attributes) if (!keep.has(name) && a.getAttribute(name) !== value) a.setAttribute(name, value);
    if (a.hasAttribute('data-live')) return;
    const x = [...a.childNodes].filter(n => !(n.classList && n.classList.contains('pad3d'))), y = [...b.childNodes];
    if (x.length === y.length && x.every((n, i) => n.nodeName === y[i].nodeName)) x.forEach((n, i) => sync(n, y[i])); else a.replaceChildren(...y);
  };
  const go = async (url, push) => {
    const mine = ++turn;
    try {
      const r = await fetch(url); if (!r.ok) throw r.status;
      const next = new DOMParser().parseFromString(await r.text(), 'text/html');
      if (mine !== turn) return;
      if (push) history.pushState(null, '', url);
      shown = location.pathname;
      document.documentElement.lang = next.documentElement.lang; document.title = next.title;
      sync(document.body, next.body);
      dispatchEvent(new Event('language'));
    } catch (e) { location.href = url; }
  };
  document.addEventListener('click', e => {
    const a = e.target.closest('nav a[hreflang]');
    if (!a || e.button || e.ctrlKey || e.metaKey || e.shiftKey || e.altKey) return;
    e.preventDefault(); go(a.href, true);
  });
  addEventListener('popstate', () => { if (location.pathname !== shown) go(location.href, false); });
}
