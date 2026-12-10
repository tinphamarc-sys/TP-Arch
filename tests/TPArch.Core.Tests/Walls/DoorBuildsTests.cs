using System.Collections.Generic;
using System.IO;
using System.Linq;
using TPArch.Core.Persistence;
using TPArch.Core.Tests.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    public class DoorBuildsTests
    {
        [Fact]
        public void Construction_Is_Per_Code_Case_Insensitive_And_Blank_Removes()
        {
            var set = new DoorBuildSet();

            Assert.True(DoorBuildRules.Set(set, "D1", "  Cửa nhôm hệ 55; kính 8 ly  "));
            Assert.Equal("Cửa nhôm hệ 55; kính 8 ly", DoorBuildRules.Get(set, "d1"));
            Assert.False(DoorBuildRules.Set(set, "d1", "Cửa nhôm hệ 55; kính 8 ly")); // không đổi
            Assert.Equal(string.Empty, DoorBuildRules.Get(set, "D2"));
            Assert.True(DoorBuildRules.Set(set, "D1", "   "));
            Assert.Empty(set.Codes);
            Assert.False(DoorBuildRules.Set(set, "  ", "x")); // không có mã: bỏ qua
        }

        [Fact]
        public void Renaming_A_Code_Carries_Its_Construction_Unless_The_New_Code_Has_One()
        {
            var set = new DoorBuildSet();
            DoorBuildRules.Set(set, "D7", "Gỗ");
            DoorBuildRules.Set(set, "D2", "Nhôm");

            Assert.True(DoorBuildRules.Rename(set, "D7", "DV-01"));
            Assert.Equal("Gỗ", DoorBuildRules.Get(set, "dv-01"));
            Assert.False(DoorBuildRules.Rename(set, "D7", "D2"));
            Assert.Equal("Nhôm", DoorBuildRules.Get(set, "D2"));
        }

        [Fact]
        public void Set_Round_Trips_And_Stays_Case_Insensitive()
        {
            var set = new DoorBuildSet();
            DoorBuildRules.Set(set, "S1", "Cửa sổ lùa");

            DoorBuildSet back = DoorBuildRules.Serializer.Unwrap(DoorBuildRules.Serializer.Wrap(set));

            Assert.Equal("Cửa sổ lùa", DoorBuildRules.Get(back, "s1"));
        }

        [Fact]
        public void Mine_Comes_First_Newest_On_Top_Without_Duplicates()
        {
            var builtIn = new List<DoorBuildPreset> { new DoorBuildPreset { Name = "Nhôm", Text = "Cửa nhôm hệ 55" }, new DoorBuildPreset { Name = "Gỗ", Text = "Cửa gỗ" } };
            List<string> mine = DoorBuildRules.AddMine(null, "Cửa gỗ");
            mine = DoorBuildRules.AddMine(mine, "Cửa thép; sơn tĩnh điện");
            mine = DoorBuildRules.AddMine(mine, " cửa gỗ "); // trùng (hoa thường) → lên đầu, không nhân đôi

            Assert.Equal(new[] { "cửa gỗ", "Cửa thép; sơn tĩnh điện" }, mine.ToArray());
            List<DoorBuildPreset> merged = DoorBuildRules.Merge(mine, builtIn);
            Assert.Equal(new[] { "cửa gỗ", "Cửa thép", "Nhôm" }, merged.Select(p => p.Name).ToArray()); // "Cửa gỗ" có sẵn trùng mẫu riêng → hiện một lần
            Assert.True(merged[0].Mine);
            Assert.False(merged[2].Mine);
            Assert.Equal(new[] { "Cửa thép; sơn tĩnh điện" }, DoorBuildRules.RemoveMine(mine, "CỬA GỖ").ToArray());
        }

        [Fact]
        public void Mine_Is_Capped()
        {
            List<string> mine = new List<string>();
            for (int i = 0; i < DoorBuildRules.MaxMine + 5; i++)
            {
                mine = DoorBuildRules.AddMine(mine, "Mẫu " + i);
            }

            Assert.Equal(DoorBuildRules.MaxMine, mine.Count);
            Assert.Equal("Mẫu " + (DoorBuildRules.MaxMine + 4), mine[0]);
        }

        [Fact]
        public void Short_Name_Uses_First_Clause()
        {
            Assert.Equal("Cửa nhôm hệ 55", DoorBuildRules.NameOf("Cửa nhôm hệ 55; kính cường lực 8 ly"));
            Assert.True(DoorBuildRules.NameOf(new string('a', 100)).Length <= DoorBuildRules.MineNameLength);
        }

        [Fact]
        public void Broken_Or_Missing_Presets_File_Gives_Empty_List()
        {
            Assert.Empty(DoorBuildRules.ParsePresets(null));
            Assert.Empty(DoorBuildRules.ParsePresets("{ không phải json"));
        }

        [Fact]
        public void Shipped_Presets_File_Has_Common_Vietnamese_Constructions()
        {
            string json = File.ReadAllText(Path.Combine(TestStandards.Directory, DoorBuildRules.PresetsFile));

            List<DoorBuildPreset> presets = DoorBuildRules.ParsePresets(json);

            Assert.True(presets.Count >= 60); // người dùng 10/12: "đa dạng đủ loại cửa" (hệ slim, gỗ cánh phẳng…)
            Assert.Contains(presets, p => p.Text.Contains("slim"));
            Assert.Contains(presets, p => p.Name.Contains("cánh phẳng"));
            Assert.Equal(presets.Count, presets.Select(p => p.Name).Distinct().Count());
            Assert.All(presets, p => Assert.False(string.IsNullOrWhiteSpace(p.Name)));
            Assert.Equal(presets.Count, presets.Select(p => p.Text).Distinct().Count());
            Assert.Contains(presets, p => p.Text.Contains("nhôm"));
            Assert.Contains(presets, p => p.Text.Contains("gỗ"));
        }
    }
}
