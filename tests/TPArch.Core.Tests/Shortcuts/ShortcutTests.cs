using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Shortcuts;
using Xunit;

namespace TPArch.Core.Tests.Shortcuts
{
    /// <summary>Phím tắt người dùng: mặc định, kiểm tra, khối acad.pgp, phím trong lệnh.</summary>
    public class ShortcutTests
    {
        [Fact]
        public void Defaults_Are_Valid_And_In_Left_Hand_Zone()
        {
            ShortcutSet set = ShortcutRules.Defaults();

            Assert.Empty(ShortcutRules.Problems(set));
            Assert.Equal("TPA_WALL_DRAW", ShortcutRules.CommandOf(set, " tt "));
            Assert.Equal("F", ShortcutRules.KeyOf(set, ToolActions.Flip));
            Assert.Equal("Tab", ShortcutRules.KeyOf(set, ToolActions.Distance));
            Assert.Equal("F", ShortcutRules.KeyOf(set, ToolActions.Cycle)); // vẽ tường: F đổi đường vẽ, Tab gõ số trên dim tạm (29/10)
            Assert.Equal(0x09, ShortcutRules.VirtualKey("tab"));
            Assert.Equal('F', ShortcutRules.VirtualKey("f"));
        }

        [Theory]
        [InlineData("TT", true)]
        [InlineData("t2", true)]
        [InlineData("2T", false)]
        [InlineData("T-1", false)]
        [InlineData("", false)]
        [InlineData("ABCDEFGHI", false)]
        public void Alias_Format(string alias, bool valid) => Assert.Equal(valid, ShortcutRules.IsValidAlias(alias));

        [Fact]
        public void Problems_Report_Duplicates_Conflicts_And_Keys()
        {
            var set = new ShortcutSet
            {
                Aliases = { new CommandAlias("TT", "TPA_WALL_DRAW"), new CommandAlias("tt", "TPA_OPENING_ADD"), new CommandAlias("L", "TPA_BEAM_DRAW") },
                Keys = { new ToolKey(ToolActions.Flip, "G"), new ToolKey(ToolActions.Center, "G"), new ToolKey(ToolActions.Swing, "Space") },
            };

            List<string> problems = ShortcutRules.Problems(set, new Dictionary<string, string> { ["L"] = "LINE" });

            Assert.Contains(problems, p => p.Contains("\"TT\" dùng cho 2 lệnh"));
            Assert.Contains(problems, p => p.Contains("đè lệnh AutoCAD LINE"));
            Assert.Contains(problems, p => p.Contains("Space"));
            Assert.Contains(problems, p => p.Contains("Phím G trùng"));
        }

        [Fact]
        public void Pgp_Block_Is_Replaced_At_End_And_Ignored_When_Parsing()
        {
            const string original = ";; acad.pgp\r\nL,        *LINE\r\nCO,       *COPY\r\n";
            string once = ShortcutRules.MergePgp(original, new[] { new CommandAlias("tt", "tpa_wall_draw") });
            string twice = ShortcutRules.MergePgp(once, new[] { new CommandAlias("CC", "TPA_OPENING_ADD") });

            Assert.Contains("TT      ,*TPA_WALL_DRAW", once);
            Assert.DoesNotContain("TPA_WALL_DRAW", twice);
            Assert.Contains("CC      ,*TPA_OPENING_ADD", twice);
            Assert.Single(System.Text.RegularExpressions.Regex.Matches(twice, "==== TP-Arch").Cast<object>());
            Assert.EndsWith(ShortcutRules.PgpEnd + "\r\n", twice);

            Dictionary<string, string> parsed = ShortcutRules.ParsePgp(twice);
            Assert.Equal("LINE", parsed["L"]);
            Assert.False(parsed.ContainsKey("CC")); // khối TP-Arch không tính là gõ tắt AutoCAD
            Assert.DoesNotContain("TP-Arch", ShortcutRules.MergePgp(twice, new CommandAlias[0]));
        }

        [Fact]
        public void Version1_Moves_Fillet_Alias_To_F1_And_Adds_Corner_Fill()
        {
            ShortcutSet v1 = ShortcutRules.Deserialize(
                "{\"version\":1,\"aliases\":[{\"alias\":\"BG\",\"command\":\"TPA_WALL_FILLET\"},{\"alias\":\"TT\",\"command\":\"TPA_WALL_DRAW\"}],\"keys\":[]}");

            Assert.Equal("TPA_WALL_FILLET", ShortcutRules.CommandOf(v1, "F1"));
            Assert.Null(ShortcutRules.CommandOf(v1, "BG"));
            Assert.Null(ShortcutRules.CommandOf(v1, "BD"));    // v4: bo góc đặc thành tùy chọn của bo tường
            Assert.Equal(ShortcutSet.CurrentVersion, v1.Version);

            ShortcutSet custom = ShortcutRules.Deserialize("{\"version\":1,\"aliases\":[{\"alias\":\"FF\",\"command\":\"TPA_WALL_FILLET\"}],\"keys\":[]}");
            Assert.Equal("TPA_WALL_FILLET", ShortcutRules.CommandOf(custom, "FF"));   // người dùng đã đổi → giữ
        }

        [Fact]
        public void Version3_Moves_Split_Merge_To_Break_Join_And_Drops_Corner_Fill()
        {
            ShortcutSet v3 = ShortcutRules.Deserialize(
                "{\"version\":3,\"aliases\":[{\"alias\":\"TC\",\"command\":\"TPA_WALL_SPLIT\"},{\"alias\":\"GT\",\"command\":\"TPA_WALL_MERGE\"},"
                + "{\"alias\":\"BD\",\"command\":\"TPA_WALL_CORNERFILL\"},{\"alias\":\"J1\",\"command\":\"TPA_WALL_DRAW\"}],\"keys\":[]}");

            Assert.Equal("TPA_WALL_SPLIT", ShortcutRules.CommandOf(v3, "BR1"));
            Assert.Null(ShortcutRules.CommandOf(v3, "TC"));
            Assert.Equal("TPA_WALL_MERGE", ShortcutRules.CommandOf(v3, "GT"));   // J1 người dùng đã dùng cho việc khác → giữ GT
            Assert.Null(ShortcutRules.CommandOf(v3, "BD"));
            Assert.Equal("BR1", ShortcutRules.AliasOf(ShortcutRules.Defaults(), "TPA_WALL_SPLIT"));
            Assert.Equal("J1", ShortcutRules.AliasOf(ShortcutRules.Defaults(), "TPA_WALL_MERGE"));
        }

        [Fact]
        public void Version4_Adds_Explode_Alias_When_Free()
        {
            ShortcutSet v4 = ShortcutRules.Deserialize("{\"version\":4,\"aliases\":[{\"alias\":\"TT\",\"command\":\"TPA_WALL_DRAW\"}],\"keys\":[]}");
            ShortcutSet taken = ShortcutRules.Deserialize("{\"version\":4,\"aliases\":[{\"alias\":\"X1\",\"command\":\"TPA_WALL_DRAW\"}],\"keys\":[]}");

            Assert.Equal("TPA_WALL_EXPLODE", ShortcutRules.CommandOf(v4, "X1"));
            Assert.Equal("TPA_WALL_DRAW", ShortcutRules.CommandOf(taken, "X1"));
            Assert.Equal("X1", ShortcutRules.AliasOf(ShortcutRules.Defaults(), "TPA_WALL_EXPLODE"));
        }

        [Fact]
        public void Version7_Drops_Trial_BV_Alias_And_Sheet_Toggle_Defaults_To_Tab()
        {
            ShortcutSet v7 = ShortcutRules.Deserialize(
                "{\"version\":7,\"aliases\":[{\"alias\":\"BV\",\"command\":\"TPA_DEPLOY_SHEET_GOTO\"},{\"alias\":\"TT\",\"command\":\"TPA_WALL_DRAW\"}],\"keys\":[]}");
            ShortcutSet other = ShortcutRules.Deserialize("{\"version\":7,\"aliases\":[{\"alias\":\"BV\",\"command\":\"TPA_WALL_DRAW\"}],\"keys\":[]}");

            Assert.Null(ShortcutRules.CommandOf(v7, "BV")); // gõ tắt BV của bản thử → bỏ (đổi sang phím Tab)
            Assert.Equal("TPA_WALL_DRAW", ShortcutRules.CommandOf(v7, "TT"));
            Assert.Equal("TPA_WALL_DRAW", ShortcutRules.CommandOf(other, "BV")); // BV người dùng đặt cho lệnh khác → giữ
            Assert.Equal("Tab", ShortcutRules.KeyOf(v7, ToolActions.SheetToggle));
            Assert.Equal("Tab", ShortcutRules.KeyOf(ShortcutRules.Defaults(), ToolActions.SheetToggle));
            Assert.Equal(string.Empty, ShortcutRules.AliasOf(ShortcutRules.Defaults(), "TPA_DEPLOY_SHEET_GOTO"));

            // Bấm ngoài lệnh: chỉ Tab — gán chữ sẽ nuốt chữ đầu lệnh AutoCAD → báo lỗi + vẫn dùng Tab.
            ShortcutSet letter = ShortcutRules.Defaults();
            letter.Keys.First(k => k.Action == ToolActions.SheetToggle).Key = "L";
            Assert.Equal("Tab", ShortcutRules.KeyOf(letter, ToolActions.SheetToggle));
            Assert.Contains(ShortcutRules.Problems(letter), p => p.Contains("chỉ gán được Tab"));
            Assert.Empty(ShortcutRules.Problems(ShortcutRules.Defaults()));
        }

        [Fact]
        public void Tooltip_Shows_Name_And_Current_Alias()
        {
            ShortcutSet set = ShortcutRules.Defaults();

            Assert.Equal("Bo tường · F1", ShortcutRules.Tooltip(set, "TPA_WALL_FILLET", "Bo tường"));
            Assert.Equal("TR1", ShortcutRules.AliasOf(set, "tpa_wall_trimcad"));
            Assert.Equal("Xóa tường", ShortcutRules.Tooltip(set, "TPA_WALL_DELETE", "Xóa tường"));
            set.Aliases.Single(a => a.Command == "TPA_WALL_FILLET").Alias = "ff";
            Assert.Equal("Bo tường · FF", ShortcutRules.Tooltip(set, "TPA_WALL_FILLET", "Bo tường"));
        }

        [Fact]
        public void Version2_Adds_Autocad_Style_Edit_Aliases_When_Free()
        {
            ShortcutSet v2 = ShortcutRules.Deserialize(
                "{\"version\":2,\"aliases\":[{\"alias\":\"F1\",\"command\":\"TPA_WALL_FILLET\"},{\"alias\":\"O1\",\"command\":\"TPA_WALL_DRAW\"},"
                + "{\"alias\":\"CP\",\"command\":\"TPA_WALL_COPY\"}],\"keys\":[]}");

            Assert.Equal("TPA_WALL_CHAMFER", ShortcutRules.CommandOf(v2, "CHA1"));
            Assert.Equal("TPA_WALL_TRIMCAD", ShortcutRules.CommandOf(v2, "TR1"));
            Assert.Equal("TPA_WALL_EXTEND", ShortcutRules.CommandOf(v2, "EX1"));
            Assert.Equal("TPA_WALL_ARRAY", ShortcutRules.CommandOf(v2, "AR1"));
            Assert.Equal("TPA_WALL_DRAW", ShortcutRules.CommandOf(v2, "O1"));    // gõ tắt người dùng đang dùng → giữ
            Assert.Null(ShortcutRules.CommandOf(v2, "CO1"));                     // lệnh đã có gõ tắt riêng (CP) → không thêm
            Assert.Equal(ShortcutSet.CurrentVersion, v2.Version);
        }

        [Fact]
        public void Version5_Moves_Wall_Cycle_From_Tab_To_F_Unless_User_Changed_It()
        {
            ShortcutSet old = ShortcutRules.Deserialize(
                "{\"version\":5,\"aliases\":[],\"keys\":[{\"action\":\"cycle\",\"key\":\"Tab\"},{\"action\":\"distance\",\"key\":\"Tab\"}]}");
            Assert.Equal("F", ShortcutRules.KeyOf(old, ToolActions.Cycle));
            Assert.Equal("Tab", ShortcutRules.KeyOf(old, ToolActions.Distance));
            Assert.Empty(ShortcutRules.Problems(old));

            ShortcutSet custom = ShortcutRules.Deserialize(
                "{\"version\":5,\"aliases\":[],\"keys\":[{\"action\":\"cycle\",\"key\":\"Q\"}]}");
            Assert.Equal("Q", ShortcutRules.KeyOf(custom, ToolActions.Cycle));
            Assert.Equal(ShortcutSet.CurrentVersion, custom.Version);
        }

        [Fact]
        public void Version8_Drops_Aliases_Of_Removed_Level_Step_Commands()
        {
            ShortcutSet old = ShortcutRules.Deserialize("{\"version\":8,\"aliases\":[{\"alias\":\"LT\",\"command\":\"TPA_LEVEL_UP\"},"
                + "{\"alias\":\"XX\",\"command\":\"TPA_LEVEL_DOWN\"},{\"alias\":\"TT\",\"command\":\"TPA_WALL_DRAW\"}],\"keys\":[]}");

            Assert.Null(ShortcutRules.CommandOf(old, "LT"));
            Assert.Null(ShortcutRules.CommandOf(old, "XX"));
            Assert.Equal("TPA_WALL_DRAW", ShortcutRules.CommandOf(old, "TT"));
            Assert.DoesNotContain(ShortcutRules.DefaultAliases, d => d.Command.StartsWith("TPA_LEVEL_UP", System.StringComparison.Ordinal));
            Assert.Equal(ShortcutSet.CurrentVersion, old.Version);
        }

        [Fact]
        public void Version9_Adds_HT_For_Niche_Unless_Taken()
        {
            ShortcutSet old = ShortcutRules.Deserialize("{\"version\":9,\"aliases\":[{\"alias\":\"TT\",\"command\":\"TPA_WALL_DRAW\"}],\"keys\":[]}");
            Assert.Equal("TPA_NICHE_ADD", ShortcutRules.CommandOf(old, "HT"));
            Assert.Equal(ShortcutSet.CurrentVersion, old.Version);

            ShortcutSet taken = ShortcutRules.Deserialize("{\"version\":9,\"aliases\":[{\"alias\":\"HT\",\"command\":\"TPA_WALL_DRAW\"}],\"keys\":[]}");
            Assert.Equal("TPA_WALL_DRAW", ShortcutRules.CommandOf(taken, "HT")); // người dùng đã dùng HT → giữ
            Assert.Equal(string.Empty, ShortcutRules.AliasOf(taken, "TPA_NICHE_ADD"));
        }

        [Fact]
        public void Broken_File_Falls_Back_And_New_Actions_Get_Defaults()
        {
            Assert.Equal(ShortcutRules.Defaults().Aliases.Count, ShortcutRules.Deserialize("không phải json").Aliases.Count);

            ShortcutSet old = ShortcutRules.Deserialize("{\"version\":" + ShortcutSet.CurrentVersion + ",\"aliases\":[{\"alias\":\"W\",\"command\":\"TPA_WALL_DRAW\"}],\"keys\":[{\"action\":\"flip\",\"key\":\"Q\"}]}");
            Assert.Single(old.Aliases);
            Assert.Equal("Q", ShortcutRules.KeyOf(old, ToolActions.Flip));
            Assert.Equal("V", ShortcutRules.KeyOf(old, ToolActions.Swing));
            Assert.Equal(ToolActions.All.Count, old.Keys.Count);
        }

        [Fact]
        public void Door_Free_Place_Keys_Default_To_W_And_Digits_Without_Conflict()
        {
            ShortcutSet defaults = ShortcutRules.Defaults();

            Assert.Equal("W", ShortcutRules.KeyOf(defaults, ToolActions.Edges));
            Assert.Equal("R", ShortcutRules.KeyOf(defaults, ToolActions.Rotate));
            Assert.Equal(new[] { "1", "2", "3", "4", "5" }, ToolActions.Codes.Select(c => ShortcutRules.KeyOf(defaults, c)));
            Assert.Empty(ShortcutRules.Problems(defaults));

            // Bộ phím cũ (trước 22/12) chưa có các thao tác mới → tự thêm mặc định.
            ShortcutSet old = ShortcutRules.Deserialize("{\"version\":" + ShortcutSet.CurrentVersion + ",\"aliases\":[],\"keys\":[{\"action\":\"flip\",\"key\":\"F\"}]}");
            Assert.Equal("W", ShortcutRules.KeyOf(old, ToolActions.Edges));
            Assert.Equal("R", ShortcutRules.KeyOf(old, ToolActions.Rotate));
            Assert.Equal("3", ShortcutRules.KeyOf(old, ToolActions.Code3));
        }
    }
}
