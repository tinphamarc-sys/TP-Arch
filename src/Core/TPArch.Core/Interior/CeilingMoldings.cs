using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Interior
{
    /// <summary>Một đỉnh biên dạng chỉ trần (mm): X = rộng ra khỏi tường dọc trần, Y = xuống dưới trần. (0, 0) = góc trần – tường.</summary>
    [DataContract]
    public sealed class MoldingPoint
    {
        public MoldingPoint()
        {
        }

        public MoldingPoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        [DataMember(Name = "x", Order = 1)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 2)]
        public double Y { get; set; }

        public Vector2 ToVector() => new Vector2(X, Y);
    }

    /// <summary>
    /// BIÊN DẠNG chỉ trần (spec <c>docs/specs/interior/ceiling-molding.md</c>, người dùng chốt 20/12): polyline kín cỡ thật (mm) trong hệ góc trần – tường, đỉnh đầu (0, 0).
    /// Mẫu của tool <see cref="MoldingProfiles.BuiltIn"/>; mẫu của người dùng = file JSON trong <c>TP Arch\Thư viện\Chỉ trần</c> (<see cref="MoldingLibraryStore"/>).
    /// </summary>
    [DataContract]
    public sealed class MoldingProfile
    {
        public MoldingProfile()
        {
            SetDefaults();
        }

        /// <summary>Mã (CT1…) — khóa trong thư viện.</summary>
        [DataMember(Name = "code", Order = 1)]
        public string Code { get; set; } = null!;

        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = null!;

        [DataMember(Name = "material", Order = 3)]
        public string Material { get; set; } = null!;

        /// <summary>Mã sản phẩm của nhà cung cấp (không bắt buộc).</summary>
        [DataMember(Name = "supplierCode", Order = 4, EmitDefaultValue = false)]
        public string SupplierCode { get; set; } = null!;

        /// <summary>Đơn giá (đ/m, 0 = chưa có).</summary>
        [DataMember(Name = "unitPrice", Order = 5, EmitDefaultValue = false)]
        public double UnitPrice { get; set; }

        [DataMember(Name = "points", Order = 6)]
        public List<MoldingPoint> Points { get; set; } = null!;

        /// <summary>Bộ thư viện chứa mẫu (thư mục con của <c>Thư việnChỉ trần</c>; rỗng = "Của tôi"; mẫu tool = <see cref="MoldingLibraryRules.ToolSet"/>). Không lưu vào file / bản vẽ.</summary>
        public string Set
        {
            get => _set ?? string.Empty;
            set => _set = value;
        }

        private string? _set;

        /// <summary>Rộng (ra khỏi tường) cỡ gốc.</summary>
        public double Width => Points.Count == 0 ? 0 : Points.Max(p => p.X);

        /// <summary>Cao (xuống dưới trần) cỡ gốc.</summary>
        public double Height => Points.Count == 0 ? 0 : Points.Max(p => p.Y);

        public List<Vector2> Vectors() => Points.Select(p => p.ToVector()).ToList();

        public MoldingProfile Clone() => new MoldingProfile
        {
            Code = Code,
            Name = Name,
            Material = Material,
            SupplierCode = SupplierCode,
            UnitPrice = UnitPrice,
            Points = Points.Select(p => new MoldingPoint(p.X, p.Y)).ToList(),
            Set = Set,
        };

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Code ??= string.Empty;
            Name ??= string.Empty;
            Material ??= string.Empty;
            SupplierCode ??= string.Empty;
            Points ??= new List<MoldingPoint>();
        }

        private void SetDefaults()
        {
            Code = string.Empty;
            Name = string.Empty;
            Material = string.Empty;
            SupplierCode = string.Empty;
            Points = new List<MoldingPoint>();
        }
    }

    /// <summary>Kiểu hình chỉ trần trên bản vẽ.</summary>
    public static class MoldingKinds
    {
        /// <summary>Trên mặt bằng: polyline mép chỉ + nét gân.</summary>
        public const string Plan = "plan";

        /// <summary>Trên mặt cắt / mặt đứng: polyline kín biên dạng ở góc trần – tường.</summary>
        public const string Section = "section";

        /// <summary>Trên mặt cắt / mặt đứng: chỉ NHIỀU ĐIỂM chạy dọc trần (góc gấp của tường = biên dạng thấy; hai đầu cắt / thấy / cụt) — <see cref="MoldingRun"/>.</summary>
        public const string Run = "run";
    }

    /// <summary>
    /// CHỖ của chỉ (người dùng chốt 21/12, spec <c>docs/specs/interior/skirting.md</c>): chỉ trần (góc trần – tường, biên dạng đi XUỐNG) hay len chân tường (góc sàn – tường, biên dạng đi
    /// LÊN). Cùng dữ liệu / bộ ghi / panel / thư viện / bảng — chỉ khác hướng biên dạng, cos mặc định, mẫu tool, mã, chip vật liệu, thư mục thư viện.
    /// </summary>
    public static class MoldingPlaces
    {
        /// <summary>Chỉ trần (mặc định — dữ liệu cũ không có ô <c>place</c>).</summary>
        public const string Ceiling = "";

        /// <summary>Len chân tường.</summary>
        public const string Floor = "floor";

        public static bool IsFloor(string? place) => string.Equals(place, Floor, StringComparison.Ordinal);

        public static string Normalize(string? place) => IsFloor(place) ? Floor : Ceiling;

        /// <summary>Hướng Y bản vẽ đi RA KHỎI mặt tì (mặt cắt đứng thẳng): trần −1 (xuống), sàn +1 (lên).</summary>
        public static int Away(string? place) => IsFloor(place) ? 1 : -1;

        /// <summary>Cos mặc định: trần +2.700, len ±0.000 (mặt sàn hoàn thiện).</summary>
        public static double DefaultElevation(string? place) => IsFloor(place) ? 0 : MoldingRules.DefaultElevation;

        /// <summary>Tiền tố mã mẫu: CT1… / L1….</summary>
        public static string CodePrefix(string? place) => IsFloor(place) ? "L" : "CT";

        public static IReadOnlyList<MoldingProfile> BuiltIn(string? place) => IsFloor(place) ? SkirtingProfiles.BuiltIn : MoldingProfiles.BuiltIn;

        public static bool IsBuiltIn(string? place, string? code) => BuiltIn(place).Any(p => string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase));

        /// <summary>Chip vật liệu trên thư viện.</summary>
        public static IReadOnlyList<string> MaterialChips(string? place) => IsFloor(place) ? SkirtingChips : CeilingChips;

        /// <summary>Tên gọi (chữ thường): "chỉ trần" / "len tường".</summary>
        public static string Noun(string? place) => IsFloor(place) ? "len tường" : "chỉ trần";

        /// <summary>Tiêu đề (hoa chữ đầu): "Chỉ trần" / "Len tường".</summary>
        public static string Title(string? place) => IsFloor(place) ? "Len tường" : "Chỉ trần";

        /// <summary>Góc tì: "góc trần – tường" / "góc sàn – tường".</summary>
        public static string Corner(string? place) => IsFloor(place) ? "góc sàn – tường" : "góc trần – tường";

        private static readonly string[] CeilingChips = { "PU", "Thạch cao", "Gỗ" };

        private static readonly string[] SkirtingChips = { "Gỗ", "Gạch", "Nhựa", "Nhôm" };
    }

    /// <summary>Biên dạng len mẫu của tool (spec skirting.md câu 4): (0, 0) = góc sàn – tường, X = dày ra khỏi tường, Y = cao LÊN khỏi sàn.</summary>
    public static class SkirtingProfiles
    {
        public static IReadOnlyList<MoldingProfile> BuiltIn { get; } = new[]
        {
            Make("L1", "Gỗ phẳng", "Gỗ", new[] { (0.0, 0.0), (12, 0), (12, 94), (9, 100), (0, 100) }),
            Make("L2", "Cổ điển", "Gỗ", new[] { (0.0, 0.0), (18, 0), (18, 84) }.Concat(Arc(9, 84, 9, 14, 0, Math.PI / 2, 10).Skip(1))
                .Concat(new[] { (9.0, 104.0), (5, 108), (5, 120), (0, 120) })),
            Make("L3", "Gạch cắt", "Gạch", new[] { (0.0, 0.0), (10, 0), (10, 100), (0, 100) }),
            Make("L4", "Nhựa vát", "Nhựa", new[] { (0.0, 0.0), (15, 0), (15, 55), (5, 80), (0, 80) }),
            Make("L5", "Nhôm âm", "Nhôm", new[] { (0.0, 0.0), (10, 0), (10, 3), (3, 3), (3, 57), (10, 57), (10, 60), (0, 60) }),
        };

        private static MoldingProfile Make(string code, string name, string material, IEnumerable<(double X, double Y)> points) => new MoldingProfile
        {
            Code = code,
            Name = name,
            Material = material,
            Points = points.Select(p => new MoldingPoint(Math.Round(p.X, 2), Math.Round(p.Y, 2))).ToList(),
        };

        private static IEnumerable<(double, double)> Arc(double cx, double cy, double rx, double ry, double a0, double a1, int n)
        {
            for (int i = 0; i <= n; i++)
            {
                double a = a0 + ((a1 - a0) * i / n);
                yield return (cx + (rx * Math.Cos(a)), cy + (ry * Math.Sin(a)));
            }
        }
    }

    /// <summary>
    /// CHỈ TRẦN trên bản vẽ (spec <c>docs/specs/interior/ceiling-molding.md</c>): polyline THƯỜNG mang dữ liệu này (<see cref="MoldingStorage"/>). Mặt bằng: polyline = MÉP chỉ (mép xa
    /// tường), nét gân / đầu chỉ do tool vẽ theo (<see cref="MoldingRules.PlanLines"/>); mặt cắt: polyline kín = biên dạng. Hình = chính polyline: MOVE / grip / COPY tự do (AGENTS mục 29).
    /// </summary>
    [DataContract]
    public sealed class CeilingMolding
    {
        public CeilingMolding()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary><see cref="MoldingKinds"/>.</summary>
        [DataMember(Name = "kind", Order = 2)]
        public string Kind { get; set; } = null!;

        /// <summary>Bản chép biên dạng lúc vẽ (bản vẽ không phụ thuộc thư viện trên máy).</summary>
        [DataMember(Name = "profile", Order = 3)]
        public MoldingProfile Profile { get; set; } = null!;

        /// <summary>Rộng đang dùng (mm, ra khỏi tường).</summary>
        [DataMember(Name = "width", Order = 4)]
        public double Width { get; set; }

        /// <summary>Cao đang dùng (mm, xuống dưới trần).</summary>
        [DataMember(Name = "height", Order = 5)]
        public double Height { get; set; }

        /// <summary>Cos mặt trần chỉ tì vào (mm, so với ±0.000).</summary>
        [DataMember(Name = "elevation", Order = 6)]
        public double Elevation { get; set; }

        /// <summary>Đầu chỉ hở: true = vát 45° (mặc định), false = vuông.</summary>
        [DataMember(Name = "squareEnds", Order = 7, EmitDefaultValue = false)]
        public bool SquareEnds { get; set; }

        /// <summary>
        /// Người dùng đã cắt đầu chỉ bằng lệnh AutoCAD (TRIM, BREAK): mặt đầu ở điểm đầu của mép nghiêng bao nhiêu (<see cref="MoldingEndCut"/>). null = theo <see cref="SquareEnds"/>.
        /// </summary>
        [DataMember(Name = "cutStart", Order = 19, EmitDefaultValue = false)]
        public double? CutStart { get; set; }

        /// <summary>Như <see cref="CutStart"/>, ở điểm cuối của mép.</summary>
        [DataMember(Name = "cutEnd", Order = 20, EmitDefaultValue = false)]
        public double? CutEnd { get; set; }

        /// <summary>Hai đầu chỉ hở đang cắt thế nào. Ghi: đầu nào đúng kiểu chung (<see cref="SquareEnds"/>) thì không ghi riêng.</summary>
        public MoldingEndCut Ends
        {
            get => new MoldingEndCut(CutStart ?? Common, CutEnd ?? Common);
            set
            {
                if (value.Start == value.End && (value.Start == MoldingEndCut.Square || value.Start == MoldingEndCut.Miter))
                {
                    SquareEnds = value.Start == MoldingEndCut.Square;
                }

                CutStart = value.Start == Common ? (double?)null : value.Start;
                CutEnd = value.End == Common ? (double?)null : value.End;
            }
        }

        private double Common => SquareEnds ? MoldingEndCut.Square : MoldingEndCut.Miter;

        /// <summary>Mặt bằng chỉ vẽ viền (không gân).</summary>
        [DataMember(Name = "outlineOnly", Order = 8, EmitDefaultValue = false)]
        public bool OutlineOnly { get; set; }

        /// <summary>Mặt bằng: tường ở phía TRÁI của chiều polyline mép chỉ.</summary>
        [DataMember(Name = "wallLeft", Order = 9, EmitDefaultValue = false)]
        public bool WallLeft { get; set; }

        /// <summary>Theo phòng (gạt "Phòng"): mã phòng; rỗng = tự do.</summary>
        [DataMember(Name = "roomId", Order = 10, EmitDefaultValue = false)]
        public string RoomId { get; set; } = null!;

        /// <summary>Tên phòng lúc gắn (hiện trên panel).</summary>
        [DataMember(Name = "roomName", Order = 11, EmitDefaultValue = false)]
        public string RoomName { get; set; } = null!;

        [DataMember(Name = "supplierCode", Order = 12, EmitDefaultValue = false)]
        public string SupplierCode { get; set; } = null!;

        /// <summary>Đơn giá (đ/m, 0 = chưa có).</summary>
        [DataMember(Name = "unitPrice", Order = 13, EmitDefaultValue = false)]
        public double UnitPrice { get; set; }

        /// <summary>Cao / Rộng đổi giữ tỷ lệ (🔒, mặc định bật).</summary>
        [DataMember(Name = "freeRatio", Order = 14, EmitDefaultValue = false)]
        public bool FreeRatio { get; set; }

        /// <summary>Chỉ nhiều điểm trên mặt cắt (polyline mang dữ liệu = nét thấy đáy chỉ, <see cref="MoldingRun"/>).</summary>
        [DataMember(Name = "run", Order = 15, EmitDefaultValue = false)]
        public MoldingRun? Run { get; set; }

        /// <summary>Chỗ: <see cref="MoldingPlaces.Ceiling"/> (rỗng — chỉ trần, dữ liệu cũ) hoặc <see cref="MoldingPlaces.Floor"/> (len chân tường, spec skirting.md).</summary>
        [DataMember(Name = "place", Order = 16, EmitDefaultValue = false)]
        public string Place { get; set; } = null!;

        /// <summary>Len mặt bằng: gạt [Cắt cửa | Liền] = Liền (không dừng ở cửa đi).</summary>
        [DataMember(Name = "continuous", Order = 17, EmitDefaultValue = false)]
        public bool Continuous { get; set; }

        /// <summary>Vẽ chế độ Phòng nhưng chỗ đó chưa có tag phòng → đặt phòng sau thì tự gắn (<see cref="MoldingRooms"/>). Trường có mặc định — không tăng phiên bản dữ liệu.</summary>
        [DataMember(Name = "awaitRoom", Order = 18, EmitDefaultValue = false)]
        public bool AwaitRoom { get; set; }

        /// <summary>Len chân tường (không phải chỉ trần).</summary>
        public bool IsFloor => MoldingPlaces.IsFloor(Place);

        /// <summary>Hướng Y bản vẽ ra khỏi mặt tì trên mặt cắt (<see cref="MoldingPlaces.Away"/>).</summary>
        public int Away => MoldingPlaces.Away(Place);

        /// <summary>Trên mặt bằng (không phải mặt cắt một biên dạng / chỉ nhiều điểm trên mặt cắt).</summary>
        public bool IsPlan => !string.Equals(Kind, MoldingKinds.Section, StringComparison.Ordinal) && !IsRun;

        /// <summary>Chỉ nhiều điểm trên mặt cắt.</summary>
        public bool IsRun => string.Equals(Kind, MoldingKinds.Run, StringComparison.Ordinal);

        public bool InRoom => !string.IsNullOrEmpty(RoomId);

        public static CeilingMolding Create(MoldingProfile profile, string kind, string? place = null)
        {
            if (profile is null)
            {
                throw new ArgumentNullException(nameof(profile));
            }

            return new CeilingMolding
            {
                Id = Guid.NewGuid().ToString("N"),
                Kind = kind ?? MoldingKinds.Plan,
                Place = MoldingPlaces.Normalize(place),
                Profile = profile.Clone(),
                Width = profile.Width,
                Height = profile.Height,
                Elevation = MoldingPlaces.DefaultElevation(place),
                SupplierCode = profile.SupplierCode,
                UnitPrice = profile.UnitPrice,
            };
        }

        public CeilingMolding Clone()
        {
            var copy = (CeilingMolding)MemberwiseClone();
            copy.Profile = Profile.Clone();
            copy.Run = Run?.Clone();
            return copy;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        private void SetDefaults()
        {
            Id = string.Empty;
            Kind = MoldingKinds.Plan;
            Place = MoldingPlaces.Ceiling;
            Profile = new MoldingProfile();
            Elevation = MoldingRules.DefaultElevation;
            RoomId = string.Empty;
            RoomName = string.Empty;
            SupplierCode = string.Empty;
        }
    }

    public static class MoldingStorage
    {
        public const string DataType = "tpa.molding";

        public static readonly EnvelopeSerializer<CeilingMolding> Serializer = new EnvelopeSerializer<CeilingMolding>(DataType, 1);

        public static bool IsMolding(DataEnvelope? envelope) => envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    /// <summary>Biên dạng mẫu của tool (không xóa / đổi tên được — chỉ nhân bản ra mẫu của người dùng).</summary>
    public static class MoldingProfiles
    {
        public static IReadOnlyList<MoldingProfile> BuiltIn { get; } = new[]
        {
            Make("CT1", "Cổ điển", "PU", Join(new[] { (0.0, 0.0), (60, 0), (60, 6), (54, 6), (54, 12) }, Arc(12, 12, 42, 42, 0, Math.PI / 2, 32).Skip(1),
                new[] { (12.0, 74.0), (6, 74), (6, 80), (0, 80) })),
            Make("CT2", "Bậc", "Thạch cao", new[] { (0.0, 0.0), (40, 0), (40, 10), (30, 10), (30, 25), (18, 25), (18, 45), (8, 45), (8, 60), (0, 60) }),
            Make("CT3", "Ogee", "PU", Join(new[] { (0.0, 0.0), (80, 0), (80, 8), (72, 8) }, Bezier((72, 8), (72, 55), (14, 40), (14, 84), 32).Skip(1),
                new[] { (14.0, 92.0), (6, 92), (6, 100), (0, 100) })),
            Make("CT4", "Vát", "Thạch cao", new[] { (0.0, 0.0), (50, 0), (50, 6), (6, 50), (0, 50) }),
        };

        /// <summary>Mã của mẫu tool (chỉ trần CT1… HOẶC len L1… — mã mẫu tool giữ riêng ở cả hai thư viện: không ghi / xóa / đổi tên).</summary>
        public static bool IsBuiltIn(string? code) =>
            BuiltIn.Concat(SkirtingProfiles.BuiltIn).Any(p => string.Equals(p.Code, code, StringComparison.OrdinalIgnoreCase));

        private static MoldingProfile Make(string code, string name, string material, IEnumerable<(double X, double Y)> points) => new MoldingProfile
        {
            Code = code,
            Name = name,
            Material = material,
            Points = points.Select(p => new MoldingPoint(Math.Round(p.X, 2), Math.Round(p.Y, 2))).ToList(),
        };

        private static IEnumerable<(double, double)> Join(params IEnumerable<(double, double)>[] parts) => parts.SelectMany(p => p);

        private static IEnumerable<(double, double)> Arc(double cx, double cy, double rx, double ry, double a0, double a1, int n)
        {
            for (int i = 0; i <= n; i++)
            {
                double a = a0 + ((a1 - a0) * i / n);
                yield return (cx + (rx * Math.Cos(a)), cy + (ry * Math.Sin(a)));
            }
        }

        private static IEnumerable<(double, double)> Bezier((double X, double Y) p0, (double X, double Y) p1, (double X, double Y) p2, (double X, double Y) p3, int n)
        {
            for (int i = 0; i <= n; i++)
            {
                double t = (double)i / n, u = 1 - t;
                double a = u * u * u, b = 3 * u * u * t, c = 3 * u * t * t, d = t * t * t;
                yield return ((a * p0.X) + (b * p1.X) + (c * p2.X) + (d * p3.X), (a * p0.Y) + (b * p1.Y) + (c * p2.Y) + (d * p3.Y));
            }
        }
    }

    /// <summary>
    /// Mặt hai đầu chỉ hở trên mặt bằng nghiêng bao nhiêu so với mặt cắt ngang: đi từ mép chỉ vào tường một đoạn thì đầu chỉ dài thêm bấy nhiêu lần đoạn đó. 0 = cắt vuông, 1 = vát 45°,
    /// số khác = người dùng cắt chéo.
    /// </summary>
    public readonly struct MoldingEndCut
    {
        public const double Square = 0;

        public const double Miter = 1;

        public MoldingEndCut(double start, double end)
        {
            Start = start;
            End = end;
        }

        /// <summary>Ở điểm đầu của mép.</summary>
        public double Start { get; }

        /// <summary>Ở điểm cuối của mép.</summary>
        public double End { get; }

        /// <summary>Cả hai đầu vuông, hoặc cả hai đầu vát 45°.</summary>
        public static implicit operator MoldingEndCut(bool square) => square ? new MoldingEndCut(Square, Square) : new MoldingEndCut(Miter, Miter);
    }

    /// <summary>Một nét tool vẽ theo chỉ trần trên mặt bằng.</summary>
    public sealed class MoldingLine
    {
        public MoldingLine(IReadOnlyList<Vector2> points, bool closed, bool rib, string role = "")
        {
            Points = points;
            Closed = closed;
            Rib = rib;
            Role = role ?? string.Empty;
        }

        public IReadOnlyList<Vector2> Points { get; }

        public bool Closed { get; }

        /// <summary>Gân trong (nét mảnh); false = đầu chỉ / nét vát góc.</summary>
        public bool Rib { get; }

        /// <summary>Vai của nét (<see cref="MoldingRoles"/>): cùng một vai thì dù chỉ dài ra, đổi cỡ vẫn là nét đó.</summary>
        public string Role { get; }
    }

    /// <summary>Luật hình học chỉ trần (Core, có test): gân mặt bằng, đầu vát, biên dạng mặt cắt, chuẩn hóa biên dạng lấy từ bản vẽ, cỡ giữ tỷ lệ, cos.</summary>
    public static class MoldingRules
    {
        public const double MinSize = 5;
        public const double MaxSize = 2000;
        public const double DefaultElevation = 2700;

        /// <summary>Hai gân gần hơn chừng này (mm) coi là một.</summary>
        private const double RibMerge = 0.5;

        /// <summary>Độ võng dây cung khi chia cung đọc từ bản vẽ (mm) — đủ mịn để dời mép / gân giữ đúng đường tròn và nhận lại cung khi ghi (<see cref="Smooth"/>).</summary>
        public const double DenseSagitta = 0.02;

        /// <summary>Sai số nhận lại cung khi ghi polyline / tìm góc thật (mm).</summary>
        public const double ArcTolerance = 0.08;

        /// <summary>Hai đoạn lệch hướng quá chừng này (sin góc) tại một đỉnh = góc THẬT (có nét vát góc).</summary>
        private const double CornerSine = 0.02;

        /// <summary>
        /// Đỉnh polyline có bulge (cung) → dãy điểm dày (dây cung võng ≤ <see cref="DenseSagitta"/>): đường cong của tường / biên dạng đi qua dời mép, gân vẫn là đường tròn đồng tâm.
        /// Kín: không lặp đỉnh đầu ở cuối.
        /// </summary>
        public static List<Vector2> Dense(IReadOnlyList<BulgePoint> points, bool closed)
        {
            var result = new List<Vector2>();
            if (points is null || points.Count == 0)
            {
                return result;
            }

            int n = points.Count;
            int count = closed ? n : n - 1;
            for (int i = 0; i < count; i++)
            {
                BulgePoint a = points[i], b = points[(i + 1) % n];
                List<Vector2> piece = ArcFit.Densify(a.Point, b.Point, a.Bulge, DenseSagitta);
                result.AddRange(piece.Take(piece.Count - 1));
            }

            if (!closed)
            {
                result.Add(points[n - 1].Point);
            }

            return result;
        }

        /// <summary>Dãy điểm dày → đỉnh polyline có cung (nhận lại cung thật — mép / gân / biên dạng vẽ bằng cung mịn, không gãy dây cung).</summary>
        public static List<BulgePoint> Smooth(IReadOnlyList<Vector2> points, bool closed) => ArcFit.Compress(points ?? Array.Empty<Vector2>(), closed, ArcTolerance);

        /// <summary>Đỉnh đúng như tool ghi lên polyline: <see cref="Smooth"/>; nét quá ngắn để nhận lại cung → giữ nguyên dãy điểm.</summary>
        public static List<BulgePoint> Drawn(IReadOnlyList<Vector2> points, bool closed)
        {
            List<BulgePoint> smooth = Smooth(points, closed);
            return smooth.Count >= 2 ? smooth : points.Select(p => new BulgePoint(p, 0)).ToList();
        }

        /// <summary>
        /// Góc THẬT của đường (cờ theo chỉ số điểm): đỉnh còn lại sau khi nhận lại cung mà hai bên lệch hướng tiếp tuyến. Điểm nằm giữa một cung (dây cung) không phải góc → không vẽ
        /// nét vát góc / nét bán kính ở đó. Đường hở: hai đầu không tính.
        /// </summary>
        public static bool[] Corners(IReadOnlyList<Vector2> path, bool closed)
        {
            int n = path?.Count ?? 0;
            var flags = new bool[n];
            if (n < 3)
            {
                return flags;
            }

            List<BulgePoint> fit = Smooth(path!, closed);
            int m = fit.Count;
            var index = new int[m];
            int j = 0;
            for (int k = 0; k < m; k++)
            {
                while (j < n && !path![j].IsEqualTo(fit[k].Point, 1e-7))
                {
                    j++;
                }

                index[k] = j < n ? j : -1;
            }

            for (int k = 0; k < m; k++)
            {
                if (index[k] < 0 || (!closed && (k == 0 || k == m - 1)))
                {
                    continue;
                }

                BulgePoint prev = fit[(k - 1 + m) % m], cur = fit[k], next = fit[(k + 1) % m];
                Vector2 into = ArcFit.EndTangent(prev.Point, cur.Point, prev.Bulge);
                Vector2 outOf = -ArcFit.EndTangent(next.Point, cur.Point, -cur.Bulge);
                if (Math.Abs(into.Cross(outOf)) >= CornerSine || into.Dot(outOf) <= 0)
                {
                    flags[index[k]] = true;
                }
            }

            return flags;
        }

        /// <summary>Biên dạng co giãn theo cỡ đang dùng.</summary>
        public static List<Vector2> Scaled(MoldingProfile profile, double width, double height)
        {
            double pw = profile.Width, ph = profile.Height;
            double sx = pw > 0 ? width / pw : 1, sy = ph > 0 ? height / ph : 1;
            return profile.Points.Select(p => new Vector2(p.X * sx, p.Y * sy)).ToList();
        }

        public static List<Vector2> Scaled(CeilingMolding molding) => Scaled(molding.Profile, molding.Width, molding.Height);

        /// <summary>Cỡ mới khi đổi một ô (cao hoặc rộng; ô kia null): khóa tỷ lệ → ô kia theo tỷ lệ hiện tại. Kẹp [<see cref="MinSize"/>, <see cref="MaxSize"/>].</summary>
        public static (double Width, double Height) Resize(double width, double height, double? newWidth, double? newHeight, bool lockRatio)
        {
            double ratio = width > 0 ? height / width : 1;
            double w = width, h = height;
            if (newWidth is double nw && nw > 0)
            {
                w = Clamp(nw);
                if (lockRatio)
                {
                    h = Clamp(w * ratio);
                }
            }

            if (newHeight is double nh && nh > 0)
            {
                h = Clamp(nh);
                if (lockRatio)
                {
                    w = Clamp(ratio > 0 ? h / ratio : h);
                }
            }

            return (w, h);
        }

        private static double Clamp(double v) => Math.Round(Math.Max(MinSize, Math.Min(MaxSize, v)), 1);

        /// <summary>
        /// Gân trên mặt bằng = khoảng cách từ tường của mỗi BẬC ĐỨNG của biên dạng (cạnh song song mặt tường), không kể mặt tường (x = 0); luôn có mép <paramref name="width"/>.
        /// Chỉ viền → chỉ mép. Xếp tăng dần.
        /// </summary>
        public static List<double> Ribs(IReadOnlyList<Vector2> scaled, double width, bool outlineOnly)
        {
            var result = new List<double> { width };
            if (!outlineOnly && scaled != null)
            {
                double tol = Math.Max(1e-6, width * 1e-3);
                for (int i = 0; i < scaled.Count; i++)
                {
                    Vector2 a = scaled[i], b = scaled[(i + 1) % scaled.Count];
                    if (Math.Abs(a.X - b.X) <= tol && Math.Abs(a.Y - b.Y) > tol && a.X > RibMerge && a.X < width - RibMerge)
                    {
                        result.Add(a.X);
                    }
                }
            }

            result.Sort();
            var merged = new List<double>();
            foreach (double x in result)
            {
                if (merged.Count == 0 || x - merged[merged.Count - 1] > RibMerge)
                {
                    merged.Add(x);
                }
                else if (Math.Abs(x - width) < 1e-9)
                {
                    merged[merged.Count - 1] = width;
                }
            }

            return merged;
        }

        /// <summary>
        /// Mép chỉ (polyline mang dữ liệu) từ đường mặt tường người dùng bấm: dời ra phía phòng một đoạn <paramref name="width"/>; đường hở + đầu vát → mỗi đầu lùi
        /// <paramref name="width"/> (đầu vát 45° về phía tường), đầu cắt chéo lùi theo độ nghiêng (<see cref="MoldingEndCut"/>). <paramref name="wallLeft"/> = tường ở bên TRÁI chiều đường.
        /// </summary>
        public static List<Vector2> EdgeFromWall(IReadOnlyList<Vector2> wallPath, bool closed, bool wallLeft, double width, MoldingEndCut ends)
        {
            List<Vector2> path = Polyline2.RemoveDuplicates(wallPath, closed);
            if (path.Count < 2)
            {
                return path;
            }

            List<Vector2> edge = Polyline2.Offset(path, closed, wallLeft ? -width : width, MaxMiter(width));
            return closed ? edge : Trim(edge, width * ends.Start, width * ends.End);
        }

        /// <summary>Đường mặt tường suy ngược từ mép chỉ (ngược <see cref="EdgeFromWall"/>) — để đổi rộng / lật / đổi đầu chỉ mà giữ chỗ tường.</summary>
        public static List<Vector2> WallPath(IReadOnlyList<Vector2> edge, bool closed, bool wallLeft, double width, MoldingEndCut ends)
        {
            List<Vector2> path = Polyline2.RemoveDuplicates(edge ?? Array.Empty<Vector2>(), closed);
            if (path.Count < 2)
            {
                return path;
            }

            List<Vector2> wall = Polyline2.Offset(path, closed, wallLeft ? width : -width, MaxMiter(width));
            return closed ? wall : Trim(wall, -width * ends.Start, -width * ends.End);
        }

        /// <summary>
        /// Nét tool vẽ theo mép chỉ <paramref name="edge"/> trên mặt bằng: mỗi gân (trừ mép) = mép dời về phía tường; đường hở có hai nét đầu chỉ (vát 45° / vuông) tới mặt tường;
        /// góc gãy có nét vát góc tới mặt tường. <paramref name="back"/> = vẽ cả nét lưng chỉ ở mặt tường (x = 0) — chỉ tự do vẽ ở chỗ trống vẫn kín hình (người dùng 21/12:
        /// "thiếu nét"); hình triển khai đã có nét tường thì không vẽ (không nét trùng — AGENTS mục 30).
        /// </summary>
        public static List<MoldingLine> PlanLines(IReadOnlyList<Vector2> edge, bool closed, bool wallLeft, double width, IReadOnlyList<double> ribs, MoldingEndCut ends, bool back = false)
        {
            var result = new List<MoldingLine>();
            List<Vector2> path = Polyline2.RemoveDuplicates(edge ?? Array.Empty<Vector2>(), closed);
            if (path.Count < 2 || width <= 0)
            {
                return result;
            }

            double sign = wallLeft ? 1 : -1;
            double miter = MaxMiter(width);
            int order = -1;
            foreach (double x in ribs ?? Array.Empty<double>())
            {
                order++;
                double d = width - x;
                if (d <= RibMerge || x <= RibMerge)
                {
                    continue;
                }

                List<Vector2> rib = Polyline2.Offset(path, closed, sign * d, miter);
                if (!closed)
                {
                    rib = Trim(rib, -d * ends.Start, -d * ends.End);
                }

                result.Add(new MoldingLine(rib, closed, true, MoldingRoles.Rib(order)));
            }

            List<Vector2> wall = Polyline2.Offset(path, closed, sign * width, miter);
            if (!closed)
            {
                wall = Trim(wall, -width * ends.Start, -width * ends.End);
                result.Add(new MoldingLine(new[] { path[0], wall[0] }, false, false, MoldingRoles.Start));
                result.Add(new MoldingLine(new[] { path[path.Count - 1], wall[wall.Count - 1] }, false, false, MoldingRoles.End));
            }

            if (back)
            {
                result.Add(new MoldingLine(wall, closed, false, MoldingRoles.Back));
            }

            bool[] corners = Corners(path, closed); // điểm giữa cung (dây cung) không phải góc — không có nét bán kính
            int corner = 0;
            for (int i = 0; i < path.Count; i++)
            {
                if (!corners[i])
                {
                    continue;
                }

                result.Add(new MoldingLine(new[] { path[i], wall[i] }, false, false, MoldingRoles.Corner(corner++)));
            }

            return result;
        }

        /// <summary>Biên dạng mặt cắt (toạ độ bản vẽ, mặt cắt đứng thẳng): góc trần (sàn) – tường tại <paramref name="corner"/>, chỉ chạy sang phải (lật = sang trái), đi theo <paramref name="away"/> (−1 xuống — chỉ trần, +1 lên — len).</summary>
        public static List<Vector2> SectionOutline(IReadOnlyList<Vector2> scaled, Vector2 corner, bool flip, int away = -1) =>
            scaled.Select(p => new Vector2(corner.X + (flip ? -p.X : p.X), corner.Y + ((away > 0 ? 1 : -1) * p.Y))).ToList();

        /// <summary>
        /// Hệ toạ độ của biên dạng mặt cắt ĐANG có trên bản vẽ (người dùng có thể đã dời / xoay / soi gương / SCALE): từ 3 đỉnh (đầu, thứ hai, cuối) của <paramref name="world"/> ứng với
        /// <paramref name="local"/> → gốc + ma trận 2×2 (cột = ảnh của trục x, trục y cục bộ). null = suy biến / số đỉnh không khớp.
        /// </summary>
        public static (Vector2 Origin, Vector2 AxisX, Vector2 AxisY)? SectionFrame(IReadOnlyList<Vector2> world, IReadOnlyList<Vector2> local)
        {
            if (world is null || local is null || world.Count != local.Count || world.Count < 3)
            {
                return null;
            }

            int last = world.Count - 1;
            Vector2 l1 = local[1] - local[0], l2 = local[last] - local[0];
            Vector2 w1 = world[1] - world[0], w2 = world[last] - world[0];
            double det = l1.Cross(l2);
            if (Math.Abs(det) < 1e-9)
            {
                return null;
            }

            // A · [l1 l2] = [w1 w2]  →  A = [w1 w2] · inv([l1 l2])
            double i11 = l2.Y / det, i12 = -l2.X / det, i21 = -l1.Y / det, i22 = l1.X / det;
            var axisX = new Vector2((w1.X * i11) + (w2.X * i21), (w1.Y * i11) + (w2.Y * i21));
            var axisY = new Vector2((w1.X * i12) + (w2.X * i22), (w1.Y * i12) + (w2.Y * i22));
            if (axisX.Length < 1e-9 || axisY.Length < 1e-9)
            {
                return null;
            }

            Vector2 origin = world[0] - ((axisX * local[0].X) + (axisY * local[0].Y));
            return (origin, axisX, axisY);
        }

        /// <summary>Đặt biên dạng theo hệ toạ độ (trục đã chuẩn hóa độ dài — cỡ lấy từ <paramref name="scaled"/>).</summary>
        public static List<Vector2> Place(IReadOnlyList<Vector2> scaled, Vector2 origin, Vector2 axisX, Vector2 axisY)
        {
            Vector2 ex = axisX.Normalized(), ey = axisY.Normalized();
            return scaled.Select(p => origin + (ex * p.X) + (ey * p.Y)).ToList();
        }

        /// <summary>
        /// Biên dạng từ polyline kín người dùng vẽ trên mặt cắt + điểm góc trần – tường <paramref name="corner"/>: phía tường / phía trần suy từ vị trí phần đặc so với góc (mặt cắt đứng
        /// thẳng); dời về góc khung bao (0, 0), đỉnh đầu = đỉnh gần góc nhất, đi dọc trần trước. null = không đủ hình (dưới 3 đỉnh / cỡ &lt; <see cref="MinSize"/>).
        /// </summary>
        public static List<Vector2>? Normalize(IReadOnlyList<Vector2> outline, Vector2 corner)
        {
            List<Vector2> pts = Polyline2.RemoveDuplicates(outline ?? Array.Empty<Vector2>(), true);
            if (pts.Count < 3)
            {
                return null;
            }

            Vector2 c = Polyline2.Centroid(pts);
            double sx = c.X >= corner.X ? 1 : -1;
            double sy = c.Y <= corner.Y ? 1 : -1;
            List<Vector2> local = pts.Select(p => new Vector2((p.X - corner.X) * sx, (corner.Y - p.Y) * sy)).ToList();
            double minX = local.Min(p => p.X), minY = local.Min(p => p.Y);
            local = local.Select(p => new Vector2(Math.Round(p.X - minX, 2), Math.Round(p.Y - minY, 2))).ToList();
            if (local.Max(p => p.X) < MinSize || local.Max(p => p.Y) < MinSize)
            {
                return null;
            }

            int start = 0;
            for (int i = 1; i < local.Count; i++)
            {
                if (local[i].Length < local[start].Length - 1e-9)
                {
                    start = i;
                }
            }

            int n = local.Count;
            Vector2 next = local[(start + 1) % n], prev = local[(start - 1 + n) % n];
            bool forward = next.Y < prev.Y - 1e-9 || (Math.Abs(next.Y - prev.Y) <= 1e-9 && next.X >= prev.X);
            var result = new List<Vector2>(n);
            for (int k = 0; k < n; k++)
            {
                result.Add(local[forward ? (start + k) % n : (start - k + n) % n]);
            }

            return result;
        }

        /// <summary>Cos theo kiểu "+2.700" (mét, 3 số lẻ).</summary>
        public static string ElevationText(double mm)
        {
            double m = Math.Round(mm) / 1000.0;
            if (Math.Abs(m) < 0.0005)
            {
                return "±0.000";
            }

            return (m > 0 ? "+" : "-") + Math.Abs(m).ToString("0.000", CultureInfo.InvariantCulture);
        }

        /// <summary>Đọc ô Cos: "+2.700" / "2.7" (có dấu chấm / phẩy và nhỏ hơn 100 → mét), "2700" → mm. null = không đọc được.</summary>
        public static double? ParseElevation(string? text)
        {
            string t = (text ?? string.Empty).Trim().Replace("±", string.Empty).Replace(" ", string.Empty);
            if (t.Length == 0)
            {
                return null;
            }

            bool hasDecimal = t.IndexOf('.') >= 0 || t.IndexOf(',') >= 0;
            if (!double.TryParse(t.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value) || double.IsNaN(value) || double.IsInfinity(value))
            {
                return null;
            }

            return hasDecimal && Math.Abs(value) < 100 ? Math.Round(value * 1000, 1) : value;
        }

        /// <summary>Cos trần của phòng (sàn hoàn thiện + cao thông thủy) — điểm trong vùng giật cấp thì cộng phần nâng.</summary>
        public static double RoomCeilingElevation(Room room, Vector2? point = null)
        {
            if (room is null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            double elevation = room.LevelElevation + room.FloorOffset + room.CeilingHeight;
            if (point is Vector2 p && room.CeilingZones != null)
            {
                foreach (Project.CeilingZone zone in room.CeilingZones)
                {
                    IReadOnlyList<Vector2> pts = zone.Points;
                    if (pts.Count >= 3 && PolygonClip.Contains(pts, p))
                    {
                        elevation += zone.Raise;
                        break;
                    }
                }
            }

            return elevation;
        }

        /// <summary>Độ lệch tối đa (mm) giữa cos đo trên mặt cắt và một cao trần của phòng để coi là đúng cao trần đó.</summary>
        public const double CeilingSnap = 50;

        /// <summary>
        /// ⌖ Nét trần bấm trên MẶT CẮT (CT, người dùng 21/12): cos đo được từ nét trần (<paramref name="measured"/>) → cao trần gần nhất của phòng (trần chính hoặc vùng giật cấp)
        /// trong <see cref="CeilingSnap"/>; không gần cao nào → giữ số đo (làm tròn 1 mm).
        /// </summary>
        public static double SnapCeilingElevation(Room room, double measured)
        {
            if (room is null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            double baseline = RoomCeilingElevation(room);
            var candidates = new List<double> { baseline };
            if (room.CeilingZones != null)
            {
                candidates.AddRange(room.CeilingZones.Where(z => z.Points.Count >= 3).Select(z => baseline + z.Raise));
            }

            double best = candidates.OrderBy(c => Math.Abs(c - measured)).First();
            return Math.Abs(best - measured) <= CeilingSnap ? best : Math.Round(measured);
        }

        /// <summary>Chiều dài chỉ (mm) theo mép chỉ — cho thống kê sau này.</summary>
        public static double Length(IReadOnlyList<Vector2> edge, bool closed) => edge is null || edge.Count < 2 ? 0 : Polyline2.Length(edge, closed);

        private static double MaxMiter(double width) => Math.Max(width, 1) * 20;

        /// <summary>Cắt bớt (dương) / kéo dài (âm) hai đầu đường hở dọc đoạn đầu / cuối.</summary>
        private static List<Vector2> Trim(List<Vector2> path, double atStart, double atEnd)
        {
            var result = new List<Vector2>(path);
            int n = result.Count;
            if (n < 2)
            {
                return result;
            }

            Vector2 d0 = (result[1] - result[0]).Normalized();
            Vector2 d1 = (result[n - 1] - result[n - 2]).Normalized();
            double first = result[0].DistanceTo(result[1]), lastLen = result[n - 1].DistanceTo(result[n - 2]);
            if (atStart < first - Tolerance.Length || atStart < 0)
            {
                result[0] = result[0] + (d0 * atStart);
            }

            if (atEnd < lastLen - Tolerance.Length || atEnd < 0)
            {
                result[n - 1] = result[n - 1] - (d1 * atEnd);
            }

            return result;
        }
    }

    /// <summary>Thư viện chỉ trần = mẫu tool + mẫu của người dùng (mỗi mẫu một file JSON trong <c>TP Arch\Thư viện\Chỉ trần</c>).</summary>
    public static class MoldingLibraryRules
    {
        /// <summary>Khóa bộ "Mẫu tool" (chỉ xem — nhân bản ra "Của tôi" để sửa).</summary>
        public const string ToolSet = "#tool";

        /// <summary>Lọc "tất cả bộ".</summary>
        public const string AllSets = "*";

        /// <summary>Chip vật liệu trên thư viện (bật nhiều chip = hiện mẫu thuộc MỘT trong các vật liệu đã bật).</summary>
        public static IReadOnlyList<string> MaterialChips { get; } = new[] { "PU", "Thạch cao", "Gỗ" };

        /// <summary>Tên bộ hiện cho người dùng.</summary>
        public static string SetLabel(string? set) =>
            string.Equals(set, ToolSet, StringComparison.Ordinal) ? "Mẫu tool" : string.IsNullOrEmpty(set) ? "Của tôi" : set!;

        /// <summary>
        /// Mẫu hiện trong lưới thư viện: theo bộ (<see cref="AllSets"/> = mọi bộ), chữ tìm (mã / tên / vật liệu / mã NCC, không phân biệt hoa thường, dấu), chỉ hay dùng
        /// (<paramref name="favoritesOnly"/>), vật liệu (rỗng = mọi vật liệu).
        /// </summary>
        public static List<MoldingProfile> Filter(IEnumerable<MoldingProfile>? all, string? set, string? query, bool favoritesOnly, IEnumerable<string>? favorites,
            IEnumerable<string>? materials)
        {
            var favs = new HashSet<string>(favorites ?? Enumerable.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            List<string> mats = (materials ?? Enumerable.Empty<string>()).Select(Fold).Where(m => m.Length > 0).ToList();
            string q = Fold(query);
            var result = new List<MoldingProfile>();
            foreach (MoldingProfile p in all ?? Enumerable.Empty<MoldingProfile>())
            {
                if (set != null && set != AllSets && !string.Equals(p.Set, set, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (favoritesOnly && !favs.Contains(p.Code))
                {
                    continue;
                }

                string material = Fold(p.Material);
                if (mats.Count > 0 && !mats.Any(m => material.Contains(m)))
                {
                    continue;
                }

                if (q.Length > 0 && !(Fold(p.Code).Contains(q) || Fold(p.Name).Contains(q) || material.Contains(q) || Fold(p.SupplierCode).Contains(q)))
                {
                    continue;
                }

                result.Add(p);
            }

            return result;
        }

        /// <summary>Bật / tắt ★ hay dùng của một mã (danh sách mã nhớ trên máy).</summary>
        public static List<string> ToggleFavorite(IEnumerable<string>? favorites, string code)
        {
            var list = (favorites ?? Enumerable.Empty<string>()).Where(c => !string.IsNullOrWhiteSpace(c)).ToList();
            int index = list.FindIndex(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                list.RemoveAt(index);
            }
            else if (!string.IsNullOrWhiteSpace(code))
            {
                list.Add(code);
            }

            return list;
        }

        /// <summary>Chữ thường, bỏ dấu tiếng Việt (đ → d) — tìm "thach cao" ra "Thạch cao".</summary>
        public static string Fold(string? text)
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                return string.Empty;
            }

            var sb = new System.Text.StringBuilder();
            foreach (char c in text!.Trim().ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                {
                    sb.Append(c == 'đ' ? 'd' : c);
                }
            }

            return sb.ToString().Normalize(System.Text.NormalizationForm.FormC);
        }

        /// <summary>Mẫu tool trước (CT1… / L1… theo <paramref name="place"/>), rồi mẫu của người dùng theo mã; mã người dùng trùng mẫu tool → bỏ.</summary>
        public static List<MoldingProfile> Merge(IEnumerable<MoldingProfile>? user, string? place = null)
        {
            var result = MoldingPlaces.BuiltIn(place).Select(p =>
            {
                MoldingProfile copy = p.Clone();
                copy.Set = ToolSet;
                return copy;
            }).ToList();
            foreach (MoldingProfile p in (user ?? Enumerable.Empty<MoldingProfile>()).OrderBy(p => CodeNumber(p.Code)).ThenBy(p => p.Code, StringComparer.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(p.Code) && p.Points.Count >= 3 && result.All(r => !string.Equals(r.Code, p.Code, StringComparison.OrdinalIgnoreCase)))
                {
                    result.Add(p);
                }
            }

            return result;
        }

        /// <summary>Mã mới chưa dùng: CT (len: L) + (số lớn nhất + 1).</summary>
        public static string NextCode(IEnumerable<string>? codes, string? place = null)
        {
            int max = 0;
            foreach (string code in codes ?? Enumerable.Empty<string>())
            {
                max = Math.Max(max, CodeNumber(code));
            }

            return MoldingPlaces.CodePrefix(place) + (max + 1).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Hàng ô trên mini panel: mẫu dùng gần nhất trước (tối đa <paramref name="count"/>), đủ chỗ thì thêm theo thứ tự thư viện.</summary>
        public static List<MoldingProfile> Recent(IReadOnlyList<MoldingProfile> all, IEnumerable<string>? recentCodes, int count) =>
            TPArch.Core.Settings.RecentList.Pick(all, recentCodes, p => p.Code, count);

        /// <summary>Đưa mã lên đầu danh sách dùng gần nhất (tối đa 12).</summary>
        public static List<string> Touch(IEnumerable<string>? recentCodes, string code) => TPArch.Core.Settings.RecentList.Touch(recentCodes, code, 12);

        /// <summary>Lật biên dạng qua đường chéo góc (đổi cao ↔ rộng: chỉ tì tường thành tì trần).</summary>
        public static MoldingProfile Transpose(MoldingProfile profile)
        {
            MoldingProfile copy = profile.Clone();
            copy.Points = Enumerable.Reverse(profile.Points).Select(p => new MoldingPoint(p.Y, p.X)).ToList();
            if (copy.Points.Count > 0)
            {
                // Giữ đỉnh đầu ở góc: đảo chiều đi làm (0, 0) thành đỉnh cuối → xoay về đầu.
                int start = copy.Points.FindIndex(p => Math.Abs(p.X) < 1e-9 && Math.Abs(p.Y) < 1e-9);
                if (start > 0)
                {
                    copy.Points = copy.Points.Skip(start).Concat(copy.Points.Take(start)).ToList();
                }
            }

            return copy;
        }

        private static int CodeNumber(string? code)
        {
            string digits = new string((code ?? string.Empty).SkipWhile(c => !char.IsDigit(c)).TakeWhile(char.IsDigit).ToArray());
            return int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) ? n : 0;
        }
    }
}
