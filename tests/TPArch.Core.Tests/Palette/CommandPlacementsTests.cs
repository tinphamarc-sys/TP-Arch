using System.Linq;
using TPArch.Core.Palette;
using TPArch.Core.Shortcuts;
using Xunit;

namespace TPArch.Core.Tests.Palette
{
    public class CommandPlacementsTests
    {
        [Fact]
        public void Table_Has_No_Duplicates_Or_Dangling_Groups()
        {
            Assert.Empty(CommandPlacements.Problems(Enumerable.Empty<string>()));
        }

        [Fact]
        public void Tag_Symbols_And_Title_Block_Sit_In_Deploy_Notes_And_Schedules_Has_A_Hint()
        {
            Assert.Equal("deploy.notes", CommandPlacements.Buttons.Single(b => b.Command == "TPA_TAG_SYMBOLS").Group);
            Assert.Equal("deploy.notes", CommandPlacements.Buttons.Single(b => b.Command == "TPA_SHEET_NEW").Group);
            Assert.DoesNotContain(CommandPlacements.Buttons, b => b.Command == "TPA_SECTION_SYMBOL");
            Assert.All(CommandPlacements.TabHints.Values, h => Assert.False(string.IsNullOrWhiteSpace(h.Text)));
            Assert.NotEmpty(CommandPlacements.TabHints);
        }

        [Fact]
        public void Missing_And_Duplicate_Commands_Are_Reported()
        {
            string[] real = CommandPlacements.Buttons.Select(b => b.Command).Concat(CommandPlacements.Elsewhere.Keys).Concat(new[] { "TPA_NEW_THING" }).ToArray();

            var problems = CommandPlacements.Problems(real);

            Assert.Contains(problems, p => p.Contains("TPA_NEW_THING"));
            Assert.Single(problems);
        }

        [Fact]
        public void Command_In_Table_But_Not_In_Code_Is_Reported()
        {
            string[] real = CommandPlacements.Buttons.Select(b => b.Command).Concat(CommandPlacements.Elsewhere.Keys).Where(c => c != "TPA_WALL_DRAW").ToArray();

            Assert.Contains(CommandPlacements.Problems(real), p => p.Contains("TPA_WALL_DRAW"));
        }

        [Fact]
        public void Every_Default_Alias_Command_Has_A_Place()
        {
            foreach ((string alias, string command, string _) in ShortcutRules.DefaultAliases)
            {
                Assert.True(CommandPlacements.PlaceOf(command) != null, $"{alias} → {command} chưa có chỗ bấm");
            }
        }

        /// <summary>Kiểu D (người dùng duyệt 18/12): hàng Sửa xuống CUỐI tab Vẽ, nút chỉ icon, mặc định mở (vẫn thu được).</summary>
        [Fact]
        public void Draw_Tab_Ends_With_Open_Compact_Edit_Row()
        {
            var groups = CommandPlacements.GroupsOf(CommandPlacements.DrawTab);

            Assert.Equal("Tường", groups[0].Title);
            CommandGroup edit = groups[groups.Count - 1];
            Assert.Equal("draw.edit", edit.Id);
            Assert.True(edit.Collapsible);
            Assert.True(edit.StartOpen);
            Assert.True(edit.Compact);
            Assert.Contains(CommandPlacements.ButtonsOf("draw.edit"), b => b.Command == "TPA_WALL_FILLET");
            Assert.Equal(groups.Count, groups.Select(g => g.Tone).Distinct().Count());
        }

        [Fact]
        public void Deploy_Tab_Orders_Views_Notes_Then_3D_Last()
        {
            Assert.Equal(new[] { "deploy.views", "deploy.notes", "deploy.model3d" }, CommandPlacements.GroupsOf(CommandPlacements.DeployTab).Select(g => g.Id));
            Assert.Equal(PaletteTones.Notes, CommandPlacements.GroupsOf(CommandPlacements.DeployTab)[1].Tone);
        }

        /// <summary>Chữ trên nút ngắn (AGENTS.md mục 11): tối đa 2 chữ, tối đa 10 ký tự — vừa nút 3 cột của palette hẹp.</summary>
        [Fact]
        public void Button_Labels_Are_Short()
        {
            foreach (CommandButton button in CommandPlacements.Buttons)
            {
                Assert.True(button.Label.Split(' ').Length <= 2 && button.Label.Length <= 10, button.Command + " → \"" + button.Label + "\" dài quá");
            }
        }

        [Fact]
        public void Label_Defaults_To_Name()
        {
            Assert.Equal("Vẽ tường", new CommandButton("TPA_X", "g", "Vẽ tường", "Wall").Label);
            Assert.Equal("Thư viện", CommandPlacements.Buttons.Single(b => b.Command == "TPA_DOORLIB").Label);
        }

        [Fact]
        public void Wall_From_Curve_And_Along_Grid_Are_Options_Of_Draw_Wall()
        {
            // Người dùng 17/12: bỏ 2 nút Từ nét / Theo lưới, thành tùy chọn N / L của Vẽ tường. 18/12: thêm Hốc tường cạnh Vẽ tường (spec walls/niche.md).
            Assert.Equal(new[] { "TPA_WALL_DRAW", "TPA_NICHE_ADD" }, CommandPlacements.Buttons.Where(b => b.Group == "draw.walls").Select(b => b.Command).ToArray());
            Assert.StartsWith("Vẽ tường", CommandPlacements.Elsewhere["TPA_WALL_FROMCURVE"]);
            Assert.StartsWith("Vẽ tường", CommandPlacements.Elsewhere["TPA_WALL_ASSIGN"]);
        }

        [Theory]
        [InlineData("walls", "draw")]
        [InlineData("doors", "draw")]
        [InlineData("components", "draw")]
        [InlineData("interior", "draw")]
        [InlineData("views", "deploy")]
        [InlineData("annotate", "deploy")]
        [InlineData("project", "project")]
        [InlineData(null, "")]
        public void Old_Tab_Ids_Map_To_Merged_Tabs(string? old, string expected)
        {
            Assert.Equal(expected, CommandPlacements.CurrentTab(old));
        }

        [Fact]
        public void Place_Of_Button_Names_Tab_And_Group()
        {
            Assert.Equal("draw › Tường", CommandPlacements.PlaceOf("TPA_WALL_DRAW"));
            Assert.Equal("Mini panel tường", CommandPlacements.PlaceOf("TPA_WALL_QUICKEDIT"));
            Assert.Null(CommandPlacements.PlaceOf("TPA_NOT_A_COMMAND"));
        }

        /// <summary>V3 (06/12): tab = nút TẠO; kiểu / sửa một đối tượng ở mini panel của nó — không nút trùng tab ↔ panel.</summary>
        [Theory]
        [InlineData("TPA_WALLTYPES", "Mini panel tường")]
        [InlineData("TPA_WALL_DELETE", "Mini panel tường")]
        [InlineData("TPA_DOOR_CATEGORIES", "Mini panel cửa")]
        [InlineData("TPA_LINTEL_SETTINGS", "Mini panel cửa")]
        [InlineData("TPA_OPENING_REPLACE", "Mini panel cửa")]
        [InlineData("TPA_COLUMN_TYPES", "Mini panel cột")]
        [InlineData("TPA_BEAM_TYPES", "Mini panel dầm")]
        [InlineData("TPA_SLAB_TYPES", "Mini panel sàn")]
        [InlineData("TPA_ROOM_UPDATE", "Mini panel phòng")]
        public void Edits_Of_One_Object_Live_In_Its_Mini_Panel(string command, string place)
        {
            Assert.StartsWith(place, CommandPlacements.PlaceOf(command));
            Assert.DoesNotContain(CommandPlacements.Buttons, b => b.Command == command);
        }

        [Fact]
        public void Draw_Tab_Has_Only_Create_Buttons_Except_The_Edit_Row()
        {
            var drawGroups = CommandPlacements.GroupsOf(CommandPlacements.DrawTab).Select(g => g.Id).Where(id => id != "draw.edit").ToList();
            Assert.DoesNotContain(CommandPlacements.Buttons, b => drawGroups.Contains(b.Group) && b.Command.EndsWith("TYPES", System.StringComparison.Ordinal)
                && b.Command != "TPA_DOORTYPES"); // ngoại lệ người dùng chốt 14/12: nút "Mã cửa" cạnh Đặt cửa (spec walls/door-codes.md)
            Assert.Equal(new[] { "TPA_COLUMN_PLACE", "TPA_BEAM_DRAW", "TPA_SLAB_PICK" }, CommandPlacements.ButtonsOf("draw.structure").Select(b => b.Command));
        }

        /// <summary>Người dùng 14/12: nút "Mã cửa" ngay sau Đặt cửa mở bảng Mã cửa (spec walls/door-codes.md) — ngoại lệ có chủ ý của V3.</summary>
        [Fact]
        public void Door_Codes_Button_Sits_Next_To_Place_Door()
        {
            Assert.Equal(new[] { "TPA_OPENING_ADD", "TPA_DOORTYPES", "TPA_DOORLIB" }, CommandPlacements.ButtonsOf("draw.doors").Select(b => b.Command));
        }
    }
}
