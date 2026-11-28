using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Components
{
    public class ComponentScheduleTests
    {
        private static WallOpening Door(double station, double width, double height, double sill = 0) => new WallOpening
        {
            Id = System.Guid.NewGuid().ToString("D"),
            Name = "D1",
            Station = station,
            Width = width,
            Height = height,
            SillHeight = sill,
        };

        [Fact]
        public void Lintel_Length_Bearing_And_Clamp()
        {
            Wall wall = Straight(5000, 220, WallJustification.Center, 3300);
            wall.Openings.Add(Door(2500, 900, 2200));
            wall.Openings.Add(Door(400, 800, 2200)); // gối trái bị cắt ở đầu tường (bắt đầu 0)

            List<Lintel> lintels = LintelRules.ForWall(wall, new LintelSettings { Height = 150, Bearing = 200 });

            Assert.Equal(2, lintels.Count);
            Lintel middle = lintels.Single(l => l.OpeningSpan == 900);
            Assert.Equal(1300, middle.Length, 6);
            Assert.Equal(220, middle.Width);
            Assert.Equal(2200, middle.BottomElevation - wall.BaseElevation, 6);
            Assert.Equal(1.3 * 0.22 * 0.15, middle.Volume, 9);
            Assert.Equal((2 * 0.15 * 1.3) + (0.22 * 0.9), middle.Formwork, 9);
            Lintel edge = lintels.Single(l => l.OpeningSpan == 800);
            Assert.Equal(1000, edge.Length, 6); // 0 → 400 + 400 + 200
        }

        [Fact]
        public void Lintel_Skipped_Near_Top_Narrow_Or_Disabled()
        {
            Wall wall = Straight(5000, 220, WallJustification.Center, 3300);
            wall.Openings.Add(Door(1500, 900, 3200)); // đỉnh 3200 + 150 > 3300
            wall.Openings.Add(Door(3500, 300, 600, 1500)); // ô thoáng hẹp

            Assert.Empty(LintelRules.ForWall(wall, new LintelSettings { Height = 150, MinOpeningWidth = 400 }));
            Assert.Equal(2, LintelRules.ForWall(wall, new LintelSettings { Height = 150 }).Count); // ô có bậu = cửa sổ: đà trên + đà dưới (28/11 câu 4)
            Assert.Empty(LintelRules.ForWall(wall, new LintelSettings { Enabled = false }));
            Assert.NotEmpty(LintelRules.Validate(new LintelSettings { Height = 0, Bearing = -1 }));
        }

        [Fact]
        public void Lintel_Top_And_Bottom_Follow_Opening_Toggles()
        {
            // Spec deploy-components câu 4: cửa sổ mặc định đà trên + dưới, cửa đi chỉ đà trên; nút từng cửa bật / tắt.
            Wall wall = Straight(5000, 220, WallJustification.Center, 3300);
            WallOpening window = Door(1500, 1200, 1400, 900);
            WallOpening door = Door(3500, 900, 2200);
            wall.Openings.Add(window);
            wall.Openings.Add(door);
            var settings = new LintelSettings { Height = 100 };

            List<Lintel> lintels = LintelRules.ForWall(wall, settings);
            Assert.Equal(3, lintels.Count);
            Assert.Contains(lintels, l => l.OpeningSpan == 1200 && System.Math.Abs(l.BottomElevation - wall.BaseElevation - 800) < 1e-6); // dưới bậu 900
            Assert.Contains(lintels, l => l.OpeningSpan == 1200 && System.Math.Abs(l.BottomElevation - wall.BaseElevation - 2300) < 1e-6);

            window.LintelBottom = false;
            door.LintelTop = false;
            door.LintelBottom = true; // cửa đi bậu 0 — không có chỗ đà dưới
            Assert.Single(LintelRules.ForWall(wall, settings));
            Assert.True(LintelRules.HasTop(null));
            Assert.False(LintelRules.HasBottom(null, false));
            Assert.True(LintelRules.HasBottom(null, true));
        }

        [Fact]
        public void Beam_Measures_Deduct_Columns_Primary_And_Slab()
        {
            BeamType main = ComponentFixtures.Beams()[3];   // 300×600
            BeamType second = ComponentFixtures.Beams()[1]; // 220×400
            Beam primary = BeamRules.Create(main, new Vector2(0, 0), new Vector2(6000, 0), 0, "A/1-3");
            Beam secondary = BeamRules.Create(second, new Vector2(3000, 0), new Vector2(3000, 4000), 0, "2/A-B");
            var column = ColumnRules.Create(ComponentFixtures.Columns()[2], new Vector2(0, 0), 0, "1-A"); // 300×300
            Slab slab = SlabRules.Create(SlabRules.Defaults()[1],
                new[] { new Vector2(0, 0), new Vector2(6000, 0), new Vector2(6000, 4000), new Vector2(0, 4000) }, new Vector2(100, 100), "S1");

            List<BeamMeasure> measures = ComponentScheduleRules.Beams(new[] { secondary, primary }, new[] { column }, new[] { slab });

            BeamMeasure p = measures[1];
            Assert.Equal(6000 - 150, p.ClearLength, 3); // trừ nửa cột ở đầu
            Assert.Equal(120, p.SlabThickness);        // mép trên dầm biên nằm trong sàn
            Assert.Equal(0.3 * 0.48 * 5.85, p.Volume, 9);

            BeamMeasure s = measures[0];
            Assert.Equal(4000 - 150, s.ClearLength, 3); // trừ nửa bề rộng dầm chính (cao hơn)
            Assert.Equal(((2 * 0.28) + 0.22) * 3.85, s.Formwork, 9);
        }

        [Fact]
        public void Rows_Group_By_Type_And_Level()
        {
            List<ColumnType> columnTypes = ComponentFixtures.Columns();
            var columns = new[]
            {
                ColumnRules.Create(columnTypes[0], new Vector2(0, 0), 0, "1-A"),
                ColumnRules.Create(columnTypes[0], new Vector2(3600, 0), 0, "2-A"),
                ColumnRules.Create(columnTypes[1], new Vector2(7200, 0), 0, "3-A"),
            };
            foreach (Column c in columns)
            {
                c.Height = 3000;
                c.LevelId = "L1";
            }

            columns[2].LevelId = "L2";
            var lintels = new[] { new Lintel { Length = 1300, Width = 220, Height = 150, LevelId = "L1", OpeningSpan = 900 } };

            List<ComponentScheduleRow> all = ComponentScheduleRules.Rows(columns, columnTypes, new BeamMeasure[0], ComponentFixtures.Beams(),
                new Slab[0], SlabRules.Defaults(), lintels, null);
            List<ComponentScheduleRow> level1 = ComponentScheduleRules.Rows(columns, columnTypes, new BeamMeasure[0], ComponentFixtures.Beams(),
                new Slab[0], SlabRules.Defaults(), lintels, "L1");

            Assert.Equal(3, all.Count); // C220, C220x300, LT220
            ComponentScheduleRow c220 = all.First();
            Assert.Equal("C220", c220.Code);
            Assert.Equal(2, c220.Count);
            Assert.Equal(6, c220.Measure, 9);
            Assert.Equal(2, level1.Count);
            Assert.Equal("Lanh tô", level1.Last().Group);
            Assert.NotNull(ComponentScheduleRules.Table(all, new ComponentSchedule()));
        }
    }
}
