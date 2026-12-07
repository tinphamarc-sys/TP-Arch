using System.Collections.Generic;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class NormalizeLayersTests
    {
        [Fact]
        public void Picked_Layers_Are_Kept_Once_Ignoring_Case()
        {
            var layers = new List<string>();

            Assert.True(NormalizeLayers.Add(layers, "A-WALL"));
            Assert.False(NormalizeLayers.Add(layers, "a-wall"));
            Assert.True(NormalizeLayers.Add(layers, " A-WALL-2 "));
            Assert.False(NormalizeLayers.Add(layers, "  "));
            Assert.False(NormalizeLayers.Add(layers, null));

            Assert.Equal(new[] { "A-WALL", "A-WALL-2" }, layers);
            Assert.True(NormalizeLayers.Contains(layers, "a-wall-2"));
            Assert.False(NormalizeLayers.Contains(layers, "A-DOOR"));
            Assert.False(NormalizeLayers.Contains(layers, null));
            Assert.False(NormalizeLayers.Contains(null, "A-WALL"));
        }

        [Fact]
        public void Remembered_Text_Round_Trips()
        {
            List<string> layers = NormalizeLayers.Parse("A-WALL||a-wall|Tường 220|");

            Assert.Equal(new[] { "A-WALL", "Tường 220" }, layers);
            Assert.Equal("A-WALL|Tường 220", NormalizeLayers.Format(layers));
            Assert.Empty(NormalizeLayers.Parse(null));
            Assert.Equal(string.Empty, NormalizeLayers.Format(null));
        }

        [Fact]
        public void Prompt_Text_Tells_What_Was_Picked()
        {
            Assert.Equal("chưa hút layer", NormalizeLayers.Describe(new List<string>()));
            Assert.Equal("chưa hút layer", NormalizeLayers.Describe(null));
            Assert.Equal("đã hút: A-WALL, A-WALL-2", NormalizeLayers.Describe(new[] { "A-WALL", "A-WALL-2" }));
        }
    }
}
