using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Xoay, lật, phóng cả bộ trục cos: chữ cos giữ nguyên, bộ vẫn là một bộ (AGENTS mục 37).</summary>
    public class LevelFramesTests
    {
        private static readonly double[] Cos = { 0, 3300, 6600 };

        private static Segment2 At(double cos) => new Segment2(new Vector2(0, cos), new Vector2(6000, cos));

        private static Segment2 Mapped(PlanarMap map, Segment2 line) => new Segment2(map.Apply(line.Start), map.Apply(line.End));

        private static PlanarMap Scale(double factor, double x = 0, double y = 0) => new PlanarMap(new Vector2(x, y), new Vector2(x, y), 0, factor);

        private static PlanarMap Turn(double degrees) => new PlanarMap(new Vector2(500, 700), new Vector2(500, 700), degrees * Math.PI / 180);

        /// <summary>Lật qua đường đứng x = 8000 / đường ngang y = 1000.</summary>
        private static readonly PlanarMap FlipAside = new PlanarMap(new Vector2(8000, 0), new Vector2(8000, 0), Math.PI, 1, true);

        private static readonly PlanarMap FlipOver = new PlanarMap(new Vector2(0, 1000), new Vector2(0, 1000), 0, 1, true);

        private static List<(LevelAxis Axis, Segment2 Line)> Apply(PlanarMap map)
        {
            List<(Segment2, Segment2)> edits = Cos.Select(c => (At(c), Mapped(map, At(c)))).ToList();
            LevelCluster cluster = Assert.Single(LevelFrames.Clusters(edits));
            Assert.Equal(new[] { 0, 1, 2 }, cluster.Lines);
            return Cos.Select((c, i) =>
            {
                var axis = new LevelAxis { Id = "a" + i, Cos = c };
                LevelFrames.Carry(axis, cluster.Map!);
                return (axis, edits[i].Item2);
            }).ToList();
        }

        private static List<int> SetOf(List<(LevelAxis Axis, Segment2 Line)> all, int index) =>
            LevelSets.Members(all.Select(a => LevelSets.Line(a.Line, a.Axis.Cos, all[index].Axis.Frame, a.Axis.PerCos)).ToList(), index, 2000);

        public static IEnumerable<object[]> Maps => new[]
        {
            new object[] { Scale(1.5, 3000, 100) }, new object[] { Scale(0.2) }, new object[] { Turn(30) }, new object[] { Turn(90) }, new object[] { Turn(180) },
            new object[] { FlipAside }, new object[] { FlipOver }, new object[] { new PlanarMap(new Vector2(0, 0), new Vector2(9000, -400), 0) },
        };

        [Theory]
        [MemberData(nameof(Maps))]
        public void The_Set_Stays_One_Set_Whatever_The_User_Does_To_All_Of_It(PlanarMap map)
        {
            List<(LevelAxis Axis, Segment2 Line)> now = Apply(map);

            Assert.Equal(Cos, now.Select(a => a.Axis.Cos)); // chữ cos không đổi
            foreach (int i in new[] { 0, 1, 2 })
            {
                Assert.Equal(new[] { 0, 1, 2 }, SetOf(now, i));
            }
        }

        [Theory]
        [MemberData(nameof(Maps))]
        public void One_Level_Copied_Up_In_That_Set_Gets_The_Right_Cos(PlanarMap map)
        {
            List<(LevelAxis Axis, Segment2 Line)> now = Apply(map);
            Segment2 next = Mapped(map, At(9900)); // chỗ của cos +9.900 trên hình đã sửa

            Assert.Equal(3300, LevelSets.CopyShift(now[2].Line, next, now[2].Axis.Up, now[2].Axis.PerCos));
            LevelLine host = LevelSets.Line(now[0].Line, now[0].Axis, now[0].Axis.Cos);
            Assert.Equal(9900, LevelSets.CosAt(host, LevelSets.Line(next, now[0].Axis, 0).Y));
        }

        [Fact]
        public void Scaled_Set_Dims_Show_Real_Heights()
        {
            List<(LevelAxis Axis, Segment2 Line)> now = Apply(Scale(1.5));
            List<LevelAxisEnds> ends = now.Select(a => new LevelAxisEnds(a.Axis.Id, a.Line, false, false)).ToList();

            List<TempDim> dims = LevelAxisDims.For(ends, "a1", now[1].Axis.Up, now[1].Axis.PerCos);

            Assert.Equal(new[] { 3300.0, 3300 }, dims.Select(d => Math.Round(d.Value, 6)));
            Assert.Equal(4950, dims[0].From.DistanceTo(dims[0].To), 6);
            Assert.Equal(3600, LevelAxisDims.NewCos(3300, dims[0], 3600)!.Value, 6);
        }

        [Fact]
        public void Scaling_Back_Or_Flipping_Twice_Leaves_No_Trace()
        {
            var axis = new LevelAxis { Id = "a", Cos = 3300 };

            Assert.True(LevelFrames.Carry(axis, Scale(1.5)));
            Assert.True(LevelFrames.Carry(axis, FlipOver));
            Assert.True(LevelFrames.Carry(axis, FlipOver));
            Assert.True(LevelFrames.Carry(axis, Scale(1 / 1.5)));

            Assert.Equal(0, axis.Turn);
            Assert.Equal(0, axis.HeightScale);
            Assert.False(LevelFrames.Carry(axis, new PlanarMap(Vector2.Zero, new Vector2(100, 200), 0))); // dời thường
            Assert.False(LevelFrames.Carry(axis, FlipAside)); // lật ngang: "lên" vẫn là lên
        }

        [Fact]
        public void Dragging_All_Right_Ends_Or_Editing_One_Line_Is_Not_A_Reshape()
        {
            List<LevelCluster> stretched = LevelFrames.Clusters(Cos.Select(c => (At(c), new Segment2(new Vector2(0, c), new Vector2(8000, c)))).ToList());
            Assert.Equal(3, stretched.Count);
            Assert.All(stretched, c => Assert.Null(c.Map));

            LevelCluster alone = Assert.Single(LevelFrames.Clusters(new[] { (At(3300), Mapped(Scale(1.5), At(3300))) }));
            Assert.Null(alone.Map); // một nét: có thể chỉ kéo dài, có thể chỉ muốn ký hiệu to lên
            Assert.False(alone.Reshaped);

            // Hai nét cùng cao, hai cột: cũng không biết chắc.
            var beside = new Segment2(new Vector2(20000, 3300), new Vector2(26000, 3300));
            Assert.Null(Assert.Single(LevelFrames.Clusters(new[] { (At(3300), Mapped(Turn(180), At(3300))), (beside, Mapped(Turn(180), beside)) })).Map);
            Assert.Empty(LevelFrames.Clusters(new List<(Segment2, Segment2)>()));
        }

        [Fact]
        public void Copying_To_Several_Places_Makes_One_Cluster_Per_Place()
        {
            var first = new PlanarMap(Vector2.Zero, new Vector2(20000, 0), 0);
            var second = new PlanarMap(Vector2.Zero, new Vector2(20000, 500), 0, 2);
            var edits = new List<(Segment2, Segment2)>();
            foreach (double c in Cos)
            {
                edits.Add((At(c), Mapped(first, At(c))));
                edits.Add((At(c), Mapped(second, At(c))));
            }

            List<LevelCluster> clusters = LevelFrames.Clusters(edits);

            Assert.Equal(2, clusters.Count);
            Assert.Equal(new[] { 0, 2, 4 }, clusters[0].Lines);
            Assert.False(clusters[0].Reshaped);
            Assert.Equal(new[] { 1, 3, 5 }, clusters[1].Lines);
            Assert.True(clusters[1].Reshaped);
            Assert.Equal(2, clusters[1].Map!.Factor, 9);
        }

        [Fact]
        public void Frame_Is_Saved_And_Old_Drawings_Read_As_Drawn_To_Size()
        {
            var axis = new LevelAxis { Id = "a", Cos = 3300 };
            Assert.Equal(1, axis.PerCos);
            LevelFrames.Carry(axis, Scale(1.5));
            LevelFrames.Carry(axis, Turn(30));

            LevelAxis back = LevelAxisRules.Serializer.Unwrap(LevelAxisRules.Serializer.Wrap(axis));

            Assert.Equal(1.5, back.PerCos, 9);
            Assert.Equal(Math.PI / 6, back.Turn, 9);
            Assert.Equal(Math.PI / 6, back.Frame, 9);
            Assert.Equal(0, back.Angle);
        }
    }
}
