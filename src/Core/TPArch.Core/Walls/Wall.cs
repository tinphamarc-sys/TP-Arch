using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Một bức tường = một đường đa đoạn (vẽ liên tục hoặc từ một polyline). Spec: docs/specs/walls/wall-data.md
    /// Lưu trong bản vẽ dạng DataEnvelope "tpa.wall" (<see cref="WallStorage"/>); mọi nét vẽ sinh lại từ object này.
    /// Trái / phải tính theo chiều vẽ (điểm đầu → điểm cuối).
    /// </summary>
    [DataContract]
    public sealed class Wall
    {
        public Wall()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = null!;

        /// <summary>Người dùng đã đặt tên tay → đánh số tự động không đổi tên này.</summary>
        [DataMember(Name = "nameLocked", Order = 3)]
        public bool NameLocked { get; set; }

        /// <summary>Id vật liệu trong cài đặt (không lưu tên vật liệu).</summary>
        [DataMember(Name = "materialId", Order = 4)]
        public string MaterialId { get; set; } = null!;

        /// <summary>Có hatch theo vật liệu.</summary>
        [DataMember(Name = "hatch", Order = 5)]
        public bool Hatch { get; set; }

        [DataMember(Name = "thickness", Order = 6)]
        public double Thickness { get; set; }

        /// <summary><see cref="WallJustification"/>: đường người dùng vẽ là mép trái / tim / mép phải.</summary>
        [DataMember(Name = "justification", Order = 7)]
        public string Justification { get; set; } = null!;

        /// <summary><see cref="WallHeightMode"/>.</summary>
        [DataMember(Name = "heightMode", Order = 8)]
        public string HeightMode { get; set; } = null!;

        /// <summary>Chiều cao đã tính khi vẽ / áp dụng lại (mm).</summary>
        [DataMember(Name = "height", Order = 9)]
        public double Height { get; set; }

        [DataMember(Name = "baseElevation", Order = 10)]
        public double BaseElevation { get; set; }

        [DataMember(Name = "closed", Order = 11)]
        public bool Closed { get; set; }

        [DataMember(Name = "path", Order = 12)]
        public List<WallVertex> Path { get; set; } = null!;

        [DataMember(Name = "finishes", Order = 13)]
        public WallFinishes Finishes { get; set; } = null!;

        /// <summary>Lỗ mở / cửa nằm trong tường (spec opening.md).</summary>
        [DataMember(Name = "openings", Order = 14)]
        public List<WallOpening> Openings { get; set; } = null!;

        /// <summary>Chỗ giao với tường khác (spec wall-joins.md) — do WallJoiner tính.</summary>
        [DataMember(Name = "joins", Order = 15)]
        public WallJoins Joins { get; set; } = null!;

        /// <summary>"Không trim": bộ tính giao bỏ qua tường này (cả hai chiều).</summary>
        [DataMember(Name = "noJoin", Order = 16)]
        public bool NoJoin { get; set; }

        /// <summary>
        /// Lệch tim (mm, dương = sang trái đường vẽ): dời thân tường song song so với đường vẽ (tim trục) — spec wall-edit.md
        /// "Điều chỉnh lệch tim". Vd. tường dày 100 vẽ từ Tim, lệch +50 → mép phải trùng đường vẽ.
        /// </summary>
        [DataMember(Name = "axisOffset", Order = 17)]
        public double AxisOffset { get; set; }

        /// <summary>Tầng của tường (khung công trình, P2c-3); rỗng = tường cũ / không gắn tầng. "Áp dụng lại" tính cao độ theo tầng này.</summary>
        [DataMember(Name = "levelId", Order = 18, EmitDefaultValue = false)]
        public string LevelId { get; set; } = null!;

        /// <summary>Kiểu tường (R2a, <see cref="WallType"/>); rỗng = tường cũ chưa gán kiểu. Sửa kiểu → tường đổi theo.</summary>
        [DataMember(Name = "typeId", Order = 19, EmitDefaultValue = false)]
        public string TypeId { get; set; } = null!;

        /// <summary>
        /// Block cửa lần vẽ trước (block reference riêng, ADR-0011 I3): mã lỗ mở → handle. Vẽ lại thì xóa đúng các block này (chỉ khi block
        /// còn ghi là của tường này); block bị xóa bằng lệnh AutoCAD → biết lỗ mở nào bị xóa. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "openingRefs", Order = 20, EmitDefaultValue = false)]
        public Dictionary<string, long> OpeningRefs { get; set; } = null!;

        /// <summary>
        /// Gắn lưới (G2b, spec grid-v2 quyết định 7): tường áp lên nhịp trục → mã trục + nút đầu / cuối + lệch; null = vẽ tự do. Lưu từ G2b, đi theo
        /// lưới ở G6. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "host", Order = 21, EmitDefaultValue = false)]
        public Grids.GridSpanHost? Host { get; set; }

        /// <summary>
        /// Tắt lớp vữa bọc đầu tường HỞ ở điểm đầu / điểm cuối đường vẽ (người dùng yêu cầu 28/10 — vd. đầu tường áp vào khung cửa, cột): nét trát
        /// dừng bằng đầu lõi. Mặc định bọc. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "noStartCoat", Order = 22, EmitDefaultValue = false)]
        public bool NoStartCoat { get; set; }

        [DataMember(Name = "noEndCoat", Order = 23, EmitDefaultValue = false)]
        public bool NoEndCoat { get; set; }

        /// <summary>
        /// Bo góc đặc ở đầu tường thân phụ (<see cref="CornerFill"/>, 28/10); null = không có (không ghi trường → tường cũ / mặc định giữ nguyên dữ liệu).
        /// Mỗi (đầu, mặt) tối đa một mục.
        /// </summary>
        [DataMember(Name = "cornerFills", Order = 24, EmitDefaultValue = false)]
        public List<CornerFill>? CornerFills { get; set; }

        /// <summary>
        /// TƯỜNG VÙNG TỰ DO (spec xref-normalize câu 12 — người dùng chốt 30/11: tường vát / hình đặc biệt "bám theo nét gốc"): đường bao kín (toạ độ bản vẽ, ≥ 3 đỉnh) là
        /// hình thật của tường; <see cref="Path"/> chỉ là trục dài (2 đỉnh, để chọn / đặt tên / mặt cắt) và <see cref="Thickness"/> = bề dày trung bình (diện tích ÷ dài).
        /// Không nối góc (<see cref="NoJoin"/>), không trát. Null = tường thường. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "outline", Order = 25, EmitDefaultValue = false)]
        public List<WallVertex>? Outline { get; set; }

        /// <summary>
        /// Hốc gắn vào tường LÚC TÍNH (triển khai phòng, mặt cắt — <see cref="NicheRules.Attach"/>; spec walls/niche.md). Hốc thật là polyline hốc riêng; module không
        /// ghi trường này vào tường trên bản vẽ. Có trong JSON để bản chép tường (dời theo lưới) giữ hốc. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "niches", Order = 26, EmitDefaultValue = false)]
        public List<WallNicheHost>? Niches { get; set; }

        /// <summary>
        /// Các đầu cắt ở vách chung (tối đa một mục mỗi đầu); null = không có. Tường kín, tường tự do: không có. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "shared", Order = 27, EmitDefaultValue = false)]
        public List<SharedEnd>? Shared { get; set; }

        /// <summary>Tường vùng tự do (<see cref="Outline"/>).</summary>
        public bool IsFree => Outline != null && Outline.Count >= 3;

        /// <summary>Bo góc đặc ở đầu <paramref name="atStart"/>, mặt <paramref name="left"/>; null nếu không có.</summary>
        public CornerFill? FillAt(bool atStart, bool left)
        {
            if (CornerFills is null)
            {
                return null;
            }

            foreach (CornerFill fill in CornerFills)
            {
                if (fill.AtStart == atStart && fill.Left == left && fill.Radius > 0)
                {
                    return fill;
                }
            }

            return null;
        }

        /// <summary>Đặt / thay bo góc đặc (<paramref name="fill"/> null = bỏ) ở đầu + mặt.</summary>
        public void SetFill(bool atStart, bool left, CornerFill? fill)
        {
            CornerFills?.RemoveAll(f => f.AtStart == atStart && f.Left == left);
            if (fill != null)
            {
                (CornerFills ??= new List<CornerFill>()).Add(fill);
            }

            if (CornerFills != null && CornerFills.Count == 0)
            {
                CornerFills = null;
            }
        }

        /// <summary>Đầu <paramref name="atStart"/> cắt ở vách chung; null = đầu tường thường.</summary>
        public SharedEnd? SharedAt(bool atStart) => Shared?.FirstOrDefault(s => s.AtStart == atStart);

        /// <summary>Đặt / thay (<paramref name="shared"/> null = bỏ) mục vách chung ở một đầu.</summary>
        public void SetShared(bool atStart, SharedEnd? shared)
        {
            List<SharedEnd> kept = (Shared ?? new List<SharedEnd>()).Where(s => s.AtStart != atStart).ToList();
            if (shared != null)
            {
                kept.Add(shared);
            }

            Shared = kept.Count > 0 ? kept : null;
        }

        /// <summary>Khoảng dời mặt trái so với đường vẽ (theo "Vẽ từ" + lệch tim).</summary>
        public double LeftFaceOffset => WallJustification.LeftOffset(Justification, Thickness) + AxisOffset;

        /// <summary>Khoảng dời tim thân tường (giữa hai mặt) so với đường vẽ.</summary>
        public double CenterOffset => LeftFaceOffset - (Thickness / 2);

        /// <summary>Đường vẽ (đoạn cung đã chia dây cung võng ≤ 0,5 mm — G5, <see cref="WallPath"/>); không có cung → đúng các đỉnh <see cref="Path"/>.</summary>
        public IReadOnlyList<Vector2> Points => WallPath.Points(this);

        public bool IsManualHeight => string.Equals(HeightMode, WallHeightMode.Manual, StringComparison.Ordinal);

        public static Wall CreateNew() => new Wall { Id = Guid.NewGuid().ToString("D") };

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Name ??= string.Empty;
            MaterialId ??= string.Empty;
            LevelId ??= string.Empty;
            TypeId ??= string.Empty;
            Justification ??= WallJustification.Left;
            HeightMode ??= WallHeightMode.Auto;
            Path ??= new List<WallVertex>();
            Finishes ??= new WallFinishes();
            Openings ??= new List<WallOpening>();
            Joins ??= new WallJoins();
            OpeningRefs ??= new Dictionary<string, long>(StringComparer.Ordinal);
            CornerFills?.RemoveAll(f => f is null);
            if (CornerFills != null && CornerFills.Count == 0)
            {
                CornerFills = null;
            }

            Outline?.RemoveAll(v => v is null);
            if (Outline != null && Outline.Count < 3)
            {
                Outline = null;
            }

            Shared?.RemoveAll(s => s is null || s.Path is null || s.Path.Count < 2);
            if (Shared != null && Shared.Count == 0)
            {
                Shared = null;
            }

            Path.RemoveAll(v => v is null);
            Openings.RemoveAll(o => o is null);
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            LevelId = string.Empty;
            TypeId = string.Empty;
            OpeningRefs = new Dictionary<string, long>(StringComparer.Ordinal);
            Name = "T";
            NameLocked = false;
            MaterialId = string.Empty;
            Hatch = true;
            Thickness = 110;
            Justification = WallJustification.Left;
            HeightMode = WallHeightMode.Auto;
            Height = 3200;
            BaseElevation = 0;
            Closed = false;
            Path = new List<WallVertex>();
            Finishes = new WallFinishes();
            Openings = new List<WallOpening>();
            Joins = new WallJoins();
            NoJoin = false;
            AxisOffset = 0;
            NoStartCoat = false;
            NoEndCoat = false;
            CornerFills = null;
            Outline = null;
            Shared = null;
        }
    }

    /// <summary>Một đỉnh của đường vẽ tường (mm). Bulge = tan(góc quét / 4) của đoạn từ đỉnh này tới đỉnh sau (0 = thẳng; dương = ngược chiều kim — G5).</summary>
    [DataContract]
    public sealed class WallVertex
    {
        public WallVertex()
        {
        }

        public WallVertex(double x, double y, double bulge = 0)
        {
            X = x;
            Y = y;
            Bulge = bulge;
        }

        [DataMember(Name = "x", Order = 1)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 2)]
        public double Y { get; set; }

        [DataMember(Name = "bulge", Order = 3)]
        public double Bulge { get; set; }
    }

    /// <summary>Đường người dùng vẽ nằm ở đâu so với thân tường.</summary>
    public static class WallJustification
    {
        public const string Left = "left";
        public const string Center = "center";
        public const string Right = "right";

        public static readonly IReadOnlyList<string> All = new[] { Left, Center, Right };

        /// <summary>Khoảng dời từ đường vẽ tới MÉP TRÁI (về phía trái, mm).</summary>
        public static double LeftOffset(string justification, double thickness)
        {
            switch (justification)
            {
                case Center:
                    return thickness / 2;
                case Right:
                    return thickness;
                default:
                    return 0;
            }
        }
    }

    public static class WallHeightMode
    {
        /// <summary>Theo cài đặt dự án (tự tính lại khi "Áp dụng lại").</summary>
        public const string Auto = "auto";

        /// <summary>Người dùng nhập tay trên tab Shop Tường.</summary>
        public const string Manual = "manual";
    }
}
