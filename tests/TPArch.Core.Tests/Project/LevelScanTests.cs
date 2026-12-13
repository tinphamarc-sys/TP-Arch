using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class LevelScanTests
    {
        private static Curve2 L(double x0, double y0, double x1, double y1) => Curve2.Line(new Vector2(x0, y0), new Vector2(x1, y1));

        [Fact]
        public void Horizontal_Lines_Become_Rows_Bottom_Up_Merged_By_Height()
        {
            var curves = new List<Curve2>
            {
                L(0, 3300, 5000, 3300),
                L(6000, 3300.4, 9000, 3300.4), // cùng cao (lệch < 1 mm) → gộp, đoạn ôm hết
                L(9000, 0, 0, 0), // vẽ ngược chiều vẫn được
                L(0, 0, 0, 6600), // nét đứng → bỏ
                L(0, 1000, 5000, 2000), // nét xiên → bỏ
                L(0, 5000, 200, 5000), // quá ngắn (ký hiệu) → bỏ
                Curve2.Arc(new Vector2(0, 0), 3000, 0, Math.PI / 2), // cung → bỏ
            };

            List<LevelScanRow> rows = LevelScan.Rows(curves, 0);

            Assert.Equal(2, rows.Count);
            Assert.Equal(0, rows[0].Y, 6);
            Assert.Equal(0, rows[0].X0, 6);
            Assert.Equal(9000, rows[0].X1, 6);
            Assert.Equal(3300, rows[1].Y, 0);
            Assert.Equal(9000, rows[1].X1, 6);
        }

        [Fact]
        public void Two_Sections_Side_By_Side_Stay_Two_Rows_At_Same_Height()
        {
            List<LevelScanRow> rows = LevelScan.Rows(new[] { L(0, 3300, 8000, 3300), L(30000, 3300, 38000, 3300), L(8800, 3300, 9500, 3300.2) }, 0);

            Assert.Equal(2, rows.Count);
            Assert.Equal(0, rows[0].X0, 6);
            Assert.Equal(9500, rows[0].X1, 6); // đoạn cách 800 mm (nét gãy) nối vào
            Assert.Equal(30000, rows[1].X0, 6);
            Assert.Equal(rows[0].Y, rows[1].Y, 6);
        }

        [Fact]
        public void Zero_Row_Is_Picked_Row_Or_Lowest()
        {
            List<LevelScanRow> rows = LevelScan.Rows(new[] { L(0, -450, 5000, -450), L(0, 0, 5000, 0), L(0, 3600, 5000, 3600) }, 0);

            Assert.Equal(0, LevelScan.Zero(rows, null));
            int zero = LevelScan.Zero(rows, 120); // bấm gần nét ±0.000
            Assert.Equal(1, zero);
            Assert.Equal(new[] { -450.0, 0, 3600 }, rows.Select(r => LevelScan.CosOf(r, rows[zero])));
            Assert.Equal(-1, LevelScan.Zero(new List<LevelScanRow>(), 0));
        }

        [Fact]
        public void Rotated_Ucs_Reads_Lines_Along_The_Drawing_Direction()
        {
            double angle = Math.PI / 2; // UCS xoay 90°: "ngang" là nét đứng trong toạ độ thật
            Vector2 a = LevelSets.FromFrame(new Vector2(0, 3000), angle);
            Vector2 b = LevelSets.FromFrame(new Vector2(4000, 3000), angle);

            List<LevelScanRow> rows = LevelScan.Rows(new[] { Curve2.Line(a, b), L(0, 0, 4000, 0) }, angle);

            LevelScanRow row = Assert.Single(rows);
            Assert.Equal(3000, row.Y, 6);
        }

        [Fact]
        public void Row_Already_Under_A_Tool_Axis_Is_Covered()
        {
            var row = new LevelScanRow(3300, 0, 5000);

            Assert.True(LevelScan.Covered(row, new[] { new LevelLine(3300, 3300.5, 4000, 9000) }));
            Assert.False(LevelScan.Covered(row, new[] { new LevelLine(3300, 3300, 6000, 9000) }));
            Assert.False(LevelScan.Covered(row, new[] { new LevelLine(0, 0, 0, 5000) }));
        }

        [Fact]
        public void Personal_Level_Library_Saves_Sorted_Copies_And_Survives_Bad_File()
        {
            var library = new PersonalLevelLibrary();
            var levels = new List<BuildingLevel> { new BuildingLevel("Mái", 6600), new BuildingLevel("Tầng 1", 0) };

            Assert.Equal("Cao độ 2 tầng", library.SuggestName(levels));
            Assert.Null(library.Save("  Nhà phố  ", levels));
            Assert.Equal("Cao độ 2 tầng", library.SuggestName(levels));
            Assert.Null(library.Save("nhà PHỐ", new[] { new BuildingLevel("Tầng 1", 0) })); // cùng tên → thay
            Assert.Single(library.Templates);
            Assert.Null(library.Save("Biệt thự", levels));
            Assert.Equal(new[] { "Biệt thự", "nhà PHỐ" }, library.Templates.Select(t => t.Name)); // sắp theo tên
            Assert.Equal("Gõ tên trước khi lưu.", library.Save(" ", levels));
            Assert.Equal("Chưa có trục cos nào — không lưu.", library.Save("x", new List<BuildingLevel>()));

            library = new PersonalLevelLibrary();
            library.Save("Nhà phố", levels);
            PersonalLevelLibrary back = PersonalLevelLibrary.FromJson(library.ToJson());
            PersonalLevelTemplate template = Assert.Single(back.Templates);
            Assert.Equal(new[] { "Tầng 1", "Mái" }, template.Levels.Select(l => l.Name));
            Assert.Equal(new[] { 0.0, 6600 }, template.Levels.Select(l => l.Elevation)); // mã tầng không dùng — đặt bộ cos luôn là Riêng
            Assert.Equal("2 tầng · ±0.000 → +6.600", PersonalLevelLibrary.Summary(template.Levels));
            Assert.Same(template, back.Find("NHÀ PHỐ"));
            Assert.True(back.Remove("nhà phố"));
            Assert.Empty(PersonalLevelLibrary.FromJson("{ hỏng").Templates);
        }
    }
}
