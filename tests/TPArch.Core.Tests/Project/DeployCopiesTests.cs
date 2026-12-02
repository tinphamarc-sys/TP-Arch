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
    }
}
