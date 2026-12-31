const P = [
  ['Семент М400, 50 кг', 65, 60, 140, 'Семент', '../images/sement.webp'], ['Арматура 12 мм', 9.5, 8.8, 620, 'Оҳан', '../images/armatura.webp'], ['Мехи 100 мм', 14, 12, 38, 'Мех', '../images/mekh.webp'], ['Блоки сементӣ', 8, 7, 900, 'Семент', '../images/blok.webp'],
  ['Краскаи сафед, 10 кг', 185, 168, 12, 'Ранг', '../images/kraska.webp'], ['Қубури PPR 25 мм', 7, 6, 240, 'Қубур', '../images/qubur.webp'], ['Шифер 8 мавҷ', 72, 66, 85, 'Бом', '../images/shifer.webp'], ['Сими барқ 2×2.5', 6.5, 5.8, 310, 'Барқ', '../images/sim.webp'],
  ['Гаҷ, 30 кг', 42, 38, 4, 'Семент', '../images/gach.webp'], ['Металлочерепица', 96, 89, 54, 'Бом', '../images/metall.webp'], ['Саморез 35 мм', 18, 15, 60, 'Мех', '../images/samorez.webp'], ['Лампаи LED 12 Вт', 15, 12, 75, 'Барқ', '../images/lampa.webp']
,
  ['Арматура 10 мм', 7.5, 6.9, 480, 'Оҳан', '../images/armatura.webp'], ['Семент М500, 50 кг', 72, 67, 60, 'Семент', '../images/sement.webp'], ['Мехи 70 мм', 14, 12, 26, 'Мех', '../images/mekh.webp'], ['Қубури PPR 32 мм', 11, 9.5, 130, 'Қубур', '../images/qubur.webp']
].map((a, id) => ({ id, name: a[0], price: a[1], min: a[2], left: a[3], cat: a[4], img: a[5] }));
const num = (s) => { const n = parseFloat(String(s).replace(',', '.').replace(/\s/g, '')); return isFinite(n) && n > 0 ? n : 0; };
const r2 = (n) => Math.round(n * 100) / 100;
const fmt = (n) => { const [a, b] = r2(n).toFixed(2).split('.'); return a.replace(/\B(?=(\d{3})+$)/g, ' ') + (b === '00' ? '' : '.' + b); };
// Навиштан бо кириллӣ, русӣ ё лотинӣ як хел кор мекунад: сем, sem, қубур, кубур, wifer
const LAT = { sh: 'ш', ch: 'ч', gh: 'г', kh: 'х', a: 'а', b: 'б', v: 'в', g: 'г', d: 'д', e: 'е', z: 'з', i: 'и', k: 'к', q: 'к', l: 'л', m: 'м', n: 'н', o: 'о', p: 'п', r: 'р', s: 'с', c: 'с', t: 'т', u: 'у', f: 'ф', h: 'х', x: 'х', j: 'ч', y: 'й', w: 'ш' };
const TJ = { 'қ': 'к', 'ҳ': 'х', 'ҷ': 'ч', 'ӯ': 'у', 'ғ': 'г', 'ӣ': 'и', 'ё': 'е' };
const norm = (s) => s.toLowerCase().replace(/ppr/g, 'ппр').replace(/led/g, 'лед').replace(/sh|ch|gh|kh|[a-z]/g, (m) => LAT[m] || m).replace(/[қҳҷӯғӣё]/g, (m) => TJ[m]);
P.forEach((p) => { p.key = norm(p.name); });
// "сем 10 63" = семент, 10 дона, нархи 63. "арм 12 10 9.5" = арматура 12 мм, 10 дона, нархи 9.5
function parse(q) {
  const w = q.trim().split(/\s+/).filter(Boolean), n = []; while (w.length > 1 && n.length < 3 && /^\d+([.,]\d+)?$/.test(w[w.length - 1])) n.unshift(w.pop());
  if (n.length === 3) w.push(n.shift());
  const ks = w.flatMap((x) => norm(x).split(/(?<=[а-я])(?=\d)/)), hit = (p, k) => (/^\d/.test(k) ? new RegExp('(^|[^\\d])' + k.replace('.', '\\.') + '(?!\\d)').test(p.key) : p.key.split(/[\s,]+/).some((x) => x.startsWith(k)) || p.key.replace(/\s/g, '').includes(k));
  return { list: ks.length ? P.filter((p) => ks.every((k) => hit(p, k))).sort((a, b) => b.key.startsWith(ks[0]) - a.key.startsWith(ks[0])).slice(0, 4) : [], qty: n[0] || '1', price: n[1] || '' };
}
const NO = { cash: '', alif: '', dc: '', debt: '' };
class Component extends DCLogic {
  constructor(props) {
    super(props);
    this.state = { q: 'сем 10', sel: 0, done: false, held: null, sold: 0, open: false, missing: false, who: '', cart: [{ id: 1, qty: '12', price: '9' }, { id: 4, qty: '1', price: '185' }], pay: { ...NO } };
    this.line1 = (el) => { this.inp = el; if (el && matchMedia('(pointer: fine)').matches) setTimeout(() => el.focus({ preventScroll: true }), 60); };
    this.key = (e) => {
      const r = parse(this.state.q), n = r.list.length;
      if (e.key === 'ArrowDown' || e.key === 'ArrowUp') { if (n) { e.preventDefault(); this.setState((s) => ({ sel: (s.sel + (e.key === 'ArrowDown' ? 1 : n - 1)) % n })); } }
      else if (e.key === 'Escape') this.setState({ q: '', sel: 0 });
      else if (e.key === 'Enter' && !e.repeat) { e.preventDefault(); if (this.state.q.trim()) { if (n) this.put(r.list[Math.min(this.state.sel, n - 1)], r.qty, r.price); } else this.step(); }
    };
  }
  componentWillUnmount() { clearTimeout(this.tm); }
  put(p, qty, price) {
    clearTimeout(this.tm);
    this.setState((t) => { const old = t.done ? [] : t.cart, has = old.find((x) => x.id === p.id), pay = t.done ? NO : t.pay;
      return { done: false, missing: false, q: '', sel: 0, pay, who: t.done ? '' : t.who, cart: has ? old.map((x) => (x.id === p.id ? { ...x, qty: String(r2(num(x.qty) + num(qty))), price: price || x.price } : x)) : [{ id: p.id, qty: String(num(qty) || 1), price: price || String(p.price) }, ...old] }; });
    if (this.inp && matchMedia('(pointer: fine)').matches) this.inp.focus({ preventScroll: true });
  }
  sums(s) { const total = r2(s.cart.reduce((t, l) => t + r2(num(l.qty) * num(l.price)), 0)); return { total, rest: r2(total - Object.values(s.pay).reduce((t, v) => t + num(v), 0)) }; }
  // Enter-и холӣ: аввал боқимонда ба Нақд мегузарад, бори дуюм фурӯхта мешавад
  step() { const s = this.state, { total, rest } = this.sums(s); if (!total || s.done) return; if (rest > 0) this.setState((t) => ({ pay: { ...t.pay, cash: String(r2(num(t.pay.cash) + rest)) } })); else this.finish(); }
  finish() {
    const s = this.state, { total, rest } = this.sums(s); if (s.done || !total || rest !== 0 || (num(s.pay.debt) > 0 && !s.who.trim())) return;
    this.setState((t) => ({ done: true, q: '', sold: r2(t.sold + total) })); this.tm = setTimeout(() => this.clear(), 2600);
    if (this.inp && matchMedia('(pointer: fine)').matches) this.inp.focus({ preventScroll: true });
  }
  clear() { clearTimeout(this.tm); this.setState({ done: false, open: false, cart: [], pay: NO, who: '', q: '' }); }
  line(id, f) { this.setState((s) => ({ cart: s.cart.map((l) => (l.id === id ? { ...l, ...f(l) } : l)).filter((l) => !l.gone) })); }
  renderVals() {
    const s = this.state, r = parse(s.q), typing = !!s.q.trim(), sel = Math.min(s.sel, r.list.length - 1), best = r.list[sel];
    const list = P.slice(0, 12);
    const sum = (f) => r2(s.cart.reduce((t, l) => t + r2(num(l.qty) * f(l)), 0));
    const total = sum((l) => num(l.price)), min = sum((l) => P[l.id].min), cut = r2(sum((l) => P[l.id].price) - total);
    const rest = r2(total - Object.values(s.pay).reduce((t, v) => t + num(v), 0)), debt = num(s.pay.debt) > 0, noName = debt && !s.who.trim();
    const day = 3720 + s.sold;
    const blocked = !total || rest !== 0 || noName;
    return {
      q: s.q, onSearch: (e) => { const q = e.target.value; if (s.done) { clearTimeout(this.tm); this.setState({ done: false, open: false, cart: [], pay: NO, who: '', q, sel: 0 }); } else this.setState({ q, sel: 0, missing: false }); }, line1: this.line1, key: this.key, typing, idle: !typing, kb: (typing && best) || (s.cart.length && !s.done) ? 'inline-block' : 'none',
      hint: typing ? (best ? 'Ба ҳисоб гузоштан' : 'Номро дигар хел нависед') : s.cart.length && !s.done ? (rest > 0 ? 'Ҳама бо нақд' : 'Фурӯхтан') : 'Мол, миқдор, нарх. Масалан: сем 10 63',
      top: best ? [{ name: best.name, img: best.img, stock: num(r.qty) > best.left ? 'Дар мағоза танҳо ' + best.left + ' ҳаст' : best.left + ' ҳаст' + (num(r.price) && num(r.price) !== best.price ? '. Нархи нав ' + fmt(num(r.price)) + ', буд ' + fmt(best.price) : ''), sc: num(r.qty) > best.left || (num(r.price) && num(r.price) !== best.price) ? '#ffb38a' : '#e3bfa9', calc: r.qty + ' × ' + fmt(num(r.price) || best.price), sum: fmt(num(r.qty) * (num(r.price) || best.price)), add: () => this.put(best, r.qty, r.price) }] : [],
      rows: r.list.length > 1 ? r.list.map((p, i) => ({ name: p.name, img: p.img, stock: p.left + ' ҳаст', price: fmt(p.price), cls: i === sel ? 'rw on' : 'rw', add: () => this.put(p, r.qty, r.price) })) : [], day: fmt(day), dayAria: 'Имрӯз ' + fmt(day) + ' сомонӣ, ' + Math.round(day / 50) + '% аз рӯзи миёна',
      bricks: Array.from({ length: 10 }, (_, i) => ({ css: i < Math.floor(day / 500) ? 'filter: brightness(1.15); opacity: 1' : 'filter: grayscale(1) brightness(.6); opacity: .6; transform: translateY(2px)' })),
      billCls: 'bill' + (s.open ? ' open' : ''), openBill: () => this.setState({ open: true }), closeBill: () => this.setState({ open: false }), none: !s.cart.length,
      missingLabel: s.missing ? 'Навишта шуд' : 'Мол нест', noteMissing: () => { if (s.q.trim()) this.setState({ missing: true, q: '' }); },
      empty: typing && !best,
      products: list.map((p) => { const l = s.cart.find((x) => x.id === p.id), low = p.left < 5; return { name: p.name, img: p.img, price: fmt(p.price), stock: low ? 'монд ' + p.left : p.left + ' ҳаст', stockColor: low ? '#ffb38a' : '#f0cdb9', count: l ? l.qty : '', cls: l ? 'p on' : 'p',
        add: () => this.put(p, '1', '') }; }),
      done: s.done, doneText: 'Фурӯши имрӯз ' + fmt(day) + ' сомонӣ шуд. Хонаи имрӯз боз баландтар шуд.',
      holdLabel: s.held ? 'Баргардондан' : 'Нигоҳ доштан', hold: () => { const cur = s.cart.length ? { cart: s.cart, pay: s.pay, who: s.who } : null; this.setState(s.held ? { ...s.held, held: cur } : { held: cur, cart: [], pay: NO, who: '' }); },
      lines: s.cart.map((l) => { const p = P[l.id]; return { name: p.name, img: p.img, qty: l.qty, price: l.price, sum: fmt(num(l.qty) * num(l.price)), edge: num(l.price) < p.min ? '#c4120f' : num(l.price) !== p.price ? '#e8791f' : 'transparent',
        minus: () => this.line(l.id, (x) => (num(x.qty) > 1 ? { qty: String(r2(num(x.qty) - 1)) } : { gone: true })), plus: () => this.line(l.id, (x) => ({ qty: String(r2(num(x.qty) + 1)) })),
        setQty: (e) => { const v = e.target.value; this.line(l.id, () => ({ qty: v })); }, setPrice: (e) => { const v = e.target.value; this.line(l.id, () => ({ price: v })); } }; }),
      total: fmt(total), cutText: cut > 0 ? 'савдо: ' + fmt(cut) + ' сомонӣ арзон' : s.cart.length + ' мол', low: total > 0 && total < min,
      pays: [['cash', 'Нақд'], ['alif', 'Alif'], ['dc', 'DC'], ['debt', 'Қарз']].map(([k, name]) => { const on = num(s.pay[k]) > 0; return { name, label: 'Маблағ: ' + name, value: s.pay[k], cls: on ? 'pay on' : 'pay',
        fill: () => this.setState((t) => { const o = Object.entries(t.pay).reduce((a, [i, v]) => (i === k ? a : a + num(v)), 0), v = r2(total - o); return { pay: { ...t.pay, [k]: v > 0 ? String(v) : '' } }; }), set: (e) => { const v = e.target.value; this.setState((t) => ({ pay: { ...t.pay, [k]: v } })); } }; }),
      hasDebt: debt, who: s.who, setWho: (e) => this.setState({ who: e.target.value }), blocked,
      goLabel: !total ? 'Мол интихоб кунед' : rest > 0 ? 'Боз ' + fmt(rest) + ' сомонӣ' : rest < 0 ? fmt(-rest) + ' сомонӣ зиёд' : noName ? 'Номро нависед' : 'Фурӯхтан',
      finish: () => this.finish(), reset: () => this.clear()
    };
  }
}
