using TPArch.Core.Palette;
using Xunit;

namespace TPArch.Core.Tests.Palette
{
    public class PaletteResizeGuardTests
    {
        [Fact]
        public void Resize_With_Mouse_Down_Is_User_And_Saved()
        {
            var guard = new PaletteResizeGuard();
            Assert.True(guard.OnResize(1000, mouseDown: true, commandActive: false));
            Assert.True(guard.TakeSave());
        }

        [Fact]
        public void Resize_Without_Mouse_While_Command_Runs_Is_AutoCad_And_Not_Saved()
        {
            var guard = new PaletteResizeGuard();
            Assert.False(guard.OnResize(1000, mouseDown: false, commandActive: true));
            Assert.False(guard.TakeSave());
        }

        [Fact]
        public void Resize_Right_After_Block_Editor_Is_AutoCad_Then_Expires()
        {
            var guard = new PaletteResizeGuard();
            guard.LayoutChanged(1000);
            Assert.False(guard.OnResize(1000 + PaletteResizeGuard.LayoutWindowMs - 1, mouseDown: false, commandActive: false));
            Assert.False(guard.TakeSave());

            Assert.True(guard.OnResize(1000 + PaletteResizeGuard.LayoutWindowMs, mouseDown: false, commandActive: false));
            Assert.True(guard.TakeSave());
        }

        [Fact]
        public void Pending_Resize_Before_Layout_Change_Is_Not_Saved()
        {
            // AutoCAD có thể nới palette TRƯỚC khi đổi BLOCKEDITOR: đợt đang chờ ghi thành của AutoCAD.
            var guard = new PaletteResizeGuard();
            Assert.True(guard.OnResize(1000, mouseDown: false, commandActive: false));
            guard.LayoutChanged(1100);
            Assert.False(guard.TakeSave());
        }

        [Fact]
        public void Layout_Change_Without_Pending_Resize_Does_Not_Block_Later_User_Drag()
        {
            var guard = new PaletteResizeGuard();
            guard.LayoutChanged(1000);
            Assert.False(guard.TakeSave());

            Assert.True(guard.OnResize(10000, mouseDown: true, commandActive: false));
            Assert.True(guard.TakeSave());
        }

        [Fact]
        public void Mouse_Drag_Inside_Layout_Window_Still_Counts_As_User()
        {
            var guard = new PaletteResizeGuard();
            guard.LayoutChanged(1000);
            Assert.True(guard.OnResize(1200, mouseDown: true, commandActive: true));
            Assert.True(guard.TakeSave());
        }

        [Fact]
        public void TryRestore_Stops_After_Max_And_Resets_On_New_Layout_Change()
        {
            var guard = new PaletteResizeGuard();
            guard.LayoutChanged(0);
            for (int i = 0; i < PaletteResizeGuard.MaxRestores; i++)
            {
                Assert.True(guard.TryRestore(100 + i));
            }

            Assert.False(guard.TryRestore(500));
            guard.LayoutChanged(600);
            Assert.True(guard.TryRestore(700));
        }

        [Fact]
        public void TryRestore_Extends_Window_For_Late_Dock_Events()
        {
            var guard = new PaletteResizeGuard();
            Assert.True(guard.TryRestore(10000));
            Assert.False(guard.OnResize(10000 + PaletteResizeGuard.RestoreWindowMs - 1, mouseDown: false, commandActive: false));
            Assert.True(guard.OnResize(10000 + PaletteResizeGuard.RestoreWindowMs, mouseDown: false, commandActive: false));
        }

        [Fact]
        public void UserResized_Resets_Restore_Count()
        {
            var guard = new PaletteResizeGuard();
            for (int i = 0; i < PaletteResizeGuard.MaxRestores; i++)
            {
                guard.TryRestore(i);
            }

            guard.UserResized();
            Assert.True(guard.TryRestore(100));
        }

        [Theory]
        [InlineData("BLOCKEDITOR", true)]
        [InlineData("refeditname", true)]
        [InlineData("WSCURRENT", true)]
        [InlineData("CLAYER", false)]
        [InlineData(null, false)]
        public void IsLayoutVariable_Matches_Palette_Layout_Variables(string? name, bool expected)
        {
            Assert.Equal(expected, PaletteResizeGuard.IsLayoutVariable(name));
        }
    }
}
