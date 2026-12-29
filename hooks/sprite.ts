import type { Scene, SpiderMood, SpiderPose } from '../types'

// One row, eight cells: a chip body (╢ ╟ are its pins) between two pairs of legs.
export const SPRITE_WIDTH = 8

const LEGS: Record<SpiderPose, readonly [string, string]> = {
  walkA: ['╱╲', '╱╲'],
  walkB: ['╲╱', '╲╱'],
  stand: ['╱╱', '╲╲'],
  waveUp: ['╲╲', '╱╱'],
  waveDown: ['╱╱', '╲╲'],
  sleep: ['──', '──'],
}

export const EYES: Record<SpiderMood, string> = {
  running: '●●',
  background: '○○',
  waiting: '??',
  done: '^^',
  failed: '××',
  sleeping: '--',
}

// Colors to read at a glance: idle green (done or asleep), working in the Claude mascot's terracotta, only background work (agents, shells) violet, waiting for you amber; red only flashes a failure.
export const MOOD_COLOR: Record<SpiderMood, string> = {
  running: '#d77757',
  background: '#af87ff',
  waiting: '#ffaf00',
  done: '#5fd75f',
  failed: '#ff5f5f',
  sleeping: '#5fd75f',
}

type CellRole = 'leg' | 'body' | 'eye' | 'extra'
type Cell = { ch: string; role: CellRole }

/** A stretch of the row drawn with one style; `color` absent means a bare, unpainted gap. */
export type Run = { text: string; color?: string; isDim?: boolean; isBold?: boolean }

export const spriteCells = (pose: SpiderPose, eyes: string): Cell[] => {
  const [left, right] = LEGS[pose]
  const legs = (text: string) => [...text].map(ch => ({ ch, role: 'leg' as const }))
  const eyeCells = [...eyes.padEnd(2).slice(0, 2)].map(ch => ({ ch, role: 'eye' as const }))

  return [
    ...legs(left),
    { ch: '╢', role: 'body' },
    ...eyeCells,
    { ch: '╟', role: 'body' },
    ...legs(right),
  ]
}

// Legs stay dim so the spider reads as see-through; only an alert paints them solid.
const styleOf = (role: CellRole, mood: SpiderMood): Omit<Run, 'text'> => {
  const color = MOOD_COLOR[mood]
  const isAlert = mood === 'waiting' || mood === 'failed'
  if (role === 'leg') return { color, isDim: !isAlert }
  if (role === 'extra') return { color, isDim: true }

  return { color, isBold: true }
}

const sameStyle = (a: Omit<Run, 'text'>, b: Omit<Run, 'text'>) =>
  a.color === b.color && a.isDim === b.isDim && a.isBold === b.isBold

const clip = (text: string, room: number) =>
  text.length <= room ? text : room <= 1 ? text.slice(0, room) : `${text.slice(0, room - 1)}…`

/**
 * Lays the scene on one row of `columns` cells: the spider at `x` (cut where it is half
 * off the edge, entering or leaving) and the caption flush right. Gaps stay unpainted.
 */
export const composeRow = (scene: Scene, columns: number): Run[] => {
  const width = Math.max(1, columns)
  const cells: (Omit<Run, 'text'> & { ch: string })[] = Array.from({ length: width }, () => ({ ch: ' ' }))
  const caption = clip(scene.caption, Math.max(0, Math.floor(width * 0.6)))
  const captionStart = width - caption.length
  const captionStyle = { color: MOOD_COLOR[scene.captionMood], isDim: scene.captionMood !== 'waiting' }
  ;[...caption].forEach((ch, index) => {
    cells[captionStart + index] = { ch, ...captionStyle }
  })

  if (scene.isHere) {
    const sprite = [
      ...spriteCells(scene.pose, scene.eyes),
      ...[...scene.extra].map(ch => ({ ch, role: 'extra' as const })),
    ]
    const left = Math.round(scene.x)
    sprite.forEach((cell, index) => {
      const column = left + index
      if (column < 0 || column >= captionStart - 1) return
      cells[column] = { ch: cell.ch, ...styleOf(cell.role, scene.mood) }
    })
  }

  return cells.reduce<Run[]>((runs, cell) => {
    const { ch, ...style } = cell
    const last = runs[runs.length - 1]
    if (last !== undefined && sameStyle(last, style)) {
      last.text += ch
      return runs
    }
    runs.push({ text: ch, ...style })
    return runs
  }, [])
}

/** How far the spider may walk: the row less the caption, a gap and its own width. */
export const walkLimit = (columns: number, caption: string) => {
  const captionWidth = Math.min(caption.length, Math.floor(Math.max(1, columns) * 0.6))

  return Math.max(0, columns - captionWidth - 2 - SPRITE_WIDTH)
}
