using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Bảng ánh xạ BLOCK ĐỘNG của model cửa (ADR-0011 nguyên tắc 3 "ParamMap", spec interop "Ghi chú I8a"): tên tham số động / thuộc tính trong block
    /// của người dùng / công ty → thông số cửa của tool. Tên rỗng = block không có tham số đó. Lưu trong <see cref="OpeningStyle.Dynamic"/> (bản vẽ tự
    /// đủ) và trong model thư viện.
    /// </summary>
    [DataContract]
    public sealed class DoorBlockMap
    {
        public DoorBlockMap()
        {
            SetDefaults();
        }

        /// <summary>Dùng block như block động (chèn chính block đó ở cấp ngoài cùng, đặt / đọc tham số).</summary>
        [DataMember(Name = "enabled", Order = 1)]
        public bool Enabled { get; set; }

        /// <summary>Tham số khoảng cách (Linear) = rộng ô cửa (mm), kéo về +X từ gốc block (vd. "RCUA").</summary>
        [DataMember(Name = "widthParam", Order = 2)]
        public string WidthParam { get; set; } = null!;

        /// <summary>Tham số góc (Rotation) = góc mở vẽ trên mặt bằng (vd. "Opening Angle").</summary>
        [DataMember(Name = "angleParam", Order = 3)]
        public string AngleParam { get; set; } = null!;

        /// <summary>Tham số lật (Flip) đổi phía bản lề (vd. "Hinge").</summary>
        [DataMember(Name = "hingeParam", Order = 4)]
        public string HingeParam { get; set; } = null!;

        /// <summary>Tham số lật (Flip) đổi hướng mở (vd. "Swing").</summary>
        [DataMember(Name = "swingParam", Order = 5)]
        public string SwingParam { get; set; } = null!;

        /// <summary>Thuộc tính ghi mã kiểu / tên cửa (vd. "TEN_CUA") ↔ mã kiểu cửa (MA_KIEU).</summary>
        [DataMember(Name = "nameAttribute", Order = 6)]
        public string NameAttribute { get; set; } = null!;

        /// <summary>Thuộc tính ghi kích thước "rộng x cao" (vd. "KICH_THUOC" = "900x2200").</summary>
        [DataMember(Name = "sizeAttribute", Order = 7)]
        public string SizeAttribute { get; set; } = null!;

        public DoorBlockMap Clone() => (DoorBlockMap)MemberwiseClone();

        public DoorBlockMap Normalize()
        {
            WidthParam = (WidthParam ?? string.Empty).Trim();
            AngleParam = (AngleParam ?? string.Empty).Trim();
            HingeParam = (HingeParam ?? string.Empty).Trim();
            SwingParam = (SwingParam ?? string.Empty).Trim();
            NameAttribute = (NameAttribute ?? string.Empty).Trim();
            SizeAttribute = (SizeAttribute ?? string.Empty).Trim();
            return this;
        }

        public bool SameAs(DoorBlockMap? other) =>
            other != null && Enabled == other.Enabled
            && Same(WidthParam, other.WidthParam) && Same(AngleParam, other.AngleParam)
            && Same(HingeParam, other.HingeParam) && Same(SwingParam, other.SwingParam)
            && Same(NameAttribute, other.NameAttribute) && Same(SizeAttribute, other.SizeAttribute);

        /// <summary>Mô tả ngắn cho dòng lệnh / thư viện ("rộng = RCUA, bản lề = Hinge…").</summary>
        public string Describe()
        {
            var parts = new List<string>();
            void Add(string label, string name)
            {
                if (name.Length > 0)
                {
                    parts.Add(label + " = " + name);
                }
            }

            Add("rộng", WidthParam);
            Add("góc mở", AngleParam);
            Add("bản lề", HingeParam);
            Add("hướng mở", SwingParam);
            Add("tên", NameAttribute);
            Add("kích thước", SizeAttribute);
            return parts.Count == 0 ? "(chưa ánh xạ tham số nào)" : string.Join(", ", parts);
        }

        private static bool Same(string? a, string? b) => string.Equals(a ?? string.Empty, b ?? string.Empty, StringComparison.OrdinalIgnoreCase);

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => Normalize();

        private void SetDefaults()
        {
            Enabled = false;
            WidthParam = string.Empty;
            AngleParam = string.Empty;
            HingeParam = string.Empty;
            SwingParam = string.Empty;
            NameAttribute = string.Empty;
            SizeAttribute = string.Empty;
        }
    }

    /// <summary>Loại tham số động đọc từ block (lớp Cad phân loại theo kiểu giá trị / tên).</summary>
    public enum DynamicParameterKind
    {
        Other = 0,
        Distance = 1,
        Angle = 2,
        Flip = 3,
    }

    /// <summary>Một tham số động của block (tên + loại + giá trị hiện tại) — đầu vào cho <see cref="DynamicDoors.Suggest"/>.</summary>
    public sealed class DynamicParameterInfo
    {
        public DynamicParameterInfo(string name, DynamicParameterKind kind, double value = 0)
        {
            Name = name ?? string.Empty;
            Kind = kind;
            Value = value;
        }

        public string Name { get; }

        public DynamicParameterKind Kind { get; }

        public double Value { get; }
    }

    /// <summary>Kết quả quy đổi sửa trên block động → sửa trên cửa (dạng block cửa thường của tool, để <see cref="OpeningSync"/> dùng chung).</summary>
    public sealed class DynamicDoorChanges
    {
        public DynamicDoorChanges(List<FieldChange> fields, BimFingerprint before, BimFingerprint after)
        {
            Fields = fields;
            Before = before;
            After = after;
        }

        /// <summary>Trường đổi theo quy ước block cửa của tool: vị trí / xoay / lật của ĐIỂM NEO, thuộc tính MA_KIEU / RONG / CAO.</summary>
        public List<FieldChange> Fields { get; }

        /// <summary>Tư thế điểm neo lúc tool vẽ (giữa ô cửa trên tim tường, trục X dọc tường).</summary>
        public BimFingerprint Before { get; }

        /// <summary>Tư thế điểm neo sau khi sửa.</summary>
        public BimFingerprint After { get; }

        /// <summary>Góc mở mới (độ) từ tham số góc; null = không đổi.</summary>
        public double? SwingAngle { get; set; }

        public List<string> Notes { get; } = new List<string>();
    }

    /// <summary>
    /// Cửa vẽ bằng BLOCK ĐỘNG (ADR-0011 I8a, spec interop "Ghi chú I8a"). Quy ước block như block cửa tự vẽ: gốc = mép ô cửa phía BẢN LỀ trên mặt
    /// tường phía cửa MỞ; X dọc ô cửa về mép kia; Y ra phía cửa mở; tham số rộng kéo về +X. Tool chèn chính block động đó ở cấp ngoài cùng (xoay /
    /// lật reference theo bản lề + hướng mở), đặt rộng / góc mở, để tham số lật ở trạng thái 0; đọc lại: tham số + tư thế → thông số cửa. Thuần —
    /// test <c>DynamicDoorsTests</c>.
    /// </summary>
    public static class DynamicDoors
    {
        /// <summary>
        /// Đề xuất bảng ánh xạ từ tham số / thuộc tính có sẵn trong block: rộng = tham số khoảng cách tên RCUA / RONG / WIDTH / B… (không có thì
        /// tham số khoảng cách đầu tiên), góc = tham số góc, bản lề / hướng mở = tham số lật theo tên (HINGE / BAN LE…, SWING / HUONG / MO…;
        /// không rõ tên thì lật thứ nhất = bản lề, thứ hai = hướng mở), tên / kích thước = thuộc tính TEN / MA / KY_HIEU…, KICH_THUOC / KT / SIZE.
        /// </summary>
        public static DoorBlockMap Suggest(IEnumerable<DynamicParameterInfo>? parameters, IEnumerable<string>? attributes)
        {
            List<DynamicParameterInfo> list = (parameters ?? Enumerable.Empty<DynamicParameterInfo>())
                .Where(p => p != null && p.Name.Length > 0 && !string.Equals(p.Name, "Origin", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var map = new DoorBlockMap { Enabled = true };

            List<DynamicParameterInfo> distances = list.Where(p => p.Kind == DynamicParameterKind.Distance).ToList();
            map.WidthParam = (Named(distances, "RCUA", "RONG", "WIDTH", "BCUA", "B", "W", "DOOR WIDTH", "CHIEU RONG") ?? distances.FirstOrDefault())?.Name
                ?? string.Empty;

            List<DynamicParameterInfo> angles = list.Where(p => p.Kind == DynamicParameterKind.Angle).ToList();
            map.AngleParam = (Named(angles, "OPENING ANGLE", "ANGLE", "GOC MO", "GOC", "SWING ANGLE") ?? angles.FirstOrDefault())?.Name ?? string.Empty;

            List<DynamicParameterInfo> flips = list.Where(p => p.Kind == DynamicParameterKind.Flip).ToList();
            DynamicParameterInfo? hinge = Named(flips, "HINGE", "BAN LE", "BANLE", "LAT BAN LE", "LR", "LEFT RIGHT", "FLIP X");
            DynamicParameterInfo? swing = Named(flips.Where(f => f != hinge), "SWING", "HUONG MO", "HUONGMO", "MO", "IN OUT", "FLIP Y", "DT");
            if (hinge is null)
            {
                hinge = flips.FirstOrDefault(f => f != swing);
            }

            if (swing is null)
            {
                swing = flips.FirstOrDefault(f => f != hinge);
            }

            map.HingeParam = hinge?.Name ?? string.Empty;
            map.SwingParam = swing?.Name ?? string.Empty;

            List<string> tags = (attributes ?? Enumerable.Empty<string>()).Where(a => !string.IsNullOrWhiteSpace(a)).ToList();
            map.SizeAttribute = NamedTag(tags, "KICH_THUOC", "KICHTHUOC", "KT", "SIZE", "KICH THUOC", "BXH") ?? string.Empty;
            map.NameAttribute = NamedTag(tags.Where(t => !string.Equals(t, map.SizeAttribute, StringComparison.OrdinalIgnoreCase)),
                "TEN_CUA", "TENCUA", "KY_HIEU", "KYHIEU", "KYHIEUCUA", "MA_CUA", "MA", "TEN", "NAME", "MARK") ?? string.Empty;
            return map.Normalize();
        }

        /// <summary>Giá trị tham số động khi vẽ: rộng = B (mm), góc mở (radian), tham số lật = 0 (tool lật bằng reference).</summary>
        public static Dictionary<string, double> Values(WallOpening opening, OpeningStyle style)
        {
            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            DoorBlockMap map = (style ?? throw new ArgumentNullException(nameof(style))).Dynamic ?? new DoorBlockMap();
            var values = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
            if (map.WidthParam.Length > 0)
            {
                values[map.WidthParam] = opening.Width;
            }

            if (map.AngleParam.Length > 0)
            {
                values[map.AngleParam] = style.SwingAngle * Math.PI / 180;
            }

            foreach (string flip in new[] { map.HingeParam, map.SwingParam }.Where(f => f.Length > 0))
            {
                values[flip] = 0;
            }

            return values;
        }

        /// <summary>Thuộc tính của block động khi vẽ: tên = mã kiểu (hoặc tên cửa), kích thước = "B x H".</summary>
        public static Dictionary<string, string> Attributes(WallOpening opening, OpeningStyle style, string? typeCode)
        {
            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            DoorBlockMap map = (style ?? throw new ArgumentNullException(nameof(style))).Dynamic ?? new DoorBlockMap();
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (map.NameAttribute.Length > 0)
            {
                values[map.NameAttribute] = !string.IsNullOrEmpty(typeCode) ? typeCode! : opening.Name;
            }

            if (map.SizeAttribute.Length > 0)
            {
                values[map.SizeAttribute] = Number(opening.Width) + "x" + Number(opening.Height);
            }

            return values;
        }

        /// <summary>Tỷ lệ chèn block động: 1 khi có tham số rộng (rộng đặt bằng tham số), không thì co giãn đều như block thường.</summary>
        public static bool ScalesByParameter(OpeningStyle style) => style != null && style.IsDynamic && style.Dynamic.WidthParam.Length > 0;

        /// <summary>
        /// Quy đổi sửa trên block động (tư thế reference, tham số động, thuộc tính ánh xạ) → sửa theo quy ước block cửa thường của tool: tư thế
        /// của ĐIỂM NEO (giữa ô cửa trên tim tường) + thuộc tính MA_KIEU / RONG / CAO. Tham số lật đổi trạng thái → lật bản lề / hướng mở.
        /// </summary>
        /// <param name="anchor">Điểm neo hiện tại của cửa (theo dữ liệu tường — khớp tư thế <paramref name="before"/>).</param>
        /// <param name="wallAngle">Hướng tường tại cửa (radian).</param>
        public static DynamicDoorChanges ToAnchorChanges(DoorBlockMap map, IReadOnlyList<FieldChange> fields, BimFingerprint before, BimFingerprint after,
            Vector2 anchor, double wallAngle)
        {
            if (before is null)
            {
                throw new ArgumentNullException(nameof(before));
            }

            if (after is null)
            {
                throw new ArgumentNullException(nameof(after));
            }

            map ??= new DoorBlockMap();
            List<FieldChange> list = (fields ?? Array.Empty<FieldChange>()).Where(f => f != null).ToList();

            // Tư thế điểm neo: ảnh của neo qua phép biến đổi reference trước → sau (dời / xoay / lật cả block) — chỉ khi danh sách có trường
            // tư thế (bản COPY chỉ xét xoay / lật; dời theo tường thì bỏ).
            bool hadPosition = list.Any(f => f.Field == ChangeFields.Position);
            bool hadTurn = list.Any(f => f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror);
            Func<Vector2, Vector2> pose = hadPosition || hadTurn ? BimPose.Map(before, after) : p => p;
            (Vector2 position, double rotation, double scaleY) = BimPose.Apply(pose, anchor, wallAngle, 1, 1);
            var anchorBefore = new BimFingerprint
            {
                BimId = before.BimId,
                Kind = before.Kind,
                Handle = before.Handle,
                X = anchor.X,
                Y = anchor.Y,
                Rotation = wallAngle,
                Layer = before.Layer,
                Block = before.Block,
            };
            BimFingerprint anchorAfter = anchorBefore.Clone();
            anchorAfter.Handle = after.Handle;
            anchorAfter.X = hadPosition ? position.X : anchor.X;
            anchorAfter.Y = hadPosition ? position.Y : anchor.Y;
            anchorAfter.Rotation = rotation;
            anchorAfter.ScaleY = scaleY;
            anchorAfter.Layer = after.Layer;
            anchorAfter.Block = after.Block;

            var result = new List<FieldChange>();
            var notes = new List<string>();
            double? swingAngle = null;
            foreach (FieldChange field in list)
            {
                string name = field.Field;
                if (name == ChangeFields.Position || name == ChangeFields.Rotation || name == ChangeFields.Mirror)
                {
                    continue; // tính lại theo điểm neo bên dưới
                }

                if (name.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string parameter = name.Substring(ChangeFields.DynamicPrefix.Length);
                    if (Is(parameter, map.WidthParam))
                    {
                        result.Add(Attribute(OpeningAttributeTags.Width, field.Before, field.After, "Rộng"));
                    }
                    else if (Is(parameter, map.AngleParam))
                    {
                        if (AttributeValues.TryParseNumber(field.After, out double radians))
                        {
                            swingAngle = Math.Min(OpeningStyle.MaxSwingAngle, Math.Max(OpeningStyle.MinSwingAngle, radians * 180 / Math.PI));
                        }
                        else
                        {
                            notes.Add($"Bỏ qua góc mở \"{field.After}\" (không phải số).");
                        }
                    }
                    else if (Is(parameter, map.HingeParam))
                    {
                        if (FlipToggled(field))
                        {
                            anchorAfter.ScaleX = -anchorAfter.ScaleX; // lật dọc tường = đổi phía bản lề
                        }
                    }
                    else if (Is(parameter, map.SwingParam))
                    {
                        if (FlipToggled(field))
                        {
                            anchorAfter.ScaleY = -anchorAfter.ScaleY; // lật qua tim tường = đổi hướng mở
                        }
                    }
                    else
                    {
                        notes.Add($"Tham số động {parameter} không có trong bảng ánh xạ của model cửa — không đổi thông số cửa (giữ trên block khi vẽ lại).");
                    }

                    continue;
                }

                if (name.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    string tag = name.Substring(ChangeFields.AttributePrefix.Length);
                    if (Is(tag, map.SizeAttribute))
                    {
                        if (AttributeValues.TryParseSize(field.After, out double width, out double height))
                        {
                            AttributeValues.TryParseSize(field.Before, out double oldWidth, out double oldHeight);
                            if (Math.Abs(width - oldWidth) > 1e-6)
                            {
                                result.Add(Attribute(OpeningAttributeTags.Width, Number(oldWidth), Number(width), "Rộng"));
                            }

                            if (Math.Abs(height - oldHeight) > 1e-6)
                            {
                                result.Add(Attribute(OpeningAttributeTags.Height, Number(oldHeight), Number(height), "Cao"));
                            }
                        }
                        else
                        {
                            result.Add(Attribute(OpeningAttributeTags.Width, field.Before, field.After, "Rộng")); // OpeningSync báo lỗi số
                        }
                    }
                    else if (Is(tag, map.NameAttribute))
                    {
                        result.Add(Attribute(OpeningAttributeTags.TypeCode, field.Before, field.After, "Mã kiểu"));
                    }
                    else
                    {
                        result.Add(field); // thuộc tính trùng tên tool (MA_KIEU / RONG / CAO / CAO_DO) dùng thẳng
                    }

                    continue;
                }

                result.Add(field); // tỷ lệ / layer / block → OpeningSync ghi chú
            }

            // Thuộc tính rộng lặp (tham số + chữ kích thước) → giữ cái sau cùng.
            result = result
                .GroupBy(f => f.Field, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.Last())
                .ToList();
            result.InsertRange(0, ChangeScanner.Diff(anchorBefore, anchorAfter)
                .Where(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror));

            var changes = new DynamicDoorChanges(result, anchorBefore, anchorAfter) { SwingAngle = swingAngle };
            changes.Notes.AddRange(notes);
            return changes;
        }

        /// <summary>Điểm neo của bản COPY / bản đối tác chèn: ảnh của neo gốc qua phép biến đổi reference gốc → bản sao.</summary>
        public static Vector2 CopyAnchor(Vector2 anchor, BimFingerprint stored, BimFingerprint actual)
        {
            if (stored is null || actual is null)
            {
                return anchor;
            }

            return BimPose.Map(stored, actual)(anchor);
        }

        /// <summary>Tên tham số / thuộc tính khớp (không phân biệt hoa thường, bỏ khoảng trắng / "_" / "-").</summary>
        public static bool Is(string? name, string? mapped) =>
            !string.IsNullOrEmpty(mapped) && string.Equals(Key(name), Key(mapped), StringComparison.Ordinal);

        private static FieldChange Attribute(string tag, string before, string after, string label) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = "Chữ " + label, Before = before ?? string.Empty, After = after ?? string.Empty };

        private static bool FlipToggled(FieldChange field) => Flipped(field.Before) != Flipped(field.After);

        private static bool Flipped(string? value)
        {
            string text = (value ?? string.Empty).Trim();
            return text.Length > 0 && text != "0" && !text.Equals("Not Flipped", StringComparison.OrdinalIgnoreCase)
                && !text.Equals("False", StringComparison.OrdinalIgnoreCase);
        }

        private static DynamicParameterInfo? Named(IEnumerable<DynamicParameterInfo> list, params string[] names)
        {
            List<DynamicParameterInfo> items = list.ToList();
            foreach (string name in names)
            {
                DynamicParameterInfo? hit = items.FirstOrDefault(p => Key(p.Name) == Key(name));
                if (hit != null)
                {
                    return hit;
                }
            }

            foreach (string name in names.Where(n => Key(n).Length >= 3))
            {
                DynamicParameterInfo? hit = items.FirstOrDefault(p => Key(p.Name).Contains(Key(name)));
                if (hit != null)
                {
                    return hit;
                }
            }

            return null;
        }

        private static string? NamedTag(IEnumerable<string> tags, params string[] names)
        {
            List<string> items = tags.ToList();
            foreach (string name in names)
            {
                string? hit = items.FirstOrDefault(t => Key(t) == Key(name));
                if (hit != null)
                {
                    return hit;
                }
            }

            return null;
        }

        /// <summary>Khóa so tên: không dấu, chữ HOA, bỏ khoảng trắng / "_" / "-" / ".".</summary>
        private static string Key(string? name)
        {
            var key = new StringBuilder();
            foreach (char raw in (name ?? string.Empty).Replace('Đ', 'D').Replace('đ', 'd').Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(raw) == UnicodeCategory.NonSpacingMark || raw == ' ' || raw == '_' || raw == '-' || raw == '.')
                {
                    continue;
                }

                key.Append(char.ToUpperInvariant(raw));
            }

            return key.ToString();
        }

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }
}
