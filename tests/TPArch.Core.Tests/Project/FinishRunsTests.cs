using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class FinishRunsTests
    {
        // Phòng 4000 × 3000 (CCW); cửa đi trên cạnh dưới x 1000…1900, cửa sổ trên cạnh trên x 1500…2700.
        private static readonly List<Vector2> Room = new List<Vector2> { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 3000), new Vector2(0, 3000) };

        private static RoomOpening Door() => new RoomOpening { A = new Vector2(1000, -100), B = new Vector2(1900, -100), Sill = 0 };

        private static RoomOpening Window() => new RoomOpening { A = new Vector2(1500, 3100), B = new Vector2(2700, 3100), Sill = 900 };

        [Fact]
        public void Default_Runs_Go_Round_Cut_At_Doors_Not_Windows()
        {
            List<(int Edge, double T0, double T1)> covered = FinishRuns.Covered(Room, null, new[] { Door(), Window() });

            Assert.Equal(5, covered.Count); // cạnh dưới tách 2, ba cạnh còn lại đủ (cửa sổ không cắt)
            Assert.Contains(covered, c => c.Edge == 0 && Math.Abs(c.T1 - 0.25) < 1e-9);
            Assert.Contains(covered, c => c.Edge == 0 && Math.Abs(c.T0 - 0.475) < 1e-9);
            Assert.Contains(covered, c => c.Edge == 2 && c.T0 == 0 && c.T1 == 1);
        }

        [Fact]
        public void Polylines_Join_Corners_And_Close_Without_Doors()
        {
            var loop = FinishRuns.Polylines(Room, FinishRuns.Covered(Room, null, null), null, 10);
            (List<Vector2> points, bool closed) = Assert.Single(loop);
            Assert.True(closed);
            Assert.Equal(4, points.Count);
            Assert.Contains(points, p => p.DistanceTo(new Vector2(10, 10)) < 1e-6);
            Assert.Contains(points, p => p.DistanceTo(new Vector2(3990, 2990)) < 1e-6);

            var open = FinishRuns.Polylines(Room, FinishRuns.Covered(Room, null, new[] { Door() }), i => 15, 10);
            (List<Vector2> path, bool isClosed) = Assert.Single(open);
            Assert.False(isClosed);
            Assert.Equal(6, path.Count); // sau cửa → 4 góc → trước cửa: một polyline liền
            Assert.True(path[0].DistanceTo(new Vector2(1900, 25)) < 1e-6); // lệch vào trong = vữa 15 + 10
            Assert.True(path[path.Count - 1].DistanceTo(new Vector2(1000, 25)) < 1e-6);
        }

        [Fact]
        public void FromLines_Projects_User_Lines_Onto_Near_Edges()
        {
            // Người dùng cắt len cạnh dưới còn 0…2000 (BREAK), vẽ tay một nét dọc cạnh trên, một nét xa tường bị bỏ qua.
            var lines = new List<IReadOnlyList<Vector2>>
            {
                new[] { new Vector2(0, 10), new Vector2(2000, 10) },
                new[] { new Vector2(4000, 2985), new Vector2(0, 2985) },
                new[] { new Vector2(500, 1500), new Vector2(3500, 1500) },
            };

            List<RoomRun> runs = FinishRuns.FromLines(Room, lines, null, 10);

            Assert.Equal(2, runs.Count);
            List<(int Edge, double T0, double T1)> covered = FinishRuns.Covered(Room, runs, new[] { Door() });
            Assert.Contains(covered, c => c.Edge == 0 && c.T0 == 0 && Math.Abs(c.T1 - 0.25) < 1e-9); // cửa đi vẫn cắt
            Assert.Contains(covered, c => c.Edge == 0 && Math.Abs(c.T0 - 0.475) < 1e-9 && Math.Abs(c.T1 - 0.5) < 1e-9);
            Assert.DoesNotContain(covered, c => c.Edge == 1 || c.Edge == 3);
            Assert.True(FinishRuns.SameCover(Room, runs, runs.Select(r => r.Map(p => p)).ToList(), null));
            Assert.False(FinishRuns.SameCover(Room, runs, null, null));
        }

        [Fact]
        public void Drawn_Polylines_Read_Back_Unchanged()
        {
            // Vẽ nét len (lệch vào trong vữa 15 + 10, góc nối liền, cắt ở cửa đi) rồi đọc lại → cùng phần phủ: đồng bộ không tự đổi len khi người dùng chưa sửa.
            var doors = new[] { Door() };
            var lines = FinishRuns.Polylines(Room, FinishRuns.Covered(Room, null, doors), i => 15, 10)
                .Select(p => p.Closed ? (IReadOnlyList<Vector2>)p.Points.Concat(new[] { p.Points[0] }).ToList() : p.Points).ToList();

            List<RoomRun> runs = FinishRuns.FromLines(Room, lines, i => 15, 10);

            Assert.True(FinishRuns.SameCover(Room, runs, null, doors));
        }

        [Fact]
        public void Seen_Stations_Only_On_Face_Toward_Viewer()
        {
            // Đường cắt ngang y = 1500 nhìn lên (+y): thấy cạnh trên; len cạnh trên chỉ 0…1000 → trạm 0…1000.
            var runs = new List<RoomRun> { new RoomRun(new Vector2(0, 3000), new Vector2(1000, 3000)), new RoomRun(new Vector2(0, 0), new Vector2(4000, 0)) };
            List<(double S0, double S1)> seen = FinishRuns.SeenStations(Room, FinishRuns.Covered(Room, runs, null), new Vector2(0, 1500), new Vector2(1, 0), new Vector2(0, 1));

            (double s0, double s1) = Assert.Single(seen);
            Assert.Equal(0, s0, 6);
            Assert.Equal(1000, s1, 6);
        }
    }
}
