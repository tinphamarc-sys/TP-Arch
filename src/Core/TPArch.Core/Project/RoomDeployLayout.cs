using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interior;
using TPArch.Core.Settings;
using TPArch.Core.Sheets;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Vai trò nét trên bản vẽ triển khai → layer + nét in (TK10, chuẩn đồ họa): cắt (đậm), bao, nhìn thấy, mảnh, khuất (nét đứt), nội thất, trục, viền.
    /// </summary>
    public enum DeployStroke
    {
        Cut,
        Visible,
        Thin,
        Hidden,
        Outline,
        Furniture,
        Axis,
        Frame,
    }

    /// <summary>Mã cấu kiện nguồn của một nét (TK6): loại (wall / opening / room / beam / column / slab / furniture) + Id dữ liệu BIM.</summary>
    public struct DeploySource
    {
        public DeploySource(string kind, string id)
        {
            Kind = kind ?? string.Empty;
            Id = id ?? string.Empty;
        }

        public string Kind { get; }

        public string Id { get; }

        public bool IsEmpty => string.IsNullOrEmpty(Id);

        public static readonly DeploySource None = new DeploySource(string.Empty, string.Empty);
    }

    public sealed class DeployLine
    {
        public DeployLine(Segment2 line, DeployStroke kind, bool previewOnly = false)
            : this(line, kind, DeploySource.None, previewOnly)
        {
        }

        public DeployLine(Segment2 line, DeployStroke kind, DeploySource source, bool previewOnly = false)
        {
            Line = line;
            Kind = kind;
            Source = source;
            PreviewOnly = previewOnly;
        }

        public Segment2 Line { get; }

        public DeployStroke Kind { get; }

        public DeploySource Source { get; }

        /// <summary>Chỉ vẽ ở ô xem trước.</summary>
        public bool PreviewOnly { get; }

        /// <summary>
        /// Nét đo được của mặt cắt phòng (B5, <see cref="SectionMeasures"/>): "&lt;đích&gt;@&lt;toạ độ lúc vẽ&gt;" — đọc ngược sửa tay (cao trần, lớp, ô cửa); rỗng = không.
        /// </summary>
        public string Measure { get; set; } = string.Empty;

        /// <summary>
        /// Vai trò layer riêng (<see cref="DeployLayers.Slab"/>, <see cref="DeployLayers.Beam"/>, <see cref="DeployLayers.Door"/>…) — nét lên đúng layer của bảng ⚙ Tiêu chuẩn
        /// (người dùng 24/11: "Layer chưa đúng theo thiết lập"); rỗng = theo <see cref="Kind"/>.
        /// </summary>
        public string Role { get; set; } = string.Empty;

        /// <summary>Vai trò dùng để chọn layer: <see cref="Role"/> hoặc tên <see cref="Kind"/>.</summary>
        public string LayerRole => Role.Length > 0 ? Role : Kind.ToString();

        /// <summary>Bản sao với đoạn khác (cắt theo viền) — giữ nguồn, nét đo, vai trò.</summary>
        public DeployLine With(Segment2 line) => new DeployLine(line, Kind, Source, PreviewOnly) { Measure = Measure, Role = Role };
    }

    /// <summary>Vùng hatch kín (một lớp cấu tạo / một vật liệu): vòng đầu là biên ngoài, các vòng sau là lỗ. Mẫu rỗng = chỉ viền (vật liệu chưa có hatch).</summary>
    public sealed class DeployHatch
    {
        public List<List<Vector2>> Loops { get; } = new List<List<Vector2>>();

        public string MaterialId { get; set; } = string.Empty;

        public string Pattern { get; set; } = string.Empty;

        /// <summary>Tỉ lệ dự phòng (vật liệu cũ) — tỉ lệ thật tự tính từ <see cref="PaperSpacing"/> + tỷ lệ khung nhìn lúc vẽ (ADR-0018).</summary>
        public double Scale { get; set; } = 1;

        /// <summary>Mật độ: khoảng nét khi in (mm) — từ vật liệu.</summary>
        public double PaperSpacing { get; set; } = Hatching.HatchDensity.DefaultPaperSpacing;

        public double Angle { get; set; }

        /// <summary>Tô đặc (mũi tên ký hiệu).</summary>
        public bool Solid { get; set; }

        /// <summary>Dùng đúng <see cref="Scale"/> (không tính theo mật độ giấy) — hatch của mẫu cửa giữ mật độ như mẫu vẽ (ảnh 30/11).</summary>
        public bool FixedScale { get; set; }

        public DeploySource Source { get; set; }

        /// <summary>Chỉ vẽ ở ô xem trước (mặt bằng theo block nhóm — hatch tường nằm trong block, ADR-0022 B4).</summary>
        public bool PreviewOnly { get; set; }

        public IReadOnlyList<Vector2> Outer => Loops.Count > 0 ? Loops[0] : (IReadOnlyList<Vector2>)Array.Empty<Vector2>();
    }

    /// <summary>Polyline (có cung — bulge) — viền bao bo góc, biên phòng không tường.</summary>
    /// <summary>Vùng che nền (wipeout) — hốc tường trên mặt bằng theo nền đối tác / block nhóm: che nét mặt tường ở miệng hốc (spec walls/niche.md).</summary>
    public sealed class DeployMask
    {
        public DeployMask(IEnumerable<Vector2> points, DeploySource source)
        {
            Points = points.ToList();
            Source = source;
        }

        public List<Vector2> Points { get; }

        public DeploySource Source { get; }
    }

    public sealed class DeployPolyline
    {
        public List<Vector2> Points { get; } = new List<Vector2>();

        public List<double> Bulges { get; } = new List<double>();

        public bool Closed { get; set; }

        public DeployStroke Kind { get; set; }

        public DeploySource Source { get; set; }

        /// <summary>Bề dày đều (global width) theo đơn vị bản vẽ; 0 = nét theo layer.</summary>
        public double Width { get; set; }

        /// <summary>Kiểu nét / tỉ lệ nét / layer / màu riêng (nét đứt bao phòng — V4b); null = theo loại nét <see cref="Kind"/>.</summary>
        public DeployLineStyle? Line { get; set; }

        /// <summary>Vai trò layer riêng (như <see cref="DeployLine.Role"/> — nét cửa → <see cref="DeployLayers.Door"/>); rỗng = theo <see cref="Kind"/>.</summary>
        public string Role { get; set; } = string.Empty;

        /// <summary>Vai trò dùng để chọn layer: <see cref="Role"/> hoặc tên <see cref="Kind"/>.</summary>
        public string LayerRole => Role.Length > 0 ? Role : Kind.ToString();

        /// <summary>
        /// Nét đo được theo từng đoạn (đoạn i = đỉnh i → i + 1, như <see cref="DeployLine.Measure"/>; rỗng = đoạn không đo) — ô cửa mặt cắt là MỘT polyline kín (28/11: "các nét
        /// cửa yêu cầu là pline liền mạch / kín") mà grip từng cạnh vẫn đọc ngược được (<see cref="SectionMeasures.PolylineReadings"/>). Rỗng cả danh sách = không đo.
        /// </summary>
        public List<string> Measures { get; } = new List<string>();

        /// <summary>Khóa đo gộp của <see cref="Measures"/> ("a|b|c|d"); rỗng = không đoạn nào đo.</summary>
        public string MeasureKey => Measures.Any(m => m.Length > 0) ? string.Join(SectionMeasures.PolylineSeparator.ToString(), Measures) : string.Empty;
    }

    /// <summary>
    /// Leader (đối tượng Leader của AutoCAD — đối tác kéo grip được): điểm ĐẦU là đầu chấm tròn (nằm trên nét được chỉ), điểm cuối chạm ký hiệu. Chấm
    /// <see cref="ArrowPaper"/> mm giấy × tỷ lệ bản vẽ (kiểu dim của leader).
    /// </summary>
    public sealed class DeployLeader
    {
        public DeployLeader(IEnumerable<Vector2> points, double arrowPaper, DeploySource source)
        {
            Points = (points ?? Enumerable.Empty<Vector2>()).ToList();
            ArrowPaper = arrowPaper > 0 ? arrowPaper : 1;
            Source = source;
        }

        public List<Vector2> Points { get; }

        /// <summary>Cỡ chấm đầu leader (mm giấy).</summary>
        public double ArrowPaper { get; }

        public DeploySource Source { get; }
    }

    /// <summary>
    /// Ghi chú vật liệu hoàn thiện trên mặt cắt (25/11 — người dùng chốt: Multileader, một leader một dòng, chữ ra ngoài viền theo phía gần điểm chỉ; giống leader ký hiệu trích
    /// đoạn: chữ NẰM TRÊN vai ngang, trần / sàn móc vuông góc, tường thấy móc thẳng): chấm ở <see cref="Anchor"/>, gãy ở <see cref="Elbow"/> (null = thẳng), vai ngang ở cao độ
    /// <see cref="TextAt"/>.Y tới cột chữ <see cref="TextAt"/>.X (cột ngoài viền; <see cref="Left"/> = cột trái, chữ căn phải). Toạ độ hình.
    /// </summary>
    public sealed class DeployNote
    {
        public DeployNote(string id, string text, Vector2 anchor, Vector2 textAt, bool left, double height, DeploySource source, Vector2? elbow = null)
        {
            Id = id ?? string.Empty;
            Text = text ?? string.Empty;
            Anchor = anchor;
            TextAt = textAt;
            Left = left;
            Height = height;
            Source = source;
            Elbow = elbow;
        }

        /// <summary>Điểm gãy vuông góc (thẳng đứng từ chấm, rồi ngang ra cột chữ); null = leader thẳng.</summary>
        public Vector2? Elbow { get; }

        /// <summary>Đầu leader (<see cref="DeployNoteRules.ArrowDot"/>…) — mini panel.</summary>
        public string Arrow { get; set; } = DeployNoteRules.ArrowDot;

        /// <summary>Khóa ổn định trong hình: <see cref="RoomDeployRules.NoteCeiling"/> / <see cref="RoomDeployRules.NoteWall"/> / <see cref="RoomDeployRules.NoteFloor"/>.</summary>
        public string Id { get; }

        public string Text { get; }

        /// <summary>Điểm chấm đầu leader (trên cấu kiện).</summary>
        public Vector2 Anchor { get; }

        /// <summary>Đầu NGOÀI của vai (leader dừng ở đây); chữ nằm trên vai sát điểm này, chạy vào phía hình (cột trái: mép trái chữ; cột phải: mép phải chữ).</summary>
        public Vector2 TextAt { get; }

        public bool Left { get; }

        public double Height { get; }

        public DeploySource Source { get; }
    }

    public sealed class DeployText
    {
        public DeployText(string text, Vector2 at, double height, double rotation = 0)
        {
            Text = text ?? string.Empty;
            At = at;
            Height = height;
            Rotation = rotation;
        }

        public string Text { get; }

        /// <summary>Tâm chữ (căn giữa); <see cref="LeftAligned"/> → điểm giữa mép TRÁI (Middle Left).</summary>
        public Vector2 At { get; }

        public double Height { get; }

        public double Rotation { get; }

        public DeploySource Source { get; set; }

        /// <summary>Căn trái (Middle Left) — ghi chú nhiều dòng thẳng mép trái (không phụ thuộc bề rộng chữ ước lượng).</summary>
        public bool LeftAligned { get; set; }
    }

    /// <summary>Thuộc tính của ký hiệu (block có thuộc tính — đối tác không có TP-Arch sửa được chữ, ADR-0010 / ADR-0011): toạ độ trong block.</summary>
    public sealed class DeployAttribute
    {
        public DeployAttribute(string tag, string prompt, string value, Vector2 position, double height, bool centered = true, double widthFactor = 1.0, string textStyle = "")
        {
            Tag = tag;
            Prompt = prompt;
            Value = value ?? string.Empty;
            Position = position;
            Height = height;
            Centered = centered;
            WidthFactor = widthFactor > 0 ? widthFactor : 1.0;
            TextStyle = textStyle ?? string.Empty;
        }

        /// <summary>Tên thuộc tính (chữ HOA không dấu).</summary>
        public string Tag { get; }

        /// <summary>Lời nhắc tiếng Việt có dấu.</summary>
        public string Prompt { get; }

        public string Value { get; }

        public Vector2 Position { get; }

        public double Height { get; }

        /// <summary>true = căn giữa tại <see cref="Position"/>; false = căn trái, chân chữ tại <see cref="Position"/>.</summary>
        public bool Centered { get; }

        /// <summary>Hệ số chiều rộng chữ (Width factor, mặc định 1.0; ký hiệu hướng nhìn chuẩn = 0.8).</summary>
        public double WidthFactor { get; } = 1.0;

        /// <summary>Ẩn trên bản chèn (AttributeReference.Invisible — chữ vẫn còn, đối tác bật lại được; vd. tag phòng ẩn tên / diện tích).</summary>
        public bool Invisible { get; set; }

        /// <summary>Kiểu chữ (Text style; rỗng = theo chuẩn chung hoặc Arial).</summary>
        public string TextStyle { get; } = string.Empty;

        /// <summary>true = Justification Center (AutoCAD: TextCenter + TextBase, chân chữ căn giữa); false = Middle Center (TextCenter + TextVerticalMid).</summary>
        public bool UseCenterJustification { get; set; }

        /// <summary>Chỉ khi <see cref="Centered"/> = false: true = căn PHẢI, chân chữ tại <see cref="Position"/> (Justification Right).</summary>
        public bool RightAligned { get; set; }
    }

    /// <summary>Loại ký hiệu + tiền tố tên block.</summary>
    public static class DeploySymbolKinds
    {
        public const string RoomTag = "tag";

        public const string Marker = "marker";

        public const string Level = "level";

        public const string Code = "code";

        /// <summary>Ký hiệu hướng nhìn trên mặt bằng gốc (workflow v2 V3).</summary>
        public const string Elevation = "elev";

        /// <summary>Ký hiệu trích đoạn trên mặt bằng gốc (workflow v2 V3).</summary>
        public const string Callout = "callout";

        /// <summary>Bóng trục trong mặt bằng bộ triển khai — chèn block bóng dùng chung với lưới (ADR-0020).</summary>
        public const string GridBubble = "gridbubble";

        public static string Prefix(string kind) => kind switch
        {
            RoomTag => "TPA_TK_TAG_",
            Marker => "TPA_TK_KHMC_",
            Level => "TPA_TK_COS_",
            Elevation => "TPA_TK_HUONG_",
            Callout => "TPA_TK_TRICH_",
            GridBubble => TPArch.Core.Grids.GridBubble.BlockPrefix,
            _ => "TPA_TK_MA_",
        };
    }

    /// <summary>
    /// Ký hiệu chèn thành BLOCK CÓ THUỘC TÍNH (TK13 — người dùng 03/11: "các kí hiệu, tên phòng, cấu kiện là block thuộc tính để người dùng không có tool vẫn chỉnh được"):
    /// tag phòng, ký hiệu mặt cắt, cos, mã cửa. Hình học + vị trí thuộc tính trong toạ độ block (gốc = <see cref="At"/>); tên block theo băm hình học → cùng hình dùng chung
    /// một định nghĩa, khác hình (cỡ chữ / hướng mũi tên) thì định nghĩa khác.
    /// </summary>
    public sealed class DeploySymbol
    {
        public DeploySymbol(string kind, Vector2 at)
        {
            Kind = kind;
            At = at;
        }

        /// <summary>Bản sao đặt ở <paramref name="at"/>, cỡ chèn × <paramref name="factor"/> (hình phóng — <see cref="DeployMagnify"/>); hình / thuộc tính trong block giữ nguyên.</summary>
        public DeploySymbol Placed(Vector2 at, double factor)
        {
            var copy = new DeploySymbol(Kind, at)
            {
                Source = Source,
                Rotation = Rotation,
                Scale = Scale * factor,
                CustomBlock = CustomBlock,
                CustomScale = CustomScale * factor,
                CustomCenter = CustomCenter,
            };
            copy.Lines.AddRange(Lines);
            copy.Circles.AddRange(Circles);
            copy.Fills.AddRange(Fills);
            copy.Attributes.AddRange(Attributes);
            copy.HatchLoops.AddRange(HatchLoops);
            return copy;
        }

        public string Kind { get; }

        public Vector2 At { get; }

        public DeploySource Source { get; set; }

        public List<Segment2> Lines { get; } = new List<Segment2>();

        public List<(Vector2 Center, double Radius)> Circles { get; } = new List<(Vector2 Center, double Radius)>();

        /// <summary>Vùng tô đặc (tam giác / mũi tên).</summary>
        public List<List<Vector2>> Fills { get; } = new List<List<Vector2>>();

        public List<DeployAttribute> Attributes { get; } = new List<DeployAttribute>();

        /// <summary>Một vùng tô đặc có lỗ (vòng đầu = biên ngoài, các vòng sau = đảo) — vd. hình thoi trừ vòng tròn của ký hiệu hướng nhìn (V4).</summary>
        public List<List<Vector2>> HatchLoops { get; } = new List<List<Vector2>>();

        /// <summary>Góc xoay khi chèn (radian) — ký hiệu hướng nhìn xoay theo phương phòng.</summary>
        public double Rotation { get; set; }

        /// <summary>Hệ số co giãn khi chèn (Scale X/Y/Z của block reference = scale của bản vẽ, vd: 1/100 -> Scale = 100).</summary>
        public double Scale { get; set; } = 1;

        /// <summary>Block người dùng tự vẽ (thư viện, V4); rỗng = block dựng từ hình ở trên.</summary>
        public string CustomBlock { get; set; } = string.Empty;

        /// <summary>Hệ số co giãn khi chèn block tự vẽ.</summary>
        public double CustomScale { get; set; } = 1;

        /// <summary>Tâm hình của block tự vẽ trong toạ độ block (chèn sao cho tâm này rơi vào <see cref="At"/>).</summary>
        public Vector2 CustomCenter { get; set; }

        /// <summary>Tên block: tiền tố theo loại + băm hình học / vị trí thuộc tính (không gồm giá trị).</summary>
        public string BlockName
        {
            get
            {
                var numbers = new List<double>();
                numbers.AddRange(Lines.SelectMany(l => new[] { l.Start.X, l.Start.Y, l.End.X, l.End.Y }));
                numbers.AddRange(Circles.SelectMany(c => new[] { c.Center.X, c.Center.Y, c.Radius }));
                numbers.AddRange(Fills.SelectMany(f => f.SelectMany(p => new[] { p.X, p.Y })));
                numbers.AddRange(HatchLoops.SelectMany(f => f.SelectMany(p => new[] { p.X, p.Y })));
                numbers.AddRange(Attributes.SelectMany(a => new[] { a.Position.X, a.Position.Y, a.Height, a.Centered ? 1.0 : 0.0 }));
                // Kiểu chữ / hệ số rộng của ATTDEF (25/11): đổi chỉ kiểu chữ (vd. tên phòng đậm) cũng ra định nghĩa mới — không dùng lại block cũ với kiểu chữ cũ.
                numbers.AddRange(Attributes.Where(a => Math.Abs(a.WidthFactor - 1.0) > 1e-9).Select(a => a.WidthFactor));
                string tags = string.Join(",", Attributes.Select(a => a.TextStyle.Length > 0 ? a.Tag + "@" + a.TextStyle : a.Tag));
                return DeploySymbolKinds.Prefix(Kind) + DeployFingerprint.Of(Kind, string.Empty, numbers, tags).Substring(0, 8);
            }
        }

        /// <summary>Khung bao quanh <see cref="At"/> đã nhân <see cref="Scale"/> (block 1:1 chèn với Scale = tỷ lệ) — dùng cho khung bao hình, bấm chọn.</summary>
        public (Vector2 Min, Vector2 Max) ScaledBounds()
        {
            (Vector2 min, Vector2 max) = LocalBounds();
            double k = CustomBlock.Length == 0 && Scale > 0 ? Scale : 1;
            return (min * k, max * k);
        }

        /// <summary>Khung bao trong toạ độ block (chữ ước bề rộng theo giá trị).</summary>
        public (Vector2 Min, Vector2 Max) LocalBounds()
        {
            var points = new List<Vector2>();
            points.AddRange(Lines.SelectMany(l => new[] { l.Start, l.End }));
            points.AddRange(Circles.SelectMany(c => new[] { c.Center - new Vector2(c.Radius, c.Radius), c.Center + new Vector2(c.Radius, c.Radius) }));
            points.AddRange(Fills.SelectMany(f => f));
            points.AddRange(HatchLoops.SelectMany(f => f));
            foreach (DeployAttribute a in Attributes)
            {
                double w = ViewRules.EstimateWidth(a.Value, a.Height);
                Vector2 left = a.Centered ? a.Position - new Vector2(w / 2, a.Height / 2) : a.RightAligned ? a.Position - new Vector2(w, 0) : a.Position;
                points.Add(left);
                points.Add(left + new Vector2(w, a.Height));
            }

            if (points.Count == 0)
            {
                return (Vector2.Zero, Vector2.Zero);
            }

            return (new Vector2(points.Min(p => p.X), points.Min(p => p.Y)), new Vector2(points.Max(p => p.X), points.Max(p => p.Y)));
        }

        /// <summary>Giá trị thuộc tính theo tên (rỗng nếu không có).</summary>
        public string Value(string tag) => Attributes.FirstOrDefault(a => a.Tag == tag)?.Value ?? string.Empty;

        /// <summary>
        /// Bóng trục (ADR-0020, <see cref="TPArch.Core.Grids.GridBubble"/>): hình 1:1 mm giấy (vòng Ø7 / Ø8 + 4 vạch, chữ 3,5 căn Middle), Scale = tỷ lệ của hình.
        /// Bản vẽ chèn block bóng dùng chung với lưới; hình ở đây cho xem trước + khung bao.
        /// </summary>
        public static DeploySymbol GridBubble(Vector2 at, string name, double scale)
        {
            var symbol = new DeploySymbol(DeploySymbolKinds.GridBubble, at) { Scale = scale > 0 ? scale : 1 };
            symbol.Circles.Add((Vector2.Zero, TPArch.Core.Grids.GridBubble.InnerRadius));
            symbol.Circles.Add((Vector2.Zero, TPArch.Core.Grids.GridBubble.OuterRadius));
            symbol.Lines.AddRange(TPArch.Core.Grids.GridBubble.Ticks());
            symbol.Attributes.Add(new DeployAttribute(TPArch.Core.Grids.GridAxisObjects.NameTag, "Tên trục", (name ?? string.Empty).Trim(), Vector2.Zero,
                TPArch.Core.Grids.GridBubble.TextHeight, centered: true, widthFactor: TPArch.Core.Grids.GridBubble.WidthFactor,
                textStyle: TPArch.Core.Grids.GridBubble.TextStyle));
            return symbol;
        }

        /// <summary>Ký hiệu cos: tam giác mũi xuống tại gốc + gạch ngang + thuộc tính COS (căn trái phía trên).</summary>
        public static DeploySymbol LevelMark(Vector2 at, string cos, double t)
        {
            LevelMarkShape shape = ViewRules.DefaultMark(cos, t);
            var symbol = new DeploySymbol(DeploySymbolKinds.Level, at);
            symbol.Fills.Add(shape.Triangle.ToList());
            symbol.Lines.AddRange(shape.Lines);
            symbol.Attributes.Add(new DeployAttribute("COS", "Cao độ", cos, shape.TextPosition, t, centered: false));
            return symbol;
        }
    }

    /// <summary>Block chèn lại (đồ nội thất — cùng định nghĩa block của đồ gốc), toạ độ cục bộ của hình.</summary>
    public sealed class DeployBlock
    {
        public DeploySource Source { get; set; }

        public Vector2 Position { get; set; }

        public double Rotation { get; set; }

        public double ScaleX { get; set; } = 1;

        public double ScaleY { get; set; } = 1;
    }

    /// <summary>
    /// Cửa vẽ theo MẪU người dùng chọn (spec walls/door-views.md): block <c>TPA_CUA_&lt;mã&gt;_&lt;MD|MC&gt;</c> chèn tại <see cref="Position"/> (gốc mẫu, toạ độ hình), lật X khi
    /// <see cref="Mirror"/>. <see cref="Polylines"/> / <see cref="Hatches"/> = nội dung định nghĩa block (toạ độ block, đã giãn đúng cỡ cửa).
    /// </summary>
    public sealed class DeployDoorBlock
    {
        public DeploySource Source { get; set; }

        /// <summary>Tên gốc (<see cref="DoorSamples.BlockName"/>).</summary>
        public string Name { get; set; } = string.Empty;

        public Vector2 Position { get; set; }

        public bool Mirror { get; set; }

        /// <summary>Mặt (<see cref="DoorViewKind"/>) + cỡ nội dung (rộng × cao trong hệ mẫu) — ghi vào định nghĩa block để đọc ngược sửa BEDIT (DV4).</summary>
        public string View { get; set; } = DoorViewKind.Elevation;

        public double Width { get; set; }

        public double Height { get; set; }

        /// <summary>Mẫu là block động (DV4): block + tham số ĐÃ đặt theo cỡ cửa; null = chỉ nét. Bản vẽ không có block đó → lớp Cad vẽ <see cref="Polylines"/> / <see cref="Hatches"/>.</summary>
        public DoorSampleDynamic? Dynamic { get; set; }

        public List<DeployPolyline> Polylines { get; } = new List<DeployPolyline>();

        public List<DeployHatch> Hatches { get; } = new List<DeployHatch>();

        /// <summary>Chữ của người dùng trong mẫu (10/12) — vẽ trong block, không giãn cỡ chữ.</summary>
        public List<DeployDoorText> Texts { get; } = new List<DeployDoorText>();

        /// <summary>
        /// Nội dung đã lật sẵn quanh trục đứng qua gốc (cửa nhìn từ phía kia mà mẫu có chữ — chèn tỷ lệ −1 sẽ lật ngược chữ): <see cref="Mirror"/> = false, tên block thêm hậu tố
        /// <see cref="MirroredSuffix"/>; đọc ngược BEDIT lật trả lại (<see cref="DoorSamples.MirrorAboutY"/>).
        /// </summary>
        public bool MirroredContent { get; set; }

        /// <summary>Hậu tố tên block cửa có nội dung lật sẵn.</summary>
        public const string MirroredSuffix = "_L";
    }

    /// <summary>Chữ trong block cửa theo mẫu: tâm chữ (hệ block), cao (mm bản vẽ), góc (radian).</summary>
    public sealed class DeployDoorText
    {
        public string Text { get; set; } = string.Empty;

        public Vector2 Center { get; set; }

        public double Height { get; set; }

        public double Angle { get; set; }
    }

    /// <summary>Tên hình: chữ đậm + tỷ lệ bên dưới, không gạch chân (TK10).</summary>
    public sealed class DeployTitle
    {
        public string Text { get; set; } = string.Empty;

        public string ScaleText { get; set; } = string.Empty;

        public Vector2 Center { get; set; }

        public double Height { get; set; }

        public Vector2 ScaleCenter { get; set; }

        public double ScaleHeight { get; set; }
    }

    /// <summary>Lỗ mở (cửa / cửa sổ) trên tường quanh phòng — toạ độ mô hình, cao độ tuyệt đối.</summary>
    public sealed class RoomOpening
    {
        public string Code { get; set; } = string.Empty;

        public string WallId { get; set; } = string.Empty;

        public string OpeningId { get; set; } = string.Empty;

        /// <summary>Hai mép ô cửa trên tim tường (A phía điểm đầu tường).</summary>
        public Vector2 A { get; set; }

        public Vector2 B { get; set; }

        public double Bottom { get; set; }

        public double Top { get; set; }

        public double Width { get; set; }

        public double Height { get; set; }

        public double Sill { get; set; }

        public double Thickness { get; set; }

        /// <summary>Bản lề ở mép A (<see cref="OpeningHinge.Start"/>) hay mép B.</summary>
        public string Hinge { get; set; } = OpeningHinge.Start;

        /// <summary>Bề rộng khuôn cửa (mm); 0 = chưa có dữ liệu → không vẽ khuôn.</summary>
        public double FrameWidth { get; set; }

        /// <summary>Chi tiết vẽ của cửa (mẫu 3 mặt — spec door-views.md); null = cửa thường.</summary>
        public OpeningStyle? Style { get; set; }

        /// <summary>Hốc tường (spec walls/niche.md): vẽ khung hốc nét thấy, không cửa / mã / lanh tô.</summary>
        public bool Niche { get; set; }

        public bool IsWindow => Sill > 1;

        public Vector2 Center => (A + B) / 2;

        public RoomOpening Map(Func<Vector2, Vector2> map)
        {
            var copy = (RoomOpening)MemberwiseClone();
            copy.A = map(A);
            copy.B = map(B);
            return copy;
        }
    }

    /// <summary>Đồ nội thất trong phòng (toạ độ mô hình): khung bao + cách chèn block gốc.</summary>
    public sealed class DeployFurniture
    {
        public string Id { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public List<Vector2> Footprint { get; } = new List<Vector2>();

        public Vector2 Position { get; set; }

        public double Rotation { get; set; }

        public double ScaleX { get; set; } = 1;

        public double ScaleY { get; set; } = 1;

        public DeployFurniture Map(Func<Vector2, Vector2> map, double angleDelta)
        {
            var copy = new DeployFurniture
            {
                Id = Id,
                Name = Name,
                Position = map(Position),
                Rotation = Rotation + angleDelta,
                ScaleX = ScaleX,
                ScaleY = ScaleY,
            };
            copy.Footprint.AddRange(Footprint.Select(map));
            return copy;
        }
    }

    /// <summary>Đầu vào dựng bộ triển khai (toạ độ mô hình: toạ độ lưới khi phòng thuộc lưới, không thì toạ độ thật).</summary>
    public sealed class RoomDeployInput
    {
        public Room Room { get; set; } = null!;

        /// <summary>Khối cột / dầm / sàn (và tường) của mọi tầng.</summary>
        public List<SectionSolid> Solids { get; set; } = new List<SectionSolid>();

        public List<RoomOpening> Openings { get; set; } = new List<RoomOpening>();

        /// <summary>Tường quanh phòng (cùng tầng) — mặt bằng vẽ từ hình học tường, mặt cắt cắt từng lớp (lõi + trát).</summary>
        public List<Wall> Walls { get; set; } = new List<Wall>();

        public List<DeployFurniture> Furniture { get; set; } = new List<DeployFurniture>();

        /// <summary>Vật liệu của bản vẽ (⚙ Tiêu chuẩn) — thiếu thì dùng vật liệu cấu tạo dùng sẵn.</summary>
        public List<MaterialDefinition> Materials { get; set; } = new List<MaterialDefinition>();

        public ConstructionSettings Construction { get; set; } = new ConstructionSettings();

        /// <summary>Thiết lập lanh tô của bản vẽ; null = không vẽ lanh tô.</summary>
        public LintelSettings? Lintel { get; set; }

        /// <summary>Lưới trục (toạ độ mô hình) — trục trên mặt bằng / mặt cắt; null = không có.</summary>
        public GridSystem? Grid { get; set; }

        /// <summary>Mã cửa (D1…) của một lỗ mở — tên block mẫu cửa; null = tên lỗ mở.</summary>
        public Func<WallOpening, string>? CodeOf { get; set; }

        /// <summary>Kiểu ký hiệu cửa theo loại cửa (như mặt bằng tầng); null = không vẽ ký hiệu cửa.</summary>
        public Func<string, string>? SymbolOf { get; set; }

        /// <summary>Cos tầng trên (null = tầng trên cùng / không rõ).</summary>
        public double? UpperLevelElevation { get; set; }

        /// <summary>Bề dày tường dày nhất quanh phòng (mm).</summary>
        public double WallMargin { get; set; } = 250;

        public string LevelName { get; set; } = string.Empty;

        /// <summary>Tên tầng trên (tên dưới vạch của cos sàn tầng trên — 25/11).</summary>
        public string UpperLevelName { get; set; } = string.Empty;

        /// <summary>
        /// Nhóm block tầng đã đóng của tầng phòng (<see cref="GroupBlockGroups"/>: TUONG / TRUC / VATDUNG — ADR-0022 B4). Có → mặt bằng triển khai = bản chèn các block này
        /// cắt theo đường bao (<see cref="RoomViewDrawing.Clip"/>), nét tường / đồ chỉ để xem trước; rỗng = vẽ nét như cũ.
        /// </summary>
        public List<string> GroupBlocks { get; set; } = new List<string>();

        /// <summary>Phòng trên nền đối tác (spec partner-base): mặt bằng = bản chèn block nền <see cref="GroupBlockGroups.PartnerBase"/> cắt theo đường bao, như block nhóm.</summary>
        public bool PartnerBase { get; set; }

        /// <summary>
        /// Xref đã chuẩn hóa có tường quanh phòng (X5 — tên block xref): mặt bằng = bản chèn xref cắt theo đường bao (<see cref="GroupBlockGroups.Xref"/>), nét tường / cửa / cột
        /// chỉ để xem trước. Đồ nội thất của file tổng vẫn chèn như cũ (đồ không nằm trong xref — câu 9).
        /// </summary>
        public List<string> Xrefs { get; set; } = new List<string>();

        /// <summary>Mã kịch bản mặt bằng là MẶT BẰNG TRẦN (lớp phủ <see cref="ViewOverlays.Ceiling"/>) — nét trần nâng cao luôn hiện ở đó (spec "Trần nâng cao" câu 5).</summary>
        public List<string> CeilingPlanIds { get; set; } = new List<string>();

        /// <summary>Tường chỉ để tính đường bao (mặt ngoài cột nhô — <see cref="PartnerRooms.OutlineWalls"/>): không dim, không mặt cắt.</summary>
        public List<Wall> OutlineWalls { get; set; } = new List<Wall>();

        /// <summary>
        /// Tỷ lệ nét đứt bao phòng trên mặt bằng gốc (tỷ lệ bản vẽ ở ⚙ Cài đặt) — viền trích đoạn theo block nhóm mang tỉ lệ nét tay của nét đứt đổi theo tỷ lệ hình (24/11);
        /// 0 = không biết (giữ nguyên số tay).
        /// </summary>
        public double MarkupScale { get; set; }

        /// <summary>Ký hiệu hướng nhìn tự vẽ của bộ (như trên mặt bằng gốc); null = mẫu của tool.</summary>
        public DeploySymbolItem? ElevItem { get; set; }

        /// <summary>
        /// Chỗ ký hiệu hướng nhìn người dùng đã dời (mặt bằng gốc HOẶC mặt bằng triển khai — một điểm chung), CÙNG hệ toạ độ với <see cref="Room"/> (toạ độ lưới của bộ, không phải
        /// toạ độ thật); null = chưa dời. Mặt cắt cắt qua điểm này, ký hiệu trên mặt bằng triển khai đặt tại đây (R4, spec room-deploy câu 23).
        /// </summary>
        public Vector2? CutPoint { get; set; }

        /// <summary>Chỉ trần gắn phòng này (chế độ Phòng — spec interior/ceiling-molding.md CT3), toạ độ như <see cref="Room"/>. Có chỉ → không vẽ Phào dải chiều cao.</summary>
        public List<DeployMolding> Moldings { get; set; } = new List<DeployMolding>();
    }

    /// <summary>Một hình trong khung triển khai (toạ độ cục bộ; vị trí trong khung = điểm + <see cref="Offset"/>).</summary>
    public sealed class RoomViewDrawing
    {
        public const string PlanKind = "plan";

        public const string ElevationKind = "elevation";

        public const string ScenarioKind = "scenario";

        /// <summary>Ký hiệu trên MẶT BẰNG GỐC (nét đứt, hướng nhìn, trích đoạn — workflow v2 V3); toạ độ thật, không dời theo neo.</summary>
        public const string MarkupKind = "markup";

        public string Kind { get; set; } = PlanKind;

        /// <summary>"plan", tên mặt cắt (A, B…) hoặc mã kịch bản.</summary>
        public string Key { get; set; } = string.Empty;

        public string Title { get; set; } = string.Empty;

        /// <summary>Tỷ lệ của hình (mỗi hình một khung có thể khác nhau — TK13); cao chữ / kiểu dim theo tỷ lệ này.</summary>
        public double Scale { get; set; }

        /// <summary>Phía đặt quanh mặt bằng (0 trên, 1 phải, 2 dưới, 3 trái) — mặt cắt.</summary>
        public int Side { get; set; }

        /// <summary>Cạnh phòng của mặt cắt (−1 = mặt bằng).</summary>
        public int EdgeIndex { get; set; } = -1;

        public List<DeployLine> Lines { get; } = new List<DeployLine>();

        /// <summary>Leader có chấm tròn (ký hiệu trích đoạn → nét đứt bao phòng).</summary>
        public List<DeployLeader> Leaders { get; } = new List<DeployLeader>();

        /// <summary>Ghi chú vật liệu hoàn thiện (Multileader) — mặt cắt (25/11).</summary>
        public List<DeployNote> Notes { get; } = new List<DeployNote>();

        /// <summary>
        /// Cột ghi chú (25/11 — người dùng dời chữ sang phía bên kia → tool gióng lại theo cột phía đó): mép trong cột trái / phải (chữ không vượt vào) và đầu ngoài vai đang dùng
        /// của mỗi cột (cột chưa có ghi chú → theo chữ dài nhất của hình). NaN = hình không có ghi chú.
        /// </summary>
        public double NoteLeftColumn { get; set; } = double.NaN;

        public double NoteRightColumn { get; set; } = double.NaN;

        public double NoteLeftOuter { get; set; } = double.NaN;

        public double NoteRightOuter { get; set; } = double.NaN;

        public List<DeployHatch> Hatches { get; } = new List<DeployHatch>();

        public List<DeployPolyline> Polylines { get; } = new List<DeployPolyline>();

        /// <summary>Vùng che nền nằm trên block nhóm / nền đối tác, dưới nét của hình (hốc tường — spec walls/niche.md).</summary>
        public List<DeployMask> Masks { get; } = new List<DeployMask>();

        /// <summary>
        /// Mọi nét thẳng của hình: nét rời + từng cạnh polyline thẳng (khối cắt / cửa là polyline kín từ 28/11), mang loại nét / nguồn / vai trò layer của polyline — để đo /
        /// kiểm như nét rời. Không kể viền (<see cref="DeployStroke.Frame"/>) và polyline có cung.
        /// </summary>
        public IEnumerable<DeployLine> Strokes() =>
            Lines.Concat(Polylines.Where(p => p.Kind != DeployStroke.Frame && p.Bulges.All(b => Math.Abs(b) < 1e-9))
                .SelectMany(p => Polyline2.Segments(p.Points, p.Closed).Select(s => new DeployLine(s, p.Kind, p.Source) { Role = p.Role })));

        /// <summary>Vết đồ nội thất / cột — chỉ cho xem trước (bản vẽ thật chèn block).</summary>
        public List<List<Vector2>> Footprints { get; } = new List<List<Vector2>>();

        public List<(Vector2 Center, double Radius)> Circles { get; } = new List<(Vector2 Center, double Radius)>();

        public List<DeployText> Texts { get; } = new List<DeployText>();

        public List<DimLine> Dims { get; } = new List<DimLine>();

        /// <summary>Ký hiệu block có thuộc tính (tag phòng, ký hiệu mặt cắt, cos, mã cửa — TK13).</summary>
        public List<DeploySymbol> Symbols { get; } = new List<DeploySymbol>();

        public List<DeployBlock> Blocks { get; } = new List<DeployBlock>();

        /// <summary>Cửa theo mẫu (block <c>TPA_CUA_&lt;mã&gt;_&lt;mặt&gt;</c>) thay hình mặc định của ô cửa.</summary>
        public List<DeployDoorBlock> DoorBlocks { get; } = new List<DeployDoorBlock>();

        /// <summary>Cạnh phòng trên mặt bằng (chỉ số cạnh → đoạn cục bộ) — tô sáng khi chọn mặt cắt (TK12).</summary>
        public Dictionary<int, Segment2> EdgeSegments { get; } = new Dictionary<int, Segment2>();

        public DeployPolyline? Frame { get; set; }

        /// <summary>Đường bao cắt (cục bộ, bo góc) của mặt bằng theo block nhóm (ADR-0022 B4) — XCLIP các bản chèn <see cref="Groups"/>; null = mặt bằng vẽ nét.</summary>
        public DeployPolyline? Clip { get; set; }

        /// <summary>Nhóm block tầng chèn vào hình (TUONG, TRUC, VATDUNG — theo loại hình); rỗng = không chèn.</summary>
        public List<string> Groups { get; } = new List<string>();

        /// <summary>Mặt cắt phòng: ánh xạ X / Y của hình ↔ mô hình (B5 — đọc ngược sửa tay); null = mặt bằng.</summary>
        public SectionMapping? Mapping { get; set; }

        /// <summary>Mặt cắt phòng: gốc block mặt cắt (cục bộ) = trục đầu tiên bên trái × cos sàn hoàn thiện (Y = 0); không trục → mép trái thông thủy (B5).</summary>
        public Vector2 BlockOrigin { get; set; }

        public DeployTitle? TitleBlock { get; set; }

        /// <summary>Mặt bằng: điểm mô hình ứng với gốc cục bộ (cục bộ = mô hình − gốc).</summary>
        public Vector2 ModelOrigin { get; set; }

        /// <summary>Khung bao phần hình (không kể dim / tên / cos) — để đặt viền, dim.</summary>
        public Vector2 BodyMin { get; set; }

        public Vector2 BodyMax { get; set; }

        public Vector2 Offset { get; set; }

        public Vector2 Min { get; set; }

        public Vector2 Max { get; set; }

        public Vector2 PlacedMin => Min + Offset;

        public Vector2 PlacedMax => Max + Offset;

        /// <summary>Hệ số phóng của hình (R3b — tỷ lệ khung ÷ tỷ lệ hình; 1 = không phóng). Dim vẽ với DIMLFAC = 1 / hệ số (số thật); block nhóm chèn × hệ số.</summary>
        public double Magnify { get; set; } = 1;
    }

    /// <summary>Khổ giấy đã chọn cho bộ (TK11).</summary>
    public sealed class DeploySheet
    {
        public string Paper { get; set; } = string.Empty;

        public bool Landscape { get; set; } = true;

        public double Scale { get; set; }

        public bool Fits { get; set; }

        /// <summary>Khổ chọn không đủ → khổ nhỏ nhất vừa ở cùng tỷ lệ (ưu tiên cùng hướng); rỗng = không khổ nào vừa / không cần.</summary>
        public string SuggestedPaper { get; set; } = string.Empty;

        public bool SuggestedLandscape { get; set; } = true;

        /// <summary>Mỗi hình một khung: hình của khung này ("plan", "A"…); rỗng = khung chung.</summary>
        public string Key { get; set; } = string.Empty;

        /// <summary>Góc trái dưới tờ giấy trong toạ độ cục bộ của bộ (mỗi hình một khung).</summary>
        public Vector2 Origin { get; set; }

        /// <summary>Kích thước tờ giấy (đơn vị bản vẽ) — khổ đặt thật.</summary>
        public double Width { get; set; }

        public double Height { get; set; }

        /// <summary>
        /// Người dùng TỰ CHỌN khổ / tỷ lệ (bỏ "Tự", hoặc khổ riêng của hình): khung dùng đúng khổ đã chọn kể cả khi hình không vừa / đè khung tên — chỉ cảnh báo, không tự
        /// đổi (người dùng chốt 23/11: "tự do chuyển đổi khổ, tỷ lệ … chỉ hiện cảnh báo chứ không được tự nghiêm cấm").
        /// </summary>
        public bool KeepChosen { get; set; }

        /// <summary>Khổ đặt khung bản vẽ: khổ chọn nếu vừa hoặc người dùng tự chọn; còn lại (Tự) khổ gợi ý (khung không đè hình).</summary>
        public string PlacePaper => Fits || KeepChosen || SuggestedPaper.Length == 0 ? Paper : SuggestedPaper;

        public bool PlaceLandscape => Fits || KeepChosen || SuggestedPaper.Length == 0 ? Landscape : SuggestedLandscape;

        /// <summary>Kích thước nội dung (mm giấy).</summary>
        public double ContentWidth { get; set; }

        public double ContentHeight { get; set; }
    }

    public sealed class RoomDeployDrawing
    {
        public List<RoomViewDrawing> Views { get; } = new List<RoomViewDrawing>();

        /// <summary>Mặt cắt sau khi chọn lại cạnh (ghi lại vào bộ triển khai).</summary>
        public List<RoomDeployElevation> Elevations { get; } = new List<RoomDeployElevation>();

        public List<string> Warnings { get; } = new List<string>();

        /// <summary>Mô tả cấu kiện nguồn (mã → "Cửa D1 · 900×2200 · bậu 0") — dòng thông tin khi chọn (TK12).</summary>
        public Dictionary<string, string> Sources { get; } = new Dictionary<string, string>();

        public DeploySheet Sheet { get; set; } = new DeploySheet();

        /// <summary>Mỗi hình một khung giấy (TK13): khung theo thứ tự hình, xếp thành hàng; rỗng = một khung chung (<see cref="Sheet"/>).</summary>
        public List<DeploySheet> Sheets { get; } = new List<DeploySheet>();

        /// <summary>Bố trí dùng thật — khổ chọn không vừa với bố trí của bộ → tự thử bố trí khác (TK11, người dùng 03/11: khung A3 đè lên hình).</summary>
        public string Layout { get; set; } = RoomDeployLayouts.Around;

        /// <summary>Tỷ lệ dùng thật (tự chọn tỷ lệ → khác <see cref="RoomDeploy.Scale"/>).</summary>
        public double Scale { get; set; }

        public Vector2 Min { get; set; }

        public Vector2 Max { get; set; }
    }

    /// <summary>
    /// Dựng bộ triển khai phòng (TK2, làm lại TK7–TK11 theo review 02/11 — thuần, test <c>RoomDeployLayoutTests</c>, spec docs/specs/project/room-deploy.md): mặt bằng phòng
    /// SINH TỪ DỮ LIỆU (tường hai mép + trát + hatch, cửa, cột, đồ, trục, tag né vật cản, dim), mặt cắt diện tường A–D (sàn kết cấu + lớp hoàn thiện, tường bên cắt từng lớp,
    /// trần + sàn / dầm trên, cửa khuôn / cánh / lanh tô, dim + cos), viền bao, xếp hình + chọn khổ / tỷ lệ. Kết quả dùng chung cho bản vẽ thật và ô xem trước.
    /// </summary>
    public static class RoomDeployRules
    {
        /// <summary>Lệch hướng cạnh cũ so với hướng nhìn đã lưu tối đa để giữ cạnh (độ).</summary>
        public const double KeepAngle = 20;

        /// <summary>
        /// Dim phía dưới hình: số nằm GIỮA đường dim và hình (DIMTAD = trên) → đường dim lùi thêm (× cao chữ) cho chữ 2,5 mm + khoảng hở 1 mm của kiểu dim mẫu
        /// M-Dim (người dùng chốt 11/11) không chạm mép hình. Dim bên trái chữ quay ra ngoài, không cần.
        /// </summary>
        public const double BottomDimTextRoom = 0.5;

        /// <summary>Chiều cao mặt cắt mặt bằng phòng (trên sàn hoàn thiện).</summary>
        public const double PlanCutHeight = 1000;

        /// <summary>
        /// Khoảng đều d giữa các lớp quanh mặt bằng theo block nhóm (mm giấy, = khoảng hàng dim DIMDLI của kiểu dim mẫu): mặt ngoài tường → đường bao (chỉnh ở mini panel
        /// nét đứt) → hàng dim 1 cách 1d → mỗi hàng sau +1d → đầu nét trục (bóng) cách hàng dim ngoài cùng ½d (người dùng chốt 11/11, ADR-0022 câu 5; ½d từ 24/11).
        /// </summary>
        public const double LayerSpacingPaper = 7;

        /// <summary>Khung xương trần thạch cao: nét cách mặt trên tấm trần (mm thật) — người dùng 24/11 "nét thể hiện khung xương cao 30mm".</summary>
        public const double CeilingFrameDepth = 30;

        /// <summary>Dây LED trong máng hắt trên mặt cắt (mm thật): rộng × cao, cách mặt trong gờ.</summary>
        public const double CoveLedWidth = 20;

        public const double CoveLedHeight = 10;

        public const double CoveLedGap = 5;

        /// <summary>Hatch ty treo trần: ANSI31 xoay 45° (nét đứng), khoảng nét in 6,35 mm (= tỉ lệ 50 ở 1:25 như ảnh mẫu của người dùng 24/11).</summary>
        public const string HangerPattern = "ANSI31";

        public const double HangerPaperSpacing = 6.35;

        /// <summary>Mã "vật liệu" của hatch ty treo (không phải vật liệu thật — không vào bảng ghi chú vật liệu).</summary>
        public const string HangerHatchId = "ty-treo";

        /// <summary>
        /// Nguồn (<see cref="DeploySource.Kind"/>) của viền trích đoạn mặt bằng theo block nhóm — nét đứt y hệt nét đứt bao phòng trên mặt bằng gốc, nằm ĐÚNG đường bao cắt
        /// (người dùng 24/11). Bấm nét này = mở bảng nhỏ khổ / tỷ lệ của khung chứa hình (<c>ISheetContent.IsViewBorder</c>).
        /// </summary>
        public const string BorderSourceKind = "border";

        /// <summary>Tỷ lệ chuẩn thử khi tự chọn tỷ lệ (lớn → nhỏ).</summary>
        public static readonly IReadOnlyList<double> StandardScales = new double[] { 20, 25, 30, 50, 75, 100 };

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        /// <summary>Tên phòng trên tiêu đề: tên riêng của bộ, không thì "TÊN PHÒNG SỐ" (vd. "PHÒNG NGỦ P1").</summary>
        public static string RoomTitle(Room room, RoomDeploy deploy)
        {
            if (!string.IsNullOrWhiteSpace(deploy?.Title))
            {
                return deploy!.Title.Trim();
            }

            return ((room?.Name ?? string.Empty) + " " + (room?.Number ?? string.Empty)).Trim().ToUpper(new CultureInfo("vi-VN"));
        }

        /// <summary>Tiêu đề mặt bằng: "MẶT BẰNG PHÒNG NGỦ P1".</summary>
        public static string PlanTitle(Room room, RoomDeploy deploy) => ("MẶT BẰNG " + RoomTitle(room, deploy)).Trim();

        /// <summary>Tiêu đề mặt cắt diện tường: "MẶT CẮT A".</summary>
        public static string SectionTitle(string name) => "MẶT CẮT " + (name ?? string.Empty).Trim();

        /// <summary>Nhãn cạnh cho bảng: "Cạnh 3 · 4000".</summary>
        public static string EdgeLabel(RoomEdge edge) =>
            "Cạnh " + (edge.Index + 1).ToString(Invariant) + " · " + Math.Round(edge.Length).ToString("0", Invariant);

        /// <summary>Bốn mặt cắt gợi ý (A–D) của phòng.</summary>
        public static List<RoomDeployElevation> DefaultElevations(RoomAnalysis analysis) =>
            (analysis ?? throw new ArgumentNullException(nameof(analysis))).Elevations
                .Select(p => new RoomDeployElevation { Name = p.Name, EdgeIndex = p.EdgeIndex, LookAngle = p.Look.Angle, Enabled = true })
                .ToList();

        /// <summary>
        /// Mặt cắt đã lưu theo biên hiện tại: cạnh cũ còn đúng hướng → giữ; không → cạnh có hướng gần nhất (≤ 45°, ưu tiên cạnh dài) + cảnh báo; không còn cạnh
        /// nào → tắt. Danh sách rỗng → 4 mặt cắt gợi ý.
        /// </summary>
        public static List<RoomDeployElevation> ResolveElevations(RoomAnalysis analysis, IEnumerable<RoomDeployElevation>? saved, ICollection<string>? warnings = null)
        {
            if (analysis is null)
            {
                throw new ArgumentNullException(nameof(analysis));
            }

            List<RoomDeployElevation> list = (saved ?? Enumerable.Empty<RoomDeployElevation>()).Where(e => e != null).Select(e => e.Clone()).ToList();
            if (list.Count == 0)
            {
                return DefaultElevations(analysis);
            }

            foreach (RoomDeployElevation e in list)
            {
                if (e.EdgeIndex >= 0 && e.EdgeIndex < analysis.Edges.Count
                    && AngleBetween(analysis.Edges[e.EdgeIndex].Outward.Angle, e.LookAngle) <= KeepAngle * Math.PI / 180)
                {
                    e.LookAngle = analysis.Edges[e.EdgeIndex].Outward.Angle;
                    continue;
                }

                RoomEdge? best = analysis.Edges
                    .Where(x => AngleBetween(x.Outward.Angle, e.LookAngle) <= (Math.PI / 4) + 1e-9)
                    .OrderBy(x => Math.Round(AngleBetween(x.Outward.Angle, e.LookAngle), 3))
                    .ThenByDescending(x => x.Length)
                    .FirstOrDefault();
                if (best is null)
                {
                    if (e.Enabled)
                    {
                        warnings?.Add($"Mặt cắt {e.Name}: không còn cạnh nào nhìn theo hướng cũ — đã tắt (chọn cạnh khác ở bảng Triển khai).");
                    }

                    e.Enabled = false;
                    continue;
                }

                if (e.Enabled)
                {
                    warnings?.Add($"Mặt cắt {e.Name}: biên phòng đổi — chọn lại {EdgeLabel(best).ToLower(Invariant)}.");
                }

                e.EdgeIndex = best.Index;
                e.LookAngle = best.Outward.Angle;
            }

            return list;
        }

        /// <summary>
        /// Cửa / cửa sổ mở ra phòng: tâm ô cửa (trên tim tường) cách biên phòng ≤ nửa bề dày tường + 30 mm (như <see cref="RoomRules.OpeningArea"/>); tường khác tầng bỏ qua.
        /// Toạ độ theo tường (thường là toạ độ thật) — đổi sang toạ độ mô hình bằng <see cref="RoomOpening.Map"/>.
        /// </summary>
        /// <summary>Hốc mở về phía phòng (miệng hốc nhìn vào trong phòng) → ô hốc để vẽ trên mặt đứng / tường thấy của mặt cắt. A, B trên tim tường như cửa.</summary>
        private static void AddNicheOpenings(List<RoomOpening> result, Room room, Wall wall, List<Segment2> edges)
        {
            WallLayout layout;
            try
            {
                layout = new WallLayout(wall);
            }
            catch (ArgumentException)
            {
                return;
            }

            foreach (WallNicheHost host in wall.Niches!)
            {
                if (host?.Niche is null || host.To - host.From <= Tolerance.Length)
                {
                    continue;
                }

                double mid = (host.From + host.To) / 2;
                double face = NicheRules.FaceOffset(layout, host.Left);
                Vector2 front = layout.PointAtStation(mid, face + (host.Left ? 50 : -50));
                Vector2 center = layout.PointAtStation(mid, layout.Center);
                if (edges.Min(e => e.DistanceTo(center)) > (wall.Thickness / 2) + 30 || !PolygonClip.Contains(room.Points, front))
                {
                    continue;
                }

                WallNiche niche = host.Niche;
                double sill = Math.Max(0, niche.Sill);
                double bottom = wall.BaseElevation + sill;
                Vector2 a = layout.PointAtStation(host.From, layout.Center);
                Vector2 b = layout.PointAtStation(host.To, layout.Center);
                result.Add(new RoomOpening
                {
                    Code = niche.Name ?? string.Empty,
                    WallId = wall.Id ?? string.Empty,
                    OpeningId = niche.Id ?? string.Empty,
                    A = a,
                    B = b,
                    Bottom = bottom,
                    Top = bottom + niche.Height,
                    Width = a.DistanceTo(b),
                    Height = niche.Height,
                    Sill = sill,
                    Thickness = wall.Thickness,
                    Niche = true,
                });
            }
        }

        public static List<RoomOpening> Openings(Room room, IEnumerable<Wall> walls, Func<WallOpening, string>? codeOf = null)
        {
            var result = new List<RoomOpening>();
            if (room is null)
            {
                return result;
            }

            List<Segment2> edges = Polyline2.Segments(room.Points, true);
            if (edges.Count == 0)
            {
                return result;
            }

            foreach (Wall wall in walls ?? Enumerable.Empty<Wall>())
            {
                if (wall?.Niches?.Count > 0 && SameLevel(room, wall))
                {
                    AddNicheOpenings(result, room, wall, edges);
                }

                if (wall?.Openings is null || wall.Openings.Count == 0 || !SameLevel(room, wall))
                {
                    continue;
                }

                List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
                if (path.Count < 2)
                {
                    continue;
                }

                var frame = new WallPathFrame(path, wall.Closed);
                foreach (WallOpening opening in wall.Openings)
                {
                    if (opening.Width <= 0 || opening.Height <= 0 || !frame.Locate(opening.Station, out int segment, out double t))
                    {
                        continue;
                    }

                    Vector2 center = frame.PointAt(segment, t, wall.CenterOffset);
                    if (edges.Min(e => e.DistanceTo(center)) > (wall.Thickness / 2) + 30)
                    {
                        continue;
                    }

                    Vector2 dir = frame.Direction(segment);
                    double bottom = wall.BaseElevation + Math.Max(0, opening.SillHeight);
                    string code = codeOf?.Invoke(opening) ?? string.Empty;
                    result.Add(new RoomOpening
                    {
                        Code = string.IsNullOrWhiteSpace(code) ? opening.Name ?? string.Empty : code.Trim(),
                        WallId = wall.Id ?? string.Empty,
                        OpeningId = opening.Id ?? string.Empty,
                        A = center - (dir * (opening.Width / 2)),
                        B = center + (dir * (opening.Width / 2)),
                        Bottom = bottom,
                        Top = bottom + opening.Height,
                        Width = opening.Width,
                        Height = opening.Height,
                        Sill = Math.Max(0, opening.SillHeight),
                        Thickness = wall.Thickness,
                        Hinge = opening.Hinge,
                        FrameWidth = opening.Style?.FrameWidth ?? 0,
                        Style = opening.Style,
                    });
                }
            }

            return result;
        }

        /// <summary>Tường cùng tầng với phòng (khi cả hai có tầng).</summary>
        public static bool SameLevel(Room room, Wall wall) =>
            string.IsNullOrEmpty(room?.LevelId) || string.IsNullOrEmpty(wall?.LevelId) || wall!.LevelId == room!.LevelId;

        /// <summary>
        /// Mặt ngoài quanh phòng của MỘT bộ triển khai, cho đường bao cắt + nét đứt bao phòng (dùng chung cho hình triển khai và mặt bằng gốc — hai nơi phải ra cùng một
        /// đường): tường cùng tầng + tường chỉ-để-bao của nền đối tác + CỘT hiện trên mặt bằng phòng (ảnh thử 06/12: cạnh phòng chạy dọc mặt cột → nét đứt cắt ngang cột).
        /// Cột nền đối tác đã có trong <see cref="RoomDeployInput.OutlineWalls"/> → không tính hai lần.
        /// </summary>
        /// <param name="toWalls">Toạ độ của đa giác phòng đem đo → toạ độ của <see cref="RoomDeployInput.Walls"/> / <see cref="RoomDeployInput.Solids"/>; null = cùng hệ.</param>
        public static DeployWallFaces WallFaces(RoomDeployInput input, Func<Vector2, Vector2>? toWalls = null)
        {
            if (input?.Room is null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            Room room = input.Room;
            double cut = room.FloorElevation + PlanCutHeight;
            // Chỉ cột quanh phòng (khung bao phòng + 3 m, như dấu nguồn) — công trình lớn có hàng trăm cột, không đo hết (AGENTS.md mục 33).
            const double reach = 3000;
            IReadOnlyList<Vector2> points = room.Points;
            bool any = points.Count > 0;
            var lo = new Vector2(any ? points.Min(p => p.X) - reach : 0, any ? points.Min(p => p.Y) - reach : 0);
            var hi = new Vector2(any ? points.Max(p => p.X) + reach : 0, any ? points.Max(p => p.Y) + reach : 0);
            List<IReadOnlyList<Vector2>> columns = input.Solids
                .Where(s => s.Kind == SolidKinds.Column && !IsPartnerColumn(s) && s.Bottom <= cut && s.Top >= cut && s.Footprint.Count >= 3
                    && Polyline2.TouchesBox(s.Footprint, true, lo, hi))
                .Select(s => (IReadOnlyList<Vector2>)s.Footprint).ToList();
            return new DeployWallFaces(input.Walls.Concat(input.OutlineWalls).Where(w => SameLevel(room, w)), toWalls, columns);
        }

        /// <summary>
        /// Dựng bộ: mặt bằng + các mặt cắt bật + mặt bằng kịch bản, xếp hình, chọn khổ / tỷ lệ (<see cref="RoomDeploy.AutoScale"/> → tỷ lệ chuẩn lớn nhất vừa khổ).
        /// </summary>
        /// <param name="paperTextHeight">Cao chữ giấy (mm) — cao chữ bản vẽ = cao chữ giấy × tỷ lệ.</param>
        public static RoomDeployDrawing Build(RoomDeployInput input, RoomDeploy deploy, IReadOnlyList<(string Id, string Name)>? templates = null, double paperTextHeight = 2.5)
        {
            if (input?.Room is null)
            {
                throw new ArgumentNullException(nameof(input));
            }

            if (deploy is null)
            {
                throw new ArgumentNullException(nameof(deploy));
            }

            double paper = paperTextHeight > 0 ? paperTextHeight : 2.5;
            if (deploy.AutoScale && deploy.Paper.Length == 0)
            {
                deploy = deploy.Clone(); // Tự mà chưa chọn khổ → khổ chuẩn A3 (B6a), không đổi bộ của bên gọi
                deploy.Paper = RoomDeploy.DefaultPaper;
            }

            if (deploy.SheetPerView)
            {
                return BuildPerSheet(input, deploy, templates, paper);
            }

            List<double> scales = deploy.AutoScale && deploy.Paper.Length > 0
                ? StandardScales.ToList()
                : new List<double> { deploy.Scale > 0 ? deploy.Scale : RoomDeploy.DefaultScale };
            RoomDeployDrawing? chosen = null;
            foreach (double scale in scales)
            {
                RoomDeployDrawing drawing = BuildAt(input, deploy, templates, paper, scale);
                chosen = drawing;
                if (drawing.Sheet.Fits)
                {
                    break;
                }
            }

            if (chosen != null && !chosen.Sheet.Fits && deploy.Paper.Length > 0)
            {
                DeploySheet sheet = chosen.Sheet;
                sheet.KeepChosen = !deploy.AutoScale; // người dùng tự chọn khổ + tỷ lệ → giữ đúng, chỉ cảnh báo (23/11)
                string suggestion = sheet.SuggestedPaper.Length == 0 ? string.Empty
                    : sheet.KeepChosen ? $" — hình tràn khung, nên chọn {sheet.SuggestedPaper} {(sheet.SuggestedLandscape ? "ngang" : "dọc")}"
                    : $" — khung bản vẽ sẽ dùng {sheet.SuggestedPaper} {(sheet.SuggestedLandscape ? "ngang" : "dọc")}";
                chosen.Warnings.Insert(0, $"Khổ {deploy.Paper} {(deploy.Landscape ? "ngang" : "dọc")} không đủ ở 1:{chosen.Scale:0}{suggestion}. Chọn khổ lớn hơn hoặc tick Tự (tỷ lệ).");
            }
            else if (chosen != null && chosen.Layout != RoomDeployLayouts.Normalize(deploy.Layout))
            {
                chosen.Warnings.Insert(0, $"Bố trí đổi sang \"{LayoutName(chosen.Layout)}\" để vừa khổ {deploy.Paper}.");
            }

            return chosen!;
        }

        private static RoomDeployDrawing BuildAt(RoomDeployInput input, RoomDeploy deploy, IReadOnlyList<(string Id, string Name)>? templates, double paper, double scale)
        {
            double t = paper * scale;
            var drawing = new RoomDeployDrawing { Scale = scale };
            RoomAnalysis analysis = RoomGeometry.Analyze(input.Room.Points);
            drawing.Elevations.AddRange(ResolveElevations(analysis, deploy.Elevations, drawing.Warnings));
            string scaleText = ViewRules.ScaleText(scale);
            Describe(input, drawing);

            // Tỷ lệ riêng của mặt bằng (R3b — phóng như trích đoạn): dựng ở tỷ lệ hình rồi phóng × tỷ lệ khung ÷ tỷ lệ hình.
            double detail = deploy.DetailScale(PlanViewKey);
            drawing.Views.Add(detail > 0 && Math.Abs(detail - scale) > 1e-9
                ? DeployMagnify.Apply(Plan(input, analysis, deploy, drawing.Elevations, paper * detail, detail, ViewRules.ScaleText(detail), null, null), scale / detail)
                : Plan(input, analysis, deploy, drawing.Elevations, t, scale, scaleText, null, null));
            foreach (RoomDeployElevation e in drawing.Elevations.Where(e => e.Enabled))
            {
                drawing.Views.Add(Section(input, analysis, deploy, e, t, scale, scaleText));
            }

            foreach (string id in deploy.PlanTemplateIds)
            {
                (string Id, string Name) template = (templates ?? Array.Empty<(string, string)>()).FirstOrDefault(x => x.Id == id);
                if (string.IsNullOrEmpty(template.Id))
                {
                    drawing.Warnings.Add("Có kịch bản mặt bằng đã xóa — bỏ hình đó.");
                    continue;
                }

                drawing.Views.Add(Plan(input, analysis, deploy, drawing.Elevations, t, scale, scaleText, template.Id, template.Name));
            }

            foreach (RoomViewDrawing view in drawing.Views)
            {
                view.Scale = scale;
            }

            if (deploy.SheetPerView)
            {
                Place(drawing, deploy, RoomDeployLayouts.Normalize(deploy.Layout), t, scale);
                return drawing;
            }

            // Khổ đã chọn: bố trí của bộ không vừa → thử bố trí khác (quanh mặt bằng gần vuông, khổ ngang cần hàng / lưới); không cái nào vừa → giữ bố trí của bộ.
            string preferred = RoomDeployLayouts.Normalize(deploy.Layout);
            IEnumerable<string> layouts = deploy.Paper.Length > 0
                ? new[] { preferred, RoomDeployLayouts.Grid, RoomDeployLayouts.Row, RoomDeployLayouts.Around }.Distinct()
                : new[] { preferred };
            string best = preferred;
            int bestRank = int.MaxValue;
            foreach (string layout in layouts)
            {
                Place(drawing, deploy, layout, t, scale);
                if (drawing.Sheet.Fits)
                {
                    return drawing;
                }

                // Không bố trí nào vừa → giữ bố trí cần khổ nhỏ nhất (khung bản vẽ gợi ý nhỏ nhất); bằng nhau → bố trí của bộ.
                int rank = SuggestionRank(drawing.Sheet);
                if (rank < bestRank)
                {
                    bestRank = rank;
                    best = layout;
                }
            }

            if (drawing.Layout != best)
            {
                Place(drawing, deploy, best, t, scale);
            }

            return drawing;
        }

        private static int SuggestionRank(DeploySheet sheet)
        {
            int index = SheetPapers.All.ToList().IndexOf(sheet.SuggestedPaper);
            return index < 0 ? int.MaxValue - 1 : (index * 2) + (sheet.SuggestedLandscape == sheet.Landscape ? 0 : 1);
        }

        /// <summary>
        /// Mỗi hình một khung giấy (TK13): mỗi hình chọn tỷ lệ riêng — tỷ lệ tự = tỷ lệ chuẩn lớn nhất mà hình vừa vùng vẽ của khổ chọn; không tự = tỷ lệ của bộ, khổ chọn
        /// hoặc khổ nhỏ nhất vừa. Các khung xếp thành hàng từ trái sang (mặt bằng đầu tiên), hình nằm giữa vùng vẽ của khung mình.
        /// </summary>
        private static RoomDeployDrawing BuildPerSheet(RoomDeployInput input, RoomDeploy deploy, IReadOnlyList<(string Id, string Name)>? templates, double paper)
        {
            var builds = new Dictionary<double, RoomDeployDrawing>();
            RoomDeployDrawing At(double s)
            {
                if (!builds.TryGetValue(s, out RoomDeployDrawing? built))
                {
                    built = BuildAt(input, deploy, templates, paper, s);
                    builds[s] = built;
                }

                return built;
            }

            // B6a (người dùng chốt 16/11): khổ chuẩn cố định, tỷ lệ CHUNG chi tiết nhất mà mọi hình (trừ hình có khổ / tỷ lệ riêng) đều vừa; không vừa ở 1/100 → khổ lớn hơn.
            (string commonPaper, double common, bool commonFits) = CommonSheet(deploy, At);
            RoomDeployDrawing basis = At(common);
            var result = new RoomDeployDrawing { Layout = RoomDeployLayouts.Normalize(deploy.Layout) };
            result.Elevations.AddRange(basis.Elevations);
            result.Warnings.AddRange(basis.Warnings);
            foreach (KeyValuePair<string, string> source in basis.Sources)
            {
                result.Sources[source.Key] = source.Value;
            }

            if (!commonFits)
            {
                result.Warnings.Add($"Bộ triển khai lớn hơn khổ A0 ở 1:{common:0} — đổi tỷ lệ / khổ ở khung tên từng bản vẽ.");
            }

            double cursor = 0;
            for (int i = 0; i < basis.Views.Count; i++)
            {
                DeployViewSheet? own = deploy.ViewSheet(basis.Views[i].Key);
                double viewScale = own?.Scale > 0 ? own.Scale : common;
                RoomViewDrawing view = At(viewScale).Views[i];
                DeploySheet sheet = own is null
                    ? FitView(view, commonPaper, deploy.Landscape, viewScale)
                    : FitView(view, own.Paper.Length > 0 ? own.Paper : commonPaper, own.Paper.Length > 0 ? own.Landscape : deploy.Landscape, viewScale);
                sheet.KeepChosen = own != null ? own.Paper.Length > 0 : !deploy.AutoScale && commonPaper.Length > 0; // khổ người dùng chọn: giữ đúng, không vừa → chỉ cảnh báo (23/11)
                double scale = view.Scale;
                (Vector2 areaMin, Vector2 areaMax) = SheetFit.DrawingArea(sheet.PlacePaper, sheet.PlaceLandscape, scale);
                (double w, double h) = SheetRules.Size(new SheetFrame { Paper = sheet.PlacePaper, Landscape = sheet.PlaceLandscape, Scale = scale });
                var origin = new Vector2(cursor, 0);
                Vector2 center = origin + ((areaMin + areaMax) / 2);
                double snap = 5 * scale;
                Vector2 offset = center - ((view.Min + view.Max) / 2);
                view.Offset = new Vector2(Math.Round(offset.X / snap) * snap, Math.Round(offset.Y / snap) * snap);
                sheet.Key = view.Key;
                sheet.Origin = origin;
                sheet.Width = w;
                sheet.Height = h;
                result.Sheets.Add(sheet);
                result.Views.Add(view);
                if (!sheet.Fits)
                {
                    result.Warnings.Add(sheet.SuggestedPaper.Length > 0
                        ? sheet.KeepChosen
                            ? $"{view.Title}: không vừa khổ {sheet.Paper} ở 1:{scale:0} (hình tràn khung) — nên chọn {sheet.SuggestedPaper} {(sheet.SuggestedLandscape ? "ngang" : "dọc")}."
                            : $"{view.Title}: khổ {sheet.Paper} không đủ ở 1:{scale:0} — khung dùng {sheet.SuggestedPaper} {(sheet.SuggestedLandscape ? "ngang" : "dọc")}."
                        : $"{view.Title}: lớn hơn khổ A0 ở 1:{scale:0} — chọn tỷ lệ nhỏ hơn.");
                }

                cursor += w + (20 * scale);
            }

            result.Scale = common; // tỷ lệ chung của bộ (hình có tỷ lệ riêng ghi ở ViewSheets)
            result.Sheet = result.Sheets.Count > 0 ? result.Sheets[0] : basis.Sheet;
            if (result.Sheets.Count > 0)
            {
                result.Min = new Vector2(result.Sheets.Min(x => x.Origin.X), result.Sheets.Min(x => x.Origin.Y));
                result.Max = new Vector2(result.Sheets.Max(x => x.Origin.X + x.Width), result.Sheets.Max(x => x.Origin.Y + x.Height));
            }

            return result;
        }

        /// <summary>
        /// Khổ + tỷ lệ chung của bộ (B6a): Tự → khổ chuẩn (khổ của bộ, trống = A3) rồi khổ lớn hơn; mỗi khổ thử tỷ lệ chi tiết nhất trước (1/20 → 1/100), lấy cái đầu tiên mà
        /// MỌI hình theo bộ (không có khổ / tỷ lệ riêng) đều vừa. Không Tự → khổ / tỷ lệ của bộ. Trả thêm "vừa" (false = lớn hơn A0 ở 1/100).
        /// </summary>
        public static (string Paper, double Scale, bool Fits) CommonSheet(RoomDeploy deploy, Func<double, RoomDeployDrawing> buildAt)
        {
            if (deploy is null || buildAt is null)
            {
                throw new ArgumentNullException(deploy is null ? nameof(deploy) : nameof(buildAt));
            }

            if (!deploy.AutoScale)
            {
                return (deploy.Paper, deploy.Scale > 0 ? deploy.Scale : RoomDeploy.DefaultScale, true);
            }

            string start = deploy.Paper.Length > 0 ? deploy.Paper : RoomDeploy.DefaultPaper;
            foreach (string paper in SheetPapers.All.SkipWhile(p => p != start))
            {
                foreach (double scale in StandardScales)
                {
                    RoomDeployDrawing drawing = buildAt(scale);
                    // Hình có tỷ lệ hình riêng (R3b — phóng như trích đoạn) cỡ trên giấy ~ không đổi theo tỷ lệ khung → không dùng để chọn tỷ lệ chung.
                    if (drawing.Views.Where(v => deploy.ViewSheet(v.Key) is null && !(deploy.DetailScale(v.Key) > 0)).All(v => Fits(v, paper, deploy.Landscape, scale)))
                    {
                        return (paper, scale, true);
                    }
                }
            }

            return (SheetPapers.All.Last(), StandardScales.Last(), false);
        }

        /// <summary>
        /// Khung tên cần có cho bộ đã dựng đặt tại <paramref name="origin"/> (gốc hình) — B6b: mỗi hình một khung → khung theo <see cref="RoomDeployDrawing.Sheets"/>; gộp → một
        /// khung (khóa rỗng) chứa cả bộ ở giữa vùng vẽ (như lúc đặt). Gắn handle theo <see cref="RoomDeploy.SheetKeys"/> (thiếu khóa → theo thứ tự hình).
        /// </summary>
        /// <summary>Góc khung của một hình: góc tự xếp (<paramref name="sheetOrigin"/>, cục bộ) dời theo chỗ thật của hình (<see cref="RoomDeploy.ViewOrigin"/>).</summary>
        private static Vector2 SheetCorner(RoomDeploy deploy, RoomDeployDrawing drawing, RoomViewDrawing? view, Vector2 origin, Vector2 sheetOrigin) =>
            view is null ? origin + sheetOrigin : deploy.ViewOrigin(view.Key, ReferenceEquals(view, drawing.Views[0]), origin, view.Offset) + (sheetOrigin - view.Offset);

        /// <summary>Khung bao (toạ độ thật) mọi hình theo chỗ đặt thật (bố cục người dùng).</summary>
        public static (Vector2 Min, Vector2 Max) PlacedBounds(RoomDeploy deploy, RoomDeployDrawing drawing, Vector2 origin)
        {
            if (deploy is null || drawing is null || drawing.Views.Count == 0)
            {
                return (origin, origin);
            }

            var points = new List<Vector2>();
            foreach (RoomViewDrawing view in drawing.Views)
            {
                Vector2 o = deploy.ViewOrigin(view.Key, ReferenceEquals(view, drawing.Views[0]), origin, view.Offset);
                points.Add(o + view.Min);
                points.Add(o + view.Max);
            }

            return (new Vector2(points.Min(p => p.X), points.Min(p => p.Y)), new Vector2(points.Max(p => p.X), points.Max(p => p.Y)));
        }

        public static List<DeploySheetPlace> SheetPlaces(RoomDeployDrawing drawing, RoomDeploy deploy, Vector2 origin)
        {
            if (drawing is null || deploy is null)
            {
                throw new ArgumentNullException(drawing is null ? nameof(drawing) : nameof(deploy));
            }

            var result = new List<DeploySheetPlace>();
            if (drawing.Sheets.Count > 0)
            {
                for (int i = 0; i < drawing.Sheets.Count; i++)
                {
                    DeploySheet sheet = drawing.Sheets[i];
                    RoomViewDrawing? view = drawing.Views.FirstOrDefault(v => v.Key == sheet.Key);
                    int at = SheetIndex(deploy, sheet.Key);
                    result.Add(new DeploySheetPlace
                    {
                        Handle = at >= 0 && at < deploy.SheetHandles.Count ? deploy.SheetHandles[at] : 0,
                        Key = sheet.Key,
                        Paper = sheet.PlacePaper,
                        Landscape = sheet.PlaceLandscape,
                        Scale = view?.Scale > 0 ? view.Scale : drawing.Scale,
                        X = SheetCorner(deploy, drawing, view, origin, sheet.Origin).X, // hình người dùng dời riêng → khung của nó theo chỗ đó (24/11)
                        Y = SheetCorner(deploy, drawing, view, origin, sheet.Origin).Y,
                    });
                }

                return result;
            }

            DeploySheet one = drawing.Sheet;
            if (one.PlacePaper.Length == 0)
            {
                return result;
            }

            (Vector2 areaMin, Vector2 areaMax) = SheetFit.DrawingArea(one.PlacePaper, one.PlaceLandscape, drawing.Scale);
            (Vector2 placedMin, Vector2 placedMax) = PlacedBounds(deploy, drawing, origin); // theo chỗ thật từng hình (người dùng sắp bố cục — 24/11)
            Vector2 corner = ((placedMin + placedMax) / 2) - ((areaMin + areaMax) / 2); // ngược với chỗ đặt lúc tạo (bộ giữa vùng vẽ)
            result.Add(new DeploySheetPlace
            {
                Handle = deploy.SheetHandle,
                Key = string.Empty,
                Paper = one.PlacePaper,
                Landscape = one.PlaceLandscape,
                Scale = drawing.Scale,
                X = corner.X,
                Y = corner.Y,
            });
            return result;
        }

        /// <summary>
        /// Thứ tự hình của bộ như lúc dựng (mặt bằng → mặt cắt đang bật → mặt bằng kịch bản) — tra khung của bộ cũ chưa có <see cref="RoomDeploy.SheetKeys"/> (khung đặt theo
        /// đúng thứ tự này).
        /// </summary>
        public static List<string> ViewKeys(RoomDeploy deploy)
        {
            if (deploy is null)
            {
                throw new ArgumentNullException(nameof(deploy));
            }

            var keys = new List<string> { "plan" };
            keys.AddRange(deploy.Elevations.Where(e => e.Enabled).Select(e => e.Name));
            keys.AddRange(deploy.PlanTemplateIds);
            return keys;
        }

        /// <summary>Hình của khung thứ <paramref name="index"/> trong <see cref="RoomDeploy.SheetHandles"/> (có <see cref="RoomDeploy.SheetKeys"/> → theo đó; không → <see cref="ViewKeys"/>).</summary>
        public static string SheetKey(RoomDeploy deploy, int index)
        {
            if (deploy is null)
            {
                throw new ArgumentNullException(nameof(deploy));
            }

            if (index >= 0 && index < deploy.SheetKeys.Count)
            {
                return deploy.SheetKeys[index];
            }

            List<string> keys = LegacyKeys(deploy);
            return index >= 0 && index < keys.Count ? keys[index] : string.Empty;
        }

        /// <summary>Chỗ của khung hình <paramref name="key"/> trong <see cref="RoomDeploy.SheetHandles"/> (-1 = không biết).</summary>
        private static int SheetIndex(RoomDeploy deploy, string key) =>
            deploy.SheetKeys.Count > 0 ? deploy.SheetKeys.IndexOf(key) : LegacyKeys(deploy).IndexOf(key);

        /// <summary>
        /// Bộ cũ chưa có <see cref="RoomDeploy.SheetKeys"/>: chỉ ghép khung theo thứ tự hình khi số khung = số hình. Lệch (đã bật / tắt mặt cắt sau khi đặt, có hình không đặt được
        /// khung) → không ghép (rỗng): thà khung đứng yên còn hơn dời / đổi nhầm khung của hình khác.
        /// </summary>
        private static List<string> LegacyKeys(RoomDeploy deploy)
        {
            List<string> keys = ViewKeys(deploy);
            return keys.Count == deploy.SheetHandles.Count ? keys : new List<string>();
        }

        /// <summary>Gắn handle khung vừa đặt vào <see cref="RoomDeploy.SheetLayout"/> (theo khóa hình; khung chung = <see cref="RoomDeploy.SheetHandle"/>).</summary>
        public static void AttachSheetHandles(RoomDeploy deploy)
        {
            if (deploy is null)
            {
                throw new ArgumentNullException(nameof(deploy));
            }

            for (int i = 0; i < deploy.SheetLayout.Count; i++)
            {
                DeploySheetPlace place = deploy.SheetLayout[i];
                if (place.Key.Length == 0)
                {
                    place.Handle = deploy.SheetHandle;
                    continue;
                }

                int at = SheetIndex(deploy, place.Key);
                place.Handle = at >= 0 && at < deploy.SheetHandles.Count ? deploy.SheetHandles[at] : 0;
            }
        }

        /// <summary>Hình vừa vùng vẽ của khổ ở tỷ lệ (kích thước hình là mm thật).</summary>
        public static bool Fits(RoomViewDrawing view, string paper, bool landscape, double scale)
        {
            (Vector2 min, Vector2 max) = SheetFit.DrawingArea(paper, landscape, scale);
            return max.X - min.X >= view.Max.X - view.Min.X && max.Y - min.Y >= view.Max.Y - view.Min.Y;
        }

        /// <summary>Khổ cho một hình ở tỷ lệ <paramref name="scale"/>: khổ chọn → kiểm tra vừa (+ gợi ý khổ lớn hơn); không chọn → khổ nhỏ nhất vừa.</summary>
        private static DeploySheet FitView(RoomViewDrawing view, string chosenPaper, bool landscape, double scale)
        {
            double w = view.Max.X - view.Min.X;
            double h = view.Max.Y - view.Min.Y;
            var sheet = new DeploySheet { Landscape = landscape, Scale = scale, ContentWidth = w / scale, ContentHeight = h / scale };
            foreach (string paper in chosenPaper.Length > 0 ? new[] { chosenPaper } : SheetPapers.All)
            {
                (Vector2 min, Vector2 max) = SheetFit.DrawingArea(paper, landscape, scale);
                sheet.Paper = paper;
                if (max.X - min.X >= w && max.Y - min.Y >= h)
                {
                    sheet.Fits = true;
                    return sheet;
                }
            }

            foreach (bool orientation in new[] { landscape, !landscape })
            {
                foreach (string paper in SheetPapers.All)
                {
                    (Vector2 min, Vector2 max) = SheetFit.DrawingArea(paper, orientation, scale);
                    if (max.X - min.X >= w && max.Y - min.Y >= h)
                    {
                        sheet.SuggestedPaper = paper;
                        sheet.SuggestedLandscape = orientation;
                        return sheet;
                    }
                }
            }

            return sheet;
        }

        /// <summary>Tên bố trí hiện cho người dùng.</summary>
        public static string LayoutName(string layout) =>
            layout == RoomDeployLayouts.Row ? "Hàng ngang" : layout == RoomDeployLayouts.Grid ? "Lưới 2 cột" : "Quanh mặt bằng";

        /// <summary>Xếp hình theo <paramref name="layout"/> → khung bao + khổ.</summary>
        private static void Place(RoomDeployDrawing drawing, RoomDeploy deploy, string layout, double t, double scale)
        {
            drawing.Layout = layout;
            Arrange(drawing.Views, deploy, layout, t, scale);
            if (drawing.Views.Count > 0)
            {
                drawing.Min = new Vector2(drawing.Views.Min(v => v.PlacedMin.X), drawing.Views.Min(v => v.PlacedMin.Y));
                drawing.Max = new Vector2(drawing.Views.Max(v => v.PlacedMax.X), drawing.Views.Max(v => v.PlacedMax.Y));
            }

            drawing.Sheet = FitSheet(drawing, deploy, scale);
        }

        /// <summary>Khổ giấy: khổ chọn → kiểm tra vừa; tự chọn → khổ nhỏ nhất vừa (A4 → A0) theo hướng chọn.</summary>
        private static DeploySheet FitSheet(RoomDeployDrawing drawing, RoomDeploy deploy, double scale)
        {
            double w = drawing.Max.X - drawing.Min.X;
            double h = drawing.Max.Y - drawing.Min.Y;
            var sheet = new DeploySheet { Landscape = deploy.Landscape, Scale = scale, ContentWidth = w / scale, ContentHeight = h / scale };
            IEnumerable<string> papers = deploy.Paper.Length > 0 ? new[] { deploy.Paper } : SheetPapers.All;
            foreach (string paper in papers)
            {
                (Vector2 min, Vector2 max) = SheetFit.DrawingArea(paper, deploy.Landscape, scale);
                sheet.Paper = paper;
                if (max.X - min.X >= w && max.Y - min.Y >= h)
                {
                    sheet.Fits = true;
                    return sheet;
                }
            }

            // Khổ chọn không đủ → gợi ý khổ nhỏ nhất vừa (cùng hướng trước) để đặt khung bản vẽ không đè hình.
            foreach (bool landscape in new[] { deploy.Landscape, !deploy.Landscape })
            {
                foreach (string paper in SheetPapers.All)
                {
                    (Vector2 min, Vector2 max) = SheetFit.DrawingArea(paper, landscape, scale);
                    if (max.X - min.X >= w && max.Y - min.Y >= h)
                    {
                        sheet.SuggestedPaper = paper;
                        sheet.SuggestedLandscape = landscape;
                        return sheet;
                    }
                }
            }

            return sheet;
        }

        /// <summary>
        /// Hốc trên mặt bằng triển khai (spec walls/niche.md): polyline kín nét thấy (bậu hốc nhìn từ trên). Hình theo block nhóm / nền đối tác (nét tường chỉ xem trước): thêm
        /// vùng che miệng hốc + nét tường cắt quanh hốc thành nét thật — nền không có hốc. Hốc ra ngoài đường bao → bỏ.
        /// </summary>
        private static void AddNichePlan(RoomViewDrawing view, Wall wall, WallShape shape, Func<Vector2, Vector2> local, List<Vector2> clipPath, bool grouped)
        {
            if (shape.NicheOutlines.Count == 0)
            {
                return;
            }

            bool Inside(IEnumerable<Vector2> points) => clipPath.Count < 3 || points.All(p => PolygonClip.Contains(clipPath, p));
            WallLayout? layout = null;
            if (grouped)
            {
                try
                {
                    layout = new WallLayout(wall);
                }
                catch (ArgumentException)
                {
                    layout = null;
                }
            }

            foreach ((string id, List<Vector2> outline) in shape.NicheOutlines)
            {
                List<Vector2> seen = outline.Select(local).ToList();
                if (!Inside(seen))
                {
                    continue;
                }

                var source = new DeploySource(NicheSourceKind, id);
                if (layout != null && wall.Niches?.FirstOrDefault(h => h.Niche.Id == id) is WallNicheHost host)
                {
                    view.Masks.Add(new DeployMask(NicheRules.HostOutline(layout, host).Select(local), source)); // vừa khít hốc — không lòi ra ngoài mặt tường (18/12 lượt 6)
                    foreach (List<Vector2> cut in NicheRules.HostCutLines(layout, host))
                    {
                        var line = new DeployPolyline { Closed = false, Kind = DeployStroke.Cut, Source = new DeploySource(SolidKinds.Wall, wall.Id) };
                        line.Points.AddRange(cut.Select(local));
                        line.Bulges.AddRange(cut.Select(_ => 0.0));
                        view.Polylines.Add(line);
                    }
                }

                var polyline = new DeployPolyline { Closed = true, Kind = DeployStroke.Visible, Source = source };
                polyline.Points.AddRange(seen);
                polyline.Bulges.AddRange(seen.Select(_ => 0.0));
                view.Polylines.Add(polyline);
            }
        }

        // ---------- Mặt bằng (sinh từ dữ liệu, cắt theo khung chữ nhật — TK9) ----------

        private static RoomViewDrawing Plan(RoomDeployInput input, RoomAnalysis analysis, RoomDeploy deploy, IReadOnlyList<RoomDeployElevation> elevations, double t, double scale,
            string scaleText, string? templateId, string? templateName)
        {
            Room room = input.Room;
            bool main = templateId is null;
            var view = new RoomViewDrawing
            {
                Kind = main ? RoomViewDrawing.PlanKind : RoomViewDrawing.ScenarioKind,
                Key = main ? PlanViewKey : templateId!,
                ModelOrigin = analysis.Centroid,
                Title = main ? PlanTitle(room, deploy) : ((templateName ?? string.Empty).Trim().ToUpper(new CultureInfo("vi-VN")) + " " + RoomTitle(room, deploy)).Trim(),
            };
            Vector2 o = view.ModelOrigin;
            var u = new Vector2(Math.Cos(analysis.AxisAngle), Math.Sin(analysis.AxisAngle));
            Vector2 v = u.PerpendicularLeft();
            Func<Vector2, Vector2> local = p => p - o;
            Func<Vector2, (double A, double B)> ab = p => ((p - o).Dot(u), (p - o).Dot(v));
            Func<double, double, Vector2> fromAb = (a, b) => (u * a) + (v * b);

            // Đường bao cắt = nét đứt bao phòng của mặt bằng gốc (hình phòng nới ra mặt ngoài tường + "Cách tường", bo góc — mm giấy × tỷ lệ hình). Theo block nhóm (B4):
            // XCLIP các bản chèn; vẽ nét (tầng chưa đóng): nét cắt theo đường bao (24/11 — trước: khung chữ nhật nới 150), hatch theo khung bao của nó.
            bool groupedFurniture = input.GroupBlocks.Count > 0 || input.PartnerBase; // đồ đạc nằm trong block (VATDUNG / NEN_VATDUNG) — xref không chứa đồ của file tổng (X5)
            // Hình không có đồ (lát sàn, trần): xref chứa cả đồ + chữ + dim của đối tác, không tắt riêng được → vẽ nét từ dữ liệu tường / cửa / cột như phòng tool vẽ (02/12).
            bool furniture = main || !((templateName ?? string.Empty).ToLowerInvariant() is string lower && (lower.Contains("lát") || lower.Contains("trần")));
            bool xrefs = input.Xrefs.Count > 0 && furniture;
            bool grouped = groupedFurniture || xrefs; // nền đối tác (27/11), xref (X5): bản chèn cắt theo đường bao, như block nhóm
            double spacing = LayerSpacingPaper * scale;
            DeployMarkup markup = deploy.Markup ?? new DeployMarkup();
            // Mỗi cạnh cách đều mặt ngoài ĐÚNG tường giáp cạnh đó (27/11 — trước: mọi cạnh nới bằng tường dày nhất). Đa giác cục bộ = toạ độ lưới − o.
            DeployWallFaces faces = WallFaces(input, p => p + o); // + mặt ngoài cột (nền đối tác: OutlineWalls; mô hình / xref: khối cột — 06/12)
            DeployPolyline boundary = DeployMarkupRules.Boundary(analysis.Points.Select(local).ToList(), input.WallMargin, markup.OffsetPaper * scale, markup.RadiusPaper * scale, faces);
            boundary.Kind = DeployStroke.Frame;
            List<Vector2> clipPath = DeployMarkupRules.Flatten(boundary, scale * 0.05);
            if (grouped)
            {
                view.Clip = boundary;
            }

            List<(double A, double B)> clipAb = clipPath.Select(p => (p.Dot(u), p.Dot(v))).ToList();
            double a0 = clipAb.Min(p => p.A);
            double a1 = clipAb.Max(p => p.A);
            double b0 = clipAb.Min(p => p.B);
            double b1 = clipAb.Max(p => p.B);
            List<Vector2> ClipPoly(IEnumerable<Vector2> polygonLocal)
            {
                List<Vector2> inAb = polygonLocal.Select(p => new Vector2(p.Dot(u), p.Dot(v))).ToList();
                return PolygonClip.ToRect(inAb, a0, b0, a1, b1).Select(q => fromAb(q.X, q.Y)).ToList();
            }

            void AddSeg(Segment2 segLocal, DeployStroke kind, DeploySource source)
            {
                var s = new Segment2(new Vector2(segLocal.Start.Dot(u), segLocal.Start.Dot(v)), new Vector2(segLocal.End.Dot(u), segLocal.End.Dot(v)));
                if (!(PolygonClip.Segment(s, a0, b0, a1, b1, 0.5) is Segment2 c))
                {
                    return;
                }

                var inBox = new Segment2(fromAb(c.Start.X, c.Start.Y), fromAb(c.End.X, c.End.Y));
                if (grouped)
                {
                    view.Lines.Add(new DeployLine(inBox, kind, source, previewOnly: true)); // xem trước — XCLIP lo phần cắt
                    return;
                }

                foreach (Segment2 piece in PolygonClip.SegmentInPolygon(inBox, clipPath, 0.5))
                {
                    view.Lines.Add(new DeployLine(piece, kind, source));
                }
            }

            void AddPolyline(IReadOnlyList<Vector2> points, bool closed, DeployStroke kind, DeploySource source)
            {
                foreach (Segment2 seg in Polyline2.Segments(points.Select(local).ToList(), closed))
                {
                    AddSeg(seg, kind, source);
                }
            }

            bool walls = true;
            bool columns = true;

            // Tường: hai mép (nét cắt), trát (mảnh), hatch theo vật liệu, ký hiệu cửa.
            var obstacles = new List<IReadOnlyList<Vector2>>();
            int drawnWalls = 0;
            foreach (Wall wall in input.Walls.Where(w => SameLevel(room, w)))
            {
                WallShape shape;
                try
                {
                    shape = WallGeometry.Compute(wall, input.SymbolOf);
                }
                catch (ArgumentException)
                {
                    continue;
                }

                var source = new DeploySource(SolidKinds.Wall, wall.Id);
                int before = view.Lines.Count;
                foreach (WallPiece piece in shape.LeftEdgePieces.Concat(shape.RightEdgePieces))
                {
                    AddPolyline(piece.Points, piece.Closed, DeployStroke.Cut, source);
                }

                foreach (WallPiece piece in shape.LeftFinishPieces.Concat(shape.RightFinishPieces))
                {
                    AddPolyline(piece.Points, piece.Closed, DeployStroke.Thin, source);
                }

                foreach (Segment2 seg in shape.Jambs.Concat(shape.EndCaps))
                {
                    AddSeg(new Segment2(local(seg.Start), local(seg.End)), DeployStroke.Cut, source);
                }

                foreach ((Segment2 seg, bool _) in shape.FinishCaps)
                {
                    AddSeg(new Segment2(local(seg.Start), local(seg.End)), DeployStroke.Thin, source);
                }

                if (view.Lines.Count == before)
                {
                    continue; // tường ngoài khung
                }

                drawnWalls++;
                AddNichePlan(view, wall, shape, local, clipPath, grouped);
                if (walls && wall.Hatch && Material(input, wall.MaterialId) is MaterialDefinition material && material.HasHatch)
                {
                    foreach (IReadOnlyList<IReadOnlyList<Vector2>> region in shape.HatchRegions)
                    {
                        var hatch = new DeployHatch
                        {
                            MaterialId = material.Id, Pattern = material.Hatch, Scale = material.HatchScale, PaperSpacing = material.HatchSpacing, Angle = material.HatchAngleRadians,
                            Source = source, PreviewOnly = grouped,
                        };
                        foreach (IReadOnlyList<Vector2> loop in region)
                        {
                            List<Vector2> clipped = ClipPoly(loop.Select(local));
                            if (clipped.Count >= 3)
                            {
                                hatch.Loops.Add(clipped);
                            }
                        }

                        if (hatch.Loops.Count > 0)
                        {
                            view.Hatches.Add(hatch);
                        }
                    }
                }

                foreach (OpeningSymbol symbol in shape.Symbols)
                {
                    var opening = new DeploySource("opening", symbol.OpeningId);
                    var box = new List<Vector2>();
                    foreach (Segment2 seg in symbol.Lines)
                    {
                        AddSeg(new Segment2(local(seg.Start), local(seg.End)), DeployStroke.Visible, opening);
                        box.Add(local(seg.Start));
                        box.Add(local(seg.End));
                    }

                    foreach (ArcData arc in symbol.Arcs)
                    {
                        List<Vector2> pts = Tessellate(local(arc.Center), arc.Radius, arc.StartAngle, arc.EndAngle);
                        foreach (Segment2 seg in Polyline2.Segments(pts, false))
                        {
                            AddSeg(seg, DeployStroke.Thin, opening);
                        }

                        box.AddRange(pts);
                    }

                    if (box.Count > 1)
                    {
                        obstacles.Add(Hull(box));
                    }
                }
            }

            // Phòng chưa có tường (polyline): biên phòng làm nét bao.
            if (drawnWalls == 0)
            {
                var outline = new DeployPolyline { Closed = true, Kind = DeployStroke.Outline, Source = new DeploySource("room", room.Id) };
                outline.Points.AddRange(analysis.Points.Select(local));
                outline.Bulges.AddRange(analysis.Points.Select(_ => 0.0));
                view.Polylines.Add(outline);
            }

            // Cột ở cao cắt mặt bằng: hatch bê tông + nét cắt.
            double cut = room.FloorElevation + PlanCutHeight;
            if (columns)
            {
                foreach (SectionSolid solid in input.Solids.Where(s => s.Kind == SolidKinds.Column && s.Bottom <= cut && s.Top >= cut))
                {
                    List<Vector2> clipped = ClipPoly(solid.Footprint.Select(local));
                    if (clipped.Count < 3)
                    {
                        continue;
                    }

                    // Cột nền đối tác (28/11 — "mất hatch cột"): nền chỉ có tô của đối tác (không chắc hiện sau XCLIP / trên nền tối) → hatch bê tông của tool vẽ THẬT, chỉ cột chạm
                    // đường bao phòng (phòng chữ L: cột ở hốc ngoài phòng không vẽ).
                    bool partnerColumn = input.PartnerBase && IsPartnerColumn(solid);
                    if (partnerColumn && !clipped.Any(p => PolygonClip.Contains(clipPath, p)) && !PolygonClip.Contains(clipPath, Polyline2.Centroid(clipped)))
                    {
                        continue;
                    }

                    var source = new DeploySource(SolidKinds.Column, solid.SourceId);
                    DeployHatch concrete = ConcreteHatch(input, clipped, source);
                    concrete.PreviewOnly = grouped; // nền đối tác: tô cột nằm TRONG block nền (28/11 — "hatch cột lại nằm ngoài block"); hatch tool chỉ xem trước
                    view.Hatches.Add(concrete);
                    AddPolyline(solid.Footprint, true, DeployStroke.Cut, source);
                    obstacles.Add(clipped);
                }
            }

            // Đồ nội thất trong khung: chèn lại block gốc; vết để xem trước + né tag.
            if (furniture)
            {
                foreach (DeployFurniture item in input.Furniture)
                {
                    List<Vector2> footprint = item.Footprint.Select(local).ToList();
                    if (footprint.Count < 3)
                    {
                        continue;
                    }

                    Vector2 c = Polyline2.Centroid(footprint);
                    (double ca, double cb) = (c.Dot(u), c.Dot(v));
                    if (ca < a0 || ca > a1 || cb < b0 || cb > b1 || !PolygonClip.Contains(clipPath, c))
                    {
                        continue; // tâm ngoài đường bao (phòng chữ L, góc bo) — không chèn
                    }

                    if (!groupedFurniture)
                    {
                        view.Blocks.Add(new DeployBlock
                        {
                            Source = new DeploySource("furniture", item.Id),
                            Position = local(item.Position),
                            Rotation = item.Rotation,
                            ScaleX = item.ScaleX,
                            ScaleY = item.ScaleY,
                        });
                    }

                    view.Footprints.Add(footprint);
                    obstacles.Add(footprint);
                }
            }

            // Cạnh phòng (tô sáng khi chọn mặt cắt).
            foreach (RoomEdge edge in analysis.Edges)
            {
                view.EdgeSegments[edge.Index] = new Segment2(local(edge.Start), local(edge.End));
            }

            // Khung phần hình = khung cắt.
            Vector2[] rect = { fromAb(a0, b0), fromAb(a1, b0), fromAb(a1, b1), fromAb(a0, b1) };
            view.BodyMin = new Vector2(rect.Min(p => p.X), rect.Min(p => p.Y));
            view.BodyMax = new Vector2(rect.Max(p => p.X), rect.Max(p => p.Y));
            // Viền bao toàn hình (TK11) KHÔNG dùng cho mặt bằng phòng nữa (người dùng 24/11): viền = nét đứt tại đường bao cắt, dim + bóng ở NGOÀI viền.

            // Tag phòng + ký hiệu mặt cắt diện tường: né đồ / cửa / cột, không chồng nhau (TK9).
            List<Vector2> roomLocal = analysis.Points.Select(local).ToList();
            if (main || deploy.ShowLevels)
            {
                PlaceRoomTag(view, room, roomLocal, obstacles, t, main && deploy.ShowLevels, deploy, scale); // ẩn riêng hình (R3): trong PlaceRoomTag
            }

            if (main)
            {
                PlaceElevationMarker(view, elevations, roomLocal, obstacles, scale, DeployMarkupRules.AxisOf(analysis.Points), input.ElevItem,
                    input.CutPoint is Vector2 cutAt ? local(cutAt) : (Vector2?)null); // đã dời (ở mặt bằng gốc hay ở đây) → CÙNG chỗ thật với đường cắt
            }

            // Block nhóm (B4): chèn nhóm theo loại hình — Tường luôn, Hệ trục khi có lưới, Vật dụng khi hình có đồ.
            if (grouped)
            {
                foreach (string group in new[] { GroupBlockGroups.Walls, GroupBlockGroups.Grid, GroupBlockGroups.Furniture })
                {
                    bool wanted = group == GroupBlockGroups.Walls || (group == GroupBlockGroups.Grid && input.Grid != null) || (group == GroupBlockGroups.Furniture && furniture);
                    if (wanted && input.GroupBlocks.Contains(group))
                    {
                        view.Groups.Add(group);
                    }
                }

                foreach (string xref in xrefs ? input.Xrefs.Distinct(StringComparer.OrdinalIgnoreCase) : Enumerable.Empty<string>())
                {
                    view.Groups.Add(GroupBlockGroups.Xref(xref)); // X5: tường / cửa / cột / trục trong xref đã chuẩn hóa
                }

                if (input.PartnerBase)
                {
                    view.Groups.Add(GroupBlockGroups.PartnerBase); // nét đối tác: tường + cột + cửa (C1a)
                    if (furniture)
                    {
                        view.Groups.Add(GroupBlockGroups.PartnerFurniture); // đồ đạc block riêng, như VATDUNG của mô hình
                    }
                }
            }

            // Thứ tự từ tường ra (ADR-0022 câu 5, người dùng nhắc lại 24/11): viền (đường bao) → hàng dim 1 cách 1d → mỗi hàng +1d → đầu nét trục cách hàng ngoài cùng ½d (24/11) → bóng.
            // d = 7 mm giấy. Hàng: chi tiết → trục → tổng (quy tắc dim tự động 24/10); 2 trục → chỉ 2 hàng. Đủ 4 phía (25/11); bóng trục ở dưới + trái.
            (int bottomRows, int leftRows, int topRows, int rightRows) = (0, 0, 0, 0);
            if (deploy.ShowDims && main)
            {
                (List<double> axisU, List<double> axisV) = AxisStations(input.Grid, u, v, o, a0, b0, a1, b1, clipPath);
                (bottomRows, leftRows, topRows, rightRows) = PlanDims(view, input, analysis, u, v, o, a0, b0, a1, b1, spacing, spacing, t, axisU, axisV);
            }

            // Trục: bóng ngoài hàng dim. Block nhóm: nét trục trong đường bao nằm trong block TRUC — chỉ vẽ đoạn từ đường bao ra; vẽ nét: cả trục trong khung.
            if (input.Grid != null)
            {
                // Đầu nét trục cách hàng dim ngoài cùng ½ khoảng hàng (người dùng 24/11 — như dim tự động BubbleGap 0,5 × dimspace); không dim → ½ khoảng từ viền.
                PlanAxes(view, input.Grid, u, v, o, a0, b0, a1, b1, spacing * (bottomRows + 0.5), spacing * (leftRows + 0.5), scale, clipPath, grouped,
                    topRows > 0 ? spacing * (topRows + 0.5) : 0, rightRows > 0 ? spacing * (rightRows + 0.5) : 0);
            }

            // Viền (24/11): ĐÚNG đường bao cắt, nét y hệt nét đứt bao phòng mặt bằng gốc (layer, kiểu nét, màu, bo góc, cách tường) — chỉ độ dày + khoảng hở nét đổi theo
            // tỷ lệ hình. Nét đứt gốc đang ẩn → viền cũng ẩn.
            if (!markup.BoxHidden)
            {
                view.Polylines.Add(Border(boundary, markup.Line, scale, input.MarkupScale));
            }

            if (deploy.ShowTitles)
            {
                view.TitleBlock = TitleBelow(view, view.Title, scaleText, t);
            }

            AddFinishRunLines(view, input, analysis, deploy, local);
            bool ceilingPlan = !main && input.CeilingPlanIds.Contains(templateId!);
            AddCeilingLines(view, input, analysis, deploy, local, t, ceilingPlan);
            AddMoldingLines(view, input, deploy, local, ceilingPlan);
            AssignRoles(view);
            RemoveDuplicateLines(view); // không nét trùng (28/11 — quy chuẩn chung)
            Measure(view, t);
            return view;
        }

        /// <summary>
        /// Nét len / phào SỬA ĐƯỢC trên mặt bằng (spec deploy-components "Len / phào tùy chỉnh" — người dùng chốt 5 câu 28/11): bật ở panel viền của hình (mặc định ẩn) → polyline
        /// liền theo đoạn phủ (len cắt ở cửa đi, cửa sổ không cắt), lệch vào trong mặt hoàn thiện 10 / 20 mm, layer len / phào. Người dùng BREAK / TRIM / grip / vẽ thêm → đồng bộ
        /// đọc lại (<see cref="FinishRuns.FromLines"/>).
        /// </summary>
        private static void AddFinishRunLines(RoomViewDrawing view, RoomDeployInput input, RoomAnalysis analysis, RoomDeploy deploy, Func<Vector2, Vector2> local)
        {
            Room room = input.Room;
            // Len: chỉ còn len vẽ bằng nút Len tường (spec skirting.md câu 5, người dùng chốt 21/12 — "thay hẳn cách cũ"), nét len cũ không vẽ nữa.
            bool cornice = deploy.PartShown(view.Key, CorniceLinePart) && room.CorniceHeight > 0 && !room.NoCeiling && !HasCeilingMoldings(input); // có chỉ trần Phòng → chỉ thay phào (20/12)
            if (!cornice)
            {
                return;
            }

            List<Segment2> finishLines = FinishLines(input);
            List<Vector2> ccw = FinishRuns.CounterClockwise(analysis.Points);
            List<Segment2> edges = Polyline2.Segments(ccw, true);
            double Inset(int i) => FinishInset(finishLines, edges[i].PointAt(0.5), edges[i].Direction.PerpendicularLeft());
            void Add(List<RoomRun>? runs, bool cutDoors, double offset, string role)
            {
                foreach ((List<Vector2> points, bool closed) in FinishRuns.Polylines(ccw, FinishRuns.Covered(ccw, runs, cutDoors ? input.Openings : null), Inset, offset))
                {
                    var shape = new DeployPolyline { Closed = closed, Kind = DeployStroke.Thin, Source = new DeploySource(DeployParts.WallFinish, room.Id), Role = role };
                    shape.Points.AddRange(points.Select(local));
                    shape.Bulges.AddRange(points.Select(_ => 0.0));
                    view.Polylines.Add(shape);
                }
            }

            Add(room.CorniceRuns, false, FinishRuns.CorniceOffset, DeployLayers.Cornice);
        }

        /// <summary>Bộ có chỉ trần Phòng (không tính len — len ở chân tường, không thay phào).</summary>
        private static bool HasCeilingMoldings(RoomDeployInput input) => input.Moldings.Any(m => !m.Molding.IsFloor);

        /// <summary>
        /// Chỉ trần Phòng trên mặt bằng triển khai (CT3, spec interior/ceiling-molding.md): mép + gân như chỉ trong mô hình, layer Phào — hiện cùng nét trần (mặt bằng trần luôn hiện,
        /// mặt bằng khác bật mắt "Nét trần" ở panel viền).
        /// </summary>
        private static void AddMoldingLines(RoomViewDrawing view, RoomDeployInput input, RoomDeploy deploy, Func<Vector2, Vector2> local, bool ceilingPlan)
        {
            if (input.Moldings.Count == 0 || !CeilingLinesShown(deploy, view.Key, ceilingPlan))
            {
                return;
            }

            foreach (DeployMolding item in input.Moldings)
            {
                var source = new DeploySource(DeployMoldingRules.SourceKind, item.Id);
                foreach (MoldingLine line in DeployMoldingRules.PlanLines(item).Where(l => l.Points.Count >= 2))
                {
                    var shape = new DeployPolyline { Closed = line.Closed, Kind = DeployStroke.Thin, Source = source, Role = DeployLayers.Cornice };
                    shape.Points.AddRange(line.Points.Select(local));
                    shape.Bulges.AddRange(line.Points.Select(_ => 0.0));
                    view.Polylines.Add(shape);
                }
            }
        }

        /// <summary>
        /// Nét trần nâng cao trên mặt bằng (spec deploy-components "Trần nâng cao" — người dùng chốt 5 câu 29/11): mặt bằng trần LUÔN hiện, mặt bằng khác bật bằng mắt "Nét trần" ở
        /// panel viền. Vùng giật cấp = polyline kín (layer giật cấp), gờ hắt LED = nét khuất lùi ½ rộng hắt trong mép vùng, khe rèm = polyline theo đoạn khe (lùi mặt hoàn thiện +
        /// rộng khe, layer khe rèm), khe LED = nét người dùng vẽ (mép gờ, layer LED) + dải LED nét khuất phía trong máng, chữ cao trần giữa từng vùng + phần rìa. Người dùng sửa polyline bằng lệnh CAD →
        /// đồng bộ đọc lại vào phòng (<see cref="CeilingRules.FromPolygons"/>, <see cref="FinishRuns.FromLines"/>).
        /// </summary>
        private static void AddCeilingLines(RoomViewDrawing view, RoomDeployInput input, RoomAnalysis analysis, RoomDeploy deploy, Func<Vector2, Vector2> local, double t,
            bool ceilingPlan)
        {
            Room room = input.Room;
            if (room.NoCeiling || !CeilingLinesShown(deploy, view.Key, ceilingPlan))
            {
                return;
            }

            var source = new DeploySource(DeployParts.CeilingPlan, room.Id);
            void Add(IEnumerable<Vector2> points, bool closed, DeployStroke kind, string role)
            {
                var shape = new DeployPolyline { Closed = closed, Kind = kind, Source = source, Role = role };
                // Vẽ bằng cung / đường tròn của CAD (dữ liệu lưu dây cung) → nhận lại cung thật (ArcFit) để polyline vẽ ra vẫn tròn.
                foreach (BulgePoint vertex in ArcFit.Compress(points.Select(local).ToList(), closed))
                {
                    shape.Points.Add(vertex.Point);
                    shape.Bulges.Add(vertex.Bulge);
                }

                if (shape.Points.Count >= 2)
                {
                    view.Polylines.Add(shape);
                }
            }

            List<Vector2> ccw = FinishRuns.CounterClockwise(analysis.Points);
            Func<int, double> insets = FinishInsets(input, ccw);
            double coveWidth = CeilingRules.CoveWidth(room);
            foreach (CeilingZone zone in room.CeilingZones ?? new List<CeilingZone>())
            {
                if (zone.Points.Count < 3)
                {
                    continue;
                }

                Add(zone.Points, true, DeployStroke.Thin, DeployLayers.CeilingStep);
                if (zone.Cove && zone.Raise > CeilingRules.ParentRaise(room, zone) + 0.5 && CeilingRules.Inset(zone.Points, coveWidth / 2) is List<Vector2> led)
                {
                    Add(led, true, DeployStroke.Hidden, string.Empty); // dải LED nằm khuất trong gờ hắt — nét khuất (không đọc lại)
                }
            }

            if (room.CurtainRuns != null && room.CurtainRuns.Count > 0)
            {
                foreach ((List<Vector2> points, bool closed) in FinishRuns.Polylines(ccw, FinishRuns.Covered(ccw, room.CurtainRuns, null), insets, CeilingRules.CurtainWidth(room)))
                {
                    Add(points, closed, DeployStroke.Thin, DeployLayers.CeilingCurtain);
                }
            }

            foreach (CeilingLine slot in room.CurtainSlots ?? new List<CeilingLine>())
            {
                Add(slot.Points, true, DeployStroke.Thin, DeployLayers.CeilingCurtain); // khe rèm vẽ tay: khung kín
            }

            foreach (CeilingLine line in room.LedLines ?? new List<CeilingLine>())
            {
                IReadOnlyList<Vector2> path = line.Points;
                bool loop = path.Count > 3 && path[0].DistanceTo(path[path.Count - 1]) < 1e-3;
                Add(loop ? path.Take(path.Count - 1) : path, loop, DeployStroke.Thin, DeployLayers.CeilingLed); // nét người dùng vẽ = mép gờ (sửa được)
            }

            foreach (LedCove cove in CeilingRules.LedCoves(room, insets))
            {
                foreach ((List<Vector2> points, bool closed) in CeilingRules.LedStrips(cove, CeilingRules.LedWidth(room) / 2))
                {
                    Add(points, closed, DeployStroke.Hidden, string.Empty); // dải LED khuất trong máng, như gờ hắt (không đọc lại)
                }
            }

            // Chữ cao trần (so với sàn hoàn thiện): từng vùng + phần rìa. Chỉ khi có phần trần nâng cao hoặc là mặt bằng trần.
            if (!ceilingPlan && !CeilingRules.HasFeatures(room))
            {
                return;
            }

            double height = t * 0.8;
            foreach (CeilingZone zone in (room.CeilingZones ?? new List<CeilingZone>()).Where(z => z.Points.Count >= 3))
            {
                view.Texts.Add(new DeployText(ProjectRules.FormatCos(room.CeilingHeight + zone.Raise), local(CeilingRules.LabelPoint(zone)), height) { Source = source });
            }

            if (CeilingRules.RimLabelPoint(room, insets, Math.Max(250, height * 3)) is Vector2 rim)
            {
                view.Texts.Add(new DeployText(ProjectRules.FormatCos(room.CeilingHeight), local(rim), height) { Source = source });
            }
        }

        /// <summary>Nét trần nâng cao đang hiện ở hình: mặt bằng trần mặc định HIỆN (có khóa = đã ẩn), mặt bằng khác mặc định ẨN (có khóa = đã bật).</summary>
        public static bool CeilingLinesShown(RoomDeploy deploy, string view, bool ceilingPlan) =>
            ceilingPlan ? !deploy.PartHidden(view, CeilingLinePart) : deploy.PartShown(view, CeilingLinePart);

        /// <summary>Độ lệch mặt hoàn thiện (vữa) vào trong của từng cạnh phòng CCW — dùng chung vẽ + đọc lại nét len / phào.</summary>
        public static Func<int, double> FinishInsets(RoomDeployInput input, IReadOnlyList<Vector2> roomCcw)
        {
            List<Segment2> finishLines = FinishLines(input);
            List<Segment2> edges = Polyline2.Segments(roomCcw.ToList(), true);
            return i => i >= 0 && i < edges.Count ? FinishInset(finishLines, edges[i].PointAt(0.5), edges[i].Direction.PerpendicularLeft()) : 0;
        }

        private static void PlaceRoomTag(RoomViewDrawing view, Room room, List<Vector2> roomLocal, List<IReadOnlyList<Vector2>> obstacles, double t, bool level,
            RoomDeploy deploy, double scale)
        {
            var source = new DeploySource("room", room.Id);
            bool showTag = !deploy.PartHidden(view.Key, RoomDeployRules.TagPart); // nút mắt trên mini panel viền / khung của hình (R3)
            level = level && !deploy.PartHidden(view.Key, RoomDeployRules.LevelPart);
            (double width, double height) = showTag ? RoomTagSize(room, t) : (0.0, 0.0);
            if (!showTag && !level)
            {
                return;
            }

            // Cos mặt bằng (R2, người dùng 25/11: "dưới tên phòng căn giữa là kí hiệu cote mặt bằng"): ký hiệu cos chung (mẫu tròn chia 4, mini panel cos) căn giữa dưới tag,
            // cách tag 0,6 × cỡ chữ. Tìm chỗ trống cho CẢ cụm tag + cos.
            DeploySymbol? mark = level && !room.TagHideLevel ? PlanLevelMark(view.Key, room, deploy, scale) : null; // nút mắt Cos của phòng — Đồng bộ
            (Vector2 markMin, Vector2 markMax) = mark?.ScaledBounds() ?? (Vector2.Zero, Vector2.Zero);
            double gap = t * InteriorObjects.LineGap;
            double markHeight = mark is null ? 0 : markMax.Y - markMin.Y;
            double groupWidth = Math.Max(width, markMax.X - markMin.X);
            double groupHeight = height + (mark is null ? 0 : (showTag ? gap : 0) + markHeight);
            if (!(groupHeight > 0))
            {
                return;
            }

            Vector2 center = LabelPlacement.Find(roomLocal, groupWidth, groupHeight, obstacles, RoomGeometry.LabelPoint(roomLocal));
            Vector2 at = center + new Vector2(0, (groupHeight - height) / 2);
            if (showTag)
            {
                view.Symbols.Add(RoomTagSymbol(at, room, t, level, source));
            }
            else
            {
                gap = 0; // không có tag: cos ngay chỗ tag
            }

            if (mark != null)
            {
                view.Symbols.Add(PlanLevelMark(view.Key, room, deploy, scale, LevelMarkTemplates.UnderTag(mark, at, height, gap))!);
            }

            Vector2 hw = new Vector2(groupWidth / 2, groupHeight / 2);
            obstacles.Add(new[] { center - hw, center + new Vector2(hw.X, -hw.Y), center + hw, center + new Vector2(-hw.X, hw.Y) });
        }

        /// <summary>
        /// Ký hiệu cos mặt bằng của phòng (cos sàn hoàn thiện) tại <paramref name="at"/> — thiết lập mini panel cos (<see cref="LevelMarkRules.Plan"/>: mẫu chung "*mb", mặc định tròn chia 4;
        /// tên dưới vạch mặc định trống — cos dưới tên phòng, không lặp tên tầng).
        /// </summary>
        private static DeploySymbol? PlanLevelMark(string viewKey, Room room, RoomDeploy deploy, double scale, Vector2 at = default)
        {
            double elevation = room.FloorElevation;
            LevelMarkLook look = LevelMarkRules.Resolve(deploy.LevelMarks, viewKey, LevelMarkRules.Plan, elevation, ProjectRules.FormatCos(elevation), string.Empty);
            DeploySymbol mark = LevelMarkTemplates.Build(look.Template, at, look.Cos, look.Name, look.ShowName, LevelMarkRules.LeftSide(deploy.LevelMarks, viewKey,
                LevelMarkRules.Plan), scale);
            mark.Source = new DeploySource(DeploySymbolKinds.Level, LevelMarkRules.Plan); // bấm → mini panel cos
            return mark;
        }

        /// <summary>Khối chữ tag phòng (rộng, cao) — theo cùng bố cục với tag trên mặt bằng gốc (dòng ẩn vẫn giữ chỗ — bật lại không phải xếp lại).</summary>
        private static (double Width, double Height) RoomTagSize(Room room, double t) => InteriorObjects.TagSize(room, t);

        /// <summary>
        /// Tag phòng GIỐNG HỆT tag trên mặt bằng gốc (người dùng 24/11: "kí hiệu giữa các bảng vẽ trước mắt phải được đồng bộ giống nhau"): cùng thuộc tính TEN_PHONG (đậm) /
        /// DIEN_TICH (tag v2 25/11 — cos mặt bằng là ký hiệu riêng), cùng chữ (<see cref="RoomRules.TagLines"/>), cùng bố cục (<see cref="InteriorObjects.TagLayout"/>) — chỉ cỡ chữ <paramref name="t"/> theo tỷ lệ hình. Không
        /// <paramref name="level"/> → dòng cos để trống. Tâm khối chữ tại <paramref name="at"/>.
        /// </summary>
        public static DeploySymbol RoomTagSymbol(Vector2 at, Room room, double t, bool level, DeploySource source)
        {
            if (room is null)
            {
                throw new ArgumentNullException(nameof(room));
            }

            var symbol = new DeploySymbol(DeploySymbolKinds.RoomTag, at) { Source = source };
            Dictionary<string, string> values = InteriorObjects.RoomValues(room);
            if (!level)
            {
                values[RoomAttributeTags.Level] = string.Empty;
            }

            List<(double OffsetY, double Height)> layout = InteriorObjects.TagLayout(t, RoomAttributeTags.Visible.Count);
            IReadOnlyCollection<string> hidden = RoomAttributeTags.HiddenLines(room); // nút mắt mini panel phòng — Đồng bộ mọi hình (spec câu 23)
            for (int i = 0; i < RoomAttributeTags.Visible.Count && i < layout.Count; i++)
            {
                (string tag, string prompt) = RoomAttributeTags.Visible[i];
                symbol.Attributes.Add(new DeployAttribute(tag, prompt, values.TryGetValue(tag, out string? value) ? value : string.Empty, new Vector2(0, layout[i].OffsetY),
                    layout[i].Height, widthFactor: InteriorObjects.WidthFactor, textStyle: RoomAttributeTags.StyleOf(tag))
                {
                    Invisible = hidden.Contains(tag),
                });
            }

            return symbol;
        }

        /// <summary>
        /// Ký hiệu hướng nhìn GIỐNG HỆT ký hiệu trên mặt bằng gốc (người dùng 24/11): cùng block hình thoi 4 ô (<see cref="DeployMarkupRules.ElevationSymbol"/>) hoặc ký hiệu tự vẽ
        /// của bộ (<paramref name="item"/>), cùng chữ 4 ô, xoay theo phương phòng — cỡ theo tỷ lệ hình. Đặt chỗ trống (không trùng tag / đồ).
        /// </summary>
        private static void PlaceElevationMarker(RoomViewDrawing view, IReadOnlyList<RoomDeployElevation> elevations, List<Vector2> roomLocal,
            List<IReadOnlyList<Vector2>> obstacles, double scale, double axis, DeploySymbolItem? item, Vector2? pinned)
        {
            string[] slots = DeployMarkupRules.SlotTexts(DeployMarkupRules.Slots(elevations, 0, axis));
            if (slots.All(x => x.Length == 0))
            {
                return;
            }

            double size = DeployMarkupRules.ElevationSymbolSize(item, scale);
            Vector2 c = pinned ?? LabelPlacement.Find(roomLocal, size, size, obstacles, RoomGeometry.LabelPoint(roomLocal));
            DeploySymbol symbol = item is DeploySymbolItem custom
                ? DeployMarkupRules.CustomSymbol(DeploySymbolKinds.Elevation, DeployMarkupRules.ElevId, c, custom, slots, scale, axis)
                : DeployMarkupRules.ElevationSymbol(c, slots, scale, axis);
            // Cùng nguồn với ký hiệu mặt bằng gốc → bấm vào mở CÙNG mini panel, Tab tới mặt cắt, sửa chữ = đổi tên mặt cắt (AGENTS.md mục 31). Thẻ hình = "plan" — bộ đọc ngược
            // chỗ ký hiệu mặt bằng gốc chỉ lấy hình "markup".
            symbol.Source = new DeploySource(DeployMarkupRules.SourceKind, DeployMarkupRules.ElevId);
            view.Symbols.Add(symbol);
            obstacles.Add(new[] { c + new Vector2(-size / 2, -size / 2), c + new Vector2(size / 2, -size / 2), c + new Vector2(size / 2, size / 2), c + new Vector2(-size / 2, size / 2) });
        }

        /// <summary>
        /// Dim ĐỦ 4 PHÍA (người dùng 25/11: "cả mặt bằng và mặt cắt đều có dim đủ 4 hướng xung quanh"): mỗi phía chi tiết (dày tường tới mặt vữa · thông thủy · cửa trên cạnh phía
        /// đó) → trục → tổng; hàng đầu cách khung <paramref name="gap"/>, các hàng cách nhau <paramref name="spacing"/>. Trả số hàng mỗi phía (dưới, trái, trên, phải).
        /// </summary>
        private static (int Bottom, int Left, int Top, int Right) PlanDims(RoomViewDrawing view, RoomDeployInput input, RoomAnalysis analysis, Vector2 u, Vector2 v, Vector2 o,
            double a0, double b0, double a1, double b1, double gap, double spacing, double t, IReadOnlyList<double> axisU, IReadOnlyList<double> axisV)
        {
            List<(double A, double B)> roomAb = analysis.Points.Select(p => ((p - o).Dot(u), (p - o).Dot(v))).ToList();
            double ra0 = roomAb.Min(p => p.A);
            double ra1 = roomAb.Max(p => p.A);
            double rb0 = roomAb.Min(p => p.B);
            double rb1 = roomAb.Max(p => p.B);
            List<Polyline2Shape> shapes = WallLines(input);
            List<Segment2> finishes = FinishLines(input);

            // Theo u (dưới / trên): dày tường trái / phải + cửa trên cạnh phía đó. Tường có lớp vữa → dim tới MẶT LỚP VỮA, không tới lõi (người dùng 24/11): mép trong = biên
            // phòng (mặt lõi) lùi vào phòng đúng bề dày vữa; mép ngoài = nét ngoài cùng (vữa ngoài nếu có).
            double leftOuter = ra0 - LayerDepth(shapes, o + (u * ra0) + (v * ((rb0 + rb1) / 2)), -u);
            double rightOuter = ra1 + LayerDepth(shapes, o + (u * ra1) + (v * ((rb0 + rb1) / 2)), u);
            double leftInner = ra0 + FinishInset(finishes, o + (u * ra0) + (v * ((rb0 + rb1) / 2)), u);
            double rightInner = ra1 - FinishInset(finishes, o + (u * ra1) + (v * ((rb0 + rb1) / 2)), -u);
            var structureU = new List<double> { leftOuter, leftInner, rightInner, rightOuter };

            // Theo v (trái / phải).
            double bottomOuter = rb0 - LayerDepth(shapes, o + (v * rb0) + (u * ((ra0 + ra1) / 2)), -v);
            double topOuter = rb1 + LayerDepth(shapes, o + (v * rb1) + (u * ((ra0 + ra1) / 2)), v);
            double bottomInner = rb0 + FinishInset(finishes, o + (v * rb0) + (u * ((ra0 + ra1) / 2)), v);
            double topInner = rb1 - FinishInset(finishes, o + (v * rb1) + (u * ((ra0 + ra1) / 2)), -v);
            var structureV = new List<double> { bottomOuter, bottomInner, topInner, topOuter };

            // Hàng chi tiết trong cùng (người dùng 04/12: "dim nét tường, thấy, cửa … ưu tiên dim hướng gần hơn"; hỏi 1 câu → "Hàng ngoài viền"): MỌI cửa và MỌI mép tường gấp
            // khúc của phòng (phòng chữ L, cột nhô…) chiếu ra hàng ngoài viền ở phía GẦN nó hơn — không chỉ cửa trên cạnh ngoài cùng. Mép tường = mặt hoàn thiện (mặt vữa).
            List<(double Station, double Across)> jogsU = PlanJogs(analysis.Points, finishes, o, u, v);
            List<(double Station, double Across)> jogsV = PlanJogs(analysis.Points, finishes, o, v, u);
            List<double> Stations(List<double> structure, Vector2 along, Vector2 across, List<(double Station, double Across)> jogs, Func<double, bool> onSide)
            {
                var stations = new List<double>(structure);
                foreach (RoomOpening op in input.Openings)
                {
                    Vector2 dir = (op.B - op.A).Normalized();
                    if (Math.Abs(dir.Dot(along)) > 0.9 && onSide((op.Center - o).Dot(across)))
                    {
                        stations.Add((op.A - o).Dot(along));
                        stations.Add((op.B - o).Dot(along));
                    }
                }

                double lo = structure.Min() + 1;
                double hi = structure.Max() - 1;
                stations.AddRange(jogs.Where(j => onSide(j.Across) && j.Station > lo && j.Station < hi).Select(j => j.Station));
                return Distinct(stations);
            }

            bool NearB0(double b) => b - rb0 <= rb1 - b;
            bool NearA0(double a) => a - ra0 <= ra1 - a;

            double bottomRow = b0 - gap;
            double topRow = b1 + gap;
            double leftColumn = a0 - gap;
            double rightColumn = a1 + gap;
            int bottom = Rows(view, Stations(structureU, u, v, jogsU, NearB0), structureU, axisU, s => (u * s) + (v * bottomRow), v * -1, t,
                analysis.AxisAngle, spacing);
            int top = Rows(view, Stations(structureU, u, v, jogsU, b => !NearB0(b)), structureU, axisU, s => (u * s) + (v * topRow), v, t,
                analysis.AxisAngle, spacing);
            int left = Rows(view, Stations(structureV, v, u, jogsV, NearA0), structureV, axisV, s => (u * leftColumn) + (v * s), u * -1, t,
                analysis.AxisAngle + (Math.PI / 2), spacing);
            int right = Rows(view, Stations(structureV, v, u, jogsV, a => !NearA0(a)), structureV, axisV, s => (u * rightColumn) + (v * s), u, t,
                analysis.AxisAngle + (Math.PI / 2), spacing);
            return (bottom, left, top, right);
        }

        /// <summary>
        /// Các hàng dim từ trong ra ngoài theo quy tắc dim tự động (người dùng chốt 24/10, nhắc lại 24/11) — <see cref="DimRows"/>.
        /// </summary>
        private static int Rows(RoomViewDrawing view, List<double> detail, List<double> structure, IReadOnlyList<double> axes, Func<double, Vector2> at, Vector2 outward,
            double t, double angle, double spacing)
        {
            List<List<double>> rows = DimRows(detail, structure, axes);

            for (int i = 0; i < rows.Count; i++)
            {
                Vector2 shift = outward * (spacing * i);
                Chain(view, rows[i], s => at(s) + shift, outward, t, angle, total: false, foot: spacing); // hàng 1: chân tới viền; hàng sau: tới hàng trước
            }

            return rows.Count;
        }

        /// <summary>
        /// Hàng dim mặt bằng triển khai (thuần, từ trong ra): chi tiết → trục → tổng. <paramref name="detail"/> = mọi điểm (mặt ngoài tường, mép trong, mép cửa),
        /// <paramref name="structure"/> = mặt ngoài · mép trong · mép trong · mặt ngoài (chi tiết khi không có cửa), <paramref name="axes"/> = toạ độ trục thẳng góc phía đó
        /// (đã lọc theo khung). Trục: ≥ 2 trục. Tổng: trục đầu → trục cuối, bỏ khi chỉ 2 trục (trùng hàng trục — người dùng 24/11: "chỉ có 2 lưới cột thì chỉ cần 2 lớp dim");
        /// chưa đủ 2 trục: mặt ngoài → mặt ngoài.
        /// </summary>
        public static List<List<double>> DimRows(IReadOnlyList<double> detail, IReadOnlyList<double> structure, IReadOnlyList<double> axes)
        {
            List<double> clear = Distinct(structure ?? Array.Empty<double>());
            List<double> all = Distinct(detail ?? Array.Empty<double>());
            List<double> first = all.Count > clear.Count ? all : clear;
            List<double> grid = Distinct(axes ?? Array.Empty<double>());
            var rows = new List<List<double>>();
            if (first.Count >= 2)
            {
                rows.Add(first);
            }

            if (grid.Count >= 2)
            {
                rows.Add(grid);
                if (grid.Count > 2)
                {
                    rows.Add(new List<double> { grid[0], grid[grid.Count - 1] });
                }
            }
            else if (first.Count > 2)
            {
                rows.Add(new List<double> { first[0], first[first.Count - 1] });
            }

            return rows;
        }

        /// <summary>
        /// Toạ độ (theo khung u / v của hình) các trục THẲNG GÓC cạnh hình đi qua khung: U = trục dọc (dim phía dưới), V = trục ngang (dim bên trái). <paramref name="clip"/>
        /// ≠ null → trục phải cắt đường bao (như bóng của <see cref="PlanAxes"/>). Trục cung / xiên bỏ.
        /// </summary>
        private static (List<double> U, List<double> V) AxisStations(GridSystem? grid, Vector2 u, Vector2 v, Vector2 o, double a0, double b0, double a1, double b1,
            IReadOnlyList<Vector2>? clip)
        {
            var us = new List<double>();
            var vs = new List<double>();
            if (grid is null)
            {
                return (us, vs);
            }

            GridLayoutResult layout;
            try
            {
                layout = GridLayout.Compute(grid);
            }
            catch (ArgumentException)
            {
                return (us, vs);
            }

            const double square = 1e-3; // lệch hướng tối đa (sin) để coi là thẳng góc cạnh hình
            foreach (LaidOutAxis axis in layout.Axes.Where(a => !a.Curve.IsArc))
            {
                Vector2 p = axis.Curve.Start - o;
                Vector2 q = axis.Curve.End - o;
                var s = new Segment2(new Vector2(p.Dot(u), p.Dot(v)), new Vector2(q.Dot(u), q.Dot(v)));
                Vector2 d = s.Direction;
                bool alongV = Math.Abs(d.Y) >= Math.Abs(d.X);
                if ((alongV ? Math.Abs(d.X) : Math.Abs(d.Y)) > square)
                {
                    continue;
                }

                double coord = alongV ? s.Start.X : s.Start.Y;
                if (alongV ? (coord < a0 || coord > a1) : (coord < b0 || coord > b1))
                {
                    continue;
                }

                if (clip != null)
                {
                    Vector2 far0 = s.Start - (d * 1e6);
                    Vector2 far1 = s.Start + (d * 1e6);
                    var longSeg = new Segment2((u * far0.X) + (v * far0.Y), (u * far1.X) + (v * far1.Y));
                    if (NearestCrossing(longSeg, clip) is null)
                    {
                        continue; // như bóng: trục không qua đường bao thì không có
                    }
                }

                (alongV ? us : vs).Add(coord);
            }

            return (us, vs);
        }

        /// <summary>
        /// Viền trích đoạn (24/11): bản sao đường bao cắt <paramref name="clip"/>, nét như nét đứt bao phòng (<paramref name="line"/>: layer, kiểu nét, màu) — độ dày = mm giấy ×
        /// <paramref name="scale"/>; tỉ lệ nét gõ tay đổi theo tỷ lệ hình (× tỷ lệ hình ÷ <paramref name="markupScale"/> của nét đứt gốc), "Tự" giữ Tự (theo tỷ lệ hình).
        /// </summary>
        public static DeployPolyline Border(DeployPolyline clip, DeployLineStyle? line, double scale, double markupScale)
        {
            if (clip is null)
            {
                throw new ArgumentNullException(nameof(clip));
            }

            DeployLineStyle style = (line ?? new DeployLineStyle()).Clone();
            if (style.LinetypeScale > 0 && markupScale > 0 && scale > 0)
            {
                style.LinetypeScale *= scale / markupScale;
            }

            var border = new DeployPolyline
            {
                Closed = true,
                Kind = DeployStroke.Frame,
                Source = new DeploySource(BorderSourceKind, string.Empty),
                Width = style.Width(scale),
                Line = style,
            };
            border.Points.AddRange(clip.Points);
            border.Bulges.AddRange(clip.Bulges);
            return border;
        }

        /// <summary>
        /// Trục qua khung + bóng phía dưới (trục dọc, đầu nét cách khung <paramref name="reachBottom"/>) / phía trái (<paramref name="reachLeft"/>). <paramref name="clip"/> (đường
        /// bao cắt, cục bộ) ≠ null → chỉ vẽ đoạn từ đường bao ra đầu nét (phần trong nằm ở block TRUC); trục không cắt đường bao thì bỏ.
        /// </summary>
        private static void PlanAxes(RoomViewDrawing view, GridSystem grid, Vector2 u, Vector2 v, Vector2 o, double a0, double b0, double a1, double b1, double reachBottom,
            double reachLeft, double scale, IReadOnlyList<Vector2>? clip, bool inBlock = true, double reachTop = 0, double reachRight = 0)
        {
            GridLayoutResult layout;
            try
            {
                layout = GridLayout.Compute(grid);
            }
            catch (ArgumentException)
            {
                return;
            }

            // Bóng (ADR-0020): block 1:1 mm giấy × tỷ lệ của hình; nét trục dừng ở đầu vạch (tâm bóng cách đầu nét = đầu vạch).
            double tick = TPArch.Core.Grids.GridBubble.Reach(scale);
            foreach (LaidOutAxis axis in layout.Axes.Where(a => !a.Curve.IsArc))
            {
                Vector2 p = axis.Curve.Start - o;
                Vector2 q = axis.Curve.End - o;
                var s = new Segment2(new Vector2(p.Dot(u), p.Dot(v)), new Vector2(q.Dot(u), q.Dot(v)));
                Vector2 d = s.Direction;
                bool alongV = Math.Abs(d.Y) >= Math.Abs(d.X);

                // Kéo dài trục qua khung ở phía có bóng (dưới / trái), cắt theo khung nới.
                var longSeg = new Segment2(s.Start - (d * 1e6), s.End + (d * 1e6));
                double reach = alongV ? reachBottom : reachLeft;
                double farReach = alongV ? reachTop : reachRight; // phía không bóng: nét trục ra ½ khoảng ngoài hàng dim ngoài cùng (dim 4 phía, 25/11)
                Segment2? clipped = PolygonClip.Segment(longSeg, alongV ? a0 : a0 - reach, alongV ? b0 - reach : b0, alongV ? a1 : a1 + farReach, alongV ? b1 + farReach : b1);
                if (clipped is null)
                {
                    continue;
                }

                Segment2 c = clipped.Value;
                double coord = alongV ? (c.Start.X + c.End.X) / 2 : (c.Start.Y + c.End.Y) / 2;
                if ((alongV && (coord < a0 || coord > a1)) || (!alongV && (coord < b0 || coord > b1)))
                {
                    continue; // trục không đi qua khung
                }

                Vector2 start = (u * c.Start.X) + (v * c.Start.Y);
                Vector2 end = (u * c.End.X) + (v * c.End.Y);
                if (clip != null)
                {
                    // Đầu phía bóng = đầu có toạ độ nhỏ hơn (dưới / trái); điểm vào đường bao gần đầu đó nhất.
                    bool startIsTip = alongV ? c.Start.Y <= c.End.Y : c.Start.X <= c.End.X;
                    Vector2 tip = startIsTip ? start : end;
                    Vector2 far = startIsTip ? end : start;
                    Vector2? entry = NearestCrossing(new Segment2(tip, far), clip);
                    if (entry is null)
                    {
                        continue; // trục không đi qua đường bao (phòng chữ L…)
                    }

                    // Block nhóm: phần trong đường bao nằm ở block TRUC → chỉ đoạn đường bao → đầu nét. Vẽ nét (tầng chưa đóng, 24/11): cả trục trong đường bao.
                    Vector2 exit = NearestCrossing(new Segment2(far, tip), clip) ?? entry.Value;
                    Vector2 from = inBlock ? entry.Value : farReach > 0 ? far : exit;
                    (start, end) = (from, tip);
                    if (inBlock && farReach > 0)
                    {
                        view.Lines.Add(new DeployLine(new Segment2(exit, far), DeployStroke.Axis)); // phần ngoài đường bao phía đối diện (qua hàng dim trên / phải)
                    }
                }

                view.Lines.Add(new DeployLine(new Segment2(start, end), DeployStroke.Axis));
                Vector2 bubble = alongV ? (u * coord) + (v * (b0 - reach - tick)) : (u * (a0 - reach - tick)) + (v * coord);
                view.Symbols.Add(DeploySymbol.GridBubble(bubble, axis.Name, scale));
            }
        }

        /// <summary>Giao gần đầu <c>segment.Start</c> nhất của đoạn với đa giác kín; null = không giao.</summary>
        public static Vector2? NearestCrossing(Segment2 segment, IReadOnlyList<Vector2> polygon)
        {
            Vector2? best = null;
            double bestT = double.MaxValue;
            int n = polygon?.Count ?? 0;
            for (int i = 0; i < n; i++)
            {
                var edge = new Segment2(polygon![i], polygon[(i + 1) % n]);
                if (segment.TryIntersectLines(edge, out Vector2 hit, out double t, out double e) && t >= -1e-9 && t <= 1 + 1e-9 && e >= -1e-9 && e <= 1 + 1e-9 && t < bestT)
                {
                    bestT = t;
                    best = hit;
                }
            }

            return best;
        }

        // ---------- Mặt cắt diện tường (TK7) ----------

        /// <summary>Nguồn của nét / hatch lanh tô trên mặt cắt (mã = mã cửa) — bấm → mini panel lanh tô (R5).</summary>
        public const string LintelSourceKind = "lintel";

        /// <summary>Nguồn nét của hốc tường (spec walls/niche.md) — id = id hốc (polyline hốc).</summary>
        public const string NicheSourceKind = "niche";

        /// <summary>Khóa hình mặt bằng phòng chính của bộ.</summary>
        public const string PlanViewKey = "plan";

        /// <summary>Phần ẩn được riêng từng hình (<see cref="RoomDeploy.HiddenParts"/>): tag phòng / cos mặt bằng.</summary>
        public const string TagPart = "tag";

        public const string LevelPart = "level";

        /// <summary>Ghi chú vật liệu của mặt cắt (ẩn riêng hình — panel viền, 26/11).</summary>
        public const string NotePart = "note";

        /// <summary>
        /// Nét khuất của mặt cắt (người dùng 04/12: phần bị khối cắt / tường phía trước che "triệt tiêu hoàn toàn, hoặc chuyển sang nét đứt nếu có chỉ định khi bấm vào minitab
        /// từng khung"): MẶC ĐỊNH ẨN; bật ở panel viền hình → vẽ nét đứt (<see cref="DeployStroke.Hidden"/>). Lưu như phần mặc định ẩn (<see cref="RoomDeploy.PartShown"/>).
        /// </summary>
        public const string HiddenLinePart = "hiddenline";

        /// <summary>
        /// Ty treo / len / phào của mặt cắt — ẩn riêng hình (nút mắt trên mini panel cấu kiện VÀ panel viền hình — ảnh thử 28/11: "bỏ trần, len, phào … làm cách nào để mở lại":
        /// panel viền luôn bấm được dù phần đó đang ẩn).
        /// </summary>
        public const string HangerPart = "hanger";

        public const string SkirtingPart = "skirting";

        public const string CornicePart = "cornice";

        /// <summary>
        /// Nét len / phào sửa được trên MẶT BẰNG (spec "Len / phào tùy chỉnh" câu 3): mặc định ẩn — có trong <see cref="RoomDeploy.HiddenParts"/> nghĩa là ĐANG HIỆN
        /// (<see cref="RoomDeploy.PartShown"/>).
        /// </summary>
        public const string SkirtingLinePart = "skirting-line";

        public const string CorniceLinePart = "cornice-line";

        /// <summary>Nét trần nâng cao trên mặt bằng (giật cấp, khe rèm, khe LED + chữ cao trần) — xem <see cref="CeilingLinesShown"/>.</summary>
        public const string CeilingLinePart = "ceiling-line";

        /// <summary>Trần của PHÒNG (panel viền → <see cref="Interior.Room.NoCeiling"/>, mọi hình của phòng) — không lưu ở <see cref="RoomDeploy.HiddenParts"/>.</summary>
        public const string CeilingPart = "ceiling";

        /// <summary>
        /// Khoảng từ cạnh nhìn vào đường cắt (mm, theo pháp tuyến vào phòng): ký hiệu hướng nhìn đã dời (<see cref="RoomDeployInput.CutPoint"/>, cùng hệ toạ độ với cạnh) → qua tâm
        /// ký hiệu, kẹp trong 5–95 % chiều sâu (ký hiệu dời ra ngoài phòng vẫn cắt trong phòng); không → nửa chiều sâu.
        /// </summary>
        public static double CutDepth(Vector2? cutPoint, Vector2 edgeMid, Vector2 outward, double depth)
        {
            if (cutPoint is Vector2 at && depth > 0)
            {
                double d = (edgeMid - at).Dot(outward);
                return Math.Max(depth * 0.05, Math.Min(depth * 0.95, d));
            }

            return depth / 2;
        }

        /// <summary>Khóa đường cắt của bộ (ghép vào dấu nguồn): ký hiệu hướng nhìn đã ghim → toạ độ (làm tròn mm); dời ký hiệu → bộ cần vẽ lại mặt cắt.</summary>
        public static string CutKey(RoomDeploy deploy) =>
            deploy?.Markup is DeployMarkup markup && markup.Enabled && (markup.ElevPinned || markup.Drawn) // chưa dời: chỗ tool đặt lần vẽ trước (27/11 — mặt cắt cắt qua ký hiệu)
                ? "|cut:" + Math.Round(markup.ElevX).ToString(CultureInfo.InvariantCulture) + "," + Math.Round(markup.ElevY).ToString(CultureInfo.InvariantCulture)
                : string.Empty;

        private static RoomViewDrawing Section(RoomDeployInput input, RoomAnalysis analysis, RoomDeploy deploy, RoomDeployElevation e, double t, double scale, string scaleText)
        {
            Room room = input.Room;
            RoomEdge edge = analysis.Edges[e.EdgeIndex];
            Vector2 n = edge.Outward;
            Vector2 u = edge.Direction;
            var view = new RoomViewDrawing
            {
                Kind = RoomViewDrawing.ElevationKind,
                Key = e.Name,
                Title = SectionTitle(e.Name),
                Side = RoomGeometry.NearestSide(analysis.AxisAngle, n),
                EdgeIndex = e.EdgeIndex,
            };

            // Đường cắt song song cạnh, nhìn ra cạnh: mặc định ở nửa chiều sâu phòng; người dùng đã DỜI ký hiệu hướng nhìn trên mặt bằng gốc → cắt qua tâm ký hiệu (R4, spec câu 23 —
            // "move kí hiệu cắt thì mặt cắt cũng tự bim lại"; AGENTS.md mục 32: ký hiệu là tay cầm của hình).
            Vector2 mid = (edge.Start + edge.End) / 2;
            double depth = InwardDepth(analysis.Points, mid, n);
            Vector2 linePoint = mid - (n * CutDepth(input.CutPoint, mid, n, depth));
            List<double> roomStations = analysis.Points.Select(p => (p - linePoint).Dot(u)).ToList();
            (double rlo, double rhi) = SectionSpan(analysis.Points, linePoint, u, n);
            double roomDepth = analysis.Points.Max(p => (p - linePoint).Dot(n));

            double floor = room.FloorElevation;
            double ssl = room.StructuralFloorElevation;
            double ceiling = room.CeilingHeight;
            double slabBelow = SlabThickness(input, room, ssl);
            double? upper = input.UpperLevelElevation;
            double slabAbove = upper.HasValue ? SlabThickness(input, room, upper.Value) : 0;

            // Đỉnh phần NHÌN THẤY của tường / cửa + mốc dim chi tiết: trần; phòng "Không trần" (ảnh thử 28/11 — nét thấy dừng lơ lửng ở cao trần) → đáy sàn trên.
            double seenTop = room.NoCeiling && upper.HasValue ? (upper.Value - slabAbove - floor) : ceiling;

            // 1. Tường hai bên bị cắt: lõi + trát từng lớp; cửa / lỗ mở tại chỗ cắt = khoảng trống + lanh tô (24/11 — "mặt bằng có cửa / lỗ trống nhưng mặt cắt không thấy,
            // thiếu đà lanh tô"). Thiết lập lanh tô chưa có trong bản vẽ → mặc định (cao 100, gối 200).
            LintelSettings lintel = input.Lintel ?? new LintelSettings();
            var wallCuts = new List<(double S0, double S1, string Material, DeploySource Source, bool Core, double Y0, double Y1, string Role)>();
            var openingCuts = new List<OpeningCut>();
            foreach (Wall wall in input.Walls.Where(w => SameLevel(room, w)))
            {
                CutWall(wall, linePoint, u, n, rlo, rhi, Math.Max(0, input.WallMargin) + 100, ssl, floor, ceiling,
                    upper.HasValue ? upper.Value - slabAbove : (double?)null, lintel, input.SymbolOf, wallCuts, openingCuts);
            }

            double lo = Math.Min(rlo - Math.Max(0, input.WallMargin), wallCuts.Count > 0 ? wallCuts.Min(c => c.S0) : rlo) - 100;
            double hi = Math.Max(rhi + Math.Max(0, input.WallMargin), wallCuts.Count > 0 ? wallCuts.Max(c => c.S1) : rhi) + 100;
            double length = hi - lo;
            double X(double s) => length - (s - lo);
            double xr0 = X(rhi);
            double xr1 = X(rlo);
            double xMin = 0;
            double xMax = length;
            Func<double, double> Y = z => z - floor;
            view.Mapping = new SectionMapping(linePoint, u, lo, length, floor);
            view.BlockOrigin = new Vector2(xr0, 0);

            // Khối tường cắt trên hình (vẽ SAU dầm / sàn: vữa mặt tường nối tiếp lên mặt dầm, mép sàn — 25/11).
            List<CutRect> cutRects = wallCuts.Select(c => new CutRect(X(c.S1), X(c.S0), Y(c.Y0), Y(c.Y1), c.Material, c.Source, c.Core, c.Role)).ToList();

            // Ô cửa bị cắt: khung + kính (cửa sổ) / khuôn + cánh (cửa đi) trên layer cửa; bậu + đầu cửa vào hàng dim chi tiết đứng (25/11).
            var cutOpeningYs = new List<(double X, double Y)>(); // theo phía (trái / phải) — dim đứng mỗi bên lấy cửa của tường bên đó
            foreach (OpeningCut cut in openingCuts)
            {
                if (cut.Niche)
                {
                    // Hốc (spec walls/niche.md, người dùng 18/12): mặt bên hốc sau đường cắt = MỘT polyline kín nét thấy; bậu + đỉnh hốc vào hàng dim chi tiết.
                    double ny0 = Y(cut.Bottom), ny1 = Y(cut.Top);
                    AddShape(view, Rect(X(cut.S1), ny0, X(cut.S0), ny1), true, DeployStroke.Visible, new DeploySource(NicheSourceKind, cut.OpeningId), string.Empty);
                    double ncx = (X(cut.S1) + X(cut.S0)) / 2;
                    cutOpeningYs.Add((ncx, ny0));
                    cutOpeningYs.Add((ncx, ny1));
                    continue;
                }

                var source = new DeploySource("opening", cut.OpeningId);
                double y0 = Y(cut.Bottom);
                double y1 = Y(cut.Top);
                DoorSample? cutSample = cut.Hole ? null : cut.Opening?.Style?.Sample(DoorViewKind.Section);
                bool sampled = cutSample != null && cutSample.Width > 1 && y1 - y0 > 1;
                if (sampled)
                {
                    // Mẫu mặt cắt (spec door-views.md câu 5): giữ chiều sâu mẫu, mép trái mẫu = phía cửa mở, áp sát mặt tường phía mở (± vị trí trong tường).
                    double swingX = X(cut.SwingAtFace0 ? cut.Face0 : cut.Face1);
                    double otherX = X(cut.SwingAtFace0 ? cut.Face1 : cut.Face0);
                    // Mẫu sâu lệch bề dày tường ≤ 4 mm (khuôn đối tác 200,28 trên tường 200 — 16/12) → co / giãn đúng bề dày: không nét khuôn thò ra mặt tường.
                    double wallDepth = Math.Abs(otherX - swingX);
                    double sampleDepth = Math.Abs(cutSample!.Width - wallDepth) <= Tolerance.Draft ? wallDepth : cutSample.Width;
                    double gap = cut.Opening!.Depth ?? DoorSamples.DepthOffset(cut.Opening.Style.DepthPlacement, Math.Abs(otherX - swingX), sampleDepth); // dời tay (10/12) → đúng chỗ đó
                    bool flip = swingX > otherX;
                    string code = input.CodeOf?.Invoke(cut.Opening) ?? cut.Opening.Name ?? string.Empty;
                    view.DoorBlocks.Add(DoorBlock(input, code, DoorViewKind.Section, cutSample, cutSample.Width, y1 - y0,
                        new Vector2(flip ? swingX - gap : swingX + gap, y0), flip, source, cut: true, sectionDepth: sampleDepth));
                }

                IEnumerable<(List<Vector2> Rect, DeployStroke Kind)> shapes = cut.Hole || sampled
                    ? Enumerable.Empty<(List<Vector2>, DeployStroke)>() // lỗ thủng: trống, không khung / cánh; có mẫu: block mẫu thay hình mặc định
                    : CutOpeningShapes(X(cut.S1), X(cut.S0), y0, y1, cut.Window);
                foreach ((List<Vector2> shape, DeployStroke kind) in shapes)
                {
                    if (shape.Count == 2)
                    {
                        view.Lines.Add(new DeployLine(new Segment2(shape[0], shape[1]), kind, source) { Role = DeployLayers.Door });
                    }
                    else
                    {
                        AddShape(view, shape, true, kind, source, DeployLayers.Door); // khung / khuôn / cánh = polyline kín (28/11)
                    }
                }

                double cx = (X(cut.S1) + X(cut.S0)) / 2;
                cutOpeningYs.Add((cx, y0));
                cutOpeningYs.Add((cx, y1));

                // Mép ô cửa phía sau mặt cắt (má cửa) NHÌN THẤY ở hai mặt tường hoàn thiện (25/11 — "thiếu nét thấy cạnh tường chỗ cửa sổ").
                foreach (double face in new[] { X(cut.Face0), X(cut.Face1) })
                {
                    view.Lines.Add(new DeployLine(new Segment2(new Vector2(face, y0), new Vector2(face, y1)), DeployStroke.Visible));
                }
            }

            // Tường KHÔNG bị cắt đứng trong tầm nhìn (giữa đường cắt và mặt tường đối diện: tường ngắn cạnh cửa, tường ngăn, mép tường nhô) → hai mép đứng = nét thấy
            // (ảnh thử 27/11: "mặt cắt không có nét thấy của tường"). Tường đối diện chạy hết bề rộng phòng → mép nằm sau tường cắt, không vẽ.
            // Chỉ vẽ mép THẤY được (28/11 — ảnh thử "nét này đúng không": phòng chữ L, mặt sau tường ngang bị tường gần hơn che vẫn vẽ): mặt nhìn thấy đầu tiên hai bên mép phải
            // khác chiều sâu (<see cref="SeenEdge"/>) — mép nằm sau mặt tường khác thì bỏ.
            var sightLines = new List<List<Vector2>> { analysis.Points.Select(p => new Vector2((p - linePoint).Dot(u), (p - linePoint).Dot(n))).ToList() };
            foreach (Wall wall in input.Walls.Where(w => SameLevel(room, w)))
            {
                sightLines.AddRange(SectionSolids.FromWallFinished(wall).Where(s => s.Footprint.Count >= 3)
                    .Select(s => s.Footprint.Select(p => new Vector2((p - linePoint).Dot(u), (p - linePoint).Dot(n))).ToList()));
            }

            foreach (Wall wall in input.Walls.Where(w => SameLevel(room, w)))
            {
                double wy0 = Math.Max(0, Y(wall.BaseElevation));
                double wy1 = Math.Min(seenTop, wall.Height > 0 ? Y(wall.BaseElevation + wall.Height) : seenTop);
                if (wy1 - wy0 < SectionCutter.Tol)
                {
                    continue;
                }

                double sMin = double.MaxValue, sMax = double.MinValue;
                foreach (SectionSolid solid in SectionSolids.FromWallFinished(wall).Where(s => s.Footprint.Count >= 3))
                {
                    double near = solid.Footprint.Min(p => (p - linePoint).Dot(n));
                    if (near < SectionCutter.Tol || near > roomDepth + SectionCutter.Tol)
                    {
                        continue; // bị cắt / sau lưng người nhìn / sau mặt tường đối diện
                    }

                    sMin = Math.Min(sMin, solid.Footprint.Min(p => (p - linePoint).Dot(u)));
                    sMax = Math.Max(sMax, solid.Footprint.Max(p => (p - linePoint).Dot(u)));
                }

                foreach (double s in new[] { sMin, sMax })
                {
                    if (s > rlo + SectionCutter.Tol && s < rhi - SectionCutter.Tol && SeenEdge(sightLines, s))
                    {
                        view.Lines.Add(new DeployLine(new Segment2(new Vector2(X(s), wy0), new Vector2(X(s), wy1)), DeployStroke.Visible, new DeploySource(SolidKinds.Wall, wall.Id)));
                    }
                }
            }

            // Mép ngoài tường cắt (dim dày tường).
            double outerLeft = wallCuts.Where(c => X(c.S0) <= xr0 + 1).Select(c => X(c.S1)).DefaultIfEmpty(xr0).Min();
            double outerRight = wallCuts.Where(c => X(c.S1) >= xr1 - 1).Select(c => X(c.S0)).DefaultIfEmpty(xr1).Max();

            // Mặt KẾT CẤU ngoài (lõi tường, không vữa) — sàn chưa có trong mô hình dừng ở đây, bằng mặt dầm / trục (25/11 — "sàn bị lòi ra so với trục và dầm").
            double coreLeft = cutRects.Where(c => c.Core && c.X1 <= xr0 + 1).Select(c => c.X0).DefaultIfEmpty(outerLeft).Min();
            double coreRight = cutRects.Where(c => c.Core && c.X0 >= xr1 - 1).Select(c => c.X1).DefaultIfEmpty(outerRight).Max();

            // 2. Sàn kết cấu dưới (chỉ chỗ CÓ sàn — 24/11: "mặt bằng không có sàn ngoài này, mặt cắt sàn kết cấu lại bị dư ra qua trục 1"): sàn thật của mô hình cắt theo
            // đường cắt; chưa có sàn → dưới phòng + tường bao (mặt kết cấu ngoài → mặt kết cấu ngoài). Lớp hoàn thiện (từ FFL đi xuống) không hatch.
            // Mỗi cấu kiện của phòng một nguồn riêng (spec deploy-components C1b — "tách riêng từng cấu kiện … mỗi cấu kiện có minitab"): sàn dự phòng / trần / lớp sàn;
            // len, phào vẫn nguồn "room" (panel Phòng).
            var roomSource = new DeploySource("room", room.Id);
            var slabPart = new DeploySource(DeployParts.Slab, room.Id);
            var floorPart = new DeploySource(DeployParts.Floor, room.Id);
            var ceilingPart = new DeploySource(DeployParts.Ceiling, room.Id);
            var wallFinishPart = new DeploySource(DeployParts.WallFinish, room.Id); // len chân tường + phào = hoàn thiện tường thấy (ảnh thử 28/11)
            List<(double X0, double X1, DeploySource Source)> lowerSpans = SlabSpans(input, ssl, linePoint, u, n, lo, hi, X, (coreLeft, coreRight), slabPart);
            var upperSpans = new List<(double X0, double X1, DeploySource Source)>();
            foreach ((double x0, double x1, DeploySource slabSource) in lowerSpans)
            {
                List<Vector2> slab = Rect(x0, Y(ssl - slabBelow), x1, Y(ssl));
                AddHatch(view, input, slab, ConstructionMaterials.Concrete, slabSource);
                AddRectRole(view, slab, DeployStroke.Cut, slabSource, DeployLayers.Slab);
            }

            double z = floor;
            int floorIndex = 0;
            foreach (ConstructionLayer layer in FloorLayers(room))
            {
                List<Vector2> rect = Rect(xr0, Y(z - layer.Thickness), xr1, Y(z));
                AddRect(view, rect, DeployStroke.Thin, floorPart, SectionMeasures.FloorLayer(floorIndex++), left: false, right: false);
                z -= layer.Thickness;
            }

            view.Lines.Add(new DeployLine(new Segment2(new Vector2(xr0, 0), new Vector2(xr1, 0)), DeployStroke.Cut, floorPart));

            // Mặt vữa trong (25/11: trần / khung xương / ty treo chạy giữa hai mặt vữa — vữa nay lên tới đỉnh tường). Tường có lớp vữa → dim tới mặt vữa trong, không tới
            // lõi (người dùng 24/11): lớp cắt không phải lõi, bắt đầu ở mặt lõi và dày ≤ 100.
            double innerLeft = xr0;
            double innerRight = xr1;
            foreach (var cut in wallCuts.Where(c => !c.Core))
            {
                double x0 = X(cut.S1);
                double x1 = X(cut.S0);
                if (Math.Abs(x0 - xr0) <= 1 && x1 - xr0 <= 100)
                {
                    innerLeft = Math.Max(innerLeft, x1);
                }

                if (Math.Abs(x1 - xr1) <= 1 && xr1 - x0 <= 100)
                {
                    innerRight = Math.Min(innerRight, x0);
                }
            }

            // 3. Trần (từ mặt dưới trần đi lên) + sàn trên. Trần nâng cao (spec "Trần nâng cao" 29/11): mặt dưới trần theo từng khoảng của đường cắt (giật cấp + hốc khe rèm / LED),
            // mép đổi cao = tấm đứng; gờ hắt LED = tấm thấp chạy vào dưới cấp cao + gờ đứng; mép nhìn thấy sau đường cắt = nét thấy. Phòng trần phẳng → một khoảng như cũ.
            double ceilingTop = ceiling;
            bool showCeiling = e.ShowCeiling && !room.NoCeiling; // "Không trần" của phòng (mini panel Trần)
            List<ConstructionLayer> ceilingLayers = CeilingLayers(room).ToList();
            double ceilingThick = ceilingLayers.Sum(l => Math.Max(0, l.Thickness));
            var ceilingSpans = new List<(double X0, double X1, double Y)>();
            if (showCeiling)
            {
                double StationOf(double x) => lo + length - x;
                Func<int, double> ceilingInsets = FinishInsets(input, FinishRuns.CounterClockwise(analysis.Points));
                double highest = upper.HasValue ? Y(upper.Value - slabAbove) - ceilingThick - CeilingFrameDepth : double.MaxValue;
                double Clamp(double y) => Math.Min(y, Math.Max(ceiling, highest)); // không vượt đáy sàn trên (chừa khung xương); hạ xuống thì giữ
                foreach ((double s0, double s1, double raise) in CeilingRules.HasFeatures(room)
                    ? CeilingRules.Profile(room, ceilingInsets, linePoint, u, StationOf(innerRight), StationOf(innerLeft))
                    : new List<(double, double, double)>())
                {
                    ceilingSpans.Add((X(s1), X(s0), Clamp(ceiling + raise)));
                }

                if (ceilingSpans.Count == 0)
                {
                    ceilingSpans.Add((innerLeft, innerRight, ceiling));
                }

                ceilingSpans = ceilingSpans.OrderBy(c => c.X0).ToList();
                int measured = ceilingSpans.FindIndex(c => Math.Abs(c.Y - ceiling) < 0.5);
                if (measured >= 0)
                {
                    measured = Enumerable.Range(0, ceilingSpans.Count).Where(i => Math.Abs(ceilingSpans[i].Y - ceiling) < 0.5)
                        .OrderByDescending(i => ceilingSpans[i].X1 - ceilingSpans[i].X0).First();
                }

                List<(double S0, double S1, double Raise, double LipS)> shelves = CeilingRules.HasFeatures(room)
                    ? CeilingRules.Shelves(room, linePoint, u, StationOf(innerRight), StationOf(innerLeft), ceilingInsets)
                    : new List<(double, double, double, double)>();
                for (int k = 0; k < ceilingSpans.Count; k++)
                {
                    (double x0, double x1, double y) = ceilingSpans[k];
                    double zc = y;
                    int ceilingIndex = 0;
                    foreach (ConstructionLayer layer in ceilingLayers)
                    {
                        List<Vector2> rect = Rect(x0, zc, x1, zc + layer.Thickness);
                        AddRect(view, rect, DeployStroke.Cut, ceilingPart, k == measured ? SectionMeasures.CeilingLayer(ceilingIndex) : null, left: false, right: false); // không hatch (24/11)
                        ceilingIndex++;
                        zc += layer.Thickness;
                    }

                    if (ceilingThick <= 0.5)
                    {
                        view.Lines.Add(new DeployLine(new Segment2(new Vector2(x0, y), new Vector2(x1, y)), DeployStroke.Cut, ceilingPart)
                        {
                            Measure = k == measured ? SectionMeasures.Format(SectionMeasures.Ceiling, ceiling) : string.Empty,
                        });
                    }

                    // Mép đổi cao với khoảng kế: tấm đứng ở phía CAO (gờ hắt có tấm thấp chạy vào → tấm đứng bắt đầu trên tấm đó).
                    if (k + 1 < ceilingSpans.Count && Math.Abs(ceilingSpans[k + 1].Y - y) > 0.5)
                    {
                        double bx = x1;
                        bool rightHigher = ceilingSpans[k + 1].Y > y;
                        double low = Math.Min(y, ceilingSpans[k + 1].Y);
                        double high = Math.Max(y, ceilingSpans[k + 1].Y);
                        bool shelf = shelves.Any(sh => Math.Abs(X(sh.S1) - bx) < 0.5 || Math.Abs(X(sh.S0) - bx) < 0.5);
                        double from = shelf ? low + ceilingThick : low;
                        double w = Math.Max(ceilingThick, 0.5);
                        if (high - from > 0.5)
                        {
                            AddRect(view, rightHigher ? Rect(bx, from, bx + w, high) : Rect(bx - w, from, bx, high), DeployStroke.Cut, ceilingPart, null);
                        }
                    }
                }

                // Gờ hắt: tấm thấp (cao phần bao) + gờ đứng ở đầu trong.
                double lip = CeilingRules.CoveLip(room);
                foreach ((double s0, double s1, double raise, double lipS) in shelves)
                {
                    double a = X(s1);
                    double b = X(s0);
                    double y = ceiling + raise;
                    AddRect(view, Rect(a, y, b, y + Math.Max(ceilingThick, 0.5)), DeployStroke.Cut, ceilingPart, null);
                    if (!double.IsNaN(lipS))
                    {
                        double lx = X(lipS);
                        double w = Math.Max(ceilingThick, 10);
                        bool atRight = Math.Abs(lx - b) < Math.Abs(lx - a);
                        AddRect(view, atRight ? Rect(lx - w, y + ceilingThick, lx, y + ceilingThick + lip) : Rect(lx, y + ceilingThick, lx + w, y + ceilingThick + lip),
                            DeployStroke.Cut, ceilingPart, null);

                        // Dây LED nằm trên máng sát gờ (người dùng 29/11 "thêm model led trần, dùng layer thiết bị điện theo tiêu chuẩn").
                        if (b - a >= w + CoveLedGap + CoveLedWidth + Math.Max(ceilingThick, 0.5))
                        {
                            double l0 = atRight ? lx - w - CoveLedGap - CoveLedWidth : lx + w + CoveLedGap;
                            AddRectRole(view, Rect(l0, y + ceilingThick, l0 + CoveLedWidth, y + ceilingThick + CoveLedHeight), DeployStroke.Thin, ceilingPart, DeployLayers.Elec);
                        }
                    }
                }

                // Mép giật cấp / hốc NHÌN THẤY sau đường cắt (bỏ phần trùng mặt trần cắt cùng cao).
                if (CeilingRules.HasFeatures(room))
                {
                    foreach ((double s0, double s1, double raise) in CeilingRules.SeenEdges(room, ceilingInsets, linePoint, u, n, StationOf(innerRight), StationOf(innerLeft)))
                    {
                        double y = Clamp(ceiling + raise);
                        // Mép ở cao hơn trần đang cắt là mép SAU mặt trần, không nhìn thấy (người dùng 30/11 "lỗi nét" chạy ngang trong trần); trùng mặt cắt / tấm máng hắt
                        // cùng cao cũng bỏ (29/11 "trùng nét").
                        IEnumerable<(double X0, double X1)> covered = ceilingSpans.Where(c => c.Y <= y + 0.5).Select(c => (c.X0, c.X1))
                            .Concat(shelves.Where(sh => Math.Abs(ceiling + sh.Raise - y) < 0.5).Select(sh => (Math.Min(X(sh.S0), X(sh.S1)), Math.Max(X(sh.S0), X(sh.S1)))));
                        foreach ((double h0, double h1) in Subtract(X(s1), X(s0), covered))
                        {
                            if (h1 - h0 > 1)
                            {
                                view.Lines.Add(new DeployLine(new Segment2(new Vector2(h0, y), new Vector2(h1, y)), DeployStroke.Visible, ceilingPart));
                            }
                        }
                    }
                }

                ceilingTop = ceiling + ceilingThick;
            }

            double topCut = upper.HasValue ? Y(upper.Value) : ceilingTop + 300;
            if (upper.HasValue)
            {
                upperSpans = SlabSpans(input, upper.Value, linePoint, u, n, lo, hi, X, (coreLeft, coreRight), slabPart);
                foreach ((double x0, double x1, DeploySource slabSource) in upperSpans)
                {
                    List<Vector2> top = Rect(x0, Y(upper.Value - slabAbove), x1, Y(upper.Value));
                    AddHatch(view, input, top, ConstructionMaterials.Concrete, slabSource);
                    AddRectRole(view, top, DeployStroke.Cut, slabSource, DeployLayers.Slab);
                }
            }

            // 4. Dầm (cắt + nhìn thấy) — khối cột / dầm của mô hình.
            double beamBottom = double.NaN;
            var beamSpans = new List<(double X0, double X1)>();
            var beamRects = new List<(double X0, double X1, double Y0, double Y1)>();
            if (e.ShowBeams)
            {
                (Vector2 bmin, Vector2 bmax) = Box(analysis.Points, input.WallMargin + 300);
                // Cột lệch mặt lõi tường ≤ SeenStepSlack (nét mặt bằng vẽ chưa chuẩn — 13/12) → coi như bằng mặt tường (chỉ hình cắt, mô hình giữ nguyên).
                List<IReadOnlyList<Vector2>> wallCores = input.Walls.Where(w => SameLevel(room, w)).SelectMany(SectionSolids.FromWall).Where(s => s.Footprint.Count >= 3)
                    .Select(s => (IReadOnlyList<Vector2>)s.Footprint).ToList();
                List<SectionSolid> structure = input.Solids
                    .Where(s => (s.Kind == SolidKinds.Beam || s.Kind == SolidKinds.Column) && Overlaps(s.Footprint, bmin, bmax))
                    .Select(s => s.Kind == SolidKinds.Column ? SnapToFaces(s, wallCores) : s).ToList();
                SectionDrawing cut = SectionCutter.Build(linePoint + (u * lo), linePoint + (u * hi), false, structure, cut: true, maxDepth: roomDepth + 50);
                foreach (SectionRect rect in cut.Cuts)
                {
                    double y0 = Math.Max(Y(rect.Y0), Y(ssl));
                    double y1 = Math.Min(Y(rect.Y1), upper.HasValue ? Y(upper.Value - slabAbove) : topCut); // phần trùng sàn trên: sàn vẽ
                    if (y1 - y0 < SectionCutter.Tol)
                    {
                        continue;
                    }

                    var source = new DeploySource(rect.Kind, rect.SourceId);
                    List<Vector2> r = Rect(rect.X0, y0, rect.X1, y1);
                    AddHatch(view, input, r, ConstructionMaterials.Concrete, source);
                    AddRectRole(view, r, DeployStroke.Cut, source, rect.Kind == SolidKinds.Column ? DeployLayers.Column : DeployLayers.Beam);
                    if (rect.Kind == SolidKinds.Beam)
                    {
                        beamBottom = double.IsNaN(beamBottom) ? y0 : Math.Min(beamBottom, y0);
                        beamSpans.Add((Math.Min(rect.X0, rect.X1), Math.Max(rect.X0, rect.X1)));
                    }

                    beamRects.Add((Math.Min(rect.X0, rect.X1), Math.Max(rect.X0, rect.X1), y0, y1));
                }

                // Cột nền đối tác (khối suy từ nét cột, nằm trong / sát tường): chỉ vẽ phần CẮT, không vẽ nét thấy — gờ cột 50 mm nhô khỏi mặt tường thành nét đứng thừa chạy
                // từ sàn lên đáy sàn (ảnh thử 28/11 "nét này lỗi").
                // Nét thấy theo đúng hình chiếu (người dùng 04/12: "mặt bằng cột nằm sau tường nhưng mặt cắt lại thấy nét cột; nét thấy … chỉ kéo tới trần thạch cao, kiểu như trần
                // thạch cao che lại, sẽ không thấy nét thấy đâm xuyên tới sàn"): tường (kể cả lớp hoàn thiện) CHE cột / dầm phía sau nó; nét thấy chỉ trong khoảng sàn → mặt dưới
                // trần (không trần: đáy sàn trên) — không vẽ trong khoảng trần, không đè lên sàn cắt.
                List<SectionSolid> wallCover = input.Walls.Where(w => SameLevel(room, w)).SelectMany(SectionSolids.FromWallFinished)
                    .Where(s => s.Footprint.Count >= 3 && Overlaps(s.Footprint, bmin, bmax)).ToList();
                List<SectionSolid> seenStructure = structure.Where(x => !IsPartnerColumn(x)).ToList();

                // Mép ĐỨNG của cột / dầm thấy chỉ vẽ khi có bậc thật với mặt bên cạnh (ảnh thử 13/12 mặt cắt C: cột C600×200 nằm trong tường, bằng mặt lõi tường mà mép cột vẫn
                // thành nét thấy từ sàn tới trần — "không khớp nét với mặt bằng"; nét mặt bằng vẽ chưa chuẩn → cột / tường lệch nhau vài chục mm): mặt gặp đầu tiên hai bên mép (lõi
                // tường + cột / dầm, chỉ khối cao tới đỉnh nét) khác chiều sâu quá SeenStepSlack (FlushEdge).
                Vector2 Local(Vector2 p) => new Vector2((p - linePoint).Dot(u), (p - linePoint).Dot(n));
                List<(IReadOnlyList<Vector2> Outline, double Top)> faces = input.Walls.Where(w => SameLevel(room, w)).SelectMany(SectionSolids.FromWall).Concat(seenStructure)
                    .Where(s => s.Footprint.Count >= 3).Select(s => ((IReadOnlyList<Vector2>)s.Footprint.Select(Local).ToList(), s.Top)).ToList();
                bool RealEdge(Segment2 line) => Math.Abs(line.Start.X - line.End.X) > SectionCutter.Tol
                    || !FlushEdge(faces, lo + length - line.Start.X, Math.Max(line.Start.Y, line.End.Y));
                List<Segment2> beyond = SectionCutter.Build(linePoint + (u * lo), linePoint + (u * hi), false, seenStructure, cut: true,
                    maxDepth: roomDepth + 50, occluders: wallCover).Beyond.Where(RealEdge).ToList();
                Segment2? Seen(Segment2 line) =>
                    PolygonClip.Segment(new Segment2(new Vector2(line.Start.X, Y(line.Start.Y)), new Vector2(line.End.X, Y(line.End.Y))), xr0, 0, xr1, Math.Min(seenTop, topCut), 0.5);
                foreach (Segment2 line in beyond)
                {
                    if (Seen(line) is Segment2 c)
                    {
                        view.Lines.Add(new DeployLine(c, DeployStroke.Visible)); // dầm / cột NHÌN THẤY phía sau = nét thấy (A_Seen), chỉ phần CẮT lên layer kết cấu (25/11)
                    }
                }

                // Nét khuất bật ở panel viền (04/12): phần cột / dầm bị tường phía trước che = nét đứt.
                if (deploy.PartShown(e.Name, HiddenLinePart))
                {
                    IEnumerable<Segment2> all = SectionCutter.Build(linePoint + (u * lo), linePoint + (u * hi), false, seenStructure, cut: true, maxDepth: roomDepth + 50).Beyond
                        .Where(RealEdge); // mép bằng mặt tường không thành nét khuất
                    foreach (Segment2 piece in SegmentsMinus(all, beyond, Tolerance.Draft))
                    {
                        if (Seen(piece) is Segment2 c)
                        {
                            view.Lines.Add(new DeployLine(c, DeployStroke.Hidden));
                        }
                    }
                }
            }

            // 4a. Khối tường cắt. Vữa mặt tường nối tiếp (25/11 — "thiếu nét vữa"): dầm / cột đặt BẰNG mặt tường ngay trên đỉnh tường → vữa chạy tiếp lên mặt dầm; phía ngoài
            // phòng, sàn dừng đúng mặt kết cấu đó → vữa bọc luôn mép sàn trên / dưới (mặt ngoài liền một lớp).
            List<CutRect> cores = cutRects.Where(c => c.Core).ToList();

            // Tường thấp hơn đáy sàn trên mà KHÔNG có dầm ngay trên (người dùng 25/11: "tường không có dầm bên trên thì kéo lên tới đáy sàn") → mặt cắt vẽ tường lên tới đáy
            // sàn (dầm ở trên cao hơn đỉnh tường → tới đáy dầm). Chỉ hình cắt, mô hình giữ nguyên. Vữa hai mặt kéo theo.
            if (upper.HasValue)
            {
                double slabBottomY = Y(upper.Value - slabAbove);
                foreach (IGrouping<(double, double), CutRect> piece in cores.Where(c => c.Role.Length == 0).GroupBy(c => (Math.Round(c.X0, 1), Math.Round(c.X1, 1))))
                {
                    CutRect topmost = piece.OrderByDescending(c => c.Y1).First();
                    if (cores.Any(c => c.Role.Length > 0 && c.X0 < topmost.X1 - 0.5 && c.X1 > topmost.X0 + 0.5 && c.Y0 >= topmost.Y1 - 1))
                    {
                        continue; // lanh tô trên đỉnh tường — giữ
                    }

                    double target = beamRects.Where(b => b.X0 < topmost.X1 - 0.5 && b.X1 > topmost.X0 + 0.5 && b.Y0 >= topmost.Y1 - 1).Select(b => b.Y0)
                        .DefaultIfEmpty(slabBottomY).Min();
                    if (target - topmost.Y1 <= 1)
                    {
                        continue;
                    }

                    double old = topmost.Y1;
                    topmost.Y1 = target;
                    foreach (CutRect face in cutRects.Where(c => !c.Core && c.Source.Id == topmost.Source.Id && Math.Abs(c.Y1 - old) < 1
                        && (Math.Abs(c.X1 - topmost.X0) < 0.5 || Math.Abs(c.X0 - topmost.X1) < 0.5)))
                    {
                        face.Y1 = target;
                    }
                }
            }

            foreach (CutRect r in cutRects.Where(c => !c.Core && !cores.Any(k => c.X0 < k.X1 - 0.5 && c.X1 > k.X0 + 0.5)))
            {
                double xe = cores.Any(k => Math.Abs(k.X0 - r.X1) < 0.5) ? r.X1 : r.X0; // mép lõi mà lớp vữa áp vào
                foreach ((double bx0, double bx1, double by0, double by1) in beamRects)
                {
                    if ((Math.Abs(bx0 - xe) < 0.5 || Math.Abs(bx1 - xe) < 0.5) && Math.Abs(by0 - r.Y1) < 1)
                    {
                        r.Y1 = by1;
                    }
                }

                bool outside = r.X1 <= xr0 + 0.5 || r.X0 >= xr1 - 0.5;
                bool EndsAt(List<(double X0, double X1, DeploySource Source)> spans) => spans.Any(s => Math.Abs(s.X0 - xe) < 0.5 || Math.Abs(s.X1 - xe) < 0.5);
                if (outside && upper.HasValue && Math.Abs(r.Y1 - Y(upper.Value - slabAbove)) < 1 && EndsAt(upperSpans))
                {
                    r.Y1 = Y(upper.Value);
                }

                if (outside && Math.Abs(r.Y0 - Y(ssl)) < 1 && EndsAt(lowerSpans))
                {
                    r.Y0 = Y(ssl - slabBelow);
                }
            }

            foreach (CutRect r in cutRects.Where(c => c.Y1 - c.Y0 > SectionCutter.Tol))
            {
                List<Vector2> rect = Rect(r.X0, r.Y0, r.X1, r.Y1);
                if (r.Core)
                {
                    AddHatch(view, input, rect, r.Material, r.Source); // lớp vữa: không hatch (24/11 — ký hiệu vật liệu + bảng ghi chú ở bước sau)
                }

                AddRectRole(view, rect, r.Core ? DeployStroke.Cut : DeployStroke.Thin, r.Source, r.Role);
            }

            // 4b. Trần thạch cao (24/11 — "lớp thể hiện thạch cao … dày 10, tới nét thể hiện khung xương cao 30mm, tới phần hatch để diễn họa phần ty treo trần"): trên tấm
            // trần là nét khung xương cách mặt trên tấm 30, phía trên tới đáy sàn trên = hatch ANSI31 xoay 45° (nét đứng = ty treo; 1:25 → tỉ lệ 50), chừa chỗ dầm.
            if (showCeiling && !deploy.PartHidden(view.Key, HangerPart) && upper.HasValue && CeilingLayers(room).Any(l => string.Equals(l.MaterialId, ConstructionMaterials.Gypsum, StringComparison.OrdinalIgnoreCase)))
            {
                double slabBottom = Y(upper.Value - slabAbove);

                // Khung xương = MỘT polyline chạy theo mặt sau cả profile trần (người dùng 29/11 "thiếu nét khung thạch cao" ở hốc khe rèm / tấm đứng giật cấp): trên mỗi
                // khoảng cách mặt trên tấm 30, ở mép đổi cao đi đứng sau tấm đứng (lệch 30 về phía thấp); ty treo phía trên từng đoạn.
                List<(double X0, double X1, double Y)> frames = CeilingFrameSegments(ceilingSpans, ceilingThick + CeilingFrameDepth, CeilingFrameDepth);
                var frameLine = new DeployPolyline { Kind = DeployStroke.Thin, Source = ceilingPart };
                foreach ((double fx0, double fx1, double fy) in frames)
                {
                    foreach (Vector2 p in new[] { new Vector2(fx0, fy), new Vector2(fx1, fy) })
                    {
                        if (frameLine.Points.Count == 0 || frameLine.Points[frameLine.Points.Count - 1].DistanceTo(p) > 0.5)
                        {
                            frameLine.Points.Add(p);
                            frameLine.Bulges.Add(0);
                        }
                    }
                }

                if (frameLine.Points.Count >= 2 && frames.Any(f => slabBottom - f.Y > 1))
                {
                    view.Polylines.Add(frameLine);
                    foreach ((double fx0, double fx1, double fy) in frames)
                    {
                        foreach ((double h0, double h1) in slabBottom - fy > 1 ? Subtract(fx0, fx1, beamSpans) : new List<(double, double)>())
                        {
                            if (h1 - h0 < 100)
                            {
                                continue; // khe hẹp giữa hai tấm đứng: hatch một vệt vài chục mm in ra thành mảng đặc (thử 30/11, khe LED sát cấp trần)
                            }

                            var hangers = new DeployHatch
                            {
                                MaterialId = HangerHatchId,
                                Pattern = HangerPattern,
                                Angle = Math.PI / 4,
                                PaperSpacing = HangerPaperSpacing,
                                Source = ceilingPart,
                            };
                            hangers.Loops.Add(Rect(h0, fy, h1, slabBottom));
                            view.Hatches.Add(hangers);
                        }
                    }
                }
            }

            // 5. Mặt tường nhìn thấy: cửa / cửa sổ chi tiết, lanh tô, len, phào.

            var xs = new List<double> { outerLeft, innerLeft, innerRight, outerRight };
            var topXs = new List<double>(); // mép thấy / cửa GẦN TRẦN hơn → hàng chi tiết phía trên (04/12 — "ưu tiên dim hướng gần hơn")
            var ys = new List<double> { Y(ssl - slabBelow), Y(ssl), 0, seenTop };
            if (showCeiling && ceilingTop > ceiling + 0.5)
            {
                ys.Add(ceilingTop);
            }

            if (!double.IsNaN(beamBottom))
            {
                ys.Add(beamBottom);
            }

            if (upper.HasValue)
            {
                ys.Add(Y(upper.Value - slabAbove));
                ys.Add(Y(upper.Value));
            }

            var doorSpans = new List<(double X0, double X1)>();
            var openingSpans = new List<(double X0, double X1)>();
            var openingBoxes = new List<(double X0, double Y0, double X1, double Y1)>(); // ô cửa + mã cửa / lanh tô phía trên — ghi chú lớp né
            var detailYs = new List<double> { 0, seenTop };
            detailYs.AddRange(ceilingSpans.Where(c => c.Y > ceiling + 0.5 && c.X1 - c.X0 >= 300).Select(c => c.Y).Distinct()); // cao trần từng cấp giật (hốc khe hẹp không dim)
            double middleX = (xr0 + xr1) / 2;
            detailYs.AddRange(cutOpeningYs.Where(c => c.X < middleX && c.Y > 1 && c.Y < seenTop - 1).Select(c => c.Y));
            var rightDetailYs = new List<double> { 0, seenTop };
            rightDetailYs.AddRange(cutOpeningYs.Where(c => c.X >= middleX && c.Y > 1 && c.Y < seenTop - 1).Select(c => c.Y));
            foreach (RoomOpening opening in input.Openings)
            {
                Vector2 dir = (opening.B - opening.A).Normalized();
                double d = (opening.Center - linePoint).Dot(n);
                if (Math.Abs(dir.Dot(u)) < 0.9 || d <= 0 || d > roomDepth + input.WallMargin + 50)
                {
                    continue;
                }

                double xa = X((opening.A - linePoint).Dot(u));
                double xb = X((opening.B - linePoint).Dot(u));
                double left = Math.Max(xr0, Math.Min(xa, xb));
                double right = Math.Min(xr1, Math.Max(xa, xb));
                if (right - left < SectionCutter.Tol)
                {
                    continue;
                }

                double bottom = Y(opening.Bottom);
                double top = Math.Min(Y(opening.Top), seenTop);
                // Hướng dim gần hơn (người dùng 04/12): cửa đi / cửa thấp → hàng dưới, ô nằm gần trần hơn → hàng trên; cao cửa → bên trái / phải theo phía cửa gần hơn.
                List<double> rowXs = bottom > 1 && (bottom + top) / 2 > seenTop / 2 ? topXs : xs;
                List<double> sideYs = (left + right) / 2 < middleX ? detailYs : rightDetailYs;
                rowXs.Add(left);
                rowXs.Add(right);
                openingSpans.Add((left, right));
                openingBoxes.Add((left - (t * 0.5), bottom - (t * 0.5), right + (t * 0.5), top + (t * 2.4)));
                if (bottom > 1 && bottom < seenTop)
                {
                    ys.Add(bottom);
                    sideYs.Add(bottom);
                }

                ys.Add(top);
                sideYs.Add(top);
                if (!opening.IsWindow)
                {
                    doorSpans.Add((left, right));
                }

                if (opening.Niche)
                {
                    // Hốc trên mặt tường thấy (spec walls/niche.md, sau demo 18/12): khung hốc = polyline kín nét thấy, không mã, không mẫu cửa.
                    if (e.ShowOpenings && right - left > 1 && top - bottom > 1)
                    {
                        AddShape(view, Rect(left, bottom, right, top), true, DeployStroke.Visible, new DeploySource(NicheSourceKind, opening.OpeningId), string.Empty);
                    }

                    continue;
                }

                if (e.ShowOpenings)
                {
                    // Mép bị cắt theo lòng phòng / trần không đo được (B5): đọc ngược chỉ các mép thật của ô cửa.
                    bool leftTrue = Math.Abs(left - Math.Min(xa, xb)) < 0.5;
                    bool rightTrue = Math.Abs(right - Math.Max(xa, xb)) < 0.5;
                    bool topTrue = Math.Abs(top - Y(opening.Top)) < 0.5;
                    DoorSample? seenSample = opening.Style?.Sample(DoorViewKind.Elevation);
                    if (seenSample != null && leftTrue && rightTrue && topTrue && right - left > 1 && top - bottom > 1)
                    {
                        // Mẫu mặt đứng (câu 6): mẫu = mặt nhìn từ phía cửa mở, bản lề bên TRÁI; bản lề hiện bên phải trên hình (cửa lật / nhìn từ phía kia) → lật gương.
                        double hingeX = opening.Hinge == OpeningHinge.End ? xb : xa;
                        double otherX = opening.Hinge == OpeningHinge.End ? xa : xb;
                        bool flip = hingeX > otherX;
                        view.DoorBlocks.Add(DoorBlock(input, opening.Code, DoorViewKind.Elevation, seenSample, DoorSamples.RoundWidth(right - left), top - bottom, // nét đối tác lệch vài phần mm → cùng block
                            new Vector2(flip ? right : left, bottom), flip, new DeploySource("opening", opening.OpeningId), cut: false));
                    }
                    else
                    {
                        DrawOpening(view, opening, left, right, bottom, top, leftTrue && rightTrue, topTrue);
                    }
                }

                if (deploy.ShowOpeningCodes && opening.Code.Length > 0)
                {
                    // Mã cửa trên lanh tô (lanh tô mặc định 24/11 — không chồng nét lanh tô).
                    double above = 0; // mã cửa ngay trên ô cửa (tường nhìn thấy không còn lanh tô nét khuất — 25/11)
                    var code = new DeploySymbol(DeploySymbolKinds.Code, new Vector2((left + right) / 2, top + above + (t * 1.2))) { Source = new DeploySource("opening", opening.OpeningId) };
                    code.Attributes.Add(new DeployAttribute("MA", "Mã cửa", opening.Code, Vector2.Zero, t));
                    view.Symbols.Add(code);
                }
            }

            // Len / phào chỉ ở phần mặt tường THẤY có đoạn phủ (người dùng sửa polyline trên mặt bằng — spec "Len / phào tùy chỉnh"); chưa sửa = đủ, len cắt ở cửa đi.
            List<(double X0, double X1)> FinishSpans(List<RoomRun>? runs, bool cutDoors)
            {
                if (runs is null)
                {
                    return cutDoors ? Subtract(xr0, xr1, doorSpans).ToList() : new List<(double, double)> { (xr0, xr1) };
                }

                var spans = new List<(double, double)>();
                foreach ((double s0, double s1) in FinishRuns.SeenStations(analysis.Points, FinishRuns.Covered(analysis.Points, runs, cutDoors ? input.Openings : null), linePoint, u, n))
                {
                    double a = Math.Max(xr0, Math.Min(X(s0), X(s1)));
                    double b = Math.Min(xr1, Math.Max(X(s0), X(s1)));
                    if (b - a > 1)
                    {
                        spans.Add((a, b));
                    }
                }

                return spans;
            }

            if (room.CorniceHeight > 0 && room.CorniceHeight < ceiling && !deploy.PartHidden(view.Key, CornicePart) && !room.NoCeiling && !HasCeilingMoldings(input)) // không trần → không phào; chỉ trần Phòng thay phào (20/12)
            {
                double yc = ceiling - room.CorniceHeight;
                foreach ((double x0, double x1) in FinishSpans(room.CorniceRuns, cutDoors: false))
                {
                    view.Lines.Add(new DeployLine(new Segment2(new Vector2(x0, yc), new Vector2(x1, yc)), DeployStroke.Thin, wallFinishPart) { Role = DeployLayers.Cornice });
                }
            }

            // Chỉ trần Phòng (CT3, người dùng 20/12 — thay phào): biên dạng cắt ở chỗ đường cắt qua chỉ + nét thấy ngang mỗi bậc biên dạng trên mặt tường nhìn thấy, kể cả tường
            // xiên / gấp khúc và mép trần giật cấp (mỗi chỉ theo cos riêng). Ẩn cùng mắt "Phào" của hình. Len (spec skirting.md, 21/12 — thay nét len cũ) cùng cách, theo SÀN, mắt "Len".
            void AddMoldings(List<DeployMolding> items, string role)
            {
                if (items.Count == 0)
                {
                    return;
                }

                foreach ((double s0, double s1, CeilingMolding molding) in DeployMoldingRules.SeenSpans(items, linePoint, u, n))
                {
                    double a = Math.Max(xr0, Math.Min(X(s0), X(s1)));
                    double b = Math.Min(xr1, Math.Max(X(s0), X(s1)));
                    if (b - a <= 1)
                    {
                        continue;
                    }

                    double slab = Y(molding.Elevation);
                    int away = molding.Away;
                    var moldingPart = new DeploySource(DeployMoldingRules.SourceKind, molding.Id);
                    foreach (double drop in DeployMoldingRules.SeenDrops(molding))
                    {
                        double y = slab + (away * drop);
                        view.Lines.Add(new DeployLine(new Segment2(new Vector2(a, y), new Vector2(b, y)), DeployStroke.Thin, moldingPart) { Role = role });
                    }

                    // Chỉ che nét thấy cạnh tường phía sau (người dùng 21/12): nét đứng nằm trong dải chỉ dừng ở mép chỉ (len: đỉnh len).
                    DeployMoldingRules.HideBehind(view.Lines, new MoldingCover(a, b, slab + (away * molding.Height), slab));
                }

                foreach (MoldingCut cut in DeployMoldingRules.Cuts(items, linePoint, u, n))
                {
                    double x = X(cut.Station);
                    if (x < xMin - 1 || x > xMax + 1)
                    {
                        continue;
                    }

                    // X của hình lật (X = length − (s − lo)): chỉ về phía +u → về phía −X.
                    AddShape(view, DeployMoldingRules.CutOutline(cut.Molding, x, Y(cut.Molding.Elevation), !cut.TowardPlusU, cut.Stretch), true, DeployStroke.Cut,
                        new DeploySource(DeployMoldingRules.SourceKind, cut.Molding.Id), role);
                }
            }

            if (!deploy.PartHidden(view.Key, CornicePart))
            {
                AddMoldings(input.Moldings.Where(m => !m.Molding.IsFloor).ToList(), DeployLayers.Cornice);
            }

            if (!deploy.PartHidden(view.Key, SkirtingPart))
            {
                AddMoldings(input.Moldings.Where(m => m.Molding.IsFloor).ToList(), DeployLayers.Skirting);
            }

            // 5b. Viền (24/11 — "Viền bao chưa đúng như quy chuẩn"): CÙNG viền mặt bằng phòng = nét đứt bao phòng của mặt bằng gốc (layer, kiểu nét, màu, độ dày, bo góc,
            // "cách tường" — mm giấy × tỷ lệ hình), bao phần hình cắt: mặt ngoài tường cắt / đáy sàn dưới / đỉnh sàn trên nới "cách tường". Nét / hatch ra ngoài viền cắt bỏ như
            // trích đoạn. Bấm viền = bảng khổ / tỷ lệ của khung chứa hình (như mặt bằng phòng).
            DeployMarkup markup = deploy.Markup ?? new DeployMarkup();
            double off = Math.Max(0, markup.OffsetPaper) * scale;
            var edgeMin = new Vector2(outerLeft - off, Y(ssl - slabBelow) - off);
            var edgeMax = new Vector2(outerRight + off, topCut + off);
            DeployPolyline outline = FramePolyline(edgeMin.X, edgeMin.Y, edgeMax.X, edgeMax.Y, Math.Max(0, markup.RadiusPaper) * scale, (a, b) => new Vector2(a, b));
            ClipToBorder(view, outline, edgeMin, edgeMax, scale);
            if (!markup.BoxHidden)
            {
                view.Polylines.Add(Border(outline, markup.Line, scale, input.MarkupScale));
            }

            // Khung phần hình.
            Measure(view, t);
            view.BodyMin = view.Min;
            view.BodyMax = view.Max;

            // 6. Ghi chú vật liệu: leader ra ngoài viền (mục 8 dưới) — thay ghi chú cấu tạo trong hình (25/11).

            // 7. Thứ tự từ hình ra (AGENTS.md mục 30, như mặt bằng phòng — người dùng 24/11 "nâng cấp toàn diện mặt cắt theo các quy chuẩn đã thống nhất"):
            // viền → hàng dim 1 cách 1d, mỗi hàng sau +1d → đầu nét trục cách hàng ngoài cùng ½d → bóng (block bóng chung, mục 31). Bên phải: cos cách viền 1d. d = 7 mm giấy.
            // Viền bao toàn hình TK11 (bảng Triển khai) không dùng cho mặt cắt nữa — như mặt bằng phòng.
            double spacing = LayerSpacingPaper * scale;

            // Trục cắt qua (toạ độ x) — hàng trục của dim + bóng.
            IReadOnlyList<AxisCrossing> crossings = input.Grid is null
                ? (IReadOnlyList<AxisCrossing>)Array.Empty<AxisCrossing>()
                : SectionRules.AxisCrossings(new PlacedGrid(input.Grid, 0, 0, 0), linePoint + (u * lo), linePoint + (u * hi), extendAxes: true)
                    .Where(c => length - c.Station >= xMin - 1 && length - c.Station <= xMax + 1).ToList();
            List<double> axisXs = crossings.Select(c => length - c.Station).ToList();
            if (axisXs.Count > 0)
            {
                view.BlockOrigin = new Vector2(axisXs.Min(), 0); // gốc block mặt cắt = trục đầu bên trái × cos sàn (B5)
            }

            // Hàng dim (quy tắc chung RoomDeployRules.DimRows): dưới = chi tiết (tường cắt tới MẶT VỮA · thông thủy · cửa) → trục → tổng (2 trục → bỏ tổng);
            // trái = chi tiết (sàn, bậu, đầu cửa, trần, dầm, sàn trên) → cos tầng (sàn → sàn tầng trên) → tổng.
            // Hàng chi tiết trong cùng dim cả NÉT THẤY (người dùng 04/12: "dim nét tường, thấy, cửa"): mép đứng thấy trong lòng phòng (mép tường / cột / dầm phía sau) — chạm sàn
            // hoặc nằm thấp → hàng dưới, treo gần trần → hàng trên. Mép trùng tường cắt (má cửa, mặt tường) đã có trong hàng.
            foreach ((double x, bool high) in SeenEdgeStations(view.Lines, innerLeft, innerRight, seenTop, cutRects.Select(c => (c.X0, c.X1))))
            {
                (high ? topXs : xs).Add(x);
            }

            int bottomRows = 0;
            int leftRows = 0;
            int topRows = 0;
            int rightRows = 0;
            var noteAvoidYs = new List<double>();
            if (deploy.ShowDims && e.ShowDims)
            {
                var structureX = new List<double> { outerLeft, innerLeft, innerRight, outerRight };
                List<List<double>> rowsX = DimRows(xs, structureX, axisXs);
                for (int i = 0; i < rowsX.Count; i++)
                {
                    double y = edgeMin.Y - (spacing * (i + 1));
                    Chain(view, rowsX[i], x => new Vector2(x, y), new Vector2(0, -1), t, 0, total: false, foot: spacing); // hàng 1: chân tới viền; hàng sau: tới hàng trước
                }

                bottomRows = rowsX.Count;

                // Phía trên (25/11 — "dim đủ 4 hướng"). Người dùng 30/11 "dim chuẩn theo trần": hàng chi tiết trên = tường + các mép đổi cao của trần (giật cấp, khe rèm, khe LED);
                // không vẽ trần → như phía dưới.
                // Mép thấy / cửa gần trần (topXs) dim ở hàng trên; không còn chép hàng dưới lên trên (mỗi mép dim một phía — phía gần hơn, 04/12).
                List<List<double>> rowsTop = DimRows(structureX.Concat(topXs)
                        .Concat(ceilingSpans.Zip(ceilingSpans.Skip(1), (c, next) => (c, next)).Where(p => Math.Abs(p.c.Y - p.next.Y) > 0.5).Select(p => p.c.X1)).ToList(),
                    structureX, axisXs);
                for (int i = 0; i < rowsTop.Count; i++)
                {
                    double y = edgeMax.Y + (spacing * (i + 1));
                    Chain(view, rowsTop[i], x => new Vector2(x, y), new Vector2(0, 1), t, 0, total: false, foot: spacing);
                }

                topRows = rowsTop.Count;

                var overall = room.NoCeiling ? new List<double> { 0 } : new List<double> { 0, ceiling }; // đáy dầm KHÔNG dim (người dùng 25/11: "không cần dim dầm")

                var levels = new List<double> { 0 };
                if (upper.HasValue)
                {
                    overall.Add(Y(upper.Value));
                    levels.Add(Y(upper.Value));
                }

                List<List<double>> rowsY = DimRows(detailYs.Concat(overall).ToList(), overall, levels);
                leftRows = rowsY.Count;
                noteAvoidYs.AddRange(rowsY.SelectMany(r => r));
                for (int i = 0; i < rowsY.Count; i++)
                {
                    double x = edgeMin.X - (spacing * (i + 1));
                    Chain(view, rowsY[i], y => new Vector2(x, y), new Vector2(-1, 0), t, Math.PI / 2, total: false, foot: spacing);
                }

                // Phía phải: chi tiết của tường phải (bậu / đầu ô cửa bị cắt bên phải) → cos tầng → tổng; cos ra ngoài các hàng này.
                List<List<double>> rowsRight = DimRows(rightDetailYs.Concat(overall).ToList(), overall, levels);
                rightRows = rowsRight.Count;
                noteAvoidYs.AddRange(rowsRight.SelectMany(r => r));
                for (int i = 0; i < rowsRight.Count; i++)
                {
                    double x = edgeMax.X + (spacing * (i + 1));
                    Chain(view, rowsRight[i], y => new Vector2(x, y), new Vector2(1, 0), t, Math.PI / 2, total: false, foot: spacing);
                }
            }

            // Trục cao độ (24/11 — "thiếu trục cao độ"): nét trục (như trục lưới) ở cos sàn tầng này + sàn tầng trên, chạy từ mép trái viền qua hình tới mũi ký hiệu cos.
            // Ký hiệu cos theo mẫu (25/11 — spec câu 22): tam giác mặc định, phía phải (ngoài hàng dim phải) hoặc trái (ngoài hàng dim trái, lật gương).
            // Phía theo TỪNG ký hiệu (23/12 — sửa chỉ đổi ký hiệu đang chọn): nét trục của cao độ nào kéo tới ký hiệu của cao độ đó.
            bool MarkLeft(string kind) => LevelMarkRules.LeftSide(deploy.LevelMarks, view.Key, kind);
            double MarkX(string kind) => MarkLeft(kind) ? edgeMin.X - (spacing * (leftRows + 1)) : edgeMax.X + (spacing * (rightRows + 1)); // viền → hàng dim → cos
            bool sunken = Math.Abs(room.LevelElevation - floor) > 0.5;
            var levelLines = new List<(double Y, string Kind)> { (Y(room.LevelElevation), sunken ? LevelMarkRules.Level : LevelMarkRules.Floor) };
            if (upper.HasValue && Y(upper.Value) != levelLines[0].Y)
            {
                levelLines.Add((Y(upper.Value), LevelMarkRules.Upper));
            }

            foreach ((double y, string lineKind) in levelLines)
            {
                bool marksLeft = MarkLeft(lineKind);
                double markX = MarkX(lineKind);
                bool marks = deploy.ShowLevels && !deploy.PartHidden(view.Key, LevelPart); // cos ẩn riêng hình → vạch không kéo ra chỗ ký hiệu
                double from = marks && marksLeft ? markX : edgeMin.X;
                double to = marks && !marksLeft ? markX : edgeMax.X;
                view.Lines.Add(new DeployLine(new Segment2(new Vector2(from, y), new Vector2(to, y)), DeployStroke.Axis));
            }

            if (deploy.ShowLevels && !deploy.PartHidden(view.Key, LevelPart)) // nút mắt Cos trên panel viền của hình (26/11)
            {
                void AddMark(string kind, double y, double elevation, string autoName)
                {
                    LevelMarkLook look = LevelMarkRules.Resolve(deploy.LevelMarks, view.Key, kind, elevation, ProjectRules.FormatCos(elevation), autoName);
                    DeploySymbol mark = LevelMarkTemplates.Build(look.Template, new Vector2(MarkX(kind), y), look.Cos, look.Name, look.ShowName, MarkLeft(kind), scale);
                    mark.Source = new DeploySource(DeploySymbolKinds.Level, kind); // bấm → mini panel cos
                    view.Symbols.Add(mark);
                }

                if (sunken)
                {
                    AddMark(LevelMarkRules.Level, Y(room.LevelElevation), room.LevelElevation, input.LevelName); // hạ cos: cos tầng riêng
                }

                AddMark(LevelMarkRules.Floor, 0, floor, sunken ? string.Empty : input.LevelName);
                // Cos trần không ghi (người dùng 25/11: "bỏ kí hiệu cote 2m8 đi") — cao trần đọc ở hàng dim chi tiết.
                if (upper.HasValue)
                {
                    AddMark(LevelMarkRules.Upper, Y(upper.Value), upper.Value, input.UpperLevelName);
                }
            }

            // Trục: nét từ đỉnh hình xuống đầu nét (½d ngoài hàng dim cuối; không dim → ½d ngoài viền / hình), bóng = block bóng dùng chung với lưới (ADR-0020).
            double tip = edgeMin.Y - (spacing * (bottomRows + 0.5));
            double tick = TPArch.Core.Grids.GridBubble.Reach(scale);
            foreach (AxisCrossing crossing in crossings)
            {
                double x = length - crossing.Station;
                view.Lines.Add(new DeployLine(new Segment2(new Vector2(x, tip), new Vector2(x, edgeMax.Y + (topRows > 0 ? spacing * (topRows + 0.5) : 0))), DeployStroke.Axis));
                view.Symbols.Add(DeploySymbol.GridBubble(new Vector2(x, tip - tick), crossing.Name, scale));
            }

            // 8. Ghi chú vật liệu hoàn thiện (25/11 — người dùng chốt: Multileader, một leader một dòng, chữ ra NGOÀI viền theo phía gần điểm chỉ; cột trái ngoài hàng dim
            // đứng ngoài cùng (căn phải), cột phải ngoài ký hiệu cos (căn trái); thẳng cột, không cắt nhau, né vạch cos / gióng dim).
            List<DeploySymbol> cosMarks = view.Symbols.Where(s => s.Kind == DeploySymbolKinds.Level).ToList();
            double cosRight = cosMarks.Select(s => s.At.X + s.ScaledBounds().Max.X).DefaultIfEmpty(double.NegativeInfinity).Max();
            double cosLeft = cosMarks.Select(s => s.At.X + s.ScaledBounds().Min.X).DefaultIfEmpty(double.PositiveInfinity).Min();
            noteAvoidYs.AddRange(cosMarks.Select(s => s.At.Y));
            if (!deploy.PartHidden(view.Key, NotePart)) // nút mắt Ghi chú trên panel viền của hình (26/11)
            {
                MaterialNotes(view, deploy, room, innerLeft, innerRight, ceiling, showCeiling, openingBoxes, Math.Min(edgeMin.X - (spacing * (leftRows + 1)), cosLeft - spacing),
                    Math.Max(cosRight, edgeMax.X + (spacing * rightRows)) + spacing, noteAvoidYs, t);
            }

            if (deploy.ShowTitles)
            {
                view.TitleBlock = TitleBelow(view, view.Title, scaleText, t);
            }

            HideBehindCuts(view, deploy.PartShown(view.Key, HiddenLinePart));
            AssignRoles(view);
            RemoveDuplicateLines(view);
            OrderSectionLines(view);
            Measure(view, t);
            return view;
        }

        /// <summary>Cắt nét (trừ nét trục) theo viền kín <paramref name="border"/>, hatch theo khung chữ nhật của viền — phần ra ngoài viền bỏ (như trích đoạn).</summary>
        private static void ClipToBorder(RoomViewDrawing view, DeployPolyline border, Vector2 min, Vector2 max, double scale)
        {
            List<Vector2> path = DeployMarkupRules.Flatten(border, Math.Max(0.5, scale * 0.05));
            List<DeployLine> lines = view.Lines.ToList();
            view.Lines.Clear();
            foreach (DeployLine line in lines)
            {
                if (line.Kind == DeployStroke.Axis)
                {
                    view.Lines.Add(line);
                    continue;
                }

                foreach (Segment2 piece in PolygonClip.SegmentInPolygon(line.Line, path, 0.5))
                {
                    view.Lines.Add(line.With(piece));
                }
            }

            // Khối cắt polyline kín (28/11) cắt theo khung viền như hatch; hình bị cắt thì cạnh đo không còn đúng → bỏ khóa đo của nó.
            foreach (DeployPolyline shape in view.Polylines.Where(p => p.Closed && p.Kind != DeployStroke.Frame && p.Bulges.All(b => Math.Abs(b) < 1e-9)).ToList())
            {
                List<Vector2> clipped = PolygonClip.ToRect(shape.Points, min.X, min.Y, max.X, max.Y).ToList();
                if (clipped.Count < 3)
                {
                    view.Polylines.Remove(shape);
                    continue;
                }

                bool same = clipped.Count == shape.Points.Count && clipped.All(p => shape.Points.Any(q => q.DistanceTo(p) < 1e-6));
                if (!same)
                {
                    shape.Points.Clear();
                    shape.Points.AddRange(clipped);
                    shape.Bulges.Clear();
                    shape.Bulges.AddRange(clipped.Select(_ => 0.0));
                    shape.Measures.Clear();
                }
            }

            foreach (DeployHatch hatch in view.Hatches.ToList())
            {
                List<List<Vector2>> loops = hatch.Loops.Select(l => PolygonClip.ToRect(l, min.X, min.Y, max.X, max.Y).ToList()).ToList();
                hatch.Loops.Clear();
                if (loops.Count == 0 || loops[0].Count < 3)
                {
                    view.Hatches.Remove(hatch);
                    continue;
                }

                hatch.Loops.AddRange(loops.Where(l => l.Count >= 3));
            }
        }

        /// <summary>
        /// Đoạn sàn kết cấu (toạ độ x hình cắt) ở cos <paramref name="top"/>: sàn THẬT của mô hình (mặt trên ± 60) cắt theo đường cắt; mô hình chưa có sàn ở đó → dưới phòng + tường
        /// bao (<paramref name="fallback"/> = mặt ngoài → mặt ngoài). Không vẽ sàn ở chỗ mặt bằng không có sàn (24/11).
        /// </summary>
        /// Mỗi đoạn mang nguồn = SÀN GỐC của mô hình (R6 — bấm sàn trên mặt cắt → mini panel sàn, sửa thẳng mô hình); đoạn dự phòng (chưa có sàn) mang <paramref name="fallbackSource"/>.
        private static List<(double X0, double X1, DeploySource Source)> SlabSpans(RoomDeployInput input, double top, Vector2 linePoint, Vector2 u, Vector2 n, double lo, double hi,
            Func<double, double> x, (double X0, double X1) fallback, DeploySource fallbackSource)
        {
            var spans = new List<(double X0, double X1, DeploySource Source)>();
            foreach (SectionSolid slab in input.Solids.Where(s => s.Kind == SolidKinds.Slab && Math.Abs(s.Top - top) <= 60 && s.Footprint.Count >= 3))
            {
                double[] depths = slab.Footprint.Select(p => (p - linePoint).Dot(n)).ToArray();
                double[] stations = slab.Footprint.Select(p => (p - linePoint).Dot(u)).ToArray();
                var source = new DeploySource(SolidKinds.Slab, slab.SourceId);
                foreach ((double s0, double s1) in SectionCutter.CutIntervals(slab.Footprint, depths, stations))
                {
                    double a = Math.Max(lo, s0);
                    double b = Math.Min(hi, s1);
                    if (b - a > SectionCutter.Tol)
                    {
                        spans.Add((Math.Min(x(a), x(b)), Math.Max(x(a), x(b)), source));
                    }
                }
            }

            if (spans.Count == 0)
            {
                spans.Add((Math.Min(fallback.X0, fallback.X1), Math.Max(fallback.X0, fallback.X1), fallbackSource));
                return spans;
            }

            // Gộp đoạn cùng sàn liền / chồng, và đoạn của sàn khác chồng lên (nguồn = đoạn trước); hai sàn chỉ chạm mép → giữ riêng (bấm đúng sàn nào ra sàn đó).
            var merged = new List<(double X0, double X1, DeploySource Source)>();
            foreach ((double a, double b, DeploySource source) in spans.OrderBy(sp => sp.X0))
            {
                if (merged.Count > 0)
                {
                    (double X0, double X1, DeploySource Source) last = merged[merged.Count - 1];
                    bool same = last.Source.Kind == source.Kind && last.Source.Id == source.Id;
                    if ((same && a <= last.X1 + 0.5) || a < last.X1 - 0.5)
                    {
                        merged[merged.Count - 1] = (last.X0, Math.Max(last.X1, b), last.Source);
                        continue;
                    }
                }

                merged.Add((a, b, source));
            }

            return merged;
        }

        /// <summary>
        /// Thứ tự nét chồng nhau của mặt cắt (người dùng 25/11: "nét bê tông nằm trên nét tường gạch, nét tường gạch nằm trên nét vữa"): vữa / lớp mỏng của tường vẽ trước, rồi lõi
        /// tường, rồi bê tông (sàn, dầm, cột, lanh tô) — nét vẽ sau nằm trên. Các nét khác giữ thứ tự cũ (sắp xếp ổn định).
        /// </summary>
        public static void OrderSectionLines(RoomViewDrawing view)
        {
            int Rank(string role, DeploySource source, DeployStroke kind) => role == DeployLayers.Slab || role == DeployLayers.Beam || role == DeployLayers.Column ? 2
                : source.Kind == SolidKinds.Wall && kind == DeployStroke.Thin ? 0 : 1;
            List<DeployLine> ordered = view.Lines.Select((l, i) => (Line: l, Index: i)).OrderBy(x => Rank(x.Line.Role, x.Line.Source, x.Line.Kind)).ThenBy(x => x.Index)
                .Select(x => x.Line).ToList();
            view.Lines.Clear();
            view.Lines.AddRange(ordered);

            // Khối cắt là polyline kín (28/11) — cùng thứ tự vữa → gạch → bê tông (bản vẽ vẽ nét rời trước, polyline sau: bê tông luôn nằm trên).
            List<DeployPolyline> shapes = view.Polylines.Select((p, i) => (Shape: p, Index: i)).OrderBy(x => Rank(x.Shape.Role, x.Shape.Source, x.Shape.Kind)).ThenBy(x => x.Index)
                .Select(x => x.Shape).ToList();
            view.Polylines.Clear();
            view.Polylines.AddRange(shapes);
        }

        /// <summary>
        /// Khử nét khuất theo khối cắt (người dùng 04/12, ảnh "MẶT CẮT B": tường 100 bị cắt giữa phòng mà cửa phía sau, lớp sàn, tấm trần, ty treo vẽ xuyên qua): mọi thứ không
        /// nằm trên mặt cắt đều ở PHÍA SAU nó, nên khối cắt (tường / vữa / cột / dầm / sàn / lanh tô — polyline kín lồi) che hết: nét thấy, cửa thấy, đồ, len / phào và lớp hoàn
        /// thiện sàn / trần (lớp hoàn thiện dừng ở mặt tường — thứ tự ưu tiên: khối kết cấu cắt → lớp hoàn thiện → nét thấy). Polyline bị che một phần thành các polyline hở (không vẽ
        /// nét theo biên khối cắt — tránh nét trùng), giữ nét đo từng cạnh; hatch (ty treo, lớp sàn) trừ phần khối cắt. Đối tượng không bị che giữ NGUYÊN (không đổi chữ ký vẽ lại).
        /// <paramref name="dashed"/>: phần NÉT THẤY bị che vẽ nét đứt (<see cref="DeployStroke.Hidden"/>) thay vì bỏ hẳn.
        /// </summary>
        public static void HideBehindCuts(RoomViewDrawing view, bool dashed = false)
        {
            if (view is null)
            {
                return;
            }

            const double inset = -0.5; // co khối cắt 0,5 mm: nét nằm đúng trên mặt khối (mép cửa sát mặt tường) không bị bỏ
            var structural = new HashSet<string>(StringComparer.Ordinal) { SolidKinds.Wall, SolidKinds.Column, SolidKinds.Beam, SolidKinds.Slab, DeployParts.Slab, LintelSourceKind, DeployParts.PartnerWall };
            bool Straight(DeployPolyline p) => p.Bulges.All(b => Math.Abs(b) < 1e-9);
            bool IsCutter(DeployPolyline p) => p.Closed && p.Points.Count >= 3 && Straight(p) && (p.Kind == DeployStroke.Cut || p.Kind == DeployStroke.Thin)
                && (structural.Contains(p.Source.Kind) || p.Role == DeployLayers.Slab || p.Role == DeployLayers.Beam || p.Role == DeployLayers.Column) && IsConvex(p.Points);
            List<DeployPolyline> cutterShapes = view.Polylines.Where(IsCutter).ToList();
            if (cutterShapes.Count == 0)
            {
                return;
            }

            List<IReadOnlyList<Vector2>> cutters = cutterShapes.Select(p => (IReadOnlyList<Vector2>)p.Points).ToList();
            var finishSources = new HashSet<string>(StringComparer.Ordinal) { DeployParts.Floor, DeployParts.Ceiling, DeployParts.WallFinish, "room" };
            bool SeenKind(DeployStroke kind) => kind == DeployStroke.Visible || kind == DeployStroke.Furniture || kind == DeployStroke.Hidden || kind == DeployStroke.Thin;
            bool IsTarget(DeployStroke kind, DeploySource source, bool preview) => !preview && kind != DeployStroke.Axis && kind != DeployStroke.Frame && kind != DeployStroke.Outline
                && (finishSources.Contains(source.Kind) || (!structural.Contains(source.Kind) && source.Kind != "opening" && SeenKind(kind))
                    || (kind == DeployStroke.Visible || kind == DeployStroke.Hidden || kind == DeployStroke.Furniture));
            bool Dashable(DeployStroke kind) => dashed && (kind == DeployStroke.Visible || kind == DeployStroke.Furniture);

            // Nét rời.
            var lines = new List<DeployLine>();
            foreach (DeployLine line in view.Lines)
            {
                if (!IsTarget(line.Kind, line.Source, line.PreviewOnly))
                {
                    lines.Add(line);
                    continue;
                }

                List<Segment2> kept = ConvexClip.Outside(line.Line, cutters, inset, Tolerance.Length);
                if (kept.Count == 1 && kept[0].Start.DistanceTo(line.Line.Start) < 1e-9 && kept[0].End.DistanceTo(line.Line.End) < 1e-9)
                {
                    lines.Add(line);
                    continue;
                }

                lines.AddRange(kept.Select(line.With));
                if (Dashable(line.Kind))
                {
                    lines.AddRange(SegmentsMinus(new[] { line.Line }, kept, 0.01).Select(s => new DeployLine(s, DeployStroke.Hidden, line.Source)));
                }
            }

            view.Lines.Clear();
            view.Lines.AddRange(lines);

            // Polyline (cửa thấy, lớp sàn / trần…): cạnh bị che bỏ, phần còn lại nối thành polyline hở.
            var shapes = new List<DeployPolyline>();
            foreach (DeployPolyline shape in view.Polylines)
            {
                if (cutterShapes.Contains(shape) || !Straight(shape) || shape.Points.Count < 2 || !IsTarget(shape.Kind, shape.Source, false))
                {
                    shapes.Add(shape);
                    continue;
                }

                List<Segment2> edges = Polyline2.Segments(shape.Points, shape.Closed).ToList();
                var pieces = new List<(Segment2 Piece, int Edge)>();
                bool cut = false;
                for (int k = 0; k < edges.Count; k++)
                {
                    List<Segment2> kept = ConvexClip.Outside(edges[k], cutters, inset, Tolerance.Length);
                    cut |= kept.Count != 1 || kept[0].Start.DistanceTo(edges[k].Start) > 1e-9 || kept[0].End.DistanceTo(edges[k].End) > 1e-9;
                    pieces.AddRange(kept.Select(s => (s, k)));
                    if (Dashable(shape.Kind))
                    {
                        view.Lines.AddRange(SegmentsMinus(new[] { edges[k] }, kept, 0.01).Select(s => new DeployLine(s, DeployStroke.Hidden, shape.Source)));
                    }
                }

                if (!cut)
                {
                    shapes.Add(shape);
                    continue;
                }

                // Nối các mảnh liền nhau (cuối mảnh trước = đầu mảnh sau) thành chuỗi; polyline kín: chuỗi cuối nối vòng về chuỗi đầu.
                var chains = new List<List<(Segment2 Piece, int Edge)>>();
                foreach ((Segment2 piece, int edge) in pieces)
                {
                    if (chains.Count > 0 && chains[chains.Count - 1][chains[chains.Count - 1].Count - 1].Piece.End.DistanceTo(piece.Start) < 1e-6)
                    {
                        chains[chains.Count - 1].Add((piece, edge));
                    }
                    else
                    {
                        chains.Add(new List<(Segment2, int)> { (piece, edge) });
                    }
                }

                if (shape.Closed && chains.Count > 1 && chains[chains.Count - 1][chains[chains.Count - 1].Count - 1].Piece.End.DistanceTo(chains[0][0].Piece.Start) < 1e-6)
                {
                    chains[chains.Count - 1].AddRange(chains[0]);
                    chains.RemoveAt(0);
                }

                foreach (List<(Segment2 Piece, int Edge)> chain in chains)
                {
                    var open = new DeployPolyline { Closed = false, Kind = shape.Kind, Source = shape.Source, Width = shape.Width, Line = shape.Line, Role = shape.Role };
                    open.Points.Add(chain[0].Piece.Start);
                    foreach ((Segment2 piece, int edge) in chain)
                    {
                        open.Points.Add(piece.End);
                        open.Bulges.Add(0);
                        if (shape.Measures.Count == edges.Count)
                        {
                            open.Measures.Add(shape.Measures[edge]);
                        }
                    }

                    open.Bulges.Add(0);
                    if (open.Measures.Count > 0)
                    {
                        open.Measures.Add(string.Empty);
                    }

                    shapes.Add(open);
                }
            }

            view.Polylines.Clear();
            view.Polylines.AddRange(shapes);

            // Hatch không phải của khối cắt (ty treo, lớp sàn…) trừ phần khối cắt.
            bool SameBox(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b) =>
                Math.Abs(a.Min(p => p.X) - b.Min(p => p.X)) < 0.5 && Math.Abs(a.Max(p => p.X) - b.Max(p => p.X)) < 0.5
                && Math.Abs(a.Min(p => p.Y) - b.Min(p => p.Y)) < 0.5 && Math.Abs(a.Max(p => p.Y) - b.Max(p => p.Y)) < 0.5;
            var hatches = new List<DeployHatch>();
            foreach (DeployHatch hatch in view.Hatches)
            {
                if (hatch.Solid || hatch.PreviewOnly || hatch.Loops.Count == 0 || hatch.Outer.Count < 3 || structural.Contains(hatch.Source.Kind) || cutters.Any(c => SameBox(c, hatch.Outer)))
                {
                    hatches.Add(hatch);
                    continue;
                }

                List<IReadOnlyList<IReadOnlyList<Vector2>>> regions = new List<IReadOnlyList<IReadOnlyList<Vector2>>> { hatch.Loops.Select(l => (IReadOnlyList<Vector2>)l).ToList() };
                foreach (IReadOnlyList<Vector2> cutter in cutters)
                {
                    regions = regions.SelectMany(r => ConvexClip.Subtract(r, cutter)).ToList();
                }

                if (regions.Count == 1 && ReferenceEquals(regions[0][0], hatch.Loops[0]))
                {
                    hatches.Add(hatch);
                    continue;
                }

                foreach (IReadOnlyList<IReadOnlyList<Vector2>> region in regions)
                {
                    var piece = new DeployHatch
                    {
                        MaterialId = hatch.MaterialId, Pattern = hatch.Pattern, Scale = hatch.Scale, PaperSpacing = hatch.PaperSpacing, Angle = hatch.Angle, Solid = hatch.Solid,
                        FixedScale = hatch.FixedScale, Source = hatch.Source, PreviewOnly = hatch.PreviewOnly,
                    };
                    piece.Loops.AddRange(region.Select(l => l.ToList()));
                    hatches.Add(piece);
                }
            }

            view.Hatches.Clear();
            view.Hatches.AddRange(hatches);
        }

        /// <summary>Đa giác lồi (mọi góc rẽ cùng chiều, bỏ đỉnh thẳng hàng).</summary>
        private static bool IsConvex(IReadOnlyList<Vector2> points)
        {
            int n = points.Count;
            int sign = 0;
            for (int i = 0; i < n; i++)
            {
                double cross = (points[(i + 1) % n] - points[i]).Cross(points[(i + 2) % n] - points[(i + 1) % n]);
                if (Math.Abs(cross) < 1e-6)
                {
                    continue;
                }

                int s = Math.Sign(cross);
                if (sign != 0 && s != sign)
                {
                    return false;
                }

                sign = s;
            }

            return sign != 0;
        }

        /// <summary>Phần của các đoạn <paramref name="all"/> KHÔNG nằm trên (thẳng hàng, lệch ≤ <paramref name="tolerance"/>) đoạn nào của <paramref name="visible"/>.</summary>
        public static List<Segment2> SegmentsMinus(IEnumerable<Segment2> all, IEnumerable<Segment2> visible, double tolerance)
        {
            List<Segment2> shown = (visible ?? Enumerable.Empty<Segment2>()).Where(s => s.Length > Tolerance.Length).ToList();
            var result = new List<Segment2>();
            foreach (Segment2 segment in all ?? Enumerable.Empty<Segment2>())
            {
                double length = segment.Length;
                if (length <= Tolerance.Length)
                {
                    continue;
                }

                Vector2 u = segment.Direction;
                var covered = new List<(double From, double To)>();
                foreach (Segment2 s in shown)
                {
                    if (Math.Abs(u.Cross(s.Direction)) > 1e-6 || Math.Abs((s.Start - segment.Start).Cross(u)) > tolerance || Math.Abs((s.End - segment.Start).Cross(u)) > tolerance)
                    {
                        continue;
                    }

                    double a = (s.Start - segment.Start).Dot(u), b = (s.End - segment.Start).Dot(u);
                    covered.Add((Math.Max(0, Math.Min(a, b)), Math.Min(length, Math.Max(a, b))));
                }

                double cursor = 0;
                foreach ((double from, double to) in covered.Where(c => c.To > c.From).OrderBy(c => c.From))
                {
                    if (from - cursor > Tolerance.Length)
                    {
                        result.Add(new Segment2(segment.Start + (u * cursor), segment.Start + (u * from)));
                    }

                    cursor = Math.Max(cursor, to);
                }

                if (length - cursor > Tolerance.Length)
                {
                    result.Add(new Segment2(segment.Start + (u * cursor), segment.End));
                }
            }

            return result;
        }

        /// <summary>
        /// KHÔNG vẽ nét trùng nhau (người dùng 28/11: "nghiêm cấm tool tạo ra các nét trùng nhau như vậy, lưu vào quy chuẩn" — mặt cắt có nét thấy chồng 3–4 lần do nhiều đoạn tường
        /// cùng sinh): bỏ nét rời trùng một nét rời trước nó, hoặc nằm gọn trên một cạnh polyline (thẳng hàng, lệch ≤ 4 mm — sai số bản vẽ <see cref="Tolerance.Draft"/>, 16/12). Nét đo được (đọc ngược) và nét trục giữ.
        /// Hai polyline kín kề nhau dùng chung cạnh là đúng (mỗi cấu kiện một polyline kín).
        /// </summary>
        public static void RemoveDuplicateLines(RoomViewDrawing view)
        {
            if (view is null)
            {
                return;
            }

            const double tol = Tolerance.Draft; // 16/12: mặt bằng thật lệch vài mm → nét thấy song song cách ≤ 4 mm là trùng (hai đầu nằm trong dải, không đòi song song tuyệt đối)
            bool Covers(Segment2 outer, Segment2 inner)
            {
                if (outer.Length < tol || Math.Abs(outer.Direction.Cross(inner.Direction)) > 0.05 // lệch hướng ≤ ~3°
                    || Math.Abs((inner.Start - outer.Start).Cross(outer.Direction)) > tol || Math.Abs((inner.End - outer.Start).Cross(outer.Direction)) > tol)
                {
                    return false;
                }

                Vector2 u = outer.Direction;
                double a = (inner.Start - outer.Start).Dot(u), b = (inner.End - outer.Start).Dot(u);
                return Math.Min(a, b) >= -tol && Math.Max(a, b) <= outer.Length + tol;
            }

            // Nét đậm hơn không bị nét mảnh "che": mặt sàn hoàn thiện (nét cắt) trùng cạnh lớp gạch lát (nét mảnh) vẫn giữ — chỉ bỏ nét bị nét bằng / đậm hơn phủ.
            int Weight(DeployStroke kind) => kind == DeployStroke.Cut ? 3 : kind == DeployStroke.Visible || kind == DeployStroke.Outline ? 2 : 1;
            List<(Segment2 Edge, int Weight)> edges = view.Polylines.Where(p => p.Kind != DeployStroke.Frame && p.Bulges.All(b => Math.Abs(b) < 1e-9))
                .SelectMany(p => Polyline2.Segments(p.Points, p.Closed).Select(e => (e, Weight(p.Kind)))).ToList();
            // Xét nét đậm trước (thứ tự vẽ giữ nguyên): nét mảnh đứng trước nét đậm trùng nó cũng được bỏ.
            var kept = new List<DeployLine>();
            foreach (DeployLine line in view.Lines.OrderByDescending(l => Weight(l.Kind)).ToList())
            {
                int weight = Weight(line.Kind);
                bool keep = line.Kind == DeployStroke.Axis || line.Measure.Length > 0 || line.PreviewOnly
                    || (!kept.Any(k => k.Kind != DeployStroke.Axis && !k.PreviewOnly && Weight(k.Kind) >= weight && Covers(k.Line, line.Line))
                        && !edges.Any(e => e.Weight >= weight && Covers(e.Edge, line.Line)));
                if (keep)
                {
                    kept.Add(line);
                }
            }

            var keep2 = new HashSet<DeployLine>(kept);
            List<DeployLine> ordered = view.Lines.Where(keep2.Contains).ToList();
            view.Lines.Clear();
            view.Lines.AddRange(MergeCollinear(ordered));
        }

        /// <summary>
        /// Gộp nét rời thẳng hàng chồng / nối tiếp nhau thành MỘT nét (người dùng 04/12: "gộp các đoạn thẳng trùng nhau hoặc nối tiếp đồng phẳng thành 1 nét đơn liền mạch") — chỉ
        /// nét cùng loại, cùng vai trò layer, cùng cấu kiện nguồn (bấm vẫn ra đúng mini panel), không nét đo / trục / xem trước. Không có gì để gộp → giữ nguyên từng nét.
        /// </summary>
        private static List<DeployLine> MergeCollinear(List<DeployLine> lines)
        {
            const double tol = Tolerance.Draft; // lệch ngang ≤ 4 mm, hở ≤ 4 mm → một nét (16/12)
            bool Mergeable(DeployLine l) => l.Kind != DeployStroke.Axis && !l.PreviewOnly && l.Measure.Length == 0 && l.Line.Length > tol;
            var result = new List<DeployLine>();
            var used = new HashSet<int>();
            // So trong từng nhóm cùng loại / vai trò / cấu kiện (mặt bằng có hàng nghìn nét đồ — không so chéo mọi cặp).
            var groups = new Dictionary<(DeployStroke, string, string, string), List<int>>();
            for (int i = 0; i < lines.Count; i++)
            {
                if (Mergeable(lines[i]))
                {
                    var key = (lines[i].Kind, lines[i].Role, lines[i].Source.Kind, lines[i].Source.Id);
                    if (!groups.TryGetValue(key, out List<int>? list))
                    {
                        list = new List<int>();
                        groups[key] = list;
                    }

                    list.Add(i);
                }
            }

            for (int i = 0; i < lines.Count; i++)
            {
                if (used.Contains(i))
                {
                    continue;
                }

                DeployLine line = lines[i];
                if (!Mergeable(line))
                {
                    result.Add(line);
                    continue;
                }

                Vector2 origin = line.Line.Start, u = line.Line.Direction;
                double from = 0, to = line.Line.Length;
                bool grew = true, merged = false;
                while (grew)
                {
                    grew = false;
                    foreach (int j in groups[(line.Kind, line.Role, line.Source.Kind, line.Source.Id)])
                    {
                        DeployLine other = lines[j];
                        if (j <= i || used.Contains(j) || Math.Abs(u.Cross(other.Line.Direction)) > 0.05
                            || Math.Abs((other.Line.Start - origin).Cross(u)) > tol || Math.Abs((other.Line.End - origin).Cross(u)) > tol)
                        {
                            continue;
                        }

                        double a = (other.Line.Start - origin).Dot(u), b = (other.Line.End - origin).Dot(u);
                        if (Math.Min(a, b) > to + tol || Math.Max(a, b) < from - tol)
                        {
                            continue; // rời nhau
                        }

                        from = Math.Min(from, Math.Min(a, b));
                        to = Math.Max(to, Math.Max(a, b));
                        used.Add(j);
                        grew = merged = true;
                    }
                }

                result.Add(merged ? line.With(new Segment2(origin + (u * from), origin + (u * to))) : line);
            }

            return result;
        }

        /// <summary>Một khối tường cắt trên hình (toạ độ hình) — vữa được nối dài lên mặt dầm / mép sàn trước khi vẽ.</summary>
        private sealed class CutRect
        {
            public CutRect(double x0, double x1, double y0, double y1, string material, DeploySource source, bool core, string role)
            {
                X0 = Math.Min(x0, x1);
                X1 = Math.Max(x0, x1);
                Y0 = y0;
                Y1 = y1;
                Material = material;
                Source = source;
                Core = core;
                Role = role;
            }

            public double X0 { get; }

            public double X1 { get; }

            public double Y0 { get; set; }

            public double Y1 { get; set; }

            public string Material { get; }

            public DeploySource Source { get; }

            public bool Core { get; }

            public string Role { get; }
        }

        /// <summary>Ô cửa bị đường cắt đi qua (station lõi tường, cao độ tuyệt đối) — vẽ khung / kính / cánh cắt.</summary>
        private sealed class OpeningCut
        {
            public OpeningCut(double s0, double s1, double bottom, double top, bool window, string openingId, double face0 = double.NaN, double face1 = double.NaN)
            {
                Face0 = double.IsNaN(face0) ? s0 : face0;
                Face1 = double.IsNaN(face1) ? s1 : face1;
                S0 = s0;
                S1 = s1;
                Bottom = bottom;
                Top = top;
                Window = window;
                OpeningId = openingId ?? string.Empty;
            }

            public double S0 { get; }

            public double S1 { get; }

            public double Bottom { get; }

            public double Top { get; }

            public bool Window { get; }

            /// <summary>Lỗ thủng (ký hiệu "Ô thủng"): không khung / cánh, vẫn có dim bậu + đỉnh lỗ và nét má lỗ (26/11).</summary>
            public bool Hole { get; set; }

            public string OpeningId { get; }

            /// <summary>Mặt hoàn thiện hai phía tường (station, kể cả vữa) — nét thấy mép ô cửa phía sau mặt cắt.</summary>
            public double Face0 { get; }

            public double Face1 { get; }

            /// <summary>Hốc tường (spec walls/niche.md): <see cref="S0"/>–<see cref="S1"/> = phần sâu của hốc; vẽ mặt bên hốc = polyline kín nét thấy, có dim bậu / đỉnh.</summary>
            public bool Niche { get; set; }

            /// <summary>Lỗ mở của mô hình (mẫu mặt cắt, mã cửa); null = khối mở không tìm thấy lỗ mở.</summary>
            public WallOpening? Opening { get; set; }

            /// <summary>Mặt <see cref="Face0"/> nằm phía cửa mở (mẫu mặt cắt áp sát mặt này — câu 5).</summary>
            public bool SwingAtFace0 { get; set; } = true;
        }

        /// <summary>
        /// Khung / kính / cánh cửa ở chỗ tường bị cắt qua ô cửa (25/11 — mặt cắt chỉ thấy khoảng trống): cửa sổ = khung cắt (sâu ≤ 60, giữa lõi tường) + nét kính giữa; cửa đi =
        /// khuôn trên (sâu ≤ 100, cao 50) + cánh đóng dày 40. Layer cửa. <paramref name="x0"/> &lt; <paramref name="x1"/> = mép lõi tường trên hình cắt.
        /// </summary>
        public static List<(List<Vector2> Rect, DeployStroke Kind)> CutOpeningShapes(double x0, double x1, double y0, double y1, bool window)
        {
            var shapes = new List<(List<Vector2>, DeployStroke)>();
            double w = x1 - x0;
            double h = y1 - y0;
            if (w <= 1 || h <= 1)
            {
                return shapes;
            }

            double cx = (x0 + x1) / 2;
            if (window)
            {
                double f = Math.Min(60, w * 0.6);
                shapes.Add((Rect(cx - (f / 2), y0, cx + (f / 2), y1), DeployStroke.Cut));
                shapes.Add((new List<Vector2> { new Vector2(cx, y0), new Vector2(cx, y1) }, DeployStroke.Thin)); // kính
                return shapes;
            }

            double depth = Math.Min(100, w);
            double head = Math.Min(50, h * 0.1);
            double leaf = Math.Min(40, w * 0.5);
            shapes.Add((Rect(cx - (depth / 2), y1 - head, cx + (depth / 2), y1), DeployStroke.Cut)); // khuôn trên
            shapes.Add((Rect(cx - (leaf / 2), y0 + Math.Min(10, h * 0.05), cx + (leaf / 2), y1 - head), DeployStroke.Cut)); // cánh đóng
            return shapes;
        }

        /// <summary>
        /// Cắt một tường bằng đường cắt: mỗi đoạn tường cắt được → lõi (vật liệu tường) + trát hai phía (vữa trát) — khoảng station + cao độ. Cửa / lỗ mở tại chỗ cắt (24/11) →
        /// lõi + trát hở đúng khoảng cao của lỗ; trên đỉnh lỗ là lanh tô bê tông (<paramref name="lintel"/>: cao, bật / tắt) nếu còn đủ chỗ dưới đỉnh tường.
        /// </summary>
        /// <summary>
        /// Phần hốc tường trong khoảng cắt [<paramref name="s0"/>, <paramref name="s1"/>] của thân tường (station theo đường cắt): từ mặt có hốc vào đúng sâu (theo góc cắt), từ bậu tới
        /// đỉnh (kẹp dưới đỉnh tường). Spec walls/niche.md.
        /// </summary>
        private static List<(double F0, double F1, double Lo, double Hi, bool AtS0, WallNiche Niche)> NicheSpans(Wall wall, Vector2 linePoint, Vector2 u, double s0, double s1, double top)
        {
            var spans = new List<(double, double, double, double, bool, WallNiche)>();
            if (wall.Niches is null || wall.Niches.Count == 0)
            {
                return spans;
            }

            foreach (NicheCutHit hit in NicheRules.CutAt(wall, linePoint + (u * ((s0 + s1) / 2))))
            {
                double cos = Math.Abs(hit.Inward.Dot(u));
                if (cos < 0.05)
                {
                    continue; // đường cắt chạy dọc tường
                }

                double face = (hit.Face - linePoint).Dot(u);
                bool atS0 = Math.Abs(face - s0) <= Math.Abs(face - s1);
                double along = hit.Depth / cos;
                double f0 = atS0 ? s0 : Math.Max(s0, s1 - along);
                double f1 = atS0 ? Math.Min(s1, s0 + along) : s1;
                WallNiche niche = hit.Host.Niche;
                double lo = wall.BaseElevation + Math.Max(0, niche.Sill);
                double hi = Math.Min(top, lo + niche.Height);
                if (f1 - f0 >= SectionCutter.Tol && hi - lo >= SectionCutter.Tol)
                {
                    spans.Add((f0, f1, lo, hi, atS0, niche));
                }
            }

            return spans;
        }

        private static void CutWall(Wall wall, Vector2 linePoint, Vector2 u, Vector2 n, double rlo, double rhi, double reach, double ssl, double floor, double ceiling,
            double? topLimit, LintelSettings lintel, Func<string, string>? symbolOf,
            List<(double S0, double S1, string Material, DeploySource Source, bool Core, double Y0, double Y1, string Role)> result,
            List<OpeningCut> openingCuts)
        {
            var source = new DeploySource(SolidKinds.Wall, wall.Id);
            double wallTop = wall.BaseElevation + Math.Max(0, wall.Height);
            double top = topLimit.HasValue ? Math.Min(wallTop, topLimit.Value) : wallTop;
            foreach (SectionSolid solid in SectionSolids.FromWall(wall))
            {
                if (solid.Footprint.Count < 4)
                {
                    continue;
                }

                double[] depths = solid.Footprint.Select(p => (p - linePoint).Dot(n)).ToArray();
                double[] stations = solid.Footprint.Select(p => (p - linePoint).Dot(u)).ToArray();
                foreach ((double s0, double s1) in SectionCutter.CutIntervals(solid.Footprint, depths, stations))
                {
                    if (s1 < rlo - reach || s0 > rhi + reach || s1 - s0 < SectionCutter.Tol)
                    {
                        continue;
                    }

                    // Trát hai phía: phía nào của tường nằm trước s0 / sau s1 (mặt trái = footprint[3]→[2]).
                    Vector2 rightStart = solid.Footprint[0];
                    Vector2 dir = (solid.Footprint[1] - rightStart).Normalized();
                    var faces = new List<(double Edge, double Sign, WallFinish Finish)>();
                    foreach ((double edge, double sign) in new[] { (s0, -1.0), (s1, 1.0) })
                    {
                        Vector2 probe = linePoint + (u * (edge + (sign * 1)));
                        WallFinish finish = dir.Cross(probe - rightStart) > 0 ? wall.Finishes.Left : wall.Finishes.Right;
                        if (finish.IsApplied && finish.Thickness > 0)
                        {
                            faces.Add((edge, sign, finish));
                        }
                    }

                    // Tường có vữa → lỗ mở được bọc vữa trên (dưới lanh tô) + dưới (trên bậu) (25/11 — "trường hợp tường có lớp vữa thì trên dưới cửa phải có lớp vữa").
                    double wrap = faces.Count > 0 ? faces.Max(f => f.Finish.Thickness) : 0;
                    List<SolidOpening> hits = SectionCutter.OpeningsHit(solid, linePoint + (u * ((s0 + s1) / 2))).ToList();
                    // Ô cửa của mô hình = ô HOÀN THIỆN (người dùng 25/11: "kích thước khi thêm lớp vữa — vd là 900 chứ không phải 915"): lỗ trong lõi tường rộng hơn mỗi phía
                    // một lớp vữa (vữa bọc nằm NGOÀI ô cửa), lanh tô đặt trên lớp vữa trên.
                    List<(double Lo, double Hi)> finished = hits.Select(o => (o.Bottom, o.Top)).ToList();
                    bool HasSill(double lo) => lo - wall.BaseElevation > 1;
                    List<(double Lo, double Hi)> gaps = finished.Select(g => (Lo: g.Lo - (HasSill(g.Lo) ? wrap : 0), Hi: g.Hi + wrap)).ToList();
                    var hitOpenings = new List<(WallOpening? Opening, bool Window)>(); // đà trên / dưới theo từng cửa (spec deploy-components câu 4)
                    foreach (SolidOpening hit in hits)
                    {
                        // Loại cửa (25/11 — tường cắt qua cửa chỉ thấy khoảng trống): cửa sổ (có bậu / ký hiệu cửa sổ) → khung + kính; cửa đi → khuôn + cánh; lỗ thủng → trống.
                        // Khung nằm giữa hai mặt vữa bọc (bậu / đầu cửa hoàn thiện — dim tới mặt hoàn thiện, mục 30).
                        WallOpening? wo = wall.Openings?.FirstOrDefault(o => string.Equals(o.Id, hit.Id, StringComparison.Ordinal));
                        string symbol = wo is null ? string.Empty : !string.IsNullOrEmpty(wo.Symbol) ? wo.Symbol : symbolOf?.Invoke(wo.DoorTypeId ?? string.Empty) ?? string.Empty;
                        bool window = symbol == DoorSymbol.Window || symbol == DoorSymbol.Glass || (symbol.Length == 0 && HasSill(hit.Bottom));
                        hitOpenings.Add((wo, window && symbol != DoorSymbol.Hole));
                        double lo = hit.Bottom;
                        double hi = hit.Top;
                        if (hi - lo > SectionCutter.Tol)
                        {
                            // Lỗ thủng cũng vào (26/11 — người dùng: "kiểm tra nét, dim khi cắt qua lỗ trống"): trước đó bỏ hẳn → mặt cắt qua lỗ không dim bậu / đỉnh, không nét má.
                            double face0 = s0 - faces.Where(x => x.Sign < 0).Select(x => x.Finish.Thickness).DefaultIfEmpty(0).Max();
                            double face1 = s1 + faces.Where(x => x.Sign > 0).Select(x => x.Finish.Thickness).DefaultIfEmpty(0).Max();
                            // Phía cửa mở (mẫu mặt cắt áp sát mặt đó): mặt trước s0 nằm bên trái / phải đường tường — cùng cách xét lớp trát ở trên.
                            Vector2 probe0 = linePoint + (u * (s0 - 1));
                            string side0 = dir.Cross(probe0 - rightStart) > 0 ? OpeningSwing.Left : OpeningSwing.Right;
                            openingCuts.Add(new OpeningCut(s0, s1, lo, hi, window && symbol != DoorSymbol.Hole, wo?.Id ?? hit.Id, face0, face1)
                            {
                                Hole = symbol == DoorSymbol.Hole,
                                Opening = wo,
                                SwingAtFace0 = string.Equals(wo?.Swing ?? OpeningSwing.Left, side0, StringComparison.OrdinalIgnoreCase),
                            });
                        }
                    }

                    var lintels = new List<(double Lo, double Hi)>();
                    var lintelOwners = new List<string>(); // mã cửa của từng lanh tô — bấm lanh tô trên hình → mini panel lanh tô (R5)
                    if (lintel.Enabled && lintel.Height > 0)
                    {
                        for (int g = 0; g < gaps.Count; g++)
                        {
                            (double gapLo, double gapHi) = gaps[g];
                            (WallOpening? opening, bool isWindow) = hitOpenings[g];
                            if (Components.LintelRules.HasTop(opening) && gapHi + lintel.Height <= top + 1e-6)
                            {
                                lintels.Add((gapHi, gapHi + lintel.Height));
                                lintelOwners.Add(hits[g].Id);
                            }

                            // Đà dưới bậu (cửa sổ mặc định có — người dùng 28/11 câu 4): cùng cao lanh tô, ngay dưới lớp vữa trên bậu.
                            if (HasSill(finished[g].Lo) && Components.LintelRules.HasBottom(opening, isWindow) && gapLo - lintel.Height >= Math.Max(ssl, wall.BaseElevation) - 1e-6)
                            {
                                lintels.Add((gapLo - lintel.Height, gapLo));
                                lintelOwners.Add(hits[g].Id);
                            }
                        }
                    }

                    // Hốc tường (spec walls/niche.md): đường cắt qua miệng hốc → phần tường phía mặt có hốc lõm đúng sâu từ bậu tới đỉnh, lanh tô trên (đà dưới nếu bật) sâu bằng hốc;
                    // phần sau lưng hốc giữ nguyên. Mặt bên hốc phía sau đường cắt = polyline kín nét thấy (người dùng 18/12).
                    List<(double F0, double F1, double Lo, double Hi, bool AtS0, WallNiche Niche)> niches = NicheSpans(wall, linePoint, u, s0, s1, top);
                    foreach ((double f0, double f1, double nlo, double nhi, bool _, WallNiche niche) in niches)
                    {
                        openingCuts.Add(new OpeningCut(f0, f1, nlo, nhi, false, niche.Id, f0, f1) { Hole = true, Niche = true });
                    }

                    var marks = new List<double> { s0, s1 };
                    marks.AddRange(niches.SelectMany(x => new[] { x.F0, x.F1 }));
                    marks = marks.OrderBy(x => x).Distinct().ToList();
                    for (int m = 0; m + 1 < marks.Count; m++)
                    {
                        double a = marks[m], b = marks[m + 1];
                        if (b - a < SectionCutter.Tol)
                        {
                            continue;
                        }

                        var covering = niches.Where(x => x.F0 <= a + SectionCutter.Tol && x.F1 >= b - SectionCutter.Tol).ToList();
                        var nicheLintels = new List<(double Lo, double Hi, string Id)>();
                        if (lintel.Enabled && lintel.Height > 0)
                        {
                            foreach ((double _, double _, double nlo, double nhi, bool _, WallNiche niche) in covering)
                            {
                                if (niche.LintelTop && nhi + lintel.Height <= top + 1e-6)
                                {
                                    nicheLintels.Add((nhi, nhi + lintel.Height, niche.Id));
                                }

                                if (niche.LintelBottom && nlo - lintel.Height >= Math.Max(ssl, wall.BaseElevation) - 1e-6)
                                {
                                    nicheLintels.Add((nlo - lintel.Height, nlo, niche.Id));
                                }
                            }
                        }

                        IEnumerable<(double, double)> holes = gaps.Concat(lintels).Concat(covering.Select(x => (x.Lo, x.Hi))).Concat(nicheLintels.Select(x => (x.Lo, x.Hi)));
                        foreach ((double y0, double y1) in SectionCutter.Subtract(ssl, top, holes))
                        {
                            result.Add((a, b, wall.Hatch ? wall.MaterialId : string.Empty, source, true, y0, y1, string.Empty));
                        }

                        for (int l = 0; l < lintels.Count; l++)
                        {
                            (double y0, double y1) = lintels[l];
                            result.Add((a, b, ConstructionMaterials.Concrete, new DeploySource(LintelSourceKind, lintelOwners[l]), true, y0, y1, DeployLayers.Beam));
                        }

                        foreach ((double y0, double y1, string id) in nicheLintels.Where(x => !lintels.Any(l => l.Lo < x.Hi - 1e-6 && l.Hi > x.Lo + 1e-6)))
                        {
                            result.Add((a, b, ConstructionMaterials.Concrete, new DeploySource(LintelSourceKind, id), true, y0, y1, DeployLayers.Beam));
                        }
                    }

                    if (wrap > 0)
                    {
                        foreach ((double openLo, double openHi) in finished)
                        {
                            result.Add((s0, s1, ConstructionMaterials.Plaster, source, false, openHi, openHi + wrap, string.Empty)); // vữa dưới lanh tô
                            if (HasSill(openLo))
                            {
                                result.Add((s0, s1, ConstructionMaterials.Plaster, source, false, openLo - wrap, openLo, string.Empty)); // vữa trên bậu
                            }
                        }
                    }

                    // Mặt vữa: ngoài phòng từ sàn kết cấu, trong phòng từ mặt sàn hoàn thiện — cả hai lên tới đỉnh tường (25/11 — "thiếu nét vữa": vữa trong không còn dừng ở trần);
                    // phần bọc mặt dầm / mép sàn nối tiếp ở hình cắt (Section). Hở theo lỗ mở đã bọc vữa.
                    foreach ((double edge, double sign, WallFinish finish) in faces)
                    {
                        double f0 = sign < 0 ? edge - finish.Thickness : edge;
                        double f1 = sign < 0 ? edge : edge + finish.Thickness;
                        bool inner = (f0 + f1) / 2 > rlo - 1 && (f0 + f1) / 2 < rhi + 1;
                        double y0 = inner ? floor : ssl;
                        double y1 = top;
                        if (!finish.FullHeight && finish.Height > 0)
                        {
                            y1 = Math.Min(y1, wall.BaseElevation + finish.Height);
                        }

                        IEnumerable<(double, double)> faceHoles = finished.Concat(niches.Where(x => sign < 0 ? x.F0 <= s0 + SectionCutter.Tol : x.F1 >= s1 - SectionCutter.Tol)
                            .Select(x => (x.Lo, x.Hi))); // vữa mặt có hốc hở ở miệng hốc
                        foreach ((double p0, double p1) in SectionCutter.Subtract(y0, y1, faceHoles))
                        {
                            if (p1 - p0 > SectionCutter.Tol)
                            {
                                result.Add((f0, f1, ConstructionMaterials.Plaster, source, false, p0, p1, string.Empty));
                            }
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Cửa / cửa sổ trên mặt tường nhìn thấy: CHỈ biên dạng ô cửa đúng kích thước, một polyline kín (người dùng 30/11: cửa chưa gán đúng model thì không vẽ khuôn, cánh mở, mã).
        /// Không bậu, không lanh tô.
        /// </summary>
        private static void DrawOpening(RoomViewDrawing view, RoomOpening opening, double left, double right, double bottom, double top, bool sidesTrue = true, bool topTrue = true)
        {
            var source = new DeploySource("opening", opening.OpeningId);
            AddShape(view, Rect(left, bottom, right, top), true, DeployStroke.Visible, source, DeployLayers.Door, SectionMeasures.Opening(opening.OpeningId),
                new[] { true, sidesTrue, topTrue, sidesTrue });
            // Lanh tô nét khuất trên tường nhìn thấy: KHÔNG vẽ (người dùng 25/11 — "không cần vẽ lanh tô cửa nét đứt của diện tường thấy"); lanh tô chỉ hiện ở tường bị cắt.
        }

        /// <summary>
        /// Block cửa theo mẫu (spec door-views.md): giãn mẫu đúng cỡ (<see cref="DoorSamples.Fit"/>), nét → polyline layer cửa (nét cắt trên mặt cắt, nét thấy trên mặt đứng, nét đứt
        /// → nét khuất), hatch → vật liệu ⚙ Tiêu chuẩn (câu 4; vật liệu không hatch → bỏ, hatch lạ giữ mẫu gốc).
        /// </summary>
        /// <summary>
        /// Block cửa theo mẫu đặt ngoài hình triển khai (bảng cửa — spec project/door-board.md B2; cửa vẽ thẳng trên mặt cắt / mặt đứng): cùng tên / nét / tham số động như cửa trên hình triển khai.
        /// </summary>
        /// <param name="mirror">Bản chèn sẽ bị lật (mẫu có chữ → block riêng đã lật sẵn nét).</param>
        /// <param name="cut">Nét cắt (cửa trên mặt cắt) thay vì nét thấy.</param>
        /// <param name="sectionDepth">Mặt cắt: bề sâu theo tường; null = đúng bề sâu mẫu.</param>
        public static DeployDoorBlock SampleDoorBlock(string code, string viewKind, DoorSample sample, double width, double height, Vector2 at, DeploySource source, bool mirror = false, bool cut = false,
            double? sectionDepth = null) => DoorBlock(null!, code, viewKind, sample, width, height, at, mirror, source, cut, sectionDepth);

        private static DeployDoorBlock DoorBlock(RoomDeployInput input, string code, string viewKind, DoorSample sample, double width, double height, Vector2 at, bool mirror,
            DeploySource source, bool cut, double? sectionDepth = null)
        {
            var block = new DeployDoorBlock
            {
                Source = source,
                Name = DoorSamples.BlockName(code, viewKind, sample, width, height, sectionDepth),
                Position = at,
                Mirror = mirror,
                View = viewKind,
                Width = viewKind == DoorViewKind.Section ? sectionDepth ?? sample.Width : width, // mặt cắt: bề sâu mẫu (khớp bề dày tường ≤ 4 mm — 16/12)
                Height = height,
            };
            if (sample.Dynamic is DoorSampleDynamic dynamic && dynamic.Block.Length > 0)
            {
                block.Dynamic = dynamic.Clone();
                block.Dynamic.Values = DoorSamples.DynamicValues(sample, width, height);
            }

            List<DoorSampleShape> fitted = DoorSamples.Fit(sample, width, height, sectionDepth);
            if (mirror && fitted.Any(s => s.IsText))
            {
                // Mẫu có chữ: block riêng đã lật nét (chữ giữ đọc xuôi) thay vì chèn tỷ lệ −1.
                fitted = DoorSamples.MirrorAboutY(fitted);
                block.Mirror = false;
                block.MirroredContent = true;
                block.Name += DeployDoorBlock.MirroredSuffix;
            }

            foreach (DoorSampleShape shape in fitted)
            {
                if (shape.IsText)
                {
                    List<BulgePoint>? spot = shape.Points().FirstOrDefault();
                    if (spot != null && spot.Count > 0)
                    {
                        block.Texts.Add(new DeployDoorText { Text = shape.Text, Center = spot[0].Point, Height = shape.TextHeight, Angle = shape.Angle });
                    }

                    continue;
                }

                List<List<BulgePoint>> loops = shape.Points().Where(l => l.Count >= 2).ToList();
                if (shape.IsHatch)
                {
                    // Hatch giữ ĐÚNG mẫu / góc / mật độ như mẫu vẽ (ảnh 30/11: kính GOST_GLASS bị nhận nhầm vật liệu "BT lót" → dày đặc, mất góc 45°); layer hatch theo ⚙.
                    var hatch = new DeployHatch
                    {
                        Pattern = shape.Pattern,
                        Angle = shape.Angle,
                        Scale = shape.Scale > 0 ? shape.Scale : 1,
                        FixedScale = shape.Scale > 0,
                        PaperSpacing = Hatching.HatchDensity.DefaultPaperSpacing,
                        Source = source,
                    };
                    hatch.Loops.AddRange(loops.Select(l => DoorSamples.Flatten(l, true)).Where(l => l.Count >= 3));
                    if (hatch.Loops.Count > 0)
                    {
                        block.Hatches.Add(hatch);
                    }

                    continue;
                }

                foreach (List<BulgePoint> loop in loops)
                {
                    var polyline = new DeployPolyline
                    {
                        Closed = shape.Closed,
                        Kind = shape.Hidden ? DeployStroke.Hidden : cut ? DeployStroke.Cut : DeployStroke.Visible,
                        Source = source,
                        Role = shape.Hidden ? string.Empty : DeployLayers.Door,
                    };
                    polyline.Points.AddRange(loop.Select(p => p.Point));
                    polyline.Bulges.AddRange(loop.Select(p => p.Bulge));
                    block.Polylines.Add(polyline);
                }
            }

            return block;
        }

        /// <summary>Khối cột suy từ nét cột của nền đối tác (mã "nen:col:…").</summary>
        public static bool IsPartnerColumn(SectionSolid solid) =>
            solid != null && solid.Kind == SolidKinds.Column && (solid.SourceId ?? string.Empty).StartsWith(PartnerColumnPrefix, StringComparison.Ordinal);

        /// <summary>Tiền tố mã khối cột nền đối tác.</summary>
        public const string PartnerColumnPrefix = "nen:col:";

        /// <summary>
        /// Bề ngang của mặt cắt phòng (trạm dọc đường cắt): đoạn đường cắt nằm TRONG phòng chứa điểm cắt (28/11 — ảnh thử "phần bị thừa so với trích đoạn mb": phòng chữ L, bề
        /// ngang lấy cả phòng nên mặt cắt chạy xuyên tường sang phòng bên, trần vắt qua tường giữa, thấy cả cửa phòng bên). Đường cắt không cắt phòng → cả bề ngang phòng như cũ.
        /// </summary>
        public static (double Lo, double Hi) SectionSpan(IReadOnlyList<Vector2> room, Vector2 linePoint, Vector2 u, Vector2 n)
        {
            List<double> stations = room.Select(p => (p - linePoint).Dot(u)).ToList();
            List<double> depths = room.Select(p => (p - linePoint).Dot(n)).ToList();
            List<(double S0, double S1)> inside = SectionCutter.CutIntervals(room, depths, stations).Where(x => x.S1 - x.S0 > SectionCutter.Tol).ToList();
            (double S0, double S1)? hit = inside.Where(x => x.S0 <= SectionCutter.Tol && x.S1 >= -SectionCutter.Tol).Select(x => ((double, double)?)x).FirstOrDefault()
                ?? inside.OrderByDescending(x => x.S1 - x.S0).Select(x => ((double, double)?)x).FirstOrDefault();
            return hit is (double lo, double hi) ? (lo, hi) : (stations.Min(), stations.Max());
        }

        /// <summary>
        /// Bậc nhỏ nhất (mm) giữa hai mặt kề nhau để mép giữa chúng là NÉT THẤY trên mặt cắt (13/12, người dùng: "tăng khả năng phán đoán sai số … cột và tường có thể không trùng
        /// trên mặt bằng"): nét mặt bằng vẽ chưa chuẩn (cột / tường lệch vài chục mm), lớp vữa phủ liền mặt cột — không phải bậc thật. Trước 13/12: 5 mm.
        /// </summary>
        public const double SeenStepSlack = 30;

        /// <summary>
        /// Mép đứng ở trạm <paramref name="station"/> có THẤY được trên mặt cắt không (28/11): nhìn thẳng từ đường cắt (chiều sâu 0) vào, mặt gặp đầu tiên ngay bên trái và ngay bên
        /// phải mép (lệch ±2 mm) phải khác chiều sâu (> <see cref="SeenStepSlack"/>) — có bậc thật (góc phòng thụt, đầu tường ngắn, cột nhô). Mép nằm sau một mặt tường liền (mặt sau
        /// tường ngang bị tường gần hơn che) → hai bên cùng gặp mặt đó → không vẽ. <paramref name="outlines"/> = biên phòng + vết tường, toạ độ (trạm, chiều sâu).
        /// </summary>
        public static bool SeenEdge(IReadOnlyList<IReadOnlyList<Vector2>> outlines, double station)
        {
            double left = FirstFace(outlines, station - 2);
            double right = FirstFace(outlines, station + 2);
            if (double.IsPositiveInfinity(left) && double.IsPositiveInfinity(right))
            {
                return false;
            }

            return double.IsPositiveInfinity(left) || double.IsPositiveInfinity(right) || Math.Abs(left - right) > SeenStepSlack;
        }

        /// <summary>
        /// Khối (cột) có cạnh song song và lệch mặt tường <paramref name="faces"/> (vết lõi tường) không quá <paramref name="slack"/> → cạnh dời về đúng mặt tường (13/12 — "nét trên mặt
        /// bằng người dùng vẽ chưa chuẩn, khiến cột và tường có thể không trùng"). Mặt tường phải chạy dọc cạnh cột (chồng nhau, hoặc nối tiếp cách không quá <paramref name="slack"/>).
        /// Chỉ cho hình cắt / nhìn thấy — dữ liệu mô hình giữ nguyên. Không cạnh nào gần → trả chính khối.
        /// </summary>
        public static SectionSolid SnapToFaces(SectionSolid solid, IReadOnlyList<IReadOnlyList<Vector2>> faces, double slack = SeenStepSlack)
        {
            List<Vector2> points = solid?.Footprint ?? new List<Vector2>();
            int count = points.Count;
            if (solid is null || count < 3 || solid.Curved || faces is null)
            {
                return solid!;
            }

            var shift = new Vector2[count];
            bool moved = false;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = points[i];
                Vector2 edge = points[(i + 1) % count] - a;
                double length = edge.Length;
                if (length < 1)
                {
                    continue;
                }

                Vector2 dir = edge / length;
                Vector2 normal = dir.PerpendicularLeft();
                double best = double.PositiveInfinity;
                foreach (IReadOnlyList<Vector2> face in faces)
                {
                    for (int j = 0; j < face.Count; j++)
                    {
                        Vector2 p = face[j];
                        Vector2 q = face[(j + 1) % face.Count];
                        double faceLength = (q - p).Length;
                        if (faceLength < 1 || Math.Abs(dir.Cross((q - p) / faceLength)) > 0.02)
                        {
                            continue; // không song song (lệch quá ~1°)
                        }

                        double offset = (p - a).Dot(normal);
                        double t0 = Math.Min((p - a).Dot(dir), (q - a).Dot(dir));
                        double t1 = Math.Max((p - a).Dot(dir), (q - a).Dot(dir));
                        if (Math.Abs(offset) <= Tolerance.Length || Math.Abs(offset) > slack || Math.Abs(offset) >= Math.Abs(best) || t1 < -slack || t0 > length + slack)
                        {
                            continue;
                        }

                        best = offset;
                    }
                }

                if (!double.IsPositiveInfinity(best))
                {
                    shift[i] += normal * best;
                    shift[(i + 1) % count] += normal * best;
                    moved = true;
                }
            }

            return moved
                ? new SectionSolid(solid.Kind, points.Select((p, i) => p + shift[i]).ToList(), solid.Bottom, solid.Top, solid.Openings, solid.Arc, solid.Sequence)
                {
                    SourceKind = solid.SourceKind,
                    SourceId = solid.SourceId,
                }
                : solid;
        }

        /// <summary>
        /// Mép đứng cao tới <paramref name="top"/> ở trạm <paramref name="station"/> nằm BẰNG mặt bên cạnh (không bậc thật — <see cref="SeenEdge"/>): chỉ xét khối cao tới đỉnh mép
        /// (tường thấp trước cột không che phần cột phía trên). <paramref name="faces"/> = vết khối (trạm, chiều sâu) + cao độ đỉnh.
        /// </summary>
        public static bool FlushEdge(IEnumerable<(IReadOnlyList<Vector2> Outline, double Top)> faces, double station, double top) =>
            !SeenEdge((faces ?? Enumerable.Empty<(IReadOnlyList<Vector2>, double)>()).Where(f => f.Top >= top - SectionCutter.Tol).Select(f => f.Outline).ToList(), station);

        /// <summary>Chiều sâu mặt gặp đầu tiên (&gt; 1 mm) khi nhìn thẳng ở trạm <paramref name="station"/>; không gặp → +∞.</summary>
        private static double FirstFace(IReadOnlyList<IReadOnlyList<Vector2>> outlines, double station)
        {
            double best = double.PositiveInfinity;
            foreach (IReadOnlyList<Vector2> outline in outlines ?? Array.Empty<IReadOnlyList<Vector2>>())
            {
                for (int i = 0; i < outline.Count; i++)
                {
                    Vector2 a = outline[i];
                    Vector2 b = outline[(i + 1) % outline.Count];
                    if ((a.X - station) * (b.X - station) > 0 || Math.Abs(b.X - a.X) < 1e-9)
                    {
                        continue; // cạnh không cắt đường nhìn (hoặc song song — mép của nó tính ở cạnh kề)
                    }

                    double depth = a.Y + ((b.Y - a.Y) * (station - a.X) / (b.X - a.X));
                    if (depth > 1 && depth < best)
                    {
                        best = depth;
                    }
                }
            }

            return best;
        }

        /// <summary>
        /// Một polyline (thẳng) liền mạch của hình: đỉnh <paramref name="points"/>, kín hay hở, vai trò layer. <paramref name="measure"/> ≠ null → hình chữ nhật đo được như
        /// <see cref="AddRect(RoomViewDrawing, List{Vector2}, DeployStroke, DeploySource, string?, bool, bool, bool, bool)"/>: cạnh dưới → phải → trên → trái, cạnh nào bật trong
        /// <paramref name="measured"/> mang khóa "&lt;measure&gt;:bottom|right|top|left@toạ độ" (B5).
        /// </summary>
        private static DeployPolyline AddShape(RoomViewDrawing view, List<Vector2> points, bool closed, DeployStroke kind, DeploySource source, string role,
            string? measure = null, bool[]? measured = null)
        {
            var shape = new DeployPolyline { Closed = closed, Kind = kind, Source = source, Role = role ?? string.Empty };
            shape.Points.AddRange(points);
            shape.Bulges.AddRange(points.Select(_ => 0.0));
            if (measure != null && closed && points.Count == 4)
            {
                string[] names = { SectionMeasures.Bottom, SectionMeasures.Right, SectionMeasures.Top, SectionMeasures.Left };
                for (int i = 0; i < 4; i++)
                {
                    bool horizontal = i == 0 || i == 2;
                    shape.Measures.Add(measured is null || (i < measured.Length && measured[i])
                        ? SectionMeasures.Format(measure + ":" + names[i], horizontal ? points[i].Y : points[i].X)
                        : string.Empty);
                }
            }

            view.Polylines.Add(shape);
            return shape;
        }

        private static IEnumerable<ConstructionLayer> FloorLayers(Room room) =>
            room.FloorLayers.Count > 0
                ? room.FloorLayers
                : room.FloorFinishThickness > 0
                    ? new[] { new ConstructionLayer("Lớp hoàn thiện", ConstructionMaterials.Screed, room.FloorFinishThickness) }
                    : Array.Empty<ConstructionLayer>();

        private static IEnumerable<ConstructionLayer> CeilingLayers(Room room) =>
            room.CeilingLayers.Count > 0
                ? room.CeilingLayers
                : room.CeilingThickness > 0
                    ? new[] { new ConstructionLayer("Trần", ConstructionMaterials.Gypsum, room.CeilingThickness) }
                    : Array.Empty<ConstructionLayer>();

        /// <summary>Dày sàn tại cos <paramref name="top"/>: sàn thật của mô hình (mặt trên ± 60 mm, chồng phòng) → dày phòng → mặc định ⚙ Tiêu chuẩn.</summary>
        private static double SlabThickness(RoomDeployInput input, Room room, double top)
        {
            (Vector2 min, Vector2 max) = Box(input.Room.Points, 0);
            SectionSolid? slab = input.Solids.FirstOrDefault(s => s.Kind == SolidKinds.Slab && Math.Abs(s.Top - top) <= 60 && Overlaps(s.Footprint, min, max));
            if (slab != null && slab.Top - slab.Bottom > 1)
            {
                return slab.Top - slab.Bottom;
            }

            return room.SlabThickness > 0 ? room.SlabThickness : Math.Max(1, input.Construction?.SlabThickness ?? 120);
        }

        /// <summary>Khoảng từ điểm giữa cạnh đi vào trong phòng (ngược pháp tuyến) tới biên đối diện gần nhất; không cắt → bề sâu phòng theo phương đó.</summary>
        public static double InwardDepth(IReadOnlyList<Vector2> polygon, Vector2 from, Vector2 outward)
        {
            Vector2 dir = -outward;
            Vector2 origin = from + (dir * 1);
            double best = double.MaxValue;
            for (int i = 0; i < polygon.Count; i++)
            {
                var edge = new Segment2(polygon[i], polygon[(i + 1) % polygon.Count]);
                var ray = new Segment2(origin, origin + dir);
                if (ray.TryIntersectLines(edge, out _, out double tRay, out double tEdge) && tRay > Tolerance.Length && tEdge >= -1e-9 && tEdge <= 1 + 1e-9)
                {
                    best = Math.Min(best, tRay + 1);
                }
            }

            if (best < double.MaxValue)
            {
                return best;
            }

            double extent = polygon.Max(p => (from - p).Dot(outward));
            return Math.Max(extent, 100);
        }

        // ---------- Xếp hình (TK11) ----------

        /// <summary>
        /// Quanh mặt bằng: A trên, B phải, C dưới, D trái (B / D cùng chân sàn); hàng ngang: chân sàn mọi mặt cắt thẳng hàng; lưới: mặt bằng trái, mặt cắt 2 cột phải.
        /// Chỗ đặt bắt theo lưới 5 mm giấy. Kịch bản: hàng bên phải.
        /// </summary>
        private static void Arrange(List<RoomViewDrawing> views, RoomDeploy deploy, string layout, double t, double scale)
        {
            double gap = deploy.Gap > 0 ? deploy.Gap : t * 4; // 10 mm giấy
            double snap = 5 * scale;
            RoomViewDrawing plan = views[0];
            plan.Offset = Vector2.Zero;
            var placed = new List<RoomViewDrawing> { plan };
            List<RoomViewDrawing> sections = views.Where(v => v.Kind == RoomViewDrawing.ElevationKind).ToList();
            List<RoomViewDrawing> scenarios = views.Where(v => v.Kind == RoomViewDrawing.ScenarioKind).ToList();
            Vector2 Snap(Vector2 p) => new Vector2(Math.Round(p.X / snap) * snap, Math.Round(p.Y / snap) * snap);

            if (layout == RoomDeployLayouts.Row || layout == RoomDeployLayouts.Grid)
            {
                int columns = layout == RoomDeployLayouts.Grid ? 2 : Math.Max(1, sections.Count);
                double sectionHeight = sections.Count > 0 ? sections.Max(s => s.Max.Y - s.Min.Y) : 0;
                double startX = plan.Max.X + gap;
                double rowTop = (plan.Min.Y + plan.Max.Y) / 2;
                double baseline = sections.Count > 0 ? rowTop - ((sections.Max(s => s.Max.Y) + sections.Min(s => s.Min.Y)) / 2) : 0;
                if (layout == RoomDeployLayouts.Grid)
                {
                    baseline = plan.Max.Y - sections.Select(s => s.Max.Y).DefaultIfEmpty(0).Max();
                }

                var columnWidths = new double[columns];
                for (int i = 0; i < sections.Count; i++)
                {
                    columnWidths[i % columns] = Math.Max(columnWidths[i % columns], sections[i].Max.X - sections[i].Min.X);
                }

                for (int i = 0; i < sections.Count; i++)
                {
                    int column = i % columns;
                    int row = i / columns;
                    double x = startX + columnWidths.Take(column).Sum() + (gap * column);
                    double y = baseline - (row * (sectionHeight + gap));
                    sections[i].Offset = Snap(new Vector2(x - sections[i].Min.X, y));
                    placed.Add(sections[i]);
                }
            }
            else
            {
                double planMidX = (plan.Min.X + plan.Max.X) / 2;
                double planMidY = (plan.Min.Y + plan.Max.Y) / 2;
                foreach (RoomViewDrawing view in sections.OrderBy(v => v.Side == 1 || v.Side == 3 ? 1 : 0))
                {
                    Vector2 step;
                    double midX = (view.Min.X + view.Max.X) / 2;
                    double bodyMidY = (view.BodyMin.Y + view.BodyMax.Y) / 2;
                    switch (view.Side)
                    {
                        case 0:
                            view.Offset = new Vector2(planMidX - midX, plan.Max.Y + gap - view.Min.Y);
                            step = new Vector2(0, 1);
                            break;
                        case 1:
                            view.Offset = new Vector2(plan.Max.X + gap - view.Min.X, planMidY - bodyMidY);
                            step = new Vector2(1, 0);
                            break;
                        case 2:
                            view.Offset = new Vector2(planMidX - midX, plan.Min.Y - gap - view.Max.Y);
                            step = new Vector2(0, -1);
                            break;
                        default:
                            view.Offset = new Vector2(plan.Min.X - gap - view.Max.X, planMidY - bodyMidY);
                            step = new Vector2(-1, 0);
                            break;
                    }

                    view.Offset = Snap(view.Offset);
                    for (int guard = 0; guard < 200 && placed.Any(p => Overlap(p, view, gap / 2)); guard++)
                    {
                        view.Offset += step * snap * 2;
                    }

                    placed.Add(view);
                }
            }

            if (scenarios.Count > 0)
            {
                double right = placed.Max(v => v.PlacedMax.X) + (gap * 2);
                double top = placed.Max(v => v.PlacedMax.Y);
                foreach (RoomViewDrawing view in scenarios)
                {
                    view.Offset = Snap(new Vector2(right - view.Min.X, top - view.Max.Y));
                    right = view.PlacedMax.X + gap;
                }
            }
        }

        private static bool Overlap(RoomViewDrawing a, RoomViewDrawing b, double pad) =>
            a.PlacedMin.X - pad < b.PlacedMax.X && b.PlacedMin.X - pad < a.PlacedMax.X
            && a.PlacedMin.Y - pad < b.PlacedMax.Y && b.PlacedMin.Y - pad < a.PlacedMax.Y;

        // ---------- Viền bao (TK11) ----------

        /// <summary>
        /// Viền chữ nhật (bán kính 0) hoặc bo góc: polyline kín đi ngược kim đồng hồ, góc bo là cung 90° (bulge tan(π/8)) — đoạn thẳng và cung nối liền, không hở / chồng.
        /// Toạ độ trong khung (a, b) đổi ra cục bộ bằng <paramref name="map"/>.
        /// </summary>
        public static DeployPolyline FramePolyline(double a0, double b0, double a1, double b1, double radius, Func<double, double, Vector2> map)
        {
            var frame = new DeployPolyline { Closed = true, Kind = DeployStroke.Frame };
            double r = Math.Max(0, Math.Min(radius, Math.Min(a1 - a0, b1 - b0) / 2 - 1e-6));
            if (r <= 1e-6)
            {
                foreach ((double a, double b) in new[] { (a0, b0), (a1, b0), (a1, b1), (a0, b1) })
                {
                    frame.Points.Add(map(a, b));
                    frame.Bulges.Add(0);
                }

                return frame;
            }

            double k = Math.Tan(Math.PI / 8);
            (double A, double B, double Bulge)[] points =
            {
                (a0 + r, b0, 0), (a1 - r, b0, k), (a1, b0 + r, 0), (a1, b1 - r, k),
                (a1 - r, b1, 0), (a0 + r, b1, k), (a0, b1 - r, 0), (a0, b0 + r, k),
            };
            foreach ((double a, double b, double bulge) in points)
            {
                frame.Points.Add(map(a, b));
                frame.Bulges.Add(bulge);
            }

            return frame;
        }

        // ---------- Chung ----------

        /// <summary>Mô tả cấu kiện nguồn cho dòng thông tin khi chọn (TK12).</summary>
        private static void Describe(RoomDeployInput input, RoomDeployDrawing drawing)
        {
            Room room = input.Room;
            drawing.Sources[room.Id ?? string.Empty] = $"Phòng {room.Number} {room.Name} · {RoomRules.Area(room):0.00} m² · trần {room.CeilingHeight:0} · cos {ProjectRules.FormatCos(room.FloorElevation)}";
            foreach (Wall wall in input.Walls)
            {
                drawing.Sources[wall.Id ?? string.Empty] = $"Tường {wall.Name} · dày {wall.Thickness:0} · cao {wall.Height:0}";
            }

            foreach (RoomOpening opening in input.Openings)
            {
                drawing.Sources[opening.OpeningId] = opening.Niche
                    ? $"Hốc{(opening.Code.Length > 0 ? " " + opening.Code : string.Empty)} · {opening.Width:0}×{opening.Height:0} · bậu {opening.Sill:0}"
                    : $"{(opening.IsWindow ? "Cửa sổ" : "Cửa")} {opening.Code} · {opening.Width:0}×{opening.Height:0} · bậu {opening.Sill:0}";
            }

            foreach (SectionSolid solid in input.Solids.Where(s => !s.SourceId.Equals(string.Empty) && s.Kind != SolidKinds.Wall))
            {
                string name = solid.Kind == SolidKinds.Beam ? "Dầm" : solid.Kind == SolidKinds.Column ? "Cột" : "Sàn";
                drawing.Sources[solid.SourceId] = $"{name} · đáy {ProjectRules.FormatCos(solid.Bottom)} · đỉnh {ProjectRules.FormatCos(solid.Top)}";
            }

            foreach (DeployFurniture item in input.Furniture)
            {
                drawing.Sources[item.Id] = "Nội thất " + item.Name;
            }
        }

        private static MaterialDefinition? Material(RoomDeployInput input, string? id) => ConstructionMaterials.Find(input.Materials, id);

        private static DeployHatch ConcreteHatch(RoomDeployInput input, List<Vector2> loop, DeploySource source)
        {
            MaterialDefinition? concrete = Material(input, ConstructionMaterials.Concrete);
            var hatch = new DeployHatch
            {
                MaterialId = ConstructionMaterials.Concrete,
                Pattern = concrete?.Hatch ?? string.Empty,
                Scale = concrete?.HatchScale ?? 1,
                PaperSpacing = concrete?.HatchSpacing ?? Hatching.HatchDensity.DefaultPaperSpacing,
                Source = source,
            };
            hatch.Loops.Add(loop);
            return hatch;
        }

        /// <summary>Hatch theo vật liệu (mỗi lớp một vùng); vật liệu không có hatch → không tô (chỉ viền).</summary>
        private static void AddHatch(RoomViewDrawing view, RoomDeployInput input, List<Vector2> loop, string? materialId, DeploySource source)
        {
            if (loop.Count < 3 || Math.Abs(Polyline2.SignedArea(loop)) < 1)
            {
                return;
            }

            MaterialDefinition? material = Material(input, materialId);
            if (material is null || !material.HasHatch)
            {
                return;
            }

            var hatch = new DeployHatch { MaterialId = material.Id, Pattern = material.Hatch, Scale = material.HatchScale, PaperSpacing = material.HatchSpacing, Angle = material.HatchAngleRadians, Source = source };
            hatch.Loops.Add(loop);
            view.Hatches.Add(hatch);
        }

        private static void AddRect(RoomViewDrawing view, List<Vector2> rect, DeployStroke kind, DeploySource source) => AddRect(view, rect, kind, source, null);

        /// <summary>
        /// Vai trò layer theo cấu kiện nguồn cho nét chưa có vai trò (24/11 — "Layer chưa đúng theo thiết lập"): nét cửa (trừ nét khuất) → layer cửa, nét cột / dầm → layer kết cấu.
        /// </summary>
        public static void AssignRoles(RoomViewDrawing view)
        {
            string? RoleOf(DeploySource source) => source.Kind switch
            {
                "opening" => DeployLayers.Door,
                SolidKinds.Column => DeployLayers.Column,
                SolidKinds.Beam => DeployLayers.Beam,
                _ => null,
            };

            foreach (DeployLine line in view?.Lines ?? new List<DeployLine>())
            {
                if (line.Role.Length == 0 && line.Kind != DeployStroke.Hidden && line.Kind != DeployStroke.Axis && RoleOf(line.Source) is string role)
                {
                    line.Role = role;
                }
            }

            foreach (DeployPolyline shape in view?.Polylines ?? new List<DeployPolyline>())
            {
                if (shape.Role.Length == 0 && shape.Kind != DeployStroke.Hidden && shape.Kind != DeployStroke.Axis && shape.Kind != DeployStroke.Frame
                    && RoleOf(shape.Source) is string role)
                {
                    shape.Role = role;
                }
            }
        }

        /// <summary>Như <see cref="AddRect(RoomViewDrawing, List{Vector2}, DeployStroke, DeploySource)"/> + vai trò layer (<see cref="DeployLine.Role"/>; rỗng = theo loại nét).</summary>
        private static void AddRectRole(RoomViewDrawing view, List<Vector2> rect, DeployStroke kind, DeploySource source, string role) =>
            AddRect(view, rect, kind, source, null, role: role ?? string.Empty);

        /// <summary>
        /// Hình chữ nhật (<see cref="Rect"/>: cạnh dưới → phải → trên → trái) = MỘT polyline kín (người dùng 28/11: "đối tượng vẽ ra phải là polyline kín, chứ không phải các nét
        /// rời này" — mỗi khối cắt tường / sàn / dầm / lanh tô / lớp sàn / lớp trần một polyline); <paramref name="measure"/> ≠ null → cạnh nào bật là cạnh đo được
        /// "&lt;measure&gt;:bottom|right|top|left@toạ độ" (B5, đọc ngược từng cạnh). Hình dẹt (một chiều ≤ 0,5 mm) → một nét (polyline kín sẽ là hai nét chồng nhau).
        /// </summary>
        private static void AddRect(RoomViewDrawing view, List<Vector2> rect, DeployStroke kind, DeploySource source, string? measure, bool bottom = true, bool right = true,
            bool top = true, bool left = true, string role = "")
        {
            double w = rect.Max(p => p.X) - rect.Min(p => p.X);
            double h = rect.Max(p => p.Y) - rect.Min(p => p.Y);
            if (w <= 0.5 && h <= 0.5)
            {
                return;
            }

            if (w <= 0.5 || h <= 0.5)
            {
                Segment2 edge = w > h ? new Segment2(rect[0], rect[1]) : new Segment2(rect[1], rect[2]);
                view.Lines.Add(new DeployLine(edge, kind, source) { Role = role });
                return;
            }

            AddShape(view, rect, true, kind, source, role, measure, new[] { bottom, right, top, left });
        }

        private static List<Vector2> Rect(double x0, double y0, double x1, double y1) => new List<Vector2>
        {
            new Vector2(Math.Min(x0, x1), Math.Min(y0, y1)), new Vector2(Math.Max(x0, x1), Math.Min(y0, y1)),
            new Vector2(Math.Max(x0, x1), Math.Max(y0, y1)), new Vector2(Math.Min(x0, x1), Math.Max(y0, y1)),
        };

        /// <summary>Chuỗi dim (+ dim tổng khi ≥ 3 điểm và <paramref name="total"/>) lùi ra ngoài theo <paramref name="outward"/>.</summary>
        /// <summary>Khóa ghi chú vật liệu trong hình (ổn định giữa các lần vẽ — tool nhận lại ghi chú người dùng đã dời).</summary>
        public const string NoteCeiling = "ceiling";

        public const string NoteWall = "wall";

        public const string NoteFloor = "floor";

        /// <summary>
        /// Ghi chú vật liệu HOÀN THIỆN của mặt cắt (25/11 — người dùng: "dùng nét leader và text để ghi chú vật liệu cấu tạo hoàn thiện … chỉ và móc ra bên ngoài khỏi viền bao,
        /// gióng hàng leader text thẳng hàng, ưu tiên 2 bên"; chốt: Multileader, một leader một dòng chỉ ghi vật liệu hoàn thiện, theo phía gần): trần (chấm trên mặt dưới
        /// trần), tường nhìn thấy (chấm trên mặt tường, né ô cửa), sàn (chấm trong lớp mặt sàn). Chữ = ô hoàn thiện của phòng (trống → tên lớp ngoài cùng; vẫn trống → bỏ).
        /// Điểm chấm bên nửa trái hình → cột trái (<paramref name="leftColumn"/>, chữ căn phải), còn lại → cột phải.
        /// </summary>
        private static void MaterialNotes(RoomViewDrawing view, RoomDeploy deploy, Room room, double x0, double x1, double ceiling, bool showCeiling,
            List<(double X0, double Y0, double X1, double Y1)> openings, double leftColumn, double rightColumn, IReadOnlyList<double> avoidYs, double t)
        {
            double w = x1 - x0;
            if (!(w > 0) || !(t > 0))
            {
                return;
            }

            var items = new List<(string Id, string Text, Vector2 Anchor)>();
            ConstructionLayer? ceilingLayer = CeilingLayers(room).FirstOrDefault();
            string ceilingText = FinishText(room.CeilingFinish, ceilingLayer?.Name);
            if (showCeiling && ceilingText.Length > 0 && ceiling > 0)
            {
                items.Add((NoteCeiling, ceilingText, new Vector2(x0 + (w * 0.75), ceiling)));
            }

            string wallText = FinishText(room.WallFinish, DefaultWallFinish); // 25/11: "thiếu ghi chú hoàn thiện tường thấy" — ô trống vẫn ghi (sửa ở mini panel)
            if (wallText.Length > 0 && ceiling > 0)
            {
                double y = ceiling * 0.55;
                double target = x0 + (w * 0.7);
                double step = w / 40;
                double x = target;
                for (int i = 0; i <= 40; i++)
                {
                    double candidate = target + ((i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * step);
                    if (candidate > x0 + t && candidate < x1 - t
                        && !openings.Any(b => candidate > b.X0 - t && candidate < b.X1 + t && y > b.Y0 - t && y < b.Y1 + t))
                    {
                        x = candidate;
                        break;
                    }
                }

                items.Add((NoteWall, wallText, new Vector2(x, y)));
            }

            ConstructionLayer? floorLayer = FloorLayers(room).FirstOrDefault();
            string floorText = FinishText(room.FloorFinish, floorLayer?.Name);
            if (floorText.Length > 0)
            {
                double depth = floorLayer != null && floorLayer.Thickness > 0 ? Math.Min(floorLayer.Thickness, 20) / 2 : 0;
                items.Add((NoteFloor, floorText, new Vector2(x0 + (w * 0.25), -depth)));
            }

            double middle = (x0 + x1) / 2;
            var source = new DeploySource("room", room.Id);
            double longestAll = items.Select(n => ViewRules.EstimateWidth(deploy?.Note(view.Key, n.Id) is DeployNoteSetting own && own.Text.Length > 0 ? own.Text : n.Text, t))
                .DefaultIfEmpty(0).Max();
            view.NoteLeftColumn = leftColumn;
            view.NoteRightColumn = rightColumn;
            view.NoteLeftOuter = leftColumn - longestAll;
            view.NoteRightOuter = rightColumn + longestAll;
            foreach (bool left in new[] { true, false })
            {
                // Cao độ vai: trần đi xuống (dưới dải cos trần), sàn đi LÊN vào phòng (không xuyên sàn bê tông), tường thấy = ngang điểm chấm.
                var side = items.Where(n => (n.Anchor.X < middle) == left)
                    .Select(n => (n.Id, n.Text, n.Anchor, Want: n.Id == NoteFloor ? n.Anchor.Y + (3.2 * t) : n.Id == NoteCeiling ? n.Anchor.Y - (3.2 * t) : n.Anchor.Y))
                    .OrderByDescending(n => n.Want).ToList();
                List<double> ys = StackNoteYs(side.Select(n => n.Want).ToList(), avoidYs, t);
                // Đầu NGOÀI vai của cả cột thẳng hàng (hình mẫu người dùng 25/11): chữ nằm trên vai, sát đầu ngoài, chạy vào phía hình — cột trái: đầu ngoài = mép cột − chữ dài
                // nhất (chữ không đè hàng dim); cột phải: mép cột + chữ dài nhất.
                List<string> texts = side.Select(n => deploy?.Note(view.Key, n.Id) is DeployNoteSetting own && own.Text.Length > 0 ? own.Text : n.Text).ToList();
                double longest = texts.Select(x => ViewRules.EstimateWidth(x, t)).DefaultIfEmpty(0).Max();
                double outer = left ? leftColumn - longest : rightColumn + longest;
                if (side.Count > 0)
                {
                    if (left)
                    {
                        view.NoteLeftOuter = outer;
                    }
                    else
                    {
                        view.NoteRightOuter = outer;
                    }
                }
                for (int i = 0; i < side.Count; i++)
                {
                    // Thiết lập riêng (mini panel): chữ riêng, dáng, đầu leader.
                    DeployNoteSetting? setting = deploy?.Note(view.Key, side[i].Id);
                    string text = texts[i];
                    string shape = setting?.Shape ?? DeployNoteRules.ShapeAuto;
                    Vector2 anchor = side[i].Anchor;
                    Vector2? elbow = null;
                    bool straight = shape == DeployNoteRules.ShapeStraight || (shape == DeployNoteRules.ShapeAuto && side[i].Id == NoteWall);
                    if (straight && side[i].Id == NoteWall && ys[i] > t && ys[i] < ceiling - t)
                    {
                        anchor = new Vector2(anchor.X, ys[i]); // tường thấy: chấm dời theo vai → leader thẳng
                    }
                    else if (!straight && Math.Abs(ys[i] - anchor.Y) > 1e-6)
                    {
                        elbow = new Vector2(anchor.X, ys[i]); // trần / sàn: móc vuông góc
                    }

                    view.Notes.Add(new DeployNote(side[i].Id, text, anchor, new Vector2(outer, ys[i]), left, t, source, elbow)
                    {
                        Arrow = setting?.Arrow ?? DeployNoteRules.ArrowDot,
                    });
                }
            }
        }

        /// <summary>Chữ ghi chú tường nhìn thấy khi phòng chưa có ô hoàn thiện tường.</summary>
        public const string DefaultWallFinish = "Sơn nước hoàn thiện";

        private static string FinishText(string? finish, string? fallback) =>
            !string.IsNullOrWhiteSpace(finish) ? finish!.Trim() : (fallback ?? string.Empty).Trim();

        /// <summary>
        /// Cao độ dòng chữ của một cột ghi chú (điểm chấm xếp từ trên xuống): bắt đầu ngang điểm chấm, né dải vạch cos / gióng dim (<paramref name="avoidYs"/>: từ 0,8 cỡ chữ dưới
        /// tới 2,8 cỡ chữ trên — chỗ ký hiệu cos), các dòng cách nhau ít nhất 2,4 cỡ chữ; chỉ dời XUỐNG → leader không cắt nhau.
        /// </summary>
        public static List<double> StackNoteYs(IReadOnlyList<double> anchorYs, IReadOnlyList<double> avoidYs, double t)
        {
            var result = new List<double>();
            double? previous = null;
            foreach (double anchor in anchorYs ?? Array.Empty<double>())
            {
                double y = anchor;
                for (int guard = 0; guard < 50; guard++)
                {
                    if (previous.HasValue && y > previous.Value - (2.4 * t))
                    {
                        y = previous.Value - (2.4 * t);
                    }

                    double? band = (avoidYs ?? Array.Empty<double>()).Where(a => y > a - (0.8 * t) && y < a + (2.8 * t)).Select(a => (double?)a).OrderByDescending(a => a).FirstOrDefault();
                    if (!band.HasValue)
                    {
                        break;
                    }

                    y = band.Value - (1.6 * t);
                }

                result.Add(y);
                previous = y;
            }

            return result;
        }

        /// <summary>
        /// Chỗ đặt đường dẫn ghi chú lớp (24/11 — chữ không đè cửa / mã cửa): đường dẫn đứng trong đoạn tường trống, khối chữ [x, x + rộng] × [đáy, đỉnh] không chạm ô cửa nào và
        /// không vượt mép trong tường phải; ưu tiên gần <paramref name="preferred"/>. Không chỗ nào vừa → <paramref name="preferred"/>.
        /// </summary>
        public static double NoteX(IReadOnlyList<(double X0, double X1)> free, IReadOnlyList<(double X0, double Y0, double X1, double Y1)> obstacles, double roomRight,
            double preferred, double width, double bottom, double top, double t)
        {
            var candidates = new List<double>();
            foreach ((double x0, double x1) in free ?? Array.Empty<(double, double)>())
            {
                for (double x = x0 + (t * 2); x <= x1 - (t * 0.5) + 1e-9; x += t * 0.5)
                {
                    candidates.Add(x);
                }
            }

            foreach (double x in candidates.OrderBy(c => Math.Abs(c - preferred)))
            {
                if (x + width > roomRight - (t * 0.5))
                {
                    continue;
                }

                bool hit = (obstacles ?? Array.Empty<(double, double, double, double)>())
                    .Any(o => x < o.X1 && x + width > o.X0 && bottom < o.Y1 && top > o.Y0);
                if (!hit)
                {
                    return x;
                }
            }

            return preferred;
        }

        /// <param name="foot">Chân đường gióng (về phía hình, đơn vị bản vẽ): tới viền / mép hình (hàng đầu) hoặc tới hàng trước — hàng tổng thêm trong hàm có chân 2,8 × chữ.</param>
        private static void Chain(RoomViewDrawing view, List<double> stations, Func<double, Vector2> at, Vector2 outward, double t, double angle, bool total, double foot = 0)
        {
            if (stations.Count < 2)
            {
                return;
            }

            double rotation = Readable(angle);
            int smallRun = 0;
            for (int i = 0; i + 1 < stations.Count; i++)
            {
                DimLine dim = Dim(at(stations[i]), at(stations[i + 1]), outward, t, rotation, foot);
                double length = dim.A.DistanceTo(dim.B);
                double need = ViewRules.EstimateWidth(dim.Text, t) + (t * 0.6);
                if (length < need && length > 1e-6)
                {
                    // Đoạn ngắn: số ra ngoài đoạn (đầu chuỗi → trước điểm đầu, còn lại → sau điểm cuối), đoạn ngắn liền nhau so le ra xa đường dim (TK13).
                    Vector2 dir = (dim.B - dim.A) / length;
                    Vector2 along = i == 0 ? dim.A - (dir * (need / 2)) : dim.B + (dir * (need / 2));
                    dim.TextAt = along - (outward * (t * (0.8 + (1.2 * (smallRun % 2)))));
                    smallRun++;
                }
                else
                {
                    smallRun = 0;
                }

                view.Dims.Add(dim);
            }

            if (total && stations.Count > 2)
            {
                Vector2 shift = outward * (t * 2.8);
                view.Dims.Add(Dim(at(stations[0]) + shift, at(stations[stations.Count - 1]) + shift, outward, t, rotation, t * 2.8));
            }
        }

        private static DimLine Dim(Vector2 a, Vector2 b, Vector2 outward, double t, double rotation, double foot = 0) => new DimLine
        {
            Foot = outward * -Math.Max(0, foot),
            A = a,
            B = b,
            Text = Math.Round(a.DistanceTo(b)).ToString("0", Invariant),
            TextAt = ((a + b) / 2) - (outward * (t * 0.8)),
            Vertical = Math.Abs(Math.Sin(rotation)) > 0.7,
            TextRotation = rotation,
        };

        /// <summary>Tên hình dưới hình: chữ 2 × cao chữ, tỷ lệ bên dưới — không gạch chân (TK10).</summary>
        private static DeployTitle TitleBelow(RoomViewDrawing view, string title, string scaleText, double t)
        {
            Measure(view, t);
            double cx = (view.BodyMin.X + view.BodyMax.X) / 2;
            double titleHeight = t * 2;
            double titleY = view.Min.Y - (t * 2.5) - (titleHeight / 2);
            return new DeployTitle
            {
                Text = title,
                ScaleText = scaleText ?? string.Empty,
                Height = titleHeight,
                Center = new Vector2(cx, titleY),
                ScaleHeight = t,
                ScaleCenter = new Vector2(cx, titleY - (titleHeight * 0.6) - (t * 0.9)),
            };
        }

        /// <summary>
        /// Viền bao quanh MỌI thứ đã vẽ trong hình (trừ tên hình) theo khung (a, b) của hình + khoảng cách; khoảng / bán kính / bề dày theo mm giấy × tỷ lệ
        /// (t = cao chữ giấy × tỷ lệ, cao chữ giấy chuẩn 2,5 mm).
        /// </summary>
        private static DeployPolyline? FrameAround(RoomViewDrawing view, DeployFrameSettings settings, double t, Func<Vector2, (double A, double B)> toAb,
            Func<double, double, Vector2> fromAb)
        {
            List<(double A, double B)> ab = ContentPoints(view, t, includeTitle: false).Select(toAb).ToList();
            if (ab.Count == 0)
            {
                return null;
            }

            double unit = t / 2.5; // mm giấy → đơn vị bản vẽ
            double off = settings.OffsetPaper * unit;
            DeployPolyline frame = FramePolyline(ab.Min(p => p.A) - off, ab.Min(p => p.B) - off, ab.Max(p => p.A) + off, ab.Max(p => p.B) + off,
                settings.Style == DeployFrameStyles.Rounded ? settings.RadiusPaper * unit : 0, fromAb);
            frame.Width = settings.Width * unit;
            return frame;
        }

        /// <summary>Khung bao cục bộ của mọi thứ vẽ trong hình (chữ ước bề rộng).</summary>
        private static void Measure(RoomViewDrawing view, double t)
        {
            List<Vector2> points = ContentPoints(view, t, includeTitle: true);
            if (points.Count > 0)
            {
                view.Min = new Vector2(points.Min(p => p.X), points.Min(p => p.Y));
                view.Max = new Vector2(points.Max(p => p.X), points.Max(p => p.Y));
            }
        }

        private static List<Vector2> ContentPoints(RoomViewDrawing view, double t, bool includeTitle)
        {
            var points = new List<Vector2>();
            points.AddRange(view.Lines.SelectMany(l => new[] { l.Line.Start, l.Line.End }));
            points.AddRange(view.Leaders.SelectMany(l => l.Points));
            points.AddRange(view.Hatches.SelectMany(h => h.Outer));
            points.AddRange(view.Polylines.SelectMany(p => p.Points));
            points.AddRange(view.Footprints.SelectMany(f => f));
            if (view.Frame != null)
            {
                points.AddRange(view.Frame.Points);
            }

            foreach ((Vector2 c, double r) in view.Circles)
            {
                points.Add(c - new Vector2(r, r));
                points.Add(c + new Vector2(r, r));
            }

            foreach (DeployText text in view.Texts)
            {
                double width = ViewRules.EstimateWidth(text.Text, text.Height);
                Vector2 left = text.LeftAligned ? text.At : text.At - new Vector2(width / 2, 0);
                points.Add(left - new Vector2(0, text.Height));
                points.Add(left + new Vector2(width, text.Height));
            }

            foreach (DeployNote note in view.Notes)
            {
                double width = ViewRules.EstimateWidth(note.Text, note.Height);
                points.Add(note.Anchor);
                points.Add(note.TextAt);
                points.Add(note.TextAt + new Vector2(note.Left ? width : -width, note.Height * 1.6));
            }

            foreach (DimLine dim in view.Dims)
            {
                points.Add(dim.A);
                points.Add(dim.B);
                points.Add(dim.TextAt - new Vector2(t, t));
                points.Add(dim.TextAt + new Vector2(t, t));
            }

            foreach (DeploySymbol symbol in view.Symbols)
            {
                (Vector2 min, Vector2 max) = symbol.ScaledBounds();
                points.Add(symbol.At + min);
                points.Add(symbol.At + max);
            }

            if (includeTitle && view.TitleBlock is DeployTitle title)
            {
                double half = ViewRules.EstimateWidth(title.Text, title.Height) / 2;
                points.Add(title.Center + new Vector2(-half, title.Height));
                points.Add(title.Center + new Vector2(half, 0));
                points.Add(title.ScaleCenter - new Vector2(0, title.ScaleHeight));
            }

            return points;
        }

        /// <summary>Cắt đoạn thẳng vào hình chữ nhật (Liang–Barsky); null = nằm ngoài.</summary>
        public static Segment2? ClipSegment(Segment2 segment, double x0, double x1, double y0, double y1) =>
            PolygonClip.Segment(segment, x0, y0, x1, y1, SectionCutter.Tol);

        /// <summary>Nét các lớp tường (mép + trát) để đo dày tường từ mặt trong ra (dim mặt bằng).</summary>
        private sealed class Polyline2Shape
        {
            public List<Segment2> Lines { get; } = new List<Segment2>();
        }

        /// <summary>Nét lớp vữa (trát) của các tường cùng tầng phòng — để dim tới mặt vữa.</summary>
        private static List<Segment2> FinishLines(RoomDeployInput input)
        {
            var result = new List<Segment2>();
            foreach (Wall wall in input.Walls.Where(w => SameLevel(input.Room, w)))
            {
                try
                {
                    WallShape shape = WallGeometry.Compute(wall);
                    foreach (IReadOnlyList<Vector2>? line in new[] { shape.LeftFinish, shape.RightFinish })
                    {
                        if (line != null)
                        {
                            result.AddRange(Polyline2.Segments(line, shape.Closed));
                        }
                    }
                }
                catch (ArgumentException)
                {
                    // Tường lỗi: bỏ qua.
                }
            }

            return result;
        }

        /// <summary>
        /// Bề dày lớp vữa phía trong tại điểm <paramref name="from"/> trên biên phòng (biên phòng = mặt LÕI tường): nét vữa gần nhất theo hướng vào phòng
        /// <paramref name="inward"/>, trong 0,5 … 100 mm; không có → 0 (dim tới mặt lõi như cũ).
        /// </summary>
        public static double FinishInset(IReadOnlyList<Segment2> finishLines, Vector2 from, Vector2 inward)
        {
            var ray = new Segment2(from, from + inward);
            double best = 0;
            foreach (Segment2 line in finishLines ?? Array.Empty<Segment2>())
            {
                if (ray.TryIntersectLines(line, out _, out double tr, out double tl) && tr > 0.5 && tr <= 100 && tl >= -1e-9 && tl <= 1 + 1e-9 && (best == 0 || tr < best))
                {
                    best = tr;
                }
            }

            return best;
        }

        private static List<Polyline2Shape> WallLines(RoomDeployInput input)
        {
            var result = new List<Polyline2Shape>();
            foreach (Wall wall in input.Walls.Where(w => SameLevel(input.Room, w)))
            {
                try
                {
                    WallShape shape = WallGeometry.Compute(wall);
                    var item = new Polyline2Shape();
                    foreach (IReadOnlyList<Vector2>? line in new[] { shape.LeftEdge, shape.RightEdge, shape.LeftFinish, shape.RightFinish })
                    {
                        if (line != null)
                        {
                            item.Lines.AddRange(Polyline2.Segments(line, shape.Closed));
                        }
                    }

                    result.Add(item);
                }
                catch (ArgumentException)
                {
                    // Tường lỗi: bỏ qua.
                }
            }

            return result;
        }

        /// <summary>
        /// Dày tường từ mặt trong (điểm <paramref name="from"/> trên biên phòng) ra ngoài theo <paramref name="outward"/>: các mép / nét trát cắt tia, gom cụm liền nhau (khe ≤ 450) bắt
        /// đầu sát mặt trong; không có tường → 0.
        /// </summary>
        private static double LayerDepth(List<Polyline2Shape> shapes, Vector2 from, Vector2 outward)
        {
            Vector2 origin = from - (outward * 5);
            var ray = new Segment2(origin, origin + outward);
            var hits = new List<double>();
            foreach (Segment2 line in shapes.SelectMany(s => s.Lines))
            {
                if (ray.TryIntersectLines(line, out _, out double tr, out double tl) && tr >= 0 && tr <= 1500 && tl >= -1e-9 && tl <= 1 + 1e-9)
                {
                    hits.Add(tr - 5);
                }
            }

            hits.Sort();
            if (hits.Count == 0 || hits[0] > 60)
            {
                return 0;
            }

            double last = hits[0];
            foreach (double h in hits.Skip(1))
            {
                if (h - last > 450)
                {
                    break;
                }

                last = h;
            }

            return Math.Max(0, last);
        }

        private static List<Vector2> Tessellate(Vector2 center, double radius, double start, double end)
        {
            double sweep = end - start;
            while (sweep < 0)
            {
                sweep += 2 * Math.PI;
            }

            int n = Math.Max(4, (int)Math.Ceiling(sweep / (Math.PI / 24)));
            var points = new List<Vector2>();
            for (int i = 0; i <= n; i++)
            {
                double a = start + (sweep * i / n);
                points.Add(center + new Vector2(Math.Cos(a) * radius, Math.Sin(a) * radius));
            }

            return points;
        }

        /// <summary>Khung bao (chữ nhật) của một nhóm điểm — vật cản để né khi đặt tag.</summary>
        private static List<Vector2> Hull(List<Vector2> points)
        {
            double x0 = points.Min(p => p.X);
            double x1 = points.Max(p => p.X);
            double y0 = points.Min(p => p.Y);
            double y1 = points.Max(p => p.Y);
            return Rect(x0, y0, x1, y1);
        }

        /// <summary>
        /// Đoạn nét khung xương trần trên mặt cắt (người dùng 29/11 — khung chạy theo cả profile giật cấp / hốc khe): mỗi khoảng trần (mặt dưới <c>Y</c>) → đoạn ở
        /// <c>Y + lift</c>; mép đổi cao → chỗ gãy lệch <paramref name="back"/> về phía THẤP (khung đi sau tấm đứng nằm ở phía cao). Khoảng cùng cao liền nhau gộp một đoạn.
        /// </summary>
        public static List<(double X0, double X1, double Y)> CeilingFrameSegments(IEnumerable<(double X0, double X1, double Y)> spans, double lift, double back)
        {
            List<(double X0, double X1, double Y)> sorted = (spans ?? Enumerable.Empty<(double, double, double)>()).OrderBy(s => s.X0).ToList();
            var result = new List<(double, double, double)>();
            if (sorted.Count == 0)
            {
                return result;
            }

            double end = sorted[sorted.Count - 1].X1;
            double start = sorted[0].X0;
            double y = sorted[0].Y;
            for (int k = 0; k + 1 < sorted.Count; k++)
            {
                double next = sorted[k + 1].Y;
                if (Math.Abs(next - y) <= 0.5)
                {
                    continue;
                }

                double bx = sorted[k].X1;
                double at = Math.Min(end, Math.Max(start, next > y ? bx - back : bx + back));
                result.Add((start, at, y + lift));
                start = at;
                y = next;
            }

            result.Add((start, end, y + lift));
            return result;
        }

        private static List<(double Lo, double Hi)> Subtract(double lo, double hi, IEnumerable<(double X0, double X1)> holes) =>
            SectionCutter.Subtract(lo, hi, holes.Select(h => (h.X0, h.X1)));

        private static (Vector2 Min, Vector2 Max) Box(IReadOnlyList<Vector2> points, double grow) =>
            (new Vector2(points.Min(p => p.X) - grow, points.Min(p => p.Y) - grow), new Vector2(points.Max(p => p.X) + grow, points.Max(p => p.Y) + grow));

        private static bool Overlaps(IReadOnlyList<Vector2> footprint, Vector2 min, Vector2 max) =>
            footprint.Count > 0 && footprint.Max(p => p.X) >= min.X && footprint.Min(p => p.X) <= max.X
            && footprint.Max(p => p.Y) >= min.Y && footprint.Min(p => p.Y) <= max.Y;

        /// <summary>Sắp xếp, bỏ trùng (≤ 1 mm).</summary>
        /// <summary>
        /// Mép tường gấp khúc của phòng theo phương <paramref name="along"/> (thuần — 04/12): mỗi cạnh biên phòng THẲNG GÓC <paramref name="along"/> (lệch ≤ ~5°) cho một trạm = mặt
        /// hoàn thiện (mặt lõi lùi vào phòng đúng bề dày vữa — <see cref="FinishInset"/>) và toạ độ ngang <c>Across</c> = giữa cạnh (để chọn phía dim gần hơn).
        /// </summary>
        public static List<(double Station, double Across)> PlanJogs(IReadOnlyList<Vector2> room, IReadOnlyList<Segment2> finishes, Vector2 origin, Vector2 along, Vector2 across)
        {
            var result = new List<(double, double)>();
            if (room is null || room.Count < 3)
            {
                return result;
            }

            double sign = Polyline2.SignedArea(room) >= 0 ? 1 : -1; // biên ngược chiều kim đồng hồ: trong phòng ở bên TRÁI cạnh
            for (int i = 0; i < room.Count; i++)
            {
                Vector2 a = room[i];
                Vector2 b = room[(i + 1) % room.Count];
                Vector2 d = b - a;
                if (d.Length < 50 || Math.Abs(d.Normalized().Dot(along)) > 0.09)
                {
                    continue; // cạnh ngắn (vết cột vài mm) / không thẳng góc phương dim
                }

                Vector2 inward = d.Normalized().PerpendicularLeft() * sign;
                Vector2 into = inward.Dot(along) >= 0 ? along : -along;
                Vector2 mid = (a + b) / 2;
                double station = (mid - origin).Dot(along) + (into.Dot(along) * FinishInset(finishes ?? Array.Empty<Segment2>(), mid, into));
                result.Add((station, (mid - origin).Dot(across)));
            }

            return result;
        }

        /// <summary>
        /// Trạm các MÉP ĐỨNG THẤY trong lòng phòng (thuần — 04/12, "dim nét tường, thấy, cửa"): nét thấy thẳng đứng dài ≥ 100 nằm giữa hai mặt trong, không trùng khối tường cắt.
        /// <c>High</c> = nét không chạm sàn và nằm gần trần hơn → hàng dim phía trên.
        /// </summary>
        public static List<(double X, bool High)> SeenEdgeStations(IEnumerable<DeployLine> lines, double innerLeft, double innerRight, double seenTop,
            IEnumerable<(double X0, double X1)> cuts)
        {
            List<(double X0, double X1)> cutSpans = cuts.ToList();
            var result = new List<(double X, bool High)>();
            foreach (DeployLine line in lines)
            {
                Segment2 seg = line.Line;
                if (line.Kind != DeployStroke.Visible || line.PreviewOnly || Math.Abs(seg.Start.X - seg.End.X) > 0.5 || Math.Abs(seg.End.Y - seg.Start.Y) < 100)
                {
                    continue;
                }

                double x = (seg.Start.X + seg.End.X) / 2;
                if (x <= innerLeft + 1 || x >= innerRight - 1 || cutSpans.Any(c => x >= Math.Min(c.X0, c.X1) - 1 && x <= Math.Max(c.X0, c.X1) + 1))
                {
                    continue;
                }

                double y0 = Math.Min(seg.Start.Y, seg.End.Y);
                double y1 = Math.Max(seg.Start.Y, seg.End.Y);
                result.Add((x, y0 > 1 && (y0 + y1) / 2 > seenTop / 2));
            }

            return result;
        }

        private static List<double> Distinct(IEnumerable<double> values)
        {
            var result = new List<double>();
            foreach (double value in values.OrderBy(v => v))
            {
                if (result.Count == 0 || value - result[result.Count - 1] > Tolerance.Draft) // mốc dim cách ≤ 4 mm = một mốc (16/12 — dim "1230525")
                {
                    result.Add(value);
                }
            }

            return result;
        }

        private static double AngleBetween(double a, double b)
        {
            double d = Math.Abs(a - b) % (2 * Math.PI);
            return d > Math.PI ? (2 * Math.PI) - d : d;
        }

        /// <summary>Góc chữ đọc được (−90° … 90°].</summary>
        private static double Readable(double angle)
        {
            double a = angle % (2 * Math.PI);
            if (a <= -Math.PI / 2)
            {
                a += 2 * Math.PI;
            }

            if (a > Math.PI * 1.5)
            {
                a -= 2 * Math.PI;
            }

            return a > (Math.PI / 2) + 1e-9 ? a - Math.PI : a;
        }
    }
}
