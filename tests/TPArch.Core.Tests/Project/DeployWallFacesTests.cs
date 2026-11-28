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
