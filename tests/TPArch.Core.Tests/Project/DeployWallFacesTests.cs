using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Ảnh thử 27/11: nét đứt bao phòng cách đều mặt ngoài từng tường; mặt cắt có nét thấy của tường không bị cắt.</summary>
    public class DeployWallFacesTests
    {
        private static Wall MakeWall(double x0, double y0, double x1, double y1, double thickness)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.BaseElevation = 0;
            wall.Height = 3300;
            return wall;
        }

        private static readonly List<Vector2> Room = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) };

        /// <summary>Dưới: tường 200 + vữa ngoài 15; phải: tường 100; trên: không tường; trái: tường 300.</summary>
        private static List<Wall> Walls()
        {
            Wall bottom = MakeWall(-300, -100, 4100, -100, 200);
            bottom.Finishes.Right = new WallFinish(FinishType.Outer, 15, true, 0); // đường vẽ chiều +x → bên phải = ngoài phòng
            return new List<Wall> { bottom, MakeWall(4050, -200, 4050, 3000, 100), MakeWall(-150, -200, -150, 3000, 300) };
        }

        [Fact]
        public void Each_Edge_Reaches_Its_Own_Wall_Outer_Finish()
        {
            List<double> margins = new DeployWallFaces(Walls()).Margins(Room);
            Assert.Equal(215, margins[0], 6);
            Assert.Equal(100, margins[1], 6);
            Assert.Equal(0, margins[2], 6);
            Assert.Equal(300, margins[3], 6);
        }

        [Fact]
        public void Boundary_Is_Evenly_Offset_From_Each_Wall()
        {
            List<Vector2> outline = DeployMarkupRules.BoundaryOutline(Room, 600, 100, new DeployWallFaces(Walls()));
            Assert.Equal(-315, outline.Min(p => p.Y), 6);
            Assert.Equal(4200, outline.Max(p => p.X), 6);
            Assert.Equal(3100, outline.Max(p => p.Y), 6);
            Assert.Equal(-400, outline.Min(p => p.X), 6);

            List<Vector2> legacy = DeployMarkupRules.BoundaryOutline(Room, 600, 100); // không có mặt tường → như cũ: mọi cạnh 700
            Assert.Equal(-700, legacy.Min(p => p.Y), 6);
        }

        [Fact]
        public void Faces_In_Another_Coordinate_System_Give_Same_Margins()
        {
            var shift = new Vector2(10000, 5000);
            List<Vector2> local = Room.Select(p => p - shift).ToList();
            List<double> margins = new DeployWallFaces(Walls(), p => p + shift).Margins(local);
            Assert.Equal(215, margins[0], 6);
            Assert.Equal(300, margins[3], 6);
        }

        [Fact]
        public void Collinear_Edges_With_Different_Walls_Make_A_Step()
        {
            var ccw = new List<Vector2> { new Vector2(0, 0), new Vector2(2000, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) };
            List<Vector2> outline = DeployMarkupRules.OffsetEdges(ccw, new List<double> { 100, 300, 0, 0, 0 });
            Assert.Contains(outline, p => p.DistanceTo(new Vector2(2000, -100)) < 1e-6);
            Assert.Contains(outline, p => p.DistanceTo(new Vector2(2000, -300)) < 1e-6);
        }

        private static List<Vector2> Box(double x0, double y0, double x1, double y1) =>
            new List<Vector2> { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) };

        /// <summary>Khoảng cách nhỏ nhất từ điểm tới các cạnh của đa giác kín.</summary>
        private static double Clearance(IReadOnlyList<Vector2> polygon, Vector2 p) =>
            Enumerable.Range(0, polygon.Count).Min(i => new Segment2(polygon[i], polygon[(i + 1) % polygon.Count]).DistanceTo(p));

        [Fact]
        public void Edge_Along_A_Column_Reaches_The_Column_Far_Face()
        {
            // Cạnh trên không có tường nhưng giáp cột 400 × 300 (chạm cạnh phòng) → nới tới mặt xa của cột.
            var faces = new DeployWallFaces(Walls(), null, new[] { Box(1000, 3000, 1400, 3300) });
            Assert.Equal(300, faces.Margins(Room)[2], 6);
            Assert.Equal(215, faces.Margins(Room)[0], 6); // cạnh khác không đổi
        }

        [Fact]
        public void Column_Inside_The_Wall_Pushes_The_Edge_But_Neighbour_Column_Does_Not()
        {
            // Cạnh trái: tường 300 (mặt ngoài x = −300). Cột lấn vào thân tường, nhô ra ngoài tới x = −450 → cạnh nới 450.
            var embedded = new DeployWallFaces(Walls(), null, new[] { Box(-450, 1000, -100, 1400) });
            Assert.Equal(450, embedded.Margins(Room)[3], 6);

            // Cột chỉ áp sát mặt NGOÀI tường (của phòng bên kia) → không tính; cột nhô chưa tới 10 mm → không tính; cột nằm hẳn trong phòng → không tính.
            var others = new DeployWallFaces(Walls(), null, new[] { Box(-700, 1000, -300, 1400), Box(-305, 2000, -100, 2400), Box(200, 200, 600, 600) });
            Assert.Equal(300, others.Margins(Room)[3], 6);
        }

        [Fact]
        public void Corner_Column_Notch_Gives_A_Clean_Corner()
        {
            // Cột 600 × 600 ở góc dưới trái nhô vào phòng 300: hai cạnh phòng chạy dọc mặt cột không có tường — trước 06/12 nới 0 → đường bao khoét một ô vào góc nhà.
            var room = new List<Vector2>
            {
                new Vector2(300, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000), new Vector2(0, 300), new Vector2(300, 300),
            };
            var walls = new List<Wall> { MakeWall(-300, -150, 4000, -150, 300), MakeWall(4050, -300, 4050, 3000, 100), MakeWall(-150, -300, -150, 3000, 300) };
            var faces = new DeployWallFaces(walls, null, new[] { Box(-300, -300, 300, 300) });

            List<Vector2> outline = DeployMarkupRules.BoundaryOutline(room, 300, 100, faces);
            Assert.Equal(4, outline.Count);
            Assert.Contains(outline, p => p.DistanceTo(new Vector2(-400, -400)) < 1e-6);
        }

        [Fact]
        public void Outside_Corner_Column_Bigger_Than_The_Walls_Is_Wrapped_By_Whole_Edges()
        {
            // Cột 500 × 500 ở góc ngoài dưới trái, chỉ chạm ĐỈNH phòng, nhô khỏi mặt ngoài tường dưới (−215) và tường trái (−300) → không phủ bề dài cạnh nào; đường bao vẫn
            // phải bao trọn cột, cách 100, bằng cách dời CẢ cạnh (tứ giác, không bướu).
            List<Vector2> column = Box(-500, -500, 0, 0);
            var faces = new DeployWallFaces(Walls(), null, new[] { column });
            Assert.Equal(215, faces.Margins(Room)[0], 6);
            Assert.Single(faces.AdjacentBlocks(Room));

            List<Vector2> outline = DeployMarkupRules.BoundaryOutline(Room, 600, 100, faces);
            Assert.Equal(4, outline.Count);
            Assert.Equal(-600, outline.Min(p => p.X), 6);
            Assert.Equal(-600, outline.Min(p => p.Y), 6);
            Assert.Equal(4200, outline.Max(p => p.X), 6); // cạnh không giáp cột giữ nguyên
            Assert.Equal(3100, outline.Max(p => p.Y), 6);
        }

        [Fact]
        public void Cover_Leaves_Outline_Alone_When_Blocks_Are_Already_Inside()
        {
            var outline = new List<Vector2> { new Vector2(-400, -315), new Vector2(4200, -315), new Vector2(4200, 3100), new Vector2(-400, 3100) };
            List<Vector2> same = DeployMarkupRules.Cover(outline, new[] { Box(-300, 1000, 0, 1400), Box(-305, 2000, 0, 2400) }, 100); // nhô 5 mm: dưới BlockStep
            Assert.Equal(outline, same);

            // Hệ toạ độ khác (dời + xoay 90°): khối giáp phòng trả về đúng toạ độ của phòng.
            Vector2 To(Vector2 p) => new Vector2(-p.Y + 7000, p.X - 2000);
            var turned = new DeployWallFaces(new List<Wall>(), To, new[] { Box(1000, 3000, 1400, 3300).Select(To).ToList() });
            List<Vector2> back = Assert.Single(turned.AdjacentBlocks(Room));
            Assert.Equal(1000, back.Min(p => p.X), 6);
            Assert.Equal(3300, back.Max(p => p.Y), 6);
        }

        [Theory]
        [InlineData(0, -300)] // cột chỉ nhô vào phòng
        [InlineData(-100, -300)] // cột lấn nửa thân tường
        [InlineData(-200, -300)] // mặt ngoài cột phẳng mặt ngoài tường — trước khi bỏ nếp gập: viền đi tới rồi quay lại trên cùng một đường
        [InlineData(-300, -400)] // cột nhô ra ngoài tường 100 → cả cạnh dưới dời ra
        public void Column_Poking_Into_The_Room_Mid_Wall_Leaves_No_Fold(double columnOuter, double expectedBottom)
        {
            var room = new List<Vector2>
            {
                new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 100), new Vector2(1400, 100), new Vector2(1400, 0), new Vector2(4000, 0),
                new Vector2(4000, 3000), new Vector2(0, 3000),
            };
            var walls = new List<Wall> { MakeWall(-300, -100, 4100, -100, 200), MakeWall(4050, -200, 4050, 3000, 100), MakeWall(-150, -200, -150, 3000, 300) };
            List<Vector2> column = Box(1000, columnOuter, 1400, 100);

            List<Vector2> outline = DeployMarkupRules.BoundaryOutline(room, 300, 100, new DeployWallFaces(walls, null, new[] { column }));
            Assert.Equal(4, outline.Count);
            Assert.Equal(expectedBottom, outline.Min(p => p.Y), 6);
            Assert.Equal(-400, outline.Min(p => p.X), 6);
            Assert.Equal(4200, outline.Max(p => p.X), 6);
            Assert.Equal(3100, outline.Max(p => p.Y), 6);
        }

        [Fact]
        public void Free_Wall_Uses_Its_Real_Face_But_Never_Drags_The_Border_Along_Its_Length()
        {
            // Tường vùng tự do chạy dài qua nhiều phòng (mặt tiền vát): mặt ngoài theo hình thật (250, không phải bề dày trung bình 200) nhưng chỉ trong bề dài cạnh phòng —
            // viền KHÔNG chạy theo hết chiều dài tường (đầu tường ở x = 12000).
            Wall facade = MakeWall(-300, -100, 12000, -100, 200);
            facade.NoJoin = true;
            facade.Outline = new List<WallVertex> { new WallVertex(-300, -250), new WallVertex(12000, -250), new WallVertex(12000, 0), new WallVertex(-300, 0) };
            // Tường vùng tự do vuông góc, đầu tường áp cạnh trên (không song song cạnh) → không nới cạnh trên theo chiều dài tường.
            Wall fin = MakeWall(1100, 3000, 1100, 6000, 200);
            fin.Outline = Box(1000, 3000, 1200, 6000).Select(p => new WallVertex(p.X, p.Y)).ToList();
            var faces = new DeployWallFaces(new List<Wall> { facade, fin, MakeWall(4050, -200, 4050, 3000, 100), MakeWall(-150, -200, -150, 3000, 300) });

            Assert.Equal(250, faces.Margins(Room)[0], 6);
            Assert.Equal(0, faces.Margins(Room)[2], 6);
            Assert.Empty(faces.AdjacentBlocks(Room));
            List<Vector2> outline = DeployMarkupRules.BoundaryOutline(Room, 300, 100, faces);
            Assert.Equal(4200, outline.Max(p => p.X), 6);
            Assert.Equal(3100, outline.Max(p => p.Y), 6);
            Assert.Equal(-350, outline.Min(p => p.Y), 6);
        }

        [Fact]
        public void Neighbour_Column_Behind_A_Thick_Finish_And_Oversized_Blocks_Are_Ignored()
        {
            // Tường dưới lõi 200 + hoàn thiện ngoài 40: cột phòng bên kia áp mặt LÕI (y = −200) không lấn thân tường → không tính.
            Wall bottom = MakeWall(-300, -100, 4100, -100, 200);
            bottom.Finishes.Right = new WallFinish(FinishType.Outer, 40, true, 0);
            var walls = new List<Wall> { bottom, MakeWall(4050, -200, 4050, 3000, 100), MakeWall(-150, -200, -150, 3000, 300) };
            Assert.Equal(240, new DeployWallFaces(walls, null, new[] { Box(1000, -600, 1400, -200) }).Margins(Room)[0], 6);

            // Khối chạm cạnh trên nhưng sâu 2000 (quá MaxBlockDepth): không phải cột giáp phòng → cạnh không nới, bảo đảm cuối cũng không kéo viền theo.
            var deep = new DeployWallFaces(walls, null, new[] { Box(1000, 3000, 1400, 5000) });
            Assert.Equal(0, deep.Margins(Room)[2], 6);
            Assert.Equal(3100, DeployMarkupRules.BoundaryOutline(Room, 300, 100, deep).Max(p => p.Y), 6);
        }

        [Fact]
        public void Tidy_Removes_A_Zero_Width_Fold()
        {
            var folded = new List<Vector2>
            {
                new Vector2(-400, -300), new Vector2(1500, -300), new Vector2(900, -300), new Vector2(4200, -300), new Vector2(4200, 3100), new Vector2(-400, 3100),
            };
            Assert.Equal(4, DeployMarkupRules.Tidy(folded).Count);
        }

        [Fact]
        public void Slanted_Wall_Meeting_A_Corner_Column_Keeps_One_Straight_Line()
        {
            // Ảnh thử 06/12 (KIMTON_T3, phòng P4 — số đo thật): tường trái xiên 3,9° dừng ở cột góc 200 × 600; cạnh phòng dài 250 chạy dọc mặt cột, không có tường → nét đứt
            // bẻ vào 200 mm, cắt ngang cột. Phải: MỘT nét thẳng song song tường xiên chạy tới đáy, cột + tường vùng tự do ngoài cột nằm gọn bên trong.
            var room = new List<Vector2>
            {
                new Vector2(-19061.011, -17800.585), new Vector2(-17900.392, -17800.548), new Vector2(-17900.392, -14200), new Vector2(-18841.360, -14200),
                new Vector2(-19068.965, -17550),
            };
            Wall slanted = MakeWall(-19259.235, -17400, -18620.581, -8000, 200);
            slanted.Justification = WallJustification.Left;
            Wall rightTop = MakeWall(-17900.392, -17800.018, -17900.392, -14200, 100);
            rightTop.Path.Add(new WallVertex(-18941.59, -14200));
            rightTop.Justification = WallJustification.Left;
            Wall Free(double thickness, params double[] xy)
            {
                Wall wall = MakeWall(xy[0], xy[1], xy[2], xy[3], thickness);
                wall.NoJoin = true;
                wall.Outline = Enumerable.Range(2, (xy.Length / 2) - 2).Select(i => new WallVertex(xy[2 * i], xy[(2 * i) + 1])).ToList();
                return wall;
            }

            var walls = new List<Wall>
            {
                slanted, rightTop, MakeWall(-19061.009, -17900, -13400.049, -17900.093, 200), MakeWall(-19061.011, -17675, -18961.008, -17675, 250),
                Free(15, -19287.358, -18000.859, -19256.745, -17550.29, -19300, -18000, -19261.011, -17800, -19261.011, -17550, -19269.426, -17550),
                Free(19.1, -19281.219, -18003.661, -19242.23, -17803.661, -19300, -18000, -19261.011, -18000, -19261.011, -17800),
                Free(4.2, -19265.218, -17550, -19265.218, -17426.14, -19261.011, -17550, -19261.011, -17426.14, -19269.426, -17550),
            };
            List<Vector2> column = Box(-19261.011, -18000, -19061.011, -17400);

            List<Vector2> before = DeployMarkupRules.BoundaryOutline(room, 250, 100, new DeployWallFaces(walls));
            Assert.False(TPArch.Core.Geometry.PolygonClip.Contains(before, new Vector2(-19261.011, -17800))); // tái hiện lỗi: không tính cột → nét đứt bẻ vào 200, cột nằm ngoài

            List<Vector2> outline = DeployMarkupRules.BoundaryOutline(room, 250, 100, new DeployWallFaces(walls, null, new[] { column }));
            Assert.Equal(4, outline.Count); // tứ giác sạch điểm: không bậc ở chỗ cột
            foreach (Vector2 corner in column.Concat(new[] { new Vector2(-19300, -18000), new Vector2(-19269.426, -17550) }))
            {
                Assert.True(TPArch.Core.Geometry.PolygonClip.Contains(outline, corner));
                // Góc cột nhô khỏi mặt ngoài tường xiên 1,8 mm (dưới DeployWallFaces.BlockStep) không đẩy cả nét ra — vẫn nằm gọn trong "Cách tường".
                Assert.True(Clearance(outline, corner) >= 100 - DeployWallFaces.BlockStep, $"{corner.X}; {corner.Y}: {Clearance(outline, corner)}");
            }

            // Cạnh trái song song tường xiên, cách mặt ngoài tường đúng 100.
            Vector2 wallDir = (new Vector2(-18620.581, -8000) - new Vector2(-19259.235, -17400)).Normalized();
            Vector2 lowLeft = outline.OrderBy(p => p.X + p.Y).First();
            Vector2 upLeft = outline.Where(p => p.Y > -15000).OrderBy(p => p.X).First();
            Assert.True(System.Math.Abs((upLeft - lowLeft).Normalized().Cross(wallDir)) < 1e-6);
            Assert.Equal(100, System.Math.Abs((lowLeft - new Vector2(-19259.235, -17400)).Cross(wallDir)), 0);
        }

        [Fact]
        public void Deploy_Input_Counts_Model_Columns_But_Not_Partner_Columns()
        {
            var room = new Room { Id = "r1", Number = "P1", Name = "WC", CeilingHeight = 2800 };
            room.Boundary = Room.Select(p => new RoomVertex(p.X, p.Y)).ToList();
            var input = new RoomDeployInput
            {
                Room = room,
                Walls = Walls(),
                Solids = new List<SectionSolid>
                {
                    new SectionSolid(SolidKinds.Column, Box(1000, 3000, 1400, 3300), 0, 3300).From(SolidKinds.Column, "c1"),
                    new SectionSolid(SolidKinds.Column, Box(2000, 3000, 2400, 3500), 2000, 3300).From(SolidKinds.Column, "cao"), // không cắt qua mặt bằng (đáy trên 1 m)
                    new SectionSolid(SolidKinds.Column, Box(3000, 3000, 3400, 3600), 0, 3300).From(SolidKinds.Column, RoomDeployRules.PartnerColumnPrefix + "0"),
                    new SectionSolid(SolidKinds.Beam, Box(0, 3000, 4000, 3900), 0, 3300).From(SolidKinds.Beam, "d1"),
                },
            };

            Assert.Equal(300, RoomDeployRules.WallFaces(input).Margins(Room)[2], 6);
        }

        [Fact]
        public void Section_Span_Is_Room_Part_On_Cut_Line_Not_Whole_Room()
        {
            // Ảnh thử 28/11 ("phần bị thừa so với trích đoạn mb"): phòng chữ L — đường cắt y = 4500 chỉ qua nhánh trái (x 0…2000); bề ngang mặt cắt là nhánh đó, không cả phòng 4000.
            var room = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(2000, 3000), new Vector2(2000, 6000), new Vector2(0, 6000) };

            (double lo, double hi) = RoomDeployRules.SectionSpan(room, new Vector2(1000, 4500), new Vector2(1, 0), new Vector2(0, 1));
            Assert.Equal(-1000, lo, 6);
            Assert.Equal(1000, hi, 6);

            (double lo2, double hi2) = RoomDeployRules.SectionSpan(room, new Vector2(1000, 1500), new Vector2(1, 0), new Vector2(0, 1)); // qua cả hai nhánh → cả bề ngang
            Assert.Equal(-1000, lo2, 6);
            Assert.Equal(3000, hi2, 6);
        }

        [Fact]
        public void Seen_Edge_Only_Where_First_Visible_Face_Steps()
        {
            // Ảnh thử 28/11 ("nét này đúng không"): phòng chữ L nhìn vào góc thụt — (trạm, chiều sâu). Phần gần: mặt tường ở chiều sâu 1000 (trạm 0…2300); phần xa: 3000.
            // Tường dọc góc thụt (trạm 2100…2300, sâu 1000…3000): mép 2300 = góc phòng (thấy); mép 2100 nằm sau mặt tường gần (không thấy).
            var room = new List<Vector2> { new Vector2(0, -10), new Vector2(0, 1000), new Vector2(2300, 1000), new Vector2(2300, 3000), new Vector2(5000, 3000), new Vector2(5000, -10) };
            var near = new List<Vector2> { new Vector2(0, 1000), new Vector2(2300, 1000), new Vector2(2300, 1200), new Vector2(0, 1200) };
            var side = new List<Vector2> { new Vector2(2100, 1000), new Vector2(2300, 1000), new Vector2(2300, 3000), new Vector2(2100, 3000) };
            var outlines = new List<IReadOnlyList<Vector2>> { room, near, side };

            Assert.True(RoomDeployRules.SeenEdge(outlines, 2300));
            Assert.False(RoomDeployRules.SeenEdge(outlines, 2100));
            Assert.False(RoomDeployRules.SeenEdge(outlines, 1000)); // giữa mặt tường liền
        }

        [Fact]
        public void Section_Shows_Uncut_Wall_In_Front_As_Visible_Edges()
        {
            var room = new Room { Id = "r1", Number = "P1", Name = "WC", CeilingHeight = 2800 };
            room.Boundary = Room.Select(p => new RoomVertex(p.X, p.Y)).ToList();
            var walls = new List<Wall>
            {
                MakeWall(-100, -100, 4100, -100, 200), MakeWall(4100, -100, 4100, 3100, 200), MakeWall(-100, 3100, 4100, 3100, 200), MakeWall(-100, 3100, -100, -100, 200),
            };
            Wall stub = MakeWall(3000, 3000, 3000, 2200, 100); // tường ngắn cạnh cửa, vuông góc tường trên, không chạm đường cắt giữa phòng
            walls.Add(stub);
            var input = new RoomDeployInput
            {
                Room = room,
                Walls = walls,
                Solids = walls.SelectMany(SectionSolids.FromWall).ToList(),
                Openings = RoomDeployRules.Openings(room, walls),
                UpperLevelElevation = 3300,
                WallMargin = 200,
            };

            List<RoomViewDrawing> sections = RoomDeployRules.Build(input, new RoomDeploy { AutoScale = false }).Views
                .Where(v => v.Kind == RoomViewDrawing.ElevationKind).ToList();
            List<DeployLine> seen = sections.SelectMany(v => v.Lines).Where(l => l.Kind == DeployStroke.Visible && l.Source.Id == stub.Id).ToList();
            Assert.NotEmpty(seen);
            Assert.All(seen, l => Assert.Equal(l.Line.Start.X, l.Line.End.X, 6)); // mép đứng
            Assert.DoesNotContain(sections.SelectMany(v => v.Lines), l => l.Kind == DeployStroke.Visible && l.Source.Id == walls[0].Id); // tường đối diện chạy hết bề rộng: không mép
        }
    }
}
