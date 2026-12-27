using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Sheets;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Kịch bản bản vẽ (R5a, spec docs/specs/project/scenarios.md).</summary>
    public class ScenarioViewTests
    {
        [Fact]
        public void Scenario_Without_Own_Scale_Follows_Level_Scale()
        {
            var view = new ScenarioView();

            Assert.Equal(100, ScenarioRules.ScaleOf(view, 100));
            Assert.Equal(1, ScenarioRules.AnnotationRatio(view, 100), 9);
            Assert.Equal(100, ScenarioRules.ScaleOf(view, 0));
        }

        [Fact]
        public void Scenario_Own_Scale_Gives_Ratio_To_Level_Scale()
        {
            var view = new ScenarioView { Scale = 50 };

            Assert.Equal(50, ScenarioRules.ScaleOf(view, 100));
            Assert.Equal(0.5, ScenarioRules.AnnotationRatio(view, 100), 9);
            Assert.Equal(2, ScenarioRules.AnnotationRatio(new ScenarioView { Scale = 200 }, 100), 9);
            Assert.Equal(1, ScenarioRules.AnnotationRatio(view, 0), 9);
        }

        [Fact]
        public void Default_Templates_Are_Valid_And_Filter_Furniture()
        {
            var templates = ScenarioRules.Defaults();

            Assert.Equal(6, templates.Count);
            Assert.Empty(ScenarioRules.Validate(templates));
            Assert.False(ScenarioRules.Find(templates, "tpl-kt")!.Includes(ViewCategories.Furniture));
            Assert.True(ScenarioRules.Find(templates, "tpl-nt")!.Includes(ViewCategories.Furniture));
            Assert.Equal(ViewOverlays.Floor, ScenarioRules.Find(templates, "tpl-ls")!.Overlay);
            Assert.True(ScenarioRules.Find(templates, "tpl-kc")!.Includes(ViewCategories.Beams));

            templates[1].Name = templates[0].Name;
            templates[2].Categories.Clear();
            Assert.Equal(2, ScenarioRules.Validate(templates).Count);
        }

        [Fact]
        public void Data_Types_Map_To_Categories()
        {
            Assert.Equal(ViewCategories.Walls, ViewCategories.ForDataType("tpa.wall"));
            Assert.Equal(ViewCategories.Grid, ViewCategories.ForDataType("tpa.grid"));
            Assert.Equal(ViewCategories.Grid, ViewCategories.ForDataType(GridAxisObjects.DataType));
            Assert.Equal(ViewCategories.Furniture, ViewCategories.ForDataType("tpa.furniture"));
            Assert.Equal(ViewCategories.Annotations, ViewCategories.ForDataType("tpa.levelmark"));
            Assert.Equal(string.Empty, ViewCategories.ForDataType("tpa.planview"));
            Assert.Equal(string.Empty, ViewCategories.ForDataType("tpa.roomschedule"));
            Assert.Equal(string.Empty, ViewCategories.ForDataType(ScenarioStorage.ViewType));
            Assert.Equal(ViewCategories.Other, ViewCategories.ForDataType("tpa.somethingnew"));
            Assert.Null(ViewCategories.ForDataType(null));
        }

        [Fact]
        public void Title_Joins_Template_And_Level_Unless_Custom()
        {
            ViewTemplate template = ScenarioRules.Defaults()[0];
            var view = new ScenarioView { TemplateId = template.Id };

            Assert.Equal("MẶT BẰNG KIẾN TRÚC TẦNG 1", ScenarioRules.Title(view, template, "Tầng 1"));
            Assert.Equal("Mặt bằng kiến trúc tầng 1", ScenarioRules.SheetName(template, "Tầng 1"));

            view.Title = "MB tầng trệt";
            Assert.Equal("MB tầng trệt", ScenarioRules.Title(view, template, "Tầng 1"));
        }

        [Theory]
        [InlineData("Gạch ceramic 600x600", "grid", 600)]
        [InlineData("Granite 800 × 800", "grid", 800)]
        [InlineData("Sàn gỗ công nghiệp", "lines", 150)]
        [InlineData("Gạch chống trơn", "grid", 600)]
        public void Floor_Pattern_From_Finish(string finish, string kind, double spacing)
        {
            FinishPattern? pattern = ScenarioRules.FloorPattern(finish);

            Assert.NotNull(pattern);
            Assert.Equal(kind, pattern!.Kind);
            Assert.Equal(spacing, pattern.Spacing);
        }

        [Fact]
        public void Plain_Finishes_Have_No_Hatch()
        {
            Assert.Null(ScenarioRules.FloorPattern("Láng xi măng"));
            Assert.Null(ScenarioRules.FloorPattern(""));
            Assert.Null(ScenarioRules.CeilingPattern("Thạch cao khung chìm"));
            Assert.Equal(600, ScenarioRules.CeilingPattern("Trần thả 600x600")!.Spacing);
            Assert.Equal(600, ScenarioRules.CeilingPattern("Tấm nhôm thả")!.Spacing);
        }

        [Fact]
        public void Room_Labels_Show_Finish_And_Elevations()
        {
            var room = new Room
            {
                Number = "P3",
                Name = "WC",
                LevelElevation = 3600,
                FloorOffset = -20,
                CeilingHeight = 2700,
                FloorFinish = "Gạch 300x300",
                CeilingFinish = "Trần nhôm",
            };

            Assert.Equal(new[] { "P3. WC", "Gạch 300x300", "+3.580" }, ScenarioRules.FloorLabel(room).ToArray());
            Assert.Equal(new[] { "P3. WC", "Trần nhôm", "TRẦN +6.280" }, ScenarioRules.CeilingLabel(room).ToArray());
        }

        /// <summary>Thẻ nội dung ở tab Bản vẽ: tên ngắn đọc được dưới hình, mỗi loại mặc định một hình riêng có thật.</summary>
        [Fact]
        public void Template_Cards_Have_Short_Names_And_Their_Own_Picture()
        {
            System.Collections.Generic.List<ViewTemplate> all = ScenarioRules.Defaults();

            Assert.Equal(new[] { "Kiến trúc", "Kích thước", "Nội thất", "Lát sàn", "Trần", "Cột, dầm, sàn" }, all.Select(t => ScenarioRules.ShortName(t.Name)));
            string[] pictures = all.Select(ScenarioRules.Picture).ToArray();
            Assert.Equal(pictures.Length, pictures.Distinct().Count());
            Assert.All(pictures, p => Assert.True(TPArch.Core.Palette.ToolPictures.Has(p), p));
        }

        [Theory]
        [InlineData("Mặt bằng", "Mặt bằng")]
        [InlineData("  mặt bằng định vị thiết bị ", "Thiết bị")]
        [InlineData("Ổ cắm, đèn", "Ổ cắm, đèn")]
        [InlineData("Mặt bằngphụ", "Mặt bằngphụ")]
        [InlineData(null, "")]
        public void Short_Name_Keeps_What_The_User_Wrote(string? name, string expected) => Assert.Equal(expected, ScenarioRules.ShortName(name));

        [Fact]
        public void Template_With_Unknown_Content_Falls_Back_To_The_Plan_Picture()
        {
            var template = new ViewTemplate { Name = "Trống" };
            template.Categories.Add(ViewCategories.Walls);
            Assert.Equal("Plan", ScenarioRules.Picture(template));
        }

        [Fact]
        public void Smallest_Paper_That_Fits_Is_Chosen()
        {
            SheetFitResult a3 = SheetFit.Choose(30000, 20000, 100);
            Assert.Equal("A3", a3.Paper);
            Assert.True(a3.Fits);
            Assert.Equal(3300, a3.AreaMin.X, 6);
            Assert.Equal(6400, a3.AreaMin.Y, 6);
            Assert.Equal(40200, a3.AreaMax.X, 6);
            Assert.Equal(27900, a3.AreaMax.Y, 6);

            Assert.Equal("A2", SheetFit.Choose(40000, 20000, 100).Paper);

            SheetFitResult tooBig = SheetFit.Choose(200000, 10000, 100);
            Assert.Equal("A0", tooBig.Paper);
            Assert.False(tooBig.Fits);

            Vector2 origin = SheetFit.OriginFor(a3, Vector2.Zero, new Vector2(30000, 20000));
            Assert.Equal(-6750, origin.X, 6);
            Assert.Equal(-7150, origin.Y, 6);
        }
    }
}
