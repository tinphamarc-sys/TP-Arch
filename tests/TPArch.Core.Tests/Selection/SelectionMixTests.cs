using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Selection;
using Xunit;

namespace TPArch.Core.Tests.Selection
{
    public class SelectionMixTests
    {
        [Fact]
        public void Counts_Kinds_In_Workflow_Order()
        {
            SelectionMixResult mix = SelectionMix.Classify(new[] { "tpa.opening", "tpa.wall", "tpa.wall", null, "tpa.wall", "tpa.opening", "", "tpa.wall", "tpa.wall" });

            Assert.True(mix.IsMixed);
            Assert.Equal(new[] { "Tường", "Cửa" }, mix.Kinds.Select(k => k.Name));
            Assert.Equal(5, mix.Kinds[0].Count);
            Assert.Equal(7, mix.Total);
            Assert.Equal(2, mix.Others);
            Assert.Equal("5 tường · 2 cửa", mix.Summary);
        }

        [Fact]
        public void A_Kind_With_A_Known_Number_Is_Not_Counted_By_Its_Lines()
        {
            // Phòng bốn tường chung một nét biên: bốn nét tim, một nét biên, một hatch.
            string[] picked = { "tpa.wall", "tpa.wall", "tpa.wall", "tpa.wall", "tpa.wall", "tpa.wall", "tpa.opening" };

            Assert.Equal("4 tường · 1 cửa", SelectionMix.Classify(picked, new Dictionary<string, int> { ["tpa.wall"] = 4 }).Summary);
            Assert.Equal("6 tường · 1 cửa", SelectionMix.Classify(picked, new Dictionary<string, int> { ["tpa.wall"] = 0 }).Summary);
            Assert.Equal("1 cửa", SelectionMix.Classify(new[] { "tpa.opening" }, new Dictionary<string, int> { ["tpa.wall"] = 1 }).Summary); // chọn mỗi cửa: tường chứa nó không tính
        }

        [Fact]
        public void One_Kind_Is_Not_Mixed()
        {
            SelectionMixResult mix = SelectionMix.Classify(new[] { "tpa.column", "tpa.column", "tpa.planview" });

            Assert.False(mix.IsMixed);
            Assert.Single(mix.Kinds);
            Assert.Equal("2 cột", mix.Kinds[0].Text);
            Assert.Equal(1, mix.Others);
        }

        [Fact]
        public void Empty_Selection_Has_No_Kinds()
        {
            SelectionMixResult mix = SelectionMix.Classify(new string?[0]);

            Assert.Empty(mix.Kinds);
            Assert.Equal(string.Empty, mix.Summary);
            Assert.False(mix.IsMixed);
        }

        [Fact]
        public void Known_Kinds_Have_Names()
        {
            Assert.True(SelectionMix.IsKnown("tpa.beam"));
            Assert.Equal("Dầm", SelectionMix.NameOf("tpa.beam"));
            Assert.False(SelectionMix.IsKnown("tpa.sheet"));
            Assert.Equal(string.Empty, SelectionMix.NameOf(null));
        }
    }
}
