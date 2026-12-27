using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Bộ chú thích tự động gắn với MỘT lưới (mặt bằng tầng) — R6b, spec docs/specs/project/annotations.md. Dim (tpa.dimset) hoặc tag
    /// (tpa.tagset); block đặt tại gốc + góc của lưới, nội dung toạ độ lưới, ⟳ vẽ lại theo mô hình.
    /// </summary>
    [DataContract]
    public sealed class AnnotationSet
    {
        public AnnotationSet()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Handle block lưới của mặt bằng.</summary>
        [DataMember(Name = "gridHandle", Order = 2)]
        public long GridHandle { get; set; }

        /// <summary>Phía dim: chuỗi chữ B (dưới), T (trên), L (trái), R (phải). Tag: bỏ qua.</summary>
        [DataMember(Name = "sides", Order = 3)]
        public string Sides { get; set; } = null!;

        /// <summary>
        /// Không còn dùng (kiểu ghi "gọn" bỏ 24/10 — tag tường luôn đầy đủ); giữ trường để đọc / ghi lại bộ tag đã lưu không mất dữ liệu.
        /// </summary>
        [DataMember(Name = "tagMode", Order = 4, EmitDefaultValue = false)]
        public string? TagMode { get; set; }

        /// <summary>Bộ tag: tag gì (<see cref="TagContents"/>; thiếu = cả tường + cửa — bộ tag tạo trước 24/10). Bộ dim: bỏ qua.</summary>
        [DataMember(Name = "content", Order = 5, EmitDefaultValue = false)]
        public string Content { get; set; } = null!;

        /// <summary>
        /// Bộ tag: handle các tag (block có thuộc tính, đặt RIÊNG ngoài Model — ADR-0010) do bộ này vẽ lần trước; ⟳ xóa rồi vẽ lại. Bộ dim: rỗng.
        /// </summary>
        [DataMember(Name = "tagHandles", Order = 6, EmitDefaultValue = false)]
        public List<long> TagHandles { get; set; } = null!;

        /// <summary>
        /// Chỉ còn trong bộ tag ghi bằng bản cũ: chỉnh tay áp từ file đối tác (ADR-0011) theo <see cref="TagPlacement.SourceId"/>; <see cref="OpenRecords"/> chuyển vào
        /// <see cref="Records"/>.
        /// </summary>
        [DataMember(Name = "tagOverrides", Order = 7, EmitDefaultValue = false)]
        public List<TagOverride> TagOverrides { get; set; } = null!;

        /// <summary>
        /// Bộ tag: sổ từng tag (cả tag người dùng đã xóa) để ⟳ giữ chỗ, chữ, việc xóa của người dùng (<see cref="TagKeeper"/>). Bộ ghi bằng bản cũ: rỗng. Bộ dim: rỗng.
        /// </summary>
        [DataMember(Name = "records", Order = 8, EmitDefaultValue = false)]
        public List<TagRecord> Records { get; set; } = null!;

        /// <summary>Handle của chính bộ lúc tool ghi: khác handle thật = bản chép (người dùng chép cả mặt bằng). 0 = bộ ghi bằng bản cũ.</summary>
        [DataMember(Name = "self", Order = 9, EmitDefaultValue = false)]
        public long Self { get; set; }

        /// <summary>
        /// Bản chép của bộ, đi cùng mặt bằng người dùng vừa chép theo <paramref name="map"/>, thành bộ riêng của lưới <paramref name="gridHandle"/>. Chỗ, chữ, việc xóa tag của người dùng còn
        /// nguyên trên bản chép (<see cref="TagRecord.Carry"/>).
        /// </summary>
        public void Rehome(long gridHandle, PlanarMap map)
        {
            Id = Guid.NewGuid().ToString("D");
            GridHandle = gridHandle;
            Self = 0;
            TagHandles.Clear();
            TagOverrides.Clear();
            Records.RemoveAll(r => !r.IsBound || !TagKeeper.IsWall(r.SourceId));
            Records.ForEach(r => r.Carry(map));
        }

        /// <summary>
        /// Bộ ghi bằng bản cũ chưa có sổ: lập sổ từ các tag nó đã vẽ (<paramref name="drawn"/>: mã nguồn + chỗ tool đặt của tag mang handle này, null = không đọc được) và từ chỉnh tay đã áp
        /// từ file đối tác (<see cref="TagOverrides"/>).
        /// </summary>
        /// <returns>Số tag bộ đã vẽ mà bản vẽ không còn: người dùng xóa bằng bản cũ rồi lưu, không biết là tag của tường nào (<see cref="TagKeeper.Keep"/>).</returns>
        public int OpenRecords(Func<long, (string SourceId, TagPose Pose)?> drawn)
        {
            int lost = 0;
            foreach (long handle in Records.Count == 0 ? TagHandles : new List<long>())
            {
                if (drawn(handle) is (string source, TagPose pose))
                {
                    Records.Add(new TagRecord { Handle = handle, SourceId = source, Pose = pose, Auto = pose });
                }
                else
                {
                    lost++;
                }
            }

            foreach (TagOverride manual in TagOverrides)
            {
                TagRecord? record = Records.FirstOrDefault(r => r.SourceId == manual.SourceId);
                if (record is null && manual.Hidden)
                {
                    Records.Add(new TagRecord { SourceId = manual.SourceId, Hidden = true });
                }
                else if (record != null)
                {
                    record.Hand |= manual.HasPosition;
                    foreach (KeyValuePair<string, string> text in manual.Texts)
                    {
                        record.SetText(text.Key, text.Value);
                    }
                }
            }

            TagOverrides.Clear();
            return lost;
        }

        public bool TagsWalls => Content != TagContents.Doors;

        public bool TagsDoors => Content != TagContents.Walls;

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= Guid.NewGuid().ToString("D");
            Sides ??= DimSides.All;
            Content ??= TagContents.All;
            TagHandles ??= new List<long>();
            TagOverrides ??= new List<TagOverride>();
            TagOverrides.RemoveAll(o => o is null);
            Records ??= new List<TagRecord>();
            Records.RemoveAll(r => r is null);
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            Sides = DimSides.All;
            Content = TagContents.All;
            TagHandles = new List<long>();
            TagOverrides = new List<TagOverride>();
            Records = new List<TagRecord>();
        }
    }

    /// <summary>Mã BIM của tag: "tag:&lt;mã bộ tag&gt;:&lt;mã nguồn&gt;" (mã nguồn = tường:đoạn hoặc lỗ mở — có thể chứa ":").</summary>
    public static class TagIds
    {
        public const string Prefix = "tag:";

        public static string Make(string setId, string sourceId) => Prefix + (setId ?? string.Empty) + ":" + (sourceId ?? string.Empty);

        public static bool TrySplit(string? bimId, out string setId, out string sourceId)
        {
            setId = string.Empty;
            sourceId = string.Empty;
            string text = bimId ?? string.Empty;
            if (!text.StartsWith(Prefix, StringComparison.Ordinal))
            {
                return false;
            }

            int split = text.IndexOf(':', Prefix.Length);
            if (split <= Prefix.Length || split == text.Length - 1)
            {
                return false;
            }

            setId = text.Substring(Prefix.Length, split - Prefix.Length);
            sourceId = text.Substring(split + 1);
            return true;
        }
    }

    /// <summary>Chỉnh tay của một tag (áp từ file đối tác) — giữ qua ⟳. Toạ độ lưới (gốc lưới, trục X theo lưới).</summary>
    [DataContract]
    public sealed class TagOverride
    {
        public TagOverride()
        {
            SetDefaults();
        }

        [DataMember(Name = "sourceId", Order = 1)]
        public string SourceId { get; set; } = null!;

        [DataMember(Name = "hasPosition", Order = 2)]
        public bool HasPosition { get; set; }

        [DataMember(Name = "x", Order = 3)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 4)]
        public double Y { get; set; }

        /// <summary>Góc chữ trong toạ độ lưới (radian).</summary>
        [DataMember(Name = "rotation", Order = 5)]
        public double Rotation { get; set; }

        /// <summary>Chữ thuộc tính ghi đè: tên thuộc tính (MA, KICHTHUOC…) → chữ.</summary>
        [DataMember(Name = "texts", Order = 6)]
        public Dictionary<string, string> Texts { get; set; } = null!;

        /// <summary>Đối tác đã xóa tag này và người dùng chấp nhận → không vẽ.</summary>
        [DataMember(Name = "hidden", Order = 7)]
        public bool Hidden { get; set; }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            SourceId ??= string.Empty;
            Texts = new Dictionary<string, string>(Texts ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
        }

        private void SetDefaults()
        {
            SourceId = string.Empty;
            Texts = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Một tag đã vẽ (block có thuộc tính đặt riêng ngoài Model, ADR-0010): thuộc bộ tag nào, của lưới nào — để ⟳ tìm lại, bản vẽ kịch bản
    /// chép theo lưới. Không giữ nội dung: chữ nằm ở thuộc tính block (người không có TP-Arch sửa được; ⟳ vẽ lại theo mô hình).
    /// </summary>
    [DataContract]
    public sealed class TagItem
    {
        [DataMember(Name = "setId", Order = 1)]
        public string SetId { get; set; } = string.Empty;

        [DataMember(Name = "gridHandle", Order = 2)]
        public long GridHandle { get; set; }
    }

    /// <summary>Nội dung bộ tag: tag tường và tag cửa là hai nút / hai bộ riêng (người dùng chốt 24/10).</summary>
    public static class TagContents
    {
        /// <summary>Cả tường + cửa (bộ tag cũ, lệnh TPA_TAG_AUTO).</summary>
        public const string All = "";

        public const string Walls = "walls";

        public const string Doors = "doors";
    }

    /// <summary>Giá trị theo từng phía dim (null = phía đó không có dim).</summary>
    public sealed class DimSideValues
    {
        public double? Bottom { get; set; }

        public double? Top { get; set; }

        public double? Left { get; set; }

        public double? Right { get; set; }

        public bool Any => Bottom.HasValue || Top.HasValue || Left.HasValue || Right.HasValue;

        /// <summary>Nâng giá trị của phía <paramref name="side"/> lên ít nhất <paramref name="value"/>.</summary>
        public void Raise(string side, double value)
        {
            switch (side)
            {
                case DimSides.Bottom: Bottom = Math.Max(Bottom ?? double.MinValue, value); break;
                case DimSides.Top: Top = Math.Max(Top ?? double.MinValue, value); break;
                case DimSides.Left: Left = Math.Max(Left ?? double.MinValue, value); break;
                case DimSides.Right: Right = Math.Max(Right ?? double.MinValue, value); break;
            }
        }

        /// <summary>Gộp lấy lớn nhất từng phía.</summary>
        public void Raise(DimSideValues other)
        {
            if (other.Bottom.HasValue) Raise(DimSides.Bottom, other.Bottom.Value);
            if (other.Top.HasValue) Raise(DimSides.Top, other.Top.Value);
            if (other.Left.HasValue) Raise(DimSides.Left, other.Left.Value);
            if (other.Right.HasValue) Raise(DimSides.Right, other.Right.Value);
        }
    }

    public static class DimSides
    {
        public const string Bottom = "B";

        public const string Top = "T";

        public const string Left = "L";

        public const string Right = "R";

        public const string All = "BTLR";

        /// <summary>Hai phía thường dùng: dưới + trái.</summary>
        public const string BottomLeft = "BL";
    }

    /// <summary>Một chuỗi dim (toạ độ lưới): đường dim nằm ngang (dim theo X) hoặc đứng (dim theo Y) tại <see cref="Line"/>.</summary>
    public sealed class DimChain
    {
        public string Side { get; set; } = string.Empty;

        /// <summary>1 = chi tiết (gần nhà nhất), 2 = trục, 3 = tổng.</summary>
        public int Layer { get; set; }

        /// <summary>true: dim theo X, đường dim y = <see cref="Line"/>; false: dim theo Y, đường dim x = <see cref="Line"/>.</summary>
        public bool Horizontal { get; set; }

        public double Line { get; set; }

        /// <summary>Phía công trình so với đường dim (+1 / −1 theo trục vuông góc) — chân đường gióng đặt về phía này.</summary>
        public double Toward { get; set; }

        public List<double> Stations { get; } = new List<double>();

        /// <summary>
        /// Góc khung của chuỗi (radian, toạ độ lưới; G2b — dim xiên): <see cref="Stations"/> / <see cref="Line"/> tính trong khung xoay góc này
        /// (<see cref="Local"/> đổi về toạ độ lưới). 0 = như cũ (lưới vuông góc).
        /// </summary>
        public double FrameAngle { get; set; }

        /// <summary>Nhóm trục song song mà chuỗi dim (lớp trục / tổng) đo — để chỉnh đoạn thò của đúng nhóm (G2b).</summary>
        public string GroupId { get; set; } = string.Empty;

        /// <summary>Điểm (dọc chuỗi, ngang chuỗi) → toạ độ lưới.</summary>
        public Vector2 Local(double along, double across)
        {
            Vector2 p = Horizontal ? new Vector2(along, across) : new Vector2(across, along);
            if (Math.Abs(FrameAngle) < 1e-15)
            {
                return p;
            }

            double c = Math.Cos(FrameAngle), s = Math.Sin(FrameAngle);
            return new Vector2((p.X * c) - (p.Y * s), (p.X * s) + (p.Y * c));
        }

        /// <summary>Phương ngang chuỗi (toạ độ lưới) — <see cref="Line"/> đo theo phương này.</summary>
        public Vector2 AcrossDirection => Local(0, 1) - Local(0, 0);
    }

    /// <summary>
    /// Một dim của lưới quạt / cung (G4, toạ độ lưới): <see cref="Angular"/> = dim góc giữa hai trục quạt (tâm <see cref="Center"/>, hai điểm trên hai tia
    /// <see cref="A"/> / <see cref="B"/>, điểm trên cung dim <see cref="At"/>); còn lại = dim thẳng bán kính dọc một tia (<see cref="A"/> → <see cref="B"/>,
    /// đường dim qua <see cref="At"/>).
    /// </summary>
    public sealed class FanDim
    {
        public string GroupId { get; set; } = string.Empty;

        public bool Angular { get; set; }

        /// <summary>1 = từng bước / từng khoảng, 2 = tổng (góc quét của quạt).</summary>
        public int Layer { get; set; } = 1;

        public Vector2 Center { get; set; }

        public Vector2 A { get; set; }

        public Vector2 B { get; set; }

        public Vector2 At { get; set; }

        /// <summary>Độ (dim góc) hoặc mm (dim bán kính).</summary>
        public double Value { get; set; }
    }

    /// <summary>
    /// Đoạn thò cần cho dim của TỪNG nhóm song song (G2b — thay <see cref="DimSideValues"/> bốn phía của lưới vuông góc): mã nhóm → (đầu, cuối) trục,
    /// mm tính từ giao điểm ngoài cùng. Null = đầu đó không có dim (theo đoạn thò chung).
    /// </summary>
    public sealed class GridOverhangNeeds
    {
        private readonly Dictionary<string, (double? Start, double? End)> _needs = new Dictionary<string, (double? Start, double? End)>(StringComparer.Ordinal);

        public bool Any => _needs.Values.Any(v => v.Start.HasValue || v.End.HasValue);

        public IReadOnlyDictionary<string, (double? Start, double? End)> Groups => _needs;

        public (double? Start, double? End) For(string groupId) => _needs.TryGetValue(groupId ?? string.Empty, out var v) ? v : (null, null);

        /// <summary>Nâng đầu (<paramref name="start"/> = true) / cuối trục của nhóm lên ít nhất <paramref name="value"/>.</summary>
        public void Raise(string groupId, bool start, double value)
        {
            (double? a, double? b) = For(groupId);
            _needs[groupId] = start ? (Math.Max(a ?? double.MinValue, value), b) : (a, Math.Max(b ?? double.MinValue, value));
        }

        public void Raise(GridOverhangNeeds other)
        {
            foreach (KeyValuePair<string, (double? Start, double? End)> pair in other._needs)
            {
                if (pair.Value.Start.HasValue)
                {
                    Raise(pair.Key, true, pair.Value.Start.Value);
                }

                if (pair.Value.End.HasValue)
                {
                    Raise(pair.Key, false, pair.Value.End.Value);
                }
            }
        }

        /// <summary>Có nhóm nào đoạn thò hiện tại (riêng từng trục, không có = chung) ngắn hơn nhu cầu (quá <paramref name="tolerance"/>).</summary>
        public bool Short(GridSystem system, double tolerance)
        {
            foreach (GridAxisDef axis in system.Axes.Where(a => a.Group != null))
            {
                (double? start, double? end) = For(axis.Group!);
                if ((start ?? 0) > (axis.StartOverhang ?? system.Overhang) + tolerance || (end ?? 0) > (axis.EndOverhang ?? system.Overhang) + tolerance)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Lưới với đoạn thò riêng từng đầu của MỌI trục trong mỗi nhóm = nhu cầu làm tròn lên <paramref name="step"/> (đầu không có dim → theo
        /// chung, như bản lưới vuông góc). Không đổi gì đáng kể (lệch &lt; <paramref name="step"/>) → null.
        /// </summary>
        public GridSystem? Apply(GridSystem system, double step = 50)
        {
            GridSystem result = system.Clone();
            bool changed = false;
            double? Fit(double? need) => need.HasValue ? Math.Ceiling((need.Value / step) - 1e-9) * step : (double?)null; // số đúng bội bước không bị nhích lên
            bool Differs(double? a, double? b) => a.HasValue != b.HasValue || (a.HasValue && Math.Abs(a.Value - b!.Value) >= step);
            foreach (GridGroup group in result.Groups.Where(g => g.Kind != GridGroupKind.Unknown)) // song song + quạt / cung (G4)
            {
                (double? start, double? end) = For(group.Id);
                double? s = Fit(start), e = Fit(end);
                foreach (GridAxisDef axis in result.Axes.Where(a => a.Group == group.Id))
                {
                    changed |= Differs(s, axis.StartOverhang) || Differs(e, axis.EndOverhang);
                    axis.StartOverhang = s;
                    axis.EndOverhang = e;
                }
            }

            return changed ? result : null;
        }
    }

    /// <summary>Một tag (toạ độ lưới): chữ căn giữa tại <see cref="At"/>, góc đọc được, có khung chữ nhật hay không.</summary>
    public sealed class TagPlacement
    {
        public Vector2 At { get; set; }

        public double Rotation { get; set; }

        public string Text { get; set; } = string.Empty;

        public bool Boxed { get; set; }

        /// <summary>Tường được tag (tag tường) — để điền ký hiệu công ty (bề dày, tên kiểu…).</summary>
        public Wall? Wall { get; set; }

        /// <summary>Lỗ mở được tag (tag cửa) — để điền rộng / cao / cao độ.</summary>
        public WallOpening? Opening { get; set; }

        /// <summary>Mã ổn định của thứ được tag (tường + đoạn, hoặc lỗ mở) — ghép thành mã BIM của tag (vân tay, ADR-0011).</summary>
        public string SourceId { get; set; } = string.Empty;
    }

    /// <summary>Quy tắc dim tự động + tag (thuần, test <c>AnnotationTests</c>).</summary>
    public static class AnnotationRules
    {
        /// <summary>Hai điểm dim gần hơn mức này coi là một (mm).</summary>
        public const double Merge = 1;

        /// <summary>Chuỗi dim trong cùng cách mặt ngoài nhà (không có tường: trục biên) bao nhiêu × dimspace (người dùng chốt 24/10).</summary>
        public const double FirstChainOffset = 1.5;

        /// <summary>Chuỗi dim ngoài cùng cách bóng trục bao nhiêu × dimspace (người dùng chốt 24/10).</summary>
        public const double BubbleGap = 0.5;

        /// <summary>
        /// Dim tự động kiểu bản vẽ kiến trúc Việt Nam (người dùng chốt 24/10 theo bản vẽ mẫu): tối đa 3 chuỗi mỗi phía, nằm GIỮA nhà và bóng tên
        /// trục — chuỗi trong cùng cách mặt ngoài nhà <see cref="FirstChainOffset"/> × dimspace, các chuỗi cách nhau 1 × dimspace
        /// (<paramref name="dimSpace"/>, mm bản vẽ — <c>DimSettings.Spacing(tỷ lệ)</c>); từ trong
        /// ra: chi tiết, trục, tổng. Chi tiết = hai đầu nhà + đầu mỗi đoạn mặt ngoài liền + mép lỗ mở trên tường mặt ngoài + HAI MẶT của mọi
        /// tường vuông góc chạm vào mặt ngoài phía đó (tường trong, tường đầu hồi ở góc) — bỏ nếu trùng chuỗi trục / tổng. Trục = các trục
        /// vuông góc phía đó (≥ 2). Tổng = trục đầu → trục cuối (chưa đủ 2 trục: mặt ngoài → mặt ngoài); bỏ nếu trùng chuỗi trục (2 trục).
        /// <paramref name="walls"/>: khối đứng của tường (toạ độ lưới); <paramref name="grid"/>: lưới gốc 0, góc 0.
        /// Bóng trục phải nằm ngoài chuỗi ngoài cùng: kiểm bằng <see cref="RequiredOverhangs"/>.
        /// </summary>
        public static List<DimChain> DimChains(AxisGrid grid, IReadOnlyList<SectionSolid> walls, double dimSpace, string sides)
        {
            if (!(dimSpace > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(dimSpace), "dimspace phải lớn hơn 0.");
            }

            var result = new List<DimChain>();
            List<SectionSolid> list = (walls ?? Array.Empty<SectionSolid>()).Where(w => w.Footprint.Count >= 3).ToList();
            bool hasWalls = list.Count > 0;
            double minX = hasWalls ? list.Min(w => w.Footprint.Min(p => p.X)) : 0;
            double maxX = hasWalls ? list.Max(w => w.Footprint.Max(p => p.X)) : 0;
            double minY = hasWalls ? list.Min(w => w.Footprint.Min(p => p.Y)) : 0;
            double maxY = hasWalls ? list.Max(w => w.Footprint.Max(p => p.Y)) : 0;
            IReadOnlyList<double> xs = grid.VerticalPositions;
            IReadOnlyList<double> ys = grid.HorizontalPositions;

            foreach (char side in (sides ?? DimSides.All).ToUpperInvariant().Distinct())
            {
                bool horizontal = side == 'B' || side == 'T';
                if (!(horizontal || side == 'L' || side == 'R'))
                {
                    continue;
                }

                // Hướng ra ngoài: dưới / trái = −1, trên / phải = +1.
                double outward = side == 'B' || side == 'L' ? -1 : 1;

                // Mép tham chiếu: mặt ngoài nhà; không có tường: trục biên phía đó (không có trục: gốc lưới).
                double face = hasWalls
                    ? side switch { 'B' => minY, 'T' => maxY, 'L' => minX, _ => maxX }
                    : side switch
                    {
                        'B' => ys.Count > 0 ? ys.Min() : grid.OriginY,
                        'T' => ys.Count > 0 ? ys.Max() : grid.OriginY,
                        'L' => xs.Count > 0 ? xs.Min() : grid.OriginX,
                        _ => xs.Count > 0 ? xs.Max() : grid.OriginX,
                    };
                double lo = horizontal ? minX : minY;
                double hi = horizontal ? maxX : maxY;
                List<DimChain> candidates = SideChains(side, horizontal, outward, face, list, horizontal ? xs : ys, lo, hi, dimSpace);
                result.AddRange(candidates);
            }

            return result;
        }

        /// <summary>
        /// Dim QUÉT CHỌN — không cần lưới (V8a, spec <c>docs/specs/project/annotate-free.md</c> mục 1; người dùng chốt 08/12): cùng luật xếp hàng với
        /// <see cref="DimChains(AxisGrid, IReadOnlyList{SectionSolid}, double, string)"/> (chi tiết → trục → tổng, hàng trong cùng cách mặt ngoài
        /// <see cref="FirstChainOffset"/> × dimspace) trên các khối <paramref name="walls"/> đã quét (toạ độ KHUNG của vùng — trục X / Y của khung là phương dim).
        /// <paramref name="loose"/>: điểm của nét / block CAD chưa chuẩn hóa (đầu nét, đỉnh polyline, góc khung block) — mỗi điểm vào hàng chi tiết của phía GẦN nó hơn
        /// (kiểu QDIM); khung bao tính cả các điểm này. <paramref name="xs"/> / <paramref name="ys"/>: toạ độ trục dọc / ngang đi qua vùng (rỗng = không lưới → hàng tổng
        /// mặt ngoài → mặt ngoài). Không có gì để dim → danh sách rỗng.
        /// </summary>
        public static List<DimChain> FreeDimChains(IReadOnlyList<SectionSolid>? walls, IReadOnlyList<Vector2>? loose, IReadOnlyList<double>? xs,
            IReadOnlyList<double>? ys, double dimSpace, string? sides)
        {
            if (!(dimSpace > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(dimSpace), "dimspace phải lớn hơn 0.");
            }

            var result = new List<DimChain>();
            List<SectionSolid> list = (walls ?? Array.Empty<SectionSolid>()).Where(w => w.Footprint.Count >= 3).ToList();
            IReadOnlyList<Vector2> points = loose ?? Array.Empty<Vector2>();
            List<Vector2> all = list.SelectMany(w => w.Footprint).Concat(points).ToList();
            if (all.Count < 2)
            {
                return result;
            }

            bool hasWalls = list.Count > 0;
            double minX = all.Min(p => p.X), maxX = all.Max(p => p.X), minY = all.Min(p => p.Y), maxY = all.Max(p => p.Y);
            double wallMinX = hasWalls ? list.Min(w => w.Footprint.Min(p => p.X)) : 0;
            double wallMaxX = hasWalls ? list.Max(w => w.Footprint.Max(p => p.X)) : 0;
            double wallMinY = hasWalls ? list.Min(w => w.Footprint.Min(p => p.Y)) : 0;
            double wallMaxY = hasWalls ? list.Max(w => w.Footprint.Max(p => p.Y)) : 0;
            IReadOnlyList<double> axesX = xs ?? Array.Empty<double>();
            IReadOnlyList<double> axesY = ys ?? Array.Empty<double>();

            foreach (char side in (sides ?? DimSides.All).ToUpperInvariant().Distinct())
            {
                bool horizontal = side == 'B' || side == 'T';
                if (!(horizontal || side == 'L' || side == 'R'))
                {
                    continue;
                }

                double outward = side == 'B' || side == 'L' ? -1 : 1;
                double face = side switch { 'B' => minY, 'T' => maxY, 'L' => minX, _ => maxX };
                double lo = horizontal ? minX : minY;
                double hi = horizontal ? maxX : maxY;
                if (hi - lo <= Merge)
                {
                    continue; // vùng không có bề rộng theo phương này (một nét đứng dim phía dưới) — không có gì để đo
                }

                var detail = new List<double> { lo, hi };
                if (hasWalls)
                {
                    double wallFace = side switch { 'B' => wallMinY, 'T' => wallMaxY, 'L' => wallMinX, _ => wallMaxX };
                    detail.AddRange(DetailStations(list, horizontal, wallFace, outward, horizontal ? wallMinX : wallMinY, horizontal ? wallMaxX : wallMaxY));
                }

                // Điểm rời: vào phía gần nó hơn (điểm đúng giữa → phía dưới / trái).
                double middle = horizontal ? (minY + maxY) / 2 : (minX + maxX) / 2;
                foreach (Vector2 p in points)
                {
                    double across = horizontal ? p.Y : p.X;
                    if (outward < 0 ? across <= middle : across > middle)
                    {
                        detail.Add(horizontal ? p.X : p.Y);
                    }
                }

                result.AddRange(SideRows(side, horizontal, outward, face, detail, horizontal ? axesX : axesY, lo, hi, true, dimSpace));
            }

            return result;
        }

        /// <summary>
        /// Dim tự động theo NHÓM (G2b, spec grid-v2 — dim xiên): lưới vuông góc (đúng dạng v1) → y hệt <see cref="DimChains(AxisGrid, IReadOnlyList{SectionSolid}, double, string)"/>
        /// (thêm mã nhóm cho từng chuỗi); lưới khác → mỗi nhóm song song ≥ 2 trục một bộ chuỗi trong KHUNG của nhóm (trục nhóm đứng thẳng, đường dim
        /// vuông góc trục — dim xiên), đặt ở đầu / cuối trục; phía bản vẽ (<paramref name="sides"/> B / T / L / R) = hướng gần nhất của đầu đó.
        /// Lớp chi tiết chỉ lấy tường thẳng góc với khung nhóm (cạnh dài nhất song song trục khung), tâm nằm trong phạm vi nhóm (± đoạn thò chung). Quạt / cung / trục lẻ: chưa dim (G4).
        /// <paramref name="system"/>: lưới chung (toạ độ lưới); <paramref name="walls"/>: khối đứng tường toạ độ lưới.
        /// </summary>
        public static List<DimChain> DimChains(GridSystem system, IReadOnlyList<SectionSolid> walls, double dimSpace, string sides, GridLayoutOptions? options = null)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            if (!(dimSpace > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(dimSpace), "dimspace phải lớn hơn 0.");
            }

            string wanted = (sides ?? DimSides.All).ToUpperInvariant();
            if (GridMigration.ToAxisGrid(system) is AxisGrid v1)
            {
                List<DimChain> chains = DimChains(v1, walls, dimSpace, wanted);
                string vertical = system.Groups.FirstOrDefault(g => g.StacksRight)?.Id ?? string.Empty;
                string horizontal = system.Groups.FirstOrDefault(g => !g.StacksRight)?.Id ?? string.Empty;
                foreach (DimChain chain in chains)
                {
                    chain.GroupId = chain.Horizontal ? vertical : horizontal;
                }

                return chains;
            }

            GridLayoutResult layout = GridLayout.Compute(system, options);
            List<SectionSolid> all = (walls ?? Array.Empty<SectionSolid>()).Where(w => w.Footprint.Count >= 3).ToList();
            double alignTolerance = Math.Sin(Angles.ToRadians(0.5));
            var result = new List<DimChain>();
            foreach (GridGroup group in system.Groups.Where(g => g.Kind == GridGroupKind.Parallel))
            {
                List<LaidOutAxis> axes = system.AxesOf(group.Id).Select(a => layout.Axis(a.Id)).Where(a => a != null && !a.Curve.IsArc).Select(a => a!).ToList();
                if (axes.Count < 2)
                {
                    continue;
                }

                // Khung nhóm: trục nhóm hướng +Y'; chọn góc trong (−90°, 90°] để chữ dim đọc xuôi.
                double theta = Angles.Normalize(axes[0].CarrierDirection.Angle - (Math.PI / 2));
                if (theta > (Math.PI / 2) + 1e-12)
                {
                    theta -= theta > (1.5 * Math.PI) + 1e-12 ? 2 * Math.PI : Math.PI;
                }

                Vector2 ToFrame(Vector2 p) => Rotate(p, -theta);
                List<double> xs = axes.Select(a => ToFrame(a.CarrierPoint).X).ToList();
                List<double> ends = axes.SelectMany(a => new[] { ToFrame((a.Core ?? a.Curve).Start).Y, ToFrame((a.Core ?? a.Curve).End).Y }).ToList();
                double yLo = ends.Min(), yHi = ends.Max();
                double reach = Math.Max(system.Overhang, 0);
                List<SectionSolid> mine = all.Select(w => w.Map(ToFrame))
                    .Where(w => Aligned(w.Footprint, alignTolerance))
                    .Where(w =>
                    {
                        Vector2 c = w.Centroid;
                        return c.X >= xs.Min() - reach && c.X <= xs.Max() + reach && c.Y >= yLo - reach && c.Y <= yHi + reach;
                    })
                    .ToList();
                bool hasWalls = mine.Count > 0;
                double minX = hasWalls ? mine.Min(w => w.Footprint.Min(p => p.X)) : 0;
                double maxX = hasWalls ? mine.Max(w => w.Footprint.Max(p => p.X)) : 0;
                double minY = hasWalls ? mine.Min(w => w.Footprint.Min(p => p.Y)) : 0;
                double maxY = hasWalls ? mine.Max(w => w.Footprint.Max(p => p.Y)) : 0;

                foreach (char frameSide in new[] { 'B', 'T' })
                {
                    double outward = frameSide == 'B' ? -1 : 1;
                    char local = Cardinal(Rotate(new Vector2(0, outward), theta));
                    if (wanted.IndexOf(local) < 0)
                    {
                        continue;
                    }

                    double face = hasWalls ? (frameSide == 'B' ? minY : maxY) : (frameSide == 'B' ? yLo : yHi);
                    foreach (DimChain chain in SideChains(local, true, outward, face, mine, xs, minX, maxX, dimSpace))
                    {
                        chain.FrameAngle = Math.Abs(theta) < 1e-12 ? 0 : theta;
                        chain.GroupId = group.Id;
                        result.Add(chain);
                    }
                }
            }

            return result;
        }

        /// <summary>
        /// Đoạn thò vừa khít dim theo NHÓM (G2b): mỗi chuỗi có mã nhóm → đầu trục phía chuỗi đó cần thò tới chuỗi + <see cref="BubbleGap"/> × dimspace
        /// (tính từ giao điểm ngoài cùng của nhóm, theo phương ngang chuỗi). Lưới vuông góc: cùng số với <see cref="RequiredOverhangs"/>.
        /// </summary>
        public static GridOverhangNeeds RequiredAxisOverhangs(GridSystem system, IEnumerable<DimChain> chains, double dimSpace, GridLayoutOptions? options = null)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            GridLayoutResult layout = GridLayout.Compute(system, options);
            var result = new GridOverhangNeeds();
            foreach (DimChain chain in chains ?? Array.Empty<DimChain>())
            {
                List<LaidOutAxis> axes = system.AxesOf(chain.GroupId ?? string.Empty).Select(a => layout.Axis(a.Id)).Where(a => a != null).Select(a => a!).ToList();
                if (axes.Count == 0)
                {
                    continue;
                }

                Vector2 n = chain.AcrossDirection;
                Vector2 origin = chain.Local(0, 0);
                List<double> across = axes.SelectMany(a => new[] { (a.Core ?? a.Curve).Start, (a.Core ?? a.Curve).End }).Select(p => (p - origin).Dot(n)).ToList();
                double lo = across.Min(), hi = across.Max();
                bool low = chain.Line < (lo + hi) / 2;
                double need = (low ? lo - chain.Line : chain.Line - hi) + (BubbleGap * dimSpace);
                bool startIsLow = axes[0].CarrierDirection.Dot(n) > 0;
                result.Raise(chain.GroupId!, low == startIsLow, need);
            }

            return result;
        }

        /// <summary>
        /// Dim lưới quạt / cung (G4, spec grid-v2 "quạt: dim góc + bán kính"): mỗi nhóm quạt ≥ 2 trục → dim góc từng bước trên cung cách cung ngoài cùng
        /// <see cref="FirstChainOffset"/> × dimspace (+ dim tổng góc quét ở hàng ngoài khi ≥ 3 trục, quạt không khép kín); mỗi nhóm cung → chuỗi dim bán
        /// kính từ tâm dọc tia đầu (tia quạt đầu / góc a0), lệch ra NGOÀI góc quét (phía chiều kim đồng hồ) <see cref="FirstChainOffset"/> × dimspace.
        /// Cần đoạn thò: <see cref="RequiredFanOverhangs"/>.
        /// </summary>
        public static List<FanDim> FanDims(GridSystem system, double dimSpace, GridLayoutOptions? options = null)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            if (!(dimSpace > 0))
            {
                throw new ArgumentOutOfRangeException(nameof(dimSpace), "dimspace phải lớn hơn 0.");
            }

            GridLayoutResult layout = GridLayout.Compute(system, options);
            var result = new List<FanDim>();
            foreach (GridGroup fan in system.Groups.Where(g => g.Kind == GridGroupKind.Radial))
            {
                List<LaidOutAxis> rays = system.AxesOf(fan.Id).Select(a => layout.Axis(a.Id)).Where(a => a != null && !a.Curve.IsArc).Select(a => a!).ToList();
                if (rays.Count < 2)
                {
                    continue;
                }

                Vector2 center = rays[0].CarrierPoint;
                double outer = rays.Max(r => (r.Core ?? r.Curve).End.DistanceTo(center));
                double r1 = outer + (FirstChainOffset * dimSpace);
                for (int i = 1; i < rays.Count; i++)
                {
                    result.Add(Angle(fan.Id, 1, center, rays[i - 1].CarrierDirection, rays[i].CarrierDirection, r1));
                }

                double sweep = Angles.Normalize(rays[rays.Count - 1].CarrierDirection.Angle - rays[0].CarrierDirection.Angle);
                if (rays.Count >= 3 && sweep > Tolerance.Unit)
                {
                    result.Add(Angle(fan.Id, 2, center, rays[0].CarrierDirection, rays[rays.Count - 1].CarrierDirection, r1 + dimSpace));
                }
            }

            foreach (GridGroup ring in system.Groups.Where(g => g.Kind == GridGroupKind.Concentric))
            {
                List<LaidOutAxis> arcs = system.AxesOf(ring.Id).Select(a => layout.Axis(a.Id)).Where(a => a != null && a.Curve.IsArc).Select(a => a!).ToList();
                if (arcs.Count == 0)
                {
                    continue;
                }

                Vector2 center = arcs[0].Curve.Center;
                GridGroup? fan = system.FindGroup(ring.Center);
                LaidOutAxis? firstRay = fan is null ? null : system.AxesOf(fan.Id).Select(a => layout.Axis(a.Id)).FirstOrDefault(a => a != null);
                double start = firstRay?.CarrierDirection.Angle ?? (arcs[0].Core ?? arcs[0].Curve).StartAngle;
                Vector2 d = Angles.Direction(start);
                Vector2 outside = new Vector2(d.Y, -d.X) * (FirstChainOffset * dimSpace); // bên phải tia đầu = ngoài góc quét
                List<double> radii = arcs.Select(a => a.Curve.Radius).OrderBy(r => r).ToList();
                double previous = 0;
                foreach (double r in radii)
                {
                    if (r - previous <= Merge)
                    {
                        continue;
                    }

                    Vector2 a = center + (d * previous), b = center + (d * r);
                    result.Add(new FanDim
                    {
                        GroupId = ring.Id, Center = center, A = a, B = b, At = ((a + b) * 0.5) + outside, Value = r - previous,
                    });
                    previous = r;
                }
            }

            return result;
        }

        /// <summary>
        /// Đoạn thò cho dim quạt / cung (G4): đầu NGOÀI của trục quạt thò tới cung dim ngoài cùng + <see cref="BubbleGap"/> × dimspace; đầu ĐẦU của trục cung
        /// thò qua chuỗi dim bán kính (tính theo độ dài cung) + <see cref="BubbleGap"/> × dimspace. Gộp vào <paramref name="needs"/>.
        /// </summary>
        public static void RequiredFanOverhangs(GridSystem system, IEnumerable<FanDim> dims, double dimSpace, GridOverhangNeeds needs, GridLayoutOptions? options = null)
        {
            if (system is null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            if (needs is null)
            {
                throw new ArgumentNullException(nameof(needs));
            }

            GridLayoutResult layout = GridLayout.Compute(system, options);
            foreach (FanDim dim in dims ?? Array.Empty<FanDim>())
            {
                List<LaidOutAxis> axes = system.AxesOf(dim.GroupId).Select(a => layout.Axis(a.Id)).Where(a => a != null).Select(a => a!).ToList();
                if (axes.Count == 0)
                {
                    continue;
                }

                if (dim.Angular)
                {
                    double outer = axes.Max(a => (a.Core ?? a.Curve).End.DistanceTo(dim.Center));
                    needs.Raise(dim.GroupId, false, dim.At.DistanceTo(dim.Center) - outer + (BubbleGap * dimSpace));
                }
                else
                {
                    double offset = Math.Abs((dim.At - ((dim.A + dim.B) * 0.5)).Length);
                    needs.Raise(dim.GroupId, true, offset + (BubbleGap * dimSpace));
                }
            }
        }

        private static FanDim Angle(string groupId, int layer, Vector2 center, Vector2 from, Vector2 to, double radius)
        {
            double sweep = Angles.Normalize(to.Angle - from.Angle);
            return new FanDim
            {
                GroupId = groupId,
                Angular = true,
                Layer = layer,
                Center = center,
                A = center + (from * radius),
                B = center + (to * radius),
                At = center + (Angles.Direction(from.Angle + (sweep / 2)) * radius),
                Value = Angles.ToDegrees(sweep),
            };
        }

        /// <summary>Khối tường thẳng góc với khung: cạnh dài nhất của đường bao song song trục X / Y (sai số sin góc <paramref name="tolerance"/>; đầu
        /// tường vát góc nối 45° không tính).</summary>
        private static bool Aligned(IReadOnlyList<Vector2> polygon, double tolerance)
        {
            Vector2 longest = Vector2.Zero;
            for (int i = 0; i < polygon.Count; i++)
            {
                Vector2 d = polygon[(i + 1) % polygon.Count] - polygon[i];
                if (d.Length > longest.Length)
                {
                    longest = d;
                }
            }

            double length = longest.Length;
            return length > Merge && (Math.Abs(longest.X) <= tolerance * length || Math.Abs(longest.Y) <= tolerance * length);
        }

        /// <summary>Hướng → phía bản vẽ gần nhất: −Y = B, +Y = T, −X = L, +X = R.</summary>
        private static char Cardinal(Vector2 direction) =>
            Math.Abs(direction.Y) >= Math.Abs(direction.X) - 1e-9 ? (direction.Y < 0 ? 'B' : 'T') : (direction.X < 0 ? 'L' : 'R');

        private static Vector2 Rotate(Vector2 v, double angle)
        {
            double c = Math.Cos(angle), s = Math.Sin(angle);
            return new Vector2((v.X * c) - (v.Y * s), (v.X * s) + (v.Y * c));
        }

        /// <summary>
        /// Các chuỗi dim của MỘT phía (từ trong ra: chi tiết, trục, tổng — bỏ chuỗi trùng số), đường dim đã xếp: <paramref name="face"/> = mặt ngoài nhà
        /// (không có tường: trục biên), <paramref name="outward"/> = −1 / +1, <paramref name="axes"/> = vị trí các trục vuông góc phía đó,
        /// <paramref name="lo"/> / <paramref name="hi"/> = hai đầu nhà theo phương dim.
        /// </summary>
        private static List<DimChain> SideChains(char side, bool horizontal, double outward, double face, List<SectionSolid> list,
            IReadOnlyList<double> axes, double lo, double hi, double dimSpace)
        {
            bool hasWalls = list.Count > 0;
            return SideRows(side, horizontal, outward, face, hasWalls ? DetailStations(list, horizontal, face, outward, lo, hi) : null, axes, lo, hi, hasWalls, dimSpace);
        }

        /// <summary>
        /// Xếp các hàng dim của MỘT phía từ điểm chi tiết đã có (<paramref name="detail"/>; null = không có hàng chi tiết) — phần chung của dim theo lưới
        /// (<see cref="SideChains"/>) và dim quét chọn (<see cref="FreeDimChains"/>): chi tiết → trục → tổng, bỏ hàng trùng số, đường dim xếp từ trong ra.
        /// </summary>
        private static List<DimChain> SideRows(char side, bool horizontal, double outward, double face, IEnumerable<double>? detailStations,
            IReadOnlyList<double> axes, double lo, double hi, bool hasWalls, double dimSpace)
        {
            var candidates = new List<DimChain>();

            // Lớp 1: chi tiết.
            if (detailStations != null)
            {
                AddChain(candidates, side, 1, horizontal, 0, -outward, detailStations);
            }

            // Lớp 2: trục vuông góc phía đó.
            if (axes.Count >= 2)
            {
                AddChain(candidates, side, 2, horizontal, 0, -outward, axes);
            }

            // Lớp 3: tổng = trục đầu → trục cuối (người dùng 24/10: "dim ngoài cùng là dim bắt vào trục"); chưa đủ 2 trục: mặt ngoài.
            if (axes.Count >= 2)
            {
                AddChain(candidates, side, 3, horizontal, 0, -outward, new[] { axes.Min(), axes.Max() });
            }
            else if (hasWalls)
            {
                AddChain(candidates, side, 3, horizontal, 0, -outward, new[] { lo, hi });
            }

            // Bỏ chuỗi trùng số: chi tiết trùng tổng / trục; tổng trùng trục (chỉ 2 trục → "dim 2 lớp thôi").
            DimChain? detail = candidates.FirstOrDefault(c => c.Layer == 1);
            DimChain? axis = candidates.FirstOrDefault(c => c.Layer == 2);
            DimChain? total = candidates.FirstOrDefault(c => c.Layer == 3);
            if (detail != null && (SameStations(detail, total) || SameStations(detail, axis)))
            {
                candidates.Remove(detail);
            }

            if (total != null && SameStations(total, axis))
            {
                candidates.Remove(total);
            }

            // Xếp từ trong ra, chuỗi bị bỏ không chừa chỗ.
            for (int k = 0; k < candidates.Count; k++)
            {
                candidates[k].Line = face + (outward * dimSpace * (FirstChainOffset + k));
            }

            return candidates;
        }

        /// <summary>Điểm dim lớp chi tiết của một phía (xem <see cref="DimChains"/>).</summary>
        private static List<double> DetailStations(List<SectionSolid> walls, bool horizontal, double face, double outward, double lo, double hi)
        {
            double Along(Vector2 p) => horizontal ? p.X : p.Y;
            double Across(Vector2 p) => horizontal ? p.Y : p.X;

            var points = new List<double> { lo, hi };
            var facade = new List<(double Lo, double Hi)>();
            double thickness = 0;
            var perpendicular = new List<SectionSolid>();
            foreach (SectionSolid wall in walls)
            {
                if (wall.Curved)
                {
                    continue; // dây cung của tường cong (G5) — không phải mặt ngoài / tường vuông góc
                }

                List<double> onFace = wall.Footprint.Where(p => Math.Abs(Across(p) - face) <= Merge).Select(Along).ToList();
                double along = wall.Footprint.Max(Along) - wall.Footprint.Min(Along);
                double across = wall.Footprint.Max(Across) - wall.Footprint.Min(Across);
                if (along > across && onFace.Count >= 2)
                {
                    // Tường mặt ngoài phía này: đoạn mặt ngoài + mép lỗ mở.
                    facade.Add((onFace.Min(), onFace.Max()));
                    thickness = Math.Max(thickness, across);
                    foreach (SolidOpening opening in wall.Openings)
                    {
                        points.Add(Along(opening.A));
                        points.Add(Along(opening.B));
                    }
                }
                else if (along < across)
                {
                    perpendicular.Add(wall);
                }
            }

            if (thickness <= 0)
            {
                thickness = walls.Max(w => Math.Min(w.Footprint.Max(Along) - w.Footprint.Min(Along), w.Footprint.Max(Across) - w.Footprint.Min(Across)));
            }

            // Hai mặt của tường vuông góc chạm mặt ngoài từ phía trong (tường trong, tường đầu hồi) — như bản vẽ mẫu: "100 3040 100 5480 …".
            var spans = new List<(double Lo, double Hi)>();
            foreach (SectionSolid wall in perpendicular)
            {
                double near = outward < 0 ? wall.Footprint.Min(Across) : wall.Footprint.Max(Across);
                if (Math.Abs(near - face) <= thickness + Merge)
                {
                    spans.Add((wall.Footprint.Min(Along), wall.Footprint.Max(Along)));
                    points.Add(wall.Footprint.Min(Along));
                    points.Add(wall.Footprint.Max(Along));
                }
            }

            // Đầu mỗi đoạn mặt ngoài liền (chỗ mặt ngoài lùi / thụt). Chỗ nối các đoạn liền không thành điểm; đầu đoạn cách đầu nhà không
            // quá một bề dày tường = góc nhà do tường đầu hồi chiếm → bỏ; chỗ lùi nằm trong bề dày một tường vuông góc (bị tường đó che,
            // ảnh thử 24/10: "50 | 50" ở trục 3) → bỏ.
            foreach ((double a, double b) in Union(facade))
            {
                foreach (double v in new[] { a, b })
                {
                    if (Math.Abs(v - lo) > thickness + Merge && Math.Abs(v - hi) > thickness + Merge
                        && !spans.Any(sp => v > sp.Lo - Merge && v < sp.Hi + Merge))
                    {
                        points.Add(v);
                    }
                }
            }

            return points.Where(v => v >= lo - Merge && v <= hi + Merge).ToList();
        }

        /// <summary>
        /// Đoạn thò trục vừa khít dim TỪNG PHÍA (mm, tính từ trục biên): tới chuỗi ngoài cùng + <see cref="BubbleGap"/> × dimspace — bóng trục
        /// cách chuỗi ngoài cùng đều nhau mọi phía (người dùng 24/10: "không đều"). Phía không có dim: null.
        /// <c>TPA_DIM_AUTO</c> đặt vào <see cref="AxisGrid.OverhangBottom"/>… (làm tròn lên 50 mm).
        /// </summary>
        public static DimSideValues RequiredOverhangs(AxisGrid grid, IEnumerable<DimChain> chains, double dimSpace)
        {
            IReadOnlyList<double> xs = grid.VerticalPositions;
            IReadOnlyList<double> ys = grid.HorizontalPositions;
            double yLo = ys.Count > 0 ? ys.Min() : grid.OriginY;
            double yHi = ys.Count > 0 ? ys.Max() : grid.OriginY;
            double xLo = xs.Count > 0 ? xs.Min() : grid.OriginX;
            double xHi = xs.Count > 0 ? xs.Max() : grid.OriginX;
            var result = new DimSideValues();
            foreach (DimChain chain in chains ?? Array.Empty<DimChain>())
            {
                double need = chain.Side switch
                {
                    DimSides.Bottom => yLo - chain.Line,
                    DimSides.Top => chain.Line - yHi,
                    DimSides.Left => xLo - chain.Line,
                    _ => chain.Line - xHi,
                } + (BubbleGap * dimSpace);
                result.Raise(chain.Side, need);
            }

            return result;
        }

        /// <summary>
        /// Chỗ đặt số dim dọc một chuỗi (toạ độ dọc chuỗi + hàng: 0 = sát đường dim, 1 = nhích lên một hàng). Người dùng chốt 24/10: số
        /// LUÔN ở giữa đoạn (kể cả đoạn ngắn hơn số); chỉ khi hai số liền nhau chồng lên nhau mới dời — trước hết dãn hai số sang trái / phải
        /// một chút (mỗi số tối đa nửa bề rộng của nó, không đè số bên kia); không đủ thì số sau nhích lên một hàng.
        /// </summary>
        public static List<(double At, int Row)> DimTextPositions(IReadOnlyList<double> stations, double textHeight)
        {
            double t = textHeight;
            double gap = t * 0.3; // khe tối thiểu giữa hai số
            int count = Math.Max((stations?.Count ?? 0) - 1, 0);
            var at = new double[count];
            var row = new int[count];
            var half = new double[count];
            for (int i = 0; i < count; i++)
            {
                double a = stations![i], b = stations[i + 1];
                at[i] = (a + b) / 2;
                half[i] = ViewRules.EstimateWidth(Math.Round(b - a).ToString("0", CultureInfo.InvariantCulture), t) / 2;
            }

            // Số gần nhất phía trước cùng hàng (để kiểm chồng).
            int Previous(int i, int r)
            {
                for (int k = i - 1; k >= 0; k--)
                {
                    if (row[k] == r)
                    {
                        return k;
                    }
                }

                return -1;
            }

            double Overlap(int left, int right) => (at[left] + half[left] + gap) - (at[right] - half[right]);

            for (int i = 1; i < count; i++)
            {
                int p = Previous(i, 0);
                if (p < 0 || Overlap(p, i) <= 0)
                {
                    continue;
                }

                // Dãn sang hai bên, mỗi số tối đa nửa bề rộng của nó; số trước không được đè số trước nữa của nó.
                double need = Overlap(p, i);
                double movePrev = Math.Min(need / 2, half[p]);
                int pp = Previous(p, 0);
                if (pp >= 0)
                {
                    movePrev = Math.Min(movePrev, Math.Max(0, -Overlap(pp, p)));
                }

                double moveCur = need - movePrev;
                if (moveCur <= half[i] + 1e-9)
                {
                    at[p] -= movePrev;
                    at[i] += moveCur;
                    continue;
                }

                row[i] = 1; // vẫn chồng: số này nhích lên một hàng, giữa đoạn
                int q = Previous(i, 1);
                if (q >= 0 && Overlap(q, i) > 0)
                {
                    row[i] = 0; // hàng trên cũng chồng: về hàng 0, dãn hết sang phải
                    at[i] += need;
                }
            }

            return Enumerable.Range(0, count).Select(i => (at[i], row[i])).ToList();
        }

        /// <summary>
        /// Khoảng cần chừa DƯỚI khung bao lưới cho các chuỗi dim phía dưới (mm, ≥ 0): tới đường dim ngoài cùng + đầu đường gióng thò ra
        /// (DIMEXE 1,2 mm giấy ≈ 0,5 × chữ). Tên bản vẽ đặt dưới khoảng này để không đè lên dim.
        /// </summary>
        public static double BottomReserve(IEnumerable<DimChain> chains, double gridMinY, double textHeight)
        {
            // Điểm thấp nhất của đường dim (chuỗi xiên: đầu thấp hơn của đường dim — G2b; chuỗi ngang: y = Line như cũ).
            List<double> lows = (chains ?? Array.Empty<DimChain>()).Where(c => c.Side == DimSides.Bottom && c.Stations.Count > 0)
                .Select(c => Math.Min(c.Local(c.Stations[0], c.Line).Y, c.Local(c.Stations[c.Stations.Count - 1], c.Line).Y))
                .ToList();
            return lows.Count == 0 ? 0 : Math.Max(0, (gridMinY - lows.Min()) + (textHeight * 0.5));
        }

        /// <summary>
        /// Như trên + dim quạt / cung (G7): điểm thấp nhất của cung dim góc (kể cả khi cung đi qua điểm dưới cùng của đường tròn) và của đường dim bán kính;
        /// chữ số dim quạt cần thêm một cỡ chữ.
        /// </summary>
        public static double BottomReserve(IEnumerable<DimChain> chains, IEnumerable<FanDim> fans, double gridMinY, double textHeight)
        {
            double reserve = BottomReserve(chains, gridMinY, textHeight);
            foreach (FanDim fan in fans ?? Array.Empty<FanDim>())
            {
                double low = Math.Min(fan.At.Y, Math.Min(fan.A.Y, fan.B.Y));
                if (fan.Angular)
                {
                    double r = fan.A.DistanceTo(fan.Center);
                    double a0 = (fan.A - fan.Center).Angle;
                    double sweep = Angles.Normalize((fan.B - fan.Center).Angle - a0);
                    if (Angles.Normalize((-Math.PI / 2) - a0) <= sweep)
                    {
                        low = Math.Min(low, fan.Center.Y - r); // cung đi qua điểm thấp nhất
                    }
                }
                else
                {
                    low = Math.Min(low, Math.Min(fan.A.Y, fan.B.Y) + (fan.At.Y - ((fan.A.Y + fan.B.Y) / 2)));
                }

                reserve = Math.Max(reserve, (gridMinY - low) + textHeight);
            }

            return reserve;
        }

        private static bool SameStations(DimChain a, DimChain? b) =>
            b != null && a.Stations.Count == b.Stations.Count && a.Stations.Zip(b.Stations, (x, y) => Math.Abs(x - y) <= Merge).All(ok => ok);

        /// <summary>Hợp các khoảng chồng / chạm nhau (hở ≤ <see cref="Merge"/>).</summary>
        private static List<(double Lo, double Hi)> Union(List<(double Lo, double Hi)> intervals)
        {
            var result = new List<(double Lo, double Hi)>();
            foreach ((double lo, double hi) in intervals.OrderBy(i => i.Lo))
            {
                if (result.Count > 0 && lo <= result[result.Count - 1].Hi + Merge)
                {
                    (double plo, double phi) = result[result.Count - 1];
                    result[result.Count - 1] = (plo, Math.Max(phi, hi));
                }
                else
                {
                    result.Add((lo, hi));
                }
            }

            return result;
        }

        /// <summary>
        /// Tag tường của cả mặt bằng (spec tags-v2 T1): gộp đoạn cùng mã, song song, cùng đường giữa bề dày, nối nhau thành "mặt tường liền";
        /// một tag mỗi mặt liền (kiểu "đầy đủ" — kiểu "gọn" bỏ 24/10), đặt trên đoạn có khoảng tường liền dài nhất của mặt liền; bên trái đường
        /// vẽ, trừ khi bên trái là phía ngoài nhà (đi ra xa tường không gặp tường nào, phía phải thì gặp) → bên phải. Giới hạn: góc trong của
        /// nhà chữ L (đi ra vẫn gặp cánh kia) coi như tường trong.
        /// </summary>
        public static List<TagPlacement> WallTags(IReadOnlyList<Wall> walls, Func<Wall, string> codeOf, double textHeight, double halfDepth = 0) =>
            WallPlacements(walls, codeOf, textHeight, halfDepth).Select(p => p.Tag).ToList();

        /// <summary>Như <see cref="WallTags"/>, kèm các đoạn tường của mỗi mặt: ⟳ dựa vào đó giữ tag người dùng đã dời, đã xóa (<see cref="TagKeeper"/>).</summary>
        public static List<TagFace> WallFaces(IReadOnlyList<Wall> walls, Func<Wall, string> codeOf, double textHeight, double halfDepth = 0) =>
            WallPlacements(walls, codeOf, textHeight, halfDepth).Select(p =>
            {
                List<TagSegment> segments = Segments(p.Run);
                return new TagFace(new TagPose(p.Tag.At, p.Tag.Rotation), segments, segments.First(s => s.SourceId == p.Tag.SourceId));
            }).ToList();

        /// <summary>Mọi đoạn tường mà tag có thể bám.</summary>
        public static List<TagSegment> WallTagSegments(IEnumerable<Wall> walls) => Segments(WallSegments(walls ?? Array.Empty<Wall>(), _ => "x"));

        private static List<TagSegment> Segments(IEnumerable<WallSegmentInfo> list) => list.GroupBy(SourceOf).Select(g =>
        {
            WallSegmentInfo x = g.First();
            if (x.Arc.Length == 0)
            {
                return new TagSegment(g.Key, x.Frame.Segments.Count, x.Line.Start, x.Line.End, x.Wall.Thickness, x.Wall);
            }

            double half = (x.ArcTo - x.ArcFrom) / 2;
            x.Frame.Locate(x.ArcFrom + half, out int segment, out double t);
            Vector2 middle = x.Frame.PointAt(segment, t, x.Wall.CenterOffset), along = x.Frame.Direction(segment) * half;
            return new TagSegment(g.Key, x.Wall.Path.Count, middle - along, middle + along, x.Wall.Thickness, x.Wall);
        }).ToList();

        /// <summary>Mã nguồn của đoạn: "mã tường:số thứ tự", cả cung tường cong là một đoạn "mã tường:a&lt;số thứ tự&gt;".</summary>
        private static string SourceOf(WallSegmentInfo x) =>
            x.Wall.Id + ":" + (x.Arc.Length > 0 ? "a" + x.Source.ToString(CultureInfo.InvariantCulture) : x.Segment.ToString(CultureInfo.InvariantCulture));

        private static List<(TagPlacement Tag, List<WallSegmentInfo> Run)> WallPlacements(IReadOnlyList<Wall> walls, Func<Wall, string> codeOf, double textHeight, double halfDepth)
        {
            if (codeOf is null)
            {
                throw new ArgumentNullException(nameof(codeOf));
            }

            var result = new List<(TagPlacement Tag, List<WallSegmentInfo> Run)>();
            List<WallSegmentInfo> segments = WallSegments(walls ?? Array.Empty<Wall>(), codeOf);
            foreach (List<WallSegmentInfo> run in Runs(segments))
            {
                WallSegmentInfo best = run.OrderByDescending(x => x.FreeHi - x.FreeLo).First();
                double mid = (best.FreeLo + best.FreeHi) / 2;
                if (best.Arc.Length > 0)
                {
                    // Tường cong (G5): giữa khoảng tường liền dài nhất của cả cung → dây cung chứa điểm đó.
                    WallSegmentInfo arc = best;
                    List<(double Lo, double Hi)> free = SectionCutter.Subtract(arc.ArcFrom, arc.ArcTo,
                        (arc.Wall.Openings ?? new List<WallOpening>()).Select(o => (o.Start, o.End)));
                    double at = free.Count == 0 ? (arc.ArcFrom + arc.ArcTo) / 2 : free.OrderByDescending(f => f.Hi - f.Lo).Select(f => (f.Lo + f.Hi) / 2).First();
                    best = run.OrderBy(x => Math.Max(0, Math.Max(x.Frame.SegmentStart(x.Segment) - at, at - x.Frame.SegmentStart(x.Segment) - x.Frame.Segments[x.Segment].Length))).First();
                    mid = Math.Min(Math.Max(at - best.Frame.SegmentStart(best.Segment), 0), best.Frame.Segments[best.Segment].Length);
                }

                double reach = (best.Wall.Thickness / 2) + Reach(textHeight, halfDepth);
                Vector2 normal = best.Frame.Normal(best.Segment);
                Vector2 left = best.Frame.PointAt(best.Segment, mid, best.Wall.CenterOffset + reach);
                Vector2 right = best.Frame.PointAt(best.Segment, mid, best.Wall.CenterOffset - reach);
                result.Add((new TagPlacement
                {
                    At = IsOutside(left, normal, right, segments, best) ? right : left,
                    Rotation = Readable(best.Frame.Direction(best.Segment).Angle),
                    Text = best.Code,
                    Boxed = true,
                    Wall = best.Wall,
                    SourceId = SourceOf(best),
                }, run));
            }

            return result;
        }

        /// <summary>
        /// Tag cửa / cửa sổ của cả mặt bằng: mã kiểu cửa tại tâm ô cửa, lệch ra phía KHÔNG mở cánh (mở trái → phải và ngược lại) nửa bề dày
        /// + 1,4 × chữ — nhưng nếu phía đó là ngoài nhà (tường ngoài) thì đặt vào TRONG nhà (người dùng 24/10: tag S1 ngoài nhà đè số dim).
        /// </summary>
        public static List<TagPlacement> OpeningTags(IReadOnlyList<Wall> walls, Func<WallOpening, string> codeOf, double textHeight, double halfDepth = 0) =>
            OpeningPlacements(walls, codeOf, textHeight, halfDepth).Select(p => p.Tag).ToList();

        /// <summary>Như <see cref="OpeningTags"/>, kèm đoạn tường của ô cửa (<see cref="TagKeeper"/>).</summary>
        public static List<TagFace> OpeningFaces(IReadOnlyList<Wall> walls, Func<WallOpening, string> codeOf, double textHeight, double halfDepth = 0) =>
            OpeningPlacements(walls, codeOf, textHeight, halfDepth).Select(p =>
            {
                var segment = new TagSegment(p.Tag.SourceId, 1, p.Line.Start, p.Line.End, p.Tag.Wall!.Thickness, p.Tag.Wall, p.Tag.Opening);
                return new TagFace(new TagPose(p.Tag.At, p.Tag.Rotation), new[] { segment }, segment);
            }).ToList();

        private static List<(TagPlacement Tag, Segment2 Line)> OpeningPlacements(IReadOnlyList<Wall> walls, Func<WallOpening, string> codeOf, double textHeight, double halfDepth)
        {
            var result = new List<(TagPlacement Tag, Segment2 Line)>();
            List<Wall> list = (walls ?? Array.Empty<Wall>()).Where(w => w != null).ToList();
            List<WallSegmentInfo> segments = WallSegments(list, _ => "x");
            foreach (Wall wall in list)
            {
                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2 || wall.Openings is null)
                {
                    continue;
                }

                var frame = new WallPathFrame(path, wall.Closed);
                foreach (WallOpening opening in wall.Openings)
                {
                    string code = codeOf?.Invoke(opening) ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(code) || !frame.Locate(opening.Station, out int segment, out double t))
                    {
                        continue;
                    }

                    double side = string.Equals(opening.Swing, OpeningSwing.Left, StringComparison.Ordinal) ? -1 : 1;
                    double reach = (wall.Thickness / 2) + Reach(textHeight, halfDepth);
                    Vector2 chosen = frame.PointAt(segment, t, wall.CenterOffset + (side * reach));
                    Vector2 other = frame.PointAt(segment, t, wall.CenterOffset - (side * reach));
                    Vector2 outward = frame.Normal(segment) * side;
                    WallSegmentInfo? self = segments.FirstOrDefault(x => ReferenceEquals(x.Wall, wall) && x.Segment == segment);
                    Vector2 middle = frame.PointAt(segment, t, wall.CenterOffset), half = frame.Direction(segment) * (opening.Width / 2);
                    result.Add((new TagPlacement
                    {
                        At = self != null && IsOutside(chosen, outward, other, segments, self) ? other : chosen,
                        Rotation = Readable(frame.Direction(segment).Angle),
                        Text = code.Trim(),
                        Wall = wall,
                        Opening = opening,
                        SourceId = opening.Id,
                    }, new Segment2(middle - half, middle + half)));
                }
            }

            return result;
        }

        /// <summary>
        /// Tâm tag cách mặt tường: 1,4 × chữ (tag 1 dòng như R6b); ký hiệu to hơn (T3, vd. tròn 3 dòng) có nửa bề sâu vuông góc tường
        /// <paramref name="halfDepth"/> → cách thêm để mép ký hiệu hở mặt tường 0,5 × chữ.
        /// </summary>
        public static double Reach(double textHeight, double halfDepth) => Math.Max(textHeight * 1.4, halfDepth + (textHeight * 0.5));

        /// <summary>Điểm <paramref name="candidate"/> (đi tiếp theo <paramref name="outward"/>) ở ngoài nhà còn <paramref name="other"/> (đi ngược lại) ở trong?</summary>
        private static bool IsOutside(Vector2 candidate, Vector2 outward, Vector2 other, List<WallSegmentInfo> segments, WallSegmentInfo self) =>
            !HitsWall(candidate, outward, segments, self) && HitsWall(other, -outward, segments, self);

        private sealed class WallSegmentInfo
        {
            public Wall Wall = null!;
            public WallPathFrame Frame = null!;
            public int Segment;
            public string Code = string.Empty;

            /// <summary>Đường giữa bề dày (đường vẽ dời <see cref="Wall.CenterOffset"/>).</summary>
            public Segment2 Line;

            /// <summary>Khoảng tường liền dài nhất (không lỗ mở), tính từ đầu đoạn.</summary>
            public double FreeLo;
            public double FreeHi;

            /// <summary>Dây cung của tường cong (G5): khóa cung (rỗng = đoạn thẳng) + station hai đầu cung.</summary>
            public string Arc = string.Empty;
            public int Source;
            public double ArcFrom;
            public double ArcTo;
        }

        private static List<WallSegmentInfo> WallSegments(IEnumerable<Wall> walls, Func<Wall, string> codeOf)
        {
            var result = new List<WallSegmentInfo>();
            foreach (Wall wall in walls.Where(w => w != null))
            {
                string code = (codeOf(wall) ?? string.Empty).Trim();
                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (code.Length == 0 || path.Count < 2)
                {
                    continue;
                }

                var frame = new WallPathFrame(path, wall.Closed);
                List<int> sources = WallPath.SegmentSources(wall);
                var arcs = new HashSet<int>(WallPath.Arcs(wall).Select(a => a.Segment));
                var arcRanges = new Dictionary<int, (double From, double To)>();
                foreach ((int first, int last, int source) in WallPath.SegmentGroups(wall))
                {
                    if (arcs.Contains(source) && last < frame.Segments.Count)
                    {
                        arcRanges[source] = (frame.SegmentStart(first), frame.SegmentStart(last) + frame.Segments[last].Length);
                    }
                }

                for (int k = 0; k < frame.Segments.Count; k++)
                {
                    Segment2 segment = frame.Segments[k];
                    int source = k < sources.Count ? sources[k] : k;
                    bool onArc = arcRanges.ContainsKey(source);
                    if (segment.Length <= Merge && !onArc)
                    {
                        continue;
                    }

                    double s0 = frame.SegmentStart(k);
                    double length = segment.Length;
                    IEnumerable<(double Lo, double Hi)> holes = (wall.Openings ?? new List<WallOpening>())
                        .Select(o => (o.Start - s0, o.End - s0))
                        .Where(h => h.Item2 > 0 && h.Item1 < length);
                    List<(double Lo, double Hi)> free = SectionCutter.Subtract(0, length, holes);
                    (double lo, double hi) = free.Count == 0 ? (0.0, length) : free.OrderByDescending(f => f.Hi - f.Lo).First();
                    result.Add(new WallSegmentInfo
                    {
                        Wall = wall,
                        Frame = frame,
                        Segment = k,
                        Code = code,
                        Line = segment.Offset(wall.CenterOffset),
                        FreeLo = lo,
                        FreeHi = hi,
                        Arc = onArc ? wall.Id + "/" + source.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty,
                        Source = source,
                        ArcFrom = onArc ? arcRanges[source].From : 0,
                        ArcTo = onArc ? arcRanges[source].To : 0,
                    });
                }
            }

            return result;
        }

        /// <summary>Gộp đoạn thành mặt tường liền: cùng mã, song song, cùng đường giữa bề dày (≤ 1 mm), nối / chồng nhau (khe ≤ 1 mm).</summary>
        private static List<List<WallSegmentInfo>> Runs(List<WallSegmentInfo> segments)
        {
            int[] parent = Enumerable.Range(0, segments.Count).ToArray();
            int Find(int i) => parent[i] == i ? i : (parent[i] = Find(parent[i]));
            double parallel = Math.Sin(0.01 * Math.PI / 180);
            for (int i = 0; i < segments.Count; i++)
            {
                for (int j = i + 1; j < segments.Count; j++)
                {
                    // Dây cung của cùng một cung = một mặt tường liền (G5).
                    if (segments[i].Arc.Length > 0 && segments[i].Arc == segments[j].Arc)
                    {
                        parent[Find(i)] = Find(j);
                        continue;
                    }

                    Segment2 a = segments[i].Line, b = segments[j].Line;
                    if (segments[i].Arc.Length > 0 || segments[j].Arc.Length > 0 || segments[i].Code != segments[j].Code || Math.Abs(a.Direction.Cross(b.Direction)) > parallel
                        || Math.Abs(a.Direction.Cross(b.Start - a.Start)) > Merge || Math.Abs(a.Direction.Cross(b.End - a.Start)) > Merge)
                    {
                        continue;
                    }

                    Vector2 u = a.Direction;
                    double a0 = Math.Min(a.Start.Dot(u), a.End.Dot(u)), a1 = Math.Max(a.Start.Dot(u), a.End.Dot(u));
                    double b0 = Math.Min(b.Start.Dot(u), b.End.Dot(u)), b1 = Math.Max(b.Start.Dot(u), b.End.Dot(u));
                    if (b0 <= a1 + Merge && a0 <= b1 + Merge)
                    {
                        parent[Find(i)] = Find(j);
                    }
                }
            }

            return Enumerable.Range(0, segments.Count).GroupBy(Find).Select(g => g.Select(i => segments[i]).ToList()).ToList();
        }

        /// <summary>Đi từ <paramref name="from"/> theo <paramref name="direction"/> có gặp đường giữa của tường nào (trừ đoạn đang tag)?</summary>
        private static bool HitsWall(Vector2 from, Vector2 direction, List<WallSegmentInfo> segments, WallSegmentInfo self)
        {
            var ray = new Segment2(from, from + direction);
            foreach (WallSegmentInfo other in segments)
            {
                if (ReferenceEquals(other, self))
                {
                    continue;
                }

                if (ray.TryIntersectLines(other.Line, out _, out double along, out double t)
                    && along > 0 && t >= -Merge / other.Line.Length && t <= 1 + (Merge / other.Line.Length))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Tag (toạ độ lưới) → toạ độ thật khi lưới đặt tại <paramref name="origin"/>, xoay <paramref name="angle"/>: điểm + góc chữ (luôn đọc
        /// được, không lộn ngược).
        /// </summary>
        public static (Vector2 At, double Rotation) ToWorld(TagPlacement tag, Vector2 origin, double angle)
        {
            if (tag is null)
            {
                throw new ArgumentNullException(nameof(tag));
            }

            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            var at = new Vector2(origin.X + (tag.At.X * c) - (tag.At.Y * s), origin.Y + (tag.At.X * s) + (tag.At.Y * c));
            return (at, Readable(tag.Rotation + angle));
        }

        /// <summary>Góc chữ đọc được: đưa về (−90°, 90°].</summary>
        public static double Readable(double angle)
        {
            double a = Math.IEEERemainder(angle, 2 * Math.PI);
            if (a > (Math.PI / 2) + 1e-9)
            {
                a -= Math.PI;
            }
            else if (a <= (-Math.PI / 2) + 1e-9)
            {
                a += Math.PI;
            }

            return a;
        }

        private static void AddChain(List<DimChain> result, char side, int layer, bool horizontal, double line, double toward, IEnumerable<double> values)
        {
            var chain = new DimChain { Side = side.ToString(), Layer = layer, Horizontal = horizontal, Line = line, Toward = toward };
            foreach (double v in values.OrderBy(v => v))
            {
                if (chain.Stations.Count == 0 || v - chain.Stations[chain.Stations.Count - 1] > Merge)
                {
                    chain.Stations.Add(v);
                }
            }

            if (chain.Stations.Count >= 2)
            {
                result.Add(chain);
            }
        }
    }

    public static class AnnotationStorage
    {
        public const string DimSetType = "tpa.dimset";

        public const string TagSetType = "tpa.tagset";

        public static readonly EnvelopeSerializer<AnnotationSet> DimSets = new EnvelopeSerializer<AnnotationSet>(DimSetType, 1);

        public static readonly EnvelopeSerializer<AnnotationSet> TagSets = new EnvelopeSerializer<AnnotationSet>(TagSetType, 1);

        public static bool IsDimSet(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DimSetType, StringComparison.Ordinal);

        public static bool IsTagSet(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, TagSetType, StringComparison.Ordinal);

        public const string TagItemType = "tpa.tag";

        public static readonly EnvelopeSerializer<TagItem> TagItems = new EnvelopeSerializer<TagItem>(TagItemType, 1);

        public static bool IsTagItem(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, TagItemType, StringComparison.Ordinal);
    }
}
