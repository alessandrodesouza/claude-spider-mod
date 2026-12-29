import type { EngineInterface } from 'claude-code'

// Where a session sits inside the herdr TUI (`herdr`, the terminal multiplexer). Herdr reports each tab's
// panes in cells of its pane area; the area sits right of the workspace sidebar and under the one-row tab
// bar, in a terminal window the overlay finds like tmux's. So a pane maps onto the window like a tmux one.

export type TuiPlace = {
  where: string
  paneLeft: number
  paneTop: number
  paneWidth: number
  paneHeight: number
  windowWidth: number
  windowHeight: number
  isVisible: boolean
  // Where to go while the pane is hidden, in cells of the window: its tab, or its workspace in the sidebar.
  tabCell: { col: number; row: number } | undefined
}

type Rect = { x: number; y: number; width: number; height: number }
type Layout = { tab_id: string; workspace_id: string; zoomed?: boolean; focused_pane_id?: string; area: Rect; panes: { pane_id: string; rect: Rect }[] }
type Snapshot = {
  focused_workspace_id?: string
  layouts?: Layout[]
  panes?: { pane_id: string; tab_id: string; workspace_id: string; cwd?: string }[]
  tabs?: { tab_id: string; workspace_id: string; label?: string; number?: number }[]
  workspaces?: { workspace_id: string; label?: string; active_tab_id?: string }[]
}

// The size of the terminal the herdr client draws in: the first client with a terminal.
const CLIENT_SIZE = "for t in $(ps -C herdr -o tty= | grep -v '?'); do stty -F /dev/$t size 2>/dev/null && break; done"

const parseJson = <T>(text: string): T | undefined => {
  try {
    return JSON.parse(text) as T
  } catch {
    return undefined
  }
}

async function run($: EngineInterface, argv: string[]): Promise<string | undefined> {
  const ran = await $.process.run(argv, { timeoutMs: 3_000 }).catch(() => undefined)

  return ran === undefined || ran.exitCode !== 0 ? undefined : ran.stdout
}

/** The sidebar lists each workspace on a row, plus one for its git branch when it has one. */
async function workspaceRow($: EngineInterface, snapshot: Snapshot, workspace: string): Promise<number> {
  let row = 2
  for (const item of snapshot.workspaces ?? []) {
    if (item.workspace_id === workspace) return row
    const cwd = (snapshot.panes ?? []).find(pane => pane.workspace_id === item.workspace_id)?.cwd
    const branch = cwd === undefined ? undefined : await run($, ['git', '-C', cwd, 'rev-parse', '--abbrev-ref', 'HEAD'])
    row += branch === undefined || branch.trim() === '' ? 1 : 2
  }

  return row
}

export async function readHerdrTui($: EngineInterface, paneId: string): Promise<TuiPlace | undefined> {
  const snapshot = parseJson<{ result?: { snapshot?: Snapshot } }>((await run($, ['herdr', 'api', 'snapshot'])) ?? '')?.result
    ?.snapshot
  const size = (await run($, ['sh', '-c', CLIENT_SIZE]))?.trim().split(/\s+/).map(Number)
  if (snapshot === undefined || size === undefined || size.length < 2) return undefined
  const [rows = 0, cols = 0] = size
  const self = (snapshot.panes ?? []).find(pane => pane.pane_id === paneId)
  const layout = (snapshot.layouts ?? []).find(item => item.tab_id === self?.tab_id)
  const rect = layout?.panes.find(pane => pane.pane_id === paneId)?.rect
  if (self === undefined || layout === undefined || rect === undefined || rows === 0 || cols === 0) return undefined
  const workspace = (snapshot.workspaces ?? []).find(item => item.workspace_id === self.workspace_id)
  const tabs = (snapshot.tabs ?? []).filter(tab => tab.workspace_id === self.workspace_id)
  const tab = tabs.find(item => item.tab_id === self.tab_id)
  const sidebar = cols - layout.area.width
  const tabBar = rows - layout.area.height
  const isZoomedAway = layout.zoomed === true && layout.focused_pane_id !== paneId
  const shown = layout.zoomed === true && !isZoomedAway ? layout.area : rect
  const isSpaceShown = snapshot.focused_workspace_id === self.workspace_id
  const isTabShown = isSpaceShown && workspace?.active_tab_id === self.tab_id
  let tabCell: TuiPlace['tabCell']
  if (!isSpaceShown) tabCell = { col: 3, row: await workspaceRow($, snapshot, self.workspace_id) }
  else if (!isTabShown) {
    // Each tab is a padded label, at least 8 columns wide, with a gap after it.
    let col = sidebar + 1
    for (const item of tabs) {
      const width = Math.max(8, (item.label ?? String(item.number ?? '')).length + 6)
      if (item.tab_id === self.tab_id) {
        tabCell = { col: col + width / 2, row: 0 }
        break
      }
      col += width + 1
    }
  }

  return {
    where: `${workspace?.label ?? ''}/${tab?.label ?? tab?.number ?? ''}`,
    paneLeft: sidebar + shown.x,
    paneTop: tabBar + shown.y,
    paneWidth: shown.width,
    paneHeight: shown.height,
    windowWidth: cols,
    windowHeight: rows,
    isVisible: isTabShown && !isZoomedAway,
    tabCell,
  }
}
