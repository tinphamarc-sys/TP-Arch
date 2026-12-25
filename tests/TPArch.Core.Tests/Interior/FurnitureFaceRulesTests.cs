using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Hình mặt đứng / mặt bên của món như nhìn thấy trên bản vẽ, tên block, dữ liệu riêng (không bị đếm vào bảng đồ).</summary>
    public class FurnitureFaceRulesTests
    {
        private static (double X0, double Y0, double X1, double Y1) Extents(IEnumerable<(IReadOnlyList<Vector2> Points, bool Closed)> strokes)
        {
            List<Vector2> p = strokes.SelectMany(s => s.Points).ToList();
            return (p.Min(v => v.X), p.Min(v => v.Y), p.Max(v => v.X), p.Max(v => v.Y));
        }

        [Fact]
        public void EveryBuiltinFace_StandsOnZero_AndFillsItsSize()
        {
            foreach (FurnitureDefinition d in FurnitureRules.Catalog)
            {
                foreach (FurnitureView view in new[] { FurnitureView.Front, FurnitureView.Side })
                {
                    double width = view == FurnitureView.Front ? d.Width : d.Depth;
                    (double x0, double y0, double x1, double y1) = Extents(FurnitureFaceRules.Strokes(d.Kind, null, view, d.Width, d.Depth, d.Height));
                    Assert.True(Math.Abs(y0) < 0.5, d.Kind + " " + view + ": đáy " + y0);
                    Assert.True(y1 <= d.Height * 1.35 && y1 >= d.Height * 0.5, d.Kind + " " + view + ": đỉnh " + y1);
                    Assert.True(x1 - x0 >= width * 0.5 && x1 - x0 <= (width * 1.05) + 1200, d.Kind + " " + view + ": rộng " + (x1 - x0));
                }
            }
        }

        [Fact]
        public void Front_IsSeenFromInsideTheRoom_LeftAndRightSwapped()
        {
            // Tủ bếp: chậu ở nửa x < 0 của khối mặt bằng → nhìn từ trong phòng, chậu ở bên PHẢI.
            FurnitureShape plan = FurnitureFigures.Of("kitchen", FurnitureView.Front, 2400, 600, 860), seen = FurnitureFaceRules.Shape("kitchen", FurnitureView.Front, 2400, 600, 860);
            List<double> before = plan.Strokes().SelectMany(s => s.Points).Select(p => Math.Round(p.X, 3)).OrderBy(x => x).ToList();
            List<double> after = seen.Strokes().SelectMany(s => s.Points).Select(p => Math.Round(-p.X, 3)).OrderBy(x => x).ToList();
            Assert.Equal(before, after);
        }

        [Fact]
        public void MirroredShape_FlipsArcsToo()
        {
            var shape = new FurnitureShape();
            shape.Arc(100, 0, 50, 80, 0, 90); // góc phần tư trên phải
            shape.Circle(30, 10, 5);
            shape.Line(0, 0, 20, 5);
            List<Vector2> arc = shape.Mirrored().Curves.Single().Points();
            Assert.Equal((-150, -100), ((int)Math.Round(arc.Min(p => p.X)), (int)Math.Round(arc.Max(p => p.X))));
            Assert.Equal((0, 80), ((int)Math.Round(arc.Min(p => p.Y)), (int)Math.Round(arc.Max(p => p.Y))));
            Assert.Equal(-30, shape.Mirrored().Circles.Single().Center.X);
            Assert.Equal(-20, shape.Mirrored().Lines.Single().End.X);
        }

        [Fact]
        public void MissingFace_IsTheBoundingBox()
        {
            Assert.Equal((-400, 0, 400, 900), Extents(FurnitureFaceRules.Strokes(null, null, FurnitureView.Front, 800, 500, 900)));
            Assert.Equal((0, 0, 500, 900), Extents(FurnitureFaceRules.Strokes(string.Empty, new FurnitureModel(), FurnitureView.Side, 800, 500, 900)));
        }

        [Fact]
        public void Model_FrontFace_LooksLikeTheSample_AndNameFollowsTheContent()
        {
            var front = new DoorSample { Width = 800, Height = 900, Shapes = { DoorSampleShape.Curve(new[] { B(0, 0), B(200, 0), B(200, 900), B(0, 900) }, true) } };
            var model = new FurnitureModel { Width = 800, Depth = 500, Front = front };
            Assert.Equal((-400, 0, -200, 900), Extents(FurnitureFaceRules.Strokes(null, model, FurnitureView.Front, 800, 500, 900))); // cánh ở bên trái của mẫu vẫn ở bên trái

            Furniture item = new Furniture { Source = FurnitureSource.File, Key = @"Bếp\Tủ thấp.dwg", Width = 800, Depth = 500 };
            string name = FurnitureFaceRules.BlockName(item, FurnitureView.Front, model);
            Assert.StartsWith("TPA_DO_Bep_Tu thap_800x500x900_TRUOC_", name);
            model.Front = null;
            Assert.NotEqual(name, FurnitureFaceRules.BlockName(item, FurnitureView.Front, model));
        }

        private static BulgePoint B(double x, double y) => new BulgePoint(new Vector2(x, y), 0);

        [Fact]
        public void BlockName_IsAToolBlock_ButNeverAPlanItem()
        {
            Furniture bed = FurnitureChoice.Of(FurnitureRules.Find("bed2")!).ToItem();
            string front = FurnitureFaceRules.BlockName(bed, FurnitureView.Front, null);
            Assert.Equal("TPA_DO_BED2_1600x2000x1100_TRUOC", front);
            Assert.Equal("TPA_DO_BED2_1600x2000x1100_BEN", FurnitureFaceRules.BlockName(bed, FurnitureView.Side, null));
            Assert.True(ToolBlockNames.IsTool(front));
            Assert.False(FurnitureAdoption.TryParseBuiltin(front, out _, out _, out _)); // bản quét của đối tác không nhận nó làm một món đồ mới
        }

        [Fact]
        public void Height_FallsBackToTheModel_ThenToADefault()
        {
            Assert.Equal(420, FurnitureFaceRules.HeightOf(420, null));
            Assert.Equal(FurnitureFaceRules.UnknownHeight, FurnitureFaceRules.HeightOf(0, null));
            Assert.Equal(600, FurnitureFaceRules.HeightOf(0, new FurnitureModel { Height = 600 }));
            Assert.Equal(910, FurnitureFaceRules.HeightOf(0, new FurnitureModel { Front = new DoorSample { Width = 500, Height = 910 } }));
        }

        [Fact]
        public void FaceData_IsAnotherType_SoPlanReadersSkipIt()
        {
            Furniture bed = FurnitureChoice.Of(FurnitureRules.Find("bed2")!).ToItem();
            Assert.DoesNotContain("\"view\"", FurnitureStorage.Serializer.Wrap(bed).Payload); // món trên mặt bằng: dữ liệu như bản cũ
            bed.View = FurnitureView.Side;
            DataEnvelope envelope = FurnitureFaceStorage.Serializer.Wrap(bed);
            Assert.True(FurnitureFaceStorage.IsFace(envelope));
            Assert.False(FurnitureStorage.IsFurniture(envelope));
            Assert.Equal(FurnitureView.Side, FurnitureFaceStorage.Serializer.Unwrap(envelope).View);
        }
    }
}
