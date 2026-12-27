using System;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using Xunit;

namespace TPArch.Core.Tests.Interop
{
    /// <summary>Tư thế bản chèn đọc đủ MOVE / ROTATE / MIRROR / SCALE (AGENTS mục 29, 37).</summary>
    public class BlockPoseTests
    {
        private static void Same(Vector2 expected, Vector2 actual)
        {
            Assert.Equal(expected.X, actual.X, 6);
            Assert.Equal(expected.Y, actual.Y, 6);
        }

        [Fact]
        public void Point_Goes_Into_The_Block_And_Back()
        {
            var pose = new BlockPose(new Vector2(1000, 2000), Angles.ToRadians(30), -2, 3);
            Vector2 local = pose.Local(new Vector2(1500, 2600));
            Same(new Vector2(1500, 2600), pose.Apply(local));
            Same(new Vector2(1000, 2000), pose.Apply(Vector2.Zero));
            Assert.True(pose.Mirrored);
            Assert.False(pose.Uniform);
            Assert.Equal(Math.Sqrt(6), pose.Size, 9);
        }

        [Fact]
        public void Unit_Keeps_Place_Turn_And_Mirror()
        {
            BlockPose unit = new BlockPose(new Vector2(5, 6), Angles.ToRadians(40), -100, 50).Sized(1);
            Assert.True(unit.Near(new BlockPose(new Vector2(5, 6), Angles.ToRadians(40), -1, 1)));
            Assert.Equal(1, unit.Size, 9);
        }

        [Fact]
        public void Two_Ways_Of_Writing_One_Mirror_Are_One_Pose()
        {
            // Lật qua trục đứng: AutoCAD ghi tỷ lệ X âm, hoặc tỷ lệ Y âm + xoay 180°.
            Assert.True(new BlockPose(Vector2.Zero, 0, -1, 1).Near(new BlockPose(Vector2.Zero, Math.PI, 1, -1)));
            Assert.False(new BlockPose(Vector2.Zero, 0, -1, 1).Near(new BlockPose(Vector2.Zero, 0, 1, -1)));
        }

        [Theory]
        [InlineData(500, -200, 0, 1, false)]
        [InlineData(0, 0, 30, 1, false)]
        [InlineData(9000, 700, -75, 1.5, false)]
        [InlineData(300, 0, 20, 0.5, true)]
        public void Things_Moved_Together_Stay_Together(double dx, double dy, double degrees, double factor, bool mirrored)
        {
            var move = new PlanarMap(new Vector2(100, 100), new Vector2(100 + dx, 100 + dy), Angles.ToRadians(degrees), factor, mirrored);
            BlockPose Moved(BlockPose p)
            {
                Vector2 at = move.Apply(p.At);
                return new BlockPose(at, move.Apply(p.At + p.X) - at, move.Apply(p.At + p.Y) - at);
            }

            var tag = new BlockPose(new Vector2(3500, 2500));
            var mark = new BlockPose(new Vector2(3144, 2130), 0, 100, 100);
            BlockPose movedTag = Moved(tag);

            Assert.True(mark.Carried(tag, movedTag).Near(Moved(mark)));
            Same(move.Apply(new Vector2(-40, 75)), BlockPose.Map(tag, movedTag)(new Vector2(-40, 75)));
            Assert.False(mark.Carried(tag, movedTag).Near(mark));
        }

        [Theory]
        [InlineData(0, 1, 1)]
        [InlineData(30, 100, 100)]
        [InlineData(200, -100, 100)]
        [InlineData(-45, 50, -80)]
        public void Turn_And_Scales_Write_The_Same_Pose_Again(double degrees, double scaleX, double scaleY)
        {
            var pose = new BlockPose(new Vector2(7, 8), Angles.ToRadians(degrees), scaleX, scaleY);
            Assert.True(new BlockPose(pose.At, pose.Turn, pose.ScaleX, pose.ScaleY).Near(pose));
        }

        [Fact]
        public void Pose_Is_Read_From_The_Fingerprint()
        {
            var stamp = new BimFingerprint { X = 10, Y = 20, Rotation = Math.PI / 2, ScaleX = 2, ScaleY = 2 };
            BlockPose pose = BlockPose.Of(stamp);
            Same(new Vector2(10, 22), pose.Apply(new Vector2(1, 0)));
            Same(new Vector2(8, 20), pose.Apply(new Vector2(0, 1)));
        }
    }
}
