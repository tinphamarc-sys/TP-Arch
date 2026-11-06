using TPArch.Core.Updates;
using Xunit;

namespace TPArch.Core.Tests.Updates
{
    public class ReleaseNotesGateTests
    {
        private static readonly ReleaseVersion Current = new ReleaseVersion(0, 2, 8);

        [Fact]
        public void Shows_Once_After_Install()
        {
            Assert.True(ReleaseNotesGate.ShouldShow("0.2.8", Current, null, "• Mới"));
            Assert.True(ReleaseNotesGate.ShouldShow("0.2.8", Current, "0.2.7", "• Mới"));
            Assert.False(ReleaseNotesGate.ShouldShow("0.2.8", Current, "0.2.8", "• Mới"));
        }

        [Fact]
        public void Needs_Notes_For_The_Running_Version()
        {
            Assert.False(ReleaseNotesGate.ShouldShow("0.2.7", Current, null, "• Cũ"));
            Assert.False(ReleaseNotesGate.ShouldShow("0.2.8", Current, null, "  "));
            Assert.False(ReleaseNotesGate.ShouldShow(null, Current, null, "• Mới"));
        }

        [Fact]
        public void Bullets_Join_Wrapped_Lines_And_Skip_Headings()
        {
            string notes = "Có gì mới\n• Triển khai phòng: mỗi hình một khung\n  giấy riêng\n\n• Tag là block";

            Assert.Equal(new[] { "Triển khai phòng: mỗi hình một khung giấy riêng", "Tag là block" }, ReleaseNotesGate.Bullets(notes));
            Assert.Empty(ReleaseNotesGate.Bullets(null));
        }
    }
}
