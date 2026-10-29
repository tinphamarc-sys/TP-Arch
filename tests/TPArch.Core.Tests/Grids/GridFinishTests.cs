using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Grids
{
    /// <summary>G7: mặt cắt dọc trục, mẫu lưới cá nhân, dài cung dầm trên bảng nhỏ, chừa chỗ dim quạt dưới mặt bằng.</summary>
    public class GridFinishTests
    {
        [Fact]
        public void Section_Along_Axis_Uses_Whole_Straight_Axis()
        {
            GridSystem system = GridTestData.Rectangle();
            var placed = new PlacedGrid(system, 0, 0, 0);
            Assert.True(SectionRules.AlongAxis(new[] { placed }, new Vector2(5000, 3100), 2000, out Vector2 start, out Vector2 end, out string name, out _));
            Assert.Equal("B", name);
            Assert.Equal(3000, start.Y, 6);
            Assert.Equal(3000, end.Y, 6);
            Assert.True(start.X < 0 && end.X > 14400); // cả đoạn thò
            Assert.Equal("MẶT CẮT DỌC TRỤC B", SectionRules.AxisTitle(name));
        }

        [Fact]
        public void Section_Along_Arc_Axis_Or_Far_Point_Is_Refused()
        {
            GridSystem fan = GridTestData.Fan();
            var placed = new PlacedGrid(fan, 0, 0, 0);
            Curve2 arc = placed.Layout().Axes.First(a => a.Name == "F").Curve;
            Assert.False(SectionRules.AlongAxis(new[] { placed }, arc.PointAt(0.5), 100, out _, out _, out _, out string reason));
            Assert.Contains("cung", reason);
            Assert.False(SectionRules.AlongAxis(new[] { placed }, new Vector2(1e6, 1e6), 2000, out _, out _, out _, out _));
        }

        [Fact]
        public void Personal_Library_Saves_Replaces_Lists_And_Removes()
        {
            var library = new PersonalGridLibrary();
            Assert.NotNull(library.Save("  ", GridTestData.Rectangle()));
            Assert.NotNull(library.Save("Rỗng", new GridSystem()));
            Assert.Null(library.Save("Nhà phố 4 nhịp", GridTestData.Rectangle()));
            Assert.Null(library.Save("nhà phố 4 nhịp", GridTestData.Fan())); // cùng tên (không phân biệt hoa thường) → thay
            Assert.Single(library.Templates);

            GridTemplate template = Assert.Single(library.ToTemplates());
            Assert.True(template.IsPersonal);
            Assert.StartsWith(PersonalGridLibrary.Marker, template.Name);
            Assert.Equal("nhà phố 4 nhịp", PersonalGridLibrary.NameOf(template));
            GridSystem built = template.Build();
            Assert.Equal(GridTestData.Fan().Axes.Count, built.Axes.Count);
            built.Axes.Clear();
            Assert.NotEmpty(template.Build().Axes); // mỗi lần dùng là một bản sao

            PersonalGridLibrary back = PersonalGridLibrary.FromJson(library.ToJson());
            Assert.Single(back.Templates);
            Assert.True(back.Remove("NHÀ PHỐ 4 NHỊP"));
            Assert.Empty(back.Templates);
            Assert.Empty(PersonalGridLibrary.FromJson("{ hỏng").Templates);
            Assert.DoesNotContain(GridTemplates.All, t => t.IsPersonal);
        }

        [Fact]
        public void Personal_Library_Suggests_Name_From_Axis_Counts_And_Avoids_Duplicates()
        {
            var library = new PersonalGridLibrary();
            GridSystem grid = GridTestData.Rectangle();
            Assert.Equal("Lưới 5 × 4 trục", library.SuggestName(grid));
            Assert.Null(library.Save(library.SuggestName(grid), grid));
            Assert.Equal("Lưới 5 × 4 trục (2)", library.SuggestName(grid));
            Assert.Null(library.Save(library.SuggestName(grid), grid));
            Assert.Equal("Lưới 5 × 4 trục (3)", library.SuggestName(grid));

            grid.Axes.Add(new GridAxisDef { Id = "x1", Name = "X" });
            Assert.Equal("Lưới 5 × 4 + 1 trục", library.SuggestName(grid));
            Assert.Equal("Lưới 0 trục", library.SuggestName(new GridSystem()));
        }

        [Fact]
        public void Axis_Length_Of_Curved_Beam_Sets_Arc_Length()
        {
            Beam beam = BeamRules.Create(BeamRules.Defaults()[1], new Vector2(5000, 0), new Vector2(0, 5000), 100, "C1", Math.Tan(Math.PI / 8));
            BeamRules.SetAxisLength(beam, 6000);
            Assert.Equal(6000, BeamRules.AxisLength(beam), 6);
            Assert.Equal(Math.Tan(Math.PI / 8), beam.Bulge, 12); // giữ góc quét

            Beam straight = BeamRules.Create(BeamRules.Defaults()[1], Vector2.Zero, new Vector2(4000, 0), 0, "B1");
            BeamRules.SetAxisLength(straight, 4500);
            Assert.Equal(4500, straight.Length, 6);
        }

        [Fact]
        public void Bottom_Reserve_Makes_Room_For_Fan_Dims_Below_The_Grid()
        {
            // Dim góc trên cung tâm (0, 0) bán kính 5000 từ 200° tới 340° — đi qua điểm thấp nhất (0, −5000).
            var fan = new FanDim
            {
                Angular = true,
                Center = Vector2.Zero,
                A = Angles.Direction(200 * Math.PI / 180) * 5000,
                B = Angles.Direction(340 * Math.PI / 180) * 5000,
                At = new Vector2(0, -5000),
            };
            double reserve = AnnotationRules.BottomReserve(Array.Empty<DimChain>(), new[] { fan }, -4000, 250);
            Assert.Equal(1000 + 250, reserve, 6);
            Assert.Equal(0, AnnotationRules.BottomReserve(Array.Empty<DimChain>(), Array.Empty<FanDim>(), -4000, 250));
        }
    }
}
