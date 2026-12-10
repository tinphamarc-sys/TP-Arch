using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Sửa cửa xref từ hình triển khai trên file tổng (02/12 — spec xref-normalize).</summary>
    public class XrefDoorEditsTests
    {
        private static DoorType Type(string id = "t1", string code = "D1") =>
            new DoorType { Id = id, Code = code, Symbol = DoorSymbol.Door1, Width = 900, Height = 2200, SillHeight = 0 };

        private static WallOpening Door(string id, string typeId = "t1")
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.Id = id;
            opening.TypeId = typeId;
            opening.Name = "D1";
            opening.Symbol = DoorSymbol.Door1;
            opening.Station = 1000;
            opening.Width = 900;
            opening.Height = 2200;
            opening.SillHeight = 0;
            return opening;
        }

        private static Wall MakeWall(params WallOpening[] openings)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3300;
            wall.Openings.AddRange(openings);
            return wall;
        }

        private static XrefNormalizeEntry Entry(string block = "X1") => new XrefNormalizeEntry { Block = block };

        private static WallOpening Now(XrefNormalizeEntry entry, WallOpening raw)
        {
            WallOpening copy = raw.Clone();
            XrefDoorEdits.Apply(entry.DoorEdits, copy);
            return copy;
        }

        [Fact]
        public void Shared_Edit_Changes_The_Type_And_Every_Door_Of_That_Type_In_Every_Xref()
        {
            XrefNormalizeEntry a = Entry("A"), b = Entry("B");
            var types = new List<DoorType> { Type(), Type("t2", "D2") };

            Assert.True(XrefDoorEdits.Edit(a, Door("d1"), new PartnerOpeningPatch { Height = 2400 }, types, null, new[] { a, b }));

            Assert.Equal(2400, types[0].Height);
            Assert.Equal(2200, types[1].Height);
            Assert.Equal(2400, Now(a, Door("d1")).Height);
            Assert.Equal(2400, Now(a, Door("d9")).Height);
            Assert.Equal(2400, Now(b, Door("d5")).Height);
            Assert.Equal(2200, Now(a, Door("d3", "t2")).Height);
            Assert.Equal(2, XrefDoorEdits.Pending(new XrefNormalizeSettings { Entries = { a, b } }));
        }

        [Fact]
        public void Type_Unknown_To_The_Master_File_Still_Edits_Every_Door_Of_That_Type()
        {
            XrefNormalizeEntry entry = Entry();
            Assert.True(XrefDoorEdits.Edit(entry, Door("d1"), new PartnerOpeningPatch { Height = 2400 }, new List<DoorType>(), null, null));
            Assert.Equal(2400, Now(entry, Door("d8")).Height);
            Assert.False(XrefDoorEdits.State(Now(entry, Door("d8")), null).Own);
        }

        [Fact]
        public void Same_Value_Is_Not_A_Change()
        {
            XrefNormalizeEntry entry = Entry();
            Assert.False(XrefDoorEdits.Edit(entry, Door("d1"), new PartnerOpeningPatch { Height = 2200, Sill = 0, Kind = PartnerOpeningType.Door }, new List<DoorType> { Type() }, null, null));
            Assert.Empty(entry.DoorEdits);
        }

        [Fact]
        public void Own_Edit_Touches_Only_That_Door_And_Back_To_Shared_Follows_The_Type_Again()
        {
            XrefNormalizeEntry entry = Entry();
            var types = new List<DoorType> { Type() };

            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, Door("d1")), new PartnerOpeningPatch { Own = true }, types, null, null));
            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, Door("d1")), new PartnerOpeningPatch { Height = 2600 }, types, null, null));
            Assert.Equal(2600, Now(entry, Door("d1")).Height);
            Assert.Equal(string.Empty, Now(entry, Door("d1")).TypeId);
            Assert.Equal(2200, Now(entry, Door("d2")).Height);
            Assert.Equal(2200, types[0].Height);
            PartnerOpeningState own = XrefDoorEdits.State(Now(entry, Door("d1")), types);
            Assert.True(own.Own && own.Xref);
            Assert.Equal("D1", own.Code);

            // Kiểu đổi: cửa riêng không đổi theo.
            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, Door("d2")), new PartnerOpeningPatch { Height = 2100 }, types, null, null));
            Assert.Equal(2600, Now(entry, Door("d1")).Height);
            Assert.Equal(2100, Now(entry, Door("d2")).Height);

            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, Door("d1")), new PartnerOpeningPatch { Own = false }, types, null, null));
            WallOpening back = Now(entry, Door("d1"));
            Assert.Equal("t1", back.TypeId);
            Assert.Equal(2100, back.Height);
        }

        [Fact]
        public void Door_Already_Own_In_The_Xref_File_Finds_Its_Type_By_Code()
        {
            XrefNormalizeEntry entry = Entry();
            var types = new List<DoorType> { Type() };
            WallOpening raw = Door("d1", string.Empty);
            raw.Height = 2700;

            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, raw), new PartnerOpeningPatch { Own = false }, types, null, null));
            Assert.Equal("t1", Now(entry, raw).TypeId);
            Assert.Equal(2200, Now(entry, raw).Height);

            raw.Name = "không có";
            Assert.False(XrefDoorEdits.Edit(Entry(), raw.Clone(), new PartnerOpeningPatch { Own = false }, types, null, null));
        }

        [Fact]
        public void Door_To_Window_Gets_A_Window_Code_And_Symbol()
        {
            XrefNormalizeEntry entry = Entry();
            var types = new List<DoorType> { Type(), Type("t2", "S3") };

            Assert.True(XrefDoorEdits.Edit(entry, Door("d1"), new PartnerOpeningPatch { Kind = PartnerOpeningType.Window }, types, null, null));
            WallOpening now = Now(entry, Door("d1"));
            Assert.Equal(XrefDoorKind.Window, XrefDoorEdits.KindOf(now));
            Assert.Equal("S4", now.Name);
            Assert.Equal("S4", types[0].Code);
            Assert.Equal(PartnerOpeningType.Window, XrefDoorEdits.State(now, types).Kind);

            Assert.True(XrefDoorEdits.Edit(entry, now, new PartnerOpeningPatch { Kind = PartnerOpeningType.Skip }, types, null, null)); // Ô trống
            Assert.Equal(XrefDoorKind.Hole, XrefDoorEdits.KindOf(Now(entry, Door("d1"))));
        }

        [Fact]
        public void Rename_Shared_Renames_The_Type_And_Every_Door_Of_It()
        {
            // 09/12: bấm mã trên đầu mini panel → đổi tên tự do; Đồng bộ = mã của kiểu.
            XrefNormalizeEntry entry = Entry();
            var types = new List<DoorType> { Type(), Type("t2", "D2") };

            Assert.True(XrefDoorEdits.Edit(entry, Door("d1"), new PartnerOpeningPatch { Code = "  DV-01 " }, types, null, null));

            Assert.Equal("DV-01", types[0].Code);
            Assert.Equal("DV-01", Now(entry, Door("d7")).Name);
            Assert.Equal("DV-01", XrefDoorEdits.State(Now(entry, Door("d7")), types).Code);
            Assert.Equal("D2", types[1].Code);
            Assert.False(XrefDoorEdits.Edit(entry, Now(entry, Door("d1")), new PartnerOpeningPatch { Code = "DV-01" }, types, null, null)); // cùng tên = không đổi
            Assert.False(XrefDoorEdits.Edit(entry, Now(entry, Door("d1")), new PartnerOpeningPatch { Code = "   " }, types, null, null)); // rỗng = giữ
        }

        [Fact]
        public void Rename_Own_Renames_Only_That_Door_And_May_Reuse_A_Code()
        {
            XrefNormalizeEntry entry = Entry();
            var types = new List<DoorType> { Type(), Type("t2", "D2") };
            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, Door("d1")), new PartnerOpeningPatch { Own = true }, types, null, null));

            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, Door("d1")), new PartnerOpeningPatch { Code = "D2" }, types, null, null));

            Assert.Equal("D2", XrefDoorEdits.State(Now(entry, Door("d1")), types).Code);
            Assert.Equal("D1", Now(entry, Door("d2")).Name);
            Assert.Equal("D1", types[0].Code);
        }

        [Fact]
        public void Shared_Rename_To_Another_Types_Code_Is_Taken()
        {
            var types = new List<DoorType> { Type(), Type("t2", "D2") };
            Assert.True(XrefDoorEdits.CodeTaken(types, Door("d1"), "d2"));
            Assert.False(XrefDoorEdits.CodeTaken(types, Door("d1"), "D1")); // mã của chính kiểu này
            Assert.False(XrefDoorEdits.CodeTaken(types, Door("d1"), "D9"));

            XrefNormalizeEntry entry = Entry();
            Assert.False(XrefDoorEdits.Edit(entry, Door("d1"), new PartnerOpeningPatch { Code = "D2" }, types, null, null)); // không tạo hai kiểu trùng mã
            Assert.Equal("D1", types[0].Code);
        }

        [Fact]
        public void Sample_Goes_To_The_Type_And_Doors_And_Can_Be_Removed()
        {
            XrefNormalizeEntry entry = Entry();
            var types = new List<DoorType> { Type() };
            var sample = new DoorSample { View = DoorViewKind.Section, Width = 200, Height = 2200 };

            Assert.True(XrefDoorEdits.Edit(entry, Door("d1"), new PartnerOpeningPatch { SampleView = DoorViewKind.Section, Sample = sample }, types, null, null));
            Assert.NotNull(Now(entry, Door("d7")).Style.Sample(DoorViewKind.Section));
            Assert.Equal(900, types[0].Style.Sample(DoorViewKind.Section)!.ForWidth);

            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, Door("d1")), new PartnerOpeningPatch { SampleView = DoorViewKind.Section }, types, null, null));
            Assert.Null(Now(entry, Door("d7")).Style.Sample(DoorViewKind.Section));
        }

        [Fact]
        public void Written_Edits_Are_Cleared_But_Later_Edits_Stay()
        {
            XrefNormalizeEntry entry = Entry();
            var types = new List<DoorType> { Type(), Type("t2", "D2") };
            XrefDoorEdits.Edit(entry, Door("d1"), new PartnerOpeningPatch { Height = 2400 }, types, null, null);
            var written = new List<XrefDoorEdit> { JsonCodec.Deserialize<XrefDoorEdit>(JsonCodec.Serialize(entry.DoorEdits[0])) };
            XrefDoorEdits.Edit(entry, Door("d2", "t2"), new PartnerOpeningPatch { Height = 2500 }, types, null, null);

            XrefDoorEdits.Clear(entry, written);
            Assert.Equal("t2", Assert.Single(entry.DoorEdits).TypeId);

            XrefDoorEdits.Edit(entry, Now(entry, Door("d2", "t2")), new PartnerOpeningPatch { Height = 2550 }, types, null, null);
            XrefDoorEdits.Clear(entry, new[] { new XrefDoorEdit { TypeId = "t2", Height = 2500 } }); // đổi thêm sau lúc ghi → còn chờ
            Assert.Single(entry.DoorEdits);
        }

        [Fact]
        public void Types_In_The_Xref_File_Take_The_Shared_Edits_And_Data_Survives_Saving()
        {
            XrefNormalizeEntry entry = Entry();
            XrefDoorEdits.Edit(entry, Door("d1"), new PartnerOpeningPatch { Height = 2400, LintelTop = false }, new List<DoorType> { Type() }, null, null);
            var settings = new XrefNormalizeSettings { Entries = { entry } };
            XrefNormalizeSettings read = XrefNormalize.Serializer.Unwrap(XrefNormalize.Serializer.Wrap(settings));

            var xrefTypes = new List<DoorType> { Type() };
            Assert.True(XrefDoorEdits.ApplyTypes(read.Entries[0].DoorEdits, xrefTypes));
            Assert.Equal(2400, xrefTypes[0].Height);
            Assert.False(XrefDoorEdits.ApplyTypes(read.Entries[0].DoorEdits, xrefTypes));
            Assert.False(Now(read.Entries[0], Door("d4")).LintelTop);

            Wall wall = MakeWall(Door("d1"));
            Assert.True(XrefDoorEdits.Apply(read.Entries[0].DoorEdits, wall));
            Assert.False(XrefDoorEdits.Apply(read.Entries[0].DoorEdits, wall)); // ghi lần hai không đổi gì
        }

        [Fact]
        public void Old_Data_Without_Edits_Reads_As_None()
        {
            XrefNormalizeSettings read = JsonCodec.Deserialize<XrefNormalizeSettings>("{\"entries\":[{\"block\":\"A\",\"path\":\"a.dwg\",\"levelId\":\"L1\"}]}");
            Assert.Empty(Assert.Single(read.Entries).DoorEdits);
            Assert.Equal(0, XrefDoorEdits.Pending(read));
        }

        [Theory]
        [InlineData(1000, 0, "opening")] // trong ô cửa
        [InlineData(1000, 600, "opening")] // cánh mở phía trái
        [InlineData(1000, -600, null)] // phía không mở
        [InlineData(4000, 50, "wall")]
        [InlineData(4000, 900, null)]
        public void Hit_Finds_The_Door_Then_The_Wall(double x, double y, string? kind)
        {
            (string Kind, string Id)? hit = XrefDoorEdits.Hit(new[] { MakeWall(Door("d1")) }, new Vector2(x, y), 20);
            Assert.Equal(kind, hit?.Kind);
        }

        [Fact]
        public void Hit_Finds_A_Window_By_Its_Plan_Sample_Outside_The_Wall()
        {
            // Ảnh 09/12: cửa sổ bục W303 trong xref — mẫu mặt bằng nhô 600 ra ngoài mặt tường; bấm vào phần nhô (ngoài dải tường) phải ra cửa, không phải "không trúng".
            WallOpening window = Door("w1");
            window.Symbol = DoorSymbol.Window;
            window.SillHeight = 900;
            window.Height = 1500;
            var bay = new List<DoorSampleShape>
            {
                DoorSampleShape.Curve(new[] { P(0, -100), P(900, -100), P(900, 0), P(0, 0) }, true), // khung trong tường
                DoorSampleShape.Curve(new[] { P(0, 0), P(450, 600), P(900, 0) }, false), // phần bục nhô ra phía mở
            };
            window.Style.SetSample(DoorViewKind.Plan, DoorSamples.FromPlanFrame(bay, new DoorPlanFrame(Vector2.Zero, Vector2.UnitX, Vector2.UnitY, 900, 100)));
            Wall wall = MakeWall(window);

            Assert.Equal(("opening", "w1"), XrefDoorEdits.Hit(new[] { wall }, new Vector2(1000, 700), 20)); // đỉnh bục (tường dày 200, mặt trái y = 100)
            Assert.Null(XrefDoorEdits.Hit(new[] { wall }, new Vector2(1000, 400), 20)); // giữa bục, không trên nét
            Assert.Null(XrefDoorEdits.Hit(new[] { MakeWall(Door("d1")) }, new Vector2(1600, 700), 20)); // cửa đi thường: ngoài cánh / cung
        }

        private static BulgePoint P(double x, double y) => new BulgePoint(new Vector2(x, y), 0);

        [Fact]
        public void Wall_Under_The_Cursor_Wins_Over_A_Neighbour_Door_Leaf()
        {
            Wall other = MakeWall();
            other.Path = new List<WallVertex> { new WallVertex(1000, 300), new WallVertex(1000, 3000) };
            Assert.Equal("wall", XrefDoorEdits.Hit(new[] { MakeWall(Door("d1")), other }, new Vector2(1000, 600), 20)?.Kind);
        }

        [Fact]
        public void Width_Shared_Changes_The_Type_Own_Changes_One_Door()
        {
            XrefNormalizeEntry entry = Entry();
            var types = new List<DoorType> { Type() };
            WallOpening d1 = Door("d1"), d2 = Door("d2");

            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, d1), new PartnerOpeningPatch { Width = 1000 }, types, null, new[] { entry }));
            Assert.Equal(1000, types[0].Width);
            Assert.Equal(1000, Now(entry, d2).Width);
            Assert.Equal(1000, XrefDoorEdits.State(Now(entry, d2), types).Width);

            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, d1), new PartnerOpeningPatch { Own = true }, types, null, new[] { entry }));
            Assert.True(XrefDoorEdits.Edit(entry, Now(entry, d1), new PartnerOpeningPatch { Width = 800 }, types, null, new[] { entry }));
            Assert.Equal(800, Now(entry, d1).Width);
            Assert.Equal(1000, Now(entry, d2).Width);
            Assert.False(XrefDoorEdits.Edit(entry, Now(entry, d2), new PartnerOpeningPatch { Width = 50 }, types, null, new[] { entry })); // quá hẹp: bỏ qua
        }

    }
}
