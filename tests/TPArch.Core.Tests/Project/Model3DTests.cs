using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Mô hình 3D (R5c, spec docs/specs/project/model-3d.md).</summary>
    public class Model3DTests
    {
        private static Wall MakeWall(params WallOpening[] openings)
        {
            Wall wall = Wall.CreateNew();
            wall.Path = new List<WallVertex> { new WallVertex(0, 0), new WallVertex(6000, 0) };
            wall.Thickness = 200;
            wall.Justification = WallJustification.Center;
            wall.BaseElevation = 3600;
            wall.Height = 3000;
            wall.Openings.AddRange(openings);
            return wall;
        }

        private static WallOpening Opening(double station, double width, double sill, double height)
        {
            WallOpening opening = WallOpening.CreateNew();
            opening.Station = station;
            opening.Width = width;
            opening.SillHeight = sill;
            opening.Height = height;
            return opening;
        }

        private static List<Prism> Prisms(Wall wall) => SectionSolids.FromWall(wall).SelectMany(Model3dRules.Prisms).ToList();

        [Fact]
        public void Plain_Wall_Is_One_Prism_At_Its_Elevation()
        {
            Prism prism = Assert.Single(Prisms(MakeWall()));

            Assert.Equal(3600, prism.Bottom, 6);
            Assert.Equal(6600, prism.Top, 6);
            Assert.Equal(3.6, prism.Volume / 1e9, 6);
        }

        [Fact]
        public void Window_Splits_Wall_Into_Pieces_Below_Sill_And_Above_Head()
        {
            List<Prism> prisms = Prisms(MakeWall(Opening(3000, 1200, 900, 1500)));

            Assert.Equal(4, prisms.Count);
            Prism below = Assert.Single(prisms, p => Math.Abs(p.Bottom - 3600) < 1e-6 && Math.Abs(p.Top - 4500) < 1e-6);
            Assert.Equal(2400, below.Footprint.Min(v => v.X), 6);
            Assert.Equal(3600, below.Footprint.Max(v => v.X), 6);
            Assert.Single(prisms, p => Math.Abs(p.Bottom - 6000) < 1e-6 && Math.Abs(p.Top - 6600) < 1e-6);
            Assert.Equal(3.6 - (1.2 * 0.2 * 1.5), Model3dRules.VolumeByKind(prisms)[SolidKinds.Wall], 6);
        }

        [Fact]
        public void Door_Leaves_Only_Head_Piece()
        {
            List<Prism> prisms = Prisms(MakeWall(Opening(1000, 900, 0, 2100)));

            Assert.Equal(3, prisms.Count);
            Assert.Single(prisms, p => Math.Abs(p.Bottom - 5700) < 1e-6 && Math.Abs(p.Top - 6600) < 1e-6);
            Assert.Equal(3.6 - (0.9 * 0.2 * 2.1), prisms.Sum(p => p.Volume) / 1e9, 6);
        }

        [Fact]
        public void Clip_Band_Cuts_A_Slanted_Quad()
        {
            var quad = new[] { new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4200, 200), new Vector2(-200, 200) };

            List<Vector2> band = Model3dRules.ClipBand(quad, Vector2.Zero, Vector2.UnitX, 1000, 2000);

            Assert.Equal(4, band.Count);
            Assert.Equal(200000, Math.Abs(Polyline2.SignedArea(band)), 3);
        }

        [Fact]
        public void Columns_Beams_Slabs_Become_Single_Prisms()
        {
            var beam = new Beam { X = 0, Y = 0, Angle = 0, Length = 5000, Width = 220, Depth = 400, TopElevation = 3600 };
            Prism prism = Assert.Single(Model3dRules.Prisms(SectionSolids.FromBeam(beam)));

            Assert.Equal(3200, prism.Bottom, 6);
            Assert.Equal(5000 * 220 * 400 / 1e9, prism.Volume / 1e9, 6);
            Assert.Equal(string.Empty, ViewCategories.ForDataType(Model3dStorage.DataType));
        }
    }
}
