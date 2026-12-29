/** How one Claude session (or the whole set of them) is doing, as the spider shows it. */
export type SpiderMood = 'running' | 'background' | 'waiting' | 'done' | 'failed' | 'sleeping'

/** Where the spider walks: the whole monitor (a Windows overlay) or each session's band. */
export type SpiderPlace = 'tela' | 'terminal'
// Who walks the screen: the chip spider, the realistic 3D spider, the Claude Code mascot or the 3D mascot.
export type SpiderForm = 'aranha' | 'aranha3d' | 'aranha3d-2' | 'mascote' | 'mascote3d' | 'r2d2'

/** What the session runs inside, which decides how to find its pane on screen: herdr is the app, herdr-tui the terminal one. */
export type SpiderHost = 'tmux' | 'herdr' | 'herdr-tui' | 'vscode' | 'wsl'

/** The spider's legs, one pose per animation frame. */
export type SpiderPose = 'walkA' | 'walkB' | 'stand' | 'waveUp' | 'waveDown' | 'sleep'

/** What one session publishes in the shared folder so the others can see it. */
export type SessionReport = {
  id: string
  label: string
  mood: SpiderMood
  reason?: string
  running: number
  /** Work left running in the background: agents, shells, monitors. */
  background?: number
  waiting: number
  done: number
  failed: number
  paneLeft?: number
  paneTop?: number
  paneWidth?: number
  paneHeight?: number
  windowWidth?: number
  windowHeight?: number
  isVisible: boolean
  /** Where the session runs: a tmux pane, a herdr pane, or a plain terminal window. */
  host?: SpiderHost
  /** The pane's text area in screen pixels, when the host says where it is (herdr). */
  screen?: { left: number; top: number; width: number; height: number }
  /** VS Code: the session's folder, which the title of its VS Code window carries, to tell its window from others. */
  windowTitle?: string
  /** Its tab's label in screen pixels, while the tab is not the one on screen (herdr). */
  tabSpot?: { x: number; y: number }
  /** The same, in cells of the terminal window, while the tab is not the one on screen (herdr TUI). */
  tabCell?: { col: number; row: number }
  changedAt: number
  heartbeatAt: number
  /** The account's rate-limit windows (`five_hour`, `seven_day`) as this session last read them. */
  limits?: UsageLimit[]
  /** When this session read them; the freshest report wins. */
  limitsAt?: number
  isGone?: boolean
}

/** One rate-limit window: how much of it is used, 0 to 100. */
export type UsageLimit = { kind: string; percentUsed: number; resetsAt?: string }

/** Where the one spider is: the session hosting it and how it entered. */
export type World = {
  host: string
  enterFrom: 'left' | 'right'
  since: number
  hostBeatAt: number
  visited: Record<string, number>
}

/** Everything the band draws, already decided by the timers. */
export type Scene = {
  isHere: boolean
  x: number
  pose: SpiderPose
  eyes: string
  mood: SpiderMood
  extra: string
  caption: string
  captionMood: SpiderMood
}

declare module 'claude-code' {
  interface PluginState {
    spider: { isOn: boolean; place: SpiderPlace; form: SpiderForm; multi: boolean; scene: Scene; instanceId: string }
  }
}
