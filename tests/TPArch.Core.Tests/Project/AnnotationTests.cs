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

        /// <summary>dimspace của công ty người dùng ở 1:100 (chốt 24/10).</summary>
        private const double Space = 700;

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
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Space, DimSides.Bottom);

            Assert.Equal(new[] { 1, 2 }, chains.Select(c => c.Layer).ToArray()); // 2 trục: tổng (trục → trục) trùng chuỗi trục → "dim 2 lớp thôi"
            DimChain detail = chains.Single(c => c.Layer == 1);
            // Kiểu VN (ảnh mẫu 24/10): 200 | 2450 | 900 | 2450 | 200 — có bề dày tường đầu hồi ở hai góc.
            Assert.Equal(new[] { -100.0, 100, 2550, 3450, 5900, 6100 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
            Assert.Equal(new[] { 0.0, 6000 }, chains.Single(c => c.Layer == 2).Stations.ToArray());

            // Từ mặt ngoài (−100) ra: lớp trong 1,5 × dimspace, lớp sau + 1 × dimspace — giữa nhà và bóng trục.
            Assert.True(detail.Horizontal);
            Assert.Equal(-100 - 1050, detail.Line, 6);
            Assert.Equal(-100 - 1750, chains.Single(c => c.Layer == 2).Line, 6);
            Assert.Equal(1, detail.Toward);
        }

        [Fact]
        public void Left_Side_Is_Vertical_With_End_Wall_Thickness()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Space, DimSides.Left);

            DimChain detail = chains.Single(c => c.Layer == 1);
            Assert.False(detail.Horizontal);
            Assert.Equal(new[] { -100.0, 100, 3900, 4100 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
            Assert.Equal(new[] { 0.0, 4000 }, chains.Single(c => c.Layer == 2).Stations.ToArray());
            Assert.Equal(4 * 2, AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Space, DimSides.All).Count);
        }

        [Fact]
        public void Three_Axes_Overall_Chain_Is_Axis_To_Axis()
        {
            AxisGrid grid = Grid();
            grid.Vertical = GridSpacing.ToAxes(new[] { 3000.0, 3000 }, GridNames.Numbers(3));
            List<DimChain> chains = AnnotationRules.DimChains(grid, SectionSolids.FromWall(Box()), Space, DimSides.Bottom);

            // Người dùng 24/10: dim ngoài cùng bắt vào trục (không phải mặt ngoài tường).
            Assert.Equal(new[] { 0.0, 6000 }, chains.Single(c => c.Layer == 3).Stations.ToArray());
            Assert.Equal(3, chains.Count);
        }

        [Fact]
        public void Without_Walls_Two_Axes_Give_Only_Axis_Chain()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), new List<SectionSolid>(), Space, DimSides.Bottom);

            DimChain axes = Assert.Single(chains); // tổng trục đầu → cuối trùng chuỗi trục
            Assert.Equal(2, axes.Layer);
        }

        [Fact]
        public void Without_Walls_Three_Axes_Give_Axis_And_Overall_Chains()
        {
            AxisGrid grid = Grid();
            grid.Vertical = GridSpacing.ToAxes(new[] { 3000.0, 3000 }, GridNames.Numbers(3));
            List<DimChain> chains = AnnotationRules.DimChains(grid, new List<SectionSolid>(), Space, DimSides.Bottom);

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

            List<DimChain> chains = AnnotationRules.DimChains(grid, solids, Space, DimSides.All);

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

            DimChain detail = AnnotationRules.DimChains(Grid(), solids, Space, DimSides.Bottom).Single(c => c.Layer == 1);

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

            DimChain top = AnnotationRules.DimChains(grid, solids, Space, DimSides.Top).Single(c => c.Layer == 1);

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

            DimChain detail = AnnotationRules.DimChains(Grid(), solids, Space, DimSides.Bottom).Single(c => c.Layer == 1);

            Assert.Equal(new[] { 0.0, 6750, 7650, 10800 }, detail.Stations.Select(v => Math.Round(v, 6)).ToArray());
        }

        [Fact]
        public void Dimspace_Comes_From_Company_Standards()
        {
            TPArch.Core.Settings.DimSettings dim = TPArch.Core.Tests.Settings.TestStandards.Load().Dim;

            Assert.Equal(700, dim.Spacing(100)); // công ty người dùng, chốt 24/10
            Assert.Equal(350, dim.Spacing(50)); // tỷ lệ khác: 7 mm giấy × tỷ lệ
            Assert.Equal(1400, dim.Spacing(200));
            Assert.Equal(700, new TPArch.Core.Settings.DimSettings().Spacing(100)); // thiếu mục "dim" trong standards
        }

        [Fact]
        public void Bubble_Gap_Is_Half_Dimspace_On_Every_Side()
        {
            AxisGrid grid = Grid();
            grid.Vertical = GridSpacing.ToAxes(new[] { 3000.0, 3000 }, GridNames.Numbers(3)); // trên / dưới 3 lớp, trái / phải 2 lớp
            List<DimChain> chains = AnnotationRules.DimChains(grid, SectionSolids.FromWall(Box()), Space, DimSides.All);
            DimSideValues need = AnnotationRules.RequiredOverhangs(grid, chains, Space);

            // Dưới: chuỗi ngoài cùng (lớp 3) cách trục biên 100 + 1,5 × 700 + 2 × 700 = 2550; + 0,5 × 700 tới bóng trục.
            Assert.Equal(2550 + 350, need.Bottom!.Value, 6);
            Assert.Equal(2550 + 350, need.Top!.Value, 6);
            // Trái: 2 lớp → 100 + 1050 + 700 + 350 — mỗi phía một đoạn thò riêng nên bóng trục cách dim đều nhau.
            Assert.Equal(1850 + 350, need.Left!.Value, 6);
            Assert.Equal(1850 + 350, need.Right!.Value, 6);
            Assert.Null(AnnotationRules.RequiredOverhangs(grid, chains.Where(c => c.Side == DimSides.Bottom), Space).Top);
        }

        [Fact]
        public void Side_Overhangs_Move_Bubbles_Per_Side_And_Migrate_To_V2()
        {
            AxisGrid grid = Grid();
            grid.OverhangBottom = 2900;
            grid.OverhangLeft = 2200;
            GridShape shape = GridGeometry.Compute(grid, 300);

            Assert.Contains(shape.Lines, l => Math.Abs(l.Start.Y + 2900) < 1e-6 && Math.Abs(l.End.Y - 5500) < 1e-6); // dưới 2900, trên 1500
            Assert.Contains(shape.Lines, l => Math.Abs(l.Start.X + 2200) < 1e-6 && Math.Abs(l.End.X - 7500) < 1e-6);
            Assert.Equal(2900, grid.Clone().BottomOverhang);

            GridShape v2 = GridLayout.Compute(GridMigration.FromAxisGrid(grid), new GridLayoutOptions { BubbleRadius = 300 }).ToShape(2);
            Assert.All(shape.Lines, l => Assert.Contains(v2.Lines, m => AxisSplitter.Same(l, m, 0.01)));
        }

        [Fact]
        public void Title_Stays_Under_Bubbles_When_Dims_Fit_And_Moves_Down_When_Not()
        {
            List<DimChain> chains = AnnotationRules.DimChains(Grid(), SectionSolids.FromWall(Box()), Space, DimSides.All);
            (Vector2 gmin, _) = ViewRules.GridBounds(Grid(), 300); // đoạn thò 1500: bóng trục ngoài chuỗi dim

            Assert.Equal(0, AnnotationRules.BottomReserve(chains, gmin.Y, Text));

            AxisGrid shortGrid = Grid();
            shortGrid.Overhang = 500; // dim lòi ra ngoài bóng trục → tên bản vẽ xuống dưới dim
            (Vector2 smin, _) = ViewRules.GridBounds(shortGrid, 300);
            double reserve = AnnotationRules.BottomReserve(chains, smin.Y, Text);
            Assert.Equal(1850 - 1100 + 125, reserve, 6);
            PlanTitleLayout title = ViewRules.PlanTitleLayout(shortGrid, 300, Text, "MẶT BẰNG TẦNG 1", "TL 1:50", reserve);
            double lowestDim = chains.Where(c => c.Side == DimSides.Bottom).Min(c => c.Line);
            Assert.True(title.TitleCenter.Y + (title.TitleHeight / 2) <= lowestDim - (3 * Text) + 1e-6);
        }

        [Fact]
        public void Dim_Text_Stays_Centered_Unless_Two_Texts_Overlap()
        {
            // Người dùng 24/10: số nằm giữa dim, kể cả đoạn ngắn (trước: "200" bị đẩy lệch sang phải).
            List<(double At, int Row)> texts = AnnotationRules.DimTextPositions(new[] { -50.0, 50, 1500, 3500, 3700, 7150 }, Text);

            Assert.Equal(new[] { 0.0, 775, 2500, 3600, 5425 }, texts.Select(x => x.At).ToArray()); // "100", "200" hẹp hơn số vẫn ở giữa
            Assert.All(texts, x => Assert.Equal(0, x.Row));

            // "1117 | 200" sát nhau (chữ 250): hai số dãn ra hai bên một chút, vẫn cùng hàng.
            List<(double At, int Row)> close = AnnotationRules.DimTextPositions(new[] { 2383.0, 3500, 3700, 7150 }, Text);
            Assert.True(close[0].At < 2941.5 && close[1].At > 3600 && close[1].At - 3600 < 100);
            Assert.All(close, x => Assert.Equal(0, x.Row));
        }

        [Fact]
        public void Overlapping_Dim_Texts_Spread_Apart_Then_Lift()
        {
            List<(double At, int Row)> crowded = AnnotationRules.DimTextPositions(new[] { 0.0, 100, 200, 300, 5000 }, Text);

            Assert.True(crowded[0].At < 50 && crowded[1].At > 150); // hai số đầu dãn sang hai bên
            Assert.Equal(1, crowded[2].Row); // số thứ ba vẫn chồng → nhích lên một hàng, giữa đoạn
            Assert.Equal(250, crowded[2].At, 6);
            Assert.Equal((2650.0, 0), crowded[3]);
            double w = ViewRules.EstimateWidth("100", Text);
            Assert.True(crowded[1].At - crowded[0].At >= w, "số dim hàng 0 chồng nhau");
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
        public void Wall_Tags_One_Per_Continuous_Face()
        {
            List<TagPlacement> tags = AnnotationRules.WallTags(ThreeBays(), Code, Text);

            Assert.Equal(4 + 2, tags.Count); // 4 mặt ngoài + 2 tường trong (trước: 1 tag mỗi đoạn tường)
        }

        [Fact]
        public void User_Photo_Mixed_Types_Tags_Each_Face_With_Its_Code()
        {
            // Ảnh thử 24/10: phía trên trục 2–3 là T200 (mặt ngoài nằm trên trục), tường trong trục 2 là T200.
            var walls = new List<Wall>
            {
                Typed(OpenWall(100, false, (3600, 4500), (0, 4500), (0, 0), (10800, 0), (10800, 4500), (7200, 4500)), "T100"),
                Typed(OpenWall(200, false, (3600, 4400), (7200, 4400)), "T200"),
                Typed(OpenWall(200, false, (3600, 0), (3600, 4500)), "T200"),
                Typed(OpenWall(100, false, (7200, 0), (7200, 4500)), "T100"),
            };
            List<TagPlacement> tags = AnnotationRules.WallTags(walls, Code, Text);

            Assert.Equal(2, tags.Count(t => t.Text == "T200"));
            Assert.All(tags, t => Assert.True(t.Boxed));
        }

        [Fact]
        public void Face_Made_Of_Two_Walls_Gets_One_Tag()
        {
            var walls = new List<Wall>
            {
                Typed(OpenWall(100, false, (0, 0), (3600, 0)), "T100"),
                Typed(OpenWall(100, false, (3600, 0), (10800, 0)), "T100"),
            };

            Assert.Single(AnnotationRules.WallTags(walls, Code, Text));
        }

        [Fact]
        public void Exterior_Wall_Tags_Go_Inside_The_Building()
        {
            List<TagPlacement> tags = AnnotationRules.WallTags(ThreeBays(), Code, Text);

            // Mọi tag nằm trong khung nhà 0..10800 × 0..4500 (trước: tag phía trên / trái nằm ngoài).
            Assert.All(tags, t => Assert.True(t.At.X > 0 && t.At.X < 10800 && t.At.Y > 0 && t.At.Y < 4500, t.At.ToString()));
            TagPlacement top = tags.Single(t => Math.Abs(t.Rotation) < 1e-9 && t.At.Y > 4000);
            Assert.Equal(4500 - 50 - (Text * 1.4), top.At.Y, 6);
        }

        [Fact]
        public void Free_Standing_Wall_Tag_Stays_Left_In_Longest_Free_Stretch()
        {
            Wall wall = Typed(OpenWall(200, false, (0, 0), (6000, 0)), "T220");
            WallOpening door = WallOpening.CreateNew();
            door.Station = 1000;
            door.Width = 900;
            door.Height = 2100;
            wall.Openings.Add(door);

            TagPlacement tag = Assert.Single(AnnotationRules.WallTags(new List<Wall> { wall }, Code, Text));
            Assert.Equal(3725, tag.At.X, 6); // giữa khoảng tường liền dài nhất 1450 → 6000
            Assert.Equal(100 + (Text * 1.4), tag.At.Y, 6);
        }

        [Fact]
        public void Door_Tag_Opposite_Swing_In_Interior_Wall()
        {
            Wall wall = OpenWall(200, false, (0, 0), (6000, 0));
            WallOpening door = WallOpening.CreateNew();
            door.Station = 1000;
            door.Width = 900;
            door.Height = 2100;
            door.Swing = OpeningSwing.Right;
            wall.Openings.Add(door);

            TagPlacement tag = Assert.Single(AnnotationRules.OpeningTags(new List<Wall> { wall }, o => "D1", Text));
            Assert.Equal(1000, tag.At.X, 6);
            Assert.Equal(450, tag.At.Y, 6);

            door.Swing = OpeningSwing.Left;
            Assert.Equal(-450, AnnotationRules.OpeningTags(new List<Wall> { wall }, o => "D1", Text)[0].At.Y, 6);
        }

        [Fact]
        public void Window_Tag_In_Exterior_Wall_Goes_Inside()
        {
            // Ảnh thử 24/10: S1 ở tường ngoài phía dưới, tag nằm ngoài nhà đè số dim. Tường dưới vẽ phải → trái: bên "không mở cánh" là ngoài.
            Wall bottom = OpenWall(100, false, (6000, 0), (0, 0));
            WallOpening window = WallOpening.CreateNew();
            window.Station = 3000;
            window.Width = 1200;
            window.Height = 1400;
            window.Swing = OpeningSwing.Right;
            bottom.Openings.Add(window);
            var walls = new List<Wall> { bottom, OpenWall(100, false, (0, 4000), (6000, 4000)) };

            TagPlacement tag = Assert.Single(AnnotationRules.OpeningTags(walls, o => "S1", Text));
            Assert.Equal(50 + (Text * 1.4), tag.At.Y, 6); // vào trong nhà (y > 0)
        }

        [Fact]
        public void Big_Symbol_Moves_Tag_Clear_Of_Wall_Face()
        {
            Wall wall = OpenWall(200, false, (0, 0), (6000, 0));
            WallOpening door = WallOpening.CreateNew();
            door.Station = 1000;
            door.Width = 900;
            door.Height = 2100;
            door.Swing = OpeningSwing.Right;
            wall.Openings.Add(door);

            TagPlacement small = Assert.Single(AnnotationRules.OpeningTags(new List<Wall> { wall }, o => "D1", Text, halfDepth: Text * 0.5));
            TagPlacement big = Assert.Single(AnnotationRules.OpeningTags(new List<Wall> { wall }, o => "D1", Text, halfDepth: 900));

            Assert.Equal(100 + (Text * 1.4), small.At.Y, 6); // ký hiệu 1 dòng: như cũ
            Assert.Equal(100 + 900 + (Text * 0.5), big.At.Y, 6); // mép ký hiệu hở mặt tường 0,5 × chữ
            Assert.Same(door, big.Opening);
            Assert.Equal(door.Id, big.SourceId);
            Assert.Equal(wall.Id + ":0", AnnotationRules.WallTags(new List<Wall> { wall }, w => "T200", Text).Single().SourceId);
        }

        [Fact]
        public void Tag_To_World_Follows_Grid_And_Stays_Readable()
        {
            var tag = new TagPlacement { At = new TPArch.Core.Geometry.Vector2(1000, 0), Rotation = 0 };

            (TPArch.Core.Geometry.Vector2 at, double rotation) = AnnotationRules.ToWorld(tag, new TPArch.Core.Geometry.Vector2(500, 500), System.Math.PI);

            Assert.Equal(-500, at.X, 6);
            Assert.Equal(500, at.Y, 6);
            Assert.Equal(0, rotation, 6); // lưới xoay 180° → chữ không lộn ngược
        }

        [Fact]
        public void Tag_Set_Keeps_Tag_Handles_And_Tag_Item_Round_Trips()
        {
            var set = new AnnotationSet { GridHandle = 12, Content = TagContents.Doors };
            set.TagHandles.AddRange(new long[] { 100, 101 });

            AnnotationSet back = AnnotationStorage.TagSets.Unwrap(AnnotationStorage.TagSets.Wrap(set));
            TagItem item = AnnotationStorage.TagItems.Unwrap(AnnotationStorage.TagItems.Wrap(new TagItem { SetId = set.Id, GridHandle = 12 }));

            Assert.Equal(new long[] { 100, 101 }, back.TagHandles);
            Assert.Equal(set.Id, item.SetId);
            Assert.True(AnnotationStorage.IsTagItem(AnnotationStorage.TagItems.Wrap(item)));
            Assert.Empty(AnnotationStorage.TagSets.Unwrap(new TPArch.Core.Persistence.DataEnvelope(AnnotationStorage.TagSetType, 1, "{\"id\":\"x\"}")).TagHandles);
        }

        [Fact]
        public void To_Local_Undoes_To_World()
        {
            var origin = new TPArch.Core.Geometry.Vector2(1000, 2000);
            var tag = new TagPlacement { At = new TPArch.Core.Geometry.Vector2(350, -120), Rotation = 0.3 };

            (TPArch.Core.Geometry.Vector2 world, double rotation) = AnnotationRules.ToWorld(tag, origin, 0.7);
            (TPArch.Core.Geometry.Vector2 local, double back) = AnnotationRules.ToLocal(world, rotation, origin, 0.7);

            Assert.Equal(350, local.X, 6);
            Assert.Equal(-120, local.Y, 6);
            Assert.Equal(0.3, back, 6);
        }

        [Fact]
        public void Tag_Override_Moves_Hides_And_Round_Trips()
        {
            var set = new AnnotationSet();
            TagOverride moved = set.EnsureOverride("door-1");
            moved.HasPosition = true;
            moved.X = 10;
            moved.Y = 20;
            moved.Rotation = 1;
            moved.Texts["ma"] = "D9";
            set.EnsureOverride("door-2").Hidden = true;

            AnnotationSet back = AnnotationStorage.TagSets.Unwrap(AnnotationStorage.TagSets.Wrap(set));
            var tag = new TagPlacement { At = new TPArch.Core.Geometry.Vector2(0, 0), SourceId = "door-1" };

            Assert.Same(back.OverrideFor("door-1"), back.EnsureOverride("door-1"));
            Assert.True(AnnotationRules.ApplyOverride(tag, back.OverrideFor(tag.SourceId)));
            Assert.Equal(10, tag.At.X, 6);
            Assert.Equal(1, tag.Rotation, 6);
            Assert.Equal("D9", back.OverrideFor("door-1")!.TextFor("MA"));
            Assert.False(AnnotationRules.ApplyOverride(new TagPlacement(), back.OverrideFor("door-2")));
            Assert.True(AnnotationRules.ApplyOverride(new TagPlacement(), back.OverrideFor("other")));
        }

        [Theory]
        [InlineData("tag:set-1:wall-9:2", "set-1", "wall-9:2")]
        [InlineData("tag:set-1:door-3", "set-1", "door-3")]
        public void Tag_Id_Splits_Into_Set_And_Source(string id, string set, string source)
        {
            Assert.True(TagIds.TrySplit(id, out string s, out string src));
            Assert.Equal(set, s);
            Assert.Equal(source, src);
            Assert.Equal(id, TagIds.Make(set, source));
        }

        [Theory]
        [InlineData("wall:1")]
        [InlineData("tag:")]
        [InlineData("tag::x")]
        [InlineData("tag:set:")]
        public void Bad_Tag_Id_Is_Rejected(string id)
        {
            Assert.False(TagIds.TrySplit(id, out _, out _));
        }

        [Fact]
        public void Old_Tag_Set_Reads_With_Walls_And_Doors()
        {
            AnnotationSet set = AnnotationStorage.TagSets.Unwrap(new TPArch.Core.Persistence.DataEnvelope(AnnotationStorage.TagSetType, 1,
                "{\"id\":\"x\",\"gridHandle\":12,\"sides\":\"BTLR\",\"tagMode\":\"compact\"}"));

            Assert.True(set.TagsWalls && set.TagsDoors); // bộ tag cũ = cả tường + cửa
            Assert.Equal("compact", set.TagMode); // giữ nguyên dữ liệu cũ (không còn dùng)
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
