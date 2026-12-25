using System.Linq;
using TPArch.Core.Palette;
using Xunit;

namespace TPArch.Core.Tests.Palette
{
    public class DrawViewsTests
    {
        private static CommandButton Button(string command) => CommandPlacements.Buttons.Single(b => b.Command == command);

        [Theory]
        [InlineData(null, "plan")]
        [InlineData("", "plan")]
        [InlineData("lạ", "plan")]
        [InlineData("SECTION", "section")]
        [InlineData("elevation", "elevation")]
        public void Unknown_View_Is_The_Plan(string? stored, string expected) => Assert.Equal(expected, DrawViews.Normalize(stored));

        [Fact]
        public void Every_View_Has_Its_Own_Letter_Name_And_Icon()
        {
            Assert.Equal(new[] { "M", "C", "D" }, DrawViews.All.Select(DrawViews.Letter));
            Assert.Equal(3, DrawViews.All.Select(DrawViews.ShortName).Distinct().Count());
            Assert.Equal(3, DrawViews.All.Select(DrawViews.Icon).Distinct().Count());
        }

        /// <summary>Nút vẽ được ở mặt cắt / mặt đứng đổi sang hình của mặt đó — nhìn nút là biết sẽ vẽ ra gì.</summary>
        [Fact]
        public void Supported_Buttons_Have_A_Picture_For_Every_View()
        {
            foreach (string command in new[] { "TPA_WALL_DRAW", "TPA_COLUMN_PLACE", "TPA_BEAM_DRAW", "TPA_SLAB_PICK", "TPA_OPENING_ADD", "TPA_NICHE_ADD", "TPA_CEILING_MOLDING", "TPA_SKIRTING",
                "TPA_FURNITURE_PLACE", "TPA_CEILING_STEP", "TPA_CEILING_CURTAIN", "TPA_CEILING_LED" })
            {
                CommandButton button = Button(command);
                string[] keys = DrawViews.All.Select(v => DrawViews.Picture(button, v)).ToArray();
                Assert.Equal(3, keys.Distinct().Count());
                Assert.All(keys, k => Assert.True(ToolPictures.Has(k), k));
                Assert.All(DrawViews.All, v => Assert.True(DrawViews.Supports(command, v)));
            }
        }

        /// <summary>Công cụ chưa có cách vẽ ở hình đó: vẫn bấm được, vẽ mặt bằng, giữ hình mặt bằng.</summary>
        [Fact]
        public void Other_Buttons_Keep_Their_Plan_Picture()
        {
            CommandButton other = Button("TPA_XREF_DOORS");
            Assert.False(DrawViews.Supports(other.Command, DrawViews.Section));
            Assert.True(DrawViews.Supports(other.Command, DrawViews.Plan));
            Assert.Equal(other.Picture, DrawViews.Picture(other, DrawViews.Section));
            Assert.False(DrawViews.Supports(null, DrawViews.Section));
        }
    }
}
