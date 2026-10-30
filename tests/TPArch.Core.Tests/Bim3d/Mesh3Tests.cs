using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Bim3d;
using TPArch.Core.Geometry;
using Xunit;

namespace TPArch.Core.Tests.Bim3d
{
    /// <summary>Lưới tam giác + tam giác hóa + hộp cắt (chặng M1 / M3).</summary>
    public class Mesh3Tests
    {
        private static List<Vector2> Rect(double w, double h) =>
            new List<Vector2> { new Vector2(0, 0), new Vector2(w, 0), new Vector2(w, h), new Vector2(0, h) };

        [Fact]
        public void Box_Prism_Has_Twelve_Triangles_And_Exact_Volume()
        {
            var mesh = new Mesh3();
            mesh.AddPrism(Rect(1000, 2000), 0, 3000);

            Assert.Equal(12, mesh.TriangleCount);
            Assert.Equal(6e9, mesh.Volume(), 0);
            Box3 bounds = mesh.Bounds();
            Assert.Equal(3000, bounds.Max.Z, 6);
            Assert.Equal(2000, bounds.Max.Y, 6);
        }

        [Fact]
        public void Clockwise_Footprint_Still_Gives_Positive_Volume()
        {
            var mesh = new Mesh3();
            List<Vector2> cw = Rect(1000, 1000);
            cw.Reverse();
            mesh.AddPrism(cw, 100, 600);

            Assert.Equal(5e8, mesh.Volume(), 0);
        }

        [Fact]
        public void Concave_Polygon_Triangulates_To_Its_Area()
        {
            var l = new List<Vector2>
            {
                new Vector2(0, 0), new Vector2(4000, 0), new Vector2(4000, 1000), new Vector2(1000, 1000), new Vector2(1000, 3000), new Vector2(0, 3000),
            };
            List<int> triangles = Triangulator.Triangulate(l);
            double area = 0;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                area += Polyline2.SignedArea(new[] { l[triangles[i]], l[triangles[i + 1]], l[triangles[i + 2]] });
            }

            Assert.Equal(4, triangles.Count / 3);
            Assert.Equal(6e6, area, 3);

            var mesh = new Mesh3();
            mesh.AddPrism(l, 0, 100);
            Assert.Equal(6e8, mesh.Volume(), 0);
        }

        [Fact]
        public void Collinear_Points_Still_Cover_The_Area()
        {
            var poly = new List<Vector2> { new Vector2(0, 0), new Vector2(500, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) };
            List<int> triangles = Triangulator.Triangulate(poly);
            double area = 0;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                area += Polyline2.SignedArea(new[] { poly[triangles[i]], poly[triangles[i + 1]], poly[triangles[i + 2]] });
            }

            Assert.InRange(triangles.Count / 3, 2, 3);
            Assert.Equal(1e6, area, 3);
        }

        [Fact]
        public void Section_Box_Keeps_Only_Inside_Part()
        {
            var mesh = new Mesh3();
            mesh.AddPrism(Rect(2000, 1000), 0, 1000);
            var box = new SectionBox { Enabled = true, MinX = -10, MinY = -10, MinZ = -10, MaxX = 1000, MaxY = 2000, MaxZ = 2000 };

            Mesh3 clipped = box.Clip(mesh);

            Assert.Equal(1000, clipped.Bounds().Max.X, 6);
            Assert.True(clipped.TriangleCount > 0);
            Assert.Empty(new SectionBox { Enabled = true, MinX = 5000, MaxX = 6000, MinY = 0, MaxY = 1, MinZ = 0, MaxZ = 1 }.Clip(mesh).Positions);
            Assert.Same(mesh, new SectionBox().Clip(mesh));
        }

        [Fact]
        public void Camera_Fit_Looks_At_Box_Center()
        {
            var box = new Box3(new Point3(0, 0, 0), new Point3(10000, 8000, 6000));
            Bim3dCamera camera = Bim3dCamera.Fit(box, -Math.PI / 4, Math.PI / 6);

            Assert.Equal(5000, camera.TargetX, 6);
            Assert.True(camera.Distance > box.Size.Length / 2);
            Assert.True(camera.Eye.Z > camera.Target.Z);
            Assert.Equal(1, camera.Direction.Length, 6);
        }
    }
}
