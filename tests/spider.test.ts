import type { RenderElement } from 'claude-code'
import { describe, expect, test } from 'claude-code/testing'

import type { Scene, SessionReport } from '../types'
import { captionFor, claimant, decide, edgesBetween, endsWithQuestion, entering, hostOf, moodOf, stepFrame } from '../hooks/brain'
import type { Motion } from '../hooks/brain'
import { SPRITE_WIDTH, composeRow, walkLimit } from '../hooks/sprite'

const NOW = 1_000_000

const report = (overrides: Partial<SessionReport>): SessionReport => ({
  id: 'a',
  label: 'functions@1.1',
  mood: 'running',
  running: 1,
  waiting: 0,
  done: 0,
  failed: 0,
  isVisible: true,
  changedAt: NOW - 60_000,
  heartbeatAt: NOW,
  ...overrides,
})

const scene = (overrides: Partial<Scene>): Scene => ({
  isHere: true,
  x: 0,
  pose: 'walkA',
  eyes: '●●',
  mood: 'running',
  extra: '',
  caption: '',
  captionMood: 'running',
  ...overrides,
})

const roaming = (overrides: Partial<Motion>): Motion => ({
  x: 10,
  dir: 1,
  step: 0,
  pauseTicks: 0,
  phase: 'roaming',
  exit: 'right',
  isRushing: false,
  ...overrides,
})

const rowText = (runs: { text: string }[]) => runs.map(run => run.text).join('')

describe('the sprite', () => {
  test('draws an eight-cell chip spider at x and the caption flush right, gaps unpainted', async () => {
    const runs = composeRow(scene({ x: 3, caption: 'rodando 2' }), 40)
    const text = rowText(runs)

    expect(text).toHaveLength(40)
    expect(text.slice(3, 3 + SPRITE_WIDTH)).toBe('╱╲╢●●╟╱╲')
    expect(text.endsWith('rodando 2')).toBe(true)
    expect(runs.filter(run => run.color === undefined).every(run => run.text.trim() === '')).toBe(true)
  })

  test('cuts the spider where it is half past the left edge', async () => {
    const text = rowText(composeRow(scene({ x: -4 }), 20))

    expect(text.startsWith('●●╟╱╲')).toBe(false)
    expect(text.startsWith('●╟╱╲')).toBe(true)
  })

  test('keeps the legs dim (see-through) unless it is calling the person', async () => {
    const calm = composeRow(scene({ mood: 'running' }), 20)
    const alert = composeRow(scene({ mood: 'waiting', pose: 'waveUp', eyes: '??' }), 20)

    expect(calm[0]?.isDim).toBe(true)
    expect(alert[0]?.isDim).toBe(false)
  })

  test('leaves the walk room free of the caption', async () => {
    expect(walkLimit(100, 'x'.repeat(20))).toBe(100 - 20 - 2 - SPRITE_WIDTH)
  })
})

describe('the mood', () => {
  const quiet = { asks: [], isTurnRunning: false, runningAgents: 0, backgroundTasks: 0, failedUntil: 0, lastActivityAt: 0 }

  test('waiting outranks a failure, a failure outranks running', async () => {
    expect(moodOf({ ...quiet, asks: ['perm:main'], isTurnRunning: true, failedUntil: NOW + 1 }, NOW)).toBe('waiting')
    expect(moodOf({ ...quiet, isTurnRunning: true, failedUntil: NOW + 1 }, NOW)).toBe('failed')
    expect(moodOf({ ...quiet, runningAgents: 2 }, NOW)).toBe('running')
  })

  test('shows background work when nothing runs in the foreground', async () => {
    expect(moodOf({ ...quiet, backgroundTasks: 1, lastActivityAt: NOW - 10_000 }, NOW)).toBe('background')
    expect(moodOf({ ...quiet, backgroundTasks: 1, isTurnRunning: true }, NOW)).toBe('running')
    expect(moodOf({ ...quiet, backgroundTasks: 1, asks: ['perm:main'] }, NOW)).toBe('waiting')
  })

  test('is done after work and sleeps after three quiet minutes', async () => {
    expect(moodOf({ ...quiet, lastActivityAt: NOW - 10_000 }, NOW)).toBe('done')
    expect(moodOf({ ...quiet, lastActivityAt: NOW - 4 * 60_000 }, NOW)).toBe('sleeping')
    expect(moodOf(quiet, NOW)).toBe('sleeping')
  })
})

describe('an answer that asks back', () => {
  test('waits when its last line ends in a question, markdown and quotes aside', async () => {
    expect(endsWithQuestion('Pronto.\n\nQuer que eu faça a varredura de outubro?')).toBe(true)
    expect(endsWithQuestion('Posso **tirar o vermelho**?**\n\n')).toBe(true)
    expect(endsWithQuestion('Qual cor você prefere: "verde?"')).toBe(true)
  })

  test('does not wait on a question in the middle or on a plain ending', async () => {
    expect(endsWithQuestion('Por que ficou verde? Achei a causa e corrigi.')).toBe(false)
    expect(endsWithQuestion('Quer saber?\n\nJá está feito.')).toBe(false)
    expect(endsWithQuestion('')).toBe(false)
  })
})

describe('where the spider goes', () => {
  const base = { now: NOW, hostSince: NOW - 60_000, dwellMs: 30_000, visited: {} }

  test('rushes to a visible session that waits for the person', async () => {
    const waiting = report({ id: 'b', mood: 'waiting' })
    const decision = decide({ ...base, self: report({}), others: [waiting] })

    expect(decision).toEqual({ kind: 'leave', target: waiting, isUrgent: true })
  })

  test('stays put while its own session waits', async () => {
    const decision = decide({ ...base, self: report({ mood: 'waiting' }), others: [report({ id: 'b', mood: 'waiting' })] })

    expect(decision.kind).toBe('stay')
  })

  test('does not walk into a tmux window the person is not looking at', async () => {
    const hidden = report({ id: 'b', mood: 'waiting', isVisible: false })
    const decision = decide({ ...base, hostSince: NOW - 1_000, self: report({}), others: [hidden] })

    expect(decision.kind).toBe('stay')
  })

  test('visits a session with news it has not seen yet', async () => {
    const finished = report({ id: 'b', mood: 'done', changedAt: NOW - 5_000 })
    const decision = decide({ ...base, self: report({}), others: [finished], visited: { b: NOW - 60_000 } })

    expect(decision).toEqual({ kind: 'leave', target: finished, isUrgent: false })
  })

  test('leaves a running session for another only after its dwell time', async () => {
    const other = report({ id: 'b' })

    expect(decide({ ...base, hostSince: NOW - 10_000, self: report({}), others: [other] }).kind).toBe('stay')
    expect(decide({ ...base, self: report({}), others: [other] }).kind).toBe('leave')
  })

  test('leaves an idle session for a running one after the short stay', async () => {
    const busy = report({ id: 'b' })
    const decision = decide({ ...base, hostSince: NOW - 10_000, self: report({ mood: 'sleeping' }), others: [busy] })

    expect(decision).toEqual({ kind: 'leave', target: busy, isUrgent: false })
  })

  test('visits the running session it saw longest ago', async () => {
    const recent = report({ id: 'b' })
    const stale = report({ id: 'c' })
    const decision = decide({ ...base, self: report({}), others: [recent, stale], visited: { b: NOW - 5_000, c: NOW - 90_000 } })

    expect(decision).toEqual({ kind: 'leave', target: stale, isUrgent: false })
  })

  test('does not wander among idle sessions', async () => {
    const idle = [report({ id: 'b', mood: 'sleeping' }), report({ id: 'c', mood: 'done', changedAt: NOW - 600_000 })]

    expect(decide({ ...base, self: report({ mood: 'sleeping' }), others: idle }).kind).toBe('stay')
    expect(decide({ ...base, self: report({}), others: idle }).kind).toBe('stay')
  })

  test('leaves a hidden pane for one on screen', async () => {
    const onScreen = report({ id: 'b' })
    const decision = decide({ ...base, hostSince: NOW, self: report({ isVisible: false }), others: [onScreen] })

    expect(decision).toEqual({ kind: 'leave', target: onScreen, isUrgent: true })
  })

  test('exits toward the pane it heads for', async () => {
    expect(edgesBetween(report({ paneLeft: 100 }), report({ paneLeft: 0 }))).toEqual({ exit: 'left', enter: 'right' })
    expect(edgesBetween(report({ paneLeft: 0 }), report({ paneLeft: 100 }))).toEqual({ exit: 'right', enter: 'left' })
  })

  test('a quiet host is replaced by the visible live session with the lowest id', async () => {
    const live = [report({ id: 'c' }), report({ id: 'a', isVisible: false }), report({ id: 'b' })]

    expect(claimant(live)?.id).toBe('b')
  })
})

describe('the walk', () => {
  test('runs to the left edge when the session waits, then waves', async () => {
    let motion = roaming({ x: 6 })
    for (let tick = 0; tick < 3; tick += 1) {
      motion = stepFrame({ motion, mood: 'waiting', limit: 60, running: 1, tick, random: () => 0.5 }).motion
    }
    const frame = stepFrame({ motion, mood: 'waiting', limit: 60, running: 1, tick: 4, random: () => 0.5 })

    expect(motion.x).toBe(0)
    expect(['waveUp', 'waveDown']).toContain(frame.pose)
  })

  test('walks out of the pane and says it has left', async () => {
    let frame = stepFrame({
      motion: roaming({ x: 50, phase: 'leaving', exit: 'right' }),
      mood: 'running',
      limit: 60,
      running: 1,
      tick: 0,
      random: () => 0.5,
    })
    for (let tick = 1; tick < 20 && !frame.hasLeft; tick += 1) {
      frame = stepFrame({ motion: frame.motion, mood: 'running', limit: 60, running: 1, tick, random: () => 0.5 })
    }

    expect(frame.hasLeft).toBe(true)
  })

  test('enters from the edge it was handed and settles near it', async () => {
    let motion = entering('left', 60)
    for (let tick = 0; tick < 10; tick += 1) {
      motion = stepFrame({ motion, mood: 'running', limit: 60, running: 1, tick, random: () => 0.5 }).motion
    }

    expect(motion.phase).toBe('roaming')
    expect(motion.x).toBeLessThan(10)
  })
})

describe('the caption', () => {
  test('tells the session it is waiting, and why', async () => {
    const self = report({ mood: 'waiting', reason: 'permissão p/ Bash' })

    expect(captionFor({ self, live: [self], isHere: true }).text).toBe('esperando você: permissão p/ Bash')
  })

  test('points to a waiting session in another tmux window', async () => {
    const self = report({})
    const hidden = report({ id: 'b', label: 'scripts@2.1', mood: 'waiting', isVisible: false })

    expect(captionFor({ self, live: [self, hidden], isHere: true }).text).toBe('esperando você em scripts@2.1')
  })

  test('counts sessions with only background work apart, in violet', async () => {
    const self = report({ id: 'a', mood: 'background', running: 0, background: 2 })
    const other = report({ id: 'b', mood: 'done', running: 0 })
    const caption = captionFor({ self, live: [self, other], isHere: true })

    expect(caption.text).toBe('segundo plano 1 · prontas 1')
    expect(caption.mood).toBe('background')
  })

  test('says where the spider is in the sessions it is not in', async () => {
    const self = report({ running: 0, mood: 'done', done: 1 })
    const caption = captionFor({ self, live: [self], isHere: false, hostLabel: 'scripts@2.1' })

    expect(caption.text).toBe('aranha em scripts@2.1 · prontas 1')
  })

  test('counts each session once by its mood, a sleeping one as ready', async () => {
    const self = report({ id: 'a', mood: 'running', running: 4 })
    const live = [
      self,
      report({ id: 'b', mood: 'done', running: 0, done: 3 }),
      report({ id: 'c', mood: 'sleeping', running: 0 }),
      report({ id: 'd', mood: 'done', running: 0, done: 1 }),
    ]

    expect(captionFor({ self, live, isHere: true }).text).toBe('rodando 1 · prontas 3')
  })
})

const BAND = {
  plugin: 'spider',
  component: 'AbovePrompt',
  props: {
    hasSurvey: false,
    isCollapsed: false,
    isWorking: true,
    maxRows: 10,
    bodyColumns: 60,
    scroll: { offset: 0, bodyRows: 10 },
    view: {},
  },
} as const

// The test's hook sits beneath the plugin and stands for the host's own band.
test('the band leaves the host band untouched while the spider has nothing to show', async ($, on) => {
  on('ui.render', { component: 'AbovePrompt' }, ($, e) => {
    const { Box, Text } = $.ui.resolve(e)

    return h(Box, { key: 'host' }, h(Text, {}, 'host band')) as RenderElement
  })
  for (const surface of ['terminal', 'desktop'] as const) {
    const ui = await $.ui.mount({ ...BAND, surface })

    expect(await ui.find({ type: 'Text', text: 'host band' })).toBeDefined()
    expect(await ui.find({ type: 'Text', text: /╢/ })).toBeUndefined()
    await ui.unmount()
  }
})

describe('where the session runs', () => {
  const none = { isTmux: false, isHerdrTui: false, isHerdr: false, termProgram: undefined }

  test('a plain terminal window is wsl', () => {
    expect(hostOf(none)).toBe('wsl')
  })

  test("VS Code's integrated terminal is vscode", () => {
    expect(hostOf({ ...none, termProgram: 'vscode' })).toBe('vscode')
  })

  test('a multiplexer wins over the app around it', () => {
    expect(hostOf({ ...none, isTmux: true, termProgram: 'vscode' })).toBe('tmux')
    expect(hostOf({ ...none, isHerdrTui: true, termProgram: 'vscode' })).toBe('herdr-tui')
    expect(hostOf({ ...none, isHerdr: true, termProgram: 'vscode' })).toBe('herdr')
  })

  test('another terminal program is still a plain window', () => {
    expect(hostOf({ ...none, termProgram: 'WezTerm' })).toBe('wsl')
  })
})
