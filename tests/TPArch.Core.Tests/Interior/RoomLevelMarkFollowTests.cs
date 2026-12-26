using System;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Ký hiệu cos đi theo tên phòng sau MOVE / ROTATE / MIRROR / SCALE — không đi hai lần, không trả chỗ người dùng đã đặt (AGENTS mục 29, 37).</summary>
    public class RoomLevelMarkFollowTests
    {
        private static readonly Vector2 Label = new Vector2(3500, 2500);
        private static readonly Vector2 Home = new Vector2(-350, -370);
        private static readonly BlockPose Tag = new BlockPose(Label);
        private static readonly BlockPose Mark = new BlockPose(Label + Home, 0, 100, 100);

        private static RoomLevelMark Drawn(BlockPose tag, BlockPose mark, bool userPlaced = false)
        {
            var data = new RoomLevelMark { RoomId = "r", UserPlaced = userPlaced };
            data.Remember(tag, mark, 100);
            return data;
        }

        private static BlockPose Moved(BlockPose p, PlanarMap move)
        {
            Vector2 at = move.Apply(p.At);
            return new BlockPose(at, move.Apply(p.At + p.X) - at, move.Apply(p.At + p.Y) - at);
        }

        private static void Close(BlockPose expected, BlockPose actual) =>
            Assert.True(expected.Near(actual), $"{expected.At} {expected.X} {expected.Y} ≠ {actual.At} {actual.X} {actual.Y}");

        /// <summary>Lệnh của người dùng áp lên cả tag lẫn cos.</summary>
        public static TheoryData<double, double, double, double, bool> Commands => new TheoryData<double, double, double, double, bool>
        {
            { 500, 0, 0, 1, false }, { 9000, 700, 0, 1, false }, { 0, 0, 30, 1, false }, { 200, -300, 180, 1, false }, { 0, 0, 0, 1.5, false }, { 0, 0, 0, 1, true }, { 100, 0, 60, 0.5, true },
        };

        [Theory]
        [MemberData(nameof(Commands))]
        public void Both_Picked_Go_Once(double dx, double dy, double degrees, double factor, bool mirrored)
        {
            foreach (bool placed in new[] { false, true })
            {
                BlockPose mark = placed ? new BlockPose(Label + new Vector2(900, 400), Angles.ToRadians(15), 80, 80) : Mark;
                var command = new PlanarMap(Label + new Vector2(50, 60), Label + new Vector2(50 + dx, 60 + dy), Angles.ToRadians(degrees), factor, mirrored);
                BlockPose now = Moved(mark, command);
                (PlanarMap move, bool own) = RoomLevelMarkRules.Follow(now, Drawn(Tag, mark, placed), Moved(Tag, command), Home);
                Close(now, Moved(now, move));
                Assert.Equal(placed, own);
            }
        }

        [Fact]
        public void Tag_Moved_Alone_Takes_The_Mark_Along()
        {
            var tag = new BlockPose(Label + new Vector2(500, -200));
            (PlanarMap move, bool own) = RoomLevelMarkRules.Follow(Mark, Drawn(Tag, Mark), tag, Home, touched: false);
            Close(new BlockPose(tag.At + Home, 0, 100, 100), Moved(Mark, move));
            Assert.False(own);
        }

        [Fact]
        public void Tag_Turned_Alone_Turns_The_Mark_Under_It()
        {
            double turn = Angles.ToRadians(30);
            var tag = new BlockPose(Label, turn);
            (PlanarMap move, bool own) = RoomLevelMarkRules.Follow(Mark, Drawn(Tag, Mark), tag, Home, touched: false);
            Close(new BlockPose(tag.Apply(Home), turn, 100, 100), Moved(Mark, move));
            Assert.False(own);
        }

        [Fact]
        public void Tag_Scaled_Alone_Scales_The_Mark_And_The_Gap()
        {
            var tag = new BlockPose(Label, 0, 1.5, 1.5);
            (PlanarMap move, _) = RoomLevelMarkRules.Follow(Mark, Drawn(Tag, Mark), tag, Home, touched: false);
            Close(new BlockPose(Label + (Home * 1.5), 0, 150, 150), Moved(Mark, move));
        }

        [Theory]
        [InlineData(-1, 1, 0, 0)]    // lật qua trục đứng: chữ vẫn ngang
        [InlineData(1, -1, 0, 0)]    // lật qua trục ngang
        [InlineData(1, -1, 90, 90)]  // lật qua đường 45°: chữ dựng đứng
        [InlineData(1, -1, 200, 20)]
        public void Tag_Mirrored_Alone_Keeps_The_Mark_Readable(double scaleX, double scaleY, double degrees, double read)
        {
            var tag = new BlockPose(Label, Angles.ToRadians(degrees), scaleX, scaleY);
            (PlanarMap move, _) = RoomLevelMarkRules.Follow(Mark, Drawn(Tag, Mark), tag, Home, touched: false);
            var upright = new BlockPose(Label, Angles.ToRadians(read));
            Close(new BlockPose(upright.Apply(Home), Angles.ToRadians(read), 100, 100), Moved(Mark, move));
        }

        [Fact]
        public void Mark_Moved_By_The_User_Stays_Then_Follows_With_Its_Offset()
        {
            var own = new BlockPose(new Vector2(900, 900), Angles.ToRadians(10), 120, 120);
            (PlanarMap stay, bool placed) = RoomLevelMarkRules.Follow(own, Drawn(Tag, Mark), Tag, Home);
            Close(own, Moved(own, stay));
            Assert.True(placed);

            // Sau đó dời / xoay tag → cos giữ độ lệch, xoay quanh tag.
            var tag = new BlockPose(Label + new Vector2(100, 0), Angles.ToRadians(90));
            (PlanarMap move, bool still) = RoomLevelMarkRules.Follow(own, Drawn(Tag, own, true), tag, Home, touched: false);
            Vector2 offset = own.At - Label;
            Close(new BlockPose(tag.At + offset.PerpendicularLeft(), Angles.ToRadians(100), 120, 120), Moved(own, move));
            Assert.True(still);

            // Dời riêng cos mà chưa kịp ghi, rồi dời tag → vẫn đi theo từ chỗ người dùng đặt.
            (PlanarMap late, bool mine) = RoomLevelMarkRules.Follow(own, Drawn(Tag, Mark), new BlockPose(Label + new Vector2(100, 0)), Home, touched: false);
            Close(new BlockPose(own.At + new Vector2(100, 0), Angles.ToRadians(10), 120, 120), Moved(own, late));
            Assert.True(mine);
        }

        [Fact]
        public void New_Drawing_Scale_Only_Changes_The_Part_The_Tool_Drew()
        {
            // 1/100 → 1/50, người dùng đã tự phóng cos 1,2 lần tại chỗ.
            var own = new BlockPose(Mark.At, 0, 120, 120);
            (PlanarMap move, _) = RoomLevelMarkRules.Follow(own, Drawn(Tag, own, true), Tag, Home / 2, rescale: 0.5);
            Close(new BlockPose(Mark.At, 0, 60, 60), Moved(own, move));

            (PlanarMap auto, bool placed) = RoomLevelMarkRules.Follow(Mark, Drawn(Tag, Mark), Tag, Home / 2, rescale: 0.5);
            Close(new BlockPose(Label + (Home / 2), 0, 50, 50), Moved(Mark, auto));
            Assert.False(placed);
        }

        [Fact]
        public void Drawings_Before_Poses_Were_Saved_Still_Work()
        {
            var old = new RoomLevelMark { RoomId = "r", LabelX = Label.X, LabelY = Label.Y, MarkX = Mark.At.X, MarkY = Mark.At.Y };

            // Đứng yên / dời tag một mình / dời cả hai / dời riêng cos.
            Close(Mark, Moved(Mark, RoomLevelMarkRules.Follow(Mark, old, Tag, Home).Move));
            var tag = new BlockPose(Label + new Vector2(500, 0));
            Close(new BlockPose(tag.At + Home, 0, 100, 100), Moved(Mark, RoomLevelMarkRules.Follow(Mark, old, tag, Home, touched: false).Move));
            var both = new BlockPose(tag.At + Home, 0, 100, 100);
            Close(both, Moved(both, RoomLevelMarkRules.Follow(both, old, tag, Home).Move));
            var own = new BlockPose(new Vector2(900, 900), 0, 100, 100);
            Assert.True(RoomLevelMarkRules.Follow(own, old, Tag, Home).UserPlaced);

            // Xoay / phóng cả hai.
            var command = new PlanarMap(Vector2.Zero, Vector2.Zero, Angles.ToRadians(30), 1.5);
            BlockPose now = Moved(Mark, command);
            (PlanarMap move, bool placed) = RoomLevelMarkRules.Follow(now, old, Moved(Tag, command), Home);
            Close(now, Moved(now, move));
            Assert.False(placed);

            // Phóng một mình tag.
            var bigger = new BlockPose(Label, 0, 1.5, 1.5);
            Close(new BlockPose(Label + (Home * 1.5), 0, 150, 150), Moved(Mark, RoomLevelMarkRules.Follow(Mark, old, bigger, Home, touched: false).Move));
        }

        [Fact]
        public void Poses_Round_Trip_And_Old_Data_Reads_Empty()
        {
            RoomLevelMark data = Drawn(new BlockPose(Label, 0.5, 2, -2), new BlockPose(Mark.At, -0.5, 100, 90));
            RoomLevelMark back = RoomLevelMarkStorage.TryRead(RoomLevelMarkStorage.Serializer.Wrap(data))!;
            Assert.Equal(data.TagTurn, back.TagTurn, 12);
            Assert.Equal(-2, back.TagScaleY, 9);
            Assert.Equal(90, back.ScaleY, 9);
            Assert.Equal(100, back.Scale, 9);
            Assert.Equal(0, RoomLevelMarkStorage.TryRead(RoomLevelMarkStorage.Serializer.Wrap(new RoomLevelMark()))!.TagScaleX);
        }
    }
}
