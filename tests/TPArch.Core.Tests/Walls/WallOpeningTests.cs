using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using Xunit;
using static TPArch.Core.Tests.Walls.WallTestData;

namespace TPArch.Core.Tests.Walls
{
    /// <summary>Ca kiểm thử trong docs/specs/walls/opening.md.</summary>
    public class WallOpeningTests
    {
        private static Wall StraightWithFinish(WallFinish left, WallFinish right)
        {
            var template = new WallTemplate
            {
                Thickness = 200,
                Justification = WallJustification.Center,
                ManualHeight = true,
                ManualHeightValue = 3600,
                Finishes = new WallFinishes { Left = left, Right = right, Top = WallFinish.None(), Bottom = WallFinish.None() },
            };
            return template.CreateWall(new[] { P(0, 0), P(4500, 0) }, false, NewSettings());
        }

        private static WallOpening Door(double station, double width = 1200, double height = 2100, double sill = 0) =>
            new OpeningTemplate { DoorTypeId = "door", Width = width, Height = height, SillHeight = sill }
                .CreateOpening(station, OpeningHinge.Start, OpeningSwing.Left);

        [Fact]
        public void Masonry_Subtracts_Opening()
        {
            Wall wall = Straight(4500, 200, WallJustification.Center, 3600);
            wall.Openings.Add(Door(2250));

            WallQuantities q = WallQuantities.Compute(wall);

            Assert.Equal(2.736, WallQuantities.ToCubicMeters(q.MasonryVolume), 6);
            Assert.Equal(0, q.RevealFinishArea, 6); // không trát → không tính cạnh cửa
        }

        [Fact]
        public void Finish_Subtracts_Opening_And_Adds_Reveal()
        {
            Wall wall = StraightWithFinish(new WallFinish(FinishType.Inner, 15, true, 0), WallFinish.None());
            wall.Openings.Add(Door(2250));

            WallQuantities q = WallQuantities.Compute(wall);

            Assert.Equal(16.2 - 2.52, WallQuantities.ToSquareMeters(q.LeftFinishArea), 6);
            Assert.Equal(1.32, WallQuantities.ToSquareMeters(q.RevealFinishArea), 6);
        }

        [Fact]
        public void Window_Deducts_Only_Part_Inside_Finish_Band()
        {
            Wall wall = StraightWithFinish(WallFinish.None(), new WallFinish(FinishType.Outer, 15, false, 2000));
            wall.Openings.Add(Door(2250, 1200, 1400, 900));

            WallQuantities q = WallQuantities.Compute(wall);

            Assert.Equal((4500.0 * 2000) - (1200.0 * 1100), q.RightFinishArea, 3);
        }

        [Fact]
        public void Opening_Cuts_Edges_Hatch_And_Adds_Jambs()
        {
            Wall wall = Straight(4500, 200, WallJustification.Center, 3600);
            wall.Openings.Add(Door(2250));

            WallShape shape = WallGeometry.Compute(wall, _ => DoorSymbol.Door1);

            Assert.Equal(2, shape.LeftEdgePieces.Count);
            Assert.Equal(2, shape.RightEdgePieces.Count);
            Assert.Equal(2, shape.Jambs.Count);
            Assert.Equal(2, shape.HatchRegions.Count);
            Assert.Equal((4500.0 - 1200.0) * 200.0, shape.PlanArea, 3);

            // Mép trái đoạn 1 kết thúc đúng tại má cửa: x = 2250 − 600, y = +100.
            IReadOnlyList<Vector2> first = shape.LeftEdgePieces[0].Points;
            Assert.Equal(1650, first[first.Count - 1].X, 6);
            Assert.Equal(100, first[first.Count - 1].Y, 6);
        }

        [Fact]
        public void Door1_Has_Leaf_And_Quarter_Arc()
        {
            Wall wall = Straight(4500, 200, WallJustification.Center, 3600);
            wall.Openings.Add(Door(2250, 900));

            OpeningSymbol symbol = WallGeometry.Compute(wall, _ => DoorSymbol.Door1).Symbols.Single();

            Assert.Single(symbol.Lines);
            ArcData arc = symbol.Arcs.Single();
            Assert.Equal(900, arc.Radius, 6);
            Assert.Equal(Math.PI / 2, Math.Abs(arc.EndAngle - arc.StartAngle), 6);
            // Bản lề ở mép phía điểm đầu, mặt trái: (1800, 100).
            Assert.Equal(1800, arc.Center.X, 6);
            Assert.Equal(100, arc.Center.Y, 6);
        }

        [Fact]
        public void Closed_Wall_With_Opening_Has_One_Piece()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 3000), P(0, 3000) }, true, NewSettings());
            wall.Openings.Add(Door(2000, 1000));

            WallShape shape = WallGeometry.Compute(wall);

            Assert.Single(shape.LeftEdgePieces);
            Assert.Single(shape.HatchRegions);
            double ring = (4200.0 * 3200.0) - (3800.0 * 2800.0);
            Assert.Equal(ring - (1000.0 * 200.0), shape.PlanArea, 3);
        }

        [Fact]
        public void Opening_Too_Close_To_Corner_Is_Invalid()
        {
            var template = new WallTemplate { Thickness = 200, Justification = WallJustification.Center, Finishes = new WallFinishes() };
            Wall wall = template.CreateWall(new[] { P(0, 0), P(4000, 0), P(4000, 3000) }, false, NewSettings());
            wall.Openings.Add(Door(3850, 200));

            Assert.NotEmpty(WallValidator.Validate(wall));
        }

        [Fact]
        public void Overlapping_Openings_Are_Invalid()
        {
            Wall wall = Straight(4500, 200, WallJustification.Center, 3600);
            wall.Openings.Add(Door(1500, 1000));
            wall.Openings.Add(Door(2200, 1000));

            Assert.Contains(WallValidator.Validate(wall), e => e.Contains("chồng"));
        }

        [Fact]
        public void Frame_Projects_Point_To_Station_And_Side()
        {
            var frame = new WallPathFrame(new[] { P(0, 0), P(4000, 0), P(4000, 3000) }, false);

            double station = frame.Project(P(1000, 300), out double side);
            Assert.Equal(1000, station, 6);
            Assert.True(side > 0);

            station = frame.Project(P(4300, 1000), out side);
            Assert.Equal(5000, station, 6);
            Assert.True(side < 0);
        }

        [Fact]
        public void Placement_Modes_Give_Center_Station()
        {
            Assert.Equal(1000, OpeningPlacement.CenterStation(OpeningPlacement.Center, 1000, 900), 9);
            Assert.Equal(1450, OpeningPlacement.CenterStation(OpeningPlacement.Start, 1000, 900), 9);
            Assert.Equal(550, OpeningPlacement.CenterStation(OpeningPlacement.End, 1000, 900), 9);
        }

        [Fact]
        public void Old_Door_Type_Without_Symbol_Is_Guessed()
        {
            DoorTypeDefinition window = TPArch.Core.Persistence.JsonCodec.Deserialize<DoorTypeDefinition>(
                "{\"id\":\"window\",\"name\":\"Cửa sổ\",\"code\":\"W\"}");

            Assert.Equal(DoorSymbol.Window, window.Symbol);
        }
    }
}
