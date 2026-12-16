using System.Linq;
using System.Text;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Persistence
{
    public class TpaFolderLayoutTests
    {
        [Fact]
        public void SameName_Ignores_Case_And_Unicode_Form()
        {
            Assert.True(TpaFolderLayout.SameName("Thư viện", "thư VIỆN"));
            Assert.True(TpaFolderLayout.SameName("Tiêu chuẩn", "Tiêu chuẩn".Normalize(NormalizationForm.FormD)));
            Assert.False(TpaFolderLayout.SameName("Mẫu", "Mau"));
        }

        [Fact]
        public void HasData_Needs_Marker_Or_Known_Branch()
        {
            Assert.False(TpaFolderLayout.HasData(new[] { "abc.txt", "Ảnh" }));
            Assert.True(TpaFolderLayout.HasData(new[] { "tparch.json" }));
            Assert.True(TpaFolderLayout.HasData(new[] { "Mẫu".Normalize(NormalizationForm.FormD) }));
        }

        [Fact]
        public void Legacy_Plan_Maps_Every_Old_Folder()
        {
            var plan = TpaFolderLayout.LegacyPlan("A", "D");
            string Target(string end) => string.Join("/", plan.Single(s => s.Source.EndsWith(end)).Target);

            Assert.Equal("Thiết lập/state.json", Target("state.json"));
            Assert.Equal("Thiết lập/shortcuts.json", Target("shortcuts.json"));
            Assert.Equal("Thư viện/Ký hiệu", Target("Symbols"));
            Assert.Equal("Mẫu/Lưới trục", Target("Grids"));
            Assert.Equal("Mẫu/Dự án", Target("Templates"));
            Assert.Equal("Mẫu/Dự án/Sao lưu", Target("Backups"));
            Assert.Equal("Mẫu/Triển khai", Target("RoomDeploy"));
            Assert.Equal("Thư viện/Cửa", string.Join("/", plan.Single(s => s.Source == "D").Target));
            Assert.DoesNotContain(TpaFolderLayout.LegacyPlan("A", null), s => s.Target.Contains("Cửa"));
        }

        [Fact]
        public void Move_Plan_Copies_Each_Branch_And_Marker()
        {
            var plan = TpaFolderLayout.MovePlan("R");

            Assert.Equal(TpaFolderLayout.Branches.Count + 1, plan.Count);
            Assert.Contains(plan, s => !s.IsFolder && s.Target.Single() == TpaFolderLayout.MarkerFile);
        }

        [Fact]
        public void Package_Target_Uses_Old_Package_Folder_Names()
        {
            var target = TpaFolderLayout.PackageTarget("Symbols\\sub/a.dwg");

            Assert.NotNull(target);
            Assert.Equal(new[] { "Thư viện", "Ký hiệu" }, target!.Value.Key);
            Assert.Equal("sub/a.dwg", target.Value.Value);
            Assert.Null(TpaFolderLayout.PackageTarget("Symbols/"));
            Assert.Null(TpaFolderLayout.PackageTarget("ui.json"));
        }

        [Theory]
        [InlineData("Công ty A", "Công ty A.json")]
        [InlineData("  a:b*c?  ", "a b c.json")]
        [InlineData("...", null)]
        [InlineData("", null)]
        public void Standards_File_Name_Is_Safe(string name, string? expected) =>
            Assert.Equal(expected, TpaFolderLayout.StandardsFileName(name));

        [Fact]
        public void Info_Parse_Tolerates_Bad_Json()
        {
            Assert.Equal(string.Empty, TpaFolderInfo.Parse("{bad").Standards);
            Assert.Equal("X", TpaFolderInfo.Parse(new TpaFolderInfo { Standards = "X" }.Serialize()).Standards);
        }
    }
}
