// Uma teia de aranha orbicular que cobre a tela toda, feita como as de verdade: fios de ancoragem presos nas bordas,
// a moldura, os raios saindo do centro, o miolo trançado, a zona livre sem espiral e a espiral de captura, que
// cede um pouco entre um raio e outro. O centro fica acima do meio (a teia cresce mais para baixo), uns fios
// estão rompidos e o orvalho pega a luz em gotinhas. Cada chamada sorteia uma teia diferente.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

// A teia pronta e o "filme" de tecer: SetProgress(0) é nada, SetProgress(1) é a teia inteira. Tudo sai da aranha,
// que está no miolo: os raios disparam dela, a moldura e as ancoragens chegam às bordas e a espiral se abre de dentro
// para fora, com a teia toda crescendo junto. Voltando o progresso, ela é recolhida para dentro da aranha.
public class OrbWebView {
  public FrameworkElement Element;
  internal Path Anchors, Frame, Radials, Spiral, Dew;
  internal Point Hub;
  internal double MaxR, Width, Height;
  readonly EllipseGeometry woven = new EllipseGeometry();
  readonly ScaleTransform scale = new ScaleTransform();
  readonly TranslateTransform shift = new TranslateTransform();
  bool isReady;

  static double Stage(double p, double from, double to) { return Math.Max(0, Math.Min(1, (p - from) / (to - from))); }

  // Um traço que cresce a partir do começo de cada fio: o tracejado com um traço só, do tamanho que já foi tecido.
  static void Grow(Path path, double t, double longest) {
    path.Opacity = t <= 0 ? 0 : path.Tag is double ? (double)path.Tag : 1;
    double ease = 1 - Math.Pow(1 - t, 2);
    path.StrokeDashArray = t >= 1 ? null : new DoubleCollection(new[] { Math.Max(0.01, ease * longest / path.StrokeThickness), 1e6 });
  }

  public void SetProgress(double p) { SetProgress(p, Hub); }

  // spider: onde a aranha está agora; se ela saiu do miolo, a teia recolhe para onde ela foi.
  public void SetProgress(double p, Point spider) {
    if (!isReady) {
      isReady = true;
      woven.Center = Hub;
      Spiral.Clip = woven;
      Dew.Clip = woven;
      scale.CenterX = Hub.X; scale.CenterY = Hub.Y;
      var both = new TransformGroup();
      both.Children.Add(scale);
      both.Children.Add(shift);
      Element.RenderTransform = both;
    }
    double size = 1 - Math.Pow(1 - Stage(p, 0, 0.75), 2);
    scale.ScaleX = scale.ScaleY = 0.2 + 0.8 * size;
    shift.X = (spider.X - Hub.X) * (1 - size);
    shift.Y = (spider.Y - Hub.Y) * (1 - size);
    Grow(Radials, Stage(p, 0, 0.5), MaxR);
    Grow(Frame, Stage(p, 0.4, 0.75), 1.1 * Math.Max(Width, Height));
    Grow(Anchors, Stage(p, 0.4, 0.7), 900);
    // A espiral: um círculo que se abre da aranha para fora.
    double s = Stage(p, 0.15, 1.0);
    woven.RadiusX = woven.RadiusY = s * (MaxR + 4);
    Spiral.Opacity = s <= 0 ? 0 : 0.9;
    Dew.Opacity = s <= 0 ? 0 : 1;
  }
}

public static class OrbWeb {
  public static FrameworkElement Build(double width, double height, int seed) { return Create(width, height, seed).Element; }

  public static OrbWebView Create(double width, double height, int seed) {
    var place = new Random(seed ^ 0x5bd1);
    return Create(width, height, seed, width * (0.38 + place.NextDouble() * 0.24), height * (0.3 + place.NextDouble() * 0.18));
  }

  // Com o miolo num ponto escolhido (onde a aranha está), mesmo perto de uma borda.
  public static OrbWebView Create(double width, double height, int seed, double hubX, double hubY) {
    var rng = new Random(seed);
    var root = new Grid { Width = width, Height = height, IsHitTestVisible = false };
    var hub = new Point(Math.Max(30, Math.Min(width - 30, hubX)), Math.Max(30, Math.Min(height - 30, hubY)));

    // A moldura: um polígono com os cantos da tela e um ponto em cada lado, preso nas bordas por fios de ancoragem.
    // Mirar os cantos faz a teia cobrir a tela toda mesmo com o miolo longe do meio.
    var targets = new List<Point>();
    foreach (double cx in new[] { 0.0, 1.0 })
      foreach (double cy in new[] { 0.0, 1.0 })
        targets.Add(new Point(width * Math.Abs(cx - rng.NextDouble() * 0.05), height * Math.Abs(cy - rng.NextDouble() * 0.05)));
    targets.Add(new Point(width * (0.35 + rng.NextDouble() * 0.3), 0));
    targets.Add(new Point(width * (0.35 + rng.NextDouble() * 0.3), height));
    targets.Add(new Point(0, height * (0.35 + rng.NextDouble() * 0.3)));
    targets.Add(new Point(width, height * (0.35 + rng.NextDouble() * 0.3)));
    targets.Sort((m, n) => Math.Atan2(m.Y - hub.Y, m.X - hub.X).CompareTo(Math.Atan2(n.Y - hub.Y, n.X - hub.X)));
    int corners = targets.Count;
    var frame = new Point[corners];
    var anchors = new StreamGeometry();
    using (var g = anchors.Open()) {
      for (int i = 0; i < corners; i++) {
        var dir = targets[i] - hub;
        dir.Normalize();
        var edge = ToEdge(hub, dir, width, height);
        double reach = (edge - hub).Length;
        frame[i] = hub + dir * reach * (0.84 + rng.NextDouble() * 0.12);
        g.BeginFigure(frame[i], false, false);
        g.LineTo(edge, true, true);
        // Às vezes um segundo fio de ancoragem, abrindo em V.
        if (rng.NextDouble() < 0.5) {
          var other = ToEdge(frame[i], dir + new Vector(-dir.Y, dir.X) * (rng.NextDouble() - 0.5) * 1.2, width, height);
          g.BeginFigure(frame[i], false, false);
          g.LineTo(other, true, true);
        }
      }
    }
    anchors.Freeze();
    var frameGeo = new StreamGeometry();
    // O contorno da moldura já curvada, em pedacinhos: é nele que os raios terminam.
    var outline = new List<Point>();
    using (var g = frameGeo.Open()) {
      for (int i = 0; i < corners; i++) {
        var a = frame[i]; var b = frame[(i + 1) % corners];
        var mid = a + (b - a) / 2 + (hub - (a + (b - a) / 2)) * 0.04;
        for (int k = 0; k < 12; k++) {
          double t = k / 12.0, u = 1 - t;
          outline.Add(new Point(u * u * a.X + 2 * u * t * mid.X + t * t * b.X, u * u * a.Y + 2 * u * t * mid.Y + t * t * b.Y));
        }
        g.BeginFigure(a, false, false);
        g.QuadraticBezierTo(mid, b, true, true);
        // A moldura é dobrada: um segundo fio quase junto.
        g.BeginFigure(a + new Vector(1.2, 0.8), false, false);
        g.QuadraticBezierTo(mid + new Vector(1.0, 1.6), b + new Vector(1.2, 0.8), true, true);
      }
    }
    frameGeo.Freeze();

    // Os raios: do centro até a moldura.
    // Longe do meio os raios vão mais longe e abrem mais: precisa de mais deles.
    double offCenter = Math.Max(Math.Abs(hub.X / width - 0.5), Math.Abs(hub.Y / height - 0.5)) * 2;
    int spokes = 32 + rng.Next(8) + (int)(offCenter * 16);
    var rim = outline.ToArray();
    var angles = new List<double>();
    for (int i = 0; i < spokes; i++) angles.Add(i * 2 * Math.PI / spokes + (rng.NextDouble() - 0.5) * (2 * Math.PI / spokes) * 0.45);
    // Onde dois raios chegam longe e abertos demais, mais um entre eles, como a aranha faz ao medir o vão.
    for (int i = 0; i < angles.Count && angles.Count < 80; i++) {
      double next = i + 1 < angles.Count ? angles[i + 1] : angles[0] + 2 * Math.PI;
      double middle = angles[i] + (next - angles[i]) * (0.42 + rng.NextDouble() * 0.16);
      if ((next - angles[i]) * ToPolygon(hub, new Vector(Math.Cos(middle), Math.Sin(middle)), rim) > 230) { angles.Insert(i + 1, middle); i--; }
    }
    spokes = angles.Count;
    var angle = angles.ToArray();
    var length = new double[spokes];
    var radialGeo = new StreamGeometry();
    using (var g = radialGeo.Open()) {
      for (int i = 0; i < spokes; i++) {
        var dir = new Vector(Math.Cos(angle[i]), Math.Sin(angle[i]));
        length[i] = ToPolygon(hub, dir, rim);
        g.BeginFigure(hub + dir * 4, false, false);
        g.LineTo(hub + dir * length[i], true, true);
      }
    }
    radialGeo.Freeze();

    // O miolo trançado, a zona livre e a espiral de captura (de fora para dentro, como a aranha faz).
    var spiralGeo = new StreamGeometry();
    var drops = new List<Point>();
    double hubR = 34 + rng.NextDouble() * 14, freeR = hubR + 26 + rng.NextDouble() * 22;
    using (var g = spiralGeo.Open()) {
      // Miolo: voltas apertadas e irregulares.
      for (double r = 6; r < hubR; r += 3.2 + rng.NextDouble() * 2.5) {
        bool open = false;
        for (int i = 0; i <= spokes; i++) {
          int k = i % spokes;
          var p = hub + new Vector(Math.Cos(angle[k]), Math.Sin(angle[k])) * (r + (rng.NextDouble() - 0.5) * 3);
          if (!open) { g.BeginFigure(p, false, false); open = true; } else g.LineTo(p, true, true);
        }
      }
      // A espiral: o passo cresce para fora e é maior embaixo (gravidade).
      double turn = 0;
      double gap0 = 12 + rng.NextDouble() * 5;
      for (int lap = 0; lap < 400; lap++) {
        bool any = false;
        for (int i = 0; i < spokes; i++) {
          int j = (i + 1) % spokes;
          double ri = SpiralR(freeR, gap0, turn + (double)i / spokes, angle[i]);
          double rj = SpiralR(freeR, gap0, turn + (double)(i + 1) / spokes, angle[j]);
          if (ri > length[i] * 0.95 || rj > length[j] * 0.95) continue;
          any = true;
          // Uns pedaços rompidos.
          if (rng.NextDouble() < 0.025) continue;
          var a = hub + new Vector(Math.Cos(angle[i]), Math.Sin(angle[i])) * ri;
          var b = hub + new Vector(Math.Cos(angle[j]), Math.Sin(angle[j])) * rj;
          var mid = a + (b - a) / 2;
          var sag = mid + (hub - mid) * 0.035 + new Vector(0, 1.5);
          g.BeginFigure(a, false, false);
          g.QuadraticBezierTo(sag, b, true, true);
          // Orvalho: gotinhas espaçadas no fio.
          double segment = (b - a).Length;
          for (double s = rng.NextDouble() * 30; s < segment; s += 14 + rng.NextDouble() * 50) {
            if (rng.NextDouble() < 0.5) continue;
            double t = s / segment;
            var q = new Point((1 - t) * (1 - t) * a.X + 2 * (1 - t) * t * sag.X + t * t * b.X, (1 - t) * (1 - t) * a.Y + 2 * (1 - t) * t * sag.Y + t * t * b.Y);
            drops.Add(q);
          }
        }
        // Cada volta com um passo um pouco diferente, como a aranha medindo com as patas.
        turn += 0.85 + rng.NextDouble() * 0.3;
        if (!any) break;
      }
    }
    spiralGeo.Freeze();

    // Fios prateados: brilham mais onde a luz bate (um gradiente na diagonal) e quase somem no resto.
    var silk = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
    silk.GradientStops.Add(new GradientStop(Color.FromArgb(70, 230, 236, 245), 0));
    silk.GradientStops.Add(new GradientStop(Color.FromArgb(200, 250, 252, 255), 0.35 + rng.NextDouble() * 0.2));
    silk.GradientStops.Add(new GradientStop(Color.FromArgb(90, 220, 228, 240), 0.75));
    silk.GradientStops.Add(new GradientStop(Color.FromArgb(160, 245, 248, 255), 1));
    silk.Freeze();
    var view = new OrbWebView { Element = root, Hub = hub, Width = width, Height = height };
    foreach (double len in length) view.MaxR = Math.Max(view.MaxR, len);
    view.Anchors = new Path { Data = anchors, Stroke = silk, StrokeThickness = 1.3, Opacity = 0.8, Tag = 0.8 };
    view.Frame = new Path { Data = frameGeo, Stroke = silk, StrokeThickness = 1.0, Opacity = 0.85, Tag = 0.85 };
    view.Radials = new Path { Data = radialGeo, Stroke = silk, StrokeThickness = 0.9, Opacity = 0.8, Tag = 0.8 };
    view.Spiral = new Path { Data = spiralGeo, Stroke = silk, StrokeThickness = 0.65, Opacity = 0.9 };
    root.Children.Add(view.Anchors);
    root.Children.Add(view.Frame);
    root.Children.Add(view.Radials);
    root.Children.Add(view.Spiral);

    // As gotas: um pontinho claro com o brilho no meio.
    var dew = new GeometryGroup();
    foreach (var p in drops) {
      double r = 0.7 + rng.NextDouble() * 1.6;
      dew.Children.Add(new EllipseGeometry(p, r, r));
    }
    dew.Freeze();
    var dewFill = new RadialGradientBrush();
    dewFill.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0));
    dewFill.GradientStops.Add(new GradientStop(Color.FromArgb(160, 210, 225, 245), 0.6));
    dewFill.GradientStops.Add(new GradientStop(Color.FromArgb(40, 180, 200, 230), 1));
    dewFill.Freeze();
    view.Dew = new Path { Data = dew, Fill = dewFill };
    root.Children.Add(view.Dew);
    // Um halo fraquinho em tudo, como a seda espalhando a luz.
    root.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Colors.White, ShadowDepth = 0, BlurRadius = 3, Opacity = 0.55 };
    return view;
  }

  static double SpiralR(double r0, double gap, double turns, double angle) {
    // Embaixo (seno positivo, na tela) o passo é maior: a teia cresce para baixo.
    double below = 1 + 0.35 * Math.Max(0, Math.Sin(angle));
    double above = 1 - 0.2 * Math.Max(0, -Math.Sin(angle));
    return r0 + gap * turns * (1 + turns * 0.012) * below * above;
  }

  // Onde um raio que sai de p na direção dir encontra a borda da tela.
  static Point ToEdge(Point p, Vector dir, double w, double h) {
    dir.Normalize();
    double t = double.MaxValue;
    if (dir.X > 1e-6) t = Math.Min(t, (w - p.X) / dir.X);
    if (dir.X < -1e-6) t = Math.Min(t, -p.X / dir.X);
    if (dir.Y > 1e-6) t = Math.Min(t, (h - p.Y) / dir.Y);
    if (dir.Y < -1e-6) t = Math.Min(t, -p.Y / dir.Y);
    return p + dir * t;
  }

  // A que distância um raio do centro encontra a moldura.
  static double ToPolygon(Point p, Vector dir, Point[] poly) {
    double best = double.MaxValue;
    for (int i = 0; i < poly.Length; i++) {
      var a = poly[i]; var b = poly[(i + 1) % poly.Length];
      var e = b - a;
      double den = dir.X * e.Y - dir.Y * e.X;
      if (Math.Abs(den) < 1e-9) continue;
      var ap = a - p;
      double t = (ap.X * e.Y - ap.Y * e.X) / den;
      double u = (ap.X * dir.Y - ap.Y * dir.X) / den;
      if (t > 0 && u >= 0 && u <= 1) best = Math.Min(best, t);
    }
    return best == double.MaxValue ? 200 : best;
  }
}
