# Checagem do overlay do Windows, sem abrir janela: o PowerShell lê o script sem erro de sintaxe, e cada arquivo C#
# compila como o overlay compila (as mesmas referências e o mesmo agrupamento). Roda no CI (windows-latest) e à mão:
#   powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/overlay-check.ps1
$ErrorActionPreference = 'Stop'
$overlay = Join-Path (Split-Path $PSScriptRoot -Parent) 'overlay'
$failed = 0

$errors = $null
[void][System.Management.Automation.Language.Parser]::ParseFile((Join-Path $overlay 'spider-overlay.ps1'), [ref]$null, [ref]$errors)
if ($errors.Count -gt 0) {
  $failed++
  foreach ($e in $errors) { Write-Host "spider-overlay.ps1:$($e.Extent.StartLineNumber): $($e.Message)" }
} else { Write-Host 'ok   spider-overlay.ps1 (sintaxe)' }

Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase, System.Xaml, UIAutomationClient, UIAutomationTypes
$wpf = @([System.Windows.Point].Assembly.Location, [System.Windows.Media.PointCollection].Assembly.Location)
$refs3d = $wpf + @([System.Windows.Controls.Viewport3D].Assembly.Location, [System.Xaml.XamlSchemaContext].Assembly.Location)
$refsVsCode = @([System.Windows.Automation.AutomationElement].Assembly.Location, [System.Windows.Automation.TreeScope].Assembly.Location, [System.Windows.Rect].Assembly.Location)

# Cada item compila junto, como no overlay (as cenas de Star Wars são um conjunto só).
$units = @(
  @{ Files = @('spider3d.cs'); Refs = $refs3d },
  @{ Files = @('tarantula3d.cs'); Refs = $refs3d },
  @{ Files = @('mascot3d.cs'); Refs = $refs3d },
  @{ Files = @('r2d2.cs'); Refs = $refs3d },
  @{ Files = @('starship.cs'); Refs = $refs3d },
  @{ Files = @('starwars.cs', 'starwars2.cs'); Refs = $refs3d },
  @{ Files = @('vscode.cs'); Refs = $refsVsCode },
  @{ Files = @('orbweb.cs'); Refs = $refs3d }
)
$listed = @($units | ForEach-Object { $_.Files } | ForEach-Object { $_ })
foreach ($file in @(Get-ChildItem -LiteralPath $overlay -Filter '*.cs')) {
  if ($listed -notcontains $file.Name) { $failed++; Write-Host "FALHA $($file.Name): não está na lista desta checagem" }
}
foreach ($unit in $units) {
  $paths = @($unit.Files | ForEach-Object { Join-Path $overlay $_ })
  try {
    Add-Type -ReferencedAssemblies $unit.Refs -Path $paths
    Write-Host "ok   $($unit.Files -join ' + ')"
  } catch {
    $failed++
    Write-Host "FALHA $($unit.Files -join ' + '): $($_.Exception.Message)"
  }
}

# As cenas de Star Wars: cada uma se monta e anda até o fim sem erro.
if ($failed -eq 0) {
  foreach ($kind in [StarWarsScenes]::Kinds) {
    try {
      $scene = [StarWarsScenes]::Create($kind, 640, 360, 7)
      foreach ($p in @(0.0, 0.5, 1.0)) { $scene.SetProgress($p) }
    } catch { $failed++; Write-Host "FALHA cena ${kind}: $($_.Exception.Message)" }
  }
  if ($failed -eq 0) { Write-Host "ok   $([StarWarsScenes]::Kinds.Count) cenas montadas" }
}

if ($failed -gt 0) { Write-Host "$failed falha(s)"; exit 1 }
Write-Host 'tudo certo'
