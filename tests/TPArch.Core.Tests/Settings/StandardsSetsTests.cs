using System.IO;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    public class StandardsSetsTests
    {
        [Fact]
        public void Round_Trip_Keeps_Settings()
        {
            var settings = new ProjectSettings { DrawingScale = 75 };
            settings.TitleBlock.Company = "Công ty A";

            ProjectSettings back = StandardsSets.Parse(StandardsSets.Serialize(settings));

            Assert.Equal(75, back.DrawingScale);
            Assert.Equal("Công ty A", back.TitleBlock.Company);
        }

        [Theory]
        [InlineData("{\"type\":\"tpa.other\",\"schemaVersion\":1,\"payload\":\"{}\"}")]
        [InlineData("[1,2]")]
        [InlineData("not json")]
        [InlineData("{\"type\":\"tpa.settings\",\"schemaVersion\":1,\"payload\":\"{broken\"}")]
        public void Foreign_Files_Are_Rejected(string json) =>
            Assert.Throws<InvalidDataException>(() => StandardsSets.Parse(json));

        [Fact]
        public void Stamp_Changes_With_Content()
        {
            var a = new ProjectSettings { DrawingScale = 50 };
            var b = new ProjectSettings { DrawingScale = 100 };

            Assert.Equal(StandardsSets.Stamp(a), StandardsSets.Stamp(new ProjectSettings { DrawingScale = 50 }));
            Assert.NotEqual(StandardsSets.Stamp(a), StandardsSets.Stamp(b));
        }

        [Fact]
        public void NameOf_Drops_Extension() => Assert.Equal("Công ty A", StandardsSets.NameOf(@"C:\x\Công ty A.json"));
    }
}
