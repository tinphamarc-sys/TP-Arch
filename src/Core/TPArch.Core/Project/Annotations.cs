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
        /// Bộ tag: chỉnh tay được giữ qua ⟳ (áp từ file đối tác, ADR-0011) — theo <see cref="TagPlacement.SourceId"/>: vị trí / góc (toạ độ
        /// lưới), chữ thuộc tính, ẩn. Bộ dim: rỗng.
        /// </summary>
        [DataMember(Name = "tagOverrides", Order = 7, EmitDefaultValue = false)]
        public List<TagOverride> TagOverrides { get; set; } = null!;

        /// <summary>Ghi đè của tag <paramref name="sourceId"/> (null = không có).</summary>
        public TagOverride? OverrideFor(string? sourceId) =>
            string.IsNullOrEmpty(sourceId) ? null : TagOverrides.FirstOrDefault(o => string.Equals(o.SourceId, sourceId, StringComparison.Ordinal));

        /// <summary>Ghi đè của tag <paramref name="sourceId"/>; chưa có → tạo mới.</summary>
        public TagOverride EnsureOverride(string sourceId)
        {
            TagOverride? existing = OverrideFor(sourceId);
            if (existing != null)
            {
                return existing;
            }

            var created = new TagOverride { SourceId = sourceId ?? string.Empty };
            TagOverrides.Add(created);
            return created;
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
        }

        private void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("D");
            Sides = DimSides.All;
            Content = TagContents.All;
            TagHandles = new List<long>();
            TagOverrides = new List<TagOverride>();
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

        public string? TextFor(string tag)
        {
            foreach (KeyValuePair<string, string> pair in Texts)
            {
                if (string.Equals(pair.Key, tag, StringComparison.OrdinalIgnoreCase))
                {
                    return pair.Value;
                }
            }

            return null;
        }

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
                var candidates = new List<DimChain>();

                // Lớp 1: chi tiết.
                if (hasWalls)
                {
                    double lo = horizontal ? minX : minY;
                    double hi = horizontal ? maxX : maxY;
                    AddChain(candidates, side, 1, horizontal, 0, -outward, DetailStations(list, horizontal, face, outward, lo, hi));
                }

                // Lớp 2: trục vuông góc phía đó.
                IReadOnlyList<double> axes = horizontal ? xs : ys;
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
                    AddChain(candidates, side, 3, horizontal, 0, -outward, horizontal ? new[] { minX, maxX } : new[] { minY, maxY });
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

                result.AddRange(candidates);
            }

            return result;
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
            List<DimChain> bottom = (chains ?? Array.Empty<DimChain>()).Where(c => c.Side == DimSides.Bottom).ToList();
            return bottom.Count == 0 ? 0 : Math.Max(0, (gridMinY - bottom.Min(c => c.Line)) + (textHeight * 0.5));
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
        public static List<TagPlacement> WallTags(IReadOnlyList<Wall> walls, Func<Wall, string> codeOf, double textHeight, double halfDepth = 0)
        {
            if (codeOf is null)
            {
                throw new ArgumentNullException(nameof(codeOf));
            }

            var result = new List<TagPlacement>();
            List<WallSegmentInfo> segments = WallSegments(walls ?? Array.Empty<Wall>(), codeOf);
            foreach (List<WallSegmentInfo> run in Runs(segments))
            {
                WallSegmentInfo best = run.OrderByDescending(x => x.FreeHi - x.FreeLo).First();
                double mid = (best.FreeLo + best.FreeHi) / 2;
                double reach = (best.Wall.Thickness / 2) + Reach(textHeight, halfDepth);
                Vector2 normal = best.Frame.Normal(best.Segment);
                Vector2 left = best.Frame.PointAt(best.Segment, mid, best.Wall.CenterOffset + reach);
                Vector2 right = best.Frame.PointAt(best.Segment, mid, best.Wall.CenterOffset - reach);
                result.Add(new TagPlacement
                {
                    At = IsOutside(left, normal, right, segments, best) ? right : left,
                    Rotation = Readable(best.Frame.Direction(best.Segment).Angle),
                    Text = best.Code,
                    Boxed = true,
                    Wall = best.Wall,
                    SourceId = best.Wall.Id + ":" + best.Segment.ToString(System.Globalization.CultureInfo.InvariantCulture),
                });
            }

            return result;
        }

        /// <summary>
        /// Tag cửa / cửa sổ của cả mặt bằng: mã kiểu cửa tại tâm ô cửa, lệch ra phía KHÔNG mở cánh (mở trái → phải và ngược lại) nửa bề dày
        /// + 1,4 × chữ — nhưng nếu phía đó là ngoài nhà (tường ngoài) thì đặt vào TRONG nhà (người dùng 24/10: tag S1 ngoài nhà đè số dim).
        /// </summary>
        public static List<TagPlacement> OpeningTags(IReadOnlyList<Wall> walls, Func<WallOpening, string> codeOf, double textHeight, double halfDepth = 0)
        {
            var result = new List<TagPlacement>();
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
                    result.Add(new TagPlacement
                    {
                        At = self != null && IsOutside(chosen, outward, other, segments, self) ? other : chosen,
                        Rotation = Readable(frame.Direction(segment).Angle),
                        Text = code.Trim(),
                        Wall = wall,
                        Opening = opening,
                        SourceId = opening.Id,
                    });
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
                for (int k = 0; k < frame.Segments.Count; k++)
                {
                    Segment2 segment = frame.Segments[k];
                    if (segment.Length <= Merge)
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
                    Segment2 a = segments[i].Line, b = segments[j].Line;
                    if (segments[i].Code != segments[j].Code || Math.Abs(a.Direction.Cross(b.Direction)) > parallel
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

        /// <summary>Ngược của <see cref="ToWorld"/>: điểm + góc thật → toạ độ lưới đặt tại <paramref name="origin"/>, xoay <paramref name="angle"/>.</summary>
        public static (Vector2 At, double Rotation) ToLocal(Vector2 world, double worldRotation, Vector2 origin, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            double dx = world.X - origin.X;
            double dy = world.Y - origin.Y;
            return (new Vector2((dx * c) + (dy * s), (-dx * s) + (dy * c)), worldRotation - angle);
        }

        /// <summary>Áp ghi đè vị trí / góc (nếu có) lên tag vừa tính; trả về false nếu tag bị ẩn.</summary>
        public static bool ApplyOverride(TagPlacement tag, TagOverride? tagOverride)
        {
            if (tag is null)
            {
                throw new ArgumentNullException(nameof(tag));
            }

            if (tagOverride is null)
            {
                return true;
            }

            if (tagOverride.Hidden)
            {
                return false;
            }

            if (tagOverride.HasPosition)
            {
                tag.At = new Vector2(tagOverride.X, tagOverride.Y);
                tag.Rotation = tagOverride.Rotation;
            }

            return true;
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
