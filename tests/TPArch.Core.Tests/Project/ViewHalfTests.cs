using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Vẽ lại nửa đã xóa của một cặp đường cắt + mặt cắt, vùng trích + trích đoạn.</summary>
    public class ViewHalfTests
    {
        private static readonly Vector2 Start = new Vector2(1000, 2000);

        private static SectionView Straight(string end = "") =>
            new SectionView { Id = "s", Name = "B", NameEnd = end, StartX = 1000, StartY = 2000, EndX = 1000, EndY = 7000, LookLeft = false, Kind = SectionKinds.Elevation };

        private static void Same(IReadOnlyList<Vector2> expected, IReadOnlyList<Vector2> actual)
        {
            Assert.Equal(expected.Count, actual.Count);
            for (int i = 0; i < expected.Count; i++)
            {
                Assert.True(expected[i].DistanceTo(actual[i]) < 1e-6, $"{i}: {expected[i]} / {actual[i]}");
            }
        }

        [Fact]
        public void The_Cut_Line_Comes_Back_Where_The_Picture_Cuts()
        {
            SectionView view = Straight("C");
            SectionCut cut = ViewHalves.CutOf(view);
            Assert.Equal("s", cut.SectionId);
            Assert.Equal("B", cut.StartText);
            Assert.Equal("C", cut.EndText);
            Assert.Equal(5000, cut.Length, 6);
            Assert.False(cut.LookLeft);
            Assert.True(SectionKinds.IsElevation(cut.Kind));
            Assert.Empty(cut.Path);
        }

        [Fact]
        public void A_Second_Picture_Draws_The_Cut_It_Follows()
        {
            SectionView view = Straight();
            view.CutId = "goc";
            Assert.Equal("goc", ViewHalves.CutOf(view).SectionId);
        }

        [Fact]
        public void Drawing_The_Picture_Again_From_The_New_Cut_Changes_Nothing()
        {
            var path = new List<Vector2> { new Vector2(0, 0), new Vector2(3000, 0), new Vector2(3000, 1000), new Vector2(6000, 1000) };
            foreach (double turn in new[] { 0, 0.4, Math.PI / 2, -2.5 })
            {
                var view = new SectionView { Id = "s", Name = "A", LookLeft = true };
                view.SetPath(path.Select(new BlockPose(Start, turn).Apply).ToList());
                SectionCut cut = ViewHalves.CutOf(view);
                SectionView again = ViewHalves.SectionOf(cut, new BlockPose(view.PathPoints[0], SectionPaths.Direction(view.PathPoints).Angle), "s");
                Same(view.PathPoints, again.PathPoints);
                Assert.True(view.Line.Near(again.Line));
                Assert.Equal(view.Name, again.Name);
                Assert.Equal(string.Empty, again.CutId);
            }
        }

        [Fact]
        public void A_Mirrored_And_Enlarged_Cut_Gives_What_Is_Seen()
        {
            var cut = new SectionCut { SectionId = "c", Name = "A", Length = 4000, LookLeft = true };
            SectionView view = ViewHalves.SectionOf(cut, new BlockPose(Start, 0, 2, -2), "khac");
            Same(new[] { Start, new Vector2(9000, 2000) }, view.PathPoints);
            Assert.False(view.LookLeft);
            Assert.Equal("c", view.CutId);
            Assert.Equal("c", view.CutKey);
        }

        [Fact]
        public void A_Callout_And_Its_Detail_Rebuild_Each_Other()
        {
            var detail = new DetailView { Id = "d", Name = "TĐ2", Region = (Start, 0.3, 1800, 1200) };
            CalloutBoundary callout = ViewHalves.CalloutOf(detail);
            Assert.Equal(("d", "TĐ2", 1800.0, 1200.0), (callout.DetailId, callout.Name, callout.Width, callout.Height));
            DetailView again = ViewHalves.DetailOf(callout, new BlockPose(Start, 0.3, 1.5, 1.5), "moi");
            Assert.Equal("d", again.BoundaryKey);
            Assert.Equal(2700, again.Width, 6);
            Assert.Equal(1800, again.Height, 6);
            Assert.Equal(0.3, again.Angle, 6);
            Assert.True(again.Center.DistanceTo(Start) < 1e-9);
        }

        private static PlanScan Plan(string id, double x) => new PlanScan { Id = id, MinX = x, MinY = 0, MaxX = x + 5000, MaxY = 5000 };

        [Fact]
        public void A_New_Picture_Uses_The_Plans_Its_Neighbours_Use()
        {
            var all = new[] { Plan("t1", 0), Plan("t2", 10000), Plan("nhàkhác", 50000) };
            Vector2[] across = { new Vector2(-1000, 2500), new Vector2(6000, 2500) }, away = { new Vector2(0, 9000), new Vector2(5000, 9000) };
            string[] pair = { "t1", "t2" }, other = { "nhàkhác" };
            Assert.Equal(pair, PlanScans.PlansFor(all, across, false, new[] { other, pair }));
            Assert.Equal(all.Select(p => p.Id), PlanScans.PlansFor(all, across, false, new[] { other }));
            Assert.Empty(PlanScans.PlansFor(all, away, false, new[] { pair }));
            Assert.Equal(pair, PlanScans.PlansFor(all, away, true, new[] { pair }));
            Assert.Empty(PlanScans.PlansFor(new PlanScan[0], across, false, new[] { pair }));
        }

        [Fact]
        public void A_Plan_That_Is_Gone_Is_Not_Listed()
        {
            Vector2[] across = { new Vector2(-1000, 2500), new Vector2(6000, 2500) };
            Assert.Equal(new[] { "t1" }, PlanScans.PlansFor(new[] { Plan("t1", 0), Plan("t2", 10000) }, across, false, new[] { new[] { "t1", "đã xóa" } }));
        }
    }
}
