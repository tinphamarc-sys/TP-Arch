using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Bộ dữ liệu chung file tổng + xref (spec project-share.md, 03/12).</summary>
    public class ProjectShareTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);

        private static ProjectModel Project(double level2 = 3600, string code = "KT")
        {
            var project = new ProjectModel();
            project.Info.Code = code;
            project.Levels = new List<BuildingLevel> { new BuildingLevel("Tầng 1", 0) { Id = "l1" }, new BuildingLevel("Tầng 2", level2) { Id = "l2" } };
            project.CurrentLevelId = "l1";
            return project;
        }

        private static Dictionary<string, DataEnvelope> Records(ProjectModel project, IEnumerable<WallType>? walls = null, ProjectSettings? settings = null)
        {
            var records = new Dictionary<string, DataEnvelope>
            {
                [ProjectStorage.Key] = ProjectStorage.Serializer.Wrap(project),
                [SettingsStorage.DictionaryKey] = SettingsStorage.Serializer.Wrap(settings ?? new ProjectSettings()),
            };
            if (walls != null)
            {
                var set = new WallTypeSet();
                set.Types.AddRange(walls);
                records[WallTypeStorage.Key] = WallTypeStorage.Serializer.Wrap(set);
            }

            return records;
        }

        private static WallType Wall(string id, string code, double thickness) => new WallType { Id = id, Code = code, Thickness = thickness };

        private static ShareFile File(string name, ProjectShare? share, IReadOnlyDictionary<string, DataEnvelope> records, DateTime changed) =>
            new ShareFile(name, @"C:\du an\" + name, share, records, changed);

        [Fact]
        public void New_Set_Then_Join_Gives_Same_Id_And_Hashes()
        {
            Dictionary<string, DataEnvelope> records = Records(Project());
            ProjectShare main = ProjectShareRules.Create("TONG.dwg", records, T0);
            Assert.NotEmpty(main.Id);
            Assert.Equal("TONG.dwg", main.MainName);
            Assert.Contains(main.Sections, s => s.Key == ProjectShareRules.Levels && s.Modified == T0.Ticks);

            ShareFile source = File("TONG.dwg", main, records, T0.AddDays(1));
            ProjectShare joined = ProjectShareRules.Join(source, "..\\TONG.dwg", "..\\TONG.dwg");
            Assert.Equal(main.Id, joined.Id);
            Assert.Equal(new[] { "..\\TONG.dwg" }, joined.Sources);
            Assert.Equal(main.Sections.Select(s => s.Hash), joined.Sections.Select(s => s.Hash));
            Assert.Equal(ProjectShareRules.GroupKey(source), ProjectShareRules.GroupKey(File("XREF.dwg", joined, Records(Project()), T0)));

            ProjectShare read = ProjectShareStorage.Serializer.Unwrap(ProjectShareStorage.Serializer.Wrap(joined));
            Assert.Equal(joined.Sections.Count, read.Sections.Count);
        }

        [Fact]
        public void Newer_Level_Change_Waits_For_A_Click_Settings_Come_Quietly()
        {
            Dictionary<string, DataEnvelope> mine = Records(Project());
            ProjectShare share = ProjectShareRules.Create("TONG.dwg", mine, T0);
            var newSettings = new ProjectSettings { PaperTextHeightMm = 3.5 };
            Dictionary<string, DataEnvelope> theirs = Records(Project(level2: 3900), settings: newSettings);

            SharePlan plan = ProjectShareRules.Plan(File("XREF.dwg", share, mine, T0), new[] { File("TONG.dwg", share, theirs, T0.AddHours(2)) }, null);

            ShareTake levels = Assert.Single(plan.Pending);
            Assert.Equal(ProjectShareRules.Levels, levels.Section);
            Assert.Contains("Tầng 2: cos 3600 → 3900", levels.Lines);
            Assert.Equal(SettingsStorage.DictionaryKey, Assert.Single(plan.Quiet).Section);

            (Dictionary<string, DataEnvelope> records, ProjectModel? project) = ProjectShareRules.Merge(mine, plan.Pending.Concat(plan.Quiet));
            Assert.Equal(3900, project!.Levels.Single(l => l.Id == "l2").Elevation);
            Assert.Equal("l1", project.CurrentLevelId);
            Assert.Equal(3.5, SettingsStorage.Serializer.Unwrap(records[SettingsStorage.DictionaryKey]).PaperTextHeightMm);
        }

        [Fact]
        public void Last_Edit_Wins_And_Unchanged_Sides_Do_Nothing()
        {
            Dictionary<string, DataEnvelope> base_ = Records(Project());
            ProjectShare share = ProjectShareRules.Create("TONG.dwg", base_, T0);

            // Hai bên giống nhau → không có gì.
            Assert.True(ProjectShareRules.Plan(File("A.dwg", share, base_, T0.AddDays(1)), new[] { File("B.dwg", share, Records(Project()), T0.AddDays(2)) }, null).Empty);

            // Cả hai sửa tầng 2: bên sửa sau thắng (câu 6).
            ShareFile a = File("A.dwg", share, Records(Project(3700)), T0.AddHours(5));
            ShareFile b = File("B.dwg", share, Records(Project(3800)), T0.AddHours(3));
            Assert.Empty(ProjectShareRules.Plan(a, new[] { b }, null).Pending);
            Assert.Single(ProjectShareRules.Plan(b, new[] { a }, null).Pending);

            // Bên kia sửa từ trước khi tool ghi dấu bên này → không lấy đè.
            ProjectShare stamped = ProjectShareRules.Stamp(share, a.Records, null, T0.AddHours(6));
            Assert.Empty(ProjectShareRules.Plan(File("A.dwg", stamped, a.Records, T0.AddHours(6)), new[] { b }, null).Pending);
        }

        [Fact]
        public void Other_Project_And_Same_File_Are_Ignored()
        {
            Dictionary<string, DataEnvelope> mine = Records(Project());
            ProjectShare share = ProjectShareRules.Create("A.dwg", mine, T0);
            ProjectShare other = ProjectShareRules.Create("X.dwg", mine, T0);
            ShareFile self = File("A.dwg", share, mine, T0);
            Assert.True(ProjectShareRules.Plan(self, new[] { File("X.dwg", other, Records(Project(4000)), T0.AddDays(3)) }, null).Empty);
            Assert.True(ProjectShareRules.Plan(self, new[] { File("A.dwg", share, Records(Project(4000)), T0.AddDays(3)) }, null).Empty);
            Assert.True(ProjectShareRules.Plan(File("A.dwg", null, mine, T0), new[] { File("B.dwg", share, Records(Project(4000)), T0.AddDays(3)) }, null).Empty);
        }

        [Fact]
        public void Type_Change_Waits_Only_When_The_Type_Is_Used()
        {
            Dictionary<string, DataEnvelope> mine = Records(Project(), new[] { Wall("t1", "T100", 100), Wall("t2", "T200", 200) });
            ProjectShare share = ProjectShareRules.Create("A.dwg", mine, T0);
            ShareFile other = File("B.dwg", share, Records(Project(), new[] { Wall("t1", "T100", 100), Wall("t2", "T200", 220), Wall("t3", "T300", 300) }), T0.AddDays(1));

            SharePlan unused = ProjectShareRules.Plan(File("A.dwg", share, mine, T0), new[] { other }, new HashSet<string> { "t1" });
            ShareTake quiet = Assert.Single(unused.Quiet);
            Assert.Equal(new[] { "Kiểu tường T200: đổi", "Kiểu tường T300: thêm" }, quiet.Lines);

            SharePlan used = ProjectShareRules.Plan(File("A.dwg", share, mine, T0), new[] { other }, new HashSet<string> { "t2" });
            Assert.Contains("Kiểu tường T200: đổi (đang dùng)", Assert.Single(used.Pending).Lines);
        }

        [Fact]
        public void Project_Code_Change_Is_A_Drawing_Change_Other_Info_Is_Quiet()
        {
            Dictionary<string, DataEnvelope> mine = Records(Project());
            ProjectShare share = ProjectShareRules.Create("A.dwg", mine, T0);
            ProjectModel renamed = Project();
            renamed.Info.Name = "Kim Tôn";
            SharePlan quiet = ProjectShareRules.Plan(File("A.dwg", share, mine, T0), new[] { File("B.dwg", share, Records(renamed), T0.AddDays(1)) }, null);
            Assert.Equal(ProjectShareRules.Info, Assert.Single(quiet.Quiet).Section);
            Assert.Equal("Kim Tôn", ProjectShareRules.Merge(mine, quiet.Quiet).Project!.Info.Name);

            SharePlan code = ProjectShareRules.Plan(File("A.dwg", share, mine, T0), new[] { File("B.dwg", share, Records(Project(code: "KT2")), T0.AddDays(1)) }, null);
            Assert.Contains("Mã dự án: KT → KT2", Assert.Single(code.Pending).Lines);
        }

        [Fact]
        public void Broken_Or_Newer_Records_Are_Skipped_Without_Errors()
        {
            Dictionary<string, DataEnvelope> mine = Records(Project());
            ProjectShare share = ProjectShareRules.Create("A.dwg", mine, T0);
            var broken = new Dictionary<string, DataEnvelope>
            {
                [ProjectStorage.Key] = new DataEnvelope(ProjectStorage.DataType, 1, "{không phải json"),
                [SettingsStorage.DictionaryKey] = new DataEnvelope(SettingsStorage.DataType, 999, "{}"),
                [WallTypeStorage.Key] = new DataEnvelope("tpa.khac", 1, "{}"),
            };
            Assert.Empty(ProjectShareRules.Hashes(broken));
            Assert.True(ProjectShareRules.Plan(File("A.dwg", share, mine, T0), new[] { File("B.dwg", share, broken, T0.AddDays(1)) }, null).Empty);
            Assert.Empty(ProjectShareRules.Merge(mine, Array.Empty<ShareTake>()).Records);

            ProjectShare old = JsonCodec.Deserialize<ProjectShare>("{\"id\":\"x\"}");
            Assert.True(old.Sections.Count == 0 && old.Sources.Count == 0 && old.MainName.Length == 0);
        }

        [Fact]
        public void Relative_Paths_Survive_Copying_The_Project_Folder()
        {
            string rel = ProjectShareRules.Relative(@"D:\DA\4.FITOUT\CAD\TONG.dwg", @"D:\DA\1.XREF\MB.dwg");
            Assert.Equal(@"..\..\1.XREF\MB.dwg", rel);
            Assert.Equal(@"E:\Copy\DA\1.XREF\MB.dwg", ProjectShareRules.Resolve(@"E:\Copy\DA\4.FITOUT\CAD\TONG.dwg", rel));
            Assert.Equal(@"C:\X\MB.dwg", ProjectShareRules.Relative(@"D:\DA\TONG.dwg", @"C:\X\MB.dwg")); // khác ổ đĩa → đầy đủ
            Assert.Equal(string.Empty, ProjectShareRules.Resolve(string.Empty, "a.dwg"));
            Assert.True(ProjectShareRules.SamePath(@"D:\DA\X\..\TONG.dwg", @"d:\da\tong.dwg"));
            Assert.Equal(@"..\XREF\MB.dwg", ProjectShareRules.Relative(@"\\may\du an\TONG\a.dwg", @"\\MAY\du an\XREF\MB.dwg")); // ổ mạng
            Assert.Equal(@"D:\DA\b.dwg", ProjectShareRules.Resolve(@"D:\DA\a.dwg", @"D:/DA/x/../b.dwg"));
            Assert.Equal("MB.dwg", ProjectShareRules.Relative(@"D:\DA\TONG.dwg", @"D:\DA\MB.dwg"));
        }
    }
}
