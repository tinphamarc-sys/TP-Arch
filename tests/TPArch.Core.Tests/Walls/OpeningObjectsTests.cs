using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Cửa thành block riêng + đồng bộ sửa trên block cửa (ADR-0011, spec interop I3).</summary>
    public class OpeningObjectsTests
    {
        private static Wall MakeWall(double length = 6000)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(length, 0) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            return wall;
        }

        private static WallOpening Door(Wall wall, double station, double width = 900)
        {
            WallOpening door = WallOpening.CreateNew();
            door.Station = station;
            door.Width = width;
            door.Height = 2100;
            door.SillHeight = 0;
            door.Hinge = OpeningHinge.Start;
            door.Swing = OpeningSwing.Left;
            wall.Openings.Add(door);
            return door;
        }

        private static BimFingerprint Placed(double x, double y, double rotation = 0) =>
            new BimFingerprint { X = x, Y = y, Rotation = rotation, ScaleX = 1, ScaleY = 1 };

        private static FieldChange Attr(string tag, string before, string after) =>
            new FieldChange { Field = ChangeFields.AttributePrefix + tag, Label = tag, Before = before, After = after };

        private static readonly FieldChange Moved = new FieldChange { Field = ChangeFields.Position, Label = "Vị trí" };
        private static readonly FieldChange Turned = new FieldChange { Field = ChangeFields.Rotation, Label = "Góc" };
        private static readonly FieldChange Flipped = new FieldChange { Field = ChangeFields.Mirror, Label = "Lật" };

        [Fact]
        public void Anchor_Is_On_Wall_Centre_At_Door_Station()
        {
            Wall wall = MakeWall();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(0, 6000) };
            WallOpening door = Door(wall, 2000);

            (Vector2 point, double angle) = OpeningObjects.Anchor(wall, door)!.Value;

            Assert.Equal(0, point.X, 6);
            Assert.Equal(2000, point.Y, 6);
            Assert.Equal(Math.PI / 2, angle, 6);
        }

        [Fact]
        public void Local_Symbol_Moves_To_Anchor_Frame_And_Name_Follows_Shape()
        {
            var symbol = new OpeningSymbol("d", DoorSymbolKinds());
            symbol.Lines.Add(new Segment2(new Vector2(1000, 500), new Vector2(1000, 1400)));
            symbol.Arcs.Add(new ArcData(new Vector2(1000, 500), 900, Math.PI / 2, Math.PI));

            OpeningLocalSymbol local = OpeningObjects.ToLocal(symbol, new Vector2(1000, 500), Math.PI / 2);

            Assert.Equal(0, local.Lines[0].Start.X, 6);
            Assert.Equal(900, local.Lines[0].End.X, 6); // dọc tường (trục Y thật) → trục X cục bộ
            Assert.Equal(0, local.Lines[0].End.Y, 6);
            Assert.Equal(0, local.Arcs[0].StartAngle, 6);
            string name = OpeningObjects.BlockName("D1", local);
            Assert.StartsWith(OpeningObjects.BlockPrefix + "D1_", name);
            Assert.Equal(name, OpeningObjects.BlockName("d-1", OpeningObjects.ToLocal(symbol, new Vector2(1000, 500), Math.PI / 2))); // mã chỉ giữ chữ + số
            Assert.NotEqual(name, OpeningObjects.BlockName("D1", OpeningObjects.ToLocal(symbol, new Vector2(1000, 400), Math.PI / 2)));
            Assert.StartsWith(OpeningObjects.BlockPrefix + "CUA_", OpeningObjects.BlockName("", local));
        }

        [Fact]
        public void Attribute_Values_Carry_Code_And_Sizes()
        {
            Wall wall = MakeWall();
            Dictionary<string, string> values = OpeningObjects.AttributeValues(Door(wall, 2000), "D1");

            Assert.Equal("D1", values[OpeningAttributeTags.TypeCode]);
            Assert.Equal("900", values["rong"]);
            Assert.Equal("2100", values[OpeningAttributeTags.Height]);
            Assert.Equal("0", values[OpeningAttributeTags.Sill]);
            Assert.Equal(4, OpeningAttributeTags.All.Count);
        }

        [Fact]
        public void Move_Along_Wall_Changes_Station()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Moved }, Placed(2000, 0), Placed(3150, 40), Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.True(result.Changed);
            Assert.Equal(3150, door.Station, 6);
        }

        [Fact]
        public void Move_Off_Wall_Or_Into_Other_Door_Is_Rejected_Without_Change()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);
            Door(wall, 4000);

            OpeningSyncResult off = OpeningSync.Apply(wall, door, new[] { Moved }, Placed(2000, 0), Placed(2000, 3000), Array.Empty<DoorType>());
            OpeningSyncResult clash = OpeningSync.Apply(wall, door, new[] { Moved }, Placed(2000, 0), Placed(3800, 0), Array.Empty<DoorType>());
            OpeningSyncResult end = OpeningSync.Apply(wall, door, new[] { Moved }, Placed(2000, 0), Placed(5900, 0), Array.Empty<DoorType>());

            Assert.False(off.Ok);
            Assert.False(clash.Ok);
            Assert.False(end.Ok);
            Assert.Equal(2000, door.Station, 6);
        }

        [Fact]
        public void Rejected_Edit_Tells_What_The_User_Wanted_With_The_Doors_Own_Orientation()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);
            Door(wall, 4000);
            var scaled = new FieldChange { Field = ChangeFields.Scale, Label = "Tỷ lệ" };
            BimFingerprint after = Placed(3500, 0, Math.PI);
            after.ScaleX = 1.2;

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Moved, Turned, scaled }, Placed(2000, 0), after, Array.Empty<DoorType>());

            Assert.False(result.Ok);
            Assert.False(result.Detached); // còn trong tường, chỉ là chạm cửa khác → đứng riêng, có chỗ thì tự gắn
            Assert.Equal(1080, result.Wanted!.Width, 6);
            Assert.Equal(door.Hinge, result.Wanted.Hinge); // hướng nằm ở chỗ đặt block, không lật hai lần
            Assert.Equal(door.Swing, result.Wanted.Swing);
            Assert.Equal(door.Id, result.Wanted.Id);
            Assert.Equal(900, door.Width);
        }

        [Fact]
        public void Rotate_180_Flips_Hinge_And_Swing_Mirror_Flips_One()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);

            OpeningSync.Apply(wall, door, new[] { Turned }, Placed(2000, 0), Placed(2000, 0, Math.PI), Array.Empty<DoorType>());
            Assert.Equal(OpeningHinge.End, door.Hinge);
            Assert.Equal(OpeningSwing.Right, door.Swing);

            BimFingerprint mirroredAcrossWall = Placed(2000, 0);
            mirroredAcrossWall.ScaleY = -1;
            OpeningSync.Apply(wall, door, new[] { Flipped }, Placed(2000, 0), mirroredAcrossWall, Array.Empty<DoorType>());
            Assert.Equal(OpeningHinge.End, door.Hinge);
            Assert.Equal(OpeningSwing.Left, door.Swing); // lật qua trục tường → đổi hướng mở

            BimFingerprint mirroredAcrossNormal = Placed(2000, 0);
            mirroredAcrossNormal.ScaleX = -1;
            OpeningSync.Apply(wall, door, new[] { Flipped }, Placed(2000, 0), mirroredAcrossNormal, Array.Empty<DoorType>());
            Assert.Equal(OpeningHinge.Start, door.Hinge); // lật qua pháp tuyến → đổi bản lề
        }

        [Fact]
        public void Quarter_Turn_Is_Rejected()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Turned }, Placed(2000, 0), Placed(2000, 0, Math.PI / 2), Array.Empty<DoorType>());

            Assert.False(result.Ok);
            Assert.Contains("song song", result.Errors[0]);
        }

        [Fact]
        public void Attribute_Width_Keeps_Near_Jamb_And_Height_Sill_Apply()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 1000); // nách đầu tường gần hơn (550) → mép đầu đứng yên

            OpeningSyncResult result = OpeningSync.Apply(wall, door,
                new[] { Attr(OpeningAttributeTags.Width, "900", "1.200"), Attr(OpeningAttributeTags.Height, "2100", "2400"), Attr(OpeningAttributeTags.Sill, "0", "100") },
                Placed(1000, 0), Placed(1000, 0), Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.Equal(1200, door.Width, 6);
            Assert.Equal(550, door.Start, 6);
            Assert.Equal(2400, door.Height, 6);
            Assert.Equal(100, door.SillHeight, 6);
        }

        [Fact]
        public void Bad_Number_Or_Unknown_Type_Changes_Nothing()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);

            OpeningSyncResult bad = OpeningSync.Apply(wall, door, new[] { Attr(OpeningAttributeTags.Width, "900", "rộng"), Attr(OpeningAttributeTags.Height, "2100", "2400") },
                Placed(2000, 0), Placed(2000, 0), Array.Empty<DoorType>());
            OpeningSyncResult type = OpeningSync.Apply(wall, door, new[] { Attr(OpeningAttributeTags.TypeCode, "D1", "D99") },
                Placed(2000, 0), Placed(2000, 0), new List<DoorType>());

            Assert.False(bad.Ok);
            Assert.False(type.Ok);
            Assert.Contains("D99", type.Errors[0]);
            Assert.Equal(2100, door.Height, 6);
            Assert.Equal(900, door.Width, 6);
        }

        [Fact]
        public void Type_Code_Applies_Type_Sizes()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 3000);
            var d2 = new DoorType { Id = "t-d2", Code = "D2", Width = 1200, Height = 2400, SillHeight = 0 };

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Attr(OpeningAttributeTags.TypeCode, "D1", "d2") },
                Placed(3000, 0), Placed(3000, 0), new List<DoorType> { d2 });

            Assert.True(result.Ok);
            Assert.Equal("t-d2", door.TypeId);
            Assert.Equal(1200, door.Width, 6);
        }

        [Fact]
        public void Layer_And_Scale_Are_Ignored_With_Note()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);
            var layer = new FieldChange { Field = ChangeFields.Layer, Label = "Layer" };

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { layer }, Placed(2000, 0), Placed(2000, 0), Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.False(result.Changed);
            Assert.Single(result.Notes);
        }

        [Fact]
        public void Copy_Adds_Door_With_New_Id_Where_It_Fits()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 1000);

            OpeningSyncResult ok = OpeningSync.AddCopy(wall, door, new Vector2(4000, 20));
            OpeningSyncResult clash = OpeningSync.AddCopy(wall, door, new Vector2(1200, 0));
            OpeningSyncResult away = OpeningSync.AddCopy(wall, door, new Vector2(4000, 5000));

            Assert.True(ok.Ok);
            Assert.False(clash.Ok);
            Assert.False(away.Ok);
            Assert.Equal(2, wall.Openings.Count);
            Assert.NotEqual(door.Id, wall.Openings[1].Id);
            Assert.Equal(4000, wall.Openings[1].Station, 6);
        }

        [Fact]
        public void Wall_Keeps_Opening_Refs_And_Old_Json_Gets_Empty_List()
        {
            Wall wall = MakeWall();
            wall.OpeningRefs["o-1"] = 77;

            Wall back = WallStorage.Serializer.Unwrap(WallStorage.Serializer.Wrap(wall));
            Wall old = TPArch.Core.Persistence.JsonCodec.Deserialize<Wall>("{\"id\":\"w\"}");

            Assert.Equal(77, back.OpeningRefs["o-1"]);
            Assert.Empty(old.OpeningRefs);
        }

        [Fact]
        public void Opening_Ref_Round_Trips_And_Is_A_Wall_Category()
        {
            var item = new OpeningRef { WallId = "w", WallHandle = 12, OpeningId = "o" };

            OpeningRef back = OpeningRefStorage.Serializer.Unwrap(OpeningRefStorage.Serializer.Wrap(item));

            Assert.Equal(12, back.WallHandle);
            Assert.True(OpeningRefStorage.IsOpeningRef(OpeningRefStorage.Serializer.Wrap(back)));
            Assert.Equal(TPArch.Core.Project.ViewCategories.Walls, TPArch.Core.Project.ViewCategories.ForDataType(OpeningRefStorage.DataType));
        }

        private static string DoorSymbolKinds() => TPArch.Core.Settings.DoorSymbol.Door1;
    }
}
