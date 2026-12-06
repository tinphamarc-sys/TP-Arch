using System.Collections.Generic;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using TPArch.Core.Sheets;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Ký hiệu cos / tên bản vẽ / khung tên là block có thuộc tính, áp sửa (ADR-0011, spec interop I7).</summary>
    public class SymbolObjectsTests
    {
        private static FieldChange Attr(string tag, string after) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = tag, Before = string.Empty, After = after };

        private static ProjectModel Project()
        {
            var project = new ProjectModel();
            project.Levels.Clear();
            project.Levels.Add(new BuildingLevel("Tầng 1", 0) { Id = "t1" });
            project.Levels.Add(new BuildingLevel("Tầng 2", 3600) { Id = "t2" });
            return project;
        }

        [Fact]
        public void Block_Names_Have_Prefix_And_Differ_By_Id()
        {
            Assert.StartsWith("TPA_KHCOS_", SymbolObjects.BlockName(SymbolObjects.LevelMarkPrefix, "a"));
            Assert.NotEqual(SymbolObjects.BlockName(SymbolObjects.PlanTitlePrefix, "a"), SymbolObjects.BlockName(SymbolObjects.PlanTitlePrefix, "b"));
            Assert.Equal("TPA_KHUNG_A1N", SheetObjects.BlockName(new SheetFrame { Paper = "A1", Landscape = true, Scale = 100 }));
        }

        [Fact]
        public void Level_Mark_Cos_Matching_A_Level_Moves_To_That_Level()
        {
            var mark = new LevelMark { LevelId = "t1", Offset = -50 };

            SymbolSyncResult result = SymbolObjects.ApplyLevelMark(mark, new[] { Attr(SymbolAttributeTags.Level, "+3.600") }, Project());

            Assert.True(result.Changed);
            Assert.Equal("t2", mark.LevelId);
            Assert.Equal(0, mark.Offset, 6);
        }

        [Fact]
        public void Level_Mark_Other_Cos_Becomes_Offset()
        {
            var mark = new LevelMark { LevelId = "t1" };

            SymbolSyncResult result = SymbolObjects.ApplyLevelMark(mark, new[] { Attr(SymbolAttributeTags.Level, "-0.050") }, Project());

            Assert.True(result.Ok);
            Assert.Equal("t1", mark.LevelId);
            Assert.Equal(-50, mark.Offset, 6);
            Assert.NotEmpty(result.Notes);
        }

        [Fact]
        public void Free_Or_Orphan_Level_Mark_Keeps_The_Typed_Cos()
        {
            var free = new LevelMark { LevelId = string.Empty, Offset = 0 };
            SymbolSyncResult result = SymbolObjects.ApplyLevelMark(free, new[] { Attr(SymbolAttributeTags.Level, "+1.250") }, Project());
            Assert.True(result.Ok);
            Assert.True(result.Changed);
            Assert.Equal(string.Empty, free.LevelId);
            Assert.Equal(1250, free.Offset, 6);

            var orphan = new LevelMark { LevelId = "đã-xóa" }; // tầng đã xóa → thành cos tự do, không từ chối (ADR-0025)
            Assert.True(SymbolObjects.ApplyLevelMark(orphan, new[] { Attr(SymbolAttributeTags.Level, "-0.450") }, Project()).Ok);
            Assert.Equal(string.Empty, orphan.LevelId);
            Assert.Equal(-450, orphan.Offset, 6);
        }

        [Fact]
        public void Level_Mark_Bad_Cos_Is_Error()
        {
            var mark = new LevelMark { LevelId = "t1" };

            Assert.False(SymbolObjects.ApplyLevelMark(mark, new[] { Attr(SymbolAttributeTags.Level, "cao") }, Project()).Ok);
            Assert.Equal(0, mark.Offset, 6);
        }

        [Fact]
        public void Plan_Title_Custom_Then_Back_To_Automatic()
        {
            ProjectModel project = Project();
            var view = new PlanView { LevelId = "t1", Scale = 100 };
            string automatic = ViewRules.PlanTitle(project, view);

            SymbolObjects.ApplyPlanTitle(view, new[] { Attr(SymbolAttributeTags.Title, "MẶT BẰNG BỐ TRÍ"), Attr(SymbolAttributeTags.Scale, "TL 1:50") }, project);
            Assert.Equal("MẶT BẰNG BỐ TRÍ", view.Title);
            Assert.Equal(50, view.Scale, 6);

            SymbolObjects.ApplyPlanTitle(view, new[] { Attr(SymbolAttributeTags.Title, automatic) }, project);
            Assert.Equal(string.Empty, view.Title);
        }

        [Theory]
        [InlineData("TL 1:50", 50)]
        [InlineData("1/25", 25)]
        [InlineData("200", 200)]
        public void Scale_Text_Parses(string text, double expected)
        {
            Assert.True(SymbolObjects.TryParseScale(text, out double scale));
            Assert.Equal(expected, scale, 6);
        }

        [Fact]
        public void Bad_Scale_Is_Error()
        {
            Assert.False(SymbolObjects.TryParseScale("2:50", out _));
            Assert.False(SymbolObjects.ApplyPlanTitle(new PlanView(), new[] { Attr(SymbolAttributeTags.Scale, "abc") }, Project()).Ok);
        }

        [Fact]
        public void Sheet_Name_And_Date_Apply_Number_And_Project_Info_Are_Notes()
        {
            var sheet = new SheetFrame { Name = "Mặt bằng", Number = "KT-01" };

            SheetSyncResult result = SheetObjects.Apply(sheet, new[]
            {
                Attr(SheetAttributeTags.Name, "Mặt bằng tầng 1"),
                Attr(SheetAttributeTags.Date, "25/10/2026"),
                Attr(SheetAttributeTags.Number, "KT-09"),
                Attr(SheetAttributeTags.Owner, "Ông A"),
            });

            Assert.True(result.Changed);
            Assert.Equal("Mặt bằng tầng 1", sheet.Name);
            Assert.Equal("25/10/2026", sheet.Date);
            Assert.Equal("KT-01", sheet.Number);
            Assert.Equal("Ông A", result.ProjectEdits[SheetAttributeTags.Owner]);
            Assert.Equal(2, result.Notes.Count);
        }

        [Fact]
        public void Sheet_Frame_Values_Come_From_Keyed_Texts()
        {
            var sheet = new SheetFrame { Name = "Mặt bằng", Number = "KT-01", Paper = "A3", Scale = 100, Date = "" };

            Dictionary<string, string> values = SheetObjects.Values(SheetRules.Frame(sheet, new TitleInfo { Project = "Nhà phố" }));

            Assert.Equal("KT-01", values[SheetAttributeTags.Number]);
            Assert.Equal("MẶT BẰNG", values[SheetAttributeTags.Name]);
            Assert.Equal("NHÀ PHỐ", values[SheetAttributeTags.Project]);
            Assert.True(values.ContainsKey(SheetAttributeTags.Date)); // ô trống vẫn có thuộc tính để đối tác điền
        }
    }
}
