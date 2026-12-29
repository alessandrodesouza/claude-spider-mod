import type { EngineInterface } from 'claude-code'

// Where a herdr session sits on the Windows screen. Herdr draws its window from a layout file (sidebars,
// tab bar, the block that shows the active tab) and each tab splits into panes by a tree the core keeps;
// neither says where things land in pixels, so this lays both out the way the app does.

export type Rect = { left: number; top: number; width: number; height: number }
export type HerdrPlace = {
  where: string
  // The terminal's text area, in screen pixels; only while its tab is the one on screen.
  screen: Rect | undefined
  // Its tab's label in the tab bar, in screen pixels: where to go when the tab is not on screen.
  tabSpot: { x: number; y: number } | undefined
  cols: number
  rows: number
  isVisible: boolean
}

type Size = { px?: number; weight?: number }
export type LayoutNode = {
  id?: string
  type?: string
  children?: LayoutNode[]
  content?: { tab?: string; mod?: string; pane?: PaneLook }
  size?: Size
  hidden?: boolean
  active?: string
  padding?: number
  gap?: number
}
export type PaneLook = {
  gap?: number
  border?: { width?: number }
  header?: { height?: number; position?: string; reveal?: string }
  lone?: boolean
}
type Override = { hidden?: boolean; size?: Size; active?: string }
export type LayoutRoot = LayoutNode & { divider?: { width?: number }; terminal_padding?: number[] }

export type TabNode = { id?: string; type?: string; children?: TabNode[]; content?: { terminal?: string } }
type DocTab = { id: string; name?: string; root?: TabNode }
type DocSpace = { id: string; tabs?: DocTab[] }
type CoreTerminal = {
  address: string
  cols?: number
  rows?: number
  labels?: Record<string, string>
  status?: { state?: string } | null
}
type View = { active?: string; spaces?: Record<string, string>; tabs?: Record<string, { zoomed?: string | null }> }

const isShown = (node: LayoutNode, overrides: Record<string, Override>) =>
  !(overrides[node.id ?? '']?.hidden ?? node.hidden ?? false)

/** Every block of the app's layout, with its rectangle, as a row/column/stack flex of px and weights. */
export function placeLayout(root: LayoutRoot, overrides: Record<string, Override>, frame: Rect): { node: LayoutNode; rect: Rect }[] {
  const divider = root.divider?.width ?? 0
  const placed: { node: LayoutNode; rect: Rect }[] = []
  const visit = (node: LayoutNode, rect: Rect) => {
    placed.push({ node, rect })
    const pad = node.padding ?? 0
    const inner = { left: rect.left + pad, top: rect.top + pad, width: rect.width - 2 * pad, height: rect.height - 2 * pad }
    const kids = (node.children ?? []).filter(child => isShown(child, overrides))
    if (node.type === 'stack') {
      const active = overrides[node.id ?? '']?.active ?? node.active
      const shown = kids.find(child => child.id === active) ?? kids[0]
      if (shown !== undefined) visit(shown, inner)
      return
    }
    if (node.type !== 'row' && node.type !== 'column') return
    const isRow = node.type === 'row'
    const between = node.gap ?? divider
    const length = (isRow ? inner.width : inner.height) - between * Math.max(0, kids.length - 1)
    const sizes = kids.map(child => overrides[child.id ?? '']?.size ?? child.size ?? {})
    const fixed = sizes.reduce((sum, size) => sum + (size.px ?? 0), 0)
    const weights = sizes.reduce((sum, size) => sum + (size.px === undefined ? (size.weight ?? 1) : 0), 0)
    let at = isRow ? inner.left : inner.top
    kids.forEach((child, i) => {
      const size = sizes[i] ?? {}
      const span = size.px ?? (weights > 0 ? (Math.max(0, length - fixed) * (size.weight ?? 1)) / weights : 0)
      visit(
        child,
        isRow
          ? { left: at, top: inner.top, width: span, height: inner.height }
          : { left: inner.left, top: at, width: inner.width, height: span },
      )
      at += span + between
    })
  }
  visit(root, frame)

  return placed
}

const cellsOf = (node: TabNode, sizes: Map<string, { cols: number; rows: number }>): { cols: number; rows: number } => {
  const terminal = node.content?.terminal
  if (terminal !== undefined) return sizes.get(terminal) ?? { cols: 80, rows: 24 }
  const kids = (node.children ?? []).map(child => cellsOf(child, sizes))
  if (node.type === 'column')
    return { cols: Math.max(1, ...kids.map(kid => kid.cols)), rows: kids.reduce((sum, kid) => sum + kid.rows, 0) || 1 }

  return { cols: kids.reduce((sum, kid) => sum + kid.cols, 0) || 1, rows: Math.max(1, ...kids.map(kid => kid.rows)) }
}

/** Each pane of a tab in the tab's block: splits share the room by how many cells each side holds. */
export function placePanes(
  root: TabNode,
  sizes: Map<string, { cols: number; rows: number }>,
  area: Rect,
  gap: number,
): Map<string, Rect> {
  const placed = new Map<string, Rect>()
  const visit = (node: TabNode, rect: Rect) => {
    const terminal = node.content?.terminal
    if (terminal !== undefined) {
      placed.set(terminal, rect)
      return
    }
    const kids = node.children ?? []
    const isRow = node.type !== 'column'
    const cells = kids.map(kid => cellsOf(kid, sizes))
    const total = cells.reduce((sum, cell) => sum + (isRow ? cell.cols : cell.rows), 0) || 1
    const length = (isRow ? rect.width : rect.height) - gap * Math.max(0, kids.length - 1)
    let at = isRow ? rect.left : rect.top
    kids.forEach((kid, i) => {
      const cell = cells[i] ?? { cols: 1, rows: 1 }
      const span = (length * (isRow ? cell.cols : cell.rows)) / total
      visit(
        kid,
        isRow
          ? { left: at, top: rect.top, width: span, height: rect.height }
          : { left: rect.left, top: at, width: rect.width, height: span },
      )
      at += span + gap
    })
  }
  visit(root, area)

  return placed
}

/** A pane's terminal text inside its frame: less the border, the header and the terminal's padding. */
export function textArea(pane: Rect, look: PaneLook, isFramed: boolean, padding: number[]): Rect {
  const border = isFramed ? (look.border?.width ?? 0) : 0
  const header = isFramed && (look.header?.reveal ?? 'always') === 'always' ? (look.header?.height ?? 0) : 0
  const isTop = (look.header?.position ?? 'top') === 'top'
  const [padX = 0, padY = 0] = padding

  return {
    left: pane.left + border + padX,
    top: pane.top + border + (isTop ? header : 0) + padY,
    width: Math.max(1, pane.width - 2 * border - 2 * padX),
    height: Math.max(1, pane.height - 2 * border - header - 2 * padY),
  }
}

const URGENCY: Record<string, number> = { blocked: 3, done: 2, working: 1 }

/** The middle of each tab's label, as the tabs mod draws them: padding, icon, name, status, close. */
export function tabCenters(
  bar: Rect,
  tabs: { id: string; label: string; status: string; isActive: boolean }[],
): Map<string, { x: number; y: number }> {
  const centers = new Map<string, { x: number; y: number }>()
  let at = bar.left + 10
  tabs.forEach(tab => {
    const text = Math.min(170, tab.label.length * 7)
    const status = tab.status === 'working' ? 19 : tab.status === 'blocked' || tab.status === 'done' ? 13 : 0
    const width = 2 + 20 + 14 + 7 + text + status + (tab.isActive ? 19 : 0)
    centers.set(tab.id, { x: at + width / 2, y: bar.top + bar.height / 2 })
    at += width + 3
  })

  return centers
}

const parseJson = <T>(text: string): T | undefined => {
  try {
    return JSON.parse(text) as T
  } catch {
    return undefined
  }
}

async function readJson<T>($: EngineInterface, path: string): Promise<T | undefined> {
  return parseJson<T>(await $.fs.read(path).catch(() => ''))
}

async function askCore($: EngineInterface): Promise<{ spaces: DocSpace[]; terminals: CoreTerminal[] } | undefined> {
  const calls = [
    { jsonrpc: '2.0', id: 1, method: 'doc.get', params: { name: 'herdr-app' } },
    { jsonrpc: '2.0', id: 2, method: 'terminal.list', params: {} },
  ]
  const stdin = `${calls.map(call => JSON.stringify(call)).join('\n')}\n`
  const ran = await $.process.run(['hc', 'connect'], { stdin, timeoutMs: 3_000 }).catch(() => undefined)
  if (ran === undefined || ran.exitCode !== 0) return undefined
  const answers = ran.stdout
    .split('\n')
    .map(line => parseJson<{ id?: number; result?: Record<string, unknown> }>(line))
  const doc = answers.find(answer => answer?.id === 1)?.result?.value as { spaces?: DocSpace[] } | undefined
  const list = answers.find(answer => answer?.id === 2)?.result?.terminals as CoreTerminal[] | undefined

  return { spaces: doc?.spaces ?? [], terminals: list ?? [] }
}

const statusOf = (tab: DocTab, terminals: CoreTerminal[]) =>
  terminals
    .filter(terminal => terminal.labels?.['herdr.tab'] === tab.id)
    .map(terminal => terminal.status?.state ?? 'idle')
    .reduce((most, state) => ((URGENCY[state] ?? 0) > (URGENCY[most] ?? 0) ? state : most), 'idle')

/**
 * Lays this terminal out on screen. `window` is the herdr window in screen pixels, as the overlay found
 * it; without it the place is known but not where it is.
 */
export async function readHerdr(
  $: EngineInterface,
  appHome: string,
  terminal: string,
  window: Rect | undefined,
): Promise<HerdrPlace | undefined> {
  const core = await askCore($)
  if (core === undefined) return undefined
  const self = core.terminals.find(item => item.address === terminal)
  const space = core.spaces.find(item => (item.tabs ?? []).some(tab => tab.id === self?.labels?.['herdr.tab']))
  const tabs = space?.tabs ?? []
  const tabIndex = tabs.findIndex(tab => tab.id === self?.labels?.['herdr.tab'])
  const tab = tabs[tabIndex]
  if (self === undefined || space === undefined || tab === undefined) return undefined
  const labelOf = (item: DocTab, i: number) => (item.name !== undefined && item.name !== '' ? item.name : String(i + 1))
  const view = await readJson<View>($, `${appHome}/view.json`)
  const isSpaceShown = view?.active === space.id
  const shownTab = view?.spaces?.[space.id] ?? tabs[0]?.id
  const zoomed = view?.tabs?.[tab.id]?.zoomed ?? null
  const isOnScreen = isSpaceShown && shownTab === tab.id
  const place: HerdrPlace = {
    where: labelOf(tab, tabIndex),
    screen: undefined,
    tabSpot: undefined,
    cols: self.cols ?? 80,
    rows: self.rows ?? 24,
    isVisible: isOnScreen,
  }
  if (window === undefined) return place
  const shared = await readJson<{ layout?: string }>($, `${appHome}/shared.json`)
  const name = shared?.layout ?? 'main'
  const state = await readJson<{ nodes?: Record<string, Override>; file?: LayoutRoot }>($, `${appHome}/layouts/.state/${name}.json`)
  const layout = (await readJson<LayoutRoot>($, `${appHome}/layouts/${name}.json`)) ?? state?.file
  if (layout === undefined) return place
  const settings = await readJson<{ zoom?: number }>($, `${appHome}/settings.json`)
  const zoom = settings?.zoom ?? 1
  const blocks = placeLayout(layout, state?.nodes ?? {}, {
    left: 0,
    top: 0,
    width: window.width / zoom,
    height: window.height / zoom,
  })
  const toScreen = (rect: Rect): Rect => ({
    left: window.left + rect.left * zoom,
    top: window.top + rect.top * zoom,
    width: rect.width * zoom,
    height: rect.height * zoom,
  })
  const bar = blocks.find(block => block.node.content?.mod === 'tabs')
  if (bar !== undefined && isSpaceShown && !isOnScreen) {
    const labels = tabs.map((item, i) => ({
      id: item.id,
      label: labelOf(item, i),
      status: statusOf(item, core.terminals),
      isActive: item.id === shownTab,
    }))
    const center = tabCenters(bar.rect, labels).get(tab.id)
    if (center !== undefined) place.tabSpot = { x: window.left + center.x * zoom, y: window.top + center.y * zoom }
  }
  const main = blocks.find(block => block.node.content?.tab === 'active')
  if (!isOnScreen || main === undefined || tab.root === undefined) return place
  const look = main.node.content?.pane ?? {}
  const sizes = new Map(core.terminals.map(item => [item.address, { cols: item.cols ?? 80, rows: item.rows ?? 24 }]))
  const panes = placePanes(tab.root, sizes, main.rect, look.gap ?? 0)
  const isZoomedAway = zoomed !== null && zoomed !== undefined && !findPane(tab.root, zoomed, terminal)
  if (isZoomedAway) {
    place.isVisible = false
    return place
  }
  const isAlone = panes.size === 1 || (zoomed !== null && zoomed !== undefined)
  const pane = isAlone ? main.rect : panes.get(terminal)
  if (pane === undefined) return place
  const isFramed = !isAlone || (look.lone ?? false)
  place.screen = toScreen(textArea(pane, look, isFramed, layout.terminal_padding ?? []))

  return place
}

// Whether the zoomed pane is this terminal's.
const findPane = (node: TabNode, paneId: string, terminal: string): boolean =>
  node.id === paneId ? node.content?.terminal === terminal : (node.children ?? []).some(child => findPane(child, paneId, terminal))
