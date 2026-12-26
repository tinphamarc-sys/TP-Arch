using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Panel Thiết lập bộ: mỗi lần áp chỉ lấy ô vừa đổi, không ghi đè phần bản vẽ đã đổi từ lúc mở panel (24/12).</summary>
    public class DeployPanelEditsTests
    {
        private static RoomDeploy Panel()
        {
            var deploy = new RoomDeploy { Scale = 25, AutoScale = true, ShowDims = true };
            deploy.Elevations.Add(new RoomDeployElevation { Name = "A", EdgeIndex = 0, Enabled = true, ShowDims = true });
            deploy.Elevations.Add(new RoomDeployElevation { Name = "B", EdgeIndex = 1, Enabled = true, ShowDims = true });
            deploy.Handles.AddRange(new long[] { 1, 2, 3 });
            return deploy;
        }

        /// <summary>Bộ đang có trong bản vẽ sau lần áp trước: nét, khung, chỗ hình mới hơn bản sao của panel.</summary>
        private static RoomDeploy Drawn()
        {
            RoomDeploy stored = Panel();
            stored.Handles = new List<long> { 7, 8, 9 };
            stored.ItemKeys = new List<string> { "7=A/L/k1" };
            stored.SheetHandles.Add(70);
            stored.SheetKeys.Add("plan");
            stored.ViewShifts.Add(new DeployViewShift { Key = "A", Pinned = true, X = 500 });
            stored.Scale = 40;
            return stored;
        }

        [Fact]
        public void Only_The_Changed_Box_Is_Applied()
        {
            RoomDeploy before = Panel(), after = Panel(), stored = Drawn();
            after.ShowDims = false;

            Assert.True(DeployPanelEdits.MergeDeploy(stored, before, after));
            Assert.False(stored.ShowDims);
            Assert.Equal(new long[] { 7, 8, 9 }, stored.Handles); // nét của lần vẽ mới nhất, không phải bản sao cũ của panel
            Assert.Equal(new[] { "7=A/L/k1" }, stored.ItemKeys);
            Assert.Equal(new long[] { 70 }, stored.SheetHandles);
            Assert.Equal(500, stored.ViewShifts.Single().X);
            Assert.Equal(40, stored.Scale); // Tự: tỷ lệ là số tính ra

            // Bật lại: so với lần áp trước, không so với lúc mở.
            Assert.True(DeployPanelEdits.MergeDeploy(stored, after, Panel()));
            Assert.True(stored.ShowDims);
        }

        [Fact]
        public void Nothing_Changed_Leaves_The_Set_Alone()
        {
            RoomDeploy stored = Drawn();
            stored.ShowTitles = false; // đổi ở chỗ khác sau lúc mở panel
            stored.Elevations[0].Name = "1";
            Assert.False(DeployPanelEdits.MergeDeploy(stored, Panel(), Panel()));
            Assert.False(stored.ShowTitles);
            Assert.Equal("1", stored.Elevations[0].Name);
        }

        [Fact]
        public void Sections_Are_Matched_By_Order_And_Field()
        {
            RoomDeploy before = Panel(), after = Panel(), stored = Drawn();
            stored.Elevations[0].ShowDims = false; // đổi ở panel khác
            after.Elevations[0].Name = "1";
            after.Elevations[1].Enabled = false;

            Assert.True(DeployPanelEdits.MergeDeploy(stored, before, after));
            Assert.Equal(new[] { "1", "B" }, stored.Elevations.Select(e => e.Name));
            Assert.Equal(new[] { true, false }, stored.Elevations.Select(e => e.Enabled));
            Assert.False(stored.Elevations[0].ShowDims);
            Assert.Equal("A", stored.ViewShifts.Single().Key); // khóa hình đổi sau, lúc vẽ (DeployRenames)
        }

        [Fact]
        public void Changing_The_Edge_Takes_Its_Look_Direction()
        {
            RoomDeploy before = Panel(), after = Panel(), stored = Drawn();
            after.Elevations[1].EdgeIndex = 3;
            after.Elevations[1].LookAngle = 1.5;
            after.Elevations[0].LookAngle = 9; // cùng cạnh: hướng tính lại, không phải người dùng đổi

            Assert.True(DeployPanelEdits.MergeDeploy(stored, before, after));
            Assert.Equal((3, 1.5), (stored.Elevations[1].EdgeIndex, stored.Elevations[1].LookAngle));
            Assert.Equal(0, stored.Elevations[0].LookAngle);
        }

        [Fact]
        public void Set_Without_A_Section_List_Gets_The_Suggested_One()
        {
            RoomDeploy before = Panel(), after = Panel(), stored = Drawn();
            stored.Elevations.Clear();
            after.Elevations[1].Enabled = false;

            Assert.True(DeployPanelEdits.MergeDeploy(stored, before, after));
            Assert.Equal(new[] { ("A", true), ("B", false) }, stored.Elevations.Select(e => (e.Name, e.Enabled)));
        }

        [Fact]
        public void Scale_Is_Taken_Only_When_Typed()
        {
            RoomDeploy before = Panel(), after = Panel(), stored = Drawn();
            after.Scale = 30; // Tự: panel tính lại
            Assert.False(DeployPanelEdits.MergeDeploy(stored, before, after));
            Assert.Equal(40, stored.Scale);

            // Vừa tắt Tự: giữ đúng tỷ lệ đang thấy trên panel.
            after.AutoScale = false;
            Assert.True(DeployPanelEdits.MergeDeploy(stored, before, after));
            Assert.Equal((false, 30.0), (stored.AutoScale, stored.Scale));

            RoomDeploy typed = after.Clone();
            typed.Scale = 20;
            Assert.True(DeployPanelEdits.MergeDeploy(stored, after, typed));
            Assert.Equal(20, stored.Scale);
        }

        [Fact]
        public void Plan_Templates_Keep_Ones_The_Panel_Does_Not_Know()
        {
            RoomDeploy before = Panel(), after = Panel(), stored = Drawn();
            before.PlanTemplateIds = new List<string> { "t1" };
            after.PlanTemplateIds = new List<string> { "t2" };
            stored.PlanTemplateIds = new List<string> { "t1", "cũ" };

            Assert.True(DeployPanelEdits.MergeDeploy(stored, before, after));
            Assert.Equal(new[] { "cũ", "t2" }, stored.PlanTemplateIds);
        }

        [Fact]
        public void Renaming_A_Section_Does_Not_Change_Which_Views_Have_A_Border()
        {
            RoomDeploy before = Panel(), after = Panel(), stored = Drawn();
            before.Frame.Targets = new List<string> { "A" };
            stored.Frame.Targets = new List<string> { "A" };
            after.Elevations[0].Name = "1";
            after.Frame.Targets = new List<string> { "1" };

            Assert.True(DeployPanelEdits.MergeDeploy(stored, before, after)); // chỉ vì đổi tên
            Assert.Equal(new[] { "A" }, stored.Frame.Targets); // DeployRenames đổi sang "1" cùng các khóa khác
            DeployRenames.Apply(stored, new Dictionary<string, string> { ["A"] = "1" });
            Assert.Equal(new[] { "1" }, stored.Frame.Targets);

            // Vừa đổi tên vừa thêm viền cho B: ghi bằng tên đang có trong bản vẽ rồi mới đổi theo tên mới.
            stored = Drawn();
            stored.Frame.Targets = new List<string> { "A" };
            after.Frame.Targets = new List<string> { "1", "B" };
            Assert.True(DeployPanelEdits.MergeDeploy(stored, before, after));
            Assert.Equal(new[] { "A", "B" }, stored.Frame.Targets);
        }

        [Fact]
        public void Border_Settings_Merge_Field_By_Field()
        {
            RoomDeploy before = Panel(), after = Panel(), stored = Drawn();
            stored.Frame.Color = 30; // đổi ở panel viền
            after.Frame.OffsetPaper = before.Frame.OffsetPaper + 2;

            Assert.True(DeployPanelEdits.MergeDeploy(stored, before, after));
            Assert.Equal(30, stored.Frame.Color);
            Assert.Equal(after.Frame.OffsetPaper, stored.Frame.OffsetPaper);
        }

        [Fact]
        public void Room_Boxes_Merge_Onto_The_Room_In_The_Drawing()
        {
            var before = new Room { Number = "P1", Name = "Ngủ", CeilingHeight = 2700 };
            Room after = before.Clone(), stored = before.Clone();
            after.CeilingHeight = 2600;
            after.FloorLayers = new List<ConstructionLayer> { new ConstructionLayer("Gạch", "tile", 20), new ConstructionLayer("Vữa", "mortar", 30) };
            stored.Name = "Ngủ lớn"; // đổi ở panel phòng

            Assert.True(DeployPanelEdits.MergeRoom(stored, before, after));
            Assert.Equal(("P1", "Ngủ lớn", 2600.0), (stored.Number, stored.Name, stored.CeilingHeight));
            Assert.Equal(new[] { 20.0, 30.0 }, stored.FloorLayers.Select(l => l.Thickness));
            Assert.Equal(50, stored.FloorFinishThickness); // tổng dày đi theo lớp
            Assert.NotSame(after.FloorLayers[0], stored.FloorLayers[0]);

            Assert.False(DeployPanelEdits.MergeRoom(stored, after, after.Clone()));
        }

        [Fact]
        public void Taking_The_Name_Of_A_Hidden_Section_Swaps_The_Two_Names()
        {
            Assert.Equal(new[] { "B", "A", "C" }, DeployPanelEdits.SwapTakenNames(new[] { "A", "B", "C" }, new[] { ("B", true), ("B", false), ("C", true) }));
            Assert.Equal(new[] { "b", "A" }, DeployPanelEdits.SwapTakenNames(new[] { "A", "B" }, new[] { ("b", true), ("B", false) }));
            Assert.Equal(new[] { "B", "B" }, DeployPanelEdits.SwapTakenNames(new[] { "A", "B" }, new[] { ("B", true), ("B", true) })); // hai cái đang bật: để panel báo

            // Trùng sẵn từ trước (không vừa đổi) → chữ cái chưa dùng.
            Assert.Equal(new[] { "A", "C", "B" }, DeployPanelEdits.SwapTakenNames(new[] { "A", "A", "B" }, new[] { ("A", true), ("A", false), ("B", true) }));
        }
    }
}
