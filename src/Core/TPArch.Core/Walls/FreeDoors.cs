using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;

namespace TPArch.Core.Walls
{
    /// <summary>
    /// Cửa tự do (người dùng chốt 10/12 — spec <c>docs/specs/project/normalize.md</c> "Cửa tự do"): cửa KHÔNG nằm trong tường (khe giữa hai đoạn tường, đứng riêng) sau chuẩn hóa =
    /// MỘT block cửa tool đứng riêng, mang dữ liệu này; tường xung quanh giữ nguyên. Chỗ đặt = chính bản chèn block (dời / xoay tự do — AGENTS mục 29); dữ liệu chỉ giữ thông số cửa.
    /// </summary>
    [DataContract]
    public sealed class FreeDoor
    {
        public FreeDoor()
        {
            SetDefaults();
        }

        [DataMember(Name = "id", Order = 1)]
        public string Id { get; set; } = null!;

        /// <summary>Thông số cửa (kiểu, mã, rộng, cao, bậu, bản lề, phía mở, mẫu 3 mặt) — như cửa trên tường; <see cref="WallOpening.Station"/> không dùng.</summary>
        [DataMember(Name = "opening", Order = 2)]
        public WallOpening Opening { get; set; } = null!;

        /// <summary>Bề dày khung đặt (mm) — "tường ảo" để dựng ký hiệu / mẫu mặt bằng như cửa trên tường.</summary>
        [DataMember(Name = "thickness", Order = 3)]
        public double Thickness { get; set; }

        /// <summary>
        /// Mặt của cửa kéo ra từ ô mẫu trên mini panel (14/12 — spec walls/door-views.md "Kéo cửa từ ô mẫu"): rỗng = cửa MẶT BẰNG (block ký hiệu như cửa trên tường — đếm vào Tag /
        /// bảng cửa); <see cref="DoorViewKind.Elevation"/> / <see cref="DoorViewKind.Section"/> = bản chèn block mẫu mặt đứng / mặt cắt của mã (chỉ là hình — không đếm là một cửa).
        /// Dữ liệu cũ không có trường này = mặt bằng.
        /// </summary>
        [DataMember(Name = "view", Order = 4, EmitDefaultValue = false)]
        public string View { get; set; } = string.Empty;

        public static FreeDoor CreateNew(WallOpening opening, double thickness) => new FreeDoor
        {
            Id = Guid.NewGuid().ToString("D"),
            Opening = opening ?? throw new ArgumentNullException(nameof(opening)),
            Thickness = thickness,
        };

        [OnDeserializing]
        private void OnDeserializing(StreamingContext context) => SetDefaults();

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context)
        {
            Id ??= string.Empty;
            Opening ??= new WallOpening();
            View ??= string.Empty;
        }

        private void SetDefaults()
        {
            Id = string.Empty;
            Opening = new WallOpening();
            Thickness = FreeDoors.DefaultThickness;
            View = string.Empty;
        }
    }

    public static class FreeDoorStorage
    {
        public const string DataType = "tpa.freedoor";

        public static readonly EnvelopeSerializer<FreeDoor> Serializer = new EnvelopeSerializer<FreeDoor>(DataType, 1);

        public static bool IsFreeDoor(DataEnvelope? envelope) => envelope != null && string.Equals(envelope.Type, DataType, StringComparison.Ordinal);
    }

    /// <summary>Luật cửa tự do — thuần, test <c>FreeDoorsTests</c>.</summary>
    public static class FreeDoors
    {
        /// <summary>Bề dày khung đặt khi hình cửa không cho biết (mm).</summary>
        public const double DefaultThickness = 100;

        /// <summary>Đoạn "tường ảo" thừa hai đầu ô cửa (mm) — ký hiệu không chạm đầu tường.</summary>
        private const double Margin = 50;

        /// <summary>Mặt của cửa tự do (<see cref="FreeDoor.View"/>): rỗng / lạ → mặt bằng.</summary>
        public static string ViewOf(FreeDoor? door) =>
            door != null && (door.View == DoorViewKind.Elevation || door.View == DoorViewKind.Section) ? door.View : DoorViewKind.Plan;

        /// <summary>Cửa tự do MẶT BẰNG — đếm là một cửa (Tag cửa, bảng thống kê, xref ở file tổng); mặt đứng / mặt cắt kéo ra chỉ là hình.</summary>
        public static bool IsPlan(FreeDoor? door) => door != null && ViewOf(door) == DoorViewKind.Plan;

        /// <summary>
        /// Cửa kéo ra từ ô mẫu <paramref name="view"/> của cửa <paramref name="source"/> (14/12): CÙNG thông số (kiểu / mã, rộng, cao, bậu, bản lề, phía mở, mẫu 3 mặt) — vẫn là cửa của
        /// mã đó, Đồng bộ theo kiểu như cửa gốc; mã ô cửa MỚI (không trùng cửa gốc); bề dày khung = bề dày tường của cửa gốc. Chỗ / góc do người đặt chọn.
        /// </summary>
        public static FreeDoor DragCopy(WallOpening source, double thickness, string? view)
        {
            if (source is null)
            {
                throw new ArgumentNullException(nameof(source));
            }

            WallOpening opening = source.Clone();
            opening.Id = Guid.NewGuid().ToString("D");
            opening.Station = 0;
            FreeDoor door = FreeDoor.CreateNew(opening, thickness > 1 ? thickness : DefaultThickness);
            door.View = view == DoorViewKind.Elevation || view == DoorViewKind.Section ? view! : string.Empty;
            return door;
        }

        /// <summary>
        /// Tường mang ảo (chỉ trong bộ nhớ, KHÔNG vẽ, không lưu): trục dọc ô cửa qua gốc (0, 0), hướng X, tim = giữa bề dày, cửa ở giữa → ký hiệu / mẫu dựng bằng ĐÚNG bộ dựng hình
        /// cửa trên tường (<see cref="WallGeometry"/>, <see cref="OpeningSymbolGeometry"/>), toạ độ cục bộ của block cửa tự do.
        /// </summary>
        public static Wall Carrier(FreeDoor door)
        {
            if (door is null)
            {
                throw new ArgumentNullException(nameof(door));
            }

            WallOpening opening = JsonCodec.Deserialize<WallOpening>(JsonCodec.Serialize(door.Opening));
            double half = (Math.Max(opening.Width, 1) / 2) + Margin;
            opening.Station = half;
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(-half, 0), new WallVertex(half, 0) };
            wall.Thickness = door.Thickness > 1 ? door.Thickness : DefaultThickness;
            wall.Justification = WallJustification.Center;
            wall.Height = Math.Max(3000, opening.SillHeight + opening.Height + 500);
            wall.Openings.Add(opening);
            return wall;
        }

        /// <summary>
        /// Tường mang ảo đặt theo bản chèn block cửa tự do (điểm chèn, góc xoay, DẤU tỷ lệ X / Y = lật) — toạ độ bản vẽ: Tag cửa / Bảng thống kê cửa dùng như cửa trên tường (vị trí,
        /// trong / ngoài nhà, dày khung). Độ lớn tỷ lệ bỏ qua: số đo là của dữ liệu cửa. Mã ô cửa = <see cref="InstanceId"/> (bản chép COPY mang cùng dữ liệu vẫn là cửa riêng).
        /// Chỉ trong bộ nhớ.
        /// </summary>
        public static Wall Placed(FreeDoor door, Vector2 at, double angle, double scaleX, double scaleY, long handle)
        {
            Wall wall = Carrier(door);
            double c = Math.Cos(angle), s = Math.Sin(angle);
            wall.Path = wall.Path.Select(v => new WallVertex(at.X + (v.X * c) - (v.Y * s), at.Y + (v.X * s) + (v.Y * c))).ToList(); // trục đối xứng qua tâm: lật không đổi trục
            WallOpening opening = wall.Openings[0];
            opening.Id = InstanceId(door.Opening.Id, handle);
            if (scaleX < 0)
            {
                opening.Hinge = opening.Hinge == OpeningHinge.End ? OpeningHinge.Start : OpeningHinge.End; // lật X: bản lề sang đầu kia
            }

            if (scaleY < 0)
            {
                opening.Swing = opening.Swing == OpeningSwing.Right ? OpeningSwing.Left : OpeningSwing.Right; // lật Y: mở sang phía kia
            }

            return wall;
        }

        /// <summary>
        /// Tường mang ảo (của <see cref="Placed"/>, đã đặt) dựng lại theo thông số ô cửa HIỆN TẠI — sau khi sửa rộng / cao (sửa cửa xref chờ ghi, 10/12): giữ tâm + hướng, dài =
        /// rộng + thừa hai đầu, cao đủ chứa cửa. Không dựng lại thì cửa rộng hơn tường ảo cũ → hình học báo "không nằm gọn trong tường". Đổi tại chỗ; không phải tường mang ảo → giữ.
        /// </summary>
        public static void Refit(Wall carrier)
        {
            if (carrier is null || carrier.Path.Count != 2 || carrier.Openings.Count != 1)
            {
                return;
            }

            Vector2 a = new Vector2(carrier.Path[0].X, carrier.Path[0].Y), b = new Vector2(carrier.Path[1].X, carrier.Path[1].Y);
            if (a.DistanceTo(b) < Tolerance.Length)
            {
                return;
            }

            WallOpening opening = carrier.Openings[0];
            Vector2 center = (a + b) / 2, u = (b - a).Normalized();
            double half = (Math.Max(opening.Width, 1) / 2) + Margin;
            carrier.Path = new List<WallVertex> { new WallVertex(center.X - (u.X * half), center.Y - (u.Y * half)), new WallVertex(center.X + (u.X * half), center.Y + (u.Y * half)) };
            opening.Station = half;
            carrier.Height = Math.Max(Math.Max(carrier.Height, 3000), opening.SillHeight + opening.Height + 500);
        }

        /// <summary>
        /// Mọi điểm nằm trong thân ô cửa tự do (khung đặt: dọc X từ 0 tới rộng, bề dày phía sau mặt phía mở, nới <paramref name="tolerance"/> mm) — nét khung / kính rời quanh block cửa
        /// gốc, xóa cùng block khi chuẩn hóa (không để nét trùng — AGENTS mục 30). Không điểm → false.
        /// </summary>
        public static bool InsideFrame(DoorPlanFrame frame, IReadOnlyCollection<Vector2> points, double tolerance = 5)
        {
            if (frame is null || points is null || points.Count == 0)
            {
                return false;
            }

            double thickness = frame.Thickness > 1 ? frame.Thickness : DefaultThickness;
            return points.All(p =>
            {
                Vector2 d = p - frame.Origin;
                double u = d.Dot(frame.X), v = d.Dot(frame.Y);
                return u >= -tolerance && u <= frame.Width + tolerance && v >= -thickness - tolerance && v <= tolerance;
            });
        }

        /// <summary>Mã một cửa tự do trong bản vẽ: mã ô cửa + handle bản chèn (COPY ra bản chép cùng dữ liệu — mỗi bản chèn vẫn là một cửa cho Tag / bảng cửa).</summary>
        public static string InstanceId(string openingId, long handle) =>
            (openingId ?? string.Empty) + "@" + handle.ToString("X", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>
        /// Handle bản chèn của mã cửa tự do <see cref="InstanceId"/> (phần sau "@" CUỐI — mã trong xref ở file tổng còn hậu tố bản chèn xref thì bỏ hậu tố trước,
        /// <c>XrefModel.RawId</c>). Không phải mã cửa tự do → null.
        /// </summary>
        public static long? HandleOf(string? instanceId)
        {
            int at = instanceId?.LastIndexOf('@') ?? -1;
            return at > 0 && at < instanceId!.Length - 1
                && long.TryParse(instanceId.Substring(at + 1), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out long handle) && handle > 0
                ? handle
                : (long?)null;
        }

        /// <summary>Hình ký hiệu cửa trong toạ độ cục bộ của block (gốc = giữa ô cửa, giữa bề dày; X dọc ô cửa). Thông số hỏng → null.</summary>
        public static OpeningLocalSymbol? LocalSymbol(FreeDoor door, Func<string, string> symbolOf)
        {
            Wall carrier = Carrier(door);
            if (WallValidator.Validate(carrier).Count > 0)
            {
                return null;
            }

            OpeningSymbol? symbol = WallGeometry.Compute(carrier, symbolOf ?? (Func<string, string>)(_ => DoorSymbol.Door1)).Symbols.FirstOrDefault();
            return symbol is null ? null : OpeningObjects.ToLocal(symbol, Vector2.Zero, 0);
        }

        /// <summary>
        /// Chỗ đặt block cửa tự do từ khung đặt mẫu (gốc = góc bản lề trên mặt phía mở, X dọc ô cửa, Y ra phía mở): điểm chèn = giữa ô cửa, giữa bề dày; góc = hướng X; bản lề luôn
        /// ở đầu X (Start); phía mở theo Y.
        /// </summary>
        public static (Vector2 At, double Angle, string Hinge, string Swing, double Thickness) Place(DoorPlanFrame frame)
        {
            if (frame is null)
            {
                throw new ArgumentNullException(nameof(frame));
            }

            double thickness = frame.Thickness > 1 ? frame.Thickness : DefaultThickness;
            Vector2 at = frame.Origin + (frame.X * (frame.Width / 2)) - (frame.Y * (thickness / 2));
            string swing = frame.Y.Dot(frame.X.PerpendicularLeft()) >= 0 ? OpeningSwing.Left : OpeningSwing.Right;
            return (at, frame.X.Angle, OpeningHinge.Start, swing, thickness);
        }

        /// <summary>
        /// Khung đặt mẫu của hình cửa KHÔNG dựa vào tường (cửa đứng riêng): hướng ô cửa = hướng có khung bao nhỏ nhất theo các nét thẳng; có cung cánh (lớn nhất) → bản lề = tâm cung,
        /// ô cửa dọc hướng cánh khi ĐÓNG (đầu cung không có nét cánh), phía mở = phía cung, bề dày = phần hình phía sau bản lề; không cung (cửa lùa, vách kính) → ô cửa dọc cạnh dài, cả hình
        /// nằm trong bề dày. Không đủ nét → null.
        /// </summary>
        public static DoorPlanFrame? Guess(IReadOnlyList<DoorSampleShape>? shapes)
        {
            List<DoorSampleShape> items = (shapes ?? Array.Empty<DoorSampleShape>()).Where(s => !s.IsHatch).ToList();
            var points = new List<Vector2>();
            var lines = new List<Segment2>();
            Curve2? swing = null;
            foreach (DoorSampleShape shape in items)
            {
                foreach (List<BulgePoint> loop in shape.Points())
                {
                    points.AddRange(DoorSamples.Flatten(loop, shape.Closed, 5));
                    int n = loop.Count, count = shape.Closed ? n : n - 1;
                    for (int i = 0; i < count && n >= 2; i++)
                    {
                        Vector2 a = loop[i].Point, b = loop[(i + 1) % n].Point;
                        if (Math.Abs(loop[i].Bulge) <= 1e-9)
                        {
                            if (a.DistanceTo(b) > 1)
                            {
                                lines.Add(new Segment2(a, b));
                            }
                        }
                        else if (DoorSamples.ArcOf(a, b, loop[i].Bulge) is Curve2 arc && arc.Sweep < Math.PI * 1.01 && (swing is null || arc.Radius > swing.Radius))
                        {
                            swing = arc;
                        }
                    }
                }
            }

            if (points.Count < 2)
            {
                return null;
            }

            Vector2 u = Direction(points, lines);
            Vector2 v = u.PerpendicularLeft();
            if (swing is null)
            {
                double u0 = points.Min(p => p.Dot(u)), u1 = points.Max(p => p.Dot(u)), v0 = points.Min(p => p.Dot(v)), v1 = points.Max(p => p.Dot(v));
                if (v1 - v0 > u1 - u0)
                {
                    (u, v) = (v, u * -1);
                    (u0, u1, v0, v1) = (v0, v1, -u1, -u0);
                }

                if (u1 - u0 < 1)
                {
                    return null;
                }

                // Cả hình trong bề dày: gốc ở góc (u0, v1), phía "mở" = +v (ra ngoài khung bao) → mẫu nằm trọn phía trong.
                return new DoorPlanFrame((u * u0) + (v * v1), u, v, DoorSamples.RoundWidth(u1 - u0), Math.Max(v1 - v0, 20));
            }

            // Ô cửa dọc hướng cánh khi ĐÓNG: cánh mở = phía có nhiều nét thẳng song song chạy từ bản lề ra đầu cung (hai mép cánh dày); phía kia chỉ có ngưỡng / khuôn.
            Vector2 c = swing.Center;
            Vector2 e1 = swing.Start, e2 = swing.End;
            double r = swing.Radius;
            double Leaf(Vector2 end)
            {
                Vector2 d = (end - c).Normalized();
                Vector2 n = d.PerpendicularLeft();
                return lines.Where(l => Math.Abs(l.Direction.Cross(d)) < 0.1
                        && Math.Abs((((l.Start + l.End) / 2) - c).Dot(n)) <= Math.Max(80, r * 0.12)
                        && Math.Max((l.Start - c).Dot(d), (l.End - c).Dot(d)) >= r * 0.5
                        && Math.Min((l.Start - c).Dot(d), (l.End - c).Dot(d)) <= r * 1.05)
                    .Sum(l => l.Length);
            }

            double leaf1 = Leaf(e1), leaf2 = Leaf(e2);
            Vector2 closed = leaf1 > leaf2 + 1 ? e2 : leaf2 > leaf1 + 1 ? e1 : Closer(e1, e2, c, u, v);
            Vector2 axis = Math.Abs((closed - c).Dot(u)) >= Math.Abs((closed - c).Dot(v)) ? u : v;
            Vector2 x = (closed - c).Dot(axis) >= 0 ? axis : axis * -1;
            Vector2 y = x.PerpendicularLeft();
            if ((swing.PointAt(0.5) - c).Dot(y) < 0)
            {
                y = y * -1;
            }

            double x0 = points.Min(p => (p - c).Dot(x)), x1 = points.Max(p => (p - c).Dot(x));
            double behind = Math.Max(0, points.Max(p => -(p - c).Dot(y)));
            double width = x1 - x0;
            if (width < 1)
            {
                return null;
            }

            return new DoorPlanFrame(c + (x * x0), x, y, DoorSamples.RoundWidth(width), behind >= 20 ? Math.Min(behind, 600) : DefaultThickness);
        }

        /// <summary>Hướng ô cửa (đơn vị, quy về nửa mặt phẳng): trong các hướng nét thẳng (≥ 50 mm), hướng có khung bao nhỏ nhất; không có nét thẳng → trục X.</summary>
        private static Vector2 Direction(List<Vector2> points, List<Segment2> lines)
        {
            var candidates = new List<Vector2> { Vector2.UnitX };
            foreach (Segment2 line in lines.Where(l => l.Length >= 50).OrderByDescending(l => l.Length).Take(40))
            {
                Vector2 d = line.Direction;
                if (d.X < -1e-9 || (Math.Abs(d.X) <= 1e-9 && d.Y < 0))
                {
                    d = d * -1;
                }

                if (!candidates.Any(k => Math.Abs(k.Cross(d)) < 0.005 && k.Dot(d) > 0))
                {
                    candidates.Add(d);
                }
            }

            Vector2 best = Vector2.UnitX;
            double bestArea = double.MaxValue;
            foreach (Vector2 d in candidates)
            {
                Vector2 n = d.PerpendicularLeft();
                double area = (points.Max(p => p.Dot(d)) - points.Min(p => p.Dot(d))) * (points.Max(p => p.Dot(n)) - points.Min(p => p.Dot(n)));
                if (area < bestArea - 1e-6)
                {
                    best = d;
                    bestArea = area;
                }
            }

            return best;
        }

        /// <summary>Không phân biệt được đầu cung nào là cánh đóng: lấy đầu nằm dọc hướng có nhiều nét thẳng song song hơn (khuôn / má cửa).</summary>
        private static Vector2 Closer(Vector2 e1, Vector2 e2, Vector2 c, Vector2 u, Vector2 v) =>
            Math.Abs((e1 - c).Normalized().Dot(u)) >= Math.Abs((e2 - c).Normalized().Dot(u)) ? e1 : e2;
    }
}
