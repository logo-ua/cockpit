import type { Visit } from './dash/maker'
import { counter, speak, speaker } from './dash/speech.svelte'
import { words, type Key } from './words'

export const t = speaker<Key>(words)
export const many = counter<Key>(words)

/** What can be set, as in Settings of src/host.cs. */
export interface Options {
  logo: string
  logoSize: number
  city: string
  hero: number
  pace: number
  accent: string
  smooth: number
  scale: number
  icons: number
  monitor: number
  detail: boolean
  wall: boolean
}
export interface State extends Options {
  lang: string
  autostart: boolean
  version: string
  monitors: { w: number; h: number; main: boolean }[]
}

type Wish =
  | { do: 'ready' | 'pick' | 'drop' | 'licenses' | 'close' | 'minimize' | 'quit' | 'drag' }
  | { do: 'set'; key: keyof Options; value: string | number | boolean }
  | { do: 'autostart'; value: boolean }
  | { do: 'language'; value: string }
  | { do: 'visit'; value: Visit }
type Word = ({ t: 'state' } & State) | { t: 'about' } | { t: 'focus'; on: boolean } | { t: 'error'; text: string }

interface Host {
  postMessage: (m: unknown) => void
  addEventListener: (type: 'message', f: (e: { data: Word }) => void) => void
}
const host = (window as { chrome?: { webview?: Host } }).chrome?.webview

export const page = $state<{ now: State | null; about: boolean; focused: boolean; error: string }>({ now: null, about: false, focused: true, error: '' })

const query = new URLSearchParams(location.search)
const demo: State = {
  ...{ logo: 'gamer-centre.svg', logoSize: 100, city: 'Kyiv', hero: 0, pace: 4, accent: '#1c4eff', smooth: 1, scale: 100, icons: 0, monitor: 0, detail: false, wall: true },
  ...{ lang: query.get('lang') ?? 'en', autostart: true, version: '2.1.1', monitors: [{ w: 3840, h: 2160, main: true }, { w: 1920, h: 1080, main: false }] },
}

function hear(m: Word) {
  if (m.t === 'state') {
    speak(m.lang)
    page.now = m
  } else if (m.t === 'about') page.about = true
  else if (m.t === 'focus') page.focused = m.on
  else page.error = m.text
}

export function wish(w: Wish) {
  if (host) host.postMessage(w)
  else if (__DEMO__ && w.do === 'language') hear({ t: 'state', ...page.now!, lang: w.value })
}
/** The page shows the new value at once, the panel follows. */
export function set<K extends keyof Options>(key: K, value: Options[K]) {
  if (page.now) (page.now as Options)[key] = value
  wish({ do: 'set', key, value })
}

host?.addEventListener('message', (e) => hear(e.data))
if (host) wish({ do: 'ready' })
else {
  hear({ t: 'state', ...demo })
  page.about = query.has('about')
}
