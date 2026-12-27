using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    public class FurnitureModelTests
    {
        private static DoorSampleShape Rect(double x, double y, double w, double h) => DoorSampleShape.Curve(
            new[] { P(x, y), P(x + w, y), P(x + w, y + h), P(x, y + h) }, true);

        private static DoorSampleShape Line(double x0, double y0, double x1, double y1) => DoorSampleShape.Curve(new[] { P(x0, y0), P(x1, y1) }, false);

        private static BulgePoint P(double x, double y) => new BulgePoint(new Vector2(x, y), 0);

        private static List<IReadOnlyList<DoorSampleShape>> Parts(params DoorSampleShape[] shapes) => shapes.Select(s => (IReadOnlyList<DoorSampleShape>)new[] { s }).ToList();

        private static Dictionary<FurnitureView, List<DoorSampleShape>> Read(params DoorSampleShape[] shapes) =>
            FurnitureModelRules.Recognize(FurnitureModelRules.Cluster(Parts(shapes)));

        private static (double W, double H) Size(IEnumerable<DoorSampleShape> shapes)
        {
            (Vector2 min, Vector2 max) = DoorSamples.Bounds(shapes);
            return (max.X - min.X, max.Y - min.Y);
        }

        [Fact]
        public void One_Shape_Is_Plan()
        {
            var faces = Read(Rect(0, 0, 1600, 900), Line(200, 200, 1400, 200));
            Assert.Equal(FurnitureView.Plan, Assert.Single(faces).Key);
            FurnitureModel model = FurnitureModelRules.Create(faces)!;
            Assert.Equal((1600d, 900d, 0d), (model.Width, model.Depth, model.Height));
        }

        /// <summary>Đang đặt đồ trên mặt đứng mà lấy một hình: đó là mặt đứng của món, không phải mặt bằng.</summary>
        [Fact]
        public void One_Shape_Taken_On_An_Elevation_Is_That_Face()
        {
            List<List<DoorSampleShape>> sofa = FurnitureModelRules.Cluster(Parts(Rect(0, 0, 2200, 800), Line(100, 400, 2100, 400)));
            FurnitureModel front = FurnitureModelRules.Create(FurnitureModelRules.Recognize(sofa, FurnitureView.Front), 1800, 900)!;
            Assert.Equal((2200d, 900d, 800d), (front.Width, front.Depth, front.Height));
            Assert.NotNull(front.Front);
            Assert.Null(front.Plan);
            FurnitureModel side = FurnitureModelRules.Create(FurnitureModelRules.Recognize(sofa, FurnitureView.Side), 1800, 900)!;
            Assert.Equal((1800d, 2200d, 800d), (side.Width, side.Depth, side.Height));
            Assert.Null(FurnitureModelRules.Create(FurnitureModelRules.Recognize(sofa, FurnitureView.Front))); // sâu không biết: như trước
        }

        [Theory]
        [InlineData(0, 2000)] // mặt đứng nằm trên mặt bằng
        [InlineData(2500, 0)] // mặt đứng nằm bên phải
        public void Same_Width_Is_Plan_And_Front(double x, double y)
        {
            var faces = Read(Rect(x, y, 1600, 750), Rect(0, 0, 1600, 900));
            Assert.Equal((1600d, 900d), Size(faces[FurnitureView.Plan]));
            Assert.Equal((1600d, 750d), Size(faces[FurnitureView.Front]));
        }

        [Fact]
        public void Third_Shape_Is_Side_In_Any_Order()
        {
            foreach (double[] at in new[] { new double[] { 0, 0, 0, 2000, 3000, 2000 }, new double[] { 5000, 0, 0, 0, 3000, 0 }, new double[] { 0, 0, 2500, 0, 5000, 0 } })
            {
                var faces = Read(Rect(at[0], at[1], 1600, 900), Rect(at[2], at[3], 1600, 750), Rect(at[4], at[5], 900, 750));
                Assert.Equal((1600d, 900d), Size(faces[FurnitureView.Plan]));
                Assert.Equal((1600d, 750d), Size(faces[FurnitureView.Front]));
                Assert.Equal((900d, 750d), Size(faces[FurnitureView.Side]));
                FurnitureModel model = FurnitureModelRules.Create(faces)!;
                Assert.Equal((1600d, 900d, 750d), (model.Width, model.Depth, model.Height));
            }
        }

        [Fact]
        public void No_Match_Falls_Back_To_Left_To_Right()
        {
            var faces = Read(Rect(6000, 0, 300, 400), Rect(0, 0, 1600, 900), Rect(3000, 0, 1000, 2000));
            Assert.Equal((1600d, 900d), Size(faces[FurnitureView.Plan]));
            Assert.Equal((1000d, 2000d), Size(faces[FurnitureView.Front]));
            Assert.Equal((300d, 400d), Size(faces[FurnitureView.Side]));
        }

        [Fact]
        public void Loose_Chair_Belongs_To_The_Desk_But_Close_Views_Stay_Apart()
        {
            Assert.Single(Read(Rect(0, 0, 1200, 600), Rect(400, -550, 450, 450))); // ghế cách bàn 100
            Assert.Equal(2, Read(Rect(0, 0, 1200, 600), Rect(0, 650, 1200, 750)).Count); // hai mặt cách nhau 50
        }

        [Fact]
        public void Plan_Block_Has_Back_On_The_Wall_Line()
        {
            // Lưng tường ở trên hình quét (thanh lưng y 800…900), tay ghế bên TRÁI khi nhìn từ trong phòng.
            FurnitureModel model = FurnitureModelRules.Create(Read(Rect(100, 100, 2000, 900), Rect(100, 900, 2000, 100), Rect(100, 100, 300, 800)))!;
            List<DoorSampleShape> plan = FurnitureModelRules.Figure(model, FurnitureView.Plan, 2000, 900, 0);
            (Vector2 min, Vector2 max) = DoorSamples.Bounds(plan);
            Assert.Equal((-1000d, 0d, 1000d, 900d), (min.X, min.Y, max.X, max.Y));
            (Vector2 backMin, Vector2 backMax) = DoorSamples.Bounds(new[] { plan[1] });
            Assert.Equal((0d, 100d), (backMin.Y, backMax.Y));
            Assert.Equal(700, DoorSamples.Bounds(new[] { plan[2] }).Min.X, 6); // trái của người nhìn = +x của khối (lưng ở y = 0)
        }

        [Fact]
        public void Stretch_Keeps_Board_Thickness_And_Missing_Face_Is_A_Box()
        {
            FurnitureModel model = FurnitureModelRules.Create(Read(Rect(0, 0, 1000, 600), Rect(18, 18, 964, 564)))!;
            (Vector2 min, Vector2 max) = DoorSamples.Bounds(new[] { FurnitureModelRules.Figure(model, FurnitureView.Plan, 1800, 600, 0)[1] });
            Assert.Equal((-882d, 882d), (Math.Round(min.X, 6), Math.Round(max.X, 6)));
            Assert.Equal((600d, 2100d), Size(FurnitureModelRules.Figure(model, FurnitureView.Side, 1800, 600, 2100)));
        }

        [Fact]
        public void Circle_Stretched_One_Way_Is_Not_A_Bigger_Circle()
        {
            var circle = DoorSampleShape.Curve(new[] { new BulgePoint(new Vector2(0, 300), 1), new BulgePoint(new Vector2(600, 300), 1) }, true);
            FurnitureModel model = FurnitureModelRules.Create(Read(circle))!;
            (double w, double h) = Size(FurnitureModelRules.Figure(model, FurnitureView.Plan, 1200, 600, 0));
            Assert.Equal((1200d, 600d), (Math.Round(w), Math.Round(h)));
        }

        [Fact]
        public void Turn_And_Rescan_Face()
        {
            FurnitureModel model = FurnitureModelRules.Create(Read(Rect(0, 0, 1000, 600), Line(0, 550, 1000, 550)))!;
            FurnitureModel turned = FurnitureModelRules.TurnFace(model, FurnitureView.Plan);
            Assert.Equal((600d, 1000d), (turned.Width, turned.Depth));
            Assert.Equal((1000d, 600d), (model.Width, model.Depth)); // bản cũ còn nguyên cho Hoàn tác
            FurnitureModel tall = FurnitureModelRules.WithFace(model, FurnitureView.Front, new[] { Rect(5, 5, 990, 2000) });
            Assert.Equal((1000d, 600d, 2000d), (tall.Width, tall.Depth, tall.Height));
        }

        [Fact]
        public void Block_Name_Follows_Content_And_Is_Traced_Back_To_File()
        {
            const string File = "Phòng khách\\Sofa\\Sofa góc.dwg";
            FurnitureModel a = FurnitureModelRules.Create(Read(Rect(0, 0, 1000, 600)))!, b = FurnitureModelRules.Create(Read(Rect(0, 0, 1000, 600), Line(0, 100, 1000, 100)))!;
            string name = FurnitureModelRules.BlockName(File, a, 1000, 600);
            Assert.StartsWith("TPA_NTF_Phong khach_Sofa_Sofa goc_1000x600_", name); // tên block không dấu
            Assert.NotEqual(name, FurnitureModelRules.BlockName(File, b, 1000, 600));
            Assert.True(FurnitureAdoption.IsFromFile(name, File));
            Assert.True(FurnitureAdoption.IsFromFile("TPA_NTF_Sofa cũ", "Sofa cũ.dwg"));
            Assert.False(FurnitureAdoption.IsFromFile(name, "Phòng khách\\Sofa\\Sofa.dwg"));
            Assert.Equal("Phong khach_Sofa_Sofa goc.dwg", FurnitureAdoption.FromBlock(name, null, 1000, 600)!.Key);
        }

        [Fact]
        public void Model_Survives_Json_And_Drives_The_Choice()
        {
            FurnitureModel model = FurnitureModelRules.Create(Read(Rect(0, 0, 1000, 600), Rect(0, 900, 1000, 2000)))!;
            (model.Code, model.Topic, model.Fixed) = ("TA2", "Tủ, kệ", true);
            FurnitureModel read = FurnitureModelStorage.Serializer.Unwrap(FurnitureModelStorage.Serializer.Wrap(model));
            FurnitureChoice choice = FurnitureLibraryRules.FromFile("Tủ mới.dwg", read);
            Assert.Equal(("TA2", "Tủ, kệ", 1000d, 600d, 2000d), (choice.Code, choice.Topic, choice.Width, choice.Depth, choice.Height));
            Assert.True(choice.HasModel && !choice.CanResize);
            read.Fixed = false;
            Assert.True(choice.CanResize);
            FurnitureModel loose = FurnitureModelRules.FromBlock(new[] { Rect(-500, 0, 1000, 600) })!;
            Assert.False(FurnitureLibraryRules.FromFile("Cũ.dwg", loose).HasModel);
            Assert.Equal(0, FurnitureLibraryRules.FromFile("Cũ.dwg", loose).Width);
        }

        [Theory]
        [InlineData("Tủ, kệ", "", false)]
        [InlineData("Bàn ăn", "Bàn tròn", false)]
        [InlineData(FurnitureModelRules.NewTopic, "Sofa góc", true)]
        [InlineData("Bồn cầu", "", true)]
        [InlineData(FurnitureModelRules.NewTopic, "", false)]
        public void Fixed_Is_Guessed_From_Topic(string topic, string name, bool expected) => Assert.Equal(expected, FurnitureModelRules.GuessFixed(topic, name));

        [Fact]
        public void Next_Code_Continues_The_Topic()
        {
            List<FurnitureChoice> all = FurnitureRules.Catalog.Select(FurnitureChoice.Of).ToList();
            Assert.Equal("BC5", FurnitureModelRules.NextCode(all, "Bồn cầu"));
            Assert.Equal("M1", FurnitureModelRules.NextCode(all, FurnitureModelRules.NewTopic));
        }

        [Fact]
        public void New_File_Goes_To_Room_And_Topic_Folder()
        {
            var existing = new[] { "Phòng khách\\Mới lấy\\Món M1.dwg", "Món M1.dwg" };
            Assert.Equal("Phòng khách\\Mới lấy\\Món M1 (2).dwg", FurnitureLibraryRules.NewFile("Phòng khách", "Mới lấy", "Món M1", existing));
            Assert.Equal("Món M1 (2).dwg", FurnitureLibraryRules.NewFile(FurnitureRooms.Drawing, "Mới lấy", "Món M1", existing));
            Assert.Equal("Vệ sinh\\Gương, phụ kiện\\A-B.dwg", FurnitureLibraryRules.NewFile("Vệ sinh", "Gương, phụ kiện", "A/B", existing));
        }

        [Fact]
        public void Dragged_Order_Topic_And_Room_Are_Kept_And_Undone()
        {
            List<FurnitureChoice> Fresh() => FurnitureRules.Catalog.Select(FurnitureChoice.Of).Concat(new[] { new FurnitureChoice(FurnitureSource.Drawing, "B1", "B1", "x", 0, 0) }).ToList();
            var state = new FurnitureLibraryState();
            FurnitureLibraryState before = state.Copy();
            state.Move(state.Arrange(Fresh()), "builtin:toiletwall", "builtin:toilet", false);
            state.SetTopic("builtin:squat", "Khác");
            state.AddRoom("builtin:washer", FurnitureRooms.Work);
            state = JsonCodec.Deserialize<FurnitureLibraryState>(JsonCodec.Serialize(state));

            List<FurnitureChoice> list = state.Arrange(Fresh());
            Assert.Equal(new[] { "BC3", "BC1", "BC2" }, FurnitureLibraryRules.In(list, FurnitureRooms.Bath, "Bồn cầu").Take(3).Select(c => c.Code));
            Assert.Equal("Khác", list.First(c => c.Key == "squat").Topic);
            Assert.Contains(FurnitureRooms.Work, list.First(c => c.Key == "washer").Rooms);
            Assert.Contains(FurnitureRooms.Bath, list.First(c => c.Key == "washer").Rooms);
            Assert.Equal(FurnitureSource.Drawing, list.Last().Source);

            // Món mới (bản cập nhật tool, máy khác) chưa có thứ tự → cuối loại của nó.
            FurnitureChoice added = new FurnitureChoice(FurnitureSource.File, "n.dwg", "n", "x", 0, 0) { Topic = "Bồn cầu", Rooms = new[] { FurnitureRooms.Bath } };
            List<FurnitureChoice> more = state.Arrange(Fresh().Concat(new[] { added }));
            Assert.Equal("n.dwg", FurnitureLibraryRules.In(more, FurnitureRooms.Bath, "Bồn cầu").Last().Key);

            state.Restore(before);
            Assert.Equal(Fresh().Select(c => c.Id), state.Arrange(Fresh()).Select(c => c.Id));
        }

        [Fact]
        public void File_Cache_Skips_Unchanged_Files_Only()
        {
            string file = Path.Combine(Path.GetTempPath(), "tpa-cache-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                LibraryFileCache<FurnitureModel> cache = LibraryFileCache<FurnitureModel>.Load(file, "C:\\A");
                cache.Put("a.dwg", 10, 20, new FurnitureModel { Code = "M1" });
                cache.Put("b.dwg", 10, 20, null);
                cache.Save(file);
                LibraryFileCache<FurnitureModel> again = LibraryFileCache<FurnitureModel>.Load(file, "c:\\a");
                Assert.Equal("M1", again.Lookup("A.dwg", 10, 20)!.Entry!.Code);
                Assert.Null(again.Lookup("b.dwg", 10, 20)!.Entry);
                Assert.Null(again.Lookup("a.dwg", 10, 21));
                Assert.Equal(1, again.Prune(new[] { "a.dwg" }));
                Assert.Empty(LibraryFileCache<FurnitureModel>.Load(file, "D:\\B").Files);
            }
            finally
            {
                File.Delete(file);
            }
        }
    }
}
