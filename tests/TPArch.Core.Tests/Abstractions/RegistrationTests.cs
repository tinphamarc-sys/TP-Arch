using System;
using TPArch.Core.Abstractions;
using Xunit;

namespace TPArch.Core.Tests.Abstractions
{
    public class RegistrationTests
    {
        [Fact]
        public void RibbonButton_Requires_Command_Name()
        {
            Assert.Throws<ArgumentException>(() => new RibbonButtonRegistration("Tường", "Vẽ tường", " "));
        }

        [Fact]
        public void PaletteTab_Requires_View_Factory()
        {
            Assert.Throws<ArgumentNullException>(() => new PaletteTabRegistration("Shop Tường", null!, 10));
        }

        [Fact]
        public void PaletteTab_Carries_Rail_Metadata()
        {
            var tab = new PaletteTabRegistration(PaletteTabIds.Walls, "Tường", "Kiểu tường, vẽ, sửa", PaletteStage.Model, 30, () => new object());

            Assert.Equal("walls", tab.Id);
            Assert.Equal(PaletteStage.Model, tab.Stage);
            Assert.Throws<ArgumentException>(() => new PaletteTabRegistration(" ", "Tường", "", PaletteStage.Model, 1, () => new object()));
        }
    }
}
