using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;

namespace TPArch.Core.Grids
{
    /// <summary>
    /// Một CHỖ ĐẶT lưới trên bản vẽ (block lưới, spec grid-v2 "Dữ liệu"): lưới <see cref="GridSystem"/> trong toạ độ lưới (gốc 0, góc 0 — như lưới
    /// chung của dự án) + gốc + góc đặt. Mọi hình (trục, nút, nhịp, bóng tên) tính bằng <see cref="Layout"/> trên lưới đã đặt (toạ độ thật).
    /// Thuần — test <c>PlacedGridTests</c>.
    /// </summary>
    [DataContract]
    public sealed class PlacedGrid
    {
        public PlacedGrid()
        {
            System = new GridSystem();
        }

        public PlacedGrid(GridSystem system, double originX, double originY, double angle)
        {
            System = system ?? throw new ArgumentNullException(nameof(system));
            OriginX = originX;
            OriginY = originY;
            Angle = angle;
        }

        [DataMember(Name = "originX", Order = 1)]
        public double OriginX { get; set; }

        [DataMember(Name = "originY", Order = 2)]
        public double OriginY { get; set; }

        /// <summary>Góc đặt (radian, quanh gốc).</summary>
        [DataMember(Name = "angle", Order = 3)]
        public double Angle { get; set; }

        /// <summary>Lưới trong toạ độ lưới (gốc 0, góc 0).</summary>
        [DataMember(Name = "system", Order = 4)]
        public GridSystem System { get; set; }

        /// <summary>
        /// Block trục của chỗ đặt này (ADR-0012 — mỗi trục một block riêng): mã trục → handle. Chỉ block neo trong bản vẽ mang; bản sao / <see cref="With"/>
        /// không mang theo. Thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "axisRefs", Order = 5, EmitDefaultValue = false)]
        public Dictionary<string, long>? AxisRefs { get; set; }

        /// <summary>
        /// Tỷ lệ chú thích của chỗ đặt (bóng trục, dim / tag bám lưới) — lưới của mặt bằng tầng mang tỷ lệ của tầng (B6c); 0 = tỷ lệ bản vẽ ở Cài đặt. Thêm trường có
        /// mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "scale", Order = 6, EmitDefaultValue = false)]
        public double Scale { get; set; }

        /// <summary>
        /// Tư thế block neo lúc tool ghi [x, y, góc] (người dùng 26/11: điểm đặt hệ trục = giao 2 trục đầu, vd. 1-A — <see cref="FirstNode"/>). Neo bị MOVE / ROTATE
        /// (vd. Ctrl+A) = độ lệch so với tư thế này. null = bản vẽ trước 26/11: neo ở gốc toạ độ, góc 0. Chỉ block neo mang; thêm trường có mặc định → không tăng version.
        /// </summary>
        [DataMember(Name = "anchor", Order = 7, EmitDefaultValue = false)]
        public List<double>? AnchorPose { get; set; }

        /// <summary>
        /// Lưới RIÊNG (V4 06/12, spec docs/specs/ui/free-drawing.md câu V4-1 "mỗi lưới độc lập"): true = lưới này mang lưới của riêng nó (<see cref="System"/>), sửa lưới chung /
        /// lưới khác không đổi nó, sửa nó không đổi lưới khác. false = Đồng bộ — theo lưới chung của dự án như trước V4 (bản vẽ cũ đọc ra false).
        /// </summary>
        [DataMember(Name = "own", Order = 8, EmitDefaultValue = false)]
        public bool Own { get; set; }

        public Vector2 Origin => new Vector2(OriginX, OriginY);

        /// <summary>
        /// Điểm đặt của hệ trục (toạ độ thật): giao của trục ĐẦU nhóm thứ nhất với trục ĐẦU nhóm đầu tiên cắt nó (vd. 1-A); không có nút đó (lưới một nhóm, trục lẻ) →
        /// góc trái dưới khung bao lưới; lưới trống → gốc đặt lưới. Dùng cho block neo và gốc block nhóm Hệ trục (ADR-0022).
        /// </summary>
        public Vector2 FirstNode()
        {
            GridLayoutResult layout = GridLayout.Compute(System);
            foreach (GridGroup first in System.Groups)
            {
                GridAxisDef? a = System.AxesOf(first.Id).FirstOrDefault();
                if (a is null)
                {
                    continue;
                }

                foreach (GridGroup second in System.Groups.Where(g => g.Id != first.Id))
                {
                    GridAxisDef? b = System.AxesOf(second.Id).FirstOrDefault();
                    LaidOutNode? node = b is null ? null : layout.Nodes.FirstOrDefault(n => n.AxisIds.Contains(a.Id) && n.AxisIds.Contains(b.Id));
                    if (node != null)
                    {
                        return ToWorld(node.Point);
                    }
                }

                break;
            }

            if (layout.Bounds is GridBounds bounds)
            {
                return ToWorld(bounds.Corners()[0]);
            }

            return Origin;
        }

        public PlacedGrid Clone() => new PlacedGrid(System.Clone(), OriginX, OriginY, Angle) { Scale = Scale, Own = Own };

        /// <summary>Cùng chỗ đặt (và tỷ lệ, Đồng bộ / Riêng), lưới khác (vd. lưới chung vừa sửa).</summary>
        public PlacedGrid With(GridSystem system) =>
            new PlacedGrid((system ?? throw new ArgumentNullException(nameof(system))).Clone(), OriginX, OriginY, Angle) { Scale = Scale, Own = Own };

        /// <summary>
        /// Lưới cần vẽ khi lưới chung là <paramref name="shared"/>: lưới Đồng bộ → theo lưới chung; lưới Riêng → giữ lưới của nó (V4-1 — sửa lưới chung không đụng lưới riêng).
        /// </summary>
        public PlacedGrid Follow(GridSystem shared) => Own ? Clone() : With(shared);

        /// <summary>Lưới để SỬA cho chỗ đặt này: lưới riêng của nó, hoặc lưới chung <paramref name="shared"/> nếu Đồng bộ.</summary>
        public GridSystem Source(GridSystem shared) => Own ? System : shared;

        /// <summary>Tỷ lệ chú thích thật: riêng của chỗ đặt, không có → <paramref name="drawingScale"/>.</summary>
        public double ScaleOr(double drawingScale) => Scale > 0 ? Scale : drawingScale;

        /// <summary>Chỗ đặt lưới v1 (<see cref="AxisGrid"/> mang gốc + góc): lưới chung = v1 về gốc 0, góc 0 → v2 (mã trục tất định).</summary>
        public static PlacedGrid FromAxisGrid(AxisGrid grid)
        {
            if (grid is null)
            {
                throw new ArgumentNullException(nameof(grid));
            }

            AxisGrid local = grid.Clone();
            local.OriginX = 0;
            local.OriginY = 0;
            local.Angle = 0;
            return new PlacedGrid(GridMigration.FromAxisGrid(local), grid.OriginX, grid.OriginY, grid.Angle);
        }

        /// <summary>Điểm toạ độ lưới → toạ độ thật.</summary>
        public Vector2 ToWorld(Vector2 local) => Origin + Rotate(local, Angle);

        /// <summary>Điểm toạ độ thật → toạ độ lưới.</summary>
        public Vector2 ToLocal(Vector2 world) => Rotate(world - Origin, -Angle);

        /// <summary>Lưới trong toạ độ THẬT: điểm gắn / trục tuyệt đối dời + xoay, phương nhóm / trục cộng góc đặt.</summary>
        public GridSystem World()
        {
            if (Math.Abs(Angle) < 1e-15 && Origin.Length < 1e-12)
            {
                return System.Clone();
            }

            return Map(System, ToWorld, Angle);
        }

        /// <summary>
        /// Lưới đang ở toạ độ THẬT (vd. dựng từ nét CAD, <see cref="GridSuggest.ToSystem"/>) → chỗ đặt tại <paramref name="origin"/> / góc
        /// <paramref name="angle"/> với lưới cục bộ tương ứng: <c>FromWorld(w, o, a).World()</c> trùng <paramref name="world"/>.
        /// </summary>
        public static PlacedGrid FromWorld(GridSystem world, Vector2 origin, double angle)
        {
            if (world is null)
            {
                throw new ArgumentNullException(nameof(world));
            }

            var placed = new PlacedGrid(new GridSystem(), origin.X, origin.Y, angle);
            placed.System = Map(world, placed.ToLocal, -angle);
            return placed;
        }

        private static GridSystem Map(GridSystem source, Func<Vector2, Vector2> point, double turn)
        {
            GridSystem result = source.Clone();
            foreach (GridGroup group in result.Groups)
            {
                MoveAnchor(group.Anchor, point);
                group.Angle += turn;
                group.StartAngle += turn;
                if (group.A0.HasValue)
                {
                    group.A0 += turn;
                }

                if (group.A1.HasValue)
                {
                    group.A1 += turn;
                }
            }

            foreach (GridAxisDef axis in result.Axes)
            {
                MoveAnchor(axis.Pivot, point);
                if (axis.Pivot != null)
                {
                    axis.Angle += turn;
                }

                if (axis.Line != null && axis.Line.Count == 4)
                {
                    Vector2 a = point(new Vector2(axis.Line[0], axis.Line[1]));
                    Vector2 b = point(new Vector2(axis.Line[2], axis.Line[3]));
                    axis.Line = new List<double> { a.X, a.Y, b.X, b.Y };
                }

                if (axis.Arc != null && axis.Arc.Count == 5)
                {
                    Vector2 c = point(new Vector2(axis.Arc[0], axis.Arc[1]));
                    axis.Arc = new List<double> { c.X, c.Y, axis.Arc[2], axis.Arc[3] + turn, axis.Arc[4] + turn };
                }

                if ((axis.StartManual || axis.EndManual) && IsRound(source, axis)) // trục cung: đầu đặt tay là GÓC
                {
                    axis.Start += axis.StartManual ? turn : 0;
                    axis.End += axis.EndManual ? turn : 0;
                }
            }

            foreach (GridBubbleSide side in result.BubbleSides ?? new List<GridBubbleSide>())
            {
                if (side.Group is null)
                {
                    side.Direction += turn; // bóng theo phía xoay cùng lưới
                }
            }

            return result;
        }

        /// <summary>
        /// Lưới v1 đã đặt (gốc + góc thật) cho phần còn tính theo hai phương vuông góc (dim tự động, đoạn thò — G2 làm theo nhóm); lưới không đúng
        /// dạng v1 → null (<see cref="GridMigration.ToAxisGrid"/>).
        /// </summary>
        public AxisGrid? ToAxisGrid() => GridMigration.ToAxisGrid(World());

        /// <summary>Hình lưới đã đặt (toạ độ thật).</summary>
        public GridLayoutResult Layout(double bubbleRadius = 0, GridTolerances? tolerances = null) =>
            GridLayout.Compute(World(), new GridLayoutOptions { BubbleRadius = bubbleRadius, Tolerances = tolerances ?? new GridTolerances() });

        /// <summary>
        /// Chỗ đặt sau phép biến đổi <paramref name="map"/> (dời / xoay của đối tác): gốc theo ảnh của gốc, góc theo ảnh phương X của lưới. Lật
        /// không giữ được (lưới luôn theo chiều thuận) — chỉ lấy dời + xoay.
        /// </summary>
        public PlacedGrid Transform(Func<Vector2, Vector2> map)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            Vector2 origin = map(Origin);
            Vector2 x = map(Origin + new Vector2(Math.Cos(Angle) * 1000, Math.Sin(Angle) * 1000)) - origin;
            return new PlacedGrid(System.Clone(), origin.X, origin.Y, Math.Atan2(x.Y, x.X)) { Scale = Scale, Own = Own }; // MOVE / ROTATE giữ tỷ lệ chú thích (B6c), Đồng bộ / Riêng
        }

        /// <summary>
        /// Chỗ đặt sau khi người dùng dời / xoay / LẬT / PHÓNG cả lưới (MOVE, ROTATE, MIRROR, SCALE): gốc theo phép, lật hoặc phóng thì chính hệ lưới đổi theo
        /// (<see cref="GridReshape"/>) — hình của kết quả đúng bằng hình cũ đi qua phép đó. Lật thì phương X của lưới giữ phía gần phía cũ nhất: lật trái ↔ phải
        /// không làm lưới quay nửa vòng (hình triển khai phòng vẽ theo phương lưới — nếu không sẽ lộn ngược).
        /// </summary>
        /// <param name="reshaped">Hệ lưới đã lật / phóng sẵn (lưới chung đổi ở chỗ đặt khác trong cùng lượt): chỉ đặt lại gốc và góc cho khớp với nó.</param>
        public PlacedGrid Transform(PlanarMap map, GridSystem? reshaped = null)
        {
            if (map is null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            Vector2 origin = map.Apply(Origin);
            double angle = map.Angle(Angle);
            bool turned = map.Mirrored && Math.Abs(Angles.Near(angle, Angle) - Angle) > (Math.PI / 2) + 1e-6;
            if (reshaped is null)
            {
                GridSystem system = map.Mirrored ? GridReshape.Mirrored(System) : System;
                if (turned)
                {
                    system = HalfTurn(system);
                }

                if (Math.Abs(map.Factor - 1) > 1e-9)
                {
                    system = GridReshape.Scaled(system, map.Factor);
                }

                return Put(system, turned ? angle - Math.PI : angle);
            }

            PlacedGrid placed = Put(reshaped, turned ? angle - Math.PI : angle);
            if (map.Mirrored)
            {
                // Chỗ đặt kia có thể nghiêng khác nên chọn nửa vòng khác: theo đúng hệ lưới nó đã ghi.
                PlacedGrid other = Put(reshaped, turned ? angle : angle - Math.PI);
                GridSystem wanted = Transform(map).World();
                if (!GridReshape.SameShape(placed.World(), wanted) && GridReshape.SameShape(other.World(), wanted))
                {
                    return other;
                }
            }

            return placed;

            PlacedGrid Put(GridSystem system, double at) =>
                new PlacedGrid(system.Clone(), origin.X, origin.Y, Math.Atan2(Math.Sin(at), Math.Cos(at))) { Scale = Scale, Own = Own };
        }

        /// <summary>Hệ lưới xoay nửa vòng quanh gốc của nó.</summary>
        private static GridSystem HalfTurn(GridSystem system) => Map(system, p => new Vector2(-p.X, -p.Y), Math.PI);

        /// <summary>Đường trong toạ độ thật → toạ độ lưới.</summary>
        public Curve2 ToLocal(Curve2 world) => world.IsArc
            ? Curve2.Arc(ToLocal(world.Center), world.Radius, world.StartAngle - Angle, world.Sweep)
            : Curve2.Line(ToLocal(world.Start), ToLocal(world.End));

        /// <summary>Đường trong toạ độ lưới → toạ độ thật.</summary>
        public Curve2 ToWorld(Curve2 local) => local.IsArc
            ? Curve2.Arc(ToWorld(local.Center), local.Radius, local.StartAngle + Angle, local.Sweep)
            : Curve2.Line(ToWorld(local.Start), ToWorld(local.End));

        /// <summary>Trục cung: nét cung riêng, trục của nhóm đồng tâm, hoặc trục phụ gắn vào một trục như vậy.</summary>
        private static bool IsRound(GridSystem system, GridAxisDef axis)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (GridAxisDef? at = axis; at != null && seen.Add(at.Id); at = at.Ref is null ? null : system.FindAxis(at.Ref))
            {
                if (at.Arc != null || system.FindGroup(at.Group)?.Kind == GridGroupKind.Concentric)
                {
                    return true;
                }
            }

            return false;
        }

        private static void MoveAnchor(GridAnchor? anchor, Func<Vector2, Vector2> point)
        {
            if (anchor?.Point != null && anchor.Point.Count == 2)
            {
                Vector2 p = point(new Vector2(anchor.Point[0], anchor.Point[1]));
                anchor.Point = new List<double> { p.X, p.Y };
            }
        }

        private static Vector2 Rotate(Vector2 v, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            return new Vector2((v.X * c) - (v.Y * s), (v.X * s) + (v.Y * c));
        }

        [OnDeserialized]
        private void OnDeserialized(StreamingContext context) => System ??= new GridSystem();
    }

    /// <summary>
    /// Dữ liệu block lưới <c>tpa.grid</c> (G1b): v2 = <see cref="PlacedGrid"/> (lưới v2 cục bộ + chỗ đặt). v1 (<see cref="AxisGrid"/>, bản vẽ cũ)
    /// đọc qua migration — chỉ ghi v2. Cũng dùng cho "lưới dùng lần cuối" (<see cref="GridStorage.LastGridKey"/>, gốc 0).
    /// </summary>
    public static class PlacedGridStorage
    {
        public const string DataType = GridStorage.DataType;

        /// <summary>
        /// v3 (26/11): neo đặt tại nút 1-A + <see cref="PlacedGrid.AnchorPose"/> — đổi NGHĨA vị trí neo, nên tăng version: bản tool cũ gặp v3 bỏ qua lưới (báo bản mới hơn)
        /// thay vì coi vị trí neo là độ dời rồi vẽ lưới lệch. v2 → v3 giữ nguyên (không có tư thế = neo ở gốc toạ độ như cũ).
        /// </summary>
        /// <remarks>v4 (06/12, V4): thêm <see cref="PlacedGrid.Own"/> (lưới riêng) — bản tool cũ gặp v4 bỏ qua lưới thay vì ghi đè lưới riêng bằng lưới chung. v3 → v4
        /// giữ nguyên (không có cờ = Đồng bộ như cũ).</remarks>
        public const int CurrentVersion = 4;

        public static readonly EnvelopeSerializer<PlacedGrid> Serializer =
            new EnvelopeSerializer<PlacedGrid>(DataType, CurrentVersion)
                .AddMigration(1, json => JsonCodec.Serialize(PlacedGrid.FromAxisGrid(JsonCodec.Deserialize<AxisGrid>(json))))
                .AddMigration(2, json => json)
                .AddMigration(3, json => json);

        public static bool IsGrid(DataEnvelope? envelope) => GridStorage.IsGrid(envelope);
    }
}
