using TPArch.Core.Components;
using Xunit;

namespace TPArch.Core.Tests.Components
{
    public class LintelPanelRulesTests
    {
        [Fact]
        public void Apply_Changes_Only_Valid_Fields_And_Reports_Change()
        {
            // Mini panel lanh tô (R5, 25/11): bật / tắt, cao, gối — số không hợp lệ bỏ qua.
            var settings = new LintelSettings();
            double bearing = settings.Bearing;

            Assert.True(LintelRules.Apply(settings, null, 150, null));
            Assert.Equal(150, settings.Height, 6);
            Assert.Equal(bearing, settings.Bearing, 6);
            Assert.False(LintelRules.Apply(settings, null, 150, null)); // không đổi
            Assert.False(LintelRules.Apply(settings, null, 0, -5)); // cao ≤ 0, gối âm → bỏ qua
            Assert.Equal(150, settings.Height, 6);
            Assert.True(LintelRules.Apply(settings, false, null, 250));
            Assert.False(settings.Enabled);
            Assert.Equal(250, settings.Bearing, 6);
        }
    }
}
