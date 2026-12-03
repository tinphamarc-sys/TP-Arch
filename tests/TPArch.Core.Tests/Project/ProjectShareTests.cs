using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Grids;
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

        private static ProjectModel WithGrid(ProjectModel project, int vertical)
        {
            project.Grid = GridMigration.FromAxisGrid(new AxisGrid
            {
                Vertical = GridSpacing.ToAxes(Enumerable.Repeat(3000.0, vertical - 1).ToArray(), GridNames.Numbers(vertical)),
                Horizontal = GridSpacing.ToAxes(new[] { 4000.0, 4000.0, 4000.0 }, GridNames.Letters(4)),
            });
            return project;
        }

        [Fact]
        public void Unset_Default_Grid_Never_Overwrites_A_Real_Grid()
        {
            // 03/12 (KIMTON_T3): file tổng chưa dựng lưới (lưới mặc định 3 × 3), xref đã chuẩn hóa lưới thật → lưới mặc định KHÔNG phải mục của bộ.
            Dictionary<string, DataEnvelope> master = Records(Project());
            Assert.False(ProjectShareRules.Hashes(master).ContainsKey(ProjectShareRules.Grid));
            Assert.False(ProjectShareRules.Hashes(Records(new ProjectModel())).ContainsKey(ProjectShareRules.Info));
            Assert.False(ProjectShareRules.Hashes(Records(new ProjectModel())).ContainsKey(ProjectShareRules.Levels));

            Dictionary<string, DataEnvelope> xref = Records(WithGrid(Project(), 5));
            ProjectShare share = ProjectShareRules.Create("TONG.dwg", master, T0);
            ShareFile masterFile = File("TONG.dwg", share, master, T0.AddHours(5));
            ShareFile xrefFile = File("MB.dwg", ProjectShareRules.Join(masterFile, "TONG.dwg", "TONG.dwg"), xref, T0.AddHours(1));

            Assert.Empty(ProjectShareRules.JoinTakes(xrefFile, masterFile));
            Assert.True(ProjectShareRules.Plan(xrefFile, new[] { masterFile }, null).Empty);

            // Ngược lại: file tổng được báo nhận lưới của xref (chưa có → lấy).
            SharePlan plan = ProjectShareRules.Plan(masterFile, new[] { xrefFile }, null);
            ShareTake grid = Assert.Single(plan.Pending);
            Assert.Equal(ProjectShareRules.Grid, grid.Section);
            Assert.Equal(9, ProjectShareRules.Merge(master, plan.Pending).Project!.Grid.Axes.Count);
        }

        [Fact]
        public void Join_Fills_Only_Missing_Sections_And_Unions_Types()
        {
            Dictionary<string, DataEnvelope> master = Records(Project(3900), new[] { Wall("t1", "T100", 100), Wall("t2", "T200", 200) });
            ShareFile source = File("TONG.dwg", ProjectShareRules.Create("TONG.dwg", master, T0), master, T0);
            var own = new Dictionary<string, DataEnvelope>
            {
                [ProjectStorage.Key] = ProjectStorage.Serializer.Wrap(WithGrid(Project(3600), 4)),
                [WallTypeStorage.Key] = Records(Project(), new[] { Wall("t9", "T250", 250), Wall("t1", "T100", 100) })[WallTypeStorage.Key],
            };
            ShareFile self = File("MB.dwg", null, own, T0);

            List<ShareTake> takes = ProjectShareRules.JoinTakes(self, source);
            Assert.Equal(new[] { SettingsStorage.DictionaryKey, WallTypeStorage.Key }, takes.Select(t => t.Section).OrderBy(s => s, StringComparer.Ordinal));
            (Dictionary<string, DataEnvelope> records, ProjectModel? project) = ProjectShareRules.Merge(own, takes);
            Assert.Null(project); // tầng 3600 + lưới của xref giữ nguyên — không chép đè
            Assert.Equal(new[] { "T100", "T200", "T250" }, WallTypeStorage.Serializer.Unwrap(records[WallTypeStorage.Key]).Types.Select(t => t.Code).OrderBy(c => c));
        }

        [Fact]
        public void Edits_Flow_Both_Ways_After_Saving()
        {
            // Người dùng 03/12: sửa ở xref → Ctrl+S → file tổng báo; sửa ở file tổng → xref báo. Bản vẽ đang xem "có sửa" không làm nó luôn thắng.
            Dictionary<string, DataEnvelope> records = Records(WithGrid(Project(), 4));
            ProjectShare share = ProjectShareRules.Create("TONG.dwg", records, T0);
            ShareFile master = File("TONG.dwg", share, records, T0);
            List<ShareSection> masterSeen = ProjectShareRules.Clock(master, null, T0.AddHours(1));
            Assert.All(masterSeen, s => Assert.Equal(T0.Ticks, s.Modified));

            // Xref sửa lưới lúc 2h (đang mở trong phiên): giờ = lúc thấy đổi.
            ShareFile xrefBefore = File("MB.dwg", share, records, T0);
            List<ShareSection> xrefSeen = ProjectShareRules.Clock(xrefBefore, null, T0.AddHours(1));
            ShareFile xrefEdited = File("MB.dwg", share, Records(WithGrid(Project(), 5)), T0);
            xrefSeen = ProjectShareRules.Clock(xrefEdited, xrefSeen, T0.AddHours(2));
            Assert.Equal(T0.AddHours(2).Ticks, xrefSeen.Single(s => s.Key == ProjectShareRules.Grid).Modified);

            // Sang file tổng (giờ thay đổi của file tổng = bây giờ cũng không thắng): báo lưới của xref.
            ShareFile masterNow = ProjectShareRules.WithSections(File("TONG.dwg", share, records, T0.AddHours(3)), ProjectShareRules.Clock(master, masterSeen, T0.AddHours(3)));
            ShareFile xrefNow = ProjectShareRules.WithSections(xrefEdited, xrefSeen);
            ShareTake grid = Assert.Single(ProjectShareRules.Plan(masterNow, new[] { xrefNow }, null).Pending);
            Assert.Contains("thêm trục 5", grid.Lines.Single());
            Assert.True(ProjectShareRules.Plan(xrefNow, new[] { masterNow }, null).Empty);

            // File tổng bấm nhận → đóng dấu theo giờ của xref; rồi sửa tầng lúc 4h → xref được báo, không báo ngược lưới.
            Dictionary<string, DataEnvelope> masterAfter = Records(WithGrid(Project(), 5));
            ProjectShare stamped = ProjectShareRules.Stamp(masterNow.Share!, masterAfter, new[] { grid }, T0.AddHours(3));
            List<ShareSection> seen = ProjectShareRules.Clock(File("TONG.dwg", stamped, masterAfter, T0), masterSeen, T0.AddHours(3));
            Assert.Equal(T0.AddHours(2).Ticks, seen.Single(s => s.Key == ProjectShareRules.Grid).Modified);
            Dictionary<string, DataEnvelope> masterLevels = Records(WithGrid(Project(4200), 5));
            seen = ProjectShareRules.Clock(File("TONG.dwg", stamped, masterLevels, T0), seen, T0.AddHours(4));
            ShareFile masterLater = ProjectShareRules.WithSections(File("TONG.dwg", stamped, masterLevels, T0), seen);
            ShareTake levels = Assert.Single(ProjectShareRules.Plan(xrefNow, new[] { masterLater }, null).Pending);
            Assert.Equal(ProjectShareRules.Levels, levels.Section);
            Assert.True(ProjectShareRules.Plan(masterLater, new[] { xrefNow }, null).Empty);
        }

        [Fact]
        public void Unstamped_Edit_Is_Never_Older_Than_Its_Stamp()
        {
            Dictionary<string, DataEnvelope> records = Records(Project());
            ProjectShare share = ProjectShareRules.Create("A.dwg", records, T0.AddHours(5));
            ShareFile edited = File("A.dwg", share, Records(Project(4000)), T0); // file lưu lần cuối TRƯỚC lần ghi dấu
            Assert.True(ProjectShareRules.Modified(edited, ProjectShareRules.Levels, ProjectShareRules.Hashes(edited.Records)[ProjectShareRules.Levels]) > T0.AddHours(5).Ticks);
        }
        [Fact]
        public void Tool_Write_Stamps_Only_Changed_Sections_Now()
        {
            Dictionary<string, DataEnvelope> records = Records(WithGrid(Project(), 4));
            ProjectShare share = ProjectShareRules.Create("A.dwg", records, T0);
            ProjectModel levelSwitch = WithGrid(Project(), 4);
            levelSwitch.CurrentLevelId = "l2"; // đổi tầng đang vẽ: không phải thay đổi của bộ
            Assert.Null(ProjectShareRules.Touch(share, ProjectStorage.Key, ProjectStorage.Serializer.Wrap(levelSwitch), T0.AddHours(1)));
            Assert.Null(ProjectShareRules.Touch(share, "TPA_INDEX", ProjectStorage.Serializer.Wrap(levelSwitch), T0.AddHours(1)));

            ProjectShare? touched = ProjectShareRules.Touch(share, ProjectStorage.Key, ProjectStorage.Serializer.Wrap(WithGrid(Project(), 6)), T0.AddHours(2));
            Assert.Equal(T0.AddHours(2).Ticks, touched!.Section(ProjectShareRules.Grid)!.Modified);
            Assert.Equal(T0.Ticks, touched.Section(ProjectShareRules.Levels)!.Modified);

            // Lưới về mặc định (người dùng xóa lưới) → mục bỏ khỏi bộ, không chép lưới trống sang file khác.
            ProjectShare? cleared = ProjectShareRules.Touch(touched, ProjectStorage.Key, ProjectStorage.Serializer.Wrap(Project()), T0.AddHours(3));
            Assert.Null(cleared!.Section(ProjectShareRules.Grid));
        }

    }
}
