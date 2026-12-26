using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Đổi tên mặt cắt của bộ triển khai: mọi dữ liệu theo tên đi theo tên mới (24/12).</summary>
    public class DeployRenamesTests
    {
        private static List<RoomDeployElevation> Sections(params string[] names) => names
            .Select(n => new RoomDeployElevation { Name = n.TrimStart('-'), Enabled = !n.StartsWith("-", StringComparison.Ordinal) }).ToList(); // "-B" = đang tắt

        private static Dictionary<string, string> Map(params string[] pairs) => pairs
            .Select(p => p.Split('>')).ToDictionary(p => p[0], p => p[1], StringComparer.Ordinal);

        private static RoomDeploy Deploy()
        {
            var deploy = new RoomDeploy { Elevations = Sections("A", "B", "C") };
            deploy.SheetHandles.AddRange(new long[] { 10, 11, 12 });
            deploy.SheetKeys.AddRange(new[] { "plan", "A", "B" });
            deploy.SheetLayout.Add(new DeploySheetPlace { Key = "plan", Handle = 10 });
            deploy.SheetLayout.Add(new DeploySheetPlace { Key = "A", Handle = 11, X = 5000 });
            deploy.SheetLayout.Add(new DeploySheetPlace { Key = "B", Handle = 12, X = 9000 });
            deploy.ViewSheets.Add(new DeployViewSheet { Key = "A", Paper = "A2", Scale = 20 });
            deploy.DetailScales.Add(new DeployViewSheet { Key = "B", Scale = 10 });
            deploy.ViewShifts.Add(new DeployViewShift { Key = RoomDeploy.OthersKey, X = 1 });
            deploy.ViewShifts.Add(new DeployViewShift { Key = "A", Pinned = true, X = 111 });
            deploy.ViewShifts.Add(new DeployViewShift { Key = "B", Pinned = true, X = 222 });
            deploy.HiddenParts.AddRange(new[] { "plan/tag", "A/note", "B/level" });
            deploy.Notes.Add(new DeployNoteSetting { Key = DeployNoteRules.Key("A", "wall") });
            deploy.LevelMarks.Add(new DeployLevelMarkSetting { Key = LevelMarkRules.Shared });
            deploy.LevelMarks.Add(new DeployLevelMarkSetting { Key = LevelMarkRules.MarkKey("B", LevelMarkRules.Floor) });
            deploy.ItemKeys.AddRange(new[] { "1A=plan/L/k1", "1B=A/L/k2", "1C=B/D/k3" });
            deploy.RemovedKeys.AddRange(new[] { "A/D/k4", "plan/T/k5" });
            deploy.Frame.Targets.AddRange(new[] { "plan", "B" });
            deploy.Markup.LastSlots = new List<string> { "A", "B", "C", string.Empty };
            return deploy;
        }

        [Fact]
        public void Names_Are_Matched_By_Order()
        {
            Assert.Equal(Map("A>1"), DeployRenames.Between(Sections("A", "B"), Sections("1", "B")));
            Assert.Equal(Map("A>B", "B>A"), DeployRenames.Between(Sections("A", "-B"), Sections("B", "-A")));
            Assert.Empty(DeployRenames.Between(Sections("A", "B"), Sections("A", "B")));
            Assert.Empty(DeployRenames.Between(Sections("A"), Sections("A", "B"))); // số mặt cắt khác → không đoán
            Assert.Empty(DeployRenames.Between(null, Sections("A")));
        }

        [Fact]
        public void Names_The_Tool_Uses_And_Blank_Names_Are_Never_Mapped()
        {
            Assert.Empty(DeployRenames.Between(Sections("A"), Sections("plan")));
            Assert.Empty(DeployRenames.Between(Sections("A"), Sections("markup")));
            Assert.Empty(DeployRenames.Between(Sections("A"), Sections(string.Empty)));
            Assert.Empty(DeployRenames.Between(Sections(string.Empty), Sections("A")));
        }

        [Fact]
        public void Drawn_View_Belongs_To_The_Section_That_Is_On()
        {
            // Dữ liệu cũ có thể có hai mặt cắt cùng tên (một cái tắt): đổi tên cái TẮT không kéo hình của cái bật.
            Assert.Empty(DeployRenames.Between(Sections("-A", "A"), Sections("-E", "A")));
            Assert.Equal(Map("A>E"), DeployRenames.Between(Sections("-A", "A"), Sections("-A", "E")));
        }

        [Fact]
        public void Every_Keyed_Part_Follows_The_New_Name()
        {
            RoomDeploy deploy = Deploy();
            DeployRenames.Apply(deploy, Map("A>1"));

            Assert.Equal(new[] { "plan", "1", "B" }, deploy.SheetKeys);
            Assert.Equal(new long[] { 10, 11, 12 }, deploy.SheetHandles);
            Assert.Equal(new[] { ("plan", 10L), ("1", 11L), ("B", 12L) }, deploy.SheetLayout.Select(p => (p.Key, p.Handle)));
            Assert.Equal("A2", deploy.ViewSheet("1")!.Paper);
            Assert.Equal(10, deploy.DetailScale("B"));
            Assert.Equal(new[] { ("*", 1.0), ("1", 111.0), ("B", 222.0) }, deploy.ViewShifts.Select(v => (v.Key, v.X)));
            Assert.Equal(new[] { "plan/tag", "1/note", "B/level" }, deploy.HiddenParts);
            Assert.NotNull(deploy.Note("1", "wall"));
            Assert.Equal(new[] { "*", "B/floor" }, deploy.LevelMarks.Select(m => m.Key));
            Assert.Equal(new[] { "1A=plan/L/k1", "1B=1/L/k2", "1C=B/D/k3" }, deploy.ItemKeys);
            Assert.Equal(new[] { "1/D/k4", "plan/T/k5" }, deploy.RemovedKeys);
            Assert.Equal(new[] { "plan", "B" }, deploy.Frame.Targets);
            Assert.Equal(new[] { "A", "B", "C", string.Empty }, deploy.Markup.LastSlots); // chữ đang có trên bản vẽ
        }

        [Fact]
        public void Two_Sections_Can_Swap_Names()
        {
            RoomDeploy deploy = Deploy();
            DeployRenames.Apply(deploy, Map("A>B", "B>A"));

            Assert.Equal(new[] { "plan", "B", "A" }, deploy.SheetKeys);
            Assert.Equal(new[] { ("*", 1.0), ("B", 111.0), ("A", 222.0) }, deploy.ViewShifts.Select(v => (v.Key, v.X)));
            Assert.Equal(new[] { "plan/tag", "B/note", "A/level" }, deploy.HiddenParts);
            Assert.Equal(new[] { "1A=plan/L/k1", "1B=B/L/k2", "1C=A/D/k3" }, deploy.ItemKeys);
            Assert.Equal(new[] { "plan", "A" }, deploy.Frame.Targets);
            Assert.Equal(new Vector2(111, 0), deploy.ViewOrigin("B", false, Vector2.Zero, Vector2.Zero));
        }

        [Fact]
        public void Leftovers_Of_A_Taken_Name_Are_Dropped()
        {
            // "B" không còn mặt cắt nào mang (đã bỏ khỏi danh sách) nhưng dữ liệu còn sót → A đổi thành B không được nhận khung / chỗ của B cũ.
            RoomDeploy deploy = Deploy();
            DeployRenames.Apply(deploy, Map("A>B"));

            Assert.Equal(new[] { "plan", "B" }, deploy.SheetKeys);
            Assert.Equal(new long[] { 10, 11 }, deploy.SheetHandles);
            Assert.Equal(new[] { 10L, 11L }, deploy.SheetLayout.Select(p => p.Handle));
            Assert.Equal(new[] { 1.0, 111.0 }, deploy.ViewShifts.Select(v => v.X));
            Assert.Equal(new[] { "plan/tag", "B/note" }, deploy.HiddenParts);
            Assert.Equal(0, deploy.DetailScale("B"));
            Assert.Equal(new[] { "*" }, deploy.LevelMarks.Select(m => m.Key));
            Assert.Equal(new[] { "1A=plan/L/k1", "1B=B/L/k2" }, deploy.ItemKeys);
            Assert.Equal(new[] { "plan" }, deploy.Frame.Targets);
        }

        [Fact]
        public void Copied_Set_And_Names_With_A_Slash_Are_Handled()
        {
            var deploy = new RoomDeploy { Views = new List<string> { "A/KT", "A" } };
            deploy.HiddenParts.AddRange(new[] { "A/note", "A/KT/note" });
            DeployRenames.Apply(deploy, Map("A/KT>2", "A>1"));

            Assert.Equal(new[] { "2", "1" }, deploy.Views);
            Assert.Equal(new[] { "1/note", "2/note" }, deploy.HiddenParts);
            Assert.Equal("1/L/k1", DeployRenames.Key(Map("A>1"), "A/L/k1"));
            Assert.Equal("AB/L/k1", DeployRenames.Key(Map("A>1"), "AB/L/k1")); // không lấy nhầm tên bắt đầu giống
            Assert.Equal("A", DeployRenames.Key(Map("A>1"), "A")); // khóa chung không có "/" → không phải khóa món
            Assert.Equal("1", DeployRenames.View(Map("A>1"), "A"));
        }

        [Fact]
        public void Renamed_Tag_Keeps_Everything_Else()
        {
            var tag = new DeployTag { DeployId = "d", View = "A", Role = "Cut", SourceKind = "wall", SourceId = "w1", Key = "A/L/k1", Fingerprint = "F", Ref = new Vector2(1, 2), Note = "n", Sig = "s" };
            DeployTag moved = tag.WithView("1", "1/L/k1");

            Assert.Equal(("1", "1/L/k1"), (moved.View, moved.Key));
            Assert.Equal(("d", "Cut", "wall", "w1", "F", "n", "s"), (moved.DeployId, moved.Role, moved.SourceKind, moved.SourceId, moved.Fingerprint, moved.Note, moved.Sig));
            Assert.Equal(new Vector2(1, 2), moved.Ref);
            Assert.Equal("A", tag.View);
        }
    }
}
