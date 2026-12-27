using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Khung công trình (spec docs/specs/project/README.md, mục "Ca kiểm thử").</summary>
    public class ProjectRulesTests
    {
        private static ProjectModel Townhouse()
        {
            var project = new ProjectModel { DefaultBeamDepth = 400 };
            project.Levels.AddRange(ProjectRules.Generate(0, new[] { 3600.0, 3600, 3600, 3300 }, -450));
            return project;
        }

        [Fact]
        public void Generate_Builds_Base_Storeys_And_Roof()
        {
            List<BuildingLevel> levels = ProjectRules.Generate(0, new[] { 3600.0, 3600, 3600, 3300 }, -450);

            Assert.Equal(new[] { "Nền", "Tầng 1", "Tầng 2", "Tầng 3", "Tầng 4", "Mái" }, levels.Select(l => l.Name));
            Assert.Equal(new[] { -450.0, 0, 3600, 7200, 10800, 14100 }, levels.Select(l => l.Elevation));
            Assert.Equal(levels.Count, levels.Select(l => l.Id).Distinct().Count());
        }

        [Fact]
        public void Effective_Levels_Fall_Back_To_Settings_On_An_Empty_Drawing()
        {
            ProjectModel project = Townhouse();
            Assert.Same(project.Levels, ProjectRules.EffectiveLevels(project.Levels, new LevelSettings()));

            var settings = new LevelSettings { WallBaseElevation = 0, UpperSlabElevation = 3300, LevelId = "" };
            IReadOnlyList<BuildingLevel> drawn = ProjectRules.EffectiveLevels(new List<BuildingLevel>(), settings);
            Assert.Equal(new[] { 0.0, 3300 }, drawn.Select(l => l.Elevation));
            Assert.Equal(new[] { "Tầng 1", "Tầng 2" }, drawn.Select(l => l.Name));

            settings.UpperSlabElevation = 0; // sàn trên không hợp lệ → chỉ một vạch
            Assert.Single(ProjectRules.EffectiveLevels(null, settings));
        }

        [Fact]
        public void Generate_Keeps_Edited_Names()
        {
            List<BuildingLevel> levels = ProjectRules.Generate(0, new[] { 3600.0, 3300 }, null, new[] { "Trệt", "Lầu 1" });

            Assert.Equal(new[] { "Trệt", "Lầu 1", "Mái" }, levels.Select(l => l.Name));
        }

        [Fact]
        public void Generate_Adds_Basements_Below_First_Level()
        {
            List<BuildingLevel> levels = ProjectRules.Generate(0, new[] { 3600.0 }, -450, null, new[] { 3000.0, 3300 });

            Assert.Equal(new[] { "Hầm 2", "Hầm 1", "Nền", "Tầng 1", "Mái" }, levels.Select(l => l.Name));
            Assert.Equal(new[] { -6300.0, -3000, -450, 0, 3600 }, levels.Select(l => l.Elevation));

            List<BuildingLevel> renamed = ProjectRules.Generate(0, new[] { 3600.0 }, null, null, new[] { 3000.0, 3300 }, new[] { "B1" });
            Assert.Equal(new[] { "Hầm 2", "B1", "Tầng 1", "Mái" }, renamed.Select(l => l.Name));
        }

        /// <summary>Chữ "tên=mã@cos" của từng tầng; mã mới (không có trong <paramref name="old"/>) = "?".</summary>
        private static string Known(IEnumerable<BuildingLevel> levels, IEnumerable<BuildingLevel> old) =>
            string.Join(" ", levels.Select(l => $"{l.Name}={(old.Any(o => o.Id == l.Id) ? l.Id : "?")}@{l.Elevation:0}"));

        private static List<BuildingLevel> Levels(params (string Name, double Elevation)[] levels) =>
            levels.Select((l, i) => new BuildingLevel(l.Name, l.Elevation) { Id = "m" + i }).ToList();

        [Fact]
        public void Regenerating_The_Table_Keeps_Which_Level_Is_Which()
        {
            // Đổi cao tầng, cos nền: mặt bằng, tường, ký hiệu cos đã vẽ gắn theo mã tầng nên mã phải còn; cao dầm, tỷ lệ riêng cũng vậy.
            List<BuildingLevel> old = Levels(("Hầm 1", -3000), ("Nền", -450), ("Trệt", 0), ("Tầng 2", 3600), ("Mái", 6900));
            old[3].BeamDepth = 500;
            old[3].Scale = 50;
            List<BuildingLevel> levels = ProjectRules.Regenerate(old, 100, new[] { 3900.0, 3300 }, -600, new[] { 2800.0 });
            Assert.Equal("Hầm 1=m0@-2700 Nền=m1@-600 Trệt=m2@100 Tầng 2=m3@4000 Mái=m4@7300", Known(levels, old));
            Assert.Equal((500, 50), (levels[3].BeamDepth, levels[3].Scale));
            Assert.Equal(-1, levels[2].BeamDepth);

            // Thêm hai tầng, một hầm; bỏ Nền: Mái vẫn là Mái.
            Assert.Equal("Hầm 2=?@-6000 Hầm 1=m0@-3000 Trệt=m2@0 Tầng 2=m3@3600 Tầng 3=?@7200 Tầng 4=?@10800 Mái=m4@14400",
                Known(ProjectRules.Regenerate(old, 0, new[] { 3600.0, 3600, 3600, 3600 }, null, new[] { 3000.0, 3000 }), old));

            // Bớt tầng, bớt hầm.
            Assert.Equal("Nền=m1@-450 Trệt=m2@0 Mái=m4@3600", Known(ProjectRules.Regenerate(old, 0, new[] { 3600.0 }, -450), old));
        }

        [Fact]
        public void Regenerating_Keeps_Names_Of_A_Table_Without_A_Roof_Row()
        {
            List<BuildingLevel> old = Levels(("Tầng 1", 0), ("Tầng 2", 3600), ("Tum", 6900));
            Assert.Equal("Tầng 1=m0@0 Tầng 2=m1@3300 Tum=m2@6600", Known(ProjectRules.Regenerate(old, 0, new[] { 3300.0, 3300 }, null), old));
            Assert.Equal("Tầng 1=m0@0 Tầng 2=m1@3300 Tum=m2@6600 Mái=?@9900", Known(ProjectRules.Regenerate(old, 0, new[] { 3300.0, 3300, 3300 }, null), old));
            Assert.Equal("Tầng 1=m0@0 Tầng 2=m1@3300", Known(ProjectRules.Regenerate(old, 0, new[] { 3300.0 }, null), old));

            // Có tầng trên Mái: không có hai tầng cùng tên.
            old = Levels(("Tầng 1", 0), ("Mái", 3600), ("Bồn nước", 5400));
            Assert.Equal("Tầng 1=m0@0 Mái=m1@3300 Bồn nước=m2@6600 Tầng 4=?@9900", Known(ProjectRules.Regenerate(old, 0, new[] { 3300.0, 3300, 3300 }, null), old));
            Assert.Equal("Tầng 1=?@0 Mái=?@3300", Known(ProjectRules.Regenerate(new List<BuildingLevel>(), 0, new[] { 3300.0 }, null), old));
        }

        [Fact]
        public void First_Table_Of_A_New_Drawing_Keeps_What_Was_Drawn_Before()
        {
            // Vẽ trước, đặt tầng sau: tường, mặt bằng đã vẽ mang mã của khung tạm.
            ProjectModel project = ProjectRules.FromLegacy(new LevelSettings { WallBaseElevation = 0, UpperSlabElevation = 3600 });
            Assert.Equal("Tầng 1=legacy-level-1@0 Mái=legacy-level-2@3900", Known(ProjectRules.Regenerate(project.Levels, 0, new[] { 3900.0 }, null), project.Levels));
            Assert.Equal("Nền=?@-450 Tầng 1=legacy-level-1@0 Tầng 2=legacy-level-2@3900 Mái=?@7200",
                Known(ProjectRules.Regenerate(project.Levels, 0, new[] { 3900.0, 3300 }, -450), project.Levels));

            project.Levels[1].Name = "Sân thượng";
            Assert.Equal("Tầng 1=legacy-level-1@0 Sân thượng=legacy-level-2@3900", Known(ProjectRules.Regenerate(project.Levels, 0, new[] { 3900.0 }, null), project.Levels));
        }

        [Fact]
        public void Basements_Are_Below_Ground()
        {
            List<BuildingLevel> levels = ProjectRules.Generate(0, new[] { 3600.0 }, -450, null, new[] { 3000.0 });
            Assert.Equal(-450, ProjectRules.GroundElevation(levels));
            Assert.True(ProjectRules.IsBasement(levels, levels.Single(l => l.Name == "Hầm 1")));
            Assert.False(ProjectRules.IsBasement(levels, levels.Single(l => l.Name == "Nền")));
            Assert.False(ProjectRules.IsBasement(levels, levels.Single(l => l.Name == "Tầng 1")));

            // Hầm 1 cao tới sàn tầng 1 (bỏ qua Nền): 3000, tường 3000 − dầm.
            var project = new ProjectModel { DefaultBeamDepth = 400 };
            project.Levels.AddRange(levels);
            Assert.Equal(3000.0, ProjectRules.StoreyHeight(project, levels.Single(l => l.Name == "Hầm 1")));
            Assert.Equal(2600.0, ProjectRules.WallHeight(project, levels.Single(l => l.Name == "Hầm 1")));
            Assert.Equal(450.0, ProjectRules.StoreyHeight(project, levels.Single(l => l.Name == "Nền")));
            Assert.Empty(ProjectRules.Validate(project));

            // Không có Nền → mặt đất = ±0.000.
            List<BuildingLevel> plain = ProjectRules.Generate(0, new[] { 3600.0 }, null, null, new[] { 3000.0 });
            Assert.Equal(0, ProjectRules.GroundElevation(plain));
            Assert.True(ProjectRules.IsBasement(plain, plain[0]));
        }

        [Theory]
        [InlineData("+3.600", 3600)]
        [InlineData("-0,45", -450)]
        [InlineData("±0.000", 0)]
        [InlineData("-3", -3000)]
        [InlineData("3600", 3600)]
        [InlineData("-3000", -3000)]
        [InlineData("-3000mm", -3000)]
        [InlineData("2.5m", 2500)]
        [InlineData(" -6.300 ", -6300)]
        public void Cos_Text_Reads_Meters_Or_Millimetres(string text, double expected)
        {
            Assert.True(ProjectRules.TryParseCos(text, out double mm));
            Assert.Equal(expected, mm, 3);
        }

        [Theory]
        [InlineData("")]
        [InlineData("abc")]
        [InlineData("+")]
        public void Cos_Text_Rejects_Garbage(string text) => Assert.False(ProjectRules.TryParseCos(text, out _));

        [Fact]
        public void Storey_And_Wall_Height_Follow_Levels()
        {
            ProjectModel project = Townhouse();
            BuildingLevel second = project.Levels.Single(l => l.Name == "Tầng 2");
            BuildingLevel roof = project.Levels.Single(l => l.Name == "Mái");

            Assert.Equal(3600.0, ProjectRules.StoreyHeight(project, second));
            Assert.Equal(3200.0, ProjectRules.WallHeight(project, second));
            Assert.Null(ProjectRules.StoreyHeight(project, roof));

            second.BeamDepth = 500;
            Assert.Equal(3100.0, ProjectRules.WallHeight(project, second));
        }

        [Fact]
        public void Level_Settings_Feed_Legacy_Wall_Formula()
        {
            ProjectModel project = Townhouse();
            BuildingLevel second = project.Levels.Single(l => l.Name == "Tầng 2");

            LevelSettings levels = ProjectRules.ToLevelSettings(project, second);

            Assert.Equal(3600, levels.WallBaseElevation, 6);
            Assert.Equal(7200, levels.UpperSlabElevation, 6);
            Assert.Equal(3200, SettingsRules.ComputedWallHeight(levels), 6);
            LevelSettings roof = ProjectRules.ToLevelSettings(project, project.Levels.Single(l => l.Name == "Mái"));
            Assert.True(SettingsRules.ComputedWallHeight(roof) > 0);
        }

        [Theory]
        [InlineData(0, "±0.000")]
        [InlineData(3600, "+3.600")]
        [InlineData(-450, "-0.450")]
        [InlineData(14100.4, "+14.100")]
        public void Cos_Text_Uses_Meters_With_Sign(double elevation, string expected)
        {
            Assert.Equal(expected, ProjectRules.FormatCos(elevation));
        }

        [Fact]
        public void Legacy_Settings_Become_Two_Levels()
        {
            ProjectModel project = ProjectRules.FromLegacy(new LevelSettings { WallBaseElevation = 0, UpperSlabElevation = 3600, BeamDepth = 400 });

            Assert.Equal(new[] { "Tầng 1", "Tầng 2" }, project.Levels.Select(l => l.Name));
            Assert.Equal(400, project.DefaultBeamDepth, 6);
            Assert.Equal("Tầng 1", project.CurrentLevel!.Name);

            // Đọc lại lần nữa vẫn cùng Id → "tầng đang vẽ" chọn trên tab không bị mất.
            ProjectModel again = ProjectRules.FromLegacy(new LevelSettings { WallBaseElevation = 0, UpperSlabElevation = 3600, BeamDepth = 400 });
            Assert.Equal(project.Levels.Select(l => l.Id), again.Levels.Select(l => l.Id));
        }

        [Fact]
        public void Validate_Rejects_Duplicates_And_Deep_Beams()
        {
            ProjectModel project = Townhouse();
            Assert.Empty(ProjectRules.Validate(project));

            project.Levels[2].Elevation = project.Levels[1].Elevation;   // Tầng 2 trùng cos Tầng 1
            project.Levels[3].Name = "Tầng 1";
            project.Levels[4].BeamDepth = 5000;

            IReadOnlyList<string> errors = ProjectRules.Validate(project);
            Assert.Contains(errors, e => e.Contains("trùng cos"));
            Assert.Contains(errors, e => e.Contains("Trùng tên tầng"));
            Assert.Contains(errors, e => e.Contains("cao dầm"));
        }

        [Fact]
        public void Project_Roundtrips_Json_And_Current_Level_Defaults_To_Ground()
        {
            ProjectModel project = Townhouse();
            project.Info.Name = "Nhà phố 4 tầng";

            ProjectModel back = ProjectStorage.Serializer.Unwrap(ProjectStorage.Serializer.Wrap(project));

            Assert.Equal("Nhà phố 4 tầng", back.Info.Name);
            Assert.Equal(6, back.Levels.Count);
            Assert.Equal("Tầng 1", back.CurrentLevel!.Name);           // chưa chọn → tầng thấp nhất có cos ≥ 0
            Assert.Equal(4, back.Grid.AxesOf(GridMigration.VerticalGroupId).Count); // lưới mặc định
            ProjectModel legacy = JsonCodec.Deserialize<ProjectModel>("{\"levels\":[]}");
            Assert.NotNull(legacy.Info);
            Assert.NotNull(legacy.Grid);
        }
    }
}
