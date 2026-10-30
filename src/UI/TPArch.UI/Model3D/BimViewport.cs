using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using TPArch.Core.Bim3d;
using TPArch.Core.Geometry;

namespace TPArch.UI.Model3D
{
    /// <summary>
    /// Khung nhìn 3D của tool (chặng M2 / M4 / M5, ADR-0014): WPF Viewport3D nền sáng như Revit / SketchUp. Chuột giữa hoặc trái kéo = xoay, Shift + kéo
    /// hoặc chuột phải = lia, lăn = zoom theo con trỏ, bấm = chọn, bấm đúp = zoom tới, kéo tay nắm = dời / đổi cao (hút nút lưới, trục, cao trình).
    /// Phím: F = vừa màn hình, Esc = bỏ chọn, H = ẩn, I = tách riêng. Logic hình học / hút ở Core (<see cref="DragRules"/>).
    /// </summary>
    public sealed class BimViewport : Grid
    {
        public static readonly DependencyProperty ViewModelProperty = DependencyProperty.Register(
            nameof(ViewModel), typeof(Model3dViewModel), typeof(BimViewport), new PropertyMetadata(null, OnViewModelChanged));

        private const double FieldOfView = 45;
        private const double MinPitch = -1.55;
        private const double MaxPitch = 1.5699;

        private readonly Viewport3D _viewport = new Viewport3D { ClipToBounds = true };
        private readonly Canvas _overlay = new Canvas { IsHitTestVisible = false, ClipToBounds = true };
        private readonly ModelVisual3D _sceneVisual = new ModelVisual3D();
        private readonly ModelVisual3D _gizmoVisual = new ModelVisual3D();
        private readonly PerspectiveCamera _perspective = new PerspectiveCamera { FieldOfView = FieldOfView, UpDirection = new Vector3D(0, 0, 1) };
        private readonly OrthographicCamera _orthographic = new OrthographicCamera { UpDirection = new Vector3D(0, 0, 1) };
        private readonly Dictionary<GeometryModel3D, BimElement> _models = new Dictionary<GeometryModel3D, BimElement>();
        private readonly Dictionary<long, List<GeometryModel3D>> _byHandle = new Dictionary<long, List<GeometryModel3D>>();
        private readonly Dictionary<string, MeshGeometry3D> _meshes = new Dictionary<string, MeshGeometry3D>(StringComparer.Ordinal);
        private readonly Dictionary<ulong, Material> _materials = new Dictionary<ulong, Material>();
        private readonly Dictionary<GeometryModel3D, string> _gizmoParts = new Dictionary<GeometryModel3D, string>();
        private readonly List<(Point3D Point, string Text, bool Bubble)> _labels = new List<(Point3D, string, bool)>();
        private readonly TranslateTransform3D _preview = new TranslateTransform3D();
        private readonly Material _highlight;
        private Bim3dCamera _camera = new Bim3dCamera();
        private Point3 _origin;
        private bool _fitted;
        private string _meshKey = string.Empty;

        private enum DragMode
        {
            None,
            Pending,
            Orbit,
            Pan,
            Gizmo,
        }

        private DragMode _mode;
        private Point _down;
        private Point _last;
        private string _axis = string.Empty;
        private Point3D _planePoint;
        private Vector3D _planeNormal;
        private Point3D _dragStart;
        private Vector2 _planDelta;
        private double _dragZ;

        /// <summary>Lệnh đặt góc nhìn (CommandParameter: top / front / back / left / right / se / sw / fit / ortho) — nút trên thanh công cụ.</summary>
        public static readonly RoutedUICommand ViewCommand = new RoutedUICommand("Góc nhìn", "View3d", typeof(BimViewport));

        public BimViewport()
        {
            CommandBindings.Add(new CommandBinding(ViewCommand, (s, e) =>
            {
                string preset = e.Parameter as string ?? string.Empty;
                if (preset == "fit")
                {
                    ZoomExtents();
                }
                else if (preset == "ortho")
                {
                    ToggleOrthographic();
                }
                else
                {
                    SetPreset(preset);
                }
            }));

            Focusable = true;
            ClipToBounds = true;
            Background = new LinearGradientBrush(Color.FromRgb(0xF8, 0xFA, 0xFC), Color.FromRgb(0xD9, 0xE1, 0xE9), 90); // khung nhìn 3D luôn sáng
            var emissive = new MaterialGroup();
            emissive.Children.Add(new DiffuseMaterial(new SolidColorBrush(Color.FromRgb(0xF2, 0x8A, 0x5E))));
            emissive.Children.Add(new EmissiveMaterial(new SolidColorBrush(Color.FromArgb(0x60, 0xF2, 0x60, 0x3D))));
            emissive.Freeze();
            _highlight = emissive;

            var lights = new Model3DGroup();
            lights.Children.Add(new AmbientLight(Color.FromRgb(0x7A, 0x7A, 0x7A)));
            lights.Children.Add(new DirectionalLight(Color.FromRgb(0x9C, 0x9C, 0x98), new Vector3D(-0.45, 0.6, -0.65)));
            lights.Children.Add(new DirectionalLight(Color.FromRgb(0x48, 0x4C, 0x52), new Vector3D(0.6, -0.3, -0.35)));
            lights.Freeze();
            _viewport.Children.Add(new ModelVisual3D { Content = lights });
            _viewport.Children.Add(_sceneVisual);
            _viewport.Children.Add(_gizmoVisual);
            _viewport.Camera = _perspective;
            Children.Add(_viewport);
            Children.Add(_overlay);
            SizeChanged += (s, e) => ApplyCamera();
        }

        public Model3dViewModel? ViewModel
        {
            get => (Model3dViewModel?)GetValue(ViewModelProperty);
            set => SetValue(ViewModelProperty, value);
        }

        /// <summary>Camera hiện tại (toạ độ lưới thật, mm).</summary>
        public Bim3dCamera Camera => _camera.Clone();

        /// <summary>Đặt camera chuẩn: trên / trước / sau / trái / phải / ISO.</summary>
        public void SetPreset(string preset)
        {
            double yaw;
            double pitch;
            switch (preset)
            {
                case "top":
                    yaw = -Math.PI / 2;
                    pitch = MaxPitch;
                    break;
                case "front":
                    yaw = -Math.PI / 2;
                    pitch = 0;
                    break;
                case "back":
                    yaw = Math.PI / 2;
                    pitch = 0;
                    break;
                case "left":
                    yaw = Math.PI;
                    pitch = 0;
                    break;
                case "right":
                    yaw = 0;
                    pitch = 0;
                    break;
                case "sw":
                    yaw = -3 * Math.PI / 4;
                    pitch = Math.PI / 6;
                    break;
                default:
                    yaw = -Math.PI / 4;
                    pitch = Math.PI / 6;
                    break;
            }

            bool ortho = _camera.Orthographic;
            _camera = Bim3dCamera.Fit(VisibleBounds(), yaw, pitch, FieldOfView);
            _camera.Orthographic = ortho;
            ApplyCamera();
        }

        public void ZoomExtents()
        {
            double yaw = _camera.Yaw;
            double pitch = _camera.Pitch;
            bool ortho = _camera.Orthographic;
            _camera = Bim3dCamera.Fit(VisibleBounds(), yaw, pitch, FieldOfView);
            _camera.Orthographic = ortho;
            ApplyCamera();
        }

        public void ToggleOrthographic()
        {
            _camera.Orthographic = !_camera.Orthographic;
            ApplyCamera();
        }

        // ---------- Dựng hình ----------

        private static void OnViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var view = (BimViewport)d;
            if (e.OldValue is Model3dViewModel old)
            {
                old.VisualsChanged -= view.OnVisuals;
                old.SelectionChanged -= view.OnSelection;
                old.CameraRequested -= view.OnCameraRequested;
            }

            if (e.NewValue is Model3dViewModel vm)
            {
                vm.VisualsChanged += view.OnVisuals;
                vm.SelectionChanged += view.OnSelection;
                vm.CameraRequested += view.OnCameraRequested;
                vm.CurrentCamera = () => view.Camera;
                view.Rebuild();
            }
        }

        private void OnVisuals(object? sender, EventArgs e) => Rebuild();

        private void OnSelection(object? sender, EventArgs e) => UpdateSelection();

        private void OnCameraRequested(object? sender, Bim3dCamera camera)
        {
            _camera = camera.Clone();
            ApplyCamera();
        }

        private void Rebuild()
        {
            Model3dViewModel? vm = ViewModel;
            _models.Clear();
            _byHandle.Clear();
            if (vm is null)
            {
                _sceneVisual.Content = null;
                return;
            }

            BimScene scene = vm.Scene;
            Box3 all = scene.Bounds();
            if (!all.IsEmpty)
            {
                Point3 c = all.Center;
                var origin = new Point3(Math.Round(c.X / 1000) * 1000, Math.Round(c.Y / 1000) * 1000, 0);
                if (!origin.Equals(_origin))
                {
                    _origin = origin;
                    _meshes.Clear();
                }
            }

            string boxKey = vm.Box.Enabled
                ? string.Format(CultureInfo.InvariantCulture, "{0:0}/{1:0}/{2:0}/{3:0}/{4:0}/{5:0}", vm.Box.MinX, vm.Box.MinY, vm.Box.MinZ, vm.Box.MaxX, vm.Box.MaxY, vm.Box.MaxZ)
                : string.Empty;
            if (boxKey != _meshKey)
            {
                _meshKey = boxKey;
                _meshes.Clear();
            }

            var opaque = new Model3DGroup();
            var transparent = new Model3DGroup();
            foreach (BimElement element in scene.Elements)
            {
                if (!vm.Filter.IsVisible(element))
                {
                    continue;
                }

                MeshGeometry3D? mesh = MeshOf(element, vm.Box);
                if (mesh is null)
                {
                    continue;
                }

                Material material = MaterialOf(element.Color, element.Transparency);
                var model = new GeometryModel3D(mesh, material) { BackMaterial = material };
                _models[model] = element;
                if (!_byHandle.TryGetValue(element.Handle, out List<GeometryModel3D>? list))
                {
                    list = new List<GeometryModel3D>();
                    _byHandle[element.Handle] = list;
                }

                list.Add(model);
                (element.Transparency > 0.01 ? transparent : opaque).Children.Add(model);
            }

            var root = new Model3DGroup();
            root.Children.Add(opaque);
            root.Children.Add(Guides(scene, vm));
            root.Children.Add(transparent); // vẽ sau cùng để kính trong suốt đúng
            _sceneVisual.Content = root;

            if (!_fitted && !all.IsEmpty)
            {
                _fitted = true;
                _camera = Bim3dCamera.Fit(all, -Math.PI / 4, Math.PI / 6, FieldOfView);
            }

            UpdateSelection();
            ApplyCamera();
        }

        private MeshGeometry3D? MeshOf(BimElement element, SectionBox box)
        {
            string key = element.Id + "#" + element.Handle.ToString(CultureInfo.InvariantCulture);
            if (_meshes.TryGetValue(key, out MeshGeometry3D? cached))
            {
                return cached.Positions.Count == 0 ? null : cached;
            }

            Mesh3 source = box.Enabled ? box.Clip(element.Mesh) : element.Mesh;
            MeshGeometry3D mesh = Convert(source);
            _meshes[key] = mesh;
            return mesh.Positions.Count == 0 ? null : mesh;
        }

        private MeshGeometry3D Convert(Mesh3 source)
        {
            var mesh = new MeshGeometry3D();
            var positions = new Point3DCollection(source.Positions.Count);
            foreach (Point3 p in source.Positions)
            {
                positions.Add(new Point3D(p.X - _origin.X, p.Y - _origin.Y, p.Z - _origin.Z));
            }

            var normals = new Vector3DCollection(source.Normals.Count);
            foreach (Point3 n in source.Normals)
            {
                normals.Add(new Vector3D(n.X, n.Y, n.Z));
            }

            mesh.Positions = positions;
            mesh.Normals = normals;
            mesh.TriangleIndices = new Int32Collection(source.Indices);
            mesh.Freeze();
            return mesh;
        }

        private Material MaterialOf(uint argb, double transparency)
        {
            byte alpha = (byte)Math.Round(255 * (1 - Math.Max(0, Math.Min(0.9, transparency))));
            ulong key = ((ulong)argb << 8) | alpha;
            if (_materials.TryGetValue(key, out Material? material))
            {
                return material;
            }

            var color = Color.FromArgb(alpha, (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb);
            var group = new MaterialGroup();
            group.Children.Add(new DiffuseMaterial(new SolidColorBrush(color)));
            if (alpha == 255)
            {
                group.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(0x30, 0xFF, 0xFF, 0xFF)), 25));
            }

            group.Freeze();
            _materials[key] = group;
            return group;
        }

        /// <summary>Trục lưới (dải mảnh + vòng bóng) ở tầng thấp nhất + vạch cao trình mỗi tầng quanh mô hình.</summary>
        private System.Windows.Media.Media3D.Model3D Guides(BimScene scene, Model3dViewModel vm)
        {
            var guides = new Model3DGroup();
            _labels.Clear();
            Box3 all = scene.Bounds();
            double size = all.IsEmpty ? 10000 : Math.Max(all.Size.X, all.Size.Y);
            double width = Math.Max(15, size / 1500);
            var gridMesh = new Mesh3();
            foreach (BimGridLine line in scene.GridLines)
            {
                for (int i = 0; i + 1 < line.Points.Count; i++)
                {
                    Ribbon(gridMesh, line.Points[i], line.Points[i + 1], width);
                }

                foreach (Point3 bubble in line.Labels)
                {
                    Ring(gridMesh, bubble, Math.Max(250, size / 60), width);
                    _labels.Add((ToView(bubble), line.Name, true));
                }
            }

            if (!gridMesh.IsEmpty)
            {
                guides.Children.Add(new GeometryModel3D(Convert(gridMesh), MaterialOf(0xFF5B7A99, 0)) { BackMaterial = MaterialOf(0xFF5B7A99, 0) });
            }

            if (!all.IsEmpty)
            {
                var levelMesh = new Mesh3();
                double margin = Math.Max(1500, size / 12);
                foreach (BimLevel level in scene.Levels)
                {
                    if (vm.Filter.Levels.Count > 0 && !vm.Filter.Levels.Contains(level.Id))
                    {
                        continue;
                    }

                    double z = level.Elevation;
                    var a = new Point3(all.Min.X - margin, all.Min.Y - margin, z);
                    var b = new Point3(all.Max.X + margin, all.Min.Y - margin, z);
                    var c = new Point3(all.Max.X + margin, all.Max.Y + margin, z);
                    var d = new Point3(all.Min.X - margin, all.Max.Y + margin, z);
                    Ribbon(levelMesh, a, b, width);
                    Ribbon(levelMesh, b, c, width);
                    Ribbon(levelMesh, c, d, width);
                    Ribbon(levelMesh, d, a, width);
                    _labels.Add((ToView(a), level.Name + "  " + Cos(level.Elevation), false));
                }

                if (!levelMesh.IsEmpty)
                {
                    guides.Children.Add(new GeometryModel3D(Convert(levelMesh), MaterialOf(0xFF9AA7B4, 0)) { BackMaterial = MaterialOf(0xFF9AA7B4, 0) });
                }
            }

            return guides;
        }

        private static void Ribbon(Mesh3 mesh, Point3 a, Point3 b, double width)
        {
            Vector2 d = b.Plan - a.Plan;
            if (d.Length < 1e-6)
            {
                return;
            }

            Vector2 n = d.Normalized().PerpendicularLeft() * (width / 2);
            var p0 = new Point3(a.Plan - n, a.Z);
            var p1 = new Point3(b.Plan - n, b.Z);
            var p2 = new Point3(b.Plan + n, b.Z);
            var p3 = new Point3(a.Plan + n, a.Z);
            mesh.AddTriangle(p0, p1, p2, Point3.UnitZ);
            mesh.AddTriangle(p0, p2, p3, Point3.UnitZ);
        }

        private static void Ring(Mesh3 mesh, Point3 center, double radius, double width)
        {
            const int n = 24;
            for (int i = 0; i < n; i++)
            {
                double a0 = 2 * Math.PI * i / n;
                double a1 = 2 * Math.PI * (i + 1) / n;
                Ribbon(mesh, new Point3(center.X + (radius * Math.Cos(a0)), center.Y + (radius * Math.Sin(a0)), center.Z),
                    new Point3(center.X + (radius * Math.Cos(a1)), center.Y + (radius * Math.Sin(a1)), center.Z), width);
            }
        }

        private static string Cos(double elevation) =>
            (elevation >= 0 ? "+" : "−") + (Math.Abs(elevation) / 1000).ToString("0.000", CultureInfo.InvariantCulture);

        // ---------- Chọn + tay nắm ----------

        private void UpdateSelection()
        {
            long selected = ViewModel?.SelectedHandle ?? 0;
            foreach (KeyValuePair<GeometryModel3D, BimElement> pair in _models)
            {
                Material normal = MaterialOf(pair.Value.Color, pair.Value.Transparency);
                Material wanted = pair.Value.Handle == selected && selected != 0 ? _highlight : normal;
                if (!ReferenceEquals(pair.Key.Material, wanted))
                {
                    pair.Key.Material = wanted;
                }

                pair.Key.Transform = null;
            }

            BuildGizmo();
        }

        private BimElement? Selected => ViewModel?.Selected;

        private void BuildGizmo()
        {
            _gizmoParts.Clear();
            _gizmoVisual.Transform = null;
            BimElement? element = Selected;
            if (element is null || (!element.CanMove && element.HeightKey.Length == 0))
            {
                _gizmoVisual.Content = null;
                return;
            }

            double length = Math.Max(300, _camera.Distance * 0.07);
            double thick = length / 14;
            var group = new Model3DGroup();
            Point3 anchor = element.Anchor;

            void Arrow(string axis, Vector2 direction, uint color)
            {
                var mesh = new Mesh3();
                mesh.AddBox(anchor.Plan, direction, 0, length, -thick / 2, thick / 2, anchor.Z - (thick / 2), anchor.Z + (thick / 2));
                mesh.AddBox(anchor.Plan, direction, length, length * 1.25, -thick * 1.5, thick * 1.5, anchor.Z - (thick * 1.5), anchor.Z + (thick * 1.5));
                Add(axis, mesh, color);
            }

            void Add(string axis, Mesh3 mesh, uint color)
            {
                Material material = MaterialOf(color, 0);
                var model = new GeometryModel3D(Convert(mesh), material) { BackMaterial = material };
                _gizmoParts[model] = axis;
                group.Children.Add(model);
            }

            if (element.CanMove)
            {
                if (element.SlideDirection.HasValue)
                {
                    Vector2 u = element.SlideDirection.Value.Normalized();
                    Arrow("slide", u, 0xFFE0A100);
                    Arrow("slide", -u, 0xFFE0A100);
                }
                else
                {
                    Arrow("x", Vector2.UnitX, 0xFFD64545);
                    Arrow("y", Vector2.UnitY, 0xFF3FA34D);
                    var plate = new Mesh3();
                    plate.AddBox(anchor.Plan, Vector2.UnitX, length * 0.15, length * 0.45, length * 0.15, length * 0.45, anchor.Z - (thick / 3), anchor.Z + (thick / 3));
                    Add("xy", plate, 0xFFF2B233);
                }
            }

            if (element.HeightKey.Length > 0)
            {
                double z = DragRules.HandleZ(element);
                var mesh = new Mesh3();
                mesh.AddBox(anchor.Plan, Vector2.UnitX, -thick / 2, thick / 2, -thick / 2, thick / 2, z, z + length);
                mesh.AddBox(anchor.Plan, Vector2.UnitX, -thick * 1.5, thick * 1.5, -thick * 1.5, thick * 1.5, z + length, z + (length * 1.25));
                Add("z", mesh, 0xFF3C78D8);
            }

            _gizmoVisual.Content = group;
        }

        // ---------- Chuột / phím ----------

        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e);
            Focus();
            Point p = e.GetPosition(this);
            _down = p;
            _last = p;
            if (e.ChangedButton == MouseButton.Left && e.ClickCount == 2)
            {
                if (Pick(p) is BimElement hit)
                {
                    ZoomTo(hit.Handle);
                }

                return;
            }

            if (e.ChangedButton == MouseButton.Left && GizmoAt(p) is string axis && Selected != null)
            {
                StartGizmo(axis, p);
            }
            else if (e.ChangedButton == MouseButton.Middle)
            {
                _mode = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? DragMode.Pan : DragMode.Orbit;
            }
            else if (e.ChangedButton == MouseButton.Right)
            {
                _mode = DragMode.Pan;
            }
            else if (e.ChangedButton == MouseButton.Left)
            {
                _mode = DragMode.Pending;
            }

            CaptureMouse();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Point p = e.GetPosition(this);
            double dx = p.X - _last.X;
            double dy = p.Y - _last.Y;
            if (_mode == DragMode.Pending && (Math.Abs(p.X - _down.X) > 4 || Math.Abs(p.Y - _down.Y) > 4))
            {
                _mode = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? DragMode.Pan : DragMode.Orbit;
            }

            switch (_mode)
            {
                case DragMode.Orbit:
                    _camera.Yaw -= dx * 0.008;
                    _camera.Pitch = Math.Max(MinPitch, Math.Min(MaxPitch, _camera.Pitch + (dy * 0.008)));
                    ApplyCamera();
                    break;
                case DragMode.Pan:
                    Pan(dx, dy);
                    break;
                case DragMode.Gizmo:
                    DragGizmo(p);
                    break;
            }

            _last = p;
        }

        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            base.OnMouseUp(e);
            Point p = e.GetPosition(this);
            if (_mode == DragMode.Pending && e.ChangedButton == MouseButton.Left)
            {
                BimElement? hit = Pick(p);
                ViewModel?.Select(hit?.Handle ?? 0, toCad: hit != null);
            }
            else if (_mode == DragMode.Gizmo)
            {
                EndGizmo();
            }

            _mode = DragMode.None;
            ReleaseMouseCapture();
            e.Handled = true;
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e);
            double factor = e.Delta > 0 ? 0.82 : 1 / 0.82;
            Point p = e.GetPosition(this);
            Point3 focus = HitPoint(p) ?? PlanePoint(p, _camera.Target) ?? _camera.Target;
            Point3 target = focus + ((_camera.Target - focus) * factor);
            _camera.TargetX = target.X;
            _camera.TargetY = target.Y;
            _camera.TargetZ = target.Z;
            _camera.Distance = Math.Max(200, _camera.Distance * factor);
            ApplyCamera();
            e.Handled = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            Model3dViewModel? vm = ViewModel;
            switch (e.Key)
            {
                case Key.F:
                    ZoomExtents();
                    break;
                case Key.Escape:
                    vm?.Select(0, toCad: false);
                    break;
                case Key.H:
                    if (vm?.HideSelectedCommand.CanExecute(null) == true)
                    {
                        vm.HideSelectedCommand.Execute(null);
                    }

                    break;
                case Key.I:
                    if (vm?.IsolateSelectedCommand.CanExecute(null) == true)
                    {
                        vm.IsolateSelectedCommand.Execute(null);
                    }

                    break;
                default:
                    return;
            }

            e.Handled = true;
        }

        private void Pan(double dx, double dy)
        {
            (Point3 right, Point3 up, _) = Basis();
            double scale = PixelSize();
            Point3 move = (right * (-dx * scale)) + (up * (dy * scale));
            _camera.TargetX += move.X;
            _camera.TargetY += move.Y;
            _camera.TargetZ += move.Z;
            ApplyCamera();
        }

        private void ZoomTo(long handle)
        {
            Box3 box = Box3.Empty;
            foreach (BimElement element in ViewModel?.Scene.ByHandle(handle) ?? Enumerable.Empty<BimElement>())
            {
                box = box.Union(element.Bounds);
            }

            if (box.IsEmpty)
            {
                return;
            }

            bool ortho = _camera.Orthographic;
            _camera = Bim3dCamera.Fit(box.Grow(800), _camera.Yaw, _camera.Pitch, FieldOfView);
            _camera.Orthographic = ortho;
            ApplyCamera();
        }

        private void StartGizmo(string axis, Point p)
        {
            BimElement element = Selected!;
            _mode = DragMode.Gizmo;
            _axis = axis;
            _planDelta = Vector2.Zero;
            Point3 anchor = element.Anchor;
            double z = axis == "z" ? DragRules.HandleZ(element) : anchor.Z;
            _dragZ = z;
            _planePoint = ToView(new Point3(anchor.X, anchor.Y, z));
            if (axis == "z")
            {
                Point3 dir = _camera.Direction;
                var horizontal = new Vector3D(dir.X, dir.Y, 0);
                _planeNormal = horizontal.Length < 1e-6 ? new Vector3D(1, 0, 0) : horizontal;
            }
            else
            {
                _planeNormal = new Vector3D(0, 0, 1);
            }

            _dragStart = RayPlane(p) ?? _planePoint;
        }

        private void DragGizmo(Point p)
        {
            BimElement? element = Selected;
            Model3dViewModel? vm = ViewModel;
            if (element is null || vm is null || !(RayPlane(p) is Point3D hit))
            {
                return;
            }

            Vector3D d = hit - _dragStart;
            string label = string.Empty;
            if (_axis == "z")
            {
                (double z, string snapped) = DragRules.SnapElevation(_dragZ + d.Z, vm.Scene.Levels, PixelSize() * 12);
                double handle = DragRules.HandleZ(element);
                _gizmoVisual.Transform = new TranslateTransform3D(0, 0, z - handle);
                double value = element.HeightKey == BimEditKeys.TopElevation ? z : z - element.HeightBase;
                vm.Status = "Kéo đứng: " + Math.Round(value).ToString(CultureInfo.InvariantCulture) + " mm" + (snapped.Length > 0 ? " — " + snapped : string.Empty);
                _planDelta = Vector2.Zero;
                _dragZ2 = z;
                return;
            }

            var plan = new Vector2(d.X, d.Y);
            switch (_axis)
            {
                case "x":
                    plan = new Vector2(Math.Round(plan.X / DragRules.Step) * DragRules.Step, 0);
                    break;
                case "y":
                    plan = new Vector2(0, Math.Round(plan.Y / DragRules.Step) * DragRules.Step);
                    break;
                case "slide":
                    plan = DragRules.Slide(plan, element.SlideDirection ?? Vector2.UnitX);
                    break;
                default:
                {
                    Vector2 anchor = element.Anchor.Plan;
                    SnapResult snap = DragRules.Snap(anchor + plan, vm.Scene.GridNodes, vm.Scene.GridSegments, PixelSize() * 12);
                    plan = snap.Point - anchor;
                    label = snap.Label;
                    break;
                }
            }

            _planDelta = plan;
            _preview.OffsetX = plan.X;
            _preview.OffsetY = plan.Y;
            _preview.OffsetZ = 0;
            if (_byHandle.TryGetValue(element.Handle, out List<GeometryModel3D>? models))
            {
                foreach (GeometryModel3D model in models)
                {
                    model.Transform = _preview;
                }
            }

            _gizmoVisual.Transform = _preview;
            vm.Status = string.Format(CultureInfo.InvariantCulture, "Dời: {0:0}, {1:0} mm", plan.X, plan.Y) + (label.Length > 0 ? " — hút " + label : string.Empty);
        }

        private double _dragZ2 = double.NaN;

        private void EndGizmo()
        {
            BimElement? element = Selected;
            Model3dViewModel? vm = ViewModel;
            double z = double.IsNaN(_dragZ2) ? (element is null ? 0 : DragRules.HandleZ(element)) : _dragZ2;
            _dragZ2 = double.NaN;
            if (element is null || vm is null)
            {
                return;
            }

            BimEdit? edit = DragRules.FromDrag(element, _planDelta, z);
            if (edit is null)
            {
                UpdateSelection();
                return;
            }

            vm.ApplyDrag(edit); // hình giữ chỗ mới tới khi bản vẽ cập nhật → dựng lại
        }

        // ---------- Camera + chiếu ----------

        private void ApplyCamera()
        {
            Point3 eye = _camera.Eye - _origin;
            Point3 dir = _camera.Direction * _camera.Distance;
            var position = new Point3D(eye.X, eye.Y, eye.Z);
            var look = new Vector3D(dir.X, dir.Y, dir.Z);
            double near = Math.Max(5, _camera.Distance / 2000);
            double far = Math.Max(1e6, _camera.Distance * 200);
            if (_camera.Orthographic)
            {
                // Chiếu song song: lùi mắt nhìn ra xa (không cắt mất phần trước đích), bề rộng nhìn theo khoảng cách.
                Point3 back = _camera.Target - _origin - (_camera.Direction * (_camera.Distance + (far / 4)));
                _orthographic.Position = new Point3D(back.X, back.Y, back.Z);
                _orthographic.LookDirection = look;
                _orthographic.Width = 2 * _camera.Distance * Math.Tan(FieldOfView * Math.PI / 360);
                _orthographic.NearPlaneDistance = 1;
                _orthographic.FarPlaneDistance = far * 2;
                if (!ReferenceEquals(_viewport.Camera, _orthographic))
                {
                    _viewport.Camera = _orthographic;
                }
            }
            else
            {
                _perspective.Position = position;
                _perspective.LookDirection = look;
                _perspective.NearPlaneDistance = near;
                _perspective.FarPlaneDistance = far;
                if (!ReferenceEquals(_viewport.Camera, _perspective))
                {
                    _viewport.Camera = _perspective;
                }
            }

            DrawLabels();
        }

        private (Point3 Right, Point3 Up, Point3 Forward) Basis()
        {
            Point3 forward = _camera.Direction;
            Point3 right = forward.Cross(Point3.UnitZ).Normalized();
            if (right.Length < 0.5)
            {
                right = new Point3(Math.Cos(_camera.Yaw + (Math.PI / 2)), Math.Sin(_camera.Yaw + (Math.PI / 2)), 0);
            }

            Point3 up = right.Cross(forward).Normalized();
            return (right, up, forward);
        }

        /// <summary>Kích thước một điểm ảnh tại khoảng cách đích (mm).</summary>
        private double PixelSize()
        {
            double width = Math.Max(ActualWidth, 1);
            return 2 * _camera.Distance * Math.Tan(FieldOfView * Math.PI / 360) / width;
        }

        /// <summary>Điểm 3D (toạ độ hiển thị, đã trừ gốc) → điểm màn hình; null = sau lưng camera.</summary>
        private Point? Project(Point3D point)
        {
            (Point3 right, Point3 up, Point3 forward) = Basis();
            Point3 eye = _camera.Eye - _origin;
            var d = new Point3(point.X - eye.X, point.Y - eye.Y, point.Z - eye.Z);
            double x = d.Dot(right);
            double y = d.Dot(up);
            double z = d.Dot(forward);
            double w = Math.Max(ActualWidth, 1);
            double h = Math.Max(ActualHeight, 1);
            double half = Math.Tan(FieldOfView * Math.PI / 360);
            if (_camera.Orthographic)
            {
                double scale = w / (2 * _camera.Distance * half);
                return new Point((w / 2) + (x * scale), (h / 2) - (y * scale));
            }

            if (z < 1)
            {
                return null;
            }

            double f = (w / 2) / half;
            return new Point((w / 2) + (x / z * f), (h / 2) - (y / z * f));
        }

        /// <summary>Tia từ điểm màn hình (toạ độ hiển thị).</summary>
        private (Point3D Origin, Vector3D Direction) Ray(Point p)
        {
            (Point3 right, Point3 up, Point3 forward) = Basis();
            Point3 eye = _camera.Eye - _origin;
            double w = Math.Max(ActualWidth, 1);
            double h = Math.Max(ActualHeight, 1);
            double half = Math.Tan(FieldOfView * Math.PI / 360);
            double sx = (p.X - (w / 2)) / (w / 2);
            double sy = -(p.Y - (h / 2)) / (w / 2);
            if (_camera.Orthographic)
            {
                double extent = _camera.Distance * half;
                Point3 o = eye + (right * (sx * extent)) + (up * (sy * extent));
                return (new Point3D(o.X, o.Y, o.Z), new Vector3D(forward.X, forward.Y, forward.Z));
            }

            Point3 dir = (forward + (right * (sx * half)) + (up * (sy * half))).Normalized();
            return (new Point3D(eye.X, eye.Y, eye.Z), new Vector3D(dir.X, dir.Y, dir.Z));
        }

        private Point3D? RayPlane(Point p)
        {
            (Point3D o, Vector3D d) = Ray(p);
            double denom = Vector3D.DotProduct(d, _planeNormal);
            if (Math.Abs(denom) < 1e-9)
            {
                return null;
            }

            double t = Vector3D.DotProduct(_planePoint - o, _planeNormal) / denom;
            return t < 0 ? (Point3D?)null : o + (d * t);
        }

        /// <summary>Điểm trên mặt phẳng ngang qua <paramref name="through"/> (toạ độ thật).</summary>
        private Point3? PlanePoint(Point p, Point3 through)
        {
            (Point3D o, Vector3D d) = Ray(p);
            double z = through.Z - _origin.Z;
            if (Math.Abs(d.Z) < 1e-9)
            {
                return null;
            }

            double t = (z - o.Z) / d.Z;
            if (t < 0)
            {
                return null;
            }

            Point3D hit = o + (d * t);
            return new Point3(hit.X + _origin.X, hit.Y + _origin.Y, hit.Z + _origin.Z);
        }

        private Point3? HitPoint(Point p)
        {
            Point3D? hit = null;
            VisualTreeHelper.HitTest(_viewport, null, result =>
            {
                if (result is RayMeshGeometry3DHitTestResult mesh && mesh.ModelHit is GeometryModel3D model && _models.ContainsKey(model))
                {
                    hit = mesh.PointHit;
                    return HitTestResultBehavior.Stop;
                }

                return HitTestResultBehavior.Continue;
            }, new PointHitTestParameters(p));
            return hit is Point3D h ? new Point3(h.X + _origin.X, h.Y + _origin.Y, h.Z + _origin.Z) : (Point3?)null;
        }

        private BimElement? Pick(Point p)
        {
            BimElement? element = null;
            VisualTreeHelper.HitTest(_viewport, null, result =>
            {
                if (result is RayMeshGeometry3DHitTestResult mesh && mesh.ModelHit is GeometryModel3D model && _models.TryGetValue(model, out BimElement? found))
                {
                    element = found;
                    return HitTestResultBehavior.Stop;
                }

                return HitTestResultBehavior.Continue;
            }, new PointHitTestParameters(p));
            return element;
        }

        private string? GizmoAt(Point p)
        {
            string? axis = null;
            VisualTreeHelper.HitTest(_viewport, null, result =>
            {
                if (result is RayMeshGeometry3DHitTestResult mesh && mesh.ModelHit is GeometryModel3D model && _gizmoParts.TryGetValue(model, out string? part))
                {
                    axis = part;
                    return HitTestResultBehavior.Stop;
                }

                return HitTestResultBehavior.Continue;
            }, new PointHitTestParameters(p));
            return axis;
        }

        private Point3D ToView(Point3 p) => new Point3D(p.X - _origin.X, p.Y - _origin.Y, p.Z - _origin.Z);

        private Box3 VisibleBounds()
        {
            Model3dViewModel? vm = ViewModel;
            Box3 box = Box3.Empty;
            if (vm is null)
            {
                return box;
            }

            foreach (BimElement element in vm.Scene.Elements.Where(vm.Filter.IsVisible))
            {
                box = box.Union(element.Bounds);
            }

            if (vm.Box.Enabled && !box.IsEmpty)
            {
                Box3 clip = vm.Box.Box;
                box = new Box3(Point3.Max(box.Min, clip.Min), Point3.Min(box.Max, clip.Max));
            }

            return box.IsEmpty ? vm.Scene.Bounds() : box;
        }

        private void DrawLabels()
        {
            _overlay.Children.Clear();
            var text = new SolidColorBrush(Color.FromRgb(0x2F, 0x3E, 0x4C));
            var paper = new SolidColorBrush(Color.FromArgb(0xE6, 0xFF, 0xFF, 0xFF));
            var ring = new SolidColorBrush(Color.FromRgb(0x5B, 0x7A, 0x99));
            foreach ((Point3D point, string label, bool bubble) in _labels)
            {
                if (!(Project(point) is Point screen) || screen.X < -50 || screen.Y < -50 || screen.X > ActualWidth + 50 || screen.Y > ActualHeight + 50)
                {
                    continue;
                }

                var block = new TextBlock { Text = label, Foreground = text, FontSize = 11, FontWeight = bubble ? FontWeights.SemiBold : FontWeights.Normal };
                var border = new Border
                {
                    Child = block,
                    Background = paper,
                    BorderBrush = ring,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(bubble ? 9 : 2),
                    Padding = new Thickness(bubble ? 5 : 4, 0, bubble ? 5 : 4, 1),
                };
                border.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                Canvas.SetLeft(border, screen.X - (bubble ? border.DesiredSize.Width / 2 : 0));
                Canvas.SetTop(border, screen.Y - (border.DesiredSize.Height / 2));
                _overlay.Children.Add(border);
            }
        }
    }
}
