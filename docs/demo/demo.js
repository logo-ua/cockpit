/* Made-up sensors and weather for the page on the web: the real ones come from the program. Nothing is asked from other sites. */
(() => {
  const q = new URLSearchParams(location.search)
  const lang = q.get('lang') || 'en'
  const GB = 1024 ** 3
  const hear = []
  const send = m => hear.forEach(f => f({ data: m }))
  const wave = (t, a, b, ...p) => {
    const s = p.reduce((x, [k, w, o]) => x + k * Math.sin(t / w + o), 0) / p.reduce((x, [k]) => x + k, 0)
    return a + (b - a) * (0.5 + 0.5 * s)
  }
  let peak = 0, gpeak = 0, rests = false
  /** For the page around: settings of the panel, and whether it may rest. */
  window.cockpit = (cfg, rest) => {
    if (cfg) send({ t: 'cfg', ...cfg })
    if (rest !== undefined && rest !== rests) send({ t: 'pause', v: (rests = rest) })
  }
  /* every sensor, under the names of src/words.cs */
  const word = (en, uk, ru) => ({ uk, ru })[lang] ?? en
  const range = {}
  const row = (id, name, v, unit) => {
    const r = (range[id] = range[id] || [v, v])
    r[0] = Math.min(r[0], v); r[1] = Math.max(r[1], v)
    return [id, name, v, unit, r[0], r[1]]
  }
  function every(t, d) {
    const { cpu, gpu, ram, net } = d
    const disk = (k, name, used, free, size, temp, act, rd, wr) => ({ name, s: [row(k + 0, word('Used', 'Зайнято', 'Занято'), used, '%'), row(k + 1, word('Free', 'Вільно', 'Свободно'), free * GB, 'B'), row(k + 2, word('Size', 'Обсяг', 'Объём'), size * GB, 'B'), row(k + 3, word('Temperature', 'Температура', 'Температура'), temp, 'C'), row(k + 4, word('Activity', 'Активність', 'Активность'), act, '%'), row(k + 5, word('Reading', 'Читання', 'Чтение'), rd, 'B/s'), row(k + 6, word('Writing', 'Запис', 'Запись'), wr, 'B/s')] })
    return [
      { name: cpu.name, s: [row('c0', word('All cores together', 'Усі ядра разом', 'Все ядра вместе'), cpu.load, '%'), row('c1', word('Frequency', 'Частота', 'Частота'), cpu.clock, 'MHz'), row('c2', word('Relative to base frequency', 'Від базової частоти', 'От базовой частоты'), cpu.clock / 43, '%'), row('c3', word('Whole processor', 'Увесь процесор', 'Весь процессор'), cpu.power, 'W'), row('c4', word('Thermal zone TZ01', 'Термозона TZ01', 'Термозона TZ01'), cpu.temp, 'C'), ...cpu.lanes.map((v, i) => row('t' + i, word('Thread ', 'Потік ', 'Поток ') + (i + 1), v * 100, '%'))] },
      { name: gpu.name, s: [row('g0', word('Load', 'Навантаження', 'Нагрузка'), gpu.load, '%'), row('g1', word('Temperature', 'Температура', 'Температура'), gpu.temp, 'C'), row('g2', word('Power', 'Потужність', 'Мощность'), gpu.power, 'W'), row('g3', word('Power, share of the limit', 'Потужність від ліміту', 'Мощность от лимита'), gpu.power / 3.6, '%'), row('g4', word('Core frequency', 'Частота ядра', 'Частота ядра'), gpu.clock, 'MHz'), row('g5', word('Memory frequency', 'Частота пам’яті', 'Частота памяти'), 1875, 'MHz'), row('g6', word('Core voltage', 'Напруга ядра', 'Напряжение ядра'), gpu.volt, 'V'), row('g7', word('Fan', 'Вентилятор', 'Вентилятор'), gpu.fan, 'RPM'), row('g8', word('Video memory used', 'Відеопам’ять зайнято', 'Видеопамять занято'), gpu.used, 'B'), row('g9', word('Video memory, size', 'Відеопам’ять, обсяг', 'Видеопамять, объём'), gpu.total, 'B')] },
      { name: word('Memory', 'Оперативна пам’ять', 'Оперативная память'), s: [row('r0', word('Used', 'Зайнято', 'Занято'), ram.used, 'B'), row('r1', word('Free', 'Вільно', 'Свободно'), ram.total - ram.used, 'B'), row('r2', word('Filled', 'Заповнення', 'Заполнение'), ram.load, '%'), row('r3', word('Committed', 'Виділено програмам', 'Выделено программам'), ram.used * 1.31, 'B')] },
      disk('d', 'C: Samsung SSD 990 PRO', 61.3, 720, 1861, 44, wave(t, 0, 7, [1, 4, 1]), wave(t, 0, 9e6, [1, 3, 0]), wave(t, 2e4, 4e6, [1, 5, 2])),
      disk('e', 'D: WD Black SN850X', 38.7, 1141, 1862, 41, wave(t, 0, 2, [1, 6, 1]), wave(t, 0, 2e6, [1, 4, 2]), wave(t, 0, 1e6, [1, 3, 1])),
      { name: word('Network, Ethernet', 'Мережа, Ethernet', 'Сеть, Ethernet'), s: [row('n0', word('Download', 'Завантаження', 'Загрузка'), net.d, 'B/s'), row('n1', word('Upload', 'Вивантаження', 'Отдача'), net.u, 'B/s'), row('n2', word('Connection speed', 'Швидкість з’єднання', 'Скорость соединения'), 1000, 'Mb')] },
      { name: word('System', 'Система', 'Система'), s: [row('s0', word('Uptime', 'Працює без перерви', 'Работает без перерыва'), 9240 + t, 's'), row('s1', word('Processes', 'Процеси', 'Процессы'), 214, 'n'), row('s2', word('Threads', 'Потоки', 'Потоки'), 3480, 'n')] },
    ]
  }
  function data(t) {
    const c = wave(t, 18, 62, [1, 7, 0], [0.6, 2.7, 1], [0.35, 1.1, 2]), g = wave(t, 34, 88, [1, 9, 2], [0.5, 3.1, 0], [0.3, 1.3, 1])
    const ct = 47 + c * 0.38, gt = 44 + g * 0.27
    peak = Math.max(peak, ct); gpeak = Math.max(gpeak, gt)
    const lanes = (n, v, s) => Array.from({ length: n }, (_, i) => Math.min(1, Math.max(0.02, (v / 100) * (0.55 + 0.6 * (0.5 + 0.5 * Math.sin(t / (1.6 + (i % 5) * 0.7) + i * s)) + (i % 7 === 0 ? 0.22 : 0)))))
    const d = {
      t: 'data',
      cpu: { name: 'AMD Ryzen 9 9950X', load: c, clock: 4350 + c * 17, power: 48 + c * 1.6, temp: ct, peak, lanes: lanes(16, c, 1.7) },
      gpu: { name: 'NVIDIA GeForce RTX 5080', load: g, clock: 1450 + g * 13, power: 62 + g * 2.5, temp: gt, peak: gpeak, fan: 820 + g * 9, used: (5.4 + g * 0.03) * GB, total: 16 * GB, volt: 0.86 + g * 0.002, lanes: lanes(6, g, 2.3) },
      ram: { used: (18.6 + c * 0.03) * GB, total: 64 * GB, load: ((18.6 + c * 0.03) / 64) * 100 },
      disks: [{ name: 'C: Samsung SSD 990 PRO', used: 61.3, temp: 44, act: 3.1 }, { name: 'D: WD Black SN850X', used: 38.7, temp: 41, act: 0.4 }],
      net: { d: wave(t, 0.4, 38, [1, 6, 1], [0.7, 2, 0]) * 1048576, u: wave(t, 0.05, 3.2, [1, 5, 3], [0.5, 1.7, 0]) * 1048576 },
      proc: 214, threads: 3480,
    }
    d.all = every(t, d)
    return d
  }
  window.chrome = window.chrome || {}
  window.chrome.webview = {
    addEventListener: (_, f) => hear.push(f),
    postMessage: m => {
      if (m === 'ready') send({ t: 'cfg', lang, city: 'Kyiv', hero: 0, accent: '#1c4eff', smooth: +(q.get('smooth') ?? 1), pace: 2, detail: q.has('detail'), scale: 100, icons: 0, logo: '', logoShow: false })
      if (m === 'drawn' && !window.panelRuns) {
        window.panelRuns = true
        send({ t: 'show' })
        let t = +(q.get('t') ?? 11)
        const step = () => rests || send(data(t++))
        step(); setInterval(step, 1000)
      }
    },
  }
  /* the weather of one winter day */
  const names = { en: 'Kyiv', uk: 'Київ', ru: 'Киев', ro: 'Kyiv', he: 'קייב' }
  const pad = n => String(n).padStart(2, '0')
  const day = new Date(), iso = d => `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}`
  const days = Array.from({ length: 5 }, (_, i) => iso(new Date(day.getFullYear(), day.getMonth(), day.getDate() + i)))
  const hours = days.flatMap(d => Array.from({ length: 24 }, (_, h) => `${d}T${pad(h)}:00`))
  const reply = o => Promise.resolve(new Response(JSON.stringify(o), { headers: { 'content-type': 'application/json' } }))
  window.fetch = u => {
    u = String(u)
    if (u.includes('geocoding')) return reply({ results: [{ latitude: 50.45, longitude: 30.52, name: names[lang] || 'Kyiv' }] })
    if (u.includes('api.open-meteo.com')) return reply({
      current: { time: `${days[0]}T${pad(day.getHours())}:00`, temperature_2m: -2, relative_humidity_2m: 78, apparent_temperature: -6, is_day: day.getHours() > 7 && day.getHours() < 16 ? 1 : 0, weather_code: 2, surface_pressure: 1012, wind_speed_10m: 3.4, wind_direction_10m: 290, wind_gusts_10m: 7 },
      hourly: { time: hours, temperature_2m: hours.map((_, i) => -3 + 3 * Math.sin((i - 8) / 3.8)), weather_code: hours.map((_, i) => [2, 1, 3, 71][(i / 6 | 0) % 4]), precipitation_probability: hours.map(() => 5), is_day: hours.map((_, i) => (i % 24 > 7 && i % 24 < 16 ? 1 : 0)) },
      daily: { time: days, weather_code: [2, 3, 71, 73, 1], temperature_2m_max: [0, 1, -1, -3, -2], temperature_2m_min: [-5, -4, -6, -8, -9], sunrise: days.map(d => `${d}T07:56`), sunset: days.map(d => `${d}T16:02`) },
    })
    return Promise.reject(new Error('offline'))
  }
})()
