using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Interop
{
    /// <summary>Layer của block tool vẽ: còn ở layer tool đặt → tool đổi được; người dùng đã chuyển đi → tool để yên (AGENTS mục 29, 37).</summary>
    public class BimFingerprintLayerTests
    {
        [Theory]
        [InlineData("A_Door", null, "A_Door", false)] // chưa ai đụng
        [InlineData("A_Door", null, "a_door", false)] // tên layer không phân biệt hoa thường
        [InlineData("A_Door", null, "CUA-TOI", true)] // vừa chuyển
        [InlineData("CUA-TOI", "A_Door", "CUA-TOI", true)] // chuyển từ trước, tool đã vẽ lại
        [InlineData("CUA-TOI", "A_Door", "CUA-KHAC", true)] // chuyển tiếp
        [InlineData("CUA-TOI", "A_Door", "A_Door", false)] // người dùng trả về layer của tool
        [InlineData("", null, "CUA-TOI", false)] // vân tay cũ không ghi layer
        public void Layer_NguoiDungChuyen(string layer, string? toolLayer, string now, bool moved)
        {
            var fingerprint = new BimFingerprint { Layer = layer, ToolLayer = toolLayer };

            Assert.Equal(moved, fingerprint.MovedLayer(now));
        }

        [Fact]
        public void ToolLayer_ChiGhiKhiNguoiDungDaChuyen()
        {
            var plain = new BimFingerprint { BimId = "cua-1", Kind = BimKinds.Door, Layer = "A_Door" };
            var moved = new BimFingerprint { BimId = "cua-1", Kind = BimKinds.Door, Layer = "CUA-TOI", ToolLayer = "A_Door" };

            Assert.DoesNotContain("toolLayer", JsonCodec.Serialize(plain));
            Assert.Null(JsonCodec.Deserialize<BimFingerprint>(JsonCodec.Serialize(plain)).ToolLayer);
            Assert.Equal("A_Door", JsonCodec.Deserialize<BimFingerprint>(JsonCodec.Serialize(moved)).ToolLayer);
            Assert.Equal("A_Door", moved.Clone().ToolLayer);
        }
    }
}
