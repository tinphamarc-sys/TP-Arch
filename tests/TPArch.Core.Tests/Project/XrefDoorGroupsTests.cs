using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>V7b — bước Cửa mới của chuẩn hóa (spec docs/specs/project/normalize.md mục 3): cửa vẽ bằng nét rời gom thành cụm; tự chia nhóm; thêm / bớt cửa; mã.</summary>
    public class XrefDoorGroupsTests
    {
        private static IReadOnlyList<DoorSampleShape> Line(double x0, double y0, double x1, double y1) =>
            new[] { DoorSampleShape.Curve(new[] { new BulgePoint(new Vector2(x0, y0), 0), new BulgePoint(new Vector2(x1, y1), 0) }, false) };

        private static IReadOnlyList<DoorSampleShape> Arc(double x0, double y0, double x1, double y1) =>
            new[] { DoorSampleShape.Curve(new[] { new BulgePoint(new Vector2(x0, y0), Math.Tan(Math.PI / 8)), new BulgePoint(new Vector2(x1, y1), 0) }, false) };

        private static DoorType Type(string id, string code, double width, double height = 2200, double sill = 0, string symbol = DoorSymbol.Door1) =>
            new DoorType { Id = id, Code = code, Width = width, Height = height, SillHeight = sill, Symbol = symbol };

        [Fact]
        public void Loose_Lines_That_Touch_Or_Sit_Close_Become_One_Door_Cluster()
        {
            var items = new List<IReadOnlyList<DoorSampleShape>>
            {
                Line(0, 0, 0, 800),          // cánh cửa 1
                Arc(800, 0, 0, 800),         // cung cửa 1 (chạm đầu cánh)
                Line(5000, 0, 5000, 900),    // cánh cửa 2
                Arc(5900, 0, 5000, 900),     // cung cửa 2
                Line(830, 0, 830, 100),      // khuôn cửa 1, hở cung 30 mm
                Line(2500, 3000, 2600, 3000), // nét lẻ
            };

            List<List<int>> clusters = XrefDoorClusters.Group(items);

            Assert.Equal(3, clusters.Count);
            Assert.Equal(new[] { 0, 1, 4 }, clusters[0]);
            Assert.Equal(new[] { 2, 3 }, clusters[1]);
            Assert.Equal(new[] { 5 }, clusters[2]);
        }

        [Fact]
        public void Lines_Whose_Boxes_Overlap_But_Stay_Apart_Are_Not_Clustered()
        {
            // Hai nét xiên song song cách nhau ~141 mm: khung bao chồng nhau nhưng nét không sát nhau.
            var items = new List<IReadOnlyList<DoorSampleShape>> { Line(0, 0, 1000, 1000), Line(200, 0, 1200, 1000) };

            Assert.Equal(2, XrefDoorClusters.Group(items).Count);
        }

        [Fact]
        public void Crossing_Lines_Are_One_Cluster()
        {
            var items = new List<IReadOnlyList<DoorSampleShape>> { Line(0, 500, 1000, 500), Line(500, 0, 500, 1000) };

            Assert.Single(XrefDoorClusters.Group(items));
        }

        [Fact]
        public void Sample_Key_Counts_Lines_And_Arcs_Regardless_Of_Rotation()
        {
            List<DoorSampleShape> door = Line(0, 0, 0, 800).Concat(Arc(800, 0, 0, 800)).ToList();
            List<DoorSampleShape> turned = Line(0, 0, 800, 0).Concat(Arc(0, -800, 800, 0)).ToList();

            string key = XrefDoorClusters.SampleKey("A-DOOR", door);

            Assert.Equal("*NET A-DOOR 1L1A", key);
            Assert.Equal(key, XrefDoorClusters.SampleKey("A-DOOR", turned));
            Assert.True(XrefDoorClusters.IsLoose(key));
            Assert.False(XrefDoorClusters.IsLoose("D1_plan"));
            Assert.Equal("Nét A-DOOR", XrefDoorClusters.Label(key));
            Assert.Equal("D1_plan", XrefDoorClusters.Label("D1_plan"));
        }

        [Fact]
        public void Cluster_Larger_Than_A_Door_Is_Not_Door_Sized()
        {
            Assert.True(XrefDoorClusters.DoorSized(Line(0, 0, 900, 0)));
            Assert.False(XrefDoorClusters.DoorSized(Line(0, 0, 9000, 0)));
        }

        [Fact]
        public void Build_Groups_By_Sample_And_Width_With_Next_Codes()
        {
            var candidates = new[]
            {
                new XrefDoorCandidate(0, "D_plan", "A-DOOR", 900, 100),
                new XrefDoorCandidate(1, "D_plan", "A-DOOR", 900, 100),
                new XrefDoorCandidate(2, "D_plan", "A-DOOR", 800, 100),
                new XrefDoorCandidate(3, "W_plan", "A-WINDOW", 1200, 100),
            };
            var types = new List<DoorType> { Type("t1", "D4", 700) };

            List<XrefDoorGroup> groups = XrefDoorGroups.Build(candidates, null, types);

            Assert.Equal(3, groups.Count);
            Assert.Equal(new[] { 0, 1 }, groups[0].Members);
            Assert.Equal("D5", groups[0].Code); // sau mã lớn nhất của bộ kiểu
            Assert.Equal("D6", groups[1].Code); // không trùng nhóm đang chờ
            Assert.Equal(XrefDoorKind.Window, groups[2].Kind); // đoán theo layer
            Assert.Equal("S1", groups[2].Code);
            Assert.Equal(900, groups[2].Sill);
            Assert.Same(groups[1], XrefDoorGroups.Of(groups, 2));
            Assert.Null(XrefDoorGroups.Of(groups, 9));
        }

        [Fact]
        public void Build_Reuses_The_Remembered_Type_And_Marks_Skipped_Samples()
        {
            var types = new List<DoorType> { Type("t1", "D2", 900, 2400) };
            var maps = new List<XrefDoorMap>
            {
                new XrefDoorMap { Block = "D_plan", Kind = XrefDoorKind.Door, Height = 2400, Sizes = { new XrefDoorSize { Width = 900, TypeId = "t1" } } },
                new XrefDoorMap { Block = "CHAIR", Kind = XrefDoorKind.Skip },
            };
            var candidates = new[]
            {
                new XrefDoorCandidate(0, "d_PLAN", "0", 900, 0),
                new XrefDoorCandidate(1, "D_plan", "0", 1000, 0),
                new XrefDoorCandidate(2, "CHAIR", "0", 600, 0),
            };

            List<XrefDoorGroup> groups = XrefDoorGroups.Build(candidates, maps, types);

            Assert.Equal("t1", groups[0].TypeId);
            Assert.Equal("D2", groups[0].Code);
            Assert.Equal(2400, groups[0].Height);
            Assert.Equal(string.Empty, groups[1].TypeId); // cỡ mới của mẫu đã nhớ: cao theo mẫu, mã mới
            Assert.Equal(2400, groups[1].Height);
            Assert.Equal("D3", groups[1].Code);
            Assert.True(groups[2].Skip);
        }

        [Fact]
        public void Same_Sample_And_Width_With_Different_Plan_Depth_Are_Separate_Groups()
        {
            var candidates = new[] { new XrefDoorCandidate(0, "D", "0", 900, 100), new XrefDoorCandidate(1, "D", "0", 900, 200) };

            Assert.Equal(2, XrefDoorGroups.Build(candidates, null, null).Count);
        }

        [Fact]
        public void Sweeping_Doors_In_The_Group_Splits_Them_Into_A_New_Group_With_The_Next_Code()
        {
            List<XrefDoorGroup> groups = XrefDoorGroups.Build(Enumerable.Range(0, 4).Select(i => new XrefDoorCandidate(i, "D", "0", 900, 0)), null, null);
            XrefDoorGroup current = groups[0];
            XrefDoorGroups.SetSize(groups, current, 2400, 0, null);

            XrefDoorGroup? split = XrefDoorGroups.Toggle(groups, current, new[] { 1, 3 }, null);

            Assert.NotNull(split);
            Assert.Equal(new[] { 0, 2 }, current.Members);
            Assert.Equal(new[] { 1, 3 }, split!.Members);
            Assert.Equal("D1", current.Code);
            Assert.Equal("D2", split.Code);
            Assert.Equal(2400, split.Height); // cùng thông số nhóm gốc
            Assert.Equal(2, groups.Count);
        }

        [Fact]
        public void Sweeping_Doors_Outside_The_Group_Adds_Them_And_Drops_Empty_Groups()
        {
            var candidates = new[]
            {
                new XrefDoorCandidate(0, "D", "0", 900, 0), new XrefDoorCandidate(1, "E", "0", 800, 0), new XrefDoorCandidate(2, "E", "0", 800, 0),
                new XrefDoorCandidate(3, "F", "0", 700, 0),
            };
            List<XrefDoorGroup> groups = XrefDoorGroups.Build(candidates, null, null);

            XrefDoorGroup? split = XrefDoorGroups.Toggle(groups, groups[0], new[] { 1, 3, 99 }, null);

            Assert.Null(split);
            Assert.Equal(new[] { 0, 1, 3 }, groups[0].Members);
            Assert.Equal(2, groups.Count); // nhóm F hết cửa → bỏ; nhóm E còn cửa 2
            Assert.Equal(new[] { 2 }, groups[1].Members);
        }

        [Fact]
        public void Sweeping_The_Whole_Group_Changes_Nothing()
        {
            List<XrefDoorGroup> groups = XrefDoorGroups.Build(Enumerable.Range(0, 2).Select(i => new XrefDoorCandidate(i, "D", "0", 900, 0)), null, null);

            Assert.Null(XrefDoorGroups.Toggle(groups, groups[0], new[] { 0, 1 }, null));
            Assert.Single(groups);
            Assert.Equal(new[] { 0, 1 }, groups[0].Members);
        }

        [Fact]
        public void Changing_Kind_Resets_Size_And_Code_Prefix_Unless_The_Code_Was_Typed()
        {
            List<XrefDoorGroup> groups = XrefDoorGroups.Build(new[] { new XrefDoorCandidate(0, "D", "0", 900, 0), new XrefDoorCandidate(1, "E", "0", 800, 0) }, null, null);

            XrefDoorGroups.SetKind(groups, groups[0], XrefDoorKind.Window, null);

            Assert.Equal("S1", groups[0].Code);
            Assert.Equal(1400, groups[0].Height);
            Assert.Equal(900, groups[0].Sill);

            XrefDoorGroups.SetCode(groups, groups[1], "CK1", null, out string? error);
            XrefDoorGroups.SetKind(groups, groups[1], XrefDoorKind.Hole, null);

            Assert.Null(error);
            Assert.Equal("CK1", groups[1].Code);

            XrefDoorGroups.SetKind(groups, groups[1], XrefDoorKind.Skip, null);
            Assert.True(groups[1].Skip);
            XrefDoorGroups.SetKind(groups, groups[1], XrefDoorKind.Hole, null);
            Assert.False(groups[1].Skip);
        }

        [Fact]
        public void Changing_Size_Of_A_Group_That_Reuses_A_Type_Makes_A_New_Code()
        {
            var types = new List<DoorType> { Type("t1", "D1", 900) };
            var maps = new List<XrefDoorMap> { new XrefDoorMap { Block = "D", Sizes = { new XrefDoorSize { Width = 900, TypeId = "t1" } } } };
            List<XrefDoorGroup> groups = XrefDoorGroups.Build(new[] { new XrefDoorCandidate(0, "D", "0", 900, 0) }, maps, types);

            XrefDoorGroups.SetSize(groups, groups[0], 2700, 0, types);

            Assert.Equal(string.Empty, groups[0].TypeId);
            Assert.Equal("D2", groups[0].Code);
            Assert.Equal(2700, groups[0].Height);
        }

        [Fact]
        public void Typing_A_Code_Merges_With_A_Pending_Group_Or_Reuses_A_Same_Width_Type()
        {
            var types = new List<DoorType> { Type("t1", "D7", 900, 2400), Type("t2", "D8", 1200) };
            var candidates = new[] { new XrefDoorCandidate(0, "A", "0", 900, 0), new XrefDoorCandidate(1, "B", "0", 900, 0), new XrefDoorCandidate(2, "C", "0", 900, 0) };
            List<XrefDoorGroup> groups = XrefDoorGroups.Build(candidates, null, types);

            XrefDoorGroup merged = XrefDoorGroups.SetCode(groups, groups[1], groups[0].Code.ToLowerInvariant(), types, out string? error);

            Assert.Null(error);
            Assert.Same(groups[0], merged);
            Assert.Equal(new[] { 0, 1 }, merged.Members);
            Assert.Equal(2, groups.Count);

            XrefDoorGroup reused = XrefDoorGroups.SetCode(groups, groups[1], "d7", types, out error);
            Assert.Null(error);
            Assert.Equal("t1", reused.TypeId);
            Assert.Equal("D7", reused.Code);
            Assert.Equal(2400, reused.Height);

            XrefDoorGroups.SetCode(groups, groups[0], "D8", types, out error);
            Assert.NotNull(error); // D8 đang là kiểu rộng 1200
            Assert.NotEqual("D8", groups[0].Code);

            XrefDoorGroups.SetCode(groups, groups[0], "  ", types, out error);
            Assert.NotNull(error);
        }

        [Fact]
        public void Label_Shows_Code_And_The_Doors_Own_Size()
        {
            var group = new XrefDoorGroup { Code = "D1", Height = 2200 };

            Assert.Equal("D1 · 900×2200", XrefDoorGroups.Label(group, 900.2));
            group.Skip = true;
            Assert.Equal("Bỏ qua", XrefDoorGroups.Label(group, 900));
        }

        [Fact]
        public void Resolve_Creates_One_Type_Per_Group_With_The_Group_Code()
        {
            var types = new List<DoorType> { Type("t1", "D1", 700) };
            List<XrefDoorGroup> groups = XrefDoorGroups.Build(new[] { new XrefDoorCandidate(0, "*NET A-DOOR 3L1A", "A-DOOR", 900, 0) }, null, types);
            XrefDoorGroups.SetCode(groups, groups[0], "DK1", types, out _);

            DoorType first = XrefDoorGroups.Resolve(groups[0], groups, types, null, null, null, out bool created);
            DoorType again = XrefDoorGroups.Resolve(groups[0], groups, types, null, null, null, out bool createdAgain);

            Assert.True(created);
            Assert.False(createdAgain);
            Assert.Same(first, again);
            Assert.Equal("DK1", first.Code);
            Assert.Equal(900, first.Width);
            Assert.Equal(2200, first.Height);
            Assert.Equal("Nét A-DOOR 900", first.Description);
            Assert.Equal(2, types.Count);
        }

        [Fact]
        public void Resolve_Never_Duplicates_A_Code_Already_In_The_Type_Set()
        {
            var types = new List<DoorType> { Type("t1", "D1", 700) };
            var group = new XrefDoorGroup { Sample = "D", Kind = XrefDoorKind.Door, Height = 2200, Width = 900, Code = "D1" };
            group.Members.Add(0);

            DoorType type = XrefDoorGroups.Resolve(group, new[] { group }, types, null, null, null, out _);

            Assert.Equal("D2", type.Code);
        }

        [Fact]
        public void Remember_Keeps_Several_Types_For_One_Sample_And_Width()
        {
            var maps = new List<XrefDoorMap>();
            var first = new XrefDoorGroup { Sample = "D", Kind = XrefDoorKind.Door, Height = 2200, Width = 900, Code = "D1", TypeId = "t1" };
            var second = new XrefDoorGroup { Sample = "D", Kind = XrefDoorKind.Door, Height = 2400, Width = 900, Code = "D2", TypeId = "t2" };

            XrefDoorGroups.Remember(maps, "D", first, 900);
            XrefDoorGroups.Remember(maps, "D", second, 900);
            XrefDoorGroups.Remember(maps, "D", second, 900);

            XrefDoorMap map = Assert.Single(maps);
            Assert.Equal(new[] { "t2", "t1" }, map.Sizes.Select(s => s.TypeId)); // kiểu chọn sau cùng là mặc định lần sau
            Assert.Equal(2400, map.Height);

            var skipped = new XrefDoorGroup { Sample = "CHAIR", Skip = true };
            XrefDoorGroups.Remember(maps, "CHAIR", skipped, 600);
            XrefDoorGroups.Remember(maps, "D", new XrefDoorGroup { Sample = "D", Skip = true }, 900);

            Assert.Equal(XrefDoorKind.Skip, XrefDoors.Find(maps, "CHAIR")!.Kind);
            Assert.Equal(XrefDoorKind.Door, XrefDoors.Find(maps, "D")!.Kind); // mẫu đã có kiểu cửa: không biến thành "bỏ qua"
        }
    }
}
