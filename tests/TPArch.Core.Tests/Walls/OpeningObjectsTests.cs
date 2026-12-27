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

        // ---------- Sửa tự do (AGENTS mục 37, rà 25/12) ----------

        private static readonly FieldChange Scaled = new FieldChange { Field = ChangeFields.Scale, Label = "Tỷ lệ" };

        private static BimFingerprint Sized(double x, double y, double scale, double rotation = 0) =>
            new BimFingerprint { X = x, Y = y, Rotation = rotation, ScaleX = scale, ScaleY = scale };

        private static OpeningSyncResult Copy(Wall wall, WallOpening door, BimFingerprint after, params FieldChange[] fields) =>
            OpeningSync.Duplicate(wall, door, fields, Placed(1000, 0), after, Array.Empty<DoorType>());

        [Fact]
        public void User_Copy_Stands_Where_The_User_Put_It()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 1000);

            OpeningSyncResult along = Copy(wall, door, Placed(4000, 0), Moved);
            OpeningSyncResult beside = Copy(wall, door, Placed(2500, 730), Moved); // 730 mm ngoài tường: trước đây bị hút vào tường
            OpeningSyncResult clash = Copy(wall, door, Placed(1200, 0), Moved);
            OpeningSyncResult inPlace = Copy(wall, door, Placed(1000, 0));

            Assert.True(along.Ok);
            Assert.True(along.Changed);
            Assert.False(beside.Ok);
            Assert.True(beside.Detached); // người gọi để bản chép đứng riêng ở đúng chỗ đó
            Assert.False(clash.Ok);
            Assert.False(clash.Detached);
            Assert.False(inPlace.Ok); // chép tại chỗ: không thêm cửa đè lên cửa gốc
            Assert.Equal(2, wall.Openings.Count);
            Assert.NotEqual(door.Id, wall.Openings[1].Id);
            Assert.Equal(4000, wall.Openings[1].Station, 6);
            Assert.Equal(1000, door.Station, 6);
        }

        [Fact]
        public void User_Copy_Keeps_Its_Own_Depth_Size_And_Turn()
        {
            Wall wall = MakeWall(12000);
            WallOpening door = Door(wall, 1000);

            Assert.True(Copy(wall, door, Placed(3000, -40), Moved).Ok); // lùi 40 vào tường
            Assert.True(Copy(wall, door, Sized(6000, 0, 1.5), Moved, Scaled).Ok);
            Assert.True(Copy(wall, door, Placed(9000, 0, Math.PI), Moved, Turned).Ok);
            OpeningSyncResult slanted = Copy(wall, door, Placed(11000, 0, Math.PI / 6), Moved, Turned);

            Assert.Equal(40, wall.Openings[1].Depth);
            Assert.Null(door.Depth);
            Assert.Equal(1350, wall.Openings[2].Width, 6);
            Assert.Equal(900, door.Width, 6);
            Assert.Equal(OpeningHinge.End, wall.Openings[3].Hinge);
            Assert.Equal(OpeningSwing.Right, wall.Openings[3].Swing);
            Assert.False(slanted.Ok); // xoay lệch: không nắn thẳng lại, người gọi để đứng riêng
            Assert.Equal(4, wall.Openings.Count);
        }

        [Fact]
        public void Scaling_About_A_Point_On_The_Wall_Face_Does_Not_Move_The_Door_Sideways()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);

            // SCALE 1,5 quanh góc cửa (1550, 100) ở mặt tường: neo (2000, 0) → (2225, −50).
            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Moved, Scaled }, Placed(2000, 0), Sized(2225, -50, 1.5), Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.Equal(1350, door.Width, 6);
            Assert.Equal(2225, door.Station, 6);
            Assert.Equal(1550, door.Start, 6); // bản lề đứng yên
            Assert.Null(door.Depth);
        }

        [Fact]
        public void Mirror_Along_The_Wall_Measures_The_Depth_From_The_New_Open_Side()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);
            door.Depth = 30; // cách mặt trái (y = 100) 30
            BimFingerprint after = Placed(2000, 20); // gương nằm ngang ở y = 10
            after.ScaleY = -1;

            OpeningSyncResult result = OpeningSync.Apply(wall, door, new[] { Moved, Flipped }, Placed(2000, 0), after, Array.Empty<DoorType>());

            Assert.True(result.Ok);
            Assert.Equal(OpeningSwing.Right, door.Swing);
            Assert.Equal(50, door.Depth); // soi gương: cách mặt phải 30, dời lên thêm 20
        }

        /// <summary>Cả tường lẫn block cửa đi theo <paramref name="map"/> trong một lệnh.</summary>
        private static (Wall Now, BimFingerprint Before, BimFingerprint After) Together(Wall wall, WallOpening door, Func<Vector2, Vector2> map, bool mirrored, double scale)
        {
            (Vector2 at, double angle) = OpeningObjects.Anchor(wall, door)!.Value;
            BimFingerprint before = Placed(at.X, at.Y, angle);
            (Vector2 position, double rotation, double scaleY) = BimPose.Apply(map, at, angle, 1, 1);
            var after = new BimFingerprint { X = position.X, Y = position.Y, Rotation = rotation, ScaleX = scale, ScaleY = scaleY * scale };
            Wall now = WallStorage.Clone(wall);
            WallTransform.Apply(now, map, mirrored, scale);
            return (now, before, after);
        }

        [Fact]
        public void Door_That_Went_With_Its_Wall_Is_Not_Moved_Twice()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);
            var maps = new (Func<Vector2, Vector2> Map, bool Mirrored, double Scale)[]
            {
                (p => p + new Vector2(37, 23), false, 1),
                (p => OpeningObjects.Rotate(p - new Vector2(900, 400), Math.PI / 6) + new Vector2(900, 400), false, 1),
                (p => new Vector2(9000 - p.X, p.Y), true, 1),
                (p => new Vector2(p.X, 700 - p.Y), true, 1),
                (p => new Vector2(-100, -100) + ((p - new Vector2(-100, -100)) * 1.5), false, 1.5),
            };
            foreach ((Func<Vector2, Vector2> map, bool mirrored, double scale) in maps)
            {
                (Wall now, BimFingerprint before, BimFingerprint after) = Together(wall, door, map, mirrored, scale);

                Assert.True(OpeningSync.WentAlong(wall, now, door.Id, before, after));
                Assert.False(OpeningSync.WentAlong(wall, wall, door.Id, before, after)); // chỉ cửa đi, tường đứng yên
                Assert.False(OpeningSync.WentAlong(wall, now, door.Id, before, before)); // chỉ tường đi
            }
        }

        [Fact]
        public void Door_Moved_Differently_From_Its_Wall_Is_Read_Against_The_Wall_As_It_Is_Now()
        {
            Wall wall = MakeWall();
            WallOpening door = Door(wall, 2000);
            Func<Vector2, Vector2> quarter = p => new Vector2(-p.Y, p.X + 23); // cả hai xoay 90° và dời lên 23, cửa còn trượt thêm 500 dọc tường
            (Wall now, BimFingerprint before, BimFingerprint after) = Together(wall, door, quarter, false, 1);
            after.Y += 500;
            WallOpening moved = now.Openings[0];

            Assert.False(OpeningSync.WentAlong(wall, now, door.Id, before, after));
            OpeningSyncResult result = OpeningSync.Apply(now, moved, new[] { Moved, Turned }, before, after, Array.Empty<DoorType>(), wall);

            Assert.True(result.Ok);
            Assert.Equal(2500, moved.Station, 6);
            Assert.Null(moved.Depth);
            Assert.Equal(OpeningHinge.Start, moved.Hinge);
            Assert.Equal(OpeningSwing.Left, moved.Swing);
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
