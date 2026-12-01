import { useEffect, useMemo, useRef, useState, type ReactNode } from 'react'

const ART =
  'https://images.unsplash.com/photo-1766867379879-038006664df8?crop=entropy&cs=tinysrgb&fit=crop&w=400&h=400&q=80'
const ACCENT = '#f6a6c8'
const DURATION = 160

// Original placeholder lyrics with timestamps (seconds)
const LYRICS = [
  { t: 88, text: 'Static on the line between us' },
  { t: 95, text: 'Every word arrives before you speak it' },
  { t: 103, text: 'I can hear the colour of your silence' },
  { t: 111, text: 'Soft as neon bleeding through the window' },
  { t: 119, text: 'Miles away, but you are in the room' },
  { t: 127, text: 'Say nothing, I already know' },
  { t: 135, text: 'Telepathy, a quiet kind of music' },
  { t: 144, text: 'Playing only on our frequency' },
  { t: 152, text: '...' },
]

type Tab = 'music' | 'camera' | 'files' | 'timer'

const fmt = (s: number) => `${Math.floor(s / 60)}:${String(Math.floor(s % 60)).padStart(2, '0')}`

export default function App() {
  const [expanded, setExpanded] = useState(true)
  const [tab, setTab] = useState<Tab>('music')
  const [playing, setPlaying] = useState(true)
  const [time, setTime] = useState(103)
  const [liked, setLiked] = useState(false)
  const [water, setWater] = useState(3)

  useEffect(() => {
    if (!playing) return
    const id = setInterval(() => setTime((t) => (t + 0.25 >= DURATION ? 0 : t + 0.25)), 250)
    return () => clearInterval(id)
  }, [playing])

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if (e.key === 'Escape') setExpanded(false)
      if (e.key === ' ' && expanded) {
        e.preventDefault()
        setPlaying((p) => !p)
      }
    }
    window.addEventListener('keydown', onKey)
    return () => window.removeEventListener('keydown', onKey)
  }, [expanded])

  return (
    <div
      className="relative min-h-screen overflow-hidden"
      onClick={() => setExpanded(false)}
    >
      <Wallpaper />

      <div className="relative flex justify-center pt-2.5">
        <div
          onClick={(e) => {
            e.stopPropagation()
            if (!expanded) setExpanded(true)
          }}
          className="relative"
        >
          {/* Ambient glow sampled from the artwork */}
          <div
            className="pointer-events-none absolute -inset-10 rounded-[60px] blur-3xl transition-opacity duration-700"
            style={{
              background: `radial-gradient(60% 70% at 25% 55%, ${ACCENT}55, transparent 70%), radial-gradient(50% 60% at 80% 40%, #8b7cf630, transparent 70%)`,
              opacity: expanded && playing ? 1 : expanded ? 0.4 : 0,
              animation: playing ? 'breathe 6s ease-in-out infinite' : undefined,
            }}
          />
          <div
            className="relative overflow-hidden border border-white/20"
            style={{
              width: expanded ? 700 : 300,
              height: expanded ? 318 : 38,
              borderRadius: expanded ? 36 : 19,
              background:
                'linear-gradient(160deg, rgba(255,255,255,0.16) 0%, rgba(255,255,255,0.05) 45%, rgba(20,16,32,0.25) 100%)',
              backdropFilter: 'blur(40px) saturate(180%)',
              WebkitBackdropFilter: 'blur(40px) saturate(180%)',
              boxShadow:
                'inset 0 1px 0 rgba(255,255,255,0.35), inset 0 -1px 0 rgba(255,255,255,0.06), inset 0 0 40px rgba(255,255,255,0.04), 0 30px 70px -20px rgba(10,0,30,0.55)',
              transition:
                'width 600ms cubic-bezier(.32,1.25,.4,1), height 600ms cubic-bezier(.32,1.15,.4,1), border-radius 500ms ease',
              cursor: expanded ? 'default' : 'pointer',
            }}
          >
            {/* specular highlight */}
            <div
              className="pointer-events-none absolute -top-1/2 left-[-10%] h-full w-[70%] rotate-[-8deg] rounded-full opacity-60"
              style={{ background: 'radial-gradient(closest-side, rgba(255,255,255,0.18), transparent)' }}
            />
            <Compact visible={!expanded} playing={playing} />
            <div
              className="absolute inset-0 transition-all duration-500"
              style={{
                opacity: expanded ? 1 : 0,
                filter: expanded ? 'blur(0)' : 'blur(8px)',
                transform: expanded ? 'scale(1)' : 'scale(0.96)',
                transitionDelay: expanded ? '150ms' : '0ms',
                pointerEvents: expanded ? 'auto' : 'none',
              }}
            >
              <StatusBar water={water} onWater={() => setWater((w) => (w >= 8 ? 0 : w + 1))} />
              <div className="h-[218px] px-6">
                {tab === 'music' && (
                  <Music
                    playing={playing}
                    setPlaying={setPlaying}
                    time={time}
                    setTime={setTime}
                    liked={liked}
                    setLiked={setLiked}
                  />
                )}
                {tab === 'timer' && <TimerPanel />}
                {tab === 'files' && <FilesPanel />}
                {tab === 'camera' && <CameraPanel />}
              </div>
              <Dock tab={tab} setTab={setTab} onCollapse={() => setExpanded(false)} />
            </div>
          </div>
        </div>
      </div>

      <div className="pointer-events-none absolute inset-x-0 bottom-8 flex flex-col items-center gap-2 text-center">
        <p className="font-serif text-3xl italic text-white/90">Aster · Glass</p>
        <p className="font-mono text-[11px] uppercase tracking-[0.2em] text-white/55">
          Click island to expand · Esc to collapse · Space to play/pause
        </p>
      </div>
    </div>
  )
}

/* ---------------------------------- Shell --------------------------------- */

function Wallpaper() {
  const blobs = [
    { c: '#ff5fa2', x: '28%', y: '-6%', s: 460, d: '0s' },
    { c: '#7b5cff', x: '62%', y: '4%', s: 520, d: '-6s' },
    { c: '#2fc8ff', x: '80%', y: '48%', s: 420, d: '-12s' },
    { c: '#ffb04a', x: '10%', y: '52%', s: 380, d: '-3s' },
    { c: '#ff7ad9', x: '45%', y: '70%', s: 480, d: '-9s' },
  ]
  return (
    <div className="absolute inset-0 bg-[#140c2a]">
      {blobs.map((b, i) => (
        <div
          key={i}
          className="absolute rounded-full opacity-80 blur-[90px]"
          style={{
            left: b.x,
            top: b.y,
            width: b.s,
            height: b.s,
            background: b.c,
            transform: 'translate(-50%, -50%)',
            animation: `float 18s ease-in-out ${b.d} infinite`,
          }}
        />
      ))}
      <div
        className="absolute inset-0 opacity-[0.06]"
        style={{
          backgroundImage:
            'linear-gradient(#fff 1px, transparent 1px), linear-gradient(90deg, #fff 1px, transparent 1px)',
          backgroundSize: '48px 48px',
        }}
      />
    </div>
  )
}

function Compact({ visible, playing }: { visible: boolean; playing: boolean }) {
  return (
    <div
      className="absolute inset-0 flex items-center justify-between px-3 transition-opacity duration-300"
      style={{ opacity: visible ? 1 : 0, transitionDelay: visible ? '250ms' : '0ms' }}
    >
      <div className="flex items-center gap-2">
        <img src={ART} alt="" className="h-[22px] w-[22px] rounded-[7px] object-cover" />
        <span className="text-[12px] font-medium text-white/85">telepatía</span>
      </div>
      <Equalizer playing={playing} />
    </div>
  )
}

function Equalizer({ playing }: { playing: boolean }) {
  return (
    <div className="flex h-3.5 items-center gap-[3px]">
      {[0.9, 0.6, 1.1, 0.75, 0.95].map((d, i) => (
        <span
          key={i}
          className="h-full w-[3px] origin-center rounded-full"
          style={{
            background: ACCENT,
            animation: playing ? `eq ${d}s ease-in-out ${i * 0.12}s infinite` : undefined,
            transform: playing ? undefined : 'scaleY(0.3)',
          }}
        />
      ))}
    </div>
  )
}

function StatusBar({ water, onWater }: { water: number; onWater: () => void }) {
  return (
    <div className="flex h-12 items-center justify-between px-6 font-mono text-[11px] text-white/70">
      <span className="tracking-wide">SAT 31 OCT · 21:47</span>
      {/* camera housing */}
      <span className="absolute left-1/2 top-3 h-1.5 w-1.5 -translate-x-1/2 rounded-full bg-black/60 ring-1 ring-white/20" />
      <div className="flex items-center gap-3.5">
        <button
          onClick={onWater}
          title="Log a glass of water"
          className="flex items-center gap-1.5 rounded-full px-1.5 py-0.5 transition hover:bg-white/10"
        >
          <div className="flex gap-[2px]">
            {Array.from({ length: 8 }).map((_, i) => (
              <span
                key={i}
                className="h-2.5 w-[3px] rounded-full transition-colors"
                style={{ background: i < water ? '#7cc4ff' : 'rgba(255,255,255,0.12)' }}
              />
            ))}
          </div>
          <span className="text-[#7cc4ff]">{water}/8</span>
        </button>
        <Icon.Wifi />
        <div className="flex items-center gap-1.5">
          <span className="relative h-[11px] w-[22px] rounded-[3.5px] ring-1 ring-white/30">
            <span className="absolute inset-[1.5px] right-[2px] rounded-[2px] bg-[#5ce08a]" />
          </span>
          <span className="text-white/60">99%</span>
        </div>
      </div>
    </div>
  )
}

const TABS: { id: Tab; label: string; icon: () => ReactNode }[] = [
  { id: 'music', label: 'Music', icon: () => <Icon.Music /> },
  { id: 'camera', label: 'Mirror', icon: () => <Icon.Camera /> },
  { id: 'files', label: 'Shelf', icon: () => <Icon.Folder /> },
  { id: 'timer', label: 'Focus', icon: () => <Icon.Timer /> },
]

function Dock({
  tab,
  setTab,
  onCollapse,
}: {
  tab: Tab
  setTab: (t: Tab) => void
  onCollapse: () => void
}) {
  const idx = TABS.findIndex((t) => t.id === tab)
  return (
    <div className="absolute inset-x-0 bottom-0 flex h-[52px] items-center justify-between px-5">
      <button
        onClick={onCollapse}
        className="grid h-7 w-7 place-items-center rounded-full text-white/65 transition hover:bg-white/10 hover:text-white"
        title="Collapse"
      >
        <Icon.Chevron />
      </button>
      <div className="relative flex rounded-full bg-white/[0.08] p-1 ring-1 ring-white/[0.15] shadow-[inset_0_1px_0_rgba(255,255,255,0.2)]">
        <span
          className="absolute top-1 bottom-1 rounded-full bg-white/25 shadow-[inset_0_1px_0_rgba(255,255,255,0.4),0_4px_12px_-4px_rgba(0,0,0,0.3)] transition-transform duration-300 ease-out"
          style={{ width: 84, transform: `translateX(${idx * 84}px)` }}
        />
        {TABS.map((t) => (
          <button
            key={t.id}
            onClick={() => setTab(t.id)}
            className={`relative flex h-7 w-[84px] items-center justify-center gap-1.5 text-[11.5px] transition-colors ${
              tab === t.id ? 'text-white' : 'text-white/65 hover:text-white/70'
            }`}
          >
            {t.icon()}
            {t.label}
          </button>
        ))}
      </div>
      <button
        className="grid h-7 w-7 place-items-center rounded-full text-white/65 transition hover:bg-white/10 hover:text-white"
        title="Settings"
      >
        <Icon.Settings />
      </button>
    </div>
  )
}

/* ---------------------------------- Music --------------------------------- */

function Music({
  playing,
  setPlaying,
  time,
  setTime,
  liked,
  setLiked,
}: {
  playing: boolean
  setPlaying: (f: (p: boolean) => boolean) => void
  time: number
  setTime: (t: number) => void
  liked: boolean
  setLiked: (f: (l: boolean) => boolean) => void
}) {
  return (
    <div className="grid h-full grid-cols-[1fr_272px] gap-5">
      <div className="flex flex-col justify-between py-1">
        <div className="flex items-center gap-4">
          <div className="relative shrink-0">
            {/* vinyl peeking out from behind the sleeve */}
            <div
              className="absolute top-1.5 left-6 h-[92px] w-[92px] rounded-full transition-transform duration-700"
              style={{
                transform: playing ? 'translateX(26px)' : 'translateX(0)',
                background:
                  'repeating-radial-gradient(circle, #111 0 2px, #1b1b1f 2px 3px), #111',
                animation: 'spin-slow 4s linear infinite',
                animationPlayState: playing ? 'running' : 'paused',
              }}
            >
              <span
                className="absolute inset-[34px] rounded-full"
                style={{ background: ACCENT }}
              />
            </div>
            <img
              src={ART}
              alt="Album artwork: figure with angel wings in pink light"
              className="relative h-[104px] w-[104px] rounded-[18px] object-cover shadow-[0_10px_30px_-8px_rgba(246,166,200,0.5)]"
            />
          </div>
          <div className="min-w-0 pl-7">
            <div className="mb-1 flex items-center gap-1.5 font-mono text-[10px] uppercase tracking-[0.18em] text-[#5ce08a]/80">
              <span className="h-1.5 w-1.5 rounded-full bg-[#5ce08a]" /> Spotify
            </div>
            <h2 className="truncate font-serif text-[38px] leading-none italic">telepatía</h2>
            <p className="mt-1.5 text-[13px] text-white/75">Kali Uchis · Sin Miedo</p>
          </div>
        </div>

        <Waveform time={time} setTime={setTime} playing={playing} />

        <div className="flex items-center justify-between">
          <IconBtn title="Shuffle">
            <Icon.Shuffle />
          </IconBtn>
          <div className="flex items-center gap-2">
            <IconBtn title="Previous" onClick={() => setTime(0)}>
              <Icon.Prev />
            </IconBtn>
            <button
              onClick={() => setPlaying((p) => !p)}
              className="grid h-11 w-11 place-items-center rounded-full text-black transition active:scale-90"
              style={{ background: ACCENT, boxShadow: `0 0 24px -4px ${ACCENT}` }}
              title={playing ? 'Pause' : 'Play'}
            >
              {playing ? <Icon.Pause /> : <Icon.Play />}
            </button>
            <IconBtn title="Next" onClick={() => setTime(0)}>
              <Icon.Next />
            </IconBtn>
          </div>
          <IconBtn title="Like" onClick={() => setLiked((l) => !l)}>
            <Icon.Heart filled={liked} />
          </IconBtn>
        </div>
      </div>

      <Lyrics time={time} setTime={setTime} />
    </div>
  )
}

function Waveform({
  time,
  setTime,
  playing,
}: {
  time: number
  setTime: (t: number) => void
  playing: boolean
}) {
  const bars = useMemo(
    () =>
      Array.from({ length: 64 }, (_, i) => {
        const v = Math.abs(Math.sin(i * 1.7) * 0.6 + Math.sin(i * 0.37) * 0.4)
        return 0.2 + v * 0.8
      }),
    [],
  )
  const pct = time / DURATION
  return (
    <div>
      <div
        className="group flex h-7 cursor-pointer items-center gap-[2px]"
        onClick={(e) => {
          const r = e.currentTarget.getBoundingClientRect()
          setTime(((e.clientX - r.left) / r.width) * DURATION)
        }}
      >
        {bars.map((h, i) => {
          const active = i / bars.length < pct
          const head = Math.abs(i / bars.length - pct) < 1 / bars.length
          return (
            <span
              key={i}
              className="flex-1 rounded-full transition-all duration-300"
              style={{
                height: `${h * 100 * (head && playing ? 1.15 : 1)}%`,
                background: active ? ACCENT : 'rgba(255,255,255,0.3)',
                opacity: active ? 0.55 + (i / bars.length / Math.max(pct, 0.01)) * 0.45 : 1,
              }}
            />
          )
        })}
      </div>
      <div className="mt-1.5 flex justify-between font-mono text-[10.5px] text-white/65">
        <span>{fmt(time)}</span>
        <span>-{fmt(DURATION - time)}</span>
      </div>
    </div>
  )
}

function Lyrics({ time, setTime }: { time: number; setTime: (t: number) => void }) {
  let active = LYRICS.findIndex((l, i) => time >= l.t && time < (LYRICS[i + 1]?.t ?? DURATION))
  const before = active === -1
  if (before) active = 0
  const start = LYRICS[active].t
  const end = LYRICS[active + 1]?.t ?? DURATION
  const lineProgress = before ? 0 : Math.min(1, (time - start) / (end - start - 1))
  const LINE = 52

  return (
    <div className="relative flex flex-col overflow-hidden rounded-[22px] bg-white/[0.08] ring-1 ring-white/[0.18] shadow-[inset_0_1px_0_rgba(255,255,255,0.25)] backdrop-blur-xl">
      <div className="flex items-center justify-between px-4 pt-3 font-mono text-[10px] uppercase tracking-[0.18em] text-white/65">
        <span className="flex items-center gap-1.5">
          Lyrics <span className="h-1 w-1 rounded-full" style={{ background: ACCENT }} /> Synced
        </span>
        <span>{String(active + 1).padStart(2, '0')}/{String(LYRICS.length).padStart(2, '0')}</span>
      </div>
      <div
        className="relative flex-1"
        style={{
          maskImage: 'linear-gradient(transparent, #000 30%, #000 70%, transparent)',
        }}
      >
        <div
          className="absolute inset-x-0 transition-transform duration-700 ease-[cubic-bezier(.2,.8,.2,1)]"
          style={{ transform: `translateY(${70 - active * LINE}px)` }}
        >
          {LYRICS.map((l, i) => {
            const isActive = i === active
            return (
              <button
                key={i}
                onClick={() => setTime(l.t)}
                className="block w-full px-4 text-left transition-all duration-500"
                style={{
                  height: LINE,
                  fontSize: isActive ? 16 : 14,
                  fontWeight: isActive ? 600 : 400,
                  lineHeight: 1.3,
                  color: isActive ? 'transparent' : i < active ? 'rgba(255,255,255,0.45)' : 'rgba(255,255,255,0.62)',
                  filter: isActive ? 'none' : `blur(${Math.min(Math.abs(i - active) - 1, 2) * 0.6}px)`,
                  backgroundImage: isActive
                    ? `linear-gradient(90deg, #fff ${lineProgress * 100}%, rgba(255,255,255,0.5) ${lineProgress * 100}%)`
                    : undefined,
                  WebkitBackgroundClip: isActive ? 'text' : undefined,
                  backgroundClip: isActive ? 'text' : undefined,
                }}
              >
                {l.text}
              </button>
            )
          })}
        </div>
      </div>
    </div>
  )
}

/* --------------------------------- Others --------------------------------- */

function TimerPanel() {
  const TOTAL = 25 * 60
  const [left, setLeft] = useState(TOTAL)
  const [run, setRun] = useState(false)
  useEffect(() => {
    if (!run) return
    const id = setInterval(() => setLeft((l) => Math.max(0, l - 1)), 1000)
    return () => clearInterval(id)
  }, [run])
  const r = 70
  const c = 2 * Math.PI * r
  return (
    <div className="flex h-full items-center justify-center gap-12">
      <div className="relative h-[170px] w-[170px]">
        <svg viewBox="0 0 170 170" className="-rotate-90">
          <circle cx="85" cy="85" r={r} fill="none" stroke="rgba(255,255,255,0.08)" strokeWidth="6" />
          <circle
            cx="85"
            cy="85"
            r={r}
            fill="none"
            stroke="#ffb86b"
            strokeWidth="6"
            strokeLinecap="round"
            strokeDasharray={c}
            strokeDashoffset={c * (1 - left / TOTAL)}
            style={{ transition: 'stroke-dashoffset 1s linear' }}
          />
        </svg>
        <div className="absolute inset-0 grid place-items-center">
          <div className="text-center">
            <div className="font-mono text-[34px] tabular-nums">{fmt(left)}</div>
            <div className="font-mono text-[10px] uppercase tracking-[0.2em] text-white/65">Deep work</div>
          </div>
        </div>
      </div>
      <div className="flex flex-col gap-3">
        <p className="font-serif text-3xl italic">Focus session</p>
        <p className="max-w-[220px] text-[13px] text-white/70">
          Notifications are muted while the timer runs. Session 2 of 4.
        </p>
        <div className="flex gap-2">
          <button
            onClick={() => setRun((v) => !v)}
            className="rounded-full bg-[#ffb86b] px-4 py-1.5 text-[13px] font-medium text-black"
          >
            {run ? 'Pause' : 'Start'}
          </button>
          <button
            onClick={() => {
              setRun(false)
              setLeft(TOTAL)
            }}
            className="rounded-full px-4 py-1.5 text-[13px] text-white/60 ring-1 ring-white/30 hover:text-white"
          >
            Reset
          </button>
        </div>
      </div>
    </div>
  )
}

function FilesPanel() {
  const files = [
    { name: 'moodboard.fig', size: '12.4 MB', color: '#a78bfa' },
    { name: 'cover-final.png', size: '3.1 MB', color: ACCENT },
    { name: 'notes.md', size: '4 KB', color: '#7cc4ff' },
  ]
  return (
    <div className="grid h-full grid-cols-[1fr_1.1fr] gap-5 py-1">
      <div className="grid place-items-center rounded-[22px] border border-dashed border-white/35 bg-white/[0.05] text-center">
        <div>
          <div className="mx-auto mb-2 grid h-10 w-10 place-items-center rounded-full bg-white/5 text-white/60">
            <Icon.Folder />
          </div>
          <p className="text-[13px] text-white/70">Drop files to shelve</p>
          <p className="font-mono text-[10px] uppercase tracking-[0.18em] text-white/55">AirDrop · Copy</p>
        </div>
      </div>
      <div className="flex flex-col gap-2">
        {files.map((f) => (
          <div
            key={f.name}
            className="flex items-center gap-3 rounded-2xl bg-white/[0.08] px-3 py-2.5 ring-1 ring-white/[0.15] shadow-[inset_0_1px_0_rgba(255,255,255,0.2)] transition hover:bg-white/[0.14]"
          >
            <span className="h-8 w-7 rounded-md" style={{ background: `${f.color}33`, boxShadow: `inset 0 0 0 1px ${f.color}55` }} />
            <div className="flex-1">
              <p className="text-[13px]">{f.name}</p>
              <p className="font-mono text-[10.5px] text-white/60">{f.size}</p>
            </div>
          </div>
        ))}
      </div>
    </div>
  )
}

function CameraPanel() {
  const ref = useRef<HTMLVideoElement>(null)
  const [on, setOn] = useState(false)
  const [err, setErr] = useState('')
  useEffect(() => {
    const v = ref.current
    return () => {
      ;(v?.srcObject as MediaStream | null)?.getTracks().forEach((t) => t.stop())
    }
  }, [])
  const start = async () => {
    try {
      const s = await navigator.mediaDevices.getUserMedia({ video: true })
      if (ref.current) ref.current.srcObject = s
      setOn(true)
    } catch {
      setErr('Camera unavailable')
    }
  }
  return (
    <div className="relative h-full overflow-hidden rounded-[22px] bg-white/[0.08] ring-1 ring-white/[0.18] shadow-[inset_0_1px_0_rgba(255,255,255,0.25)]">
      <video ref={ref} autoPlay muted playsInline className="h-full w-full -scale-x-100 object-cover" />
      {!on && (
        <div className="absolute inset-0 grid place-items-center text-center">
          <div>
            <p className="font-serif text-3xl italic">Mirror</p>
            <p className="mb-3 text-[13px] text-white/70">{err || 'Quick check before your next call'}</p>
            <button onClick={start} className="rounded-full bg-white px-4 py-1.5 text-[13px] font-medium text-black">
              Turn on
            </button>
          </div>
        </div>
      )}
    </div>
  )
}

/* ---------------------------------- Icons --------------------------------- */

function IconBtn({ children, title, onClick }: { children: ReactNode; title: string; onClick?: () => void }) {
  return (
    <button
      title={title}
      onClick={onClick}
      className="grid h-9 w-9 place-items-center rounded-full text-white/70 transition hover:bg-white/[0.14] hover:text-white active:scale-90"
    >
      {children}
    </button>
  )
}

const s = { width: 16, height: 16, viewBox: '0 0 24 24', fill: 'none', stroke: 'currentColor', strokeWidth: 1.8, strokeLinecap: 'round' as const, strokeLinejoin: 'round' as const }

const Icon = {
  Music: () => (
    <svg {...s} width={14} height={14}><path d="M9 18V5l12-2v13" /><circle cx="6" cy="18" r="3" /><circle cx="18" cy="16" r="3" /></svg>
  ),
  Camera: () => (
    <svg {...s} width={14} height={14}><path d="M4 7h3l2-3h6l2 3h3a1 1 0 0 1 1 1v11a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V8a1 1 0 0 1 1-1z" /><circle cx="12" cy="13" r="3.5" /></svg>
  ),
  Folder: () => (
    <svg {...s} width={14} height={14}><path d="M3 6a1 1 0 0 1 1-1h5l2 2h9a1 1 0 0 1 1 1v10a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1z" /></svg>
  ),
  Timer: () => (
    <svg {...s} width={14} height={14}><circle cx="12" cy="13" r="8" /><path d="M12 9v4l2 2M10 2h4" /></svg>
  ),
  Settings: () => (
    <svg {...s}><circle cx="12" cy="12" r="3" /><path d="M19.4 15a1.7 1.7 0 0 0 .3 1.8l.1.1a2 2 0 1 1-2.8 2.8l-.1-.1a1.7 1.7 0 0 0-1.8-.3 1.7 1.7 0 0 0-1 1.5V21a2 2 0 0 1-4 0v-.1a1.7 1.7 0 0 0-1.1-1.5 1.7 1.7 0 0 0-1.8.3l-.1.1a2 2 0 1 1-2.8-2.8l.1-.1a1.7 1.7 0 0 0 .3-1.8 1.7 1.7 0 0 0-1.5-1H3a2 2 0 0 1 0-4h.1a1.7 1.7 0 0 0 1.5-1.1 1.7 1.7 0 0 0-.3-1.8l-.1-.1a2 2 0 1 1 2.8-2.8l.1.1a1.7 1.7 0 0 0 1.8.3H9a1.7 1.7 0 0 0 1-1.5V3a2 2 0 0 1 4 0v.1a1.7 1.7 0 0 0 1 1.5 1.7 1.7 0 0 0 1.8-.3l.1-.1a2 2 0 1 1 2.8 2.8l-.1.1a1.7 1.7 0 0 0-.3 1.8V9a1.7 1.7 0 0 0 1.5 1H21a2 2 0 0 1 0 4h-.1a1.7 1.7 0 0 0-1.5 1z" /></svg>
  ),
  Chevron: () => (
    <svg {...s}><path d="m18 15-6-6-6 6" /></svg>
  ),
  Wifi: () => (
    <svg {...s} width={14} height={14} className="text-white/60"><path d="M5 12.5a10 10 0 0 1 14 0M8.5 16a5 5 0 0 1 7 0M2 9a15 15 0 0 1 20 0" /><circle cx="12" cy="19.5" r=".8" fill="currentColor" /></svg>
  ),
  Prev: () => (
    <svg {...s} width={18} height={18} fill="currentColor"><path d="M19 20 9 12l10-8z" /><path d="M5 19V5" /></svg>
  ),
  Next: () => (
    <svg {...s} width={18} height={18} fill="currentColor"><path d="m5 4 10 8-10 8z" /><path d="M19 5v14" /></svg>
  ),
  Play: () => (
    <svg {...s} width={18} height={18} fill="currentColor" stroke="none"><path d="M7 4.5v15a1 1 0 0 0 1.5.9l12-7.5a1 1 0 0 0 0-1.8l-12-7.5A1 1 0 0 0 7 4.5z" /></svg>
  ),
  Pause: () => (
    <svg {...s} width={18} height={18} fill="currentColor" stroke="none"><rect x="6" y="4" width="4" height="16" rx="1.2" /><rect x="14" y="4" width="4" height="16" rx="1.2" /></svg>
  ),
  Shuffle: () => (
    <svg {...s}><path d="M16 3h5v5M4 20 21 3M21 16v5h-5M15 15l6 6M4 4l5 5" /></svg>
  ),
  Heart: ({ filled }: { filled: boolean }) => (
    <svg {...s} fill={filled ? ACCENT : 'none'} stroke={filled ? ACCENT : 'currentColor'}>
      <path d="M19 14c1.5-1.5 3-3.2 3-5.5A5.5 5.5 0 0 0 16.5 3c-1.8 0-3 .5-4.5 2-1.5-1.5-2.7-2-4.5-2A5.5 5.5 0 0 0 2 8.5c0 2.3 1.5 4 3 5.5l7 7z" />
    </svg>
  ),
}
