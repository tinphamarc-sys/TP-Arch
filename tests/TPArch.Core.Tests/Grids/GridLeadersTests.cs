using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>Đường gãy nối đầu trục với bóng của lưới khít nhau: đi đúng đầu trục, chỉ có khi còn nối tới bóng.</summary>
    public class GridLeadersTests
    {
        private static List<BulgePoint> Line(params double[] xy) =>
            Enumerable.Range(0, xy.Length / 2).Select(i => new BulgePoint(new Vector2(xy[2 * i], xy[(2 * i) + 1]), 0)).ToList();

        [Fact]
        public void The_Tag_Follows_The_Recorded_Line()
        {
            var axis = new GridAxisRef { Tool = GridAxisPolyline.Pack(Line(0, -1500, 0, 11500)) };
            Assert.Equal(GridAxisObjects.NameTag, GridLeaders.TagAt(axis, new Vector2(0, -1500)));
            Assert.Equal(GridAxisObjects.EndNameTag, GridLeaders.TagAt(axis, new Vector2(0, 11500)));

            var old = new GridAxisRef { Shape = GridAxisPolyline.Pack(Line(0, 11500, 0, -1500)) }; // bản vẽ cũ chỉ ghi hình nét
            Assert.Equal(GridAxisObjects.NameTag, GridLeaders.TagAt(old, new Vector2(0, 11500)));
            Assert.Equal(GridAxisObjects.NameTag, GridLeaders.TagAt(new GridAxisRef(), new Vector2(0, 0)));
            Assert.Throws<ArgumentNullException>(() => GridLeaders.TagAt(null!, new Vector2(0, 0)));
        }

        [Theory]
        [InlineData(1500, true)] // bóng ở đúng chỗ bị đẩy ra: đường gãy dài 1000, tâm cách đầu trục 1500
        [InlineData(1600, true)] // hở 100 (kéo bằng chuột lệch chút)
        [InlineData(500, false)] // bóng đã về sát đầu trục: đường gãy chạy xuyên qua nó
        [InlineData(2600, false)] // bóng đã dời ra xa hẳn
        public void A_Leader_Counts_Only_While_It_Reaches_The_Bubble(double bubbleY, bool reaches)
        {
            var bubble = new Vector2(0, bubbleY);
            Assert.Equal(reaches, GridLeaders.Reaches(Line(0, 0, 0, 1000), new Vector2(0, 0), bubble, 500));
            Assert.Equal(reaches, GridLeaders.Reaches(Line(0, 1000, 0, 0), new Vector2(0, 0), bubble, 500)); // nét ghi ngược chiều
        }

        [Fact]
        public void A_Bent_Leader_Reaches_By_Its_Outer_End()
        {
            Assert.True(GridLeaders.Reaches(Line(0, 0, 0, 800, 900, 1700), new Vector2(0, 0), new Vector2(1250, 2050), 500));
            Assert.False(GridLeaders.Reaches(Line(0, 0, 0, 800, 900, 1700), new Vector2(0, 0), new Vector2(0, 1300), 500));
            Assert.False(GridLeaders.Reaches(Line(0, 0), new Vector2(0, 0), new Vector2(0, 500), 500));
        }

        [Fact]
        public void Scaled_Grids_Compare_With_The_Bubble_As_It_Is_Drawn()
        {
            // Cả lưới phóng 2,5: đường gãy 2500, bóng bán kính 1250 cách đầu trục 3750.
            Assert.True(GridLeaders.Reaches(Line(0, 0, 0, 2500), new Vector2(0, 0), new Vector2(0, 3750), 1250));
            // Lưới thường thu còn 1/10: bóng nhỏ cách đầu trục 50 — đường gãy 500 lưới tính ra không nối tới nó.
            Assert.False(GridLeaders.Reaches(Line(0, 0, 0, 500), new Vector2(0, 0), new Vector2(0, 50), 50));
        }
    }
}
