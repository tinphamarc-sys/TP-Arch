using System;
using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Chỉ trần / len vẽ trước khi có tag phòng → đặt phòng sau thì gắn (24/12, AGENTS mục 34 "vẽ trước, định nghĩa sau").</summary>
    public class MoldingRoomsTests
    {
        private static readonly List<Vector2> Room = P(0, 0, 4000, 0, 4000, 3000, 0, 3000);

        /// <summary>Phòng bên phải, cách một tường dày 100.</summary>
        private static readonly List<Vector2> Next = P(4100, 0, 8000, 0, 8000, 3000, 4100, 3000);

        private static List<Vector2> P(params double[] xy)
        {
            var list = new List<Vector2>();
            for (int i = 0; i < xy.Length; i += 2)
            {
                list.Add(new Vector2(xy[i], xy[i + 1]));
            }

            return list;
        }

        private static CeilingMolding Molding(string place = MoldingPlaces.Floor) =>
            CeilingMolding.Create(MoldingPlaces.BuiltIn(place)[0], MoldingKinds.Plan, place);

        [Fact]
        public void Skirting_On_The_Wall_Face_Belongs_To_That_Room_Only()
        {
            List<Vector2> piece = P(4000, 3000, 0, 3000, 0, 0, 1000, 0); // khúc len dừng ở má cửa

            Assert.True(MoldingRooms.Follows(piece, false, Room));
            Assert.False(MoldingRooms.Follows(piece, false, Next));
        }

        [Fact]
        public void Drawing_Direction_Does_Not_Matter()
        {
            List<Vector2> piece = P(1000, 0, 0, 0, 0, 3000, 4000, 3000);

            Assert.True(MoldingRooms.Follows(piece, false, Room));
            Assert.True(MoldingRooms.Follows(Room, true, Room));
        }

        [Fact]
        public void Cornice_Edge_Lies_Inside_The_Room()
        {
            Assert.True(MoldingRooms.Follows(P(80, 80, 3920, 80, 3920, 2920, 80, 2920), true, Room));
        }

        [Fact]
        public void A_Line_Running_Through_Several_Rooms_Belongs_To_None()
        {
            List<Vector2> through = P(0, 0, 8000, 0);

            Assert.False(MoldingRooms.Follows(through, false, Room));
            Assert.False(MoldingRooms.Follows(through, false, Next));
        }

        [Fact]
        public void Skirting_On_The_Shared_Wall_Goes_To_The_Side_It_Lies_On()
        {
            List<Vector2> right = P(4100, 0, 4100, 3000);

            Assert.False(MoldingRooms.Follows(right, false, Room));
            Assert.True(MoldingRooms.Follows(right, false, Next));
        }

        [Fact]
        public void Waits_Only_When_The_User_Chose_Room()
        {
            CeilingMolding free = Molding();
            CeilingMolding waiting = Molding();
            waiting.AwaitRoom = true;

            Assert.False(MoldingRooms.Waits(free, _ => true)); // Tự do: không bao giờ tự gắn
            Assert.True(MoldingRooms.Waits(waiting, _ => throw new InvalidOperationException("chưa gắn phòng thì không cần dò phòng")));
            Assert.False(MoldingRooms.Waits(null, _ => true));
        }

        [Fact]
        public void Waits_Again_When_Its_Room_Is_Gone()
        {
            CeilingMolding bound = Molding();
            bound.RoomId = "p1";

            Assert.False(MoldingRooms.Waits(bound, id => id == "p1"));
            Assert.True(MoldingRooms.Waits(bound, _ => false));
        }

        [Fact]
        public void Section_Moldings_Never_Wait()
        {
            CeilingMolding section = Molding(MoldingPlaces.Ceiling);
            section.Kind = MoldingKinds.Section;
            section.AwaitRoom = true;

            Assert.False(MoldingRooms.Waits(section, _ => false));
        }

        [Fact]
        public void Await_Flag_Is_Saved_And_Old_Data_Reads_As_Free()
        {
            CeilingMolding waiting = Molding();
            waiting.AwaitRoom = true;
            string json = JsonCodec.Serialize(waiting);

            Assert.True(JsonCodec.Deserialize<CeilingMolding>(json).AwaitRoom);
            waiting.AwaitRoom = false;
            Assert.DoesNotContain("awaitRoom", JsonCodec.Serialize(waiting));
            Assert.False(JsonCodec.Deserialize<CeilingMolding>(JsonCodec.Serialize(waiting)).AwaitRoom);
        }

        private static Room At(double x, double y, string number, string name = "Phòng ngủ") =>
            RoomRules.Create(P(x, y, x + 4000, y, x + 4000, y + 3000, x, y + 3000), new Vector2(x + 2000, y + 1500), number, name);

        [Fact]
        public void Attach_Writes_Room_Name_And_Level_And_Stops_Waiting()
        {
            CeilingMolding skirting = Molding();
            CeilingMolding cornice = Molding(MoldingPlaces.Ceiling);
            skirting.AwaitRoom = cornice.AwaitRoom = true;
            Room room = At(0, 0, "P1");
            room.LevelElevation = 3600;
            room.CeilingHeight = 2800;

            MoldingRooms.Attach(skirting, room, null);
            MoldingRooms.Attach(cornice, room, null);

            Assert.False(skirting.AwaitRoom);
            Assert.Equal(room.Id, skirting.RoomId);
            Assert.Equal("Phòng ngủ P1", skirting.RoomName);
            Assert.Equal(room.FloorElevation, skirting.Elevation, 6);
            Assert.Equal(MoldingRules.RoomCeilingElevation(room, null), cornice.Elevation, 6);
        }

        [Fact]
        public void Deploy_Of_A_Draft_Room_Takes_Waiting_Moldings_Without_Touching_Them()
        {
            Room draft = At(0, 0, "P1");
            CeilingMolding waiting = Molding();
            waiting.AwaitRoom = true;
            CeilingMolding other = Molding();
            other.RoomId = "phòng khác";

            Assert.True(MoldingRooms.IsOf(waiting, Room, true, draft));
            Assert.False(MoldingRooms.IsOf(waiting, Next, true, draft));
            Assert.False(MoldingRooms.IsOf(other, Room, true, draft));
            Assert.False(MoldingRooms.IsOf(Molding(), Room, true, draft)); // Tự do

            CeilingMolding shown = MoldingRooms.InRoom(waiting, draft);
            Assert.Equal(draft.Id, shown.RoomId);
            Assert.False(waiting.InRoom);
            Assert.True(waiting.AwaitRoom);
            Assert.Same(other, MoldingRooms.InRoom(other, draft));
        }

        [Fact]
        public void Schedule_Room_Follows_The_Current_Tag_Not_The_Stored_Name()
        {
            Room room = At(0, 0, "P1");
            Room next = At(4100, 0, "P2");
            var rooms = new[] { room, next };
            CeilingMolding bound = Molding();
            MoldingRooms.Attach(bound, next, null);
            next.Number = "P7";

            Room? owner = MoldingRooms.OwnerOf(bound, Room, true, rooms); // gắn phòng nào thì tính phòng đó, dù đường chỉ ở đâu
            Assert.Same(next, owner);
            Assert.Equal("P7", RoomRules.ShortName(owner!));
            Assert.Equal("Phòng ngủ P7", MoldingRooms.Label(owner!));

            Assert.Same(room, MoldingRooms.OwnerOf(Molding(), P(4000, 0, 4000, 3000), false, rooms)); // len tự do đúng trên mặt tường
            Assert.Same(next, MoldingRooms.OwnerOf(Molding(), P(4100, 0, 4100, 3000), false, rooms));
            Assert.Null(MoldingRooms.OwnerOf(Molding(), P(0, 9000, 4000, 9000), false, rooms));
            bound.RoomId = "tag đã xóa";
            Assert.Null(MoldingRooms.OwnerOf(bound, Room, true, rooms));
        }

        [Fact]
        public void Room_Without_Number_Shows_Its_Name()
        {
            Room room = At(0, 0, "P1", "Kho");
            room.Number = " ";

            Assert.Equal("Kho", RoomRules.ShortName(room));
            Assert.Equal("Kho", MoldingRooms.Label(room));
        }

        [Fact]
        public void Caption_Tells_Bound_Waiting_Or_Nothing()
        {
            CeilingMolding molding = Molding();
            Assert.Equal(string.Empty, MoldingRooms.Caption(molding));
            molding.AwaitRoom = true;
            Assert.Equal("chờ tag phòng", MoldingRooms.Caption(molding));
            MoldingRooms.Attach(molding, At(0, 0, "P1"), null);
            Assert.Equal("Phòng ngủ P1", MoldingRooms.Caption(molding));
            Assert.Equal(string.Empty, MoldingRooms.Caption(null));
        }

        [Fact]
        public void Skirting_Stops_At_Openings_Found_On_The_Traced_Boundary()
        {
            List<SkirtingGap> gaps = SkirtingRules.FaceGaps(new[] { new Segment2(new Vector2(1000, 0), new Vector2(1900, 0)), new Segment2(new Vector2(5, 5), new Vector2(5, 5)) });

            SkirtingPiece piece = Assert.Single(SkirtingRules.Cut(Room, true, gaps));
            Assert.False(piece.Closed);
            Assert.Equal(14000 - 900, Polyline2.Length(piece.Points, false), 6);
            Assert.Empty(SkirtingRules.FaceGaps(null));
        }

        [Fact]
        public void Bad_Input_Is_Not_In_Any_Room()
        {
            Assert.False(MoldingRooms.Follows(null, false, Room));
            Assert.False(MoldingRooms.Follows(P(0, 0), false, Room));
            Assert.False(MoldingRooms.Follows(P(0, 0, 0, 0), false, Room));
            Assert.False(MoldingRooms.Follows(P(0, 0, 1, 1), false, null));
        }
    }
}
