// O R2-D2 (forma r2d2): o droide astromecânico feito para parecer de verdade, desenhado pela placa de vídeo (WPF
// Viewport3D). Corpo cilíndrico de pintura branca semibrilho com os painéis azuis, as portas dos braços, as
// fendas, os conectores e a sujeira de uso; a cúpula de alumínio escovado com os painéis azuis, o olho de radar,
// os três holoprojetores, as luzes lógicas que piscam e os indicadores que trocam de cor; as duas pernas com os
// ombros redondos, os tornozelos e os pés com rodas, e a terceira perna no meio. Anda como nos filmes: ao rolar,
// inclina o corpo para trás e desce a perna do meio (o modo de três pernas), balança de um lado para o outro e,
// parado um tempo, volta a ficar em pé sobre duas. A cúpula olha em volta sozinha; animado, ele chacoalha e gira a
// cúpula de um lado para o outro. O humor aparece no halo, na luz de contorno e no brilho do olho de radar.
//
// LightSaber: a lâmina de luz que ele acende até a sessão, no lugar da teia: o núcleo branco, o brilho na cor dos
// seus agentes, o zumbido que tremula, o ponto derretido onde ela corta e as faíscas que caem.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Shapes;

public class R2D2 {

  // Uma cor simples de 8 bits: a Color do WPF converte para scRGB a cada conta e deixa as texturas lentas.
  struct Rgb {
    public byte R, G, B;
    public Rgb(byte r, byte g, byte b) { R = r; G = g; B = b; }
    public static Rgb FromRgb(byte r, byte g, byte b) { return new Rgb(r, g, b); }
    public static System.Windows.Media.Color FromArgb(byte a, byte r, byte g, byte b) { return System.Windows.Media.Color.FromArgb(a, r, g, b); }
    public static implicit operator System.Windows.Media.Color(Rgb c) { return System.Windows.Media.Color.FromRgb(c.R, c.G, c.B); }
    public static implicit operator Rgb(System.Windows.Media.Color c) { return new Rgb(c.R, c.G, c.B); }
    public static bool operator ==(Rgb a, Rgb b) { return a.R == b.R && a.G == b.G && a.B == b.B; }
    public static bool operator !=(Rgb a, Rgb b) { return !(a == b); }
    public override bool Equals(object o) { return o is Rgb && (Rgb)o == this; }
    public override int GetHashCode() { return R << 16 | G << 8 | B; }
  }
  public readonly Grid View = new Grid();
  readonly Viewport3D groundView = new Viewport3D();
  readonly Viewport3D bodyView = new Viewport3D();
  readonly PerspectiveCamera camera = new PerspectiveCamera();
  readonly PerspectiveCamera groundCamera = new PerspectiveCamera();
  readonly Model3DGroup ground = new Model3DGroup();
  readonly DropShadowEffect halo = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 10, Opacity = 0.42 };
  readonly Model3DGroup droid = new Model3DGroup();
  readonly Model3DGroup body = new Model3DGroup();
  readonly Model3DGroup dome = new Model3DGroup();
  readonly Model3DGroup strut = new Model3DGroup();
  readonly Model3DGroup centerFoot = new Model3DGroup();
  readonly DirectionalLight rim = new DirectionalLight(Rgb.FromRgb(150, 150, 160), new Vector3D(0, -0.3, 1));
  readonly EmissiveMaterial eyeGlow = new EmissiveMaterial();
  readonly List<GeometryModel3D> leds = new List<GeometryModel3D>();
  readonly List<Material[]> ledLooks = new List<Material[]>();
  readonly List<int> ledState = new List<int>();
  GeometryModel3D frontPsi, rearPsi;
  Material[] frontPsiLooks, rearPsiLooks;
  readonly TranslateTransform3D centerShadowSpot = new TranslateTransform3D();
  readonly DiffuseMaterial centerShadowInk = new DiffuseMaterial();
  readonly Random rng = new Random(11);
  static readonly Random noise = new Random(23);
  Rgb glow = Rgb.FromRgb(215, 119, 87);
  double eyeLevel = 1;

  double stride, raise, tuck, tilt, domeYaw, domeGoal, nextLookAt, nextBlinkAt, nextPsiAt, lastMoveAt = -100, lastSeconds = -1;
  int psiPhase;

  // As medidas, em unidades de 25 cm (o raio do corpo): o R2 tem uns 4,45 de altura.
  const double PIVOT_Y = 2.75, BODY_TOP = 3.25, BODY_BOTTOM = 1.15, SKIRT_BOTTOM = 0.85;
  const double DOME_BASE = 3.34, DOME_C = 3.46, DOME_R = 0.99;
  const double STRUT_TOP = 0.98, CENTER_FOOT_H = 0.36, TILT_DEG = 18;

  static readonly Rgb White = Rgb.FromRgb(232, 232, 226);
  static readonly Rgb Blue = Rgb.FromRgb(34, 72, 156);
  static readonly Rgb Silver = Rgb.FromRgb(178, 182, 188);
  static readonly Rgb Gunmetal = Rgb.FromRgb(70, 72, 78);
  static readonly Rgb Grime = Rgb.FromRgb(118, 102, 82);

  public R2D2() {
    camera.FieldOfView = 30;
    groundCamera.FieldOfView = 30;
    bodyView.Camera = camera;
    groundView.Camera = groundCamera;
    View.IsHitTestVisible = false;
    View.Children.Add(groundView);
    View.Children.Add(bodyView);
    bodyView.Effect = halo;
    var floor = new Model3DGroup();
    floor.Children.Add(new AmbientLight(Colors.White));
    floor.Children.Add(ground);
    groundView.Children.Add(new ModelVisual3D { Content = floor });
    // Luz de estúdio: a principal quente de cima, um preenchimento frio, a do chão rebatendo por baixo e a de
    // contorno por trás, que recorta a silhueta (é ela que leva a cor do humor).
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Rgb.FromRgb(58, 58, 62)));
    world.Children.Add(new DirectionalLight(Rgb.FromRgb(236, 228, 214), new Vector3D(0.45, -0.8, 0.4)));
    world.Children.Add(new DirectionalLight(Rgb.FromRgb(80, 96, 122), new Vector3D(-0.6, -0.25, -0.75)));
    world.Children.Add(new DirectionalLight(Rgb.FromRgb(44, 40, 36), new Vector3D(0, 1, 0.15)));
    world.Children.Add(rim);
    world.Children.Add(droid);
    bodyView.Children.Add(new ModelVisual3D { Content = world });
    droid.Children.Add(body);
    droid.Children.Add(centerFoot);
    body.Children.Add(dome);
    body.Children.Add(strut);
    BuildShadow();
    BuildBody();
    BuildDome();
    BuildLegs();
    BuildCenterLeg();
    SetMood(glow);
    Update(0, 0, 180, 18, 0, 0, 0, false);
  }

  // --- ruído, cores e texturas ---

  static double Hash(int x, int y, int seed) {
    unchecked {
      int h = x * 374761393 + y * 668265263 + seed * 982451653;
      h = (h ^ (h >> 13)) * 1274126177;
      h ^= h >> 16;
      return (h & 0x7fffffff) / (double)int.MaxValue;
    }
  }

  static double Noise(double x, double y, int seed) {
    int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
    double fx = x - xi, fy = y - yi;
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
    double a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
    return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
  }

  static double Fbm(double x, double y, int seed) {
    double sum = 0, amp = 0.5;
    for (int o = 0; o < 4; o++) { sum += amp * Noise(x, y, seed + o * 17); x *= 2.03; y *= 2.03; amp *= 0.5; }
    return sum;
  }

  static byte Clamp(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }

  static Rgb Mix(Rgb a, Rgb b, double t) {
    t = Math.Max(0, Math.Min(1, t));
    return Rgb.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
  }

  static Rgb Shade(Rgb c, double k) { return Rgb.FromRgb(Clamp(c.R * k), Clamp(c.G * k), Clamp(c.B * k)); }

  static double Smooth(double a, double b, double x) {
    double t = Math.Max(0, Math.Min(1, (x - a) / (b - a)));
    return t * t * (3 - 2 * t);
  }

  static ImageBrush Paint(int width, int height, Func<double, double, Rgb> paint) {
    var pixels = new byte[width * height * 4];
    for (int y = 0; y < height; y++) {
      for (int x = 0; x < width; x++) {
        var c = paint((x + 0.5) / width, (y + 0.5) / height);
        int i = (y * width + x) * 4;
        pixels[i] = c.B; pixels[i + 1] = c.G; pixels[i + 2] = c.R; pixels[i + 3] = 255;
      }
    }
    var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
    bitmap.Freeze();
    var brush = new ImageBrush(bitmap) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) };
    brush.Freeze();
    return brush;
  }

  // Um painel desenhado na textura: um retângulo em (a..b, c..d), com o filete escuro em volta.
  // kind 0: liso; 1: grade de ventilação (fendas deitadas); 2: fendas em pé; 3: só o contorno (porta).
  class Panel {
    public double A, B, C, D; public Rgb Fill; public int Kind; public int Slots;
    public Panel(double a, double b, double c, double d, Rgb fill, int kind, int slots) { A = a; B = b; C = c; D = d; Fill = fill; Kind = kind; Slots = slots; }
  }

  // Pinta os painéis por cima da base; lineA e lineC: a largura do filete em cada eixo.
  static Rgb Panels(Rgb baseColor, double a, double c, List<Panel> panels, double lineA, double lineC, double grain) {
    var color = baseColor;
    foreach (var p in panels) {
      double ea = Math.Min(a - p.A, p.B - a) / lineA, ec = Math.Min(c - p.C, p.D - c) / lineC;
      if (ea < -1 || ec < -1) continue;
      double edge = Math.Min(ea, ec);
      if (edge < 0) {
        // Logo fora: o filete escuro, com uma sombrinha.
        if (ea >= -1 && ec >= -1) color = Mix(color, Rgb.FromRgb(70, 70, 72), 0.55 * (1 + edge));
        continue;
      }
      if (edge < 1) { color = Mix(color, Rgb.FromRgb(46, 46, 50), 0.85 * (1 - edge)); continue; }
      if (p.Kind == 3) continue;
      var fill = p.Fill;
      // A tinta azul gasta: um pouco mais clara aqui e ali, mais escura nas bordas.
      if (p.Kind != 3 && fill != baseColor) fill = Mix(fill, Shade(fill, 1.35), grain * 0.5);
      color = Mix(fill, Shade(fill, 0.82), Math.Max(0, 1 - (edge - 1) / 2.5) * 0.6);
      double fa = (a - p.A) / (p.B - p.A), fc = (c - p.C) / (p.D - p.C);
      if (p.Kind == 1 && fa > 0.1 && fa < 0.9) {
        double row = fc * p.Slots - Math.Floor(fc * p.Slots);
        if (fc > 0.06 && fc < 0.94 && row > 0.3 && row < 0.72) color = Mix(Rgb.FromRgb(22, 22, 26), Silver, row > 0.66 ? 0.5 : 0);
      }
      if (p.Kind == 2 && fc > 0.1 && fc < 0.9) {
        double col = fa * p.Slots - Math.Floor(fa * p.Slots);
        if (fa > 0.08 && fa < 0.92 && col > 0.28 && col < 0.72) color = Mix(Silver, Rgb.FromRgb(90, 92, 96), col > 0.62 ? 0.6 : 0);
      }
    }
    return color;
  }

  // Um círculo na textura (conector, olho, botão): anel claro, miolo escuro.
  static Rgb Ring(Rgb color, double a, double c, double ca, double cc, double ra, double rc, Rgb outer, Rgb inner) {
    double da = (a - ca) / ra, dc = (c - cc) / rc, r = Math.Sqrt(da * da + dc * dc);
    if (r > 1.08) return color;
    if (r > 1) return Mix(color, Rgb.FromRgb(40, 40, 44), 0.7);
    if (r > 0.6) return Mix(outer, Shade(outer, 0.75), (r - 0.6) / 0.4 * 0.8 * (da < 0 ? 1 : 0.3));
    if (r > 0.52) return Rgb.FromRgb(36, 36, 40);
    return Mix(inner, Shade(inner, 1.4), Math.Max(0, -dc) * 0.6);
  }

  // A sujeira de uso: poeira que se junta embaixo, escorridos e manchinhas.
  static Rgb Wear(Rgb c, double a, double v, double low, int seed) {
    double dirt = Fbm(a * 0.05, v * 6, seed);
    double streak = Noise(a * 0.6, v * 1.5, seed + 7);
    double amount = Smooth(0.35, 1.0, v) * low * (0.35 + dirt * 0.8) + Math.Max(0, streak - 0.72) * 0.5 * v;
    c = Mix(c, Grime, amount * 0.55);
    // Lascas: pontinhos onde a tinta saiu.
    if (Hash((int)(a * 3.1), (int)(v * 420), seed + 3) > 0.9965) c = Mix(c, Rgb.FromRgb(120, 124, 130), 0.7);
    double fine = Noise(a * 2.5, v * 300, seed + 11);
    return Shade(c, 0.97 + fine * 0.06);
  }

  static Material Painted(Brush brush) {
    var group = new MaterialGroup();
    group.Children.Add(new DiffuseMaterial(brush));
    group.Children.Add(new SpecularMaterial(new SolidColorBrush(Rgb.FromRgb(95, 95, 95)), 26));
    group.Freeze();
    return group;
  }

  static Material Metal(Brush brush, byte shine, double power) {
    var group = new MaterialGroup();
    group.Children.Add(new DiffuseMaterial(brush));
    group.Children.Add(new SpecularMaterial(new SolidColorBrush(Rgb.FromRgb(shine, shine, shine)), power));
    group.Freeze();
    return group;
  }

  static Material Flat(Rgb c, byte shine, double power) { return Metal(new SolidColorBrush(c), shine, power); }

  static Material Lamp(Rgb c, double strength) {
    var group = new MaterialGroup();
    group.Children.Add(new DiffuseMaterial(new SolidColorBrush(Rgb.FromRgb(10, 10, 12))));
    group.Children.Add(new EmissiveMaterial(new SolidColorBrush(Rgb.FromArgb(Clamp(255 * strength), c.R, c.G, c.B))));
    group.Children.Add(new SpecularMaterial(new SolidColorBrush(Rgb.FromRgb(120, 120, 120)), 60));
    group.Freeze();
    return group;
  }

  // --- malhas ---

  // Um triângulo virado para fora: confere a ordem dos cantos pela direção que deve ficar de frente.
  static void Tri(MeshGeometry3D mesh, int a, int b, int c, Vector3D outward) {
    var n = Vector3D.CrossProduct(mesh.Positions[b] - mesh.Positions[a], mesh.Positions[c] - mesh.Positions[a]);
    if (Vector3D.DotProduct(n, outward) < 0) { int t = b; b = c; c = t; }
    mesh.TriangleIndices.Add(a); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(c);
  }

  // Uma superfície de revolução em volta do eixo Y: profile(v) dá (raio, altura); v vai de 0 (em cima) a 1.
  // u dá a volta, com a frente (+Z) em u = 0,5.
  static MeshGeometry3D Lathe(Func<double, Point> profile, int slices, int rings) {
    var mesh = new MeshGeometry3D();
    const double e = 1e-3;
    for (int s = 0; s <= rings; s++) {
      double v = (double)s / rings;
      var p = profile(v);
      var d = profile(Math.Min(1, v + e)) - profile(Math.Max(0, v - e));
      double nr = -d.Y, ny = d.X;
      double len = Math.Sqrt(nr * nr + ny * ny);
      if (len < 1e-9) { nr = 1; ny = 0; len = 1; }
      nr /= len; ny /= len;
      for (int t = 0; t <= slices; t++) {
        double u = (double)t / slices, phi = 2 * Math.PI * (u - 0.5);
        mesh.Positions.Add(new Point3D(p.X * Math.Sin(phi), p.Y, p.X * Math.Cos(phi)));
        mesh.Normals.Add(new Vector3D(nr * Math.Sin(phi), ny, nr * Math.Cos(phi)));
        mesh.TextureCoordinates.Add(new Point(u, v));
      }
    }
    for (int s = 0; s < rings; s++) {
      for (int t = 0; t < slices; t++) {
        int a = s * (slices + 1) + t, b = a + slices + 1;
        var outward = mesh.Normals[a] + mesh.Normals[b + 1];
        if (outward.LengthSquared < 1e-9) outward = mesh.Normals[b];
        Tri(mesh, a, b, a + 1, outward);
        Tri(mesh, a + 1, b, b + 1, outward);
      }
    }
    mesh.Freeze();
    return mesh;
  }

  static void Basis(Vector3D w, out Vector3D e1, out Vector3D e2) {
    w.Normalize();
    var helper = Math.Abs(w.Y) < 0.9 ? new Vector3D(0, 1, 0) : new Vector3D(1, 0, 0);
    e1 = Vector3D.CrossProduct(w, helper); e1.Normalize();
    e2 = Vector3D.CrossProduct(w, e1); e2.Normalize();
  }

  // Um cilindro de a até b, com as duas tampas (a tampa de b leva capMaterial, mapeada como um disco).
  static Model3DGroup Cylinder(Point3D a, Point3D b, double r, int slices, Material side, Material cap) {
    var w = b - a;
    Vector3D e1, e2;
    Basis(w, out e1, out e2);
    var axis = w; axis.Normalize();
    var mesh = new MeshGeometry3D();
    for (int t = 0; t <= slices; t++) {
      double th = 2 * Math.PI * t / slices;
      var dir = e1 * Math.Cos(th) + e2 * Math.Sin(th);
      mesh.Positions.Add(a + dir * r); mesh.Normals.Add(dir); mesh.TextureCoordinates.Add(new Point((double)t / slices, 1));
      mesh.Positions.Add(b + dir * r); mesh.Normals.Add(dir); mesh.TextureCoordinates.Add(new Point((double)t / slices, 0));
    }
    for (int t = 0; t < slices; t++) {
      int i = t * 2;
      Tri(mesh, i, i + 2, i + 1, mesh.Normals[i] + mesh.Normals[i + 2]);
      Tri(mesh, i + 1, i + 2, i + 3, mesh.Normals[i] + mesh.Normals[i + 2]);
    }
    mesh.Freeze();
    var group = new Model3DGroup();
    group.Children.Add(new GeometryModel3D(mesh, side));
    group.Children.Add(new GeometryModel3D(Disc(b, axis, e1, e2, r, slices), cap));
    group.Children.Add(new GeometryModel3D(Disc(a, -axis, e1, e2, r, slices), side));
    return group;
  }

  static MeshGeometry3D Disc(Point3D c, Vector3D normal, Vector3D e1, Vector3D e2, double r, int slices) {
    var mesh = new MeshGeometry3D();
    mesh.Positions.Add(c); mesh.Normals.Add(normal); mesh.TextureCoordinates.Add(new Point(0.5, 0.5));
    for (int t = 0; t <= slices; t++) {
      double th = 2 * Math.PI * t / slices;
      mesh.Positions.Add(c + (e1 * Math.Cos(th) + e2 * Math.Sin(th)) * r);
      mesh.Normals.Add(normal);
      mesh.TextureCoordinates.Add(new Point(0.5 + 0.5 * Math.Cos(th), 0.5 - 0.5 * Math.Sin(th)));
    }
    for (int t = 1; t <= slices; t++) Tri(mesh, 0, t, t + 1, normal);
    mesh.Freeze();
    return mesh;
  }

  // Um bloco de oito cantos (0-3 embaixo, 4-7 em cima, na ordem -x-z, +x-z, +x+z, -x+z), com uma face por vez,
  // cada uma com o seu material: [lado -x, lado +x, trás, frente, baixo, cima].
  static Model3DGroup Block(Point3D[] p, Material[] faces) {
    var center = new Point3D();
    foreach (var q in p) { center.X += q.X / 8; center.Y += q.Y / 8; center.Z += q.Z / 8; }
    int[][] order = {
      new[] { 0, 3, 7, 4 }, new[] { 1, 2, 6, 5 }, new[] { 0, 1, 5, 4 }, new[] { 3, 2, 6, 7 }, new[] { 0, 1, 2, 3 }, new[] { 4, 5, 6, 7 },
    };
    var group = new Model3DGroup();
    for (int f = 0; f < 6; f++) {
      var mesh = new MeshGeometry3D();
      var k = order[f];
      var mid = new Point3D((p[k[0]].X + p[k[2]].X) / 2, (p[k[0]].Y + p[k[2]].Y) / 2, (p[k[0]].Z + p[k[2]].Z) / 2);
      var n = Vector3D.CrossProduct(p[k[1]] - p[k[0]], p[k[3]] - p[k[0]]);
      if (Vector3D.DotProduct(n, mid - center) < 0) n = -n;
      n.Normalize();
      Point[] uv = { new Point(0, 1), new Point(1, 1), new Point(1, 0), new Point(0, 0) };
      for (int j = 0; j < 4; j++) { mesh.Positions.Add(p[k[j]]); mesh.Normals.Add(n); mesh.TextureCoordinates.Add(uv[j]); }
      Tri(mesh, 0, 1, 2, n); Tri(mesh, 0, 2, 3, n);
      mesh.Freeze();
      group.Children.Add(new GeometryModel3D(mesh, faces[f]));
    }
    return group;
  }

  // Um bloco que afina: embaixo (x0..x1, z0..z1) em y0, em cima (x2..x3, z2..z3) em y1.
  static Point3D[] Taper(double y0, double x0, double x1, double z0, double z1, double y1, double x2, double x3, double z2, double z3) {
    return new[] {
      new Point3D(x0, y0, z0), new Point3D(x1, y0, z0), new Point3D(x1, y0, z1), new Point3D(x0, y0, z1),
      new Point3D(x2, y1, z2), new Point3D(x3, y1, z2), new Point3D(x3, y1, z3), new Point3D(x2, y1, z3),
    };
  }

  static Point3D[] Mirror(Point3D[] p) {
    var q = new Point3D[8];
    int[] swap = { 1, 0, 3, 2, 5, 4, 7, 6 };
    for (int i = 0; i < 8; i++) { var s = p[swap[i]]; q[i] = new Point3D(-s.X, s.Y, s.Z); }
    return q;
  }

  // Um ponto na cúpula: phi dá a volta (0 = frente, para +X), beta sobe do equador.
  static Point3D OnDome(double phiDeg, double betaDeg, double r) {
    double phi = phiDeg * Math.PI / 180, beta = betaDeg * Math.PI / 180;
    return new Point3D(r * Math.Cos(beta) * Math.Sin(phi), DOME_C + r * Math.Sin(beta), r * Math.Cos(beta) * Math.Cos(phi));
  }

  // Um pedaço da superfície da cúpula, um pouco por fora dela (as luzes e os mostradores).
  static MeshGeometry3D DomePatch(double phi0, double phi1, double beta0, double beta1, double r) {
    var mesh = new MeshGeometry3D();
    const int n = 4;
    for (int i = 0; i <= n; i++) {
      for (int j = 0; j <= n; j++) {
        double phi = phi0 + (phi1 - phi0) * j / n, beta = beta1 - (beta1 - beta0) * i / n;
        var p = OnDome(phi, beta, r);
        mesh.Positions.Add(p);
        var normal = p - new Point3D(0, DOME_C, 0); normal.Normalize();
        mesh.Normals.Add(normal);
        mesh.TextureCoordinates.Add(new Point((double)j / n, (double)i / n));
      }
    }
    for (int i = 0; i < n; i++) {
      for (int j = 0; j < n; j++) {
        int a = i * (n + 1) + j, b = a + n + 1;
        Tri(mesh, a, b, a + 1, mesh.Normals[a]);
        Tri(mesh, a + 1, b, b + 1, mesh.Normals[a]);
      }
    }
    mesh.Freeze();
    return mesh;
  }

  // --- o corpo ---

  void BuildBody() {
    // Os painéis do corpo, em graus em volta (0 = frente) e na altura (0 = topo, 1 = base).
    var panels = new List<Panel> {
      // As portas dos dois braços utilitários, logo abaixo da cúpula.
      new Panel(-24, 24, 0.075, 0.19, White, 3, 0), new Panel(-24, 24, 0.205, 0.325, White, 3, 0),
      // A moldura azul da frente, com a porta branca de grades no meio.
      new Panel(-10, 10, 0.37, 0.8, Blue, 0, 0), new Panel(-6, 6, 0.4, 0.77, White, 1, 6),
      // As fendas "de moeda" à esquerda e o conector de dados à direita.
      new Panel(-36, -16, 0.37, 0.69, Blue, 2, 4), new Panel(16, 36, 0.37, 0.6, Blue, 0, 0),
      new Panel(19, 33, 0.62, 0.69, Gunmetal, 1, 2),
      // As portas de baixo, com ventilação.
      new Panel(-31, -13, 0.84, 0.95, Blue, 1, 4), new Panel(13, 31, 0.84, 0.95, Blue, 1, 4),
      // Os painéis grandes dos lados.
      new Panel(-80, -52, 0.08, 0.52, Blue, 0, 0), new Panel(52, 80, 0.08, 0.52, Blue, 0, 0),
      new Panel(-74, -58, 0.16, 0.44, Silver, 1, 5), new Panel(58, 74, 0.16, 0.44, Silver, 1, 5),
      new Panel(-100, -84, 0.58, 0.92, Blue, 1, 5), new Panel(84, 100, 0.58, 0.92, Blue, 1, 5),
      // As costas: duas colunas de ventilação e as portas de cima.
      new Panel(158, 176, 0.06, 0.88, Blue, 1, 12), new Panel(-176, -158, 0.06, 0.88, Blue, 1, 12),
      new Panel(177, 183, 0.06, 0.9, Silver, 0, 0),
      new Panel(118, 148, 0.1, 0.42, Blue, 0, 0), new Panel(-148, -118, 0.1, 0.42, Blue, 0, 0),
      new Panel(118, 148, 0.5, 0.8, White, 3, 0), new Panel(-148, -118, 0.5, 0.8, White, 3, 0),
    };
    var bodyTexture = Paint(768, 384, (u, v) => {
      double phi = (u - 0.5) * 360;
      double back = phi < -177 ? phi + 360 : phi;
      // Branco semibrilho com variação suave e o anel prateado no alto.
      var c = Shade(White, 0.96 + Fbm(u * 18, v * 9, 3) * 0.08);
      if (v < 0.035) c = Mix(Silver, Rgb.FromRgb(214, 218, 222), Noise(u * 300, v * 40, 9));
      else if (v < 0.045) c = Rgb.FromRgb(60, 60, 64);
      // As costuras em volta.
      if (Math.Abs(v - 0.345) < 0.003 || Math.Abs(v - 0.825) < 0.003) c = Mix(c, Rgb.FromRgb(70, 70, 74), 0.7);
      double grain = Fbm(u * 40, v * 20, 5);
      c = Panels(c, back, v, panels, 0.55, 0.004, grain);
      // Os conectores redondos dos lados e o da porta de dados.
      c = Ring(c, phi, v, -66, 0.7, 8, 0.07, Silver, Rgb.FromRgb(30, 30, 34));
      c = Ring(c, phi, v, 66, 0.7, 8, 0.07, Silver, Rgb.FromRgb(30, 30, 34));
      c = Ring(c, phi, v, 26, 0.5, 5, 0.045, Silver, Rgb.FromRgb(50, 50, 56));
      // Sombra de contato embaixo da cúpula e no pé do corpo.
      c = Shade(c, 1 - 0.25 * Smooth(0.08, 0, v - 0.045) - 0.18 * Smooth(0.9, 1, v));
      return Wear(c, phi, v, 1, 21);
    });
    body.Children.Add(new GeometryModel3D(Lathe(v => new Point(1.0, BODY_TOP - v * (BODY_TOP - BODY_BOTTOM)), 128, 48), Painted(bodyTexture)));
    // O anel do alto do corpo, onde a cúpula gira, e a fresta escura do pescoço.
    var ringTexture = Paint(256, 16, (u, v) => Mix(Silver, Rgb.FromRgb(220, 224, 228), Noise(u * 200, v, 4)));
    body.Children.Add(new GeometryModel3D(Lathe(v => new Point(1.0 - 0.01 * v, BODY_TOP + 0.06 * (1 - v)), 128, 2), Metal(ringTexture, 200, 50)));
    body.Children.Add(new GeometryModel3D(Lathe(v => new Point(1.0 - 0.02 * Math.Sin(Math.PI * v), BODY_TOP + 0.06 + 0.03 * (1 - v)), 96, 3), Flat(Rgb.FromRgb(26, 26, 30), 40, 10)));
    // A saia de baixo, prateada e com aberturas, que afina até a base, e o fundo escuro.
    var skirtTexture = Paint(512, 64, (u, v) => {
      double phi = (u - 0.5) * 360;
      var c = Shade(Silver, 0.86 + Fbm(u * 30, v * 4, 8) * 0.12);
      double cell = (phi + 180) / 22.5, f = cell - Math.Floor(cell);
      if (f > 0.25 && f < 0.75 && v > 0.25 && v < 0.75) c = Rgb.FromRgb(34, 34, 38);
      return Wear(c, phi, 0.6 + v * 0.4, 1.4, 41);
    });
    body.Children.Add(new GeometryModel3D(Lathe(v => new Point(0.99 - 0.2 * v, BODY_BOTTOM - v * (BODY_BOTTOM - SKIRT_BOTTOM)), 96, 8), Metal(skirtTexture, 120, 30)));
    body.Children.Add(new GeometryModel3D(Lathe(v => new Point(0.79 * (1 - v), SKIRT_BOTTOM), 48, 2), Flat(Rgb.FromRgb(30, 30, 34), 20, 8)));
  }

  // --- a cúpula ---

  void BuildDome() {
    var panels = new List<Panel>();
    // As fatias de pizza no alto.
    for (int k = 0; k < 8; k++) {
      double c = -180 + 22.5 + k * 45;
      panels.Add(new Panel(c - 17.5, c + 17.5, 63, 85, Blue, 0, 0));
    }
    // O anel do meio (a frente fica livre para o olho de radar).
    foreach (double c in new[] { -148, -114, -80, -47, 47, 80, 114, 148 }) panels.Add(new Panel(c - 12, c + 12, 31, 56, Blue, 0, 0));
    // O anel de baixo (a frente fica com os mostradores; as costas, com o mostrador de trás).
    foreach (double c in new[] { -140, -108, -76, -44, 44, 76, 108, 140 }) panels.Add(new Panel(c - 11, c + 11, 4, 24, Blue, 0, 0));
    panels.Add(new Panel(-150, -128, 27.5, 29.5, Gunmetal, 0, 0));
    var domeTexture = Paint(768, 384, (u, v) => {
      double phi = (u - 0.5) * 360;
      double beta = v < 0.88 ? 90 * (1 - v / 0.88) : -12 * (v - 0.88) / 0.12;
      // Alumínio escovado (riscos em volta) que reflete o ambiente: céu claro em cima, o horizonte escuro e o chão.
      double brushed = Noise(phi * 1.6, v * 900, 12) * 0.5 + Noise(phi * 0.4, v * 300, 13) * 0.5;
      double sky = 0.8 + 0.28 * Smooth(30, 80, beta) - 0.14 * Math.Exp(-Math.Pow((beta - 16) / 9, 2)) + 0.08 * Math.Exp(-Math.Pow((beta - 4) / 3, 2));
      var c = Shade(Rgb.FromRgb(198, 202, 208), sky * (0.94 + brushed * 0.1));
      double line = Math.Max(0.35, Math.Cos(beta * Math.PI / 180));
      c = Panels(c, phi, beta, panels, 0.5 / line, 0.5, Fbm(u * 30, v * 15, 6));
      // A tampa do alto, com o anel.
      if (beta > 86 && beta < 87) c = Shade(c, 0.6);
      if (v >= 0.88) c = Shade(Rgb.FromRgb(168, 172, 178), 0.9 + brushed * 0.1);
      if (v > 0.985) c = Rgb.FromRgb(40, 40, 44);
      return Wear(c, phi, 0.2 + v * 0.3, 0.4, 31);
    });
    dome.Children.Add(new GeometryModel3D(Lathe(v => {
      if (v < 0.88) { double b = Math.PI / 2 * (1 - v / 0.88); return new Point(DOME_R * Math.Cos(b) + 1e-4, DOME_C + DOME_R * Math.Sin(b)); }
      return new Point(DOME_R, DOME_C - (DOME_C - DOME_BASE) * (v - 0.88) / 0.12);
    }, 128, 64), Metal(domeTexture, 235, 48)));

    // O olho de radar: o tubo escuro e a lente preta e lustrosa; o brilho (na cor do humor) fica por cima.
    var eyeDir = OnDome(0, 42, 1) - new Point3D(0, DOME_C, 0);
    var lens = Paint(128, 128, (u, v) => {
      double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y);
      if (r > 0.92) return Rgb.FromRgb(50, 50, 54);
      if (r > 0.78) return Mix(Rgb.FromRgb(200, 204, 210), Rgb.FromRgb(120, 124, 130), (r - 0.78) / 0.14);
      if (r > 0.7) return Rgb.FromRgb(20, 20, 24);
      double glint = Math.Exp(-(Math.Pow(x + 0.25, 2) + Math.Pow(y + 0.3, 2)) * 30) * 0.9;
      double ring = Math.Exp(-Math.Pow((r - 0.45) * 12, 2)) * 0.25;
      return Mix(Rgb.FromRgb(6, 6, 10), Rgb.FromRgb(230, 236, 245), glint + ring);
    });
    dome.Children.Add(Cylinder(new Point3D(0, DOME_C, 0) + eyeDir * 0.9, new Point3D(0, DOME_C, 0) + eyeDir * 1.09, 0.2, 40, Flat(Rgb.FromRgb(56, 58, 64), 140, 40), Metal(lens, 255, 90)));
    Vector3D g1, g2;
    Basis(eyeDir, out g1, out g2);
    var glintMesh = Disc(new Point3D(0, DOME_C, 0) + eyeDir * 1.093, eyeDir, g1, g2, 0.13, 24);
    var glintModel = new GeometryModel3D(glintMesh, eyeGlow);
    dome.Children.Add(glintModel);

    // Os três holoprojetores: na frente, no alto e atrás.
    foreach (var spot in new[] { new Point(-30, 20), new Point(180, 70), new Point(180, 38) }) {
      var dir = OnDome(spot.X, spot.Y, 1) - new Point3D(0, DOME_C, 0);
      var lensHp = Paint(64, 64, (u, v) => {
        double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y);
        if (r > 0.8) return Rgb.FromRgb(150, 154, 160);
        if (r > 0.6) return Rgb.FromRgb(30, 30, 34);
        return Mix(Rgb.FromRgb(20, 22, 30), Rgb.FromRgb(140, 160, 200), Math.Exp(-(Math.Pow(x + 0.2, 2) + Math.Pow(y + 0.2, 2)) * 20));
      });
      dome.Children.Add(Cylinder(new Point3D(0, DOME_C, 0) + dir * 0.95, new Point3D(0, DOME_C, 0) + dir * 1.12, 0.085, 28, Metal(Paint(64, 8, (u, v) => Mix(Silver, Rgb.FromRgb(225, 228, 232), Noise(u * 40, v, 2))), 230, 60), Metal(lensHp, 220, 70)));
    }

    // Os mostradores lógicos: o fundo preto e as luzinhas; na frente, brancas e azuis; atrás, verdes, amarelas e vermelhas.
    var black = Flat(Rgb.FromRgb(12, 12, 16), 160, 50);
    var front1 = new[] { -9.0, 9.0, 20.0, 27.0 };
    var front2 = new[] { -4.0, 13.0, 10.0, 16.5 };
    var rear = new[] { 163.0, 197.0, 11.0, 22.0 };
    foreach (var box in new[] { front1, front2, rear }) {
      dome.Children.Add(new GeometryModel3D(DomePatch(box[0], box[1], box[2], box[3], DOME_R + 0.006), black));
    }
    var whiteBlue = new[] { Lamp(Rgb.FromRgb(235, 240, 255), 1), Lamp(Rgb.FromRgb(60, 120, 255), 1), Flat(Rgb.FromRgb(24, 26, 32), 120, 40) };
    var greenRed = new[] { Lamp(Rgb.FromRgb(70, 230, 90), 1), Lamp(Rgb.FromRgb(250, 210, 50), 1), Lamp(Rgb.FromRgb(240, 50, 40), 1), Flat(Rgb.FromRgb(24, 26, 32), 120, 40) };
    AddLeds(front1, 2, 5, whiteBlue);
    AddLeds(front2, 2, 5, whiteBlue);
    AddLeds(rear, 3, 10, greenRed);
    // Os indicadores redondos (PSI): o da frente troca entre vermelho e azul; o de trás, entre verde e amarelo.
    frontPsiLooks = new[] { Lamp(Rgb.FromRgb(255, 50, 40), 1), Lamp(Rgb.FromRgb(50, 110, 255), 1) };
    rearPsiLooks = new[] { Lamp(Rgb.FromRgb(60, 230, 90), 1), Lamp(Rgb.FromRgb(250, 220, 50), 1) };
    frontPsi = AddPsi(24, 13, frontPsiLooks[0]);
    rearPsi = AddPsi(-156, 15, rearPsiLooks[0]);
  }

  void AddLeds(double[] box, int rows, int cols, Material[] looks) {
    double dPhi = (box[1] - box[0]) / cols, dBeta = (box[3] - box[2]) / rows;
    for (int r = 0; r < rows; r++) {
      for (int c = 0; c < cols; c++) {
        double phi = box[0] + dPhi * (c + 0.5), beta = box[2] + dBeta * (r + 0.5);
        var led = new GeometryModel3D(DomePatch(phi - dPhi * 0.32, phi + dPhi * 0.32, beta - dBeta * 0.3, beta + dBeta * 0.3, DOME_R + 0.012), looks[looks.Length - 1]);
        dome.Children.Add(led);
        leds.Add(led); ledLooks.Add(looks); ledState.Add(looks.Length - 1);
      }
    }
  }

  GeometryModel3D AddPsi(double phi, double beta, Material look) {
    var dir = OnDome(phi, beta, 1) - new Point3D(0, DOME_C, 0);
    var center = new Point3D(0, DOME_C, 0);
    var housing = Cylinder(center + dir * 0.97, center + dir * 1.03, 0.1, 28, Flat(Rgb.FromRgb(40, 40, 46), 120, 30), Flat(Rgb.FromRgb(30, 30, 34), 80, 20));
    dome.Children.Add(housing);
    Vector3D e1, e2;
    Basis(dir, out e1, out e2);
    dir.Normalize();
    var light = new GeometryModel3D(Disc(center + dir * 1.033, dir, e1, e2, 0.075, 28), look);
    dome.Children.Add(light);
    return light;
  }

  // --- as pernas ---

  void BuildLegs() {
    // A face de fora da perna: branca, com a faixa azul e as aberturas prateadas.
    var legOuter = Painted(Paint(128, 512, (u, v) => {
      var c = Shade(White, 0.96 + Fbm(u * 6, v * 20, 14) * 0.08);
      var panels = new List<Panel> {
        new Panel(0.3, 0.7, 0.2, 0.84, Blue, 0, 0), new Panel(0.36, 0.64, 0.6, 0.8, Silver, 1, 4),
        new Panel(0.12, 0.88, 0.04, 0.17, White, 3, 0),
      };
      c = Panels(c, u, v, panels, 0.02, 0.004, Fbm(u * 20, v * 40, 15));
      return Wear(c, u * 100, v, 1.2, 17);
    }));
    var legSide = Painted(Paint(64, 256, (u, v) => {
      var c = Shade(White, 0.95 + Fbm(u * 4, v * 16, 18) * 0.08);
      if (Math.Abs(u - 0.5) < 0.04 && v > 0.1 && v < 0.9) c = Shade(c, 0.85);
      return Wear(c, u * 60, v, 1.4, 19);
    }));
    var footSide = Painted(Paint(256, 96, (u, v) => {
      var c = Shade(White, 0.94 + Fbm(u * 10, v * 4, 22) * 0.08);
      var panels = new List<Panel> { new Panel(0.28, 0.72, 0.2, 0.75, Blue, 1, 3), new Panel(0.06, 0.94, 0.08, 0.92, White, 3, 0) };
      c = Panels(c, u, v, panels, 0.008, 0.02, Fbm(u * 20, v * 8, 23));
      return Wear(c, u * 150, 0.5 + v * 0.5, 2, 24);
    }));
    var footFront = Painted(Paint(128, 64, (u, v) => {
      var c = Shade(White, 0.93 + Fbm(u * 6, v * 3, 25) * 0.08);
      double row = v * 5 - Math.Floor(v * 5);
      if (u > 0.2 && u < 0.8 && v > 0.25 && v < 0.85 && row > 0.4) c = Rgb.FromRgb(40, 40, 44);
      return Wear(c, u * 80, 0.5 + v * 0.5, 2, 26);
    }));
    var footTop = Painted(Paint(64, 64, (u, v) => Wear(Shade(White, 0.92 + Fbm(u * 4, v * 4, 27) * 0.08), u * 60, 0.6 + v * 0.3, 1.5, 28)));
    var under = Flat(Rgb.FromRgb(36, 36, 40), 20, 8);
    var ankle = Metal(Paint(64, 128, (u, v) => {
      var c = Mix(Blue, Shade(Blue, 1.3), Fbm(u * 6, v * 10, 29) * 0.5);
      if (v < 0.12 || v > 0.88) c = Silver;
      return Wear(c, u * 60, v, 1.3, 30);
    }), 120, 30);
    var silver = Metal(Paint(64, 16, (u, v) => Mix(Silver, Rgb.FromRgb(222, 226, 230), Noise(u * 30, v * 2, 31))), 220, 55);
    var rubber = Flat(Rgb.FromRgb(28, 28, 30), 30, 10);
    // O botão redondo do ombro: anel branco, anel azul e o miolo prateado com quatro parafusos.
    var hubCap = Painted(Paint(128, 128, (u, v) => {
      double x = u * 2 - 1, y = v * 2 - 1, r = Math.Sqrt(x * x + y * y), a = Math.Atan2(y, x);
      Rgb c;
      if (r > 0.95) c = Rgb.FromRgb(70, 70, 74);
      else if (r > 0.72) c = White;
      else if (r > 0.69) c = Rgb.FromRgb(60, 60, 64);
      else if (r > 0.45) c = Blue;
      else if (r > 0.42) c = Rgb.FromRgb(60, 60, 64);
      else c = Mix(Silver, Rgb.FromRgb(225, 228, 232), Math.Max(0, -y) * 0.6);
      for (int b = 0; b < 4; b++) {
        double ba = Math.PI / 4 + b * Math.PI / 2, bx = Math.Cos(ba) * 0.3, by = Math.Sin(ba) * 0.3;
        if ((x - bx) * (x - bx) + (y - by) * (y - by) < 0.004) c = Rgb.FromRgb(90, 92, 96);
      }
      return Wear(c, a * 30, 0.5 + r * 0.3, 0.8, 32);
    }));
    var hubSide = Painted(new SolidColorBrush(Shade(White, 0.92)));

    foreach (double side in new[] { 1.0, -1.0 }) {
      // A perna, larga no ombro e afinando até o tornozelo.
      var leg = Taper(0.74, 1.04, 1.27, -0.25, 0.25, 2.98, 1.04, 1.27, -0.42, 0.42);
      var legFaces = new[] { legSide, legOuter, legSide, legSide, under, legSide };
      if (side < 0) { leg = Mirror(leg); legFaces = new[] { legOuter, legSide, legSide, legSide, under, legSide }; }
      droid.Children.Add(Block(leg, legFaces));
      // O ombro.
      droid.Children.Add(Cylinder(new Point3D(side * 1.25, PIVOT_Y, 0), new Point3D(side * 1.34, PIVOT_Y, 0), 0.38, 48, hubSide, hubCap));
      // O tornozelo azul e o pino prateado.
      var cuff = Taper(0.46, 1.07, 1.25, -0.2, 0.2, 0.8, 1.08, 1.24, -0.22, 0.22);
      if (side < 0) cuff = Mirror(cuff);
      droid.Children.Add(Block(cuff, new[] { ankle, ankle, ankle, ankle, ankle, ankle }));
      droid.Children.Add(Cylinder(new Point3D(side * 0.99, 0.6, 0), new Point3D(side * 1.33, 0.6, 0), 0.12, 24, silver, silver));
      // O pé, com as laterais inclinadas, e as rodas embaixo.
      var foot = Taper(0.13, 0.96, 1.38, -0.62, 0.74, 0.5, 1.02, 1.32, -0.34, 0.42);
      var footFaces = new[] { footSide, footSide, footFront, footFront, under, footTop };
      if (side < 0) foot = Mirror(foot);
      droid.Children.Add(Block(foot, footFaces));
      foreach (double z in new[] { -0.42, 0.5 }) {
        droid.Children.Add(Cylinder(new Point3D(side * 1.0, 0.11, z), new Point3D(side * 1.34, 0.11, z), 0.11, 20, rubber, rubber));
      }
    }
  }

  // A perna do meio: a haste presa no corpo (cresce quando ele inclina) e o pezinho, que fica sempre reto.
  void BuildCenterLeg() {
    var strutLook = Painted(Paint(64, 128, (u, v) => {
      var c = Shade(White, 0.92 + Fbm(u * 4, v * 8, 33) * 0.08);
      if (u > 0.3 && u < 0.7 && v > 0.15 && v < 0.85) c = Mix(Blue, Shade(Blue, 1.2), Fbm(u * 10, v * 10, 34) * 0.6);
      return Wear(c, u * 40, 0.5 + v * 0.5, 1.5, 35);
    }));
    strut.Children.Add(Block(Taper(-1, -0.16, 0.16, -0.12, 0.12, 0, -0.18, 0.18, -0.14, 0.14), new[] { strutLook, strutLook, strutLook, strutLook, strutLook, strutLook }));
    var side = Painted(Paint(128, 64, (u, v) => {
      var c = Shade(White, 0.93 + Fbm(u * 8, v * 4, 36) * 0.08);
      var panels = new List<Panel> { new Panel(0.25, 0.75, 0.25, 0.75, Silver, 1, 3) };
      c = Panels(c, u, v, panels, 0.012, 0.02, 0.5);
      return Wear(c, u * 100, 0.5 + v * 0.5, 2, 37);
    }));
    var top = Painted(new SolidColorBrush(Shade(White, 0.9)));
    var under = Flat(Rgb.FromRgb(36, 36, 40), 20, 8);
    centerFoot.Children.Add(Block(Taper(-CENTER_FOOT_H, -0.27, 0.27, -0.44, 0.52, 0, -0.18, 0.18, -0.2, 0.26), new[] { side, side, side, side, under, top }));
    var rubber = Flat(Rgb.FromRgb(28, 28, 30), 30, 10);
    foreach (double z in new[] { -0.28, 0.32 }) {
      centerFoot.Children.Add(Cylinder(new Point3D(-0.2, -CENTER_FOOT_H, z), new Point3D(0.2, -CENTER_FOOT_H, z), 0.08, 18, rubber, rubber));
    }
  }

  // --- a sombra ---

  static MeshGeometry3D GroundQuad(double x0, double x1, double z0, double z1, double y) {
    var mesh = new MeshGeometry3D();
    mesh.Positions.Add(new Point3D(x0, y, z0)); mesh.Positions.Add(new Point3D(x1, y, z0));
    mesh.Positions.Add(new Point3D(x1, y, z1)); mesh.Positions.Add(new Point3D(x0, y, z1));
    mesh.TextureCoordinates.Add(new Point(0, 0)); mesh.TextureCoordinates.Add(new Point(1, 0));
    mesh.TextureCoordinates.Add(new Point(1, 1)); mesh.TextureCoordinates.Add(new Point(0, 1));
    var up = new Vector3D(0, 1, 0);
    for (int i = 0; i < 4; i++) mesh.Normals.Add(up);
    Tri(mesh, 0, 2, 1, up); Tri(mesh, 0, 3, 2, up);
    mesh.Freeze();
    return mesh;
  }

  void BuildShadow() {
    var shade = new RadialGradientBrush();
    shade.GradientStops.Add(new GradientStop(Rgb.FromArgb(140, 0, 0, 0), 0));
    shade.GradientStops.Add(new GradientStop(Rgb.FromArgb(80, 0, 0, 0), 0.45));
    shade.GradientStops.Add(new GradientStop(Rgb.FromArgb(0, 0, 0, 0), 1));
    shade.Freeze();
    var soft = new DiffuseMaterial(shade);
    ground.Children.Add(new GeometryModel3D(GroundQuad(-2.2, 2.2, -1.5, 1.7, 0.01), soft) { BackMaterial = soft });
    var ink = new RadialGradientBrush();
    ink.GradientStops.Add(new GradientStop(Rgb.FromArgb(190, 0, 0, 0), 0));
    ink.GradientStops.Add(new GradientStop(Rgb.FromArgb(0, 0, 0, 0), 1));
    ink.Freeze();
    var dark = new DiffuseMaterial(ink);
    foreach (double side in new[] { 1.0, -1.0 }) {
      ground.Children.Add(new GeometryModel3D(GroundQuad(side * 1.17 - 0.4, side * 1.17 + 0.4, -0.85, 0.95, 0.012), dark) { BackMaterial = dark });
    }
    centerShadowInk.Brush = ink;
    var centerShadow = new GeometryModel3D(GroundQuad(-0.38, 0.38, -0.6, 0.7, 0.013), centerShadowInk) { BackMaterial = centerShadowInk };
    centerShadow.Transform = centerShadowSpot;
    ground.Children.Add(centerShadow);
  }

  // --- humor e luzes ---

  // O droide fica com as cores de verdade; o humor aparece no halo, na luz de contorno e no olho de radar.
  public void SetMood(System.Windows.Media.Color mood) {
    halo.Color = mood;
    glow = mood;
    rim.Color = Mix(Rgb.FromRgb(150, 150, 156), mood, 0.45);
    SetEyes(eyeLevel);
  }

  public void SetEyes(double level) {
    eyeLevel = Math.Max(0, Math.Min(1, level));
    var spot = new RadialGradientBrush();
    var c = glow;
    spot.GradientStops.Add(new GradientStop(Rgb.FromArgb(Clamp(60 + 150 * eyeLevel), c.R, c.G, c.B), 0));
    spot.GradientStops.Add(new GradientStop(Rgb.FromArgb(Clamp(25 + 60 * eyeLevel), c.R, c.G, c.B), 0.45));
    spot.GradientStops.Add(new GradientStop(Rgb.FromArgb(0, c.R, c.G, c.B), 1));
    spot.Freeze();
    eyeGlow.Brush = spot;
  }

  void Blink(double seconds) {
    if (seconds >= nextBlinkAt) {
      // Dormindo, as luzes quase param e ficam apagadas.
      nextBlinkAt = seconds + (tuck > 0.5 ? 0.7 : 0.09 + rng.NextDouble() * 0.06);
      for (int i = 0; i < leds.Count; i++) {
        if (rng.NextDouble() > (tuck > 0.5 ? 0.08 : 0.3)) continue;
        var looks = ledLooks[i];
        int pick = rng.NextDouble() < (tuck > 0.5 ? 0.85 : 0.35) ? looks.Length - 1 : rng.Next(looks.Length - 1);
        if (pick == ledState[i]) continue;
        ledState[i] = pick;
        leds[i].Material = looks[pick];
      }
    }
    if (seconds >= nextPsiAt) {
      nextPsiAt = seconds + 1.2 + rng.NextDouble() * 2.4;
      psiPhase = 1 - psiPhase;
      frontPsi.Material = frontPsiLooks[psiPhase];
      rearPsi.Material = rearPsiLooks[1 - psiPhase];
    }
  }

  // --- um quadro ---

  /// <summary>
  /// Um quadro, com os mesmos parâmetros das aranhas 3D. gait: quanto já rolou (balança no ritmo dele); move: 0
  /// parado a 1 andando; heading: para onde vai na tela, em graus (0 = para cima); elevation: altura da câmera, em
  /// graus; raiseFront: 0 a 1, animado (acenando ou bem perto da tela); tucked: 0 a 1, dormindo; seconds: relógio;
  /// shiver: tremendo (falhou).
  /// </summary>
  public void Update(double gait, double move, double heading, double elevation, double raiseFront, double tucked, double seconds, bool shiver) {
    double dt = lastSeconds < 0 ? 0.05 : Math.Max(0, Math.Min(0.2, seconds - lastSeconds));
    lastSeconds = seconds;
    stride += (move - stride) * 0.12;
    raise += (raiseFront - raise) * 0.12;
    tuck += (tucked - tuck) * 0.06;
    // Rolando, ele fica no modo de três pernas; parado uns segundos, volta a ficar em pé sobre duas.
    if (move > 0.5) lastMoveAt = seconds;
    double tiltGoal = seconds - lastMoveAt < 2.5 && tuck < 0.5 ? 1 : 0;
    tilt += Math.Sign(tiltGoal - tilt) * Math.Min(Math.Abs(tiltGoal - tilt), dt * 0.9);
    double t = tilt * tilt * (3 - 2 * tilt);
    double lean = -TILT_DEG * t;

    double e = elevation * Math.PI / 180, distance = 12.5;
    var target = new Point3D(0, 2.2, 0.15);
    camera.Position = new Point3D(0, target.Y + distance * Math.Sin(e), target.Z - distance * Math.Cos(e));
    camera.LookDirection = target - camera.Position;
    camera.UpDirection = new Vector3D(0, 1, 0);
    groundCamera.Position = camera.Position;
    groundCamera.LookDirection = camera.LookDirection;
    groundCamera.UpDirection = camera.UpDirection;

    // O gingado: rolando, ele balança de um pé para o outro; animado, chacoalha no lugar.
    double cycle = gait * Math.PI;
    double roll = 2.4 * stride * Math.Sin(cycle) + 4.5 * raise * Math.Sin(seconds * 13);
    double jitter = shiver ? (noise.NextDouble() - 0.5) * 0.06 : 0;
    double bob = 0.012 * stride * Math.Abs(Math.Sin(cycle * 2));
    var whole = new Transform3DGroup();
    whole.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), roll), new Point3D(roll > 0 ? -1.17 : 1.17, 0, 0)));
    whole.Children.Add(new TranslateTransform3D(jitter, bob, 0));
    var turn = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -heading));
    whole.Children.Add(turn);
    droid.Transform = whole;
    ground.Transform = turn;

    // O corpo inclina em volta dos ombros; rolando, um tremidinho de leve.
    double shake = 0.5 * stride * Math.Sin(seconds * 23);
    body.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), lean + shake), new Point3D(0, PIVOT_Y, 0));

    // A perna do meio desce até o chão quando ele inclina e sobe para dentro da saia quando ele fica em pé.
    double a = lean * Math.PI / 180;
    double full = (PIVOT_Y - (0.08 + CENTER_FOOT_H)) / Math.Cos(a) - (PIVOT_Y - STRUT_TOP);
    double length = 0.14 + (full - 0.14) * t;
    var strutFrame = new Transform3DGroup();
    strutFrame.Children.Add(new ScaleTransform3D(1, Math.Max(0.02, length), 1));
    strutFrame.Children.Add(new TranslateTransform3D(0, STRUT_TOP, 0));
    strut.Transform = strutFrame;
    double drop = (STRUT_TOP - length) - PIVOT_Y;
    double endY = PIVOT_Y + drop * Math.Cos(a), endZ = drop * Math.Sin(a);
    centerFoot.Transform = new TranslateTransform3D(0, endY, endZ);
    centerShadowSpot.OffsetZ = endZ;
    double lift = Math.Max(0, endY - CENTER_FOOT_H - 0.08);
    var ink = new RadialGradientBrush();
    ink.GradientStops.Add(new GradientStop(Rgb.FromArgb(Clamp(190 * Math.Max(0, 1 - lift * 2.5)), 0, 0, 0), 0));
    ink.GradientStops.Add(new GradientStop(Rgb.FromArgb(0, 0, 0, 0), 1));
    ink.Freeze();
    centerShadowInk.Brush = ink;

    // A cúpula: olha em volta sozinha; rolando, quase sempre para a frente; animado, gira de um lado para o outro.
    if (raise > 0.4) domeGoal = 38 * Math.Sin(seconds * 7.5);
    else if (tuck > 0.5) domeGoal = 0;
    else if (seconds >= nextLookAt) {
      bool isMoving = stride > 0.4;
      nextLookAt = seconds + (isMoving ? 2.5 : 1.4) + rng.NextDouble() * 3.5;
      domeGoal = isMoving ? (rng.NextDouble() < 0.6 ? 0 : (rng.NextDouble() - 0.5) * 90) : (rng.NextDouble() - 0.5) * 200;
    }
    if (shiver) domeGoal += (noise.NextDouble() - 0.5) * 12;
    double gap = domeGoal - domeYaw;
    double speed = (raise > 0.4 ? 420 : 150) * dt;
    domeYaw += Math.Sign(gap) * Math.Min(Math.Abs(gap), Math.Max(speed * Math.Min(1, Math.Abs(gap) / 25), 0.2));
    dome.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), domeYaw));

    Blink(seconds);
  }
}

// O sabre de luz: a lâmina sai de origin e cresce até o alvo; onde ela toca, o ponto derretido e as faíscas.
public class LightSaber {
  public readonly Canvas Element = new Canvas { IsHitTestVisible = false };
  readonly Line glow = new Line(), mid = new Line(), core = new Line();
  readonly Ellipse flare = new Ellipse(), tipGlow = new Ellipse(), molten = new Ellipse(), spill = new Ellipse(), scorch = new Ellipse();
  readonly Line[] sparks = new Line[90];
  readonly double[] sx = new double[90], sy = new double[90], svx = new double[90], svy = new double[90], sBorn = new double[90], sLife = new double[90];
  readonly bool[] alive = new bool[90];
  readonly Brush[] sparkInk = new Brush[4];
  readonly Random rng = new Random();
  double lastMs = -1;
  Color color = Color.FromRgb(215, 119, 87);

  public LightSaber() {
    var hot = new[] { Color.FromArgb(255, 255, 255, 240), Color.FromArgb(240, 255, 230, 140), Color.FromArgb(200, 255, 150, 50), Color.FromArgb(120, 230, 80, 20) };
    for (int i = 0; i < 4; i++) { sparkInk[i] = new SolidColorBrush(hot[i]); sparkInk[i].Freeze(); }
    scorch.Fill = Radial(new[] { Color.FromArgb(120, 20, 10, 6), Color.FromArgb(60, 20, 10, 6), Color.FromArgb(0, 20, 10, 6) });
    foreach (var shape in new Shape[] { scorch, spill, molten }) Element.Children.Add(shape);
    foreach (var line in new[] { glow, mid, core }) {
      line.StrokeStartLineCap = PenLineCap.Round;
      line.StrokeEndLineCap = PenLineCap.Round;
      Element.Children.Add(line);
    }
    glow.StrokeThickness = 20; glow.Effect = new BlurEffect { Radius = 18 };
    mid.StrokeThickness = 8; mid.Effect = new BlurEffect { Radius = 5 };
    core.StrokeThickness = 3.2; core.Effect = new BlurEffect { Radius = 1.2 };
    Element.Children.Add(flare);
    Element.Children.Add(tipGlow);
    for (int i = 0; i < sparks.Length; i++) {
      sparks[i] = new Line { StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Visibility = Visibility.Collapsed };
      Element.Children.Add(sparks[i]);
    }
    SetColor(color);
  }

  static Brush Radial(Color[] stops) {
    var brush = new RadialGradientBrush();
    for (int i = 0; i < stops.Length; i++) brush.GradientStops.Add(new GradientStop(stops[i], (double)i / (stops.Length - 1)));
    brush.Freeze();
    return brush;
  }

  static Color Mix(Color a, Color b, double t) {
    return Color.FromArgb((byte)(a.A + (b.A - a.A) * t), (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
  }

  // A cor da lâmina: o brilho na cor dos seus agentes, bem saturado, e o núcleo quase branco.
  public void SetColor(Color c) {
    color = c;
    var bright = Color.FromRgb((byte)Math.Min(255, c.R * 1.15 + 20), (byte)Math.Min(255, c.G * 1.15 + 20), (byte)Math.Min(255, c.B * 1.15 + 20));
    glow.Stroke = new SolidColorBrush(Color.FromArgb(150, c.R, c.G, c.B));
    mid.Stroke = new SolidColorBrush(Color.FromArgb(235, bright.R, bright.G, bright.B));
    core.Stroke = new SolidColorBrush(Mix(Color.FromArgb(255, 255, 255, 255), Color.FromArgb(255, c.R, c.G, c.B), 0.12));
    flare.Fill = Radial(new[] { Color.FromArgb(255, 255, 255, 255), Color.FromArgb(170, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B) });
    tipGlow.Fill = Radial(new[] { Color.FromArgb(230, 255, 255, 255), Color.FromArgb(120, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B) });
    spill.Fill = Radial(new[] { Color.FromArgb(90, c.R, c.G, c.B), Color.FromArgb(40, c.R, c.G, c.B), Color.FromArgb(0, c.R, c.G, c.B) });
    molten.Fill = Radial(new[] { Color.FromArgb(255, 255, 255, 235), Color.FromArgb(240, 255, 215, 110), Color.FromArgb(210, 255, 120, 30), Color.FromArgb(120, 190, 40, 10), Color.FromArgb(0, 120, 20, 5) });
  }

  public bool IsCalm {
    get { for (int i = 0; i < alive.Length; i++) if (alive[i]) return false; return true; }
  }

  static void Place(Ellipse e, double x, double y, double size) {
    e.Width = size; e.Height = size;
    Canvas.SetLeft(e, x - size / 2); Canvas.SetTop(e, y - size / 2);
  }

  /// <summary>
  /// Um quadro. ms: relógio; (ox, oy): de onde a lâmina sai; (tx, ty): o alvo; reach: 0 a 1, quanto da lâmina
  /// está acesa até o alvo; heat: 0 a 1, o quanto o ponto de corte está quente (faíscas acima de 0,5).
  /// </summary>
  public void Frame(double ms, double ox, double oy, double tx, double ty, double reach, double heat) {
    double dt = lastMs < 0 ? 50 : Math.Max(1, Math.Min(120, ms - lastMs));
    lastMs = ms;
    reach = Math.Max(0, Math.Min(1, reach));
    double ex = ox + (tx - ox) * reach, ey = oy + (ty - oy) * reach;
    // O zumbido: a lâmina tremula de leve, como a de verdade.
    double hum = 0.9 + 0.06 * Math.Sin(ms * 0.11) + 0.04 * Math.Sin(ms * 0.37) + (rng.NextDouble() - 0.5) * 0.06;
    var on = reach > 0.002 ? Visibility.Visible : Visibility.Collapsed;
    foreach (var line in new[] { glow, mid, core }) {
      line.X1 = ox; line.Y1 = oy; line.X2 = ex; line.Y2 = ey;
      line.Visibility = on;
    }
    glow.Opacity = 0.75 * hum; glow.StrokeThickness = 18 + 4 * hum;
    mid.Opacity = 0.95 * hum; mid.StrokeThickness = 7 + 1.5 * hum;
    core.StrokeThickness = 2.8 + 0.6 * hum;
    flare.Visibility = on;
    Place(flare, ox, oy, 22 * hum);
    // A ponta brilha enquanto a lâmina ainda cresce (ou recolhe).
    tipGlow.Visibility = reach > 0.002 && reach < 0.999 ? Visibility.Visible : Visibility.Collapsed;
    Place(tipGlow, ex, ey, 26);
    // O corte: metal derretido que pulsa, a luz que a lâmina espalha em volta e a marca queimada.
    double h = Math.Max(0, Math.Min(1, heat));
    molten.Visibility = h > 0.01 ? Visibility.Visible : Visibility.Collapsed;
    molten.Opacity = Math.Min(1, h * 1.3);
    Place(molten, tx, ty, (16 + 18 * h) * (0.92 + 0.1 * Math.Sin(ms * 0.05) + (rng.NextDouble() - 0.5) * 0.08));
    spill.Visibility = reach > 0.95 ? Visibility.Visible : Visibility.Collapsed;
    spill.Opacity = 0.8 * hum;
    Place(spill, tx, ty, 110);
    scorch.Visibility = h > 0.01 || molten.Opacity > 0 ? Visibility.Visible : Visibility.Collapsed;
    Place(scorch, tx, ty, 46);
    // As faíscas: saem do corte para longe da lâmina, abrem em leque e caem com a gravidade.
    if (h > 0.5) {
      double bx = ox - tx, by = oy - ty, len = Math.Max(1, Math.Sqrt(bx * bx + by * by));
      bx /= len; by /= len;
      int born = 2 + rng.Next(3);
      for (int i = 0; i < sparks.Length && born > 0; i++) {
        if (alive[i]) continue;
        born--;
        double angle = Math.Atan2(by, bx) + (rng.NextDouble() - 0.5) * 2.6;
        double speed = 0.25 + rng.NextDouble() * 0.5;
        alive[i] = true;
        sx[i] = tx; sy[i] = ty;
        svx[i] = Math.Cos(angle) * speed; svy[i] = Math.Sin(angle) * speed - 0.12;
        sBorn[i] = ms; sLife[i] = 220 + rng.NextDouble() * 380;
        sparks[i].Visibility = Visibility.Visible;
      }
    }
    for (int i = 0; i < sparks.Length; i++) {
      if (!alive[i]) continue;
      double age = (ms - sBorn[i]) / sLife[i];
      if (age >= 1) { alive[i] = false; sparks[i].Visibility = Visibility.Collapsed; continue; }
      svy[i] += 0.0014 * dt;
      sx[i] += svx[i] * dt; sy[i] += svy[i] * dt;
      sparks[i].X1 = sx[i]; sparks[i].Y1 = sy[i];
      sparks[i].X2 = sx[i] - svx[i] * 22; sparks[i].Y2 = sy[i] - svy[i] * 22;
      sparks[i].Stroke = sparkInk[Math.Min(3, (int)(age * 4))];
      sparks[i].StrokeThickness = 1.8 * (1 - age * 0.6);
    }
  }
}

// A voz do R2: bipes, assobios, trinados e gorjeios sintetizados na hora (nada gravado), cada fala sorteada,
// devolvida como um WAV na memória para tocar com o SoundPlayer.
public static class R2Voice {
  const int RATE = 22050;

  public static System.IO.MemoryStream Make(int seed) {
    var rng = new Random(seed);
    var samples = new List<double>();
    int syllables = 3 + rng.Next(6);
    double phase = 0;
    for (int s = 0; s < syllables; s++) {
      int kind = rng.Next(4);
      double ms = kind == 3 ? 180 + rng.NextDouble() * 220 : 50 + rng.NextDouble() * 170;
      int n = (int)(RATE * ms / 1000);
      double f0 = 900 + rng.NextDouble() * 2600, f1 = 900 + rng.NextDouble() * 2600;
      double other = 1200 + rng.NextDouble() * 2200, rate = 22 + rng.NextDouble() * 26, depth = 250 + rng.NextDouble() * 500;
      double hop = 0.014 + rng.NextDouble() * 0.012;
      for (int i = 0; i < n; i++) {
        double t = (double)i / RATE, k = (double)i / n, f;
        switch (kind) {
          case 0: f = f0 * Math.Pow(f1 / f0, k); break;                                    // um bipe que sobe ou desce
          case 1: f = (f0 + f1) / 2 + depth * Math.Sin(2 * Math.PI * rate * t); break;       // gorjeio
          case 2: f = Math.Floor(t / hop) % 2 == 0 ? f0 : other; break;                      // trinado de dois tons
          default: f = f0 * 0.6 + (f1 - f0 * 0.6) * Math.Sin(Math.PI * k) * 0.5 + 40 * Math.Sin(2 * Math.PI * 6 * t); break; // assobio
        }
        phase += 2 * Math.PI * f / RATE;
        // Um pouco de harmônico deixa o som eletrônico, como o dele, sem ficar áspero; entrada e saída macias para não
        // estalar. Bem baixinho (uns 17 dB abaixo do primeiro teste), para não tirar a concentração de ninguém.
        double wave = Math.Sin(phase) + 0.18 * Math.Sin(2 * phase);
        double edge = Math.Min(1, Math.Min(i, n - 1 - i) / (RATE * 0.006));
        samples.Add(wave * edge);
      }
      int gap = (int)(RATE * (0.015 + rng.NextDouble() * 0.06));
      for (int i = 0; i < gap; i++) samples.Add(0);
    }
    var stream = new System.IO.MemoryStream();
    var w = new System.IO.BinaryWriter(stream);
    int count = samples.Count;
    w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + count * 2);
    w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
    w.Write(RATE); w.Write(RATE * 2); w.Write((short)2); w.Write((short)16);
    w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(count * 2);
    foreach (var v in samples) w.Write((short)(Math.Max(-1, Math.Min(1, v * 0.022)) * 32767));
    w.Flush();
    stream.Position = 0;
    return stream;
  }
}
