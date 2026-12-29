import type { SessionReport, SpiderHost, SpiderMood, SpiderPose } from '../types'
import { EYES, SPRITE_WIDTH } from './sprite'

export const STALE_REPORT_MS = 6_000
export const STALE_HOST_MS = 5_000
export const SLEEP_AFTER_MS = 3 * 60_000
export const FAILED_FOR_MS = 15_000
export const NEWS_FOR_MS = 90_000
const MIN_STAY_MS = 8_000

/** What one session knows about its own loops, gathered by its hooks. */
export type LocalFacts = {
  asks: readonly string[]
  isTurnRunning: boolean
  runningAgents: number
  // Background agents, shells and monitors still in flight.
  backgroundTasks: number
  failedUntil: number
  lastActivityAt: number
}

/** What the session runs in, from what it found out about its terminal: a multiplexer first, then the app around it. */
export const hostOf = (args: { isTmux: boolean; isHerdrTui: boolean; isHerdr: boolean; termProgram: string | undefined }): SpiderHost => {
  if (args.isTmux) return 'tmux'
  if (args.isHerdrTui) return 'herdr-tui'
  if (args.isHerdr) return 'herdr'
  // VS Code's integrated terminal says so in TERM_PROGRAM; there the session sits in the terminal panel of a VS Code window.
  if (args.termProgram === 'vscode') return 'vscode'
  return 'wsl'
}

export const moodOf = (facts: LocalFacts, now: number): SpiderMood => {
  if (facts.asks.length > 0) return 'waiting'
  if (now < facts.failedUntil) return 'failed'
  if (facts.isTurnRunning || facts.runningAgents > 0) return 'running'
  if (facts.backgroundTasks > 0) return 'background'
  if (facts.lastActivityAt > 0 && now - facts.lastActivityAt < SLEEP_AFTER_MS) return 'done'

  return 'sleeping'
}

// Markdown and quotes that may close a sentence after its question mark.
const TRAILING_MARKS = /[\s*_`"'”’»)\]]+$/

/** Whether an answer hands the turn back with a question: its last line ends in "?". */
export const endsWithQuestion = (answer: string): boolean => {
  const lines = answer.split('\n').map(line => line.replace(TRAILING_MARKS, ''))
  const last = lines.filter(line => line !== '').pop() ?? ''

  return last.endsWith('?')
}

const MOOD_RANK: Record<SpiderMood, number> = { waiting: 5, failed: 4, running: 3, background: 2, done: 1, sleeping: 0 }

export const loudest = (moods: readonly SpiderMood[]): SpiderMood =>
  moods.reduce<SpiderMood>((top, mood) => (MOOD_RANK[mood] > MOOD_RANK[top] ? mood : top), 'sleeping')

export const isLive = (report: SessionReport, now: number) =>
  report.isGone !== true && now - report.heartbeatAt < STALE_REPORT_MS

export type Summary = { running: number; background: number; waiting: number; done: number; failed: number }

// The caption counts sessions, each once by its mood; an idle one is ready however long it has slept.
const SUMMARY_KEY: Record<SpiderMood, keyof Summary> = {
  waiting: 'waiting',
  running: 'running',
  background: 'background',
  failed: 'failed',
  done: 'done',
  sleeping: 'done',
}

export const summarize = (reports: readonly SessionReport[]): Summary =>
  reports.reduce<Summary>(
    (sum, report) => {
      const key = SUMMARY_KEY[report.mood]

      return { ...sum, [key]: sum[key] + 1 }
    },
    { running: 0, background: 0, waiting: 0, done: 0, failed: 0 },
  )

const summaryText = (summary: Summary) => {
  const parts = [
    summary.waiting > 0 ? `esperando ${summary.waiting}` : '',
    summary.running > 0 ? `rodando ${summary.running}` : '',
    summary.background > 0 ? `segundo plano ${summary.background}` : '',
    summary.failed > 0 ? `falhas ${summary.failed}` : '',
    summary.done > 0 ? `prontas ${summary.done}` : '',
  ].filter(part => part !== '')

  return parts.length === 0 ? 'tudo calmo' : parts.join(' · ')
}

/** The caption of the session the spider is in, and of the ones it is not. */
export const captionFor = (args: {
  self: SessionReport
  live: readonly SessionReport[]
  isHere: boolean
  hostLabel?: string
}): { text: string; mood: SpiderMood } => {
  const { self, live, isHere, hostLabel } = args
  if (self.mood === 'waiting') {
    return { text: `esperando você: ${self.reason ?? 'entrada'}`, mood: 'waiting' }
  }
  const hiddenWaiting = live.find(report => report.id !== self.id && report.mood === 'waiting' && !report.isVisible)
  if (hiddenWaiting !== undefined) {
    return { text: `esperando você em ${hiddenWaiting.label}`, mood: 'waiting' }
  }
  const summary = summaryText(summarize(live))
  const mood = loudest(live.map(report => report.mood))
  if (isHere || hostLabel === undefined) return { text: summary, mood }

  return { text: `aranha em ${hostLabel} · ${summary}`, mood: 'sleeping' }
}

export type Decision = { kind: 'stay' } | { kind: 'leave'; target: SessionReport; isUrgent: boolean }

/**
 * The host's choice, once a second: run to a session that needs the person, visit one
 * with news (a finish or a failure it has not seen), leave an idle pane for one at work,
 * or rotate among working ones after a while.
 */
export const decide = (args: {
  self: SessionReport
  others: readonly SessionReport[]
  now: number
  hostSince: number
  dwellMs: number
  visited: Readonly<Record<string, number>>
}): Decision => {
  const { self, now, hostSince, dwellMs, visited } = args
  if (self.mood === 'waiting') return { kind: 'stay' }
  const others = args.others.filter(report => report.isVisible)
  const waiting = others.filter(report => report.mood === 'waiting').sort((a, b) => a.changedAt - b.changedAt)
  const firstWaiting = waiting[0]
  if (firstWaiting !== undefined) return { kind: 'leave', target: firstWaiting, isUrgent: true }
  // Hosted where the person is not looking (another tmux window): jump to a pane on screen.
  const firstOnScreen = others.find(report => report.mood === 'running') ?? others[0]
  if (!self.isVisible && firstOnScreen !== undefined) return { kind: 'leave', target: firstOnScreen, isUrgent: true }
  const stayed = now - hostSince
  if (stayed < MIN_STAY_MS) return { kind: 'stay' }
  const news = others.filter(
    report =>
      (report.mood === 'done' || report.mood === 'failed') &&
      now - report.changedAt < NEWS_FOR_MS &&
      (visited[report.id] ?? 0) < report.changedAt,
  )
  const firstNews = news[0]
  if (firstNews !== undefined) return { kind: 'leave', target: firstNews, isUrgent: false }
  if (self.mood === 'failed') return { kind: 'stay' }
  // Only sessions at work are worth a walk; among them, the one it saw longest ago.
  const running = others
    .filter(report => report.mood === 'running')
    .sort((a, b) => (visited[a.id] ?? 0) - (visited[b.id] ?? 0))
  const target = running[0]
  if (target === undefined) return { kind: 'stay' }
  // An idle pane holds it only the short stay; a busy one, its whole dwell.
  if (self.mood === 'running' && stayed < dwellMs) return { kind: 'stay' }

  return { kind: 'leave', target, isUrgent: false }
}

/** Which edge to leave by and which the next pane is entered from, by tmux geometry. */
export const edgesBetween = (from: SessionReport, to: SessionReport) => {
  const isLeftward = from.paneLeft !== undefined && to.paneLeft !== undefined && to.paneLeft < from.paneLeft

  return isLeftward
    ? { exit: 'left' as const, enter: 'right' as const }
    : { exit: 'right' as const, enter: 'left' as const }
}

/** Who takes the spider when its host went quiet: the visible live session with the lowest id. */
export const claimant = (live: readonly SessionReport[]) => {
  const visible = live.filter(report => report.isVisible)
  const pool = visible.length > 0 ? visible : live

  return [...pool].sort((a, b) => a.id.localeCompare(b.id))[0]
}

export type Motion = {
  x: number
  dir: 1 | -1
  step: number
  pauseTicks: number
  phase: 'arriving' | 'roaming' | 'leaving'
  exit: 'left' | 'right'
  isRushing: boolean
}

export type Frame = { motion: Motion; pose: SpiderPose; eyes: string; extra: string; hasLeft: boolean }

const walkPose = (step: number): SpiderPose => (step % 2 === 0 ? 'walkA' : 'walkB')

const toward = (motion: Motion, target: number, speed: number): Motion => {
  const gap = target - motion.x
  if (gap === 0) return motion
  const dir: 1 | -1 = gap > 0 ? 1 : -1

  return { ...motion, dir, x: motion.x + dir * Math.min(speed, Math.abs(gap)), step: motion.step + 1 }
}

const leave = (motion: Motion, limit: number): Frame => {
  const target = motion.exit === 'left' ? -SPRITE_WIDTH - 1 : limit + SPRITE_WIDTH + 1
  const next = toward(motion, target, motion.isRushing ? 6 : 3)

  return { motion: next, pose: walkPose(next.step), eyes: EYES.running, extra: '', hasLeft: next.x === target }
}

const arrive = (motion: Motion, limit: number): Frame => {
  const target = Math.min(limit, motion.dir === 1 ? 2 : Math.max(0, limit - 2))
  const next = toward(motion, target, 2)
  const phase = next.x === target ? 'roaming' : 'arriving'

  return { motion: { ...next, phase }, pose: walkPose(next.step), eyes: EYES.running, extra: '', hasLeft: false }
}

const wander = (motion: Motion, limit: number, speed: number, random: () => number): Motion => {
  if (motion.pauseTicks > 0) return { ...motion, pauseTicks: motion.pauseTicks - 1 }
  if (random() < 0.04) return { ...motion, pauseTicks: 4 + Math.floor(random() * 10) }
  const turned: 1 | -1 = random() < 0.03 ? (motion.dir === 1 ? -1 : 1) : motion.dir
  const dir: 1 | -1 = motion.x <= 0 ? 1 : motion.x >= limit ? -1 : turned
  const x = Math.max(0, Math.min(limit, motion.x + dir * speed))

  return { ...motion, dir, x, step: motion.step + 1 }
}

const roam = (motion: Motion, mood: SpiderMood, limit: number, speed: number, tick: number, random: () => number): Frame => {
  const quiet = { extra: '', hasLeft: false }
  if (mood === 'waiting') {
    if (motion.x > 0) {
      const next = toward(motion, 0, 2)
      return { ...quiet, motion: next, pose: walkPose(next.step), eyes: EYES.waiting }
    }
    const isUp = Math.floor(tick / 2) % 2 === 0
    return { ...quiet, motion, pose: isUp ? 'waveUp' : 'waveDown', eyes: isUp ? '??' : '!!' }
  }
  if (mood === 'failed') {
    const shaken = { ...motion, x: Math.max(0, Math.min(limit, motion.x + (tick % 2 === 0 ? 1 : -1))) }
    return { ...quiet, motion: shaken, pose: 'stand', eyes: EYES.failed }
  }
  if (mood === 'done') {
    if (motion.x < limit) {
      const next = toward(motion, limit, 1)
      return { ...quiet, motion: next, pose: walkPose(next.step), eyes: EYES.done }
    }
    return { ...quiet, motion, pose: 'stand', eyes: EYES.done }
  }
  if (mood === 'sleeping') {
    const snore = [' z', ' zZ', ' zZz', ''][Math.floor(tick / 5) % 4] ?? ''
    return { ...quiet, motion, pose: 'sleep', eyes: EYES.sleeping, extra: snore }
  }
  const next = wander(motion, limit, speed, random)
  const pose = next.pauseTicks > 0 ? 'stand' : walkPose(next.step)

  return { ...quiet, motion: next, pose, eyes: mood === 'background' ? EYES.background : EYES.running }
}

/** One animation tick (200 ms) of the spider in the session hosting it. */
export const stepFrame = (args: {
  motion: Motion
  mood: SpiderMood
  limit: number
  running: number
  tick: number
  random: () => number
}): Frame => {
  const { motion, mood, limit, running, tick, random } = args
  if (motion.phase === 'leaving') return leave(motion, limit)
  if (motion.phase === 'arriving') return arrive(motion, limit)
  // More loops at work, a busier spider: one cell per tick, up to three.
  const speed = Math.min(3, Math.max(1, running))

  return roam(motion, mood, limit, speed, tick, random)
}

export const entering = (from: 'left' | 'right', limit: number): Motion => ({
  x: from === 'left' ? -SPRITE_WIDTH : limit + SPRITE_WIDTH,
  dir: from === 'left' ? 1 : -1,
  step: 0,
  pauseTicks: 0,
  phase: 'arriving',
  exit: 'right',
  isRushing: false,
})
