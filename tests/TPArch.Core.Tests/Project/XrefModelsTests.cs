using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>X5 — triển khai trên file tổng đọc xuyên xref (spec xref-normalize).</summary>
    public class XrefModelsTests
    {
        private static Wall MakeWall(double x0, double y0, double x1, double y1, string level = "L1")
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(x0, y0), new WallVertex(x1, y1) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3300;
            wall.LevelId = level;
            return wall;
        }

        /// <summary>Bản chèn xref: xoay 90°, đặt tại (10000, 5000).</summary>
        private static Vector2 Insert(Vector2 p) => new Vector2(10000 - p.Y, 5000 + p.X);

        [Fact]
        public void Wall_In_Xref_Is_Placed_By_The_Xref_Insert_And_Takes_The_Remembered_Level()
        {
            Wall wall = MakeWall(0, 0, 4000, 0, level: "xref-level");
            WallOpening door = WallOpening.CreateNew();
            door.Station = 1000;
            door.Width = 900;
            wall.Openings.Add(door);

            Wall placed = XrefModelRules.Place(wall, Insert, mirrored: false, levelId: "L1", suffix: string.Empty);

            Assert.Equal(new Vector2(10000, 5000), placed.Points[0]);
            Assert.Equal(new Vector2(10000, 9000), placed.Points[1]);
            Assert.Equal("L1", placed.LevelId);
            Assert.Equal(wall.Id, placed.Id);
            Assert.Equal(1000, Assert.Single(placed.Openings).Station, 6);
            // Dữ liệu trong xref không đổi (chỉ đọc).
            Assert.Equal(new Vector2(4000, 0), wall.Points[1]);
            Assert.Equal("xref-level", wall.LevelId);
        }

        [Fact]
        public void Placing_A_Wall_Keeps_Door_Samples_Without_Copying_Them_And_Leaves_The_Source_Intact()
        {
            // 11/12: file 38 bản chèn xref × mẫu cửa nhiều nét — chép JSON cả mẫu mỗi lần đặt tường làm bấm cửa khựng ~0,5 s. Mẫu chỉ đọc → gắn lại, danh sách riêng.
            Wall wall = MakeWall(0, 0, 4000, 0);
            WallOpening door = WallOpening.CreateNew();
            door.Station = 1000;
            door.Width = 900;
            door.Style = new OpeningStyle();
            var sample = new DoorSample { View = DoorViewKind.Elevation, Width = 900, Height = 2100 };
            sample.Shapes.Add(new DoorSampleShape { Loops = new List<List<double>> { new List<double> { 0, 0, 900, 0, 900, 2100, 0, 2100 } }, Closed = true });
            door.Style.Samples = new List<DoorSample> { sample };
            wall.Openings.Add(door);
            WallOpening plain = WallOpening.CreateNew();
            plain.Station = 3000;
            wall.Openings.Add(plain);

            Wall placed = XrefModelRules.Place(wall, Insert, mirrored: false, levelId: "L1", suffix: "#1");

            WallOpening copy = placed.Openings[0];
            Assert.Equal(door.Id + "#1", copy.Id);
            Assert.Same(sample, Assert.Single(copy.Style.Samples)); // cùng đối tượng mẫu (không chép nét)
            Assert.NotSame(door.Style.Samples, copy.Style.Samples); // danh sách riêng: thêm / bớt mẫu ở bản chép không đụng bản gốc
            Assert.NotSame(door.Style, copy.Style);
            Assert.Same(sample, Assert.Single(door.Style.Samples)); // bản gốc còn nguyên mẫu
            Assert.Empty(placed.Openings[1].Style?.Samples ?? new List<DoorSample>());
            Assert.Equal(new Vector2(10000, 5000), placed.Points[0]);
        }

        [Fact]
        public void No_Remembered_Level_Keeps_The_Xref_Level_And_Second_Insert_Gets_Distinct_Ids()
        {
            Wall wall = MakeWall(0, 0, 4000, 0, level: "L2");
            WallOpening door = WallOpening.CreateNew();
            wall.Openings.Add(door);

            Wall first = XrefModelRules.Place(wall, p => p, false, string.Empty, XrefModelRules.Suffix(0, 0x2A));
            Wall second = XrefModelRules.Place(wall, p => p + new Vector2(20000, 0), false, null, XrefModelRules.Suffix(1, 0x2A));

            Assert.Equal("L2", first.LevelId);
            Assert.Equal(wall.Id, first.Id);
            Assert.Equal(wall.Id + "@2A", second.Id);
            Assert.Equal(door.Id + "@2A", second.Openings[0].Id);
        }

        [Fact]
        public void Scale_Note_Names_Only_Xrefs_Not_At_Scale_One()
        {
            Assert.Equal(string.Empty, XrefModelRules.ScaleNote(new[] { ("MB", 1.0), ("MB2", -1.0) })); // lật vẫn đọc được
            Assert.Equal(string.Empty, XrefModelRules.ScaleNote(null));

            string note = XrefModelRules.ScaleNote(new[] { ("MB", 1.0), ("KT_T1", 25.4), ("KT_T1", 25.4), ("DT", 0.001) });

            Assert.Contains("KT_T1 (×25,4)", note);
            Assert.Contains("DT (×0,001)", note);
            Assert.DoesNotContain("MB ", note);
            Assert.Equal(1, note.Split(new[] { "KT_T1" }, StringSplitOptions.None).Length - 1); // trùng tên chỉ nêu một lần
        }

        [Fact]
        public void Nested_Xref_Doors_Get_Chain_Suffix_Unique_Per_Outer_Insert()
        {
            Wall wall = MakeWall(0, 0, 5000, 0, level: "L1");
            WallOpening door = WallOpening.CreateNew();
            wall.Openings.Add(door);

            // Cùng một block "MB" (chứa xref, handle bản chèn xref trong định nghĩa = 0x51) chèn hai lần ở Model (0x2A, 0x2B).
            string a = XrefModelRules.NestedSuffix(new long[] { 0x2A, 0x51 });
            string b = XrefModelRules.NestedSuffix(new long[] { 0x2B, 0x51 });
            Wall first = XrefModelRules.Place(wall, p => p, false, null, a);
            Wall second = XrefModelRules.Place(wall, p => p + new Vector2(20000, 0), false, null, b);

            Assert.Equal("@2A.51", a);
            Assert.Equal(door.Id + "@2A.51", first.Openings[0].Id);
            Assert.Equal(door.Id + "@2B.51", second.Openings[0].Id);
            Assert.NotEqual(door.Id, first.Openings[0].Id); // không chiếm mã gốc của xref chèn thẳng ở Model
            Assert.Equal(string.Empty, XrefModelRules.NestedSuffix(new long[0]));
        }

        [Fact]
        public void Two_Xref_Blocks_Of_The_Same_File_Share_One_Key()
        {
            // Ảnh 10/12: MB_KT_T1_v2 và KIMTON_T1_MB cùng trỏ ..\..\1.KIMTON_XREF\KIMTON_T1_MB.dwg → một khóa file → bản chèn thứ hai có hậu tố, mã cửa không trùng.
            string a = XrefModelRules.FileKey(@"G:\Du an\1.KIMTON_XREF\KIMTON_T1_MB.dwg", @"..\..\1.KIMTON_XREF\KIMTON_T1_MB.dwg", "MB_KT_T1_v2");
            string b = XrefModelRules.FileKey("g:/du an/1.kimton_xref/kimton_t1_mb.dwg ", @"..\1.KIMTON_XREF\KIMTON_T1_MB.dwg", "KIMTON_T1_MB");
            Assert.Equal(a, b);
            Assert.NotEqual(a, XrefModelRules.FileKey(@"G:\Du an\1.KIMTON_XREF\KIMTON_T1_FUR.dwg", null, "FUR"));
            Assert.Equal(XrefModelRules.FileKey(null, @"..\X\A.dwg", "A"), XrefModelRules.FileKey(" ", @"..\x\a.DWG", "B")); // chưa tìm thấy file: theo đường dẫn lưu
            Assert.NotEqual(XrefModelRules.FileKey(null, null, "A"), XrefModelRules.FileKey(null, null, "B")); // không đường dẫn: theo tên block

            Wall wall = MakeWall(0, 0, 4000, 0);
            WallOpening door = WallOpening.CreateNew();
            wall.Openings.Add(door);
            var counts = new Dictionary<string, int>();
            var ids = new List<string>();
            foreach ((string key, long handle) in new[] { (a, 0x5D4L), (b, 0xAF6FBL) })
            {
                counts.TryGetValue(key, out int index);
                counts[key] = index + 1;
                ids.Add(XrefModelRules.Place(wall, p => p, false, null, XrefModelRules.Suffix(index, handle)).Openings[0].Id);
            }

            Assert.Equal(new[] { door.Id, door.Id + "@AF6FB" }, ids);
        }

        [Fact]
        public void Door_Edits_Of_Another_Block_Of_The_Same_File_Apply_Own_Edits_First()
        {
            var memory = new XrefNormalizeSettings();
            memory.Entries.Add(new XrefNormalizeEntry { Block = "MB_KT_T1_v2" });
            memory.Entries.Add(new XrefNormalizeEntry { Block = "KIMTON_T1_MB" });
            memory.Entries.Add(new XrefNormalizeEntry { Block = "OTHER" });
            memory.Entries[0].DoorEdits.Add(new XrefDoorEdit { OpeningId = "d3", Height = 2100 });
            memory.Entries[1].DoorEdits.Add(new XrefDoorEdit { OpeningId = "d3", Height = 2400 });
            memory.Entries[2].DoorEdits.Add(new XrefDoorEdit { OpeningId = "d9", Height = 900 });

            List<XrefDoorEdit> edits = XrefModelRules.DoorEdits(memory, "kimton_t1_mb", new[] { "MB_KT_T1_v2", "KIMTON_T1_MB" });
            Assert.Equal(new double?[] { 2400, 2100 }, edits.Select(e => e.Height).ToArray()); // sửa của chính block trước (áp sửa lấy mục đầu)
            Assert.Empty(XrefModelRules.DoorEdits(null, "A", null));
            Assert.Single(XrefModelRules.DoorEdits(memory, "OTHER", new[] { "OTHER" }));
        }

        [Fact]
        public void Edits_Of_A_Removed_Xref_Move_To_A_Live_Block_Of_The_Same_File_Or_Are_Ignored()
        {
            // Ảnh 10/12: gỡ xref MB_KT_T1_v2 khỏi file tổng → "Chưa ghi được xref — MB_KT_T1_v2: không còn xref này" mỗi lần Cập nhật xref.
            var memory = new XrefNormalizeSettings();
            memory.Entries.Add(new XrefNormalizeEntry { Block = "MB_KT_T1_v2", Path = @"..\X\KIMTON_T1_MB.dwg" });
            memory.Entries.Add(new XrefNormalizeEntry { Block = "KIMTON_T1_MB", Path = @"..\X\KIMTON_T1_MB.dwg" });
            memory.Entries.Add(new XrefNormalizeEntry { Block = "GONE", Path = @"..\X\GONE.dwg" });
            memory.Entries[0].DoorEdits.Add(new XrefDoorEdit { OpeningId = "d3", Height = 2100 });
            memory.Entries[0].DoorEdits.Add(new XrefDoorEdit { OpeningId = "d5", Height = 2000 });
            memory.Entries[1].DoorEdits.Add(new XrefDoorEdit { OpeningId = "d3", Height = 2400 });
            memory.Entries[2].DoorEdits.Add(new XrefDoorEdit { OpeningId = "d9", Height = 900 });
            var live = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["kimton_t1_mb"] = @"D:\P\X\KIMTON_T1_MB.DWG" };
            string KeyOf(XrefNormalizeEntry e) => live.TryGetValue(e.Block, out string? k) ? k : XrefModelRules.FileKey(@"D:\P\X\" + e.Path.Substring(e.Path.LastIndexOf('\\') + 1), e.Path, e.Block); // tách theo "\" (Linux không coi "\" là dấu thư mục)

            Assert.Equal(3, XrefModelRules.Pending(memory, live, KeyOf)); // GONE không tính: nút Cập nhật xref không sáng vì nó
            Assert.True(XrefModelRules.AdoptOrphanEdits(memory, live, KeyOf));
            Assert.Empty(memory.Entries[0].DoorEdits);
            Assert.Equal(new double?[] { 2400, 2000 }, memory.Entries[1].DoorEdits.Select(e => e.Height).ToArray()); // sửa đã có của block còn giữ trước, cửa trùng không thêm
            Assert.Single(memory.Entries[2].DoorEdits); // xref đã gỡ hẳn: để yên (gắn lại thì sửa về)
            Assert.False(XrefModelRules.AdoptOrphanEdits(memory, live, KeyOf));
            Assert.Equal(2, XrefModelRules.Pending(memory, live, KeyOf));
        }

        [Fact]
        public void Mirrored_Xref_Keeps_The_Left_Face_On_The_Correct_Side()
        {
            Wall wall = MakeWall(0, 0, 4000, 0);
            wall.Justification = WallJustification.Left;
            List<Segment2> before = RoomRules.FaceLines(wall).ToList();

            Wall placed = XrefModelRules.Place(wall, p => new Vector2(-p.X, p.Y), mirrored: true, levelId: null, suffix: null);

            // Mặt tường lật theo trục Y: bộ mặt tường là ảnh gương của bộ cũ (không lệch sang phía kia của tim).
            List<Segment2> after = RoomRules.FaceLines(placed).ToList();
            double beforeY = before.SelectMany(s => new[] { s.Start.Y, s.End.Y }).Max();
            double afterY = after.SelectMany(s => new[] { s.Start.Y, s.End.Y }).Max();
            Assert.Equal(beforeY, afterY, 6);
            Assert.Equal(-4000, after.SelectMany(s => new[] { s.Start.X, s.End.X }).Min(), 6);
        }

        [Fact]
        public void Column_Solid_From_Xref_Is_Placed_With_Suffix()
        {
            var footprint = new List<Vector2> { new Vector2(0, 0), new Vector2(300, 0), new Vector2(300, 300), new Vector2(0, 300) };
            SectionSolid column = new SectionSolid(SolidKinds.Column, footprint, 0, 3300).From(SolidKinds.Column, "c1");

            SectionSolid placed = XrefModelRules.Place(column, Insert, "@7");

            Assert.Equal("c1@7", placed.SourceId);
            Assert.Equal(new Vector2(10000, 5000), placed.Footprint[0]);
            Assert.Equal(new Vector2(9700, 5300), placed.Footprint[2]);
            Assert.Equal(3300, placed.Top);
        }

        [Theory]
        [InlineData(1, 1, true)]
        [InlineData(-1, 1, true)]
        [InlineData(1000, 1000, false)]
        [InlineData(0.001, 0.001, false)]
        public void Only_Unit_Scale_Inserts_Are_Read(double sx, double sy, bool readable) =>
            Assert.Equal(readable, XrefModelRules.Readable(sx, sy));

        [Fact]
        public void Xref_Serves_A_Room_Only_With_Walls_On_The_Same_Level_Near_The_Room()
        {
            var walls = new List<Wall> { MakeWall(0, 0, 4000, 0, level: "L1") };
            var min = new Vector2(-3000, -3000);
            var max = new Vector2(7000, 6000);

            Assert.True(XrefModelRules.Serves(walls, "L1", min, max));
            Assert.False(XrefModelRules.Serves(walls, "L2", min, max)); // xref tầng khác
            Assert.False(XrefModelRules.Serves(walls, "L1", new Vector2(50000, 50000), new Vector2(60000, 60000))); // phòng ở chỗ khác
            Assert.True(XrefModelRules.Serves(walls, string.Empty, min, max));
        }

        [Fact]
        public void Group_Key_Of_An_Xref_Round_Trips_And_Plain_Groups_Are_Not_Xrefs()
        {
            Assert.Equal("MB_T1", GroupBlockGroups.XrefName(GroupBlockGroups.Xref("MB_T1")));
            Assert.Null(GroupBlockGroups.XrefName(GroupBlockGroups.Walls));
            Assert.Null(GroupBlockGroups.XrefName(GroupBlockGroups.PartnerBase));
            Assert.Null(GroupBlockGroups.XrefName(GroupBlockGroups.XrefPrefix));
            Assert.Null(GroupBlockGroups.XrefName(null));
        }

        [Fact]
        public void Xref_Level_Not_Remembered_Maps_To_The_Master_Level_By_Id_Name_Or_Elevation()
        {
            BuildingLevel L(string id, string name, double elevation) => new BuildingLevel(name, elevation) { Id = id };
            var xref = new[] { L("x1", "Tầng 1", 0), L("x2", "Tầng  2", 3600), L("x3", "Mái", 7000), L("x4", "Lửng", 1800) };
            var master = new[] { L("m1", "tầng 1", 0), L("m2", "Tầng 2", 3300), L("m3", "Sân thượng", 7000) };
            Func<string, string> map = XrefModelRules.LevelMap(xref, master);

            Assert.Equal("m1", map("x1")); // tên, bỏ hoa thường
            Assert.Equal("m2", map("x2")); // tên, bỏ khoảng trắng thừa (cao độ khác)
            Assert.Equal("m3", map("x3")); // cao độ
            Assert.Equal(string.Empty, map("x4")); // không khớp → mọi tầng
            Assert.Equal(string.Empty, map("lạ"));
            Assert.Equal("m2", map("m2")); // xref chép dữ liệu từ chính file tổng: cùng mã
            Assert.Equal(string.Empty, map(string.Empty));

            Assert.Equal("m1", XrefModelRules.LevelMap(xref, new[] { L("m1", "T1", 500) })("x4")); // file tổng một tầng
            Assert.Equal(string.Empty, XrefModelRules.LevelMap(xref, null)("x4")); // file tổng chưa lưu tầng: mọi tầng
            Assert.Equal(string.Empty, XrefModelRules.LevelMap(null, master)("x1"));
            Assert.Equal(string.Empty, XrefModelRules.LevelMap(xref, master)("0b003098")); // mã tầng của file tổng cũ, không có trong dự án của xref
        }

        [Fact]
        public void Remembered_Level_Counts_Only_While_The_Master_Still_Has_It()
        {
            var master = new[] { new BuildingLevel("Tầng 1", 0) { Id = "m1" }, new BuildingLevel("Tầng 2", 3600) { Id = "m2" } };

            Assert.Equal("m2", XrefModelRules.RememberedLevel("m2", master));
            Assert.Equal(string.Empty, XrefModelRules.RememberedLevel("0b003098", master)); // tầng đã xóa / nhớ từ file tổng khác
            Assert.Equal(string.Empty, XrefModelRules.RememberedLevel("m1", null)); // file tổng chưa lưu tầng
            Assert.Equal(string.Empty, XrefModelRules.RememberedLevel(string.Empty, master));
            Assert.Equal(string.Empty, XrefModelRules.RememberedLevel(null, master));
        }
    }
}
