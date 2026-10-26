using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Nhận nuôi block cửa / nét tường chưa có dữ liệu BIM (ADR-0011 I8b).</summary>
    public class WallAdoptionTests
    {
        private static Wall MakeWall(double y = 0)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, y), new WallVertex(6000, y) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            return wall;
        }

        private static DoorModel StaticModel() => new DoorModel
        {
            Id = "m1",
            Name = "Cửa block",
            Width = 900,
            Height = 2200,
            Style = new OpeningStyle { BlockName = "CUA_GO", BlockBaseWidth = 900 }.Normalize(),
        };

        private static DoorModel DynamicModel() => new DoorModel
        {
            Id = "m2",
            Name = "Cửa công ty",
            Width = 900,
            Height = 2200,
            Style = new OpeningStyle
            {
                BlockName = "CUADI - MB - 1C",
                BlockBaseWidth = 900,
                Dynamic = new DoorBlockMap
                {
                    Enabled = true, WidthParam = "RCUA", HingeParam = "Hinge", SwingParam = "Swing", NameAttribute = "TEN_CUA", SizeAttribute = "KICH_THUOC",
                },
            }.Normalize(),
        };

        private static BimFingerprint Block(string name, double x, double y, double rotation = 0, double scaleX = 1, double scaleY = 1) =>
            new BimFingerprint { Block = name, X = x, Y = y, Rotation = rotation, ScaleX = scaleX, ScaleY = scaleY };

        [Fact]
        public void Unknown_Block_Is_Not_A_Door()
        {
            Assert.Null(DoorAdoption.Read(Block("BAN_GHE", 0, 0), null, new[] { StaticModel() }, new OpeningTemplate()));
        }

        [Fact]
        public void Static_Library_Block_Becomes_Opening_On_Wall()
        {
            Wall wall = MakeWall();
            // Gốc = mép bản lề (1550) trên mặt tường phía mở (y = 100), tỷ lệ 1,2 → rộng 1080.
            AdoptedDoor door = DoorAdoption.Read(Block("CUA_GO", 1550, 100, 0, 1.2, 1.2), null, new[] { StaticModel() }, new OpeningTemplate())!;

            Assert.Equal(1, DoorAdoption.FindWall(new[] { MakeWall(5000), wall }, door.Center));
            OpeningSyncResult result = DoorAdoption.Add(wall, door);

            Assert.True(result.Ok);
            WallOpening opening = Assert.Single(wall.Openings);
            Assert.Equal(1080, opening.Width, 6);
            Assert.Equal(1550 + 540, opening.Station, 6);
            Assert.Equal(OpeningHinge.Start, opening.Hinge);
            Assert.Equal(OpeningSwing.Left, opening.Swing);
            Assert.Equal("m1", opening.Style.ModelId);
        }

        [Fact]
        public void Block_Turned_And_Mirrored_Gives_Hinge_End_Swing_Right()
        {
            Wall wall = MakeWall();
            // Xoay 180° + lật Y: gốc ở mép phải (2450), X ngược chiều tường → bản lề cuối; Y = (0, −1) × −1 = (0, 1) → vẫn mở về bên trái.
            AdoptedDoor door = DoorAdoption.Read(Block("CUA_GO", 2450, -100, Math.PI, 1, -1), null, new[] { StaticModel() }, new OpeningTemplate())!;

            DoorAdoption.Add(wall, door);

            WallOpening opening = Assert.Single(wall.Openings);
            Assert.Equal(2000, opening.Station, 6);
            Assert.Equal(OpeningHinge.End, opening.Hinge);
            Assert.Equal(OpeningSwing.Left, opening.Swing);
        }

        [Fact]
        public void Dynamic_Block_Reads_Width_Flips_Name_And_Size()
        {
            Wall wall = MakeWall();
            BimFingerprint block = Block("CUADI - MB - 1C", 1500, 100);
            block.Dynamic["RCUA"] = "1000";
            block.Dynamic["Hinge"] = "1";
            block.Attributes["TEN_CUA"] = "D2";
            block.Attributes["KICH_THUOC"] = "1000x2400";
            var types = new List<DoorType> { new DoorType { Id = "t-d2", Code = "D2", Width = 1000, Height = 2400, Style = DynamicModel().Style.Clone() } };

            AdoptedDoor door = DoorAdoption.Read(block, types, new[] { DynamicModel() }, new OpeningTemplate())!;
            OpeningSyncResult result = DoorAdoption.Add(wall, door);

            Assert.True(result.Ok);
            WallOpening opening = Assert.Single(wall.Openings);
            Assert.Equal(2000, opening.Station, 6);
            Assert.Equal(1000, opening.Width, 6);
            Assert.Equal(2400, opening.Height, 6);
            Assert.Equal(OpeningHinge.End, opening.Hinge); // tham số lật bản lề đang bật
            Assert.Equal("t-d2", opening.TypeId);
        }

        [Fact]
        public void Tool_Door_Block_Uses_Attributes_And_Type_Code()
        {
            Wall wall = MakeWall();
            BimFingerprint block = Block(OpeningObjects.BlockPrefix + "D1_ABCDEF01", 3000, 0);
            block.Attributes[OpeningAttributeTags.TypeCode] = "D1";
            block.Attributes[OpeningAttributeTags.Width] = "800";
            block.Attributes[OpeningAttributeTags.Sill] = "100";
            var types = new List<DoorType> { new DoorType { Id = "t-d1", Code = "D1", Width = 900, Height = 2100, Style = new OpeningStyle() } };

            AdoptedDoor door = DoorAdoption.Read(block, types, null, new OpeningTemplate { Width = 700, Height = 2000 })!;
            DoorAdoption.Add(wall, door);

            WallOpening opening = Assert.Single(wall.Openings);
            Assert.Equal(3000, opening.Station, 6);
            Assert.Equal(800, opening.Width, 6);
            Assert.Equal(100, opening.SillHeight, 6);
            Assert.Equal("t-d1", opening.TypeId);
            Assert.NotEmpty(door.Notes);
        }

        [Fact]
        public void Door_Away_From_Walls_Finds_No_Wall_And_Clash_Is_Rejected()
        {
            Wall wall = MakeWall();
            Assert.Null(DoorAdoption.FindWall(new[] { wall }, new Vector2(2000, 800)));

            AdoptedDoor first = DoorAdoption.Read(Block("CUA_GO", 1550, 100), null, new[] { StaticModel() }, new OpeningTemplate())!;
            AdoptedDoor second = DoorAdoption.Read(Block("CUA_GO", 1700, 100), null, new[] { StaticModel() }, new OpeningTemplate())!;
            Assert.True(DoorAdoption.Add(wall, first).Ok);
            Assert.False(DoorAdoption.Add(wall, second).Ok);
            Assert.Single(wall.Openings);
        }

        [Fact]
        public void Curve_Path_Round_Trips_And_Builds_Wall()
        {
            var line = new BimFingerprint { Kind = BimKinds.WallLine };
            CurvePath.Write(line, new[] { new Vector2(0, 0), new Vector2(4000.004, 0), new Vector2(4000, 3000) }, closed: false);

            Assert.True(CurvePath.TryRead(line, out List<Vector2> points, out bool closed));
            Assert.Equal(3, points.Count);
            Assert.False(closed);
            Assert.Equal(0, line.X, 6);

            var same = new BimFingerprint();
            CurvePath.Write(same, points, false);
            Assert.True(CurvePath.Same(line, same));

            Wall wall = WallLineAdoption.Create(line, new WallTemplate { Thickness = 220 }, new ProjectSettings());
            Assert.Equal(3, wall.Path.Count);
            Assert.Equal(220, wall.Thickness, 6);
            Assert.Throws<ArgumentException>(() => WallLineAdoption.Create(new BimFingerprint(), new WallTemplate(), new ProjectSettings()));
        }
    }
}
