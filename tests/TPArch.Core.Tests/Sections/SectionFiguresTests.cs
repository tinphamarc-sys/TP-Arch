using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Figures;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Sections
{
    public class SectionFiguresTests
    {
        private static SectionPart Part(string kind, double width, double height, string view = DrawViews.Section, bool along = false) =>
            new SectionPart { Kind = kind, Width = width, Height = height, View = view, Along = along };

        public static TheoryData<string, string, bool> Every()
        {
            var data = new TheoryData<string, string, bool>();
            foreach (string kind in new[] { SolidKinds.Wall, SolidKinds.Column, SolidKinds.Beam, SolidKinds.Slab })
            {
                foreach (string view in new[] { DrawViews.Section, DrawViews.Elevation })
                {
                    data.Add(kind, view, false);
                    data.Add(kind, view, true);
                }
            }

            return data;
        }

        /// <summary>Hình nào cũng có đúng một mảng chính, số không trùng mã, và không số nào nằm đè lên mảng chính.</summary>
        [Theory]
        [MemberData(nameof(Every))]
        public void Numbers_Sit_Outside_The_Part(string kind, string view, bool along)
        {
            foreach (double width in new[] { 60d, 220d, 900d })
            {
                Figure figure = SectionFigures.Of(Part(kind, width, 500, view, along), "ANSI31", 0);
                FigureShape main = Assert.Single(figure.Shapes, s => s.Tone == FigureTone.Main);
                Assert.Equal("ANSI31", main.Hatch);
                Assert.NotEmpty(figure.Numbers);
                Assert.Equal(figure.Numbers.Count, figure.Numbers.Select(n => n.Key).Distinct().Count());
                double x0 = main.Points.Min(p => p.X), x1 = main.Points.Max(p => p.X), y0 = main.Points.Min(p => p.Y), y1 = main.Points.Max(p => p.Y);
                Assert.All(figure.Numbers, n => Assert.False(n.Center.X > x0 && n.Center.X < x1 && n.Center.Y > y0 && n.Center.Y < y1, n.Key));
            }
        }

        /// <summary>Cửa, hốc: mặt cắt nói cao, cao đáy, lanh tô (hốc thêm sâu); mặt đứng nói rộng, cao, cao đáy. Không số nào đè lên ô.</summary>
        [Theory]
        [InlineData(SectionHoleKinds.Opening, DrawViews.Section, DoorSymbol.Window, 900, "height sill lintel.top lintel.bottom")]
        [InlineData(SectionHoleKinds.Opening, DrawViews.Section, DoorSymbol.Door1, 0, "height sill lintel.top")]
        [InlineData(SectionHoleKinds.Opening, DrawViews.Elevation, DoorSymbol.Door1, 0, "width height sill")]
        [InlineData(SectionHoleKinds.Niche, DrawViews.Section, "", 900, "height sill depth lintel.top lintel.bottom")]
        [InlineData(SectionHoleKinds.Niche, DrawViews.Elevation, "", 900, "width height sill")]
        public void Holes_Offer_The_Numbers_Seen_In_That_View(string kind, string view, string symbol, double sill, string keys)
        {
            foreach (double width in new[] { 300d, 1200d, 4000d })
            {
                SectionPart part = Part(kind, width, 1400, view);
                part.Hole = new SectionHole { Symbol = symbol, Sill = sill, Depth = 100, LintelTop = 100 };
                Figure figure = SectionFigures.Of(part, string.Empty, 0);
                FigureShape main = Assert.Single(figure.Shapes, s => s.Tone == FigureTone.Main);
                Assert.Equal(keys.Split(' ').OrderBy(k => k), figure.Numbers.Select(n => n.Key).OrderBy(k => k));
                Assert.Equal(sill, figure.Numbers.Single(n => n.Key == SectionFigures.Sill).Value);
                double x0 = main.Points.Min(p => p.X), x1 = main.Points.Max(p => p.X), y0 = main.Points.Min(p => p.Y), y1 = main.Points.Max(p => p.Y);
                Assert.All(figure.Numbers, n => Assert.False(n.Center.X > x0 && n.Center.X < x1 && n.Center.Y > y0 && n.Center.Y < y1, n.Key));
            }
        }

        /// <summary>Đổi phía hốc: hình quay theo, số vẫn đủ và không đè nhau.</summary>
        [Fact]
        public void Niche_Opens_On_The_Face_It_Has_On_The_Drawing()
        {
            SectionPart part = Part(SectionHoleKinds.Niche, 600, 600);
            part.Hole = new SectionHole { Sill = 900, Depth = 100, LintelTop = 100 };
            Figure right = SectionFigures.Of(part, string.Empty, 0), left = SectionFigures.Of(part, string.Empty, 0, mouthLeft: true);
            List<Vector2> Main(Figure figure) => figure.Shapes.Single(s => s.Tone == FigureTone.Main).Points.OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
            Assert.True(Main(right).Max(p => p.X) > 0 && Main(left).Min(p => p.X) < 0);
            Assert.Equal(Main(right).Max(p => p.X), -Main(left).Min(p => p.X), 6);
            Assert.Equal(right.Numbers.Select(n => n.Key), left.Numbers.Select(n => n.Key));
        }

        [Fact]
        public void Beam_Shows_Width_And_Height_From_The_Slab_Top()
        {
            Figure figure = SectionFigures.Of(Part(SolidKinds.Beam, 220, 500), "BT-01", 0);
            Assert.Equal(220, figure.Numbers.Single(n => n.Key == SectionFigures.Width).Value);
            FigureNumber height = figure.Numbers.Single(n => n.Key == SectionFigures.Height);
            Assert.Equal(500, height.Value);
            Assert.Equal(0, height.B.Y); // mặt trên sàn
        }

        [Fact]
        public void Wall_Without_Plaster_Still_Offers_Both_Faces()
        {
            SectionPart wall = Part(SolidKinds.Wall, 100, 0);
            wall.SetLayer(SectionSides.Left, 15);
            Figure figure = SectionFigures.Of(wall, "ANSI31", 0);
            Assert.Equal(15, figure.Numbers.Single(n => n.Key == SectionFigures.LayerKey(SectionSides.Left)).Value);
            Assert.Equal(0, figure.Numbers.Single(n => n.Key == SectionFigures.LayerKey(SectionSides.Right)).Value);
            Assert.Single(figure.Shapes, s => s.Tone == FigureTone.Layer);
            Assert.Single(figure.Shapes, s => s.Tone == FigureTone.Ghost);
            Assert.True(figure.Numbers.Single(n => n.Key == SectionFigures.LayerKey(SectionSides.Left)).IsBeside);
        }

        [Fact]
        public void Height_Is_Blank_While_The_Wall_Finds_Its_Own_Ceiling()
        {
            FigureNumber auto = SectionFigures.Of(Part(SolidKinds.Wall, 100, 3000), string.Empty, 0).Numbers.Single(n => n.Key == SectionFigures.Height);
            Assert.Null(auto.Value);
            Assert.NotEmpty(auto.Placeholder);
            Assert.Equal(2700, SectionFigures.Of(Part(SolidKinds.Column, 300, 0), string.Empty, 2700).Numbers.Single(n => n.Key == SectionFigures.Height).Value);
        }

        [Fact]
        public void A_Shape_The_User_Redrew_Has_No_Numbers_But_Still_A_Picture()
        {
            Figure figure = SectionFigures.Of(Part(SolidKinds.Slab, 120, 0), "BT-01", 0, free: true);
            Assert.Empty(figure.Numbers);
            Assert.NotEmpty(figure.Shapes);
        }

        [Theory]
        [InlineData("layer.left", "left")]
        [InlineData("width", null)]
        public void Side_Is_Read_Back_From_The_Key(string key, string? side) => Assert.Equal(side, SectionFigures.SideOf(key));

        [Fact]
        public void Bounds_Cover_Every_Shape()
        {
            Figure figure = SectionFigures.Of(Part(SolidKinds.Slab, 120, 0), string.Empty, 0);
            (Vector2 min, Vector2 max) = figure.Bounds;
            Assert.All(figure.Shapes.SelectMany(s => s.Points), p => Assert.True(p.X >= min.X && p.X <= max.X && p.Y >= min.Y && p.Y <= max.Y));
            Assert.Equal((Vector2.Zero, Vector2.Zero), new Figure(new List<FigureShape>(), new List<FigureNumber>()).Bounds);
        }
    }
}
