using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Settings;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Ánh xạ mặt cắt phòng ↔ mô hình (B5, ADR-0022): X của hình (lật — nhìn ra cạnh phòng) → điểm trên đường cắt; Y = cao độ − cos sàn hoàn thiện (<see cref="Floor"/>).
    /// Lưu cùng block mặt cắt để đọc ngược vị trí cửa đúng như lúc vẽ.
    /// </summary>
    [System.Runtime.Serialization.DataContract]
    public sealed class SectionMapping
    {
        public SectionMapping()
        {
        }

        public SectionMapping(Vector2 linePoint, Vector2 direction, double lo, double length, double floor)
        {
            LineX = linePoint.X;
            LineY = linePoint.Y;
            Ux = direction.X;
            Uy = direction.Y;
            Lo = lo;
            Length = length;
            Floor = floor;
        }

        [System.Runtime.Serialization.DataMember(Name = "x", Order = 1)]
        public double LineX { get; set; }

        [System.Runtime.Serialization.DataMember(Name = "y", Order = 2)]
        public double LineY { get; set; }

        [System.Runtime.Serialization.DataMember(Name = "ux", Order = 3)]
        public double Ux { get; set; }

        [System.Runtime.Serialization.DataMember(Name = "uy", Order = 4)]
        public double Uy { get; set; }

        [System.Runtime.Serialization.DataMember(Name = "lo", Order = 5)]
        public double Lo { get; set; }

        [System.Runtime.Serialization.DataMember(Name = "length", Order = 6)]
        public double Length { get; set; }

        /// <summary>Cos sàn hoàn thiện của phòng lúc vẽ (Y = 0 của hình).</summary>
        [System.Runtime.Serialization.DataMember(Name = "floor", Order = 7)]
        public double Floor { get; set; }

        /// <summary>Điểm mô hình (toạ độ theo lưới) ứng với X của hình.</summary>
        public Vector2 ToModel(double x) => new Vector2(LineX, LineY) + (new Vector2(Ux, Uy) * (Lo + Length - x));
    }

    /// <summary>
    /// Nét đo được của mặt cắt phòng (B5): khóa "&lt;đích&gt;@&lt;toạ độ lúc vẽ&gt;". Đích: <see cref="Ceiling"/>, "floor:&lt;i&gt;:top|bottom" (lớp sàn thứ i từ mặt hoàn
    /// thiện đi xuống), "ceil:&lt;i&gt;:top|bottom" (lớp trần từ mặt dưới trần đi lên), "opening:&lt;mã&gt;:left|right|top|bottom" (ô cửa). Toạ độ = Y với cạnh ngang, X với cạnh đứng.
    /// </summary>
    public static class SectionMeasures
    {
        public const string Ceiling = "ceiling";

        public const string Top = "top";

        public const string Bottom = "bottom";

        public const string Left = "left";

        public const string Right = "right";

        private const string FloorPrefix = "floor:";

        private const string CeilingPrefix = "ceil:";

        private const string OpeningPrefix = "opening:";

        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static string FloorLayer(int index) => FloorPrefix + index.ToString(Invariant);

        public static string CeilingLayer(int index) => CeilingPrefix + index.ToString(Invariant);

        public static string Opening(string? openingId) => OpeningPrefix + (openingId ?? string.Empty);

        public static string Format(string target, double value) => target + "@" + Math.Round(value, 3).ToString("0.###", Invariant);

        /// <summary>Tách khóa đo; sai dạng → false.</summary>
        public static bool TryParse(string? measure, out string target, out double value)
        {
            target = string.Empty;
            value = 0;
            int at = measure?.LastIndexOf('@') ?? -1;
            if (at <= 0 || !double.TryParse(measure!.Substring(at + 1), NumberStyles.Float, Invariant, out value))
            {
                return false;
            }

            target = measure.Substring(0, at);
            return true;
        }

        /// <summary>Ngăn khóa đo các đoạn của một polyline (<see cref="DeployPolyline.MeasureKey"/>) — không có trong mã cấu kiện.</summary>
        public const char PolylineSeparator = '|';

        /// <summary>
        /// Đọc ngược một polyline đo được (ô cửa mặt cắt — 28/11): khóa gộp <paramref name="key"/> ("đoạn 0|đoạn 1|…"), đỉnh hiện tại (toạ độ hình). Mỗi đoạn có khóa → một
        /// lần đọc, toạ độ hiện tại = đầu đoạn lệch nhiều hơn (grip một đỉnh cũng đọc đủ, như nét rời). Số đoạn khác số khóa (đối tác vẽ lại hình) → không đọc gì.
        /// </summary>
        public static List<SectionReading> PolylineReadings(string? key, IReadOnlyList<Vector2> points, bool closed)
        {
            var result = new List<SectionReading>();
            string[] measures = (key ?? string.Empty).Split(PolylineSeparator);
            int count = points is null ? 0 : closed ? points.Count : points.Count - 1;
            if (points is null || points.Count < 2 || count != measures.Length)
            {
                return result;
            }

            for (int i = 0; i < count; i++)
            {
                if (!TryParse(measures[i], out string target, out double expected))
                {
                    continue;
                }

                Vector2 a = points[i];
                Vector2 b = points[(i + 1) % points.Count];
                bool horizontal = IsHorizontal(target);
                double va = horizontal ? a.Y : a.X;
                double vb = horizontal ? b.Y : b.X;
                result.Add(new SectionReading(target, expected, Math.Abs(va - expected) >= Math.Abs(vb - expected) ? va : vb));
            }

            return result;
        }

        /// <summary>Cạnh ngang (đo theo Y) hay đứng (đo theo X).</summary>
        public static bool IsHorizontal(string target) => !(target.EndsWith(":" + Left, StringComparison.Ordinal) || target.EndsWith(":" + Right, StringComparison.Ordinal));

        /// <summary>"floor:2:top" → ("floor", "2", "top"); "opening:abc:left" → ("opening", "abc", "left"); "ceiling" → ("ceiling", "", "").</summary>
        public static (string Kind, string Id, string Edge) Split(string target)
        {
            if (string.IsNullOrEmpty(target))
            {
                return (string.Empty, string.Empty, string.Empty);
            }

            int first = target.IndexOf(':');
            int last = target.LastIndexOf(':');
            if (first < 0 || last == first)
            {
                return (first < 0 ? target : target.Substring(0, first), first < 0 ? string.Empty : target.Substring(first + 1), string.Empty);
            }

            return (target.Substring(0, first), target.Substring(first + 1, last - first - 1), target.Substring(last + 1));
        }
    }

    /// <summary>Phần nào của mặt cắt phòng vào block nhóm (B5): nét cắt / nhìn / khuất / mảnh + hatch; trục, dim, ký hiệu, chữ, viền, tên ở ngoài.</summary>
    public static class SectionBlockRules
    {
        /// <summary>Loại block nhóm của mặt cắt (<see cref="GroupBlockData.ViewKind"/>).</summary>
        public const string Kind = "section";

        public static bool InBlock(DeployLine line) => line != null && !line.PreviewOnly && line.Kind != DeployStroke.Axis;

        public static bool InBlock(DeployHatch hatch) => hatch != null && !hatch.PreviewOnly;

        public static bool InBlock(DeployPolyline polyline) => polyline != null && polyline.Kind != DeployStroke.Frame;

        /// <summary>Băm phần trong block của hình (toạ độ làm tròn 0,1 mm) — mô hình đổi → băm đổi → dựng lại block (nếu chưa bị sửa tay).</summary>
        public static string GeneratedHash(RoomViewDrawing view)
        {
            var sb = new StringBuilder();
            if (view is null)
            {
                return DeployFingerprint.Hash(string.Empty);
            }

            Vector2 o = view.BlockOrigin;
            foreach (DeployLine line in view.Lines.Where(InBlock))
            {
                sb.Append('L').Append(line.Kind).Append(line.Source.Kind).Append(line.Source.Id);
                Append(sb, line.Line.Start - o);
                Append(sb, line.Line.End - o);
                sb.Append(line.Measure).Append(';');
            }

            foreach (DeployHatch hatch in view.Hatches.Where(InBlock))
            {
                sb.Append('H').Append(hatch.Pattern).Append(hatch.MaterialId).Append(Round(hatch.PaperSpacing)).Append(Round(hatch.Angle)).Append(hatch.Solid ? 'S' : 'N');
                foreach (List<Vector2> loop in hatch.Loops)
                {
                    foreach (Vector2 p in loop)
                    {
                        Append(sb, p - o);
                    }

                    sb.Append('|');
                }
            }

            foreach (DeployPolyline polyline in view.Polylines.Where(InBlock))
            {
                sb.Append('P').Append(polyline.Kind).Append(polyline.Closed ? 'C' : 'O').Append(polyline.Source.Kind).Append(polyline.Source.Id).Append(polyline.Role)
                    .Append(polyline.MeasureKey).Append(';');
                foreach (Vector2 p in polyline.Points)
                {
                    Append(sb, p - o);
                }

                foreach (double b in polyline.Bulges)
                {
                    sb.Append(Round(b)).Append(',');
                }
            }

            foreach (DeployDoorBlock door in view.DoorBlocks)
            {
                // Cửa theo mẫu: tên + chỗ + lật + nội dung (đổi mẫu → định nghĩa block đổi → dựng lại).
                sb.Append('D').Append(door.Name).Append(door.Mirror ? 'm' : 'n').Append(door.Source.Id).Append(DoorContentHash(door)).Append(';');
                Append(sb, door.Position - o);
            }

            sb.Append('S').Append(Round(view.Scale));
            return DeployFingerprint.Hash(sb.ToString());
        }

        /// <summary>Băm nội dung định nghĩa block cửa theo mẫu (so với định nghĩa đang có trong bản vẽ — giống thì dùng lại, khác thì vẽ lại).</summary>
        public static string DoorContentHash(DeployDoorBlock door)
        {
            var sb = new StringBuilder();
            sb.Append("dv4;"); // DV4: định nghĩa block cửa vẽ trước đó dựng lại MỘT lần để ghi thông tin đọc ngược BEDIT
            if (door.Dynamic is TPArch.Core.Walls.DoorSampleDynamic dynamic)
            {
                // Block động (DV4): block + tư thế + tham số đã đặt — đổi cỡ cửa / tham số → dựng lại.
                sb.Append('Y').Append(dynamic.Block).Append(Round(dynamic.Rotation)).Append(Round(dynamic.ScaleX)).Append(Round(dynamic.ScaleY)).Append(';');
                foreach (TPArch.Core.Walls.DoorDynamicValue value in dynamic.Values)
                {
                    sb.Append(value.Name).Append('=').Append(value.Value).Append(';');
                }
            }

            foreach (DeployPolyline polyline in door.Polylines)
            {
                sb.Append('P').Append(polyline.Kind).Append(polyline.Closed ? 'C' : 'O').Append(polyline.Role).Append(';');
                foreach (Vector2 p in polyline.Points)
                {
                    Append(sb, p);
                }

                foreach (double bulge in polyline.Bulges)
                {
                    sb.Append(Round(bulge)).Append(',');
                }
            }

            foreach (DeployHatch hatch in door.Hatches)
            {
                sb.Append('H').Append(hatch.Pattern).Append(hatch.MaterialId).Append(Round(hatch.PaperSpacing)).Append(Round(hatch.Scale)).Append(Round(hatch.Angle)).Append(hatch.FixedScale ? 'F' : 'D');
                foreach (List<Vector2> loop in hatch.Loops)
                {
                    foreach (Vector2 p in loop)
                    {
                        Append(sb, p);
                    }

                    sb.Append('|');
                }
            }

            foreach (DeployDoorText text in door.Texts)
            {
                sb.Append('T').Append(text.Text).Append('|').Append(Round(text.Height)).Append(Round(text.Angle)).Append(';'); // chỉ khi mẫu có chữ — block cũ không đổi dấu
                Append(sb, text.Center);
            }

            return DeployFingerprint.Hash(sb.ToString());
        }

        /// <summary>Băm nội dung block từ vân tay từng nét (thứ tự không quan trọng) — so với lúc tool vẽ để biết block bị sửa tay.</summary>
        public static string ContentHash(IEnumerable<string> fingerprints) =>
            DeployFingerprint.Hash(string.Join("|", (fingerprints ?? Enumerable.Empty<string>()).OrderBy(x => x, StringComparer.Ordinal)));

        private static void Append(StringBuilder sb, Vector2 p) => sb.Append(Round(p.X)).Append(',').Append(Round(p.Y)).Append(';');

        private static string Round(double value) => Math.Round(value, 1).ToString("0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>Một nét đo được trong block mặt cắt: đích, toạ độ lúc tool vẽ, toạ độ hiện tại (cùng hệ toạ độ hình).</summary>
    public sealed class SectionReading
    {
        public SectionReading(string target, double expected, double actual)
        {
            Target = target ?? string.Empty;
            Expected = expected;
            Actual = actual;
        }

        public string Target { get; }

        public double Expected { get; }

        public double Actual { get; }
    }

    /// <summary>Ô cửa đọc ngược từ mặt cắt: giá trị null = không đổi.</summary>
    public sealed class SectionOpeningEdit
    {
        public string OpeningId { get; set; } = string.Empty;

        public string WallId { get; set; } = string.Empty;

        public string Code { get; set; } = string.Empty;

        /// <summary>Tâm ô cửa mới (toạ độ mô hình, trên đường cắt) — chiếu lên tim tường để ra vị trí.</summary>
        public Vector2? Center { get; set; }

        public double? Width { get; set; }

        public double? Height { get; set; }

        public double? Sill { get; set; }
    }

    /// <summary>Kết quả đọc ngược một mặt cắt phòng (B5): thông số mô hình theo mặt cắt + câu mô tả từng thay đổi.</summary>
    public sealed class SectionEdits
    {
        public double? CeilingHeight { get; set; }

        /// <summary>Lớp sàn (chỉ số → dày mới).</summary>
        public Dictionary<int, double> FloorLayers { get; } = new Dictionary<int, double>();

        public Dictionary<int, double> CeilingLayers { get; } = new Dictionary<int, double>();

        public List<SectionOpeningEdit> Openings { get; } = new List<SectionOpeningEdit>();

        /// <summary>"Cao trần 2800 → 2700"… — rỗng = không đọc được thay đổi nào.</summary>
        public List<string> Changes { get; } = new List<string>();

        public bool IsEmpty => Changes.Count == 0;

        public bool HasRoomChanges => CeilingHeight.HasValue || FloorLayers.Count > 0 || CeilingLayers.Count > 0;

        /// <summary>Ghi cao trần / dày lớp vào phòng (lớp rỗng → dày tổng FloorFinishThickness / CeilingThickness). Trả true nếu có đổi.</summary>
        public bool ApplyTo(Room room)
        {
            if (room is null || !HasRoomChanges)
            {
                return false;
            }

            if (CeilingHeight.HasValue)
            {
                room.CeilingHeight = CeilingHeight.Value;
            }

            foreach (KeyValuePair<int, double> layer in FloorLayers)
            {
                if (room.FloorLayers.Count > 0)
                {
                    if (layer.Key < room.FloorLayers.Count)
                    {
                        room.FloorLayers[layer.Key].Thickness = layer.Value;
                    }
                }
                else if (layer.Key == 0)
                {
                    room.FloorFinishThickness = layer.Value;
                }
            }

            foreach (KeyValuePair<int, double> layer in CeilingLayers)
            {
                if (room.CeilingLayers.Count > 0)
                {
                    if (layer.Key < room.CeilingLayers.Count)
                    {
                        room.CeilingLayers[layer.Key].Thickness = layer.Value;
                    }
                }
                else if (layer.Key == 0)
                {
                    room.CeilingThickness = layer.Value;
                }
            }

            RoomRules.SyncLayers(room);
            return true;
        }
    }

    /// <summary>
    /// Đọc ngược mặt cắt phòng bị sửa tay (B5, người dùng chốt 16/11 — hai chiều): chỉ nét đo được đã DỜI (lệch &gt; sai số) mới tính; giá trị mới tính TUYỆT ĐỐI từ hình
    /// (cao trần = Y, dày lớp = đỉnh − đáy, rộng = phải − trái, cao = đỉnh − đáy, bậu = cos đáy − chân tường, tâm = ánh xạ X → mô hình) rồi so với mô hình hiện tại. Thuần.
    /// </summary>
    public static class SectionReadBack
    {
        private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        public static SectionEdits Read(IEnumerable<SectionReading> readings, Room room, IEnumerable<RoomOpening> openings, SectionMapping mapping, double tolerance = 1.0)
        {
            var edits = new SectionEdits();
            if (room is null || mapping is null)
            {
                return edits;
            }

            List<SectionReading> all = (readings ?? Enumerable.Empty<SectionReading>()).Where(r => r != null).ToList();
            bool Moved(SectionReading r) => Math.Abs(r.Actual - r.Expected) > tolerance;
            SectionReading? Find(string target) => all.FirstOrDefault(r => r.Target == target);
            double Actual(string target, double fallback) => Find(target)?.Actual ?? fallback;

            // Cao trần: đường trần hoặc đáy lớp trần đầu.
            SectionReading? ceiling = Find(SectionMeasures.Ceiling) ?? Find(SectionMeasures.CeilingLayer(0) + ":" + SectionMeasures.Bottom);
            if (ceiling != null && Moved(ceiling) && Math.Abs(ceiling.Actual - room.CeilingHeight) > tolerance && ceiling.Actual > 0)
            {
                edits.CeilingHeight = Round(ceiling.Actual);
                edits.Changes.Add($"Cao trần {Text(room.CeilingHeight)} → {Text(edits.CeilingHeight.Value)}");
            }

            // Lớp sàn: gốc = mặt hoàn thiện (đỉnh lớp 1), đi xuống; lớp trần: gốc = mặt dưới trần (đáy lớp 1 = cao trần), đi lên.
            ReadLayers(all, "floor", EffectiveFloor(room), edits.FloorLayers, "Lớp sàn", edits.Changes, tolerance, upward: false,
                Actual(SectionMeasures.FloorLayer(0) + ":" + SectionMeasures.Top, 0));
            ReadLayers(all, "ceil", EffectiveCeiling(room), edits.CeilingLayers, "Lớp trần", edits.Changes, tolerance, upward: true,
                Actual(SectionMeasures.CeilingLayer(0) + ":" + SectionMeasures.Bottom, room.CeilingHeight));

            // Ô cửa.
            var byOpening = all.Select(r => (Reading: r, Parts: SectionMeasures.Split(r.Target)))
                .Where(x => x.Parts.Kind == "opening" && x.Parts.Id.Length > 0)
                .GroupBy(x => x.Parts.Id);
            List<RoomOpening> current = (openings ?? Enumerable.Empty<RoomOpening>()).ToList();
            foreach (var group in byOpening)
            {
                if (!group.Any(x => Moved(x.Reading)))
                {
                    continue;
                }

                RoomOpening? opening = current.FirstOrDefault(o => o.OpeningId == group.Key);
                if (opening is null)
                {
                    continue; // cửa đã xóa
                }

                SectionReading? Edge(string name) => group.Select(x => x.Reading).FirstOrDefault(r => SectionMeasures.Split(r.Target).Edge == name);
                SectionReading? left = Edge(SectionMeasures.Left);
                SectionReading? right = Edge(SectionMeasures.Right);
                SectionReading? top = Edge(SectionMeasures.Top);
                SectionReading? bottom = Edge(SectionMeasures.Bottom);
                var edit = new SectionOpeningEdit { OpeningId = opening.OpeningId, WallId = opening.WallId, Code = opening.Code };
                string name = opening.Code.Length > 0 ? opening.Code : "Cửa";

                if (left != null && right != null && (Moved(left) || Moved(right)))
                {
                    double width = Math.Abs(right.Actual - left.Actual);
                    if (Math.Abs(width - opening.Width) > tolerance && width > tolerance)
                    {
                        edit.Width = Round(width);
                        edits.Changes.Add($"{name}: rộng {Text(opening.Width)} → {Text(edit.Width.Value)}");
                    }

                    // Đường cắt ở giữa phòng, cửa ở mặt tường → chỉ lấy phần dời DỌC phương cắt, đặt lên tâm cửa hiện tại (nằm trên tường).
                    var u = new Vector2(mapping.Ux, mapping.Uy);
                    double along = (mapping.ToModel((left.Actual + right.Actual) / 2) - opening.Center).Dot(u);
                    if (Math.Abs(along) > tolerance)
                    {
                        edit.Center = opening.Center + (u * along);
                        edits.Changes.Add($"{name}: dời {Text(Math.Abs(along))}");
                    }
                }

                if (bottom != null && Moved(bottom))
                {
                    double wallBase = opening.Bottom - opening.Sill;
                    double sill = Math.Max(0, mapping.Floor + bottom.Actual - wallBase);
                    if (Math.Abs(sill - opening.Sill) > tolerance)
                    {
                        edit.Sill = Round(sill);
                        edits.Changes.Add($"{name}: bậu {Text(opening.Sill)} → {Text(edit.Sill.Value)}");
                    }
                }

                if (top != null && bottom != null && (Moved(top) || Moved(bottom)))
                {
                    double height = top.Actual - bottom.Actual;
                    if (height > tolerance && Math.Abs(height - opening.Height) > tolerance)
                    {
                        edit.Height = Round(height);
                        edits.Changes.Add($"{name}: cao {Text(opening.Height)} → {Text(edit.Height.Value)}");
                    }
                }

                if (edit.Center.HasValue || edit.Width.HasValue || edit.Height.HasValue || edit.Sill.HasValue)
                {
                    edits.Openings.Add(edit);
                }
            }

            return edits;
        }

        /// <summary>Dày lớp sàn đang dùng (rỗng → một lớp dày hoàn thiện), như mặt cắt vẽ.</summary>
        public static List<double> EffectiveFloor(Room room) =>
            room.FloorLayers.Count > 0 ? room.FloorLayers.Select(l => l.Thickness).ToList()
            : room.FloorFinishThickness > 0 ? new List<double> { room.FloorFinishThickness } : new List<double>();

        public static List<double> EffectiveCeiling(Room room) =>
            room.CeilingLayers.Count > 0 ? room.CeilingLayers.Select(l => l.Thickness).ToList()
            : room.CeilingThickness > 0 ? new List<double> { room.CeilingThickness } : new List<double>();

        /// <summary>
        /// Dày lớp theo chồng lớp (từ gốc ra xa): mỗi lớp bắt đầu ở mép xa MỚI của lớp trước (lớp đầu: <paramref name="start"/>); mép xa của lớp đã dời → dày = mép xa − mép
        /// gần; chưa dời → lớp đi theo, giữ dày (dời đáy trần = hạ trần, lớp trần không dày thêm). Mép gần (trùng mép xa lớp trước) bỏ qua.
        /// </summary>
        private static void ReadLayers(List<SectionReading> all, string kind, List<double> current, Dictionary<int, double> result, string label, List<string> changes,
            double tolerance, bool upward, double start)
        {
            string farEdge = upward ? SectionMeasures.Top : SectionMeasures.Bottom;
            // Nét trùng khóa (COPY / OFFSET nét đo trong REFEDIT mang theo thẻ) → lấy nét đầu, không ném lỗi.
            var far = all.Select(r => (Reading: r, Parts: SectionMeasures.Split(r.Target)))
                .Where(x => x.Parts.Kind == kind && x.Parts.Edge == farEdge && int.TryParse(x.Parts.Id, NumberStyles.Integer, Invariant, out _))
                .GroupBy(x => int.Parse(x.Parts.Id, Invariant))
                .ToDictionary(g => g.Key, g => g.First().Reading);
            double sign = upward ? 1 : -1;
            double near = start;
            for (int i = 0; far.ContainsKey(i); i++)
            {
                SectionReading edge = far[i];
                double old = i < current.Count ? current[i] : Math.Abs(edge.Expected - near);
                bool moved = Math.Abs(edge.Actual - edge.Expected) > tolerance;
                double farNew = moved ? edge.Actual : near + (sign * old);
                double thickness = Round((farNew - near) * sign);
                near = farNew;
                if (moved && thickness > 0 && Math.Abs(thickness - old) > tolerance)
                {
                    result[i] = thickness;
                    changes.Add($"{label} {i + 1}: {Text(old)} → {Text(thickness)}");
                }
            }
        }

        private static double Round(double value) => Math.Round(value, 0);

        private static string Text(double value) => Math.Round(value, 0).ToString("0", Invariant);
    }
}
