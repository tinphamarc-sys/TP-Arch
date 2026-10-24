using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Dim tự động + tag (R6b, spec docs/specs/project/annotations.md).</summary>
    public class AnnotationTests
    {
        private const double Text = 250;

        /// <summary>Lưới 1–2 (x 0 / 6000) × A–B (y 0 / 4000), gốc 0.</summary>
        private static AxisGrid Grid()
        {
            AxisGrid grid = AxisGrid.Default();
            grid.Vertical = GridSpacing.ToAxes(new[] { 6000.0 }, GridNames.Numbers(2));
            grid.Horizontal = GridSpacing.ToAxes(new[] { 4000.0 }, GridNames.Letters(2));
            return grid;
        }

        /// <summary>Tường kín theo tim lưới, dày 200 (tim), cửa đi 900 ở giữa cạnh dưới.</summary>
        private static Wall Box()
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0), new WallVertex(6000, 4000), new WallVertex(0, 4000) };
            wall.Closed = true;
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            WallOpening door = WallOpening.CreateNew();
            door.Station = 3000;
            door.Width = 900;
            door.Height = 2100;
            wall.Openings.Add(door);
            return wall;
        }

        [Fact]
        public void Bottom_Side_Has_Detail_Axis_And_Overall_Chains_Outside_The_Grid()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), 300, Text, DimSides.Bottom);

            Assert.Equal(3, chains.Count);
            DimChain detail = chains.Single(c => c.Layer == 1);
            Assert.Equal(new[] { -100.0, 2550, 3450, 6100 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
            Assert.Equal(new[] { 0.0, 6000 }, chains.Single(c => c.Layer == 2).Stations.ToArray());
            Assert.Equal(new[] { -100.0, 6100 }, chains.Single(c => c.Layer == 3).Stations.Select(v => Math.Round(v, 6)).ToArray());

            (Vector2 gmin, _) = ViewRules.GridBounds(Grid(), 300);
            Assert.True(detail.Horizontal);
            Assert.Equal(gmin.Y - 500, detail.Line, 6);
            Assert.Equal(gmin.Y - 1250, chains.Single(c => c.Layer == 2).Line, 6);
            Assert.Equal(gmin.Y - 2000, chains.Single(c => c.Layer == 3).Line, 6);
            Assert.Equal(1, detail.Toward);
        }

        [Fact]
        public void Left_Side_Without_Openings_Skips_Detail_Chain_Same_As_Overall()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), 300, Text, DimSides.Left);

            Assert.Equal(new[] { 2, 3 }, chains.Select(c => c.Layer).ToArray());
            DimChain axes = chains[0];
            Assert.False(axes.Horizontal);
            Assert.Equal(new[] { 0.0, 4000 }, axes.Stations.ToArray());
            Assert.Equal(new[] { -100.0, 4100 }, chains[1].Stations.Select(v => Math.Round(v, 6)).ToArray());

            // Chuỗi còn lại xếp sát vào: trục ở vị trí lớp 1, tổng ở vị trí lớp 2.
            (Vector2 gmin, _) = ViewRules.GridBounds(Grid(), 300);
            Assert.Equal(gmin.X - 500, axes.Line, 6);
            Assert.Equal(gmin.X - 1250, chains[1].Line, 6);

            // Dưới có cửa: 3 chuỗi; trên, trái, phải không có lỗ mở: 2 chuỗi.
            Assert.Equal(3 + 2 + 2 + 2, AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), 300, Text, DimSides.All).Count);
        }

        [Fact]
        public void Without_Walls_Two_Axes_Give_Only_Axis_Chain()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), new List<SectionSolid>(), 300, Text, DimSides.Bottom);

            DimChain axes = Assert.Single(chains); // tổng trục đầu → cuối trùng chuỗi trục
            Assert.Equal(2, axes.Layer);
        }

        [Fact]
        public void Without_Walls_Three_Axes_Give_Axis_And_Overall_Chains()
        {
            AxisGrid grid = Grid();
            grid.Vertical = GridSpacing.ToAxes(new[] { 3000.0, 3000 }, GridNames.Numbers(3));
            List<DimChain> chains = AnnotationRules.DimChains(grid, new List<SectionSolid>(), 300, Text, DimSides.Bottom);

            Assert.Equal(new[] { 2, 3 }, chains.Select(c => c.Layer).ToArray());
            Assert.Equal(new[] { 0.0, 6000 }, chains[1].Stations.ToArray());
        }

        /// <summary>
        /// Ca thử của người dùng 24/10: nhà 3 nhịp 3600 × 4500, tường 80 kín theo tim + 2 tường trong đâm vào (chữ T), cửa chỉ ở tường trong.
        /// Trước: lớp chi tiết "40 3600 3600 3600 40" lặp lại lớp trục. Sau: mỗi phía chỉ trục + tổng.
        /// </summary>
        [Fact]
        public void User_Case_Three_Bays_No_Facade_Openings_Has_Axis_And_Overall_Only()
        {
            AxisGrid grid = Grid();
            grid.Vertical = GridSpacing.ToAxes(new[] { 3600.0, 3600, 3600 }, GridNames.Numbers(4));
            grid.Horizontal = GridSpacing.ToAxes(new[] { 4500.0 }, GridNames.Letters(2));
            var solids = new List<SectionSolid>();
            solids.AddRange(SectionSolids.FromWall(OpenWall(80, true, (0, 0), (10800, 0), (10800, 4500), (0, 4500))));
            solids.AddRange(SectionSolids.FromWall(OpenWall(80, false, (3600, 0), (3600, 4500))));
            solids.AddRange(SectionSolids.FromWall(OpenWall(80, false, (7200, 0), (7200, 4500))));

            List<DimChain> chains = AnnotationRules.DimChains(grid, solids, 300, Text, DimSides.All);

            Assert.Equal(8, chains.Count);
            DimChain[] top = chains.Where(c => c.Side == DimSides.Top).ToArray();
            Assert.Equal(new[] { 0.0, 3600, 7200, 10800 }, top[0].Stations.ToArray());
            Assert.Equal(new[] { -40.0, 10840 }, top[1].Stations.Select(v => Math.Round(v, 6)).ToArray());
            Assert.Equal(new[] { -40.0, 4540 }, chains.Where(c => c.Side == DimSides.Right).Last().Stations.Select(v => Math.Round(v, 6)).ToArray());
        }

        [Fact]
        public void Facade_Made_Of_Two_Walls_Has_No_Joint_Station()
        {
            Wall second = OpenWall(80, false, (3600, 0), (10800, 0));
            WallOpening door = WallOpening.CreateNew();
            door.Station = 3600;
            door.Width = 900;
            door.Height = 2100;
            second.Openings.Add(door);
            var solids = SectionSolids.FromWall(OpenWall(80, false, (0, 0), (3600, 0))).Concat(SectionSolids.FromWall(second)).ToList();

            DimChain detail = AnnotationRules.DimChains(Grid(), solids, 300, Text, DimSides.Bottom).Single(c => c.Layer == 1);

            Assert.Equal(new[] { 0.0, 6750, 7650, 10800 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
        }

        [Fact]
        public void Title_Goes_Below_Bottom_Dims()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), 300, Text, DimSides.All);
            (Vector2 gmin, _) = ViewRules.GridBounds(Grid(), 300);
            double reserve = AnnotationRules.BottomReserve(chains, gmin.Y, Text);

            Assert.Equal(2000 + 125, reserve, 6); // đường dim ngoài cùng (lớp 3, 8 × chữ) + đầu đường gióng
            PlanTitleLayout title = ViewRules.PlanTitleLayout(Grid(), 300, Text, "MẶT BẰNG TẦNG 1", "TL 1:50", reserve);
            double lowestDim = chains.Where(c => c.Side == DimSides.Bottom).Min(c => c.Line);
            Assert.True(title.TitleCenter.Y + (title.TitleHeight / 2) <= lowestDim - (3 * Text) + 1e-6);
            Assert.Equal(0, AnnotationRules.BottomReserve(chains.Where(c => c.Side != DimSides.Bottom), gmin.Y, Text));
        }

        // ---------------------------------------------------------------- tag tường v2 (spec tags-v2 T1)

        /// <summary>Nhà ảnh thử 24/10: 3 nhịp 3600 × 4500, tường ngoài kín T100 + 2 tường trong T100 (trục 2, 3).</summary>
        private static List<Wall> ThreeBays()
        {
            return new List<Wall>
            {
                Typed(OpenWall(100, true, (0, 0), (10800, 0), (10800, 4500), (0, 4500)), "T100"),
                Typed(OpenWall(100, false, (3600, 0), (3600, 4500)), "T100"),
                Typed(OpenWall(100, false, (7200, 0), (7200, 4500)), "T100"),
            };
        }

        private static Wall Typed(Wall wall, string code)
        {
            wall.TypeId = code;
            return wall;
        }

        private static string Code(Wall wall) => wall.TypeId ?? string.Empty;

        [Fact]
        public void Compact_Mode_With_One_Type_Gives_Only_Note()
        {
            WallTagResult result = AnnotationRules.WallTags(ThreeBays(), Code, Text, TagModes.Compact);

            Assert.Empty(result.Tags);
            Assert.Equal("Tường không ghi ký hiệu là T100", result.Note);
        }

        [Fact]
        public void Full_Mode_Tags_Each_Continuous_Face_Once()
        {
            WallTagResult result = AnnotationRules.WallTags(ThreeBays(), Code, Text, TagModes.Full);

            Assert.Equal(4 + 2, result.Tags.Count); // 4 mặt ngoài + 2 tường trong (trước: 1 tag mỗi tường)
            Assert.Equal(string.Empty, result.Note);
        }

        [Fact]
        public void User_Photo_Mixed_Types_Compact_Tags_Only_T200()
        {
            // Ảnh thử 24/10: phía trên trục 2–3 là T200 (mặt ngoài nằm trên trục), tường trong trục 2 là T200.
            var walls = new List<Wall>
            {
                Typed(OpenWall(100, false, (3600, 4500), (0, 4500), (0, 0), (10800, 0), (10800, 4500), (7200, 4500)), "T100"),
                Typed(OpenWall(200, false, (3600, 4400), (7200, 4400)), "T200"),
                Typed(OpenWall(200, false, (3600, 0), (3600, 4500)), "T200"),
                Typed(OpenWall(100, false, (7200, 0), (7200, 4500)), "T100"),
            };
            WallTagResult result = AnnotationRules.WallTags(walls, Code, Text, null); // thiếu kiểu ghi = Gọn

            Assert.Equal(new[] { "T200", "T200" }, result.Tags.Select(t => t.Text).ToArray());
            Assert.Equal("T100", result.DominantCode);
        }

        [Fact]
        public void Face_Made_Of_Two_Walls_Gets_One_Tag()
        {
            var walls = new List<Wall>
            {
                Typed(OpenWall(100, false, (0, 0), (3600, 0)), "T100"),
                Typed(OpenWall(100, false, (3600, 0), (10800, 0)), "T100"),
            };

            Assert.Single(AnnotationRules.WallTags(walls, Code, Text, TagModes.Full).Tags);
        }

        [Fact]
        public void Exterior_Wall_Tags_Go_Inside_The_Building()
        {
            WallTagResult result = AnnotationRules.WallTags(ThreeBays(), Code, Text, TagModes.Full);

            // Mọi tag nằm trong khung nhà 0..10800 × 0..4500 (trước: tag phía trên / trái nằm ngoài).
            Assert.All(result.Tags, t => Assert.True(t.At.X > 0 && t.At.X < 10800 && t.At.Y > 0 && t.At.Y < 4500, t.At.ToString()));
            TagPlacement top = result.Tags.Single(t => Math.Abs(t.Rotation) < 1e-9 && t.At.Y > 4000);
            Assert.Equal(4500 - 50 - (Text * 1.4), top.At.Y, 6);
        }

        [Fact]
        public void Free_Standing_Wall_Tag_Stays_Left()
        {
            WallTagResult result = AnnotationRules.WallTags(new List<Wall> { Typed(OpenWall(100, false, (0, 0), (5000, 0)), "T100") }, Code, Text, TagModes.Full);

            Assert.Equal(50 + (Text * 1.4), Assert.Single(result.Tags).At.Y, 6);
        }

        [Fact]
        public void Note_Sits_Under_Scale_Text()
        {
            PlanTitleLayout title = ViewRules.PlanTitleLayout(Grid(), 300, Text, "MẶT BẰNG TẦNG 1", "TL 1:50", 0, "Tường không ghi ký hiệu là T100");

            Assert.Equal("Tường không ghi ký hiệu là T100", title.Note);
            Assert.True(title.NoteCenter.Y < title.ScaleCenter.Y - Text);
            Assert.Equal(title.ScaleCenter.X, title.NoteCenter.X, 6);
        }

        [Fact]
        public void Old_Tag_Set_Without_Mode_Reads_As_Compact()
        {
            AnnotationSet set = AnnotationStorage.TagSets.Unwrap(new TPArch.Core.Persistence.DataEnvelope(AnnotationStorage.TagSetType, 1,
                "{\"id\":\"x\",\"gridHandle\":12,\"sides\":\"BTLR\"}"));

            Assert.Equal(TagModes.Compact, set.TagMode);
        }

        private static Wall OpenWall(double thickness, bool closed, params (double X, double Y)[] points)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = points.Select(p => new WallVertex(p.X, p.Y)).ToList();
            wall.Closed = closed;
            wall.Thickness = thickness;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            return wall;
        }

        [Fact]
        public void Wall_Tag_Sits_In_Longest_Free_Stretch_And_Door_Tag_Opposite_Swing()
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            WallOpening door = WallOpening.CreateNew();
            door.Station = 1000;
            door.Width = 900;
            door.Height = 2100;
            door.Swing = OpeningSwing.Right;
            wall.Openings.Add(door);

            TagPlacement tag = AnnotationRules.WallTag(wall, "T220", Text)!;
            Assert.Equal(3725, tag.At.X, 6);
            Assert.Equal(450, tag.At.Y, 6);
            Assert.True(tag.Boxed);

            TagPlacement doorTag = Assert.Single(AnnotationRules.DoorTags(wall, o => "D1", Text));
            Assert.Equal(1000, doorTag.At.X, 6);
            Assert.Equal(450, doorTag.At.Y, 6);

            door.Swing = OpeningSwing.Left;
            Assert.Equal(-450, AnnotationRules.DoorTags(wall, o => "D1", Text)[0].At.Y, 6);
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(180, 0)]
        [InlineData(90, 90)]
        [InlineData(270, 90)]
        [InlineData(-45, -45)]
        public void Text_Angle_Is_Readable(double degrees, double expected)
        {
            Assert.Equal(expected, AnnotationRules.Readable(degrees * Math.PI / 180) * 180 / Math.PI, 6);
        }
    }
}
