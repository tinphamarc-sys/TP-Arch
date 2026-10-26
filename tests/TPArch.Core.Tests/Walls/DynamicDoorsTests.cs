using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Cửa vẽ bằng block động của người dùng / công ty (ADR-0011 I8a): bảng ánh xạ, giá trị đặt, quy đổi sửa → thông số cửa.</summary>
    public class DynamicDoorsTests
    {
        private static DoorBlockMap CompanyMap() => new DoorBlockMap
        {
            Enabled = true,
            WidthParam = "RCUA",
            AngleParam = "Opening Angle",
            HingeParam = "Hinge",
            SwingParam = "Swing",
            NameAttribute = "TEN_CUA",
            SizeAttribute = "KICH_THUOC",
        };

        private static Wall MakeWall()
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            return wall;
        }

        /// <summary>Cửa 900 tại station 2000, bản lề đầu, mở trái, block động "CUADI - MB - 1C".</summary>
        private static WallOpening DynamicDoor(Wall wall)
        {
            WallOpening door = WallOpening.CreateNew();
            door.Station = 2000;
            door.Width = 900;
            door.Height = 2200;
            door.Hinge = OpeningHinge.Start;
            door.Swing = OpeningSwing.Left;
            door.Style = new OpeningStyle { BlockName = "CUADI - MB - 1C", BlockBaseWidth = 900, Dynamic = CompanyMap() }.Normalize();
            wall.Openings.Add(door);
            return door;
        }

        /// <summary>Reference block động lúc tool vẽ: gốc = mép bản lề trên mặt tường phía mở (1550, 100), không xoay / lật.</summary>
        private static BimFingerprint Reference(double x = 1550, double y = 100, double rotation = 0, double scaleY = 1) =>
            new BimFingerprint { X = x, Y = y, Rotation = rotation, ScaleX = 1, ScaleY = scaleY };

        private static FieldChange Dyn(string name, string before, string after) =>
            new FieldChange { Field = ChangeFields.DynamicPrefix + name.ToUpperInvariant(), Label = name, Before = before, After = after };

        private static FieldChange Attr(string tag, string before, string after) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = tag, Before = before, After = after };

        [Fact]
        public void Suggest_Maps_Company_Door_Block()
        {
            var parameters = new[]
            {
                new DynamicParameterInfo("Origin", DynamicParameterKind.Other),
                new DynamicParameterInfo("DT", DynamicParameterKind.Distance, 200),
                new DynamicParameterInfo("RCUA", DynamicParameterKind.Distance, 900),
                new DynamicParameterInfo("Hinge", DynamicParameterKind.Flip),
                new DynamicParameterInfo("Swing", DynamicParameterKind.Flip),
                new DynamicParameterInfo("Opening Angle", DynamicParameterKind.Angle, Math.PI / 2),
            };

            DoorBlockMap map = DynamicDoors.Suggest(parameters, new[] { "TEN_CUA", "KICH_THUOC", "QUI_CACH" });

            Assert.True(map.Enabled);
            Assert.True(map.SameAs(CompanyMap()));
        }

        [Fact]
        public void Suggest_Falls_Back_To_First_Parameters_By_Kind()
        {
            var parameters = new[]
            {
                new DynamicParameterInfo("Distance1", DynamicParameterKind.Distance),
                new DynamicParameterInfo("Flip state1", DynamicParameterKind.Flip),
                new DynamicParameterInfo("Flip state2", DynamicParameterKind.Flip),
            };

            DoorBlockMap map = DynamicDoors.Suggest(parameters, null);

            Assert.Equal("Distance1", map.WidthParam);
            Assert.Equal("Flip state1", map.HingeParam);
            Assert.Equal("Flip state2", map.SwingParam);
            Assert.Equal(string.Empty, map.AngleParam);
            Assert.Equal(string.Empty, map.NameAttribute);
        }

        [Fact]
        public void Values_Set_Width_Angle_And_Reset_Flips()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);
            door.Style.SwingAngle = 45;

            Dictionary<string, double> values = DynamicDoors.Values(door, door.Style);

            Assert.Equal(900, values["rcua"], 6);
            Assert.Equal(Math.PI / 4, values["Opening Angle"], 6);
            Assert.Equal(0, values["Hinge"], 6);
            Assert.Equal(0, values["Swing"], 6);
        }

        [Fact]
        public void Attributes_Write_Type_Code_And_Size()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);

            Dictionary<string, string> values = DynamicDoors.Attributes(door, door.Style, "D1");

            Assert.Equal("D1", values["TEN_CUA"]);
            Assert.Equal("900x2200", values["KICH_THUOC"]);
        }

        [Fact]
        public void Block_Is_Not_Scaled_When_Width_Comes_From_Parameter()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);
            door.Width = 1200;
            var frame = new WallPathFrame(wall.Points, wall.Closed);

            BlockPlacement placement = OpeningSymbolGeometry.PlaceBlock(frame, 0, 1400, 2600, 100, -100, door, door.Style);

            Assert.Equal(1, placement.Scale, 6);
            Assert.Equal(1400, placement.Origin.X, 6);

            door.Style.Dynamic.WidthParam = string.Empty; // block động không có tham số rộng → co giãn đều như block thường
            Assert.Equal(1200.0 / 900, OpeningSymbolGeometry.PlaceBlock(frame, 0, 1400, 2600, 100, -100, door, door.Style).Scale, 6);
        }

        [Fact]
        public void Dragging_Width_Parameter_Resizes_Door()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Dyn("RCUA", "900", "1000") }, Reference(), Reference(),
                Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.True(result.Changed);
            Assert.Equal(1000, door.Width, 6);
        }

        [Fact]
        public void Flip_Parameters_Toggle_Hinge_And_Swing()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);

            OpeningSync.Apply(wall, door, new[] { Dyn("Hinge", "0", "1") }, Reference(), Reference(), Array.Empty<DoorType>());
            Assert.Equal(OpeningHinge.End, door.Hinge);
            Assert.Equal(OpeningSwing.Left, door.Swing);

            OpeningSync.Apply(wall, door, new[] { Dyn("Swing", "0", "1") }, Reference(), Reference(), Array.Empty<DoorType>());
            Assert.Equal(OpeningHinge.End, door.Hinge);
            Assert.Equal(OpeningSwing.Right, door.Swing);
        }

        [Fact]
        public void Moving_Reference_Moves_Anchor_Along_Wall()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);
            var moved = new FieldChange { Field = ChangeFields.Position, Label = "Vị trí" };

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { moved }, Reference(), Reference(2050), Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.Equal(2500, door.Station, 6);
            Assert.Equal(OpeningHinge.Start, door.Hinge);
        }

        [Fact]
        public void Mirroring_Reference_Across_Wall_Flips_Swing()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);
            var flipped = new FieldChange { Field = ChangeFields.Mirror, Label = "Lật" };

            // MIRROR qua tim tường (y = 0): gốc (1550, 100) → (1550, -100), lật Y.
            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { flipped }, Reference(), Reference(1550, -100, 0, -1),
                Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.Equal(2000, door.Station, 6);
            Assert.Equal(OpeningSwing.Right, door.Swing);
            Assert.Equal(OpeningHinge.Start, door.Hinge);
        }

        [Fact]
        public void Size_And_Name_Attributes_Change_Door()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);
            var types = new List<DoorType> { new DoorType { Id = "t-d2", Code = "D2", Width = 800, Height = 2000, Style = door.Style.Clone() } };

            OpeningSyncResult size = OpeningSync.Apply(wall, door, new[] { Attr("KICH_THUOC", "900x2200", "800x2000") }, Reference(), Reference(), types);
            Assert.True(size.Ok);
            Assert.Equal(800, door.Width, 6);
            Assert.Equal(2000, door.Height, 6);

            OpeningSyncResult unknown = OpeningSync.Apply(wall, door, new[] { Attr("TEN_CUA", "D1", "D9") }, Reference(), Reference(), types);
            Assert.False(unknown.Ok); // không có kiểu D9 → không đổi gì

            OpeningSyncResult code = OpeningSync.Apply(wall, door, new[] { Attr("TEN_CUA", "D1", "D2") }, Reference(), Reference(), types);
            Assert.True(code.Ok);
            Assert.Equal("t-d2", door.TypeId);
        }

        [Fact]
        public void Angle_Parameter_Changes_Swing_Angle_In_Degrees()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Dyn("Opening Angle", "1.5708", (Math.PI / 6).ToString("R", System.Globalization.CultureInfo.InvariantCulture)) },
                Reference(), Reference(), Array.Empty<DoorType>());

            Assert.True(result.Changed);
            Assert.Equal(30, door.Style.SwingAngle, 6);
        }

        [Fact]
        public void Unmapped_Parameter_Is_Noted_Not_Applied()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Dyn("DT", "200", "250") }, Reference(), Reference(), Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.False(result.Changed);
            Assert.Contains(result.Notes, n => n.Contains("DT"));
        }

        [Fact]
        public void Turn_Only_Fields_Do_Not_Move_Door()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);
            var flipped = new FieldChange { Field = ChangeFields.Mirror, Label = "Lật" };

            // Bản COPY lật qua tim ở chỗ khác: chỉ xét lật, không dời cửa đang xét.
            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { flipped }, Reference(), Reference(4550, -100, 0, -1),
                Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.Equal(2000, door.Station, 6);
            Assert.Equal(OpeningSwing.Right, door.Swing);
        }

        [Fact]
        public void Copy_Anchor_Follows_Reference_Transform()
        {
            Vector2 anchor = DynamicDoors.CopyAnchor(new Vector2(2000, 0), Reference(), Reference(3550, 100));

            Assert.Equal(4000, anchor.X, 6);
            Assert.Equal(0, anchor.Y, 6);
        }

        [Fact]
        public void Style_Round_Trips_Dynamic_Map_And_Old_Json_Is_Static()
        {
            var style = new OpeningStyle { BlockName = "CUADI", BlockBaseWidth = 900, Dynamic = CompanyMap() }.Normalize();

            OpeningStyle back = JsonCodec.Deserialize<OpeningStyle>(JsonCodec.Serialize(style));
            OpeningStyle old = JsonCodec.Deserialize<OpeningStyle>("{\"modelId\":\"\",\"blockName\":\"CUADI\",\"blockBaseWidth\":900}");

            Assert.True(back.IsDynamic);
            Assert.True(back.Dynamic.SameAs(CompanyMap()));
            Assert.True(back.SameDrawing(style));
            Assert.False(old.IsDynamic);
            Assert.True(old.HasBlock);
            Assert.False(old.SameDrawing(style));
        }

        [Fact]
        public void Static_Door_Still_Uses_Reference_As_Anchor()
        {
            Wall wall = MakeWall();
            WallOpening door = DynamicDoor(wall);
            door.Style.Dynamic.Enabled = false;
            var moved = new FieldChange { Field = ChangeFields.Position, Label = "Vị trí" };

            OpeningSync.Apply(wall, door, new[] { moved }, Reference(2000, 0), Reference(2500, 0), Array.Empty<DoorType>());

            Assert.Equal(2500, door.Station, 6);
            Assert.Equal(OpeningHinge.Start, door.Hinge);
        }
    }
}
