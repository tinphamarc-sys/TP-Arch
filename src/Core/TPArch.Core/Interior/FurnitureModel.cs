using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Core.Interior
{
    /// <summary>
    /// Một mẫu đồ trong thư viện, MỘT file .dwg đủ ba mặt (spec furniture-free-place câu 7, 11). Mỗi mặt là <see cref="DoorSample"/> dạng "giãn hai chiều" (gốc = góc dưới trái khung bao) đúng như
    /// lúc nhìn hình chiếu: mặt bằng lưng tường ở TRÊN, mặt đứng nhìn từ trong phòng, mặt bên lưng ở TRÁI. Cũng được ghi vào định nghĩa block trên bản vẽ — đổi cỡ được cả khi máy không có file thư viện.
    /// </summary>
    [DataContract]
    public sealed class FurnitureModel
    {
        public const int CurrentVersion = 1;

        public FurnitureModel()
        {
            SetDefaults();
        }

        [DataMember(Name = "version", Order = 1)]
        public int Version { get; set; }

        [DataMember(Name = "code", Order = 2)]
        public string Code { get; set; } = null!;

        [DataMember(Name = "name", Order = 3)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "topic", Order = 4)]
        public string Topic { get; set; } = null!;

        [DataMember(Name = "width", Order = 5)]
        public double Width { get; set; }

        [DataMember(Name = "depth", Order = 6)]
        public double Depth { get; set; }

        /// <summary>0 = chưa biết (mẫu chỉ có mặt bằng).</summary>
        [DataMember(Name = "height", Order = 7)]
        public double Height { get; set; }

        [DataMember(Name = "elevation", Order = 8, EmitDefaultValue = false)]
        public double Elevation { get; set; }

        [DataMember(Name = "clear", Order = 9, EmitDefaultValue = false)]
        public double Clear { get; set; }

        [DataMember(Name = "middle", Order = 10, EmitDefaultValue = false)]
        public double Middle { get; set; }

        /// <summary>Cố định = không đổi cỡ (bồn cầu, máy giặt…); không = giãn như cửa, giữ dày ván / khung (câu 3).</summary>
        [DataMember(Name = "fixed", Order = 11, EmitDefaultValue = false)]
        public bool Fixed { get; set; }

        [DataMember(Name = "plan", Order = 12, EmitDefaultValue = false)]
        public DoorSample? Plan { get; set; }

        [DataMember(Name = "front", Order = 13, EmitDefaultValue = false)]
        public DoorSample? Front { get; set; }

        [DataMember(Name = "side", Order = 14, EmitDefaultValue = false)]
        public DoorSample? Side { get; set; }

        /// <summary>File .dwg / block thường (không phải mẫu của tool): chỉ dùng để vẽ hình trên panel, đặt ra bản vẽ vẫn là block gốc.</summary>
        [DataMember(Name = "loose", Order = 15, EmitDefaultValue = false)]
        public bool Loose { get; set; }

        public DoorSample? Face(FurnitureView view) => view == FurnitureView.Plan ? Plan : view == FurnitureView.Front ? Front : Side;

        public void SetFace(FurnitureView view, DoorSample? sample)
        {
            switch (view)
            {
                case FurnitureView.Plan:
                    Plan = sample;
                    break;
                case FurnitureView.Front:
                    Front = sample;
                    break;
                default:
                    Side = sample;
                    break;
            }
        }

        /// <summary>Bản riêng để sửa; các mặt dùng chung (không ai sửa thẳng nét của mẫu).</summary>
        public FurnitureModel Copy() => (FurnitureModel)MemberwiseClone();

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Code ??= string.Empty;
            Name ??= string.Empty;
            Topic ??= string.Empty;
        }

        private void SetDefaults()
        {
            Version = CurrentVersion;
            Code = string.Empty;
            Name = string.Empty;
            Topic = string.Empty;
        }
    }

    /// <summary>Khóa lưu mẫu đồ: NOD của file thư viện và từ điển mở rộng của định nghĩa block trên bản vẽ.</summary>
    public static class FurnitureModelStorage
    {
        public const string DataType = "tpa.furnlib";

        public const string Key = "TPA_FURNLIB";

        public static readonly EnvelopeSerializer<FurnitureModel> Serializer = new EnvelopeSerializer<FurnitureModel>(DataType, FurnitureModel.CurrentVersion);
    }

    /// <summary>Lấy mẫu từ bản vẽ (tách hình, nhận mặt), giãn, hình ba mặt, tên block. Thuần — test <c>FurnitureModelTests</c>.</summary>
    public static class FurnitureModelRules
    {
        /// <summary>Loại của món vừa lấy khi đang xem "Tất cả".</summary>
        public const string NewTopic = "Mới lấy";

        /// <summary>Hai hình cách nhau dưới số này (mm) mà không khớp cỡ như hai mặt → coi là hai phần của cùng một hình (bàn + ghế kéo ra).</summary>
        private const double PartGap = 150;

        private const string FaceStyle = DoorViewKind.Elevation; // giãn cả hai chiều

        private static readonly FurnitureView[] Views = { FurnitureView.Plan, FurnitureView.Front, FurnitureView.Side };

        /// <summary>Nhóm hay đặt theo cỡ phòng → giãn; còn lại (thiết bị, ghế, cây…) → cố định. So không dấu, theo từ.</summary>
        private static readonly string[] StretchWords = { "tu", "ke", "ban", "bep", "vach", "guong", "giuong", "tham", "rem", "cabin", "quay", "dao" };

        /// <summary>
        /// Nét người dùng chọn → tối đa ba hình, xếp trái sang phải. <paramref name="parts"/> = từng đối tượng đã chọn (block = một phần; nét lẻ = mỗi nét một phần): phần chồng / chạm nhau gộp một hình.
        /// </summary>
        public static List<List<DoorSampleShape>> Cluster(IEnumerable<IReadOnlyList<DoorSampleShape>> parts)
        {
            List<Group> groups = (parts ?? Enumerable.Empty<IReadOnlyList<DoorSampleShape>>())
                .Select(p => p.Where(s => !s.IsText && s.Points().Any(l => l.Count >= 2)).ToList()).Where(p => p.Count > 0).Select(p => new Group(p)).ToList();
            Dictionary<DoorSampleShape, int> order = groups.SelectMany(g => g.Shapes).Select((s, i) => (s, i)).ToDictionary(p => p.s, p => p.i);
            Join(groups, (a, b) => a.Gap(b) <= 1);
            while (groups.Count > 3)
            {
                JoinClosest(groups);
            }

            while (groups.Count > 1 && !(groups.Count == 3 && Match(groups) != null) && Closest(groups) is (int i, int j, double gap) && gap <= PartGap && !LooksLikeViews(groups[i], groups[j]))
            {
                groups[i].Add(groups[j]);
                groups.RemoveAt(j);
            }

            return groups.OrderBy(g => g.MinX).ThenByDescending(g => g.MaxY)
                .Select(g => g.Shapes.OrderBy(s => order[s]).ToList()).ToList(); // giữ thứ tự vẽ (vùng tô nằm dưới nét)
        }

        /// <summary>
        /// Hình nào là mặt nào: một hình = <paramref name="single"/>; hai hình cùng bề rộng = mặt bằng + mặt đứng (mặt đứng ở trên); hình thứ ba khớp sâu × cao = mặt bên. Không khớp → theo thứ tự
        /// trái sang phải.
        /// </summary>
        /// <param name="single">Mặt của hình lẻ: đang đặt trên mặt cắt / mặt đứng thì đó là mặt đang vẽ.</param>
        public static Dictionary<FurnitureView, List<DoorSampleShape>> Recognize(IReadOnlyList<List<DoorSampleShape>> clusters, FurnitureView single = FurnitureView.Plan)
        {
            List<Group> groups = (clusters ?? Array.Empty<List<DoorSampleShape>>()).Take(3).Select(c => new Group(c)).ToList();
            FurnitureView[] order = groups.Count == 3 ? Match(groups) ?? Views
                : groups.Count == 2 ? Pair(groups[0], groups[1])
                : new[] { single };
            var result = new Dictionary<FurnitureView, List<DoorSampleShape>>();
            for (int i = 0; i < groups.Count; i++)
            {
                result[order[i]] = groups[i].Shapes;
            }

            return result;
        }

        /// <summary>Mẫu mới từ các mặt vừa lấy, cỡ theo nét quét. Không có nét → null.</summary>
        /// <param name="width">Rộng khi hình đã lấy không cho biết (chỉ có mặt bên); <paramref name="depth"/>: sâu khi chỉ có mặt đứng. 0 = không biết.</param>
        public static FurnitureModel? Create(IReadOnlyDictionary<FurnitureView, List<DoorSampleShape>> faces, double width = 0, double depth = 0)
        {
            if (faces is null)
            {
                throw new ArgumentNullException(nameof(faces));
            }

            var model = new FurnitureModel();
            foreach (KeyValuePair<FurnitureView, List<DoorSampleShape>> face in faces)
            {
                model.SetFace(face.Key, DoorSamples.Normalize(FaceStyle, face.Value));
            }

            double Pick(params double?[] sizes) => Math.Round(sizes.FirstOrDefault(s => s > 0) ?? 0, 1);
            model.Width = Pick(model.Plan?.Width, model.Front?.Width, width);
            model.Depth = Pick(model.Plan?.Height, model.Side?.Width, depth);
            model.Height = Pick(model.Front?.Height, model.Side?.Height);
            return model.Width >= 1 && model.Depth >= 1 ? model : null;
        }

        /// <summary>
        /// Hình để xem của file .dwg / block thường (gốc = giữa cạnh sát tường, mặt trước hướng +Y): xoay 180° cho lưng tường ở trên như mẫu của tool. Quá nhiều nét / không có nét → null.
        /// </summary>
        public static FurnitureModel? FromBlock(IReadOnlyList<DoorSampleShape> shapes, int maxShapes = 600)
        {
            if (shapes is null || shapes.Count == 0 || shapes.Count > maxShapes)
            {
                return null;
            }

            FurnitureModel? model = Create(new Dictionary<FurnitureView, List<DoorSampleShape>> { [FurnitureView.Plan] = Mapped(shapes.Where(s => !s.IsText), p => -p) });
            if (model != null)
            {
                model.Loose = true;
            }

            return model;
        }

        /// <summary>Quét lại một mặt: thay hình, cỡ của mẫu giữ nguyên (hình giãn theo); số chưa biết thì lấy từ nét mới.</summary>
        public static FurnitureModel WithFace(FurnitureModel model, FurnitureView view, IEnumerable<DoorSampleShape> shapes)
        {
            FurnitureModel copy = (model ?? throw new ArgumentNullException(nameof(model))).Copy();
            if (DoorSamples.Normalize(FaceStyle, shapes) is DoorSample sample)
            {
                copy.SetFace(view, sample);
                if (copy.Height <= 0 && view != FurnitureView.Plan)
                {
                    copy.Height = Math.Round(sample.Height, 1);
                }
            }

            return copy;
        }

        /// <summary>Lật gương hình một mặt.</summary>
        public static FurnitureModel FlipFace(FurnitureModel model, FurnitureView view)
        {
            FurnitureModel copy = (model ?? throw new ArgumentNullException(nameof(model))).Copy();
            if (copy.Face(view) is DoorSample sample)
            {
                copy.SetFace(view, DoorSamples.Transformed(sample, DoorSampleTransform.FlipX));
            }

            return copy;
        }

        /// <summary>Xoay hình một mặt 90° (mặt bằng lấy vào chưa đúng lưng tường). Mặt bằng → rộng và sâu đổi chỗ.</summary>
        public static FurnitureModel TurnFace(FurnitureModel model, FurnitureView view)
        {
            FurnitureModel copy = (model ?? throw new ArgumentNullException(nameof(model))).Copy();
            if (copy.Face(view) is DoorSample sample)
            {
                copy.SetFace(view, DoorSamples.Transformed(sample, DoorSampleTransform.Rotate));
                if (view == FurnitureView.Plan)
                {
                    (copy.Width, copy.Depth) = (copy.Depth, copy.Width);
                }
            }

            return copy;
        }

        /// <summary>
        /// Hình một mặt ở cỡ món, theo hệ toạ độ của <see cref="FurnitureFigures"/> (<see cref="FurnitureView"/>): mặt bằng y = 0 áp tường; mặt đứng / mặt bên y = 0 là đáy. Mặt chưa có → khung bao.
        /// </summary>
        public static List<DoorSampleShape> Figure(FurnitureModel model, FurnitureView view, double width, double depth, double height)
        {
            if (model is null)
            {
                throw new ArgumentNullException(nameof(model));
            }

            double w = Math.Max(1, view == FurnitureView.Side ? depth : width), h = Math.Max(1, view == FurnitureView.Plan ? depth : height);
            if (!(model.Face(view) is DoorSample sample) || sample.Shapes.Count == 0)
            {
                double x0 = view == FurnitureView.Side ? 0 : -w / 2;
                return new List<DoorSampleShape>
                {
                    DoorSampleShape.Curve(new[] { At(x0, 0), At(x0 + w, 0), At(x0 + w, h), At(x0, h) }, true),
                };
            }

            bool same = Math.Abs(w - sample.Width) < 0.5 && Math.Abs(h - sample.Height) < 0.5;
            List<DoorSampleShape> shapes = same ? sample.Shapes : DoorSamples.Fit(new DoorSample
            {
                View = FaceStyle,
                Width = sample.Width,
                Height = sample.Height,
                Left = sample.Left,
                Right = sample.Right,
                Bottom = sample.Bottom,
                Top = sample.Top,
                XCuts = sample.XCuts,
                YCuts = sample.YCuts,
                Shapes = sample.Shapes.Select(Straightened).ToList(), // cung giãn lệch hai chiều không còn là cung tròn → chia điểm
            }, w, h);
            return view == FurnitureView.Plan ? Mapped(shapes, p => new Vector2((w / 2) - p.X, h - p.Y))
                : view == FurnitureView.Front ? DoorSamples.MirrorAboutY(Mapped(shapes, p => new Vector2(p.X - (w / 2), p.Y)))
                : shapes;
        }

        /// <summary>Nét của một mặt thành chuỗi điểm (hình tạm, ô hình, NÂNG CAO); vùng tô / hatch bỏ.</summary>
        public static List<(IReadOnlyList<Vector2> Points, bool Closed)> Strokes(FurnitureModel model, FurnitureView view, double width, double depth, double height)
        {
            var result = new List<(IReadOnlyList<Vector2> Points, bool Closed)>();
            foreach (DoorSampleShape shape in Figure(model, view, width, depth, height).Where(s => !s.IsHatch && !s.IsText))
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    List<Vector2> points = DoorSamples.Flatten(loop, shape.Closed, 2);
                    if (points.Count >= 2)
                    {
                        result.Add((points, shape.Closed));
                    }
                }
            }

            return result;
        }

        /// <summary>Cùng hình + cùng Giãn / Cố định (không so số đo — số đo là của từng món).</summary>
        public static bool SameLook(FurnitureModel? a, FurnitureModel? b) => ReferenceEquals(a, b)
            || (a != null && b != null && a.Fixed == b.Fixed && Look(a) == Look(b));

        private static string Look(FurnitureModel m) => string.Join("|", Views.Select(v => m.Face(v) is DoorSample s ? JsonCodec.Serialize(s) : string.Empty));

        /// <summary>Đoán Giãn | Cố định theo loại + tên món (người dùng đổi được).</summary>
        public static bool GuessFixed(string? topic, string? name)
        {
            if (string.Equals(topic, NewTopic, StringComparison.OrdinalIgnoreCase))
            {
                topic = string.Empty;
            }

            var words = new HashSet<string>(MoldingLibraryRules.Fold(topic + " " + name).Split(new[] { ' ', ',', '.', '-', '_', '+', '(', ')' }, StringSplitOptions.RemoveEmptyEntries));
            return words.Count > 0 && !StretchWords.Any(words.Contains);
        }

        /// <summary>Mã kế tiếp cho món mới của một loại: BC4 → BC5; loại chưa có mã → M1, M2…</summary>
        public static string NextCode(IEnumerable<FurnitureChoice> choices, string? topic)
        {
            List<(string Prefix, int Number, string Topic)> codes = (choices ?? Enumerable.Empty<FurnitureChoice>()).Select(c => (Split(c.Code), c.Topic)).Where(c => c.Item1.Number > 0)
                .Select(c => (c.Item1.Prefix, c.Item1.Number, c.Topic)).ToList();
            string prefix = codes.Where(c => string.Equals(c.Topic, topic ?? string.Empty, StringComparison.OrdinalIgnoreCase))
                .GroupBy(c => c.Prefix, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault() ?? "M";
            int last = codes.Where(c => string.Equals(c.Prefix, prefix, StringComparison.OrdinalIgnoreCase)).Select(c => c.Number).DefaultIfEmpty(0).Max();
            return prefix.ToUpperInvariant() + (last + 1).ToString(System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>
        /// Tên gốc block mặt bằng trên bản vẽ: <c>TPA_NTF_&lt;đường dẫn&gt;_&lt;R&gt;x&lt;S&gt;_&lt;dấu nội dung&gt;</c> — mẫu sửa hình thì ra block khác, đồ đã đặt giữ nguyên hình cũ.
        /// </summary>
        public static string BlockName(string file, FurnitureModel model, double width, double depth)
        {
            return FurnitureAdoption.FileBlock(file) + "_" + FurnitureRules.Mm(width) + "x" + FurnitureRules.Mm(depth) + "_" + Mark(model?.Plan, model?.Fixed == true);
        }

        /// <summary>Dấu nội dung của hình một mặt (8 chữ số): hình đổi thì dấu đổi.</summary>
        internal static string Mark(DoorSample? face, bool isFixed)
        {
            uint hash = 2166136261;
            foreach (char c in JsonCodec.Serialize(face ?? new DoorSample()) + (isFixed ? "c" : "g"))
            {
                hash = unchecked((hash ^ c) * 16777619);
            }

            return hash.ToString("x8");
        }

        private static (string Prefix, int Number) Split(string? code)
        {
            string text = (code ?? string.Empty).Trim();
            int at = text.Length;
            while (at > 0 && text[at - 1] >= '0' && text[at - 1] <= '9')
            {
                at--;
            }

            return at > 0 && at < text.Length && text.Take(at).All(char.IsLetter) && int.TryParse(text.Substring(at), out int number) ? (text.Substring(0, at), number) : (string.Empty, 0);
        }

        private static BulgePoint At(double x, double y) => new BulgePoint(new Vector2(x, y), 0);

        /// <summary>Dời / xoay 180° (không đổi chiều cung).</summary>
        private static List<DoorSampleShape> Mapped(IEnumerable<DoorSampleShape> shapes, Func<Vector2, Vector2> map) => shapes.Select(s =>
        {
            DoorSampleShape moved = s.With(s.Points().Select(l => l.Select(p => new BulgePoint(map(p.Point), p.Bulge))));
            Vector2 turned = map(Vector2.UnitX) - map(Vector2.Zero);
            moved.Angle = s.Angle + (turned.X < 0 ? Math.PI : 0);
            return moved;
        }).ToList();

        private static DoorSampleShape Straightened(DoorSampleShape shape)
        {
            List<List<BulgePoint>> loops = shape.Points();
            return loops.All(l => l.All(p => Math.Abs(p.Bulge) < 1e-9)) ? shape
                : shape.With(loops.Select(l => DoorSamples.Flatten(l, shape.Closed, 1).Select(p => new BulgePoint(p, 0))));
        }

        // ---- nhận mặt

        private static bool Same(double a, double b) => Math.Abs(a - b) <= Math.Max(5, 0.02 * Math.Max(a, b));

        /// <summary>Thứ tự mặt của ba hình khi khớp cỡ (rộng = rộng, sâu = rộng mặt bên, cao = cao); nhiều cách khớp → theo kiểu xếp hình chiếu, rồi trái sang phải. Không khớp → null.</summary>
        private static FurnitureView[]? Match(IReadOnlyList<Group> g)
        {
            FurnitureView[]? best = null;
            int least = int.MaxValue;
            foreach (int[] o in new[] { new[] { 0, 1, 2 }, new[] { 0, 2, 1 }, new[] { 1, 0, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 2, 1, 0 } })
            {
                Group plan = g[o[0]], front = g[o[1]], side = g[o[2]];
                if (!Same(plan.Width, front.Width) || !Same(plan.Height, side.Width) || !Same(front.Height, side.Height))
                {
                    continue;
                }

                int cost = plan.MaxY <= front.MinY + 1 && side.MinX >= front.MaxX - 1 ? 0 // xếp như hình chiếu
                    : 1 + (plan.MinX > front.MinX ? 1 : 0) + (front.MinX > side.MinX ? 1 : 0) + (plan.MinX > side.MinX ? 1 : 0);
                if (cost < least)
                {
                    least = cost;
                    best = new FurnitureView[3];
                    best[o[0]] = FurnitureView.Plan;
                    best[o[1]] = FurnitureView.Front;
                    best[o[2]] = FurnitureView.Side;
                }
            }

            return best;
        }

        private static FurnitureView[] Pair(Group a, Group b)
        {
            bool stacked = Math.Abs(a.CenterY - b.CenterY) > Math.Abs(a.CenterX - b.CenterX);
            if (Same(a.Width, b.Width))
            {
                return stacked && a.CenterY > b.CenterY ? new[] { FurnitureView.Front, FurnitureView.Plan } : new[] { FurnitureView.Plan, FurnitureView.Front };
            }

            return Same(a.Height, b.Height) && !stacked ? new[] { FurnitureView.Front, FurnitureView.Side } : new[] { FurnitureView.Plan, FurnitureView.Front };
        }

        /// <summary>Hai hình đứng thẳng cột cùng rộng / thẳng hàng cùng cao = hai mặt của một món, dù đặt sát nhau.</summary>
        private static bool LooksLikeViews(Group a, Group b) =>
            (Same(a.Width, b.Width) && Math.Abs(a.CenterX - b.CenterX) <= Math.Max(5, a.Width * 0.02))
            || (Same(a.Height, b.Height) && Math.Abs(a.CenterY - b.CenterY) <= Math.Max(5, a.Height * 0.02));

        private static void Join(List<Group> groups, Func<Group, Group, bool> together)
        {
            for (bool again = true; again;)
            {
                again = false;
                for (int i = 0; i < groups.Count; i++)
                {
                    for (int j = groups.Count - 1; j > i; j--)
                    {
                        if (together(groups[i], groups[j]))
                        {
                            groups[i].Add(groups[j]);
                            groups.RemoveAt(j);
                            again = true;
                        }
                    }
                }
            }
        }

        private static (int I, int J, double Gap)? Closest(List<Group> groups)
        {
            (int I, int J, double Gap)? best = null;
            for (int i = 0; i < groups.Count; i++)
            {
                for (int j = i + 1; j < groups.Count; j++)
                {
                    double gap = groups[i].Gap(groups[j]);
                    if (best is null || gap < best.Value.Gap)
                    {
                        best = (i, j, gap);
                    }
                }
            }

            return best;
        }

        private static void JoinClosest(List<Group> groups)
        {
            (int i, int j, double _) = Closest(groups)!.Value;
            groups[i].Add(groups[j]);
            groups.RemoveAt(j);
        }

        private sealed class Group
        {
            public Group(List<DoorSampleShape> shapes)
            {
                Shapes = shapes;
                (Vector2 min, Vector2 max) = DoorSamples.Bounds(shapes);
                (MinX, MinY, MaxX, MaxY) = (min.X, min.Y, max.X, max.Y);
            }

            public List<DoorSampleShape> Shapes { get; private set; }

            public double MinX { get; private set; }

            public double MinY { get; private set; }

            public double MaxX { get; private set; }

            public double MaxY { get; private set; }

            public double Width => MaxX - MinX;

            public double Height => MaxY - MinY;

            public double CenterX => (MinX + MaxX) / 2;

            public double CenterY => (MinY + MaxY) / 2;

            public double Gap(Group o)
            {
                double dx = Math.Max(0, Math.Max(o.MinX - MaxX, MinX - o.MaxX)), dy = Math.Max(0, Math.Max(o.MinY - MaxY, MinY - o.MaxY));
                return Math.Sqrt((dx * dx) + (dy * dy));
            }

            public void Add(Group o)
            {
                Shapes = Shapes.Concat(o.Shapes).ToList();
                (MinX, MinY, MaxX, MaxY) = (Math.Min(MinX, o.MinX), Math.Min(MinY, o.MinY), Math.Max(MaxX, o.MaxX), Math.Max(MaxY, o.MaxY));
            }
        }
    }
}
