// O mascote 3D: o bonequinho do Claude Code em volume (corpo, braços, quatro perninhas, olhos, nariz e, de costas,
// o bumbum), com cantos arredondados, acabamento de massinha lustrosa e sombra no chão, desenhado pela placa de
// vídeo (WPF Viewport3D). Gira de verdade para os lados e de costas, anda, acena, segura o painel de uso e, vez por
// outra, tropeça e cai de cara: cambaleia, despenca com a gravidade, amassa e quica no chão levantando poeira, fica
// tonto com estrelinhas girando e levanta se sacudindo.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Media3D;

public class Mascot3D {
  public readonly Grid View = new Grid();
  readonly Viewport3D groundView = new Viewport3D();
  readonly Viewport3D bodyView = new Viewport3D();
  readonly PerspectiveCamera camera = new PerspectiveCamera();
  readonly PerspectiveCamera groundCamera = new PerspectiveCamera();
  readonly Model3DGroup ground = new Model3DGroup();
  readonly Model3DGroup figure = new Model3DGroup();
  readonly Model3DGroup torso = new Model3DGroup();
  // Poeira e estrelinhas: viram com ele, mas não caem junto.
  readonly Model3DGroup effects = new Model3DGroup();
  readonly GeometryModel3D[] eyes = new GeometryModel3D[2];
  readonly Model3DGroup[] arms = new Model3DGroup[2];
  readonly GeometryModel3D[] legs = new GeometryModel3D[4];
  readonly GeometryModel3D[] dust = new GeometryModel3D[16];
  readonly DiffuseMaterial[] dustSkin = new DiffuseMaterial[16];
  readonly EmissiveMaterial[] dustLight = new EmissiveMaterial[16];
  readonly Vector3D[] dustWay = new Vector3D[16];
  readonly GeometryModel3D[] stars = new GeometryModel3D[4];
  readonly GeometryModel3D shadow;
  readonly DiffuseMaterial skin = new DiffuseMaterial();
  readonly DiffuseMaterial crease = new DiffuseMaterial();
  readonly EmissiveMaterial warmth = new EmissiveMaterial();
  static readonly Random noise = new Random(5);

  // O tombo: quando começou (no relógio da tela); NaN sem tombo.
  double fallAt = double.NaN;
  double yawShown, wave, raised, tuck;
  public bool IsFalling { get { return !double.IsNaN(fallAt); } }

  const double HALF_W = 6, HALF_H = 4, HALF_D = 3.2, BODY_Y = 6;
  const double FALL_SECONDS = 4.6;
  // Meia altura das perninhas; o corpo sobe o que elas crescem além de 1.
  const double LEG_HALF = 1.5;

  readonly DirectionalLight rim = new DirectionalLight(Color.FromRgb(120, 118, 116), new Vector3D(-0.2, -0.3, 1));

  public Mascot3D() {
    camera.FieldOfView = 30;
    groundCamera.FieldOfView = 30;
    bodyView.Camera = camera;
    groundView.Camera = groundCamera;
    View.IsHitTestVisible = false;
    View.Children.Add(groundView);
    View.Children.Add(bodyView);
    var floor = new Model3DGroup();
    floor.Children.Add(new AmbientLight(Colors.White));
    floor.Children.Add(ground);
    groundView.Children.Add(new ModelVisual3D { Content = floor });
    var world = new Model3DGroup();
    world.Children.Add(new AmbientLight(Color.FromRgb(70, 64, 60)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(240, 232, 220), new Vector3D(0.45, -0.7, 0.55)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(90, 110, 140), new Vector3D(-0.4, -0.2, -1.0)));
    world.Children.Add(new DirectionalLight(Color.FromRgb(70, 62, 56), new Vector3D(-0.7, -0.2, 0.3)));
    // A luz que o chão rebate por baixo e a de contorno por trás, que recorta a silhueta.
    world.Children.Add(new DirectionalLight(Color.FromRgb(46, 40, 36), new Vector3D(0, 1, 0.1)));
    world.Children.Add(rim);
    world.Children.Add(figure);
    world.Children.Add(effects);
    bodyView.Children.Add(new ModelVisual3D { Content = world });
    shadow = BuildShadow();
    ground.Children.Add(shadow);
    figure.Children.Add(torso);
    Build();
    SetColor(Color.FromRgb(215, 119, 87));
    Update(0, 0, false, 0, 16, false, false, 0, 0, false, false, 0);
  }

  // --- materiais ---

  // Massinha lustrosa: a cor do humor, um leve calor por dentro e o brilho largo de plástico.
  Material Clay() {
    var group = new MaterialGroup();
    group.Children.Add(skin);
    group.Children.Add(warmth);
    group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(110, 110, 110)), 22));
    // Uma camada de verniz por cima: um brilho pequeno e nítido, como cerâmica esmaltada.
    group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(170, 170, 170)), 140));
    return group;
  }

  static Color Mix(Color a, Color b, double t) {
    return Color.FromRgb((byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));
  }

  public void SetColor(Color mood) {
    skin.Brush = new SolidColorBrush(mood);
    warmth.Brush = new SolidColorBrush(Color.FromArgb(40, mood.R, mood.G, mood.B));
    crease.Brush = new SolidColorBrush(Mix(mood, Colors.Black, 0.55));
    rim.Color = Mix(Color.FromRgb(120, 118, 116), mood, 0.35);
  }

  // --- malhas ---

  // Uma caixa de cantos arredondados (superquádrica): quanto menor o expoente, mais quadrada.
  static MeshGeometry3D RoundBox(double hx, double hy, double hz, double round) {
    var mesh = new MeshGeometry3D();
    int slices = 64, stacks = 44;
    for (int s = 0; s <= stacks; s++) {
      double phi = Math.PI * s / stacks - Math.PI / 2;
      for (int t = 0; t <= slices; t++) {
        double theta = 2 * Math.PI * t / slices - Math.PI;
        double cp = Signed(Math.Cos(phi), round), sp = Signed(Math.Sin(phi), round);
        double ct = Signed(Math.Cos(theta), round), st = Signed(Math.Sin(theta), round);
        mesh.Positions.Add(new Point3D(hx * cp * ct, hy * sp, hz * cp * st));
        // A normal da superquádrica: a mesma forma com o expoente complementar.
        double ncp = Signed(Math.Cos(phi), 2 - round), nsp = Signed(Math.Sin(phi), 2 - round);
        double nct = Signed(Math.Cos(theta), 2 - round), nst = Signed(Math.Sin(theta), 2 - round);
        mesh.Normals.Add(new Vector3D(ncp * nct / hx, nsp / hy, ncp * nst / hz));
      }
    }
    for (int s = 0; s < stacks; s++) {
      for (int t = 0; t < slices; t++) {
        int a = s * (slices + 1) + t, b = a + slices + 1;
        mesh.TriangleIndices.Add(a); mesh.TriangleIndices.Add(a + 1); mesh.TriangleIndices.Add(b);
        mesh.TriangleIndices.Add(a + 1); mesh.TriangleIndices.Add(b + 1); mesh.TriangleIndices.Add(b);
      }
    }
    mesh.Freeze();
    return mesh;
  }

  // Um bloco reto, como os pixels do logo: seis faces planas e um chanfro fino nas arestas e quinas, para a luz
  // marcar o contorno. Cada face tem seus vértices, para o sombreado ficar chapado.
  static MeshGeometry3D Block(double hx, double hy, double hz) {
    var mesh = new MeshGeometry3D();
    double b = Math.Min(0.16, 0.22 * Math.Min(hx, Math.Min(hy, hz)));
    var h = new[] { hx, hy, hz };
    Func<int, double, int, double, int, double, Point3D> at = (i, vi, j, vj, k, vk) => {
      var c = new double[3];
      c[i] = vi; c[j] = vj; c[k] = vk;
      return new Point3D(c[0], c[1], c[2]);
    };
    for (int i = 0; i < 3; i++) {
      int j = (i + 1) % 3, k = (i + 2) % 3;
      foreach (int si in new[] { -1, 1 }) {
        // A face.
        Polygon(mesh, at(i, si * h[i], j, -(h[j] - b), k, -(h[k] - b)), at(i, si * h[i], j, h[j] - b, k, -(h[k] - b)),
          at(i, si * h[i], j, h[j] - b, k, h[k] - b), at(i, si * h[i], j, -(h[j] - b), k, h[k] - b));
        foreach (int sj in new[] { -1, 1 }) {
          // A aresta entre esta face e a vizinha em j, ao longo de k.
          Polygon(mesh, at(i, si * h[i], j, sj * (h[j] - b), k, -(h[k] - b)), at(i, si * h[i], j, sj * (h[j] - b), k, h[k] - b),
            at(i, si * (h[i] - b), j, sj * h[j], k, h[k] - b), at(i, si * (h[i] - b), j, sj * h[j], k, -(h[k] - b)));
          if (i != 0) continue;
          foreach (int sk in new[] { -1, 1 }) {
            Polygon(mesh, new Point3D(si * hx, sj * (hy - b), sk * (hz - b)), new Point3D(si * (hx - b), sj * hy, sk * (hz - b)),
              new Point3D(si * (hx - b), sj * (hy - b), sk * hz));
          }
        }
      }
    }
    mesh.Freeze();
    return mesh;
  }

  // Um polígono convexo de um sólido centrado na origem, virado para fora.
  static void Polygon(MeshGeometry3D mesh, params Point3D[] points) {
    var normal = Vector3D.CrossProduct(points[1] - points[0], points[2] - points[0]);
    var middle = new Vector3D();
    foreach (var p in points) middle += (Vector3D)p;
    if (Vector3D.DotProduct(normal, middle) < 0) { Array.Reverse(points); normal = -normal; }
    normal.Normalize();
    int first = mesh.Positions.Count;
    foreach (var p in points) { mesh.Positions.Add(p); mesh.Normals.Add(normal); }
    for (int n = 1; n + 1 < points.Length; n++) {
      mesh.TriangleIndices.Add(first); mesh.TriangleIndices.Add(first + n); mesh.TriangleIndices.Add(first + n + 1);
    }
  }

  static double Signed(double v, double power) { return Math.Sign(v) * Math.Pow(Math.Abs(v), power); }

  // Uma estrelinha de cinco pontas, achatada, para a tontura.
  static MeshGeometry3D Star(double outer, double inner, double thick) {
    var mesh = new MeshGeometry3D();
    mesh.Positions.Add(new Point3D(0, 0, -thick)); mesh.Positions.Add(new Point3D(0, 0, thick));
    for (int i = 0; i < 10; i++) {
      double a = Math.PI / 2 + i * Math.PI / 5, r = i % 2 == 0 ? outer : inner;
      mesh.Positions.Add(new Point3D(r * Math.Cos(a), r * Math.Sin(a), 0));
    }
    for (int i = 0; i < 10; i++) {
      int p = 2 + i, q = 2 + (i + 1) % 10;
      mesh.TriangleIndices.Add(0); mesh.TriangleIndices.Add(q); mesh.TriangleIndices.Add(p);
      mesh.TriangleIndices.Add(1); mesh.TriangleIndices.Add(p); mesh.TriangleIndices.Add(q);
    }
    mesh.Freeze();
    return mesh;
  }

  static GeometryModel3D Part(MeshGeometry3D mesh, Material material, double x, double y, double z) {
    return new GeometryModel3D(mesh, material) { Transform = new TranslateTransform3D(x, y, z) };
  }

  GeometryModel3D BuildShadow() {
    var mesh = new MeshGeometry3D();
    double w = 9, d = 7;
    mesh.Positions.Add(new Point3D(-w, 0.02, -d)); mesh.Positions.Add(new Point3D(w, 0.02, -d));
    mesh.Positions.Add(new Point3D(w, 0.02, d)); mesh.Positions.Add(new Point3D(-w, 0.02, d));
    mesh.TextureCoordinates.Add(new Point(0, 0)); mesh.TextureCoordinates.Add(new Point(1, 0));
    mesh.TextureCoordinates.Add(new Point(1, 1)); mesh.TextureCoordinates.Add(new Point(0, 1));
    mesh.TriangleIndices.Add(0); mesh.TriangleIndices.Add(2); mesh.TriangleIndices.Add(1);
    mesh.TriangleIndices.Add(0); mesh.TriangleIndices.Add(3); mesh.TriangleIndices.Add(2);
    var shade = new RadialGradientBrush();
    shade.GradientStops.Add(new GradientStop(Color.FromArgb(130, 0, 0, 0), 0));
    shade.GradientStops.Add(new GradientStop(Color.FromArgb(60, 0, 0, 0), 0.5));
    shade.GradientStops.Add(new GradientStop(Color.FromArgb(0, 0, 0, 0), 1));
    shade.Freeze();
    var material = new DiffuseMaterial(shade);
    return new GeometryModel3D(mesh, material) { BackMaterial = material };
  }

  void Build() {
    var clay = Clay();
    // O corpo, com o rosto virado para a câmera (-Z).
    torso.Children.Add(Part(Block(HALF_W, HALF_H, HALF_D), clay, 0, BODY_Y, 0));
    var eye = new MaterialGroup();
    eye.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(10, 10, 12))));
    eye.Children.Add(new SpecularMaterial(new SolidColorBrush(Colors.White), 90));
    var eyeMesh = Block(0.55, 1.0, 0.25);
    for (int i = 0; i < 2; i++) {
      eyes[i] = Part(eyeMesh, eye, i == 0 ? -3.5 : 3.5, 7, -HALF_D - 0.05);
      torso.Children.Add(eyes[i]);
    }
    // O narizinho: aparece de perfil e diz para onde ele olha.
    torso.Children.Add(Part(Block(0.5, 0.35, 0.35), clay, 0, 5.8, -HALF_D - 0.2));
    // De costas, o bumbum: duas bandas e o risco do meio, só uma piada.
    var cheek = RoundBox(2.4, 1.5, 0.5, 0.7);
    torso.Children.Add(Part(cheek, clay, -1.45, 3.7, HALF_D + 0.12));
    torso.Children.Add(Part(cheek, clay, 1.45, 3.7, HALF_D + 0.12));
    var groove = new MaterialGroup();
    groove.Children.Add(crease);
    torso.Children.Add(Part(RoundBox(0.1, 1.45, 0.25, 0.6), groove, 0, 3.85, HALF_D + 0.45));
    // Os braços: pivô no ombro, o bloco para fora.
    var armMesh = Block(1, 1, 1.3);
    for (int i = 0; i < 2; i++) {
      double side = i == 0 ? -1 : 1;
      arms[i] = new Model3DGroup();
      arms[i].Children.Add(Part(armMesh, clay, side * 1.0, 0, 0));
      torso.Children.Add(arms[i]);
    }
    var legMesh = Block(0.5, LEG_HALF, 0.75);
    double[] legX = { -4.5, -2.5, 2.5, 4.5 };
    for (int i = 0; i < 4; i++) {
      legs[i] = Part(legMesh, clay, legX[i], LEG_HALF, 0);
      figure.Children.Add(legs[i]);
    }
    var puff = RoundBox(0.55, 0.55, 0.55, 1);
    for (int i = 0; i < dust.Length; i++) {
      dustSkin[i] = new DiffuseMaterial(Brushes.Transparent);
      dustLight[i] = new EmissiveMaterial(Brushes.Transparent);
      var cloud = new MaterialGroup();
      cloud.Children.Add(dustSkin[i]);
      cloud.Children.Add(dustLight[i]);
      dust[i] = new GeometryModel3D(puff, cloud);
      effects.Children.Add(dust[i]);
      double a = noise.NextDouble() * 2 * Math.PI;
      dustWay[i] = new Vector3D(Math.Cos(a) * (0.6 + noise.NextDouble()), 0.4 + noise.NextDouble() * 0.8, Math.Sin(a) * (0.6 + noise.NextDouble()));
    }
    var starMesh = Star(1.3, 0.55, 0.22);
    var gold = new MaterialGroup();
    gold.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(255, 214, 60))));
    gold.Children.Add(new EmissiveMaterial(new SolidColorBrush(Color.FromArgb(150, 255, 200, 40))));
    gold.Children.Add(new SpecularMaterial(new SolidColorBrush(Colors.White), 60));
    for (int i = 0; i < stars.Length; i++) {
      stars[i] = new GeometryModel3D(starMesh, gold) { BackMaterial = gold };
      effects.Children.Add(stars[i]);
    }
  }

  /// <summary>Começa um tombo (se não estiver caindo).</summary>
  public void Trip(double seconds) { if (!IsFalling) fallAt = seconds; }

  static double Ease(double t) { t = Math.Max(0, Math.Min(1, t)); return t * t * (3 - 2 * t); }

  static Transform3D Turn(Vector3D axis, double angle, Point3D center) {
    return new RotateTransform3D(new AxisAngleRotation3D(axis, angle), center);
  }

  /// <summary>
  /// Um quadro. gait: fase da marcha; moving: andando; isWaving: acena com o braço direito; yaw: para onde o rosto
  /// aponta (0 = para a câmera, 90 = para a direita da tela, 180 = de costas); elevation: altura da câmera, em
  /// graus; isLifting: segura o painel com os braços erguidos; isRearing: os dois braços para cima, agitando;
  /// lift: quanto os braços sobem a mais (levantando peso); tucked: 0 a 1, encolhido dormindo; isAsleep: olhos
  /// fechados; isShivering: tremendo; seconds: relógio.
  /// </summary>
  public void Update(double gait, double seconds, bool moving, double yaw, double elevation, bool isWaving, bool isLifting,
      double lift, double tucked, bool isAsleep, bool isShivering, double rearing) {
    var target = new Point3D(0, 6.5 + LEG_HALF - 1, 0);
    double e = elevation * Math.PI / 180, distance = 52;
    camera.Position = new Point3D(0, target.Y + distance * Math.Sin(e), target.Z - distance * Math.Cos(e));
    camera.LookDirection = target - camera.Position;
    camera.UpDirection = new Vector3D(0, 1, 0);
    groundCamera.Position = camera.Position;
    groundCamera.LookDirection = camera.LookDirection;
    groundCamera.UpDirection = camera.UpDirection;
    double turnBy = ((yaw - yawShown + 540) % 360) - 180;
    yawShown += turnBy * 0.12;
    wave += ((isWaving ? 1 : 0) - wave) * 0.2;
    raised += ((isLifting ? 1 : 0) - raised) * 0.18;
    tuck += (tucked - tuck) * 0.1;
    double t = IsFalling ? seconds - fallAt : -1;
    if (t > FALL_SECONDS) { fallAt = double.NaN; t = -1; }
    double cycle = gait * 2 * Math.PI;
    double step = moving ? 1 : 0;
    // O tombo: tropeça (inclina e agita os braços), despenca com a gravidade em volta da quina da frente, amassa e
    // quica, fica caído tonto e levanta passando do ponto, sacudindo o corpo.
    double pitch = 0, squash = 0, flail = 0, dizzy = 0, shake = 0, kick = 0;
    if (t >= 0) {
      step = 0;
      if (t < 0.35) { pitch = 20 * Ease(t / 0.35) + 4 * Math.Sin(t * 60); flail = 1; }
      else if (t < 0.8) { double u = (t - 0.35) / 0.45; pitch = 20 + 70 * u * u; flail = 1; }
      else if (t < 1.25) {
        double v = (t - 0.8) / 0.45;
        pitch = 90 - 9 * Math.Sin(Math.PI * v) * (1 - v);
        squash = Math.Sin(Math.PI * Math.Min(1, v * 2)) * (1 - v) * 0.28;
        flail = 1 - v;
      }
      else if (t < 3.3) { pitch = 90; dizzy = 1; kick = Math.Sin(t * 14) * Math.Max(0, 1 - (t - 1.25) / 1.6); }
      else if (t < 4.0) {
        double v = (t - 3.3) / 0.7;
        pitch = 90 * (1 - Ease(v)) - 9 * Math.Sin(Math.PI * v) * v;
        dizzy = 1 - v;
      }
      else { double v = (t - 4.0) / 0.6; shake = Math.Sin(v * Math.PI * 6) * 14 * (1 - v); }
    }
    double bob = moving && t < 0 ? -0.35 * Math.Abs(Math.Sin(cycle)) : 0;
    double breathe = (isAsleep ? 0.12 : 0.05) * Math.Sin(seconds * (isAsleep ? 1.6 : 2.6));
    double jitter = isShivering ? (noise.NextDouble() - 0.5) * 0.5 : 0;
    double sink = -(LEG_HALF + 0.05) * tuck;
    var whole = new Transform3DGroup();
    // Amassa no chão no impacto: achata e espalha.
    whole.Children.Add(new ScaleTransform3D(1 + squash * 0.5, 1 - squash, 1 + squash * 0.5));
    // Cai para a frente (para o rosto, -Z) girando na quina de baixo.
    whole.Children.Add(Turn(new Vector3D(1, 0, 0), -pitch, new Point3D(0, 0, -HALF_D)));
    whole.Children.Add(Turn(new Vector3D(0, 1, 0), yawShown + shake, new Point3D(0, 0, 0)));
    whole.Children.Add(new TranslateTransform3D(jitter, 0, 0));
    figure.Transform = whole;
    ground.Transform = new RotateTransform3D(new AxisAngleRotation3D(new Vector3D(0, 1, 0), yawShown));
    effects.Transform = ground.Transform;
    var torsoMove = new Transform3DGroup();
    torsoMove.Children.Add(new ScaleTransform3D(1 + 0.04 * tuck, 1 + breathe * 0.1 - 0.12 * tuck, 1, 0, 2, 0));
    torsoMove.Children.Add(new TranslateTransform3D(0, bob + sink + 2 * (LEG_HALF - 1), 0));
    torso.Transform = torsoMove;
    // Olhos: fechados dormindo ou tontos, piscando de vez em quando.
    bool isBlink = (seconds % 4.2) < 0.12;
    double eyeOpen = isAsleep || dizzy > 0.3 ? 0.18 : isBlink ? 0.25 : 1;
    for (int i = 0; i < 2; i++) {
      var g = new Transform3DGroup();
      g.Children.Add(new ScaleTransform3D(1, eyeOpen, 1));
      g.Children.Add(new TranslateTransform3D(i == 0 ? -3.5 : 3.5, isAsleep ? 5.8 : 7, -HALF_D - 0.05));
      eyes[i].Transform = g;
    }
    // Braços: soltos balançam com o passo; acenando, o direito sobe e abana; segurando o painel, os dois sobem retos
    // (esticando com o peso); no tombo, se agitam.
    for (int i = 0; i < 2; i++) {
      double side = i == 0 ? -1 : 1;
      double swing = step * 12 * Math.Sin(cycle + i * Math.PI);
      double up = raised * 90 + (i == 1 ? wave * (70 + 25 * Math.Sin(seconds * 12)) : 0);
      up = Math.Max(up, rearing * (100 + 20 * Math.Sin(seconds * 10 + i * 2)));
      if (flail > 0) up = flail * (80 + 60 * Math.Sin(seconds * 30 + i * 2.1));
      double stretch = 1 + raised * (2.7 + lift);
      var g = new Transform3DGroup();
      g.Children.Add(new ScaleTransform3D(stretch, 1, 1, 0, 0, 0));
      g.Children.Add(Turn(new Vector3D(0, 0, 1), side * up, new Point3D(0, 0, 0)));
      g.Children.Add(Turn(new Vector3D(1, 0, 0), swing, new Point3D(0, 0, 0)));
      g.Children.Add(new TranslateTransform3D(side * HALF_W, 5, 0));
      arms[i].Transform = g;
    }
    // Perninhas: pares alternados levantam ao andar; caído, chutam o ar; dormindo, encolhem.
    for (int i = 0; i < 4; i++) {
      bool isGroupA = i % 2 == 0;
      double lift2 = step * 0.9 * Math.Max(0, isGroupA ? Math.Sin(cycle) : -Math.Sin(cycle));
      double angle = kick * (isGroupA ? 35 : -35);
      var g = new Transform3DGroup();
      g.Children.Add(new ScaleTransform3D(1, 1 - 0.5 * tuck, 1, 0, -LEG_HALF, 0));
      g.Children.Add(Turn(new Vector3D(1, 0, 0), angle, new Point3D(0, LEG_HALF, 0)));
      g.Children.Add(new TranslateTransform3D(new double[] { -4.5, -2.5, 2.5, 4.5 }[i], LEG_HALF + lift2, 0));
      legs[i].Transform = g;
    }
    // Poeira do impacto: nuvenzinhas que se espalham pelo chão, crescem e somem.
    double puffT = t - 0.8;
    for (int i = 0; i < dust.Length; i++) {
      if (t < 0 || puffT < 0 || puffT > 1.4) { dustSkin[i].Brush = Brushes.Transparent; dustLight[i].Brush = Brushes.Transparent; continue; }
      double k = puffT / 1.4;
      var spot = new Point3D(0, 0.6, -HALF_D - 4) + dustWay[i] * (2 + 7 * Math.Sqrt(k));
      double size = 0.7 + 2.2 * k;
      dust[i].Transform = new Transform3DGroup {
        Children = { new ScaleTransform3D(size, size * 0.8, size), new TranslateTransform3D((Vector3D)spot) }
      };
      dustSkin[i].Brush = new SolidColorBrush(Color.FromArgb((byte)(50 * (1 - k)), 240, 234, 222));
      dustLight[i].Brush = new SolidColorBrush(Color.FromArgb((byte)(130 * (1 - k)), 215, 208, 194));
    }
    // Estrelinhas girando em volta da cabeça caída (no chão, à frente).
    for (int i = 0; i < stars.Length; i++) {
      if (dizzy <= 0) { stars[i].Transform = new ScaleTransform3D(0, 0, 0); continue; }
      double a = seconds * 3.2 + i * Math.PI / 2;
      var center = new Point3D(0, 9, -HALF_D - 5);
      var g = new Transform3DGroup();
      g.Children.Add(new ScaleTransform3D(dizzy, dizzy, dizzy));
      g.Children.Add(Turn(new Vector3D(0, 1, 0), seconds * 240, new Point3D(0, 0, 0)));
      g.Children.Add(new TranslateTransform3D(center.X + 4.2 * Math.Cos(a), center.Y + 0.6 * Math.Sin(a * 2), center.Z + 2.2 * Math.Sin(a)));
      stars[i].Transform = g;
    }
    var shade = new Transform3DGroup();
    shade.Children.Add(new ScaleTransform3D(1, 1, 1 + pitch / 90 * 0.6));
    shade.Children.Add(new TranslateTransform3D(0, 0, -pitch / 90 * 4));
    shadow.Transform = shade;
  }
}
