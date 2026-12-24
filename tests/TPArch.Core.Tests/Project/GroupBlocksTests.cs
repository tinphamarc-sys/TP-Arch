using System;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Persistence;
using TPArch.Core.Tests.Grids;
using TPArch.Core.Tests.Settings;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class GroupBlocksTests
    {
        [Theory]
        [InlineData("KIMTON", "Mặt tiền Kim Tôn", "KIMTON")]
        [InlineData("", "Mặt tiền Kim Tôn", "MATTIENKIMTO")]
        [InlineData("", "Nhà Đức", "NHADUC")]
        [InlineData(" kt-01 ", "x", "KT-01")]
        [InlineData("", "", "DA")]
        [InlineData("", "!!!", "DA")]
        public void ProjectCode_Uses_Code_Then_Name(string code, string name, string expected)
        {
            Assert.Equal(expected, GroupBlockNames.ProjectCode(new ProjectInfo { Code = code, Name = name }));
        }

        [Fact]
        public void ProjectCode_Null_Info_Is_Fallback()
        {
            Assert.Equal(GroupBlockNames.FallbackCode, GroupBlockNames.ProjectCode(null));
        }

        [Theory]
        [InlineData("Tầng 1", "MBT1")]
        [InlineData("Tầng 12", "MBT12")]
        [InlineData("Tầng hầm 1", "MBTH1")]
        [InlineData("Tầng lửng", "MBTL")]
        [InlineData("Mái", "MBMAI")]
        [InlineData("Tum thang", "MBTUMTHANG")]
        [InlineData("", "MB")]
        public void LevelLocation_From_Level_Name(string level, string expected)
        {
            Assert.Equal(expected, GroupBlockNames.LevelLocation(level));
        }

        [Theory]
        [InlineData("A", "P1", "MCA-P1")]
        [InlineData("b", "Phòng ngủ", "MCB-PHONGNGU")]
        [InlineData("C", "", "MCC")]
        public void SectionLocation_Joins_View_And_Room(string key, string room, string expected)
        {
            Assert.Equal(expected, GroupBlockNames.SectionLocation(key, room));
        }

        [Theory]
        [InlineData("MCA-P1", "A", "1", "MC1-P1")]
        [InlineData("MCA", "A", "B", "MCB")]
        [InlineData("MCA-1-P1", "A-1", "B", "MCB-P1")]
        [InlineData("MCAB-P1", "A", "1", null)] // mặt cắt tên AB, không phải A
        [InlineData("MCA-P1", "a", "A", null)] // tên block không phân biệt hoa thường
        [InlineData("", "A", "1", null)]
        public void RenameSection_Keeps_The_Room_Part(string location, string oldKey, string newKey, string? expected)
        {
            Assert.Equal(expected, GroupBlockNames.RenameSection(location, oldKey, newKey));
        }

        [Theory]
        [InlineData(null, "KIMTON-MBT1-TUONG")]
        [InlineData("", "KIMTON-MBT1-TUONG")]
        [InlineData("{DA}_{VITRI}_{NHOM}", "KIMTON_MBT1_TUONG")]
        [InlineData("{da}-{vitri}-{nhom}", "KIMTON-MBT1-TUONG")]
        [InlineData("TP {DA} {NHOM} {VITRI}", "TPKIMTONTUONGMBT1")]
        [InlineData("{DA}/{VITRI}:{NHOM}", "KIMTONMBT1TUONG")]
        public void Compose_Fills_Pattern_And_Strips_Invalid_Characters(string? pattern, string expected)
        {
            Assert.Equal(expected, GroupBlockNames.Compose(pattern, "KIMTON", "MBT1", GroupBlockGroups.Walls));
        }

        [Theory]
        [InlineData(null, null)]
        [InlineData("", null)]
        [InlineData("{DA}-{VITRI}-{NHOM}", null)]
        [InlineData("{da}_{vitri}_{nhom}", null)]
        [InlineData("{DA}-{VITRI}", "Thiếu {NHOM} — 3 block sẽ trùng tên")]
        [InlineData("{DA}-{NHOM}", "Thiếu {VITRI} — các tầng sẽ trùng tên")]
        public void PatternProblem_Flags_Missing_Parts(string? pattern, string? expected)
        {
            Assert.Equal(expected, GroupBlockNames.PatternProblem(pattern));
        }

        [Fact]
        public void Compose_Collapses_Empty_Parts()
        {
            Assert.Equal("KIMTON-TUONG", GroupBlockNames.Compose(null, "KIMTON", "", GroupBlockGroups.Walls));
            Assert.Equal("MBT1-TRUC", GroupBlockNames.Compose(null, "", "MBT1", GroupBlockGroups.Grid));
        }

        [Fact]
        public void Compose_Never_Empty()
        {
            Assert.Equal("DA-VATDUNG", GroupBlockNames.Compose("???", "", "", GroupBlockGroups.Furniture));
        }

        [Theory]
        [InlineData(BimKinds.Wall, GroupBlockGroups.Walls)]
        [InlineData(BimKinds.WallLine, GroupBlockGroups.Walls)]
        [InlineData(BimKinds.WallRegion, GroupBlockGroups.Walls)]
        [InlineData(BimKinds.Door, GroupBlockGroups.Walls)]
        [InlineData(BimKinds.Column, GroupBlockGroups.Walls)]
        [InlineData(BimKinds.Beam, GroupBlockGroups.Walls)]
        [InlineData(BimKinds.Slab, GroupBlockGroups.Walls)]
        [InlineData(BimKinds.Grid, GroupBlockGroups.Grid)]
        [InlineData(BimKinds.GridAxis, GroupBlockGroups.Grid)]
        [InlineData(BimKinds.GridBubble, GroupBlockGroups.Grid)]
        [InlineData(BimKinds.Furniture, GroupBlockGroups.Furniture)]
        [InlineData(BimKinds.Tag, null)]
        [InlineData(BimKinds.Room, null)]
        [InlineData(BimKinds.LevelMark, null)]
        [InlineData(BimKinds.Section, null)]
        [InlineData(null, null)]
        public void Groups_By_Bim_Kind(string? kind, string? expected)
        {
            Assert.Equal(expected, GroupBlockGroups.Of(kind));
        }

        [Theory]
        [InlineData(GroupBlockGroups.Walls, ViewCategories.Walls)]
        [InlineData(GroupBlockGroups.Grid, ViewCategories.Grid)]
        [InlineData(GroupBlockGroups.Furniture, ViewCategories.Furniture)]
        [InlineData("X", null)]
        [InlineData(null, null)]
        public void ViewCategory_Of_Group(string? group, string? expected)
        {
            Assert.Equal(expected, GroupBlockGroups.ViewCategory(group));
        }

        [Fact]
        public void Origin_Is_First_Axes_Node()
        {
            var placed = new PlacedGrid(GridTestData.Rectangle(), 1000, 2000, 0);

            Vector2 origin = GroupBlockOrigin.Of(placed);

            Vector2 a1 = NodeOf(placed, "1", "A");
            Assert.Equal(a1.X, origin.X, 6);
            Assert.Equal(a1.Y, origin.Y, 6);
        }

        [Fact]
        public void Origin_Follows_Grid_Placement_And_Rotation()
        {
            var still = new PlacedGrid(GridTestData.Rectangle(), 0, 0, 0);
            var placed = new PlacedGrid(GridTestData.Rectangle(), 5000, -3000, Math.PI / 2);

            Vector2 expected = placed.ToWorld(placed.ToLocal(GroupBlockOrigin.Of(placed)));
            Vector2 local = GroupBlockOrigin.Of(still);
            Vector2 world = GroupBlockOrigin.Of(placed);

            Assert.Equal(placed.ToWorld(local).X, world.X, 6);
            Assert.Equal(placed.ToWorld(local).Y, world.Y, 6);
            Assert.Equal(expected.X, world.X, 6);
        }

        [Fact]
        public void Origin_Single_Group_Falls_Back_To_Bounds_Corner()
        {
            var system = new GridSystem { Overhang = 1000 };
            GridTestData.Parallel(system, "v", GridAnchor.AtPoint(0, 0), 90, GridGroup.RightSide, new[] { 3000.0 }, "1", "2");
            var placed = new PlacedGrid(system, 100, 200, 0);

            Vector2 origin = GroupBlockOrigin.Of(placed);
            GridBounds bounds = GridLayout.Compute(system).Bounds!;

            Assert.Equal(placed.ToWorld(bounds.Corners()[0]).X, origin.X, 6);
            Assert.Equal(placed.ToWorld(bounds.Corners()[0]).Y, origin.Y, 6);
        }

        [Fact]
        public void Origin_Empty_Grid_Is_Placement()
        {
            var placed = new PlacedGrid(new GridSystem(), 7, 8, 0);

            Vector2 origin = GroupBlockOrigin.Of(placed);

            Assert.Equal(7, origin.X, 6);
            Assert.Equal(8, origin.Y, 6);
        }

        [Fact]
        public void Naming_Defaults_And_Old_Settings_Get_Pattern()
        {
            Assert.Equal(GroupBlockNames.DefaultPattern, new NamingSettings().GroupBlock);
            Assert.Equal(GroupBlockNames.DefaultPattern, TestStandards.Load().Naming.GroupBlock);
            ProjectSettings old = StandardsParser.Parse(name => name == StandardsParser.NamingFile ? "{\"rules\":[]}" : null);
            Assert.Equal(GroupBlockNames.DefaultPattern, old.Naming.GroupBlock);
            ProjectSettings custom = StandardsParser.Parse(name => name == StandardsParser.NamingFile ? "{\"groupBlock\":\"{DA}_{NHOM}\"}" : null);
            Assert.Equal("{DA}_{NHOM}", custom.Naming.GroupBlock);
        }

        [Fact]
        public void Project_Saved_Without_Code_Loads_Empty_Code()
        {
            var info = new ProjectInfo { Name = "A" };
            string json = JsonCodec.Serialize(info).Replace(",\"code\":\"\"", string.Empty);

            ProjectInfo copy = JsonCodec.Deserialize<ProjectInfo>(json);

            Assert.Equal(string.Empty, copy.Code);
        }

        [Theory]
        [InlineData("{\"id\":\"w1\",\"levelId\":\"L1\",\"x\":1}", "L1")]
        [InlineData("{\"levelId\" : \"tầng-2\"}", "tầng-2")]
        [InlineData("{\"levelId\":\"\"}", null)]
        [InlineData("{\"id\":\"f1\"}", null)]
        [InlineData("", null)]
        [InlineData(null, null)]
        public void LevelIdOf_Reads_First_Level(string? payload, string? expected)
        {
            Assert.Equal(expected, GroupBlockMembers.LevelIdOf(payload));
        }

        [Theory]
        [InlineData("{\"openingId\":\"o1\",\"wallHandle\":1350}", 1350)]
        [InlineData("{\"wallHandle\" : 7}", 7)]
        [InlineData("{\"id\":\"f1\"}", 0)]
        [InlineData(null, 0)]
        public void HostHandleOf_Reads_Door_Wall(string? payload, long expected)
        {
            Assert.Equal(expected, GroupBlockMembers.HostHandleOf(payload));
        }

        [Fact]
        public void OnLevel_Without_Level_Follows_Position()
        {
            Assert.True(GroupBlockMembers.OnLevel("{\"id\":\"door\"}", "L1"));
            Assert.True(GroupBlockMembers.OnLevel("{\"levelId\":\"L1\"}", "L1"));
            Assert.False(GroupBlockMembers.OnLevel("{\"levelId\":\"L2\"}", "L1"));
        }

        [Fact]
        public void GroupBlockData_Round_Trips()
        {
            var data = new GroupBlockData { LevelId = "L1", Group = GroupBlockGroups.Walls, Location = "MBT1", GridHandle = 0x2A, OriginX = 10, OriginY = -5 };

            GroupBlockData copy = GroupBlockStorage.Serializer.Unwrap(GroupBlockStorage.Serializer.Wrap(data));

            Assert.Equal("L1", copy.LevelId);
            Assert.Equal(GroupBlockGroups.Walls, copy.Group);
            Assert.Equal("MBT1", copy.Location);
            Assert.Equal(0x2A, copy.GridHandle);
            Assert.Equal(new Vector2(10, -5), copy.Origin);
            Assert.False(copy.Editing);
            Assert.Equal(string.Empty, copy.Snapshot);
            Assert.True(GroupBlockStorage.IsGroupBlock(GroupBlockStorage.Serializer.Wrap(data)));
            Assert.False(GroupBlockStorage.IsGroupBlock(null));
        }

        [Fact]
        public void GroupBlockData_Keeps_Edit_State()
        {
            var data = new GroupBlockData { Group = GroupBlockGroups.Walls, SourceHandle = 99, Editing = true, Snapshot = GroupBlockData.SnapshotName("KT-MBT1-TUONG") };

            GroupBlockData copy = GroupBlockStorage.Serializer.Unwrap(GroupBlockStorage.Serializer.Wrap(data));

            Assert.True(copy.Editing);
            Assert.Equal(99, copy.SourceHandle);
            Assert.Equal("KT-MBT1-TUONG$TAM", copy.Snapshot);
        }

        [Fact]
        public void GroupBlockData_Keeps_Members()
        {
            var data = new GroupBlockData { Members = new System.Collections.Generic.List<long> { 0x546, 0xEAA } };

            GroupBlockData copy = GroupBlockStorage.Serializer.Unwrap(GroupBlockStorage.Serializer.Wrap(data));

            Assert.Equal(new long[] { 0x546, 0xEAA }, copy.Members);
            Assert.Empty(new GroupBlockData().Members);
        }

        [Fact]
        public void OptOut_Adds_Removes_And_Round_Trips()
        {
            var off = new GroupBlockOptOut();

            Assert.True(off.Set("L1", 809, true));
            Assert.False(off.Set("L1", 809, true));
            Assert.True(off.Contains("L1", 809));
            Assert.False(off.Contains("L1", 810));
            GroupBlockOptOut copy = GroupBlockStorage.OptOut.Unwrap(GroupBlockStorage.OptOut.Wrap(off));
            Assert.True(copy.Contains("L1", 809));
            Assert.True(copy.Set("L1", 809, false));
            Assert.False(copy.Contains("L1", 809));
            Assert.Equal("L1|809", GroupBlockOptOut.KeyOf("L1", 809));
        }

        private static Vector2 NodeOf(PlacedGrid placed, string a, string b)
        {
            GridSystem system = placed.System;
            string idA = system.Axes.Find(x => x.Name == a)!.Id;
            string idB = system.Axes.Find(x => x.Name == b)!.Id;
            LaidOutNode node = GridLayout.Compute(system).Nodes.Find(n => n.AxisIds.Contains(idA) && n.AxisIds.Contains(idB))!;
            return placed.ToWorld(node.Point);
        }

        [Fact]
        public void Rename_Code_Replaces_Only_Whole_Code_Segment()
        {
            Assert.Equal("KT2-MBT1-TRUC", GroupBlockNames.RenameCode("KIMTON-MBT1-TRUC", "Kim Tôn", "KT2"));
            Assert.Equal("MBT1_KT2_TUONG", GroupBlockNames.RenameCode("MBT1_DA_TUONG", "DA", "KT2"));
            Assert.Null(GroupBlockNames.RenameCode("DAKOTA-MBT1-TRUC", "DA", "KT2")); // "DA" chỉ là một phần chữ
            Assert.Null(GroupBlockNames.RenameCode("KIMTON-MBT1-TRUC", "KIMTON", "KIMTON"));
            Assert.Equal("KT2-MCA-P1-TUONG-2", GroupBlockNames.RenameCode("DA-MCA-P1-TUONG-2", "DA", "KT2"));
            Assert.Equal("DA-MC1-P1-TUONG-2", GroupBlockNames.RenameCode("DA-MCA-P1-TUONG-2", "MCA-P1", "MC1-P1")); // mặt cắt đổi tên
        }
    }
}
