using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Core.Project
{
    /// <summary>
    /// Một sửa cửa làm trên FILE TỔNG chưa ghi vào file xref (người dùng chốt 02/12 — spec xref-normalize "Sửa cửa xref từ hình triển khai"): mọi cửa của một kiểu (Đồng bộ,
    /// <see cref="OpeningId"/> rỗng) hoặc một cửa (Riêng). Trường null = giữ như trong xref.
    /// </summary>
    [DataContract]
    public sealed class XrefDoorEdit
    {
        public XrefDoorEdit()
        {
            SetDefaults();
        }

        /// <summary>Mã cửa trong xref (không hậu tố bản chèn); rỗng = mọi cửa của kiểu <see cref="TypeId"/>.</summary>
        [DataMember(Name = "openingId", Order = 1)]
        public string OpeningId { get; set; } = null!;

        /// <summary>Đồng bộ: kiểu cửa. Một cửa: kiểu cửa sẽ theo (<see cref="Own"/> = false) hoặc kiểu đã rời (Own = true — để về lại).</summary>
        [DataMember(Name = "typeId", Order = 2)]
        public string TypeId { get; set; } = null!;

        /// <summary>Một cửa: thông số riêng (rời kiểu).</summary>
        [DataMember(Name = "own", Order = 3, EmitDefaultValue = false)]
        public bool Own { get; set; }

        [DataMember(Name = "code", Order = 4, EmitDefaultValue = false)]
        public string? Code { get; set; }

        [DataMember(Name = "doorTypeId", Order = 5, EmitDefaultValue = false)]
        public string? DoorTypeId { get; set; }

        [DataMember(Name = "symbol", Order = 6, EmitDefaultValue = false)]
        public string? Symbol { get; set; }

        [DataMember(Name = "height", Order = 7, EmitDefaultValue = false)]
        public double? Height { get; set; }

        [DataMember(Name = "sill", Order = 8, EmitDefaultValue = false)]
        public double? Sill { get; set; }

        [DataMember(Name = "lintelTop", Order = 9, EmitDefaultValue = false)]
        public bool? LintelTop { get; set; }

        [DataMember(Name = "lintelBottom", Order = 10, EmitDefaultValue = false)]
        public bool? LintelBottom { get; set; }

        [DataMember(Name = "style", Order = 11, EmitDefaultValue = false)]
        public OpeningStyle? Style { get; set; }

        /// <summary>Bề rộng ô cửa (mm) — mini panel cửa ô Rộng (09/12); Đồng bộ = rộng của kiểu.</summary>
        [DataMember(Name = "width", Order = 12, EmitDefaultValue = false)]
        public double? Width { get; set; }

        internal bool HasValues => Code != null || DoorTypeId != null || Symbol != null || Height != null || Sill != null || LintelTop != null || LintelBottom != null || Style != null || Width != null;

        internal void ApplyTo(WallOpening opening)
        {
            opening.Name = Code ?? opening.Name;
            opening.DoorTypeId = DoorTypeId ?? opening.DoorTypeId;
            opening.Symbol = Symbol ?? opening.Symbol;
            opening.Height = Height ?? opening.Height;
            opening.SillHeight = Sill ?? opening.SillHeight;
            opening.LintelTop = LintelTop ?? opening.LintelTop;
            opening.LintelBottom = LintelBottom ?? opening.LintelBottom;
            opening.Style = Style?.Clone() ?? opening.Style;
            opening.Width = Width ?? opening.Width;
        }

        /// <summary>Trường có giá trị của <paramref name="other"/> đè lên.</summary>
        internal void Merge(XrefDoorEdit other)
        {
            Code = other.Code ?? Code;
            DoorTypeId = other.DoorTypeId ?? DoorTypeId;
            Symbol = other.Symbol ?? Symbol;
            Height = other.Height ?? Height;
            Sill = other.Sill ?? Sill;
            LintelTop = other.LintelTop ?? LintelTop;
            LintelBottom = other.LintelBottom ?? LintelBottom;
            Style = other.Style?.Clone() ?? Style;
            Width = other.Width ?? Width;
        }

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            OpeningId ??= string.Empty;
            TypeId ??= string.Empty;
        }

        private void SetDefaults()
        {
            OpeningId = string.Empty;
            TypeId = string.Empty;
        }
    }

    /// <summary>
    /// Sửa cửa của xref từ hình triển khai trên file tổng (thuần — test <c>XrefDoorEditsTests</c>): số sửa nhớ ở file tổng (<see cref="XrefNormalizeEntry.DoorEdits"/>), bộ đọc
    /// cấu kiện trong xref áp ngay khi đọc (mặt cắt / mặt đứng đổi liền, Ctrl+Z được), ghi vào file xref khi người dùng bấm Cập nhật xref (hoặc mở tab Chuẩn hóa › Xong).
    /// </summary>
    public static class XrefDoorEdits
    {
        /// <summary>Tiền tố khóa cửa xref trên mini panel cửa (dùng chung panel cửa nền đối tác).</summary>
        public const string KeyPrefix = "xref:";

        public static bool IsKey(string? key) => key != null && key.StartsWith(KeyPrefix, StringComparison.Ordinal);

        public static string Key(string openingId) => KeyPrefix + openingId;

        public static string OpeningId(string key) => IsKey(key) ? key.Substring(KeyPrefix.Length) : string.Empty;

        /// <summary>Số sửa (kiểu cửa / cửa riêng) đang chờ ghi vào file xref.</summary>
        public static int Pending(XrefNormalizeSettings? settings) => settings?.Entries.Sum(e => e.DoorEdits.Count) ?? 0;

        /// <summary>Áp các sửa đang chờ lên cửa của <paramref name="wall"/> (mã cửa như trong xref). true = có cửa đổi.</summary>
        public static bool Apply(IReadOnlyCollection<XrefDoorEdit>? edits, Wall wall)
        {
            bool changed = false;
            foreach (WallOpening opening in wall?.Openings ?? new List<WallOpening>())
            {
                changed |= Apply(edits, opening);
            }

            return changed;
        }

        /// <summary>Áp các sửa đang chờ lên một cửa. true = cửa đổi.</summary>
        public static bool Apply(IReadOnlyCollection<XrefDoorEdit>? edits, WallOpening opening)
        {
            if (edits is null || edits.Count == 0 || opening is null)
            {
                return false;
            }

            XrefDoorEdit? single = edits.FirstOrDefault(e => e.OpeningId.Length > 0 && e.OpeningId == opening.Id);
            string typeId = single is null ? opening.TypeId : single.Own ? string.Empty : single.TypeId;
            XrefDoorEdit? shared = typeId.Length == 0 ? null : edits.FirstOrDefault(e => e.OpeningId.Length == 0 && e.TypeId == typeId);
            if (single is null && shared is null)
            {
                return false;
            }

            string before = JsonCodec.Serialize(opening);
            opening.TypeId = typeId;
            single?.ApplyTo(opening);
            shared?.ApplyTo(opening);
            return JsonCodec.Serialize(opening) != before;
        }

        /// <summary>Áp các sửa Đồng bộ lên bộ kiểu cửa (file xref khi ghi). true = có kiểu đổi.</summary>
        public static bool ApplyTypes(IEnumerable<XrefDoorEdit>? edits, IReadOnlyCollection<DoorType> types)
        {
            bool changed = false;
            foreach (XrefDoorEdit edit in (edits ?? Enumerable.Empty<XrefDoorEdit>()).Where(e => e.OpeningId.Length == 0))
            {
                if (DoorTypeRules.Find(types, edit.TypeId) is DoorType type)
                {
                    string before = JsonCodec.Serialize(type);
                    SetType(type, edit);
                    changed |= JsonCodec.Serialize(type) != before;
                }
            }

            return changed;
        }

        /// <summary>Loại hiện của cửa: ô trống / cửa sổ / cửa đi (theo ký hiệu; rỗng → đoán theo bậu như mặt cắt).</summary>
        public static string KindOf(WallOpening opening)
        {
            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            return opening.Symbol == DoorSymbol.Hole ? XrefDoorKind.Hole : LintelRules.IsWindowLike(opening) ? XrefDoorKind.Window : XrefDoorKind.Door;
        }

        /// <summary>Trạng thái cửa cho mini panel (<paramref name="opening"/> = cửa đã áp sửa đang chờ).</summary>
        public static PartnerOpeningState State(WallOpening opening, IEnumerable<DoorType>? types)
        {
            string kind = KindOf(opening);
            return new PartnerOpeningState
            {
                Kind = kind == XrefDoorKind.Hole ? PartnerOpeningType.Skip : kind == XrefDoorKind.Window ? PartnerOpeningType.Window : PartnerOpeningType.Door,
                Width = opening.Width,
                Height = opening.Height,
                Sill = opening.SillHeight,
                Own = opening.TypeId.Length == 0,
                Xref = true,
                Code = DoorTypeRules.Find(types, opening.TypeId)?.Code ?? opening.Name,
                LintelTop = LintelRules.HasTop(opening),
                LintelBottom = LintelRules.HasBottom(opening, LintelRules.IsWindowLike(opening)),
                Style = opening.Style.Clone(),
            };
        }

        /// <summary>
        /// Ghi một thay đổi của mini panel. Đồng bộ (cửa theo kiểu): đổi kiểu trong <paramref name="types"/> + chờ ghi ở mọi xref của <paramref name="sharing"/>; Riêng: chỉ cửa này
        /// ở <paramref name="entry"/>. true = có đổi.
        /// </summary>
        /// <param name="entry">Xref chứa cửa.</param>
        /// <param name="opening">Cửa đang có (đã áp sửa đang chờ, mã cửa như trong xref).</param>
        /// <param name="sharing">Các xref có cửa cùng kiểu (gồm <paramref name="entry"/>).</param>
        public static bool Edit(XrefNormalizeEntry entry, WallOpening opening, PartnerOpeningPatch patch, List<DoorType> types, ProjectSettings? settings, IEnumerable<XrefNormalizeEntry>? sharing)
        {
            if (entry is null)
            {
                throw new ArgumentNullException(nameof(entry));
            }

            if (opening is null || patch is null || types is null)
            {
                return false;
            }

            XrefDoorEdit? single = entry.DoorEdits.FirstOrDefault(e => e.OpeningId.Length > 0 && e.OpeningId == opening.Id);
            DoorType? type = DoorTypeRules.Find(types, opening.TypeId);
            bool changed = false;
            if (patch.Own == true && opening.TypeId.Length > 0)
            {
                if (single is null)
                {
                    entry.DoorEdits.Add(single = new XrefDoorEdit { OpeningId = opening.Id, TypeId = opening.TypeId });
                }

                single.Own = true;
                single.Merge(Snapshot(opening)); // rời kiểu: giữ nguyên số đang có (kiểu đổi sau này không kéo theo)
                opening.TypeId = string.Empty;
                type = null;
                changed = true;
            }
            else if (patch.Own == false && opening.TypeId.Length == 0)
            {
                DoorType? back = DoorTypeRules.Find(types, single?.TypeId)
                    ?? types.FirstOrDefault(t => t.Code.Length > 0 && string.Equals(t.Code, opening.Name, StringComparison.OrdinalIgnoreCase));
                if (back is null)
                {
                    return false; // không biết kiểu để về
                }

                entry.DoorEdits.RemoveAll(e => e.OpeningId.Length > 0 && e.OpeningId == opening.Id);
                single = new XrefDoorEdit
                {
                    OpeningId = opening.Id, TypeId = back.Id, Code = back.Code, DoorTypeId = back.DoorTypeId, Symbol = back.Symbol, Height = back.Height, Sill = back.SillHeight, Width = back.Width > 0 ? back.Width : (double?)null,
                    Style = back.Style.Clone(),
                };
                entry.DoorEdits.Add(single);
                opening.TypeId = back.Id;
                single.ApplyTo(opening);
                type = back;
                changed = true;
            }

            XrefDoorEdit? values = Values(opening, type, patch, types, settings);
            if (values is null)
            {
                return changed;
            }

            if (opening.TypeId.Length > 0)
            {
                // Kiểu chưa có trong bộ kiểu của file tổng (xref chuẩn hóa ở file tổng khác): vẫn sửa mọi cửa cùng kiểu.
                if (type != null)
                {
                    SetType(type, values);
                }

                string typeId = opening.TypeId;
                foreach (XrefNormalizeEntry each in (sharing ?? Enumerable.Empty<XrefNormalizeEntry>()).Concat(new[] { entry }).Distinct().ToList())
                {
                    XrefDoorEdit? shared = each.DoorEdits.FirstOrDefault(e => e.OpeningId.Length == 0 && e.TypeId == typeId);
                    if (shared is null)
                    {
                        each.DoorEdits.Add(shared = new XrefDoorEdit { TypeId = typeId });
                    }

                    shared.Merge(values);
                }

                return true;
            }

            if (single is null)
            {
                entry.DoorEdits.Add(single = new XrefDoorEdit { OpeningId = opening.Id, Own = true });
            }

            single.Merge(values);
            return true;
        }

        /// <summary>Bỏ các sửa vừa ghi vào file xref (đúng nội dung lúc ghi); sửa thêm sau đó còn lại.</summary>
        public static void Clear(XrefNormalizeEntry? entry, IEnumerable<XrefDoorEdit>? written)
        {
            var done = new HashSet<string>((written ?? Enumerable.Empty<XrefDoorEdit>()).Select(e => JsonCodec.Serialize(e)), StringComparer.Ordinal);
            entry?.DoorEdits.RemoveAll(e => done.Contains(JsonCodec.Serialize(e)));
        }

        /// <summary>
        /// Cấu kiện của <paramref name="walls"/> dưới điểm bấm (cùng toạ độ): ô cửa (dải trong tường) trước, rồi tường, rồi nét ký hiệu cửa ngoài tường (mẫu mặt bằng nhô ra như
        /// cửa sổ bục, cánh mở — ảnh 09/12), rồi vùng cánh mở. null = không trúng.
        /// </summary>
        /// <param name="reach">Nới vùng bấm (mm).</param>
        public static (string Kind, string Id)? Hit(IEnumerable<Wall>? walls, Vector2 at, double reach) =>
            Hit((walls ?? Enumerable.Empty<Wall>()).Select(w => (w, false)), at, reach);

        /// <summary>
        /// Như <see cref="Hit(IEnumerable{Wall}, Vector2, double)"/> kèm cửa tự do (10/12 — tường mang ảo <c>FreeDoors.Placed</c>, không phải tường thật): cùng MỘT lượt dò, trúng thân
        /// ô cửa (tường thật hay cửa tự do) trước, rồi tường thật, nét ký hiệu, cánh mở; phần thừa hai đầu tường mang ảo không bao giờ thành "tường".
        /// </summary>
        public static (string Kind, string Id)? Hit(IEnumerable<Wall>? walls, IEnumerable<Wall>? freeDoors, Vector2 at, double reach) =>
            Hit((walls ?? Enumerable.Empty<Wall>()).Select(w => (w, false)).Concat((freeDoors ?? Enumerable.Empty<Wall>()).Select(w => (w, true))), at, reach);

        private static (string Kind, string Id)? Hit(IEnumerable<(Wall Wall, bool Carrier)> items, Vector2 at, double reach)
        {
            (string, string)? wallHit = null;
            (string, string)? leafHit = null;
            var near = new List<Wall>();
            foreach ((Wall wall, bool carrier) in items)
            {
                WallLayout layout;
                try
                {
                    layout = new WallLayout(wall, useJoins: false);
                }
                catch (ArgumentException)
                {
                    continue; // tường hỏng
                }

                double half = layout.Thickness / 2;
                foreach (WallOpening opening in wall.Openings)
                {
                    Vector2 a = layout.PointAtStation(opening.Start, layout.Center), b = layout.PointAtStation(opening.End, layout.Center);
                    double length = a.DistanceTo(b);
                    if (length < 1)
                    {
                        continue;
                    }

                    Vector2 u = (b - a).Normalized();
                    double along = (at - a).Dot(u), side = (at - a).Dot(u.PerpendicularLeft());
                    if (along >= -length - reach && along <= (2 * length) + reach && Math.Abs(side) <= half + SymbolReach + reach && !near.Contains(wall))
                    {
                        near.Add(wall); // ký hiệu cửa có thể nhô ra ngoài dải tường — dò nét sau
                    }

                    if (along < -reach || along > length + reach)
                    {
                        continue;
                    }

                    if (Math.Abs(side) <= half + reach)
                    {
                        return ("opening", opening.Id);
                    }

                    // Cánh mở nằm ngoài tường: ô vuông cạnh = rộng cửa phía mở.
                    double open = opening.Swing == OpeningSwing.Right ? -side : side;
                    if (leafHit is null && KindOf(opening) == XrefDoorKind.Door && open > 0 && open <= half + length)
                    {
                        leafHit = ("opening", opening.Id);
                    }
                }

                if (wallHit is null && !carrier && OnWall(wall, layout, at, reach))
                {
                    wallHit = (SolidKinds.Wall, wall.Id);
                }
            }

            return wallHit ?? SymbolHit(near, at, reach) ?? leafHit;
        }

        /// <summary>Ký hiệu cửa nhô ra ngoài mặt tường tối đa (mm) — chỉ để lọc tường cần dò nét.</summary>
        private const double SymbolReach = 5000;

        /// <summary>Cửa có nét ký hiệu mặt bằng (mẫu mặt bằng / ký hiệu tham số, như tường vẽ) cách <paramref name="at"/> không quá <paramref name="reach"/>; gần nhất.</summary>
        private static (string Kind, string Id)? SymbolHit(List<Wall> walls, Vector2 at, double reach)
        {
            (string, string)? best = null;
            double bestDistance = double.MaxValue;
            foreach (Wall wall in walls)
            {
                WallShape shape;
                try
                {
                    shape = WallGeometry.Compute(wall, _ => DoorSymbol.Door1); // ký hiệu rỗng → cửa một cánh (như tường vẽ khi thiếu loại)
                }
                catch (ArgumentException)
                {
                    continue;
                }

                foreach (OpeningSymbol symbol in shape.Symbols)
                {
                    double distance = symbol.Lines.Select(l => l.DistanceTo(at)).Concat(symbol.Arcs.Select(c => ArcDistance(c, at))).DefaultIfEmpty(double.MaxValue).Min();
                    if (distance <= reach && distance < bestDistance)
                    {
                        best = ("opening", symbol.OpeningId);
                        bestDistance = distance;
                    }
                }
            }

            return best;
        }

        private static double ArcDistance(ArcData arc, Vector2 at)
        {
            Vector2 v = at - arc.Center;
            double sweep = Normalize(arc.EndAngle - arc.StartAngle);
            if (v.Length > Tolerance.Length && Normalize(v.Angle - arc.StartAngle) <= sweep)
            {
                return Math.Abs(v.Length - arc.Radius);
            }

            Vector2 Point(double angle) => arc.Center + new Vector2(Math.Cos(angle) * arc.Radius, Math.Sin(angle) * arc.Radius);
            return Math.Min(Point(arc.StartAngle).DistanceTo(at), Point(arc.EndAngle).DistanceTo(at));
        }

        private static double Normalize(double angle)
        {
            double full = 2 * Math.PI;
            angle %= full;
            return angle < 0 ? angle + full : angle;
        }

        private static bool OnWall(Wall wall, WallLayout layout, Vector2 at, double reach)
        {
            List<Vector2> outline = (wall.Outline ?? new List<WallVertex>()).Select(v => new Vector2(v.X, v.Y)).ToList();
            return outline.Count >= 3
                ? PolygonClip.Contains(outline, at)
                : Polyline2.Segments(layout.Polyline(layout.Center, finish: false), wall.Closed).Any(s => s.DistanceTo(at) <= (layout.Thickness / 2) + reach);
        }

        /// <summary>
        /// Mã <paramref name="code"/> đã thuộc một KIỂU cửa khác (không phải kiểu của <paramref name="opening"/>) — đổi tên Đồng bộ thành mã đó làm hai kiểu trùng mã
        /// (<see cref="DoorTypeRules"/> báo lỗi) nên phải chặn. Cửa Riêng đặt trùng mã được.
        /// </summary>
        public static bool CodeTaken(IEnumerable<DoorType>? types, WallOpening opening, string code) =>
            opening != null && !string.IsNullOrWhiteSpace(code)
            && (types ?? Enumerable.Empty<DoorType>()).Any(t => t.Id != opening.TypeId && string.Equals(t.Code.Trim(), code.Trim(), StringComparison.OrdinalIgnoreCase));

        private static XrefDoorEdit Snapshot(WallOpening opening) => new XrefDoorEdit
        {
            Code = opening.Name, DoorTypeId = opening.DoorTypeId, Symbol = opening.Symbol, Height = opening.Height, Sill = opening.SillHeight,
            LintelTop = opening.LintelTop, LintelBottom = opening.LintelBottom, Style = opening.Style.Clone(), Width = opening.Width,
        };

        internal static void SetType(DoorType type, XrefDoorEdit edit)
        {
            type.Code = edit.Code ?? type.Code;
            type.DoorTypeId = edit.DoorTypeId ?? type.DoorTypeId;
            type.Symbol = edit.Symbol ?? type.Symbol;
            type.Height = edit.Height ?? type.Height;
            type.SillHeight = edit.Sill ?? type.SillHeight;
            type.Style = edit.Style?.Clone() ?? type.Style;
            type.Width = edit.Width ?? type.Width;
        }

        /// <summary>Trường phải đổi theo <paramref name="patch"/>; null = không có gì đổi.</summary>
        internal static XrefDoorEdit? Values(WallOpening opening, DoorType? type, PartnerOpeningPatch patch, List<DoorType> types, ProjectSettings? settings)
        {
            var values = new XrefDoorEdit();
            if (patch.Kind != null)
            {
                string kind = patch.Kind == PartnerOpeningType.Skip ? XrefDoorKind.Hole : patch.Kind == PartnerOpeningType.Window ? XrefDoorKind.Window : XrefDoorKind.Door;
                if (kind != KindOf(opening))
                {
                    values.Symbol = XrefDoors.SymbolFor(kind, opening.Style.Sample(DoorViewKind.Plan));
                    values.DoorTypeId = DoorTypeRules.CategoryFor(settings, values.Symbol);
                    if (type != null && !type.Code.StartsWith(XrefDoorKind.Prefix(kind), StringComparison.OrdinalIgnoreCase))
                    {
                        values.Code = XrefDoors.NextCode(types, kind); // cửa đi → cửa sổ: D… → S…
                    }
                }
            }

            // Đổi tên mã (bấm mã trên đầu mini panel, 09/12): Đồng bộ = mã của kiểu (mọi cửa cùng kiểu), Riêng = chỉ cửa này. Mã trùng kiểu khác: lệnh chặn trước (CodeTaken).
            if (patch.CleanCode is string code && code != (type?.Code ?? opening.Name) && !(opening.TypeId.Length > 0 && CodeTaken(types, opening, code)))
            {
                values.Code = code;
            }

            if (patch.Width is double w && w >= PartnerOpeningEdits.MinWidth && Math.Abs(w - opening.Width) > 1e-6)
            {
                values.Width = w;
            }

            if (patch.Height is double h && h > 0 && Math.Abs(h - opening.Height) > 1e-6)
            {
                values.Height = h;
            }

            if (patch.Sill is double s && s >= 0 && Math.Abs(s - opening.SillHeight) > 1e-6)
            {
                values.Sill = s;
            }

            if (patch.LintelTop is bool top && top != LintelRules.HasTop(opening))
            {
                values.LintelTop = top;
            }

            if (patch.LintelBottom is bool bottom && bottom != LintelRules.HasBottom(opening, LintelRules.IsWindowLike(opening)))
            {
                values.LintelBottom = bottom;
            }

            if (patch.Sample != null)
            {
                patch.Sample.ForWidth = values.Width ?? type?.Width ?? opening.Width; // cửa cùng cỡ kiểu → block gốc <Mã>_CUA_<mã>_<mặt> (như ô mẫu của cửa tool vẽ)
                patch.Sample.ForHeight = values.Height ?? type?.Height ?? opening.Height;
            }

            if (PartnerOpeningEdits.ChangeStyle(opening.Style, patch, out OpeningStyle style))
            {
                values.Style = style;
            }

            return values.HasValues ? values : null;
        }
    }
}
