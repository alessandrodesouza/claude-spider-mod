# Aranha-chip solta no monitor: janela sem fundo, sempre por cima, que deixa o clique passar.
# Um chip (corpo, encaixe, LEDs como olhos) cujos pinos viram oito patas articuladas.
# Lê o estado que as sessões do Claude gravam em ~/.claude/spider/ (via \\wsl.localhost) e
# anda pelos painéis tmux das sessões em andamento, uma de cada vez; quando uma sessão espera você,
# vai até o painel dela no terminal.
# Com -Follow, é uma figura extra do modo "uma por sessão": segue só aquela sessão e some quando ela para de rodar.
param([Parameter(Mandatory = $true)][string]$StateDir, [string]$Follow = '')

$ErrorActionPreference = 'Stop'
$logPath = Join-Path $env:TEMP 'claude-spider-overlay.log'
function Write-Log([string]$text) {
  try { Add-Content -LiteralPath $logPath -Value "$(Get-Date -Format o) $text" } catch { }
}

Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase

# Uma aranha só (e uma figura extra por sessão): a segunda instância sai na hora.
$isFirst = $false
$mutexName = if ($Follow -ne '') { 'Local\ClaudeSpiderOverlay-' + ($Follow -replace '[^A-Za-z0-9_-]', '_') } else { 'Local\ClaudeSpiderOverlay' }
$mutex = New-Object System.Threading.Mutex($true, $mutexName, [ref]$isFirst)
if (-not $isFirst) { exit 0 }

Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class SpiderNative {
  [StructLayout(LayoutKind.Sequential)]
  public struct RECT { public int Left; public int Top; public int Right; public int Bottom; }
  [StructLayout(LayoutKind.Sequential)]
  public struct POINT { public int X; public int Y; }
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT point);
  [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int index);
  [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int index, int value);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
  [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
  // Leva a janela ao topo da faixa "sempre por cima", sem mover, redimensionar nem tomar o foco.
  public static void RaiseTopmost(IntPtr hWnd) { SetWindowPos(hWnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); }
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder name, int size);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr hWnd, System.Text.StringBuilder text, int size);
  delegate bool EnumProc(IntPtr hWnd, IntPtr data);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr data);
  // Janelas do Windows Terminal visíveis e não minimizadas, da mais à frente para a mais atrás.
  public static System.Collections.Generic.List<IntPtr> TerminalWindows() {
    var found = new System.Collections.Generic.List<IntPtr>();
    EnumWindows((hWnd, data) => {
      var name = new System.Text.StringBuilder(64);
      GetClassName(hWnd, name, name.Capacity);
      if (name.ToString() == "CASCADIA_HOSTING_WINDOW_CLASS" && IsWindowVisible(hWnd) && !IsIconic(hWnd)) found.Add(hWnd);
      return true;
    }, IntPtr.Zero);
    return found;
  }
  // A janela do herdr (no WSLg, título "Herdr (distro)"), visível e não minimizada; zero se não houver.
  public static IntPtr HerdrWindow() {
    var found = IntPtr.Zero;
    EnumWindows((hWnd, data) => {
      if (!IsWindowVisible(hWnd) || IsIconic(hWnd) || !TitleOf(hWnd).StartsWith("Herdr")) return true;
      found = hWnd;
      return false;
    }, IntPtr.Zero);
    return found;
  }
  public static string TitleOf(IntPtr hWnd) {
    var text = new System.Text.StringBuilder(256);
    GetWindowText(hWnd, text, text.Capacity);
    return text.ToString();
  }
}
'@

# Um fio de seda: uma corrente de pontos (Verlet) presa nas duas pontas, que só resiste a esticar; solta,
# cai com o peso, ondula com a brisa e vibra quando é puxada.
$wpfAssemblies = @([System.Windows.Point].Assembly.Location, [System.Windows.Media.PointCollection].Assembly.Location)
Add-Type -ReferencedAssemblies $wpfAssemblies -TypeDefinition @'
using System;
using System.Windows;
using System.Windows.Media;
public class SilkRope {
  readonly int n;
  readonly double[] x, y, px, py;
  public SilkRope(int count, double startX, double startY) {
    n = count; x = new double[n]; y = new double[n]; px = new double[n]; py = new double[n];
    for (int i = 0; i < n; i++) { x[i] = px[i] = startX; y[i] = py[i] = startY; }
  }
  public void Step(double ax, double ay, double bx, double by, double length, double time, double gravity, double wind, int substeps) {
    double seg = length / (n - 1);
    for (int s = 0; s < substeps; s++) {
      double t = time + s * 0.025;
      for (int i = 1; i < n - 1; i++) {
        double along = (double)i / (n - 1);
        double vx = (x[i] - px[i]) * 0.965, vy = (y[i] - py[i]) * 0.965;
        px[i] = x[i]; py[i] = y[i];
        double gust = Math.Sin(t * 0.9 + along * 2.3) * 0.7 + Math.Sin(t * 2.6 + i * 0.55) * 0.3;
        x[i] += vx + wind * gust;
        y[i] += vy + gravity + wind * 0.3 * Math.Cos(t * 1.7 + i * 0.4);
      }
      x[0] = ax; y[0] = ay; x[n - 1] = bx; y[n - 1] = by;
      for (int k = 0; k < 16; k++) {
        for (int i = 0; i < n - 1; i++) {
          double dx = x[i + 1] - x[i], dy = y[i + 1] - y[i];
          double d = Math.Sqrt(dx * dx + dy * dy);
          if (d <= seg || d < 1e-6) continue;
          bool pinA = i == 0, pinB = i + 1 == n - 1;
          double wa = pinA ? 0 : (pinB ? 1 : 0.5), wb = pinB ? 0 : (pinA ? 1 : 0.5);
          double f = (d - seg) / d;
          x[i] += dx * f * wa; y[i] += dy * f * wa;
          x[i + 1] -= dx * f * wb; y[i + 1] -= dy * f * wb;
        }
      }
    }
  }
  // Os pontos do fio; com torção, uma segunda fibra que se enrola em volta da primeira.
  public PointCollection Points(double twist, double time, double phase) {
    var points = new PointCollection(n);
    for (int i = 0; i < n; i++) {
      int a = Math.Max(0, i - 1), b = Math.Min(n - 1, i + 1);
      double tx = x[b] - x[a], ty = y[b] - y[a];
      double len = Math.Sqrt(tx * tx + ty * ty);
      double nx = len > 1e-6 ? -ty / len : 0, ny = len > 1e-6 ? tx / len : 0;
      double along = (double)i / (n - 1);
      double off = twist * Math.Sin(along * Math.PI * 7 + time * 2.4 + phase) * Math.Sin(along * Math.PI);
      points.Add(new Point(x[i] + nx * off, y[i] + ny * off));
    }
    points.Freeze();
    return points;
  }
}
'@

# Cores: parado verde (pronta ou dormindo), processando na terracota do mascote do Claude, só trabalho em segundo plano
# (agentes, comandos shell, monitores) violeta, esperando você âmbar; o vermelho só pisca numa falha.
$Colors = @{ running = '#d77757'; background = '#af87ff'; waiting = '#ffaf00'; done = '#5fd75f'; failed = '#ff5f5f'; sleeping = '#5fd75f' }
$Opacity = @{ running = 0.88; background = 0.88; waiting = 1.0; done = 0.85; failed = 0.95; sleeping = 0.85 }
$Rank = @{ sleeping = 0; done = 1; background = 2; running = 3; failed = 4; waiting = 5 }

$TICK_MS = 50
$SYNC_EVERY_TICKS = 20
$QUIT_AFTER_MS = 120000
# Chance de uma figura extra vir como a outra aranha 3D.
$ALT_FORM_PERCENT = 15
# Quando uma sessão começa (ou recomeça) a processar, a aranha corre até o painel dela e passeia
# lá por este tempo; depois volta a andar pela tela toda até a próxima sessão começar.
$VISIT_MIN_MS = 60000
$VISIT_SPREAD_MS = 30000
# Numa sessão escondida, só uns segundos no nome dela; e as figuras extras voltam à sua sessão de tempos em tempos.
$HIDDEN_VISIT_MS = 10000
$REVISIT_EVERY_MS = 40000
$REVISIT_SPREAD_MS = 30000
$RUSH_SPEED = 11
$GREET_TICKS = 24
# Linhas no pé de cada painel (caixa de digitação e rodapé) onde a aranha não para.
$INPUT_ROWS = 7
# Só a caixa de digitação, o rodapé e a linha de status, em linhas; e o espaço da legenda sob a figura.
$INPUT_BOX_ROWS = 5
$CAPTION_ROOM_DIP = 24
# Com o mouse em cima, a aranha (e a teia) somem até o mouse andar este tanto (em DIPs).
$MOUSE_MOVE_DIP = 6.0
# De tempos em tempos a aranha mostra quanto da janela de 5h e da semana você já usou.
$USAGE_EVERY_MS = 60000
$USAGE_SHOW_MS = 5000
# Ao mostrar o uso, a aranha fica parada este tempo, para dar para ler.
$USAGE_HOLD_MS = 5000
# Uso alto ao mostrar: um bip quando a janela de 5h, a semana ou as duas passam disto.
$USAGE_ALERT_PERCENT = 90
$BEEP_GAP_MS = 260
# Com o uso alto, o bip toca só em uma a cada tantas vezes que o painel aparece (a primeira apita).
$BEEP_EVERY_ROUNDS = 3
# Dormindo há mais que isto, o bip do uso alto fica mudo; volta quando ela acorda.
$BEEP_QUIET_AFTER_MS = 600000
$USAGE_FIRST_MS = 15000
$USAGE_BAR_WIDTH = 64.0
$USAGE_KINDS = [ordered]@{ five_hour = 'janela'; seven_day = 'semana' }
# Dormindo há este tempo, entra em soneca: o uso fica à mostra e para de ser consultado até ela acordar.
$SNOOZE_AFTER_MS = 300000
# Ao chegar numa sessão, ela para nesta faixa logo acima da caixa de digitação, perto de onde você digita...
$PROMPT_BAND_ROWS = 3
# ...e no canto esquerdo, perto do ">" do prompt: entre estas colunas do painel.
$PROMPT_FIRST_COL = 4
$PROMPT_LAST_COL = 12

# Um toque curto quando a aranha chega na sessão que espera você; sem o arquivo, o som de aviso do Windows.
$chimePath = Join-Path $env:WINDIR 'Media\Windows Notify Messaging.wav'
$chime = $null
if (Test-Path -LiteralPath $chimePath) {
  try { $chime = New-Object System.Media.SoundPlayer($chimePath); $chime.Load() } catch { $chime = $null }
}
# Um bip suave: tom puro de 1 kHz com entrada macia e decaimento lento, como um "plim" baixo;
# gerado em memória como WAV.
function New-BeepPlayer {
  $rate = 44100
  $samples = [int]($rate * 0.38)
  $stream = New-Object System.IO.MemoryStream
  $writer = New-Object System.IO.BinaryWriter($stream)
  $writer.Write([Text.Encoding]::ASCII.GetBytes('RIFF')); $writer.Write([int](36 + $samples * 2))
  $writer.Write([Text.Encoding]::ASCII.GetBytes('WAVEfmt ')); $writer.Write([int]16); $writer.Write([int16]1); $writer.Write([int16]1)
  $writer.Write([int]$rate); $writer.Write([int]($rate * 2)); $writer.Write([int16]2); $writer.Write([int16]16)
  $writer.Write([Text.Encoding]::ASCII.GetBytes('data')); $writer.Write([int]($samples * 2))
  $attack = [int]($rate * 0.015)
  for ($i = 0; $i -lt $samples; $i++) {
    $t = $i / [double]$rate
    $envelope = [Math]::Min(1.0, $i / [double]$attack) * [Math]::Exp(-$t * 9) * [Math]::Min(1.0, ($samples - 1 - $i) / [double]$attack)
    $writer.Write([int16](0.22 * 32767 * $envelope * [Math]::Sin(2 * [Math]::PI * 1000 * $t)))
  }
  $writer.Flush(); $stream.Position = 0
  $player = New-Object System.Media.SoundPlayer($stream)
  $player.Load()
  return $player
}
$beep = $null
try { $beep = New-BeepPlayer } catch { Write-Log $_.Exception.Message }
$beepsLeft = @{ count = 0 }
$beepTimer = New-Object System.Windows.Threading.DispatcherTimer
$beepTimer.Interval = [TimeSpan]::FromMilliseconds($BEEP_GAP_MS)
$beepTimer.Add_Tick({
  try {
    if ($beepsLeft.count -le 0) { $beepTimer.Stop(); return }
    $beepsLeft.count -= 1
    if ($null -ne $beep) { $beep.Play() } else { [System.Media.SystemSounds]::Beep.Play() }
  } catch { Write-Log $_.Exception.Message }
})
function Invoke-Beeps([int]$count) {
  if ($count -le 0) { return }
  $isQuiet = $S.mood -eq 'sleeping' -and $S.sleepSince -gt 0 -and ((Get-NowMs) - $S.sleepSince) -ge $BEEP_QUIET_AFTER_MS
  if ($isQuiet) { return }
  $beepsLeft.count = $count
  $beepTimer.Stop(); $beepTimer.Start()
}

function Invoke-Chime {
  try { if ($null -ne $chime) { $chime.Play() } else { [System.Media.SystemSounds]::Asterisk.Play() } } catch { Write-Log $_.Exception.Message }
}

# Desenho num quadro de 96x96: corpo de 26x36 no centro, quatro pinos por lado.
$ART_SIZE = 96.0
$BODY_LEFT = 35.0
$BODY_TOP = 30.0
$BODY_WIDTH = 26.0
$BODY_HEIGHT = 36.0
$PIN_Y = @(36.0, 44.0, 52.0, 60.0)
$SPLAY = @(-9.0, -3.0, 3.0, 9.0)

function Get-NowMs { [DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds() }

function Read-Json([string]$path) {
  try { return (Get-Content -LiteralPath $path -Raw -Encoding UTF8 | ConvertFrom-Json) } catch { return $null }
}

function New-Brush([string]$hex, [byte]$alpha) {
  $color = [System.Windows.Media.ColorConverter]::ConvertFromString($hex)
  $color.A = $alpha
  $brush = New-Object System.Windows.Media.SolidColorBrush($color)
  $brush.Freeze()
  return $brush
}

function New-Glow([string]$hex, [double]$blur) {
  $glow = New-Object System.Windows.Media.Effects.DropShadowEffect
  $glow.Color = [System.Windows.Media.ColorConverter]::ConvertFromString($hex)
  $glow.BlurRadius = $blur
  $glow.ShadowDepth = 0
  $glow.Opacity = 1
  return $glow
}

function Add-At($canvas, $shape, [double]$left, [double]$top) {
  [System.Windows.Controls.Canvas]::SetLeft($shape, $left)
  [System.Windows.Controls.Canvas]::SetTop($shape, $top)
  [void]$canvas.Children.Add($shape)
}

$S = @{
  isOn = $true; mode = 'tela'; mood = 'sleeping'; caption = ''; liveCount = 0; running = 0
  waitSpot = $null; waitKey = ''; chimedKey = ''; lastLiveAt = (Get-NowMs); toDip = 1.0
  x = 0.0; y = 0.0; tx = 0.0; ty = 0.0; pause = 0; phase = 0.0; heading = 0.0; tick = 0
  paintedMood = ''; paintedCaption = ''
  limits = @(); usageNextAt = (Get-NowMs) + $USAGE_FIRST_MS; usageUntil = 0; holdUntil = 0
  sleepSince = 0; isSnoozing = $false; alertRounds = 0; isUsageFading = $false
  isHiddenByMouse = $false; hideX = 0.0; hideY = 0.0; hideStamp = -1
  busy = @(); visitId = ''; visitUntil = 0; seenRuns = @{}; isRushing = $false; greet = 0
  form = 'aranha'; view = 'front'; turnTo = ''; viewUntil = 0; nextViewAt = (Get-NowMs) + 8000; facing = 1
  depth = 1.0; depthGoal = 1.0; trip = ''; tripUntil = 0; tripTurnUntil = 0; nextTripAt = (Get-NowMs) + 20000; homeX = 0.0; homeY = 0.0; farX = 0.0; farY = 0.0
  multi = $false; companions = @{}; isLeaving = $false; isAltForm = $false; ownId = ''; nextRevisitAt = 0
  bigWeb = $null; isBigShip = $false; bigSceneMs = 0; bigStrength = 1.0; bigWebAt = 0; nextBigWebAt = (Get-NowMs) + 300000 + (Get-Random -Maximum 600000)
  gait = 0.0; lastX = 0.0; lastY = 0.0; heading3d = 180.0; isFalling = $false; nextFallAt = (Get-NowMs) + 40000
}

# --- a aranha ---
$art = New-Object System.Windows.Controls.Canvas
$art.Width = $ART_SIZE
$art.Height = $ART_SIZE
$turn = New-Object System.Windows.Media.RotateTransform(0, ($ART_SIZE / 2), ($ART_SIZE / 2))
$art.RenderTransform = $turn
$shade = New-Object System.Windows.Media.Effects.DropShadowEffect
$shade.Color = [System.Windows.Media.Colors]::Black
$shade.BlurRadius = 8
$shade.ShadowDepth = 1
$shade.Opacity = 0.7
$art.Effect = $shade

$legs = @()
for ($i = 0; $i -lt 8; $i++) {
  $leg = New-Object System.Windows.Shapes.Polyline
  $leg.StrokeThickness = 2.4
  $leg.StrokeLineJoin = 'Round'
  $leg.StrokeStartLineCap = 'Round'
  $leg.StrokeEndLineCap = 'Round'
  [void]$art.Children.Add($leg)
  $legs += $leg
}

$pinBrush = New-Brush '#c9ced6' 255
foreach ($pinY in $PIN_Y) {
  foreach ($pinX in @(($BODY_LEFT - 4), ($BODY_LEFT + $BODY_WIDTH))) {
    $pin = New-Object System.Windows.Shapes.Rectangle
    $pin.Width = 4
    $pin.Height = 3
    $pin.Fill = $pinBrush
    Add-At $art $pin $pinX ($pinY - 1.5)
  }
}

$body = New-Object System.Windows.Shapes.Rectangle
$body.Width = $BODY_WIDTH
$body.Height = $BODY_HEIGHT
$body.RadiusX = 4
$body.RadiusY = 4
$gradient = New-Object System.Windows.Media.LinearGradientBrush
$gradient.StartPoint = New-Object System.Windows.Point(0, 0)
$gradient.EndPoint = New-Object System.Windows.Point(0, 1)
$gradient.GradientStops.Add((New-Object System.Windows.Media.GradientStop(([System.Windows.Media.ColorConverter]::ConvertFromString('#343c4c')), 0)))
$gradient.GradientStops.Add((New-Object System.Windows.Media.GradientStop(([System.Windows.Media.ColorConverter]::ConvertFromString('#12161d')), 1)))
$body.Fill = $gradient
$body.StrokeThickness = 1.6
Add-At $art $body $BODY_LEFT $BODY_TOP

# O encaixe em meia-lua no topo, como num chip DIP: a cabeça da aranha.
$notch = New-Object System.Windows.Shapes.Path
$notch.Data = [System.Windows.Media.Geometry]::Parse('M 44,30 A 4,4 0 0 0 52,30 Z')
$notch.Fill = New-Brush '#07090d' 255
[void]$art.Children.Add($notch)

$eyes = @()
foreach ($eyeX in @(39.5, 50.5)) {
  $eye = New-Object System.Windows.Shapes.Ellipse
  $eye.Width = 6
  $eye.Height = 6
  Add-At $art $eye $eyeX 37
  $eyes += $eye
}

$etch = New-Object System.Windows.Controls.TextBlock
$etch.Text = 'Claude'
$etch.FontFamily = New-Object System.Windows.Media.FontFamily('Consolas')
$etch.FontSize = 6
$etch.Foreground = New-Brush '#7d8696' 255
Add-At $art $etch 38 56

# --- o mascote ---
# Com /spider mascote, no lugar da aranha anda o mascote do Claude Code em pixel art: o bichinho do logo, um
# bloco com dois olhos, bracinhos dos lados e quatro perninhas. Faz tudo o que a aranha faz, um pouco mais transparente.
$MASCOT_PX = 4.0
$MASCOT_LEFT = 12.0
$MASCOT_TOP = 30.0
$MASCOT_FADE = 0.65
# Com o mascote, o painel de uso desce até aqui no desenho (logo acima da cabeça), para os braços alcançarem.
$MASCOT_LIFT_TOP = 22.0
# Segurando o painel, ele o ergue e abaixa devagar, como quem levanta um peso: tantos pixels, a cada tantos ms.
$LIFT_RISE = 4.0
$LIFT_PERIOD_MS = 3200
$liftShift = New-Object System.Windows.Media.TranslateTransform(0, 0)
$mascot = New-Object System.Windows.Controls.Canvas
$mascot.Width = $ART_SIZE
$mascot.Height = $ART_SIZE
$mascot.SnapsToDevicePixels = $true
$mascot.Visibility = 'Collapsed'
$mascotShade = New-Object System.Windows.Media.Effects.DropShadowEffect
$mascotShade.Color = [System.Windows.Media.Colors]::Black
$mascotShade.BlurRadius = 8
$mascotShade.ShadowDepth = 1
$mascotShade.Opacity = 0.7
$mascot.Effect = $mascotShade

# Um bloco do desenho, em pixels do logo: cada pixel tem a altura de dois, como meio caractere do terminal.
function New-Block([double]$col, [double]$row, [double]$cols, [double]$rows) {
  $block = New-Object System.Windows.Shapes.Rectangle
  $block.Width = $cols * $MASCOT_PX
  $block.Height = $rows * $MASCOT_PX * 2
  Add-At $mascot $block ($MASCOT_LEFT + $col * $MASCOT_PX) ($MASCOT_TOP + $row * $MASCOT_PX * 2)
  return $block
}
$mBody = New-Block 3 0 12 4
$mArms = @((New-Block 1 2 2 1), (New-Block 15 2 2 1))
$mEyes = @((New-Block 5 1 1 1), (New-Block 12 1 1 1))
$mLegs = @(foreach ($col in @(4, 6, 11, 13)) { New-Block $col 4 1 1 })
# O narizinho, que só aparece de lado e aponta para onde ele olha.
$mNose = New-Block 13 1 1 0.5
$mNose.Visibility = 'Collapsed'
# O bumbum de desenho animado, que só aparece de costas: o risco do meio e uma curvinha sob cada banda,
# recortados do corpo, para o fundo aparecer pelos traços.
$buttX = 9 * $MASCOT_PX - 3 * $MASCOT_PX; $buttY = 8 * $MASCOT_PX
$buttLines = [System.Windows.Media.Geometry]::Parse([string]::Format([System.Globalization.CultureInfo]::InvariantCulture,
  'M {0},{1} L {0},{2} M {3},{4} Q {5},{6} {0},{7} Q {8},{6} {9},{4}',
  $buttX, ($buttY - 15), ($buttY - 7), ($buttX - 11), ($buttY - 9), ($buttX - 5.5), ($buttY + 1), ($buttY - 7), ($buttX + 5.5), ($buttX + 11)))
$buttPen = New-Object System.Windows.Media.Pen([System.Windows.Media.Brushes]::Black, 1.6)
$buttPen.StartLineCap = 'Round'; $buttPen.EndLineCap = 'Round'; $buttPen.LineJoin = 'Round'
$buttBox = New-Object System.Windows.Rect(0, 0, (12 * $MASCOT_PX), (8 * $MASCOT_PX))
$buttCut = New-Object System.Windows.Media.CombinedGeometry('Exclude', (New-Object System.Windows.Media.RectangleGeometry($buttBox)), $buttLines.GetWidenedPathGeometry($buttPen))
$buttMask = New-Object System.Windows.Media.DrawingBrush((New-Object System.Windows.Media.GeometryDrawing([System.Windows.Media.Brushes]::Black, $null, $buttCut)))
$buttMask.ViewboxUnits = 'Absolute'; $buttMask.Viewbox = $buttBox; $buttMask.Stretch = 'Fill'
$buttMask.Freeze()

# --- a aranha 3D ---
# Um modelo de verdade desenhado pela placa de vídeo (overlay/spider3d.cs). Se não compilar, fica a aranha de sempre.
$ART3D_SIZE = 170.0
$spider3d = $null
try {
  Add-Type -AssemblyName System.Xaml
  $refs3d = $wpfAssemblies + @([System.Windows.Controls.Viewport3D].Assembly.Location, [System.Xaml.XamlSchemaContext].Assembly.Location)
  Add-Type -ReferencedAssemblies $refs3d -Path (Join-Path $PSScriptRoot 'spider3d.cs')
  $spider3d = New-Object Spider3D
} catch { Write-Log "aranha3d: $($_.Exception.Message)" }
# A tarântula 3D (overlay/tarantula3d.cs, a forma aranha3d-2): outro modelo com os mesmos movimentos; sem ela, fica a aranha 3D.
$TARANTULA3D_SIZE = 200.0
$tarantula3d = $null
try {
  Add-Type -ReferencedAssemblies $refs3d -Path (Join-Path $PSScriptRoot 'tarantula3d.cs')
  $tarantula3d = New-Object Tarantula3D
} catch { Write-Log "aranha3d-2: $($_.Exception.Message)" }
# O mascote 3D (overlay/mascot3d.cs), do mesmo jeito; sem ele, fica o mascote de sempre.
$MASCOT3D_SIZE = 130.0
$mascot3d = $null
try {
  Add-Type -ReferencedAssemblies $refs3d -Path (Join-Path $PSScriptRoot 'mascot3d.cs')
  $mascot3d = New-Object Mascot3D
} catch { Write-Log "mascote3d: $($_.Exception.Message)" }
# O R2-D2 (overlay/r2d2.cs, a forma r2d2): compilado agora, montado só quando for escolhido (as texturas levam uns
# segundos). Junto vêm o sabre de luz, que ele acende no lugar da teia, e a voz dele.
$hasR2d2 = $false
$r2d2 = $null
$R2D2_SIZE = 200.0
try {
  Add-Type -ReferencedAssemblies $refs3d -Path (Join-Path $PSScriptRoot 'r2d2.cs')
  $hasR2d2 = $true
} catch { Write-Log "r2d2: $($_.Exception.Message)" }
# A nave que passa pela tela toda com o R2-D2, como a teia grande das aranhas (overlay/starship.cs).
$hasShip = $false
try {
  Add-Type -ReferencedAssemblies $refs3d -Path (Join-Path $PSScriptRoot 'starship.cs')
  $hasShip = $true
} catch { Write-Log "nave: $($_.Exception.Message)" }
# As outras cenas de Star Wars que se revezam com a nave (overlay/starwars.cs e starwars2.cs).
$hasScenes = $false
try {
  Add-Type -ReferencedAssemblies $refs3d -Path @((Join-Path $PSScriptRoot 'starwars.cs'), (Join-Path $PSScriptRoot 'starwars2.cs'))
  $hasScenes = $true
} catch { Write-Log "cenas: $($_.Exception.Message)" }
$r2Art = New-Object System.Windows.Controls.Grid
$r2Art.Width = $R2D2_SIZE
$r2Art.Height = $R2D2_SIZE
$r2Art.Visibility = 'Collapsed'
# O terminal integrado do VS Code (overlay/vscode.cs): acha o painel do terminal dentro da janela do VS Code pela
# acessibilidade do Windows. Sem ele, uma sessão no VS Code fica como uma sessão sem lugar na tela.
$hasVsCode = $false
try {
  Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
  $refsVsCode = @([System.Windows.Automation.AutomationElement].Assembly.Location, [System.Windows.Automation.TreeScope].Assembly.Location, [System.Windows.Rect].Assembly.Location)
  Add-Type -ReferencedAssemblies $refsVsCode -Path (Join-Path $PSScriptRoot 'vscode.cs')
  $hasVsCode = $true
} catch { Write-Log "vscode: $($_.Exception.Message)" }
# A teia que cobre a tela toda de vez em quando (overlay/orbweb.cs); sem ela, não acontece.
$hasBigWeb = $false
try {
  Add-Type -ReferencedAssemblies $refs3d -Path (Join-Path $PSScriptRoot 'orbweb.cs')
  $hasBigWeb = $true
} catch { Write-Log "teia grande: $($_.Exception.Message)" }
$mascotArt3d = if ($null -ne $mascot3d) { $mascot3d.View } else { New-Object System.Windows.Controls.Canvas }
$mascotArt3d.Width = $MASCOT3D_SIZE
$mascotArt3d.Height = $MASCOT3D_SIZE
$mascotArt3d.Visibility = 'Collapsed'
$art3d = if ($null -ne $spider3d) { $spider3d.View } else { New-Object System.Windows.Controls.Canvas }
$art3d.Width = $ART3D_SIZE
$art3d.Height = $ART3D_SIZE
$art3d.Visibility = 'Collapsed'
$tarantulaArt3d = if ($null -ne $tarantula3d) { $tarantula3d.View } else { New-Object System.Windows.Controls.Canvas }
$tarantulaArt3d.Width = $TARANTULA3D_SIZE
$tarantulaArt3d.Height = $TARANTULA3D_SIZE
$tarantulaArt3d.Visibility = 'Collapsed'
# As duas aranhas 3D usam o mesmo caminhar: $spider3d, $art3d e $ART3D_SIZE apontam para a da vez (Set-Form troca).
$SPIDER_MODELS = @{
  'aranha3d' = @{ Model = $spider3d; Art = $art3d; Size = $ART3D_SIZE }
  'aranha3d-2' = @{ Model = $tarantula3d; Art = $tarantulaArt3d; Size = $TARANTULA3D_SIZE }
  'r2d2' = @{ Model = $null; Art = $r2Art; Size = $R2D2_SIZE }
}

$label = New-Object System.Windows.Controls.TextBlock
$label.FontFamily = New-Object System.Windows.Media.FontFamily('Segoe UI')
$label.FontSize = 11
$label.FontWeight = 'SemiBold'
$label.HorizontalAlignment = 'Center'
$label.MaxWidth = 320
$label.TextTrimming = 'CharacterEllipsis'
$labelShade = New-Object System.Windows.Media.Effects.DropShadowEffect
$labelShade.Color = [System.Windows.Media.Colors]::Black
$labelShade.BlurRadius = 4
$labelShade.ShadowDepth = 0
$labelShade.Opacity = 0.9
$label.Effect = $labelShade

$panel = New-Object System.Windows.Controls.StackPanel
$art.HorizontalAlignment = 'Center'
[void]$panel.Children.Add($art)
$mascot.HorizontalAlignment = 'Center'
[void]$panel.Children.Add($mascot)
$art3d.HorizontalAlignment = 'Center'
[void]$panel.Children.Add($art3d)
$tarantulaArt3d.HorizontalAlignment = 'Center'
[void]$panel.Children.Add($tarantulaArt3d)
$r2Art.HorizontalAlignment = 'Center'
[void]$panel.Children.Add($r2Art)
$mascotArt3d.HorizontalAlignment = 'Center'
[void]$panel.Children.Add($mascotArt3d)
[void]$panel.Children.Add($label)

# O uso: uma linha por janela, o percentual e uma barrinha discreta na cor da aranha.
$usagePanel = New-Object System.Windows.Controls.StackPanel
$usagePanel.HorizontalAlignment = 'Center'
$usagePanel.Margin = New-Object System.Windows.Thickness(0, 0, 0, 2)
$usagePanel.Visibility = 'Collapsed'
$usageRows = @{}
foreach ($kind in $USAGE_KINDS.Keys) {
  $row = New-Object System.Windows.Controls.StackPanel
  $row.Orientation = 'Horizontal'
  $row.HorizontalAlignment = 'Center'
  $row.Margin = New-Object System.Windows.Thickness(0, 1, 0, 1)
  $text = New-Object System.Windows.Controls.TextBlock
  $text.FontFamily = New-Object System.Windows.Media.FontFamily('Segoe UI')
  $text.FontSize = 11
  $text.FontWeight = 'Bold'
  $text.Width = 82
  $text.TextAlignment = 'Right'
  $text.VerticalAlignment = 'Center'
  $text.Effect = $labelShade
  $bar = New-Object System.Windows.Controls.Grid
  $bar.Width = $USAGE_BAR_WIDTH
  $bar.Height = 5
  $bar.Margin = New-Object System.Windows.Thickness(5, 0, 0, 0)
  $bar.VerticalAlignment = 'Center'
  $track = New-Object System.Windows.Shapes.Rectangle
  $track.RadiusX = 1.5; $track.RadiusY = 1.5
  $fill = New-Object System.Windows.Shapes.Rectangle
  $fill.RadiusX = 1.5; $fill.RadiusY = 1.5
  $fill.HorizontalAlignment = 'Left'
  $fill.Width = 0
  [void]$bar.Children.Add($track)
  [void]$bar.Children.Add($fill)
  [void]$row.Children.Add($text)
  [void]$row.Children.Add($bar)
  [void]$usagePanel.Children.Add($row)
  $usageRows[$kind] = @{ Row = $row; Text = $text; Track = $track; Fill = $fill }
}
# Acima da aranha, para nunca descer sobre a caixa de digitação.
$panel.Children.Insert(0, $usagePanel)

$win = New-Object System.Windows.Window
$win.WindowStyle = 'None'
$win.AllowsTransparency = $true
$win.Background = [System.Windows.Media.Brushes]::Transparent
$win.Topmost = $true
$win.ShowInTaskbar = $false
$win.ShowActivated = $false
$win.Focusable = $false
$win.ResizeMode = 'NoResize'
$win.SizeToContent = 'WidthAndHeight'
$win.Content = $panel

# Clique atravessa (TRANSPARENT), sem foco (NOACTIVATE) e fora do Alt+Tab (TOOLWINDOW).
$win.Add_SourceInitialized({
  $handle = (New-Object System.Windows.Interop.WindowInteropHelper($win)).Handle
  $style = [SpiderNative]::GetWindowLong($handle, -20)
  [void][SpiderNative]::SetWindowLong($handle, -20, ($style -bor 0x20 -bor 0x80000 -bor 0x80 -bor 0x08000000))
  $source = [System.Windows.PresentationSource]::FromVisual($win)
  if ($null -ne $source) { $S.toDip = $source.CompositionTarget.TransformFromDevice.M11 }
})

# --- a teia ---
# Quando uma sessão começa a processar, a aranha dispara um fio de seda até onde vai; no destino o fio
# bate e se espalha num respingo de teia. Bem transparente, para não atrapalhar a leitura; some quando
# a aranha chega ou depois de $WEB_MAX_MS, o que vier primeiro.
$WEB_MAX_MS = 9000
$WEB_SHOOT_MS = 420
$WEB_SPLAT_MS = 220
$WEB_FADE_MS = 350
$WEB_OPACITY = 0.42
$WEB_HEAD_OFFSET = 18.0

$webSilk = New-Brush '#eef3fa' 255
$webDim = New-Brush '#dfe7f2' 150
$webCanvas = New-Object System.Windows.Controls.Canvas
$webCanvas.IsHitTestVisible = $false
$webWin = New-Object System.Windows.Window
$webWin.WindowStyle = 'None'
$webWin.AllowsTransparency = $true
$webWin.Background = [System.Windows.Media.Brushes]::Transparent
$webWin.Topmost = $true
$webWin.ShowInTaskbar = $false
$webWin.ShowActivated = $false
$webWin.Focusable = $false
$webWin.ResizeMode = 'NoResize'
$webWin.Content = $webCanvas
$webWin.Add_SourceInitialized({
  $handle = (New-Object System.Windows.Interop.WindowInteropHelper($webWin)).Handle
  $style = [SpiderNative]::GetWindowLong($handle, -20)
  [void][SpiderNative]::SetWindowLong($handle, -20, ($style -bor 0x20 -bor 0x80000 -bor 0x80 -bor 0x08000000))
})

# De vez em quando, com uma aranha na tela, uma teia de verdade cobre o monitor inteiro por 2 segundos.
$BIG_WEB_EVERY_MS = 480000
$BIG_WEB_SPREAD_MS = 720000
# Sai da aranha em 1,1 s, fica inteira por 2 s e é recolhida para dentro dela em 0,9 s.
$BIG_WEB_IN_MS = 1100
$BIG_WEB_HOLD_MS = 2000
$BIG_WEB_OUT_MS = 900
# Com o R2-D2, no lugar da teia, um Destróier Estelar passa por cima da tela no mesmo tempo, quase invisível.
$SHIP_OPACITY = 0.18
$bigWebWin = New-Object System.Windows.Window
$bigWebWin.WindowStyle = 'None'
$bigWebWin.AllowsTransparency = $true
$bigWebWin.Background = [System.Windows.Media.Brushes]::Transparent
$bigWebWin.Topmost = $true
$bigWebWin.ShowInTaskbar = $false
$bigWebWin.ShowActivated = $false
$bigWebWin.Focusable = $false
$bigWebWin.ResizeMode = 'NoResize'
$bigWebWin.IsHitTestVisible = $false
$bigWebWin.Add_SourceInitialized({
  $handle = (New-Object System.Windows.Interop.WindowInteropHelper($bigWebWin)).Handle
  $style = [SpiderNative]::GetWindowLong($handle, -20)
  [void][SpiderNative]::SetWindowLong($handle, -20, ($style -bor 0x20 -bor 0x80000 -bor 0x80 -bor 0x08000000))
})

function Update-BigWeb {
  if (-not $hasBigWeb -or $Follow -ne '') { return }
  $now = Get-NowMs
  if ($S.bigWebAt -eq 0) {
    $isSpider = $S.form -in @('aranha', 'aranha3d', 'aranha3d-2')
    $isShip = $S.form -eq 'r2d2' -and $hasShip
    if (-not ($isSpider -or $isShip) -or $S.mood -eq 'waiting' -or $now -lt $S.nextBigWebAt) { return }
    # Só com a aranha à vista, no tamanho normal e sem correr: a teia sai dela, que fica parada no miolo.
    if (-not $win.IsVisible -or $S.isHiddenByMouse -or $S.trip -ne '' -or $S.isFalling -or $S.isRushing -or [Math]::Abs($S.depth - 1.0) -gt 0.05) { return }
    $bigWebWin.Left = [System.Windows.SystemParameters]::VirtualScreenLeft
    $bigWebWin.Top = [System.Windows.SystemParameters]::VirtualScreenTop
    $bigWebWin.Width = [System.Windows.SystemParameters]::VirtualScreenWidth
    $bigWebWin.Height = [System.Windows.SystemParameters]::VirtualScreenHeight
    $S.isBigShip = $isShip
    if ($isShip) {
      # Sorteia a cena: a nave ou uma das outras de Star Wars, cada uma com a sua duração e força.
      $kinds = @('ship')
      if ($hasScenes) { $kinds += [StarWarsScenes]::Kinds }
      $kind = $kinds | Get-Random
      $S.bigSceneMs = $BIG_WEB_IN_MS + $BIG_WEB_HOLD_MS + $BIG_WEB_OUT_MS
      $S.bigStrength = 1.0
      try {
        if ($kind -eq 'ship') { $S.bigWeb = [StarShip]::Create($bigWebWin.Width, $bigWebWin.Height, (Get-Random -Maximum 1000000)) }
        else {
          $S.bigWeb = [StarWarsScenes]::Create($kind, $bigWebWin.Width, $bigWebWin.Height, (Get-Random -Maximum 1000000))
          $S.bigSceneMs = $S.bigWeb.Seconds * 1000
          $S.bigStrength = $S.bigWeb.Strength
        }
      } catch {
        Write-Log "cena $($kind): $($_.Exception.Message)"
        $S.nextBigWebAt = $now + $BIG_WEB_EVERY_MS + (Get-Random -Maximum $BIG_WEB_SPREAD_MS)
        return
      }
      $bigWebWin.Opacity = 0.0
    } else {
      $S.bigWeb = [OrbWeb]::Create($bigWebWin.Width, $bigWebWin.Height, (Get-Random -Maximum 1000000), ($S.x - $bigWebWin.Left), ($S.y - $bigWebWin.Top))
      $bigWebWin.Opacity = 1.0
    }
    $S.bigWeb.SetProgress(0.0)
    $bigWebWin.Content = $S.bigWeb.Element
    $bigWebWin.Show()
    # A aranha fica por cima da teia.
    [SpiderNative]::RaiseTopmost((New-Object System.Windows.Interop.WindowInteropHelper($bigWebWin)).Handle)
    [SpiderNative]::RaiseTopmost((New-Object System.Windows.Interop.WindowInteropHelper($win)).Handle)
    # Conta a partir de agora: montar a teia leva um tempinho, e o começo do efeito não pode se perder nele.
    $S.bigWebAt = Get-NowMs
    return
  }
  $t = $now - $S.bigWebAt
  if ($S.isBigShip -and $t -lt $S.bigSceneMs) {
    # A cena corre o tempo todo; a janela só aparece e some aos poucos.
    $total = $S.bigSceneMs
    $fadeIn = [Math]::Min($BIG_WEB_IN_MS, $total * 0.25)
    $fadeOut = [Math]::Min($BIG_WEB_OUT_MS, $total * 0.22)
    try { $S.bigWeb.SetProgress($t / $total) } catch { Write-Log "cena: $($_.Exception.Message)"; $S.bigSceneMs = 0 }
    $fade = [Math]::Max(0.0, [Math]::Min(1.0, [Math]::Min($t / $fadeIn, ($total - $t) / $fadeOut)))
    $bigWebWin.Opacity = [Math]::Min(0.6, $SHIP_OPACITY * $S.bigStrength) * $fade
    return
  }
  # Acabou a cena da nave: some e libera o R2 para andar de novo (cai direto no fim, logo abaixo).
  if ($S.isBigShip) { }
  elseif ($t -lt $BIG_WEB_IN_MS) { $S.bigWeb.SetProgress($t / $BIG_WEB_IN_MS) }
  elseif ($t -lt $BIG_WEB_IN_MS + $BIG_WEB_HOLD_MS) { $S.bigWeb.SetProgress(1.0) }
  elseif ($t -lt $BIG_WEB_IN_MS + $BIG_WEB_HOLD_MS + $BIG_WEB_OUT_MS) {
    $S.bigWeb.SetProgress(1.0 - ($t - $BIG_WEB_IN_MS - $BIG_WEB_HOLD_MS) / $BIG_WEB_OUT_MS, (New-Object System.Windows.Point(($S.x - $bigWebWin.Left), ($S.y - $bigWebWin.Top))))
  }
  if ($S.isBigShip -or $t -ge $BIG_WEB_IN_MS + $BIG_WEB_HOLD_MS + $BIG_WEB_OUT_MS) {
    $bigWebWin.Hide()
    $bigWebWin.Content = $null
    $S.bigWeb = $null
    $S.bigWebAt = 0
    $S.nextBigWebAt = $now + $BIG_WEB_EVERY_MS + (Get-Random -Maximum $BIG_WEB_SPREAD_MS)
  }
}

function New-Point([double]$x, [double]$y) { New-Object System.Windows.Point($x, $y) }

function Add-Curve($figures, [double]$x1, [double]$y1, [double]$cx, [double]$cy, [double]$x2, [double]$y2) {
  $figure = New-Object System.Windows.Media.PathFigure
  $figure.StartPoint = New-Point $x1 $y1
  $figure.Segments.Add((New-Object System.Windows.Media.QuadraticBezierSegment((New-Point $cx $cy), (New-Point $x2 $y2), $true)))
  $figures.Add($figure)
}

function Get-Jitter([double]$size) { ((Get-Random -Maximum 2000) / 1000.0 - 1.0) * $size }

# O respingo é uma teia orbital de verdade, como se a seda tivesse batido na parede e se aberto:
# raios irregulares (alguns rompidos), um cubo denso no centro, a zona livre, a espiral de captura
# cedendo entre os raios, a moldura nas pontas com fios de ancoragem e gotinhas de orvalho.
function New-Splat([double]$cx, [double]$cy) {
  $group = New-Object System.Windows.Controls.Canvas
  $count = 14 + (Get-Random -Maximum 5)
  $spokes = @()
  for ($i = 0; $i -lt $count; $i++) {
    $angle = 2 * [Math]::PI * $i / $count + (Get-Jitter 0.12)
    $length = 34.0 + (Get-Random -Maximum 22)
    if ((Get-Random -Maximum 100) -lt 18) { $length *= 0.6 }
    $spokes += @{ Dx = [Math]::Cos($angle); Dy = [Math]::Sin($angle); Length = $length }
  }
  $at = { param($spoke, [double]$radius) @{ X = $cx + $spoke.Dx * $radius; Y = $cy + $spoke.Dy * $radius } }
  # Liga dois pontos vizinhos cedendo para o centro, como um fio solto entre dois raios.
  $sagged = {
    param($figures, $a, $b, [double]$pull)
    $mx = ($a.X + $b.X) / 2; $my = ($a.Y + $b.Y) / 2
    Add-Curve $figures $a.X $a.Y ($mx + ($cx - $mx) * $pull) ($my + ($cy - $my) * $pull) $b.X $b.Y
  }
  $radials = New-Object System.Windows.Media.PathGeometry
  foreach ($spoke in $spokes) {
    $end = & $at $spoke $spoke.Length
    $bend = Get-Jitter 1.5
    Add-Curve $radials.Figures $cx $cy ($cx + $spoke.Dx * $spoke.Length / 2 - $spoke.Dy * $bend) ($cy + $spoke.Dy * $spoke.Length / 2 + $spoke.Dx * $bend) $end.X $end.Y
  }
  $hub = New-Object System.Windows.Media.PathGeometry
  foreach ($radius in @(2.5, 4.5, 6.5)) {
    for ($i = 0; $i -lt $count; $i++) {
      $a = & $at $spokes[$i] ($radius + (Get-Jitter 0.8))
      $b = & $at $spokes[($i + 1) % $count] ($radius + (Get-Jitter 0.8))
      Add-Curve $hub.Figures $a.X $a.Y (($a.X + $b.X) / 2) (($a.Y + $b.Y) / 2) $b.X $b.Y
    }
  }
  $spiral = New-Object System.Windows.Media.PathGeometry
  $dew = @()
  $spacing = 3.8 + (Get-Random -Maximum 10) / 10.0
  $radius = 11.0
  $longest = ($spokes | ForEach-Object { $_.Length } | Measure-Object -Maximum).Maximum
  $step = 0
  while ($radius -lt $longest * 0.92) {
    $i = $step % $count
    $j = ($i + 1) % $count
    $next = $radius + $spacing / $count
    $isInside = $radius -le $spokes[$i].Length * 0.92 -and $next -le $spokes[$j].Length * 0.92
    if ($isInside -and (Get-Random -Maximum 100) -ge 6) {
      $a = & $at $spokes[$i] $radius
      $b = & $at $spokes[$j] $next
      & $sagged $spiral.Figures $a $b 0.12
      if ((Get-Random -Maximum 100) -lt 7) { $dew += @{ X = ($a.X + $b.X) / 2; Y = ($a.Y + $b.Y) / 2 } }
    }
    $radius = $next
    $step += 1
  }
  $frame = New-Object System.Windows.Media.PathGeometry
  for ($i = 0; $i -lt $count; $i++) {
    $a = & $at $spokes[$i] $spokes[$i].Length
    $b = & $at $spokes[($i + 1) % $count] $spokes[($i + 1) % $count].Length
    & $sagged $frame.Figures $a $b 0.06
  }
  $anchors = 4 + (Get-Random -Maximum 3)
  for ($k = 0; $k -lt $anchors; $k++) {
    $spoke = $spokes[(Get-Random -Maximum $count)]
    $from = & $at $spoke $spoke.Length
    $to = & $at $spoke ($spoke.Length + 10 + (Get-Random -Maximum 16))
    Add-Curve $frame.Figures $from.X $from.Y (($from.X + $to.X) / 2) (($from.Y + $to.Y) / 2) $to.X $to.Y
  }
  $parts = @(
    @{ Data = $spiral; Width = 0.55; Brush = $webDim },
    @{ Data = $hub; Width = 0.6; Brush = $webDim },
    @{ Data = $frame; Width = 0.9; Brush = $webSilk },
    @{ Data = $radials; Width = 0.8; Brush = $webSilk }
  )
  foreach ($part in $parts) {
    $path = New-Object System.Windows.Shapes.Path
    $path.Data = $part.Data
    $path.Stroke = $part.Brush
    $path.StrokeThickness = $part.Width
    $path.StrokeStartLineCap = 'Round'
    $path.StrokeEndLineCap = 'Round'
    [void]$group.Children.Add($path)
  }
  foreach ($drop in $dew) {
    $size = 1.3 + (Get-Random -Maximum 8) / 10.0
    $bead = New-Object System.Windows.Shapes.Ellipse
    $bead.Width = $size; $bead.Height = $size; $bead.Fill = $webSilk
    Add-At $group $bead ($drop.X - $size / 2) ($drop.Y - $size / 2)
  }
  $spatter = 5 + (Get-Random -Maximum 4)
  for ($i = 0; $i -lt $spatter; $i++) {
    $angle = (Get-Random -Maximum 6283) / 1000.0
    $reach = $longest + 6 + (Get-Random -Maximum 16)
    $size = 1.2 + (Get-Random -Maximum 16) / 10.0
    $drop = New-Object System.Windows.Shapes.Ellipse
    $drop.Width = $size; $drop.Height = $size; $drop.Fill = $webDim
    Add-At $group $drop ($cx + [Math]::Cos($angle) * $reach - $size / 2) ($cy + [Math]::Sin($angle) * $reach - $size / 2)
  }
  $scale = New-Object System.Windows.Media.ScaleTransform(0.0, 0.0, $cx, $cy)
  $group.RenderTransform = $scale
  return @{ Group = $group; Scale = $scale }
}

$W = @{
  isOn = $false; startAt = 0; hitAt = 0; fadeAt = 0; x = 0.0; y = 0.0; ox = 0.0; oy = 0.0; opacity = $WEB_OPACITY
  splat = $null; saber = $null; line = $null; drag = $null; bits = @(); nextBitAt = 0; brush = $null
  trail = (New-Object System.Collections.ArrayList)
}
# O fio sai com folga, solto no ar; ao bater no alvo a aranha o puxa em $SILK_PULL_MS até quase esticar.
$SILK_POINTS = 30
$SILK_SLACK = 1.14
$SILK_TAUT = 1.015
$SILK_PULL_MS = 420
# O fio de segurança, que ela vai soltando atrás de si desde onde estava, fica mais frouxo.
$DRAG_SLACK = 1.07
# O mascote, em vez de teia, dispara uma rajada de bits que se espalham no alvo.
$BITS_OPACITY = 0.62
$BIT_EVERY_MS = 55
$BIT_SPEED = 2.4
$BIT_GRAVITY = 0.0007
# Os bits correm por um fio feito de bits, da cabeça do mascote até o respingo.
$TRAIL_SPACING = 11.0
$TRAIL_FLOW = 0.22
$TRAIL_MAX = 120

# De onde sai o disparo: a cabeça da aranha, para onde ela olha; no mascote, o alto do corpo.
function Get-Head {
  if ($S.form -eq 'mascote') { return @{ X = $S.x - $webWin.Left; Y = $S.y - $webWin.Top - 14 } }
  if ($S.form -eq 'mascote3d') { return @{ X = $S.x - $webWin.Left; Y = $S.y - $webWin.Top - $mascotArt3d.Height * 0.12 } }
  # O R2 acende o sabre do alto da cúpula.
  if ($S.form -eq 'r2d2') { return @{ X = $S.x - $webWin.Left; Y = $S.y - $webWin.Top - $art3d.Height * $R2_HEAD } }
  # Na 3D, a cabeça fica à frente do centro, no tamanho de agora e achatada pela câmera inclinada.
  if ($S.form -like 'aranha3d*') {
    $radians = $S.heading3d * [Math]::PI / 180
    $reach = $art3d.Height * 0.16
    return @{ X = $S.x - $webWin.Left + [Math]::Sin($radians) * $reach; Y = $S.y - $webWin.Top - [Math]::Cos($radians) * $reach * 0.8 }
  }
  $radians = $S.heading * [Math]::PI / 180
  return @{
    X = $S.x - $webWin.Left + [Math]::Sin($radians) * $WEB_HEAD_OFFSET
    Y = $S.y - $webWin.Top - [Math]::Cos($radians) * $WEB_HEAD_OFFSET
  }
}

# Um fio de seda na tela: a corrente que o simula, o fio principal e uma fibra fina enrolada nele.
function New-SilkLine([double]$x, [double]$y, [double]$width) {
  $line = @{ Rope = New-Object SilkRope($SILK_POINTS, $x, $y) }
  foreach ($part in @(@{ Key = 'Fiber'; Brush = $webDim; Width = $width * 0.5 }, @{ Key = 'Main'; Brush = $webSilk; Width = $width })) {
    $poly = New-Object System.Windows.Shapes.Polyline
    $poly.Stroke = $part.Brush
    $poly.StrokeThickness = $part.Width
    $poly.StrokeLineJoin = 'Round'
    $poly.StrokeStartLineCap = 'Round'
    $poly.StrokeEndLineCap = 'Round'
    [void]$webCanvas.Children.Add($poly)
    $line[$part.Key] = $poly
  }
  return $line
}

# Um bit (0 ou 1) solto na tela da teia.
function New-Bit([double]$size, $brush, $parent) {
  $bit = New-Object System.Windows.Controls.TextBlock
  $bit.Text = [string](Get-Random -Maximum 2)
  $bit.FontFamily = New-Object System.Windows.Media.FontFamily('Consolas')
  $bit.FontWeight = 'Bold'
  $bit.FontSize = $size
  $bit.Foreground = $brush
  $bit.IsHitTestVisible = $false
  [void]$parent.Children.Add($bit)
  return $bit
}

function Set-BitAt($bit, [double]$x, [double]$y) {
  [System.Windows.Controls.Canvas]::SetLeft($bit, $x - $bit.FontSize * 0.28)
  [System.Windows.Controls.Canvas]::SetTop($bit, $y - $bit.FontSize * 0.6)
}

# O respingo de bits: um monte denso no centro, que vai rareando e diminuindo para fora, com rastros nas pontas.
function New-BitSplat([double]$cx, [double]$cy, $brush) {
  $group = New-Object System.Windows.Controls.Canvas
  $texts = @()
  $reach = 30.0
  for ($i = 0; $i -lt 34; $i++) {
    $angle = (Get-Random -Maximum 6283) / 1000.0
    $radius = $reach * [Math]::Pow((Get-Random -Maximum 1000) / 1000.0, 0.7)
    $bit = New-Bit (13 - 7 * $radius / $reach) $brush $group
    $bit.Opacity = 0.55 + (Get-Random -Maximum 45) / 100.0
    Set-BitAt $bit ($cx + [Math]::Cos($angle) * $radius) ($cy + [Math]::Sin($angle) * $radius)
    $texts += $bit
  }
  $streaks = 6 + (Get-Random -Maximum 4)
  for ($i = 0; $i -lt $streaks; $i++) {
    $angle = (Get-Random -Maximum 6283) / 1000.0
    $distance = $reach + 4
    foreach ($size in @(8.0, 6.5, 5.0)) {
      $distance += 6 + (Get-Random -Maximum 6)
      $bit = New-Bit $size $brush $group
      $bit.Opacity = 0.7
      Set-BitAt $bit ($cx + [Math]::Cos($angle) * $distance) ($cy + [Math]::Sin($angle) * $distance)
      $texts += $bit
    }
  }
  $scale = New-Object System.Windows.Media.ScaleTransform(0.0, 0.0, $cx, $cy)
  $group.RenderTransform = $scale
  return @{ Group = $group; Scale = $scale; Texts = $texts }
}

# Dispara a teia (ou os bits) até o alvo atual ($S.tx, $S.ty), em coordenadas da tela virtual.
function Start-Web {
  $webWin.Left = [System.Windows.SystemParameters]::VirtualScreenLeft
  $webWin.Top = [System.Windows.SystemParameters]::VirtualScreenTop
  $webWin.Width = [System.Windows.SystemParameters]::VirtualScreenWidth
  $webWin.Height = [System.Windows.SystemParameters]::VirtualScreenHeight
  $webCanvas.Children.Clear()
  $W.x = $S.tx - $webWin.Left; $W.y = $S.ty - $webWin.Top
  $head = Get-Head
  $W.ox = $head.X; $W.oy = $head.Y
  $W.bits = @(); $W.nextBitAt = 0; $W.line = $null; $W.drag = $null
  $W.trail.Clear()
  $W.saber = $null
  if ($S.form -eq 'r2d2') {
    $W.saber = New-Object LightSaber
    $W.saber.SetColor([System.Windows.Media.ColorConverter]::ConvertFromString($Colors[$S.mood]))
    [void]$webCanvas.Children.Add($W.saber.Element)
    $W.splat = $null
    # Bem transparente: dá para ler o que está embaixo do raio.
    $W.opacity = $SABER_OPACITY
  } elseif ($S.form -like 'mascote*') {
    $W.brush = New-Brush $Colors[$S.mood] 255
    $W.splat = New-BitSplat $W.x $W.y $W.brush
    $W.opacity = $BITS_OPACITY
  } else {
    $W.drag = New-SilkLine $W.ox $W.oy 0.7
    $W.line = New-SilkLine $W.ox $W.oy 1.1
    $W.splat = New-Splat $W.x $W.y
    $W.opacity = $WEB_OPACITY
  }
  if ($null -ne $W.splat) { [void]$webCanvas.Children.Add($W.splat.Group) }
  $W.startAt = Get-NowMs; $W.hitAt = 0; $W.fadeAt = 0; $W.isOn = $true
  $webCanvas.Opacity = $W.opacity
  if (-not $webWin.IsVisible) { $webWin.Show() }
  # Teia e aranha por cima de todas as janelas, até das outras "sempre por cima"; a aranha acima da teia.
  [SpiderNative]::RaiseTopmost((New-Object System.Windows.Interop.WindowInteropHelper($webWin)).Handle)
  [SpiderNative]::RaiseTopmost((New-Object System.Windows.Interop.WindowInteropHelper($win)).Handle)
}

function Stop-Web {
  $W.isOn = $false
  $W.bits = @(); $W.line = $null; $W.drag = $null; $W.saber = $null
  $W.trail.Clear()
  $webCanvas.Children.Clear()
  if ($webWin.IsVisible) { $webWin.Hide() }
}

# A cada passo: o disparo avança, bate no alvo e o respingo abre, passando um pouco do ponto.
function Update-Web {
  if (-not $W.isOn) { return }
  $now = Get-NowMs
  $elapsed = $now - $W.startAt
  if ($null -ne $W.saber) { Update-Saber (Get-Head) $now $elapsed; return }
  if ($W.fadeAt -eq 0 -and (-not $S.isRushing -or $elapsed -ge $WEB_MAX_MS)) { $W.fadeAt = $now }
  if ($W.fadeAt -gt 0) {
    $left = 1.0 - ($now - $W.fadeAt) / $WEB_FADE_MS
    if ($left -le 0) { Stop-Web; return }
    $webCanvas.Opacity = $W.opacity * $left
  }
  $head = Get-Head
  if ($null -ne $W.line) { Update-Silk $head $now $elapsed } else { Update-Trail $head $now $elapsed; Update-Bits $head $now }
  if ($W.hitAt -gt 0) {
    $open = [Math]::Min(1.0, ($now - $W.hitAt) / $WEB_SPLAT_MS)
    $size = 1 - [Math]::Pow(1 - $open, 3) + 0.12 * [Math]::Sin([Math]::PI * $open)
    $W.splat.Scale.ScaleX = $size; $W.splat.Scale.ScaleY = $size
  }
}

# O sabre: a lâmina acende do alto da cúpula e cresce até o alvo; lá, corta, derrete e solta faíscas enquanto ele
# corre até a sessão. Chegando (ou passado o tempo), a lâmina recolhe para a cúpula e o ponto derretido esfria.
$SABER_IGNITE_MS = 380
$SABER_OPACITY = 0.32
$SABER_RETRACT_MS = 260
$SABER_COOL_MS = 900
# Onde fica o alto da cúpula, em fração do tamanho do desenho, acima do centro.
$R2_HEAD = 0.27
function Update-Saber($head, [double]$now, [double]$elapsed) {
  if ($W.fadeAt -eq 0 -and (-not $S.isRushing -or $elapsed -ge $WEB_MAX_MS)) { $W.fadeAt = $now }
  $reach = 1 - [Math]::Pow(1 - [Math]::Min(1.0, $elapsed / $SABER_IGNITE_MS), 3)
  if ($reach -ge 0.999 -and $W.hitAt -eq 0) { $W.hitAt = $now }
  $heat = if ($W.hitAt -gt 0) { [Math]::Min(1.0, ($now - $W.hitAt) / 120.0) } else { 0.0 }
  if ($W.fadeAt -gt 0) {
    $off = $now - $W.fadeAt
    $reach = [Math]::Min($reach, [Math]::Max(0.0, 1 - $off / $SABER_RETRACT_MS))
    $heat = $heat * [Math]::Max(0.0, 1 - $off / $SABER_COOL_MS)
    if ($off -ge $SABER_COOL_MS -and $W.saber.IsCalm) { Stop-Web; return }
  }
  $W.saber.Frame($now, $head.X, $head.Y, $W.x, $W.y, $reach, $heat)
}

# A voz do R2: de vez em quando ele solta uma fala de bipes e assobios (sorteada, gerada na hora); chegando numa
# sessão, às vezes também. Dormindo há tempo, ou entre 20h e 9h, fica quieto.
$R2_TALK_EVERY_MS = 35000
$R2_TALK_SPREAD_MS = 75000
$R2_QUIET_FROM_HOUR = 20
$R2_QUIET_UNTIL_HOUR = 9
$r2Talk = @{ nextAt = (Get-NowMs) + 15000; player = $null }
function Invoke-R2Voice {
  if (-not $hasR2d2 -or $S.form -ne 'r2d2' -or $S.isHiddenByMouse -or -not $win.IsVisible) { return }
  $isQuiet = $S.mood -eq 'sleeping' -and $S.sleepSince -gt 0 -and ((Get-NowMs) - $S.sleepSince) -ge $BEEP_QUIET_AFTER_MS
  if ($isQuiet) { return }
  # À noite e de manhã cedo (das 20h às 9h, no relógio do Windows) ele não fala.
  $hour = (Get-Date).Hour
  if ($hour -ge $R2_QUIET_FROM_HOUR -or $hour -lt $R2_QUIET_UNTIL_HOUR) { return }
  try {
    $r2Talk.player = New-Object System.Media.SoundPlayer([R2Voice]::Make((Get-Random)))
    $r2Talk.player.Play()
  } catch { Write-Log "r2 voz: $($_.Exception.Message)" }
}
function Update-R2Voice {
  if ($S.form -ne 'r2d2') { return }
  $now = Get-NowMs
  if ($now -lt $r2Talk.nextAt) { return }
  $r2Talk.nextAt = $now + $R2_TALK_EVERY_MS + (Get-Random -Maximum $R2_TALK_SPREAD_MS)
  Invoke-R2Voice
}

# A seda voa solta e ondulando; a ponta tremula até grudar. Grudada, a aranha puxa: o fio estica, vibra
# e fica balançando com a brisa, encurtando conforme ela anda por ele. Atrás, o fio de segurança cede mais.
function Update-Silk($head, [double]$now, [double]$elapsed) {
  $time = $now / 1000.0
  $flight = [Math]::Min(1.0, $elapsed / $WEB_SHOOT_MS)
  $eased = 1 - [Math]::Pow(1 - $flight, 3)
  $tipX = $head.X + ($W.x - $head.X) * $eased; $tipY = $head.Y + ($W.y - $head.Y) * $eased
  if ($flight -lt 1) {
    $flutter = 6 * [Math]::Sin($elapsed / 38.0) * (1 - $flight)
    $dx = $W.x - $head.X; $dy = $W.y - $head.Y
    $length = [Math]::Max(1.0, [Math]::Sqrt($dx * $dx + $dy * $dy))
    $tipX += -$dy / $length * $flutter; $tipY += $dx / $length * $flutter
    $slack = $SILK_SLACK
  } else {
    if ($W.hitAt -eq 0) { $W.hitAt = $now }
    $pull = [Math]::Min(1.0, ($now - $W.hitAt) / $SILK_PULL_MS)
    $slack = $SILK_SLACK + ($SILK_TAUT - $SILK_SLACK) * (1 - [Math]::Pow(1 - $pull, 2))
  }
  $span = [Math]::Sqrt(($tipX - $head.X) * ($tipX - $head.X) + ($tipY - $head.Y) * ($tipY - $head.Y))
  $W.line.Rope.Step($head.X, $head.Y, $tipX, $tipY, [Math]::Max(1.0, $span * $slack), $time, 0.09, 0.14, 2)
  $dragSpan = [Math]::Sqrt(($head.X - $W.ox) * ($head.X - $W.ox) + ($head.Y - $W.oy) * ($head.Y - $W.oy))
  $W.drag.Rope.Step($W.ox, $W.oy, $head.X, $head.Y, [Math]::Max(1.0, $dragSpan * $DRAG_SLACK), $time + 3.1, 0.11, 0.2, 2)
  foreach ($line in @($W.line, $W.drag)) {
    $line.Main.Points = $line.Rope.Points(0.0, $time, 0.0)
    $line.Fiber.Points = $line.Rope.Points(0.9, $time, 1.7)
  }
}

# O fio de bits: sai da cabeça do mascote e chega ao alvo no tempo do disparo da teia; depois os bits
# escorrem por ele até o respingo, trocando de valor aqui e ali.
function Update-Trail($head, [double]$now, [double]$elapsed) {
  $flight = [Math]::Min(1.0, $elapsed / $WEB_SHOOT_MS)
  $reach = 1 - [Math]::Pow(1 - $flight, 3)
  $dx = ($W.x - $head.X) * $reach; $dy = ($W.y - $head.Y) * $reach
  $span = [Math]::Sqrt($dx * $dx + $dy * $dy)
  $count = [Math]::Min($TRAIL_MAX, [int][Math]::Floor($span / $TRAIL_SPACING))
  $spacing = if ($count -gt 0) { $span / $count } else { $TRAIL_SPACING }
  while ($W.trail.Count -lt $count) {
    $bit = New-Bit 9 $W.brush $webCanvas
    [void]$W.trail.Add($bit)
  }
  while ($W.trail.Count -gt $count) {
    $webCanvas.Children.Remove($W.trail[$W.trail.Count - 1])
    $W.trail.RemoveAt($W.trail.Count - 1)
  }
  if ($count -eq 0) { return }
  $flow = ($now * $TRAIL_FLOW) % $spacing
  for ($k = 0; $k -lt $count; $k++) {
    $along = ($k * $spacing + $flow) / $span
    $bit = $W.trail[$k]
    Set-BitAt $bit ($head.X + $dx * $along) ($head.Y + $dy * $along)
    $bit.Opacity = 0.45 + 0.55 * $along
  }
  if ($S.tick % 2 -eq 0) {
    $flip = $W.trail[(Get-Random -Maximum $count)]
    $flip.Text = if ($flip.Text -eq '0') { '1' } else { '0' }
  }
}

# O mascote vai soltando bits enquanto corre até o alvo; cada um voa num arco e, ao chegar, estoura em faíscas.
function Update-Bits($head, [double]$now) {
  if ($S.isRushing -and $W.fadeAt -eq 0 -and $now -ge $W.nextBitAt) {
    $W.nextBitAt = $now + $BIT_EVERY_MS
    $dx = $W.x - $head.X; $dy = $W.y - $head.Y
    $distance = [Math]::Max(1.0, [Math]::Sqrt($dx * $dx + $dy * $dy))
    $W.bits += @{
      Kind = 'fly'; El = New-Bit (11 + (Get-Random -Maximum 5)) $W.brush $webCanvas; T0 = $now
      Ms = [Math]::Max(160.0, [Math]::Min(650.0, $distance / $BIT_SPEED))
      Fx = $head.X; Fy = $head.Y; Nx = -$dy / $distance; Ny = $dx / $distance; Arc = (Get-Jitter 0.03) * $distance
    }
  }
  $alive = @()
  foreach ($bit in $W.bits) {
    $age = $now - $bit.T0
    $progress = $age / $bit.Ms
    if ($progress -ge 1) {
      $webCanvas.Children.Remove($bit.El)
      if ($bit.Kind -eq 'fly') {
        if ($W.hitAt -eq 0) { $W.hitAt = $now }
        for ($k = 0; $k -lt 3; $k++) {
          $angle = (Get-Random -Maximum 6283) / 1000.0
          $speed = 0.05 + (Get-Random -Maximum 100) / 1000.0
          $spark = New-Bit (6 + (Get-Random -Maximum 4)) $W.brush $webCanvas
          $alive += @{ Kind = 'spark'; El = $spark; T0 = $now; Ms = 380.0 + (Get-Random -Maximum 200)
            Fx = $W.x; Fy = $W.y; Vx = [Math]::Cos($angle) * $speed; Vy = [Math]::Sin($angle) * $speed - 0.08 }
        }
      }
      continue
    }
    if ($bit.Kind -eq 'fly') {
      $bend = $bit.Arc * [Math]::Sin([Math]::PI * $progress)
      $x = $bit.Fx + ($W.x - $bit.Fx) * $progress + $bit.Nx * $bend
      $y = $bit.Fy + ($W.y - $bit.Fy) * $progress + $bit.Ny * $bend
    } else {
      $x = $bit.Fx + $bit.Vx * $age
      $y = $bit.Fy + $bit.Vy * $age + $BIT_GRAVITY * $age * $age
      $bit.El.Opacity = 1 - $progress
    }
    Set-BitAt $bit.El $x $y
    $alive += $bit
  }
  $W.bits = $alive
  # O respingo pisca, um bit trocando de valor aqui e ali.
  if ($W.hitAt -gt 0 -and $S.tick % 2 -eq 0) {
    $texts = $W.splat.Texts
    $flip = $texts[(Get-Random -Maximum $texts.Count)]
    $flip.Text = if ($flip.Text -eq '0') { '1' } else { '0' }
  }
}

# Aranha, aranha 3D ou mascote: só um aparece; trocar no meio de um disparo o apaga.
function Set-Form([string]$form) {
  if ($form -eq 'r2d2' -and $null -eq $SPIDER_MODELS['r2d2'].Model -and $hasR2d2) {
    try {
      $script:r2d2 = New-Object R2D2
      [void]$r2Art.Children.Add($r2d2.View)
      $SPIDER_MODELS['r2d2'].Model = $r2d2
    } catch { Write-Log "r2d2: $($_.Exception.Message)" }
  }
  if ($form -eq 'r2d2' -and $null -eq $SPIDER_MODELS['r2d2'].Model) { $form = 'aranha3d-2' }
  if ($form -eq 'aranha3d-2' -and $null -eq $SPIDER_MODELS['aranha3d-2'].Model) { $form = 'aranha3d' }
  if ($form -eq 'aranha3d' -and $null -eq $SPIDER_MODELS['aranha3d'].Model) { $form = 'aranha' }
  if ($SPIDER_MODELS.ContainsKey($form)) {
    $script:spider3d = $SPIDER_MODELS[$form].Model
    $script:art3d = $SPIDER_MODELS[$form].Art
    $script:ART3D_SIZE = $SPIDER_MODELS[$form].Size
  }
  if ($form -eq 'mascote3d' -and $null -eq $mascot3d) { $form = 'mascote' }
  $S.form = $form
  $S.paintedMood = ''
  $isMascot = $form -eq 'mascote'
  $mascotArt3d.Visibility = if ($form -eq 'mascote3d') { 'Visible' } else { 'Collapsed' }
  $art.Visibility = if ($form -eq 'aranha') { 'Visible' } else { 'Collapsed' }
  foreach ($name in $SPIDER_MODELS.Keys) { $SPIDER_MODELS[$name].Art.Visibility = if ($form -eq $name) { 'Visible' } else { 'Collapsed' } }
  $mascot.Visibility = if ($isMascot) { 'Visible' } else { 'Collapsed' }
  $S.trip = ''; $S.depth = 1.0; $S.depthGoal = 1.0; $S.isFalling = $false
  $S.paintedMood = ''
  # Os mascotes seguram o painel: ele desce até as mãos erguidas e sobe e desce com elas.
  $lift = if ($isMascot) { -$MASCOT_LIFT_TOP } elseif ($form -eq 'mascote3d') { -$MASCOT3D_LIFT_TOP } else { 2 }
  $usagePanel.Margin = New-Object System.Windows.Thickness(0, 0, 0, $lift)
  $usagePanel.RenderTransform = if ($form -like 'mascote*') { $liftShift } else { $null }
  if ($W.isOn) { Stop-Web }
}

# De tempos em tempos o mascote vira de lado ou de costas e fica assim um tempinho; acenando ou dormindo, de frente.
$VIEW_EVERY_MS = 10000
$VIEW_SPREAD_MS = 15000
# Chance de, ao virar, ficar de lado (senão, de costas).
$VIEW_SIDE_PERCENT = 35
# No giro para ficar de costas (e para voltar), quanto tempo passa de lado.
$VIEW_TURN_MS = 800
$VIEW_MIN_MS = 5000
$VIEW_HOLD_SPREAD_MS = 4000
# De perfil ele fica mais tempo que de costas.
$SIDE_MIN_MS = 8000
$SIDE_SPREAD_MS = 5000

# Cada vista do mascote, em colunas de pixel do logo (de frente: corpo 3-14, braços 1-2 e 15-16, olhos 5 e 12,
# pernas 4, 6, 11 e 13). De lado, olhando para a direita: corpo mais estreito, um olho na frente, um braço só
# e duas perninhas, com o narizinho para fora; para a esquerda, o espelho disso. De costas, como de frente, sem os olhos.
$MASCOT_VIEWS = @{
  front = @{ Body = @(3, 12); Arms = @(@(1, 2), @(15, 2)); Eyes = @(5, 12); Legs = @(4, 6, 11, 13) }
  back = @{ Body = @(3, 12); Arms = @(@(1, 2), @(15, 2)); Eyes = @(); Legs = @(4, 6, 11, 13) }
  side = @{ Body = @(5, 8); Arms = @(, @(13, 2)); Eyes = @(10); Legs = @(6, 10) }
}

function Set-MascotView([string]$pose) {
  $now = Get-NowMs
  if ($S.view -ne 'front' -and $now -ge $S.viewUntil) {
    # Girando para ficar de costas ou para voltar de frente, passa um instante de lado.
    if ($S.turnTo -eq 'back') {
      $S.view = 'back'; $S.turnTo = 'front'
      $S.viewUntil = $now + $VIEW_MIN_MS + (Get-Random -Maximum $VIEW_HOLD_SPREAD_MS)
    }
    elseif ($S.view -eq 'back') {
      $S.view = 'side'; $S.turnTo = 'front'; $S.viewUntil = $now + $VIEW_TURN_MS
    }
    else {
      $S.view = 'front'; $S.turnTo = ''
      $S.nextViewAt = $now + $VIEW_EVERY_MS + (Get-Random -Maximum $VIEW_SPREAD_MS)
    }
  }
  elseif ($S.view -eq 'front' -and $now -ge $S.nextViewAt -and $pose -ne 'wave' -and $pose -ne 'tuck') {
    $S.view = 'side'
    $S.facing = if ((Get-Random -Maximum 2) -eq 0) { 1 } else { -1 }
    if ((Get-Random -Maximum 100) -lt $VIEW_SIDE_PERCENT) {
      $S.turnTo = 'front'
      $S.viewUntil = $now + $SIDE_MIN_MS + (Get-Random -Maximum $SIDE_SPREAD_MS)
    } else {
      $S.turnTo = 'back'; $S.viewUntil = $now + $VIEW_TURN_MS
    }
  }
  # De lado e andando, sempre olha para onde vai, até no meio de um giro: nunca anda de costas.
  $dx = $S.tx - $S.x
  if ($S.view -eq 'side' -and $pose -eq 'walk' -and [Math]::Abs($dx) -gt 2) { $S.facing = [Math]::Sign($dx) }
}

# O mascote em cada pose: andando, as perninhas alternam e o corpo balança; acenando, ergue o braço direito;
# dormindo, agacha e fecha os olhos.
function Set-Mascot([string]$pose) {
  Set-MascotView $pose
  $px = $MASCOT_PX
  # Com o uso à mostra, ele segura o painel com os braços erguidos, na vista em que estiver.
  $isLifting = $usagePanel.Visibility -eq 'Visible'
  $view = if ($pose -eq 'wave' -or $pose -eq 'tuck') { 'front' } else { $S.view }
  $shape = $MASCOT_VIEWS[$view]
  $isMirror = $view -eq 'side' -and $S.facing -lt 0
  # Uma coluna (e largura) do desenho, espelhada quando ele olha para a esquerda.
  $colAt = { param([double]$col, [double]$cols) $MASCOT_LEFT + $px * $(if ($isMirror) { 18 - $col - $cols } else { $col }) }
  $swing = [Math]::Sin($S.phase)
  $bob = 0.0
  if ($pose -eq 'walk') { $bob = -1.5 * [Math]::Abs($swing) }
  if ($pose -eq 'tuck') { $bob = 4.0 }
  $rise = 0.0
  if ($isLifting) { $rise = $LIFT_RISE * (1 - [Math]::Cos(2 * [Math]::PI * (Get-NowMs) / $LIFT_PERIOD_MS)) / 2 }
  $liftShift.Y = -$rise
  $mBody.Width = $shape.Body[1] * $px
  [System.Windows.Controls.Canvas]::SetLeft($mBody, (& $colAt $shape.Body[0] $shape.Body[1]))
  [System.Windows.Controls.Canvas]::SetTop($mBody, $MASCOT_TOP + $bob)
  $isAsleep = $S.mood -eq 'sleeping'
  $mNose.Visibility = if ($view -eq 'side') { 'Visible' } else { 'Collapsed' }
  [System.Windows.Controls.Canvas]::SetLeft($mNose, (& $colAt 13 1))
  [System.Windows.Controls.Canvas]::SetTop($mNose, $MASCOT_TOP + 2.5 * $px + $bob)
  $mBody.OpacityMask = if ($view -eq 'back') { $buttMask } else { $null }
  for ($i = 0; $i -lt 2; $i++) {
    $eye = $mEyes[$i]
    if ($i -ge $shape.Eyes.Count) { $eye.Visibility = 'Collapsed'; continue }
    $eye.Visibility = 'Visible'
    $eye.Height = if ($isAsleep) { 2.0 } else { 2 * $px }
    [System.Windows.Controls.Canvas]::SetLeft($eye, (& $colAt $shape.Eyes[$i] 1))
    [System.Windows.Controls.Canvas]::SetTop($eye, $MASCOT_TOP + $bob + $(if ($isAsleep) { 3.5 * $px } else { 2 * $px }))
  }
  for ($i = 0; $i -lt 2; $i++) {
    $arm = $mArms[$i]
    if ($i -ge $shape.Arms.Count) { $arm.Visibility = 'Collapsed'; continue }
    $arm.Visibility = 'Visible'
    $col = $shape.Arms[$i][0]; $cols = $shape.Arms[$i][1]
    if ($isLifting) {
      # Do ombro, colado ao corpo, até o alto do desenho, logo abaixo do painel; de perfil, o braço da frente.
      $shoulder = if ($col -lt $shape.Body[0]) { $shape.Body[0] - 1 } else { $shape.Body[0] + $shape.Body[1] }
      $arm.Width = $px; $arm.Height = $MASCOT_TOP + 6 * $px + $bob - $MASCOT_LIFT_TOP + $rise
      [System.Windows.Controls.Canvas]::SetLeft($arm, (& $colAt $shoulder 1))
      [System.Windows.Controls.Canvas]::SetTop($arm, $MASCOT_LIFT_TOP - $rise)
      continue
    }
    if ($pose -eq 'wave' -and $i -eq 1) {
      $wiggle = ([Math]::Floor($S.tick / 4) % 2) * 3
      $arm.Width = $px; $arm.Height = 4 * $px
      [System.Windows.Controls.Canvas]::SetLeft($arm, $MASCOT_LEFT + 15 * $px + $wiggle)
      [System.Windows.Controls.Canvas]::SetTop($arm, $MASCOT_TOP - 2 * $px + $bob)
      continue
    }
    $arm.Width = $cols * $px; $arm.Height = 2 * $px
    [System.Windows.Controls.Canvas]::SetLeft($arm, (& $colAt $col $cols))
    [System.Windows.Controls.Canvas]::SetTop($arm, $MASCOT_TOP + 4 * $px + $bob)
  }
  for ($i = 0; $i -lt 4; $i++) {
    $leg = $mLegs[$i]
    if ($i -ge $shape.Legs.Count) { $leg.Visibility = 'Collapsed'; continue }
    $leg.Visibility = 'Visible'
    $isGroupA = ($i % 2) -eq 0
    $lift = 0.0
    if ($pose -eq 'walk') { $lift = 3 * [Math]::Max(0, $(if ($isGroupA) { $swing } else { -$swing })) }
    [System.Windows.Controls.Canvas]::SetLeft($leg, (& $colAt $shape.Legs[$i] 1))
    [System.Windows.Controls.Canvas]::SetTop($leg, $MASCOT_TOP + 8 * $px + $bob)
    $leg.Height = [Math]::Max(1.0, 2 * $px - $bob - $lift)
  }
}

# --- a aranha 3D em movimento ---
# De vez em quando, passeando, ela sai de cena pela profundidade: vira de costas e vai embora, encolhendo ao longe,
# e volta de frente, crescendo; ou chega bem perto da tela, grande, de frente, com as patas da frente erguidas.
$TRIP_EVERY_MS = 35000
$TRIP_SPREAD_MS = 45000
$TRIP_AWAY_PERCENT = 75
$DEPTH_FAR = 0.3
$DEPTH_NEAR = 3.0
$TRIP_FAR_MS = 2500
$TRIP_NEAR_MS = 4500
# Depois de chegar perto, ela gira de costas no lugar (esse tempo) antes de ir embora andando.
$TRIP_TURN_MS = 900
$DEPTH_EASE = 0.03
# Chegando perto e voltando, anda a passo constante (tanto de profundidade por quadro), e as patas acompanham:
# ciclos da marcha por unidade de profundidade.
$DEPTH_WALK = 0.02
$DEPTH_GAIT = 5.0
# Indo para o fundo e voltando: mais devagar (é longe) e subindo só um pouco na tela.
$DEPTH_WALK_FAR = 0.012
$TRIP_RISE_PX = 90
# Quantos pixels ela anda num ciclo da marcha, no tamanho normal: os pés ficam presos no chão.
$GAIT_STEP_PX = 23.0
# Girando: no máximo tantos graus por quadro, e quantos graus valem uma passada.
$TURN_MAX_DEG = 9.0
$TURN_DEG_PER_STEP = 70.0
# Andando, se o corpo está virado mais que isso para longe do caminho, primeiro gira no lugar.
$TURN_IN_PLACE_DEG = 40.0

function Start-Trip {
  $area = Get-Area
  $S.homeX = $S.x; $S.homeY = $S.y
  if ((Get-Random -Maximum 100) -lt $TRIP_AWAY_PERCENT) {
    $S.trip = 'away'
    $S.depthGoal = $DEPTH_FAR
    $S.farX = [Math]::Max($area.Left + 60, [Math]::Min($area.Right - 60, $S.x + (Get-Random -Minimum -40 -Maximum 41)))
    $S.farY = [Math]::Max($area.Top + 60, $S.y - $TRIP_RISE_PX)
  } else {
    $S.trip = 'near'
    $S.depthGoal = $DEPTH_NEAR
    $S.tripUntil = 0
  }
}

# Indo ou voltando do fundo, o lugar na tela acompanha a profundidade: de casa (perto) até o ponto lá longe.
function Set-TripSpot {
  $progress = [Math]::Max(0.0, [Math]::Min(1.0, (1 - $S.depth) / (1 - $DEPTH_FAR)))
  $S.x = $S.homeX + ($S.farX - $S.homeX) * $progress
  $S.y = $S.homeY + ($S.farY - $S.homeY) * $progress
  $S.tx = $S.x; $S.ty = $S.y
}

# Avança o passeio pela profundidade; diz se ele cuidou do movimento neste quadro (e qual pose usar).
function Step-Trip {
  $now = Get-NowMs
  switch ($S.trip) {
    # Vai embora de costas, encolhendo e subindo um pouco na tela (a perspectiva), espera lá no fundo e volta de frente.
    'away' {
      Set-TripSpot
      if ($S.depth -le $DEPTH_FAR + 0.005) { $S.trip = 'far'; $S.tripUntil = $now + $TRIP_FAR_MS; return 'stand' }
      return 'depart'
    }
    'far' {
      if ($now -lt $S.tripUntil) { return 'stand' }
      $S.trip = 'back'; $S.depthGoal = 1.0
      return 'stand'
    }
    'back' {
      Set-TripSpot
      if ($S.depth -ge 0.995) { $S.trip = ''; $S.tx = $S.x; $S.ty = $S.y; return 'stand' }
      return 'approach'
    }
    # Vem andando de frente até bem perto, fica um tempo de braços (ou patas) erguidos e volta de ré.
    'near' {
      Set-Heading 180
      if ($S.depth -lt $DEPTH_NEAR - 0.01) { return 'approach' }
      if ($S.tripUntil -eq 0) { $S.tripUntil = $now + $TRIP_NEAR_MS }
      if ($now -ge $S.tripUntil) { $S.trip = 'leave'; $S.depthGoal = 1.0; $S.tripTurnUntil = $now + $TRIP_TURN_MS }
      return 'rear'
    }
    # Vira de costas e vai embora andando para a frente, encolhendo; chegando, vira de frente de novo.
    'leave' {
      Set-Heading 180
      if ($S.depth -le 1.01) { $S.trip = ''; return 'stand' }
      return 'depart'
    }
  }
  return ''
}

# Passeando à toa: sem visita correndo, sem aceno, sem esperar você e sem o painel de uso.
function Test-Roaming([bool]$isHolding) {
  return $S.mood -in @('running', 'background', 'done', 'failed') -and -not $isHolding -and -not $S.isRushing -and
    $S.greet -eq 0 -and $usagePanel.Visibility -ne 'Visible'
}

# O que as formas 3D têm em comum: os passeios pela profundidade, o tamanho que ela dá ao desenho e a marcha
# pelo quanto andou na tela (no tamanho em que está). Devolve a pose (o passeio pode trocá-la) e o quanto andou.
function Update-Depth3D([string]$pose, [bool]$isHolding, $element, [double]$baseSize, [double]$stepPx) {
  $now = Get-NowMs
  $isRoaming = Test-Roaming $isHolding
  if ($S.trip -ne '' -and -not $isRoaming) { $S.trip = ''; $S.depthGoal = 1.0 }
  $isTurning = $S.trip -eq 'leave' -and $now -lt $S.tripTurnUntil
  if ($S.trip -eq '' -and $isRoaming -and -not $S.isFalling -and $now -ge $S.nextTripAt) {
    $S.nextTripAt = $now + $TRIP_EVERY_MS + (Get-Random -Maximum $TRIP_SPREAD_MS)
    Start-Trip
  }
  if ($S.trip -ne '') { $tripPose = Step-Trip; if ($tripPose -ne '') { $pose = $tripPose } }
  # Indo e vindo da tela anda a passo constante, e a marcha conta esse andar (de ré, conta para trás).
  $before = $S.depth
  if ($isTurning) {
    # Girando no lugar: as patas vão dando passinhos.
    $S.gait += 0.05
  }
  elseif ($S.trip -in @('near', 'leave', 'away', 'far', 'back')) {
    $isFar = $S.trip -in @('away', 'far', 'back')
    $gap = $S.depthGoal - $S.depth
    $S.depth += [Math]::Sign($gap) * [Math]::Min([Math]::Abs($gap), $(if ($isFar) { $DEPTH_WALK_FAR } else { $DEPTH_WALK }))
    # Sempre anda para a frente: chegando de frente, indo embora de costas.
    $S.gait += [Math]::Abs($S.depth - $before) * $DEPTH_GAIT * $(if ($isFar) { 1.5 } else { 1.0 })
  }
  elseif ([Math]::Abs($S.depth - 1.0) -gt 0.02 -and $S.depthGoal -eq 1.0) {
    # Passeio interrompido no meio: volta ao tamanho normal andando (de costas para encolher, de frente para
    # crescer), não encolhendo parada. Se já está andando para outro lugar, segue andando para lá.
    $S.depth += [Math]::Sign(1.0 - $S.depth) * [Math]::Min([Math]::Abs(1.0 - $S.depth), $DEPTH_WALK)
    $S.gait += [Math]::Abs($S.depth - $before) * $DEPTH_GAIT
    if ($pose -notin @('walk', 'tuck')) { $pose = if ($S.depth -gt 1.0) { 'depart' } else { 'approach' } }
  }
  else { $S.depth += ($S.depthGoal - $S.depth) * $DEPTH_EASE }
  $size = $baseSize * $S.depth
  $element.Width = $size; $element.Height = $size
  $moved = [Math]::Sqrt(($S.x - $S.lastX) * ($S.x - $S.lastX) + ($S.y - $S.lastY) * ($S.y - $S.lastY))
  $S.lastX = $S.x; $S.lastY = $S.y
  if ($moved -lt 40) { $S.gait += $moved / ($stepPx * [Math]::Max(0.2, $S.depth)) }
  return @($pose, $moved)
}

# Um quadro da aranha 3D: profundidade, câmera, marcha pelo quanto andou, pose. Devolve a pose (pode mudar).
function Update-Spider3D([string]$pose, [bool]$isHolding) {
  $now = Get-NowMs
  $pose, $moved = Update-Depth3D $pose $isHolding $art3d $ART3D_SIZE $GAIT_STEP_PX
  # Acenando, ela se vira para você; senão, olha para onde anda.
  $want = if ($pose -in @('wave', 'rear', 'approach', 'retreat')) { 180.0 } elseif ($pose -eq 'depart') { 0.0 } else { $S.heading }
  # Gira como bicho de verdade: numa velocidade limitada, desacelerando no fim, e dando passos enquanto gira
  # (uma passada a cada uns 70 graus), em vez de rodar parada como num prato.
  $delta = (($want - $S.heading3d + 540) % 360) - 180
  $turnStep = [Math]::Sign($delta) * [Math]::Min([Math]::Abs($delta), [Math]::Max(1.0, [Math]::Min($TURN_MAX_DEG, [Math]::Abs($delta) * 0.3)))
  $S.heading3d += $turnStep
  $S.gait += [Math]::Abs($turnStep) / $TURN_DEG_PER_STEP
  $isTurning = [Math]::Abs($turnStep) -gt 0.6
  # Perto, a câmera desce e a vê de frente; longe, mais rasante, como quem olha para o fundo.
  $elevation = 55.0
  if ($S.depth -gt 1) { $elevation -= [Math]::Min(1.0, ($S.depth - 1) / 2) * 33 }
  else { $elevation -= (1 - $S.depth) * 18 }
  # O R2 é alto e se vê melhor de frente: a câmera fica bem mais baixa.
  if ($S.form -eq 'r2d2') { $elevation = 18 + ($elevation - 55) * 0.45 }
  $raise = if ($pose -eq 'wave' -or $pose -eq 'rear') { 1.0 } else { 0.0 }
  $tucked = if ($pose -eq 'tuck') { 1.0 } else { 0.0 }
  $isWalking = ($pose -eq 'walk' -and $moved -gt 0.2) -or $pose -in @('approach', 'retreat', 'depart') -or ($isTurning -and $pose -notin @('tuck', 'rear', 'wave'))
  $isShivering = $S.mood -eq 'failed' -and -not $isWalking
  $spider3d.Update($S.gait, $(if ($isWalking) { 1.0 } else { 0.0 }), $S.heading3d, $elevation, $raise, $tucked, $now / 1000.0, $isShivering)
  $spider3d.SetEyes($eyes[0].Opacity)
  return $pose
}

# --- o mascote 3D em movimento ---
# Vez por outra, andando à toa, ele tropeça e cai de cara (o tombo todo é do modelo: cambaleia, despenca, amassa,
# levanta poeira, fica tonto e levanta se sacudindo); enquanto isso não sai do lugar.
$FALL_EVERY_MS = 45000
$FALL_SPREAD_MS = 60000
$MASCOT3D_STEP_PX = 14.0
# O painel desce até as mãos erguidas (pixels sobre o alto do desenho).
$MASCOT3D_LIFT_TOP = 14.0
# Pixels por unidade do modelo no tamanho normal: a câmera vê 28 unidades de largura.
$MASCOT3D_PX_PER_UNIT = $MASCOT3D_SIZE / 28.0

function Update-Mascot3D([string]$pose, [bool]$isHolding) {
  $now = Get-NowMs
  $pose, $moved = Update-Depth3D $pose $isHolding $mascotArt3d $MASCOT3D_SIZE $MASCOT3D_STEP_PX
  $isWalking = ($pose -eq 'walk' -and $moved -gt 0.2) -or $pose -in @('approach', 'retreat', 'depart')
  if ($isWalking -and $S.trip -eq '' -and (Test-Roaming $isHolding) -and $now -ge $S.nextFallAt) {
    $S.nextFallAt = $now + $FALL_EVERY_MS + (Get-Random -Maximum $FALL_SPREAD_MS)
    $mascot3d.Trip($now / 1000.0)
  }
  # Vira de lado e de costas como o de sempre, agora girando de verdade; de lado, olha para onde anda.
  Set-MascotView $pose
  $view = if ($pose -in @('wave', 'tuck', 'rear', 'approach', 'retreat')) { 'front' } elseif ($pose -eq 'depart') { 'back' } else { $S.view }
  $yaw = switch ($view) { 'back' { 180.0 } 'side' { 90.0 * $S.facing } default { 0.0 } }
  $isLifting = $usagePanel.Visibility -eq 'Visible'
  $rise = 0.0
  if ($isLifting) { $rise = $LIFT_RISE * (1 - [Math]::Cos(2 * [Math]::PI * $now / $LIFT_PERIOD_MS)) / 2 }
  $liftShift.Y = -$rise
  $lift = $rise / ($MASCOT3D_PX_PER_UNIT * [Math]::Max(0.2, $S.depth)) / 2
  $elevation = 16.0
  if ($S.depth -gt 1) { $elevation -= [Math]::Min(1.0, ($S.depth - 1) / 2) * 10 }
  else { $elevation += (1 - $S.depth) * 14 }
  $isAsleep = $S.mood -eq 'sleeping'
  $isShivering = $S.mood -eq 'failed' -and -not $isWalking
  $rearing = if ($pose -eq 'rear') { 1.0 } else { 0.0 }
  $mascot3d.Update($S.gait, $now / 1000.0, $isWalking, $yaw, $elevation, ($pose -eq 'wave'), $isLifting, $lift,
    $(if ($pose -eq 'tuck') { 1.0 } else { 0.0 }), $isAsleep, $isShivering, $rearing)
  $S.isFalling = $mascot3d.IsFalling
  return $pose
}

# Cada pata: quadril no pino, joelho para fora e para cima, pé no chão. As patas alternam em dois grupos.
function Set-Legs([string]$pose) {
  for ($i = 0; $i -lt 8; $i++) {
    $side = if ($i -lt 4) { -1.0 } else { 1.0 }
    $row = $i % 4
    $hipX = if ($side -lt 0) { $BODY_LEFT - 4 } else { $BODY_LEFT + $BODY_WIDTH + 4 }
    $hipY = $PIN_Y[$row]
    $isGroupA = (($row % 2) -eq 0) -xor ($side -gt 0)
    $swing = [Math]::Sin($S.phase)
    if (-not $isGroupA) { $swing = -$swing }
    $kneeX = $hipX + $side * 12; $kneeY = $hipY - 9
    $footX = $hipX + $side * 22; $footY = $hipY + $SPLAY[$row]
    if ($pose -eq 'walk') {
      $kneeY -= 3.5 * [Math]::Max(0, $swing)
      $footY += 4.5 * $swing
    }
    if ($pose -eq 'wave' -and $row -eq 0) {
      $wiggle = 3 * [Math]::Sin($S.tick * 0.55)
      $kneeX = $hipX + $side * 9; $kneeY = $hipY - 14
      $footX = $hipX + $side * 13 + $wiggle; $footY = $hipY - 27
    }
    if ($pose -eq 'tuck') {
      $kneeX = $hipX + $side * 7; $kneeY = $hipY - 4
      $footX = $hipX + $side * 11; $footY = $hipY + $SPLAY[$row] / 3
    }
    $points = New-Object System.Windows.Media.PointCollection
    $points.Add((New-Object System.Windows.Point($hipX, $hipY)))
    $points.Add((New-Object System.Windows.Point($kneeX, $kneeY)))
    $points.Add((New-Object System.Windows.Point($footX, $footY)))
    $legs[$i].Points = $points
  }
}

# Cor, transparência e legenda mudam só quando o humor ou o texto mudam.
function Set-Paint {
  $caption = if ($S.mood -eq 'sleeping') { "zZ · $($S.caption)" } else { $S.caption }
  if ($S.mood -eq $S.paintedMood -and $caption -eq $S.paintedCaption) { return }
  $S.paintedMood = $S.mood
  $S.paintedCaption = $caption
  $color = $Colors[$S.mood]
  $isAlert = $S.mood -eq 'waiting' -or $S.mood -eq 'failed'
  $legAlpha = if ($isAlert) { 255 } else { 175 }
  $legBrush = New-Brush $color ([byte]$legAlpha)
  foreach ($leg in $legs) { $leg.Stroke = $legBrush }
  $body.Stroke = New-Brush $color 255
  $eyeBrush = New-Brush $color 255
  $isAsleep = $S.mood -eq 'sleeping'
  foreach ($eye in $eyes) {
    $eye.Fill = $eyeBrush
    $eye.Height = if ($isAsleep) { 1.6 } else { 6 }
    [System.Windows.Controls.Canvas]::SetTop($eye, $(if ($isAsleep) { 39.5 } else { 37 }))
    $eye.Effect = if ($isAsleep) { $null } else { New-Glow $color 9 }
  }
  # A legenda abre com "Claude" em branco, para ficar claro de quem é o monitor; o resto vai na cor do estado.
  $label.Inlines.Clear()
  $brand = New-Object System.Windows.Documents.Run('Claude')
  $brand.Foreground = New-Brush '#f2f2f2' 245
  $brand.FontWeight = 'Bold'
  $state = New-Object System.Windows.Documents.Run(" · $caption")
  $state.Foreground = New-Brush $color 235
  $label.Inlines.Add($brand)
  $label.Inlines.Add($state)
  # A transparência vale para a aranha e a legenda; o gráfico de uso fica opaco, para ler bem.
  $art.Opacity = $Opacity[$S.mood]
  $mascot.Opacity = $Opacity[$S.mood] * $MASCOT_FADE
  # A 3D fica quase opaca, para o realismo; só dormindo esmaece um pouco.
  $art3d.Opacity = [Math]::Max(0.8, $Opacity[$S.mood])
  if ($null -ne $spider3d) { $spider3d.SetMood([System.Windows.Media.ColorConverter]::ConvertFromString($color)) }
  # O mascote 3D, como o de sempre, um pouco transparente, mas menos: o volume aparece melhor.
  $mascotArt3d.Opacity = [Math]::Max(0.7, $Opacity[$S.mood] * 0.9)
  if ($null -ne $mascot3d) { $mascot3d.SetColor([System.Windows.Media.ColorConverter]::ConvertFromString($color)) }
  $mascotBrush = New-Brush $color 255
  foreach ($block in @($mBody, $mNose) + $mArms + $mLegs) { $block.Fill = $mascotBrush }
  $mascotEye = New-Brush '#000000' 255
  foreach ($eye in $mEyes) { $eye.Fill = $mascotEye }
  $label.Opacity = $Opacity[$S.mood]
  foreach ($usage in $usageRows.Values) {
    $usage.Text.Foreground = New-Brush $color 255
    $usage.Track.Fill = New-Brush $color 80
    $usage.Fill.Fill = New-Brush $color 255
  }
}

function Get-Area { [System.Windows.SystemParameters]::WorkArea }

# Onde fica, na tela, o painel tmux de uma sessão: a janela do terminal dividida em células.
# O terminal do VS Code de uma sessão, em pixels da tela, como foi visto há pouco; $null se não há (ou ainda não achou).
function Get-VsCodeArea($report) {
  if (-not $hasVsCode -or [string]$report.host -ne 'vscode') { return $null }
  return [VsCodeTerminal]::Get([VsCodeTerminal]::FindWindow([string]$report.windowTitle))
}

# A última linha do painel onde o centro da figura pode ficar, longe da caixa de digitação e do rodapé.
# No VS Code o painel do terminal é baixo e as linhas são pequenas: as linhas de folga não cobrem a figura e a legenda
# que descem abaixo do centro dela, então a folga também conta a altura delas, em linhas.
function Get-BottomRow($report, $grid, [double]$inset) {
  $rows = [double]$INPUT_ROWS
  if ([string]$report.host -eq 'vscode' -and $grid.CellHeight -gt 0) {
    $art = switch ($S.form) { 'mascote3d' { $mascotArt3d.Height } { $_ -in @('aranha3d', 'aranha3d-2', 'r2d2') } { $art3d.Height } default { $ART_SIZE } }
    $belowPx = ($art / 2 + $CAPTION_ROOM_DIP) / $S.toDip
    $rows = [Math]::Max($rows, $INPUT_BOX_ROWS + [Math]::Ceiling($belowPx / $grid.CellHeight))
  }
  return [Math]::Max($inset, [double]$report.paneHeight - $rows)
}

function Get-PaneGrid($report) {
  if ($null -eq $report) { return $null }
  # No VS Code, o painel do terminal: cada coluna é uma fatia da largura dele, e cada linha tem a altura que o xterm usa.
  if ([string]$report.host -eq 'vscode') {
    $vs = Get-VsCodeArea $report
    if ($null -eq $vs -or -not $report.windowWidth) { return $null }
    return @{ Left = $vs.Left; Top = $vs.Top; CellWidth = $vs.Width / [double]$report.windowWidth; CellHeight = $vs.LineHeight }
  }
  # No herdr, a sessão já diz onde fica o texto do painel, em pixels da tela.
  if ($report.screen -and $report.paneWidth -and $report.paneHeight) {
    return @{
      Left = [double]$report.screen.left - [double]$report.paneLeft * [double]$report.screen.width / [double]$report.paneWidth
      Top = [double]$report.screen.top - [double]$report.paneTop * [double]$report.screen.height / [double]$report.paneHeight
      CellWidth = [double]$report.screen.width / [double]$report.paneWidth
      CellHeight = [double]$report.screen.height / [double]$report.paneHeight
    }
  }
  if (-not $report.windowWidth -or -not $report.windowHeight) { return $null }
  # Com várias janelas do terminal, a do tmux mais à frente; sem título de tmux, a mais à frente.
  $windows = @([SpiderNative]::TerminalWindows())
  if ($windows.Count -eq 0) { return $null }
  $tmuxWindow = $windows | Where-Object { [SpiderNative]::TitleOf($_) -like '*tmux*' } | Select-Object -First 1
  $handle = if ($null -ne $tmuxWindow) { $tmuxWindow } else { $windows[0] }
  $rect = New-Object SpiderNative+RECT
  if (-not [SpiderNative]::GetWindowRect($handle, [ref]$rect)) { return $null }
  $chrome = 40
  return @{
    Left = [double]$rect.Left; Top = [double]$rect.Top + $chrome
    CellWidth = ($rect.Right - $rect.Left) / [double]$report.windowWidth
    CellHeight = ($rect.Bottom - $rect.Top - $chrome) / ([double]$report.windowHeight + 1)
  }
}

# A sessão que a aranha visita: a última que começou a processar, enquanto durar a visita e ela seguir rodando.
function Get-Visit {
  if ($S.visitId -eq '' -or (Get-NowMs) -ge $S.visitUntil) { $S.visitId = ''; return $null }
  $current = $S.busy | Where-Object { $_.id -eq $S.visitId } | Select-Object -First 1
  if ($null -eq $current) { $S.visitId = '' }
  return $current
}

# Uma sessão começou (ou recomeçou) a processar: larga o que fazia e corre até o painel dela.
function Start-Visit($report, [bool]$isRevisit = $false) {
  $S.visitId = [string]$report.id
  $S.visitUntil = (Get-NowMs) + $VISIT_MIN_MS + (Get-Random -Maximum $VISIT_SPREAD_MS)
  # Sessão escondida: passa só um pouco no nome dela (na aba ou na barra lateral), para não ficar presa no canto.
  if ($report.isVisible -eq $false) { $S.visitUntil = (Get-NowMs) + $HIDDEN_VISIT_MS }
  $S.nextRevisitAt = (Get-NowMs) + $REVISIT_EVERY_MS + (Get-Random -Maximum $REVISIT_SPREAD_MS)
  $S.isRushing = $true
  $S.trip = ''; $S.depthGoal = 1.0
  # Uma sessão nova vale mais que a pausa para ler o uso.
  $S.holdUntil = 0
  $S.pause = 0
  $S.greet = 0
  Set-RandomTarget
  if (-not $isRevisit) { Start-Web }
}

# Um ponto sorteado na sessão visitada: correndo até ela, perto do ">" do prompt; depois, no painel todo
# (fora da caixa de digitação); fora de uma visita, na área toda.
function Set-RandomTarget {
  $visit = Get-Visit
  # A sessão está numa aba escondida do herdr: vai até a aba dela e fica por ali.
  $tab = if ($null -ne $visit) { Get-TabSpot $visit } else { $null }
  if ($null -ne $tab) {
    $S.tx = $tab.X + (Get-Random -Minimum -12 -Maximum 13)
    $S.ty = $tab.Y + (Get-Random -Maximum 10)
    return
  }
  $grid = Get-PaneGrid $visit
  if ($null -ne $grid) {
    $inset = 2.0
    $bottomRow = Get-BottomRow $visit $grid $inset
    if ($S.isRushing) {
      $firstCol = [Math]::Min($PROMPT_FIRST_COL, [double]$visit.paneWidth / 2)
      $lastCol = [Math]::Min($PROMPT_LAST_COL, [double]$visit.paneWidth - $inset)
      $topRow = [Math]::Max($inset, $bottomRow - $PROMPT_BAND_ROWS)
    } else {
      $firstCol = $inset
      $lastCol = [Math]::Max($inset + 1, [double]$visit.paneWidth - $inset)
      $topRow = $inset
    }
    $left = $grid.Left + ([double]$visit.paneLeft + $firstCol) * $grid.CellWidth
    $top = $grid.Top + ([double]$visit.paneTop + $topRow) * $grid.CellHeight
    $width = [Math]::Max(1.0, ($lastCol - $firstCol) * $grid.CellWidth)
    $height = [Math]::Max(1.0, ($bottomRow - $topRow) * $grid.CellHeight)
    $S.tx = ($left + (Get-Random -Maximum ([int]$width))) * $S.toDip
    $S.ty = ($top + (Get-Random -Maximum ([int]$height))) * $S.toDip
    return
  }
  $area = Get-Area
  $S.tx = $area.Left + 70 + (Get-Random -Minimum 0 -Maximum ([int][Math]::Max(1, $area.Width - 140)))
  $S.ty = $area.Top + 60 + (Get-Random -Minimum 0 -Maximum ([int][Math]::Max(1, $area.Height - 130)))
}

# Uma sessão que a aranha alcança: com o painel à vista ou, no herdr, com a aba na barra de tabs.
function Test-Reachable($report) { $report.isVisible -ne $false -or $null -ne $report.tabSpot -or $null -ne $report.tabCell }

# A aba (herdr) de uma sessão escondida, um pouco abaixo do nome, para não cobrir a barra; senão, nada.
# No herdr TUI, a aba ou o espaço na barra lateral vêm em células da janela do terminal.
function Get-TabSpot($report) {
  if ($report.isVisible -ne $false) { return $null }
  if ($null -ne $report.tabSpot) { return @{ X = [double]$report.tabSpot.x * $S.toDip; Y = ([double]$report.tabSpot.y + 26) * $S.toDip } }
  if ($null -eq $report.tabCell) { return $null }
  $grid = Get-PaneGrid $report
  if ($null -eq $grid) { return $null }
  $x = $grid.Left + ([double]$report.tabCell.col + 0.5) * $grid.CellWidth
  $y = $grid.Top + ([double]$report.tabCell.row + 1.6) * $grid.CellHeight
  return @{ X = $x * $S.toDip; Y = $y * $S.toDip }
}

# Fora do tmux e do herdr, o painel é a janela do terminal inteira (ou o painel do terminal no VS Code): as linhas
# saem do tamanho dela.
function Complete-Report($report) {
  if ([string]$report.host -eq 'vscode') {
    $vs = Get-VsCodeArea $report
    if ($null -eq $vs) { return }
    $rows = [Math]::Max(4, [Math]::Floor($vs.Height / $vs.LineHeight))
    $report | Add-Member -Force -NotePropertyName windowHeight -NotePropertyValue $rows
    $report | Add-Member -Force -NotePropertyName paneHeight -NotePropertyValue $rows
    return
  }
  if ([string]$report.host -ne 'wsl' -or -not $report.windowWidth -or $report.windowHeight) { return }
  $windows = @([SpiderNative]::TerminalWindows())
  if ($windows.Count -eq 0) { return }
  $rect = New-Object SpiderNative+RECT
  if (-not [SpiderNative]::GetWindowRect($windows[0], [ref]$rect)) { return }
  $cellWidth = ($rect.Right - $rect.Left) / [double]$report.windowWidth
  $rows = [Math]::Max(10, [Math]::Floor(($rect.Bottom - $rect.Top - 40) / ($cellWidth * 2.1)) - 1)
  $report | Add-Member -Force -NotePropertyName windowHeight -NotePropertyValue $rows
  $report | Add-Member -Force -NotePropertyName paneHeight -NotePropertyValue $rows
}

# Onde fica, na tela, o rodapé do painel tmux da sessão que espera você.
function Get-WaitSpot($report) {
  $area = Get-Area
  $fallback = @{ X = $area.Left + $area.Width / 2; Y = $area.Bottom - 200 }
  $tab = Get-TabSpot $report
  if ($null -ne $tab) { return $tab }
  $grid = Get-PaneGrid $report
  if ($null -eq $grid) { return $fallback }
  $px = $grid.Left + ([double]$report.paneLeft + [Math]::Min(($PROMPT_FIRST_COL + $PROMPT_LAST_COL) / 2, [double]$report.paneWidth / 2)) * $grid.CellWidth
  # Algumas linhas acima da caixa de digitação (e do rodapé), para não cobrir o que você escreve.
  $row = Get-BottomRow $report $grid 1.0
  $py = $grid.Top + ([double]$report.paneTop + $row) * $grid.CellHeight
  return @{ X = $px * $S.toDip; Y = $py * $S.toDip }
}

function Update-State {
  $now = Get-NowMs
  $toggle = Read-Json (Join-Path $StateDir 'switch.json')
  $S.isOn = -not ($null -ne $toggle -and $toggle.isOn -eq $false)
  $S.mode = if ($null -ne $toggle -and $toggle.place) { [string]$toggle.place } else { 'tela' }
  $form = if ($null -ne $toggle -and [string]$toggle.form -in @('mascote', 'aranha3d', 'aranha3d-2', 'mascote3d', 'r2d2')) { [string]$toggle.form } else { 'aranha' }
  # Uma figura extra nova, de vez em quando, vem como a outra aranha 3D (tarântula no lugar da viúva-negra e vice-versa).
  if ($S.isAltForm -and $form -like 'aranha3d*') { $form = if ($form -eq 'aranha3d') { 'aranha3d-2' } else { 'aranha3d' } }
  if ($form -ne $S.form) { Set-Form $form }
  $live = @()
  foreach ($file in @(Get-ChildItem -LiteralPath (Join-Path $StateDir 'sessions') -Filter '*.json' -ErrorAction SilentlyContinue)) {
    if (($now - ([DateTimeOffset]$file.LastWriteTimeUtc).ToUnixTimeMilliseconds()) -gt 10000) { continue }
    $report = Read-Json $file.FullName
    if ($null -eq $report -or $report.isGone -eq $true) { continue }
    if (($now - [int64]$report.heartbeatAt) -gt 6000) { continue }
    Complete-Report $report
    $live += $report
  }
  # Uma por sessão (opcional): a principal tem a sua sessão (a que roda há mais tempo quando o modo liga) e abre uma
  # figura extra para cada outra que está rodando. Cada extra fica presa à sua sessão de origem, só visita ela e
  # vai embora quando ela para de rodar. Se a sessão da principal para, ela adota a próxima que não tem figura.
  $S.multi = $null -ne $toggle -and $toggle.multi -eq $true
  $runningNow = @($live | Where-Object { [string]$_.mood -eq 'running' } | Sort-Object { [int64]$_.changedAt })
  $mine = $null
  if ($Follow -ne '') {
    $mine = $runningNow | Where-Object { [string]$_.id -eq $Follow } | Select-Object -First 1
    if (-not $S.multi -or -not $S.isOn -or $S.mode -ne 'tela' -or $null -eq $mine) { $S.isLeaving = $true }
    # (Um if que devolve um item só desembrulha a lista no PowerShell 5, e aí .Count some.)
    $live = @()
    if ($null -ne $mine) { $live = @($mine) }
  }
  else { Update-Companions $runningNow }
  # Com figuras extras, a principal não visita as sessões delas (fica com a sua e com as que esperam você).
  $others = @()
  if ($Follow -eq '' -and $S.multi -and $S.isOn) { $others = @($runningNow | ForEach-Object { [string]$_.id } | Where-Object { $_ -ne $S.ownId }) }
  $S.liveCount = $live.Count
  if ($live.Count -gt 0) { $S.lastLiveAt = $now }
  # A legenda conta sessões, cada uma uma vez pelo seu estado; parada é pronta, dormindo ou não.
  $mood = 'sleeping'; $running = 0; $runningSessions = 0; $backgroundSessions = 0; $readySessions = 0; $failedSessions = 0; $firstWaiting = $null
  foreach ($report in $live) {
    $reportMood = [string]$report.mood
    if ($Rank.ContainsKey($reportMood) -and $Rank[$reportMood] -gt $Rank[$mood]) { $mood = $reportMood }
    $running += [int]$report.running
    switch ($reportMood) {
      'running' { $runningSessions += 1 }
      'background' { $backgroundSessions += 1 }
      'failed' { $failedSessions += 1 }
      'waiting' { }
      default { $readySessions += 1 }
    }
    $isEarlier = $null -eq $firstWaiting -or [int64]$report.changedAt -lt [int64]$firstWaiting.changedAt
    if ($reportMood -eq 'waiting' -and $isEarlier) { $firstWaiting = $report }
  }
  $S.mood = $mood
  $S.running = $running
  if ($mood -ne 'sleeping') {
    $S.sleepSince = 0
    # Acordou da soneca: o uso some e volta ao ciclo de sempre.
    if ($S.isSnoozing) { $S.isSnoozing = $false; $usagePanel.Visibility = 'Collapsed'; $S.usageNextAt = $now + $USAGE_EVERY_MS }
  }
  elseif ($S.sleepSince -eq 0) { $S.sleepSince = $now }
  # O uso é da conta inteira, e cada sessão tem a leitura da sua última resposta. Numa janela o uso só
  # cresce: vale a da janela que reinicia por último e, nela, o maior percentual; janela vencida, 0%.
  $readings = @($live | ForEach-Object { @($_.limits) } | Where-Object { $null -ne $_ })
  $merged = @()
  foreach ($kind in $USAGE_KINDS.Keys) {
    $best = $readings | Where-Object { $_.kind -eq $kind } |
      Sort-Object @{ Expression = { [string]$_.resetsAt }; Descending = $true }, @{ Expression = { [double]$_.percentUsed }; Descending = $true } |
      Select-Object -First 1
    if ($null -eq $best) { continue }
    $percent = [double]$best.percentUsed
    $resets = [DateTimeOffset]::MinValue
    if ($best.resetsAt -and [DateTimeOffset]::TryParse([string]$best.resetsAt, [ref]$resets) -and $resets.ToUnixTimeMilliseconds() -lt $now) { $percent = 0.0 }
    $merged += @{ kind = $kind; percentUsed = $percent }
  }
  if ($merged.Count -gt 0) { $S.limits = $merged }
  $S.busy = @($live | Where-Object { [string]$_.mood -eq 'running' -and [string]$_.id -notin $others -and (Test-Reachable $_) })
  # Cada processamento é a sessão e o instante em que passou a rodar; um novo leva a aranha até lá.
  $runs = @{}; $fresh = $null
  foreach ($report in @($live | Where-Object { [string]$_.mood -eq 'running' -and [string]$_.id -notin $others })) {
    $key = "$($report.id):$($report.changedAt)"
    $runs[$key] = $true
    $isNewer = $null -eq $fresh -or [int64]$report.changedAt -gt [int64]$fresh.changedAt
    if (-not $S.seenRuns.ContainsKey($key) -and (Test-Reachable $report) -and $isNewer) { $fresh = $report }
  }
  $S.seenRuns = $runs
  if ($null -ne $fresh) { Start-Visit $fresh }
  # A figura extra, passeando à toa, volta de tempos em tempos até a sua sessão.
  elseif ($null -ne $mine -and $S.visitId -eq '' -and $now -ge $S.nextRevisitAt -and (Test-Reachable $mine)) { Start-Visit $mine $true }
  $S.waitSpot = if ($null -ne $firstWaiting) { Get-WaitSpot $firstWaiting } else { $null }
  # Uma espera é a sessão e o instante em que passou a esperar: o toque soa uma vez por espera.
  $S.waitKey = if ($null -ne $firstWaiting) { "$($firstWaiting.id):$($firstWaiting.changedAt)" } else { '' }
  if ($null -ne $firstWaiting) {
    $why = if ($firstWaiting.reason) { " · $($firstWaiting.reason)" } else { '' }
    $S.caption = "esperando você em $($firstWaiting.label)$why"
  } else {
    $parts = @()
    if ($runningSessions -gt 0) { $parts += "rodando $runningSessions" }
    if ($backgroundSessions -gt 0) { $parts += "segundo plano $backgroundSessions" }
    if ($failedSessions -gt 0) { $parts += "falhas $failedSessions" }
    if ($readySessions -gt 0) { $parts += "prontas $readySessions" }
    $S.caption = if ($parts.Count -gt 0) { $parts -join ' · ' } else { 'tudo calmo' }
  }
  if ($null -ne $mine) { $S.caption = "rodando · $($mine.label)" }
  # Só a principal avisa onde está e onde fica a janela do herdr.
  if ($Follow -ne '') { return }
  # A janela do herdr, para as sessões de lá saberem onde seus painéis caem na tela.
  $herdr = $null
  $herdrHandle = [SpiderNative]::HerdrWindow()
  $herdrRect = New-Object SpiderNative+RECT
  if ($herdrHandle -ne [IntPtr]::Zero -and [SpiderNative]::GetWindowRect($herdrHandle, [ref]$herdrRect)) {
    $herdr = @{ left = $herdrRect.Left; top = $herdrRect.Top; width = $herdrRect.Right - $herdrRect.Left; height = $herdrRect.Bottom - $herdrRect.Top }
  }
  $beat = @{ beatAt = $now; x = [int]$S.x; y = [int]$S.y; mood = $S.mood; isVisible = $win.IsVisible; herdr = $herdr } | ConvertTo-Json -Compress
  try { [System.IO.File]::WriteAllText((Join-Path $StateDir 'overlay.json'), $beat) } catch { }
}

# Modo uma por sessão: abre uma figura extra (este mesmo script com -Follow) para cada sessão rodando além da
# mais antiga. Cada extra se fecha sozinha quando não é mais necessária; uma repetida sai pelo mutex.
function Test-Companion([string]$id) {
  $process = $S.companions[$id]
  if ($null -ne $process -and -not $process.HasExited) { return $true }
  # Uma extra aberta por uma principal anterior (a tela reiniciou): o mutex dela diz que está viva.
  $existing = $null
  if ([System.Threading.Mutex]::TryOpenExisting('Local\ClaudeSpiderOverlay-' + ($id -replace '[^A-Za-z0-9_-]', '_'), [ref]$existing)) {
    $existing.Dispose()
    return $true
  }
  return $false
}

function Update-Companions($runningNow) {
  if (-not $S.multi -or -not $S.isOn -or $S.mode -ne 'tela') { $S.ownId = ''; return }
  $ids = @($runningNow | ForEach-Object { [string]$_.id })
  if ($S.ownId -notin $ids) {
    $S.ownId = ''
    foreach ($id in $ids) { if (-not (Test-Companion $id)) { $S.ownId = $id; break } }
  }
  foreach ($report in $runningNow) {
    $id = [string]$report.id
    if ($id -eq $S.ownId -or (Test-Companion $id)) { continue }
    try {
      $S.companions[$id] = Start-Process -FilePath 'powershell.exe' -WindowStyle Hidden -PassThru -ArgumentList @(
        '-NoProfile', '-STA', '-ExecutionPolicy', 'Bypass', '-WindowStyle', 'Hidden',
        '-File', "`"$PSCommandPath`"", '-StateDir', "`"$StateDir`"", '-Follow', "`"$id`"")
    } catch { Write-Log "figura extra $($id): $($_.Exception.Message)" }
  }
}

# Anda até o alvo; o passo das patas acompanha a distância e o corpo vira para onde vai.
function Step-Toward([double]$speed) {
  $dx = $S.tx - $S.x
  $dy = $S.ty - $S.y
  $distance = [Math]::Sqrt($dx * $dx + $dy * $dy)
  if ($distance -le $speed) { $S.x = $S.tx; $S.y = $S.ty; return $true }
  $angle = [Math]::Atan2($dy, $dx) * 180 / [Math]::PI + 90
  # As aranhas 3D não deslizam de lado: viram o corpo para o caminho (girando no lugar se a curva é fechada)
  # e só então andam, mais devagar enquanto ainda estão tortas.
  if ($SPIDER_MODELS.ContainsKey($S.form)) {
    $S.heading = $angle
    $off = [Math]::Abs((($angle - $S.heading3d + 540) % 360) - 180)
    if ($off -gt $TURN_IN_PLACE_DEG) { return $false }
    $speed *= [Math]::Max(0.2, [Math]::Cos($off * [Math]::PI / 180))
  }
  $S.x += $dx / $distance * $speed
  $S.y += $dy / $distance * $speed
  $S.phase += $speed * 0.32
  if (-not $SPIDER_MODELS.ContainsKey($S.form)) { Set-Heading $angle }
  return $false
}

function Set-Heading([double]$angle) {
  $delta = (($angle - $S.heading + 540) % 360) - 180
  $S.heading += $delta * 0.18
  $turn.Angle = $S.heading
}

function Invoke-Tick {
  $S.tick += 1
  if ($S.tick % $SYNC_EVERY_TICKS -eq 1) { Update-State }
  # Figura extra indo embora: esmaece em meio segundo e fecha.
  if ($S.isLeaving) {
    $win.Opacity -= 0.1
    if ($win.Opacity -le 0.05 -or -not $win.IsVisible) { $app.Shutdown(); return }
  }
  if ((Get-NowMs) - $S.lastLiveAt -gt $QUIT_AFTER_MS) { $app.Shutdown(); return }
  $shouldShow = $S.isOn -and $S.mode -eq 'tela' -and $S.liveCount -gt 0
  if (-not $shouldShow) {
    if ($win.IsVisible) { $win.Hide() }
    if ($W.isOn) { Stop-Web }
    return
  }
  if (-not $win.IsVisible) { $win.Show() }
  Set-Paint
  $pose = 'stand'; $offsetX = 0.0; $offsetY = 0.0
  # Parada enquanto você lê o uso ou com a teia grande saindo dela; quem espera você ainda a chama na hora.
  $isHolding = ((Get-NowMs) -lt $S.holdUntil -or $S.bigWebAt -ne 0) -and $S.mood -ne 'waiting'
  if ($isHolding) { $pose = $(if ($S.mood -eq 'sleeping') { 'tuck' } else { 'stand' }) }
  # A aranha 3D num passeio pela profundidade: quem a move é o passeio (Update-Spider3D).
  elseif ($S.trip -ne '' -or $S.isFalling) { $pose = 'stand' }
  else { switch ($S.mood) {
    'waiting' {
      $S.tx = $S.waitSpot.X; $S.ty = $S.waitSpot.Y
      if (Step-Toward 12) {
        if ($S.chimedKey -ne $S.waitKey) { $S.chimedKey = $S.waitKey; Invoke-Chime }
        $pose = 'wave'
        Set-Heading 0
        $offsetY = -3 * [Math]::Abs([Math]::Sin($S.tick * 0.3))
        $blink = ([Math]::Floor($S.tick / 6) % 2) -eq 0
        foreach ($eye in $eyes) { $eye.Opacity = if ($blink) { 1.0 } else { 0.35 } }
      } else { $pose = 'walk' }
    }
    'sleeping' { $pose = 'tuck' }
    'done' {
      if ($S.pause -gt 0) { $S.pause -= 1 }
      elseif (Step-Toward 1.6) { $S.pause = 120 + (Get-Random -Maximum 160); Set-RandomTarget }
      else { $pose = 'walk' }
    }
    default {
      # Rodando, em segundo plano ou com falha: passeia no painel da sessão que começou por último e, acabada a visita,
      # pela tela toda; ao chegar correndo numa sessão nova, acena; parada numa falha, treme.
      $isVisitOver = $S.visitId -ne '' -and ((Get-NowMs) -ge $S.visitUntil -or
        -not ($S.busy | Where-Object { $_.id -eq $S.visitId }))
      if ($isVisitOver) { $S.visitId = ''; $S.isRushing = $false; $S.pause = 0; $S.greet = 0; Set-RandomTarget }
      $speed = if ($S.isRushing) { $RUSH_SPEED } else { 2.5 + [Math]::Min(3, $S.running) }
      if ($S.greet -gt 0) {
        $S.greet -= 1
        $pose = 'wave'
        Set-Heading 0
      }
      elseif ($S.pause -gt 0) { $S.pause -= 1 }
      elseif (Step-Toward $speed) {
        if ($S.isRushing) {
          $S.isRushing = $false; $S.greet = $GREET_TICKS
          if ($S.form -eq 'r2d2' -and (Get-Random -Maximum 100) -lt 60) { Invoke-R2Voice; $r2Talk.nextAt = (Get-NowMs) + $R2_TALK_EVERY_MS }
        }
        Set-RandomTarget
        if ($S.greet -eq 0 -and (Get-Random -Maximum 100) -lt 35) { $S.pause = 15 + (Get-Random -Maximum 45) }
      }
      else { $pose = 'walk' }
      if ($S.mood -eq 'failed' -and $pose -ne 'walk') { $offsetX = if ($S.tick % 2 -eq 0) { 3.0 } else { -3.0 } }
    }
  } }
  if ($S.mood -ne 'waiting') { foreach ($eye in $eyes) { $eye.Opacity = 1.0 } }
  if ($S.form -eq 'mascote') {
    foreach ($eye in $mEyes) { $eye.Opacity = $eyes[0].Opacity }
    Set-Mascot $pose
  }
  elseif ($SPIDER_MODELS.ContainsKey($S.form)) { $pose = Update-Spider3D $pose $isHolding }
  elseif ($S.form -eq 'mascote3d') { $pose = Update-Mascot3D $pose $isHolding }
  else { Set-Legs $pose }
  # O painel de uso entra e sai antes de posicionar a janela, e o tamanho dela é medido na hora: senão ela
  # cresce depois de posta no lugar e a aranha pula por um quadro.
  Update-Usage
  Update-UsageFade
  $win.UpdateLayout()
  $win.Left = $S.x - $win.ActualWidth / 2 + $offsetX
  $usageHeight = if ($usagePanel.Visibility -eq 'Visible') { $usagePanel.ActualHeight + $usagePanel.Margin.Bottom } else { 0.0 }
  $artHalf = switch ($S.form) { 'aranha3d' { $art3d.Height / 2 } 'aranha3d-2' { $art3d.Height / 2 } 'r2d2' { $art3d.Height / 2 } 'mascote3d' { $mascotArt3d.Height / 2 } default { $ART_SIZE / 2 } }
  $win.Top = $S.y - $artHalf - $usageHeight + $offsetY
  Update-Web
  Update-MouseHide
  Update-R2Voice
}

# O painel de uso aparece e some esmaecendo, em vez de piscar.
$USAGE_FADE_STEP = 0.12
function Update-UsageFade {
  if ($usagePanel.Visibility -ne 'Visible') { return }
  if ($S.isUsageFading) {
    $usagePanel.Opacity = [Math]::Max(0.0, $usagePanel.Opacity - $USAGE_FADE_STEP)
    if ($usagePanel.Opacity -le 0) { $usagePanel.Visibility = 'Collapsed'; $S.isUsageFading = $false }
    return
  }
  if ($usagePanel.Opacity -lt 1) { $usagePanel.Opacity = [Math]::Min(1.0, $usagePanel.Opacity + $USAGE_FADE_STEP) }
}

# A cada $USAGE_EVERY_MS mostra o uso por $USAGE_SHOW_MS, acima da aranha; depois some.
# Em soneca não há ciclo: o uso fica à mostra, com a leitura que as sessões fizeram ao entrar nela.
function Update-Usage {
  if ($Follow -ne '') { return }
  $now = Get-NowMs
  $isSnooze = $S.mood -eq 'sleeping' -and $S.sleepSince -gt 0 -and ($now - $S.sleepSince) -ge $SNOOZE_AFTER_MS
  if ($isSnooze) {
    $isEntering = -not $S.isSnoozing
    $S.isSnoozing = $true
    if (-not $isEntering -and $S.tick % $SYNC_EVERY_TICKS -ne 1) { return }
    $beeps = Show-Usage
    if ($isEntering) { Invoke-Beeps $beeps }
    return
  }
  if ($usagePanel.Visibility -eq 'Visible' -and $now -ge $S.usageUntil) { $S.isUsageFading = $true }
  if ($now -lt $S.usageNextAt) { return }
  $S.usageNextAt = $now + $USAGE_EVERY_MS
  $beeps = Show-Usage
  if ($usagePanel.Visibility -ne 'Visible') { return }
  $S.usageUntil = $now + $USAGE_SHOW_MS
  $S.holdUntil = $now + $USAGE_HOLD_MS
  if ($beeps -le 0) { $S.alertRounds = 0; return }
  $S.alertRounds += 1
  if (($S.alertRounds - 1) % $BEEP_EVERY_ROUNDS -eq 0) { Invoke-Beeps $beeps }
}

# Põe no painel a leitura de uso atual e diz quantos bips ela pede; sem leitura, nada aparece.
function Show-Usage {
  $shown = 0; $beeps = 0
  foreach ($kind in $USAGE_KINDS.Keys) {
    $usage = $usageRows[$kind]
    $limit = $S.limits | Where-Object { $_.kind -eq $kind } | Select-Object -First 1
    if ($null -eq $limit) { $usage.Row.Visibility = 'Collapsed'; continue }
    $percent = [Math]::Max(0.0, [Math]::Min(100.0, [double]$limit.percentUsed))
    $usage.Text.Text = '{0} {1}%' -f $USAGE_KINDS[$kind], [Math]::Round($percent)
    $usage.Fill.Width = $USAGE_BAR_WIDTH * $percent / 100
    $usage.Row.Visibility = 'Visible'
    $shown += 1
    if ($percent -gt $USAGE_ALERT_PERCENT) { $beeps = 1 }
  }
  if ($shown -gt 0) {
    if ($usagePanel.Visibility -ne 'Visible') { $usagePanel.Opacity = 0.0 }
    $usagePanel.Visibility = 'Visible'
    $S.isUsageFading = $false
  }

  return $beeps
}

# Mouse em cima da aranha: ela some para não cobrir o que você lê, e só volta quando o mouse sai do lugar.
# Com várias figuras na tela, o mouse em cima de uma esconde todas: quem é tocada grava a hora num pedacinho de
# memória com nome, que todas leem; cada uma volta quando o mouse se mexe.
$hideShared = $null
try {
  $hideShared = [System.IO.MemoryMappedFiles.MemoryMappedFile]::CreateOrOpen('Local\ClaudeSpiderHide', 8)
  $hideStamp = $hideShared.CreateViewAccessor(0, 8)
} catch { Write-Log "esconder junto: $($_.Exception.Message)" }

function Update-MouseHide {
  $point = New-Object SpiderNative+POINT
  if (-not [SpiderNative]::GetCursorPos([ref]$point)) { return }
  $mx = $point.X * $S.toDip; $my = $point.Y * $S.toDip
  if ($S.isHiddenByMouse) {
    $moved = [Math]::Sqrt(($mx - $S.hideX) * ($mx - $S.hideX) + ($my - $S.hideY) * ($my - $S.hideY))
    if ($moved -ge $MOUSE_MOVE_DIP) { $S.isHiddenByMouse = $false }
  }
  $isOver = $mx -ge $win.Left -and $mx -le ($win.Left + $win.ActualWidth) -and
    $my -ge $win.Top -and $my -le ($win.Top + $win.ActualHeight)
  $stamp = if ($null -ne $hideShared) { $hideStamp.ReadInt64(0) } else { 0 }
  if (-not $S.isHiddenByMouse -and $isOver) {
    $S.isHiddenByMouse = $true; $S.hideX = $mx; $S.hideY = $my
    $stamp = [DateTime]::UtcNow.Ticks
    if ($null -ne $hideShared) { $hideStamp.Write(0, [long]$stamp) }
  }
  elseif ($stamp -ne $S.hideStamp -and $S.hideStamp -ne 0 -and -not $S.isHiddenByMouse) {
    # Outra figura foi tocada agora há pouco: esconde também, até o mouse se mexer.
    if (([DateTime]::UtcNow.Ticks - $stamp) -lt 10000000) { $S.isHiddenByMouse = $true; $S.hideX = $mx; $S.hideY = $my }
  }
  $S.hideStamp = $stamp
  $look = if ($S.isHiddenByMouse) { 'Hidden' } else { 'Visible' }
  if ($panel.Visibility -ne $look) { $panel.Visibility = $look; $webCanvas.Visibility = $look }
}

$area = Get-Area
$S.x = $area.Right - 160
$S.y = $area.Bottom - 120
Set-RandomTarget
Set-Legs 'stand'

$app = New-Object System.Windows.Application
$app.ShutdownMode = 'OnExplicitShutdown'
$timer = New-Object System.Windows.Threading.DispatcherTimer
$timer.Interval = [TimeSpan]::FromMilliseconds($TICK_MS)
if ($Follow -ne '') { $S.isAltForm = (Get-Random -Maximum 100) -lt $ALT_FORM_PERCENT }
$timer.Add_Tick({ try { Invoke-Tick; Update-BigWeb } catch { Write-Log $_.Exception.Message } })
Write-Log "start $StateDir $(if ($Follow) { "(figura extra de $Follow)" })"
$timer.Start()
[void]$app.Run()
$timer.Stop()
$mutex.ReleaseMutex()
Write-Log 'stop'
