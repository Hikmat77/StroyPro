const KEYS = ['wall', 'chunks', 'full', 'land', 'dark', 'lit', 'brick'];
const CH = [[0, 2, 90, 98, 229, 191], [93, 2, 86, 84, 791, 112], [182, 2, 98, 92, 1139, 204], [283, 2, 84, 82, 256, 345], [370, 2, 108, 100, 246, 552], [584, 2, 106, 118, 513, 631], [776, 2, 50, 60, 589, 136], [882, 2, 68, 50, 1190, 375], [481, 2, 100, 100, 1122, 532]];
const WIN = [[458, 498, 32, 72], [542, 492, 34, 80], [796, 494, 38, 24], [660, 492, 40, 78], [874, 500, 32, 70], [460, 376, 30, 66], [660, 358, 40, 74], [542, 358, 34, 72], [874, 390, 32, 62], [798, 372, 32, 68]];
const IW = 1344, IH = 756;
const cl = (v) => Math.max(0, Math.min(1, v));
const sg = (p, a, b) => { const t = cl((p - a) / (b - a)); return t * t * (3 - 2 * t); };
const rng = (s) => () => ((s = (s * 16807) % 2147483647) / 2147483647);
function makeStage(box) {
  const im = {}; let SP = [], ready = 0, hot = null, tiles = [], shards = []; const r = rng(11);
  const got = () => { ready++; if (ready === 7) prep(); };
  const els = box.querySelectorAll('img'); KEYS.forEach((k, n) => { const i = els[n]; im[k] = i; if (i.complete && i.naturalWidth) got(); else i.addEventListener('load', got, { once: true }); });
  function prep() {
    hot = document.createElement('canvas'); hot.width = IW; hot.height = IH; const g = hot.getContext('2d'); g.drawImage(im.dark, 0, 0); g.globalCompositeOperation = 'source-atop'; g.fillStyle = 'rgba(255,92,20,.72)'; g.fillRect(0, 0, IW, IH);
    const mk = (src, a, w, h, br) => { const c = document.createElement('canvas'); c.width = w; c.height = h; const q = c.getContext('2d'); q.imageSmoothingQuality = 'high'; q.filter = 'brightness(' + br + ') saturate(1.15)'; if (a) q.drawImage(src, a[0], a[1], a[2], a[3], 0, 0, w, h); else q.drawImage(src, 0, 0, w, h); return c; };
    SP = [mk(im.brick, null, 200, 134, 1.15), mk(im.brick, null, 200, 134, 0.8), mk(im.brick, null, 200, 134, 0.95)]; [0, 1, 2, 3, 4, 5].forEach((i) => { const c = CH[i]; SP.push(mk(im.chunks, c, 134, Math.round(134 * c[3] / c[2]), i % 2 ? 0.8 : 0.95)); });
    const tw = 28, th = 14; let row = 0;
    for (let y = 172; y < 648; y += th, row++) for (let x = 372 - (row % 2 ? tw / 2 : 0); x < 970; x += tw) {
      if (y < 370 && (x + tw < 398 || y + th < 372 - (x + tw / 2 - 398) * 1.62) && x < 500) continue;
      if (x > 560 && y + th < 226 + (x - 560) * 0.235 && !(x > 780 && x < 860 && y > 246)) continue;
      const h = cl((648 - y) / 476), a = r() * 6.283, d = 520 + r() * 760;
      tiles.push({ x, y, w: tw, h: th, at: 0.445 + h * 0.33 + r() * 0.045, dx: Math.cos(a) * d * 1.25, dy: Math.sin(a) * d * 0.62 - 90, z: 1.6 + Math.pow(r(), 3) * 9, rot: (r() - 0.5) * 9, tum: 2 + r() * 5, bend: (r() - 0.5) * 340, sp: r() < 0.62 ? Math.floor(r() * 3) : 3 + Math.floor(r() * 6) });
    }
    for (let i = 0; i < 74; i++) { const c = CH[i % CH.length], own = i < CH.length, a = own ? Math.atan2(c[5] - 380, c[4] - 672) : r() * 6.283; shards.push({ c, a, r0: own ? Math.hypot(c[5] - 380, c[4] - 672) : 40 + r() * 260, v: 0.5 + r() * 1.3, z: own ? 0.35 : Math.pow(r(), 2.2) * 2.6, s: own ? 1 : 0.28 + r() * 0.7, rot: r() * 6, spin: (r() - 0.5) * 5, own }); }
    for (let y = 40; y < 700; y += 48) for (let x = 150; x < 1200; x += 88) { const a = Math.atan2(y + 24 - 380, x + 44 - 672) + (r() - 0.5) * 0.7; shards.push({ w: [x, y, 88, 48], a, v: 0.6 + r(), z: r() * 2.2, spin: (r() - 0.5) * 5, at: r() * 0.05, sp: Math.floor(r() * 9), r1: (r() - 0.5) * 0.7 }); }
  }
  return (g, w, h, p, t, mx, my) => {
    g.setTransform(1, 0, 0, 1, 0, 0); g.globalAlpha = 1; g.globalCompositeOperation = 'source-over'; g.fillStyle = '#120504'; g.fillRect(0, 0, w, h); if (!hot) return;
    const S = Math.max(w / IW, h / IH), ox = (w - IW * S) / 2, oy = (h - IH * S) * 0.7;
    const cam = (z, px, py, cx = 672, cy = 440) => g.setTransform(S * z, 0, 0, S * z, ox + cx * S * (1 - z) + px * S, oy + cy * S * (1 - z) + py * S);
    const val = sg(p, 0.4, 0.52), shat = cl((p - 0.385) / 0.15), dolly = 1.2 - sg(p, 0.4, 0.96) * 0.17;
    if (val > 0) {
      g.globalAlpha = 1; cam(dolly * 1.02, mx * -5, my * -3); g.drawImage(im.full, 0, 0);
      const wd = sg(p, 0.83, 0.94);
      if (wd > 0) { g.setTransform(1, 0, 0, 1, 0, 0); g.globalAlpha = cl(wd * 5); g.fillStyle = '#ffe6d3'; g.textAlign = 'center'; g.textBaseline = 'alphabetic'; const fs = w * 0.232; g.font = `400 ${fs}px Anton, Impact, sans-serif`; const peak = oy + 372 * S; g.fillText('STROYPRO', w / 2 + mx * -9 * S, Math.min(peak - 20 * S, h * 0.05 + fs * 0.9) + (1 - wd) * fs * 1.05); }
      g.globalAlpha = 1; cam(dolly, mx * -11, my * -5); g.drawImage(im.land, 0, 0);
      const done = p > 0.845, n = tiles.length;
      if (done) g.drawImage(im.dark, 0, 0);
      else {
        g.fillStyle = 'rgba(8,3,2,' + 0.5 * sg(p, 0.46, 0.7) + ')'; g.beginPath(); g.ellipse(660, 622, 330, 26, 0, 0, 6.3); g.fill();
        const fly = [];
        for (let i = 0; i < n; i++) { const q = tiles[i], u = cl((p - q.at + 0.085) / 0.085); if (u >= 1) g.drawImage(im.dark, q.x, q.y, q.w, q.h, q.x, q.y, q.w + 0.6, q.h + 0.6); else if (u > 0) fly.push([q, u]); }
        for (const [q, u] of fly) {
          const e = 1 - Math.pow(1 - u, 3), k = 1 - e, z = 1 + (q.z - 1) * k, a = cl(u * 5), c = Math.cos(k * q.tum), cx = q.x + q.w / 2 + q.dx * k + Math.sin(e * 3.14) * q.bend * k, cy = q.y + q.h / 2 + q.dy * k;
          const m = sg(k, 0.03, 0.2), sp = SP[q.sp], W = 44, H = W * sp.height / sp.width;
          g.save(); g.translate(cx, cy); g.rotate(q.rot * k); g.scale(z, z);
          if (m < 1) { g.globalAlpha = a * (1 - m); g.drawImage(im.dark, q.x, q.y, q.w, q.h, -q.w / 2, -q.h / 2, q.w, q.h); g.globalAlpha = a * (1 - m) * 0.45; g.drawImage(hot, q.x, q.y, q.w, q.h, -q.w / 2, -q.h / 2, q.w, q.h); }
          if (m > 0) { g.globalAlpha = a * m; g.scale(0.72 + 0.28 * m, (0.72 + 0.28 * m) * (0.62 + 0.38 * Math.abs(c))); g.drawImage(sp, -W / 2, -H / 2, W, H); }
          g.restore();
        }
        g.globalAlpha = 1;
      }
      WIN.forEach((q, i) => { const a = 0.835 + i * 0.009, o = sg(p, a, a + 0.012); if (o <= 0) return; const fl = o < 1 ? 0.5 + 0.5 * Math.sin(p * 4000) : 1; g.globalAlpha = o * fl; g.drawImage(im.lit, q[0] - 4, q[1] - 4, q[2] + 8, q[3] + 8, q[0] - 4, q[1] - 4, q[2] + 8, q[3] + 8);
        g.globalCompositeOperation = 'lighter'; g.globalAlpha = o * 0.5; const X = q[0] + q[2] / 2, Y = q[1] + q[3] / 2, G = g.createRadialGradient(X, Y, 4, X, Y, 95); G.addColorStop(0, 'rgba(255,150,50,.5)'); G.addColorStop(1, 'rgba(255,90,20,0)'); g.fillStyle = G; g.fillRect(X - 95, Y - 95, 190, 190); g.globalCompositeOperation = 'source-over'; });
      const en = sg(p, 0.93, 0.97); if (en > 0) { g.globalAlpha = en; g.save(); g.beginPath(); g.rect(362, 170, 616, 500); g.clip(); g.drawImage(im.lit, 0, 0); g.restore(); }
      g.globalAlpha = 1;
    }
    if (val < 1) { g.setTransform(1, 0, 0, 1, 0, 0); g.globalAlpha = 1 - val; g.fillStyle = '#160604'; if (val > 0) g.fillRect(0, 0, w, h); g.globalAlpha = 1; }
    if (p < 0.56) {
      const bd = cl((p - 0.215) / 0.2), z = 1.03 + sg(p, 0.215, 0.32) * 0.1 + bd * 0.1;
      cam(z, mx * -10, my * -6, 672, 378);
      if (shat <= 0) g.drawImage(im.wall, 0, 0); else if (val < 1) { g.globalAlpha = (1 - val) * cl(1 - shat * 3.2); g.drawImage(im.wall, 0, 0); g.globalAlpha = 1; }
      for (const q of shards) {
        if (q.w) { if (shat <= 0) continue; const u = cl((shat - q.at * 2) / 0.85); if (u >= 1) continue; const e = u * u, x = q.w[0] + 44 + Math.cos(q.a) * e * 900 * q.v, y = q.w[1] + 24 + Math.sin(q.a) * e * 620 * q.v, k = 1 + e * q.z * 2.4; const d = Math.hypot(q.w[0] + 44 - 690, (q.w[1] + 24 - 380) * 1.5); if (d > 400) continue; const sp = SP[q.sp], H = 92 * sp.height / sp.width; g.save(); g.globalAlpha = cl(u * 9) * cl((1 - u) * 3); g.translate(x, y); g.rotate(q.r1 + q.spin * e); g.scale(k, k); g.drawImage(sp, -46, -H / 2, 92, H); g.restore(); continue; }
        const T = bd * 0.72 + shat * 0.9, e = q.own ? T : 1 - Math.pow(1 - cl(T / 1.5), 2), R = q.r0 * (q.own ? 0.72 + sg(p, 0.215, 0.3) * 0.28 : 0.4) + e * 760 * q.v * (1 + q.z * 0.8), k = q.s * (1 + e * q.z * 2.2), x = 672 + Math.cos(q.a) * R, y = 380 + Math.sin(q.a) * R * (q.own ? 1 : 0.72), o = cl((1.62 - T) * 3) * cl(T * 14);
        if (o <= 0 || x < -300 || x > 1650 || y < -300 || y > 1060) continue; const c = q.c; g.save(); g.globalAlpha = o; g.translate(x, y); g.rotate((q.own ? 0 : q.rot) + q.spin * e * 1.6 + Math.sin(t * 0.8 + q.rot) * 0.05); g.scale(k, k); g.drawImage(im.chunks, c[0], c[1], c[2], c[3], -c[2] / 2, -c[3] / 2, c[2], c[3]); g.restore();
      }
    }
    g.setTransform(1, 0, 0, 1, 0, 0); g.globalAlpha = 1;
  };
}
class Component extends DCLogic {
  constructor(props) {
    super(props); this.state = { p: 0, x: 0, y: 0, t: 0, open: false, ph: 'form', phone: '', pass: '', show: false, err: '' }; this.goal = 0; this.tx = 0; this.ty = 0;
    this.scroll = (e) => { const r = e.currentTarget; this.goal = cl(r.scrollTop / Math.max(1, r.scrollHeight - r.clientHeight)); };
    this.root = (el) => { this.el = el; };
    this.move = (e) => { const r = e.currentTarget.getBoundingClientRect(); this.tx = ((e.clientX - r.left) / r.width - 0.5) * 2; this.ty = ((e.clientY - r.top) / r.height - 0.5) * 2; };
    this.toggle = () => { clearTimeout(this.tm); this.setState((s) => ({ open: !s.open, ph: 'form', pass: '', show: false, err: '' })); };
    this.first = (el) => { if (el && matchMedia('(pointer: fine)').matches) setTimeout(() => el.focus({ preventScroll: true }), 500); };
    this.key = (e) => { if (e.key === 'Escape') this.toggle(); else if (e.key === 'Enter' && e.target.tagName === 'INPUT') this.enter(); };
    this.enter = () => {
      const s = this.state; if (s.ph !== 'form') return;
      if (!s.phone.trim() || !s.pass) { this.setState({ err: '' }); clearTimeout(this.tm); this.tm = setTimeout(() => this.setState({ err: !s.phone.trim() ? 'Рақами телефонро нависед.' : 'Рамзро нависед.' }), 30); return; }
      this.setState({ ph: 'load', err: '' }); this.tm = setTimeout(() => { this.setState({ ph: 'ok' }); this.tm = setTimeout(() => this.setState({ ph: 'in' }), 650); }, 950);
    };
    this.bits = Array.from({ length: 30 }, (_, i) => { const a = i / 30 * 6.283 + (i % 3) * 0.2, d = 170 + (i * 67) % 190; return { css: `width: ${16 + (i * 13) % 34}px; --x: ${Math.round(Math.cos(a) * d * 1.25)}px; --y: ${Math.round(Math.sin(a) * d + 130)}px; --r: ${(i % 2 ? 1 : -1) * (180 + (i * 53) % 400)}deg; animation-delay: ${0.5 + (i % 5) * 0.03}s` }; });
    this.stage = (el) => { this.sc = el; };
    this.pics = (el) => { if (el && !this.paint) this.paint = makeStage(el); };
    this.embers = (el) => {
      cancelAnimationFrame(this.r); if (!el) return;
      const g = el.getContext('2d'), mq = matchMedia('(prefers-reduced-motion: reduce)');
      if (document.fonts) document.fonts.load('400 80px Anton', 'STROYPRO').catch(() => {});
      const N = (d) => ({ x: Math.random(), y: d ? Math.random() : 1.05, v: 0.03 + Math.random() * 0.09, s: 0.6 + Math.random() * 2.2, w: Math.random() * 6 });
      const P = Array.from({ length: 80 }, () => N(1)); let last = 0;
      const f = (n) => {
        const dt = Math.min(0.05, (n - last) / 1000 || 0.016), S = this.state, calm = mq.matches; last = n;
        const w = el.clientWidth, h = el.clientHeight; if (el.width !== w) el.width = w; if (el.height !== h) el.height = h;
        if (!S.open) { g.clearRect(0, 0, w, h); g.globalCompositeOperation = 'lighter'; }
        const pow = 1 + 3 * sg(S.p, 0.17, 0.25) * (1 - sg(S.p, 0.8, 0.9)), dim = 1 - 0.55 * sg(S.p, 0.8, 0.95);
        for (let i = 0; i < (S.open ? 0 : P.length); i++) { let q = P[i]; if (!calm) { q.y -= q.v * dt * pow; q.w += dt; q.x += Math.sin(q.w) * 0.0006; if (q.y < -0.05) q = P[i] = N(0); } const a = cl(q.y * 1.6) * (0.45 + 0.4 * Math.sin(q.w * 3)) * dim, R = q.s * 3.6; if (a <= 0) continue; const G = g.createRadialGradient(q.x * w, q.y * h, 0, q.x * w, q.y * h, R); G.addColorStop(0, `rgba(255,196,120,${a})`); G.addColorStop(0.3, `rgba(255,96,24,${a * 0.6})`); G.addColorStop(1, 'rgba(255,60,0,0)'); g.fillStyle = G; g.fillRect(q.x * w - R, q.y * h - R, R * 2, R * 2); }
        const c = this.sc; if (c && this.paint && S.p > 0.2 && !S.open) { const d = Math.min(devicePixelRatio || 1, 1.5), W = Math.round(w * d), Hh = Math.round(h * d); if (c.width !== W) c.width = W; if (c.height !== Hh) c.height = Hh; this.paint(c.getContext('2d'), W, Hh, S.p, S.t, S.x, S.y); }
        const p = calm || Math.abs(this.goal - S.p) < 0.0002 ? this.goal : S.p + (this.goal - S.p) * Math.min(1, dt * 6);
        if (!calm || p !== S.p) this.setState((s) => ({ p, t: calm ? 0 : s.open ? s.t : s.t + dt, x: calm ? 0 : s.x + (this.tx - s.x) * 0.06, y: calm ? 0 : s.y + (this.ty - s.y) * 0.06 }));
        this.r = requestAnimationFrame(f);
      };
      this.r = requestAnimationFrame(f);
    };
  }
  componentWillUnmount() { clearTimeout(this.tm); cancelAnimationFrame(this.r); }
  renderVals() {
    const { p, x, y, t, open, ph, phone, pass, show, err } = this.state, fl = (l, tp, k, b) => `left: ${l}; top: ${tp}; transform: translate(${x * k}px, ${y * k}px); filter: blur(${b}px) drop-shadow(0 30px 34px rgba(8, 1, 0, .6))`;
    const zoom = sg(p, 0, 0.215), hot = sg(p, 0.08, 0.215), shake = hot * (p < 0.215 ? 5 : 0), sx = Math.sin(t * 71) * shake, sy = Math.cos(t * 83) * shake, b = p >= 0.215, t3 = sg(p, 0.93, 0.985);
    return {
      root: this.root, scroll: this.scroll, move: this.move, embers: this.embers, stage: this.stage, pics: this.pics, toggle: this.toggle, open, first: this.first, key: this.key, enter: this.enter, phone, pass, err, bits: this.bits, party: ph === 'in', quickVis: p > 0.93 ? 'hidden' : 'visible',
      setPhone: (e) => this.setState({ phone: e.target.value, err: '' }), setPass: (e) => this.setState({ pass: e.target.value, err: '' }), peek: () => this.setState((s) => ({ show: !s.show })), peekLabel: show ? 'Пинҳон' : 'Нишон', passType: show ? 'text' : 'password', passCls: show ? 'pw pv' : 'pw',
      wall: Array.from({ length: 8 }, (_, i) => ({ c: i < pass.length ? 'w' : 'n' })), goCls: 'go' + (ph === 'load' ? ' ld' : ph === 'form' ? (err ? ' bad' : '') : ' ok'), goAria: ph === 'load' ? 'Санҷида истодаам' : ph === 'form' ? 'Даромадан' : 'Даромадед',
      cardCls: ph === 'in' ? 'cd fp' : 'cd', flipped: ph === 'in', notFlipped: ph !== 'in', tilt: `transform: perspective(1500px) rotateY(${x * 3.5}deg) rotateX(${y * -3}deg)`,
      f1: fl('9%', '12%', -34, 0), f2: fl('72%', '9%', -18, 1), f3: fl('70%', '58%', -52, 0), f4: fl('24%', '78%', -14, 1.5),
      aOp: b ? 0 : 1, aVis: b ? 'hidden' : 'visible', sVis: b ? 'visible' : 'hidden', heat: 1 + hot * 0.6,
      wOp: 1 - sg(p, 0.1, 0.2), wT: `translate(${x * -14}px, ${y * -8 - zoom * 40}px) scale(${1 + zoom * 0.22})`,
      brickT: `translate(-50%, -50%) perspective(1400px) translate(${x * 26 + sx}px, ${y * 16 + Math.sin(t * 0.9) * 10 * (1 - zoom) - zoom * 60 + sy}px) rotateY(${x * 9}deg) rotateX(${y * -7}deg) rotate(${Math.sin(t * 0.55) * 1.4 - zoom * 12}deg) scale(${1 + zoom * 0.62})`,
      brickF: `drop-shadow(0 50px 60px rgba(8, 1, 0, .75)) brightness(${1 + hot * 0.75}) saturate(${1 + hot * 0.7})`,
      flash: sg(p, 0.19, 0.213) * (1 - sg(p, 0.217, 0.262)),
      t1: 1 - sg(p, 0.015, 0.07), t1T: `translateY(${sg(p, 0.015, 0.07) * -30}px)`,
      t2: sg(p, 0.27, 0.32) * (1 - sg(p, 0.375, 0.41)), t2T: `translateY(${(1 - sg(p, 0.27, 0.33)) * 70 - sg(p, 0.375, 0.41) * 50}px)`,
      t3, t3Vis: t3 > 0.02 ? 'visible' : 'hidden', t3T: `translateY(${(1 - t3) * 50}px)`
    };
  }
}
