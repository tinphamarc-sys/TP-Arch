using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    public class GridScalesTests
    {
        [Fact]
        public void New_Grid_Defaults_To_1_100_Then_Last_Choice()
        {
            Assert.Equal(100, GridScales.ForNew(0, 0));
            Assert.Equal(200, GridScales.ForNew(0, 200));
            Assert.Equal(50, GridScales.ForNew(50, 200)); // lưới đã có tỷ lệ riêng (mẫu, mặt bằng tầng) giữ nguyên
            Assert.Contains(100.0, GridScales.Common);
        }

        [Fact]
        public void Typed_Scale_Accepts_Common_Forms()
        {
            Assert.Equal(100, GridScales.Parse("1/100"));
            Assert.Equal(75, GridScales.Parse("1:75"));
            Assert.Equal(125, GridScales.Parse("125"));
            Assert.Null(GridScales.Parse("2/100"));
            Assert.Equal("1/100", GridScales.Text(100));
        }
    }
}
