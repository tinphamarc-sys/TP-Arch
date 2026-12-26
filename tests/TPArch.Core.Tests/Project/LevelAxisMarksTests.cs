using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>06/12: ký hiệu cos hai đầu trục cos (theo phía / Riêng, mặc định đầu trái) + gióng / khóa gióng đầu trục cos.</summary>
    public class LevelAxisMarksTests
    {
        private static readonly Segment2 Line = new Segment2(new Vector2(0, 0), new Vector2(10000, 0)); // vẽ trái → phải

        [Fact]
        public void New_Axis_Shows_Only_Left_End_Mark()
        {
            var axis = new LevelAxis();
            Assert.True(LevelAxisMarks.Shows(axis, null, Line, false));
            Assert.False(LevelAxisMarks.Shows(axis, null, Line, true));

            var reversed = new Segment2(Line.End, Line.Start); // vẽ phải → trái: đầu cuối mới là đầu trái
            Assert.False(LevelAxisMarks.Shows(axis, null, reversed, false));
            Assert.True(LevelAxisMarks.Shows(axis, null, reversed, true));

            var rotated = new LevelAxis { Angle = Math.PI / 2 }; // UCS xoay 90°: "trái" = xuống dưới
            var vertical = new Segment2(new Vector2(0, 0), new Vector2(0, 5000));
            Assert.True(LevelAxisMarks.Shows(rotated, null, vertical, false));
            Assert.Equal("Trái", LevelAxisMarks.State(rotated, null, vertical).StartSide);
        }

        [Fact]
        public void Side_Toggle_Applies_To_Every_Axis_On_That_Side()
        {
            var look = new LevelAxisLook();
            var a = new LevelAxis();
            var b = new LevelAxis();
            var other = new Segment2(new Vector2(500, 3600), new Vector2(9000, 3600));

            Assert.True(LevelAxisMarks.SetSide(a, look, Line, true, true)); // bật đầu phải
            Assert.True(LevelAxisMarks.Shows(b, look, other, true));
            Assert.True(LevelAxisMarks.Shows(b, look, other, false)); // trái vẫn mặc định bật

            LevelAxisMarks.SetSide(b, look, other, false, false); // tắt đầu trái
            Assert.False(LevelAxisMarks.Shows(a, look, Line, false));
            Assert.Equal(2, look.Sides!.Count);

            LevelAxisMarks.SetSide(a, look, Line, false, true); // bật lại: thay luật cũ, không chồng
            Assert.Equal(2, look.Sides!.Count);
            Assert.True(LevelAxisMarks.Shows(b, look, other, false));

            var slanted = new Segment2(new Vector2(0, 0), new Vector2(10000, 100)); // kéo lệch nhẹ vẫn cùng phía
            Assert.True(LevelAxisMarks.Shows(b, look, slanted, true));
        }

        [Fact]
        public void Own_Axis_Keeps_Current_Marks_And_Toggles_Alone()
        {
            var look = new LevelAxisLook();
            var own = new LevelAxis();
            var shared = new LevelAxis();
            LevelAxisMarks.SetOwn(own, look, Line, true);
            Assert.True(own.ShowStart);
            Assert.False(own.ShowEnd);

            Assert.False(LevelAxisMarks.SetSide(own, look, Line, true, true)); // chỉ trục này
            Assert.True(LevelAxisMarks.Shows(own, look, Line, true));
            Assert.False(LevelAxisMarks.Shows(shared, look, Line, true));
            Assert.Null(look.Sides);

            LevelAxisMarks.SetSide(shared, look, Line, false, false); // luật phía không đụng trục Riêng
            Assert.True(LevelAxisMarks.Shows(own, look, Line, false));

            LevelAxisMarks.SetOwn(own, look, Line, false);
            Assert.False(own.MarkOwn);
            Assert.False(LevelAxisMarks.Shows(own, look, Line, false)); // về theo phía
            Assert.True(LevelAxisMarks.State(own, look, Line).StartSide == "Trái");
        }

        [Fact]
        public void Legacy_Axis_Keeps_Mark_At_End()
        {
            var look = new LevelAxisLook();
            var axis = new LevelAxis { Mark = 12 };
            Assert.True(axis.Legacy);
            Assert.True(LevelAxisMarks.AdoptLegacy(axis, look, Line));
            Assert.False(LevelAxisMarks.Shows(axis, look, Line, false));
            Assert.True(LevelAxisMarks.Shows(axis, look, Line, true));
            Assert.False(LevelAxisMarks.AdoptLegacy(axis, look, Line)); // đã có luật — không thêm

            axis.Mark = 0;
            axis.Store(Line);
            Assert.False(axis.Legacy);
        }

        [Fact]
        public void Symbol_Points_Outward_With_Cos_And_Name()
        {
            var axis = new LevelAxis { Name = "Tầng 2" };
            DeploySymbol left = LevelAxisMarks.Symbol(new LevelAxisLook(), axis, Line, false, "+3.600", 100);
            DeploySymbol right = LevelAxisMarks.Symbol(new LevelAxisLook { Template = LevelMarkTemplates.Circle }, axis, Line, true, "+3.600", 100);

            Assert.True(left.Attributes.First(a => a.Tag == LevelMarkTemplates.CosTag).RightAligned); // đầu trái lật trái
            Assert.False(right.Attributes.First(a => a.Tag == LevelMarkTemplates.CosTag).RightAligned);
            Assert.Equal("Tầng 2", left.Attributes.First(a => a.Tag == LevelMarkTemplates.NameTag).Value);
            Assert.NotEqual(left.BlockName, right.BlockName);
            Assert.Equal(100, left.Scale, 9);

            axis.NameHidden = true;
            Assert.Equal(string.Empty, LevelAxisMarks.Values(axis, "+3.600")[LevelMarkTemplates.NameTag]);
            Assert.Equal("+3.600", LevelAxisMarks.Values(axis, "+3.600")[LevelMarkTemplates.CosTag]);
        }

        [Fact]
        public void Turned_Line_Keeps_Marks_At_The_Same_Ends()
        {
            var turned = new Segment2(new Vector2(10000, 0), new Vector2(0, 0)); // xoay cả nét lẫn ký hiệu nửa vòng: đầu đầu nay ở bên phải
            var axis = new LevelAxis();
            Assert.False(LevelAxisMarks.Shows(axis, null, turned, false)); // theo luật phía thì ký hiệu nhảy sang đầu kia
            Assert.True(LevelAxisMarks.Keep(axis, null, Line, turned));
            Assert.True(axis.MarkOwn);
            Assert.True(LevelAxisMarks.Shows(axis, null, turned, false));
            Assert.False(LevelAxisMarks.Shows(axis, null, turned, true));

            var upright = new Segment2(Vector2.Zero, new Vector2(0, 10000)); // dựng đứng: không đầu nào là "trái"
            var standing = new LevelAxis();
            Assert.True(LevelAxisMarks.Keep(standing, null, Line, upright));
            Assert.True(LevelAxisMarks.Shows(standing, null, upright, false));

            var tilted = new LevelAxis();
            var up = new Segment2(Vector2.Zero, new Vector2(8000, 6000));
            Assert.False(LevelAxisMarks.Keep(tilted, null, Line, up)); // vẫn đầu trái → vẫn theo phía
            Assert.False(tilted.MarkOwn);

            var look = new LevelAxisLook();
            LevelAxisMarks.SetSide(tilted, look, Line, false, false); // tắt bên trái, bật bên phải
            LevelAxisMarks.SetSide(tilted, look, Line, true, true);
            Assert.True(LevelAxisMarks.Keep(tilted, look, Line, up)); // nghiêng quá 3°: luật phía thôi khớp → giữ như đang hiện
            Assert.False(LevelAxisMarks.Shows(tilted, look, up, false));
            Assert.True(LevelAxisMarks.Shows(tilted, look, up, true));
            Assert.False(LevelAxisMarks.Keep(tilted, look, up, Line)); // đã Riêng
        }

        [Fact]
        public void Reversed_And_Turn_Tell_How_The_Line_Moved()
        {
            Assert.True(LevelAxisMarks.Reversed(Line, Line.Reversed()));
            Assert.False(LevelAxisMarks.Reversed(Line, Line));
            Assert.False(LevelAxisMarks.Reversed(Line, new Segment2(Vector2.Zero, new Vector2(0, 500)))); // vuông góc: chưa ngược
            Assert.False(LevelAxisMarks.Reversed(Line, new Segment2(Vector2.Zero, Vector2.Zero)));

            Assert.Equal(Math.PI / 6, LevelAxisMarks.Turn(Line, new Segment2(Vector2.Zero, Angles.Direction(Math.PI / 6) * 50)), 9);
            Assert.Equal(-Math.PI / 2, LevelAxisMarks.Turn(Line, new Segment2(new Vector2(3, 3), new Vector2(3, -9))), 9);
            Assert.Equal(0, LevelAxisMarks.Turn(Line, new Segment2(Vector2.Zero, Vector2.Zero)), 9);
        }

        [Theory]
        [InlineData(100, 100, 100, false, 1)]        // không đổi gì
        [InlineData(100, 100, 50, false, 0.5)]       // đổi tỷ lệ
        [InlineData(150, 100, 100, false, 1)]        // người dùng vừa phóng 1,5 lần: giữ
        [InlineData(150, 100, 50, false, 0.5)]       // rồi đổi tỷ lệ: vẫn to hơn 1,5 lần
        [InlineData(150, 100, 100, true, 0.6666667)] // chọn tỷ lệ ở panel: đúng cỡ
        [InlineData(150, 0, 100, false, 0.6666667)]  // không rõ tỷ lệ cũ: về đúng tỷ lệ
        [InlineData(0, 100, 100, false, 1)]
        [InlineData(100, 100, 0, false, 1)]
        public void Mark_Size_Follows_Scale_But_Keeps_User_Size(double size, double drawn, double wanted, bool exact, double factor) =>
            Assert.Equal(factor, LevelAxisMarks.Resize(size, drawn, wanted, exact), 6);

        [Fact]
        public void New_Mark_On_Upright_Line_Runs_Outward()
        {
            var axis = new LevelAxis();
            var upright = new Segment2(Vector2.Zero, new Vector2(0, 5000));
            Assert.Equal(Math.PI / 2, LevelAxisMarks.Rotation(upright, axis), 9);
            Assert.True(RunsLeft(LevelAxisMarks.Symbol(null, axis, upright, false, "0", 100)));  // đầu dưới: vạch chạy ngược trục X của block = xuống dưới
            Assert.False(RunsLeft(LevelAxisMarks.Symbol(null, axis, upright, true, "0", 100)));
            Assert.Equal(0, LevelAxisMarks.Rotation(Line.Reversed(), axis) % (2 * Math.PI), 9);  // vẽ phải → trái: chữ vẫn xuôi
            Assert.True(RunsLeft(LevelAxisMarks.Symbol(null, axis, Line.Reversed(), true, "0", 100)));
        }

        private static bool RunsLeft(DeploySymbol symbol) => symbol.Attributes.First(a => a.Tag == LevelMarkTemplates.CosTag).RightAligned;

        [Fact]
        public void Look_And_New_Fields_Round_Trip()
        {
            var look = new LevelAxisLook { Template = LevelMarkTemplates.Circle };
            LevelAxisMarks.SetSide(new LevelAxis(), look, Line, true, true);
            LevelAxisLook back = LevelAxisMarks.LookSerializer.Unwrap(LevelAxisMarks.LookSerializer.Wrap(look));
            Assert.Equal(LevelMarkTemplates.Circle, back.Template);
            Assert.Single(back.Sides!);
            Assert.NotSame(look.Sides, look.Clone().Sides);

            var axis = new LevelAxis { Id = "x", StartMark = 5, MarkOwn = true, ShowEnd = true, NameHidden = true, EndFree = true, MarkScale = 50 };
            axis.Store(Line);
            LevelAxis copy = LevelAxisRules.Serializer.Unwrap(LevelAxisRules.Serializer.Wrap(axis));
            Assert.Equal(5, copy.StartMark);
            Assert.True(copy.MarkOwn && copy.ShowEnd && copy.NameHidden && copy.EndFree);
            Assert.False(copy.StartFree);
            Assert.Equal(50, copy.MarkScale, 9);
            Assert.Equal(10000, copy.StoredLine!.Value.End.X, 9);
            Assert.NotSame(axis.Ends, axis.Clone().Ends);

            var old = new DataEnvelope(LevelAxisRules.DataType, 1, "{\"id\":\"a\",\"cos\":0,\"mark\":7}"); // trục bản trước 06/12
            LevelAxis legacy = LevelAxisRules.Serializer.Unwrap(old);
            Assert.True(legacy.Legacy);
            Assert.Null(legacy.StoredLine);
            Assert.Equal(0, legacy.MarkScale);
        }

        private static List<LevelAxisEnds> Stack(params bool[] freeLeft)
        {
            // Ba trục cos 0 / 3600 / 7200, đầu trái x = 0, đầu phải x = 10000.
            var axes = new List<LevelAxisEnds>();
            for (int i = 0; i < 3; i++)
            {
                bool free = freeLeft.Length > i && freeLeft[i];
                axes.Add(new LevelAxisEnds("t" + i, new Segment2(new Vector2(0, i * 3600), new Vector2(10000, i * 3600)), free, false));
            }

            return axes;
        }

        [Fact]
        public void Dragging_Locked_End_Moves_Aligned_Ends_Along_Their_Lines()
        {
            List<LevelAxisEnds> axes = Stack();
            List<LevelAxisEndMove> moves = LevelAxisAlignment.Follow(axes, "t1", false, new Vector2(-1500, 3800)); // kéo lệch cao — chỉ lấy phần dọc nét

            Assert.Equal(2, moves.Count);
            Assert.All(moves, m => Assert.False(m.End));
            Assert.Equal(-1500, moves.First(m => m.Id == "t0").Point.X, 6);
            Assert.Equal(0, moves.First(m => m.Id == "t0").Point.Y, 6); // giữ cos
            Assert.Equal(7200, moves.First(m => m.Id == "t2").Point.Y, 6);

            Assert.Empty(LevelAxisAlignment.Follow(axes, "t1", false, new Vector2(0, 5000))); // chỉ dời ngang 0 → không kéo theo
        }

        [Fact]
        public void Free_End_Neither_Follows_Nor_Drags()
        {
            List<LevelAxisEnds> axes = Stack(false, true, false); // t1 bỏ khóa đầu trái
            List<LevelAxisEndMove> moves = LevelAxisAlignment.Follow(axes, "t0", false, new Vector2(-800, 0));
            Assert.Single(moves);
            Assert.Equal("t2", moves[0].Id);

            Assert.Empty(LevelAxisAlignment.Follow(axes, "t1", false, new Vector2(-800, 3600)));
            Assert.Empty(LevelAxisAlignment.Follow(axes, "t0", true, new Vector2(10000, 0))); // không dời
            Assert.Equal(3, LevelAxisAlignment.Aligned(axes, "t0", true).Count); // đầu phải vẫn khóa cả ba
        }

        [Fact]
        public void Unaligned_Or_Opposite_Ends_Do_Not_Follow()
        {
            var axes = new List<LevelAxisEnds>
            {
                new LevelAxisEnds("a", new Segment2(new Vector2(0, 0), new Vector2(10000, 0)), false, false),
                new LevelAxisEnds("b", new Segment2(new Vector2(500, 3600), new Vector2(10000, 3600)), false, false), // đầu trái lệch
                new LevelAxisEnds("c", new Segment2(new Vector2(10000, 7200), new Vector2(0, 7200)), false, false),   // vẽ ngược: đầu CUỐI ở x = 0
                new LevelAxisEnds("d", new Segment2(new Vector2(0, 0), new Vector2(0, 5000)), false, false),          // không song song
            };

            List<LevelAxisEndMove> moves = LevelAxisAlignment.Follow(axes, "a", false, new Vector2(-1000, 0));
            Assert.Single(moves);
            Assert.Equal("c", moves[0].Id);
            Assert.True(moves[0].End);
            Assert.Equal(-1000, moves[0].Point.X, 6);

            Assert.DoesNotContain(LevelAxisAlignment.Follow(axes, "a", false, new Vector2(10500, 0)), m => m.Id == "c"); // kéo quá đầu kia của c → không kéo c
        }

        [Fact]
        public void Guides_Span_Aligned_Ends_And_Vanish_When_Free()
        {
            List<LevelAxisEnds> axes = Stack();
            Segment2 guide = LevelAxisAlignment.Guide(axes, "t1", false)!.Value;
            Assert.Equal(0, guide.Start.X, 6);
            Assert.Equal(0, Math.Min(guide.Start.Y, guide.End.Y), 6);
            Assert.Equal(7200, Math.Max(guide.Start.Y, guide.End.Y), 6);
            Assert.Equal(2, LevelAxisAlignment.Guides(axes, "t1").Count);

            List<LevelAxisEnds> free = Stack(false, true, false);
            Assert.Null(LevelAxisAlignment.Guide(free, "t1", false));
            Assert.Single(LevelAxisAlignment.Guides(free, "t1"));
            Assert.Null(LevelAxisAlignment.Guide(axes, "khong-co", false));
        }

        [Fact]
        public void Relock_Snaps_To_Nearest_Locked_Row()
        {
            var axes = new List<LevelAxisEnds>
            {
                new LevelAxisEnds("a", new Segment2(new Vector2(0, 0), new Vector2(10000, 0)), false, false),
                new LevelAxisEnds("b", new Segment2(new Vector2(-2000, 3600), new Vector2(10000, 3600)), false, false),
                new LevelAxisEnds("x", new Segment2(new Vector2(-700, 7200), new Vector2(10000, 7200)), false, false), // vừa khóa lại, đang lệch
            };

            Vector2 back = LevelAxisAlignment.Realign(axes, "x", false)!.Value;
            Assert.Equal(0, back.X, 6); // gần 0 hơn −2000
            Assert.Equal(7200, back.Y, 6);

            var aligned = new List<LevelAxisEnds> { axes[0], axes[1], new LevelAxisEnds("x", new Segment2(back, new Vector2(10000, 7200)), false, false) };
            Assert.Null(LevelAxisAlignment.Realign(aligned, "x", false)); // đã thẳng hàng
            Assert.Null(LevelAxisAlignment.Realign(new List<LevelAxisEnds> { axes[0] }, "a", false)); // không còn hàng nào

            var onlyFree = new List<LevelAxisEnds>
            {
                new LevelAxisEnds("a", new Segment2(new Vector2(0, 0), new Vector2(10000, 0)), true, false),
                new LevelAxisEnds("x", new Segment2(new Vector2(-700, 7200), new Vector2(10000, 7200)), false, false),
            };
            Assert.Null(LevelAxisAlignment.Realign(onlyFree, "x", false)); // hàng bỏ khóa không tính
        }
    }
}
