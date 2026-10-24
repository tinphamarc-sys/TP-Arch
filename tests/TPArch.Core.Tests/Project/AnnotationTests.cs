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
        public void Bottom_Side_Two_Axes_Has_Detail_And_Axis_Chains_Inside_The_Bubbles()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Text, DimSides.Bottom);

            Assert.Equal(new[] { 1, 2 }, chains.Select(c => c.Layer).ToArray()); // 2 trục: tổng (trục → trục) trùng chuỗi trục → "dim 2 lớp thôi"
            DimChain detail = chains.Single(c => c.Layer == 1);
            // Kiểu VN (ảnh mẫu 24/10): 200 | 2450 | 900 | 2450 | 200 — có bề dày tường đầu hồi ở hai góc.
            Assert.Equal(new[] { -100.0, 100, 2550, 3450, 5900, 6100 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
            Assert.Equal(new[] { 0.0, 6000 }, chains.Single(c => c.Layer == 2).Stations.ToArray());

            // Từ mặt ngoài (−100) ra: 2,5 / 5 × chữ — giữa nhà và bóng trục.
            Assert.True(detail.Horizontal);
            Assert.Equal(-100 - 625, detail.Line, 6);
            Assert.Equal(-100 - 1250, chains.Single(c => c.Layer == 2).Line, 6);
            Assert.Equal(1, detail.Toward);
        }

        [Fact]
        public void Left_Side_Is_Vertical_With_End_Wall_Thickness()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Text, DimSides.Left);

            DimChain detail = chains.Single(c => c.Layer == 1);
            Assert.False(detail.Horizontal);
            Assert.Equal(new[] { -100.0, 100, 3900, 4100 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
            Assert.Equal(new[] { 0.0, 4000 }, chains.Single(c => c.Layer == 2).Stations.ToArray());
            Assert.Equal(4 * 2, AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Text, DimSides.All).Count);
        }

        [Fact]
        public void Three_Axes_Overall_Chain_Is_Axis_To_Axis()
        {
            AxisGrid grid = Grid();
            grid.Vertical = GridSpacing.ToAxes(new[] { 3000.0, 3000 }, GridNames.Numbers(3));
            List<DimChain> chains = AnnotationRules.DimChains(grid, SectionSolids.FromWall(Box()), Text, DimSides.Bottom);

            // Người dùng 24/10: dim ngoài cùng bắt vào trục (không phải mặt ngoài tường).
            Assert.Equal(new[] { 0.0, 6000 }, chains.Single(c => c.Layer == 3).Stations.ToArray());
            Assert.Equal(3, chains.Count);
        }

        [Fact]
        public void Without_Walls_Two_Axes_Give_Only_Axis_Chain()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), new List<SectionSolid>(), Text, DimSides.Bottom);

            DimChain axes = Assert.Single(chains); // tổng trục đầu → cuối trùng chuỗi trục
            Assert.Equal(2, axes.Layer);
        }

        [Fact]
        public void Without_Walls_Three_Axes_Give_Axis_And_Overall_Chains()
        {
            AxisGrid grid = Grid();
            grid.Vertical = GridSpacing.ToAxes(new[] { 3000.0, 3000 }, GridNames.Numbers(3));
            List<DimChain> chains = AnnotationRules.DimChains(grid, new List<SectionSolid>(), Text, DimSides.Bottom);

            Assert.Equal(new[] { 2, 3 }, chains.Select(c => c.Layer).ToArray());
            Assert.Equal(new[] { 0.0, 6000 }, chains[1].Stations.ToArray());
        }

        /// <summary>
        /// Ca thử của người dùng 24/10: nhà 3 nhịp 3600 × 4500, tường 80 kín theo tim + 2 tường trong đâm vào (chữ T). Lớp chi tiết như bản vẽ
        /// mẫu: 80 | 3520 | 80 | 3520 | 80 | 3520 | 80 (trước: "40 3600 3600 3600 40", không có tường trong).
        /// </summary>
        [Fact]
        public void User_Case_Detail_Chain_Shows_Interior_Wall_Faces()
        {
            AxisGrid grid = Grid();
            grid.Vertical = GridSpacing.ToAxes(new[] { 3600.0, 3600, 3600 }, GridNames.Numbers(4));
            grid.Horizontal = GridSpacing.ToAxes(new[] { 4500.0 }, GridNames.Letters(2));
            var solids = new List<SectionSolid>();
            solids.AddRange(SectionSolids.FromWall(OpenWall(80, true, (0, 0), (10800, 0), (10800, 4500), (0, 4500))));
            solids.AddRange(SectionSolids.FromWall(OpenWall(80, false, (3600, 0), (3600, 4500))));
            solids.AddRange(SectionSolids.FromWall(OpenWall(80, false, (7200, 0), (7200, 4500))));

            List<DimChain> chains = AnnotationRules.DimChains(grid, solids, Text, DimSides.All);

            Assert.Equal(3 + 3 + 2 + 2, chains.Count); // trên / dưới 4 trục: 3 lớp; trái / phải 2 trục: 2 lớp
            DimChain top = chains.Single(c => c.Side == DimSides.Top && c.Layer == 1);
            Assert.Equal(new[] { -40.0, 40, 3560, 3640, 7160, 7240, 10760, 10840 }, top.Stations.Select(v => Math.Round(v, 6)).ToArray());
            Assert.Equal(new[] { -40.0, 40, 4460, 4540 }, chains.Single(c => c.Side == DimSides.Right && c.Layer == 1).Stations.Select(v => Math.Round(v, 6)).ToArray());
        }

        [Fact]
        public void Untrimmed_Corner_Does_Not_Add_Tiny_Segment()
        {
            // Tường ngoài vẽ rời, không nối góc (ảnh thử 24/10: "50 1183 …"): tường dưới từ x = 0, tường đầu hồi chiếm góc −50…50.
            var solids = new List<SectionSolid>();
            solids.AddRange(SectionSolids.FromWall(OpenWall(100, false, (0, 0), (6000, 0))));
            solids.AddRange(SectionSolids.FromWall(OpenWall(100, false, (0, 0), (0, 4000))));
            solids.AddRange(SectionSolids.FromWall(OpenWall(100, false, (6000, 0), (6000, 4000))));

            DimChain detail = AnnotationRules.DimChains(Grid(), solids, Text, DimSides.Bottom).Single(c => c.Layer == 1);

            Assert.Equal(new[] { -50.0, 50, 5950, 6050 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
        }

        [Fact]
        public void Facade_Step_Hidden_Inside_Interior_Wall_Is_Not_A_Station()
        {
            // Ảnh thử 24/10: đoạn trên trục 2–3 là T200 mặt ngoài trên trục (lùi 50 so với T100), tường trong T200 ở trục 2, T100 ở trục 3
            // → trước: "100 | 100" ở trục 2, "50 | 50" ở trục 3. Sau: chỉ hai mặt tường trong.
            var solids = new List<SectionSolid>();
            solids.AddRange(SectionSolids.FromWall(OpenWall(100, false, (-50, 4500), (3600, 4500))));
            solids.AddRange(SectionSolids.FromWall(OpenWall(200, false, (3600, 4400), (7200, 4400))));
            solids.AddRange(SectionSolids.FromWall(OpenWall(100, false, (7200, 4500), (10850, 4500))));
            solids.AddRange(SectionSolids.FromWall(OpenWall(200, false, (3600, 0), (3600, 4500))));
            solids.AddRange(SectionSolids.FromWall(OpenWall(100, false, (7200, 0), (7200, 4550))));
            AxisGrid grid = Grid();
            grid.Vertical = GridSpacing.ToAxes(new[] { 3600.0, 3600, 3600 }, GridNames.Numbers(4));
            grid.Horizontal = GridSpacing.ToAxes(new[] { 4500.0 }, GridNames.Letters(2));

            DimChain top = AnnotationRules.DimChains(grid, solids, Text, DimSides.Top).Single(c => c.Layer == 1);

            Assert.Equal(new[] { -50.0, 3500, 3700, 7150, 7250, 10850 }, top.Stations.Select(v => Math.Round(v, 6)).ToArray());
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

            DimChain detail = AnnotationRules.DimChains(Grid(), solids, Text, DimSides.Bottom).Single(c => c.Layer == 1);

            Assert.Equal(new[] { 0.0, 6750, 7650, 10800 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
        }

        [Fact]
        public void Dims_Inside_Bubbles_Need_Enough_Overhang()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Text, DimSides.All);

            // Chuỗi ngoài cùng (trục, lớp thứ 2) cách trục biên 100 + 5 × chữ, + 1,8 × chữ chữ / khe → bóng trục sát dim.
            Assert.Equal(100 + 1250 + 450, AnnotationRules.RequiredOverhang(Grid(), chains, Text), 6);
        }

        [Fact]
        public void Title_Stays_Under_Bubbles_When_Dims_Fit_And_Moves_Down_When_Not()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Text, DimSides.All);
            (Vector2 gmin, _) = ViewRules.GridBounds(Grid(), 300); // đoạn thò 1500: bóng trục ngoài chuỗi dim

            Assert.Equal(0, AnnotationRules.BottomReserve(chains, gmin.Y, Text));

            AxisGrid shortGrid = Grid();
            shortGrid.Overhang = 500; // dim lòi ra ngoài bóng trục → tên bản vẽ xuống dưới dim
            (Vector2 smin, _) = ViewRules.GridBounds(shortGrid, 300);
            double reserve = AnnotationRules.BottomReserve(chains, smin.Y, Text);
            Assert.Equal(1350 - 1100 + 125, reserve, 6);
            PlanTitleLayout title = ViewRules.PlanTitleLayout(shortGrid, 300, Text, "MẶT BẰNG TẦNG 1", "TL 1:50", reserve);
            double lowestDim = chains.Where(c => c.Side == DimSides.Bottom).Min(c => c.Line);
            Assert.True(title.TitleCenter.Y + (title.TitleHeight / 2) <= lowestDim - (3 * Text) + 1e-6);
        }

        [Fact]
        public void Short_Segment_Text_Moves_Out_And_Does_Not_Overlap()
        {
            List<(double At, int Row)> texts = AnnotationRules.DimTextPositions(new[] { -50.0, 50, 3550, 3650, 7200 }, Text);

            Assert.Equal(4, texts.Count);
            Assert.Equal((1800.0, 0), texts[1]); // vừa đoạn: giữa đoạn
            Assert.True(texts[0].At > 50 && texts[0].At < 1800 - 400 && texts[0].Row == 0); // đoạn đầu ngắn: vào trong, không ra góc nhà
            Assert.True(texts[2].At > 3650 && texts[2].Row == 0); // đoạn ngắn giữa: sang bên còn chỗ

            List<(double At, int Row)> crowded = AnnotationRules.DimTextPositions(new[] { 0.0, 100, 200, 300, 5000 }, Text);
            Assert.Contains(crowded, x => x.Row == 1); // ba đoạn ngắn liền nhau: một số lên hàng 2
            double w = ViewRules.EstimateWidth("100", Text);
            var row0 = crowded.Take(3).Where(x => x.Row == 0).Select(x => x.At).OrderBy(x => x).ToList();
            for (int i = 1; i < row0.Count; i++)
            {
                Assert.True(row0[i] - row0[i - 1] >= w, "số dim hàng 1 chồng nhau");
            }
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
            WallTagResult result = AnnotationRules.WallTags(walls, Code, Text, TagModes.Compact);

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
        public void Old_Tag_Set_Reads_As_Full_With_Walls_And_Doors()
        {
            AnnotationSet set = AnnotationStorage.TagSets.Unwrap(new TPArch.Core.Persistence.DataEnvelope(AnnotationStorage.TagSetType, 1,
                "{\"id\":\"x\",\"gridHandle\":12,\"sides\":\"BTLR\"}"));

            Assert.True(TagModes.IsFull(set.TagMode)); // mặc định Đầy đủ (chốt 24/10)
            Assert.True(set.TagsWalls && set.TagsDoors); // bộ tag cũ = cả tường + cửa
            Assert.True(TagModes.IsFull(null));
            Assert.False(new AnnotationSet { Content = TagContents.Doors }.TagsWalls);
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
