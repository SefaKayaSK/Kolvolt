// Turns the flat drawing into a 3D model with plain WebGL. The shapes come from the SVG itself,
// which stays underneath for the keyboard, for screen readers and for browsers without WebGL 2.
function pad3d(svg, state, act) {
  const canvas = document.createElement('canvas');
  const gl = canvas.getContext('webgl2', { alpha: true, antialias: true, premultipliedAlpha: true });
  if (!gl) return null;
  const BODY = 18, BAR = 19, STEM = 20, WELL = 22; // 0 to 17 are the buttons in Gamepad API order
  const verts = [];
  const put = (x, y, z, nx, ny, nz, id) => { const l = Math.hypot(nx, ny, nz) || 1; verts.push(x, y, z, nx / l, ny / l, nz / l, id); };

  // --- Shapes ---------------------------------------------------------------------------------
  const outline = (el, n) => {
    let m = new DOMMatrix();
    for (let e = el; e !== svg; e = e.parentNode) { const t = e.transform.baseVal.consolidate(); if (t) m = new DOMMatrix([t.matrix.a, t.matrix.b, t.matrix.c, t.matrix.d, t.matrix.e, t.matrix.f]).multiply(m); }
    const len = el.getTotalLength();
    return Array.from({ length: n }, (_, i) => { const p = el.getPointAtLength(len * i / n), q = new DOMPoint(p.x, p.y).matrixTransform(m); return [q.x - 200, 134 - q.y]; });
  };

  // Blows an outline up like a cushion: round at the edge over `round`, flat after that.
  // The sizes may change with the height y; `back` is the rounding of the rear side.
  const of = (v, y) => typeof v === 'function' ? v(y) : v;
  const puff = (pts, id, { round, back = round, high, low = 0, base = 0, step, bend }) => {
    const n = pts.length, xs = pts.map(p => p[0]), ys = pts.map(p => p[1]);
    const x0 = Math.min(...xs) - step, y0 = Math.min(...ys) - step, w = Math.ceil((Math.max(...xs) - x0) / step) + 2, h = Math.ceil((Math.max(...ys) - y0) / step) + 2;
    const D = new Float32Array(w * h);
    for (let j = 0; j < h; j++) for (let i = 0; i < w; i++) {
      const x = x0 + i * step, y = y0 + j * step;
      let near = 1e9, sum = 0, inside = false;
      for (let k = 0, q = n - 1; k < n; q = k++) {
        const ax = xs[q], ay = ys[q], bx = xs[k] - ax, by = ys[k] - ay, px = x - ax, py = y - ay, ll = bx * bx + by * by;
        const t = Math.max(0, Math.min(1, (px * bx + py * by) / ll)), dx = px - bx * t, dy = py - by * t, dd = dx * dx + dy * dy;
        if (dd < near) near = dd;
        sum += Math.sqrt(ll) / ((px * px + py * py) ** 2 + 1e-6);
        if ((ay > y) !== (ys[k] > y) && x < bx * (y - ay) / by + ax) inside = !inside;
      }
      near = Math.sqrt(near);
      // The plain distance has creases in the middle; the averaged one is smooth there.
      const b = Math.min(1, Math.max(0, near / (step * 4)));
      D[j * w + i] = inside ? near + (Math.cbrt(Math.PI / 2 / sum) - near) * b : -near;
    }
    const at = (i, j) => D[Math.max(0, Math.min(h - 1, j)) * w + Math.max(0, Math.min(w - 1, i))];
    const node = (i, j) => [x0 + i * step, y0 + j * step, at(i, j), (at(i + 1, j) - at(i - 1, j)) / 2 / step, (at(i, j + 1) - at(i, j - 1)) / 2 / step];
    const mix = (a, b, t) => a.map((v, i) => v + (b[i] - v) * t);
    const corner = (v, sign) => {
      const size = y => sign > 0 ? [of(high, y), of(round, y)] : [of(low, y), of(back, y)];
      const rise = y => { const [tall, r] = size(y), t = Math.min(1, Math.max(0, v[2] / r)); return tall * Math.sqrt(1 - (1 - t) ** 2); };
      const [tall, r] = size(v[1]), t = Math.min(1, Math.max(0, v[2] / r)), c = Math.sqrt(1 - (1 - t) ** 2), slope = t >= 1 ? 0 : tall * (1 - t) / r / Math.max(c, .04);
      const [bz, bs] = bend ? bend(v[1]) : [0, 0], along = (rise(v[1] + .5) - rise(v[1] - .5)) + sign * bs;
      put(v[0], v[1], base + bz + sign * tall * c, -slope * v[3], -slope * v[4] - along, sign, id);
    };
    const face = poly => { // keeps the part of a triangle that lies inside the outline
      const out = [];
      poly.forEach((a, i) => { const b = poly[(i + 1) % poly.length]; if (a[2] >= 0) out.push(a); if ((a[2] >= 0) !== (b[2] >= 0)) out.push(mix(a, b, a[2] / (a[2] - b[2]))); });
      for (let i = 2; i < out.length; i++) for (const sign of low ? [1, -1] : [1]) for (const v of [out[0], out[i - 1], out[i]]) corner(v, sign);
    };
    for (let j = 0; j < h - 1; j++) for (let i = 0; i < w - 1; i++) {
      const c = [node(i, j), node(i + 1, j), node(i + 1, j + 1), node(i, j + 1)], ds = c.map(v => v[2]);
      if (Math.max(...ds) < 0) continue;
      const s = Math.min(...ds) < of(round, c[0][1]) * .45 ? 3 : 1; // finer where the edge curves
      const spot = (u, v) => mix(mix(c[0], c[1], u / s), mix(c[3], c[2], u / s), v / s);
      for (let v = 0; v < s; v++) for (let u = 0; u < s; u++) {
        const a = spot(u, v), b = spot(u + 1, v), d = spot(u + 1, v + 1), e = spot(u, v + 1);
        face([a, b, d]); face([a, d, e]);
      }
    }
  };

  // Spins a profile of [radius, height] points around an axis.
  const spin = (cx, cy, line, id) => {
    const slope = line.map((p, i) => { const a = line[Math.max(0, i - 1)], b = line[Math.min(line.length - 1, i + 1)]; return [b[1] - a[1], a[0] - b[0]]; });
    const N = 56, v = (i, k) => { const a = k / N * 2 * Math.PI, c = Math.cos(a), s = Math.sin(a); put(cx + c * line[i][0], cy + s * line[i][0], line[i][1], -c * slope[i][0], -s * slope[i][0], -slope[i][1], id); };
    for (let i = 1; i < line.length; i++) for (let k = 0; k < N; k++) { v(i - 1, k); v(i, k); v(i, k + 1); v(i - 1, k); v(i, k + 1); v(i - 1, k + 1); }
  };

  const shape = i => svg.querySelector(`[data-i="${i}"] .f`);
  // The handles reach backwards and are round enough to fill a hand.
  const grip = y => { const t = Math.max(0, -42 - y); return [-t * t * .0048, 2 * t * .0048]; };
  const blend = (a, b, from, to) => y => { const t = Math.max(0, Math.min(1, (from - y) / (from - to))); return a + (b - a) * t * t * (3 - 2 * t); };
  puff(outline(svg.querySelector('.shell'), 420), BODY, { round: blend(25, 40, -56, -104), high: blend(19, 29, -56, -104), back: 40, low: blend(38, 47, 40, -80), step: 3.2, bend: grip });
  // The triggers reach down behind the bumpers, so that no gap shows when it is tilted.
  for (const i of [6, 7]) puff(outline(shape(i), 150).map(([x, y]) => [Math.sign(x) * (103 + (Math.abs(x) - 103) * 1.18), y < 110 ? 66 : 97 + (y - 106) * .95]), i, { round: 15, high: 13, back: 25, low: 34, base: -13, step: 1.8 });
  for (const i of [4, 5]) puff(outline(shape(i), 150).map(([x, y]) => [Math.sign(x) * (103 + (Math.abs(x) - 103) * 1.18), 78 + (y - 78) * .82]), i, { round: 9, high: 13, low: 18, base: 0, step: 1.8 });
  puff(outline(shape(17), 220), 17, { round: 4, high: 7, low: 14, base: 15, step: 2 });
  puff(outline(svg.querySelector('.bar'), 90), BAR, { round: 2, high: 3, base: 20.4, step: .8 });
  for (const i of [8, 9]) puff(outline(shape(i), 90), i, { round: 3, high: 6, low: 6, base: 16, step: 1 });
  for (const i of [12, 13, 14, 15]) puff(outline(shape(i), 130), i, { round: 4, high: 9, low: 5, base: 15.5, step: 1.2 });
  for (const i of [0, 1, 2, 3]) puff(outline(shape(i), 110), i, { round: 4.5, high: 10, low: 6, base: 15.5, step: 1.2 });
  puff(outline(shape(16), 90), 16, { round: 3, high: 6, base: 15.5, step: 1.1 });
  const pivots = [[-55, -26], [55, -26]];
  pivots.forEach(([x, y], n) => {
    spin(x, y, [[0, 19.3], [22, 19.3], [23.5, 20], [24.5, 22], [26, 23], [27.6, 22], [28.6, 18], [28.6, 14]], WELL);
    spin(x, y, [[7, 36], [8, 27], [12, 21], [14, 17]], STEM + n);
    spin(x, y, [[0, 38.4], [6, 38.6], [11, 39.6], [13.6, 41.2], [15.6, 42.2], [17.6, 41.8], [19, 40], [19.3, 37.5], [18.4, 35], [15.5, 33.4], [0, 33]], 10 + n);
  });

  // --- Marks, contact shadows and the glow of the light bar, painted once ----------------------
  const paint = (w, h, draw) => { const c = document.createElement('canvas'); c.width = w; c.height = h; const x = c.getContext('2d'); draw(x, w); return c; };
  const trace = (x, i) => { const p = new Path2D(); outline(i.nodeType ? i : shape(i), 120).forEach(([a, b], k) => p[k ? 'lineTo' : 'moveTo'](a + 200, 134 - b)); p.closePath(); return p; };
  const marks = paint(2048, 2744, (x, w) => {
    x.fillStyle = '#000'; x.fillRect(0, 0, w, 2744);
    x.scale(w / 400, w / 400); x.globalCompositeOperation = 'lighter';
    const soft = (p, colour, blur) => { x.fillStyle = x.shadowColor = colour; x.shadowBlur = blur * w / 400; x.fill(p); x.shadowBlur = 0; };
    for (const i of [0, 1, 2, 3, 8, 9, 12, 13, 14, 15, 16, 17]) soft(trace(x, i), '#00a000', 7);
    for (const [a, b] of pivots) { const p = new Path2D(); p.arc(a + 200, 134 - b, 28, 0, 7); soft(p, '#00c000', 12); }
    for (let k = 0; k < 5; k++) { const p = new Path2D(); p.arc(188 + k * 6, 126, 1.3, 0, 7); soft(p, '#00ff00', .3); }
    soft(trace(x, svg.querySelector('.bar')), '#0000ff', 13);
    x.strokeStyle = x.fillStyle = '#f00'; x.lineWidth = 1.9; x.lineJoin = x.lineCap = 'round';
    for (const g of svg.querySelectorAll('path.g')) x.stroke(new Path2D(g.getAttribute('d')));
    x.beginPath(); x.arc(345, 113, 5.2, 0, 7); x.stroke();
    for (const a of [0, 90, 180, 270]) { x.save(); x.translate(82, 113); x.rotate(a * Math.PI / 180); x.translate(-82, -113); x.fill(new Path2D('M78.5 95 82 90 85.5 95Z')); x.restore(); }
    x.textAlign = 'center'; x.font = '600 10px "Segoe UI", system-ui, sans-serif';
    for (const [t, a, b] of [['L2', 97, 26.5], ['L1', 97, 49.5], ['R2', 303, 26.5], ['R1', 303, 49.5]]) x.fillText(t, a, b);
    x.font = '700 8px "Segoe UI", system-ui, sans-serif'; x.fillText('PS', 200, 158.9);
    // The back, mirrored so that it reads correctly from behind
    x.translate(400, 268); x.scale(-1, 1);
    x.lineWidth = 3; x.strokeRect(181, 104, 34, 20); x.fillRect(217, 110, 4, 8); x.fillRect(185, 108, 18, 12);
    x.font = '700 17px "Segoe UI", system-ui, sans-serif'; x.fillText('Kolvolt', 200, 146);
  });
  const shade = paint(256, 256, x => {
    x.scale(.5, .5); x.translate(56, 122); x.shadowColor = '#000'; x.shadowBlur = 26; x.shadowOffsetX = 1000;
    const p = new Path2D(); outline(svg.querySelector('.shell'), 120).forEach(([a, b], k) => p[k ? 'lineTo' : 'moveTo'](a + 200 - 2000, 134 - b)); x.fill(p);
  });

  // --- Drawing --------------------------------------------------------------------------------
  const program = (v, f) => {
    const p = gl.createProgram();
    for (const [type, src] of [[gl.VERTEX_SHADER, v], [gl.FRAGMENT_SHADER, f]]) { const s = gl.createShader(type); gl.shaderSource(s, '#version 300 es\nprecision highp float;precision highp int;\n' + src); gl.compileShader(s); gl.attachShader(p, s); if (!gl.getShaderParameter(s, gl.COMPILE_STATUS)) console.error(gl.getShaderInfoLog(s)); }
    gl.bindAttribLocation(p, 0, 'p'); gl.bindAttribLocation(p, 1, 'n'); gl.bindAttribLocation(p, 2, 'id');
    gl.linkProgram(p);
    if (!gl.getProgramParameter(p, gl.LINK_STATUS)) return null;
    const u = {}; for (let i = 0; i < gl.getProgramParameter(p, gl.ACTIVE_UNIFORMS); i++) { const a = gl.getActiveUniform(p, i).name; u[a.replace('[0]', '')] = gl.getUniformLocation(p, a); }
    return { p, u };
  };
  const main = program(`
    in vec3 p, n; in float id;
    uniform mat3 R; uniform vec3 C; uniform float P[18]; uniform vec2 S[2];
    out vec3 N, W, M; out vec2 uv; flat out int I;
    void main() {
      I = int(id + .5); vec3 a = p, m = n; M = p;
      uv = vec2(p.x + 200., (134. - p.y + (n.z < 0. ? 268. : 0.)) * .5) / vec2(400., 268.);
      int k = I == 10 || I == ${STEM} ? 0 : I == 11 || I == ${STEM + 1} ? 1 : -1;
      if (k >= 0) {
        vec3 o = vec3(k == 0 ? -55. : 55., -26., 14.); vec2 t = S[k] * .4, c = cos(t), s = sin(t);
        mat3 Y = mat3(c.x, 0, -s.x, 0, 1, 0, s.x, 0, c.x), X = mat3(1, 0, 0, 0, c.y, s.y, 0, -s.y, c.y);
        a = Y * X * (a - o) + o; m = Y * X * m; a.z -= P[10 + k] * 3.;
      } else if (I < 18) {
        float d = P[I];
        if (I == 6 || I == 7) { a.y -= d * 1.5; a.z -= d * 8.; } else if (I == 4 || I == 5) { a.y -= d * 2.5; a.z -= d * 3.; } else a.z -= d * (I == 17 ? 1.4 : 3.6);
      }
      N = R * m; W = R * a; float d = C.z - W.z;
      gl_Position = vec4(W.x * C.x, W.y * C.y, (d - C.z) / 400. * d, d);
    }`, `
    in vec3 N, W, M; in vec2 uv; flat in int I;
    uniform vec3 C, L, K; uniform float P[18]; uniform int hot; uniform bool pick, keyed; uniform sampler2D T;
    out vec4 o;
    void main() {
      if (pick) { o = vec4(float(I + 1) / 255., 0, 0, 1); return; }
      vec3 n = normalize(N), v = normalize(vec3(0, 0, C.z) - W), r = reflect(-v, n);
      if (dot(n, v) < 0.) n = -n;
      vec3 t = texture(T, uv).rgb; bool shell = I == ${BODY}, stick = I == 10 || I == 11, dark = I >= ${STEM};
      float lit = I < 18 ? P[I] : 0., gloss = shell ? .55 : stick ? .35 : dark ? .2 : 1.;
      vec3 base = shell ? vec3(.0135, .0165, .0215) : dark ? vec3(.003, .0035, .0045) : stick ? vec3(.012, .014, .018) : vec3(.040, .049, .062);
      if (shell) { // matt rubber on the handles, a fine line around it and the joint of the two halves
        float g = abs(M.x) * .8 - M.y - 150., t = max(0., -42. - M.y), w = fwidth(g) + .6;
        base *= mix(1., .5, smoothstep(-w, w, g)); gloss *= mix(1., .45, smoothstep(-w, w, g));
        base *= 1. - .75 * smoothstep(1.4, .5, min(abs(g), abs(M.z + t * t * .0048 + 3.)));
      }
      if (I == hot) base = keyed ? mix(base, K, .55) : base * 1.7 + .03;
      base = mix(base, L * .8, lit);
      float ink = shell && uv.y < .5 || dark || stick || I == ${BAR} ? 0. : t.r;
      base = mix(base, mix(vec3(.55, .6, .66), K, lit), ink * (shell ? .35 : 1.));
      float ao = shell && uv.y < .5 ? 1. - t.g * .85 : 1.;
      float key = max(dot(n, normalize(vec3(-.45, .75, .75))), 0.), fill = max(dot(n, normalize(vec3(.8, -.1, .6))), 0.);
      vec3 sky = mix(L * .35 + .06, vec3(1.), n.y * .5 + .5);
      vec3 c = base * (sky * .75 + key * 2.3 + fill * .5) * ao;
      float edge = pow(1. - max(dot(n, v), 0.), 4.);
      c += gloss * ao * (smoothstep(.72, .99, dot(r, normalize(vec3(-.4, .85, .4)))) * .075 + smoothstep(.9, .99, dot(r, normalize(vec3(.75, .3, .6)))) * .05);
      c += edge * (L * .35 + .10) * (dark ? .1 : 1.);
      c = mix(c + L * lit * .45, K, ink * lit * .9);
      if (shell && uv.y < .5 || I == 17) c += (L * .8 + .04) * t.b * (shell ? .5 : .4);
      if (I == ${BAR}) c = L * .8 + .45;
      o = vec4(pow(clamp(c, 0., 1.), vec3(1. / 2.2)), 1);
    }`);
  const drop = program(`in vec3 p; uniform vec4 Q; out vec2 uv; void main() { uv = p.xy * .5 + .5; gl_Position = vec4(p.xy * Q.xy + Q.zw, .999, 1); }`,
    `in vec2 uv; uniform sampler2D T; out vec4 o; void main() { o = vec4(0, 0, 0, texture(T, vec2(uv.x, 1. - uv.y)).a * .34); }`);
  if (!main || !drop) return null;

  const mesh = (data, size) => {
    const a = gl.createVertexArray(); gl.bindVertexArray(a); gl.bindBuffer(gl.ARRAY_BUFFER, gl.createBuffer()); gl.bufferData(gl.ARRAY_BUFFER, new Float32Array(data), gl.STATIC_DRAW);
    gl.enableVertexAttribArray(0); gl.vertexAttribPointer(0, 3, gl.FLOAT, false, size * 4, 0);
    if (size > 3) { gl.enableVertexAttribArray(1); gl.vertexAttribPointer(1, 3, gl.FLOAT, false, 28, 12); gl.enableVertexAttribArray(2); gl.vertexAttribPointer(2, 1, gl.FLOAT, false, 28, 24); }
    return a;
  };
  const model = mesh(verts, 7), count = verts.length / 7, quad = mesh([-1, -1, 0, 1, -1, 0, -1, 1, 0, 1, 1, 0], 3);
  verts.length = 0;
  const picture = (source, unit) => { gl.activeTexture(gl.TEXTURE0 + unit); gl.bindTexture(gl.TEXTURE_2D, gl.createTexture()); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, gl.RGBA, gl.UNSIGNED_BYTE, source); gl.generateMipmap(gl.TEXTURE_2D); gl.texParameteri(gl.TEXTURE_2D, gl.TEXTURE_MIN_FILTER, gl.LINEAR_MIPMAP_LINEAR); for (const w of [gl.TEXTURE_WRAP_S, gl.TEXTURE_WRAP_T]) gl.texParameteri(gl.TEXTURE_2D, w, gl.CLAMP_TO_EDGE); };
  picture(marks, 0); picture(shade, 1);
  const spotTexture = gl.createTexture(), spot = gl.createFramebuffer(), spotDepth = gl.createRenderbuffer();
  gl.activeTexture(gl.TEXTURE2); gl.bindTexture(gl.TEXTURE_2D, spotTexture); gl.texImage2D(gl.TEXTURE_2D, 0, gl.RGBA, 1, 1, 0, gl.RGBA, gl.UNSIGNED_BYTE, null);
  gl.bindFramebuffer(gl.FRAMEBUFFER, spot); gl.framebufferTexture2D(gl.FRAMEBUFFER, gl.COLOR_ATTACHMENT0, gl.TEXTURE_2D, spotTexture, 0);
  gl.bindRenderbuffer(gl.RENDERBUFFER, spotDepth); gl.renderbufferStorage(gl.RENDERBUFFER, gl.DEPTH_COMPONENT16, 1, 1); gl.framebufferRenderbuffer(gl.FRAMEBUFFER, gl.DEPTH_ATTACHMENT, gl.RENDERBUFFER, spotDepth);
  gl.bindFramebuffer(gl.FRAMEBUFFER, null);

  // --- Movement -------------------------------------------------------------------------------
  const calm = matchMedia('(prefers-reduced-motion: reduce)').matches, REST = [-.34, -.42];
  const shown = new Float32Array(18), lean = new Float32Array(4);
  let yaw = 0, pitch = 0, speed = 0, look = [0, 0], glance = [0, 0], held = null, left = 0, hot = -1, drawn = -1, keyed = false, visible = true, last = 0, still = 0, colour = '';
  const linear = c => [0, 2, 4].map(i => (parseInt(c.slice(i, i + 2), 16) / 255) ** 2.2);
  let light = [0, 0, 1], ink = [1, 1, 1];

  let spun;
  const turn = now => {
    const sway = calm ? 0 : 1, a = REST[0] + yaw + look[0] * .16 + sway * Math.sin(now * .55) * .13, b = REST[1] + pitch + look[1] * .1 + sway * Math.sin(now * .8) * .03;
    const c = Math.cos(a), s = Math.sin(a), d = Math.cos(b), e = Math.sin(b);
    return [c, e * s, -d * s, 0, d, e, s, -e * c, d * c];
  };
  const camera = () => { // steps back when a long side points up or down, so that nothing is cut off
    const far = 900, need = 215 * Math.abs(spun[1]) + 112 * Math.abs(spun[4]) + 40 * Math.abs(spun[5]) + 8, have = 226 * canvas.height / canvas.width, f = far / 226 * Math.min(1, have / need);
    return [f, f * canvas.width / canvas.height, far];
  };
  spun = turn(0);
  const scene = pick => {
    gl.useProgram(main.p); gl.enable(gl.DEPTH_TEST);
    gl.uniformMatrix3fv(main.u.R, false, spun); gl.uniform3fv(main.u.C, camera()); gl.uniform1fv(main.u.P, shown); gl.uniform2fv(main.u.S, lean);
    gl.uniform3fv(main.u.L, light); gl.uniform3fv(main.u.K, ink); gl.uniform1i(main.u.hot, hot); gl.uniform1i(main.u.keyed, keyed ? 1 : 0); gl.uniform1i(main.u.pick, pick ? 1 : 0); gl.uniform1i(main.u.T, 0);
    gl.bindVertexArray(model); gl.drawArrays(gl.TRIANGLES, 0, count);
  };
  const frame = ms => {
    if (!visible) { last = 0; return; }
    requestAnimationFrame(frame);
    const now = ms / 1000, dt = Math.min(.05, last ? now - last : .016); last = now;
    const w = Math.round(canvas.clientWidth * Math.min(2, devicePixelRatio)), h = Math.round(canvas.clientHeight * Math.min(2, devicePixelRatio));
    let moved = canvas.width !== w || canvas.height !== h;
    if (moved) { canvas.width = w; canvas.height = h; }
    const ease = (from, to, rate) => { const v = Math.abs(to - from) < .0005 ? to : from + (to - from) * (1 - Math.exp(-dt * rate)); if (v !== from) moved = true; return v; };
    for (let i = 0; i < 18; i++) shown[i] = ease(shown[i], state.level[i], state.level[i] > shown[i] ? 38 : 13);
    for (let i = 0; i < 4; i++) lean[i] = ease(lean[i], state.stick[i], 24);
    look = look.map((v, i) => ease(v, glance[i], 5));
    if (!held) {
      yaw += speed * dt; speed *= Math.exp(-dt * 3);
      if (Math.abs(speed) > .01) moved = true;
      if (now - left > 3.5) { const home = Math.round(yaw / 2 / Math.PI) * 2 * Math.PI; yaw = ease(yaw, home, 2); pitch = ease(pitch, 0, 2); }
    }
    const css = getComputedStyle(document.documentElement), c = css.getPropertyValue('--light').trim() + css.getPropertyValue('--on').trim();
    if (c !== colour) { colour = c; light = linear(c.slice(1, 7)); ink = linear(c.slice(8, 14)); moved = true; }
    if (held || hot !== drawn) { moved = true; drawn = hot; }
    if (moved || !calm) still = 0; else if (++still > 3) return; // nothing to draw
    spun = turn(now);
    gl.viewport(0, 0, w, h); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    gl.disable(gl.DEPTH_TEST); gl.useProgram(drop.p); gl.uniform1i(drop.u.T, 1);
    const wide = .3 + .7 * Math.abs(spun[0]);
    gl.uniform4f(drop.u.Q, 1.1 * wide, .92 * w / h * .9, -spun[6] * .1, -.13); gl.bindVertexArray(quad); gl.drawArrays(gl.TRIANGLE_STRIP, 0, 4);
    scene(false);
  };

  // --- Mouse and touch: a button presses, a stick leans, anything else turns the controller -----
  const hit = e => {
    const b = canvas.getBoundingClientRect(), x = Math.floor((e.clientX - b.left) / b.width * canvas.width), y = Math.floor((b.bottom - e.clientY) / b.height * canvas.height), px = new Uint8Array(4);
    gl.bindFramebuffer(gl.FRAMEBUFFER, spot); gl.viewport(-x, -y, canvas.width, canvas.height); gl.clearColor(0, 0, 0, 0); gl.clear(gl.COLOR_BUFFER_BIT | gl.DEPTH_BUFFER_BIT);
    scene(true); gl.readPixels(0, 0, 1, 1, gl.RGBA, gl.UNSIGNED_BYTE, px); gl.bindFramebuffer(gl.FRAMEBUFFER, null);
    const id = px[0] - 1; return id === STEM ? 10 : id === STEM + 1 ? 11 : id;
  };
  canvas.addEventListener('pointerdown', e => {
    if (e.button) return;
    const i = hit(e); held = { i, x: e.clientX, y: e.clientY, t: e.timeStamp }; speed = 0; canvas.setPointerCapture(e.pointerId);
    if (i >= 0 && i < 18) act.press(i); else canvas.style.cursor = 'grabbing';
  });
  canvas.addEventListener('pointermove', e => {
    if (!held) { if (e.pointerType === 'mouse') { const i = hit(e); keyed = false; hot = i < 18 ? i : -1; canvas.style.cursor = hot >= 0 ? 'pointer' : i < 0 ? '' : 'grab'; still = 0; } return; }
    const dx = e.clientX - held.x, dy = e.clientY - held.y, unit = canvas.clientWidth / 480;
    if (held.i === 10 || held.i === 11) return act.stick(held.i - 10, dx / unit / 16, dy / unit / 16);
    if (held.i >= 0 && held.i < 18) return;
    const time = Math.max(1, e.timeStamp - held.t) / 1000;
    yaw += dx * .009; pitch = Math.max(-.7, Math.min(1.1, pitch + dy * .007)); speed = speed * .6 + Math.max(-9, Math.min(9, dx * .009 / time)) * .4;
    held.x = e.clientX; held.y = e.clientY; held.t = e.timeStamp;
  });
  // A finger on a stick moves the stick and not the page.
  canvas.addEventListener('touchstart', e => { if (held && (held.i === 10 || held.i === 11)) e.preventDefault(); }, { passive: false });
  const let_go = () => { if (!held) return; const i = held.i; held = null; left = performance.now() / 1000; canvas.style.cursor = ''; if (i >= 0 && i < 18) act.release(i); if (i === 10 || i === 11) act.stick(i - 10, 0, 0); if (calm) speed = 0; };
  for (const n of ['pointerup', 'pointercancel', 'lostpointercapture']) canvas.addEventListener(n, let_go);
  canvas.addEventListener('pointerleave', () => { if (!held) hot = -1; });
  if (!calm) addEventListener('pointermove', e => { if (e.pointerType === 'mouse') glance = [e.clientX / innerWidth * 2 - 1, e.clientY / innerHeight * 2 - 1]; });
  svg.addEventListener('focusin', e => { const g = e.target.closest('[data-i]'); if (g && g.matches(':focus-visible')) { keyed = true; hot = +g.dataset.i; } });
  svg.addEventListener('focusout', () => { hot = -1; });
  canvas.addEventListener('webglcontextlost', () => { visible = false; canvas.remove(); svg.classList.remove('under3d'); act.lost(); });

  canvas.className = 'pad3d'; canvas.setAttribute('aria-hidden', 'true');
  svg.after(canvas); svg.classList.add('under3d');
  let running = false;
  new IntersectionObserver(([e]) => { const was = visible && running; visible = e.isIntersecting; if (visible && !was) { running = true; requestAnimationFrame(frame); } if (!visible) running = false; }).observe(canvas);
  return { hit, canvas, face: () => { yaw = pitch = speed = 0; } };
}
