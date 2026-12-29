import { atom, read, update } from 'claude-code'
import type { EngineInterface, Register, Timer } from 'claude-code'

import type { Scene, SessionReport, SpiderForm, SpiderHost, SpiderMood, SpiderPlace, UsageLimit, World } from '../types'
import {
  FAILED_FOR_MS,
  STALE_HOST_MS,
  captionFor,
  claimant,
  decide,
  edgesBetween,
  endsWithQuestion,
  entering,
  hostOf,
  isLive,
  moodOf,
  stepFrame,
} from './brain'
import type { Motion } from './brain'
import { readHerdr } from './herdr'
import { readHerdrTui } from './herdr-tui'
import type { TuiPlace } from './herdr-tui'
import type { HerdrPlace, Rect } from './herdr'
import { EYES, composeRow, walkLimit } from './sprite'

const EMPTY_SCENE: Scene = {
  isHere: false,
  x: 0,
  pose: 'stand',
  eyes: EYES.sleeping,
  mood: 'sleeping',
  extra: '',
  caption: '',
  captionMood: 'sleeping',
}

const isOnAtom = atom({ plugin: 'spider', key: 'isOn' } as const, true)
const placeAtom = atom({ plugin: 'spider', key: 'place' } as const, 'tela')
const formAtom = atom({ plugin: 'spider', key: 'form' } as const, 'aranha')
// Uma figura na tela para cada sessão rodando (sempre pelo menos uma); desligado de fábrica.
const multiAtom = atom({ plugin: 'spider', key: 'multi' } as const, false)
const sceneAtom = atom({ plugin: 'spider', key: 'scene' } as const, EMPTY_SCENE)
const instanceAtom = atom({ plugin: 'spider', key: 'instanceId' } as const, '')

// Tools that stop the loop until the person answers.
const ASK_TOOLS: Record<string, string> = {
  AskUserQuestion: 'pergunta pra você',
  ExitPlanMode: 'aprovar o plano',
}

// The ask an answer ending in a question leaves until the person replies.
const REPLY_ASK = 'reply:main'

const ANIMATION_MS = 200
const SYNC_MS = 1_000
const TMUX_EVERY_SYNCS = 5
// Tabs switch often in herdr: look again every other second.
const HERDR_EVERY_SYNCS = 2
const OVERLAY_STALE_MS = 10_000
const OVERLAY_RETRY_MS = 30_000
// Asleep this long, the spider snoozes: one fresh usage reading on the way in, none until it wakes.
const SNOOZE_AFTER_MS = 5 * 60_000
const POWERSHELL = '/mnt/c/Windows/System32/WindowsPowerShell/v1.0/powershell.exe'

type Paths = { dir: string; sessions: string; world: string; toggle: string; overlay: string; report: string }
type Tmux = {
  where: string
  paneLeft: number
  paneTop: number
  paneWidth: number
  paneHeight: number
  windowWidth: number
  windowHeight: number
  isVisible: boolean
}
type Toggle = { isOn?: boolean; place?: SpiderPlace; form?: SpiderForm; multi?: boolean }
const FORMS: readonly SpiderForm[] = ['aranha', 'aranha3d', 'aranha3d-2', 'mascote', 'mascote3d', 'r2d2']

/** What this session's hooks and timers know; a reload starts it over and the next events refill it. */
type Context = {
  asks: Map<string, string>
  agentStatus: Map<string, string>
  // Background work in flight, by task or agent id: shells, monitors, background agents.
  backgroundTasks: Set<string>
  isTurnRunning: boolean
  failedUntil: number
  lastActivityAt: number
  // Hooks only flag what happened; the next sync stamps it with the clock.
  hasNewActivity: boolean
  hasNewFailure: boolean
  runningAgents: number
  completedAgents: number
  failedAgents: number
  // The account's rate-limit windows, as the last API response reported them.
  limits: UsageLimit[]
  limitsAt: number
  hasSnoozeReading: boolean
  paths: Paths | undefined
  selfId: string
  pane: string | undefined
  // The herdr TUI pane this session runs in.
  herdrPane: string | undefined
  // The herdr terminal this session runs in, and the app's folder.
  terminal: string | undefined
  // The terminal program, as the shell sees it (`vscode` in VS Code's integrated terminal).
  termProgram: string | undefined
  appHome: string
  folder: string
  tmux: Tmux | undefined
  herdr: HerdrPlace | undefined
  tui: TuiPlace | undefined
  world: World | undefined
  live: SessionReport[]
  selfReport: SessionReport | undefined
  mood: SpiderMood
  drawMood: SpiderMood
  changedAt: number
  caption: { text: string; mood: SpiderMood }
  motion: Motion | undefined
  handoff: { target: string; enter: 'left' | 'right' } | undefined
  hostSince: number
  dwellMs: number
  columns: number
  tick: number
  syncs: number
  isOn: boolean
  place: SpiderPlace
  // WSL distro and plugin folder, to hand the Windows overlay its script and the shared folder.
  distro: string | undefined
  root: string
  lastLaunchAt: number
  isSyncing: boolean
  // A `claude -p` run (often started by a background shell inside a session's pane) takes no part.
  isHeadless: boolean
  lastSceneKey: string
  timers: Timer[]
  worldWrites: Promise<void>
}

const randomDwell = () => 25_000 + Math.floor(Math.random() * 35_000)

const newInstanceId = () => `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 8)}`

const newContext = (): Context => ({
  asks: new Map(),
  agentStatus: new Map(),
  backgroundTasks: new Set(),
  isTurnRunning: false,
  failedUntil: 0,
  lastActivityAt: 0,
  hasNewActivity: false,
  hasNewFailure: false,
  runningAgents: 0,
  completedAgents: 0,
  failedAgents: 0,
  limits: [],
  limitsAt: 0,
  hasSnoozeReading: false,
  paths: undefined,
  selfId: '',
  pane: undefined,
  herdrPane: undefined,
  terminal: undefined,
  termProgram: undefined,
  appHome: '',
  folder: 'claude',
  tmux: undefined,
  herdr: undefined,
  tui: undefined,
  world: undefined,
  live: [],
  selfReport: undefined,
  mood: 'sleeping',
  drawMood: 'sleeping',
  changedAt: 0,
  caption: { text: '', mood: 'sleeping' },
  motion: undefined,
  handoff: undefined,
  hostSince: 0,
  dwellMs: randomDwell(),
  columns: 80,
  tick: 0,
  syncs: 0,
  isOn: true,
  place: 'tela',
  distro: undefined,
  root: '',
  lastLaunchAt: 0,
  isSyncing: false,
  isHeadless: false,
  lastSceneKey: '',
  timers: [],
  worldWrites: Promise.resolve(),
})

const parseJson = <T,>(text: string): T | undefined => {
  try {
    return JSON.parse(text) as T
  } catch {
    return undefined
  }
}

const TMUX_FORMAT = [
  '#{window_index}.#{pane_index}',
  '#{pane_left}',
  '#{pane_top}',
  '#{pane_width}',
  '#{pane_height}',
  '#{window_width}',
  '#{window_height}',
  '#{window_active}',
  '#{session_attached}',
  '#{session_name}',
].join('\t')

type TmuxPane = Tmux & { session: string }

async function runTmux($: EngineInterface, args: string[]): Promise<string | undefined> {
  const ran = await $.process.run(['tmux', ...args], { timeoutMs: 2_000 }).catch(() => undefined)

  return ran === undefined || ran.exitCode !== 0 ? undefined : ran.stdout
}

async function describePane($: EngineInterface, target: string): Promise<TmuxPane | undefined> {
  const stdout = await runTmux($, ['display-message', '-p', '-t', target, TMUX_FORMAT])
  if (stdout === undefined) return undefined
  const [where = '', left, top, width, height, windowWidth, windowHeight, active, attached, session = ''] = stdout
    .trim()
    .split('\t')

  return {
    where,
    paneLeft: Number(left ?? 0),
    paneTop: Number(top ?? 0),
    paneWidth: Number(width ?? 0),
    paneHeight: Number(height ?? 0),
    windowWidth: Number(windowWidth ?? 0),
    windowHeight: Number(windowHeight ?? 0),
    isVisible: active === '1' && Number(attached ?? 0) > 0,
    session,
  }
}

// The pane of another tmux session whose terminal one of this session's clients is attached in.
async function hostPaneOf($: EngineInterface, session: string): Promise<string | undefined> {
  const clients = await runTmux($, ['list-clients', '-t', session, '-F', '#{client_tty}'])
  const panes = await runTmux($, ['list-panes', '-a', '-F', '#{pane_tty}\t#{pane_id}'])
  if (clients === undefined || panes === undefined) return undefined
  const ttys = new Set(clients.trim().split('\n'))

  return panes
    .trim()
    .split('\n')
    .map(line => line.split('\t'))
    .find(([tty]) => tty !== undefined && ttys.has(tty))?.[1]
}

// A nested tmux is drawn inside the outer pane: place it in the outer window, a few levels deep at most.
async function onScreen($: EngineInterface, inner: TmuxPane, depth: number): Promise<TmuxPane> {
  if (depth >= 3) return inner
  const hostPane = await hostPaneOf($, inner.session)
  const outer = hostPane === undefined ? undefined : await describePane($, hostPane)
  if (outer === undefined) return inner
  const position = await runTmux($, ['show-options', '-Av', '-t', inner.session, 'status-position'])
  const statusRows = position?.trim() === 'top' ? outer.paneHeight - inner.windowHeight : 0

  return onScreen(
    $,
    {
      ...inner,
      paneLeft: outer.paneLeft + inner.paneLeft,
      paneTop: outer.paneTop + statusRows + inner.paneTop,
      windowWidth: outer.windowWidth,
      windowHeight: outer.windowHeight,
      isVisible: inner.isVisible && outer.isVisible,
      session: outer.session,
    },
    depth + 1,
  )
}

async function readTmux($: EngineInterface, pane: string | undefined): Promise<Tmux | undefined> {
  if (pane === undefined || pane === '') return undefined
  const inner = await describePane($, pane)

  return inner === undefined ? undefined : onScreen($, inner, 0)
}

// The herdr window on screen, as the overlay last found it.
async function herdrWindow($: EngineInterface, ctx: Context): Promise<Rect | undefined> {
  if (ctx.paths === undefined) return undefined
  const beat = parseJson<{ herdr?: Rect | null }>(await $.fs.read(ctx.paths.overlay).catch(() => ''))

  return beat?.herdr ?? undefined
}

// Writes land in the order they were made, so a late heartbeat never undoes a handoff.
function writeWorld($: EngineInterface, ctx: Context, next: World): Promise<void> {
  ctx.world = next
  const target = ctx.paths?.world
  ctx.worldWrites = ctx.worldWrites
    .then(() => (target === undefined ? undefined : $.fs.write(target, JSON.stringify(next))))
    .catch(() => undefined)

  return ctx.worldWrites
}

async function readReport($: EngineInterface, path: string): Promise<SessionReport | undefined> {
  const text = await $.fs.read(path).catch(() => '')

  return parseJson<SessionReport>(text)
}

async function readReports($: EngineInterface, ctx: Context, now: number): Promise<SessionReport[]> {
  if (ctx.paths === undefined) return []
  const sessionsDir = ctx.paths.sessions
  const entries = await $.fs.list(sessionsDir).catch(() => [])
  const fresh = entries.filter(
    entry => entry.kind === 'file' && entry.name.endsWith('.json') && now - entry.mtimeMs < 10_000,
  )
  const reports = await Promise.all(fresh.map(entry => readReport($, `${sessionsDir}/${entry.name}`)))
  const others = reports.filter(
    (report): report is SessionReport =>
      report !== undefined && typeof report.id === 'string' && report.id !== ctx.selfId && isLive(report, now),
  )

  return ctx.selfReport === undefined ? others : [ctx.selfReport, ...others]
}

async function pollAgents($: EngineInterface, ctx: Context, now: number): Promise<void> {
  const list = await $.agent.list().catch(() => [])
  const busy = list.filter(agent => ['pending', 'running', 'waiting'].includes(agent.status))
  // With the main loop idle, any agent still at work runs in the background.
  if (!ctx.isTurnRunning) busy.forEach(agent => ctx.backgroundTasks.add(agent.id))
  list
    .filter(agent => ctx.backgroundTasks.has(agent.id) && !busy.includes(agent))
    .forEach(agent => ctx.backgroundTasks.delete(agent.id))
  ctx.runningAgents = busy.filter(agent => !ctx.backgroundTasks.has(agent.id)).length
  ctx.completedAgents = list.filter(agent => agent.status === 'completed' || agent.status === 'idle').length
  ctx.failedAgents = list.filter(agent => agent.status === 'failed').length
  list.forEach(agent => {
    if (ctx.agentStatus.get(agent.id) === agent.status) return
    ctx.agentStatus.set(agent.id, agent.status)
    ctx.lastActivityAt = now
    if (agent.status === 'failed') ctx.failedUntil = now + FAILED_FOR_MS
  })
}

async function publish($: EngineInterface, ctx: Context, now: number): Promise<void> {
  if (ctx.hasNewActivity) ctx.lastActivityAt = now
  if (ctx.hasNewFailure) ctx.failedUntil = now + FAILED_FOR_MS
  ctx.hasNewActivity = false
  ctx.hasNewFailure = false
  const facts = {
    asks: [...ctx.asks.keys()],
    isTurnRunning: ctx.isTurnRunning,
    runningAgents: ctx.runningAgents,
    backgroundTasks: ctx.backgroundTasks.size,
    failedUntil: ctx.failedUntil,
    lastActivityAt: ctx.lastActivityAt,
  }
  const mood = moodOf(facts, now)
  if (mood !== ctx.mood || ctx.changedAt === 0) ctx.changedAt = now
  ctx.mood = mood
  const isSnoozing = mood === 'sleeping' && now - ctx.changedAt >= SNOOZE_AFTER_MS
  if (isSnoozing && !ctx.hasSnoozeReading) {
    ctx.hasSnoozeReading = true
    const usage = await $.session.usage().catch(() => undefined)
    if (usage !== undefined && usage.rateLimits.length > 0) {
      ctx.limits = usage.rateLimits.map(toLimit)
      ctx.limitsAt = now
    }
  }
  if (!isSnoozing) ctx.hasSnoozeReading = false
  // The herdr TUI lays its panes out in a terminal window, as tmux does: one shape for both.
  const grid: Tmux | undefined = ctx.tmux ?? ctx.tui
  const herdr = grid === undefined ? ctx.herdr : undefined
  const host: SpiderHost = hostOf({
    isTmux: ctx.tmux !== undefined,
    isHerdrTui: ctx.tui !== undefined,
    isHerdr: herdr !== undefined,
    termProgram: ctx.termProgram,
  })
  const where = grid?.where ?? herdr?.where
  ctx.selfReport = {
    id: ctx.selfId,
    label: where === undefined ? ctx.folder : `${ctx.folder}@${where}`,
    mood,
    reason: [...ctx.asks.values()][0],
    running: (ctx.isTurnRunning ? 1 : 0) + ctx.runningAgents,
    background: ctx.backgroundTasks.size,
    waiting: ctx.asks.size,
    done: ctx.completedAgents + (mood === 'done' ? 1 : 0),
    failed: ctx.failedAgents,
    // Out of tmux and herdr, the pane is the whole terminal (a window, or VS Code's terminal panel): the overlay works out its rows.
    paneLeft: grid?.paneLeft ?? 0,
    paneTop: grid?.paneTop ?? 0,
    paneWidth: grid?.paneWidth ?? herdr?.cols ?? ctx.columns,
    paneHeight: grid?.paneHeight ?? herdr?.rows,
    windowWidth: grid?.windowWidth ?? (host === 'wsl' || host === 'vscode' ? ctx.columns : undefined),
    windowHeight: grid?.windowHeight,
    isVisible: grid?.isVisible ?? herdr?.isVisible ?? true,
    host,
    screen: herdr?.screen,
    tabSpot: herdr?.tabSpot,
    windowTitle: host === 'vscode' ? ctx.folder : undefined,
    tabCell: ctx.tui?.tabCell,
    changedAt: ctx.changedAt,
    heartbeatAt: now,
    limits: ctx.limits,
    limitsAt: ctx.limitsAt,
  }
  if (ctx.paths !== undefined) await $.fs.write(ctx.paths.report, JSON.stringify(ctx.selfReport))
}

async function handOff($: EngineInterface, ctx: Context): Promise<void> {
  const target = ctx.handoff
  const world = ctx.world
  ctx.handoff = undefined
  ctx.motion = undefined
  if (target === undefined || world === undefined) return
  const now = await $.clock.now()
  await writeWorld($, ctx, {
    host: target.target,
    enterFrom: target.enter,
    since: now,
    hostBeatAt: now,
    visited: world.visited,
  })
}

// Once a second, after publishing: claim a spider nobody hosts, and steer it while it is here.
async function steer($: EngineInterface, ctx: Context, now: number): Promise<void> {
  const self = ctx.selfReport
  if (self === undefined) return
  const hostReport = ctx.live.find(report => report.id === ctx.world?.host)
  const isHostQuiet =
    ctx.world === undefined || hostReport === undefined || now - ctx.world.hostBeatAt > STALE_HOST_MS
  if (isHostQuiet && claimant(ctx.live)?.id === ctx.selfId) {
    await writeWorld($, ctx, {
      host: ctx.selfId,
      enterFrom: 'left',
      since: now,
      hostBeatAt: now,
      visited: ctx.world?.visited ?? {},
    })
  }
  const world = ctx.world
  const host = ctx.live.find(report => report.id === world?.host)
  const hasHiddenWait = ctx.live.some(report => report.id !== ctx.selfId && report.mood === 'waiting' && !report.isVisible)
  ctx.drawMood = hasHiddenWait && ctx.mood !== 'failed' ? 'waiting' : ctx.mood
  ctx.caption = captionFor({ self, live: ctx.live, isHere: world?.host === ctx.selfId, hostLabel: host?.label })
  if (world === undefined || world.host !== ctx.selfId) {
    ctx.motion = undefined
    return
  }
  if (ctx.motion === undefined && ctx.handoff === undefined) {
    ctx.motion = entering(world.enterFrom, walkLimit(ctx.columns, ctx.caption.text))
    ctx.hostSince = now
    ctx.dwellMs = randomDwell()
  }
  if (ctx.motion?.phase === 'roaming') {
    const decision = decide({
      self,
      others: ctx.live.filter(report => report.id !== ctx.selfId),
      now,
      hostSince: ctx.hostSince,
      dwellMs: ctx.dwellMs,
      visited: world.visited,
    })
    if (decision.kind === 'leave') {
      const edges = edgesBetween(self, decision.target)
      ctx.motion = { ...ctx.motion, phase: 'leaving', exit: edges.exit, isRushing: decision.isUrgent }
      ctx.handoff = { target: decision.target.id, enter: edges.enter }
      // Nobody sees this pane walk: skip the exit and appear where the person looks.
      if (!self.isVisible) return handOff($, ctx)
    }
  }
  await writeWorld($, ctx, { ...world, hostBeatAt: now, visited: { ...world.visited, [ctx.selfId]: now } })
}

async function sync($: EngineInterface, ctx: Context): Promise<void> {
  if (ctx.isSyncing || ctx.paths === undefined) return
  ctx.isSyncing = true
  try {
    const now = await $.clock.now()
    const toggle = parseJson<Toggle>(await $.fs.read(ctx.paths.toggle).catch(() => '{}'))
    const isOn = toggle?.isOn !== false
    const place: SpiderPlace = toggle?.place === 'terminal' ? 'terminal' : 'tela'
    if (isOn !== ctx.isOn) {
      ctx.isOn = isOn
      await update($, isOnAtom, () => isOn)
    }
    if (place !== ctx.place) {
      ctx.place = place
      await update($, placeAtom, () => place)
    }
    const form: SpiderForm = FORMS.find(name => name === toggle?.form) ?? 'aranha'
    if (form !== (await read($, formAtom))) await update($, formAtom, () => form)
    if (ctx.syncs % TMUX_EVERY_SYNCS === 0) ctx.tmux = await readTmux($, ctx.pane)
    if (ctx.tmux === undefined && ctx.syncs % HERDR_EVERY_SYNCS === 0) {
      if (ctx.herdrPane !== undefined) ctx.tui = await readHerdrTui($, ctx.herdrPane)
      else if (ctx.terminal !== undefined) ctx.herdr = await readHerdr($, ctx.appHome, ctx.terminal, await herdrWindow($, ctx))
    }
    ctx.syncs += 1
    await pollAgents($, ctx, now)
    await publish($, ctx, now)
    ctx.live = await readReports($, ctx, now)
    ctx.world = parseJson<World>(await $.fs.read(ctx.paths.world).catch(() => ''))
    if (ctx.isOn) await steer($, ctx, now)
    if (ctx.isOn && ctx.place === 'tela') await ensureOverlay($, ctx, now)
  } finally {
    ctx.isSyncing = false
  }
}

// Five times a second: move the spider if it is here and hand the band what to draw.
async function animate($: EngineInterface, ctx: Context): Promise<void> {
  ctx.tick += 1
  if (!ctx.isOn || ctx.place === 'tela') return
  const motion = ctx.world?.host === ctx.selfId ? ctx.motion : undefined
  const frame =
    motion === undefined
      ? undefined
      : stepFrame({
          motion,
          mood: ctx.drawMood,
          limit: walkLimit(ctx.columns, ctx.caption.text),
          running: ctx.selfReport?.running ?? 0,
          tick: ctx.tick,
          random: Math.random,
        })
  if (frame !== undefined) ctx.motion = frame.motion
  if (frame?.hasLeft === true) await handOff($, ctx)
  const scene: Scene =
    frame === undefined || frame.hasLeft
      ? { ...EMPTY_SCENE, caption: ctx.caption.text, captionMood: ctx.caption.mood }
      : {
          isHere: true,
          x: frame.motion.x,
          pose: frame.pose,
          eyes: frame.eyes,
          mood: ctx.drawMood,
          extra: frame.extra,
          caption: ctx.caption.text,
          captionMood: ctx.caption.mood,
        }
  const key = JSON.stringify(scene)
  if (key === ctx.lastSceneKey) return
  ctx.lastSceneKey = key
  await update($, sceneAtom, () => scene)
}

async function boot($: EngineInterface, ctx: Context): Promise<void> {
  const home = (await $.env.get('HOME')) ?? ''
  const stored = await read($, instanceAtom)
  ctx.selfId = stored !== '' ? stored : newInstanceId()
  if (stored === '') await update($, instanceAtom, () => ctx.selfId)
  ctx.pane = await $.env.get('TMUX_PANE')
  ctx.herdrPane = await $.env.get('HERDR_PANE_ID')
  ctx.terminal = await $.env.get('HC_TERMINAL_ID')
  ctx.termProgram = await $.env.get('TERM_PROGRAM')
  ctx.appHome = (await $.env.get('HERDR_APP_HOME')) ?? `${home}/.config/herdr-app`
  ctx.folder = (await $.session.cwd()).split('/').filter(Boolean).pop() ?? 'claude'
  const dir = `${home}/.claude/spider`
  const pane = ctx.pane ?? ''
  const terminal = ctx.terminal ?? ''
  const herdrPane = ctx.herdrPane ?? ''
  const reportName =
    pane !== ''
      ? `pane-${pane.replace(/[^\w]/g, '')}`
      : herdrPane !== ''
        ? `herdrtui-${herdrPane.replace(/[^\w]/g, '')}`
        : terminal !== ''
        ? `herdr-${terminal.replace(/[^\w]/g, '')}`
        : `inst-${ctx.selfId}`
  ctx.paths = {
    dir,
    sessions: `${dir}/sessions`,
    world: `${dir}/world.json`,
    toggle: `${dir}/switch.json`,
    overlay: `${dir}/overlay.json`,
    report: `${dir}/sessions/${reportName}.json`,
  }
  ctx.isOn = await read($, isOnAtom)
  ctx.place = await read($, placeAtom)
  ctx.distro = await $.env.get('WSL_DISTRO_NAME')
  ctx.root = $.plugin.root
  const usage = await $.session.usage().catch(() => undefined)
  if (usage !== undefined && usage.rateLimits.length > 0) ctx.limits = usage.rateLimits.map(toLimit)
  ctx.timers.forEach(timer => timer.cancel())
  ctx.timers = [
    $.clock.every(ANIMATION_MS, () => void animate($, ctx).catch(() => undefined)),
    $.clock.every(SYNC_MS, () => void sync($, ctx).catch(() => undefined)),
  ]
}

async function leaveSession($: EngineInterface, ctx: Context): Promise<void> {
  ctx.timers.forEach(timer => timer.cancel())
  ctx.timers = []
  const now = await $.clock.now()
  if (ctx.paths !== undefined && ctx.selfReport !== undefined) {
    const gone = { ...ctx.selfReport, isGone: true, heartbeatAt: now }
    await $.fs.write(ctx.paths.report, JSON.stringify(gone)).catch(() => undefined)
  }
  const world = ctx.world
  if (world === undefined || world.host !== ctx.selfId) return
  const heir = claimant(ctx.live.filter(report => report.id !== ctx.selfId))
  await writeWorld($, ctx, { ...world, host: heir?.id ?? '', enterFrom: 'left', since: now, hostBeatAt: now })
}

async function toggle($: EngineInterface, ctx: Context, wanted: string): Promise<Required<Toggle>> {
  const isPlace = wanted === 'tela' || wanted === 'terminal'
  const isMulti = wanted === 'multi'
  const wantedForm = FORMS.find(name => name === wanted)
  const isForm = wantedForm !== undefined
  const isOn = wanted === 'on' || isPlace || isForm || isMulti ? true : wanted === 'off' ? false : !(await read($, isOnAtom))
  const place: SpiderPlace = isPlace ? (wanted as SpiderPlace) : await read($, placeAtom)
  const form: SpiderForm = wantedForm ?? (await read($, formAtom))
  // A opção vive no arquivo (as outras sessões e a tela leem dele): vira a cada /spider multi e se mantém no resto.
  const saved = parseJson<Toggle>(await $.fs.read(ctx.paths?.toggle ?? '').catch(() => ''))
  const wasMulti = saved?.multi ?? (await read($, multiAtom))
  const multi = isMulti ? !wasMulti : wasMulti
  await update($, multiAtom, () => multi)
  ctx.isOn = isOn
  ctx.place = place
  await update($, isOnAtom, () => isOn)
  await update($, placeAtom, () => place)
  await update($, formAtom, () => form)
  const now = await $.clock.now()
  if (ctx.paths !== undefined) await $.fs.write(ctx.paths.toggle, JSON.stringify({ isOn, place, form, multi, at: now }))

  return { isOn, place, form, multi }
}

// A call that left work running: a backgrounded shell, a monitor, an agent launched in the background.
const backgroundLaunch = (result: unknown): string | undefined => {
  if (typeof result !== 'object' || result === null) return undefined
  const record = result as { backgroundTaskId?: unknown; taskId?: unknown; agentId?: unknown; status?: unknown }
  if (typeof record.backgroundTaskId === 'string') return record.backgroundTaskId
  if (record.status === 'async_launched' && typeof record.agentId === 'string') return record.agentId
  if (record.status === 'remote_launched' && typeof record.taskId === 'string') return record.taskId
  if (typeof record.taskId === 'string' && 'timeoutMs' in record) return record.taskId

  return undefined
}

const toLimit = (limit: UsageLimit): UsageLimit => ({
  kind: limit.kind,
  percentUsed: limit.percentUsed,
  resetsAt: limit.resetsAt,
})

const toUnc = (distro: string, path: string) => `\\\\wsl.localhost\\${distro}${path.replace(/\//g, '\\')}`

// The session hosting the spider starts the Windows overlay when its heartbeat went quiet.
async function ensureOverlay($: EngineInterface, ctx: Context, now: number): Promise<void> {
  if (ctx.world?.host !== ctx.selfId || ctx.distro === undefined || ctx.paths === undefined) return
  if (now - ctx.lastLaunchAt < OVERLAY_RETRY_MS) return
  const beat = parseJson<{ beatAt?: number }>(await $.fs.read(ctx.paths.overlay).catch(() => ''))
  if (beat?.beatAt !== undefined && now - beat.beatAt < OVERLAY_STALE_MS) return
  ctx.lastLaunchAt = now
  const script = toUnc(ctx.distro, `${ctx.root}/overlay/spider-overlay.ps1`)
  const stateDir = toUnc(ctx.distro, ctx.paths.dir)
  const childArgs = ['-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden', '-File', script, '-StateDir', stateDir]
    .map(arg => `'${arg}'`)
    .join(',')
  const command = `Start-Process -WindowStyle Hidden -FilePath powershell.exe -ArgumentList ${childArgs}`
  await $.process
    .run([POWERSHELL, '-NoProfile', '-ExecutionPolicy', 'Bypass', '-Command', command], { timeoutMs: 20_000 })
    .catch(() => undefined)
}

export const register: Register = on => {
  const ctx = newContext()

  on('session.start', async ($, e, next) => {
    // It would inherit the pane's TMUX_PANE and write over that session's report.
    ctx.isHeadless = !e.isInteractive
    if (ctx.isHeadless) return next(e)
    await $.command.register({
      name: 'spider',
      description: 'Liga ou desliga a aranha-chip que passeia pelas sessões e mostra o estado dos seus agentes',
      argumentHint: '[on|off|tela|terminal|multi|aranha|aranha3d|aranha3d-2|mascote|mascote3d|r2d2]',
      immediate: true,
    })
    void boot($, ctx).catch(() => undefined)

    return next(e)
  })

  // A /clear or a /resume goes on in this same process with no new session.start: keep the timers.
  on('session.end', async ($, e, next) => {
    if (e.reason === 'clear' || e.reason === 'resume') {
      ctx.asks.clear()
      ctx.isTurnRunning = false
      return next(e)
    }
    await leaveSession($, ctx).catch(() => undefined)

    return next(e)
  })

  on('command.run', { command: 'spider' }, async ($, e) => {
    const wanted = e.args.trim().toLowerCase()
    const { isOn, place, form, multi } = await toggle($, ctx, wanted)
    if (wanted === 'multi') {
      return {
        text: multi
          ? 'Uma por sessão ligado: além da figura de sempre, aparece uma a mais para cada outra sessão rodando, e ela some quando a sessão termina. Contando as figuras você sabe quantas estão rodando. /spider multi desliga.'
          : 'Uma por sessão desligado: volta a ficar só uma figura na tela. /spider multi liga de novo.',
      }
    }
    if (!isOn) return { text: 'Aranha desligada em todas as sessões. /spider liga de novo.' }
    if (place === 'terminal') {
      return { text: 'Aranha ligada no terminal: ela passeia pela faixa acima do prompt de cada sessão. /spider tela a solta no monitor.' }
    }

    const texts: Record<SpiderForm, string> = {
      mascote: 'Mascote ligado no monitor: anda pela tela, muda de cor com seus agentes e dispara bits. /spider aranha volta para a aranha.',
      mascote3d:
        'Mascote 3D ligado no monitor: em volume, na cor dos seus agentes, dispara bits e de vez em quando tropeça e cai de cara. /spider mascote volta para o de sempre.',
      aranha3d:
        'Aranha 3D ligada no monitor: realista, na cor dos seus agentes; às vezes vai embora pelo fundo e volta, ou chega bem perto da tela. /spider aranha volta para a de sempre.',
      'aranha3d-2':
        'Tarântula 3D ligada no monitor: uma caranguejeira de joelhos vermelhos, peluda e realista, com os mesmos passeios da aranha 3D; o halo e os olhos levam a cor dos seus agentes. /spider aranha3d volta para a aranha 3D.',
      r2d2:
        'R2-D2 ligado no monitor: o droide em 3D realista, que rola balançando no modo de três pernas, gira a cúpula, pisca as luzes e de vez em quando fala em bipes; em vez de teia, acende um sabre de luz até a sessão. O halo e o olho de radar levam a cor dos seus agentes. /spider aranha3d-2 volta para a tarântula.',
      aranha:
        'Aranha ligada no monitor: ela anda pela tela inteira e muda de cor com seus agentes. /spider mascote troca pelo mascote; /spider aranha3d pela aranha 3D; /spider aranha3d-2 pela tarântula 3D; /spider r2d2 pelo R2-D2; /spider terminal a leva para a faixa do prompt.',
    }

    return { text: texts[form] }
  })

  on('turn.start', ($, e, next) => {
    ctx.isTurnRunning = true
    ctx.hasNewActivity = true
    ctx.asks.delete(REPLY_ASK)
    // A turn after an end the process outlived: the timers are gone, so this session would vanish from the spider.
    if (ctx.timers.length === 0 && !ctx.isHeadless) void boot($, ctx).catch(() => undefined)

    return next(e)
  })

  on('turn.complete', ($, e, next) => {
    ctx.hasNewActivity = true
    // A subagent's run ends here too; only the main loop's end stops this session's turn.
    if (e.agentId !== undefined) return next(e)
    ctx.isTurnRunning = false
    ctx.asks.delete('perm:main')
    ctx.hasNewFailure = e.reason === 'error'
    // An answer that ends in a question waits for the person as much as a dialog does.
    if (e.reason === 'answer' && endsWithQuestion(e.answer)) ctx.asks.set(REPLY_ASK, 'pergunta na resposta')

    return next(e)
  })

  on('prompt.submit', ($, e, next) => {
    ctx.asks.delete('perm:main')
    ctx.asks.delete(REPLY_ASK)

    return next(e)
  })

  // A question or a plan approval holds the loop until it is answered: that is the wait.
  on('tool.call', async ($, e, next) => {
    const loop = e.agentId ?? 'main'
    const askReason = ASK_TOOLS[String(e.tool)]
    const askKey = askReason === undefined ? undefined : `ask:${e.tool_use_id ?? String(e.tool)}`
    if (askKey !== undefined && askReason !== undefined) ctx.asks.set(askKey, askReason)
    try {
      const answer = await next(e)
      const launched = backgroundLaunch(answer.result)
      if (launched !== undefined) ctx.backgroundTasks.add(launched)
      return answer
    } finally {
      if (askKey !== undefined) ctx.asks.delete(askKey)
      ctx.asks.delete(`perm:${loop}`)
      ctx.hasNewActivity = true
    }
  })

  // Each main-loop stop lists the background work still in flight: what finished drops out.
  // A rate-limit window moved: the reading the spider shows now and then, freshest session first.
  on('session.measure', async ($, e, next) => {
    if (e.rateLimits.length > 0) {
      ctx.limits = e.rateLimits.map(toLimit)
      ctx.limitsAt = await $.clock.now()
    }

    return next(e)
  })

  on('classic.Stop', ($, e, next) => {
    if (e.background_tasks !== undefined) ctx.backgroundTasks = new Set(e.background_tasks.map(task => task.id))

    return next(e)
  })

  on('classic.PermissionRequest', ($, e, next) => {
    ctx.asks.set(`perm:${e.agent_id ?? 'main'}`, `permissão p/ ${e.tool_name}`)

    return next(e)
  })

  on('classic.PostToolUse', ($, e, next) => {
    ctx.asks.delete(`perm:${e.agent_id ?? 'main'}`)

    return next(e)
  })

  on('classic.PostToolUseFailure', ($, e, next) => {
    ctx.asks.delete(`perm:${e.agent_id ?? 'main'}`)

    return next(e)
  })

  on('classic.Elicitation', ($, e, next) => {
    ctx.asks.set('elicitation', 'um MCP pedindo dados')

    return next(e)
  })

  on('classic.ElicitationResult', ($, e, next) => {
    ctx.asks.delete('elicitation')

    return next(e)
  })

  // The run-in-background pill shows only once an approved command is running.
  on('ui.render', { component: 'ToolProgress' }, ($, e, next) => {
    ctx.asks.delete('perm:main')

    return next(e)
  })

  on('ui.render', { component: 'AbovePrompt' }, async ($, e, next) => {
    ctx.columns = e.props.bodyColumns
    if (e.props.hasSurvey) return next(e)
    if (!(await read($, isOnAtom))) return next(e)
    if ((await read($, placeAtom)) === 'tela') return next(e)
    const scene = await read($, sceneAtom)
    if (!scene.isHere && scene.caption === '') return next(e)
    const { Box, Text } = $.ui.resolve(e)
    const runs = composeRow(scene, e.props.bodyColumns)
    const beneath = await next(e)

    return (
      <Box flexDirection="column">
        {beneath}
        <Box flexDirection="row" height={1} overflow="hidden">
          {runs.map(run =>
            run.color === undefined ? (
              <Text>{run.text}</Text>
            ) : (
              <Text color={run.color} dimColor={run.isDim === true} bold={run.isBold === true}>
                {run.text}
              </Text>
            ),
          )}
        </Box>
      </Box>
    )
  })
}
