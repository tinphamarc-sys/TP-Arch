using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Người dùng sửa dải chỉ trên mặt cắt bằng lệnh AutoCAD: xoay, lật, phóng, kéo đầu, cắt, sửa riêng một nét — hình giữ nguyên, số liệu đọc theo hình (AGENTS mục 29, 37).</summary>
    public class MoldingRunEditTests
    {
        /// <summary>CT1 60 × 80 dán trần 2700, hai đầu cắt.</summary>
        private static CeilingMolding Run(params double[] xs)
        {
            CeilingMolding m = CeilingMolding.Create(MoldingProfiles.BuiltIn.First(p => p.Code == "CT1"), MoldingKinds.Run);
            m.Width = 60;
            m.Height = 80;
            m.Run = MoldingRunRules.FromClicks(xs.Select(x => new Vector2(x, 2700)).ToList(), null, MoldingEnds.Cut, MoldingEnds.Cut);
            return m;
        }

        private static List<BulgePoint> Bottom(CeilingMolding m)
        {
            MoldingRunShape shape = MoldingRunRules.Build(m);
            return new List<BulgePoint> { new BulgePoint(shape.BottomA, 0), new BulgePoint(shape.BottomB, 0) };
        }

        private static List<BulgePoint> Line(double x0, double y0, double x1, double y1) =>
            new List<BulgePoint> { new BulgePoint(new Vector2(x0, y0), 0), new BulgePoint(new Vector2(x1, y1), 0) };

        private static List<BulgePoint> Moved(IEnumerable<BulgePoint> shape, PlanarMap map) => shape.Select(p => new BulgePoint(map.Apply(p.Point), map.Mirrored ? -p.Bulge : p.Bulge)).ToList();

        /// <summary>Nét phụ đang có, handle 100, 101… theo thứ tự tool ghi.</summary>
        private static List<MoldingPartNow> Now(CeilingMolding m, PlanarMap? map = null) => MoldingEditRules.PartsOf(m, Array.Empty<BulgePoint>(), false)
            .Select((p, i) => new MoldingPartNow(100 + i, map is null ? p.Shape : Moved(p.Shape, map), p.Closed)).ToList();

        private static List<string> Roles(CeilingMolding m) => MoldingEditRules.PartsOf(m, Array.Empty<BulgePoint>(), false).Select(p => p.Role).ToList();

        private static MoldingEdit Read(CeilingMolding m, List<BulgePoint> now, List<MoldingPartNow> parts, string? command = null, List<MoldingPartNow>? strays = null, IEnumerable<string>? gone = null) =>
            MoldingEditRules.Read(m, Bottom(m), false, gone, now, false, parts, strays, MoldingEditRules.LineRules, command);

        private static CeilingMolding After(CeilingMolding m, MoldingEdit edit)
        {
            CeilingMolding after = m.Clone();
            edit.ApplyTo(after);
            Assert.True(MoldingRunRules.IsValid(after.Run));
            return after;
        }

        private static void AssertBottom(CeilingMolding after, List<BulgePoint> now)
        {
            List<BulgePoint> bottom = Bottom(after);
            Assert.True(bottom[0].Point.IsEqualTo(now[0].Point, 0.02), $"{bottom[0].Point} {now[0].Point}");
            Assert.True(bottom[1].Point.IsEqualTo(now[1].Point, 0.02), $"{bottom[1].Point} {now[1].Point}");
        }

        /// <summary>Trùng hình; <paramref name="tolerance"/> lớn hơn khi đã phóng: cung của biên dạng chia khúc khác ở cỡ khác, lệch chưa tới nửa mm.</summary>
        private static bool Fits(MoldingPart part, MoldingPartNow now, double tolerance)
        {
            List<Vector2> a = MoldingRules.Dense(part.Shape, part.Closed), b = MoldingRules.Dense(now.Shape!, now.Closed);
            bool Near(List<Vector2> path, List<Vector2> points) => points.All(p => Polyline2.Segments(path, part.Closed).Any(s => s.DistanceTo(p) <= tolerance));
            return part.Closed == now.Closed && Near(a, b) && Near(b, a);
        }

        /// <summary>Tool vẽ lại theo số liệu vừa đọc thì không nét nào trên màn hình đổi chỗ.</summary>
        private static void AssertStill(CeilingMolding after, MoldingEdit edit, List<BulgePoint> now, List<MoldingPartNow> parts)
        {
            AssertBottom(after, now);
            Assert.Empty(edit.Own);
            Assert.Empty(edit.Extra);
            foreach (MoldingPart part in MoldingEditRules.PartsOf(after, now, false))
            {
                Assert.True(Fits(part, parts.Single(p => p.Key == edit.Kept[part.Role]), edit.Factor == 1 ? MoldingEditRules.Tolerance : 0.3), part.Role);
            }

            Assert.Equal(parts.Count, edit.Kept.Count);
        }

        /// <summary>Tên phép → phép.</summary>
        private static PlanarMap Map(string name) => name switch
        {
            "doi" => new PlanarMap(Vector2.Zero, new Vector2(700, -300), 0),
            "xoay30" => new PlanarMap(new Vector2(1000, 0), new Vector2(1000, 0), Math.PI / 6),
            "xoay90" => new PlanarMap(new Vector2(1000, 0), new Vector2(1000, 0), Math.PI / 2),
            "xoay180" => new PlanarMap(new Vector2(1000, 0), new Vector2(1000, 0), Math.PI),
            "latdung" => new PlanarMap(Vector2.Zero, new Vector2(12000, 0), Math.PI, 1, true),
            "latngang" => new PlanarMap(Vector2.Zero, new Vector2(0, 5000), 0, 1, true),
            "latxien" => new PlanarMap(Vector2.Zero, new Vector2(100, 900), 0.7, 1, true),
            "phong" => new PlanarMap(Vector2.Zero, Vector2.Zero, 0, 1.5),
            _ => new PlanarMap(new Vector2(500, 0), new Vector2(900, 40), 2.2, 0.8, true), // phóng + lật + xoay
        };

        [Fact]
        public void Every_Line_Has_Its_Own_Role_In_Drawing_Order()
        {
            Assert.Equal(new[] { "ka", "kb", "t", "h0", "h1", "h2", "g1", "g2" }, Roles(Run(0, 1000, 1400, 2400)));
            CeilingMolding seen = Run(0, 1000);
            seen.Run!.EndA = MoldingEnds.Seen;
            seen.Run.EndB = MoldingEnds.Open;
            Assert.Equal(new[] { "ea", "eb", "t", "h0", "h1", "h2" }, Roles(seen));
            Assert.All(new[] { "ea", "eb", "t", "h0", "g1" }, r => Assert.True(MoldingRoles.IsThin(r)));
            Assert.False(MoldingRoles.IsThin("ka"));
            Assert.Equal(12, MoldingRoles.OrderOf(MoldingRoles.Fold(12)));
        }

        [Theory]
        [InlineData("doi", "MOVE")]
        [InlineData("xoay30", "ROTATE")]
        [InlineData("xoay90", "ROTATE")]
        [InlineData("xoay180", "ROTATE")]
        [InlineData("latdung", "MIRROR")]
        [InlineData("latngang", "MIRROR")]
        [InlineData("latxien", "MIRROR")]
        [InlineData("phong", "SCALE")]
        [InlineData("latdung", "GRIP_MIRROR")]
        [InlineData("khac", "")]
        [InlineData("latngang", null)] // sửa ngoài lệnh: các nét khác vẫn cho biết là lật
        public void Whole_Molding_Moved_By_Any_Command_Keeps_Its_Picture(string name, string? command)
        {
            PlanarMap map = Map(name);
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            m.Run!.EndB = MoldingEnds.Seen;
            List<BulgePoint> now = Moved(Bottom(m), map);
            List<MoldingPartNow> parts = Now(m, map);
            MoldingEdit edit = Read(m, now, parts, command);
            CeilingMolding after = After(m, edit);
            AssertStill(after, edit, now, parts);
            Assert.NotNull(edit.Map);
            Assert.Equal(m.Width * map.Factor, after.Width, 2);
            Assert.Equal(m.Height * map.Factor, after.Height, 2);
            Assert.False(edit.IsQuiet(Array.Empty<string>()));

            // Sửa tiếp trên hình đã xoay / lật: vẫn đọc đúng.
            var again = new PlanarMap(new Vector2(300, 100), new Vector2(-900, 700), -0.4, 1, name == "xoay30");
            parts = MoldingEditRules.PartsOf(after, now, false).Select(p => new MoldingPartNow(edit.Kept[p.Role], Moved(p.Shape, again), p.Closed)).ToList(); // tool đã nắn các nét theo số liệu
            now = Moved(now, again);
            MoldingEdit second = Read(after, now, parts, "ROTATE");
            AssertStill(After(after, second), second, now, parts);
        }

        [Theory]
        [InlineData("doi", "MOVE")]
        [InlineData("xoay30", "ROTATE")]
        [InlineData("latdung", "MIRROR")]
        [InlineData("latxien", "MIRROR")]
        [InlineData("phong", "SCALE")]
        public void Bottom_Line_Alone_Takes_The_Rest_Along(string name, string command)
        {
            PlanarMap map = Map(name);
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            List<BulgePoint> now = Moved(Bottom(m), map);
            MoldingEdit edit = Read(m, now, Now(m), command);
            CeilingMolding after = After(m, edit);
            AssertBottom(after, now);
            Assert.Empty(edit.Own);
            Assert.Equal(8, edit.Kept.Count);
            List<MoldingPartNow> meant = Now(m, map); // đúng chỗ như thể kéo cả dải
            Assert.All(MoldingEditRules.PartsOf(after, now, false).Zip(meant, (p, n) => Fits(p, n, map.Factor == 1 ? MoldingEditRules.Tolerance : 0.3)), Assert.True);
        }

        [Fact]
        public void Mirrored_Run_Reads_From_Right_To_Left_And_Stays_Level()
        {
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            PlanarMap map = Map("latdung");
            CeilingMolding after = After(m, Read(m, Moved(Bottom(m), map), Now(m, map), "MIRROR"));
            Assert.Equal(0, after.Run!.Turn);
            Assert.Equal(-1, after.Run.Direction);
            Assert.True(after.Run.RunsLeft);
            Assert.Equal(new[] { 0.0, -1000, -1400, -2400 }, after.Run.Stations.Select(s => Math.Round(s, 6)));

            map = Map("xoay180");
            after = After(m, Read(m, Moved(Bottom(m), map), Now(m, map), "ROTATE"));
            Assert.Equal(Math.PI, Math.Abs(after.Run!.Turn), 6);
            Assert.True(after.Run.RunsLeft); // đầu A nay ở bên phải → bảng nhỏ hiện đúng đầu trái, đầu phải
        }

        [Fact]
        public void Pulling_One_End_Changes_The_Length_And_Keeps_Folds()
        {
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            List<BulgePoint> now = Bottom(m);
            now[1] = new BulgePoint(now[1].Point + new Vector2(300, 0), 0);
            MoldingEdit edit = Read(m, now, Now(m), "GRIP_STRETCH");
            CeilingMolding after = After(m, edit);
            AssertBottom(after, now);
            Assert.Equal(new[] { 0.0, 1000, 1400, 2700 }, after.Run!.Stations.Select(s => Math.Round(s, 6)));
            Assert.Equal(MoldingEnds.Cut, after.Run.EndB); // chỉ kéo riêng nét đáy: đầu chỉ vẫn kiểu cũ
            Assert.Null(edit.Map);
            Assert.Equal(8, edit.Kept.Count);
            Assert.Empty(edit.Own);
            Assert.Empty(edit.Extra);
        }

        [Fact]
        public void Pulling_One_End_Askew_Tilts_The_Molding()
        {
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            List<BulgePoint> now = Bottom(m);
            now[1] = new BulgePoint(now[1].Point + new Vector2(100, 600), 0);
            CeilingMolding after = After(m, Read(m, now, Now(m), "GRIP_STRETCH"));
            AssertBottom(after, now);
            Assert.Equal(Math.Atan2(600, 2488), after.Run!.Turn, 6);
            Assert.Equal(4, after.Run.Stations.Count);
        }

        [Fact]
        public void Pulling_An_End_Past_A_Fold_Drops_That_Fold()
        {
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            List<BulgePoint> now = Bottom(m);
            now[1] = new BulgePoint(new Vector2(1194, now[1].Point.Y), 0);
            List<MoldingPartNow> parts = Now(m);
            MoldingEdit edit = Read(m, now, parts, "GRIP_STRETCH");
            CeilingMolding after = After(m, edit);
            AssertBottom(after, now);
            Assert.Equal(new[] { 0.0, 1000, 1200 }, after.Run!.Stations.Select(s => Math.Round(s, 6)));
            Assert.Equal(new[] { parts[7].Key }, edit.Extra); // g2 không còn chỗ
            Assert.Equal(parts[6].Key, edit.Kept["g1"]);
        }

        [Fact]
        public void Pulling_An_End_Past_The_Other_End_Turns_The_Run_Around()
        {
            CeilingMolding m = Run(0, 2400);
            List<BulgePoint> now = Bottom(m);
            now[1] = new BulgePoint(new Vector2(-1500, now[1].Point.Y), 0);
            CeilingMolding after = After(m, Read(m, now, Now(m), "GRIP_STRETCH"));
            AssertBottom(after, now);
            Assert.Equal(0, after.Run!.Turn); // vẫn dán trần, không lộn ngược
            Assert.Equal(-1, after.Run.Direction);
            Assert.Equal(2700, after.Run.OriginY, 6);
        }

        [Fact]
        public void Stretch_Over_A_Fold_And_An_End_Moves_Both()
        {
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            CeilingMolding meant = m.Clone();
            meant.Run!.Stations = new List<double> { 0, 1000, 1700, 2700 };
            List<BulgePoint> now = Bottom(meant);
            List<MoldingPartNow> parts = Now(meant);
            MoldingEdit edit = Read(m, now, parts, "STRETCH");
            CeilingMolding after = After(m, edit);
            Assert.Equal(meant.Run.Stations, after.Run!.Stations.Select(s => Math.Round(s, 6)));
            AssertStill(after, edit, now, parts);
        }

        [Fact]
        public void A_Fold_Pulled_Along_The_Run_Is_The_New_Corner_But_Pulled_Away_It_Is_The_Users_Line()
        {
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            List<MoldingPartNow> parts = Now(m);
            parts[6] = new MoldingPartNow(parts[6].Key, Moved(parts[6].Shape!, new PlanarMap(Vector2.Zero, new Vector2(-250, 0), 0)), false);
            MoldingEdit edit = Read(m, Bottom(m), parts, "MOVE");
            CeilingMolding after = After(m, edit);
            Assert.Equal(new[] { 0.0, 750, 1400, 2400 }, after.Run!.Stations.Select(s => Math.Round(s, 6)));
            AssertStill(after, edit, Bottom(m), parts);
            Assert.False(edit.IsQuiet(Array.Empty<string>()));

            parts[6] = new MoldingPartNow(parts[6].Key, Moved(parts[6].Shape!, new PlanarMap(Vector2.Zero, new Vector2(0, -500), 0)), false);
            edit = Read(m, Bottom(m), parts, "MOVE");
            Assert.Null(edit.Run);
            Assert.Equal(new[] { parts[6].Key }, edit.Own);
            Assert.Contains("g1", edit.Gone);

            // Qua khỏi góc bên cạnh: không còn là góc của dải này.
            parts = Now(m);
            parts[6] = new MoldingPartNow(parts[6].Key, Moved(parts[6].Shape!, new PlanarMap(Vector2.Zero, new Vector2(900, 0), 0)), false);
            Assert.Equal(new[] { parts[6].Key }, Read(m, Bottom(m), parts, "MOVE").Own);
        }

        [Fact]
        public void Cut_Across_Gives_Two_Runs_With_Plain_Ends_Where_The_User_Cut()
        {
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            List<MoldingPart> places = MoldingEditRules.PartsOf(m, Bottom(m), false);

            // TRIM bỏ khúc 1100–1200: mỗi nét ngang thành hai khúc, khúc trái giữ handle, khúc phải là nét mới mang dấu của chỉ gốc.
            List<MoldingPartNow> left = places.Select((p, i) => new MoldingPartNow(100 + i, Cut(p, null, 1100), p.Closed)).ToList();
            List<BulgePoint> nowLeft = Bottom(m);
            nowLeft[1] = new BulgePoint(new Vector2(1100, 2620), 0);
            MoldingEdit first = Read(m, nowLeft, left, "TRIM");
            CeilingMolding a = After(m, first);
            Assert.Equal(new[] { 0.0, 1000, 1100 }, a.Run!.Stations.Select(s => Math.Round(s, 6)));
            Assert.Equal((MoldingEnds.Cut, MoldingEnds.Open), (a.Run.EndA, a.Run.EndB));
            Assert.Empty(first.Own);
            Assert.Equal(new long[] { 101, 107 }, first.Extra.OrderBy(k => k)); // biên dạng đầu B và góc gấp 2 nằm bên khúc phải
            foreach (MoldingPart part in MoldingEditRules.PartsOf(a, nowLeft, false).Where(p => p.Role != "eb"))
            {
                Assert.True(MoldingEditRules.Same(part, left.Single(l => l.Key == first.Kept[part.Role])), part.Role);
            }

            List<MoldingPartNow> strays = places.Where(p => p.Role == "t" || MoldingRoles.IsRib(p.Role)).Select((p, i) => new MoldingPartNow(200 + i, Cut(p, 1200, null), false))
                .Concat(left.Where(l => first.Extra.Contains(l.Key))).ToList();
            List<BulgePoint> nowRight = Line(1200, 2620, 2394, 2620);
            MoldingEdit second = Read(m, nowRight, new List<MoldingPartNow>(), "TRIM", strays);
            CeilingMolding b = After(m, second);
            Assert.Equal((MoldingEnds.Open, MoldingEnds.Cut), (b.Run!.EndA, b.Run.EndB));
            Assert.Equal(new[] { 0.0, 200, 1200 }, b.Run.Stations.Select(s => Math.Round(s, 6)));
            Assert.Equal(strays.Select(s => s.Key).OrderBy(k => k), second.Kept.Values.OrderBy(k => k)); // nhận đủ khúc lẻ, biên dạng và góc gấp
            AssertBottom(b, nowRight);
            Assert.Equal(new[] { "ea" }, MoldingEditRules.PartsOf(b, nowRight, false).Select(p => p.Role).Except(second.Kept.Keys)); // chỉ phải vẽ thêm nét đứng ở chỗ cắt

            static List<BulgePoint> Cut(MoldingPart part, double? from, double? to) => part.Role != "t" && !MoldingRoles.IsRib(part.Role) ? part.Shape.ToList()
                : new List<BulgePoint> { new BulgePoint(new Vector2(from ?? part.Shape[0].Point.X, part.Shape[0].Point.Y), 0), new BulgePoint(new Vector2(to ?? part.Shape[1].Point.X, part.Shape[1].Point.Y), 0) };
        }

        [Fact]
        public void A_Line_Erased_Or_Moved_Alone_Is_Not_Drawn_Again()
        {
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            List<MoldingPartNow> parts = Now(m);
            Assert.True(Read(m, Bottom(m), parts).IsQuiet(Array.Empty<string>())); // đổi màu, layer

            parts[1] = new MoldingPartNow(parts[1].Key, null, true);
            parts[3] = new MoldingPartNow(parts[3].Key, Moved(parts[3].Shape!, new PlanarMap(Vector2.Zero, new Vector2(0, -20), 0)), false);
            MoldingEdit edit = Read(m, Bottom(m), parts, "MOVE");
            Assert.Equal(new[] { "h0", "kb" }, edit.Gone.OrderBy(r => r));
            Assert.Equal(new[] { parts[3].Key }, edit.Own);
            Assert.Null(edit.Run);

            // Lần sau dời cả dải: hai vai đó vẫn bỏ trống.
            var map = new PlanarMap(Vector2.Zero, new Vector2(0, 400), 0);
            List<MoldingPartNow> rest = parts.Where((p, i) => i != 1 && i != 3).Select(p => new MoldingPartNow(p.Key, Moved(p.Shape!, map), p.Closed)).ToList();
            edit = Read(m, Moved(Bottom(m), map), rest, "MOVE", gone: new[] { "h0", "kb" });
            Assert.Equal(new[] { "h0", "kb" }, edit.Gone.OrderBy(r => r));
            Assert.Equal(6, edit.Kept.Count);
            Assert.Empty(edit.Own);
        }

        [Fact]
        public void Reversed_Bottom_Line_Is_The_Same_Molding_Read_From_The_Other_End()
        {
            CeilingMolding m = Run(0, 1000, 1500, 2400);
            m.Run!.EndA = MoldingEnds.Seen;
            List<BulgePoint> now = Enumerable.Reverse(Bottom(m)).ToList();
            List<MoldingPartNow> parts = Now(m);
            MoldingEdit edit = Read(m, now, parts, "REVERSE");
            CeilingMolding after = After(m, edit);
            Assert.Equal(new[] { 0.0, -900, -1400, -2400 }, after.Run!.Stations.Select(s => Math.Round(s, 6)));
            Assert.Equal((MoldingEnds.Cut, MoldingEnds.Seen), (after.Run.EndA, after.Run.EndB));
            AssertStill(after, edit, now, parts);
        }

        [Fact]
        public void Bent_Bottom_Line_Is_No_Longer_A_Molding()
        {
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            List<BulgePoint> bent = Bottom(m);
            bent.Insert(1, new BulgePoint(new Vector2(1200, 2500), 0));
            MoldingEdit edit = Read(m, bent, Now(m), "GRIP_STRETCH");
            Assert.True(edit.Lost);
            Assert.False(edit.IsQuiet(Array.Empty<string>()));

            // Uốn cong tại chỗ (grip giữa cạnh → Convert to Arc): hai đỉnh, không gãy, nhưng không còn thẳng.
            List<BulgePoint> curved = Bottom(m);
            curved[0] = new BulgePoint(curved[0].Point, 0.2);
            Assert.True(Read(m, curved, Now(m), "GRIP_STRETCH").Lost);

            // Thêm đỉnh mà vẫn thẳng: vẫn là chỉ.
            bent[1] = new BulgePoint(new Vector2(1200, 2620), 0);
            edit = Read(m, bent, Now(m), "PEDIT");
            Assert.False(edit.Lost);
            Assert.True(edit.IsQuiet(Array.Empty<string>()));
        }

        [Theory]
        [InlineData("xoay90")]
        [InlineData("latngang")]
        [InlineData("latxien")]
        public void Seen_Lines_Stay_Hidden_Behind_A_Turned_Molding(string name)
        {
            PlanarMap map = Map(name);
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            CeilingMolding turned = After(m, Read(m, Moved(Bottom(m), map), Now(m, map), "ROTATE"));
            MoldingCover cover = MoldingRunRules.Cover(turned)!.Value;
            Vector2? cut = MoldingRunRules.TrimEnd(cover, map.Apply(new Vector2(1000, 2700)), map.Apply(new Vector2(1000, 1500)));
            Assert.True(cut!.Value.IsEqualTo(map.Apply(new Vector2(1000, 2620)), 1e-3));
            Assert.Null(MoldingRunRules.TrimEnd(cover, map.Apply(new Vector2(2600, 2700)), map.Apply(new Vector2(2600, 1500)))); // ngoài dải
        }

        [Fact]
        public void Only_A_Moved_Or_Resized_Molding_Looks_For_Lines_Behind_It_Again()
        {
            CeilingMolding m = Run(0, 1000, 1400, 2400);
            CeilingMolding ends = m.Clone();
            ends.Run!.EndA = MoldingEnds.Open;
            ends.Run.Faces = new List<int> { 1, -1 };
            Assert.True(MoldingRunRules.SameCover(m, ends)); // kiểu đầu, góc gấp: chỗ che như cũ

            CeilingMolding taller = m.Clone();
            taller.Height += 1;
            Assert.False(MoldingRunRules.SameCover(m, taller));
            foreach (string name in new[] { "doi", "xoay30", "latngang", "phong" })
            {
                CeilingMolding moved = After(m, Read(m, Moved(Bottom(m), Map(name)), Now(m, Map(name)), name == "phong" ? "SCALE" : name == "latngang" ? "MIRROR" : "MOVE"));
                Assert.False(MoldingRunRules.SameCover(m, moved));
                Assert.True(MoldingRunRules.SameCover(moved, moved.Clone()));
            }

            Assert.False(MoldingRunRules.SameCover(m, null));
        }

        [Fact]
        public void Turn_Is_Saved_Only_When_There_Is_One()
        {
            CeilingMolding m = Run(0, 2400);
            DataEnvelope flat = MoldingStorage.Serializer.Wrap(m);
            Assert.DoesNotContain("\"turn\"", flat.Payload);
            m.Run!.Turn = 0.25;
            Assert.Equal(0.25, MoldingStorage.Serializer.Unwrap(MoldingStorage.Serializer.Wrap(m)).Run!.Turn);
            Assert.Equal(0.25, m.Run.Clone().Turn);
        }

        [Fact]
        public void Skirting_On_A_Section_Scales_With_The_Picture()
        {
            CeilingMolding m = Run(0, 2400);
            m.Place = MoldingPlaces.Floor;
            PlanarMap map = Map("phong");
            List<BulgePoint> now = Moved(Bottom(m), map);
            List<MoldingPartNow> parts = Now(m, map);
            MoldingEdit edit = Read(m, now, parts, "SCALE");
            CeilingMolding after = After(m, edit);
            AssertStill(after, edit, now, parts);
            Assert.Equal(120, after.Height, 6);
        }
    }
}
