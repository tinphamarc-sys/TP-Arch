using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Bộ dim quét chọn (V8a, spec docs/specs/project/annotate-free.md mục 1).</summary>
    public class DimRegionsTests
    {
        private const double Space = 700; // dimspace 7 mm × tỷ lệ 100

        private const double Text = 250;

        /// <summary>Tường kín 6000 × 4000 theo tim, dày 200, cửa đi 900 giữa cạnh dưới.</summary>
        private static Wall Box()
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0), new WallVertex(6000, 4000), new WallVertex(0, 4000) };
            wall.Closed = true;
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.Height = 3000;
            WallOpening door = WallOpening.CreateNew();
            door.Station = 3000;
            door.Width = 900;
            door.Height = 2100;
            wall.Openings.Add(door);
            return wall;
        }

        private static AxisGrid Grid()
        {
            AxisGrid grid = AxisGrid.Default();
            grid.Vertical = GridSpacing.ToAxes(new[] { 6000.0 }, GridNames.Numbers(2));
            grid.Horizontal = GridSpacing.ToAxes(new[] { 4000.0 }, GridNames.Letters(2));
            return grid;
        }

        private static double[] Stations(DimChain chain) => chain.Stations.Select(v => Math.Round(v, 6)).ToArray();

        [Fact]
        public void Free_Chains_With_Grid_Axes_Match_Grid_Dims()
        {
            List<SectionSolid> solids = SectionSolids.FromWall(Box());
            List<DimChain> old = AnnotationRules.DimChains(Grid(), solids, Space, DimSides.All);
            List<DimChain> free = AnnotationRules.FreeDimChains(solids, null, new[] { 0.0, 6000 }, new[] { 0.0, 4000 }, Space, DimSides.All);

            Assert.Equal(old.Count, free.Count);
            for (int i = 0; i < old.Count; i++)
            {
                Assert.Equal(old[i].Side, free[i].Side);
                Assert.Equal(old[i].Layer, free[i].Layer);
                Assert.Equal(old[i].Line, free[i].Line, 6);
                Assert.Equal(Stations(old[i]), Stations(free[i]));
            }
        }

        [Fact]
        public void Free_Chains_Without_Axes_Have_Detail_And_Outer_Total()
        {
            List<DimChain> chains = AnnotationRules.FreeDimChains(SectionSolids.FromWall(Box()), null, null, null, Space, DimSides.Bottom);

            Assert.Equal(new[] { 1, 3 }, chains.Select(c => c.Layer).ToArray());
            Assert.Equal(new[] { -100.0, 100, 2550, 3450, 5900, 6100 }, Stations(chains[0]));
            Assert.Equal(new[] { -100.0, 6100 }, Stations(chains[1])); // không trục: mặt ngoài → mặt ngoài
            Assert.Equal(-100 - (1.5 * Space), chains[0].Line, 6);
            Assert.Equal(-100 - (2.5 * Space), chains[1].Line, 6);
        }

        [Fact]
        public void Free_Chains_Loose_Points_Go_To_Nearer_Side()
        {
            // Nét CAD: hình chữ nhật 5000 × 3000, một đầu nét ở x = 1200 gần cạnh dưới, một ở x = 3300 gần cạnh trên.
            var points = new List<Vector2>
            {
                new Vector2(0, 0), new Vector2(5000, 0), new Vector2(5000, 3000), new Vector2(0, 3000),
                new Vector2(1200, 400), new Vector2(3300, 2600),
            };
            List<DimChain> chains = AnnotationRules.FreeDimChains(null, points, null, null, Space, "BT");

            DimChain bottom = chains.Single(c => c.Side == "B" && c.Layer == 1);
            DimChain top = chains.Single(c => c.Side == "T" && c.Layer == 1);
            Assert.Equal(new[] { 0.0, 1200, 5000 }, Stations(bottom));
            Assert.Equal(new[] { 0.0, 3300, 5000 }, Stations(top));
            Assert.Equal(new[] { 0.0, 5000 }, Stations(chains.Single(c => c.Side == "B" && c.Layer == 3)));
            Assert.Equal(3000 + (1.5 * Space), top.Line, 6);
        }

        [Fact]
        public void Free_Chains_Empty_Or_Flat_Selection_Gives_Nothing()
        {
            Assert.Empty(AnnotationRules.FreeDimChains(null, null, null, null, Space, DimSides.All));

            // Một nét đứng: không có bề rộng → không dim phía dưới / trên, chỉ dim trái / phải.
            var line = new List<Vector2> { new Vector2(0, 0), new Vector2(0, 2000) };
            List<DimChain> chains = AnnotationRules.FreeDimChains(null, line, null, null, Space, DimSides.All);
            Assert.All(chains, c => Assert.False(c.Horizontal));
            Assert.NotEmpty(chains);
        }

        [Fact]
        public void Sides_Normalize_And_Toggle()
        {
            Assert.Equal("BTLR", DimRegionRules.NormalizeSides(null));
            Assert.Equal("BL", DimRegionRules.NormalizeSides("lbx"));
            Assert.Equal("BLR", DimRegionRules.ToggleSide("BTLR", 'T'));
            Assert.Equal("BT", DimRegionRules.ToggleSide("B", 't'));
            Assert.Equal("B", DimRegionRules.ToggleSide("B", 'B')); // không tắt phía cuối cùng
        }

        [Fact]
        public void Frame_Round_Trip()
        {
            double angle = Math.PI / 6;
            var p = new Vector2(1234.5, -678.9);
            Vector2 back = DimRegionRules.ToWorld(DimRegionRules.ToFrame(p, angle), angle);
            Assert.Equal(p.X, back.X, 6);
            Assert.Equal(p.Y, back.Y, 6);
            Vector2 along = DimRegionRules.ToFrame(new Vector2(Math.Cos(angle) * 1000, Math.Sin(angle) * 1000), angle);
            Assert.Equal(1000, along.X, 6);
            Assert.Equal(0, along.Y, 6);
        }

        [Fact]
        public void Axis_Stations_Take_Straight_Axes_Crossing_The_Region()
        {
            var axes = new List<Segment2>
            {
                new Segment2(new Vector2(0, -2000), new Vector2(0, 6000)),       // dọc, qua vùng
                new Segment2(new Vector2(6000, -2000), new Vector2(6000, 6000)), // dọc, qua vùng
                new Segment2(new Vector2(20000, -2000), new Vector2(20000, 6000)), // dọc, quá xa
                new Segment2(new Vector2(3000, 9000), new Vector2(3000, 12000)), // dọc, không ngang tầm vùng
                new Segment2(new Vector2(-2000, 4000), new Vector2(8000, 4000)), // ngang
                new Segment2(new Vector2(0, 0), new Vector2(5000, 5000)),        // xiên
            };
            (List<double> xs, List<double> ys) = DimRegionRules.AxisStations(axes, new Vector2(-100, -100), new Vector2(6100, 4100));

            Assert.Equal(new[] { 0.0, 6000 }, xs.ToArray());
            Assert.Equal(new[] { 4000.0 }, ys.ToArray());
        }

        private static List<DimWanted> WantedBox(Vector2 origin, Vector2? shift = null)
        {
            Vector2 d = shift ?? Vector2.Zero;
            List<SectionSolid> solids = SectionSolids.FromWall(Box()).Select(s => s.Map(p => p + d)).ToList();
            return DimRegionRules.Wanted(AnnotationRules.FreeDimChains(solids, null, null, null, Space, DimSides.Bottom), origin, Space, Text);
        }

        [Fact]
        public void Wanted_One_Dim_Per_Span_With_Keys_Relative_To_Origin()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));

            Assert.Equal(5 + 1, wanted.Count); // 5 đoạn chi tiết + 1 tổng
            Assert.Equal("B1/0>200", wanted[0].Key);
            Assert.Equal("B3/0>6200", wanted.Last().Key);
            Assert.Equal(wanted.Count, wanted.Select(w => w.Key).Distinct().Count());
            DimWanted first = wanted[0];
            Assert.True(first.Horizontal);
            Assert.Equal(first.Line + Space, first.Foot, 6); // chân gióng 1 × dimspace về phía hình (phía dưới: hình ở trên)
            Assert.Equal(new Vector2(-100, first.Foot), first.Point(first.A, first.Foot));
        }

        [Fact]
        public void Wanted_Keys_And_Signatures_Survive_A_Whole_Move()
        {
            var shift = new Vector2(12000, -3000);
            List<DimWanted> before = WantedBox(new Vector2(-100, -100));
            List<DimWanted> after = WantedBox(new Vector2(-100, -100) + shift, shift);

            Assert.Equal(before.Select(w => w.Key), after.Select(w => w.Key));
            Assert.Equal(before.Select(w => w.Sig), after.Select(w => w.Sig));
        }

        [Fact]
        public void Whole_Move_Needs_Same_Size_Box()
        {
            var region = new DimRegion { MinX = 0, MinY = 0, MaxX = 6000, MaxY = 4000 };
            Assert.Equal(Vector2.Zero, DimRegionRules.WholeMove(region, new Vector2(500, 0), new Vector2(6500, 4000))); // chưa vẽ lần nào

            region.Items.Add(new DimRegionItem { Key = "B1/0>200", Handle = 1 });
            Assert.Equal(new Vector2(500, -200), DimRegionRules.WholeMove(region, new Vector2(500, -200), new Vector2(6500, 3800)));
            Assert.Equal(Vector2.Zero, DimRegionRules.WholeMove(region, new Vector2(-500, 0), new Vector2(6000, 4000))); // một tường dời: khung đổi cỡ
            Assert.Equal(Vector2.Zero, DimRegionRules.WholeMove(region, new Vector2(0, 0), new Vector2(6000, 4000)));
        }

        private static DimRegion Drawn(List<DimWanted> wanted, out Dictionary<long, DimItemState> states)
        {
            var region = new DimRegion();
            states = new Dictionary<long, DimItemState>();
            long handle = 100;
            foreach (DimWanted w in wanted)
            {
                var anchor = new Vector2(w.A, w.Foot);
                region.Items.Add(new DimRegionItem { Key = w.Key, Handle = handle, Sig = w.Sig, Shape = "S" + w.Key, AnchorX = anchor.X, AnchorY = anchor.Y });
                states[handle] = new DimItemState("S" + w.Key, anchor);
                handle++;
            }

            return region;
        }

        [Fact]
        public void Reconcile_New_Region_Creates_Everything()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimPlan plan = DimRegionRules.Reconcile(new DimRegion(), wanted, new Dictionary<long, DimItemState>(), Vector2.Zero);

            Assert.Equal(wanted.Count, plan.Create.Count);
            Assert.Empty(plan.Keep);
            Assert.Empty(plan.Erase);
        }

        [Fact]
        public void Reconcile_Unchanged_Keeps_All_Without_Changes()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);
            DimPlan plan = DimRegionRules.Reconcile(region, wanted, states, Vector2.Zero);

            Assert.False(plan.Changes);
            Assert.Equal(wanted.Count, plan.Keep.Count);
            Assert.Equal(0, plan.Hand);
        }

        [Fact]
        public void Reconcile_Hand_Edited_Dim_Is_Kept_And_Not_Drawn_Over()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);
            long edited = region.Items[1].Handle;
            states[edited] = new DimItemState("người dùng kéo chữ", states[edited].Anchor);

            DimPlan plan = DimRegionRules.Reconcile(region, wanted, states, Vector2.Zero);

            Assert.False(plan.Changes);
            Assert.Equal(1, plan.Hand);
            Assert.Contains(plan.Keep, i => i.Handle == edited);
        }

        [Fact]
        public void Reconcile_Dim_Moved_Alone_Counts_As_Hand_Edit()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);
            long moved = region.Items[0].Handle;
            states[moved] = new DimItemState(states[moved].Shape, states[moved].Anchor + new Vector2(0, -500));

            DimPlan plan = DimRegionRules.Reconcile(region, wanted, states, Vector2.Zero);

            Assert.False(plan.Changes);
            Assert.Equal(1, plan.Hand);
        }

        [Fact]
        public void Reconcile_Erased_Dim_Is_Not_Redrawn_Until_Its_Span_Changes()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);
            DimRegionItem gone = region.Items[2];
            states.Remove(gone.Handle);

            DimPlan plan = DimRegionRules.Reconcile(region, wanted, states, Vector2.Zero);

            Assert.Empty(plan.Create);
            Assert.Equal(new[] { gone.Key }, plan.Removed.ToArray());
            Assert.DoesNotContain(plan.Keep, i => i.Handle == gone.Handle);

            // Lần sau: sổ đã ghi nhớ → vẫn không vẽ lại.
            region.Items.Remove(gone);
            region.Removed.Add(gone.Key);
            Assert.Empty(DimRegionRules.Reconcile(region, wanted, states, Vector2.Zero).Create);

            // Đoạn đo đổi (khóa cũ hết còn) → khóa đã xóa bị quên.
            List<DimWanted> other = wanted.Where(w => w.Key != gone.Key).ToList();
            Assert.Empty(DimRegionRules.Reconcile(region, other, states, Vector2.Zero).Removed);
        }

        [Fact]
        public void Reconcile_Changed_Span_Erases_Tool_Dim_And_Releases_Hand_Edited_One()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);
            long hand = region.Items[1].Handle;
            states[hand] = new DimItemState("sửa tay", states[hand].Anchor);

            // Cửa đổi chỗ: hai đoạn quanh cửa (1, 2, 3) đổi khóa.
            List<DimWanted> next = wanted.Where((w, i) => i == 0 || i >= 4).ToList();
            next.Add(new DimWanted { Key = "B1/200>3000", Sig = "mới", Horizontal = true, A = 100, B = 2900 });

            DimPlan plan = DimRegionRules.Reconcile(region, next, states, Vector2.Zero);

            Assert.Equal(new[] { hand }, plan.Release.ToArray());   // sửa tay, đoạn hết còn → thả, không xóa
            Assert.Equal(2, plan.Erase.Count);                       // hai dim tool vẽ của đoạn cũ
            Assert.Equal(new[] { "B1/200>3000" }, plan.Create.Select(w => w.Key).ToArray());
            Assert.Equal(next.Count - 1, plan.Keep.Count);
        }

        [Fact]
        public void Reconcile_Changed_Signature_Redraws_The_Dim()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);
            wanted[0].Sig = "đường dim lùi ra";

            DimPlan plan = DimRegionRules.Reconcile(region, wanted, states, Vector2.Zero);

            Assert.Equal(new[] { region.Items[0].Handle }, plan.Erase.ToArray());
            Assert.Equal(new[] { wanted[0].Key }, plan.Create.Select(w => w.Key).ToArray());
        }

        [Fact]
        public void Reconcile_Whole_Move_Keeps_Dims_That_Moved_Along()
        {
            var shift = new Vector2(12000, -3000);
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);
            var moved = states.ToDictionary(s => s.Key, s => new DimItemState(s.Value.Shape, s.Value.Anchor + shift));
            long left = region.Items[3].Handle;
            moved[left] = states[left]; // một dim đứng yên chỗ cũ (người dùng không chọn nó khi MOVE) — còn nguyên như tool vẽ → vẽ lại ở chỗ mới
            long dragged = region.Items[4].Handle;
            moved[dragged] = new DimItemState(states[dragged].Shape, states[dragged].Anchor + new Vector2(700, 0)); // dời riêng tới chỗ khác = sửa tay

            DimPlan plan = DimRegionRules.Reconcile(region, WantedBox(new Vector2(-100, -100) + shift, shift), moved, shift);

            Assert.Equal(new[] { left }, plan.Erase);
            Assert.Equal(region.Items[3].Key, Assert.Single(plan.Create).Key);
            Assert.Equal(1, plan.Hand);
            Assert.Empty(plan.Release);
            DimRegionItem kept = plan.Keep.First(i => i.Handle == region.Items[0].Handle);
            Assert.Equal(region.Items[0].AnchorX + shift.X, kept.AnchorX, 6);
        }

        [Fact]
        public void Reconcile_Whole_Move_Without_Dims_Redraws_Them_At_The_New_Place()
        {
            var shift = new Vector2(5000, 0);
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);

            DimPlan plan = DimRegionRules.Reconcile(region, WantedBox(new Vector2(-100, -100) + shift, shift), states, shift);

            Assert.Equal(region.Items.Count, plan.Erase.Count);
            Assert.Equal(region.Items.Count, plan.Create.Count);
            Assert.Equal(0, plan.Hand);
        }

        [Fact]
        public void Reconcile_Discard_Edits_Redraws_Hand_Edited_And_Erased_Dims()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);
            long hand = region.Items[1].Handle;
            states[hand] = new DimItemState("sửa tay", states[hand].Anchor);
            states.Remove(region.Items[2].Handle);
            region.Removed.Add(wanted[4].Key);

            DimPlan plan = DimRegionRules.Reconcile(region, wanted, states, Vector2.Zero, discardEdits: true);

            Assert.Equal(new[] { hand }, plan.Erase.ToArray());
            Assert.Empty(plan.Removed);
            Assert.Equal(new[] { wanted[1].Key, wanted[2].Key }.OrderBy(k => k), plan.Create.Select(w => w.Key).OrderBy(k => k));
            Assert.Empty(plan.Release);
        }

        [Fact]
        public void Shape_Ignores_Position_But_Not_Geometry_Or_Text()
        {
            var d = new Vector2(5000, -700);
            string a = DimRegionRules.Shape(new Vector2(0, 0), new Vector2(900, 0), new Vector2(450, -700), 0, null, string.Empty, "A_Dim", "M-Dim_1.100");
            string moved = DimRegionRules.Shape(d, new Vector2(900, 0) + d, new Vector2(450, -700) + d, 0, null, string.Empty, "A_Dim", "M-Dim_1.100");
            string stretched = DimRegionRules.Shape(new Vector2(0, 0), new Vector2(900, 0), new Vector2(450, -1200), 0, null, string.Empty, "A_Dim", "M-Dim_1.100");
            string text = DimRegionRules.Shape(new Vector2(0, 0), new Vector2(900, 0), new Vector2(450, -700), 0, new Vector2(450, -300), string.Empty, "A_Dim", "M-Dim_1.100");
            string over = DimRegionRules.Shape(new Vector2(0, 0), new Vector2(900, 0), new Vector2(450, -700), 0, null, "900 (thông thủy)", "A_Dim", "M-Dim_1.100");
            string style = DimRegionRules.Shape(new Vector2(0, 0), new Vector2(900, 0), new Vector2(450, -700), 0, null, string.Empty, "A_Dim", "M-Dim_1.50");

            Assert.Equal(a, moved);
            Assert.NotEqual(a, stretched);
            Assert.NotEqual(a, text);
            Assert.NotEqual(a, over);
            Assert.NotEqual(a, style);
        }

        [Fact]
        public void Touched_Only_Following_Regions_With_A_Member_In_Scope()
        {
            var set = new DimRegionSet();
            set.Regions.Add(new DimRegion { Members = { 10, 11 } });
            set.Regions.Add(new DimRegion { Members = { 20 }, Own = true });
            set.Regions.Add(new DimRegion { Members = { 30 } });

            Assert.Equal(new[] { set.Regions[0].Id }, DimRegionRules.Touched(set, new List<long> { 11, 20, 99 }).Select(r => r.Id).ToArray());
            Assert.Empty(DimRegionRules.Touched(set, new List<long>()));
            Assert.Empty(DimRegionRules.Touched(null, new List<long> { 10 }));
        }

        [Fact]
        public void Adopt_Merges_Into_The_First_Sharing_Region()
        {
            var set = new DimRegionSet();
            var first = new DimRegion { Members = { 10, 11 } };
            var second = new DimRegion { Members = { 20 } };
            var other = new DimRegion { Members = { 30 } };
            set.Regions.AddRange(new[] { first, second, other });

            DimRegion target = DimRegionRules.Adopt(set, new long[] { 11, 20, 40 }, out List<DimRegion> absorbed);

            Assert.Same(first, target);
            Assert.Equal(new[] { second }, absorbed.ToArray());
            Assert.Equal(new long[] { 10, 11, 20, 40 }, target.Members.OrderBy(h => h).ToArray());

            DimRegion fresh = DimRegionRules.Adopt(set, new long[] { 50 }, out absorbed);
            Assert.Empty(absorbed);
            Assert.DoesNotContain(fresh, set.Regions);
            Assert.Equal(new long[] { 50 }, fresh.Members.ToArray());
        }

        [Fact]
        public void Owner_And_Describe()
        {
            var set = new DimRegionSet();
            var region = new DimRegion();
            region.Items.Add(new DimRegionItem { Key = "B1/0>200", Handle = 77 });
            set.Regions.Add(region);

            Assert.Same(region, DimRegionRules.Owner(set, 77));
            Assert.Null(DimRegionRules.Owner(set, 78));
            Assert.Equal("24 dim", DimRegionRules.Describe(24, 0));
            Assert.Equal("24 dim · 3 sửa tay", DimRegionRules.Describe(24, 3));
        }

        [Fact]
        public void ChangedDims_Lists_Dims_That_Differ_And_Bulk_Change_Needs_Most_Of_Them()
        {
            DimRegion region = Drawn(WantedBox(new Vector2(-100, -100)), out Dictionary<long, DimItemState> states);
            Assert.Empty(DimRegionRules.ChangedDims(region, states, Vector2.Zero, out int alive)); // chưa ai đụng
            Assert.Equal(6, alive);

            var shift = new Vector2(900, 0);
            var moved = states.ToDictionary(s => s.Key, s => new DimItemState(s.Value.Shape, s.Value.Anchor + shift));
            Assert.Empty(DimRegionRules.ChangedDims(region, moved, shift, out _)); // dời nguyên khối: dim đi theo = chưa đụng

            var turned = states.ToDictionary(s => s.Key, s => new DimItemState("xoay " + s.Value.Shape, s.Value.Anchor));
            Assert.Equal(6, DimRegionRules.ChangedDims(region, turned, Vector2.Zero, out _).Count);

            long kept = states.Keys.First();
            turned[kept] = states[kept]; // người dùng quét sót một dim
            HashSet<long> changed = DimRegionRules.ChangedDims(region, turned, Vector2.Zero, out alive);
            Assert.Equal(5, changed.Count);
            Assert.DoesNotContain(kept, changed);
            Assert.True(DimRegionRules.BulkChange(changed.Count, alive));

            turned.Remove(kept); // dim người dùng đã xóa không tính
            Assert.Equal(5, DimRegionRules.ChangedDims(region, turned, Vector2.Zero, out alive).Count);
            Assert.Equal(5, alive);

            Assert.True(DimRegionRules.BulkChange(3, 6));
            Assert.False(DimRegionRules.BulkChange(2, 6)); // sửa tay vài dim: không phải biến đổi cả cụm
            Assert.False(DimRegionRules.BulkChange(1, 1)); // một dim: không đủ để kết luận
        }

        [Fact]
        public void CommonTurn_Is_The_Shared_Rotation_Of_Every_Dim()
        {
            var region = new DimRegion { Angle = 0.2 };
            region.Items.Add(new DimRegionItem { Key = "B1/0>200", Handle = 1 });
            region.Items.Add(new DimRegionItem { Key = "T1/0>200", Handle = 2 });
            region.Items.Add(new DimRegionItem { Key = "L1/0>300", Handle = 3 });
            region.Items.Add(new DimRegionItem { Key = "R1/0>300", Handle = 4 });
            Dictionary<long, DimItemState> At(double turn, double lastExtra = 0) => new Dictionary<long, DimItemState>
            {
                [1] = new DimItemState("a", Vector2.Zero, 0.2 + turn),
                [2] = new DimItemState("b", Vector2.Zero, 0.2 + turn + (2 * Math.PI)),
                [3] = new DimItemState("c", Vector2.Zero, 0.2 + (Math.PI / 2) + turn),
                [4] = new DimItemState("d", Vector2.Zero, 0.2 + (Math.PI / 2) + turn + lastExtra),
            };

            Assert.Equal(0, DimRegionRules.CommonTurn(region, At(0)));
            Assert.Equal(Math.PI / 6, DimRegionRules.CommonTurn(region, At(Math.PI / 6)), 9);
            Assert.Equal(1.5 * Math.PI, DimRegionRules.CommonTurn(region, At(-Math.PI / 2)), 9); // xoay −90° ≠ xoay +90°
            Assert.Equal(0, DimRegionRules.CommonTurn(region, At(Math.PI / 6, 0.01))); // một dim lệch góc khác: không phải xoay cả cụm
            Assert.Equal(0, DimRegionRules.CommonTurn(region, At(Math.PI / 6, Math.PI))); // MIRROR: dim ngang / đứng lệch nhau 180°
            Assert.Equal(0, DimRegionRules.CommonTurn(region, new Dictionary<long, DimItemState> { [1] = new DimItemState("a", Vector2.Zero) })); // không biết góc
            Assert.Equal(Math.PI / 6, DimRegionRules.CommonTurn(region, At(Math.PI / 6, 0.01), new long[] { 1, 2, 3 }), 9); // chỉ xét các dim đã đổi (dim quét sót bỏ qua)
        }

        [Fact]
        public void Rebase_Adopts_Current_Dims_And_Moves_The_Origin_With_The_Box()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);
            region.OriginX = -100;
            region.OriginY = -100;
            region.MinX = -400; // một tường đã dời ra sau lần vẽ đầu: gốc khóa không còn trùng góc khung bao
            region.MinY = -100;
            region.MaxX = 6100;
            region.MaxY = 4100;
            var now = states.ToDictionary(s => s.Key, s => new DimItemState("xoay " + s.Value.Shape, s.Value.Anchor + new Vector2(50, 70), 1));
            Assert.True(DimRegionRules.SameSize(region, new Vector2(1000, 2000), new Vector2(7500, 6200)));
            Assert.False(DimRegionRules.SameSize(region, new Vector2(1000, 2000), new Vector2(7400, 6200)));

            DimRegionRules.Rebase(region, now, new Vector2(1000, 2000), new Vector2(7500, 6200));

            Assert.Equal(new Vector2(1300, 2000), region.Origin); // vẫn cách góc khung bao 300 như trước
            Assert.Equal(1000, region.MinX);
            Assert.Equal(6200, region.MaxY);
            Assert.All(region.Items, i => Assert.StartsWith("xoay ", i.Shape));
            Assert.Empty(DimRegionRules.ChangedDims(region, now, Vector2.Zero, out _));

            // Cụm xoay nguyên khối: trong khung mới mọi đoạn đo còn nguyên khóa → giữ hết, không vẽ lại.
            DimPlan plan = DimRegionRules.Reconcile(region, WantedBox(new Vector2(-100, -100)), now, Vector2.Zero);
            Assert.False(plan.Changes);
            Assert.Equal(0, plan.Hand);
            Assert.Equal(wanted.Count, plan.Keep.Count);
        }

        [Fact]
        public void Rebase_Redraws_Dims_Left_Behind_By_A_Bulk_Change()
        {
            List<DimWanted> wanted = WantedBox(new Vector2(-100, -100));
            DimRegion region = Drawn(wanted, out Dictionary<long, DimItemState> states);
            region.OriginX = -100;
            region.OriginY = -100;
            region.MinX = -100;
            region.MinY = -100;
            region.MaxX = 6100;
            region.MaxY = 4100;
            long behind = states.Keys.First(); // người dùng quét sót dim này khi xoay cả hình
            var now = states.ToDictionary(s => s.Key, s => s.Key == behind ? s.Value : new DimItemState("xoay " + s.Value.Shape, s.Value.Anchor + new Vector2(50, 70), 1));
            HashSet<long> changed = DimRegionRules.ChangedDims(region, now, Vector2.Zero, out _);

            DimRegionRules.Rebase(region, now, new Vector2(1000, 2000), new Vector2(7200, 6200), changed);
            DimPlan plan = DimRegionRules.Reconcile(region, wanted, now, Vector2.Zero);

            Assert.Equal(new[] { behind }, plan.Erase.ToArray()); // dim đứng lại chỗ cũ: tool xóa…
            Assert.Equal(region.Items.First(i => i.Handle == behind).Key, Assert.Single(plan.Create).Key); // …và vẽ lại ở chỗ mới
            Assert.Equal(wanted.Count - 1, plan.Keep.Count);
            Assert.Equal(0, plan.Hand);
        }

        [Fact]
        public void Region_Set_Round_Trips_Through_The_Envelope()
        {
            var set = new DimRegionSet();
            var region = new DimRegion { Sides = "BL", Angle = 0.25, Own = true, OriginX = -100, OriginY = -100, MinX = -100, MinY = -100, MaxX = 6100, MaxY = 4100 };
            region.Members.AddRange(new long[] { 10, 11 });
            region.Items.Add(new DimRegionItem { Key = "B1/0>200", Handle = 77, Sig = "sig", Shape = "shape", AnchorX = 1, AnchorY = 2 });
            region.Removed.Add("B1/200>2650");
            set.Regions.Add(region);

            DimRegionSet back = DimRegionRules.Serializer.Unwrap(DimRegionRules.Serializer.Wrap(set));

            DimRegion read = Assert.Single(back.Regions);
            Assert.Equal(region.Id, read.Id);
            Assert.Equal("BL", read.Sides);
            Assert.True(read.Own);
            Assert.False(read.Follows);
            Assert.Equal(new long[] { 10, 11 }, read.Members.ToArray());
            Assert.Equal("shape", Assert.Single(read.Items).Shape);
            Assert.Equal(new Vector2(1, 2), read.Items[0].Anchor);
            Assert.Equal(new[] { "B1/200>2650" }, read.Removed.ToArray());
            Assert.Equal(6100, read.MaxX);
        }
    }
}
