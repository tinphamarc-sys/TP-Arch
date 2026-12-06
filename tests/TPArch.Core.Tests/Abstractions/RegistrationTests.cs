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
            var tab = new PaletteTabRegistration(PaletteTabIds.Draw, "Vẽ", string.Empty, PaletteStage.Model, 30, () => new object());

            Assert.Equal("draw", tab.Id);
            Assert.Equal(PaletteStage.Model, tab.Stage);
            Assert.Throws<ArgumentException>(() => new PaletteTabRegistration(" ", "Tường", "", PaletteStage.Model, 1, () => new object()));
        }

        [Fact]
        public void PaletteSection_Requires_Tab_Id_And_View()
        {
            var section = new PaletteSectionRegistration(PaletteTabIds.Deploy, "deploy.presets", "Mẫu phòng", 5, () => new object(), startOpen: false);

            Assert.Equal("deploy", section.TabId);
            Assert.False(section.StartOpen);
            Assert.Throws<ArgumentException>(() => new PaletteSectionRegistration(" ", "x", "X", 1, () => new object()));
            Assert.Throws<ArgumentNullException>(() => new PaletteSectionRegistration("draw", "x", "X", 1, null!));
        }

        [Fact]
        public void CommandState_Carries_Optional_Note_And_Active()
        {
            var state = new PaletteCommandState("TPA_X", () => false, h => { });

            Assert.Null(state.Note);
            Assert.Null(state.IsActive);
            Assert.False(state.IsEnabled());
        }
    }
}
