// A nave que passa pela tela toda com o R2-D2, de vez em quando: um Destróier Estelar Imperial visto de baixo,
// como na abertura do filme. Ela entra pelo alto da tela, passando por cima de quem olha, e se afasta para o fundo
// até virar um ponto, com os motores acesos. O casco em cunha com a quilha, a borda grossa, a superestrutura em
// degraus, a torre da ponte com os dois globos, centenas de detalhes miúdos no casco e a textura de chapas,
// desenhados pela placa de vídeo (WPF Viewport3D). A transparência (quase invisível) é da janela que a mostra.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

public class StarShipView {
  public FrameworkElement Element;
  internal Model3DGroup Ship;
  internal PerspectiveCamera Camera;

  // Por onde ela passa, sorteado a cada vez: 0 indo embora por cima da tela (a abertura do filme), 1 vindo do fundo
  // e passando por cima, 2 um trajeto livre: entra por um lado qualquer da tela (até na diagonal), cruza e sai pelo
  // outro, perto ou longe, acima ou abaixo de quem olha (aí se vê o casco de cima), inclinada na curva.
  public int Path;
  internal double Lane, Height, Bank;
  internal Point3D From, To;

  // p de 0 a 1: a passagem inteira.
  public void SetProgress(double p) {
    p = Math.Max(0, Math.Min(1, p));
    var frame = new Transform3DGroup();
    if (Path <= 1) {
      // Perto ela anda rápido na tela e longe, devagar.
      double z, roll;
      if (Path == 0) { z = 7 - (1 - Math.Pow(1 - p, 1.35)) * 40; roll = -4 + 3 * p; }
      else { z = -33 + Math.Pow(p, 1.35) * 42; roll = 2 - 4 * p; frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), 180))); }
      frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), roll)));
      frame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), 3)));
      frame.Children.Add(new TranslateTransform3D(Lane + 0.8 * p, Height, z));
      Ship.Transform = frame;
      return;
    }
    // O nariz aponta para onde ela vai; a inclinação diminui um pouco no caminho, como quem termina a curva.
    var f = To - From; f.Normalize();
    var up = new Vector3D(0, 1, 0);
    var r = Vector3D.CrossProduct(f, up);
    if (r.LengthSquared < 1e-6) r = new Vector3D(1, 0, 0);
    r.Normalize();
    var u = Vector3D.CrossProduct(r, f);
    double bank = Bank * (1 - 0.4 * p) * Math.PI / 180;
    var r2 = r * Math.Cos(bank) + u * Math.Sin(bank);
    var u2 = u * Math.Cos(bank) - r * Math.Sin(bank);
    var at = From + (To - From) * p;
    Ship.Transform = new MatrixTransform3D(new Matrix3D(r2.X, r2.Y, r2.Z, 0, u2.X, u2.Y, u2.Z, 0, -f.X, -f.Y, -f.Z, 0, at.X, at.Y, at.Z, 1));
  }
}

public static class StarShip {
  // As medidas do casco (unidades): 16 de comprimento, do nariz (z = -8) à popa (z = +8).
  const double LENGTH = 16, HALF_W = 5.6, RIDGE = 1.25, KEEL = 0.85, RIM = 0.22;

  static double Hash(int x, int y, int seed) {
    unchecked {
      int h = x * 374761393 + y * 668265263 + seed * 982451653;
      h = (h ^ (h >> 13)) * 1274126177;
      h ^= h >> 16;
      return (h & 0x7fffffff) / (double)int.MaxValue;
    }
  }

  static byte Clamp(double v) { return (byte)Math.Max(0, Math.Min(255, v)); }

  // Chapas do casco: retângulos de tons um pouco diferentes, os filetes entre eles, umas listras e janelinhas.
  static ImageBrush Plating(int size, int seed) {
    var pixels = new byte[size * size * 4];
    for (int y = 0; y < size; y++) {
      for (int x = 0; x < size; x++) {
        double tone = 0;
        bool line = false;
        // Três escalas de chapas, cada uma com a sua grade desencontrada.
        int[] cells = { 8, 22, 60 };
        for (int k = 0; k < 3; k++) {
          double cw = (double)size / cells[k];
          int cx = (int)(x / cw);
          double ch = cw * (0.5 + Hash(cx, 0, seed + k) * 1.2);
          int cy = (int)(y / ch);
          tone += (Hash(cx, cy, seed + 10 + k) - 0.5) * (k == 0 ? 0.1 : 0.06);
          double fx = x - cx * cw, fy = y - cy * ch;
          if (k > 0 && (fx < 1 || fy < 1)) line = true;
        }
        double v = 0.62 + tone;
        if (line) v *= 0.72;
        // Janelinhas acesas, raras.
        if (Hash(x / 2, y / 3, seed + 77) > 0.9985) v = 1.0;
        int i = (y * size + x) * 4;
        byte g = Clamp(v * 235);
        pixels[i] = Clamp(g * 1.03); pixels[i + 1] = g; pixels[i + 2] = Clamp(g * 0.98); pixels[i + 3] = 255;
      }
    }
    var bitmap = BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, size * 4);
    bitmap.Freeze();
    var brush = new ImageBrush(bitmap) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1), TileMode = TileMode.Tile };
    brush.Freeze();
    return brush;
  }

  static Material Hull(Brush brush) {
    var group = new MaterialGroup();
    group.Children.Add(new DiffuseMaterial(brush));
    group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(60, 60, 64)), 18));
    group.Freeze();
    return group;
  }

  // Uma face plana (polígono convexo), virada para longe de inside; a textura vem da posição (x, z) ou (x, y).
  static void Face(MeshGeometry3D mesh, Point3D inside, double texScale, params Point3D[] p) {
    var n = Vector3D.CrossProduct(p[1] - p[0], p[2] - p[0]);
    var mid = new Point3D();
    foreach (var q in p) { mid.X += q.X / p.Length; mid.Y += q.Y / p.Length; mid.Z += q.Z / p.Length; }
    bool flip = Vector3D.DotProduct(n, mid - inside) < 0;
    if (flip) n = -n;
    n.Normalize();
    int start = mesh.Positions.Count;
    bool isFlat = Math.Abs(n.Y) > 0.5;
    foreach (var q in p) {
      mesh.Positions.Add(q);
      mesh.Normals.Add(n);
      mesh.TextureCoordinates.Add(isFlat ? new Point(q.X * texScale, q.Z * texScale) : new Point((q.X + q.Z) * texScale, q.Y * texScale));
    }
    for (int k = 1; k < p.Length - 1; k++) {
      if (flip) { mesh.TriangleIndices.Add(start); mesh.TriangleIndices.Add(start + k + 1); mesh.TriangleIndices.Add(start + k); }
      else { mesh.TriangleIndices.Add(start); mesh.TriangleIndices.Add(start + k); mesh.TriangleIndices.Add(start + k + 1); }
    }
  }

  static void Box(MeshGeometry3D mesh, double x0, double x1, double y0, double y1, double z0, double z1, double texScale) {
    var c = new Point3D((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2);
    Point3D a = new Point3D(x0, y0, z0), b = new Point3D(x1, y0, z0), d = new Point3D(x1, y0, z1), e = new Point3D(x0, y0, z1);
    Point3D f = new Point3D(x0, y1, z0), g = new Point3D(x1, y1, z0), h = new Point3D(x1, y1, z1), i = new Point3D(x0, y1, z1);
    Face(mesh, c, texScale, a, b, d, e); Face(mesh, c, texScale, f, g, h, i);
    Face(mesh, c, texScale, a, b, g, f); Face(mesh, c, texScale, e, d, h, i);
    Face(mesh, c, texScale, a, e, i, f); Face(mesh, c, texScale, b, d, h, g);
  }

  // Onde fica o casco de cima num ponto (x, z): sobe da borda até a crista do meio; a popa é a parte mais alta.
  static double TopAt(double x, double z) {
    double s = (z + LENGTH / 2) / LENGTH, w = HALF_W * s;
    if (w <= 0 || Math.Abs(x) >= w) return 0;
    return RIM * s + (RIDGE - RIM) * s * (1 - Math.Abs(x) / w);
  }

  static double BottomAt(double x, double z) {
    double s = (z + LENGTH / 2) / LENGTH, w = HALF_W * s;
    if (w <= 0 || Math.Abs(x) >= w) return 0;
    return -RIM * s - (KEEL - RIM) * s * (1 - Math.Abs(x) / w);
  }

  // Um ponto fora da tela na direção angle (no plano da tela) e a distance da câmera, com folga para o casco todo.
  static Point3D Edge(double angle, double distance) {
    double reach = 1.15 + 9.0 / distance;
    double x = Math.Cos(angle) * distance * Math.Tan(39 * Math.PI / 180) * reach;
    double y = Math.Sin(angle) * distance * Math.Tan(24.5 * Math.PI / 180) * reach;
    // A câmera olha 17 graus para cima: o meio da tela, nessa distância, fica mais alto.
    double tilt = 0.3;
    return new Point3D(x, distance * Math.Sin(tilt) + y * Math.Cos(tilt), -distance * Math.Cos(tilt) + y * Math.Sin(tilt));
  }

  public static FrameworkElement Build(double width, double height, int seed) { return Create(width, height, seed).Element; }

  public static StarShipView Create(double width, double height, int seed) {
    var rng = new Random(seed);
    var view = new StarShipView();
    var viewport = new Viewport3D { Width = width, Height = height, IsHitTestVisible = false, ClipToBounds = true };
    var camera = new PerspectiveCamera {
      Position = new Point3D(0, 0, 0), LookDirection = new Vector3D(0, Math.Sin(0.3), -Math.Cos(0.3)),
      UpDirection = new Vector3D(0, 1, 0), FieldOfView = 78, NearPlaneDistance = 0.05, FarPlaneDistance = 500,
    };
    viewport.Camera = camera;
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(70, 72, 78)));
    // O sol de lado, batendo de baixo (é a barriga que se vê) e um contraluz frio.
    world.Children.Add(new DirectionalLight(Color.FromRgb(236, 232, 224), new Vector3D(-0.5, 0.75, -0.35)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(70, 84, 110), new Vector3D(0.6, -0.4, 0.5)));
    // Uma luz de cima, para quando ela passa abaixo e se vê o casco de cima.
    world.Children.Add(new DirectionalLight(Color.FromRgb(130, 128, 124), new Vector3D(0.3, -0.85, -0.25)));
    var ship = new Model3DGroup();
    world.Children.Add(ship);
    viewport.Children.Add(new ModelVisual3D { Content = world });

    var plating = Hull(Plating(1024, seed));
    var dark = Hull(new SolidColorBrush(Color.FromRgb(90, 92, 98)));

    // O casco: a cunha com a crista em cima, a quilha embaixo e a borda grossa dos lados; a popa é plana.
    var hull = new MeshGeometry3D();
    var nose = new Point3D(0, 0, -LENGTH / 2);
    double rz = LENGTH / 2;
    var rear = new[] {
      new Point3D(-HALF_W, RIM, rz), new Point3D(0, RIDGE, rz), new Point3D(HALF_W, RIM, rz),
      new Point3D(HALF_W, -RIM, rz), new Point3D(0, -KEEL, rz), new Point3D(-HALF_W, -RIM, rz),
    };
    var inside = new Point3D(0, 0, rz * 0.4);
    for (int k = 0; k < 6; k++) Face(hull, inside, 0.11, nose, rear[k], rear[(k + 1) % 6]);
    Face(hull, inside, 0.11, rear);
    hull.Freeze();
    ship.Children.Add(new GeometryModel3D(hull, plating));

    // A superestrutura em degraus na popa e a torre da ponte com os dois globos.
    var decks = new MeshGeometry3D();
    double baseY = TopAt(0, 2.0) - 0.1;
    for (int k = 0; k < 5; k++) {
      double half = 2.5 - 0.42 * k, z0 = 1.6 + 0.95 * k, y0 = baseY + 0.26 * k;
      Box(decks, -half, half, y0, y0 + 0.3, z0, rz - 0.15, 0.4);
      // As janelas e recortes de cada degrau: blocos miúdos na beirada.
      for (int g = 0; g < 14; g++) {
        double gx = (rng.NextDouble() * 2 - 1) * half * 0.95, gw = 0.05 + rng.NextDouble() * 0.18;
        Box(decks, gx - gw, gx + gw, y0 + 0.3, y0 + 0.3 + 0.03 + rng.NextDouble() * 0.08, z0 + rng.NextDouble() * 0.4, z0 + 0.45 + rng.NextDouble() * 1.4, 0.4);
      }
    }
    double towerY = baseY + 0.26 * 5 + 0.04;
    Box(decks, -0.28, 0.28, towerY, towerY + 0.9, 6.3, 7.1, 0.4);
    Box(decks, -1.5, 1.5, towerY + 0.9, towerY + 1.25, 6.15, 7.15, 0.4);
    Box(decks, -0.9, 0.9, towerY + 1.25, towerY + 1.4, 6.3, 7.0, 0.4);
    foreach (double gx in new[] { -0.95, 0.95 }) Box(decks, gx - 0.05, gx + 0.05, towerY + 1.4, towerY + 1.62, 6.62, 6.72, 0.4);
    decks.Freeze();
    ship.Children.Add(new GeometryModel3D(decks, plating));
    foreach (double gx in new[] { -0.95, 0.95 }) {
      var globe = new MeshGeometry3D();
      var c = new Point3D(gx, towerY + 1.85, 6.67);
      const int n = 18;
      for (int a = 0; a <= n; a++) {
        for (int b = 0; b <= n; b++) {
          double th = Math.PI * a / n, ph = 2 * Math.PI * b / n;
          var dir = new Vector3D(Math.Sin(th) * Math.Cos(ph), Math.Cos(th), Math.Sin(th) * Math.Sin(ph));
          globe.Positions.Add(c + dir * 0.3); globe.Normals.Add(dir); globe.TextureCoordinates.Add(new Point((double)b / n, (double)a / n));
        }
      }
      for (int a = 0; a < n; a++) {
        for (int b = 0; b < n; b++) {
          int i0 = a * (n + 1) + b, i1 = i0 + n + 1;
          globe.TriangleIndices.Add(i0); globe.TriangleIndices.Add(i0 + 1); globe.TriangleIndices.Add(i1);
          globe.TriangleIndices.Add(i0 + 1); globe.TriangleIndices.Add(i1 + 1); globe.TriangleIndices.Add(i1);
        }
      }
      globe.Freeze();
      ship.Children.Add(new GeometryModel3D(globe, plating) { BackMaterial = plating });
    }

    // Centenas de detalhes miúdos no casco de cima e de baixo (o que dá a escala de nave gigante), mais densos
    // perto da crista, e a fenda do meio na barriga.
    var greebles = new MeshGeometry3D();
    for (int k = 0; k < 900; k++) {
      double z = -LENGTH / 2 + Math.Sqrt(rng.NextDouble()) * LENGTH * 0.98;
      double s = (z + LENGTH / 2) / LENGTH, w = HALF_W * s;
      double x = (rng.NextDouble() * 2 - 1) * w * Math.Sqrt(rng.NextDouble()) * 0.92;
      double gw = 0.03 + rng.NextDouble() * 0.16, gl = 0.04 + rng.NextDouble() * 0.35, gh = 0.02 + rng.NextDouble() * 0.09;
      if (rng.NextDouble() < 0.55) {
        double y = BottomAt(x, z);
        Box(greebles, x - gw, x + gw, y - gh, y + 0.02, z - gl, z + gl, 0.4);
      } else {
        double y = TopAt(x, z);
        Box(greebles, x - gw, x + gw, y - 0.02, y + gh, z - gl, z + gl, 0.4);
      }
    }
    // A fenda da barriga e a doca de hangar.
    Box(greebles, -0.12, 0.12, BottomAt(0, 0) - 0.06, BottomAt(0, 0) + 0.02, -6.5, 6.5, 0.4);
    Box(greebles, -0.7, 0.7, BottomAt(0, 1.6) - 0.03, BottomAt(0, 1.6) + 0.01, 0.6, 2.6, 0.4);
    greebles.Freeze();
    ship.Children.Add(new GeometryModel3D(greebles, dark));

    // Os motores na popa: três grandes e quatro menores, com o brilho azulado.
    var nozzles = new MeshGeometry3D();
    var flames = new MeshGeometry3D();
    var engines = new[] { new Point3D(-1.6, 0.45, 0), new Point3D(0, 0.55, 0), new Point3D(1.6, 0.45, 0), new Point3D(-2.8, 0.2, 0), new Point3D(2.8, 0.2, 0), new Point3D(-3.7, 0.05, 0), new Point3D(3.7, 0.05, 0) };
    for (int k = 0; k < engines.Length; k++) {
      double r = k < 3 ? 0.62 : (k < 5 ? 0.3 : 0.22);
      var c = engines[k];
      const int n = 24;
      int start = nozzles.Positions.Count;
      for (int t = 0; t <= n; t++) {
        double a = 2 * Math.PI * t / n;
        var dir = new Vector3D(Math.Cos(a), Math.Sin(a), 0);
        nozzles.Positions.Add(new Point3D(c.X + dir.X * r, c.Y + dir.Y * r, rz - 0.05)); nozzles.Normals.Add(dir); nozzles.TextureCoordinates.Add(new Point(0, 0));
        nozzles.Positions.Add(new Point3D(c.X + dir.X * r, c.Y + dir.Y * r, rz + 0.45)); nozzles.Normals.Add(dir); nozzles.TextureCoordinates.Add(new Point(1, 1));
      }
      for (int t = 0; t < n; t++) {
        int i = start + t * 2;
        nozzles.TriangleIndices.Add(i); nozzles.TriangleIndices.Add(i + 2); nozzles.TriangleIndices.Add(i + 1);
        nozzles.TriangleIndices.Add(i + 1); nozzles.TriangleIndices.Add(i + 2); nozzles.TriangleIndices.Add(i + 3);
      }
      int center = flames.Positions.Count;
      flames.Positions.Add(new Point3D(c.X, c.Y, rz + 0.3)); flames.Normals.Add(new Vector3D(0, 0, 1)); flames.TextureCoordinates.Add(new Point(0.5, 0.5));
      for (int t = 0; t <= n; t++) {
        double a = 2 * Math.PI * t / n;
        flames.Positions.Add(new Point3D(c.X + Math.Cos(a) * r * 0.78, c.Y + Math.Sin(a) * r * 0.78, rz + 0.3));
        flames.Normals.Add(new Vector3D(0, 0, 1));
        flames.TextureCoordinates.Add(new Point(0.5 + 0.5 * Math.Cos(a), 0.5 + 0.5 * Math.Sin(a)));
      }
      for (int t = 1; t <= n; t++) { flames.TriangleIndices.Add(center); flames.TriangleIndices.Add(center + t); flames.TriangleIndices.Add(center + t + 1); }
    }
    nozzles.Freeze(); flames.Freeze();
    ship.Children.Add(new GeometryModel3D(nozzles, dark) { BackMaterial = dark });
    var fire = new RadialGradientBrush();
    fire.GradientStops.Add(new GradientStop(Color.FromRgb(255, 255, 255), 0));
    fire.GradientStops.Add(new GradientStop(Color.FromRgb(170, 210, 255), 0.45));
    fire.GradientStops.Add(new GradientStop(Color.FromRgb(60, 110, 230), 1));
    fire.Freeze();
    var glow = new MaterialGroup();
    glow.Children.Add(new DiffuseMaterial(new SolidColorBrush(Colors.Black)));
    glow.Children.Add(new EmissiveMaterial(fire));
    glow.Freeze();
    ship.Children.Add(new GeometryModel3D(flames, glow) { BackMaterial = glow });

    // A passagem original (por cima, indo embora) é a mais comum; às vezes ela vem do fundo; nas outras, um trajeto livre.
    double pick = rng.NextDouble();
    view.Path = pick < 0.3 ? 0 : (pick < 0.42 ? 1 : 2);
    view.Lane = (rng.NextDouble() - 0.5) * 2.4;
    view.Height = 3.2 + rng.NextDouble() * 1.2;
    view.Bank = (rng.NextDouble() - 0.5) * 36;
    // O trajeto livre: entra fora da tela num ângulo qualquer e sai do lado oposto (com um desvio), cada ponta numa
    // distância; perto, ela passa enorme; longe, pequena.
    double theta = rng.NextDouble() * 2 * Math.PI, exit = theta + Math.PI + (rng.NextDouble() - 0.5) * 1.1;
    double dA = 10 + rng.NextDouble() * 30, dB = 10 + rng.NextDouble() * 30;
    if (Math.Max(dA, dB) < 18) dB = 24;
    view.From = Edge(theta, dA);
    view.To = Edge(exit, dB);
    view.Element = viewport;
    view.Ship = ship;
    view.Camera = camera;
    view.SetProgress(0);
    return view;
  }
}
