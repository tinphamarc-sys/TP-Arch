using TPArch.Core.Palette;
using Xunit;

namespace TPArch.Core.Tests.Palette
{
    public class PaletteSizeMemoryTests
    {
        [Fact]
        public void Restore_Returns_Saved_Size_Within_Limits()
        {
            Assert.Equal((420, 900), PaletteSizeMemory.Restore(420, 900, 300, 480, 1920, 1080));
        }

        [Fact]
        public void Restore_Clamps_To_Minimum_And_Screen()
        {
            Assert.Equal((300, 480), PaletteSizeMemory.Restore(120, 200, 300, 480, 1920, 1080));
            Assert.Equal((1366, 768), PaletteSizeMemory.Restore(2500, 1400, 300, 480, 1366, 768));
        }

        [Fact]
        public void Restore_Ignores_Missing_Or_Broken_Values()
        {
            Assert.Null(PaletteSizeMemory.Restore(null, 900, 300, 480, 1920, 1080));
            Assert.Null(PaletteSizeMemory.Restore(400, 0, 300, 480, 1920, 1080));
            Assert.Null(PaletteSizeMemory.Restore(-5, 900, 300, 480, 1920, 1080));
        }

        [Fact]
        public void ShouldSave_Only_When_Changed_And_Valid()
        {
            Assert.True(PaletteSizeMemory.ShouldSave(null, null, 400, 900));
            Assert.True(PaletteSizeMemory.ShouldSave(400, 900, 420, 900));
            Assert.False(PaletteSizeMemory.ShouldSave(400, 900, 400, 900));
            Assert.False(PaletteSizeMemory.ShouldSave(400, 900, 0, 0));
        }
    }
}
