// A tarântula 3D (aranha3d-2): uma caranguejeira de joelhos vermelhos (Brachypelma hamorii) feita para parecer de
// verdade. Malhas densas com o formato de cada parte (carapaça achatada com a fóvea e o tubérculo dos olhos,
// quelíceras grandes, abdômen de ovo), patas em sete segmentos (coxa, trocânter, fêmur, patela, tíbia, metatarso
// e tarso) com os anéis laranja e creme, e dezenas de milhares de pelos curvos, escuros na raiz e claros na ponta,
// todos desenhados pela placa de vídeo (WPF Viewport3D). Anda como a aranha 3D: quatro patas no chão, quatro no ar,
// e cada pata acha o joelho por cinemática inversa, com o pé preso no chão. A tela diz para onde ela olha, quanto
// anda e a pose; na pose de patas erguidas ela faz a ameaça das caranguejeiras, com as presas abertas.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

public class Tarantula3D {
  public readonly Grid View = new Grid();
  readonly Viewport3D groundView = new Viewport3D();
  readonly Viewport3D bodyView = new Viewport3D();
  readonly PerspectiveCamera camera = new PerspectiveCamera();
  readonly PerspectiveCamera groundCamera = new PerspectiveCamera();
  readonly Model3DGroup ground = new Model3DGroup();
  readonly System.Windows.Media.Effects.DropShadowEffect halo = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = 10, Opacity = 0.42 };
  readonly Model3DGroup spider = new Model3DGroup();
  readonly Model3DGroup body = new Model3DGroup();
  readonly Model3DGroup abdomen = new Model3DGroup();
  readonly Model3DGroup[] fangs = new Model3DGroup[2];
  // Cada pata: coxa, trocânter, fêmur, patela, tíbia, metatarso, tarso; e as juntas entre eles.
  readonly Model3DGroup[,] legParts = new Model3DGroup[8, 7];
  readonly GeometryModel3D[,] joints = new GeometryModel3D[8, 4];
  readonly GeometryModel3D[] footShadows = new GeometryModel3D[10];
  readonly TranslateTransform3D[] footShadowSpots = new TranslateTransform3D[10];
  readonly DiffuseMaterial[] footShadowInk = new DiffuseMaterial[10];
  readonly Model3DGroup[,] palps = new Model3DGroup[2, 3];
  readonly EmissiveMaterial eyeGlow = new EmissiveMaterial();
  readonly DirectionalLight rim = new DirectionalLight(Color.FromRgb(150, 150, 160), new Vector3D(0, -0.35, 1));
  Color glow;
  readonly Point3D[] hips = new Point3D[8];
  readonly double[] femurL = { 0.95, 0.86, 0.80, 1.02 };
  readonly double[] patellaL = { 0.40, 0.36, 0.33, 0.38 };
  readonly double[] tibiaL = { 0.72, 0.60, 0.50, 0.70 };
  readonly double[] metaL = { 0.60, 0.56, 0.62, 0.86 };
  readonly double[] tarsusL = { 0.36, 0.34, 0.32, 0.36 };
  readonly double[] restAngle = { 30, 70, 112, 152 };
  readonly double[] restReach = { 2.55, 2.30, 2.25, 2.65 };
  readonly double[] hipZ = { 0.70, 0.50, 0.30, 0.10 };
  double stride, raise, tuck;
  static readonly Random noise = new Random(29);

  const double HEIGHT = 0.5;
  const double COXA = 0.24, TROCHANTER = 0.13;

  // As cores de uma caranguejeira de joelhos vermelhos.
  static readonly Color Black = Color.FromRgb(20, 16, 14);
  static readonly Color Umber = Color.FromRgb(42, 30, 23);
  static readonly Color Brown = Color.FromRgb(70, 48, 34);
  static readonly Color Orange = Color.FromRgb(222, 96, 34);
  static readonly Color Rust = Color.FromRgb(160, 58, 24);
  static readonly Color Cream = Color.FromRgb(222, 196, 156);
  static readonly Color Ginger = Color.FromRgb(196, 118, 62);
  static readonly Color Tan = Color.FromRgb(190, 136, 84);

  public Tarantula3D() {
    camera.FieldOfView = 34;
    groundCamera.FieldOfView = 34;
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
    // Luz de estúdio: a principal quente de cima, um preenchimento frio, uma de baixo bem fraca (o chão rebatendo)
    // e a de contorno por trás, que acende as pontas dos pelos (é ela que leva a cor do humor).
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(46, 42, 38)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(246, 232, 210), new Vector3D(0.4, -0.85, 0.35)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(86, 104, 130), new Vector3D(-0.5, -0.3, -0.8)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(40, 34, 30), new Vector3D(0, 1, 0.2)));
    world.Children.Add(rim);
    world.Children.Add(spider);
    bodyView.Children.Add(new ModelVisual3D { Content = world });
    BuildShadow();
    spider.Children.Add(body);
    BuildBody();
    BuildLegs();
    BuildPalps();
    SetMood(Color.FromRgb(215, 119, 87));
    Update(0, 0, 0, 55, 0, 0, 0, false);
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

  // Ruído suave que dá a volta em x (período em células), para a textura não ter costura.
  static double Noise(double x, double y, int period, int seed) {
    int xi = (int)Math.Floor(x), yi = (int)Math.Floor(y);
    double fx = x - xi, fy = y - yi;
    fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
    int x0 = ((xi % period) + period) % period, x1 = (x0 + 1) % period;
    double a = Hash(x0, yi, seed), b = Hash(x1, yi, seed), c = Hash(x0, yi + 1, seed), d = Hash(x1, yi + 1, seed);
    return a + (b - a) * fx + (c - a) * fy + (a - b - c + d) * fx * fy;
  }

  static double Fbm(double u, double v, int cells, int seed) {
    double sum = 0, amp = 0.5;
    for (int o = 0; o < 4; o++) {
      sum += amp * Noise(u * cells, v * cells, cells, seed + o * 17);
      cells *= 2; amp *= 0.5;
    }
    return sum;
  }

  static byte Clamp(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }

  static Color Mix(Color a, Color b, double t) {
    t = Math.Max(0, Math.Min(1, t));
    return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
  }

  static Color Shade(Color c, double k) {
    return Color.FromRgb(Clamp(c.R * k), Clamp(c.G * k), Clamp(c.B * k));
  }

  // f(u, v) diz a cor de cada ponto; por cima, um grão fino de pelos curtos (riscos na direção de v).
  static ImageBrush Texture(int width, int height, Func<double, double, Color> paint, double grain) {
    var pixels = new byte[width * height * 4];
    for (int y = 0; y < height; y++) {
      for (int x = 0; x < width; x++) {
        double u = (x + 0.5) / width, v = (y + 0.5) / height;
        var c = paint(u, v);
        double streak = Noise(u * width * 0.5, v * height * 0.06, Math.Max(1, width / 2), 5) - 0.5;
        double k = 1 + grain * (streak * 1.4 + (noise.NextDouble() - 0.5) * 0.6);
        int i = (y * width + x) * 4;
        pixels[i] = Clamp(c.B * k); pixels[i + 1] = Clamp(c.G * k); pixels[i + 2] = Clamp(c.R * k); pixels[i + 3] = 255;
      }
    }
    var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
    bitmap.Freeze();
    var brush = new ImageBrush(bitmap) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) };
    brush.Freeze();
    return brush;
  }

  // Quitina coberta de pelos: quase sem brilho (veludo), só um lustro largo.
  static Material Velvet(Brush diffuse, byte shine, double power) {
    var group = new MaterialGroup();
    group.Children.Add(new DiffuseMaterial(diffuse));
    if (shine > 0) group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(shine, shine, shine)), power));
    group.Freeze();
    return group;
  }

  // Pelo: escuro na raiz, clareando até a ponta; um pouco de luz própria para não sumir no escuro.
  static Material HairMaterial(Color root, Color tip) {
    var brush = new LinearGradientBrush();
    brush.StartPoint = new Point(0, 0); brush.EndPoint = new Point(0, 1);
    brush.GradientStops.Add(new GradientStop(root, 0));
    brush.GradientStops.Add(new GradientStop(Mix(root, tip, 0.55), 0.5));
    brush.GradientStops.Add(new GradientStop(tip, 1));
    brush.Freeze();
    var lift = new LinearGradientBrush();
    lift.StartPoint = new Point(0, 0); lift.EndPoint = new Point(0, 1);
    lift.GradientStops.Add(new GradientStop(Color.FromRgb(0, 0, 0), 0));
    lift.GradientStops.Add(new GradientStop(Shade(tip, 0.12), 1));
    lift.Freeze();
    var group = new MaterialGroup();
    group.Children.Add(new DiffuseMaterial(brush));
    group.Children.Add(new EmissiveMaterial(lift));
    group.Freeze();
    return group;
  }

  // --- malhas ---

  // Uma superfície fechada: f(u, v) dá o ponto (u dá a volta, v vai da frente, em v = 0, até trás). As normais
  // saem das diferenças entre vizinhos, viradas para fora do centro.
  static MeshGeometry3D Surface(Func<double, double, Point3D> f, int nu, int nv, Point3D center) {
    var mesh = new MeshGeometry3D();
    const double e = 1e-3;
    for (int s = 0; s <= nv; s++) {
      double v = (double)s / nv;
      for (int t = 0; t <= nu; t++) {
        double u = (double)t / nu;
        var p = f(u, v);
        Vector3D n;
        double vc = Math.Max(e * 2, Math.Min(1 - e * 2, v));
        var du = f(u + e, vc) - f(u - e, vc);
        var dv = f(u, vc + e) - f(u, vc - e);
        n = Vector3D.CrossProduct(du, dv);
        if (n.LengthSquared < 1e-14 || s == 0 || s == nv) n = p - center;
        if (Vector3D.DotProduct(n, p - center) < 0) n = -n;
        n.Normalize();
        mesh.Positions.Add(p);
        mesh.Normals.Add(n);
        mesh.TextureCoordinates.Add(new Point(u, v));
      }
    }
    for (int s = 0; s < nv; s++) {
      for (int t = 0; t < nu; t++) {
        int a = s * (nu + 1) + t, b = a + nu + 1;
        mesh.TriangleIndices.Add(a); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(a + 1);
        mesh.TriangleIndices.Add(a + 1); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 1);
      }
    }
    mesh.Freeze();
    return mesh;
  }

  // Um ponto do elipsoide de raios (rx, ry, rz) no ângulo u (volta, de +X para +Y) e v (da frente para trás).
  static Vector3D Unit(double u, double v) {
    double phi = Math.PI * v, theta = 2 * Math.PI * u;
    return new Vector3D(Math.Sin(phi) * Math.Cos(theta), Math.Sin(phi) * Math.Sin(theta), Math.Cos(phi));
  }

  // Um segmento de pata ao longo de +Y (de 0 a 1): afina da base à ponta, estufa no meio e fecha nas pontas.
  static MeshGeometry3D Limb(double r0, double r1, double bulge, int slices, int rings) {
    var mesh = new MeshGeometry3D();
    for (int j = 0; j <= rings; j++) {
      double y = (double)j / rings;
      double cap = Math.Sqrt(Math.Max(0, 1 - Math.Pow(Math.Abs(y - 0.5) * 2, 6)));
      double r = (r0 + (r1 - r0) * y) * (1 + bulge * Math.Sin(Math.PI * y)) * (0.55 + 0.45 * cap);
      for (int t = 0; t <= slices; t++) {
        double theta = 2 * Math.PI * t / slices;
        mesh.Positions.Add(new Point3D(r * Math.Cos(theta), y, r * Math.Sin(theta)));
        mesh.Normals.Add(new Vector3D(Math.Cos(theta), (r0 - r1) * 0.4, Math.Sin(theta)));
        mesh.TextureCoordinates.Add(new Point((double)t / slices, y));
      }
    }
    for (int j = 0; j < rings; j++) {
      for (int t = 0; t < slices; t++) {
        int a = j * (slices + 1) + t, b = a + slices + 1;
        mesh.TriangleIndices.Add(a); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(a + 1);
        mesh.TriangleIndices.Add(a + 1); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 1);
      }
    }
    mesh.Freeze();
    return mesh;
  }

  // Um pelo curvo: raiz, meio e ponta (dois triângulos e mais um), afinando; o meio sai da pele e a ponta se deita
  // na direção do pelo e cai um pouco.
  static void AddHair(MeshGeometry3D mesh, Point3D root, Vector3D outward, Vector3D lean, double length, double width, double stand, Random rng, double yScale) {
    outward.Normalize();
    lean = lean - outward * Vector3D.DotProduct(lean, outward);
    if (lean.LengthSquared < 1e-8) lean = Vector3D.CrossProduct(outward, new Vector3D(1, 0, 0));
    lean.Normalize();
    var twist = Vector3D.CrossProduct(outward, lean);
    lean = lean + twist * ((rng.NextDouble() - 0.5) * 0.7);
    lean.Normalize();
    var side = Vector3D.CrossProduct(outward, lean);
    side.Normalize();
    double size = length * (0.55 + rng.NextDouble() * 0.9);
    var first = (outward * stand + lean * (1 - stand * 0.5)) * size * 0.5;
    var second = (outward * stand * 0.35 + lean * 1.1 + new Vector3D(0, -0.25, 0)) * size * 0.5;
    first.Y /= yScale; second.Y /= yScale;
    var mid = root + first;
    var tip = mid + second;
    int n = mesh.Positions.Count;
    mesh.Positions.Add(root - side * width); mesh.Positions.Add(root + side * width);
    mesh.Positions.Add(mid - side * width * 0.55); mesh.Positions.Add(mid + side * width * 0.55);
    mesh.Positions.Add(tip);
    mesh.TextureCoordinates.Add(new Point(0, 0)); mesh.TextureCoordinates.Add(new Point(1, 0));
    mesh.TextureCoordinates.Add(new Point(0, 0.5)); mesh.TextureCoordinates.Add(new Point(1, 0.5));
    mesh.TextureCoordinates.Add(new Point(0.5, 1));
    mesh.TriangleIndices.Add(n); mesh.TriangleIndices.Add(n + 1); mesh.TriangleIndices.Add(n + 3);
    mesh.TriangleIndices.Add(n); mesh.TriangleIndices.Add(n + 3); mesh.TriangleIndices.Add(n + 2);
    mesh.TriangleIndices.Add(n + 2); mesh.TriangleIndices.Add(n + 3); mesh.TriangleIndices.Add(n + 4);
  }

  // Pelos numa superfície: density(u, v) de 0 a 1 diz onde nascem; lean(ponto, normal) para onde se deitam.
  static MeshGeometry3D Pelt(Func<double, double, Point3D> f, Point3D center, int count, Func<double, double, double> density,
      Func<Point3D, Vector3D, Vector3D> lean, double length, double width, double stand, int seed) {
    var mesh = new MeshGeometry3D();
    var rng = new Random(seed);
    int made = 0, tries = 0;
    while (made < count && tries < count * 20) {
      tries++;
      double u = rng.NextDouble();
      double v = Math.Acos(1 - 2 * rng.NextDouble()) / Math.PI;
      if (rng.NextDouble() > density(u, v)) continue;
      var p = f(u, v);
      var du = f(u + 1e-3, v) - f(u - 1e-3, v);
      var dv = f(u, Math.Min(0.999, v + 1e-3)) - f(u, Math.Max(0.001, v - 1e-3));
      var n = Vector3D.CrossProduct(du, dv);
      if (n.LengthSquared < 1e-14) n = p - center;
      if (Vector3D.DotProduct(n, p - center) < 0) n = -n;
      AddHair(mesh, p, n, lean(p, n), length, width, stand, rng, 1);
      made++;
    }
    mesh.Freeze();
    return mesh;
  }

  // Pelos num segmento de pata (de y0 a y1 do comprimento): deitados para a ponta. O osso estica o segmento em Y,
  // então o pelo é encolhido em Y pelo comprimento, para sair do tamanho certo.
  static MeshGeometry3D LimbPelt(double r0, double r1, double bulge, double y0, double y1, int count, double length, double width,
      double stand, double segmentLength, int seed) {
    var mesh = new MeshGeometry3D();
    var rng = new Random(seed);
    for (int i = 0; i < count; i++) {
      double y = y0 + (y1 - y0) * rng.NextDouble();
      double theta = rng.NextDouble() * 2 * Math.PI;
      double r = (r0 + (r1 - r0) * y) * (1 + bulge * Math.Sin(Math.PI * y)) * 0.96;
      var root = new Point3D(r * Math.Cos(theta), y, r * Math.Sin(theta));
      var outward = new Vector3D(Math.Cos(theta), 0, Math.Sin(theta));
      AddHair(mesh, root, outward, new Vector3D(0, 1, 0), length, width, stand, rng, segmentLength);
    }
    mesh.Freeze();
    return mesh;
  }

  static GeometryModel3D Model(MeshGeometry3D mesh, Material front, bool isTwoSided) {
    var model = new GeometryModel3D(mesh, front);
    if (isTwoSided) model.BackMaterial = front;
    return model;
  }

  static Transform3D Place(Vector3D offset, double pitch) {
    var group = new Transform3DGroup();
    group.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), pitch)));
    group.Children.Add(new TranslateTransform3D(offset));
    return group;
  }

  // Um osso de A até B: leva o segmento unitário (+Y) até lá, esticado no comprimento.
  static Transform3D Bone(Point3D a, Point3D b) {
    var axis = b - a;
    double length = axis.Length;
    if (length < 1e-6) return new TranslateTransform3D((Vector3D)a);
    axis /= length;
    var x = Vector3D.CrossProduct(axis, new Vector3D(0, 0, 1));
    if (x.LengthSquared < 1e-4) x = Vector3D.CrossProduct(axis, new Vector3D(1, 0, 0));
    x.Normalize();
    var z = Vector3D.CrossProduct(x, axis);
    var m = new Matrix3D(
      x.X, x.Y, x.Z, 0,
      axis.X * length, axis.Y * length, axis.Z * length, 0,
      z.X, z.Y, z.Z, 0,
      a.X, a.Y, a.Z, 1);
    return new MatrixTransform3D(m);
  }

  // O joelho de dois ossos entre A e B, dobrado para cima.
  static Point3D Knee(Point3D a, Point3D b, double upper, double lower) {
    var reach = b - a;
    double d = Math.Max(Math.Abs(upper - lower) + 0.01, Math.Min(upper + lower - 0.01, reach.Length));
    reach.Normalize();
    double cos = (upper * upper + d * d - lower * lower) / (2 * upper * d);
    double sin = Math.Sqrt(Math.Max(0, 1 - cos * cos));
    var up = new Vector3D(0, 1, 0) - reach * reach.Y;
    if (up.LengthSquared < 1e-6) up = new Vector3D(1, 0, 0);
    up.Normalize();
    return a + (reach * cos + up * sin) * upper;
  }

  static Vector3D UpFrom(Vector3D d) {
    d.Normalize();
    var up = new Vector3D(0, 1, 0) - d * d.Y;
    if (up.LengthSquared < 1e-6) up = new Vector3D(1, 0, 0);
    up.Normalize();
    return up;
  }

  // --- o corpo ---

  // A carapaça: oval achatada, com a parte da cabeça mais alta na frente, a fóvea afundada no meio e a barriga
  // (o esterno) chata.
  static Point3D CarapacePoint(double u, double v) {
    var n = Unit(u, v);
    double x = n.X * 0.56, z = n.Z * 0.64, y = n.Y;
    if (y > 0) {
      double head = 0.07 * Math.Exp(-Math.Pow((z - 0.28) / 0.3, 2));
      double fovea = 0.045 * Math.Exp(-(x * x + (z + 0.02) * (z + 0.02)) / 0.006);
      y = y * 0.2 + head * Math.Sqrt(Math.Max(0, y)) - fovea;
    } else {
      y *= 0.1;
    }
    return new Point3D(x, y, z);
  }

  // O abdômen: um ovo, mais largo atrás, um pouco achatado embaixo.
  static Point3D AbdomenPoint(double u, double v) {
    var n = Unit(u, v);
    double back = 1 + 0.12 * (1 - n.Z) / 2;
    double y = n.Y * 0.5;
    if (y < 0) y *= 0.82;
    return new Point3D(n.X * 0.6 * back, y, n.Z * 0.8);
  }

  // A quelícera: um gomo grande e redondo, que desce na frente da boca.
  static Point3D CheliceraPoint(double u, double v) {
    var n = Unit(u, v);
    double swell = 1 - 0.25 * Math.Pow((1 - n.Z) / 2, 2);
    return new Point3D(n.X * 0.13 * swell, n.Y * 0.15 * swell, n.Z * 0.24);
  }

  void BuildBody() {
    var center = new Point3D(0, 0, 0);
    // Carapaça: preta no meio, com estrias que saem da fóvea, e a borda larga cor de ferrugem com pelos claros.
    var carapaceTex = Texture(512, 256, (u, v) => {
      var p = CarapacePoint(u, v);
      if (p.Y < 0.001) return Shade(Umber, 0.55);
      double edge = Math.Sqrt(p.X * p.X / (0.56 * 0.56) + p.Z * p.Z / (0.64 * 0.64));
      double angle = Math.Atan2(p.X, p.Z + 0.02);
      double rays = Math.Pow(Math.Abs(Math.Cos(angle * 4)), 6) * Math.Max(0, 1 - Math.Abs(edge - 0.55) * 3);
      double mottle = Fbm(u, v, 8, 3);
      var c = Mix(Black, Umber, mottle * 0.8);
      c = Mix(c, Shade(Black, 0.7), rays * 0.7);
      double fovea = Math.Exp(-(p.X * p.X + (p.Z + 0.02) * (p.Z + 0.02)) / 0.004);
      c = Mix(c, Shade(Black, 0.5), fovea);
      c = Mix(c, Mix(Rust, Tan, mottle), Math.Max(0, Math.Min(1, (edge - 0.78) / 0.12)) * 0.9);
      return c;
    }, 0.18);
    var carapace = new Model3DGroup();
    carapace.Children.Add(Model(Surface(CarapacePoint, 96, 64, center), Velvet(carapaceTex, 40, 14), false));
    Func<Point3D, Vector3D, Vector3D> backward = (p, n) => new Vector3D(p.X * 0.6, 0, -1);
    Func<Point3D, Vector3D, Vector3D> outwardFlat = (p, n) => new Vector3D(p.X, 0, p.Z);
    carapace.Children.Add(Model(Pelt(CarapacePoint, center, 5000, (u, v) => {
      var p = CarapacePoint(u, v);
      return p.Y > 0.004 ? 1 : 0;
    }, backward, 0.045, 0.0045, 0.12, 101), HairMaterial(Black, Brown), true));
    carapace.Children.Add(Model(Pelt(CarapacePoint, center, 1800, (u, v) => {
      var p = CarapacePoint(u, v);
      double edge = Math.Sqrt(p.X * p.X / (0.56 * 0.56) + p.Z * p.Z / (0.64 * 0.64));
      return p.Y > -0.005 && edge > 0.8 ? 1 : 0;
    }, outwardFlat, 0.08, 0.005, 0.3, 102), HairMaterial(Rust, Cream), true));
    carapace.Transform = Place(new Vector3D(0, 0.02, 0.42), -3);
    body.Children.Add(carapace);

    // O tubérculo dos olhos, na frente da carapaça, com os oito olhos juntinhos: o par do meio olhando para a
    // frente e para cima, três de cada lado olhando para os lados.
    var mound = Model(Surface((u, v) => {
      var n = Unit(u, v);
      return new Point3D(n.X * 0.085, Math.Max(-0.01, n.Y * 0.05), n.Z * 0.075);
    }, 24, 16, center), Velvet(new SolidColorBrush(Umber), 30, 10), false);
    mound.Transform = new TranslateTransform3D(0, 0.13, 0.82);
    body.Children.Add(mound);
    var eye = new MaterialGroup();
    eye.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(6, 6, 8))));
    eye.Children.Add(eyeGlow);
    eye.Children.Add(new SpecularMaterial(new SolidColorBrush(Colors.White), 160));
    double[,] eyes = { { 0.022, 0.175, 0.86, 0.021 }, { 0.06, 0.16, 0.875, 0.016 }, { 0.068, 0.155, 0.83, 0.013 }, { 0.055, 0.17, 0.80, 0.012 } };
    for (int e = 0; e < 4; e++) {
      foreach (int side in new[] { -1, 1 }) {
        double r = eyes[e, 3];
        var ball = Model(Surface((u, v) => { var n = Unit(u, v); return new Point3D(n.X * r, n.Y * r, n.Z * r); }, 14, 10, center), eye, false);
        ball.Transform = new TranslateTransform3D(side * eyes[e, 0], eyes[e, 1], eyes[e, 2]);
        body.Children.Add(ball);
      }
    }

    // Quelíceras: dois gomos peludos à frente; as presas pretas e lustrosas dobradas por baixo, que se abrem
    // na ameaça.
    var cheliceraTex = Texture(128, 128, (u, v) => Mix(Black, Umber, Fbm(u, v, 6, 9) * 0.9), 0.2);
    var fangMaterial = new MaterialGroup();
    fangMaterial.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(14, 10, 8))));
    fangMaterial.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(230, 220, 210)), 110));
    var fangMesh = Limb(0.032, 0.006, 0.1, 10, 6);
    var cheliceraMesh = Surface(CheliceraPoint, 32, 24, center);
    var cheliceraFur = Pelt(CheliceraPoint, center, 1400, (u, v) => 1, (p, n) => new Vector3D(0, -0.4, 1), 0.06, 0.004, 0.35, 120);
    var cheliceraLong = Pelt(CheliceraPoint, center, 160, (u, v) => v < 0.5 ? 1 : 0, (p, n) => new Vector3D(0, -0.6, 1), 0.13, 0.004, 0.5, 121);
    for (int s = 0; s < 2; s++) {
      double side = s == 0 ? -1 : 1;
      var jaw = new Model3DGroup();
      jaw.Children.Add(Model(cheliceraMesh, Velvet(cheliceraTex, 30, 12), false));
      jaw.Children.Add(Model(cheliceraFur, HairMaterial(Black, Brown), true));
      jaw.Children.Add(Model(cheliceraLong, HairMaterial(Umber, Ginger), true));
      jaw.Transform = Place(new Vector3D(side * 0.13, -0.02, 1.0), 28);
      body.Children.Add(jaw);
      var fang = new Model3DGroup();
      fang.Children.Add(Model(fangMesh, fangMaterial, false));
      fangs[s] = fang;
      body.Children.Add(fang);
    }

    // O pedicelo, a cinturinha entre as duas partes.
    var pedicel = Model(Limb(0.11, 0.1, 0, 12, 4), Velvet(new SolidColorBrush(Black), 20, 10), false);
    pedicel.Transform = Bone(new Point3D(0, 0.04, -0.12), new Point3D(0, 0.1, -0.3));
    body.Children.Add(pedicel);

    // O abdômen: veludo preto-acastanhado e manchado, com pelos curtos densos e os pelos longos ruivos.
    var abdomenTex = Texture(512, 256, (u, v) => {
      var p = AbdomenPoint(u, v);
      double mottle = Fbm(u, v, 10, 21);
      var c = Mix(Black, Umber, 0.25 + mottle * 0.9);
      if (p.Y < 0) c = Shade(c, 0.6 + 0.4 * (1 + p.Y / 0.41));
      return c;
    }, 0.25);
    var abdomenCenter = new Point3D(0, 0, 0);
    abdomen.Children.Add(Model(Surface(AbdomenPoint, 96, 72, abdomenCenter), Velvet(abdomenTex, 30, 10), false));
    Func<Point3D, Vector3D, Vector3D> abdomenLean = (p, n) => new Vector3D(p.X * 0.3, -0.2, -1);
    abdomen.Children.Add(Model(Pelt(AbdomenPoint, abdomenCenter, 14000, (u, v) => 1, abdomenLean, 0.07, 0.0045, 0.2, 201), HairMaterial(Black, Brown), true));
    abdomen.Children.Add(Model(Pelt(AbdomenPoint, abdomenCenter, 5000, (u, v) => 1, abdomenLean, 0.09, 0.004, 0.3, 202), HairMaterial(Umber, Brown), true));
    abdomen.Children.Add(Model(Pelt(AbdomenPoint, abdomenCenter, 1500, (u, v) => {
      var p = AbdomenPoint(u, v);
      return p.Y > -0.15 ? 1 : 0.3;
    }, (p, n) => new Vector3D(p.X * 0.5, 0.1, -1), 0.26, 0.0045, 0.55, 203), HairMaterial(Umber, Ginger), true));
    abdomen.Children.Add(Model(Pelt(AbdomenPoint, abdomenCenter, 260, (u, v) => {
      var p = AbdomenPoint(u, v);
      return p.Y > 0 ? 1 : 0;
    }, (p, n) => new Vector3D(p.X * 0.5, 0.2, -1), 0.34, 0.004, 0.65, 204), HairMaterial(Ginger, Cream), true));
    // As fiandeiras de trás: dois dedinhos de três gomos, apontando para trás e para cima.
    var spinnerMat = Velvet(new SolidColorBrush(Umber), 20, 10);
    var spinnerFur = HairMaterial(Black, Brown);
    foreach (int side in new[] { -1, 1 }) {
      var a = new Point3D(side * 0.07, -0.18, -0.74);
      var b = new Point3D(side * 0.1, -0.12, -0.92);
      var c = new Point3D(side * 0.12, -0.02, -1.04);
      var d = new Point3D(side * 0.13, 0.08, -1.12);
      var points = new[] { a, b, c, d };
      for (int j = 0; j < 3; j++) {
        var part = new Model3DGroup();
        double len = (points[j + 1] - points[j]).Length;
        part.Children.Add(Model(Limb(0.045 - j * 0.01, 0.038 - j * 0.01, 0.1, 10, 4), spinnerMat, false));
        part.Children.Add(Model(LimbPelt(0.045 - j * 0.01, 0.038 - j * 0.01, 0.1, 0, 1, 50, 0.05, 0.003, 0.4, len, 230 + j), spinnerFur, true));
        part.Transform = Bone(points[j], points[j + 1]);
        abdomen.Children.Add(part);
      }
    }
    body.Children.Add(abdomen);
  }

  // --- as patas ---

  // Cada segmento tem a sua pele e os seus pelos: o fêmur preto, a patela laranja (os "joelhos vermelhos"),
  // a tíbia laranja no começo e com um anel creme na ponta, o metatarso com o anel creme, o tarso preto e peludo
  // por baixo (a escópula).
  struct SegmentLook {
    public Material Skin;
    public MeshGeometry3D Mesh;
    public MeshGeometry3D[] Hairs;
    public Material[] HairSkins;
  }

  static Material Banded(Func<double, Color> along, int seed) {
    var tex = Texture(64, 128, (u, v) => {
      double mottle = Fbm(u, v, 4, seed);
      // Em cima um pouco mais claro, como a luz pegando nos pelos.
      double top = 0.85 + 0.25 * Math.Max(0, Math.Sin(2 * Math.PI * u));
      return Shade(Mix(along(v), Shade(along(v), 0.7), mottle * 0.6), top);
    }, 0.22);
    return Velvet(tex, 28, 10);
  }

  SegmentLook Look(int part, double length, int k) {
    double[] r0 = { 0.13, 0.13, 0.135, 0.13, 0.118, 0.092, 0.084 };
    double[] r1 = { 0.13, 0.13, 0.122, 0.12, 0.1, 0.078, 0.07 };
    double[] bulge = { 0.05, 0.08, 0.1, 0.12, 0.08, 0.05, 0.08 };
    var look = new SegmentLook();
    look.Mesh = Limb(r0[part], r1[part], bulge[part], 18, 10);
    int seed = 300 + part * 10 + k;
    double a = r0[part], b = r1[part], g = bulge[part];
    var dark = HairMaterial(Black, Color.FromRgb(104, 86, 72));
    var orange = HairMaterial(Rust, Orange);
    var cream = HairMaterial(Tan, Cream);
    var longDark = HairMaterial(Umber, Color.FromRgb(150, 120, 96));
    int density = (int)(900 * length);
    switch (part) {
      case 3:
        look.Skin = Banded(v => v < 0.08 || v > 0.94 ? Black : Mix(Orange, Rust, Math.Abs(v - 0.5)), seed);
        look.Hairs = new[] { LimbPelt(a, b, g, 0.05, 0.95, density + 120, 0.1, 0.005, 0.32, length, seed), LimbPelt(a, b, g, 0, 1, 90, 0.26, 0.0045, 0.6, length, seed + 1) };
        look.HairSkins = new[] { orange, HairMaterial(Orange, Cream) };
        break;
      case 4:
        look.Skin = Banded(v => v < 0.3 ? Mix(Orange, Black, v / 0.3) : v > 0.88 && v < 0.97 ? Cream : Black, seed);
        look.Hairs = new[] { LimbPelt(a, b, g, 0, 0.3, density / 3 + 40, 0.1, 0.005, 0.32, length, seed), LimbPelt(a, b, g, 0.3, 0.87, density / 2, 0.1, 0.005, 0.32, length, seed + 1),
          LimbPelt(a, b, g, 0.87, 0.98, 60, 0.1, 0.005, 0.32, length, seed + 2), LimbPelt(a, b, g, 0, 1, 130, 0.3, 0.0045, 0.62, length, seed + 3) };
        look.HairSkins = new[] { orange, dark, cream, longDark };
        break;
      case 5:
        look.Skin = Banded(v => v > 0.86 && v < 0.96 ? Cream : Black, seed);
        look.Hairs = new[] { LimbPelt(a, b, g, 0, 0.85, density, 0.095, 0.005, 0.32, length, seed), LimbPelt(a, b, g, 0.85, 0.97, 50, 0.095, 0.005, 0.32, length, seed + 1),
          LimbPelt(a, b, g, 0, 1, 130, 0.3, 0.0045, 0.62, length, seed + 2) };
        look.HairSkins = new[] { dark, cream, longDark };
        break;
      case 6:
        look.Skin = Banded(v => Black, seed);
        look.Hairs = new[] { LimbPelt(a, b, g, 0, 1, density + 80, 0.1, 0.0055, 0.45, length, seed), LimbPelt(a, b, g, 0, 1, 70, 0.22, 0.0045, 0.6, length, seed + 1) };
        look.HairSkins = new[] { dark, longDark };
        break;
      default:
        look.Skin = Banded(v => Mix(Black, Umber, 0.3), seed);
        look.Hairs = new[] { LimbPelt(a, b, g, 0, 1, part == 2 ? density : 160, 0.1, 0.005, 0.32, length, seed),
          LimbPelt(a, b, g, 0, 1, part == 2 ? 160 : 30, 0.3, 0.0045, 0.62, length, seed + 1) };
        look.HairSkins = new[] { dark, longDark };
        break;
    }
    return look;
  }

  void BuildLegs() {
    var knuckle = Velvet(new SolidColorBrush(Shade(Black, 0.8)), 50, 18);
    var knuckleOrange = Velvet(new SolidColorBrush(Rust), 40, 14);
    var kneeMesh = Surface((u, v) => { var n = Unit(u, v); return new Point3D(n.X * 0.125, n.Y * 0.125, n.Z * 0.125); }, 16, 12, new Point3D());
    var smallMesh = Surface((u, v) => { var n = Unit(u, v); return new Point3D(n.X * 0.09, n.Y * 0.09, n.Z * 0.09); }, 14, 10, new Point3D());
    for (int k = 0; k < 4; k++) {
      double[] lengths = { COXA, TROCHANTER, femurL[k], patellaL[k], tibiaL[k], metaL[k], tarsusL[k] };
      var looks = new SegmentLook[7];
      for (int p = 0; p < 7; p++) looks[p] = Look(p, lengths[p], k);
      foreach (int i in new[] { k, k + 4 }) {
        double side = i < 4 ? 1 : -1;
        hips[i] = new Point3D(side * 0.2, -0.08, hipZ[k]);
        for (int p = 0; p < 7; p++) {
          var part = new Model3DGroup();
          part.Children.Add(Model(looks[p].Mesh, looks[p].Skin, false));
          for (int h = 0; h < looks[p].Hairs.Length; h++) part.Children.Add(Model(looks[p].Hairs[h], looks[p].HairSkins[h], true));
          legParts[i, p] = part;
          spider.Children.Add(part);
        }
        joints[i, 0] = Model(kneeMesh, knuckle, false);
        joints[i, 1] = Model(kneeMesh, knuckleOrange, false);
        joints[i, 2] = Model(smallMesh, knuckle, false);
        joints[i, 3] = Model(smallMesh, knuckle, false);
        for (int j = 0; j < 4; j++) spider.Children.Add(joints[i, j]);
      }
    }
  }

  // Os pedipalpos: patinhas curtas e grossas na frente, que tateiam o chão.
  void BuildPalps() {
    double[] lengths = { 0.5, 0.42, 0.3 };
    var looks = new[] { Look(2, lengths[0], 9), Look(4, lengths[1], 9), Look(6, lengths[2], 9) };
    for (int s = 0; s < 2; s++) {
      for (int p = 0; p < 3; p++) {
        var part = new Model3DGroup();
        part.Children.Add(Model(looks[p].Mesh, looks[p].Skin, false));
        for (int h = 0; h < looks[p].Hairs.Length; h++) part.Children.Add(Model(looks[p].Hairs[h], looks[p].HairSkins[h], true));
        part.Transform = new ScaleTransform3D(0.8, 1, 0.8);
        palps[s, p] = part;
        spider.Children.Add(part);
      }
    }
  }

  void BuildShadow() {
    var mesh = new MeshGeometry3D();
    double w = 2.4, front = 2.0, back = -2.6;
    mesh.Positions.Add(new Point3D(-w, 0.01, back)); mesh.Positions.Add(new Point3D(w, 0.01, back));
    mesh.Positions.Add(new Point3D(w, 0.01, front)); mesh.Positions.Add(new Point3D(-w, 0.01, front));
    mesh.TextureCoordinates.Add(new Point(0, 0)); mesh.TextureCoordinates.Add(new Point(1, 0));
    mesh.TextureCoordinates.Add(new Point(1, 1)); mesh.TextureCoordinates.Add(new Point(0, 1));
    mesh.TriangleIndices.Add(0); mesh.TriangleIndices.Add(2); mesh.TriangleIndices.Add(1);
    mesh.TriangleIndices.Add(0); mesh.TriangleIndices.Add(3); mesh.TriangleIndices.Add(2);
    var shade = new RadialGradientBrush();
    shade.GradientStops.Add(new GradientStop(Color.FromArgb(150, 0, 0, 0), 0));
    shade.GradientStops.Add(new GradientStop(Color.FromArgb(90, 0, 0, 0), 0.4));
    shade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
    shade.Freeze();
    ground.Children.Add(Model(mesh, new DiffuseMaterial(shade), true));
    // Uma sombrinha de contato sob cada pé (e sob cada palpo), que some quando o pé sobe.
    var dot = new MeshGeometry3D();
    double r = 0.22;
    dot.Positions.Add(new Point3D(-r, 0.012, -r)); dot.Positions.Add(new Point3D(r, 0.012, -r));
    dot.Positions.Add(new Point3D(r, 0.012, r)); dot.Positions.Add(new Point3D(-r, 0.012, r));
    dot.TextureCoordinates.Add(new Point(0, 0)); dot.TextureCoordinates.Add(new Point(1, 0));
    dot.TextureCoordinates.Add(new Point(1, 1)); dot.TextureCoordinates.Add(new Point(0, 1));
    dot.TriangleIndices.Add(0); dot.TriangleIndices.Add(2); dot.TriangleIndices.Add(1);
    dot.TriangleIndices.Add(0); dot.TriangleIndices.Add(3); dot.TriangleIndices.Add(2);
    dot.Freeze();
    var ink = new RadialGradientBrush();
    ink.GradientStops.Add(new GradientStop(Color.FromArgb(170, 0, 0, 0), 0));
    ink.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
    ink.Freeze();
    for (int i = 0; i < footShadows.Length; i++) {
      footShadowInk[i] = new DiffuseMaterial(ink);
      footShadows[i] = new GeometryModel3D(dot, footShadowInk[i]);
      footShadows[i].BackMaterial = footShadowInk[i];
      footShadowSpots[i] = new TranslateTransform3D();
      footShadows[i].Transform = footShadowSpots[i];
      ground.Children.Add(footShadows[i]);
    }
  }

  // --- humor e olhos ---

  // O bicho fica sempre com as cores de verdade; o humor aparece no halo, na luz de contorno e no brilho dos olhos.
  public void SetMood(Color mood) {
    halo.Color = mood;
    glow = mood;
    rim.Color = Mix(Color.FromRgb(150, 146, 140), mood, 0.45);
    SetEyes(1);
  }

  public void SetEyes(double level) {
    var c = glow;
    c.A = (byte)(30 + 140 * Math.Max(0, Math.Min(1, level)));
    eyeGlow.Brush = new SolidColorBrush(c);
  }

  // --- um quadro ---

  /// <summary>
  /// Um quadro, igual ao da aranha 3D. gait: fase da marcha (uma volta por ciclo); move: 0 parada a 1 andando;
  /// heading: para onde olha na tela, em graus (0 = para cima); elevation: altura da câmera, em graus;
  /// raiseFront: 0 a 1, patas da frente erguidas (a ameaça); tucked: 0 a 1, encolhida; seconds: relógio.
  /// </summary>
  public void Update(double gait, double move, double heading, double elevation, double raiseFront, double tucked, double seconds, bool shiver) {
    stride += (move * 0.85 - stride) * 0.15;
    raise += (raiseFront - raise) * 0.1;
    tuck += (tucked - tuck) * 0.08;
    double e = elevation * Math.PI / 180, distance = 13.0;
    var target = new Point3D(0, 0.5 + raise * 0.35, 0.1);
    camera.Position = new Point3D(0, target.Y + distance * Math.Sin(e), target.Z - distance * Math.Cos(e));
    camera.LookDirection = target - camera.Position;
    camera.UpDirection = new Vector3D(0, 1, 0);
    groundCamera.Position = camera.Position;
    groundCamera.LookDirection = camera.LookDirection;
    groundCamera.UpDirection = camera.UpDirection;
    spider.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -heading));
    ground.Transform = spider.Transform;
    double cycle = gait * 2 * Math.PI;
    // O corpo pesado balança pouco: sobe e desce duas vezes por ciclo e gira de leve de um lado para o outro.
    double bob = 0.025 * stride * Math.Sin(cycle * 2);
    double breathe = 0.006 * Math.Sin(seconds * 1.9);
    double height = HEIGHT * (1 - 0.45 * tuck) + bob + breathe + raise * 0.22;
    double pitch = -raise * 24 + 1.5 * stride * Math.Sin(cycle * 2 + 0.6);
    double jitterX = shiver ? (noise.NextDouble() - 0.5) * 0.05 : 0;
    var bodyFrame = new Transform3DGroup();
    bodyFrame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), pitch)));
    bodyFrame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), 1.6 * stride * Math.Sin(cycle))));
    bodyFrame.Children.Add(new TranslateTransform3D(jitterX, height, 0));
    body.Transform = bodyFrame;
    // O abdômen respira e segue o passo com um atrasinho; na ameaça ele se ergue.
    var belly = new Transform3DGroup();
    double swell = 1 + 0.012 * Math.Sin(seconds * 1.9);
    belly.Children.Add(new ScaleTransform3D(swell, swell, 1));
    belly.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), 10 + raise * 18 + 2.5 * stride * Math.Sin(cycle * 2 - 0.8))));
    belly.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 3 * stride * Math.Sin(cycle - 0.6))));
    belly.Children.Add(new TranslateTransform3D(0, 0.2, -1.02));
    abdomen.Transform = belly;
    // As presas: dobradas por baixo; na ameaça, abertas para a frente.
    for (int s = 0; s < 2; s++) {
      double side = s == 0 ? -1 : 1;
      var root = new Point3D(side * 0.12, -0.24, 1.18);
      var folded = new Point3D(side * 0.04, -0.3, 1.04);
      var open = new Point3D(side * 0.1, -0.5, 1.3);
      var tip = folded + (open - folded) * Math.Max(0, raise - 0.3) / 0.7;
      var bone = new Transform3DGroup();
      bone.Children.Add(Bone(root, tip));
      fangs[s].Transform = bone;
    }
    for (int i = 0; i < 8; i++) {
      int k = i % 4;
      double side = i < 4 ? 1 : -1;
      var hip = bodyFrame.Transform(hips[i]);
      double angle = restAngle[k] * Math.PI / 180;
      var outward = new Vector3D(side * Math.Sin(angle), 0, Math.Cos(angle));
      double reach = restReach[k] * (1 - 0.45 * tuck);
      var rest = new Point3D(hip.X + outward.X * reach, 0.0, hip.Z + outward.Z * reach * (1 - 0.1 * tuck));
      bool isGroupA = (k % 2 == 0) == (side > 0);
      double phase = (gait + (isGroupA ? 0 : 0.5)) % 1.0;
      if (phase < 0) phase += 1;
      const double swing = 0.4;
      double forward, lift;
      if (phase < swing) {
        double t = phase / swing;
        double ease = t * t * (3 - 2 * t);
        forward = (ease - 0.5) * stride;
        lift = Math.Sin(Math.PI * t) * 0.3 * stride;
      } else {
        double t = (phase - swing) / (1 - swing);
        forward = (0.5 - t) * stride;
        lift = 0;
      }
      var foot = new Point3D(rest.X, rest.Y + lift, rest.Z + forward);
      foot.Y += 0.015 * (1 - stride) * Math.Max(0, Math.Sin(seconds * 1.1 + i * 1.7));
      bool isRaised = false;
      // A ameaça: as duas primeiras patas bem erguidas e abertas, as segundas um pouco.
      if (k == 0 && raise > 0.01) {
        double sway = Math.Sin(seconds * 2.2 + side) * 0.12;
        var up = new Point3D(hip.X + side * 1.9, hip.Y + 1.55 + sway, hip.Z + 0.55);
        foot = foot + (up - foot) * raise;
        isRaised = raise > 0.3;
      }
      if (k == 1 && raise > 0.4) {
        var up = new Point3D(hip.X + side * 2.25, hip.Y + 0.45, hip.Z + 0.5);
        foot = foot + (up - foot) * (raise - 0.4) / 0.6 * 0.8;
      }
      // Coxa e trocânter saem do corpo para fora e um pouco para cima.
      var coxaEnd = hip + outward * COXA + new Vector3D(0, 0.03, 0);
      var trochEnd = coxaEnd + outward * TROCHANTER + new Vector3D(0, 0.05, 0);
      // O tarso fica deitado no chão: começa um pouco atrás do pé, na direção do corpo, e mais alto.
      var flat = foot - trochEnd;
      flat.Y = 0;
      if (flat.LengthSquared < 1e-6) flat = outward;
      flat.Normalize();
      var tarsusStart = isRaised
        ? foot - (foot - trochEnd) / (foot - trochEnd).Length * tarsusL[k]
        : foot - flat * tarsusL[k] * 0.88 + new Vector3D(0, tarsusL[k] * 0.42 + lift * 0.2, 0);
      double lower = (patellaL[k] * 0.9 + tibiaL[k] + metaL[k]) * 0.94;
      var knee = Knee(trochEnd, tarsusStart, femurL[k], lower);
      // A patela sai do joelho dobrando para baixo; tíbia e metatarso seguem quase retos até o tarso.
      var down = tarsusStart - knee;
      var bend = UpFrom(down);
      down.Normalize();
      var patellaEnd = knee + (down * Math.Cos(0.42) + bend * Math.Sin(0.42)) * patellaL[k];
      var span = tarsusStart - patellaEnd;
      var spanUp = UpFrom(span);
      var ankle = patellaEnd + span * (tibiaL[k] / (tibiaL[k] + metaL[k])) + spanUp * 0.05;
      var points = new[] { hip, coxaEnd, trochEnd, knee, patellaEnd, ankle, tarsusStart, foot };
      for (int p = 0; p < 7; p++) legParts[i, p].Transform = Bone(points[p], points[p + 1]);
      joints[i, 0].Transform = new TranslateTransform3D((Vector3D)knee);
      joints[i, 1].Transform = new TranslateTransform3D((Vector3D)patellaEnd);
      joints[i, 2].Transform = new TranslateTransform3D((Vector3D)ankle);
      joints[i, 3].Transform = new TranslateTransform3D((Vector3D)tarsusStart);
      footShadowSpots[i].OffsetX = foot.X; footShadowSpots[i].OffsetZ = foot.Z;
      footShadows[i].Material = foot.Y > 0.12 ? null : footShadowInk[i];
    }
    // Os pedipalpos tateiam o chão na frente da boca, alternando.
    for (int s = 0; s < 2; s++) {
      double side = s == 0 ? -1 : 1;
      double feel = Math.Max(0, Math.Sin(seconds * 2.3 + s * 2.6 + cycle)) * 0.12 + raise * 0.5;
      var root = bodyFrame.Transform(new Point3D(side * 0.2, -0.1, 0.9));
      var foot = new Point3D(side * 0.55, feel * 0.6, 1.75 + feel * 0.4 - tuck * 0.4);
      var flat = foot - root; flat.Y = 0; flat.Normalize();
      var tarsusStart = foot - flat * 0.26 + new Vector3D(0, 0.1, 0);
      var knee = Knee(root, tarsusStart, 0.5 * 1.0, 0.42 * 1.0);
      var points = new[] { root, knee, tarsusStart, foot };
      for (int p = 0; p < 3; p++) palps[s, p].Transform = Bone(points[p], points[p + 1]);
      footShadowSpots[8 + s].OffsetX = foot.X; footShadowSpots[8 + s].OffsetZ = foot.Z;
      footShadows[8 + s].Material = feel > 0.08 ? null : footShadowInk[8 + s];
    }
  }
}
