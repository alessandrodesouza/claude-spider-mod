// A aranha 3D: um modelo de verdade (corpo em duas partes, olhos, quelíceras, palpos e oito patas com pelos),
// iluminado como num estúdio e desenhado pela placa de vídeo (WPF Viewport3D). As patas seguem a marcha das
// aranhas (quatro no chão, quatro no ar, alternando) e cada uma acha o joelho por cinemática inversa, com o pé
// preso no chão enquanto o corpo avança. A tela só diz para onde ela olha, quanto anda e a pose.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

public class Spider3D {
  // Duas camadas com a mesma câmera: o chão (a sombra) atrás e a aranha na frente, com o halo da luz das patas.
  public readonly Grid View = new Grid();
  readonly Viewport3D groundView = new Viewport3D();
  readonly Viewport3D spiderView = new Viewport3D();
  readonly PerspectiveCamera camera = new PerspectiveCamera();
  readonly PerspectiveCamera groundCamera = new PerspectiveCamera();
  readonly Model3DGroup ground = new Model3DGroup();
  readonly System.Windows.Media.Effects.DropShadowEffect halo = new System.Windows.Media.Effects.DropShadowEffect { ShadowDepth = 0, BlurRadius = 12, Opacity = 0.5 };
  readonly Model3DGroup spider = new Model3DGroup();
  readonly Model3DGroup body = new Model3DGroup();
  readonly Model3DGroup[,] legParts = new Model3DGroup[8, 3];
  readonly GeometryModel3D[,] joints = new GeometryModel3D[8, 2];
  readonly Model3DGroup[,] palps = new Model3DGroup[2, 2];
  readonly TranslateTransform3D[] footSpots = new TranslateTransform3D[8];
  readonly GeometryModel3D[] footShadows = new GeometryModel3D[8];
  DiffuseMaterial footInk;
  readonly DirectionalLight rim = new DirectionalLight(Color.FromRgb(140, 140, 150), new Vector3D(0, -0.35, 1));
  // A pele de cada parte: a textura é refeita na cor do humor, com o mesmo desenho realista.
  readonly DiffuseMaterial abdomenSkin = new DiffuseMaterial();
  readonly DiffuseMaterial carapaceSkin = new DiffuseMaterial();
  readonly DiffuseMaterial legSkin = new DiffuseMaterial();
  readonly DiffuseMaterial jointSkin = new DiffuseMaterial();
  readonly DiffuseMaterial hairSkin = new DiffuseMaterial();
  readonly EmissiveMaterial eyeGlow = new EmissiveMaterial();
  // As patas acendem na cor do humor, como luz por dentro da quitina.
  readonly EmissiveMaterial legGlow = new EmissiveMaterial();
  readonly EmissiveMaterial jointGlow = new EmissiveMaterial();
  Color glow;
  readonly Point3D[] hips = new Point3D[8];
  readonly double[] femur = { 1.30, 1.15, 1.10, 1.35 };
  readonly double[] shin = { 1.70, 1.45, 1.40, 1.75 };
  readonly double[] restAngle = { 40, 80, 112, 150 };
  readonly double[] restReach = { 2.05, 1.75, 1.70, 2.05 };
  readonly double[] hipZ = { 0.74, 0.56, 0.38, 0.20 };
  double stride, raise, tuck;
  static readonly Random noise = new Random(11);

  const double HEIGHT = 0.62;

  public Spider3D() {
    camera.FieldOfView = 34;
    groundCamera.FieldOfView = 34;
    spiderView.Camera = camera;
    groundView.Camera = groundCamera;
    View.IsHitTestVisible = false;
    View.Children.Add(groundView);
    View.Children.Add(spiderView);
    spiderView.Effect = halo;
    var floor = new Model3DGroup();
    floor.Children.Add(new AmbientLight(Colors.White));
    floor.Children.Add(ground);
    groundView.Children.Add(new ModelVisual3D { Content = floor });
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(58, 52, 46)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(236, 224, 205), new Vector3D(0.35, -0.85, 0.45)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(70, 92, 120), new Vector3D(-0.3, -0.25, -1.0)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(62, 54, 48), new Vector3D(-0.6, -0.3, 0.25)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(34, 30, 28), new Vector3D(0, 1, 0.2)));
    world.Children.Add(rim);
    world.Children.Add(spider);
    spiderView.Children.Add(new ModelVisual3D { Content = world });
    BuildShadow();
    spider.Children.Add(body);
    BuildBody();
    BuildLegs();
    SetMood(Color.FromRgb(215, 119, 87));
    Update(0, 0, 0, 55, 0, 0, 0, false);
  }

  // --- materiais e texturas ---

  static Material Chitin(Brush diffuse, byte shine, double power) {
    var group = new MaterialGroup();
    group.Children.Add(new DiffuseMaterial(diffuse));
    group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(shine, shine, shine)), power));
    return group;
  }

  // Uma textura feita aqui mesmo: f(u, v) diz a cor de cada ponto; o ruído faz as vezes dos pelos finos.
  static ImageBrush Texture(int width, int height, Func<double, double, Color> paint, int grain) {
    var pixels = new byte[width * height * 4];
    for (int y = 0; y < height; y++) {
      for (int x = 0; x < width; x++) {
        var c = paint((x + 0.5) / width, (y + 0.5) / height);
        int n = noise.Next(-grain, grain + 1);
        int i = (y * width + x) * 4;
        pixels[i] = Clamp(c.B + n); pixels[i + 1] = Clamp(c.G + n); pixels[i + 2] = Clamp(c.R + n); pixels[i + 3] = 255;
      }
    }
    var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
    bitmap.Freeze();
    var brush = new ImageBrush(bitmap) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1) };
    brush.Freeze();
    return brush;
  }

  static byte Clamp(int v) { return (byte)Math.Max(0, Math.Min(255, v)); }

  static Color Mix(Color a, Color b, double t) {
    return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
  }

  // O corpo é sempre preto lustroso com manchas vermelhas (como uma viúva-negra); a cor do humor fica na luz das
  // patas, mais forte nos anéis, e no brilho dos olhos.
  public void SetMood(Color mood) {
    if (abdomenSkin.Brush == null) PaintBody();
    // Realista: patas de quitina preta; o humor só acende de leve os anéis nas pontas de cada segmento.
    legGlow.Brush = Texture(8, 64, (u, v) => {
      if (v < 0.05 || v > 0.95) return Mix(mood, Colors.Black, 0.55);
      return Mix(mood, Colors.Black, 0.94);
    }, 2);
    jointGlow.Brush = new SolidColorBrush(Mix(mood, Colors.Black, 0.88));
    rim.Color = Mix(Color.FromRgb(140, 138, 134), mood, 0.4);
    halo.Color = mood;
    glow = mood;
    SetEyes(1);
  }

  void PaintBody() {
    var black = Color.FromRgb(16, 14, 14);
    var soot = Color.FromRgb(34, 30, 30);
    var red = Color.FromRgb(168, 24, 18);
    var deep = Color.FromRgb(96, 12, 10);
    abdomenSkin.Brush = Texture(256, 128, (u, v) => {
      double dorsal = Math.Abs(u - 0.25);
      if (dorsal > 0.5) dorsal = 1 - dorsal;
      double belly = Math.Abs(u - 0.75);
      // A ampulheta vermelha na barriga.
      double waist = Math.Abs(v - 0.55);
      if (belly < 0.04 + waist * 0.25 && waist < 0.18) return red;
      // Uma fileira de manchas no dorso, maiores no meio, e respingos nos lados.
      for (int i = 0; i < 5; i++) {
        double cv = 0.22 + i * 0.15, r = 0.035 + 0.02 * Math.Sin(i * 0.9 + 0.6);
        double dv = (v - cv) / r, du = dorsal / (r * 0.9);
        if (dv * dv + du * du < 1) return Mix(red, deep, Math.Sqrt(dv * dv + du * du) * 0.6);
      }
      double side = Math.Abs(dorsal - 0.3);
      if (side < 0.025 && Math.Sin(v * 40) > 0.4 && v > 0.3 && v < 0.85) return deep;
      return Mix(black, soot, Math.Max(0, 1 - dorsal * 3) * 0.5);
    }, 8);
    carapaceSkin.Brush = Texture(128, 64, (u, v) => {
      double dorsal = Math.Abs(u - 0.25);
      if (dorsal > 0.5) dorsal = 1 - dorsal;
      if (dorsal < 0.025 && v > 0.32 && v < 0.5) return deep;
      double ray = Math.Abs(Math.Sin(u * Math.PI * 14));
      return Mix(soot, black, ray * 0.7);
    }, 6);
    legSkin.Brush = new SolidColorBrush(black);
    jointSkin.Brush = new SolidColorBrush(Color.FromRgb(10, 9, 9));
    var hair = new LinearGradientBrush(black, Color.FromRgb(70, 62, 60), new Point(0, 0), new Point(0, 1));
    hair.Freeze();
    hairSkin.Brush = hair;
  }

  // O brilho dos olhos, de 0 (apagados) a 1; a tela pisca com ele quando espera você.
  public void SetEyes(double level) {
    var c = glow;
    c.A = (byte)(20 + 80 * Math.Max(0, Math.Min(1, level)));
    eyeGlow.Brush = new SolidColorBrush(c);
  }

  // --- malhas ---

  // Elipsoide com o eixo polar em Z (frente), para as texturas correrem de frente para trás.
  static MeshGeometry3D Ellipsoid(double rx, double ry, double rz, int slices, int stacks) {
    var mesh = new MeshGeometry3D();
    for (int s = 0; s <= stacks; s++) {
      double phi = Math.PI * s / stacks;
      for (int t = 0; t <= slices; t++) {
        double theta = 2 * Math.PI * t / slices;
        double x = Math.Sin(phi) * Math.Cos(theta), y = Math.Sin(phi) * Math.Sin(theta), z = Math.Cos(phi);
        mesh.Positions.Add(new Point3D(rx * x, ry * y, rz * z));
        mesh.Normals.Add(new Vector3D(x / rx, y / ry, z / rz));
        mesh.TextureCoordinates.Add(new Point((double)t / slices, (double)s / stacks));
      }
    }
    for (int s = 0; s < stacks; s++) {
      for (int t = 0; t < slices; t++) {
        int a = s * (slices + 1) + t, b = a + slices + 1;
        mesh.TriangleIndices.Add(a); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(a + 1);
        mesh.TriangleIndices.Add(a + 1); mesh.TriangleIndices.Add(b); mesh.TriangleIndices.Add(b + 1);
      }
    }
    mesh.Freeze();
    return mesh;
  }

  // Um segmento de pata: tronco de cone ao longo de +Y, de 0 a 1, afinando da base à ponta.
  // Com vários anéis: estufa um pouco no meio e estreita nas pontas, como um segmento de quitina de verdade.
  static MeshGeometry3D Segment(double r0, double r1, int slices) {
    var mesh = new MeshGeometry3D();
    slices = Math.Max(slices * 2, 20);
    const int rings = 8;
    for (int j = 0; j <= rings; j++) {
      double y = (double)j / rings;
      double cap = Math.Sqrt(Math.Max(0, 1 - Math.Pow(Math.Abs(y - 0.5) * 2, 8)));
      double r = (r0 + (r1 - r0) * y) * (1 + 0.08 * Math.Sin(Math.PI * y)) * (0.7 + 0.3 * cap);
      for (int t = 0; t <= slices; t++) {
        double theta = 2 * Math.PI * t / slices;
        mesh.Positions.Add(new Point3D(r * Math.Cos(theta), y, r * Math.Sin(theta)));
        mesh.Normals.Add(new Vector3D(Math.Cos(theta), (r0 - r1) * 0.5, Math.Sin(theta)));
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

  // Pelos: triângulos finos que nascem na superfície, apontam para fora e se deitam para trás (ou para a ponta).
  static MeshGeometry3D Bristles(int count, Func<Random, Point3D[]> place, double length, double width) {
    var mesh = new MeshGeometry3D();
    var rng = new Random(count * 7 + 3);
    for (int i = 0; i < count; i++) {
      var spot = place(rng);
      Point3D root = spot[0];
      var outward = (Vector3D)spot[1];
      var lean = (Vector3D)spot[2];
      outward.Normalize();
      var side = Vector3D.CrossProduct(outward, lean);
      if (side.LengthSquared < 1e-6) side = new Vector3D(1, 0, 0);
      side.Normalize();
      double size = length * (0.6 + rng.NextDouble() * 0.8);
      // Curvo: sai da pele e se deita no meio do caminho.
      var mid = root + (outward * 0.6 + lean * 0.5) * size * 0.5;
      var tip = mid + (outward * 0.2 + lean * 1.05) * size * 0.5;
      int n = mesh.Positions.Count;
      mesh.Positions.Add(root - side * width);
      mesh.Positions.Add(root + side * width);
      mesh.Positions.Add(mid - side * width * 0.55);
      mesh.Positions.Add(mid + side * width * 0.55);
      mesh.Positions.Add(tip);
      mesh.TextureCoordinates.Add(new Point(0, 0));
      mesh.TextureCoordinates.Add(new Point(1, 0));
      mesh.TextureCoordinates.Add(new Point(0, 0.5));
      mesh.TextureCoordinates.Add(new Point(1, 0.5));
      mesh.TextureCoordinates.Add(new Point(0.5, 1));
      mesh.TriangleIndices.Add(n); mesh.TriangleIndices.Add(n + 1); mesh.TriangleIndices.Add(n + 3);
      mesh.TriangleIndices.Add(n); mesh.TriangleIndices.Add(n + 3); mesh.TriangleIndices.Add(n + 2);
      mesh.TriangleIndices.Add(n + 2); mesh.TriangleIndices.Add(n + 3); mesh.TriangleIndices.Add(n + 4);
    }
    mesh.Freeze();
    return mesh;
  }

  // Uma pele que muda de cor (o DiffuseMaterial é trocado no humor) com o brilho da quitina por cima.
  static Material Skin(DiffuseMaterial diffuse, byte shine, double power) {
    var group = new MaterialGroup();
    group.Children.Add(diffuse);
    group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(shine, shine, shine)), power));
    return group;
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

  // Pelos espalhados num elipsoide, deitados para trás (-Z), só na metade de cima e dos lados.
  static Func<Random, Point3D[]> OnEllipsoid(double rx, double ry, double rz) {
    return rng => {
      double phi = Math.Acos(1 - 2 * rng.NextDouble());
      double theta = rng.NextDouble() * Math.PI * 1.15 - 0.075 * Math.PI;
      double x = Math.Sin(phi) * Math.Cos(theta), y = Math.Sin(phi) * Math.Sin(theta), z = Math.Cos(phi);
      return new[] { new Point3D(rx * x, ry * y, rz * z), new Point3D(x / rx, y / ry, z / rz), new Point3D(0, -0.15, -1) };
    };
  }

  void BuildShadow() {
    var mesh = new MeshGeometry3D();
    double w = 2.9, front = 2.9, back = -3.1;
    mesh.Positions.Add(new Point3D(-w, 0.01, back)); mesh.Positions.Add(new Point3D(w, 0.01, back));
    mesh.Positions.Add(new Point3D(w, 0.01, front)); mesh.Positions.Add(new Point3D(-w, 0.01, front));
    mesh.TextureCoordinates.Add(new Point(0, 0)); mesh.TextureCoordinates.Add(new Point(1, 0));
    mesh.TextureCoordinates.Add(new Point(1, 1)); mesh.TextureCoordinates.Add(new Point(0, 1));
    mesh.TriangleIndices.Add(0); mesh.TriangleIndices.Add(2); mesh.TriangleIndices.Add(1);
    mesh.TriangleIndices.Add(0); mesh.TriangleIndices.Add(3); mesh.TriangleIndices.Add(2);
    var shade = new RadialGradientBrush();
    shade.GradientStops.Add(new GradientStop(Color.FromArgb(120, 0, 0, 0), 0));
    shade.GradientStops.Add(new GradientStop(Color.FromArgb(70, 0, 0, 0), 0.45));
    shade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
    shade.Freeze();
    ground.Children.Add(Model(mesh, new DiffuseMaterial(shade), true));
    // Uma sombrinha de contato sob cada pé, que some quando o pé sobe.
    var dot = new MeshGeometry3D();
    double r = 0.16;
    dot.Positions.Add(new Point3D(-r, 0.012, -r)); dot.Positions.Add(new Point3D(r, 0.012, -r));
    dot.Positions.Add(new Point3D(r, 0.012, r)); dot.Positions.Add(new Point3D(-r, 0.012, r));
    dot.TextureCoordinates.Add(new Point(0, 0)); dot.TextureCoordinates.Add(new Point(1, 0));
    dot.TextureCoordinates.Add(new Point(1, 1)); dot.TextureCoordinates.Add(new Point(0, 1));
    dot.TriangleIndices.Add(0); dot.TriangleIndices.Add(2); dot.TriangleIndices.Add(1);
    dot.TriangleIndices.Add(0); dot.TriangleIndices.Add(3); dot.TriangleIndices.Add(2);
    dot.Freeze();
    var ink = new RadialGradientBrush();
    ink.GradientStops.Add(new GradientStop(Color.FromArgb(160, 0, 0, 0), 0));
    ink.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
    ink.Freeze();
    footInk = new DiffuseMaterial(ink);
    for (int i = 0; i < 8; i++) {
      footSpots[i] = new TranslateTransform3D();
      footShadows[i] = new GeometryModel3D(dot, footInk) { BackMaterial = footInk, Transform = footSpots[i] };
      ground.Children.Add(footShadows[i]);
    }
  }

  void BuildBody() {
    var cephalothorax = Model(Ellipsoid(0.46, 0.27, 0.58, 80, 56), Skin(carapaceSkin, 160, 60), false);
    cephalothorax.Transform = Place(new Vector3D(0, 0, 0.45), -4);
    body.Children.Add(cephalothorax);
    var abdomen = Model(Ellipsoid(0.62, 0.5, 0.86, 96, 72), Skin(abdomenSkin, 200, 70), false);
    abdomen.Transform = Place(new Vector3D(0, 0.14, -0.82), 12);
    body.Children.Add(abdomen);
    var fur = Model(Bristles(7000, OnEllipsoid(0.62, 0.5, 0.86), 0.05, 0.0025), hairSkin, true);
    fur.Transform = Place(new Vector3D(0, 0.14, -0.82), 12);
    body.Children.Add(fur);
    var bristles = Model(Bristles(2400, OnEllipsoid(0.46, 0.27, 0.58), 0.045, 0.0025), hairSkin, true);
    bristles.Transform = Place(new Vector3D(0, 0, 0.45), -4);
    body.Children.Add(bristles);
    var pedicel = Model(Segment(0.12, 0.12, 12), Skin(jointSkin, 60, 20), false);
    pedicel.Transform = Bone(new Point3D(0, 0.02, -0.05), new Point3D(0, 0.06, -0.15));
    body.Children.Add(pedicel);
    var spinneret = Model(Segment(0.07, 0.02, 10), Skin(jointSkin, 50, 20), false);
    spinneret.Transform = Bone(new Point3D(0, 0.02, -1.6), new Point3D(0, -0.02, -1.78));
    body.Children.Add(spinneret);
    // Os olhos: o par da frente grande, os outros menores, em duas fileiras; pretos, molhados, com um brilho da cor do humor.
    var eye = new MaterialGroup();
    eye.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(8, 8, 10))));
    eye.Children.Add(eyeGlow);
    eye.Children.Add(new SpecularMaterial(new SolidColorBrush(Colors.White), 140));
    double[,] eyes = { { 0.075, 0.13, 0.99, 0.062 }, { 0.19, 0.11, 0.92, 0.04 }, { 0.1, 0.21, 0.86, 0.04 }, { 0.23, 0.17, 0.78, 0.045 } };
    for (int e = 0; e < 4; e++) {
      foreach (int side in new[] { -1, 1 }) {
        var ball = Model(Ellipsoid(eyes[e, 3], eyes[e, 3], eyes[e, 3], 24, 16), eye, false);
        ball.Transform = new TranslateTransform3D(side * eyes[e, 0], eyes[e, 1], eyes[e, 2]);
        body.Children.Add(ball);
      }
    }
    // Quelíceras robustas e lustrosas, com as presas recolhidas por baixo.
    var jaw = Skin(jointSkin, 150, 60);
    var fang = Chitin(new SolidColorBrush(Color.FromRgb(20, 14, 10)), 200, 90);
    foreach (int side in new[] { -1, 1 }) {
      var chelicera = Model(Segment(0.1, 0.075, 14), jaw, false);
      chelicera.Transform = Bone(new Point3D(side * 0.11, -0.04, 0.95), new Point3D(side * 0.09, -0.34, 1.1));
      body.Children.Add(chelicera);
      var tooth = Model(Segment(0.03, 0.004, 8), fang, false);
      tooth.Transform = Bone(new Point3D(side * 0.09, -0.34, 1.1), new Point3D(side * 0.02, -0.4, 1.02));
      body.Children.Add(tooth);
    }
  }

  void BuildLegs() {
    var skin = Skin(legSkin, 190, 70);
    ((MaterialGroup)skin).Children.Add(legGlow);
    var hair = hairSkin;
    double[][] radius = { new[] { 0.085, 0.07 }, new[] { 0.068, 0.05 }, new[] { 0.05, 0.022 } };
    var meshes = new MeshGeometry3D[3];
    var hairs = new MeshGeometry3D[3];
    for (int p = 0; p < 3; p++) {
      double r0 = radius[p][0], r1 = radius[p][1];
      meshes[p] = Segment(r0, r1, 12);
      hairs[p] = Bristles(p == 2 ? 220 : 300, rng => {
        double y = rng.NextDouble();
        double theta = rng.NextDouble() * 2 * Math.PI;
        double r = r0 + (r1 - r0) * y;
        return new[] { new Point3D(r * Math.Cos(theta), y, r * Math.Sin(theta)), new Point3D(Math.Cos(theta), 0, Math.Sin(theta)), new Point3D(0, 0.9, 0) };
      }, p == 2 ? 0.06 : 0.08, 0.0025);
    }
    var knee = Ellipsoid(0.085, 0.085, 0.085, 20, 14);
    var ankle = Ellipsoid(0.058, 0.058, 0.058, 18, 12);
    var jointShine = Skin(jointSkin, 120, 40);
    ((MaterialGroup)jointShine).Children.Add(jointGlow);
    for (int i = 0; i < 8; i++) {
      int k = i % 4;
      double side = i < 4 ? 1 : -1;
      hips[i] = new Point3D(side * 0.36, -0.03, hipZ[k] - 0.1);
      for (int p = 0; p < 3; p++) {
        var part = new Model3DGroup();
        part.Children.Add(Model(meshes[p], skin, false));
        part.Children.Add(Model(hairs[p], hair, true));
        legParts[i, p] = part;
        spider.Children.Add(part);
      }
      joints[i, 0] = Model(knee, jointShine, false);
      joints[i, 1] = Model(ankle, jointShine, false);
      spider.Children.Add(joints[i, 0]);
      spider.Children.Add(joints[i, 1]);
    }
    // Os palpos: duas patinhas curtas na frente, que tateiam o chão.
    var palpSkin = Skin(legSkin, 100, 35);
    ((MaterialGroup)palpSkin).Children.Add(legGlow);
    for (int s = 0; s < 2; s++) {
      for (int p = 0; p < 2; p++) {
        var part = new Model3DGroup();
        part.Children.Add(Model(Segment(p == 0 ? 0.055 : 0.045, p == 0 ? 0.045 : 0.03, 10), palpSkin, false));
        part.Children.Add(Model(hairs[2], hair, true));
        palps[s, p] = part;
        body.Children.Add(part);
      }
    }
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

  // O joelho de uma pata de dois ossos entre o quadril e o pé, dobrado para cima e para fora.
  static Point3D Knee(Point3D hip, Point3D foot, double upper, double lower) {
    var reach = foot - hip;
    double d = Math.Max(Math.Abs(upper - lower) + 0.01, Math.Min(upper + lower - 0.01, reach.Length));
    reach.Normalize();
    double cos = (upper * upper + d * d - lower * lower) / (2 * upper * d);
    double sin = Math.Sqrt(Math.Max(0, 1 - cos * cos));
    var up = new Vector3D(0, 1, 0) - reach * reach.Y;
    if (up.LengthSquared < 1e-6) up = new Vector3D(1, 0, 0);
    up.Normalize();
    return hip + (reach * cos + up * sin) * upper;
  }

  /// <summary>
  /// Um quadro. gait: fase da marcha (uma volta por ciclo); move: 0 parada a 1 andando; heading: para onde
  /// olha na tela, em graus (0 = para cima); elevation: altura da câmera, em graus; raiseFront: 0 a 1, patas
  /// da frente erguidas; tucked: 0 a 1, encolhida dormindo; seconds: relógio; shiver: tremendo.
  /// </summary>
  public void Update(double gait, double move, double heading, double elevation, double raiseFront, double tucked, double seconds, bool shiver) {
    stride += (move * 0.95 - stride) * 0.15;
    raise += (raiseFront - raise) * 0.12;
    tuck += (tucked - tuck) * 0.08;
    // A câmera fica sempre "atrás" da tela olhando para baixo; a aranha gira por cima do chão.
    double e = elevation * Math.PI / 180, distance = 11.5;
    var target = new Point3D(0, 0.45 + raise * 0.3, 0.15);
    camera.Position = new Point3D(0, target.Y + distance * Math.Sin(e), target.Z - distance * Math.Cos(e));
    camera.LookDirection = target - camera.Position;
    camera.UpDirection = new Vector3D(0, 1, 0);
    groundCamera.Position = camera.Position;
    groundCamera.LookDirection = camera.LookDirection;
    groundCamera.UpDirection = camera.UpDirection;
    spider.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), -heading));
    ground.Transform = spider.Transform;
    double cycle = gait * 2 * Math.PI;
    double bob = 0.035 * stride * Math.Sin(cycle * 2);
    double breathe = 0.008 * Math.Sin(seconds * 2.4);
    double height = HEIGHT * (1 - 0.5 * tuck) + bob + breathe + raise * 0.12;
    double pitch = -raise * 14 + 2 * stride * Math.Sin(cycle * 2 + 0.6);
    double jitterX = shiver ? (noise.NextDouble() - 0.5) * 0.06 : 0;
    var bodyFrame = new Transform3DGroup();
    bodyFrame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(1, 0, 0), pitch)));
    bodyFrame.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 0, 1), 2.5 * stride * Math.Sin(cycle))));
    bodyFrame.Children.Add(new TranslateTransform3D(jitterX, height, 0));
    body.Transform = bodyFrame;
    for (int i = 0; i < 8; i++) {
      int k = i % 4;
      double side = i < 4 ? 1 : -1;
      var hip = bodyFrame.Transform(hips[i]);
      double angle = restAngle[k] * Math.PI / 180;
      var rest = new Point3D(hip.X + side * Math.Sin(angle) * restReach[k] * (1 - 0.55 * tuck), 0.02 + tuck * 0.18, hip.Z + Math.Cos(angle) * restReach[k] * (1 - 0.6 * tuck));
      // Marcha em tetrápode alternado: 1 e 3 de um lado com 2 e 4 do outro.
      bool isGroupA = (k % 2 == 0) == (side > 0);
      double phase = (gait + (isGroupA ? 0 : 0.5)) % 1.0;
      if (phase < 0) phase += 1;
      const double swing = 0.4;
      double forward, lift;
      if (phase < swing) {
        double t = phase / swing;
        forward = (t - 0.5) * stride;
        lift = Math.Sin(Math.PI * t) * 0.35 * stride;
      } else {
        double t = (phase - swing) / (1 - swing);
        forward = (0.5 - t) * stride;
        lift = 0;
      }
      var foot = new Point3D(rest.X, rest.Y + lift, rest.Z + forward);
      // Parada, as pernas não ficam de pedra: cada uma se ajeita um pouquinho.
      foot.Y += 0.02 * (1 - stride) * Math.Max(0, Math.Sin(seconds * 1.3 + i * 1.7));
      if (k == 0 && raise > 0.01) {
        double wave = Math.Sin(seconds * 5 + side) * 0.25;
        var up = new Point3D(hip.X + side * 0.75, hip.Y + 1.55 + wave, hip.Z + 1.3);
        foot = foot + (up - foot) * raise;
      }
      if (k == 1 && raise > 0.5) {
        var up = new Point3D(hip.X + side * 1.1, hip.Y + 0.8, hip.Z + 1.2);
        foot = foot + (up - foot) * (raise - 0.5);
      }
      footSpots[i].OffsetX = foot.X; footSpots[i].OffsetZ = foot.Z;
      footShadows[i].Material = foot.Y > 0.1 ? null : footInk;
      var knee = Knee(hip, foot, femur[k], shin[k]);
      // A canela dobra um pouco no meio (tíbia e metatarso), para fora.
      var middle = knee + (foot - knee) * 0.52 + new Vector3D(side * 0.06, 0.08, 0);
      legParts[i, 0].Transform = Bone(hip, knee);
      legParts[i, 1].Transform = Bone(knee, middle);
      legParts[i, 2].Transform = Bone(middle, foot);
      joints[i, 0].Transform = new TranslateTransform3D((Vector3D)knee);
      joints[i, 1].Transform = new TranslateTransform3D((Vector3D)middle);
    }
    // Os palpos tateiam o chão na frente da boca.
    for (int s = 0; s < 2; s++) {
      double side = s == 0 ? 1 : -1;
      double feel = Math.Sin(seconds * 3.1 + s * 1.9) * 0.08 + raise * 0.25;
      var root = new Point3D(side * 0.2, -0.08, 0.98);
      var bend = new Point3D(side * 0.3, 0.12 + feel, 1.32);
      var tip = new Point3D(side * 0.24, -height + 0.08 + feel * 1.5, 1.55 + feel);
      palps[s, 0].Transform = Bone(root, bend);
      palps[s, 1].Transform = Bone(bend, tip);
    }
  }
}
