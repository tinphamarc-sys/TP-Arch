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

        [Fact]
        public void Draw_Tab_Starts_With_Collapsed_Shared_Edit_Row()
        {
            var groups = CommandPlacements.GroupsOf(CommandPlacements.DrawTab);

            Assert.Equal("draw.edit", groups[0].Id);
            Assert.True(groups[0].Collapsible);
            Assert.False(groups[0].StartOpen);
            Assert.Equal("Tường", groups[1].Title);
            Assert.Contains(CommandPlacements.ButtonsOf("draw.edit"), b => b.Command == "TPA_WALL_FILLET");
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
    }
}
