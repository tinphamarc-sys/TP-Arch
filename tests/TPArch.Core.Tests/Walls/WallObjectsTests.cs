using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Mã BIM / bản sao tường, dời / xoay / lật theo tư thế vân tay (block tường cũ I4, nét tim ADR-0021).</summary>
    public class WallObjectsTests
    {
        private static Wall MakeWall()
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            wall.MaterialId = "brick";
            return wall;
        }

        private static BimFingerprint Pose(double x, double y, double rotation = 0, double sx = 1, double sy = 1) =>
            new BimFingerprint { X = x, Y = y, Rotation = rotation, ScaleX = sx, ScaleY = sy };

        [Fact]
        public void MakeCopy_Gives_New_Ids_And_Drops_Door_Links()
        {
            Wall wall = MakeWall();
            WallOpening door = WallOpening.CreateNew();
            wall.Openings.Add(door);
            wall.OpeningRefs[door.Id] = 77;
            string oldWall = wall.Id;
            string oldDoor = door.Id;

            WallObjects.MakeCopy(wall);

            Assert.NotEqual(oldWall, wall.Id);
            Assert.NotEqual(oldDoor, wall.Openings[0].Id);
            Assert.Empty(wall.OpeningRefs);
        }

        [Fact]
        public void Pose_Move_Shifts_Path()
        {
            Wall wall = MakeWall();

            WallSyncResult result = WallSync.ApplyPose(wall, Pose(0, 0), Pose(500, -300));

            Assert.True(result.Changed);
            Assert.Equal(500, wall.Path[0].X, 6);
            Assert.Equal(-300, wall.Path[0].Y, 6);
            Assert.Equal(6500, wall.Path[1].X, 6);
        }

        [Fact]
        public void Pose_Rotate_About_Insertion_Point()
        {
            Wall wall = MakeWall();

            WallSync.ApplyPose(wall, Pose(0, 0), Pose(0, 0, Math.PI / 2));

            Assert.Equal(0, wall.Path[1].X, 6);
            Assert.Equal(6000, wall.Path[1].Y, 6);
        }

        [Fact]
        public void Pose_Mirror_Reverses_Path_So_Left_Face_Stays_Correct()
        {
            Wall wall = MakeWall();

            WallSyncResult result = WallSync.ApplyPose(wall, Pose(0, 0), Pose(0, 0, 0, sx: -1));

            Assert.True(result.Changed);
            // Lật qua trục Y: (0,0)–(6000,0) → (0,0)–(−6000,0), rồi đảo chiều đường vẽ.
            Assert.Equal(-6000, wall.Path[0].X, 6);
            Assert.Equal(0, wall.Path[1].X, 6);
        }

        [Fact]
        public void Pose_Relative_To_Moved_Base()
        {
            // Gốc đã dời (500, 0); đối tác dời tiếp thêm 100 → tường dời 100.
            Wall wall = MakeWall();

            WallSync.ApplyPose(wall, Pose(500, 0), Pose(600, 0));

            Assert.Equal(100, wall.Path[0].X, 6);
        }

        [Fact]
        public void Pose_Scale_Is_Error_And_Unchanged_Pose_Is_No_Change()
        {
            Wall wall = MakeWall();

            Assert.False(WallSync.ApplyPose(wall, Pose(0, 0), Pose(0, 0, 0, 2, 2)).Ok);
            WallSyncResult same = WallSync.ApplyPose(wall, Pose(10, 10, 0.3), Pose(10, 10, 0.3));
            Assert.True(same.Ok);
            Assert.False(same.Changed);
            Assert.Equal(0, wall.Path[0].X, 6);
        }
    }
}
