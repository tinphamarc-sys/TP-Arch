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
        public void Tag_Symbols_Sit_In_Notes_Title_Block_In_Dossier_And_Schedules_Has_A_Hint()
        {
            Assert.Equal("notes.symbols", CommandPlacements.Buttons.Single(b => b.Command == "TPA_TAG_SYMBOLS").Group);
            Assert.Equal("publish.set", CommandPlacements.Buttons.Single(b => b.Command == "TPA_SHEET_NEW").Group);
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

        /// <summary>Người dùng 18/12: hàng Sửa ở CUỐI tab Kiến trúc, nút chỉ icon, mặc định mở (vẫn thu được) — mọi nhóm khác có hình + chữ.</summary>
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
            Assert.Single(CommandPlacements.Groups, g => g.Compact);
        }

        /// <summary>Kiểu E (24/12, ADR-0035): tab theo thứ tự làm hồ sơ — Kiến trúc → Nội thất → Bản vẽ → Ghi chú → Thống kê.</summary>
        [Fact]
        public void Tabs_Follow_The_Order_Of_A_Dossier()
        {
            Assert.Equal(new[] { "draw.walls", "draw.doors", "draw.structure", "draw.edit" }, Ids(CommandPlacements.DrawTab));
            Assert.Equal(new[] { "interior.rooms", "interior.floor", "interior.ceiling" }, Ids(CommandPlacements.InteriorTab));
            Assert.Equal(new[] { "deploy.views", "deploy.rooms" }, Ids(CommandPlacements.DeployTab));
            Assert.Equal(new[] { "notes.dims", "notes.symbols" }, Ids(CommandPlacements.NotesTab));
            Assert.Equal(new[] { "schedules.tables" }, Ids(CommandPlacements.SchedulesTab));
            Assert.Equal(new[] { "project.templates" }, Ids(CommandPlacements.ProjectTabId));
            Assert.Equal(new[] { "levels.grid", "levels.levels" }, Ids(CommandPlacements.LevelsTabId));
            Assert.Equal(new[] { "publish.set" }, Ids(CommandPlacements.PublishTabId));
            Assert.Equal(new[] { "partner.files", "partner.cad" }, Ids(CommandPlacements.PartnerTabId));

            string[] Ids(string tab) => CommandPlacements.GroupsOf(tab).Select(g => g.Id).ToArray();
        }

        /// <summary>Người dùng 24/12 (nhìn vào là vẽ được ngay): công cụ nhận nét / block có sẵn nằm ngay cạnh công cụ vẽ cùng loại, không gom riêng một nhóm "Chuẩn hóa".</summary>
        [Fact]
        public void From_Lines_Tools_Sit_Next_To_The_Draw_Tool_Of_The_Same_Object()
        {
            Assert.Equal(CommandPlacements.PlaceOf("TPA_WALL_DRAW"), CommandPlacements.PlaceOf("TPA_XREF_WALLS"));
            Assert.Equal(CommandPlacements.PlaceOf("TPA_OPENING_ADD"), CommandPlacements.PlaceOf("TPA_XREF_DOORS"));
            Assert.Equal(CommandPlacements.PlaceOf("TPA_COLUMN_PLACE"), CommandPlacements.PlaceOf("TPA_XREF_COLUMNS"));
            Assert.Equal(CommandPlacements.PlaceOf("TPA_GRID_QUICK"), CommandPlacements.PlaceOf("TPA_XREF_GRID"));
        }

        /// <summary>Bảng thống kê tự khớp khi sửa mô hình → không có nút "Cập nhật" trên tab.</summary>
        [Fact]
        public void Schedules_Have_No_Update_Buttons()
        {
            Assert.DoesNotContain(CommandPlacements.Buttons, b => b.Command.EndsWith("_UPDATE", System.StringComparison.Ordinal));
            Assert.StartsWith("Tự chạy", CommandPlacements.PlaceOf("TPA_WALL_SCHEDULE_UPDATE"));
            Assert.StartsWith("Tự chạy", CommandPlacements.PlaceOf("TPA_COMPONENT_SCHEDULE_UPDATE"));
        }

        /// <summary>Chữ dưới hình ngắn (AGENTS.md mục 11): tối đa 3 chữ, tối đa 11 ký tự — vừa một dòng dưới nút hình 4 cột của palette hẹp.</summary>
        [Fact]
        public void Button_Labels_Are_Short()
        {
            foreach (CommandButton button in CommandPlacements.Buttons)
            {
                Assert.True(button.Label.Split(' ').Length <= 3 && button.Label.Length <= 11, button.Command + " → \"" + button.Label + "\" dài quá");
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
            // Người dùng 17/12: dựng tường từ MỘT nét tim / theo lưới là tùy chọn N / L của Vẽ tường, không phải nút. 24/12: nút "Từ nét" trong nhóm là lệnh nhận CẢ MẢNG nét có sẵn
            // (TPA_XREF_WALLS, trước ở nhóm Chuẩn hóa).
            Assert.Equal(new[] { "TPA_WALL_DRAW", "TPA_XREF_WALLS", "TPA_NICHE_ADD", "TPA_XREF_SEEN" }, CommandPlacements.ButtonsOf("draw.walls").Select(b => b.Command));
            Assert.StartsWith("Vẽ tường", CommandPlacements.Elsewhere["TPA_WALL_FROMCURVE"]);
            Assert.StartsWith("Vẽ tường", CommandPlacements.Elsewhere["TPA_WALL_ASSIGN"]);
        }

        [Theory]
        [InlineData("walls", "draw")]
        [InlineData("doors", "draw")]
        [InlineData("components", "draw")]
        [InlineData("interior", "interior")]
        [InlineData("views", "deploy")]
        [InlineData("annotate", "notes")]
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
            Assert.Equal(new[] { "TPA_COLUMN_PLACE", "TPA_XREF_COLUMNS", "TPA_BEAM_DRAW", "TPA_SLAB_PICK" }, CommandPlacements.ButtonsOf("draw.structure").Select(b => b.Command));
        }

        /// <summary>Người dùng 14/12: nút "Mã cửa" ngay sau Đặt cửa mở bảng Mã cửa (spec walls/door-codes.md) — ngoại lệ có chủ ý của V3.</summary>
        [Fact]
        public void Door_Codes_Button_Sits_Next_To_Place_Door()
        {
            Assert.Equal(new[] { "TPA_OPENING_ADD", "TPA_XREF_DOORS", "TPA_DOORTYPES", "TPA_DOORLIB" }, CommandPlacements.ButtonsOf("draw.doors").Select(b => b.Command));
        }
    }
}
