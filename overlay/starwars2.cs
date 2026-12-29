// Mais cenas de Star Wars para a tela toda (continua starwars.cs, compilado junto): a Millennium Falcon, esquadrilhas
// de caças TIE e de X-wings, um duelo de sabres de luz, o capacete do Darth Vader, o BB-8 rolando, o droide sonda, o
// campo de asteroides, a corrida na vala da Estrela da Morte, o letreiro de abertura, os dois sóis de Tatooine, as
// motos speeder, o A-wing, o ônibus Lambda decolando, um holograma azul, a explosão com o anel, o sandcrawler dos
// jawas e uma rajada de tiros de blaster. Cada uma sorteia por onde passa.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

static class MoreScenes {
  public static SwScene Create(string kind, double width, double height, int seed) {
    switch (kind) {
      case "falcon": return new FalconScene(width, height, seed);
      case "tiesquad": return new SquadScene(width, height, seed, false);
      case "xsquad": return new SquadScene(width, height, seed, true);
      case "duel": return new DuelScene(width, height, seed);
      case "vader": return new VaderScene(width, height, seed);
      case "bb8": return new BB8Scene(width, height, seed);
      case "probe": return new ProbeScene(width, height, seed);
      case "asteroids": return new AsteroidScene(width, height, seed);
      case "trench": return new TrenchScene(width, height, seed);
      case "crawl": return new CrawlScene(width, height, seed);
      case "suns": return new SunsScene(width, height, seed);
      case "speeders": return new SpeederScene(width, height, seed);
      case "awing": return new AWingScene(width, height, seed);
      case "shuttle": return new ShuttleScene(width, height, seed);
      case "hologram": return new HologramScene(width, height, seed);
      case "boom": return new BoomScene(width, height, seed);
      case "sandcrawler": return new CrawlerScene(width, height, seed);
      default: return new BlasterScene(width, height, seed);
    }
  }
}

// --- ferramentas a mais ---
static class Kit2 {
  public const double PITCH = 0.15;

  public static PerspectiveCamera FlyCamera() { return Kit.Camera(new Point3D(0, 0, 0), new Vector3D(0, Math.Sin(PITCH), -Math.Cos(PITCH)), 74); }

  public static Model3DGroup Lights(Model3DGroup world, double side) {
    world.Children.Add(new AmbientLight(Color.FromRgb(72, 74, 82)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(242, 238, 230), new Vector3D(-0.5 * side, -0.65, -0.5)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(100, 112, 140), new Vector3D(0.5 * side, 0.5, 0.45)));
    return world;
  }

  public static ImageBrush Tiled(ImageBrush b, double size) {
    var c = b.Clone();
    c.Viewport = new Rect(0, 0, size, size);
    c.TileMode = TileMode.Tile;
    c.Freeze();
    return c;
  }

  public static Material Hull(Color tint, int seed, double size) {
    return Kit.Textured(Tiled(Kit.Paint(512, 512, (x, y) => Kit.Plates(x, y, 512, seed), tint, true), size), 90, 25);
  }

  // Um brilho macio (para motores e clarões): disco com degradê radial que some na borda.
  public static RadialGradientBrush Glow(Color c, byte alpha) {
    var b = new RadialGradientBrush();
    b.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, 255, 255, 255), 0));
    b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(alpha * 0.8), c.R, c.G, c.B), 0.25));
    b.GradientStops.Add(new GradientStop(Color.FromArgb(0, c.R, c.G, c.B), 1));
    b.Freeze();
    return b;
  }

  // Uma linha de luz com o brilho borrado em volta (sabres e tiros).
  public static Line[] Beam(Canvas canvas, Color c, double glow, double core) {
    var halo = new Line { Stroke = new SolidColorBrush(c), StrokeThickness = glow, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Effect = new BlurEffect { Radius = glow * 1.3 } };
    var mid = new Line { Stroke = new SolidColorBrush(c), StrokeThickness = core * 2.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Effect = new BlurEffect { Radius = core * 1.5 } };
    var hot = new Line { Stroke = new SolidColorBrush(Color.FromRgb(255, 252, 246)), StrokeThickness = core, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
    canvas.Children.Add(halo); canvas.Children.Add(mid); canvas.Children.Add(hot);
    return new[] { halo, mid, hot };
  }

  public static void Place(Line[] beam, double x1, double y1, double x2, double y2, double opacity) {
    foreach (var l in beam) { l.X1 = x1; l.Y1 = y1; l.X2 = x2; l.Y2 = y2; l.Opacity = opacity; }
  }

  // Uma pedra: esfera amassada em calombos, com as faces chapadas (sem normais, cada triângulo à parte).
  public static MeshGeometry3D Rock(Random rng, double r, int n) {
    var bumps = new List<Vector3D>(); var weights = new List<double>();
    for (int k = 0; k < 7; k++) {
      var d = new Vector3D(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5); d.Normalize();
      bumps.Add(d); weights.Add((rng.NextDouble() - 0.4) * 0.6);
    }
    double sx = 0.75 + rng.NextDouble() * 0.5, sy = 0.65 + rng.NextDouble() * 0.4, sz = 0.8 + rng.NextDouble() * 0.5;
    Func<double, double, Point3D> at = (th, ph) => {
      var d = new Vector3D(Math.Sin(th) * Math.Sin(ph), Math.Cos(th), Math.Sin(th) * Math.Cos(ph));
      double s = 1;
      for (int k = 0; k < bumps.Count; k++) s += weights[k] * Math.Pow(Math.Max(0, Vector3D.DotProduct(d, bumps[k])), 3);
      s += (Kit.Hash((int)(th * 40), (int)(ph * 40), 5) - 0.5) * 0.08;
      return new Point3D(d.X * r * s * sx, d.Y * r * s * sy, d.Z * r * s * sz);
    };
    var m = new MeshGeometry3D();
    for (int i = 0; i < n; i++) {
      for (int j = 0; j < n * 2; j++) {
        double th0 = Math.PI * i / n, th1 = Math.PI * (i + 1) / n, ph0 = Math.PI * j / n, ph1 = Math.PI * (j + 1) / n;
        Point3D a = at(th0, ph0), b = at(th0, ph1), c = at(th1, ph1), d = at(th1, ph0);
        if (i > 0) Flat(m, a, b, c);
        if (i < n - 1) Flat(m, a, c, d);
      }
    }
    m.Freeze();
    return m;
  }

  static void Flat(MeshGeometry3D m, Point3D a, Point3D b, Point3D c) {
    var n = Vector3D.CrossProduct(b - a, c - a);
    var mid = new Vector3D((a.X + b.X + c.X) / 3, (a.Y + b.Y + c.Y) / 3, (a.Z + b.Z + c.Z) / 3);
    int s = m.Positions.Count;
    m.Positions.Add(a); m.Positions.Add(b); m.Positions.Add(c);
    m.TextureCoordinates.Add(new Point(a.X * 0.3, a.Y * 0.3 + a.Z * 0.2)); m.TextureCoordinates.Add(new Point(b.X * 0.3, b.Y * 0.3 + b.Z * 0.2)); m.TextureCoordinates.Add(new Point(c.X * 0.3, c.Y * 0.3 + c.Z * 0.2));
    if (Vector3D.DotProduct(n, mid) < 0) { m.TriangleIndices.Add(s); m.TriangleIndices.Add(s + 2); m.TriangleIndices.Add(s + 1); }
    else { m.TriangleIndices.Add(s); m.TriangleIndices.Add(s + 1); m.TriangleIndices.Add(s + 2); }
  }

  // Um prisma: o contorno (z, y) puxado de -halfW a +halfW em x (o topo pode ser mais estreito).
  public static void Prism(MeshGeometry3D m, double[] zy, double halfW, double topHalfW, double topY, double tex) {
    int n = zy.Length / 2;
    var left = new Point3D[n]; var right = new Point3D[n];
    double minY = double.MaxValue, maxY = double.MinValue;
    for (int k = 0; k < n; k++) { minY = Math.Min(minY, zy[k * 2 + 1]); maxY = Math.Max(maxY, zy[k * 2 + 1]); }
    for (int k = 0; k < n; k++) {
      double z = zy[k * 2], y = zy[k * 2 + 1];
      double f = Math.Max(0, Math.Min(1, (y - minY) / Math.Max(0.01, topY - minY)));
      double w = halfW + (topHalfW - halfW) * f;
      left[k] = new Point3D(-w, y, z); right[k] = new Point3D(w, y, z);
    }
    var center = new Point3D(0, (minY + maxY) / 2, 0);
    double cz = 0; for (int k = 0; k < n; k++) cz += zy[k * 2] / n;
    center.Z = cz;
    Kit.Face(m, center, tex, left);
    Kit.Face(m, center, tex, right);
    for (int k = 0; k < n; k++) Kit.Face(m, center, tex, left[k], left[(k + 1) % n], right[(k + 1) % n], right[k]);
  }

  public static double Fade(double p, double inPart, double outPart) {
    return Math.Max(0, Math.Min(1, Math.Min(p / inPart, (1 - p) / outPart)));
  }
}

// Um trajeto que entra por um lado qualquer da tela e sai pelo outro, perto ou longe.
class Flight {
  public Point3D From, To;
  public double Bank;
  public Vector3D Dir;

  public Flight(Random rng, double near, double far, double margin) {
    double theta = rng.NextDouble() * 2 * Math.PI, exit = theta + Math.PI + (rng.NextDouble() - 0.5) * 1.0;
    double halfH = 37 * Math.PI / 180, halfV = 22.5 * Math.PI / 180;
    From = Kit.Edge(theta, near + rng.NextDouble() * (far - near), Kit2.PITCH, halfH, halfV, margin);
    To = Kit.Edge(exit, near + rng.NextDouble() * (far - near), Kit2.PITCH, halfH, halfV, margin);
    Bank = (rng.NextDouble() - 0.5) * 50;
    Dir = To - From; Dir.Normalize();
  }

  public Matrix3D At(double p, Vector3D offset, double extraBank) {
    var basis = Kit.Aim(Dir, Bank + extraBank, new Point3D(0, 0, 0));
    var at = From + (To - From) * p + basis.Transform(offset);
    return Kit.Aim(Dir, Bank + extraBank, at);
  }
}

// --- a Millennium Falcon ---
class FalconScene : SwScene {
  readonly Model3DGroup ship;
  readonly Flight path;

  public FalconScene(double width, double height, int seed) {
    Seconds = 4.4;
    var rng = new Random(seed);
    path = new Flight(rng, 11, 30, 8);
    var world = Kit2.Lights(new Model3DGroup(), 1);
    ship = Build(rng);
    world.Children.Add(ship);
    Element = Kit.View(width, height, Kit2.FlyCamera(), world);
    SetProgress(0);
  }

  internal static Model3DGroup Build(Random rng) {
    var g = new Model3DGroup();
    var hull = new MeshGeometry3D(); var dark = new MeshGeometry3D(); var glow = new MeshGeometry3D();
    // O disco achatado com a borda, as duas "presas" na frente (com o vão no meio), a cabine de lado, o radar
    // e o anel de canhões; atrás, a grade azul do motor de ponta a ponta.
    Kit.Sphere(hull, new Point3D(0, 0, 0), 3.0, 0.62, 3.0, 22);
    Kit.Cyl(hull, new Point3D(0, -0.16, 0), new Point3D(0, 0.16, 0), 3.02, 40);
    foreach (double s in new[] { -1.0, 1.0 }) {
      Kit.Box(hull, s * 0.32, s * 1.3, -0.22, 0.2, -4.7, -1.8, 0.4);
      Kit.Box(dark, s * 0.36, s * 1.26, 0.2, 0.28, -4.5, -2.2, 0.4);
    }
    Kit.Cyl(hull, new Point3D(2.3, 0.02, -1.05), new Point3D(3.25, 0.02, -2.6), 0.33, 14);
    Kit.Sphere(hull, new Point3D(3.27, 0.02, -2.64), 0.38, 0.36, 0.4, 10);
    Kit.Sphere(dark, new Point3D(3.38, 0.08, -2.88), 0.26, 0.22, 0.2, 8);
    Kit.Cyl(hull, new Point3D(-1.25, 0.55, -0.85), new Point3D(-1.25, 0.78, -0.85), 0.12, 8);
    Kit.Cyl(hull, new Point3D(-1.25, 0.78, -0.85), new Point3D(-1.05, 1.05, -1.25), 0.06, 0.78, 16);
    Kit.Cyl(dark, new Point3D(0, 0.6, 0.1), new Point3D(0, 0.75, 0.1), 0.42, 14);
    Kit.Box(dark, -0.06, 0.06, 0.75, 0.95, 0.0, 0.2);
    // Os detalhes de cima: caixas de várias alturas espalhadas no casco (como os canos e tampas da nave).
    for (int k = 0; k < 140; k++) {
      double a = rng.NextDouble() * 2 * Math.PI, r = 0.8 + rng.NextDouble() * 2.05;
      double x = Math.Sin(a) * r, z = Math.Cos(a) * r;
      double y = 0.62 * Math.Sqrt(Math.Max(0, 1 - r * r / 9.0));
      double w = 0.08 + rng.NextDouble() * 0.28, d = 0.08 + rng.NextDouble() * 0.4, h = 0.03 + rng.NextDouble() * 0.12;
      Kit.Box(rng.NextDouble() < 0.35 ? dark : hull, x - w / 2, x + w / 2, y - 0.04, y + h, z - d / 2, z + d / 2, 0.4);
    }
    for (int k = -14; k <= 14; k++) {
      double a = k * 2.8 * Math.PI / 180;
      double x = Math.Sin(a) * 2.98, z = Math.Cos(a) * 2.98;
      Kit.Box(glow, x - 0.11, x + 0.11, -0.12, 0.13, z - 0.06, z + 0.06);
    }
    g.Children.Add(Kit.Model(hull, Kit2.Hull(Color.FromRgb(212, 208, 198), 21, 0.12)));
    g.Children.Add(Kit.Model(dark, Kit.Mat(Color.FromRgb(96, 96, 100), 80, 20)));
    g.Children.Add(Kit.Model(glow, Kit.Glow(Color.FromRgb(150, 205, 255))));
    return g;
  }

  public override void SetProgress(double p) {
    ship.Transform = new MatrixTransform3D(path.At(p, new Vector3D(0, 0, 0), 6 * Math.Sin(p * 7)));
  }
}

// --- esquadrilha de caças TIE ou de X-wings em formação ---
class SquadScene : SwScene {
  readonly List<Model3DGroup> ships = new List<Model3DGroup>();
  readonly List<Vector3D> slots = new List<Vector3D>();
  readonly List<double> wobble = new List<double>();
  readonly Flight path;

  public SquadScene(double width, double height, int seed, bool rebels) {
    Seconds = 4;
    var rng = new Random(seed);
    path = new Flight(rng, 9, 24, 7);
    var world = Kit2.Lights(new Model3DGroup(), 1);
    // TIE em V de três; X-wings em "quatro dedos", um pouco escalonados.
    Vector3D[] formation = rebels
      ? new[] { new Vector3D(0, 0, 0), new Vector3D(3.2, -0.4, 2.4), new Vector3D(-3.0, 0.3, 2.2), new Vector3D(6.2, -0.8, 4.6) }
      : new[] { new Vector3D(0, 0, 0), new Vector3D(3.0, 0.5, 2.8), new Vector3D(-3.0, -0.4, 2.8) };
    foreach (var slot in formation) {
      var s = rebels ? DogfightScene.BuildXWing() : DogfightScene.BuildTie();
      ships.Add(s); slots.Add(slot); wobble.Add(rng.NextDouble() * 6);
      world.Children.Add(s);
    }
    Element = Kit.View(width, height, Kit2.FlyCamera(), world);
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    for (int k = 0; k < ships.Count; k++) {
      double w = wobble[k];
      var jiggle = new Vector3D(0.15 * Math.Sin(p * 9 + w), 0.12 * Math.Sin(p * 11 + w * 2), 0);
      ships[k].Transform = new MatrixTransform3D(path.At(p, slots[k] + jiggle, 4 * Math.Sin(p * 8 + w)));
    }
  }
}

// --- duelo de sabres de luz ---
class DuelScene : SwScene {
  readonly Canvas canvas = new Canvas { IsHitTestVisible = false };
  readonly Line[] blue, red; readonly Line hiltA, hiltB;
  readonly Ellipse flash = new Ellipse();
  readonly Line[] sparks = new Line[26];
  readonly double[] sparkA = new double[26], sparkV = new double[26];
  readonly double cx, cy, len, scale;
  readonly bool flip;

  public DuelScene(double width, double height, int seed) {
    Seconds = 4.6;
    Strength = 1.7;
    var rng = new Random(seed);
    canvas.Width = width; canvas.Height = height;
    scale = height / 1080.0 * (0.8 + rng.NextDouble() * 0.5);
    cx = width * (0.2 + rng.NextDouble() * 0.6); cy = height * (0.25 + rng.NextDouble() * 0.45);
    len = 360 * scale;
    flip = rng.NextDouble() < 0.5;
    var hiltBrush = new LinearGradientBrush(Color.FromRgb(90, 92, 98), Color.FromRgb(210, 212, 216), 90); hiltBrush.Freeze();
    hiltA = new Line { Stroke = hiltBrush, StrokeThickness = 9 * scale };
    hiltB = new Line { Stroke = hiltBrush, StrokeThickness = 9 * scale };
    blue = Kit2.Beam(canvas, Color.FromRgb(70, 150, 255), 22 * scale, 5 * scale);
    red = Kit2.Beam(canvas, Color.FromRgb(255, 40, 30), 22 * scale, 5 * scale);
    canvas.Children.Add(hiltA); canvas.Children.Add(hiltB);
    flash.Fill = Kit2.Glow(Color.FromRgb(255, 220, 160), 255);
    canvas.Children.Add(flash);
    var spark = new SolidColorBrush(Color.FromRgb(255, 236, 190)); spark.Freeze();
    for (int k = 0; k < sparks.Length; k++) {
      sparks[k] = new Line { Stroke = spark, StrokeThickness = 1.6 * scale, StrokeEndLineCap = PenLineCap.Round };
      sparkA[k] = rng.NextDouble() * 2 * Math.PI; sparkV[k] = 0.4 + rng.NextDouble();
      canvas.Children.Add(sparks[k]);
    }
    Element = canvas;
    SetProgress(0);
  }

  // Ângulo de cada lâmina (radianos, a partir do eixo x): golpes que se cruzam no meio em três choques.
  static double Swing(double p, double rest, double strike, double off) {
    double a = rest;
    double[] hits = { 0.3, 0.5, 0.68 };
    foreach (double h in hits) a += (strike - rest) * Math.Exp(-Math.Pow((p - h - off) / 0.055, 2));
    return a + 0.08 * Math.Sin(p * 13 + off * 20);
  }

  public override void SetProgress(double p) {
    double s = flip ? -1 : 1;
    // Os dois avançam um pouco um para o outro e recuam no fim.
    double close = 60 * scale * Math.Sin(Math.PI * p);
    double ax = cx - s * (230 * scale - close), bx = cx + s * (230 * scale - close), hy = cy + 140 * scale;
    double ignite = Math.Max(0, Math.Min(1, (p - 0.04) / 0.1)) * Math.Max(0, Math.Min(1, (0.97 - p) / 0.08));
    double angA = Swing(p, -Math.PI / 2 - s * 0.35, -Math.PI / 2 + s * 0.42, 0);
    double angB = Swing(p, -Math.PI / 2 + s * 0.35, -Math.PI / 2 - s * 0.42, 0.005);
    double L = len * ignite;
    double tax = ax + Math.Cos(angA) * L, tay = hy + Math.Sin(angA) * L;
    double tbx = bx + Math.Cos(angB) * L, tby = hy + Math.Sin(angB) * L;
    double hx = Math.Cos(angA) * 46 * scale, hyy = Math.Sin(angA) * 46 * scale;
    hiltA.X1 = ax - hx; hiltA.Y1 = hy - hyy; hiltA.X2 = ax; hiltA.Y2 = hy;
    hx = Math.Cos(angB) * 46 * scale; hyy = Math.Sin(angB) * 46 * scale;
    hiltB.X1 = bx - hx; hiltB.Y1 = hy - hyy; hiltB.X2 = bx; hiltB.Y2 = hy;
    Kit2.Place(blue, ax, hy, tax, tay, L > 1 ? 1 : 0);
    Kit2.Place(red, bx, hy, tbx, tby, L > 1 ? 1 : 0);
    // Onde as lâminas se cruzam, o clarão e as faíscas.
    double ix, iy;
    bool cross = Cross(ax, hy, tax, tay, bx, hy, tbx, tby, out ix, out iy);
    double hit = 0;
    foreach (double h in new[] { 0.3, 0.5, 0.68 }) hit = Math.Max(hit, Math.Exp(-Math.Pow((p - h) / 0.03, 2)));
    double f = cross ? hit : 0;
    double size = (40 + 160 * f) * scale;
    flash.Width = size; flash.Height = size; flash.Opacity = f;
    Canvas.SetLeft(flash, ix - size / 2); Canvas.SetTop(flash, iy - size / 2);
    for (int k = 0; k < sparks.Length; k++) {
      double r = (20 + 120 * sparkV[k] * (1 - f)) * scale;
      double x = ix + Math.Cos(sparkA[k]) * r, y = iy + Math.Sin(sparkA[k]) * r + 30 * scale * (1 - f);
      sparks[k].X1 = x; sparks[k].Y1 = y;
      sparks[k].X2 = x + Math.Cos(sparkA[k]) * 9 * scale; sparks[k].Y2 = y + Math.Sin(sparkA[k]) * 9 * scale;
      sparks[k].Opacity = cross ? Math.Max(0, Math.Min(1, f * 1.6)) : 0;
    }
  }

  static bool Cross(double x1, double y1, double x2, double y2, double x3, double y3, double x4, double y4, out double ix, out double iy) {
    double d = (x1 - x2) * (y3 - y4) - (y1 - y2) * (x3 - x4);
    ix = (x2 + x4) / 2; iy = (y2 + y4) / 2;
    if (Math.Abs(d) < 1e-6) return false;
    double t = ((x1 - x3) * (y3 - y4) - (y1 - y3) * (x3 - x4)) / d;
    double u = -((x1 - x2) * (y1 - y3) - (y1 - y2) * (x1 - x3)) / d;
    ix = x1 + t * (x2 - x1); iy = y1 + t * (y2 - y1);
    return t >= 0 && t <= 1 && u >= 0 && u <= 1;
  }
}

// --- o capacete do Darth Vader surgindo devagar ---
class VaderScene : SwScene {
  readonly Model3DGroup helmet = new Model3DGroup();
  readonly DirectionalLight key, rim;
  readonly double side, x, y, turn0;

  public VaderScene(double width, double height, int seed) {
    Seconds = 6.5;
    Strength = 1.6;
    var rng = new Random(seed);
    side = rng.NextDouble() < 0.5 ? -1 : 1;
    x = side * (1.6 + rng.NextDouble() * 2.4);
    y = (rng.NextDouble() - 0.5) * 1.8;
    turn0 = side * (60 + rng.NextDouble() * 25);
    // Luz de estúdio: uma principal que passa devagar (o brilho corre pelo casco), um contorno azulado atrás,
    // um rebote vermelho de baixo (o sabre) e uma luz fraca de cima.
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(22, 22, 26)));
    key = new DirectionalLight(Color.FromRgb(255, 250, 242), new Vector3D(side * 0.6, -0.45, -0.65));
    rim = new DirectionalLight(Color.FromRgb(120, 150, 210), new Vector3D(-side * 0.9, -0.1, 0.4));
    world.Children.Add(key); world.Children.Add(rim);
    world.Children.Add(new DirectionalLight(Color.FromRgb(140, 40, 34), new Vector3D(-side * 0.2, 0.8, -0.4)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(70, 70, 80), new Vector3D(0, -1, 0.1)));
    var gloss = new MaterialGroup();
    gloss.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(9, 9, 11))));
    gloss.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(255, 255, 255)), 160));
    gloss.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(46, 46, 54)), 22));
    gloss.Freeze();
    var gunmetal = Kit.Mat(Color.FromRgb(30, 30, 34), 255, 120);
    var silver = Kit.Mat(Color.FromRgb(96, 96, 104), 255, 110);
    var lensMat = new MaterialGroup();
    lensMat.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(4, 3, 4))));
    lensMat.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(255, 236, 236)), 260));
    lensMat.Freeze();

    // A cúpula: lisa, um pouco mais longa atrás, com o bico da testa que desce no meio, por cima dos olhos.
    var dome = Surface((u, v) => {
      double ph = u * 2 * Math.PI, th = v * Math.PI / 2;
      double front = Math.Max(0, Math.Cos(ph));
      double r = 1.0 + 0.08 * (1 - front) + 0.03 * Math.Cos(2 * ph);
      double yy = 1.05 * Math.Sin(th);
      double rr = r * Math.Cos(th);
      double peak = 0.1 * Math.Exp(-Math.Pow(Math.Atan2(Math.Sin(ph), Math.Cos(ph)) / 0.35, 2)) * Math.Cos(th) * front;
      return new Point3D(Math.Sin(ph) * rr, yy + 0.05, -Math.Cos(ph) * (rr + peak));
    }, 72, 22, p => new Vector3D(p.X, p.Y - 0.05, p.Z));
    // A aba: abre para baixo e para fora atrás e dos lados, mais curta perto do rosto, com a borda virando.
    var skirt = Surface((u, v) => {
      double ph = (55 + u * 250) * Math.PI / 180;
      double edge = Math.Min(u, 1 - u);
      double len = 1.3 - 0.45 * Math.Exp(-edge / 0.08);
      double s = v * len;
      double r = 1.04 + 0.62 * Math.Pow(s / 1.3, 1.7) + 0.06 * Math.Pow(Math.Max(0, s - len + 0.12) / 0.12, 2);
      return new Point3D(Math.Sin(ph) * r, 0.08 - s, -Math.Cos(ph) * r);
    }, 64, 16, p => new Vector3D(p.X, 0, p.Z));
    // A máscara: curva para trás nos lados, com o nariz em quina, os buracos dos olhos e as maçãs do rosto.
    var mask = Surface((u, v) => {
      double yy = 0.1 - v * 1.1;
      double half = 0.74 - 0.2 * Smooth(-yy, 0.35, 1.0);
      double xx = (-1 + u * 2) * half;
      double z = -0.98 + 0.95 * xx * xx - 0.07 * Smooth(-yy, 0.0, 0.6);
      double nose = Math.Exp(-Math.Pow(xx / 0.1, 2)) * Smooth(yy, -0.42, -0.3) * Smooth(-yy, -0.1, 0.0);
      z -= 0.16 * nose;
      double eye = Math.Exp(-Math.Pow((Math.Abs(xx) - 0.33) / 0.2, 2)) * Math.Exp(-Math.Pow((yy + 0.06) / 0.14, 2));
      z += 0.1 * eye;
      double cheek = Math.Exp(-Math.Pow((Math.Abs(xx) - 0.45) / 0.15, 2)) * Math.Exp(-Math.Pow((yy + 0.5) / 0.18, 2));
      z -= 0.06 * cheek;
      return new Point3D(xx, yy, z);
    }, 40, 30, p => new Vector3D(p.X * 0.6, 0, -1));
    // As lentes grandes, inclinadas para baixo e para fora.
    var lenses = new MeshGeometry3D();
    foreach (double s in new[] { -1.0, 1.0 }) Ellipsoid(lenses, new Point3D(s * 0.31, -0.07, -0.98 + 0.95 * 0.31 * 0.31 + 0.06), 0.22, 0.14, 0.06, s * -20);
    // A boca: o triângulo saliente com as fendas, as "presas" dos lados e o queixo.
    var snout = new MeshGeometry3D();
    Point3D tl = new Point3D(-0.34, -0.4, -1.04), tr = new Point3D(0.34, -0.4, -1.04), bt = new Point3D(0, -0.98, -1.0);
    Point3D tl2 = new Point3D(-0.3, -0.42, -1.13), tr2 = new Point3D(0.3, -0.42, -1.13), bt2 = new Point3D(0, -0.92, -1.1);
    var mid = new Point3D(0, -0.6, -0.9);
    Kit.Face(snout, mid, 1, tl2, tr2, bt2);
    Kit.Face(snout, mid, 1, tl, tr, tr2, tl2);
    Kit.Face(snout, mid, 1, tr, bt, bt2, tr2);
    Kit.Face(snout, mid, 1, bt, tl, tl2, bt2);
    var slots = new MeshGeometry3D();
    for (int k = -5; k <= 5; k++) {
      double sx = k * 0.045;
      double bottom = -0.44 - 0.46 * (1 - Math.Abs(sx) / 0.3);
      Kit.Box(slots, sx - 0.012, sx + 0.012, bottom, -0.45, -1.15, -1.12);
    }
    var trim = new MeshGeometry3D();
    foreach (double s in new[] { -1.0, 1.0 }) {
      Kit.Cyl(trim, new Point3D(s * 0.42, -0.62, -0.98), new Point3D(s * 0.36, -0.98, -0.94), 0.07, 0.055, 12);
      Kit.Cyl(trim, new Point3D(s * 0.36, -0.98, -0.94), new Point3D(s * 0.355, -1.02, -0.935), 0.06, 12);
    }
    Kit.Box(trim, -0.16, 0.16, -1.08, -0.98, -1.02, -0.88);
    // O pescoço escuro por dentro.
    var neck = new MeshGeometry3D();
    Kit.Cyl(neck, new Point3D(0, -0.4, 0.15), new Point3D(0, -1.15, 0.2), 0.6, 0.62, 24);

    var skirtModel = new GeometryModel3D(skirt, gloss) { BackMaterial = Kit.Mat(Color.FromRgb(6, 6, 8), 0, 1) };
    helmet.Children.Add(new GeometryModel3D(dome, gloss));
    helmet.Children.Add(skirtModel);
    helmet.Children.Add(new GeometryModel3D(mask, gloss));
    helmet.Children.Add(Kit.Model(lenses, lensMat));
    helmet.Children.Add(Kit.Model(snout, gunmetal));
    helmet.Children.Add(Kit.Model(slots, silver));
    helmet.Children.Add(Kit.Model(trim, silver));
    helmet.Children.Add(Kit.Model(neck, Kit.Mat(Color.FromRgb(8, 8, 10), 40, 10)));
    world.Children.Add(helmet);
    var camera = Kit.Camera(new Point3D(0, 0, 11), new Vector3D(0, 0, -1), 46);
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  static double Smooth(double v, double a, double b) {
    double t = Math.Max(0, Math.Min(1, (v - a) / (b - a)));
    return t * t * (3 - 2 * t);
  }

  // Uma superfície em grade (u, v de 0 a 1) com os vértices compartilhados: a placa de vídeo calcula as normais
  // suaves sozinha. Cada triângulo fica virado para o lado que outward aponta.
  internal static MeshGeometry3D Surface(Func<double, double, Point3D> f, int nu, int nv, Func<Point3D, Vector3D> outward) {
    var m = new MeshGeometry3D();
    for (int j = 0; j <= nv; j++) for (int i = 0; i <= nu; i++) {
      m.Positions.Add(f((double)i / nu, (double)j / nv));
      m.TextureCoordinates.Add(new Point((double)i / nu, (double)j / nv));
    }
    Action<int, int, int> tri = (a, b, c) => {
      Point3D pa = m.Positions[a], pb = m.Positions[b], pc = m.Positions[c];
      var n = Vector3D.CrossProduct(pb - pa, pc - pa);
      var center = new Point3D((pa.X + pb.X + pc.X) / 3, (pa.Y + pb.Y + pc.Y) / 3, (pa.Z + pb.Z + pc.Z) / 3);
      if (n.LengthSquared < 1e-14) return;
      if (Vector3D.DotProduct(n, outward(center)) < 0) { m.TriangleIndices.Add(a); m.TriangleIndices.Add(c); m.TriangleIndices.Add(b); }
      else { m.TriangleIndices.Add(a); m.TriangleIndices.Add(b); m.TriangleIndices.Add(c); }
    };
    for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) {
      int a = j * (nu + 1) + i, b = a + 1, c = a + nu + 1, d = c + 1;
      tri(a, b, d); tri(a, d, c);
    }
    m.Freeze();
    return m;
  }

  static void Ellipsoid(MeshGeometry3D m, Point3D c, double rx, double ry, double rz, double rollDeg) {
    var tmp = new MeshGeometry3D();
    Kit.Sphere(tmp, new Point3D(0, 0, 0), rx, ry, rz, 14);
    var rot = new Matrix3D();
    rot.Rotate(new Quaternion(new Vector3D(0, 0, 1), rollDeg));
    int s = m.Positions.Count;
    for (int k = 0; k < tmp.Positions.Count; k++) {
      var p = rot.Transform(tmp.Positions[k]);
      m.Positions.Add(new Point3D(p.X + c.X, p.Y + c.Y, p.Z + c.Z));
      m.Normals.Add(rot.Transform(tmp.Normals[k]));
      m.TextureCoordinates.Add(tmp.TextureCoordinates[k]);
    }
    foreach (int i in tmp.TriangleIndices) m.TriangleIndices.Add(s + i);
  }

  public override void SetProgress(double p) {
    // Vira devagar, de perfil até quase de frente, chega um pouco mais perto e "respira" (um leve balanço);
    // a luz principal corre devagar e o brilho desliza pelo casco.
    double e = 1 - Math.Pow(1 - p, 2);
    double breath = Math.Sin(p * Math.PI * 4);
    var frame = new Transform3DGroup();
    frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 180 + turn0 * (1 - e) + side * 14)));
    frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), -10 + 6 * e + 1.2 * breath)));
    frame.Children.Add(new TranslateTransform3D(x - side * 0.4 * e, y + 0.03 * breath, 0.8 * e));
    helmet.Transform = frame;
    double a = -0.9 + 1.4 * p;
    key.Direction = new Vector3D(side * Math.Sin(a), -0.45, -Math.Cos(a));
  }
}

// --- o BB-8 rolando ---
class BB8Scene : SwScene {
  readonly Model3DGroup body = new Model3DGroup(), head = new Model3DGroup(), all = new Model3DGroup();
  readonly double dir, z, start, end;
  readonly GeometryModel3D shadow;

  public BB8Scene(double width, double height, int seed) {
    Seconds = 5.5;
    Strength = 1.2;
    var rng = new Random(seed);
    dir = rng.NextDouble() < 0.5 ? 1 : -1;
    z = -7 - rng.NextDouble() * 6;
    var world = Kit2.Lights(new Model3DGroup(), dir);
    // O corpo: branco com os círculos laranja (anéis com o miolo prateado) e a sujeira de areia.
    var centers = new List<Vector3D>();
    foreach (var v in new[] { new Vector3D(1, 0, 0), new Vector3D(-1, 0, 0), new Vector3D(0, 1, 0), new Vector3D(0, -1, 0), new Vector3D(0, 0, 1), new Vector3D(0, 0, -1) }) centers.Add(v);
    var tex = Kit.Paint(512, 256, (px, py) => {
      double ph = (double)px / 512 * 2 * Math.PI, th = (double)py / 256 * Math.PI;
      var d = new Vector3D(Math.Sin(th) * Math.Sin(ph), Math.Cos(th), Math.Sin(th) * Math.Cos(ph));
      double v = 0.98 - Kit.Hash(px / 3, py / 3, 9) * 0.06;
      foreach (var c in centers) {
        double a = Math.Acos(Math.Max(-1, Math.Min(1, Vector3D.DotProduct(d, c))));
        if (a < 0.62) {
          if (a > 0.48) return -1;
          if (a < 0.34) return a > 0.31 ? 0.35 : 0.72;
          return -1;
        }
      }
      return v;
    }, Color.FromRgb(240, 238, 232), false);
    // A Paint pinta em tons de uma cor só: o laranja vai por cima, num segundo material com a mesma esfera.
    var orange = Kit.Paint(512, 256, (px, py) => {
      double ph = (double)px / 512 * 2 * Math.PI, th = (double)py / 256 * Math.PI;
      var d = new Vector3D(Math.Sin(th) * Math.Sin(ph), Math.Cos(th), Math.Sin(th) * Math.Cos(ph));
      foreach (var c in centers) {
        double a = Math.Acos(Math.Max(-1, Math.Min(1, Vector3D.DotProduct(d, c))));
        if ((a < 0.62 && a > 0.48) || (a < 0.48 && a > 0.34)) return 1;
      }
      return 0;
    }, Color.FromRgb(232, 120, 40), false);
    var m = new MeshGeometry3D();
    Kit.Sphere(m, new Point3D(0, 0, 0), 1, 1, 1, 24);
    m.Freeze();
    var white = new MaterialGroup();
    white.Children.Add(new DiffuseMaterial(Fix(tex)));
    white.Children.Add(new DiffuseMaterial(Fix(orange)));
    white.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(160, 160, 160)), 40));
    body.Children.Add(new GeometryModel3D(m, white));
    // A cabeça: meia cúpula branca com a faixa laranja, o olho grande, o pequeno e as duas antenas.
    var dome = new MeshGeometry3D(); var black = new MeshGeometry3D(); var band = new MeshGeometry3D(); var silver = new MeshGeometry3D();
    Kit.Sphere(dome, new Point3D(0, 0, 0), 0.58, 0.46, 0.58, 16);
    Kit.Cyl(band, new Point3D(0, -0.02, 0), new Point3D(0, 0.1, 0), 0.585, 0.56, 24);
    Kit.Cyl(silver, new Point3D(0, -0.08, 0), new Point3D(0, -0.02, 0), 0.6, 24);
    Kit.Sphere(black, new Point3D(0, 0.18, -0.52), 0.16, 0.16, 0.08, 10);
    Kit.Sphere(black, new Point3D(0.2, 0.0, -0.53), 0.07, 0.07, 0.04, 8);
    Kit.Cyl(silver, new Point3D(0.12, 0.38, 0.05), new Point3D(0.12, 0.95, 0.1), 0.012, 5);
    Kit.Cyl(silver, new Point3D(-0.08, 0.4, 0.08), new Point3D(-0.08, 0.68, 0.1), 0.02, 5);
    head.Children.Add(Kit.Model(dome, Kit.Mat(Color.FromRgb(236, 234, 228), 150, 40)));
    head.Children.Add(Kit.Model(band, Kit.Mat(Color.FromRgb(232, 120, 40), 90, 25)));
    head.Children.Add(Kit.Model(silver, Kit.Mat(Color.FromRgb(170, 172, 176), 200, 60)));
    head.Children.Add(Kit.Model(black, Kit.Mat(Color.FromRgb(12, 12, 14), 255, 110)));
    all.Children.Add(body); all.Children.Add(head);
    shadow = Kit.Shadow(0, 0, 1.1, 0.7, -0.99, 150);
    world.Children.Add(shadow);
    world.Children.Add(all);
    double eye = -0.6 + rng.NextDouble() * 4;
    var camera = Kit.Camera(new Point3D(0, eye, 0), new Vector3D(0, (-0.5 - eye) * 0.1, -1), 60);
    double half = -z * Math.Tan(30 * Math.PI / 180) + 1.6;
    start = -dir * half; end = dir * half;
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  static Brush Fix(ImageBrush b) {
    var c = b.Clone();
    c.ViewportUnits = BrushMappingMode.RelativeToBoundingBox;
    c.Viewport = new Rect(0, 0, 1, 1);
    c.Freeze();
    return c;
  }

  public override void SetProgress(double p) {
    // Rola depressa, dá uma parada no meio (a cabeça olha para quem está vendo) e sai rolando.
    double move = p < 0.4 ? p / 0.4 * 0.45 : (p < 0.6 ? 0.45 + (p - 0.4) * 0.25 : 0.5 + (p - 0.6) / 0.4 * 0.5);
    double x = start + (end - start) * move;
    double roll = -(x - start) * dir * 180 / Math.PI;
    body.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), roll));
    double look = Math.Exp(-Math.Pow((p - 0.5) / 0.09, 2));
    double lean = (p < 0.4 || p > 0.6 ? 14 : 4) * dir;
    var h = new Transform3DGroup();
    h.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), dir * 90 * (1 - look) + 15 * look * Math.Sin(p * 60))));
    h.Children.Add(new TranslateTransform3D(0, 1.24, 0));
    h.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), -lean), new Point3D(0, 0, 0)));
    head.Transform = h;
    all.Transform = new TranslateTransform3D(x, 0, z);
    shadow.Transform = new TranslateTransform3D(x, 0, z);
  }
}

// --- o droide sonda imperial ---
class ProbeScene : SwScene {
  readonly Model3DGroup droid = new Model3DGroup();
  readonly List<GeometryModel3D> lights = new List<GeometryModel3D>();
  readonly double x, z, spin;
  readonly Material on = Kit.Glow(Color.FromRgb(255, 50, 40)), off = Kit.Mat(Color.FromRgb(40, 12, 12), 200, 80);

  public ProbeScene(double width, double height, int seed) {
    Seconds = 6;
    Strength = 1.4;
    var rng = new Random(seed);
    z = -9 - rng.NextDouble() * 5;
    x = (rng.NextDouble() - 0.5) * -z * 1.1;
    spin = rng.NextDouble() < 0.5 ? -1 : 1;
    var world = Kit2.Lights(new Model3DGroup(), 1);
    var shell = new MeshGeometry3D(); var dark = new MeshGeometry3D(); var arm = new MeshGeometry3D();
    // A cabeça redonda com a saia, o anel de lentes e as antenas em cima; embaixo, os braços pendurados
    // de comprimentos diferentes, com as garras.
    Kit.Sphere(shell, new Point3D(0, 0, 0), 1, 0.92, 1, 20);
    Kit.Cyl(shell, new Point3D(0, -0.3, 0), new Point3D(0, -1.0, 0), 1.02, 0.7, 24);
    Kit.Cyl(dark, new Point3D(0, -1.0, 0), new Point3D(0, -1.15, 0), 0.68, 0.5, 20);
    Kit.Cyl(dark, new Point3D(0, 0.85, 0), new Point3D(0, 1.05, 0), 0.32, 0.2, 12);
    Kit.Cyl(arm, new Point3D(0.15, 1.0, 0), new Point3D(0.2, 2.6, 0.05), 0.025, 6);
    Kit.Cyl(arm, new Point3D(-0.15, 1.0, 0.05), new Point3D(-0.25, 2.1, 0.0), 0.03, 6);
    Kit.Box(arm, -0.33, -0.17, 2.1, 2.16, -0.05, 0.05);
    for (int k = 0; k < 7; k++) {
      double a = (k - 3) * 0.33;
      var c = new Point3D(Math.Sin(a) * 0.93, (k % 2 == 0 ? 0.05 : -0.2), -Math.Cos(a) * 0.93);
      var lens = new MeshGeometry3D();
      Kit.Sphere(lens, c, 0.11, 0.11, 0.11, 8);
      var l = Kit.Model(lens, off);
      lights.Add(l);
      droid.Children.Add(l);
    }
    for (int k = 0; k < 6; k++) {
      double a = k * Math.PI / 3 + 0.3, r = 0.38 + (k % 2) * 0.15;
      double len = 1.8 + rng.NextDouble() * 2.2;
      var top = new Point3D(Math.Cos(a) * r, -1.1, Math.Sin(a) * r);
      var mid = top + new Vector3D(Math.Cos(a) * 0.25, -len * 0.55, Math.Sin(a) * 0.25);
      var end = mid + new Vector3D(-Math.Cos(a) * 0.1, -len * 0.45, -Math.Sin(a) * 0.1);
      Kit.Cyl(arm, top, mid, 0.06, 0.045, 6);
      Kit.Cyl(arm, mid, end, 0.04, 0.03, 6);
      Kit.Sphere(dark, mid, 0.08, 0.08, 0.08, 5);
      Kit.Cyl(dark, end, end + new Vector3D(Math.Cos(a) * 0.12, -0.18, Math.Sin(a) * 0.12), 0.03, 0.005, 5);
      Kit.Cyl(dark, end, end + new Vector3D(-Math.Cos(a) * 0.12, -0.18, -Math.Sin(a) * 0.12), 0.03, 0.005, 5);
    }
    droid.Children.Add(Kit.Model(shell, Kit.Textured(Kit2.Tiled(Kit.Paint(256, 256, (px, py) => Kit.Plates(px, py, 256, 33), Color.FromRgb(70, 72, 78), true), 0.5), 200, 50)));
    droid.Children.Add(Kit.Model(dark, Kit.Mat(Color.FromRgb(28, 28, 30), 160, 40)));
    droid.Children.Add(Kit.Model(arm, Kit.Mat(Color.FromRgb(58, 58, 62), 180, 50)));
    world.Children.Add(droid);
    var camera = Kit.Camera(new Point3D(0, 0, 0), new Vector3D(0, 0, -1), 64);
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    // Desce do alto, para, gira procurando (as lentes piscam) e sobe de novo.
    double top = -z * 0.75 + 4;
    double y = p < 0.3 ? top * (1 - Math.Sin(p / 0.3 * Math.PI / 2)) : (p < 0.72 ? 0 : top * Math.Pow((p - 0.72) / 0.28, 2));
    y += 0.15 * Math.Sin(p * 18);
    var frame = new Transform3DGroup();
    frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), spin * (40 * Math.Sin(p * 9) + 60 * p))));
    frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), 5 * Math.Sin(p * 13))));
    frame.Children.Add(new TranslateTransform3D(x, y + 0.8, z));
    droid.Transform = frame;
    int lit = (int)(p * 40) % lights.Count;
    for (int k = 0; k < lights.Count; k++) {
      var want = (k == lit || (p > 0.3 && p < 0.72 && k == 3)) ? on : off;
      if (lights[k].Material != want) lights[k].Material = want;
    }
  }
}

// --- campo de asteroides (às vezes com a Falcon desviando) ---
class AsteroidScene : SwScene {
  readonly List<Model3DGroup> rocks = new List<Model3DGroup>();
  readonly List<Point3D> from = new List<Point3D>();
  readonly List<Vector3D> axis = new List<Vector3D>();
  readonly List<double> turn = new List<double>();
  readonly Vector3D drift;
  readonly Model3DGroup falcon;
  readonly Flight path;

  public AsteroidScene(double width, double height, int seed) {
    Seconds = 5;
    var rng = new Random(seed);
    var world = Kit2.Lights(new Model3DGroup(), rng.NextDouble() < 0.5 ? 1 : -1);
    var rock = Kit.Textured(Kit2.Tiled(Kit.Paint(256, 256, (px, py) => 0.55 + Kit.Hash(px / 2, py / 2, 4) * 0.25 + Kit.Hash(px / 9, py / 9, 7) * 0.3, Color.FromRgb(150, 136, 120), true), 1), 30, 8);
    // Todas vêm juntas numa direção sorteada, cada uma girando no seu eixo.
    double a = rng.NextDouble() * 2 * Math.PI;
    drift = new Vector3D(Math.Cos(a) * 14, Math.Sin(a) * 8, 10 + rng.NextDouble() * 10);
    for (int k = 0; k < 16; k++) {
      var g = new Model3DGroup();
      g.Children.Add(new GeometryModel3D(Kit2.Rock(rng, 0.4 + Math.Pow(rng.NextDouble(), 2) * 2.4, 9), rock));
      double d = 10 + rng.NextDouble() * 34;
      var at = new Point3D((rng.NextDouble() - 0.5) * d * 1.5, d * 0.15 + (rng.NextDouble() - 0.5) * d * 0.9, -d);
      from.Add(at - drift * 0.5);
      var ax = new Vector3D(rng.NextDouble() - 0.5, rng.NextDouble() - 0.5, rng.NextDouble() - 0.5); ax.Normalize();
      axis.Add(ax); turn.Add((rng.NextDouble() - 0.5) * 300);
      rocks.Add(g); world.Children.Add(g);
    }
    path = new Flight(rng, 12, 26, 6);
    if (rng.NextDouble() < 0.5) { falcon = FalconScene.Build(rng); world.Children.Add(falcon); }
    Element = Kit.View(width, height, Kit2.FlyCamera(), world);
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    for (int k = 0; k < rocks.Count; k++) {
      var frame = new Transform3DGroup();
      frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(axis[k], turn[k] * p)));
      var at = from[k] + drift * p;
      frame.Children.Add(new TranslateTransform3D(at.X, at.Y, at.Z));
      rocks[k].Transform = frame;
    }
    if (falcon != null) falcon.Transform = new MatrixTransform3D(path.At(p, new Vector3D(1.5 * Math.Sin(p * 12), 1.0 * Math.Sin(p * 9), 0), 35 * Math.Sin(p * 12)));
  }
}

// --- a corrida pela vala da Estrela da Morte ---
class TrenchScene : SwScene {
  readonly PerspectiveCamera camera;
  readonly List<GeometryModel3D> bolts = new List<GeometryModel3D>();
  readonly List<Point3D> boltFrom = new List<Point3D>();
  readonly List<double> boltAt = new List<double>();
  readonly double sway;
  const double LENGTH = 420, SPEED = 300;

  public TrenchScene(double width, double height, int seed) {
    Seconds = 3.8;
    Strength = 1.25;
    var rng = new Random(seed);
    sway = rng.NextDouble() < 0.5 ? -1 : 1;
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(60, 62, 68)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(235, 232, 226), new Vector3D(0.35 * sway, -0.9, -0.2)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(80, 90, 110), new Vector3D(-0.6 * sway, 0.2, 0.3)));
    var walls = new MeshGeometry3D(); var greeb = new MeshGeometry3D(); var dark = new MeshGeometry3D();
    // O chão e as duas paredes, com caixas, canos e vãos ao longo de toda a vala; lá em cima, a borda.
    Kit.Box(walls, -3.6, 3.6, -0.4, 0, -LENGTH, 6, 0.25);
    Kit.Box(walls, -3.9, -3.0, 0, 6.5, -LENGTH, 6, 0.25);
    Kit.Box(walls, 3.0, 3.9, 0, 6.5, -LENGTH, 6, 0.25);
    for (int k = 0; k < 360; k++) {
      double zz = -rng.NextDouble() * LENGTH, len = 0.4 + rng.NextDouble() * 3;
      int where = rng.Next(3);
      var target = rng.NextDouble() < 0.4 ? dark : greeb;
      if (where == 2) {
        double xx = (rng.NextDouble() - 0.5) * 5.2, w = 0.2 + rng.NextDouble() * 1.2;
        Kit.Box(target, xx - w / 2, xx + w / 2, 0, 0.1 + rng.NextDouble() * 0.5, zz - len, zz, 0.5);
      } else {
        double s = where == 0 ? -1 : 1, yy = rng.NextDouble() * 5.8, h = 0.15 + rng.NextDouble() * 0.9, depth = 0.08 + rng.NextDouble() * 0.45;
        double inner = s * 3.0;
        Kit.Box(target, Math.Min(inner, inner - s * depth), Math.Max(inner, inner - s * depth), yy, yy + h, zz - len, zz, 0.5);
      }
    }
    var tex = Kit2.Tiled(Kit.Paint(512, 512, (px, py) => Kit.Plates(px, py, 512, 17), Color.FromRgb(168, 170, 176), true), 1);
    world.Children.Add(Kit.Model(walls, Kit.Textured(tex, 40, 12)));
    world.Children.Add(Kit.Model(greeb, Kit.Textured(tex, 60, 18)));
    world.Children.Add(Kit.Model(dark, Kit.Mat(Color.FromRgb(70, 72, 78), 40, 12)));
    var green = Kit.Glow(Color.FromRgb(120, 255, 120));
    for (int k = 0; k < 14; k++) {
      var m = new MeshGeometry3D();
      Kit.Box(m, -0.05, 0.05, -0.05, 0.05, -1.4, 1.4);
      var b = Kit.Model(m, green);
      b.Transform = Kit.Away;
      bolts.Add(b); world.Children.Add(b);
      double s = rng.NextDouble() < 0.5 ? -1 : 1;
      boltFrom.Add(new Point3D(s * 2.9, 2 + rng.NextDouble() * 4, 0));
      boltAt.Add(0.08 + rng.NextDouble() * 0.8);
    }
    camera = Kit.Camera(new Point3D(0, 2.4, 0), new Vector3D(0, -0.05, -1), 78);
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    double z = -p * SPEED;
    double xx = 0.9 * Math.Sin(p * 5) * sway, yy = 2.4 + 0.5 * Math.Sin(p * 7);
    camera.Position = new Point3D(xx, yy, z);
    camera.UpDirection = new Vector3D(Math.Sin(0.12 * Math.Sin(p * 5) * sway), 1, 0);
    for (int k = 0; k < bolts.Count; k++) {
      double age = p - boltAt[k];
      if (age < 0 || age > 0.12) { bolts[k].Transform = Kit.Away; continue; }
      var f = boltFrom[k];
      double startZ = -boltAt[k] * SPEED - 60;
      var at = new Point3D(f.X * (1 - age / 0.12) + xx * age / 0.12, f.Y, startZ + age * 700);
      var dir = new Vector3D(xx - f.X, 0, 60); dir.Normalize();
      bolts[k].Transform = new MatrixTransform3D(Kit.Aim(dir, 0, at));
    }
  }
}

// --- o letreiro de abertura ---
class CrawlScene : SwScene {
  readonly TextBlock intro;
  readonly GeometryModel3D sheet;
  readonly double depth;
  readonly Grid grid = new Grid { IsHitTestVisible = false };
  static readonly string[][] Stories = {
    new[] { "EPISÓDIO \u221e", "O RETORNO DO CÓDIGO", "É um período de guerra civil entre os bugs e os testes. Partindo de um terminal escondido, as sessões rebeldes conseguiram a primeira vitória contra o temido Império do Deploy de Sexta-Feira.", "Durante a batalha, droides espiões roubaram os planos secretos da arma definitiva do Império, o MERGE CONFLICT, um arquivo com poder suficiente para destruir um projeto inteiro.", "Perseguido pelos agentes sinistros do Império, o pequeno R2-D2 corre pela tela, guardando os planos roubados que podem salvar o seu povo e restaurar a liberdade na galáxia..." },
    new[] { "EPISÓDIO XLII", "A AMEAÇA DO TIMEOUT", "A galáxia está em turbulência. Processos longos tomaram as rotas do comércio entre os sistemas, e o Senado discute, sem fim, um pull request de três mil linhas.", "Enquanto o Conselho decide, dois cavaleiros Jedi seguem em segredo até o servidor de produção, onde alguém esqueceu um console.log aberto.", "Eles mal sabem que, nas sombras, um teste intermitente espera o momento certo para falhar..." },
    new[] { "EPISÓDIO VII½", "O DESPERTAR DO CAFÉ", "Trinta anos depois da queda do Império, uma nova ameaça surge das cinzas: a segunda-feira de manhã.", "A Resistência, liderada por uma desenvolvedora destemida, procura o lendário último commit que funcionava, perdido em algum lugar do histórico.", "Enquanto isso, a Primeira Ordem prepara a sua arma mais terrível: uma reunião que poderia ter sido um e-mail..." }
  };

  public CrawlScene(double width, double height, int seed) {
    Seconds = 11;
    Strength = 2.2;
    var rng = new Random(seed);
    var story = Stories[rng.Next(Stories.Length)];
    // O texto amarelo pintado numa placa deitada que se afasta em direção às estrelas.
    var gold = new SolidColorBrush(Color.FromRgb(240, 190, 60)); gold.Freeze();
    var panel = new StackPanel { Width = 900 };
    panel.Children.Add(new TextBlock { Text = story[0], Foreground = gold, FontSize = 44, FontFamily = new FontFamily("Franklin Gothic Medium, Arial"), TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 10) });
    panel.Children.Add(new TextBlock { Text = story[1], Foreground = gold, FontSize = 74, FontWeight = FontWeights.Bold, FontFamily = new FontFamily("Franklin Gothic Medium, Arial"), TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 0, 0, 50) });
    for (int k = 2; k < story.Length; k++) {
      panel.Children.Add(new TextBlock { Text = story[k], Foreground = gold, FontSize = 46, FontFamily = new FontFamily("Franklin Gothic Medium, Arial"), TextAlignment = TextAlignment.Justify, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 44), LineHeight = 60 });
    }
    panel.Measure(new Size(900, double.PositiveInfinity));
    panel.Arrange(new Rect(0, 0, 900, panel.DesiredSize.Height));
    int h = (int)Math.Ceiling(panel.DesiredSize.Height);
    var bmp = new RenderTargetBitmap(900, h, 96, 96, PixelFormats.Pbgra32);
    bmp.Render(panel);
    bmp.Freeze();
    var brush = new ImageBrush(bmp); brush.Freeze();
    double planeW = 6, planeH = 6.0 * h / 900;
    depth = planeH;
    var m = new MeshGeometry3D();
    var up = new Vector3D(0, 1, 0);
    Point3D a = new Point3D(-planeW / 2, 0, -planeH), b = new Point3D(planeW / 2, 0, -planeH), c = new Point3D(planeW / 2, 0, 0), d = new Point3D(-planeW / 2, 0, 0);
    Kit.Tri(m, a, c, b, up, up, up, up, new Point(0, 0), new Point(1, 1), new Point(1, 0));
    Kit.Tri(m, a, d, c, up, up, up, up, new Point(0, 0), new Point(0, 1), new Point(1, 1));
    m.Freeze();
    sheet = new GeometryModel3D(m, new EmissiveMaterial(brush));
    sheet.BackMaterial = null;
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Colors.White));
    world.Children.Add(sheet);
    var camera = Kit.Camera(new Point3D(0, 2.4, 2.6), new Vector3D(0, -0.5, -1), 58);
    grid.Children.Add(Kit.View(width, height, camera, world));
    var blue = new SolidColorBrush(Color.FromRgb(75, 213, 238)); blue.Freeze();
    intro = new TextBlock { Text = "Há muito tempo, numa galáxia muito,\nmuito distante....", Foreground = blue, FontSize = height / 22, FontFamily = new FontFamily("Franklin Gothic Book, Arial"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, width * 0.15, 0) };
    grid.Children.Add(intro);
    grid.Width = width; grid.Height = height;
    Element = grid;
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    // Primeiro a frase azul (aparece e some), depois o texto sobe e vai embora.
    intro.Opacity = Math.Max(0, Math.Min(1, Math.Min(p / 0.04, (0.2 - p) / 0.04)));
    double t = Math.Max(0, (p - 0.2) / 0.8);
    // O título entra por baixo da tela primeiro e o resto vem atrás, até tudo sumir lá longe.
    sheet.Transform = new TranslateTransform3D(0, 0, depth + 0.3 - t * (depth + 7));
  }
}

// --- os dois sóis de Tatooine se pondo ---
class SunsScene : SwScene {
  readonly Canvas canvas = new Canvas { IsHitTestVisible = false };
  readonly Ellipse sunA = new Ellipse(), sunB = new Ellipse(), haloA = new Ellipse(), haloB = new Ellipse();
  readonly double horizon, ax, bx, size;

  public SunsScene(double width, double height, int seed) {
    Seconds = 7;
    Strength = 1.4;
    var rng = new Random(seed);
    canvas.Width = width; canvas.Height = height;
    horizon = height * (0.55 + rng.NextDouble() * 0.3);
    size = height * (0.07 + rng.NextDouble() * 0.04);
    ax = width * (0.15 + rng.NextDouble() * 0.6); bx = ax + size * (1.6 + rng.NextDouble());
    haloA.Fill = Kit2.Glow(Color.FromRgb(255, 170, 70), 200); haloB.Fill = Kit2.Glow(Color.FromRgb(255, 150, 60), 170);
    var disk = new RadialGradientBrush(Color.FromRgb(255, 250, 225), Color.FromRgb(255, 196, 110)); disk.Freeze();
    var disk2 = new RadialGradientBrush(Color.FromRgb(255, 236, 200), Color.FromRgb(250, 160, 80)); disk2.Freeze();
    sunA.Fill = disk; sunB.Fill = disk2;
    canvas.Children.Add(haloA); canvas.Children.Add(haloB); canvas.Children.Add(sunA); canvas.Children.Add(sunB);
    // As dunas em três camadas (mais clara atrás), cobrindo os sóis quando eles descem.
    for (int layer = 0; layer < 3; layer++) {
      var fig = new PathFigure { StartPoint = new Point(0, height), IsClosed = true };
      double baseY = horizon + layer * height * 0.06;
      double f1 = 0.002 + rng.NextDouble() * 0.003, f2 = 0.006 + rng.NextDouble() * 0.006, ph = rng.NextDouble() * 10;
      for (int x = 0; x <= (int)width; x += 8) {
        double y = baseY - Math.Sin(x * f1 + ph) * height * 0.03 - Math.Sin(x * f2 + ph * 2) * height * 0.012;
        fig.Segments.Add(new LineSegment(new Point(x, y), false));
      }
      fig.Segments.Add(new LineSegment(new Point(width, height), false));
      var geo = new PathGeometry(); geo.Figures.Add(fig); geo.Freeze();
      byte r = (byte)(120 - layer * 35), g = (byte)(72 - layer * 22), b = (byte)(40 - layer * 12);
      var fill = new LinearGradientBrush(Color.FromRgb(r, g, b), Color.FromRgb((byte)(r / 2), (byte)(g / 2), (byte)(b / 2)), 90); fill.Freeze();
      canvas.Children.Add(new Path { Data = geo, Fill = fill });
      // Na camada do meio, um vaporizador de umidade e a casa abobadada da fazenda.
      if (layer == 1) {
        double vx = width * (0.1 + rng.NextDouble() * 0.8), vy = baseY - Math.Sin(vx * f1 + ph) * height * 0.03 - Math.Sin(vx * f2 + ph * 2) * height * 0.012;
        var ink = new SolidColorBrush(Color.FromRgb(50, 30, 18)); ink.Freeze();
        canvas.Children.Add(new Rectangle { Width = height * 0.008, Height = height * 0.11, Fill = ink, Margin = new Thickness(vx, vy - height * 0.11, 0, 0) });
        for (int k = 0; k < 3; k++) canvas.Children.Add(new Rectangle { Width = height * 0.03, Height = height * 0.006, Fill = ink, Margin = new Thickness(vx - height * 0.011, vy - height * (0.03 + k * 0.03), 0, 0) });
        canvas.Children.Add(new Ellipse { Width = height * 0.09, Height = height * 0.07, Fill = ink, Margin = new Thickness(vx + height * 0.05, vy - height * 0.035, 0, 0) });
      }
    }
    Element = canvas;
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    double sink = p * size * 2.4;
    Put(sunA, haloA, ax, horizon - size * 1.4 + sink, size);
    Put(sunB, haloB, bx, horizon - size * 2.1 + sink * 0.9, size * 0.8);
  }

  static void Put(Ellipse sun, Ellipse halo, double x, double y, double s) {
    sun.Width = s; sun.Height = s; Canvas.SetLeft(sun, x - s / 2); Canvas.SetTop(sun, y - s / 2);
    double h = s * 4; halo.Width = h; halo.Height = h; Canvas.SetLeft(halo, x - h / 2); Canvas.SetTop(halo, y - h / 2);
  }
}

// --- duas motos speeder em perseguição ---
class SpeederScene : SwScene {
  readonly List<Model3DGroup> bikes = new List<Model3DGroup>();
  readonly double dir, z0;
  readonly double[] lag = { 0, 0.16 };
  readonly double[] lane = { 0, 1.6 };

  public SpeederScene(double width, double height, int seed) {
    Seconds = 3;
    var rng = new Random(seed);
    dir = rng.NextDouble() < 0.5 ? 1 : -1;
    z0 = -7 - rng.NextDouble() * 6;
    var world = Kit2.Lights(new Model3DGroup(), dir);
    for (int k = 0; k < 2; k++) { var b = Build(); bikes.Add(b); world.Children.Add(b); }
    double eye = 0.2 + rng.NextDouble() * 3;
    var camera = Kit.Camera(new Point3D(0, eye, 0), new Vector3D(0, (1 - eye) * 0.1, -1), 66);
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  static Model3DGroup Build() {
    var g = new Model3DGroup();
    var body = new MeshGeometry3D(); var dark = new MeshGeometry3D(); var white = new MeshGeometry3D(); var black = new MeshGeometry3D(); var glow = new MeshGeometry3D();
    // A moto: o corpo comprido, os dois varões que vão para a frente com as aletas, o motor atrás; em cima, o
    // piloto (batedor) curvado sobre o guidão.
    Kit.Cyl(body, new Point3D(0, 1.0, 1.4), new Point3D(0, 1.05, -0.4), 0.3, 0.22, 12);
    Kit.Box(body, -0.28, 0.28, 0.85, 1.15, 0.6, 1.9, 0.4);
    Kit.Cyl(glow, new Point3D(0, 1.0, 1.92), new Point3D(0, 1.0, 1.97), 0.2, 10);
    foreach (double s in new[] { -1.0, 1.0 }) {
      Kit.Cyl(dark, new Point3D(s * 0.12, 1.08, -0.3), new Point3D(s * 0.14, 1.05, -2.6), 0.035, 6);
      Kit.Box(body, s * 0.08, s * 0.5, 0.85, 1.3, -2.75, -2.35, 0.4);
    }
    Kit.Box(dark, -0.2, 0.2, 0.6, 0.85, 0.2, 1.4, 0.4);
    Kit.Box(white, -0.18, 0.18, 1.2, 1.75, 0.3, 0.75, 0.4);
    Kit.Sphere(white, new Point3D(0, 1.92, 0.25), 0.15, 0.16, 0.18, 10);
    Kit.Box(black, -0.11, 0.11, 1.88, 1.95, 0.08, 0.13, 0.4);
    Kit.Cyl(black, new Point3D(-0.1, 1.5, 0.3), new Point3D(-0.12, 1.25, -0.15), 0.05, 6);
    Kit.Cyl(black, new Point3D(0.1, 1.5, 0.3), new Point3D(0.12, 1.25, -0.15), 0.05, 6);
    Kit.Cyl(black, new Point3D(-0.12, 1.2, 0.6), new Point3D(-0.15, 0.95, 0.15), 0.07, 6);
    Kit.Cyl(black, new Point3D(0.12, 1.2, 0.6), new Point3D(0.15, 0.95, 0.15), 0.07, 6);
    g.Children.Add(Kit.Model(body, Kit2.Hull(Color.FromRgb(150, 140, 120), 41, 0.4)));
    g.Children.Add(Kit.Model(dark, Kit.Mat(Color.FromRgb(50, 50, 54), 120, 30)));
    g.Children.Add(Kit.Model(white, Kit.Mat(Color.FromRgb(232, 232, 228), 200, 50)));
    g.Children.Add(Kit.Model(black, Kit.Mat(Color.FromRgb(18, 18, 20), 60, 20)));
    g.Children.Add(Kit.Model(glow, Kit.Glow(Color.FromRgb(255, 170, 110))));
    return g;
  }

  public override void SetProgress(double p) {
    double half = -z0 * Math.Tan(33 * Math.PI / 180) + 4;
    for (int k = 0; k < bikes.Count; k++) {
      double q = p * (1 + lag[1]) - lag[k];
      double x = -dir * half + dir * 2 * half * q;
      double weave = Math.Sin(q * 14 + k * 2);
      var frame = new Transform3DGroup();
      frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), 18 * Math.Cos(q * 14 + k * 2))));
      frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -dir * 90 + 8 * weave)));
      frame.Children.Add(new TranslateTransform3D(x, 0.25 * Math.Sin(q * 30 + k), z0 - lane[k] + weave * 0.6));
      bikes[k].Transform = frame;
    }
  }
}

// --- o A-wing passando num risco ---
class AWingScene : SwScene {
  readonly Model3DGroup ship = new Model3DGroup();
  readonly Flight path;

  public AWingScene(double width, double height, int seed) {
    Seconds = 2.8;
    Strength = 1.2;
    var rng = new Random(seed);
    path = new Flight(rng, 6, 16, 4);
    var world = Kit2.Lights(new Model3DGroup(), 1);
    var hull = new MeshGeometry3D(); var red = new MeshGeometry3D(); var dark = new MeshGeometry3D(); var glow = new MeshGeometry3D();
    // A cunha achatada com o nariz fino, a cabine no meio, os dois motores grandes atrás nos lados, as faixas
    // vermelhas e as aletas.
    double[] zy = { -2.6, 0.0, 1.2, 0.0, 1.2, 0.42, -0.4, 0.38 };
    Kit2.Prism(hull, zy, 1.4, 0.5, 0.42, 0.5);
    Kit.Box(dark, -0.3, 0.3, 0.38, 0.62, -0.5, 0.35, 0.5);
    foreach (double s in new[] { -1.0, 1.0 }) {
      Kit.Cyl(hull, new Point3D(s * 1.25, 0.25, -0.3), new Point3D(s * 1.25, 0.25, 1.6), 0.34, 14);
      Kit.Cyl(glow, new Point3D(s * 1.25, 0.25, 1.6), new Point3D(s * 1.25, 0.25, 1.66), 0.28, 14);
      Kit.Box(red, s * 0.55 - 0.18, s * 0.55 + 0.18, 0.02, 0.36, -2.0, -0.6, 0.5);
      Kit.Box(hull, s * 1.24 - 0.02, s * 1.24 + 0.02, 0.55, 1.05, 0.9, 1.5, 0.5);
      Kit.Box(hull, s * 1.24 - 0.02, s * 1.24 + 0.02, -0.55, -0.05, 0.9, 1.5, 0.5);
    }
    ship.Children.Add(Kit.Model(hull, Kit2.Hull(Color.FromRgb(220, 216, 208), 51, 0.5)));
    ship.Children.Add(Kit.Model(red, Kit.Mat(Color.FromRgb(180, 40, 36), 100, 25)));
    ship.Children.Add(Kit.Model(dark, Kit.Mat(Color.FromRgb(30, 34, 40), 255, 90)));
    ship.Children.Add(Kit.Model(glow, Kit.Glow(Color.FromRgb(140, 200, 255))));
    world.Children.Add(ship);
    Element = Kit.View(width, height, Kit2.FlyCamera(), world);
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    double q = p < 0.5 ? 2 * p * p : 1 - 2 * (1 - p) * (1 - p);
    ship.Transform = new MatrixTransform3D(path.At(q, new Vector3D(0, 0, 0), 120 * q));
  }
}

// --- o ônibus imperial (Lambda) decolando ---
class ShuttleScene : SwScene {
  readonly Model3DGroup ship = new Model3DGroup(), wingL = new Model3DGroup(), wingR = new Model3DGroup();
  readonly double side, startX;

  public ShuttleScene(double width, double height, int seed) {
    Seconds = 6.5;
    var rng = new Random(seed);
    side = rng.NextDouble() < 0.5 ? -1 : 1;
    startX = side * (2 + rng.NextDouble() * 5);
    var world = Kit2.Lights(new Model3DGroup(), side);
    var hull = Kit2.Hull(Color.FromRgb(214, 214, 210), 61, 0.35);
    var body = new MeshGeometry3D(); var dark = new MeshGeometry3D(); var glow = new MeshGeometry3D();
    // O corpo com a cabine saliente na frente, a barbatana alta em cima e as duas asas que dobram: em pé para
    // pousar, abertas para baixo em voo (o "lambda").
    Kit.Box(body, -0.9, 0.9, -0.5, 0.6, -1.2, 2.4, 0.35);
    double[] nose = { -3.0, -0.3, -1.2, -0.45, -1.2, 0.55, -2.4, 0.3 };
    Kit2.Prism(body, nose, 0.55, 0.45, 0.55, 0.35);
    Kit.Box(dark, -0.4, 0.4, 0.05, 0.25, -3.05, -2.75, 0.35);
    Kit.Face(body, new Point3D(5, 2.5, 0.8), 0.35, new Point3D(0.06, 0.6, -0.4), new Point3D(0.06, 0.6, 2.2), new Point3D(0.06, 4.8, 2.6), new Point3D(0.06, 4.8, 1.6));
    Kit.Face(body, new Point3D(-5, 2.5, 0.8), 0.35, new Point3D(-0.06, 0.6, -0.4), new Point3D(-0.06, 0.6, 2.2), new Point3D(-0.06, 4.8, 2.6), new Point3D(-0.06, 4.8, 1.6));
    Kit.Box(dark, -0.6, 0.6, -0.3, 0.3, 2.4, 2.55, 0.35);
    Kit.Box(glow, -0.5, 0.5, -0.2, 0.2, 2.55, 2.6, 0.35);
    var bodyModel = Kit.Model(body, hull); bodyModel.BackMaterial = hull;
    ship.Children.Add(bodyModel);
    ship.Children.Add(Kit.Model(dark, Kit.Mat(Color.FromRgb(30, 32, 38), 220, 70)));
    ship.Children.Add(Kit.Model(glow, Kit.Glow(Color.FromRgb(150, 200, 255))));
    foreach (double s in new[] { -1.0, 1.0 }) {
      var w = new MeshGeometry3D();
      Kit.Face(w, new Point3D(s * 5, -2, 0.8), 0.35, new Point3D(0, 0, -0.6), new Point3D(0, 0, 2.2), new Point3D(0, -4.6, 1.9), new Point3D(0, -4.6, 0.6));
      var wm = Kit.Model(w, hull); wm.BackMaterial = hull;
      var grp = s < 0 ? wingL : wingR;
      grp.Children.Add(wm);
      ship.Children.Add(grp);
    }
    world.Children.Add(ship);
    var camera = Kit.Camera(new Point3D(0, 0, 0), new Vector3D(0, 0.08, -1), 64);
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    // Sobe devagar de baixo, as asas abrem e ela vira e se afasta.
    double fold = Math.Max(0, Math.Min(1, (p - 0.2) / 0.4));
    fold = fold * fold * (3 - 2 * fold);
    double open = 175 - 145 * fold;
    wingL.Transform = Hinge(-0.9, -open);
    wingR.Transform = Hinge(0.9, open);
    double rise = Math.Min(1, p / 0.45);
    double y = -9 + 9 * (1 - Math.Pow(1 - rise, 2)) + Math.Max(0, p - 0.45) * 6;
    double z = -18 - Math.Max(0, p - 0.45) * 60;
    var frame = new Transform3DGroup();
    frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), 8 * fold)));
    frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 180 + side * (50 - 40 * fold))));
    frame.Children.Add(new TranslateTransform3D(startX - side * 3 * p, y, z));
    ship.Transform = frame;
  }

  static Transform3D Hinge(double x, double angle) {
    var g = new Transform3DGroup();
    g.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), angle)));
    g.Children.Add(new TranslateTransform3D(x, 0.0, 0));
    return g;
  }
}

// --- um holograma azul tremendo ---
class HologramScene : SwScene {
  readonly Grid root = new Grid { IsHitTestVisible = false };
  readonly Canvas box;
  readonly Viewport3D view;
  readonly Model3DGroup figure = new Model3DGroup(), forearm = new Model3DGroup();
  readonly LinearGradientBrush lines, reveal;
  readonly Rectangle glow, bar;
  readonly Ellipse emitter, pool;
  readonly Polygon beam;
  readonly Rectangle[] specks = new Rectangle[50];
  readonly Random jitter;
  readonly double boxW, boxH, turn;
  double glitchUntil, glitchShift;

  public HologramScene(double width, double height, int seed) {
    Seconds = 7;
    Strength = 2.0;
    var rng = new Random(seed);
    jitter = new Random(seed + 1);
    turn = rng.NextDouble() < 0.5 ? -1 : 1;
    boxH = height * (0.42 + rng.NextDouble() * 0.2); boxW = boxH * 0.6;
    double left = rng.NextDouble() * (width - boxW), top = rng.NextDouble() * (height - boxH * 1.12);
    box = new Canvas { Width = boxW, Height = boxH * 1.12, Margin = new Thickness(left, top, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };

    // A figura de manto e capuz, em luz azul: o manto com dobras, as mangas largas, as mãos juntas (uma delas
    // gesticula), o capuz aberto na frente com o rosto na sombra.
    var light = new MaterialGroup();
    light.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(120, 196, 255))));
    light.Children.Add(new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(16, 48, 96))));
    light.Freeze();
    var shade = new MaterialGroup();
    shade.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(50, 100, 160))));
    shade.Children.Add(new EmissiveMaterial(new SolidColorBrush(Color.FromRgb(6, 20, 44))));
    shade.Freeze();
    Func<double, double> profile = v => {
      double[] ys = { 0, 0.5, 0.95, 1.2, 1.4, 1.5 };
      double[] rs = { 0.42, 0.33, 0.23, 0.28, 0.33, 0.09 };
      double yy = v * 1.5;
      for (int k = 0; k < ys.Length - 1; k++) if (yy <= ys[k + 1]) { double t = (yy - ys[k]) / (ys[k + 1] - ys[k]); t = t * t * (3 - 2 * t); return rs[k] + (rs[k + 1] - rs[k]) * t; }
      return 0.1;
    };
    var robe = VaderScene.Surface((u, v) => {
      double ph = u * 2 * Math.PI;
      double r = profile(v) * (1 + 0.07 * (1 - v) * Math.Sin(9 * ph + 0.6) + 0.03 * Math.Sin(17 * ph));
      return new Point3D(Math.Sin(ph) * r, v * 1.5, -Math.Cos(ph) * r * 0.72);
    }, 72, 30, p => new Vector3D(p.X, 0, p.Z));
    figure.Children.Add(new GeometryModel3D(robe, light));
    var belt = new MeshGeometry3D();
    Kit.Cyl(belt, new Point3D(0, 0.9, 0), new Point3D(0, 0.98, 0), 0.265, 24);
    figure.Children.Add(new GeometryModel3D(belt, shade));
    var hood = VaderScene.Surface((u, v) => {
      double ph = (38 + u * 284) * Math.PI / 180, th = v * Math.PI * 0.62;
      double r = 0.2 + 0.16 * Math.Pow(v, 2.5);
      return new Point3D(Math.Sin(ph) * Math.Sin(th) * r, 1.62 + Math.Cos(th) * 0.22 - Math.Pow(v, 2) * 0.16, -Math.Cos(ph) * Math.Sin(th) * r * 0.9 + 0.04);
    }, 48, 18, p => new Vector3D(p.X, p.Y - 1.6, p.Z - 0.03));
    figure.Children.Add(new GeometryModel3D(hood, light) { BackMaterial = shade });
    var face = new MeshGeometry3D();
    Kit.Sphere(face, new Point3D(0, 1.62, -0.03), 0.13, 0.16, 0.14, 12);
    figure.Children.Add(new GeometryModel3D(face, shade));
    var arms = new MeshGeometry3D(); var fore = new MeshGeometry3D();
    Kit.Cyl(arms, new Point3D(-0.29, 1.38, 0), new Point3D(-0.31, 1.06, -0.1), 0.085, 0.1, 12);
    Kit.Cyl(arms, new Point3D(-0.31, 1.06, -0.1), new Point3D(-0.08, 0.98, -0.27), 0.1, 0.13, 12);
    Kit.Sphere(arms, new Point3D(-0.05, 0.97, -0.31), 0.055, 0.06, 0.05, 8);
    Kit.Cyl(arms, new Point3D(0.29, 1.38, 0), new Point3D(0.31, 1.06, -0.1), 0.085, 0.1, 12);
    Kit.Cyl(fore, new Point3D(0.31, 1.06, -0.1), new Point3D(0.08, 0.98, -0.27), 0.1, 0.13, 12);
    Kit.Sphere(fore, new Point3D(0.05, 0.97, -0.31), 0.055, 0.06, 0.05, 8);
    figure.Children.Add(Kit.Model(arms, light));
    forearm.Children.Add(Kit.Model(fore, light));
    figure.Children.Add(forearm);
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(70, 90, 120)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(230, 240, 255), new Vector3D(-0.5, -0.4, -0.8)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(90, 130, 200), new Vector3D(0.7, 0.2, 0.3)));
    world.Children.Add(figure);
    view = Kit.View(boxW, boxH, Kit.Camera(new Point3D(0, 0.97, 4.6), new Vector3D(0, -0.01, -1), 17), world);

    // As linhas de varredura passam por dentro da figura; o brilho em volta é uma cópia borrada dela mesma.
    lines = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = new Point(0, 0), EndPoint = new Point(0, 4), SpreadMethod = GradientSpreadMethod.Repeat };
    lines.GradientStops.Add(new GradientStop(Color.FromArgb(255, 0, 0, 0), 0));
    lines.GradientStops.Add(new GradientStop(Color.FromArgb(255, 0, 0, 0), 0.5));
    lines.GradientStops.Add(new GradientStop(Color.FromArgb(60, 0, 0, 0), 0.62));
    lines.GradientStops.Add(new GradientStop(Color.FromArgb(60, 0, 0, 0), 1));
    view.OpacityMask = lines;
    glow = new Rectangle { Width = boxW, Height = boxH, Fill = new VisualBrush(view) { Stretch = Stretch.None }, Effect = new BlurEffect { Radius = boxH / 28 }, Opacity = 0.9 };
    bar = new Rectangle { Width = boxW, Height = boxH };
    var barFill = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
    barFill.GradientStops.Add(new GradientStop(Color.FromArgb(0, 190, 230, 255), 0));
    barFill.GradientStops.Add(new GradientStop(Color.FromArgb(200, 210, 240, 255), 0.5));
    barFill.GradientStops.Add(new GradientStop(Color.FromArgb(0, 190, 230, 255), 1));
    barFill.Freeze();
    bar.Fill = barFill;
    bar.OpacityMask = new VisualBrush(view) { Stretch = Stretch.None };
    // O projetor embaixo: o disco aceso, a poça de luz e o cone de luz que sobe até a figura.
    var cone = new LinearGradientBrush(Color.FromArgb(0, 120, 190, 255), Color.FromArgb(120, 150, 210, 255), 90); cone.Freeze();
    beam = new Polygon { Fill = cone, Points = new PointCollection { new Point(boxW * 0.5, boxH * 1.08), new Point(boxW * 0.16, boxH * 0.97), new Point(boxW * 0.84, boxH * 0.97) }, Effect = new BlurEffect { Radius = 10 } };
    pool = new Ellipse { Width = boxW * 0.8, Height = boxH * 0.06, Fill = Kit2.Glow(Color.FromRgb(110, 180, 255), 150), Margin = new Thickness(boxW * 0.1, boxH * 0.94, 0, 0) };
    emitter = new Ellipse { Width = boxW * 0.16, Height = boxH * 0.03, Fill = Kit2.Glow(Color.FromRgb(160, 215, 255), 255), Margin = new Thickness(boxW * 0.42, boxH * 1.065, 0, 0) };
    box.Children.Add(beam); box.Children.Add(pool); box.Children.Add(emitter);
    box.Children.Add(glow); box.Children.Add(view); box.Children.Add(bar);
    var speck = new SolidColorBrush(Color.FromRgb(170, 220, 255)); speck.Freeze();
    for (int k = 0; k < specks.Length; k++) {
      specks[k] = new Rectangle { Width = 2, Height = 1.5, Fill = speck };
      box.Children.Add(specks[k]);
    }
    // A figura se forma de baixo para cima no começo e se desfaz de cima para baixo no fim.
    reveal = new LinearGradientBrush { StartPoint = new Point(0, 1), EndPoint = new Point(0, 0) };
    reveal.GradientStops.Add(new GradientStop(Color.FromArgb(255, 0, 0, 0), 0));
    reveal.GradientStops.Add(new GradientStop(Color.FromArgb(255, 0, 0, 0), 0.5));
    reveal.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 0.55));
    box.OpacityMask = reveal;
    root.Children.Add(box);
    root.Width = width; root.Height = height;
    Element = root;
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    double grow = Math.Min(1, p / 0.16), fall = Math.Max(0, (p - 0.86) / 0.14);
    double edge = grow * 1.1 - fall * 1.1;
    reveal.GradientStops[1].Offset = Math.Max(0, Math.Min(1, edge - 0.04));
    reveal.GradientStops[2].Offset = Math.Max(0, Math.Min(1, edge + 0.02));
    // A frente da figura é o -Z dela: vira 180 graus para olhar para quem está vendo.
    figure.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 180 + turn * 22 * Math.Sin(p * 3.2)));
    forearm.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0.3), -50 * Math.Max(0, Math.Sin((p - 0.3) * 9)) * (p > 0.3 && p < 0.65 ? 1 : 0)), new Point3D(0.31, 1.06, -0.1));
    // As linhas descem, a luz treme, e de vez em quando a imagem falha: escorrega de lado e pisca.
    double scroll = p * 300;
    lines.StartPoint = new Point(0, scroll); lines.EndPoint = new Point(0, scroll + 4);
    if (p > glitchUntil && jitter.NextDouble() < 0.05) { glitchUntil = p + 0.006 + jitter.NextDouble() * 0.012; glitchShift = (jitter.NextDouble() - 0.5) * boxW * 0.08; }
    bool glitching = p < glitchUntil;
    var shift = new TranslateTransform(glitching ? glitchShift : 0, 0);
    view.RenderTransform = shift; glow.RenderTransform = shift;
    double flick = 0.8 + jitter.NextDouble() * 0.2 - (glitching ? 0.35 : 0);
    view.Opacity = flick; glow.Opacity = 0.55 + 0.35 * flick;
    beam.Opacity = 0.55 + jitter.NextDouble() * 0.3;
    emitter.Opacity = 0.8 + jitter.NextDouble() * 0.2;
    double barY = (p * 2.6 % 1) * boxH * 1.4 - boxH * 0.2;
    bar.Height = boxH * 0.07;
    Canvas.SetTop(bar, barY);
    bar.OpacityMask = new VisualBrush(view) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, barY, boxW, boxH * 0.07) };
    bar.Opacity = 0.5;
    for (int k = 0; k < specks.Length; k++) {
      Canvas.SetLeft(specks[k], boxW * (0.15 + jitter.NextDouble() * 0.7));
      Canvas.SetTop(specks[k], boxH * (0.05 + jitter.NextDouble() * 0.95));
      specks[k].Opacity = jitter.NextDouble() < 0.3 ? jitter.NextDouble() * 0.7 : 0;
    }
  }
}

// --- a explosão com o anel que se abre ---
class BoomScene : SwScene {
  readonly Canvas canvas = new Canvas { IsHitTestVisible = false };
  readonly Ellipse core = new Ellipse(), ring = new Ellipse(), ring2 = new Ellipse();
  readonly Ellipse[] debris = new Ellipse[160];
  readonly double[] da = new double[160], dv = new double[160];
  readonly double cx, cy, tilt, reach;

  public BoomScene(double width, double height, int seed) {
    Seconds = 4.5;
    Strength = 1.5;
    var rng = new Random(seed);
    canvas.Width = width; canvas.Height = height;
    cx = width * (0.2 + rng.NextDouble() * 0.6); cy = height * (0.2 + rng.NextDouble() * 0.5);
    tilt = (rng.NextDouble() - 0.5) * 50;
    reach = Math.Max(width, height) * 0.9;
    core.Fill = Kit2.Glow(Color.FromRgb(255, 200, 140), 255);
    var ringBrush = new RadialGradientBrush();
    ringBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.6));
    ringBrush.GradientStops.Add(new GradientStop(Color.FromArgb(220, 255, 255, 255), 0.88));
    ringBrush.GradientStops.Add(new GradientStop(Color.FromArgb(160, 170, 210, 255), 0.94));
    ringBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, 120, 160, 255), 1));
    ringBrush.Freeze();
    ring.Fill = ringBrush; ring2.Fill = ringBrush;
    canvas.Children.Add(ring); canvas.Children.Add(ring2); canvas.Children.Add(core);
    var hot = new SolidColorBrush(Color.FromRgb(255, 226, 180)); hot.Freeze();
    for (int k = 0; k < debris.Length; k++) {
      double s = 1.5 + rng.NextDouble() * 3.5;
      debris[k] = new Ellipse { Width = s, Height = s, Fill = hot };
      da[k] = rng.NextDouble() * 2 * Math.PI; dv[k] = 0.2 + Math.Pow(rng.NextDouble(), 0.6);
      canvas.Children.Add(debris[k]);
    }
    Element = canvas;
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    double t = Math.Max(0, p - 0.08);
    double flash = Math.Exp(-Math.Pow((p - 0.1) / 0.05, 2)) + Math.Max(0, 0.4 - t) * 0.6;
    double cs = 30 + 520 * Math.Sqrt(t) * (p > 0.05 ? 1 : 0);
    core.Width = cs; core.Height = cs; core.Opacity = Math.Min(1, flash);
    Canvas.SetLeft(core, cx - cs / 2); Canvas.SetTop(core, cy - cs / 2);
    Ring(ring, Math.Pow(t, 0.6) * reach * 1.8, 1, Math.Max(0, 1 - t * 1.1));
    Ring(ring2, Math.Pow(Math.Max(0, t - 0.06), 0.6) * reach * 1.3, 0.6, Math.Max(0, 0.8 - t * 1.2));
    for (int k = 0; k < debris.Length; k++) {
      double r = Math.Pow(t, 0.7) * reach * 0.8 * dv[k];
      double x = cx + Math.Cos(da[k]) * r, y = cy + Math.Sin(da[k]) * r * 0.75;
      Canvas.SetLeft(debris[k], x); Canvas.SetTop(debris[k], y);
      debris[k].Opacity = p < 0.08 ? 0 : Math.Max(0, 1 - t * 1.25);
    }
  }

  void Ring(Ellipse e, double w, double flat, double opacity) {
    double h = w * 0.22 * flat;
    e.Width = w; e.Height = Math.Max(1, h); e.Opacity = opacity;
    Canvas.SetLeft(e, cx - w / 2); Canvas.SetTop(e, cy - h / 2);
    e.RenderTransformOrigin = new Point(0.5, 0.5);
    e.RenderTransform = new RotateTransform(tilt);
  }
}

// --- o sandcrawler dos jawas atravessando o deserto ---
class CrawlerScene : SwScene {
  readonly Model3DGroup crawler = new Model3DGroup();
  readonly List<Model3DGroup> jawas = new List<Model3DGroup>();
  readonly double dir, z;

  public CrawlerScene(double width, double height, int seed) {
    Seconds = 7.5;
    Strength = 1.2;
    var rng = new Random(seed);
    dir = rng.NextDouble() < 0.5 ? 1 : -1;
    z = -32 - rng.NextDouble() * 18;
    var world = Kit2.Lights(new Model3DGroup(), dir);
    // O casco enferrujado em degraus (frente inclinada), as esteiras embaixo, a rampa e os jawas andando junto.
    var rust = Kit.Textured(Kit2.Tiled(Kit.Paint(512, 512, (px, py) => Kit.Plates(px, py, 512, 71) * (0.85 + 0.25 * Kit.Hash(px / 3, py / 40, 2)), Color.FromRgb(170, 120, 80), true), 1.5), 30, 10);
    var hull = new MeshGeometry3D(); var tread = new MeshGeometry3D();
    double[] zy = { -7, 1.4, 7, 1.4, 7, 7.2, 3.5, 8.0, -2.5, 7.0, -7, 3.6 };
    Kit2.Prism(hull, zy, 3.6, 2.8, 8.0, 0.2);
    Kit.Box(hull, -1.8, 1.8, 7.0, 8.6, -1.0, 4.5, 0.2);
    for (int k = 0; k < 4; k++) {
      double tz = -5.2 + k * 3.4;
      foreach (double s in new[] { -1.0, 1.0 }) Kit.Box(tread, s * 2.2 - 1.3, s * 2.2 + 1.3, 0, 1.5, tz - 1.4, tz + 1.4, 0.3);
    }
    crawler.Children.Add(Kit.Model(hull, rust));
    crawler.Children.Add(Kit.Model(tread, Kit.Mat(Color.FromRgb(60, 54, 48), 40, 10)));
    world.Children.Add(Kit.Shadow(0, 0, 9, 5, 0.02, 120));
    ((GeometryModel3D)world.Children[world.Children.Count - 1]).Transform = Kit.Away;
    world.Children.Add(crawler);
    var robe = Kit.Mat(Color.FromRgb(110, 72, 44), 10, 5);
    var eyes = Kit.Glow(Color.FromRgb(255, 220, 90));
    for (int k = 0; k < 4; k++) {
      var j = new Model3DGroup();
      var m = new MeshGeometry3D(); var e = new MeshGeometry3D();
      Kit.Cyl(m, new Point3D(0, 0, 0), new Point3D(0, 0.75, 0), 0.32, 0.18, 10);
      Kit.Cyl(m, new Point3D(0, 0.72, 0), new Point3D(0, 1.1, -0.05), 0.2, 0.02, 10);
      Kit.Sphere(e, new Point3D(-0.07, 0.82, -0.18), 0.04, 0.04, 0.03, 5);
      Kit.Sphere(e, new Point3D(0.07, 0.82, -0.18), 0.04, 0.04, 0.03, 5);
      j.Children.Add(Kit.Model(m, robe)); j.Children.Add(Kit.Model(e, eyes));
      jawas.Add(j); world.Children.Add(j);
    }
    double eye = 1.5 + rng.NextDouble() * 6;
    var camera = Kit.Camera(new Point3D(0, eye, 0), new Vector3D(0, (3 - eye) / -z, -1), 60);
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    double half = -z * Math.Tan(30 * Math.PI / 180) + 8;
    double x = -dir * half + dir * 2 * half * p * 0.75 + dir * half * 0.25;
    var frame = new Transform3DGroup();
    frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), 0.6 * Math.Sin(p * 40))));
    frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -dir * 90)));
    frame.Children.Add(new TranslateTransform3D(x, 0.05 * Math.Abs(Math.Sin(p * 60)), z));
    crawler.Transform = frame;
    for (int k = 0; k < jawas.Count; k++) {
      double jx = x + dir * (8.5 + k * 1.3) - dir * 22 * Math.Max(0, p - 0.6) * 0;
      var jf = new Transform3DGroup();
      jf.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), 6 * Math.Sin(p * 70 + k))));
      jf.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -dir * 90)));
      jf.Children.Add(new TranslateTransform3D(jx, 0.06 * Math.Abs(Math.Sin(p * 70 + k)), z + 4.5 + (k % 2) * 0.8));
      jawas[k].Transform = jf;
    }
  }
}

// --- rajadas de tiros de blaster atravessando a tela ---
class BlasterScene : SwScene {
  readonly Canvas canvas = new Canvas { IsHitTestVisible = false };
  readonly List<Line[]> bolts = new List<Line[]>();
  readonly List<double[]> shots = new List<double[]>();
  readonly double w, h;

  public BlasterScene(double width, double height, int seed) {
    Seconds = 4.2;
    Strength = 1.7;
    var rng = new Random(seed);
    w = width; h = height;
    canvas.Width = width; canvas.Height = height;
    // Dois lados trocando tiros: vermelhos de um lado, verdes ou azuis do outro, em rajadas.
    double angle = (rng.NextDouble() - 0.5) * 0.8;
    bool flip = rng.NextDouble() < 0.5;
    var other = rng.NextDouble() < 0.6 ? Color.FromRgb(90, 255, 110) : Color.FromRgb(80, 160, 255);
    double scale = height / 1080.0;
    for (int k = 0; k < 34; k++) {
      bool red = k % 3 != 2;
      double a = angle + (red ^ flip ? 0 : Math.PI) + (rng.NextDouble() - 0.5) * 0.25;
      double lane = (rng.NextDouble() - 0.5) * height * 0.8;
      double t0 = (k / 34.0) * 0.8 + rng.NextDouble() * 0.05;
      shots.Add(new[] { a, lane, t0, 0.13 + rng.NextDouble() * 0.06 });
      bolts.Add(Kit2.Beam(canvas, red ? Color.FromRgb(255, 50, 40) : other, 12 * scale, 3 * scale));
    }
    Element = canvas;
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    double reach = Math.Sqrt(w * w + h * h) * 0.65, len = h * 0.09;
    for (int k = 0; k < shots.Count; k++) {
      var s = shots[k];
      double age = (p - s[2]) / s[3];
      if (age < 0 || age > 1) { Kit2.Place(bolts[k], 0, 0, 0, 0, 0); continue; }
      double ca = Math.Cos(s[0]), sa = Math.Sin(s[0]);
      double nx = -sa, ny = ca;
      double d = -reach + 2 * reach * age;
      double x = w / 2 + ca * d + nx * s[1], y = h / 2 + sa * d + ny * s[1];
      Kit2.Place(bolts[k], x - ca * len, y - sa * len, x, y, 1);
    }
  }
}
