'use strict';
(() => {
  /* ═══════════ загальне ═══════════ */
  const W = 3840,
    H = 2160;
  const $ = id => document.getElementById(id);
  const clamp = (v, a, b) => Math.min(b, Math.max(a, v));
  const lerp = (a, b, t) => a + (b - a) * t;
  const mix = (a, b, t) => a.map((v, i) => lerp(v, b[i], t));
  const css = (c, a = 1) => `rgba(${c[0] | 0},${c[1] | 0},${c[2] | 0},${a})`;
  const ok = v => typeof v === 'number' && isFinite(v);

  /* ═══════════ мова ═══════════
   Слова лежать у words.js. Яку мову взяти, каже програма; без неї — адреса сторінки або англійська. */
  const TAGS = { en: 'en-GB', uk: 'uk-UA', ru: 'ru-RU', ro: 'ro-RO', he: 'he-IL' };
  let lang = '',
    words = {},
    nf = [];
  const say = (key, v) => (words[key] ?? key).replace(/\{(\w+)\}/g, (m, n) => v?.[n] ?? m);
  const percent = s => s + (lang === 'en' || lang === 'he' ? '%' : ' %');
  function speak(to) {
    if (to === lang || !window.WORDS[to]) return false;
    lang = to;
    words = window.WORDS[to];
    nf = [0, 1, 2, 3].map(d => new Intl.NumberFormat(TAGS[to], { minimumFractionDigits: d, maximumFractionDigits: d }));
    document.documentElement.lang = to;
    document.querySelectorAll('[data-t]').forEach(e => (e.textContent = say(e.dataset.t)));
    return true;
  }
  speak(new URLSearchParams(location.search).get('lang') || 'en') || speak('en');
  const fmt = (v, d = 0) => nf[d].format(Math.abs(v) < 0.5 * 10 ** -d ? 0 : v).replace('-', '−');
  const esc = s => String(s).replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' })[c]);

  const slots = {};
  document.querySelectorAll('[data-v]').forEach(e => {
    slots[e.dataset.v] = e;
  });
  const put = (k, s) => {
    const e = slots[k];
    if (e && e.textContent !== s) e.textContent = s;
  };

  /* ═══════════ числа ═══════════
   Кожна цифра стоїть у власній клітинці. Змінена цифра м’яко перетікає в нову, решта не рухається.
   Коли змінюється кількість знаків, перетікає все число, а одиниця поруч плавно посувається. */
  const FLOW = { duration: 800, easing: 'cubic-bezier(.4,0,.3,1)' };
  const row = s =>
    s
      .split(/(\d)/)
      .filter(Boolean)
      .map(t => (/\d/.test(t) ? `<span class="d${t === '1' ? ' one' : ''}"><span>${t}</span></span>` : `<span>${esc(t)}</span>`))
      .join('');
  // у рядку івритом число разом з одиницею йде зліва направо, інакше клітинки цифр стали б у зворотному порядку
  const cells = s =>
    /[\u0590-\u05ff]/.test(s)
      ? s
          .split(/(\d[\d.,]*(?:[\s\u200e]*(?:°C|[A-Za-z/]+))?)/)
          .filter(Boolean)
          .map(t => (/^\d/.test(t) ? `<bdi dir="ltr">${row(t)}</bdi>` : `<span>${esc(t)}</span>`))
          .join('')
      : row(s);
  const ghost = html => {
    const g = document.createElement('span');
    g.className = 'was';
    g.innerHTML = html;
    return g;
  };
  const melt = (g, news) => {
    g.animate({ opacity: [1, 0] }, FLOW).onfinish = () => g.remove();
    for (const n of news) n.animate({ opacity: [0, 1] }, FLOW);
  };
  let soft = () => false; // м’яко лише тоді, коли панель уже засвітилася: див. запуск
  function num(e, s) {
    const old = e._s;
    if (old === s) return;
    e._s = s;
    e.classList.add('num');
    e.querySelectorAll('.was').forEach(g => g.remove());
    if (!old || !soft()) {
      e.innerHTML = cells(s);
      return;
    }
    const thin = e === slots.time || document.body.classList.contains('hero-time'),
      shape = t => t.replace(/\d/g, (c, i) => (c === '1' && (thin || (e === slots.hero && !i)) ? '1' : '0')); // вужчі одиниці: див. .one
    if (shape(old) === shape(s)) {
      const a = old.match(/\d/g) || [],
        b = s.match(/\d/g) || [];
      e.querySelectorAll('.d').forEach((c, i) => {
        if (a[i] === b[i]) return;
        c.className = b[i] === '1' ? 'd one' : 'd';
        c.firstChild.textContent = b[i];
        const g = ghost(a[i]);
        c.append(g);
        melt(g, [c.firstChild]);
      });
      return;
    }
    const u = e.nextElementSibling,
      x = e.offsetLeft,
      ux = u ? u.offsetLeft : 0,
      g = ghost(e.innerHTML);
    e.innerHTML = cells(s);
    const news = [...e.children],
      dx = x - e.offsetLeft,
      du = u ? ux - u.offsetLeft : 0;
    if (getComputedStyle(e).display !== 'block') {
      g.style.left = dx + 'px';
      g.style.right = 'auto';
    }
    e.append(g);
    melt(g, news);
    if (du) u.animate({ transform: [`translateX(${du}px)`, 'none'] }, FLOW);
  }
  const digits = (k, s) => num(slots[k], s);

  const store = {
    get(k) {
      try {
        return JSON.parse(localStorage.getItem('panel.' + k));
      } catch {
        return null;
      }
    },
    set(k, v) {
      try {
        localStorage.setItem('panel.' + k, JSON.stringify(v));
      } catch {
        /* сховище недоступне */
      }
    }
  };

  const cfg = {
    logo: '',
    logoShow: true,
    logoSize: 100,
    city: '',
    hero: 0,
    accent: '#1c4eff',
    smooth: 1,
    pace: 4,
    detail: false,
    scale: 100,
    icons: 0
  };

  /* ═══════════ кольори ═══════════ */
  const WHITE = [255, 255, 255],
    FLARE = [255, 66, 54],
    WARM = [255, 178, 140];
  let COB, SKY, ICE;
  function setAccent(hex) {
    const m = /^#?([0-9a-f]{6})/i.exec(hex || '');
    const n = parseInt(m ? m[1] : '1c4eff', 16);
    COB = [n >> 16, (n >> 8) & 255, n & 255];
    SKY = n === 0x1c4eff ? [92, 180, 255] : mix(COB, WHITE, 0.42);
    ICE = mix(COB, WHITE, 0.9);
    document.documentElement.style.setProperty('--cob', css(COB));
    document.documentElement.style.setProperty('--sky', css(SKY));
  }
  // навантаження: від кобальту до льоду, останні 15 % червона зона
  const ramp = t =>
    t < 0.5 ? mix(COB, SKY, t / 0.5) : t < 0.85 ? mix(SKY, ICE, (t - 0.5) / 0.35) : mix(ICE, FLARE, Math.min(1, (t - 0.85) / 0.08));
  // холодна шкала для частоти
  const chill = t => (t < 0.6 ? mix(COB, SKY, t / 0.6) : mix(SKY, ICE, (t - 0.6) / 0.4));
  // температура 20…100 °C
  const heat = t =>
    t < 0.4 ? mix(COB, SKY, t / 0.4) : t < 0.66 ? mix(SKY, WARM, (t - 0.4) / 0.26) : mix(WARM, FLARE, Math.min(1, (t - 0.66) / 0.2));

  /* ═══════════ сцена ═══════════
   Прилади завжди стоять на своєму місці. Від вигляду залежить лише те, що під ними: вузька смуга внизу екрана
   (типово) або докладний нижній ярус. hz — обрій, far — дальній край світлових слідів, hw — їхня півширина
   біля обрію, amp — висота рельєфу. */
  const SLIM = { hz: 1790, far: 1088, hw: 800, amp: 165 },
    FULL = { hz: 1446, far: 1120, hw: 545, amp: 165 };
  let view = SLIM;
  const stage = $('stage'),
    base = $('base');
  let k = 1,
    dpr = 1,
    ox = 0,
    oy = 0;

  function place(cv, x, y, w, h, res = 1) {
    const q = k * res;
    cv.width = Math.max(1, Math.round(w * q));
    cv.height = Math.max(1, Math.round(h * q));
    const l = Math.round(x * k) / k,
      t = Math.round(y * k) / k;
    cv.style.cssText = `left:${l}px;top:${t}px;width:${cv.width / q}px;height:${cv.height / q}px`;
    cv.box = { x: l, y: t, w: cv.width / q, h: cv.height / q, q };
  }
  function begin(cv, c) {
    const b = cv.box;
    c.setTransform(1, 0, 0, 1, 0, 0);
    c.clearRect(0, 0, cv.width, cv.height);
    c.setTransform(b.q, 0, 0, b.q, -b.x * b.q, -b.y * b.q);
  }

  /* ═══════════ грановані шкали ═══════════
   Ламана з п'яти граней: 0 % внизу біля центру, 100 % вгорі біля центру.
   Права шкала є дзеркалом лівої. */
  const P = [
    [1352, 1238],
    [640, 1332],
    [352, 1068],
    [318, 622],
    [562, 338],
    [1352, 408]
  ];
  const TH = 86,
    SL = 0.42,
    FINS = 150;
  const sub = (a, b) => [b[0] - a[0], b[1] - a[1]],
    len = v => Math.hypot(v[0], v[1]);
  function cross(p, d, q, e) {
    const s = (e[0] * (p[1] - q[1]) - e[1] * (p[0] - q[0])) / (e[1] * d[0] - e[0] * d[1]);
    return [p[0] + d[0] * s, p[1] + d[1] * s];
  }
  function offset(o) {
    const E = [];
    for (let i = 0; i < P.length - 1; i++) {
      const d = sub(P[i], P[i + 1]),
        l = len(d),
        n = [d[1] / l, -d[0] / l];
      E.push({ p: [P[i][0] + n[0] * o, P[i][1] + n[1] * o], q: [P[i + 1][0] + n[0] * o, P[i + 1][1] + n[1] * o], d });
    }
    const R = [E[0].p];
    for (let i = 1; i < E.length; i++) R.push(cross(E[i - 1].p, E[i - 1].d, E[i].p, E[i].d));
    R.push(E[E.length - 1].q);
    return R;
  }
  const measure = L => {
    const s = [];
    let t = 0;
    for (let i = 0; i < L.length - 1; i++) {
      const l = len(sub(L[i], L[i + 1]));
      s.push(l);
      t += l;
    }
    return { s, t };
  };
  const trace = (c, L, move = true) => {
    L.forEach((p, i) => (i || !move ? c.lineTo(p[0], p[1]) : c.moveTo(p[0], p[1])));
  };

  const OUT = offset(TH),
    MID = offset(TH / 2),
    EDGE = offset(-14),
    TEMP = offset(-42),
    NUMS = offset(-96);
  const mMID = measure(MID),
    mTEMP = measure(TEMP),
    mNUMS = measure(NUMS);
  const SHADE = [0.88, 0.96, 1, 1.08, 0.98];
  function along(L, m, t) {
    let a = clamp(t, 0, 1) * m.t;
    for (let i = 0; i < m.s.length; i++) {
      if (a <= m.s[i] || i === m.s.length - 1) {
        const q = a / m.s[i];
        return { p: [lerp(L[i][0], L[i + 1][0], q), lerp(L[i][1], L[i + 1][1], q)], i };
      }
      a -= m.s[i];
    }
  }
  const facets = [];
  {
    let s0 = 0;
    for (let i = 0; i < P.length - 1; i++) {
      const a = P[i],
        b = P[i + 1],
        d = sub(a, b),
        l = len(d),
        u = [d[0] / l, d[1] / l],
        n = [u[1], -u[0]];
      const m0 = sub(a, OUT[i]),
        m1 = sub(b, OUT[i + 1]),
        g = 5;
      facets.push({
        u,
        n,
        s0,
        l: mMID.s[i],
        o: MID[i],
        clip: [
          [a[0] + (i ? u[0] * g : -u[0] * 60), a[1] + (i ? u[1] * g : -u[1] * 60)],
          [b[0] - (i < 4 ? u[0] * g : -u[0] * 60), b[1] - (i < 4 ? u[1] * g : -u[1] * 60)],
          [b[0] + m1[0] * 2 - (i < 4 ? u[0] * g : -u[0] * 60), b[1] + m1[1] * 2 - (i < 4 ? u[1] * g : -u[1] * 60)],
          [a[0] + m0[0] * 2 + (i ? u[0] * g : -u[0] * 60), a[1] + m0[1] * 2 + (i ? u[1] * g : -u[1] * 60)]
        ]
      });
      s0 += mMID.s[i];
    }
    // ребро, від якого на стику граней лишилася б тонка скалка, не малюємо
    facets.forEach((f, i) => {
      const gap = (p, a, b) => {
        const d = sub(a, b),
          l = len(d);
        return ((p[0] - a[0]) * d[1] - (p[1] - a[1]) * d[0]) / l;
      };
      f.has = Array.from({ length: FINS + 1 }, (_, j) => {
        const s = (j / FINS) * mMID.t - f.s0,
          e = [-TH / 2, TH / 2].map(h => [f.o[0] + f.u[0] * (s - h * SL) + f.n[0] * h, f.o[1] + f.u[1] * (s - h * SL) + f.n[1] * h]);
        const at = (q, sign) => Math.max(...e.map(p => sign * gap(p, P[q], OUT[q])));
        return (!i || at(i, inside(f, i)) > 13) && (i === 4 || at(i + 1, -inside(f, i + 1)) > 13);
      });
      function inside(f, q) {
        return Math.sign(gap([P[q][0] + f.u[0], P[q][1] + f.u[1]], P[q], OUT[q]));
      }
    });
  }
  // одне ребро: glow 0…1 — близькість до стрілки
  function fin(c, f, i, lit, glow, alpha = 1) {
    const t = i / FINS,
      s = t * mMID.t - f.s0,
      maj = i % (FINS / 10) === 0;
    const cx = f.o[0] + f.u[0] * s,
      cy = f.o[1] + f.u[1] * s;
    const h0 = -TH / 2,
      h1 = TH / 2 + (maj ? 14 : 0) + glow * 28;
    const x0 = cx + f.n[0] * h0 - f.u[0] * h0 * SL,
      y0 = cy + f.n[1] * h0 - f.u[1] * h0 * SL;
    const x1 = cx + f.n[0] * h1 - f.u[0] * h1 * SL,
      y1 = cy + f.n[1] * h1 - f.u[1] * h1 * SL;
    const g = c.createLinearGradient(x0, y0, x1, y1),
      sh = SHADE[facets.indexOf(f)];
    if (lit) {
      const q = mix(ramp(t), WHITE, glow * 0.82).map(v => Math.min(255, v * sh));
      g.addColorStop(0, css(q, alpha * (0.3 + 0.5 * glow)));
      g.addColorStop(0.3, css(q, alpha * 0.96));
      g.addColorStop(1, css(q, alpha * (0.78 + 0.22 * glow)));
    } else {
      const q = maj ? mix(SKY, WHITE, 0.35) : mix(COB, [150, 180, 230], 0.72);
      g.addColorStop(0, css(q, 0.09 * sh));
      g.addColorStop(0.55, css(q, (maj ? 0.66 : 0.36) * sh));
      g.addColorStop(1, css(q, 0.16));
    }
    c.strokeStyle = g;
    c.lineWidth = (maj ? 5.4 : 3.6) + glow * 2.8;
    c.beginPath();
    c.moveTo(x0, y0);
    c.lineTo(x1, y1);
    c.stroke();
  }
  function eachFacet(c, from, to, draw) {
    for (const f of facets) {
      const a = Math.max(from, Math.floor(((f.s0 - 80) / mMID.t) * FINS)),
        b = Math.min(to, Math.ceil(((f.s0 + f.l + 80) / mMID.t) * FINS));
      if (a > b) continue;
      c.save();
      c.beginPath();
      trace(c, f.clip);
      c.closePath();
      c.clip();
      for (let i = a; i <= b; i++) if (f.has[i]) draw(f, i);
      c.restore();
    }
  }

  const litSprite = document.createElement('canvas'); // усі ребра увімкнені, обрізається за показником
  const DIAL = [180, 150, 1290, 1330],
    HALO = [40, 20, 1600, 1580];
  const side = m => ({ m, v: 0, t: 0, vT: 0, tT: 0, live: false });
  const L = side(false),
    R = side(true);
  L.cv = $('dialL');
  R.cv = $('dialR');
  L.halo = $('haloL');
  R.halo = $('haloR');
  for (const d of [L, R]) {
    d.c = d.cv.getContext('2d');
    d.h = d.halo.getContext('2d');
  }
  const mirror = (c, m) => {
    if (m) {
      c.translate(W, 0);
      c.scale(-1, 1);
    }
  };

  function drawHalo(d) {
    const c = d.h,
      v = d.v,
      N = 44;
    begin(d.halo, c);
    mirror(c, d.m);
    if (v < 0.002) return;
    c.filter = `blur(${46 * d.halo.box.q}px)`;
    c.lineWidth = 104;
    c.lineCap = 'butt';
    for (let i = 0; i < N; i++) {
      const t0 = (i / N) * v,
        a = along(MID, mMID, t0),
        b = along(MID, mMID, ((i + 1.25) / N) * v);
      c.strokeStyle = css(ramp(t0), 0.1 + 0.62 * (i / N) ** 5 * clamp(v * 12, 0, 1));
      c.beginPath();
      c.moveTo(...a.p);
      if (a.i !== b.i) c.lineTo(...MID[a.i + 1]);
      c.lineTo(...b.p);
      c.stroke();
    }
    c.filter = 'none';
  }

  function drawDial(d) {
    const c = d.c,
      v = clamp(d.v, 0, 1),
      t = clamp(d.t, 0, 1),
      tone = d.cool ? chill : heat;
    begin(d.cv, c);
    mirror(c, d.m);

    // жар: світло від мітки температури всередину шкали
    if (t > 0.001) {
      const m = along(TEMP, mTEMP, t).p,
        q = tone(t),
        pw = 0.3 + 0.55 * t;
      c.save();
      c.beginPath();
      trace(c, EDGE);
      c.closePath();
      c.clip();
      const g = c.createRadialGradient(m[0], m[1], 6, m[0], m[1], 560);
      g.addColorStop(0, css(mix(q, WHITE, 0.35), 0.72 * pw));
      g.addColorStop(0.12, css(q, 0.42 * pw));
      g.addColorStop(0.42, css(mix(q, COB, 0.45), 0.15 * pw));
      g.addColorStop(1, css(COB, 0));
      c.fillStyle = g;
      c.fillRect(250, 300, 1150, 1080);
      const fade = c.createLinearGradient(1080, 0, 1345, 0);
      fade.addColorStop(0, 'rgba(0,0,0,0)');
      fade.addColorStop(1, '#000');
      c.restore();
      c.save();
      c.globalCompositeOperation = 'destination-out';
      c.fillStyle = fade;
      c.fillRect(1080, 300, 330, 1080);
      c.restore();
    }

    // увімкнені ребра: готовий шар + останні біля стрілки
    const iv = v * FINS,
      full = Math.floor(iv),
      cut = Math.max(0, full - 20);
    if (cut > 0) {
      const z = along(MID, mMID, (cut - 0.5) / FINS),
        f = facets[z.i],
        h0 = -TH / 2 - 6,
        h1 = TH / 2 + 60;
      const a = [z.p[0] + f.n[0] * h0 - f.u[0] * h0 * SL, z.p[1] + f.n[1] * h0 - f.u[1] * h0 * SL];
      const b = [z.p[0] + f.n[0] * h1 - f.u[0] * h1 * SL, z.p[1] + f.n[1] * h1 - f.u[1] * h1 * SL];
      const far = OUT.map((p, i) => [p[0] + (p[0] - P[i][0]) * 0.5, p[1] + (p[1] - P[i][1]) * 0.5]);
      c.save();
      c.beginPath();
      c.moveTo(P[0][0] + 60, P[0][1] - 8);
      trace(
        c,
        P.slice(1, z.i + 1).map(p => [p[0] + 4, p[1]]),
        false
      );
      c.lineTo(...a);
      c.lineTo(...b);
      trace(c, far.slice(1, z.i + 1).reverse(), false);
      c.lineTo(far[0][0] + 60, far[0][1] - 8);
      c.closePath();
      c.clip();
      c.drawImage(litSprite, DIAL[0], DIAL[1], litSprite.width / k, litSprite.height / k);
      c.restore();
    }
    if (v > 0.0005)
      eachFacet(c, cut, Math.min(FINS, full + 1), (f, i) => {
        const dd = iv - i;
        fin(c, f, i, true, dd >= 0 ? Math.exp((-dd * dd) / 80) : 1, dd >= 0 ? 1 : clamp(1 + dd, 0, 1));
      });

    // температура: лінія вздовж внутрішньої кромки
    if (t > 0.001) {
      const N = 90,
        e = Math.ceil(N * t);
      c.lineWidth = 7;
      c.lineCap = 'butt';
      c.lineJoin = 'miter';
      for (let i = 0; i < e; i++) {
        const a = along(TEMP, mTEMP, i / N),
          b = along(TEMP, mTEMP, Math.min(t, (i + 1.12) / N));
        c.strokeStyle = css(tone(i / N));
        c.beginPath();
        c.moveTo(...a.p);
        if (a.i !== b.i) c.lineTo(...TEMP[a.i + 1]);
        c.lineTo(...b.p);
        c.stroke();
      }
      const m = along(TEMP, mTEMP, t).p;
      c.fillStyle = css(tone(t), 0.35);
      c.beginPath();
      c.arc(m[0], m[1], 24, 0, 7);
      c.fill();
      c.fillStyle = '#fff';
      c.beginPath();
      c.arc(m[0], m[1], 11, 0, 7);
      c.fill();
    }
  }

  /* ═══════════ нерухомий шар ═══════════ */
  function drawBase() {
    base.width = Math.round(innerWidth * dpr);
    base.height = Math.round(innerHeight * dpr);
    base.style.cssText = `width:${base.width / dpr}px;height:${base.height / dpr}px`;
    const c = base.getContext('2d', { alpha: false });
    c.fillStyle = '#02040a';
    c.fillRect(0, 0, base.width, base.height);
    c.setTransform(k, 0, 0, k, Math.round(ox * dpr), Math.round(oy * dpr));
    const pool = (x, y, r, a, sy = 1) => {
      c.save();
      c.translate(x, y);
      c.scale(1, sy);
      const g = c.createRadialGradient(0, 0, 0, 0, 0, r);
      g.addColorStop(0, css(COB, a));
      g.addColorStop(0.4, css(COB, a * 0.42));
      g.addColorStop(0.75, css(COB, a * 0.1));
      g.addColorStop(1, css(COB, 0));
      c.fillStyle = g;
      c.fillRect(-r, -r, 2 * r, 2 * r);
      c.restore();
    };
    const hz = view.hz;
    pool(520, 860, 1150, 0.17);
    pool(W - 520, 860, 1150, 0.17);
    pool(W / 2, hz + 4, 1050, 0.2, 0.42);

    for (const m of [false, true]) {
      c.save();
      mirror(c, m);
      // скло шкали
      c.save();
      c.beginPath();
      trace(c, EDGE);
      c.closePath();
      c.clip();
      const g = c.createLinearGradient(300, 0, 1380, 0);
      g.addColorStop(0, css(mix(COB, [10, 16, 60], 0.45), 0.4));
      g.addColorStop(0.55, css(mix(COB, [8, 12, 50], 0.6), 0.16));
      g.addColorStop(1, css(COB, 0));
      c.fillStyle = g;
      c.fillRect(200, 200, 1300, 1300);
      // огранка: від кожного ребра до серцевини, світло падає згори
      const core = [1010, 822],
        cut = [[...EDGE], [0.02, 0.1, 0.045, 0.15, 0.06]];
      for (let i = 0; i < 5; i++) {
        const a = cut[0][i],
          b = cut[0][i + 1],
          h = c.createLinearGradient((a[0] + b[0]) / 2, (a[1] + b[1]) / 2, ...core);
        h.addColorStop(0, css(mix(COB, WHITE, 0.3), cut[1][i]));
        h.addColorStop(1, css(COB, 0));
        c.fillStyle = h;
        c.beginPath();
        c.moveTo(...a);
        c.lineTo(...b);
        c.lineTo(...core);
        c.closePath();
        c.fill();
      }
      c.restore();
      eachFacet(c, 0, FINS, (f, i) => fin(c, f, i, false, 0));
      c.lineJoin = 'miter';
      c.lineWidth = 3;
      c.strokeStyle = 'rgba(140,178,240,.24)';
      c.beginPath();
      trace(c, TEMP);
      c.stroke();
      c.restore();
    }
    // край панелі, від якого починаються світлові сліди
    let g = c.createLinearGradient(0, hz, 0, hz + 194);
    g.addColorStop(0, css(COB, 0.13));
    g.addColorStop(1, css(COB, 0));
    c.save();
    c.globalCompositeOperation = 'lighter';
    c.fillStyle = g;
    c.fillRect(-W, hz, 3 * W, 200);
    c.restore();
    g = c.createLinearGradient(140, 0, W - 140, 0);
    for (const [s, a] of [
      [0, 0],
      [0.12, 0.28],
      [0.5, 0.9],
      [0.88, 0.28],
      [1, 0]
    ])
      g.addColorStop(s, css(mix(SKY, WHITE, 0.3), a));
    c.fillStyle = g;
    c.fillRect(140, hz - 1, W - 280, 3);
    grain(c);

    // спрайт увімкнених ребер
    litSprite.width = Math.round(DIAL[2] * k);
    litSprite.height = Math.round(DIAL[3] * k);
    const s = litSprite.getContext('2d');
    s.setTransform(k, 0, 0, k, -DIAL[0] * k, -DIAL[1] * k);
    eachFacet(s, 0, FINS, (f, i) => fin(s, f, i, true, 0));
  }
  function grain(c) {
    // дрібний шум ховає смуги на темних градієнтах
    const n = document.createElement('canvas');
    n.width = n.height = 256;
    const q = n.getContext('2d'),
      d = q.createImageData(256, 256);
    let z = 1;
    const rnd = () => (z = (z * 16807) % 2147483647) / 2147483647; // щоразу той самий візерунок
    for (let i = 0; i < d.data.length; i += 4) {
      d.data[i] = d.data[i + 1] = d.data[i + 2] = rnd() < 0.5 ? 0 : 255;
      d.data[i + 3] = rnd() * 5;
    }
    q.putImageData(d, 0, 0);
    c.setTransform(1, 0, 0, 1, 0, 0);
    c.fillStyle = c.createPattern(n, 'repeat');
    c.fillRect(0, 0, c.canvas.width, c.canvas.height);
  }

  /* ═══════════ світлові сліди: історія навантаження за хвилину ═══════════ */
  const ROAD = { dz: 0.085, n: 64, sub: 8 }; // n замірів, sub кроків між ними; розміри залежать від вигляду: див. layout
  const trail = { lanes: [], hist: [], t0: 0, period: 1000, gl: null };
  function initRoad() {
    const cv = $('road'),
      gl = cv.getContext('webgl', { alpha: true, premultipliedAlpha: true, antialias: false, preserveDrawingBuffer: false });
    trail.gl = gl;
    if (!gl) return;
    const sh = (t, s) => {
      const o = gl.createShader(t);
      gl.shaderSource(o, s);
      gl.compileShader(o);
      if (!gl.getShaderParameter(o, gl.COMPILE_STATUS)) console.error(gl.getShaderInfoLog(o));
      return o;
    };
    const p = gl.createProgram();
    gl.attachShader(
      p,
      sh(
        gl.VERTEX_SHADER,
        `
    attribute vec3 a; attribute vec3 h; // смуга, крок, бік | висота, попередня, наступна
    uniform vec4 box, geo; uniform float f, dz, amp, px, curtain;
    varying float vd, vw, vh, vp, vc;
    vec2 at(float x, float j, float y){ float p = 1. / (1. + (j - 1. + f) * dz); return vec2(geo.x + x * geo.z * p, geo.y + (geo.w - geo.y) * p - y * amp * p); }
    void main(){
      if (curtain > 1.5) { // стовпчик: a.y — низ або верх, h — новий і попередній замір
        vh = mix(h.y, h.x, f * f * (3. - 2. * f)); vp = 1.; vc = a.y; vw = 5.; vd = a.z * (vw * .5 + 1. / px);
        vec2 b = vec2(geo.x + a.x * geo.z + vd, geo.w - a.y * vh * amp);
        gl_Position = vec4((b.x - box.x) / box.z * 2. - 1., 1. - (b.y - box.y) / box.w * 2., 0., 1.); return;
      }
      float p = 1. / (1. + (a.y - 1. + f) * dz);
      vec2 q; vh = h.x; vp = p; vc = a.z * .5 + .5; vw = mix(1.1, 4.2, p); vd = 0.;
      if (curtain > .5) q = at(a.x, a.y, a.z > 0. ? h.x : 0.);
      else {
        vec2 t = normalize(at(a.x, a.y - ${(1 / ROAD.sub).toFixed(4)}, h.y) - at(a.x, a.y + ${(1 / ROAD.sub).toFixed(4)}, h.z));
        vd = a.z * (vw * .5 + 1. / px); q = at(a.x, a.y, h.x) + vec2(-t.y, t.x) * vd;
      }
      gl_Position = vec4((q.x - box.x) / box.z * 2. - 1., 1. - (q.y - box.y) / box.w * 2., 0., 1.);
    }`
      )
    );
    gl.attachShader(
      p,
      sh(
        gl.FRAGMENT_SHADER,
        `
    precision highp float; varying float vd, vw, vh, vp, vc; uniform vec3 c0, c1, c2; uniform float curtain, px;
    void main(){
      vec3 c = vh < .45 ? mix(c0, c1, vh / .45) : mix(c1, c2, (vh - .45) / .55);
      float far = smoothstep(.155, .42, vp), al;
      if (vp > 1.0005) discard;
      if (curtain > 1.5) { al = clamp((vw * .5 - abs(vd)) * px + .5, 0., 1.) * (.12 + .88 * vc * vc); c = mix(c, vec3(1.), .35 * vc); }
      else if (curtain > .5) al = far * vh * vc * vc * .3;
      else al = clamp((vw * .5 - abs(vd)) * px + .5, 0., 1.) * far * (.3 + .7 * smoothstep(0., .6, vh));
      gl_FragColor = vec4(c * al, al * .55);
    }`
      )
    );
    gl.linkProgram(p);
    if (!gl.getProgramParameter(p, gl.LINK_STATUS)) {
      console.error(gl.getProgramInfoLog(p));
      trail.gl = null;
      return;
    }
    gl.useProgram(p);
    trail.u = {};
    for (const n of ['box', 'geo', 'f', 'dz', 'amp', 'px', 'curtain', 'c0', 'c1', 'c2']) trail.u[n] = gl.getUniformLocation(p, n);
    trail.vb = gl.createBuffer();
    trail.ib = gl.createBuffer();
    trail.count = 0;
    gl.bindBuffer(gl.ARRAY_BUFFER, trail.vb);
    gl.bindBuffer(gl.ELEMENT_ARRAY_BUFFER, trail.ib);
    for (const [n, o] of [
      ['a', 0],
      ['h', 12]
    ]) {
      const l = gl.getAttribLocation(p, n);
      gl.enableVertexAttribArray(l);
      gl.vertexAttribPointer(l, 3, gl.FLOAT, false, 24, o);
    }
    gl.enable(gl.BLEND);
    gl.blendFunc(gl.ONE, gl.ONE_MINUS_SRC_ALPHA);
  }
  $('road').addEventListener('webglcontextlost', e => {
    e.preventDefault();
    trail.gl = null;
  });
  $('road').addEventListener('webglcontextrestored', () => {
    initRoad();
    uploadRoad();
  });

  const squeeze = (a, n) =>
    a.length <= n
      ? a
      : Array.from({ length: n }, (_, i) => {
          const p = a.slice(Math.floor((i * a.length) / n), Math.floor(((i + 1) * a.length) / n));
          return p.reduce((x, y) => x + y, 0) / p.length;
        });
  function pushRoad(cpu, gpu) {
    cpu = squeeze(cpu, 32);
    const spread = (n, s) => Array.from({ length: n }, (_, i) => s * lerp(0.2, 0.98, n > 1 ? i / (n - 1) : 0.5));
    const lanes = [...spread(cpu.length, -1), ...spread(gpu.length, 1)],
      row = [...cpu, ...gpu];
    if (lanes.length !== trail.lanes.length) {
      trail.lanes = lanes;
      trail.hist = [];
    }
    if (!trail.hist.length) trail.hist = Array.from({ length: ROAD.n }, () => row.map(() => 0));
    trail.hist.unshift(row);
    trail.hist.length = ROAD.n;
    const now = performance.now();
    if (trail.t0) trail.period = clamp(lerp(trail.period, now - trail.t0, 0.3), 400, 6000);
    trail.t0 = now;
    uploadRoad();
  }
  function uploadRoad() {
    const gl = trail.gl,
      n = trail.lanes.length,
      U = ROAD.sub,
      S = (ROAD.n - 1) * U + 1;
    if (!gl || !n) return;
    const v = new Float32Array(n * S * 12),
      ix = new Uint16Array(n * (S - 1) * 6);
    let q = 0,
      z = 0;
    trail.lanes.forEach((x, i) => {
      const one = r => trail.hist[clamp(r, 0, ROAD.n - 1)][i];
      const raw = r => {
        const w = clamp(Math.floor((r - 12) / 9), 0, 4);
        let t = 0;
        for (let o = -w; o <= w; o++) t += one(r + o);
        return t / (2 * w + 1);
      };
      const at = r => {
        const t = clamp(r, 0, S - 1) / U,
          j = Math.floor(t),
          w = t - j,
          e = w * w * (3 - 2 * w);
        return lerp(raw(j), raw(j + 1), e);
      };
      for (let j = 0; j < S; j++) {
        const y = at(j),
          a = at(j - 1),
          b = at(j + 1);
        for (const s of [-1, 1]) {
          v[q++] = x;
          v[q++] = j / U;
          v[q++] = s;
          v[q++] = y;
          v[q++] = a;
          v[q++] = b;
        }
        if (j < S - 1) {
          const o = (i * S + j) * 2;
          ix[z++] = o;
          ix[z++] = o + 1;
          ix[z++] = o + 2;
          ix[z++] = o + 1;
          ix[z++] = o + 3;
          ix[z++] = o + 2;
        }
      }
    });
    const bar = new Float32Array(n * 24),
      bx = new Uint16Array(n * 6);
    let bq = 0,
      bz = 0;
    trail.lanes.forEach((x, i) => {
      const o = n * S * 2 + i * 4;
      for (const top of [0, 1])
        for (const s of [-1, 1]) {
          bar[bq++] = x;
          bar[bq++] = top;
          bar[bq++] = s;
          bar[bq++] = trail.hist[0][i];
          bar[bq++] = trail.hist[1][i];
          bar[bq++] = 0;
        }
      for (const e of [0, 1, 2, 1, 3, 2]) bx[bz++] = o + e;
    });
    gl.bufferData(gl.ARRAY_BUFFER, v.byteLength + bar.byteLength, gl.DYNAMIC_DRAW);
    gl.bufferSubData(gl.ARRAY_BUFFER, 0, v);
    gl.bufferSubData(gl.ARRAY_BUFFER, v.byteLength, bar);
    gl.bufferData(gl.ELEMENT_ARRAY_BUFFER, ix.byteLength + bx.byteLength, gl.DYNAMIC_DRAW);
    gl.bufferSubData(gl.ELEMENT_ARRAY_BUFFER, 0, ix);
    gl.bufferSubData(gl.ELEMENT_ARRAY_BUFFER, ix.byteLength, bx);
    trail.count = z;
    trail.bars = bz;
  }
  function drawRoad(now) {
    const gl = trail.gl,
      cv = $('road');
    if (!gl) return;
    const b = cv.box,
      f = trail.t0 ? clamp((now - trail.t0) / trail.period, 0, 1) : 1,
      u = trail.u;
    gl.viewport(0, 0, cv.width, cv.height);
    gl.clearColor(0, 0, 0, 0);
    gl.clear(gl.COLOR_BUFFER_BIT);
    if (!trail.count) return;
    gl.uniform4f(u.box, b.x, b.y, b.w, b.h);
    gl.uniform4f(u.geo, 1920, ROAD.hy, ROAD.hw, ROAD.by);
    gl.uniform1f(u.f, cfg.smooth ? f : 1);
    gl.uniform1f(u.dz, ROAD.dz);
    gl.uniform1f(u.amp, ROAD.amp);
    gl.uniform1f(u.px, k);
    [COB, SKY, ICE].forEach((c, i) => gl.uniform3f(u['c' + i], c[0] / 255, c[1] / 255, c[2] / 255));
    for (const c of [1, 0]) {
      gl.uniform1f(u.curtain, c);
      gl.drawElements(gl.TRIANGLES, trail.count, gl.UNSIGNED_SHORT, 0);
    }
    gl.uniform1f(u.curtain, 2);
    gl.drawElements(gl.TRIANGLES, trail.bars, gl.UNSIGNED_SHORT, trail.count * 2);
  }

  /* ═══════════ розмітка під розмір екрана ═══════════ */
  function layout() {
    dpr = devicePixelRatio || 1;
    const free = innerWidth * (1 - cfg.icons / 100),
      s = (Math.min(free / W, innerHeight / H) * cfg.scale) / 100;
    k = s * dpr;
    ox = Math.round((innerWidth - free + (free - W * s) / 2) * dpr) / dpr;
    oy = Math.round(((innerHeight - H * s) / 2) * dpr) / dpr;
    stage.style.transform = `translate(${ox}px,${oy}px) scale(${s})`;
    const { hz, far, hw, amp } = view;
    Object.assign(ROAD, { x: W / 2 - hw - 55, y: far - 24, w: 2 * hw + 110, h: hz - far + 24, hy: far, by: hz, hw, amp });
    drawBase();
    for (const d of [L, R]) {
      const m = (b, res) => [d.m ? W - b[0] - b[2] : b[0], b[1], b[2], b[3], res];
      place(d.cv, ...m(DIAL, 1));
      place(d.halo, ...m(HALO, 0.1 / k));
    }
    place($('road'), ROAD.x, ROAD.y, ROAD.w, ROAD.h);
    dirty = true;
    kick();
  }

  /* ═══════════ запуск ═══════════
   Доки вікно не стало на місце і не прийшли перші дані, видно лише порожню панель.
   Далі стрілки один раз проходять усю шкалу, а написи проступають один за одним. */
  const go = { shown: false, data: false, on: false };
  document.querySelectorAll('.nums').forEach((e, m) => {
    e.innerHTML = [0, 1, 2, 3, 4, 5]
      .map(i => {
        const q = along(NUMS, mNUMS, i / 5).p;
        return `<b class="wake" style="left:${(m ? W - q[0] : q[0]).toFixed(1)}px;top:${q[1].toFixed(1)}px;--at:${[0, 0.06, 0.14, 0.26, 0.42, 0.62][i]}s">${i * 20}</b>`;
      })
      .join('');
  });
  function ignite(late) {
    if (go.on || paused || !go.shown || (!go.data && !late)) return;
    go.on = true;
    born = performance.now();
    document.body.classList.remove('cold');
    kick();
  }
  soft = () => go.on && !paused && cfg.smooth && !calm.matches && performance.now() - born > 2600;
  const soon = () => {
    ignite();
    setTimeout(() => ignite(true), 4000);
  }; // датчики мовчать: показуємо те, що є
  function present() {
    go.shown = true;
    soon();
  }
  const rise = id => {
    const e = $(id);
    if (go.on && performance.now() - born > 1200) e.style.setProperty('--at', '0s');
    e.classList.remove('wait');
  };
  // виклик після того, як намальоване справді потрапило на екран
  function painted(f) {
    let n = 0;
    const one = () => {
      if (!n++) f();
    };
    requestAnimationFrame(() => requestAnimationFrame(one));
    setTimeout(one, 500);
  }

  /* ═══════════ анімація ═══════════ */
  let raf = 0,
    last = 0,
    dirty = true,
    paused = false,
    born = 0;
  const calm = matchMedia('(prefers-reduced-motion: reduce)');
  function frame(now) {
    raf = 0;
    if (paused) return;
    const eco = !cfg.smooth || calm.matches,
      gap = 1000 / (cfg.smooth === 2 ? 60 : 30);
    if (now - last < gap - 3) {
      raf = requestAnimationFrame(frame);
      return;
    }
    const dt = Math.min(0.1, (now - last) / 1000);
    last = now;
    const age = go.on ? (now - born) / 1000 : 9,
      sweep = !calm.matches && age < 1.1;
    let busy = age < 1.2;
    for (const d of [L, R]) {
      const v = sweep ? 1 : go.on ? d.vT : 0,
        t = sweep ? 1 : go.on ? d.tT : 0,
        e = 1 - Math.exp(-dt * (age < 2.4 ? 4.2 : 2.6));
      const v0 = d.v,
        t0 = d.t;
      d.v = Math.abs(v - d.v) < 0.0008 ? v : lerp(d.v, v, e);
      d.t = Math.abs(t - d.t) < 0.0008 ? t : lerp(d.t, t, e);
      if (dirty || d.v !== v0 || d.t !== t0) {
        drawHalo(d);
        drawDial(d);
        busy = true;
      }
    }
    drawRoad(now);
    dirty = false;
    if (busy || !eco) raf = requestAnimationFrame(frame);
  }
  const kick = () => {
    if (!raf && !paused) raf = requestAnimationFrame(frame);
  };

  /* ═══════════ дані від програми ═══════════ */
  const short = s =>
    (s || '')
      .replace(/\((R|TM|C)\)/gi, '')
      .replace(/^\d+th Gen\s+/i, '')
      .replace(/^(AMD|Intel|NVIDIA GeForce|NVIDIA)\s+/i, '')
      .replace(/\s+(\d+-Core )?Processor.*$/i, '')
      .replace(/\s+CPU\b.*$/i, '')
      .replace(/\s+@.*$/, '')
      .replace(/\s{2,}/g, ' ')
      .trim();
  const GB = 1073741824;

  /* ═══════════ показ ═══════════ */
  const dash = (v, d) => (ok(v) ? fmt(v, d) : '–');
  const heatT = c => (ok(c) ? clamp((c - 20) / 80, 0, 1) : 0);
  function rate(v) {
    return !ok(v) ? ['–', ''] : v < 1048576 ? [fmt(v / 1024), say('kb_s')] : [fmt(v / 1048576, v < 104857600 ? 1 : 0), say('mb_s')];
  }
  const gb = v => fmt(v / GB, v < 100 * GB ? 1 : 0);

  function stats(id, rows) {
    const box = $(id),
      list = rows.filter(r => r && (ok(r[1]) || typeof r[1] === 'string')).slice(0, 4),
      key = list.map(r => r[0]).join('|');
    if (box.dataset.k !== key) {
      box.dataset.k = key;
      box.innerHTML = list.map(r => `<div><dd><b></b><i>${r[3]}</i></dd><dt>${r[0]}</dt></div>`).join('');
    }
    box.querySelectorAll('b').forEach((b, i) => {
      const [n, v, d] = list[i];
      num(b, ok(v) ? fmt(hold(id + n, v, d), d) : v);
    });
  }
  const ghz = v => v / 1000;

  function showHero(D) {
    const modes = {
      power() {
        const c = D?.cpu?.power,
          g = D?.gpu?.own === false ? NaN : D?.gpu?.power;
        if (!ok(c) && !ok(g)) return null;
        return [
          fmt(hold('power', (ok(c) ? c : 0) + (ok(g) ? g : 0))),
          say('watt'),
          say(ok(c) && ok(g) ? 'use_both' : ok(c) ? 'use_cpu' : 'use_gpu')
        ];
      },
      ct: () => (ok(D?.cpu?.temp) ? [fmt(hold('cpuT', D.cpu.temp)), '°C', say('temp_cpu')] : null),
      gt: () => (ok(D?.gpu?.temp) ? [fmt(hold('gpuT', D.gpu.temp)), '°C', say('temp_gpu')] : null),
      cc: () => (ok(D?.cpu?.clock) ? [fmt(hold('cpuC', ghz(D.cpu.clock), 2), 2), say('ghz'), say('clock_cpu')] : null),
      time: () => [clockText(), '', '']
    };
    const want = [['power', 'time'], ['ct', 'time'], ['gt', 'time'], ['cc', 'time'], ['time']][cfg.hero] || ['time'];
    for (const m of want) {
      const r = modes[m]();
      if (!r) continue;
      digits('hero', r[0]);
      put('heroUnit', r[1]);
      put('heroCap', r[2]);
      $('hero').classList.toggle('long', r[0].length > 3);
      document.body.classList.toggle('hero-time', m === 'time');
      return;
    }
  }

  /* контрольні лампи */
  const LAMPS = {
    link: '<path d="M5 34h12l7-18 11 32 8-20 5 6h11"/>',
    cpu: '<rect x="17" y="17" width="30" height="30" rx="4"/><path d="M25 17V8M32 17V8M39 17V8M25 56v-9M32 56v-9M39 56v-9M17 25H8M17 32H8M17 39H8M56 25h-9M56 32h-9M56 39h-9M32 24v9"/><circle cx="32" cy="38" r="3.4"/>',
    gpu: '<path d="M7 11v43M7 18h46a4 4 0 0 1 4 4v18a4 4 0 0 1-4 4H7M15 44v7h20v-7"/><circle cx="41" cy="31" r="7.5"/><path d="M20 24v8"/><circle cx="20" cy="37" r="2.6"/>',
    ram: '<path d="M6 19h52v9c-3 0-3 7 0 7v11H6V35c3 0 3-7 0-7z"/><path d="M17 26v9M27 26v9M37 26v9M47 26v9M15 46v6M24 46v6M33 46v6M42 46v6M50 46v6"/>',
    disk: '<ellipse cx="32" cy="16" rx="20" ry="7.5"/><path d="M12 16v32c0 4.2 9 7.5 20 7.5s20-3.3 20-7.5V16M12 32c0 4.2 9 7.5 20 7.5s20-3.3 20-7.5"/>',
    net: '<circle cx="32" cy="32" r="23"/><path d="M9 32h46M32 9c8 7 10 15 10 23s-2 16-10 23c-8-7-10-15-10-23s2-16 10-23z"/>',
    ice: '<path d="M32 7v50M10.3 19.5l43.4 25M10.3 44.5l43.4-25M25 11l7 7 7-7M25 53l7-7 7 7M11.5 27.5l9.5-2.5-2.5-9.5M52.5 36.5l-9.5 2.5 2.5 9.5M18.5 48.5l2.5-9.5-9.5-2.5M45.5 15.5l-2.5 9.5 9.5 2.5"/>'
  };
  $('lamps').innerHTML = Object.entries(LAMPS)
    .map(([n, p]) => `<li id="lamp-${n}"><svg viewBox="0 0 64 64">${p}</svg></li>`)
    .join('');
  const state = { S: null, linked: false, tried: false, wx: null, notes: [] };
  function lamps() {
    const D = state.S,
      notes = [],
      lamp = (n, c, text) => {
        $('lamp-' + n).className = c ? 'on ' + c : '';
        if (text) notes.push([c, text]);
      };
    const lvl = (v, w, b) => (!ok(v) ? '' : v >= b ? 'bad' : v >= w ? 'warn' : '');
    document.body.classList.toggle('no-link', !state.linked);
    if (!state.linked)
      lamp('link', state.tried ? 'warn' : '', say(state.tried ? 'no_link' : 'sensors_wait'));
    else lamp('link', 'ok');
    let c = lvl(D?.cpu?.temp, 90, 96);
    lamp('cpu', c, c && say('hot_cpu', { t: fmt(D.cpu.temp) }));
    c = lvl(D?.gpu?.temp, 84, 90);
    lamp('gpu', c, c && say('hot_gpu', { t: fmt(D.gpu.temp) }));
    c = lvl(D?.ram?.load, 90, 96);
    lamp('ram', c, c && say('ram_full', { p: fmt(D.ram.load) }));
    let dc = '',
      dt = '';
    for (const d of D?.disks || []) {
      const a = lvl(d.used, 90, 97),
        b = lvl(d.temp, ok(d.warn) && d.warn > 40 ? d.warn : 70, ok(d.crit) && d.crit > 40 ? d.crit : 80),
        x = a === 'bad' || b === 'bad' ? 'bad' : a || b;
      if (x && (!dc || (x === 'bad' && dc !== 'bad'))) {
        dc = x;
        dt = b && (b === 'bad' || !a) ? `${d.name}: ${fmt(d.temp)} °C` : say('disk_full', { name: d.name, p: fmt(d.used) });
      }
    }
    lamp('disk', dc, dt);
    lamp('net', navigator.onLine ? '' : 'warn', navigator.onLine ? '' : say('offline'));
    const t = state.wx?.data?.current?.temperature_2m;
    lamp('ice', ok(t) && t <= 3 ? 'info' : '');
    notes.sort((a, b) => (b[0] === 'bad') - (a[0] === 'bad'));
    state.notes = notes;
    message();
  }
  function message() {
    const n = state.notes,
      i = n.length ? Math.floor(Date.now() / 5000) % n.length : 0,
      m = n[i] || ['', state.linked ? say('all_fine') : ''];
    put('msg', m[1]);
    $('msg').className = m[0];
  }

  /* пам’ять і диски */
  function meters(D) {
    const rows = [];
    if (D.ram && ok(D.ram.load))
      rows.push([
        say('ram_long'),
        ok(D.ram.total) ? say('used_of', { used: gb(D.ram.used), total: gb(D.ram.total) }) : percent(fmt(D.ram.load)),
        '',
        D.ram.load,
        90,
        96
      ]);
    if (D.gpu && D.gpu.total && ok(D.gpu.used))
      rows.push([say('vram_long'), say('used_of', { used: gb(D.gpu.used), total: gb(D.gpu.total) }), '', (D.gpu.used / D.gpu.total) * 100, 92, 98]);
    if (ok(D.bat)) rows.push([say('battery'), percent(fmt(D.bat)), '', D.bat, 101, 101]);
    for (const d of D.disks)
      if (ok(d.used)) rows.push([d.name, percent(fmt(d.used)), ok(d.temp) && d.temp > 0 ? `${fmt(d.temp)} °C` : '', d.used, 90, 97]);
    bars('meters', rows.slice(0, 5));
    // у вузькій смузі лише пам’ять, батарея та диски, без назв моделей
    const few = [];
    if (D.ram && ok(D.ram.load)) few.push([say('ram_short'), percent(fmt(D.ram.load)), '', D.ram.load, 90, 96]);
    if (ok(D.bat)) few.push([say('battery'), percent(fmt(D.bat)), '', D.bat, 101, 101]);
    for (const d of D.disks) if (ok(d.used)) few.push([say('disk_x', { d: d.name[0] }), percent(fmt(d.used)), '', d.used, 90, 97]);
    bars('sMeters', few.slice(0, 4));
  }
  function bars(id, list) {
    const box = $(id),
      key = list.map(r => r[0]).join('|');
    if (box.dataset.k !== key) {
      box.dataset.k = key;
      box.innerHTML = list
        .map(r => `<div class="m"><div class="t"><span>${esc(r[0])}</span><i></i><b></b></div><div class="bar"><u></u></div></div>`)
        .join('');
    }
    [...box.children].forEach((m, i) => {
      const r = list[i];
      m.className = 'm ' + (r[3] >= r[5] ? 'bad' : r[3] >= r[4] ? 'warn' : '');
      num(m.querySelector('i'), r[2]);
      num(m.querySelector('b'), r[1]);
      m.querySelector('u').style.transform = `scaleX(${clamp(r[3] / 100, 0, 1)})`;
    });
  }
  const net = { d: [], u: [] };
  function network(n) {
    for (const [k, v] of [
      ['Down', n?.d],
      ['Up', n?.u]
    ]) {
      const [a, u] = rate(ok(v) ? hold('net' + k, v, 0, 0.05, 8192) : v);
      for (const p of ['net', 's']) {
        digits(p + k, a);
        digits(p + k + 'U', u);
      }
    }
  }
  function plot(n) {
    net.d.push(n?.d || 0);
    net.u.push(n?.u || 0);
    if (net.d.length > 61) {
      net.d.shift();
      net.u.shift();
    }
    // завантаження росте вгору від осі, вивантаження вниз; масштаб спільний
    const top = Math.max(262144, ...net.d, ...net.u),
      N = net.d.length,
      X = i => 460 - ((N - 1 - i) * 460) / 60,
      y0 = 62;
    const draw = (q, s, h, fill, ink) => {
      const p = q.map((v, i) => `${i ? 'L' : 'M'}${X(i).toFixed(1)} ${(y0 - s * Math.sqrt(v / top) * h).toFixed(1)}`).join('');
      return `<path d="${p}L460 ${y0}L${X(0).toFixed(1)} ${y0}Z" fill="${fill}"/><path d="${p}" fill="none" stroke="${ink}" stroke-width="2.5" stroke-linejoin="round"/>`;
    };
    $('netPlot').innerHTML = draw(net.d, 1, 58, css(SKY, 0.26), css(SKY)) + draw(net.u, -1, 32, css(COB, 0.34), css(mix(COB, SKY, 0.45)));
  }

  /* усі датчики: сторінки гортаються самі */
  const UNITS = {
    '%': [1, percent],
    C: [1, v => v + ' °C'],
    MHz: [0, v => v + ' ' + say('u_mhz')],
    W: [1, v => v + ' ' + say('watt')],
    V: [3, v => v + ' ' + say('volt')],
    RPM: [0, v => v + ' ' + say('rpm')],
    Mb: [0, v => v + ' ' + say('u_mbit')],
    n: [0, v => v]
  };
  function size(v, tail) {
    const k = v >= 1024 * GB ? [1024 * GB, 't', 2] : v >= GB ? [GB, 'g', 1] : v >= 1048576 ? [1048576, 'm', 1] : [1024, 'k', 0];
    return fmt(v / k[0], k[2]) + ' ' + say(k[1] + '_byte') + tail;
  }
  function span(s) {
    const d = Math.floor(s / 86400),
      h = Math.floor(s / 3600) % 24,
      m = Math.floor(s / 60) % 60;
    return d ? say('days_hours', { d, h }) : say('hours_min', { h, m });
  }
  const nice = (v, u) =>
    u === 'B'
      ? size(v, say('byte'))
      : u === 'B/s'
        ? size(v, say('byte') + say('per_s'))
        : u === 's'
          ? span(v)
          : UNITS[u]
            ? UNITS[u][1](fmt(v, UNITS[u][0]))
            : fmt(v, 1);
  const PER = 10,
    book = { key: '', pages: [], at: 0, t: 0 };
  function paginate(groups) {
    const key = groups.map(g => g.name + g.s.length).join('|');
    if (key === book.key) return;
    book.key = key;
    const cols = [[]];
    for (const g of groups) {
      const head = { h: g.name };
      [head, ...g.s].forEach(x => {
        let c = cols[cols.length - 1];
        if (c.length >= PER || (x === head && c.length >= PER - 1)) {
          cols.push((c = []));
          if (x !== head && cols.length % 2) c.push(head);
        } // нова сторінка починається з назви пристрою
        c.push(x === head ? x : { id: x[0] });
      });
    }
    book.pages = [];
    for (let i = 0; i < cols.length; i += 2) book.pages.push([cols[i], cols[i + 1] || []]);
    book.at = Math.min(book.at, book.pages.length - 1);
    book.t = book.t || Date.now();
    book.count = groups.reduce((a, g) => a + g.s.length, 0);
    buildPage();
  }
  function buildPage() {
    const pg = book.pages[book.at];
    if (!pg) return;
    const pad = c => [...c, ...Array(PER - c.length).fill(null)];
    $('rows').innerHTML = pg
      .map(pad)
      .flat()
      .map(r =>
        !r
          ? '<div></div>'
          : r.h
            ? `<div class="h">${esc(r.h)}</div>`
            : `<div data-id="${esc(r.id)}"><span></span><p class="rng"><u></u></p><b></b></div>`
      )
      .join('');
    put('allPage', book.pages.length > 1 ? say('page_of', { n: book.at + 1, m: book.pages.length }) : '');
    put('allTitle', say('all_sensors_n', { n: book.count }));
  }
  function fillPage(groups) {
    const map = new Map();
    for (const g of groups) for (const s of g.s) map.set(s[0], s);
    for (const e of $('rows').querySelectorAll('[data-id]')) {
      const s = map.get(e.dataset.id);
      if (!s) continue;
      e.children[0].textContent = s[1];
      num(e.children[2], nice(s[3] === 's' ? s[2] : hold(s[0], s[2], UNITS[s[3]] ? UNITS[s[3]][0] : 0), s[3]));
      const v = s[2],
        a = s[4],
        b = s[5],
        flat = !(b > a) || s[3] === 's';
      e.children[1].style.visibility = flat ? 'hidden' : 'visible';
      if (!flat) e.children[1].firstChild.style.left = clamp(((v - a) / (b - a)) * 100, 0, 100) + '%';
    }
  }
  function turnPage() {
    if (book.pages.length < 2 || Date.now() - book.t < 9000) return;
    book.t = Date.now();
    const box = $('rows');
    box.classList.add('flip');
    setTimeout(() => {
      book.at = (book.at + 1) % book.pages.length;
      buildPage();
      if (state.S?.all) fillPage(state.S.all);
      box.classList.remove('flip');
    }, 190);
  }

  /* Заміри приходять щосекунди. За ними рухаються стрілки, сліди й графік мережі, а числа міняються рідше,
   раз на cfg.pace секунд, і показують середнє за цей час. Стрілка йде за тим самим середнім, тож збігається з числом. */
  const recent = [];
  let shownAt = 0,
    kit = '',
    kitAt = 0;
  const LAST = new Set(['peak', 'max', 'total', 'warn', 'crit', 'proc', 'threads', 'bat', 'lanes']); // це не усереднюється
  function mean(all) {
    const last = all[all.length - 1];
    if (typeof last === 'number') {
      const v = all.filter(ok);
      return v.length ? v.reduce((a, b) => a + b, 0) / v.length : last;
    }
    if (Array.isArray(last)) return last.map((x, i) => (i > 3 && typeof last[0] === 'string' ? x : mean(all.map(a => a?.[i])))); // у датчика п’яте й шосте числа — його межі
    if (last && typeof last === 'object')
      return Object.fromEntries(Object.entries(last).map(([k, x]) => [k, LAST.has(k) ? x : mean(all.map(a => a?.[k]))]));
    return last;
  }
  const avg = f => mean(recent.map(f));
  // склад датчиків: коли він змінився, числа оновлюються одразу
  const parts = D => {
    const c = D.cpu || {},
      g = D.gpu || {};
    return (
      [c.load, c.temp, c.power, c.clock, g.load, g.temp, g.power, g.fan, g.clock, D.ram?.load, D.bat, D.net?.d].map(v => +ok(v)).join('') +
      [g.name, ...(D.disks || []).map(d => d.name), ...((cfg.detail && D.all) || []).map(a => a.name + a.s.length)].join('|')
    );
  };
  // число лишається, доки зміна непомітна: менша за ¾ останнього знака або за 1 %; раз на пів хвилини уточнюється
  const held = new Map();
  function hold(key, v, d = 0, part = 0.01, least = 0.75 * 10 ** -d) {
    const h = held.get(key);
    if (h && Date.now() - h.t < 30e3 && Math.abs(v - h.v) < Math.max(least, Math.abs(h.v) * part)) return h.v;
    held.set(key, { v, t: Date.now() });
    return v;
  }

  const warm = m => ok(m.temp),
    arc = m => (warm(m) ? heatT(m.temp) : ok(m.clock) ? clamp(m.clock / (m.max || m.clock * 1.2), 0, 1) : 0);
  // друге число у шкалі: температура, а якщо Windows її не віддає, то частота
  function second(k, m) {
    const t = warm(m),
      c = !t && ok(m.clock);
    digits(k + 'Temp', t ? fmt(hold(k + 'T', m.temp)) : c ? fmt(hold(k + 'C', ghz(m.clock), 2), 2) : '');
    put(k + 'Unit', t ? '°C' : c ? say('ghz') : '');
    digits(k + 'Peak', t ? (ok(m.peak) ? say('peak', { t: fmt(m.peak) }) : '') : c ? say('frequency') : '');
  }
  function live(D) {
    const now = parts(D),
      t = Date.now();
    if (now !== kit) {
      kit = now;
      recent.length = 0;
      if (!go.on || performance.now() - born < 15e3 || t - kitAt > 10e3) {
        shownAt = 0;
        kitAt = t;
      }
    }
    recent.push(D);
    while (recent.length > cfg.pace) recent.shift();
    for (const [d, m] of [
      [L, avg(D => D.cpu) || {}],
      [R, avg(D => D.gpu) || {}]
    ]) {
      d.vT = ok(m.load) ? clamp(m.load / 100, 0, 1) : 0;
      d.tT = arc(m);
      d.cool = !warm(m) && ok(m.clock);
    }
    const c = D.cpu || {},
      g = D.gpu || {};
    plot(D.net);
    pushRoad(c.lanes?.length ? c.lanes : [(c.load || 0) / 100], g.lanes?.length ? g.lanes : [(g.load || 0) / 100]);
    if (t - shownAt < cfg.pace * 1000 - 400) return;
    shownAt = t;
    show((state.S = mean(recent)));
    lamps();
  }
  function show(D) {
    const c = D.cpu || {},
      g = D.gpu || {};
    D.disks = D.disks || [];
    put('cpuName', short(c.name));
    digits('cpuLoad', ok(c.load) ? fmt(hold('cpuL', c.load)) : '–');
    put('gpuName', short(g.name));
    digits('gpuLoad', ok(g.load) ? fmt(hold('gpuL', g.load)) : '–');
    second('cpu', c);
    second('gpu', g);
    stats('cpuStats', [
      ok(c.temp) ? [say('frequency'), ghz(c.clock), 2, say('ghz')] : null,
      [say('power'), c.power, 0, say('watt')],
      [say('processes'), D.proc, 0, ''],
      [say('threads'), D.threads, 0, '']
    ]);
    stats('gpuStats', [
      ok(g.temp) ? [say('frequency'), ghz(g.clock), 2, say('ghz')] : null,
      ok(g.power) ? [say('power'), g.power, 0, say('watt')] : [say('power'), g.powerPct, 0, '%'],
      ok(g.fan) ? [say('fan'), g.fan, 0, say('rpm')] : [say('fan'), g.fanPct, 0, '%'],
      [say('video_memory'), g.used / GB, 1, say('gb')],
      [say('voltage'), g.volt, 2, say('volt')]
    ]);
    showHero(D);
    meters(D);
    network(D.net);
    if (D.all && cfg.detail) {
      paginate(D.all);
      fillPage(D.all);
      turnPage();
    }
  }
  /* Звичайний фон Windows: той самий нерухомий шар, порожні прилади, точно під розмір екрана.
   Картинка велика, тому йде програмі частинами по мегабайту. */
  function sendFon() {
    let b = '';
    try {
      b = base.toDataURL('image/png').split(',')[1] || '';
    } catch {
      /* програма почує, що картинки немає */
    }
    const S = 1 << 20,
      n = Math.ceil(b.length / S);
    for (let i = 0; i < n; i++) host.postMessage(`fon ${i} ${n} ${b.slice(i * S, (i + 1) * S)}`);
    if (!n) host.postMessage('fon 0 0 ');
  }
  let heard = 0;
  function onHost(m) {
    if (m.t === 'data') {
      heard = Date.now();
      state.linked = go.data = true;
      live(m);
      kick();
      ignite();
    } else if (m.t === 'cfg') {
      for (const k in APPLY) if (k in m) APPLY[k](m[k]);
      painted(() => host.postMessage('drawn'));
    } else if (m.t === 'show') present();
    else if (m.t === 'fon') sendFon();
    else if (m.t === 'pause') {
      paused = m.v;
      if (!paused) {
        last = 0;
        shownAt = 0;
        recent.length = 0;
        heard = Date.now();
        dirty = true;
        trail.t0 = 0;
        kick();
        soon();
        if (!state.wx || Date.now() - state.wx.at > 15 * 60e3) weather();
      }
    } // гра на весь екран: нічого не малюємо
  }
  setInterval(() => {
    if (!paused && Date.now() - heard > 6000 && (state.linked || !state.tried)) {
      state.tried = true;
      offline();
      lamps();
      kick();
    }
  }, 1000);
  function offline() {
    state.linked = false;
    state.S = {};
    L.vT = R.vT = L.tT = R.tT = 0;
    recent.length = 0;
    shownAt = 0;
    kit = '';
    held.clear();
    for (const s of ['cpuLoad', 'gpuLoad', 'netDown', 'netUp', 'sDown', 'sUp']) digits(s, '–');
    for (const s of ['cpuTemp', 'gpuTemp', 'cpuPeak', 'gpuPeak', 'netDownU', 'netUpU', 'sDownU', 'sUpU']) digits(s, '');
    for (const s of ['cpuUnit', 'gpuUnit', 'allPage']) put(s, '');
    for (const s of ['cpuStats', 'gpuStats', 'meters', 'sMeters', 'rows', 'netPlot']) {
      $(s).innerHTML = '';
      delete $(s).dataset.k;
    }
    put('allTitle', say('all_sensors'));
    book.key = '';
    book.pages = [];
    trail.hist = [];
    trail.count = 0;
    showHero(null);
  }

  /* ═══════════ годинник ═══════════ */
  const hhmm = d => d.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' }),
    clockText = () => hhmm(new Date());
  function tick() {
    digits('time', clockText());
    put('date', new Date().toLocaleDateString(TAGS[lang], { weekday: 'long', day: 'numeric', month: 'long' }));
    if (document.body.classList.contains('hero-time')) showHero(state.S);
    message();
    setTimeout(tick, 1000 - (Date.now() % 1000) + 5);
  }

  /* ═══════════ погода: Open-Meteo ═══════════ */
  const WMO = {
    0: ['w0', 'sun'],
    1: ['w1', 'sun'],
    2: ['w2', 'part'],
    3: ['w3', 'cloud'],
    45: ['w45', 'fog'],
    48: ['w48', 'fog'],
    51: ['w51', 'driz'],
    53: ['w53', 'driz'],
    55: ['w55', 'driz'],
    56: ['w56', 'sleet'],
    57: ['w56', 'sleet'],
    61: ['w61', 'rain'],
    63: ['w63', 'rain'],
    65: ['w65', 'rain'],
    66: ['w66', 'sleet'],
    67: ['w66', 'sleet'],
    71: ['w71', 'snow'],
    73: ['w73', 'snow'],
    75: ['w75', 'snow'],
    77: ['w77', 'snow'],
    80: ['w80', 'rain'],
    81: ['w81', 'rain'],
    82: ['w82', 'rain'],
    85: ['w85', 'snow'],
    86: ['w86', 'snow'],
    95: ['w95', 'storm'],
    96: ['w96', 'storm'],
    99: ['w96', 'storm']
  };
  const CLOUD = '<path class="c" d="M29 70a17 17 0 0 1-2-33.8A23 23 0 0 1 71 34a18.5 18.5 0 0 1 1 36z"/>',
    SMALL = '<path class="c" d="M35 74a14.5 14.5 0 0 1-1-29 20 20 0 0 1 38-1 15.5 15.5 0 0 1 1 30z"/>',
    HIGH = '<path class="c" d="M29 58a17 17 0 0 1-2-33.8A23 23 0 0 1 71 22a18.5 18.5 0 0 1 1 36z"/>';
  const flake = (x, y) => `<path class="w" d="M${x} ${y - 6}v12M${x - 5.2} ${y - 3}l10.400 6M${x - 5.2} ${y + 3}l10.400-6"/>`;
  function icon(code, day) {
    const n = (WMO[code] || WMO[3])[1],
      moon = (x, y, s) => `<path class="m" transform="translate(${x} ${y}) scale(${s})" d="M22 2A24 24 0 1 0 45 33 19 19 0 0 1 22 2z"/>`;
    const body = {
      sun: day
        ? '<circle class="s" cx="48" cy="48" r="17"/><path class="s" d="M48 14v9M48 73v9M14 48h9M73 48h9M24 24l6.4 6.4M65.6 65.6L72 72M24 72l6.4-6.4M65.6 30.4L72 24"/>'
        : moon(24, 22, 1.1),
      part:
        (day ? '<circle class="s" cx="36" cy="36" r="13"/><path class="s" d="M36 9v7M9 36h7M17 17l5 5M55 17l-5 5"/>' : moon(14, 10, 0.72)) +
        SMALL,
      cloud: CLOUD,
      fog: HIGH + '<path class="c" d="M22 70h40M72 70h4M30 81h44M20 81h1"/>',
      driz: HIGH + '<path class="r" d="M36 68l-2 6M50 68l-2 6M64 68l-2 6M43 80l-2 6M57 80l-2 6"/>',
      rain: HIGH + '<path class="r" d="M34 67l-6 17M49 67l-6 17M64 67l-6 17"/>',
      sleet: HIGH + '<path class="r" d="M34 67l-5 14M64 67l-5 14"/>' + flake(48, 78),
      snow: HIGH + flake(32, 72) + flake(49, 83) + flake(66, 72),
      storm: HIGH + '<path class="b" d="M51 60L39 76h10l-4 14 16-19H50z"/>'
    }[n];
    return `<svg class="wi" viewBox="0 0 96 96">${body}</svg>`;
  }
  const json = async u => {
    const r = await fetch(u, { signal: AbortSignal.timeout(12000) });
    if (!r.ok) throw new Error(r.status);
    return r.json();
  };
  async function geocode(q, near) {
    const [name, ...rest] = q.split(',').map(s => s.trim()),
      hint = rest.join(' ').toLowerCase();
    const r =
      (await json(`https://geocoding-api.open-meteo.com/v1/search?name=${encodeURIComponent(name)}&count=8&language=${lang}&format=json`))
        .results || [];
    const far = p => (p.latitude - near.lat) ** 2 + ((p.longitude - near.lon) * 0.64) ** 2;
    const p = near
      ? r.filter(p => far(p) < 0.5).sort((a, b) => far(a) - far(b))[0]
      : (hint && r.find(p => `${p.country} ${p.admin1} ${p.country_code}`.toLowerCase().includes(hint))) || r[0];
    return p && { lat: p.latitude, lon: p.longitude, name: p.name };
  }
  async function locate() {
    if (cfg.city) return geocode(cfg.city);
    for (const u of ['https://ipapi.co/json/', 'https://get.geojs.io/v1/ip/geo.json'])
      try {
        const j = await json(u),
          p = { lat: +j.latitude, lon: +j.longitude, name: j.city || '' };
        if (!ok(p.lat) || !ok(p.lon)) continue;
        if (p.name) p.name = (await geocode(p.name, p).catch(() => null))?.name || p.name;
        return p;
      } catch {
        /* наступне джерело */
      }
    return geocode((Intl.DateTimeFormat().resolvedOptions().timeZone || '').split('/').pop().replace(/_/g, ' '));
  }
  let wxTimer = 0,
    wxRun = 0;
  async function weather(force) {
    clearTimeout(wxTimer);
    const run = ++wxRun;
    let next = 15 * 60e3;
    try {
      const old = store.get('place');
      let pl = old && old.city === cfg.city && old.lang === lang && !force && Date.now() - old.at < 864e5 ? old : null;
      if (!pl) {
        pl = await locate();
        if (!pl) throw new Error('place');
        pl = { ...pl, city: cfg.city, lang, at: Date.now() };
        store.set('place', pl);
      }
      const data = await json(
        `https://api.open-meteo.com/v1/forecast?latitude=${pl.lat}&longitude=${pl.lon}&current=temperature_2m,relative_humidity_2m,apparent_temperature,is_day,weather_code,surface_pressure,wind_speed_10m,wind_direction_10m,wind_gusts_10m&hourly=temperature_2m,weather_code,precipitation_probability,is_day&daily=weather_code,temperature_2m_max,temperature_2m_min,sunrise,sunset&wind_speed_unit=ms&timezone=auto&forecast_days=5`
      );
      if (run !== wxRun) return;
      state.wx = { pl, data, at: Date.now() };
      store.set('wx', state.wx);
      showWeather();
    } catch (e) {
      if (run !== wxRun) return;
      next = 2 * 60e3;
      if (state.wx && Date.now() - state.wx.at > 36e5)
        put('wxSun', say('as_of', { time: hhmm(new Date(state.wx.at)) }));
      if (!state.wx || state.wx.pl.city !== cfg.city) {
        const lost = e.message === 'place' && cfg.city;
        put('wxPlace', say('weather'));
        put('wxTemp', '');
        put('wxDesc', say(lost ? 'no_city' : 'no_weather'));
        put('wxFeels', say(lost ? 'check_city' : 'retry_soon'));
        put('sTemp', '');
        put('sDesc', say(lost ? 'no_city' : 'no_weather'));
        put('sPlace', say(lost ? 'check_city' : 'retry_short'));
        for (const n of ['wxWind', 'wxAir', 'wxSun']) put(n, '');
        for (const n of ['wxIcon', 'wxHours', 'wxDays', 'sIcon']) $(n).innerHTML = '';
        rise('wx');
        rise('sWx');
      }
    }
    lamps();
    wxTimer = setTimeout(weather, next);
  }
  const deg = v => fmt(v) + '°';
  function showWeather() {
    const { pl, data } = state.wx,
      c = data.current,
      d = data.daily,
      h = data.hourly,
      hm = s => s.slice(11, 16);
    rise('wx');
    rise('sWx');
    put('sTemp', deg(c.temperature_2m));
    put('sDesc', say((WMO[c.weather_code] || ['–'])[0]));
    put('sPlace', pl.name || '');
    $('sIcon').innerHTML = icon(c.weather_code, c.is_day);
    put('wxPlace', pl.name || say('weather'));
    const rain = Math.max(
      ...(h.precipitation_probability || [0]).slice(
        h.time.findIndex(t => t >= c.time.slice(0, 13)),
        24 + new Date(c.time).getHours()
      )
    );
    slots.wxSun.innerHTML = [ok(rain) && rain >= 10 ? say('rainfall', { p: rain }) : '', say('sunrise', { time: hm(d.sunrise[0]) }), say('sunset', { time: hm(d.sunset[0]) })]
      .filter(Boolean)
      .map(t => `<span>${t}</span>`)
      .join('');
    put('wxTemp', deg(c.temperature_2m));
    put('wxDesc', say((WMO[c.weather_code] || ['–'])[0]));
    put('wxFeels', say('feels', { t: fmt(c.apparent_temperature) }));
    const dir = say('winds').split(' ')[Math.round(c.wind_direction_10m / 45) % 8];
    put('wxWind', say('wind', { dir, v: fmt(c.wind_speed_10m), g: fmt(c.wind_gusts_10m) }));
    put('wxAir', say('air', { h: fmt(c.relative_humidity_2m), p: lang === 'uk' || lang === 'ru' ? fmt(c.surface_pressure * 0.750062) : String(Math.round(c.surface_pressure)) }));
    $('wxIcon').innerHTML = icon(c.weather_code, c.is_day);
    // найближча доба: крива температури, підпис кожні три години
    const i0 = Math.max(
        0,
        h.time.findIndex(t => t >= c.time.slice(0, 13))
      ),
      T = h.temperature_2m.slice(i0, i0 + 25),
      lo = Math.min(...T),
      hi = Math.max(...T),
      X = i => 24 + (i * 1072) / 24,
      Y = t => 96 - ((t - lo) / Math.max(3, hi - lo)) * 48;
    let line = '',
      lab = '';
    T.forEach((t, i) => {
      const x = X(i),
        y = Y(t),
        at = j => Y(T[clamp(j, 0, T.length - 1)]),
        s3 = 1072 / 24 / 3;
      line += i
        ? `C${(X(i - 1) + s3).toFixed(1)} ${(at(i - 1) + (y - at(i - 2)) / 6).toFixed(1)} ${(x - s3).toFixed(1)} ${(y - (at(i + 1) - at(i - 1)) / 6).toFixed(1)} ${x.toFixed(1)} ${y.toFixed(1)}`
        : `M${x} ${y.toFixed(1)}`;
      if (i % 3 === 0) {
        const an = i ? (i === 24 ? 'end' : 'middle') : 'start',
          px = i ? (i === 24 ? 1120 : x) : 0;
        lab += `<circle cx="${x}" cy="${y}" r="5" fill="#e8f2ff"/><text x="${px}" y="${y - 18}" text-anchor="${an}" fill="#e8f2ff" font-size="30">${deg(t)}</text><text x="${px}" y="138" text-anchor="${an}" fill="#a3bde4" font-size="27">${i ? h.time[i0 + i].slice(11, 16) : say('now')}</text>`;
      }
    });
    $('wxHours').innerHTML =
      `<svg viewBox="0 0 1120 142"><defs><linearGradient id="wxg" x1="0" y1="44" x2="0" y2="112" gradientUnits="userSpaceOnUse"><stop stop-color="${css(SKY, 0.26)}"/><stop offset="1" stop-color="${css(SKY, 0)}"/></linearGradient></defs><path d="${line}L${X(T.length - 1)} 112L24 112Z" fill="url(#wxg)"/><path d="${line}" fill="none" stroke="${css(SKY)}" stroke-width="4" stroke-linecap="round"/>${lab}</svg>`;
    $('wxDays').innerHTML = [1, 2, 3, 4]
      .filter(i => d.time[i])
      .map(
        i =>
          `<div><span>${new Date(d.time[i] + 'T12:00').toLocaleDateString(TAGS[lang], { weekday: 'short' }).replace('.', '')}</span>${icon(d.weather_code[i], 1)}<b>${deg(d.temperature_2m_max[i])}</b><i>${deg(d.temperature_2m_min[i])}</i></div>`
      )
      .join('');
  }

  /* ═══════════ власний логотип ═══════════ */
  function setLogo() {
    const im = $('logo'),
      on = cfg.logoShow && !!cfg.logo;
    const off = () => {
      im.hidden = true;
      document.body.classList.remove('has-logo');
    };
    if (!on) return off();
    im.onload = () => {
      im.hidden = false;
      document.body.classList.add('has-logo');
    };
    im.onerror = off;
    const z = cfg.logoSize / 100;
    im.style.width = 460 * z + 'px';
    im.style.height = 150 * z + 'px';
    const src = cfg.logo;
    if (im.getAttribute('src') !== src) im.src = src;
    else if (im.complete && im.naturalWidth) im.onload();
  }

  /* ═══════════ налаштування ═══════════ */
  let cityTimer = 0;
  const APPLY = {
    lang(v) {
      if (!speak(v)) return;
      book.key = '';
      put('allTitle', say('all_sensors'));
      showHero(state.S);
      if (state.S) show(state.S);
      lamps();
      if (state.wx) showWeather();
      clearTimeout(cityTimer);
      cityTimer = setTimeout(weather, 900); // назва міста теж має бути цією мовою
    },
    logo(v) {
      cfg.logo = v || '';
      setLogo();
    },
    logoShow(v) {
      cfg.logoShow = !!v;
      setLogo();
    },
    logoSize(v) {
      cfg.logoSize = +v || 100;
      setLogo();
    },
    city(v) {
      v = String(v || '').trim();
      if (v === cfg.city && state.wx) return;
      cfg.city = v;
      clearTimeout(cityTimer);
      cityTimer = setTimeout(weather, 900);
    },
    hero(v) {
      cfg.hero = +v || 0;
      showHero(state.S);
    },
    accent(v) {
      v = String(v || '').toLowerCase();
      if (!/^#[0-9a-f]{6}/.test(v) || v === cfg.accent) return;
      cfg.accent = v;
      setAccent(v);
      layout();
      if (state.wx) showWeather();
    },
    smooth(v) {
      cfg.smooth = +v;
      kick();
    },
    pace(v) {
      cfg.pace = clamp(+v || 4, 1, 60);
      shownAt = 0;
    },
    detail(v) {
      v = !!v;
      if (v === cfg.detail) return;
      cfg.detail = v;
      view = v ? FULL : SLIM;
      document.body.classList.toggle('slim', !v);
      layout();
    },
    scale(v) {
      v = +v || 100;
      if (v !== cfg.scale) {
        cfg.scale = v;
        layout();
      }
    },
    icons(v) {
      v = +v || 0;
      if (v !== cfg.icons) {
        cfg.icons = v;
        layout();
      }
    }
  };
  const host = window.chrome?.webview;
  host?.addEventListener('message', e => onHost(e.data));

  /* ═══════════ старт ═══════════ */
  setAccent(cfg.accent);
  Promise.all(['300 40px Exo2', '500 40px Exo2'].map(f => document.fonts.load(f, '0Яăא')))
    .catch(() => {})
    .then(() => {
      initRoad();
      layout();
      tick();
      showHero(null);
      lamps();
      heard = Date.now();
      if (host) painted(() => host.postMessage('ready'));
      else present();
      const w = store.get('wx');
      if (w && Date.now() - w.at < 3 * 36e5) {
        state.wx = w;
        try {
          showWeather();
        } catch {
          state.wx = null;
        }
      }
      cityTimer = setTimeout(weather, 600);
      let rs = 0;
      addEventListener('resize', () => {
        clearTimeout(rs);
        rs = setTimeout(layout, 150);
      });
      addEventListener('online', () => {
        lamps();
        weather();
      });
      addEventListener('offline', lamps);
      calm.addEventListener?.('change', kick);
    });
})();
