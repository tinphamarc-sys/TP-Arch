using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>COPY cụm hình triển khai → bộ riêng (02/12).</summary>
    public class DeployCopiesTests
    {
        private static RoomDeploy Source()
        {
            var deploy = new RoomDeploy { RoomId = "r1", Title = "P1", Scale = 25, AutoScale = true, SheetHandle = 7, AnchorX = 100, AnchorY = 200, SourceHash = "H" };
            deploy.Elevations.Add(new RoomDeployElevation { Name = "A" });
            deploy.Elevations.Add(new RoomDeployElevation { Name = "B" });
            deploy.Handles.AddRange(new long[] { 1, 2, 3 });
            deploy.SheetHandles.Add(7);
            deploy.SheetKeys.Add("plan");
            deploy.SheetLayout.Add(new DeploySheetPlace { Key = "plan", Handle = 7, Scale = 25 });
            deploy.SetPartHidden("plan", RoomDeployRules.SkirtingLinePart, true);
            deploy.ViewShifts.Add(new DeployViewShift { Key = "plan", Drawn = true, DrawnX = 10, DrawnY = 20, Magnify = 1 });
            deploy.ViewShifts.Add(new DeployViewShift { Key = "A", Drawn = true, DrawnX = 5000, DrawnY = 0, Pinned = true, X = 5000, Y = 0 });
            return deploy;
        }

        [Fact]
        public void Copy_Is_An_Independent_Set_With_Only_The_Copied_Views()
        {
            RoomDeploy source = Source();
            RoomDeploy copy = DeployCopies.Make(source, new[] { "plan", "plan" }, new Vector2(1000, -500), withTitle: false);

            Assert.NotEqual(source.Id, copy.Id);
            Assert.Equal("r1", copy.RoomId);
            Assert.Equal(new[] { "plan" }, copy.Views);
            Assert.True(copy.IsCopy && copy.Draws("plan") && !copy.Draws("A"));
            Assert.True(source.Draws("A") && !source.IsCopy);
            Assert.True(copy.AnchorHidden);
            Assert.False(copy.AutoScale); // tỷ lệ không nhảy khi bộ chỉ còn một hình
            Assert.Equal(25, copy.Scale);
            Assert.Empty(copy.Handles);
            Assert.True(copy.SheetHandle == 0 && copy.SheetHandles.Count == 0 && copy.SheetLayout.Count == 0 && copy.SheetKeys.Count == 0);
            Assert.Equal((1100.0, -300.0), (copy.AnchorX, copy.AnchorY));
            Assert.Equal("H", copy.SourceHash); // không vẽ lại ngay
            DeployViewShift plan = Assert.Single(copy.ViewShifts);
            Assert.Equal((1010.0, -480.0), (plan.DrawnX, plan.DrawnY));

            // Viền của cụm chép tắt / mở không đụng bộ gốc.
            copy.SetPartHidden("plan", RoomDeployRules.TagPart, true);
            Assert.False(source.PartHidden("plan", RoomDeployRules.TagPart));
            Assert.True(copy.PartShown("plan", RoomDeployRules.SkirtingLinePart));
            Assert.Equal(7, source.SheetHandle);
            Assert.Equal((10.0, 20.0), (source.ViewShifts[0].DrawnX, source.ViewShifts[0].DrawnY));
        }

        [Fact]
        public void Copied_Section_Keeps_Its_Place_And_Data_Survives_Saving()
        {
            RoomDeploy copy = DeployCopies.Make(Source(), new[] { "A" }, new Vector2(0, 3000), withTitle: true);
            DeployViewShift a = Assert.Single(copy.ViewShifts);
            Assert.Equal((5000.0, 3000.0, 3000.0), (a.X, a.Y, a.DrawnY));

            RoomDeploy read = RoomDeployStorage.Serializer.Unwrap(RoomDeployStorage.Serializer.Wrap(copy));
            Assert.Equal(new[] { "A" }, read.Views);
            Assert.False(read.AnchorHidden);
            Assert.Equal(new[] { "A" }, read.Clone().Views);

            RoomDeploy old = JsonCodec.Deserialize<RoomDeploy>("{\"id\":\"x\",\"roomId\":\"r\"}");
            Assert.True(!old.IsCopy && old.Draws("plan") && !old.AnchorHidden);
        }

        [Fact]
        public void Several_Copies_In_One_Command_Are_Separate_Clusters()
        {
            var items = new[]
            {
                ("a", new Vector2(1000, 0)), ("b", new Vector2(2000, 0)), ("c", new Vector2(1000.4, 0)), ("d", new Vector2(2000, 0.3)),
            };
            var clusters = DeployCopies.Cluster(items);
            Assert.Equal(2, clusters.Count);
            Assert.Equal(new[] { "a", "c" }, clusters[0].Items);
            Assert.Equal(new[] { "b", "d" }, clusters[1].Items);
            Assert.Empty(DeployCopies.Cluster<string>(null!));
        }

        [Fact]
        public void Parts_Not_Copied_Stay_Off()
        {
            RoomDeploy copy = DeployCopies.Make(Source(), new[] { "plan" }, Vector2.Zero, withTitle: false);
            DeployCopies.HideMissing(copy, "plan", new[] { DeployCopies.DimPart, RoomDeployRules.TagPart, RoomDeployRules.LevelPart }, new[] { RoomDeployRules.LevelPart });
            Assert.False(copy.ShowDims);
            Assert.True(copy.PartHidden("plan", RoomDeployRules.TagPart));
            Assert.False(copy.PartHidden("plan", RoomDeployRules.LevelPart));

            RoomDeploy section = DeployCopies.Make(Source(), new[] { "A" }, Vector2.Zero, withTitle: false);
            DeployCopies.HideMissing(section, "A", new[] { DeployCopies.DimPart }, new string[0]);
            Assert.True(section.ShowDims);
            Assert.False(section.Elevations.Single(e => e.Name == "A").ShowDims);
            Assert.True(section.Elevations.Single(e => e.Name == "B").ShowDims);
        }

        [Fact]
        public void Tag_Moves_To_The_New_Set_With_Its_Reference_Point_And_Note()
        {
            var tag = new DeployTag { DeployId = "d1", View = "A", Key = "A/N/wall", Fingerprint = "F", Ref = new Vector2(1, 2), Sig = "s/0/1", Note = DeployNoteRules.Memory(new Vector2(10, 20), "Sơn;nước") };
            DeployTag moved = DeployCopies.Retag(tag, "d2", new Vector2(100, 0), "G");

            Assert.Equal(("d2", "A/N/wall", "G", string.Empty), (moved.DeployId, moved.Key, moved.Fingerprint, moved.Sig));
            Assert.Equal(new Vector2(101, 2), moved.Ref);
            Assert.True(DeployNoteRules.TryRead(moved.Note, out Vector2 anchor, out string text));
            Assert.Equal((new Vector2(110, 20), "Sơn;nước"), (anchor, text));
            Assert.Equal("d1", tag.DeployId);
            Assert.Null(DeployCopies.Retag(new DeployTag { DeployId = "d1" }, "d2", Vector2.Zero, "F").Ref);

            Assert.Equal(RoomDeployRules.NotePart, DeployCopies.PartOf(tag));
            Assert.Equal(DeployCopies.DimPart, DeployCopies.PartOf(new DeployTag { Key = "plan/D/1", Role = DeployLayers.Dim }));
            Assert.Equal(RoomDeployRules.TagPart, DeployCopies.PartOf(new DeployTag { Key = "plan/S/1", SourceKind = "room" }));
            Assert.Equal(RoomDeployRules.LevelPart, DeployCopies.PartOf(new DeployTag { Key = "plan/S/2", SourceKind = DeploySymbolKinds.Level }));
            Assert.Equal(string.Empty, DeployCopies.PartOf(new DeployTag { Key = "plan/L/1" }));
        }

        private static RoomDeploy Pasted()
        {
            RoomDeploy deploy = Source();
            deploy.ViewShifts.Add(new DeployViewShift { Key = RoomDeploy.OthersKey, X = 30, Y = 40 });
            deploy.ViewShifts.Add(new DeployViewShift { Key = "B", Drawn = true, DrawnX = 9000, DrawnY = 0 });
            deploy.SheetHandles.Clear();
            deploy.SheetKeys.Clear();
            deploy.SheetLayout.Clear();
            deploy.SheetHandles.AddRange(new long[] { 7, 8, 9 });
            deploy.SheetKeys.AddRange(new[] { "plan", "A", "B" });
            deploy.SheetLayout.Add(new DeploySheetPlace { Key = "plan", Handle = 7, Paper = "A3", Scale = 25, X = 0, Y = 0 });
            deploy.SheetLayout.Add(new DeploySheetPlace { Key = "A", Handle = 8, Paper = "A3", Scale = 25, X = 5000, Y = 0 });
            deploy.SheetLayout.Add(new DeploySheetPlace { Key = "B", Handle = 9, Paper = "A3", Scale = 25, X = 9000, Y = 0 });
            return deploy;
        }

        [Fact]
        public void Pasted_Set_Lands_Where_It_Was_Pasted_With_New_Handles_And_Its_Own_Frames()
        {
            // Ctrl+C / Ctrl+V sang bản vẽ khác (08/12): dữ liệu còn toạ độ + handle của bản vẽ cũ.
            RoomDeploy deploy = Pasted();
            deploy.Markup.ElevX = 300;
            deploy.Markup.ElevY = 400;
            deploy.Markup.CalloutX = 500;
            deploy.Markup.CalloutY = 600;
            deploy.Markup.DrawingElevX = 7;
            var delta = new Vector2(-18000, -217000);
            var frames = new Dictionary<long, long> { [7] = 0x85001, [8] = 0x85002, [9] = 0x85003 };
            DeployCopies.Rebase(deploy, delta, new long[] { 0x86001, 0x86002, 0x86002, 0 }, frames, new[] { "plan", "A", "B" });

            // Ký hiệu trên mặt bằng gốc dán theo (toạ độ thật) → dời cùng; chỗ ký hiệu trên mặt bằng triển khai tính theo toạ độ mô hình → giữ.
            Assert.Equal((300.0 - 18000, 400.0 - 217000, 500.0 - 18000, 600.0 - 217000), (deploy.Markup.ElevX, deploy.Markup.ElevY, deploy.Markup.CalloutX, deploy.Markup.CalloutY));
            Assert.Equal(7, deploy.Markup.DrawingElevX);

            Assert.Equal((100.0 - 18000, 200.0 - 217000), (deploy.AnchorX, deploy.AnchorY));
            Assert.Equal(new long[] { 0x86001, 0x86002 }, deploy.Handles);
            DeployViewShift plan = deploy.ViewShifts.Single(v => v.Key == "plan");
            Assert.Equal((10.0 - 18000, 20.0 - 217000), (plan.DrawnX, plan.DrawnY));
            DeployViewShift a = deploy.ViewShifts.Single(v => v.Key == "A");
            Assert.Equal((5000.0 - 18000, -217000.0, 5000.0 - 18000, -217000.0), (a.DrawnX, a.DrawnY, a.X, a.Y)); // hình đã ghim: chỗ ghim dời theo
            DeployViewShift others = deploy.ViewShifts.Single(v => v.Key == RoomDeploy.OthersKey);
            Assert.Equal((30.0, 40.0), (others.X, others.Y)); // bù chung là độ lệch tương đối — giữ

            Assert.Equal(new long[] { 0x85001, 0x85002, 0x85003 }, deploy.SheetHandles);
            Assert.Equal(new[] { "plan", "A", "B" }, deploy.SheetKeys);
            Assert.Equal(0x85001, deploy.SheetHandle);
            DeploySheetPlace b = deploy.SheetLayout.Single(p => p.Key == "B");
            Assert.Equal((0x85003L, 9000.0 - 18000, -217000.0), (b.Handle, b.X, b.Y));
            Assert.Empty(deploy.Views); // đủ các hình: vẫn là bộ đủ (giữ khung tên)
            Assert.True(deploy.AutoScale);
            Assert.Equal("H", deploy.SourceHash);
        }

        [Fact]
        public void Pasted_Set_Never_Keeps_Frames_That_Were_Not_Pasted_With_It()
        {
            // Handle khung cũ ở bản vẽ đích có thể là khung KHÁC của bản vẽ đó → không bao giờ giữ (tool sẽ dời nhầm khung).
            RoomDeploy deploy = Pasted();
            DeployCopies.Rebase(deploy, new Vector2(100, 0), new long[] { 1 }, new Dictionary<long, long> { [8] = 0x500 }, new[] { "plan", "A", "B" });

            Assert.Equal(new long[] { 0x500 }, deploy.SheetHandles);
            Assert.Equal(new[] { "A" }, deploy.SheetKeys);
            Assert.Equal(0, deploy.SheetHandle);
            DeploySheetPlace place = Assert.Single(deploy.SheetLayout);
            Assert.Equal((0x500L, "A", 5100.0), (place.Handle, place.Key, place.X));

            RoomDeploy none = Pasted();
            DeployCopies.Rebase(none, Vector2.Zero, new long[] { 1 }, new Dictionary<long, long>(), new[] { "plan", "A", "B" });
            Assert.True(none.SheetHandle == 0 && none.SheetHandles.Count == 0 && none.SheetKeys.Count == 0 && none.SheetLayout.Count == 0);
            Assert.Equal((100.0, 200.0), (none.AnchorX, none.AnchorY)); // dán đúng toạ độ cũ (PASTEORIG): chỉ đổi handle
        }

        [Fact]
        public void Pasting_Only_Some_Views_Keeps_Only_Those_Views()
        {
            RoomDeploy deploy = Pasted();
            DeployCopies.Rebase(deploy, new Vector2(0, 500), new long[] { 1 }, new Dictionary<long, long> { [7] = 70 }, new[] { "plan", "B" });

            Assert.Equal(new[] { "plan", "B" }, deploy.Views);
            Assert.True(deploy.Draws("B") && !deploy.Draws("A"));
            Assert.False(deploy.AutoScale);
            Assert.Equal(25, deploy.Scale);
        }
    }
}
