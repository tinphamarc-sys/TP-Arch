using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Persistence;

namespace TPArch.Core.Walls
{
    /// <summary>Một đỉnh của hình hốc vẽ tự do (toạ độ cục bộ của hốc: X dọc miệng hốc từ mép đầu, Y sâu vào tường).</summary>
    [DataContract]
    public sealed class NichePoint
    {
        public NichePoint()
        {
        }

        public NichePoint(double x, double y)
        {
            X = x;
            Y = y;
        }

        [DataMember(Name = "x", Order = 1)]
        public double X { get; set; }

        [DataMember(Name = "y", Order = 2)]
        public double Y { get; set; }
    }

    /// <summary>
    /// HỐC TƯỜNG (spec <c>docs/specs/walls/niche.md</c>, người dùng chốt 18/12): chỗ lõm vào MỘT mặt tường, có bậu / đỉnh, lanh tô trên. Trên bản vẽ là MỘT polyline kín nét thấy
    /// THƯỜNG (người dùng 18/12 lượt 6: "hốc tường tool vẽ ra là nét polyline thường, không phải là block" — ADR-0032) mang dữ liệu này (<see cref="NicheStorage"/>); hình hốc = chính
    /// polyline (đỉnh đầu → đỉnh cuối = hai mép miệng hốc, cạnh khép = miệng — <see cref="NicheRules.FromOutline"/>): dời / kéo grip tự do (AGENTS mục 29). Toạ độ cục bộ: X dọc miệng hốc
    /// (0 → <see cref="Width"/>), Y sâu vào tường (0 = mặt tường).
    /// </summary>
    [DataContract]
    public sealed class WallNiche
    {
        public WallNiche()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Mã hốc (H1…), rỗng = chưa đặt.</summary>
        [DataMember(Name = "name", Order = 2)]
        public string Name { get; set; } = null!;

        /// <summary>Rộng miệng hốc (mm).</summary>
        [DataMember(Name = "width", Order = 3)]
        public double Width { get; set; }

        /// <summary>Sâu từ mặt tường (mm); ≥ bề dày tường = hốc xuyên (câu 3).</summary>
        [DataMember(Name = "depth", Order = 4)]
        public double Depth { get; set; }

        /// <summary>Bậu: đáy hốc so với chân tường (mm).</summary>
        [DataMember(Name = "sill", Order = 5)]
        public double Sill { get; set; }

        /// <summary>Cao lòng hốc (mm). Đỉnh hốc = <see cref="Sill"/> + <see cref="Height"/>.</summary>
        [DataMember(Name = "height", Order = 6)]
        public double Height { get; set; }

        /// <summary>Lanh tô trên đỉnh hốc (câu 4: mặc định có).</summary>
        [DataMember(Name = "lintelTop", Order = 7)]
        public bool LintelTop { get; set; }

        /// <summary>Đà dưới bậu (câu 4: mặc định không).</summary>
        [DataMember(Name = "lintelBottom", Order = 8)]
        public bool LintelBottom { get; set; }

        /// <summary>Bề dày tường đo lúc đặt (mm, 0 = chưa biết) — hốc xuyên khoét cả nét tường mặt kia.</summary>
        [DataMember(Name = "thickness", Order = 9, EmitDefaultValue = false)]
        public double Thickness { get; set; }

        /// <summary>Hình hốc vẽ tự do (phím N Từ nét): đỉnh từ (0, 0) tới (<see cref="Width"/>, 0) đi vào trong tường; null = hốc chữ nhật.</summary>
        [DataMember(Name = "shape", Order = 10, EmitDefaultValue = false)]
        public List<NichePoint>? Shape { get; set; }

        /// <summary>
        /// Cách tool khoét tường lần ghi gần nhất (<see cref="NicheHosts"/>): tường TP-Arch tự khoét / cắt nét CAD / vùng che (nét trong xref, block) / tự do. Sửa / dời hốc → tool trả lại
        /// đúng chỗ cũ theo cách này rồi khoét chỗ mới.
        /// </summary>
        [DataMember(Name = "host", Order = 11, EmitDefaultValue = false)]
        public string? Host { get; set; }

        public double Top => Sill + Height;

        /// <summary>Hốc hình tự do (không phải chữ nhật): Rộng / Sâu chỉ để xem trên mini panel.</summary>
        public bool IsFree => Shape != null && Shape.Count >= 2;

        public WallNiche Clone() => JsonCodec.Deserialize<WallNiche>(JsonCodec.Serialize(this));

        public static WallNiche CreateNew() => new WallNiche { Id = Guid.NewGuid().ToString("D") };

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Name ??= string.Empty;
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Name = string.Empty;
            Width = NicheRules.DefaultWidth;
            Depth = NicheRules.DefaultDepth;
            Sill = NicheRules.DefaultSill;
            Height = NicheRules.DefaultHeight;
            LintelTop = true;
            LintelBottom = false;
            Thickness = 0;
            Shape = null;
            Host = null;
        }
    }

    /// <summary>
    /// Hốc gắn vào một tường (chỉ dùng lúc tính — vẽ vùng tường, triển khai phòng, mặt cắt; KHÔNG ghi vào dữ liệu tường trên bản vẽ: hốc là polyline riêng). Miệng hốc trên mặt
    /// <see cref="Side"/> từ station <see cref="From"/> tới <see cref="To"/> (dọc đường vẽ tường); hình cục bộ của <see cref="Niche"/> theo chiều From → To.
    /// </summary>
    [DataContract]
    public sealed class WallNicheHost
    {
        [DataMember(Name = "niche", Order = 1)]
        public WallNiche Niche { get; set; } = new WallNiche();

        [DataMember(Name = "from", Order = 2)]
        public double From { get; set; }

        [DataMember(Name = "to", Order = 3)]
        public double To { get; set; }

        /// <summary><see cref="OpeningSwing.Left"/> / <see cref="OpeningSwing.Right"/> — mặt trái / phải tường (theo chiều vẽ).</summary>
        [DataMember(Name = "side", Order = 4)]
        public string Side { get; set; } = OpeningSwing.Left;

        public bool Left => !string.Equals(Side, OpeningSwing.Right, StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// &gt; 0: polyline hốc trên bản vẽ có miệng ở mặt LÕI (vẽ trước 19/12) — hình trong <see cref="Niche"/> đã dời ra mặt hoàn thiện chừng này mm; bộ vẽ tường ghi lại polyline cho
        /// khớp (<see cref="NicheRules.ShiftMouth"/>). Chỉ trong bộ nhớ (không ghi JSON).
        /// </summary>
        public double Realign { get; set; }

        /// <summary>Khi <see cref="Realign"/> &gt; 0: hốc đặt lại theo khung của polyline (miệng trên mặt hoàn thiện, cùng handle) — bộ vẽ tường ghi polyline theo đây.</summary>
        public PlacedNiche? Realigned { get; set; }
    }

    /// <summary>Cách tool khoét tường cho một hốc (<see cref="WallNiche.Host"/>).</summary>
    public static class NicheHosts
    {
        /// <summary>Tường TP-Arch: vùng tường tự khoét khi vẽ lại (không đụng nét nào khác).</summary>
        public const string Wall = "wall";

        /// <summary>Nét CAD / nền đối tác trong không gian vẽ: tool cắt nét mặt tường ở miệng hốc, thêm nét cắt quanh hốc, trim hatch tường (người dùng chọn 18/12).</summary>
        public const string Cad = "cad";

        /// <summary>Nét trong xref / block (không cắt được): vùng che (wipeout) vừa khít hốc.</summary>
        public const string Mask = "mask";

        /// <summary>Không bám tường nào.</summary>
        public const string None = "";

        public static string Of(string? host) => host == Wall || host == Cad || host == Mask ? host! : None;
    }

    public static class NicheStorage
    {
        public const string DataType = "tpa.niche";

        public static readonly EnvelopeSerializer<WallNiche> Serializer = new EnvelopeSerializer<WallNiche>(DataType, 1);

        public static bool IsNiche(DataEnvelope? envelope) => envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    /// <summary>Hốc đặt trên bản vẽ (toạ độ bản vẽ): miệng từ <see cref="Origin"/> theo <see cref="Dir"/>, vào tường về phía TRÁI của <see cref="Dir"/>.</summary>
    public sealed class PlacedNiche
    {
        public PlacedNiche(WallNiche niche, Geometry.Vector2 origin, Geometry.Vector2 dir, long handle = 0)
        {
            Niche = niche ?? throw new ArgumentNullException(nameof(niche));
            Origin = origin;
            Dir = dir.Normalized();
            Handle = handle;
        }

        public WallNiche Niche { get; }

        public Geometry.Vector2 Origin { get; }

        public Geometry.Vector2 Dir { get; }

        public long Handle { get; }

        public Geometry.Vector2 End => Origin + (Dir * Niche.Width);

        public Geometry.Vector2 Inward => Dir.PerpendicularLeft();

        /// <summary>Điểm cục bộ (dọc, sâu) → toạ độ bản vẽ.</summary>
        public Geometry.Vector2 ToWorld(Geometry.Vector2 local) => Origin + (Dir * local.X) + (Inward * local.Y);

        public List<Geometry.Vector2> ToWorld(IEnumerable<Geometry.Vector2> local) => local.Select(ToWorld).ToList();
    }
}
