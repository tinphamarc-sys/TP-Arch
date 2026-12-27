using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;

namespace TPArch.Core.Walls
{
    /// <summary>Tên thuộc tính (ATTDEF, ẩn) trên block cửa — đối tác sửa trong Properties / EATTEDIT (ADR-0011, I3).</summary>
    public static class OpeningAttributeTags
    {
        public const string TypeCode = "MA_KIEU";
        public const string Width = "RONG";
        public const string Height = "CAO";
        public const string Sill = "CAO_DO";

        public static readonly IReadOnlyList<(string Tag, string Prompt)> All = new[]
        {
            (TypeCode, "Mã kiểu cửa"),
            (Width, "Rộng (mm)"),
            (Height, "Cao (mm)"),
            (Sill, "Cao độ đáy cửa (mm)"),
        };
    }

    /// <summary>
    /// Dữ liệu trên block cửa (envelope <see cref="OpeningRefStorage.DataType"/>): cửa thuộc tường nào (mã + handle block tường), lỗ mở nào.
    /// Handle tường giúp phân biệt bản COPY của tường (cùng mã, khác handle) — vẽ lại tường chỉ xóa block cửa của chính nó.
    /// </summary>
    [DataContract]
    public sealed class OpeningRef
    {
        [DataMember(Name = "wallId", Order = 1)]
        public string WallId { get; set; } = string.Empty;

        [DataMember(Name = "wallHandle", Order = 2)]
        public long WallHandle { get; set; }

        [DataMember(Name = "openingId", Order = 3)]
        public string OpeningId { get; set; } = string.Empty;
    }

    public static class OpeningRefStorage
    {
        public const string DataType = "tpa.opening";

        public static readonly EnvelopeSerializer<OpeningRef> Serializer = new EnvelopeSerializer<OpeningRef>(DataType, 1);

        public static bool IsOpeningRef(DataEnvelope? envelope) =>
            envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    /// <summary>Hình ký hiệu một cửa trong toạ độ CỤC BỘ của block cửa: gốc = điểm neo, trục X = hướng tường tại cửa.</summary>
    public sealed class OpeningLocalSymbol
    {
        public List<Segment2> Lines { get; } = new List<Segment2>();

        public List<ArcData> Arcs { get; } = new List<ArcData>();

        /// <summary>Chỉ số nét ĐỨT trong <see cref="Lines"/> / <see cref="Arcs"/> (nét khuất của mẫu — cung mở cửa nét đứt như bảng thống kê cửa, 10/12).</summary>
        public HashSet<int> HiddenLines { get; } = new HashSet<int>();

        public HashSet<int> HiddenArcs { get; } = new HashSet<int>();

        /// <summary>Tỷ lệ kiểu nét của nét đứt (<see cref="DoorSamples.SwingLinetypeScale"/> theo tỷ lệ bản vẽ) — vào tên block khi có nét đứt.</summary>
        public double DashScale { get; set; }

        /// <summary>Block model thư viện (nếu có), đã quy về toạ độ cục bộ.</summary>
        public BlockPlacement? Block { get; set; }

        /// <summary>Khung mẫu mặt bằng (<see cref="OpeningSymbol.PlanFrame"/>) trong toạ độ cục bộ của block — ghi vào định nghĩa block để đọc ngược sửa BEDIT (14/12).</summary>
        public DoorPlanFrame? PlanFrame { get; set; }

        /// <summary><see cref="OpeningSymbol.PlanShift"/>.</summary>
        public double PlanShift { get; set; }
    }

    /// <summary>
    /// Cửa / cửa sổ là block reference RIÊNG đặt ngoài Model (ADR-0011, spec interop I3): điểm neo, hình cục bộ, tên block, thuộc tính. Thuần —
    /// test <c>OpeningObjectsTests</c>. Dữ liệu cửa vẫn nằm trong <see cref="Wall.Openings"/> (nguồn chuẩn); block cửa chỉ là hình + thuộc tính.
    /// </summary>
    public static class OpeningObjects
    {
        /// <summary>Tiền tố tên block cửa do tool tạo.</summary>
        public const string BlockPrefix = "TPA_CUA_";

        /// <summary>Điểm neo (giữa bề dày tường, tại tâm cửa) + góc hướng tường; null nếu cửa nằm ngoài đường vẽ.</summary>
        public static (Vector2 Point, double Angle)? Anchor(Wall wall, WallOpening opening)
        {
            if (wall is null || opening is null)
            {
                return null;
            }

            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            if (path.Count < 2)
            {
                return null;
            }

            var frame = new WallPathFrame(path, wall.Closed);
            if (!frame.Locate(opening.Station, out int segment, out double t))
            {
                return null;
            }

            return (frame.PointAt(segment, t, wall.CenterOffset), frame.Direction(segment).Angle);
        }

        /// <summary>Đưa hình ký hiệu (toạ độ thật) về toạ độ cục bộ của neo <paramref name="anchor"/>.</summary>
        public static OpeningLocalSymbol ToLocal(OpeningSymbol symbol, Vector2 anchor, double angle)
        {
            if (symbol is null)
            {
                throw new ArgumentNullException(nameof(symbol));
            }

            var local = new OpeningLocalSymbol();
            Vector2 L(Vector2 p) => Rotate(p - anchor, -angle);
            foreach (Segment2 line in symbol.Lines)
            {
                local.Lines.Add(new Segment2(L(line.Start), L(line.End)));
            }

            foreach (ArcData arc in symbol.Arcs)
            {
                local.Arcs.Add(new ArcData(L(arc.Center), arc.Radius, arc.StartAngle - angle, arc.EndAngle - angle));
            }

            local.HiddenLines.UnionWith(symbol.HiddenLines);
            local.HiddenArcs.UnionWith(symbol.HiddenArcs);

            if (symbol.Block != null)
            {
                BlockPlacement b = symbol.Block;
                local.Block = new BlockPlacement(b.Name, L(b.Origin), b.Rotation - angle, b.Scale, b.Mirror);
            }

            if (symbol.PlanFrame is DoorPlanFrame f)
            {
                local.PlanFrame = new DoorPlanFrame(L(f.Origin), Rotate(f.X, -angle), Rotate(f.Y, -angle), f.Width, f.Thickness);
                local.PlanShift = symbol.PlanShift;
            }

            return local;
        }

        /// <summary>
        /// Tên block cửa: <see cref="BlockPrefix"/> + mã kiểu (chữ / số) + "_" + 8 hex băm từ hình cục bộ (làm tròn 0,1 mm). Cùng hình → cùng block.
        /// </summary>
        public static string BlockName(string? typeCode, OpeningLocalSymbol symbol)
        {
            if (symbol is null)
            {
                throw new ArgumentNullException(nameof(symbol));
            }

            var key = new StringBuilder();
            void Num(double v) => key.Append(Math.Round(v, 1).ToString("0.#", CultureInfo.InvariantCulture)).Append(';');
            foreach (Segment2 line in symbol.Lines)
            {
                Num(line.Start.X);
                Num(line.Start.Y);
                Num(line.End.X);
                Num(line.End.Y);
            }

            key.Append('|');
            foreach (ArcData arc in symbol.Arcs)
            {
                Num(arc.Center.X);
                Num(arc.Center.Y);
                Num(arc.Radius);
                Num(Math.Round(arc.StartAngle, 4) * 1000);
                Num(Math.Round(arc.EndAngle, 4) * 1000);
            }

            if (symbol.HiddenLines.Count > 0 || symbol.HiddenArcs.Count > 0)
            {
                // Nét đứt (cung mở cửa nét đứt — 10/12): cùng hình mà nét liền / đứt khác → block khác.
                key.Append("|h");
                foreach (int i in symbol.HiddenLines.OrderBy(i => i))
                {
                    key.Append('l').Append(i.ToString(CultureInfo.InvariantCulture));
                }

                foreach (int i in symbol.HiddenArcs.OrderBy(i => i))
                {
                    key.Append('a').Append(i.ToString(CultureInfo.InvariantCulture));
                }

                key.Append(';');
                Num(symbol.DashScale);
            }

            if (symbol.Block != null)
            {
                key.Append('|').Append(symbol.Block.Name).Append(';');
                Num(symbol.Block.Origin.X);
                Num(symbol.Block.Origin.Y);
                Num(Math.Round(symbol.Block.Rotation, 4) * 1000);
                Num(symbol.Block.Scale * 1000);
                key.Append(symbol.Block.Mirror ? 'm' : 'n');
            }

            uint hash = 2166136261; // FNV-1a 32 bit
            foreach (char c in key.ToString())
            {
                hash ^= c;
                hash *= 16777619;
            }

            string code = new string((typeCode ?? string.Empty).ToUpperInvariant().Where(c => (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9')).ToArray());
            return BlockPrefix + (code.Length > 0 ? code : "CUA") + "_" + hash.ToString("X8", CultureInfo.InvariantCulture);
        }

        /// <summary>Giá trị các thuộc tính ẩn của block cửa (theo thứ tự <see cref="OpeningAttributeTags.All"/>).</summary>
        public static Dictionary<string, string> AttributeValues(WallOpening opening, string? typeCode)
        {
            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [OpeningAttributeTags.TypeCode] = typeCode ?? string.Empty,
                [OpeningAttributeTags.Width] = Number(opening.Width),
                [OpeningAttributeTags.Height] = Number(opening.Height),
                [OpeningAttributeTags.Sill] = Number(opening.SillHeight),
            };
        }

        /// <summary>Mã BIM của block cửa = mã lỗ mở (ổn định qua các lần vẽ lại).</summary>
        public static string BimId(WallOpening opening) => opening?.Id ?? string.Empty;

        public static Vector2 Rotate(Vector2 v, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            return new Vector2((v.X * c) - (v.Y * s), (v.X * s) + (v.Y * c));
        }

        private static string Number(double value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    /// <summary>Kết quả đồng bộ một cửa từ thay đổi trên block cửa.</summary>
    public sealed class OpeningSyncResult
    {
        public bool Changed { get; set; }

        /// <summary>Lỗi → KHÔNG đổi gì (người gọi giữ dữ liệu cũ, vẽ lại cửa về chỗ cũ).</summary>
        public List<string> Errors { get; } = new List<string>();

        /// <summary>Trường bỏ qua / lưu ý (vẫn áp phần còn lại).</summary>
        public List<string> Notes { get; } = new List<string>();

        public bool Ok => Errors.Count == 0;

        /// <summary>Người dùng dời cửa ra HẲN ngoài bề dày tường (10/12): dữ liệu tường không đổi; người gọi gỡ cửa khỏi tường, để cửa tự do đúng chỗ đó.</summary>
        public bool Detached { get; set; }

        /// <summary>
        /// Không áp được: thông số cửa như người dùng vừa đổi (rộng sau SCALE, kiểu, cao…), bản lề / phía mở như cửa gốc — chỗ đặt nằm ở chính block
        /// (<see cref="StandingDoors.Loosen"/>). Áp được → null.
        /// </summary>
        public WallOpening? Wanted { get; set; }
    }

    /// <summary>
    /// Áp thay đổi trên block cửa (dời, xoay / lật, sửa thuộc tính MA_KIEU / RONG / CAO / CAO_DO) vào dữ liệu cửa trong tường — dùng chung cho
    /// đồng bộ trong phiên (người dùng sửa cửa bằng lệnh AutoCAD) và bộ áp file đối tác (ADR-0011, I3). Kiểm tra hết trước khi đổi: có lỗi
    /// thì không đổi gì. Thuần — test <c>OpeningObjectsTests</c>.
    /// </summary>
    public static class OpeningSync
    {
        /// <summary>Lệch góc (radian) coi như đúng 0° / 180°.</summary>
        public const double AngleTolerance = 0.01;

        /// <param name="fields">Các trường đổi (vân tay cũ → hiện trạng, <see cref="ChangeScanner.Diff"/>).</param>
        /// <param name="after">Hiện trạng block cửa (vị trí, góc, tỷ lệ).</param>
        /// <param name="before">Vân tay lúc tool vẽ (góc / tỷ lệ gốc).</param>
        /// <param name="drawn">Tường lúc tool vẽ cửa, khi chính tường cũng vừa bị sửa (<paramref name="wall"/> đã theo hình mới); null = tường không đổi.</param>
        public static OpeningSyncResult Apply(Wall wall, WallOpening opening, IReadOnlyList<FieldChange> fields, BimFingerprint before,
            BimFingerprint after, IReadOnlyList<DoorType> types, Wall? drawn = null)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (opening is null)
            {
                throw new ArgumentNullException(nameof(opening));
            }

            var result = new OpeningSyncResult();
            List<FieldChange> list = (fields ?? Array.Empty<FieldChange>()).ToList();
            if (list.Count == 0)
            {
                return result;
            }

            // Cửa là block động (I8a): tư thế reference + tham số động + thuộc tính ánh xạ → tư thế điểm neo + MA_KIEU / RONG / CAO như block thường.
            double? swingAngle = null;
            WallOpening then = drawn?.Openings.FirstOrDefault(o => o.Id == opening.Id) ?? opening;
            (Vector2 Point, double Angle)? anchor = opening.Style.IsDynamic ? OpeningObjects.Anchor(drawn ?? wall, then) : null;
            if (anchor.HasValue)
            {
                DynamicDoorChanges converted = DynamicDoors.ToAnchorChanges(
                    opening.Style.Dynamic, list, before, after, anchor.Value.Point, anchor.Value.Angle);
                list = converted.Fields;
                before = converted.Before;
                after = converted.After;
                swingAngle = converted.SwingAngle;
                result.Notes.AddRange(converted.Notes);
            }

            WallOpening work = opening.Clone();
            work.Id = opening.Id;
            List<Vector2> path = Polyline2.RemoveDuplicates(wall.Points, wall.Closed);
            var frame = new WallPathFrame(path, wall.Closed);

            // 1. Kiểu (MA_KIEU) trước, rồi số đối tác gõ (RONG / CAO / CAO_DO) đè lên.
            FieldChange? code = Find(list, OpeningAttributeTags.TypeCode);
            if (code != null)
            {
                DoorType? type = (types ?? Array.Empty<DoorType>())
                    .FirstOrDefault(t => string.Equals(t.Code?.Trim(), code.After.Trim(), StringComparison.OrdinalIgnoreCase));
                if (type is null)
                {
                    result.Errors.Add($"Không có kiểu cửa \"{code.After}\" trong bản vẽ — tạo kiểu đó (bảng Kiểu cửa) rồi áp lại.");
                }
                else
                {
                    DoorTypeRules.ApplyTo(type, work, ResizedCenter(wall, work, type.Width));
                }
            }

            if (Find(list, OpeningAttributeTags.Width) is FieldChange width)
            {
                if (!AttributeValues.TryParseNumber(width.After, out double w) || w <= 0)
                {
                    result.Errors.Add($"Rộng \"{width.After}\" không phải số dương.");
                }
                else
                {
                    work.Station = ResizedCenter(wall, work, w);
                    work.Width = w;
                }
            }

            if (Find(list, OpeningAttributeTags.Height) is FieldChange height)
            {
                if (!AttributeValues.TryParseNumber(height.After, out double h) || h <= 0)
                {
                    result.Errors.Add($"Cao \"{height.After}\" không phải số dương.");
                }
                else
                {
                    work.Height = h;
                }
            }

            if (Find(list, OpeningAttributeTags.Sill) is FieldChange sill)
            {
                if (!AttributeValues.TryParseNumber(sill.After, out double s) || s < 0)
                {
                    result.Errors.Add($"Cao độ đáy cửa \"{sill.After}\" không phải số ≥ 0.");
                }
                else
                {
                    work.SillHeight = s;
                }
            }

            // 2. Xoay / lật: so ma trận hướng mới với lúc vẽ (trước phần dời: dời ngang đo theo phía mở MỚI — cửa soi gương / quay nửa vòng thì thân cửa quay theo).
            if (list.Any(f => f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror))
            {
                double turned = drawn != null && OpeningObjects.Anchor(drawn, then) is (Vector2 _, double was) && OpeningObjects.Anchor(wall, opening) is (Vector2 _, double now) ? now - was : 0;
                double theta = after.Rotation - before.Rotation - turned; // so với hướng tường bây giờ
                double sx = Math.Sign(after.ScaleX) * Math.Sign(before.ScaleX == 0 ? 1 : before.ScaleX);
                double sy = Math.Sign(after.ScaleY) * Math.Sign(before.ScaleY == 0 ? 1 : before.ScaleY);
                double a = Math.Cos(theta) * sx;
                double d = Math.Cos(theta) * sy;
                double off = Math.Abs(Math.Sin(theta));
                if (off > AngleTolerance)
                {
                    result.Errors.Add("Cửa phải song song tường (chỉ xoay 180° hoặc lật) — xoay lại cho thẳng tường.");
                }
                else
                {
                    if (a < 0)
                    {
                        work.Hinge = work.Hinge == OpeningHinge.End ? OpeningHinge.Start : OpeningHinge.End;
                    }

                    if (d < 0)
                    {
                        work.Swing = work.Swing == OpeningSwing.Left ? OpeningSwing.Right : OpeningSwing.Left;
                    }
                }
            }

            double ratio = list.Any(f => f.Field == ChangeFields.Scale) && Math.Abs(before.ScaleX) > 1e-9 ? Math.Abs(after.ScaleX / before.ScaleX) : 1;

            // 3. Dời: chiếu điểm neo mới lên đường vẽ → station; phần dời NGANG giữ đúng chỗ người dùng đặt (10/12 — "tôi cấm tool ngăn cản thao tác tự do", AGENTS mục 29):
            //    thân cửa còn chạm bề dày tường → chỗ trong tường (WallOpening.Depth); ra hẳn ngoài tường → rời tường (người gọi đổi thành cửa tự do ở đúng chỗ đó).
            //    Neo tool vẽ luôn nằm trên tim tường → lệch bao nhiêu so với tim là dời ngang bấy nhiêu; đo với tường BÂY GIỜ vì tường có thể vừa được dời cùng cửa.
            if (list.Any(f => f.Field == ChangeFields.Position))
            {
                double station = frame.Project(new Vector2(after.X, after.Y), out double side);
                double into = (work.Swing == OpeningSwing.Right ? 1 : -1) * (side - wall.CenterOffset); // phía mở = mặt trái (pháp tuyến +) khi mở sang trái
                double drift = Math.Abs(ratio - 1) * Math.Max(0, wall.Thickness) / 2; // SCALE quanh một điểm trên mặt tường: tim cửa trôi theo, người dùng không dời ngang
                if (Math.Abs(into) < OpeningDepth.MinMove + drift)
                {
                    work.Station = station;
                }
                else if (OpeningDepth.TryMove(opening, wall.Thickness, into, out double depth))
                {
                    work.Station = station;
                    work.Depth = depth;
                }
                else
                {
                    result.Detached = true;
                    result.Errors.Add("Cửa được dời ra khỏi tường.");
                }
            }

            // SCALE block cửa (02/12 — sửa tự do): bề rộng theo tỷ lệ trục X của cửa; cao giữ nguyên.
            if (Math.Abs(ratio - 1) > 1e-6)
            {
                work.Width = Math.Round(work.Width * ratio, 1);
                result.Notes.Add($"rộng cửa → {work.Width.ToString("0.#", CultureInfo.InvariantCulture)}");
            }

            foreach (FieldChange f in list.Where(f => f.Field == ChangeFields.Layer || f.Field == ChangeFields.Block))
            {
                result.Notes.Add($"Bỏ qua {f.Label} (cửa luôn theo tỷ lệ / layer / block chuẩn của tool).");
            }

            if (swingAngle.HasValue && Math.Abs(swingAngle.Value - work.Style.SwingAngle) > 1e-6)
            {
                work.Style.SwingAngle = swingAngle.Value;
                result.Changed = true;
            }

            // 4. Vừa chỗ: trong tường, không chồng cửa khác.
            if (result.Ok && !Fits(wall, work, frame))
            {
                result.Errors.Add("Không đủ chỗ ở vị trí / kích thước mới (chạm cửa khác hoặc đầu tường).");
            }

            if (!result.Ok)
            {
                work.Station = opening.Station;
                work.Hinge = then.Hinge; // như block đang vẽ
                work.Swing = then.Swing;
                work.Depth = then.Depth;
                result.Wanted = work;
                result.Changed = false;
                return result;
            }

            result.Changed = Copy(work, opening) || result.Changed;
            return result;
        }

        /// <summary>
        /// Cửa được dời / xoay / lật / phóng CÙNG tường trong một lệnh (chọn cả phòng rồi MOVE…): tường mới <paramref name="now"/> tự vẽ cửa ra đúng chỗ block đang đứng → không áp thêm phần
        /// chỗ đặt nữa (áp nữa là dời / lật hai lần). So bằng hình: neo, phía bản lề, phía mở, bề rộng của cửa trên <paramref name="drawn"/> đi theo phép dời của block có trùng cửa trên
        /// <paramref name="now"/> không.
        /// </summary>
        public static bool WentAlong(Wall drawn, Wall now, string openingId, BimFingerprint before, BimFingerprint after)
        {
            if (before is null || after is null || Math.Abs(before.ScaleX) < 1e-9
                || !(drawn?.Openings.FirstOrDefault(o => o.Id == openingId) is WallOpening old) || !(now?.Openings.FirstOrDefault(o => o.Id == openingId) is WallOpening moved)
                || !(OpeningObjects.Anchor(drawn, old) is (Vector2 from, double fromAngle)) || !(OpeningObjects.Anchor(now, moved) is (Vector2 to, double toAngle)))
            {
                return false;
            }

            double scale = Math.Abs(after.ScaleX / before.ScaleX);
            Vector2 Map(Vector2 p)
            {
                Vector2 rigid = BimPose.Map(before, after)(p);
                var origin = new Vector2(after.X, after.Y);
                return origin + ((rigid - origin) * scale);
            }

            Vector2 Hinge(WallOpening o, double angle) => OpeningObjects.Rotate(new Vector2(o.Hinge == OpeningHinge.End ? -1 : 1, 0), angle);
            Vector2 Swing(WallOpening o, double angle) => OpeningObjects.Rotate(new Vector2(0, o.Swing == OpeningSwing.Right ? -1 : 1), angle);
            bool Same(Vector2 was, Vector2 want) => ((Map(from + (was * 1000)) - Map(from)) / Math.Max(1000 * scale, 1e-9)).DistanceTo(want) <= AngleTolerance;
            return Math.Abs((old.Width * scale) - moved.Width) <= 1 && Map(from).DistanceTo(to) <= 1
                && Same(Hinge(old, fromAngle), Hinge(moved, toAngle)) && Same(Swing(old, fromAngle), Swing(moved, toAngle));
        }

        /// <summary>
        /// Người dùng COPY cửa <paramref name="source"/> (kể cả ROTATE / SCALE / MIRROR giữ bản gốc): bản chép là cửa mới, đặt đúng như MỘT lần dời cửa gốc tới đó (<see cref="Apply"/>)
        /// — còn chạm tường thì vào tường, ra ngoài / lệch hướng / không đủ chỗ → không thêm gì, người gọi để nó đứng riêng ngay chỗ người dùng đặt (AGENTS mục 29).
        /// </summary>
        public static OpeningSyncResult Duplicate(Wall wall, WallOpening source, IReadOnlyList<FieldChange> fields, BimFingerprint before, BimFingerprint after, IReadOnlyList<DoorType> types)
        {
            if (wall is null)
            {
                throw new ArgumentNullException(nameof(wall));
            }

            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            WallOpening copy = source.Clone();
            copy.Id = Guid.NewGuid().ToString("D");
            wall.Openings.Add(copy);
            OpeningSyncResult result = Apply(wall, copy, fields, before, after, types);
            if (result.Ok && !Fits(wall, copy, new WallPathFrame(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed)))
            {
                result.Errors.Add("Bản chép nằm đè lên cửa gốc."); // chép tại chỗ
            }

            if (!result.Ok)
            {
                wall.Openings.Remove(copy);
                return result;
            }

            result.Changed = true;
            return result;
        }

        /// <summary>
        /// Thêm cửa như <paramref name="source"/> vào <paramref name="wall"/> tại điểm <paramref name="at"/> — cửa nhận nuôi, cửa đối tác chép: điểm chỉ cần gần tường. Người dùng COPY
        /// trong phiên → <see cref="Duplicate"/>.
        /// </summary>
        public static OpeningSyncResult AddCopy(Wall wall, WallOpening source, Vector2 at)
        {
            var result = new OpeningSyncResult();
            WallOpening copy = source.Clone();
            copy.Id = Guid.NewGuid().ToString("D");
            var frame = new WallPathFrame(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed);
            double station = frame.Project(at, out double side);
            if (Math.Abs(side - wall.CenterOffset) > (wall.Thickness / 2) + Math.Max(copy.Width, 300))
            {
                result.Errors.Add("Bản sao cửa không nằm trên tường nào — xóa bản sao hoặc đặt cửa bằng tool.");
                return result;
            }

            copy.Station = station;
            if (!Fits(wall, copy, frame))
            {
                result.Errors.Add("Bản sao cửa không đủ chỗ (chạm cửa khác hoặc đầu tường).");
                return result;
            }

            wall.Openings.Add(copy);
            result.Changed = true;
            return result;
        }

        /// <summary>Tâm mới khi đổi bề rộng: giữ khoảng cách tới nách gần (quy tắc ResizeCenter của module Tường).</summary>
        public static double ResizedCenter(Wall wall, WallOpening opening, double newWidth)
        {
            if (Math.Abs(newWidth - opening.Width) <= 1e-6)
            {
                return opening.Station;
            }

            var frame = new WallPathFrame(Polyline2.RemoveDuplicates(wall.Points, wall.Closed), wall.Closed);
            return OpeningPlacementSolver.TryGap(
                    frame, WallGeometry.SegmentLimits(wall), wall.Openings.Where(o => o.Id != opening.Id), Array.Empty<double>(),
                    opening.Station, out _, out double lower, out double upper, out _)
                ? OpeningPlacementSolver.ResizeCenter(opening.Start, opening.End, lower, upper, newWidth)
                : opening.Station;
        }

        internal static bool Fits(Wall wall, WallOpening opening, WallPathFrame frame)
        {
            if (!OpeningPlacementSolver.TryGap(frame, WallGeometry.SegmentLimits(wall), wall.Openings.Where(o => o.Id != opening.Id),
                    Array.Empty<double>(), opening.Station, out _, out double lower, out double upper, out WallOpening? blocking)
                || blocking != null)
            {
                return false; // ngoài đường vẽ, hoặc tâm nằm trong cửa khác
            }

            return opening.Start >= lower - Tolerance.Length && opening.End <= upper + Tolerance.Length;
        }

        private static FieldChange? Find(List<FieldChange> fields, string tag) =>
            fields.FirstOrDefault(f => string.Equals(f.Field, ChangeFields.AttributePrefix + tag, StringComparison.OrdinalIgnoreCase));

        private static bool Copy(WallOpening from, WallOpening to)
        {
            bool changed = from.TypeId != to.TypeId || from.DoorTypeId != to.DoorTypeId || from.Symbol != to.Symbol
                || Math.Abs(from.Width - to.Width) > 1e-6 || Math.Abs(from.Height - to.Height) > 1e-6
                || Math.Abs(from.SillHeight - to.SillHeight) > 1e-6 || Math.Abs(from.Station - to.Station) > 1e-6
                || from.Hinge != to.Hinge || from.Swing != to.Swing || from.Depth != to.Depth;
            to.Depth = from.Depth;
            to.TypeId = from.TypeId;
            to.DoorTypeId = from.DoorTypeId;
            to.Name = from.Name;
            to.Symbol = from.Symbol;
            to.Width = from.Width;
            to.Height = from.Height;
            to.SillHeight = from.SillHeight;
            to.Station = from.Station;
            to.Hinge = from.Hinge;
            to.Swing = from.Swing;
            to.Style = from.Style.Clone();
            return changed;
        }
    }
}
