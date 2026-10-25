using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Tường thành block có tên + thuộc tính, áp sửa trên block tường (ADR-0011, spec interop I4).</summary>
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

        private static WallType Type(string code, double thickness) => new WallType
        {
            Id = "type-" + code,
            Code = code,
            MaterialId = "brick",
            Thickness = thickness,
            Hatch = true,
            Finishes = new WallFinishes(),
        };

        private static BimFingerprint Pose(double x, double y, double rotation = 0, double sx = 1, double sy = 1) =>
            new BimFingerprint { X = x, Y = y, Rotation = rotation, ScaleX = sx, ScaleY = sy };

        private static FieldChange Attr(string tag, string after) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = tag, Before = string.Empty, After = after };

        [Fact]
        public void BlockName_Has_Prefix_Code_And_Ignores_Door_Handles()
        {
            Wall wall = MakeWall();
            string first = WallObjects.BlockName(wall, "T-220");
            wall.OpeningRefs["o"] = 1234;

            Assert.StartsWith("TPA_TUONG_T220_", first);
            Assert.Equal(first, WallObjects.BlockName(wall, "T-220"));
            Assert.Single(wall.OpeningRefs); // không làm mất liên kết cửa
        }

        [Fact]
        public void BlockName_Changes_With_Geometry_And_Without_Code_Uses_T()
        {
            Wall wall = MakeWall();
            string before = WallObjects.BlockName(wall, null);
            wall.Path[1].X = 7000;

            Assert.StartsWith("TPA_TUONG_T_", before);
            Assert.NotEqual(before, WallObjects.BlockName(wall, null));
        }

        [Fact]
        public void AttributeValues_Are_Code_Thickness_Height_Base()
        {
            Wall wall = MakeWall();
            wall.BaseElevation = -450;

            Dictionary<string, string> values = WallObjects.AttributeValues(wall, "T200");

            Assert.Equal("T200", values[WallAttributeTags.TypeCode]);
            Assert.Equal("200", values[WallAttributeTags.Thickness]);
            Assert.Equal("3000", values[WallAttributeTags.Height]);
            Assert.Equal("-450", values[WallAttributeTags.BaseElevation]);
        }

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
        public void Thickness_Edit_Keeps_Centre_And_Clears_Type_When_No_Match()
        {
            Wall wall = MakeWall();
            wall.TypeId = "type-T200";
            double centre = wall.CenterOffset;

            WallSyncResult result = WallSync.ApplyAttributes(wall, new[] { Attr(WallAttributeTags.Thickness, "250") }, new[] { Type("T200", 200) });

            Assert.True(result.Ok);
            Assert.True(result.Changed);
            Assert.Equal(250, wall.Thickness, 6);
            Assert.Equal(centre, wall.CenterOffset, 6);
            Assert.Equal(string.Empty, wall.TypeId);
            Assert.NotEmpty(result.Notes);
        }

        [Fact]
        public void Thickness_Edit_On_Exterior_Wall_Keeps_Outer_Face()
        {
            Wall wall = MakeWall();
            double left = wall.LeftFaceOffset;

            WallSyncResult result = WallSync.ApplyAttributes(wall, new[] { Attr(WallAttributeTags.Thickness, "300") }, Array.Empty<WallType>(), exteriorSide: 1);

            Assert.True(result.Ok);
            Assert.Equal(left, wall.LeftFaceOffset, 6);
        }

        [Fact]
        public void Type_Code_Edit_Applies_Type()
        {
            Wall wall = MakeWall();

            WallSyncResult result = WallSync.ApplyAttributes(wall, new[] { Attr(WallAttributeTags.TypeCode, "t110") }, new[] { Type("T110", 110) });

            Assert.True(result.Ok);
            Assert.Equal("type-T110", wall.TypeId);
            Assert.Equal(110, wall.Thickness, 6);
        }

        [Fact]
        public void Height_And_Base_Edit_Make_Height_Manual()
        {
            Wall wall = MakeWall();
            wall.HeightMode = WallHeightMode.Auto;

            WallSyncResult result = WallSync.ApplyAttributes(wall,
                new[] { Attr(WallAttributeTags.Height, "3300"), Attr(WallAttributeTags.BaseElevation, "-150") }, Array.Empty<WallType>());

            Assert.True(result.Ok);
            Assert.True(wall.IsManualHeight);
            Assert.Equal(3300, wall.Height, 6);
            Assert.Equal(-150, wall.BaseElevation, 6);
        }

        [Fact]
        public void Bad_Values_Change_Nothing()
        {
            Wall wall = MakeWall();

            WallSyncResult result = WallSync.ApplyAttributes(wall,
                new[] { Attr(WallAttributeTags.Height, "3300"), Attr(WallAttributeTags.Thickness, "dày"), Attr(WallAttributeTags.TypeCode, "X9") },
                new[] { Type("T110", 110) });

            Assert.False(result.Ok);
            Assert.Equal(2, result.Errors.Count);
            Assert.Equal(3000, wall.Height, 6);
            Assert.Equal(200, wall.Thickness, 6);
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
