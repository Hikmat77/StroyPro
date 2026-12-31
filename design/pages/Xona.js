const CH = [[0, 2, 90, 98], [93, 2, 86, 84], [182, 2, 98, 92], [283, 2, 84, 82], [370, 2, 108, 100], [584, 2, 106, 118]];
const WIN = [[458, 498, 32, 72], [542, 492, 34, 80], [796, 494, 38, 24], [660, 492, 40, 78], [874, 500, 32, 70], [460, 376, 30, 66], [660, 358, 40, 74], [542, 358, 34, 72], [874, 390, 32, 62], [798, 372, 32, 68]];
const D = [['Ҷм', 4120, 690, 'Ҷумъа'], ['Шн', 6380, 1120, 'Шанбе'], ['Яш', 7150, 1240, 'Якшанбе'], ['Дш', 3940, 610, 'Душанбе'], ['Сш', 4480, 720, 'Сешанбе'], ['Чш', 5210, 880, 'Чоршанбе'], ['Имрӯз', 3720, 610, 'Имрӯз']];
const AVG = 5000;
const cl = (v) => Math.max(0, Math.min(1, v));
const sg = (p, a, b) => { const t = cl((p - a) / (b - a)); return t * t * (3 - 2 * t); };
const fmt = (n) => String(Math.round(n)).replace(/\B(?=(\d{3})+$)/g, ' ');
const rng = (s) => () => ((s = (s * 16807) % 2147483647) / 2147483647);
function makeScene(box) {
  const KEYS = ['full', 'land', 'dark', 'lit', 'brick', 'chunks'], im = {}, r = rng(23), WINL = 0.13; let ready = 0, SP = null; const tiles = [];
  const got = () => { ready++; if (ready === 6) prep(); };
  box.querySelectorAll('img').forEach((i, n) => { im[KEYS[n]] = i; if (i.complete && i.naturalWidth) got(); else i.addEventListener('load', got, { once: true }); });
  function prep() {
    const mk = (src, a, w, h, br) => { const c = document.createElement('canvas'); c.width = w; c.height = h; const q = c.getContext('2d'); q.imageSmoothingQuality = 'high'; q.filter = 'brightness(' + br + ')'; if (a) q.drawImage(src, a[0], a[1], a[2], a[3], 0, 0, w, h); else q.drawImage(src, 0, 0, w, h); return c; };
    const S = [mk(im.brick, null, 200, 134, 1.1), mk(im.brick, null, 200, 134, 0.8)]; CH.forEach((c, i) => S.push(mk(im.chunks, c, 134, Math.round(134 * c[3] / c[2]), i % 2 ? 0.8 : 0.95)));
    const tw = 28, th = 14; let row = 0;
    for (let y = 172; y < 648; y += th, row++) for (let x = 372 - (row % 2 ? tw / 2 : 0); x < 970; x += tw) {
      if (y < 370 && (x + tw < 398 || y + th < 372 - (x + tw / 2 - 398) * 1.62) && x < 500) continue;
      if (x > 560 && y + th < 226 + (x - 560) * 0.235 && !(x > 780 && x < 860 && y > 246)) continue;
      const h = cl((648 - y) / 476);
      tiles.push({ x, y, at: 0.07 + h * 0.89 + r() * 0.04, dx: (r() - 0.5) * 420, dy: -60 - r() * 260, z: 1.2 + Math.pow(r(), 3) * 3, rot: (r() - 0.5) * 7, w: r() * 6, sp: r() < 0.6 ? Math.floor(r() * 2) : 2 + Math.floor(r() * 6), show: r() < 0.55 });
    }
    SP = S;
  }
  return (g, w, h, f, val, t, mx, my) => {
    if (!SP) return false;
    const IW = 1344, IH = 756, wide = w > h, S = Math.max(w / IW, h / IH) * 1.03, ox = (w - IW * S) * (wide ? 0.5 : 0.3), oy = 0, night = 1;
    const at = (kx, ky) => g.setTransform(S, 0, 0, S, ox + mx * kx * S, oy + my * ky * S);
    g.globalAlpha = night; g.globalCompositeOperation = 'source-over'; at(-4, 0); g.drawImage(im.full, -8, 0, IW + 16, IH + 9);
    const peak = oy + (wide ? 268 : 300) * S, txt = fmt(val), pad = wide ? w * 64 / 1440 : w * 0.05;
    g.setTransform(1, 0, 0, 1, 0, 0); g.fillStyle = '#ffe6d3'; g.textBaseline = 'alphabetic'; g.textAlign = 'left';
    let fs = wide ? Math.min(w * 0.2, (peak - h * 0.075) / 0.8) : w * 0.4; g.font = `400 ${fs}px Anton, Impact, sans-serif`;
    const maxW = wide ? w * 0.5 : w * 0.9; const tw0 = g.measureText(txt).width; if (tw0 > maxW) { fs *= maxW / tw0; g.font = `400 ${fs}px Anton, Impact, sans-serif`; }
    const nx = pad + mx * -7 * S; g.fillText(txt, nx, peak + fs * (wide ? 0.06 : -0.06));
    const tw1 = g.measureText(txt).width; if (wide) { g.font = `700 ${Math.max(15, w * 0.0155)}px Manrope, sans-serif`; g.fillText('сомонӣ', nx + tw1 + w * 0.014, peak + fs * 0.06 - fs * 0.78); }
    at(-10, -3); g.drawImage(im.land, -14, 0, IW + 28, IH + 14);
    const K = wide ? Math.min(0.96, (h / S - 262) / 476 ) : (w * 0.94) / (606 * S), gx = wide ? (w * 0.715 - ox) / S : (w * 0.5 - ox) / S, gy = wide ? Math.min(h / S - 62, 706) : (h * 0.735) / S;
    g.setTransform(S * K, 0, 0, S * K, ox + (gx - 668 * K + mx * -12) * S, oy + (gy - 636 * K + my * -5) * S);
    const E = g.createRadialGradient(665, 0, 40, 665, 0, 350); E.addColorStop(0, 'rgba(8,2,1,.72)'); E.addColorStop(1, 'rgba(8,2,1,0)'); g.save(); g.translate(0, 634); g.scale(1, 0.13); g.fillStyle = E; g.fillRect(300, -360, 740, 720); g.restore();
    if (f >= 1 + WINL) g.drawImage(im.dark, 0, 0);
    else { const fly = [];
      for (const q of tiles) { const u = cl((f - q.at) / WINL); if (u >= 1) g.drawImage(im.dark, q.x, q.y, 28, 14, q.x, q.y, 28.6, 14.6); else if (u > 0 && q.show) fly.push([q, u]); }
      for (const [q, u] of fly) { const e = 1 - Math.pow(1 - u, 3), k = 1 - e, z = 1 + (q.z - 1) * k, m = sg(k, 0.02, 0.14), sp = SP[q.sp], W = 42, H = W * sp.height / sp.width, b = k * 7 * Math.sin(t * 1.1 + q.w);
        g.save(); g.translate(q.x + 14 + q.dx * k, q.y + 7 + q.dy * k * (wide ? 1 : 0.45) + b); g.rotate(q.rot * k + b * 0.012); g.scale(z, z); const a = cl(u * 6);
        if (m < 1) { g.globalAlpha = a * (1 - m); g.drawImage(im.dark, q.x, q.y, 28, 14, -14, -7, 28, 14); }
        if (m > 0) { g.globalAlpha = a * m; g.drawImage(sp, -W / 2, -H / 2, W, H); } g.restore(); }
      g.globalAlpha = 1; }
    WIN.forEach((q, i) => { const a = 0.07 + cl((648 - q[1]) / 476) * 0.86 + 0.09 + WINL + (i % 5) * 0.008, o = sg(f, a, a + 0.02); if (o <= 0) return; g.globalAlpha = o; g.drawImage(im.lit, q[0] - 4, q[1] - 4, q[2] + 8, q[3] + 8, q[0] - 4, q[1] - 4, q[2] + 8, q[3] + 8);
      g.globalCompositeOperation = 'lighter'; g.globalAlpha = o * 0.5; const X = q[0] + q[2] / 2, Y = q[1] + q[3] / 2, G = g.createRadialGradient(X, Y, 4, X, Y, 95); G.addColorStop(0, 'rgba(255,150,50,.5)'); G.addColorStop(1, 'rgba(255,90,20,0)'); g.fillStyle = G; g.fillRect(X - 95, Y - 95, 190, 190); g.globalCompositeOperation = 'source-over'; });
    g.globalAlpha = 1; g.setTransform(1, 0, 0, 1, 0, 0); return true;
  };
}
class Component extends DCLogic {
  constructor(props) {
    super(props); this.state = { sel: 6, asked: {} }; this.f = 0; this.v = 0; this.t = 0; this.x = this.y = this.tx = this.ty = 0;
    this.pics = (el) => { if (el && !this.paint) this.paint = makeScene(el); };
    this.debtEl = (el) => { this.dEl = el; }; this.buyEl = (el) => { this.bEl = el; };
    this.move = (e) => { const r = e.currentTarget.getBoundingClientRect(); this.tx = ((e.clientX - r.left) / r.width - 0.5) * 2; this.ty = ((e.clientY - r.top) / r.height - 0.5) * 2; };
    this.stage = (el) => {
      cancelAnimationFrame(this.raf); this.sc = el; if (!el) return;
      const mq = matchMedia('(prefers-reduced-motion: reduce)'); if (document.fonts) { document.fonts.load('400 80px Anton', '0123').catch(() => {}); document.fonts.load('700 20px Manrope', 'сомонӣ').catch(() => {}); }
      let last = 0; const loop = (n) => {
        this.raf = requestAnimationFrame(loop); const dt = Math.min(0.05, (n - last) / 1000 || 0.016); last = n; const b = el.getBoundingClientRect(); if (!this.paint || b.bottom < 0) return;
        const c = this.sc, d = Math.min(devicePixelRatio || 1, 1.5), W = Math.round(el.clientWidth * d), H = Math.round(el.clientHeight * d); if (!W) return; if (c.width !== W) c.width = W; if (c.height !== H) c.height = H;
        const day = D[this.state.sel][1], share = day / AVG, goal = share >= 1 ? 1.2 : share + 0.07, calm = mq.matches;
        this.f = calm ? goal : this.f + (goal - this.f) * Math.min(1, dt * 1.7); this.v = calm ? day : this.v + (day - this.v) * Math.min(1, dt * 3); if (Math.abs(day - this.v) < 2) this.v = day; if (Math.abs(goal - this.f) < 0.002) this.f = goal;
        if (!calm) { this.t += dt; this.x += (this.tx - this.x) * 0.06; this.y += (this.ty - this.y) * 0.06; }
        this.paint(c.getContext('2d'), W, H, this.f, this.v, this.t, this.x, this.y);
      }; this.raf = requestAnimationFrame(loop);
    };
  }
  componentWillUnmount() { cancelAnimationFrame(this.raf); }
  renderVals() {
    const { sel, asked } = this.state, d = D[sel], pc = Math.round(d[1] / AVG * 100), today = sel === 6, pay = (k) => Math.round(d[1] * k / 10) * 10, cash = today ? 2140 : pay(0.6), alif = today ? 780 : pay(0.18), dc = today ? 300 : pay(0.1);
    const go = (k) => () => this[k] && this[k].scrollIntoView({ behavior: 'smooth' });
    return {
      pics: this.pics, stage: this.stage, move: this.move, debtEl: this.debtEl, buyEl: this.buyEl, toDebt: go('dEl'), toBuy: go('bEl'),
      heroAria: d[3] + ': фурӯш ' + fmt(d[1]) + ' сомонӣ, ' + pc + '% аз рӯзи миёна',
      title: today ? 'Хонаи имрӯз ' + pc + '% тайёр' : pc >= 100 ? d[3] + ': хона пурра сохта шуд' : d[3] + ': хона ' + pc + '% монд',
      sub: today ? 'Боз ' + fmt(AVG - d[1]) + ' сомонӣ фурӯшем, ва боми хона пӯшида мешавад.' : 'Рӯзи миёнаи мағоза ' + fmt(AVG) + ' сомонӣ аст.',
      days: D.map((q, i) => ({ n: q[0], v: fmt(q[1]), on: i === sel, aria: q[3] + ', ' + fmt(q[1]) + ' сомонӣ', b: Array.from({ length: Math.round(q[1] / 500) }, (_, n, l = Math.round(q[1] / 500)) => ({ css: `position: relative; z-index: ${l - n}; left: ${((n * 37 + i * 13) % 7) - 3}px; animation-delay: ${(l - n) * 40 + i * 50}ms` })), pick: () => { this.setState({ sel: i }); if (this.sc) this.sc.scrollIntoView({ behavior: 'smooth' }); } })),
      pays: [['Нақд', cash], ['Alif', alif], ['DC', dc], ['Ба қарз', d[1] - cash - alif - dc]].map(([n, v]) => ({ n, v: fmt(v) })), profit: fmt(d[2]), dayWord: today ? 'имрӯз' : 'рӯз',
      debtors: [['Раҷаб Сафаров', 4200, '12 рӯз гузашт', 1], ['Усто Карим', 2850, 'то 3 январ', 0], ['Мактаби №7', 6100, 'то 20 январ', 0]].map(([n, v, t, late]) => ({ n, v: fmt(v), t, c: late ? '#a02c08' : '#6b3422', b: asked[n] ? 'Матн тайёр шуд' : 'Дар WhatsApp ёдрас', ask: () => this.setState((s) => ({ asked: { ...s.asked, [n]: true } })) })),
      low: [['Гаҷ, 30 кг', 4, 'гирифтан: 40 халта', '../images/gach.webp'], ['Краскаи сафед', 12, 'гирифтан: 20 сатил', '../images/kraska.webp'], ['Мехи 100 мм', 38, 'гирифтан: 60 кг', '../images/mekh.webp'], ['Металлочерепица', 54, 'гирифтан: 80 варақ', '../images/metall.webp']].map(([n, left, t, img]) => ({ n, left, t, img }))
    };
  }
}
