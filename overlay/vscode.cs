// Onde fica, na tela, o terminal integrado do VS Code. O VS Code não diz isso a ninguém, mas o Electron expõe a
// árvore de acessibilidade (UI Automation) a quem pergunta: lá dentro, o texto do terminal é o elemento de classe
// "xterm-screen", e a caixinha escondida onde se digita ("xterm-helper-textarea") tem a altura de uma linha.
// Buscar nessa árvore leva uns 300 ms, então a busca roda numa thread à parte e a animação só lê o último resultado.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;

public class VsCodeArea {
  public double Left, Top, Width, Height, LineHeight;
  public long At;
}

public static class VsCodeTerminal {
  // Procura de novo depois deste tempo; enquanto isso, só relê o retângulo do elemento já achado (é rápido).
  const int SEARCH_EVERY_MS = 4000;
  const int MOVE_EVERY_MS = 400;

  class Slot {
    public VsCodeArea Area;
    public AutomationElement Screen, Line;
    public long SearchedAt, MovedAt;
    public bool IsBusy;
  }

  static readonly Dictionary<IntPtr, Slot> slots = new Dictionary<IntPtr, Slot>();
  static readonly object gate = new object();

  delegate bool EnumProc(IntPtr hWnd, IntPtr data);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc, IntPtr data);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
  [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder name, int size);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int size);

  static long Now() { return DateTime.UtcNow.Ticks / 10000; }

  // A janela do VS Code da sessão: a mais à frente cujo título tem a pasta dela; sem nenhuma, a mais à frente.
  public static IntPtr FindWindow(string hint) {
    var found = new List<KeyValuePair<IntPtr, string>>();
    EnumWindows((hWnd, data) => {
      if (!IsWindowVisible(hWnd) || IsIconic(hWnd)) return true;
      var name = new StringBuilder(64);
      GetClassName(hWnd, name, name.Capacity);
      if (name.ToString() != "Chrome_WidgetWin_1") return true;
      var text = new StringBuilder(512);
      GetWindowText(hWnd, text, text.Capacity);
      string title = text.ToString();
      if (title.Contains("Visual Studio Code")) found.Add(new KeyValuePair<IntPtr, string>(hWnd, title));
      return true;
    }, IntPtr.Zero);
    if (found.Count == 0) return IntPtr.Zero;
    if (!string.IsNullOrEmpty(hint)) {
      foreach (var w in found) {
        if (w.Value.IndexOf(hint, StringComparison.OrdinalIgnoreCase) >= 0) return w.Key;
      }
    }
    return found[0].Key;
  }

  // O terminal visível dessa janela, como foi visto há pouco; null enquanto não achou nenhum (ou o painel está fechado).
  // Cada chamada também pede, se for a hora, uma busca nova em segundo plano.
  public static VsCodeArea Get(IntPtr hWnd) {
    if (hWnd == IntPtr.Zero) return null;
    Slot slot;
    long now = Now();
    lock (gate) {
      if (!slots.TryGetValue(hWnd, out slot)) { slot = new Slot(); slots[hWnd] = slot; }
      if (!slot.IsBusy) {
        if (now - slot.SearchedAt >= SEARCH_EVERY_MS || slot.Screen == null) {
          if (now - slot.SearchedAt >= 1000) { slot.IsBusy = true; slot.SearchedAt = now; ThreadPool.QueueUserWorkItem(o => Search(hWnd, slot)); }
        } else if (now - slot.MovedAt >= MOVE_EVERY_MS) {
          slot.IsBusy = true; slot.MovedAt = now; ThreadPool.QueueUserWorkItem(o => Move(slot));
        }
      }
      return slot.Area;
    }
  }

  static void Search(IntPtr hWnd, Slot slot) {
    AutomationElement screen = null, line = null;
    try {
      var root = AutomationElement.FromHandle(hWnd);
      var screens = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ClassNameProperty, "xterm-screen"));
      // Com o terminal dividido, o maior; terminais em abas escondidas aparecem fora da tela e ficam de fora.
      double best = 0;
      foreach (AutomationElement s in screens) {
        var r = s.Current.BoundingRectangle;
        if (s.Current.IsOffscreen || r.IsEmpty || r.Width * r.Height <= best) continue;
        best = r.Width * r.Height; screen = s;
      }
      if (screen != null) {
        var walker = TreeWalker.ControlViewWalker;
        var terminal = walker.GetParent(screen);
        if (terminal != null) line = terminal.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ClassNameProperty, "xterm-helper-textarea"));
      }
    } catch (Exception) { screen = null; }
    lock (gate) {
      slot.Screen = screen; slot.Line = line;
      slot.Area = screen == null ? null : Read(screen, line);
      slot.MovedAt = Now();
      slot.IsBusy = false;
    }
  }

  static void Move(Slot slot) {
    AutomationElement screen, line;
    lock (gate) { screen = slot.Screen; line = slot.Line; }
    VsCodeArea area = null;
    try { area = Read(screen, line); } catch (Exception) { area = null; }
    lock (gate) {
      if (area == null) { slot.Screen = null; slot.SearchedAt = 0; }
      slot.Area = area;
      slot.IsBusy = false;
    }
  }

  static VsCodeArea Read(AutomationElement screen, AutomationElement line) {
    if (screen == null) return null;
    var r = screen.Current.BoundingRectangle;
    if (r.IsEmpty || screen.Current.IsOffscreen) return null;
    double lineHeight = 0;
    if (line != null) {
      try { lineHeight = line.Current.BoundingRectangle.Height; } catch (Exception) { lineHeight = 0; }
    }
    // Sem a caixinha, uma linha da fonte padrão (14 px, espaçamento 1,2).
    if (lineHeight < 8 || lineHeight > 80) lineHeight = 17;
    return new VsCodeArea { Left = r.Left, Top = r.Top, Width = r.Width, Height = r.Height, LineHeight = lineHeight, At = Now() };
  }
}
