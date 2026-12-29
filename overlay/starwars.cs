// As outras cenas de Star Wars que passam pela tela toda com o R2-D2, como o Destróier Estelar (starship.cs), bem
// transparentes (a transparência é da janela que as mostra): a tropa de stormtroopers marchando no passo, o X-wing
// perseguido por dois caças TIE trocando tiros, a Estrela da Morte surgindo no canto e girando devagar, dois AT-AT
// caminhando lá longe e o salto para o hiperespaço. As de volume são desenhadas pela placa de vídeo (Viewport3D).
// Cada cena diz quanto tempo dura (Seconds) e se precisa de um pouco mais de força para aparecer (Strength).
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

public abstract class SwScene {
  public FrameworkElement Element;
  public double Seconds = 4;
  public double Strength = 1;
  public abstract void SetProgress(double p);
}

public static class StarWarsScenes {
  public static readonly string[] Kinds = {
    "troopers", "dogfight", "deathstar", "atat", "hyperspace", "falcon", "tiesquad", "xsquad", "duel", "vader", "bb8", "probe",
    "asteroids", "trench", "crawl", "suns", "speeders", "awing", "shuttle", "hologram", "boom", "sandcrawler", "blasters" };

  public static SwScene Create(string kind, double width, double height, int seed) {
    switch (kind) {
      case "troopers": return new TrooperScene(width, height, seed);
      case "dogfight": return new DogfightScene(width, height, seed);
      case "deathstar": return new DeathStarScene(width, height, seed);
      case "atat": return new WalkerScene(width, height, seed);
      case "hyperspace": return new HyperspaceScene(width, height, seed);
      default: return MoreScenes.Create(kind, width, height, seed);
    }
  }
}

// --- ferramentas comuns: malhas, materiais e a janela 3D ---
static class Kit {
  public static Material Mat(Color c, byte shine, double power) {
    var g = new MaterialGroup();
    g.Children.Add(new DiffuseMaterial(new SolidColorBrush(c)));
    if (shine > 0) g.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(shine, shine, shine)), power));
    g.Freeze();
    return g;
  }

  public static Material Textured(Brush b, byte shine, double power) {
    var g = new MaterialGroup();
    g.Children.Add(new DiffuseMaterial(b));
    if (shine > 0) g.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(shine, shine, shine)), power));
    g.Freeze();
    return g;
  }

  public static Material Glow(Color c) {
    var g = new MaterialGroup();
    g.Children.Add(new DiffuseMaterial(new SolidColorBrush(Colors.Black)));
    g.Children.Add(new EmissiveMaterial(new SolidColorBrush(c)));
    g.Freeze();
    return g;
  }

  // Um triângulo com as normais de cada canto, virado para outward.
  public static void Tri(MeshGeometry3D m, Point3D a, Point3D b, Point3D c, Vector3D na, Vector3D nb, Vector3D nc, Vector3D outward, Point ta, Point tb, Point tc) {
    var n = Vector3D.CrossProduct(b - a, c - a);
    int s = m.Positions.Count;
    m.Positions.Add(a); m.Positions.Add(b); m.Positions.Add(c);
    m.Normals.Add(na); m.Normals.Add(nb); m.Normals.Add(nc);
    m.TextureCoordinates.Add(ta); m.TextureCoordinates.Add(tb); m.TextureCoordinates.Add(tc);
    if (Vector3D.DotProduct(n, outward) < 0) { m.TriangleIndices.Add(s); m.TriangleIndices.Add(s + 2); m.TriangleIndices.Add(s + 1); }
    else { m.TriangleIndices.Add(s); m.TriangleIndices.Add(s + 1); m.TriangleIndices.Add(s + 2); }
  }

  // Uma face plana convexa, virada para longe de inside; textura pela posição.
  public static void Face(MeshGeometry3D m, Point3D inside, double tex, params Point3D[] p) {
    var mid = new Point3D();
    foreach (var q in p) { mid.X += q.X / p.Length; mid.Y += q.Y / p.Length; mid.Z += q.Z / p.Length; }
    var n = Vector3D.CrossProduct(p[1] - p[0], p[2] - p[0]);
    if (Vector3D.DotProduct(n, mid - inside) < 0) n = -n;
    n.Normalize();
    for (int k = 1; k < p.Length - 1; k++) {
      Tri(m, p[0], p[k], p[k + 1], n, n, n, n, Uv(p[0], n, tex), Uv(p[k], n, tex), Uv(p[k + 1], n, tex));
    }
  }

  static Point Uv(Point3D q, Vector3D n, double tex) {
    if (Math.Abs(n.Y) > 0.6) return new Point(q.X * tex, q.Z * tex);
    if (Math.Abs(n.X) > 0.6) return new Point(q.Z * tex, q.Y * tex);
    return new Point(q.X * tex, q.Y * tex);
  }

  public static void Box(MeshGeometry3D m, double x0, double x1, double y0, double y1, double z0, double z1) { Box(m, x0, x1, y0, y1, z0, z1, 0.5); }

  public static void Box(MeshGeometry3D m, double x0, double x1, double y0, double y1, double z0, double z1, double tex) {
    var c = new Point3D((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
    Point3D a = new Point3D(x0, y0, z0), b = new Point3D(x1, y0, z0), d = new Point3D(x1, y0, z1), e = new Point3D(x0, y0, z1);
    Point3D f = new Point3D(x0, y1, z0), g = new Point3D(x1, y1, z0), h = new Point3D(x1, y1, z1), i = new Point3D(x0, y1, z1);
    Face(m, c, tex, a, b, d, e); Face(m, c, tex, f, g, h, i); Face(m, c, tex, a, b, g, f);
    Face(m, c, tex, e, d, h, i); Face(m, c, tex, a, e, i, f); Face(m, c, tex, b, d, h, g);
  }

  public static void Cyl(MeshGeometry3D m, Point3D a, Point3D b, double r, int n) { Cyl(m, a, b, r, r, n); }

  // Um cilindro (ou cone, se ra e rb diferem) de a até b, com as tampas.
  public static void Cyl(MeshGeometry3D m, Point3D a, Point3D b, double ra, double rb, int n) {
    var w = b - a; w.Normalize();
    var helper = Math.Abs(w.Y) < 0.9 ? new Vector3D(0, 1, 0) : new Vector3D(1, 0, 0);
    var e1 = Vector3D.CrossProduct(w, helper); e1.Normalize();
    var e2 = Vector3D.CrossProduct(w, e1); e2.Normalize();
    for (int t = 0; t < n; t++) {
      double t0 = 2 * Math.PI * t / n, t1 = 2 * Math.PI * (t + 1) / n;
      var d0 = e1 * Math.Cos(t0) + e2 * Math.Sin(t0); var d1 = e1 * Math.Cos(t1) + e2 * Math.Sin(t1);
      Point3D p0 = a + d0 * ra, p1 = a + d1 * ra, q0 = b + d0 * rb, q1 = b + d1 * rb;
      var mid = d0 + d1;
      Tri(m, p0, p1, q1, d0, d1, d1, mid, new Point(0, 0), new Point(1, 0), new Point(1, 1));
      Tri(m, p0, q1, q0, d0, d1, d0, mid, new Point(0, 0), new Point(1, 1), new Point(0, 1));
      Tri(m, a, p1, p0, -w, -w, -w, -w, new Point(0.5, 0.5), new Point(1, 0), new Point(0, 0));
      Tri(m, b, q0, q1, w, w, w, w, new Point(0.5, 0.5), new Point(0, 1), new Point(1, 1));
    }
  }

  // Um elipsoide; a textura dá a volta (u) e vai de cima a baixo (v).
  public static void Sphere(MeshGeometry3D m, Point3D c, double rx, double ry, double rz, int n) {
    for (int i = 0; i < n; i++) {
      for (int j = 0; j < n * 2; j++) {
        double th0 = Math.PI * i / n, th1 = Math.PI * (i + 1) / n, ph0 = Math.PI * j / n, ph1 = Math.PI * (j + 1) / n;
        var d00 = Dir(th0, ph0); var d01 = Dir(th0, ph1); var d10 = Dir(th1, ph0); var d11 = Dir(th1, ph1);
        Point3D p00 = At(c, d00, rx, ry, rz), p01 = At(c, d01, rx, ry, rz), p10 = At(c, d10, rx, ry, rz), p11 = At(c, d11, rx, ry, rz);
        Point t00 = new Point(j / (2.0 * n), (double)i / n), t01 = new Point((j + 1) / (2.0 * n), (double)i / n);
        Point t10 = new Point(j / (2.0 * n), (i + 1.0) / n), t11 = new Point((j + 1) / (2.0 * n), (i + 1.0) / n);
        var o = d00 + d11;
        if (i > 0) Tri(m, p00, p01, p11, N(d00, rx, ry, rz), N(d01, rx, ry, rz), N(d11, rx, ry, rz), o, t00, t01, t11);
        if (i < n - 1) Tri(m, p00, p11, p10, N(d00, rx, ry, rz), N(d11, rx, ry, rz), N(d10, rx, ry, rz), o, t00, t11, t10);
      }
    }
  }

  static Vector3D Dir(double th, double ph) { return new Vector3D(Math.Sin(th) * Math.Sin(ph), Math.Cos(th), Math.Sin(th) * Math.Cos(ph)); }
  static Point3D At(Point3D c, Vector3D d, double rx, double ry, double rz) { return new Point3D(c.X + d.X * rx, c.Y + d.Y * ry, c.Z + d.Z * rz); }
  static Vector3D N(Vector3D d, double rx, double ry, double rz) { var n = new Vector3D(d.X / rx, d.Y / ry, d.Z / rz); n.Normalize(); return n; }

  public static GeometryModel3D Model(MeshGeometry3D m, Material mat) {
    m.Freeze();
    return new GeometryModel3D(m, mat);
  }

  public static Viewport3D View(double w, double h, PerspectiveCamera camera, Model3DGroup world) {
    var v = new Viewport3D { Width = w, Height = h, IsHitTestVisible = false, ClipToBounds = true, Camera = camera };
    v.Children.Add(new ModelVisual3D { Content = world });
    return v;
  }

  public static PerspectiveCamera Camera(Point3D at, Vector3D look, double fov) {
    return new PerspectiveCamera { Position = at, LookDirection = look, UpDirection = new Vector3D(0, 1, 0), FieldOfView = fov, NearPlaneDistance = 0.05, FarPlaneDistance = 1000 };
  }

  public static double Hash(int x, int y, int seed) {
    unchecked {
      int h = x * 374761393 + y * 668265263 + seed * 982451653;
      h = (h ^ (h >> 13)) * 1274126177;
      h ^= h >> 16;
      return (h & 0x7fffffff) / (double)int.MaxValue;
    }
  }

  public static byte Clamp(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }

  public static ImageBrush Paint(int w, int h, Func<int, int, double> tone, Color tint, bool tile) {
    var px = new byte[w * h * 4];
    for (int y = 0; y < h; y++) {
      for (int x = 0; x < w; x++) {
        double v = tone(x, y);
        int i = (y * w + x) * 4;
        px[i] = Clamp(v * tint.B); px[i + 1] = Clamp(v * tint.G); px[i + 2] = Clamp(v * tint.R); px[i + 3] = 255;
      }
    }
    var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
    bmp.Freeze();
    var b = new ImageBrush(bmp) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1), TileMode = tile ? TileMode.Tile : TileMode.None };
    b.Freeze();
    return b;
  }

  // Chapas de metal: retângulos de tons diferentes em três escalas e os filetes entre eles.
  public static double Plates(int x, int y, int size, int seed) {
    double tone = 0;
    bool line = false;
    int[] cells = { 6, 18, 48 };
    for (int k = 0; k < 3; k++) {
      double cw = (double)size / cells[k];
      int cx = (int)(x / cw);
      double ch = cw * (0.5 + Hash(cx, 0, seed + k) * 1.2);
      int cy = (int)(y / ch);
      tone += (Hash(cx, cy, seed + 10 + k) - 0.5) * (k == 0 ? 0.12 : 0.07);
      if (k > 0 && (x - cx * cw < 1 || y - cy * ch < 1)) line = true;
    }
    double v = 0.7 + tone;
    return line ? v * 0.75 : v;
  }

  // Uma sombra macia no chão (um quadrado com degradê redondo).
  public static GeometryModel3D Shadow(double cx, double cz, double rx, double rz, double y, byte alpha) {
    var m = new MeshGeometry3D();
    var up = new Vector3D(0, 1, 0);
    Point3D a = new Point3D(cx - rx, y, cz - rz), b = new Point3D(cx + rx, y, cz - rz), c = new Point3D(cx + rx, y, cz + rz), d = new Point3D(cx - rx, y, cz + rz);
    Tri(m, a, c, b, up, up, up, up, new Point(0, 0), new Point(1, 1), new Point(1, 0));
    Tri(m, a, d, c, up, up, up, up, new Point(0, 0), new Point(0, 1), new Point(1, 1));
    var ink = new RadialGradientBrush();
    ink.GradientStops.Add(new GradientStop(Color.FromArgb(alpha, 0, 0, 0), 0));
    ink.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
    ink.Freeze();
    m.Freeze();
    return new GeometryModel3D(m, new DiffuseMaterial(ink));
  }

  // Um ponto fora da tela na direção angle e a distance da câmera (que olha pitch radianos para cima).
  public static Point3D Edge(double angle, double distance, double pitch, double halfH, double halfV, double margin) {
    double reach = 1.15 + margin / distance;
    double x = Math.Cos(angle) * distance * Math.Tan(halfH) * reach;
    double y = Math.Sin(angle) * distance * Math.Tan(halfV) * reach;
    return new Point3D(x, distance * Math.Sin(pitch) + y * Math.Cos(pitch), -distance * Math.Cos(pitch) + y * Math.Sin(pitch));
  }

  // Um objeto voando: o nariz (o -Z dele) para onde vai, inclinado bank graus na curva.
  public static Matrix3D Aim(Vector3D f, double bankDeg, Point3D at) {
    f.Normalize();
    var r = Vector3D.CrossProduct(f, new Vector3D(0, 1, 0));
    if (r.LengthSquared < 1e-6) r = new Vector3D(1, 0, 0);
    r.Normalize();
    var u = Vector3D.CrossProduct(r, f);
    double b = bankDeg * Math.PI / 180;
    var r2 = r * Math.Cos(b) + u * Math.Sin(b);
    var u2 = u * Math.Cos(b) - r * Math.Sin(b);
    return new Matrix3D(r2.X, r2.Y, r2.Z, 0, u2.X, u2.Y, u2.Z, 0, -f.X, -f.Y, -f.Z, 0, at.X, at.Y, at.Z, 1);
  }

  public static readonly Transform3D Away = new TranslateTransform3D(0, -100000, 0);
}

// --- a tropa de stormtroopers marchando ---
class TrooperScene : SwScene {
  class Trooper { public Model3DGroup Root, LegL, LegR, ShinL, ShinR; public double Lag, Z, Bob; public GeometryModel3D Shadow; }
  readonly List<Trooper> squad = new List<Trooper>();
  readonly double dir, start, end;
  const double STEP = 1.5, SPACING = 1.35;

  public TrooperScene(double width, double height, int seed) {
    Seconds = 7.5;
    Strength = 1.1;
    var rng = new Random(seed);
    dir = rng.NextDouble() < 0.5 ? 1 : -1;
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(80, 82, 88)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(240, 236, 228), new Vector3D(-0.45 * dir, -0.75, -0.5)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(90, 100, 120), new Vector3D(0.6 * dir, -0.2, 0.6)));
    var armor = Kit.Mat(Color.FromRgb(236, 236, 232), 210, 45);
    var under = Kit.Mat(Color.FromRgb(22, 22, 24), 60, 20);
    var gray = Kit.Mat(Color.FromRgb(120, 122, 126), 120, 30);
    int perFile = 4 + rng.Next(3);
    for (int file = 0; file < 2; file++) {
      for (int i = 0; i < perFile; i++) {
        var t = Build(armor, under, gray);
        t.Z = -5.6 - file * 1.1;
        t.Lag = i * SPACING + file * 0.25;
        t.Bob = rng.NextDouble() * 0.01;
        t.Shadow = Kit.Shadow(0, 0, 0.45, 0.3, 0.004, 130);
        world.Children.Add(t.Shadow);
        world.Children.Add(t.Root);
        squad.Add(t);
      }
    }
    // A câmera na altura dos olhos, olhando um pouco para baixo; a tropa cruza a tela de um lado ao outro.
    // A altura da câmera muda a cada vez: a tropa passa mais no alto ou mais embaixo da tela.
    double eye = 0.3 + rng.NextDouble() * 2.6;
    var camera = Kit.Camera(new Point3D(0, eye, 0), new Vector3D(0, (1.0 - eye) * 0.14, -1), 64);
    double half = 6.8 * Math.Tan(32 * Math.PI / 180) + 1.2;
    start = -dir * half;
    end = dir * (half + (perFile - 1) * SPACING + 1.5);
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  static Trooper Build(Material armor, Material under, Material gray) {
    var t = new Trooper { Root = new Model3DGroup() };
    var white = new MeshGeometry3D(); var black = new MeshGeometry3D(); var grey = new MeshGeometry3D();
    // Capacete: a cúpula branca, as lentes pretas, o "cenho" do respirador e as tomadas dos lados.
    Kit.Sphere(white, new Point3D(0, 1.63, 0.01), 0.125, 0.14, 0.135, 10);
    Kit.Box(white, -0.075, 0.075, 1.5, 1.56, 0.02, 0.135);
    foreach (double s in new[] { -1.0, 1.0 }) {
      Kit.Sphere(black, new Point3D(s * 0.047, 1.645, 0.112), 0.034, 0.026, 0.02, 6);
      Kit.Cyl(grey, new Point3D(s * 0.118, 1.57, 0.03), new Point3D(s * 0.142, 1.57, 0.03), 0.028, 8);
    }
    Kit.Box(black, -0.04, 0.04, 1.548, 1.566, 0.11, 0.14);
    Kit.Box(grey, -0.03, 0.03, 1.512, 1.53, 0.1, 0.14);
    Kit.Cyl(black, new Point3D(0, 1.46, 0), new Point3D(0, 1.52, 0), 0.05, 8);
    // Peito, abdômen preto, cinto com as cápsulas, mochila e as ombreiras.
    Kit.Box(white, -0.19, 0.19, 1.22, 1.46, -0.11, 0.13);
    Kit.Box(black, -0.16, 0.16, 1.05, 1.22, -0.09, 0.1);
    Kit.Box(white, -0.185, 0.185, 0.95, 1.05, -0.11, 0.12);
    for (int k = 0; k < 4; k++) Kit.Box(grey, -0.14 + k * 0.07, -0.1 + k * 0.07, 0.97, 1.03, 0.115, 0.135);
    Kit.Box(white, -0.13, 0.13, 1.2, 1.42, -0.17, -0.1);
    Kit.Box(black, -0.15, 0.15, 0.86, 0.96, -0.09, 0.1);
    foreach (double s in new[] { -1.0, 1.0 }) Kit.Sphere(white, new Point3D(s * 0.235, 1.41, 0), 0.085, 0.07, 0.09, 8);
    // Os braços segurando o blaster E-11 atravessado na frente do peito.
    Kit.Cyl(white, new Point3D(0.24, 1.38, 0), new Point3D(0.22, 1.16, 0.1), 0.05, 8);
    Kit.Cyl(white, new Point3D(0.22, 1.16, 0.1), new Point3D(0.08, 1.2, 0.27), 0.045, 8);
    Kit.Cyl(white, new Point3D(-0.24, 1.38, 0), new Point3D(-0.25, 1.12, 0.08), 0.05, 8);
    Kit.Cyl(white, new Point3D(-0.25, 1.12, 0.08), new Point3D(-0.1, 1.04, 0.27), 0.045, 8);
    foreach (var hand in new[] { new Point3D(0.08, 1.2, 0.29), new Point3D(-0.1, 1.04, 0.29) }) Kit.Sphere(black, hand, 0.045, 0.045, 0.045, 6);
    Kit.Cyl(black, new Point3D(-0.2, 0.98, 0.33), new Point3D(0.2, 1.3, 0.31), 0.03, 8);
    Kit.Cyl(black, new Point3D(-0.05, 1.12, 0.36), new Point3D(0.1, 1.24, 0.35), 0.018, 6);
    Kit.Box(black, -0.04, 0.0, 1.0, 1.1, 0.3, 0.34);
    t.Root.Children.Add(Kit.Model(white, armor));
    t.Root.Children.Add(Kit.Model(black, under));
    t.Root.Children.Add(Kit.Model(grey, gray));
    // As pernas: a coxa gira no quadril e a canela (com a bota) no joelho.
    foreach (double s in new[] { -1.0, 1.0 }) {
      var leg = new Model3DGroup(); var shin = new Model3DGroup();
      var thigh = new MeshGeometry3D(); var knee = new MeshGeometry3D(); var calf = new MeshGeometry3D();
      Kit.Cyl(thigh, new Point3D(s * 0.1, 0.92, 0), new Point3D(s * 0.1, 0.53, 0.01), 0.078, 0.068, 10);
      Kit.Sphere(knee, new Point3D(s * 0.1, 0.51, 0.01), 0.058, 0.05, 0.058, 6);
      Kit.Cyl(calf, new Point3D(s * 0.1, 0.49, 0.01), new Point3D(s * 0.1, 0.12, 0), 0.068, 0.058, 10);
      Kit.Box(calf, s * 0.1 - 0.058, s * 0.1 + 0.058, 0.0, 0.13, -0.07, 0.13);
      leg.Children.Add(Kit.Model(thigh, armor));
      shin.Children.Add(Kit.Model(knee, under));
      shin.Children.Add(Kit.Model(calf, armor));
      leg.Children.Add(shin);
      t.Root.Children.Add(leg);
      if (s < 0) { t.LegL = leg; t.ShinL = shin; } else { t.LegR = leg; t.ShinR = shin; }
    }
    return t;
  }

  public override void SetProgress(double p) {
    double lead = start + (end - start) * p;
    foreach (var t in squad) {
      double x = lead - dir * t.Lag;
      // No passo: todos marcham juntos, a perna esquerda e a direita alternando.
      double phase = 2 * Math.PI * (x * dir) / STEP;
      double swing = 24 * Math.Sin(phase);
      Pose(t.LegL, t.ShinL, -swing, 38 * Math.Max(0, Math.Cos(phase)), -0.1);
      Pose(t.LegR, t.ShinR, swing, 38 * Math.Max(0, -Math.Cos(phase)), 0.1);
      double bob = 0.03 * Math.Abs(Math.Cos(phase)) + t.Bob;
      var frame = new Transform3DGroup();
      frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), 1.2 * Math.Sin(phase))));
      frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), dir * 90)));
      frame.Children.Add(new TranslateTransform3D(x, bob, t.Z));
      t.Root.Transform = frame;
      t.Shadow.Transform = new TranslateTransform3D(x, 0, t.Z);
    }
  }

  static void Pose(Model3DGroup leg, Model3DGroup shin, double hip, double knee, double side) {
    leg.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), hip), new Point3D(side, 0.92, 0));
    shin.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), knee), new Point3D(side, 0.51, 0.01));
  }
}

// --- o X-wing perseguido por dois caças TIE ---
class DogfightScene : SwScene {
  readonly Model3DGroup xwing, tieA, tieB;
  readonly Point3D from, to;
  readonly double bank;
  readonly Vector3D offA, offB;
  readonly List<GeometryModel3D> bolts = new List<GeometryModel3D>();
  readonly List<double[]> shots = new List<double[]>();
  const double BOLT_LIFE = 0.14, BOLT_SPEED = 260;

  public DogfightScene(double width, double height, int seed) {
    Seconds = 4.2;
    var rng = new Random(seed);
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(70, 72, 80)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(240, 236, 228), new Vector3D(-0.5, -0.6, -0.5)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(110, 120, 150), new Vector3D(0.5, 0.6, 0.4)));
    xwing = BuildXWing();
    tieA = BuildTie(); tieB = BuildTie();
    world.Children.Add(xwing); world.Children.Add(tieA); world.Children.Add(tieB);
    // Os tiros: verdes dos TIE (dois canhões cada), vermelhos do X-wing (das pontas das asas).
    var green = Kit.Glow(Color.FromRgb(110, 255, 130));
    var red = Kit.Glow(Color.FromRgb(255, 70, 50));
    for (int k = 0; k < 40; k++) {
      var m = new MeshGeometry3D();
      Kit.Box(m, -0.05, 0.05, -0.05, 0.05, -0.9, 0.9);
      var bolt = Kit.Model(m, k < 30 ? green : red);
      bolt.Transform = Kit.Away;
      bolts.Add(bolt);
      world.Children.Add(bolt);
    }
    for (int k = 0; k < 30; k++) shots.Add(new[] { 0.12 + k / 2 * 0.055 + rng.NextDouble() * 0.02, k % 2 == 0 ? 0 : 1, (k / 2) % 2 });
    for (int k = 0; k < 10; k++) shots.Add(new[] { 0.2 + k * 0.06 + rng.NextDouble() * 0.02, 2, k % 2 });
    double theta = rng.NextDouble() * 2 * Math.PI, exit = theta + Math.PI + (rng.NextDouble() - 0.5) * 0.9;
    double pitch = 0.15, halfH = 37 * Math.PI / 180, halfV = 22 * Math.PI / 180;
    from = Kit.Edge(theta, 7 + rng.NextDouble() * 10, pitch, halfH, halfV, 4);
    to = Kit.Edge(exit, 7 + rng.NextDouble() * 10, pitch, halfH, halfV, 4);
    bank = (rng.NextDouble() - 0.5) * 70;
    offA = new Vector3D(1.6, 0.7, 0); offB = new Vector3D(-1.5, -0.5, 0);
    var camera = Kit.Camera(new Point3D(0, 0, 0), new Vector3D(0, Math.Sin(pitch), -Math.Cos(pitch)), 74);
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  internal static Model3DGroup BuildTie() {
    var g = new Model3DGroup();
    var body = new MeshGeometry3D(); var wing = new MeshGeometry3D(); var dark = new MeshGeometry3D();
    // A cabine redonda, a janela de oito gomos na frente, os braços e os painéis solares hexagonais.
    Kit.Sphere(body, new Point3D(0, 0, 0), 0.5, 0.5, 0.5, 12);
    Kit.Cyl(dark, new Point3D(0, 0, -0.44), new Point3D(0, 0, -0.52), 0.26, 12);
    foreach (double s in new[] { -1.0, 1.0 }) {
      Kit.Cyl(body, new Point3D(s * 0.4, 0, 0), new Point3D(s * 1.1, 0, 0), 0.13, 0.1, 10);
      Kit.Cyl(body, new Point3D(s * 1.02, 0, 0), new Point3D(s * 1.14, 0, 0), 0.24, 12);
      var hex = new Point3D[6];
      for (int k = 0; k < 6; k++) {
        double a = Math.PI / 2 + k * Math.PI / 3;
        hex[k] = new Point3D(s * 1.16, Math.Sin(a) * 1.3, Math.Cos(a) * 1.12);
      }
      Kit.Face(wing, new Point3D(0, 0, 0), 0.6, hex);
      var outer = new Point3D[6];
      for (int k = 0; k < 6; k++) outer[k] = new Point3D(s * 1.2, hex[k].Y, hex[k].Z);
      Kit.Face(wing, new Point3D(s * 5, 0, 0), 0.6, outer);
      // As nervuras do painel: seis raios do centro até os cantos.
      for (int k = 0; k < 6; k++) Kit.Cyl(body, new Point3D(s * 1.21, 0, 0), new Point3D(s * 1.21, hex[k].Y, hex[k].Z), 0.035, 4);
      for (int k = 0; k < 6; k++) Kit.Cyl(body, new Point3D(s * 1.21, hex[k].Y, hex[k].Z), new Point3D(s * 1.21, hex[(k + 1) % 6].Y, hex[(k + 1) % 6].Z), 0.04, 4);
    }
    g.Children.Add(Kit.Model(body, Kit.Mat(Color.FromRgb(150, 154, 162), 120, 30)));
    var panel = Kit.Mat(Color.FromRgb(58, 61, 70), 90, 25);
    var wm = Kit.Model(wing, panel); wm.BackMaterial = panel;
    g.Children.Add(wm);
    g.Children.Add(Kit.Model(dark, Kit.Mat(Color.FromRgb(20, 22, 26), 200, 60)));
    return g;
  }

  internal static Model3DGroup BuildXWing() {
    var g = new Model3DGroup();
    var hull = new MeshGeometry3D(); var metal = new MeshGeometry3D(); var stripe = new MeshGeometry3D();
    // A fuselagem que afina até o nariz, a cabine, as quatro asas em X com os motores e os canhões nas pontas.
    Kit.Face(hull, new Point3D(0, 0, 0), 0.5, new Point3D(-0.28, -0.22, 0.9), new Point3D(0.28, -0.22, 0.9), new Point3D(0.28, 0.24, 0.9), new Point3D(-0.28, 0.24, 0.9));
    var rear = new[] { new Point3D(-0.28, -0.22, 0.9), new Point3D(0.28, -0.22, 0.9), new Point3D(0.28, 0.24, 0.9), new Point3D(-0.28, 0.24, 0.9) };
    var nose = new[] { new Point3D(-0.08, -0.08, -2.6), new Point3D(0.08, -0.08, -2.6), new Point3D(0.08, 0.04, -2.6), new Point3D(-0.08, 0.04, -2.6) };
    for (int k = 0; k < 4; k++) Kit.Face(hull, new Point3D(0, 0, -0.5), 0.5, rear[k], rear[(k + 1) % 4], nose[(k + 1) % 4], nose[k]);
    Kit.Face(hull, new Point3D(0, 0, 0), 0.5, nose);
    Kit.Box(metal, -0.14, 0.14, 0.2, 0.38, -0.6, 0.35);
    foreach (double sx in new[] { -1.0, 1.0 }) {
      foreach (double sy in new[] { -1.0, 1.0 }) {
        double a = sy * 13 * Math.PI / 180;
        var outw = new Vector3D(sx * Math.Cos(a), Math.Sin(a), 0);
        var root = new Point3D(sx * 0.25, sy * 0.05, 0);
        var tip = root + outw * 2.3;
        Kit.Face(hull, root + new Vector3D(0, -sy * 1, 0), 0.5, root + new Vector3D(0, 0, -0.1), root + new Vector3D(0, 0, 0.85), tip + new Vector3D(0, 0, 0.6), tip + new Vector3D(0, 0, 0.05));
        Kit.Face(hull, root + new Vector3D(0, sy * 1, 0), 0.5, root + new Vector3D(0, sy * 0.03, -0.1), root + new Vector3D(0, sy * 0.03, 0.85), tip + new Vector3D(0, sy * 0.03, 0.6), tip + new Vector3D(0, sy * 0.03, 0.05));
        var engine = root + outw * 0.45 + new Vector3D(0, sy * 0.12, 0);
        Kit.Cyl(metal, engine + new Vector3D(0, 0, -0.5), engine + new Vector3D(0, 0, 0.95), 0.16, 12);
        Kit.Cyl(stripe, engine + new Vector3D(0, 0, 0.95), engine + new Vector3D(0, 0, 1.0), 0.13, 12);
        Kit.Cyl(metal, tip + new Vector3D(0, 0, 0.4), tip + new Vector3D(0, 0, -1.6), 0.05, 0.03, 8);
        Kit.Box(stripe, sx * 1.0 - 0.12, sx * 1.0 + 0.12, -0.01, 0.01, 0.2, 0.7);
      }
    }
    g.Children.Add(Kit.Model(hull, Kit.Mat(Color.FromRgb(218, 216, 208), 110, 25)));
    g.Children.Add(Kit.Model(metal, Kit.Mat(Color.FromRgb(120, 122, 128), 140, 35)));
    g.Children.Add(Kit.Model(stripe, Kit.Glow(Color.FromRgb(255, 120, 90))));
    return g;
  }

  Point3D Along(double p) { return from + (to - from) * p; }

  public override void SetProgress(double p) {
    var f = to - from; f.Normalize();
    // O X-wing na frente; os TIE atrás, cada um um pouco desencontrado, balançando como quem mira.
    double lead = p * 1.12;
    var xAt = Along(lead);
    xwing.Transform = new MatrixTransform3D(Kit.Aim(f, bank + 12 * Math.Sin(p * 9), xAt));
    var aAt = Along(lead - 0.14) + offA * (1 + 0.3 * Math.Sin(p * 11));
    var bAt = Along(lead - 0.22) + offB * (1 + 0.3 * Math.Cos(p * 13));
    tieA.Transform = new MatrixTransform3D(Kit.Aim(f, bank * 0.6, aAt));
    tieB.Transform = new MatrixTransform3D(Kit.Aim(f, bank * 0.6, bAt));
    for (int k = 0; k < shots.Count; k++) {
      double t0 = shots[k][0], age = p - t0;
      if (age < 0 || age > BOLT_LIFE) { bolts[k].Transform = Kit.Away; continue; }
      int who = (int)shots[k][1];
      double side = shots[k][2] == 0 ? -1 : 1;
      Point3D gun;
      if (who == 2) gun = Along(t0 * 1.12) + new Vector3D(side * 2.2, 0.3, -1.6);
      else gun = (who == 0 ? Along(t0 * 1.12 - 0.14) + offA : Along(t0 * 1.12 - 0.22) + offB) + new Vector3D(side * 0.22, -0.3, -0.6);
      var at = gun + f * (age * BOLT_SPEED);
      bolts[k].Transform = new MatrixTransform3D(Kit.Aim(f, 0, at));
    }
  }
}

// --- a Estrela da Morte surgindo no canto ---
class DeathStarScene : SwScene {
  readonly Model3DGroup star = new Model3DGroup();
  readonly double side, high, spin0;

  public DeathStarScene(double width, double height, int seed) {
    Seconds = 6;
    var rng = new Random(seed);
    side = rng.NextDouble() < 0.5 ? 1 : -1;
    high = 4 + rng.NextDouble() * 6;
    spin0 = rng.NextDouble() * 40 - 20;
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(36, 36, 40)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(250, 246, 238), new Vector3D(side * 0.8, -0.25, -0.55)));
    // A textura: a cidade de chapas em várias escalas, a vala do equador e o prato do superlaser no hemisfério de cima.
    const int W = 2048, H = 1024;
    var tex = Kit.Paint(W, H, (x, y) => {
      double lon = (double)x / W * 360 - 180, lat = 90 - (double)y / H * 180;
      double v = 0.55 + (Kit.Plates(x, y, 512, 7) - 0.7) * 2.2;
      if (Math.Abs(lat) < 0.5) v = 0.18;
      else if (Math.Abs(lat) < 0.9) v = 1.05;
      if (Kit.Hash(x / 2, y / 2, 3) > 0.9975) v = 1.25;
      // O prato: côncavo, com a luz do outro lado, os anéis e o foco no meio.
      double dLon = (lon - 0) * Math.Cos(32 * Math.PI / 180), dLat = lat - 32;
      double r = Math.Sqrt(dLon * dLon + dLat * dLat) / 13.0;
      if (r < 1) {
        v = 0.5 - 0.3 * (dLon / 13.0) * -1 + 0.08 * Math.Cos(r * 40);
        if (r > 0.96) v = 0.3;
        if (r < 0.08) v = 0.95;
      }
      return v;
    }, Color.FromRgb(200, 202, 208), false);
    var mesh = new MeshGeometry3D();
    Kit.Sphere(mesh, new Point3D(0, 0, 0), 9, 9, 9, 48);
    star.Children.Add(Kit.Model(mesh, Kit.Textured(tex, 40, 12)));
    world.Children.Add(star);
    var camera = Kit.Camera(new Point3D(0, 0, 0), new Vector3D(0, 0.1, -1), 70);
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    // Entra devagar pelo canto e gira um pouco, como lá no alto do céu.
    double drift = 1 - Math.Pow(1 - p, 2);
    var frame = new Transform3DGroup();
    frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 180 - side * 28 + spin0 * 0.4 + 10 * p * side)));
    frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), 14)));
    frame.Children.Add(new TranslateTransform3D(side * (38 - 17 * drift), high + 1.5 * drift, -40));
    star.Transform = frame;
  }
}

// --- dois AT-AT caminhando lá longe ---
class WalkerScene : SwScene {
  class Walker { public Model3DGroup Root; public Model3DGroup[] Legs = new Model3DGroup[4]; public Model3DGroup[] Shins = new Model3DGroup[4]; public Model3DGroup Head; public double X0, Z, Phase; }
  readonly List<Walker> walkers = new List<Walker>();
  readonly double dir;
  static readonly Point3D[] Hips = { new Point3D(-0.95, 4.2, 1.55), new Point3D(0.95, 4.2, 1.55), new Point3D(-0.95, 4.2, -1.55), new Point3D(0.95, 4.2, -1.55) };
  static readonly double[] Offsets = { 0.0, 0.5, 0.75, 0.25 };

  public WalkerScene(double width, double height, int seed) {
    Seconds = 8;
    var rng = new Random(seed);
    dir = rng.NextDouble() < 0.5 ? 1 : -1;
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(90, 92, 98)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(240, 238, 232), new Vector3D(-0.4 * dir, -0.8, -0.4)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(100, 110, 130), new Vector3D(0.5, -0.1, 0.7)));
    var plating = Kit.Textured(Kit.Paint(512, 512, (x, y) => Kit.Plates(x, y, 512, 11), Color.FromRgb(196, 198, 204), true), 60, 18);
    var dark = Kit.Mat(Color.FromRgb(70, 72, 78), 50, 15);
    int count = 2 + (rng.NextDouble() < 0.35 ? 1 : 0);
    for (int k = 0; k < count; k++) {
      var w = Build(plating, dark);
      w.Z = -24 - k * 9 - rng.NextDouble() * 5;
      w.X0 = -dir * (6 + k * 6 + rng.NextDouble() * 4);
      w.Phase = rng.NextDouble();
      world.Children.Add(Kit.Shadow(0, 0, 3.2, 2.6, 0.01, 90));
      ((GeometryModel3D)world.Children[world.Children.Count - 1]).Transform = new TranslateTransform3D(0, -1000, 0);
      world.Children.Add(w.Root);
      walkers.Add(w);
    }
    double eye2 = -1 + rng.NextDouble() * 9;
    var camera = Kit.Camera(new Point3D(0, eye2, 0), new Vector3D(0, (3 - eye2) * 0.012, -1), 66);
    Element = Kit.View(width, height, camera, world);
    SetProgress(0);
  }

  static Walker Build(Material plating, Material dark) {
    var w = new Walker { Root = new Model3DGroup(), Head = new Model3DGroup() };
    var hull = new MeshGeometry3D(); var bits = new MeshGeometry3D();
    // O corpo de caixa com o teto chanfrado, o pescoço sanfonado e a cabeça com o queixo e os canhões.
    Kit.Box(hull, -1.05, 1.05, 4.1, 5.6, -2.4, 2.4, 0.35);
    Kit.Box(hull, -0.75, 0.75, 5.6, 6.0, -2.2, 2.2, 0.35);
    Kit.Box(hull, -1.1, 1.1, 4.4, 5.3, -2.5, 2.5, 0.35);
    for (int k = 0; k < 4; k++) Kit.Box(bits, -0.28, 0.28, 4.75 - k * 0.04, 5.1 - k * 0.04, 2.45 + k * 0.16, 2.58 + k * 0.16);
    var head = new MeshGeometry3D();
    Kit.Box(head, -0.55, 0.55, 4.35, 5.25, 3.05, 4.5, 0.35);
    Kit.Box(head, -0.45, 0.45, 4.15, 4.6, 3.6, 4.55, 0.35);
    Kit.Cyl(bits, new Point3D(-0.35, 4.25, 4.4), new Point3D(-0.35, 4.25, 5.1), 0.07, 6);
    Kit.Cyl(bits, new Point3D(0.35, 4.25, 4.4), new Point3D(0.35, 4.25, 5.1), 0.07, 6);
    w.Head.Children.Add(Kit.Model(head, plating));
    w.Root.Children.Add(Kit.Model(hull, plating));
    w.Root.Children.Add(Kit.Model(bits, dark));
    w.Root.Children.Add(w.Head);
    for (int i = 0; i < 4; i++) {
      var h = Hips[i];
      var leg = new Model3DGroup(); var shin = new Model3DGroup();
      var upper = new MeshGeometry3D(); var lower = new MeshGeometry3D();
      double sx = h.X < 0 ? -1 : 1;
      Kit.Cyl(upper, new Point3D(h.X + sx * 0.15, h.Y, h.Z), new Point3D(h.X + sx * 0.35, h.Y, h.Z), 0.45, 10);
      Kit.Box(upper, h.X + sx * 0.2 - 0.2, h.X + sx * 0.2 + 0.2, 2.5, h.Y, h.Z - 0.22, h.Z + 0.22, 0.35);
      Kit.Cyl(lower, new Point3D(h.X + sx * 0.05, 2.45, h.Z), new Point3D(h.X + sx * 0.4, 2.45, h.Z), 0.3, 8);
      Kit.Box(lower, h.X + sx * 0.2 - 0.17, h.X + sx * 0.2 + 0.17, 0.45, 2.45, h.Z - 0.19, h.Z + 0.19, 0.35);
      Kit.Cyl(lower, new Point3D(h.X + sx * 0.2, 0.0, h.Z), new Point3D(h.X + sx * 0.2, 0.42, h.Z), 0.62, 0.5, 12);
      leg.Children.Add(Kit.Model(upper, plating));
      shin.Children.Add(Kit.Model(lower, plating));
      leg.Children.Add(shin);
      w.Root.Children.Add(leg);
      w.Legs[i] = leg; w.Shins[i] = shin;
    }
    return w;
  }

  public override void SetProgress(double p) {
    foreach (var w in walkers) {
      // Andam devagar, uma pata de cada vez; o corpo sobe e desce um pouco e a cabeça balança.
      double x = w.X0 + dir * 7 * p;
      double cycle = p * 2.2 + w.Phase;
      for (int i = 0; i < 4; i++) {
        double ph = 2 * Math.PI * (cycle + Offsets[i]);
        double hip = -14 * Math.Sin(ph);
        double knee = 22 * Math.Max(0, Math.Cos(ph));
        var h = Hips[i];
        w.Legs[i].Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), hip), h);
        w.Shins[i].Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), knee), new Point3D(h.X, 2.45, h.Z));
      }
      w.Head.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), 3 * Math.Sin(2 * Math.PI * cycle * 2)), new Point3D(0, 4.9, 2.5));
      var frame = new Transform3DGroup();
      frame.Children.Add(new TranslateTransform3D(0, 0.08 * Math.Sin(4 * Math.PI * cycle), 0));
      frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), dir * 90 - dir * 12)));
      frame.Children.Add(new TranslateTransform3D(x, 0, w.Z));
      w.Root.Transform = frame;
    }
  }
}

// --- o salto para o hiperespaço ---
class HyperspaceScene : SwScene {
  readonly Canvas canvas = new Canvas { IsHitTestVisible = false };
  readonly Line[] lines;
  readonly double[] angle, radius;
  readonly Ellipse flash = new Ellipse();
  readonly double cx, cy, reach;

  public HyperspaceScene(double width, double height, int seed) {
    Seconds = 3.4;
    Strength = 1.5;
    var rng = new Random(seed);
    canvas.Width = width; canvas.Height = height;
    cx = width * (0.42 + rng.NextDouble() * 0.16); cy = height * (0.42 + rng.NextDouble() * 0.16);
    reach = Math.Sqrt(width * width + height * height) * 0.6;
    int n = 520;
    lines = new Line[n]; angle = new double[n]; radius = new double[n];
    for (int i = 0; i < n; i++) {
      angle[i] = rng.NextDouble() * 2 * Math.PI;
      radius[i] = 12 + Math.Pow(rng.NextDouble(), 0.8) * reach;
      double tint = rng.NextDouble();
      var c = Color.FromArgb((byte)(150 + rng.Next(105)), (byte)(200 + 55 * (1 - tint)), (byte)(220 + 35 * (1 - tint)), 255);
      lines[i] = new Line { Stroke = new SolidColorBrush(c), StrokeThickness = 0.8 + rng.NextDouble() * 1.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
      canvas.Children.Add(lines[i]);
    }
    var bright = new RadialGradientBrush();
    bright.GradientStops.Add(new GradientStop(Color.FromArgb(255, 255, 255, 255), 0));
    bright.GradientStops.Add(new GradientStop(Color.FromArgb(160, 200, 220, 255), 0.35));
    bright.GradientStops.Add(new GradientStop(Color.FromArgb(0, 160, 200, 255), 1));
    bright.Freeze();
    flash.Fill = bright;
    canvas.Children.Add(flash);
    Element = canvas;
    SetProgress(0);
  }

  public override void SetProgress(double p) {
    // Estrelas paradas; depois esticam em riscos que aceleram para fora; um clarão no meio e elas somem.
    double s = Math.Max(0, Math.Min(1, (p - 0.22) / 0.58));
    double speed = s * s * s;
    double gone = Math.Max(0, (p - 0.8) / 0.2);
    for (int i = 0; i < lines.Length; i++) {
      double r = radius[i];
      double head = r * (1 + 9 * speed) + gone * reach * 2;
      double tail = r * (1 + 1.2 * speed) + gone * reach * 1.6;
      if (head - tail < 1.2) head = tail + 1.2;
      double ca = Math.Cos(angle[i]), sa = Math.Sin(angle[i]);
      var line = lines[i];
      line.X1 = cx + ca * tail; line.Y1 = cy + sa * tail;
      line.X2 = cx + ca * head; line.Y2 = cy + sa * head;
    }
    double glow = Math.Exp(-Math.Pow((p - 0.8) / 0.05, 2));
    flash.Opacity = glow;
    double size = 60 + 900 * glow;
    flash.Width = size; flash.Height = size;
    Canvas.SetLeft(flash, cx - size / 2); Canvas.SetTop(flash, cy - size / 2);
  }
}
