using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Lưới trục v2 (spec docs/specs/project/grid-v2.md, ADR-0009): NHÓM trục (song song / quạt / cung đồng tâm) lưu thông số,
    /// trục trong nhóm không lưu toạ độ riêng; nhóm / trục lẻ gắn vào điểm, nút (cặp mã trục) hoặc một trục có sẵn.
    /// Mọi tham chiếu dùng mã (GUID) — đổi tên không mất liên kết. Góc radian, khoảng cách mm, toạ độ lưới.
    /// Hình học tính bằng <see cref="GridLayout"/>.
    /// </summary>
    [DataContract]
    public sealed class GridSystem
    {
        public GridSystem()
        {
            SetDefaults();
        }

        [DataMember(Name = "groups", Order = 1)]
        public List<GridGroup> Groups { get; set; } = null!;

        /// <summary>Trục theo thứ tự: trục cùng nhóm xếp theo thứ tự xuất hiện = thứ tự trong nhóm.</summary>
        [DataMember(Name = "axes", Order = 2)]
        public List<GridAxisDef> Axes { get; set; } = null!;

        /// <summary>Đoạn trục thò ra ngoài giao điểm ngoài cùng (mm).</summary>
        [DataMember(Name = "overhang", Order = 3)]
        public double Overhang { get; set; }

        /// <summary>Bóng tên ở cả hai đầu cho trục không đặt riêng (false = chỉ đầu đầu).</summary>
        [DataMember(Name = "bubbleBothEnds", Order = 4)]
        public bool BubbleBothEnds { get; set; }

        /// <summary>
        /// G6: sửa lưới → cột / dầm / tường đã gắn (<c>host</c>) dời theo (mặc định bật — tắt ở bảng lưới). Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "follow", Order = 5)]
        public bool FollowComponents { get; set; }

        /// <summary>
        /// Bóng tên THEO PHÍA (người dùng chốt 06/12, spec grid-v2 "Bóng trục theo phía"): bật / tắt bóng một đầu trên mini panel = mọi đầu trục CÙNG PHÍA (trục song song /
        /// trục lẻ có đầu cùng hướng ra ngoài; nhóm quạt / cung đồng tâm: cùng nhóm, cùng đầu) cùng đổi — kể cả trục thêm sau. Đứng sau bóng riêng của trục (<see cref="GridAxisDef.Bubble"/>),
        /// trước <see cref="BubbleBothEnds"/>. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "bubbleSides", Order = 6, EmitDefaultValue = false)]
        public List<GridBubbleSide>? BubbleSides { get; set; }

        /// <summary>Chép cách hiện bóng tên (hai đầu + theo phía) từ lưới khác — lưới mới theo lưới chung / mẫu.</summary>
        public void CopyBubbles(GridSystem from)
        {
            if (from is null)
            {
                return;
            }

            BubbleBothEnds = from.BubbleBothEnds;
            BubbleSides = from.BubbleSides?.Where(s => s != null).Select(s => s.Clone()).ToList();
        }

        public GridGroup? FindGroup(string? id) => id is null ? null : Groups.FirstOrDefault(g => g.Id == id);

        public GridAxisDef? FindAxis(string? id) => id is null ? null : Axes.FirstOrDefault(a => a.Id == id);

        public IReadOnlyList<GridAxisDef> AxesOf(string groupId) => Axes.Where(a => a.Group == groupId).ToList();

        public GridSystem Clone() => JsonCodec.Deserialize<GridSystem>(JsonCodec.Serialize(this));

        /// <summary>Lỗi cấu trúc (mã trùng, tham chiếu thiếu, số khoảng không khớp số trục…). Lỗi hình (vòng lặp gắn) ở <see cref="GridLayout"/>.</summary>
        public IReadOnlyList<string> Validate()
        {
            var errors = new List<string>();
            if (Axes.Count == 0)
            {
                errors.Add("Lưới cần ít nhất một trục.");
            }

            foreach (string id in Groups.Select(g => g.Id).Concat(Axes.Select(a => a.Id)).GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key))
            {
                errors.Add($"Trùng mã \"{id}\".");
            }

            foreach (GridGroup group in Groups)
            {
                int n = Axes.Count(a => a.Group == group.Id);
                string label = group.Label();
                switch (group.Kind)
                {
                    case GridGroupKind.Parallel:
                        if (group.Spacings.Count != Math.Max(n - 1, 0))
                        {
                            errors.Add($"{label}: {n} trục cần {Math.Max(n - 1, 0)} khoảng cách (đang có {group.Spacings.Count}).");
                        }

                        if (group.Spacings.Any(s => !(s > 0)))
                        {
                            errors.Add($"{label}: khoảng cách phải lớn hơn 0.");
                        }

                        break;
                    case GridGroupKind.Radial:
                        if (group.Steps.Count != Math.Max(n - 1, 0))
                        {
                            errors.Add($"{label}: {n} trục cần {Math.Max(n - 1, 0)} bước góc (đang có {group.Steps.Count}).");
                        }

                        if (group.Steps.Any(s => !(s > 0)))
                        {
                            errors.Add($"{label}: bước góc phải lớn hơn 0.");
                        }

                        break;
                    case GridGroupKind.Concentric:
                        if (group.Radii.Count != n)
                        {
                            errors.Add($"{label}: {n} trục cần {n} bán kính (đang có {group.Radii.Count}).");
                        }

                        if (group.Radii.Any(r => !(r > 0)))
                        {
                            errors.Add($"{label}: bán kính phải lớn hơn 0.");
                        }

                        if (group.Center != null && FindGroup(group.Center)?.Kind != GridGroupKind.Radial)
                        {
                            errors.Add($"{label}: tâm phải là một nhóm quạt.");
                        }

                        if (group.Center is null && group.Anchor is null)
                        {
                            errors.Add($"{label}: thiếu tâm.");
                        }

                        break;
                    default:
                        errors.Add($"{label}: loại nhóm \"{group.KindText}\" không hợp lệ.");
                        break;
                }

                if (group.Kind != GridGroupKind.Concentric && group.Anchor is null)
                {
                    errors.Add($"{label}: thiếu điểm gắn.");
                }

                ValidateAnchor(group.Anchor, label, errors);
            }

            foreach (GridAxisDef axis in Axes)
            {
                string label = $"Trục \"{axis.Name}\"";
                if (axis.Group != null)
                {
                    if (FindGroup(axis.Group) is null)
                    {
                        errors.Add($"{label}: nhóm \"{axis.Group}\" không tồn tại.");
                    }

                    continue;
                }

                if (axis.Ref != null)
                {
                    if (FindAxis(axis.Ref) is null || axis.Ref == axis.Id)
                    {
                        errors.Add($"{label}: trục gốc không tồn tại.");
                    }
                }
                else if (axis.Pivot != null)
                {
                    ValidateAnchor(axis.Pivot, label, errors);
                }
                else if (axis.Line is null && axis.Arc is null)
                {
                    errors.Add($"{label}: chưa có hình (nhóm, trục gốc, nút xoay hoặc toạ độ).");
                }
            }

            if (Overhang < 0)
            {
                errors.Add("Đoạn thò ra không được âm.");
            }

            return errors;
        }

        private void ValidateAnchor(GridAnchor? anchor, string label, List<string> errors)
        {
            if (anchor is null)
            {
                return;
            }

            if (anchor.Node != null)
            {
                if (anchor.Node.Count != 2 || anchor.Node.Any(id => FindAxis(id) is null) || anchor.Node[0] == anchor.Node[1])
                {
                    errors.Add($"{label}: nút gắn phải là hai trục khác nhau đang có.");
                }
            }
            else if (anchor.Axis != null)
            {
                if (FindAxis(anchor.Axis) is null)
                {
                    errors.Add($"{label}: trục gắn không tồn tại.");
                }
            }
            else if (anchor.Point is null || anchor.Point.Count != 2)
            {
                errors.Add($"{label}: điểm gắn cần toạ độ [x, y].");
            }
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Groups = (Groups ?? new List<GridGroup>()).Where(g => g != null).ToList();
            Axes = (Axes ?? new List<GridAxisDef>()).Where(a => a != null).ToList();
        }

        private void SetDefaults()
        {
            Groups = new List<GridGroup>();
            Axes = new List<GridAxisDef>();
            Overhang = 1500;
            BubbleBothEnds = true;
            FollowComponents = true;
        }
    }

    public enum GridGroupKind
    {
        Unknown,
        Parallel,
        Radial,
        Concentric,
    }

    /// <summary>Nhóm trục. Thông số theo <see cref="Kind"/> (bảng "Nhóm" trong spec).</summary>
    [DataContract]
    public sealed class GridGroup
    {
        public const string ParallelKind = "parallel";
        public const string RadialKind = "radial";
        public const string ConcentricKind = "concentric";

        public const string LeftSide = "left";
        public const string RightSide = "right";

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = NewId();

        [DataMember(Name = "kind", Order = 2)]
        public string KindText { get; set; } = ParallelKind;

        [DataMember(Name = "anchor", Order = 3, EmitDefaultValue = false)]
        public GridAnchor? Anchor { get; set; }

        /// <summary>Song song: phương của trục (radian). Trục đầu đi qua điểm gắn.</summary>
        [DataMember(Name = "angle", Order = 4, EmitDefaultValue = false)]
        public double Angle { get; set; }

        /// <summary>Song song: các trục xếp về bên trái ("left", mặc định) hay bên phải ("right") theo phương trục.</summary>
        [DataMember(Name = "side", Order = 5, EmitDefaultValue = false)]
        public string? Side { get; set; }

        /// <summary>Song song: khoảng giữa hai trục liên tiếp (mm), số phần tử = số trục − 1.</summary>
        [DataMember(Name = "spacings", Order = 6, EmitDefaultValue = false)]
        public List<double> Spacings { get; set; } = new List<double>();

        /// <summary>Quạt: phương trục đầu (radian).</summary>
        [DataMember(Name = "startAngle", Order = 7, EmitDefaultValue = false)]
        public double StartAngle { get; set; }

        /// <summary>Quạt: bước góc giữa hai trục liên tiếp (radian, ngược chiều kim đồng hồ), số phần tử = số trục − 1.</summary>
        [DataMember(Name = "steps", Order = 8, EmitDefaultValue = false)]
        public List<double> Steps { get; set; } = new List<double>();

        /// <summary>Cung đồng tâm: mã nhóm quạt làm tâm (hoặc dùng <see cref="Anchor"/>).</summary>
        [DataMember(Name = "center", Order = 9, EmitDefaultValue = false)]
        public string? Center { get; set; }

        /// <summary>Cung đồng tâm: bán kính từng cung (mm), số phần tử = số trục.</summary>
        [DataMember(Name = "radii", Order = 10, EmitDefaultValue = false)]
        public List<double> Radii { get; set; } = new List<double>();

        /// <summary>Cung đồng tâm: góc đầu / cuối khi không có trục quạt cắt qua (radian; trống = theo nhóm quạt hoặc 0 → π/2).</summary>
        [DataMember(Name = "a0", Order = 11, EmitDefaultValue = false)]
        public double? A0 { get; set; }

        [DataMember(Name = "a1", Order = 12, EmitDefaultValue = false)]
        public double? A1 { get; set; }

        /// <summary>Thêm nhóm (mã) mà trục của nhóm này kéo dài tới khi tính độ dài tự động — ngoài các nhóm cùng điểm gắn.</summary>
        [DataMember(Name = "crosses", Order = 13, EmitDefaultValue = false)]
        public List<string> Crosses { get; set; } = new List<string>();

        public GridGroupKind Kind => KindText switch
        {
            ParallelKind => GridGroupKind.Parallel,
            RadialKind => GridGroupKind.Radial,
            ConcentricKind => GridGroupKind.Concentric,
            _ => GridGroupKind.Unknown,
        };

        public bool StacksRight => string.Equals(Side, RightSide, StringComparison.Ordinal);

        public string Label() => Kind switch
        {
            GridGroupKind.Parallel => "Nhóm song song",
            GridGroupKind.Radial => "Nhóm quạt",
            GridGroupKind.Concentric => "Nhóm cung",
            _ => "Nhóm",
        };

        public static string NewId() => Guid.NewGuid().ToString("N");

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= NewId();
            KindText ??= ParallelKind;
            Spacings ??= new List<double>();
            Steps ??= new List<double>();
            Radii ??= new List<double>();
            Crosses ??= new List<string>();
        }
    }

    /// <summary>Điểm gắn: đúng MỘT trong ba — điểm [x, y]; nút = giao hai trục (mã); cách một trục thẳng một khoảng.</summary>
    [DataContract]
    public sealed class GridAnchor
    {
        [DataMember(Name = "point", Order = 1, EmitDefaultValue = false)]
        public List<double>? Point { get; set; }

        [DataMember(Name = "node", Order = 2, EmitDefaultValue = false)]
        public List<string>? Node { get; set; }

        [DataMember(Name = "axis", Order = 3, EmitDefaultValue = false)]
        public string? Axis { get; set; }

        /// <summary>Với <see cref="Axis"/>: khoảng cách sang trái trục (mm, âm = sang phải).</summary>
        [DataMember(Name = "offset", Order = 4, EmitDefaultValue = false)]
        public double Offset { get; set; }

        public static GridAnchor AtPoint(double x, double y) => new GridAnchor { Point = new List<double> { x, y } };

        public static GridAnchor AtNode(string axisA, string axisB) => new GridAnchor { Node = new List<string> { axisA, axisB } };

        public static GridAnchor OnAxis(string axis, double offset) => new GridAnchor { Axis = axis, Offset = offset };

        /// <summary>Hai điểm gắn giống nhau (cùng điểm / cùng nút không kể thứ tự / cùng trục + khoảng) → các nhóm cùng "khối".</summary>
        public bool SameAs(GridAnchor? other)
        {
            if (other is null)
            {
                return false;
            }

            if (Node != null && other.Node != null && Node.Count == 2 && other.Node.Count == 2)
            {
                return new GridNodeRef(Node[0], Node[1]).Equals(new GridNodeRef(other.Node[0], other.Node[1]));
            }

            if (Axis != null && other.Axis != null)
            {
                return Axis == other.Axis && Math.Abs(Offset - other.Offset) < 1e-9;
            }

            return Point != null && other.Point != null && Point.Count == 2 && other.Point.Count == 2
                && Math.Abs(Point[0] - other.Point[0]) < 1e-9 && Math.Abs(Point[1] - other.Point[1]) < 1e-9;
        }

        /// <summary>Mã các trục mà điểm gắn phụ thuộc.</summary>
        public IEnumerable<string> AxisDependencies()
        {
            if (Node != null)
            {
                return Node;
            }

            return Axis != null ? new[] { Axis } : Array.Empty<string>();
        }
    }

    /// <summary>Một trục. Thuộc nhóm (<see cref="Group"/>) hoặc trục lẻ: tương đối (<see cref="Ref"/> / <see cref="Pivot"/>) hoặc tuyệt đối.</summary>
    [DataContract]
    public sealed class GridAxisDef
    {
        public const string AutoMode = "auto";
        public const string ManualMode = "manual";

        public const string BubbleBoth = "both";
        public const string BubbleStart = "start";
        public const string BubbleEnd = "end";
        public const string BubbleNone = "none";

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = GridGroup.NewId();

        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = string.Empty;

        [DataMember(Name = "group", Order = 3, EmitDefaultValue = false)]
        public string? Group { get; set; }

        /// <summary>Trục lẻ song song (thẳng) / đồng tâm (cung) với trục <see cref="Ref"/>, cách <see cref="Offset"/> mm (dương = bên trái / ra xa tâm).</summary>
        [DataMember(Name = "ref", Order = 4, EmitDefaultValue = false)]
        public string? Ref { get; set; }

        [DataMember(Name = "offset", Order = 5, EmitDefaultValue = false)]
        public double Offset { get; set; }

        /// <summary>Trục lẻ thẳng đi qua điểm gắn <see cref="Pivot"/> theo phương <see cref="Angle"/> (radian).</summary>
        [DataMember(Name = "pivot", Order = 6, EmitDefaultValue = false)]
        public GridAnchor? Pivot { get; set; }

        [DataMember(Name = "angle", Order = 7, EmitDefaultValue = false)]
        public double Angle { get; set; }

        /// <summary>Trục lẻ thẳng tuyệt đối [x1, y1, x2, y2] — chỉ khi không gắn được (vd. nét CAD lẻ).</summary>
        [DataMember(Name = "line", Order = 8, EmitDefaultValue = false)]
        public List<double>? Line { get; set; }

        /// <summary>Trục lẻ cung tuyệt đối [cx, cy, r, a0, a1] (radian, ngược chiều kim đồng hồ a0 → a1).</summary>
        [DataMember(Name = "arc", Order = 9, EmitDefaultValue = false)]
        public List<double>? Arc { get; set; }

        [DataMember(Name = "startMode", Order = 10, EmitDefaultValue = false)]
        public string? StartMode { get; set; }

        [DataMember(Name = "endMode", Order = 11, EmitDefaultValue = false)]
        public string? EndMode { get; set; }

        /// <summary>Đầu đặt tay: vị trí trên đường chứa (mm từ điểm gốc của trục; cung: radian).</summary>
        [DataMember(Name = "start", Order = 12, EmitDefaultValue = false)]
        public double Start { get; set; }

        [DataMember(Name = "end", Order = 13, EmitDefaultValue = false)]
        public double End { get; set; }

        /// <summary>Đoạn thò riêng ở đầu đầu / đầu cuối (mm; null = theo <see cref="GridSystem.Overhang"/>) — từ v1 <c>overhangBottom</c>…</summary>
        [DataMember(Name = "startOverhang", Order = 15, EmitDefaultValue = false)]
        public double? StartOverhang { get; set; }

        [DataMember(Name = "endOverhang", Order = 16, EmitDefaultValue = false)]
        public double? EndOverhang { get; set; }

        /// <summary>Bóng tên: both | start | end | none; trống = theo <see cref="GridSystem.BubbleBothEnds"/>.</summary>
        [DataMember(Name = "bubble", Order = 14, EmitDefaultValue = false)]
        public string? Bubble { get; set; }

        /// <summary>
        /// Đầu đầu / đầu cuối BỎ khóa gióng (người dùng chốt 26/11, như khóa gióng của Revit): false (mặc định) = kéo đầu này thì các đầu trục song song đang thẳng hàng
        /// cùng phía chạy theo, và đầu này chạy theo khi đầu thẳng hàng khác bị kéo; true = đầu này kéo riêng. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "startFree", Order = 17, EmitDefaultValue = false)]
        public bool StartFree { get; set; }

        [DataMember(Name = "endFree", Order = 18, EmitDefaultValue = false)]
        public bool EndFree { get; set; }

        /// <summary>Đầu <paramref name="end"/> (false = đầu đầu) đã bỏ khóa gióng.</summary>
        public bool IsFree(bool end) => end ? EndFree : StartFree;

        public bool StartManual => string.Equals(StartMode, ManualMode, StringComparison.Ordinal);

        public bool EndManual => string.Equals(EndMode, ManualMode, StringComparison.Ordinal);

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= GridGroup.NewId();
            Name ??= string.Empty;
        }
    }

    /// <summary>Nút lưới = cặp mã trục, KHÔNG thứ tự, không theo toạ độ → vẫn đúng khi sửa lưới (quyết định 7 của spec).</summary>
    [DataContract]
    public sealed class GridNodeRef : IEquatable<GridNodeRef>
    {
        public GridNodeRef(string axisA, string axisB)
        {
            if (string.IsNullOrEmpty(axisA) || string.IsNullOrEmpty(axisB))
            {
                throw new ArgumentException("Nút cần mã của hai trục.");
            }

            bool ordered = string.CompareOrdinal(axisA, axisB) <= 0;
            A = ordered ? axisA : axisB;
            B = ordered ? axisB : axisA;
        }

        [DataMember(Name = "a", Order = 1)]
        public string A { get; private set; }

        [DataMember(Name = "b", Order = 2)]
        public string B { get; private set; }

        public bool Contains(string axisId) => A == axisId || B == axisId;

        public string Other(string axisId) => A == axisId ? B : A;

        public bool Equals(GridNodeRef? other) => other != null && A == other.A && B == other.B;

        public override bool Equals(object? obj) => obj is GridNodeRef other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                return (A.GetHashCode() * 397) ^ B.GetHashCode();
            }
        }

        public override string ToString() => $"{A}×{B}";
    }
}
