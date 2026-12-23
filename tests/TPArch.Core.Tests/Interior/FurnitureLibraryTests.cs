using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using Xunit;

namespace TPArch.Core.Tests.Interior
{
    /// <summary>Đặt đồ phần 2a (spec interior/furniture-free-place.md): hình 3 mặt, dữ liệu v2, thư viện theo phòng / chủ đề, hay dùng, đặt lần lượt.</summary>
    public class FurnitureLibraryTests
    {
        private static List<FurnitureChoice> All() => FurnitureRules.Catalog.Select(FurnitureChoice.Of).ToList();

        [Fact]
        public void Every_Item_Has_Three_Views_Filling_Its_Box()
        {
            foreach (FurnitureDefinition d in FurnitureRules.Catalog)
            {
                foreach (double k in new[] { 1.0, 0.5, 1.6 }) // đổi cỡ: chi tiết không văng ra ngoài
                {
                    (double w, double dep, double z) = (d.Width * k, d.Depth * k, d.Height * k);
                    foreach ((FurnitureView view, double x0, double x1, double y1) in new[] { (FurnitureView.Front, -w / 2, w / 2, z), (FurnitureView.Side, 0.0, dep, z), (FurnitureView.Plan, -w / 2, w / 2, dep) })
                    {
                        if (view == FurnitureView.Plan && (d.Kind == "dining6" || d.Kind == "desk"))
                        {
                            continue; // ghế nằm ngoài cỡ bàn
                        }

                        List<Vector2> p = FurnitureFigures.Of(d.Kind, view, w, dep, z).Strokes().SelectMany(s => s.Points).ToList();
                        string what = d.Kind + " " + view + " ×" + k;
                        Assert.True(p.Min(v => v.X) >= x0 - 1e-6 && p.Max(v => v.X) <= x1 + 1e-6 && p.Min(v => v.Y) >= -1e-6 && p.Max(v => v.Y) <= y1 + 1e-6, what + " tràn khung");
                        Assert.True(p.Max(v => v.X) - p.Min(v => v.X) > (x1 - x0) * 0.9 && p.Max(v => v.Y) - p.Min(v => v.Y) > y1 * 0.9, what + " không đủ cỡ");
                    }
                }
            }
        }

        [Fact]
        public void Old_Kinds_Are_Kept()
        {
            foreach (string kind in new[] { "bed2", "bed1", "wardrobe", "nightstand", "sofa3", "coffee", "tv", "dining6", "kitchen", "fridge", "desk", "toilet", "basin", "tub", "shower", "washer", "plant" })
            {
                Assert.NotNull(FurnitureRules.Find(kind));
            }

            Assert.True(FurnitureAdoption.TryParseBuiltin("TPA_NT_MIRROR_700x40", out string mirror, out _, out _));
            Assert.Equal("mirror", mirror);
        }

        [Fact]
        public void V1_Data_Gets_Code_And_Height_From_Catalog()
        {
            const string v1 = "{\"id\":\"a\",\"source\":\"builtin\",\"key\":\"basin\",\"name\":\"Lavabo nhà A\",\"category\":\"Vệ sinh\",\"width\":620,\"depth\":450}";
            Furniture item = FurnitureStorage.Serializer.Unwrap(new DataEnvelope(FurnitureStorage.DataType, 1, v1));
            Assert.Equal(("a", "Lavabo nhà A", 620d, "LV1", 180d, 670d, 600d), (item.Id, item.Name, item.Width, item.Code, item.Height, item.Elevation, item.Clear));

            Furniture block = FurnitureStorage.Serializer.Unwrap(new DataEnvelope(FurnitureStorage.DataType, 1, "{\"id\":\"b\",\"source\":\"drawing\",\"key\":\"SOFA\",\"name\":\"SOFA\",\"width\":10,\"depth\":10}"));
            Assert.Equal((string.Empty, 0d), (block.Code, block.Height));

            DataEnvelope saved = FurnitureStorage.Serializer.Wrap(item);
            Assert.Equal(2, saved.SchemaVersion);
            Assert.Equal(670, FurnitureStorage.Serializer.Unwrap(saved).Elevation);
        }

        [Fact]
        public void Hidden_Attributes_Round_Trip()
        {
            Furniture item = All().First(c => c.Key == "mirror").ToItem();
            Dictionary<string, string> values = InteriorObjects.FurnitureValues(item);
            Assert.Equal(("GU1", "900", "1050"), (values[FurnitureAttributeTags.Code], values[FurnitureAttributeTags.Height], values[FurnitureAttributeTags.Elevation]));

            FieldChange Edit(string tag, string text) => new FieldChange { Field = ChangeFields.AttributePrefix + tag, Before = string.Empty, After = text };
            InteriorSyncResult result = InteriorSync.ApplyFurniture(item, new[] { Edit(FurnitureAttributeTags.Elevation, "0"), Edit(FurnitureAttributeTags.Code, "GU9") });
            Assert.True(result.Ok && result.Changed && !result.Resized);
            Assert.Equal(("GU9", 0d, 900d), (item.Code, item.Elevation, item.Height));
            Assert.False(InteriorSync.ApplyFurniture(item, new[] { Edit(FurnitureAttributeTags.Height, "cao") }).Ok);
        }

        [Fact]
        public void Rooms_And_Topics_Follow_The_Library()
        {
            List<FurnitureChoice> all = All();
            all.Add(FurnitureLibraryRules.FromFile("Sofa cũ.dwg"));
            all.Add(FurnitureLibraryRules.FromFile("Phòng thờ\\Bàn thờ\\BT nhà A.dwg"));
            Assert.Equal(FurnitureRooms.BuiltIn.Concat(new[] { "Phòng thờ", FurnitureRooms.Unsorted }), FurnitureLibraryRules.Rooms(all));
            Assert.Equal(new[] { "Bồn cầu", "Lavabo", "Tắm", "Gương, phụ kiện", "Máy giặt, sấy", "Vách ngăn" }, FurnitureLibraryRules.Topics(all, FurnitureRooms.Bath));
            Assert.Contains(FurnitureLibraryRules.In(all, FurnitureRooms.Kitchen, string.Empty), c => c.Key == "washer"); // một món ở hai phòng
            Assert.Equal("BT nhà A", FurnitureLibraryRules.In(all, "Phòng thờ", "Bàn thờ").Single().Name);
        }

        [Fact]
        public void Quick_Tiles_Put_Favorites_Then_Recent_And_Always_Hold_Current()
        {
            List<FurnitureChoice> all = All();
            var state = new FurnitureLibraryState();
            state.ToggleFavorite("builtin:squat");
            List<string> Codes(string topic, string? current, params string[] recent) =>
                FurnitureLibraryRules.Quick(all, FurnitureRooms.Bath, topic, state, recent, current).Select(c => c.Code).ToList();

            Assert.Equal(new[] { "BC4", "BC3", "BC1", "BC2", "TN1" }, Codes("Bồn cầu", null, "builtin:toiletwall"));
            Assert.Equal(new[] { "BC4", "BC1", "BC2", "BC3", "G1" }, Codes("Bồn cầu", "builtin:bed2"));
            Assert.Equal(5, Codes(string.Empty, "builtin:toilet").Count);
        }

        [Fact]
        public void Search_Ignores_Marks_And_Looks_In_Every_Room()
        {
            Assert.Contains(FurnitureLibraryRules.Search(All(), "bon cau treo"), c => c.Code == "BC3");
            Assert.Contains(FurnitureLibraryRules.Search(All(), "g1"), c => c.Code == "G1");
            Assert.Empty(FurnitureLibraryRules.Search(All(), "  "));
        }

        [Theory]
        [InlineData("WC1", FurnitureRooms.Bath)]
        [InlineData("Phòng tắm master", FurnitureRooms.Bath)]
        [InlineData("P. NGỦ 2", FurnitureRooms.Bedroom)]
        [InlineData("Bếp + Ăn", FurnitureRooms.Kitchen)]
        [InlineData("Phòng khách", FurnitureRooms.Living)]
        [InlineData("Phòng làm việc", FurnitureRooms.Work)]
        [InlineData("Hành lang", null)]
        [InlineData("", null)]
        public void Room_Tag_Name_Picks_Library_Room(string name, string? room) => Assert.Equal(room, FurnitureLibraryRules.RoomOf(name, FurnitureRooms.BuiltIn));

        [Fact]
        public void Library_File_Keeps_Favorites_And_Templates()
        {
            string folder = Path.Combine(Path.GetTempPath(), "tpa-nt-" + Guid.NewGuid().ToString("N"));
            try
            {
                Assert.Empty(FurnitureLibraryStore.Read(folder).Favorites);
                FurnitureChoice basin = All().First(c => c.Key == "basin");
                basin.Width = 620;
                basin.Elevation = 700;
                FurnitureLibraryStore.Update(folder, s => s.SaveTemplate(basin));
                FurnitureLibraryStore.Update(folder, s => s.ToggleFavorite("builtin:toilet"));

                FurnitureLibraryState state = FurnitureLibraryStore.Read(folder);
                List<FurnitureChoice> all = All();
                state.Apply(all);
                FurnitureChoice again = all.First(c => c.Key == "basin");
                Assert.True(state.IsFavorite("builtin:toilet") && again.IsCustom);
                Assert.Equal((620d, 700d, 450d), (again.Width, again.Elevation, again.Depth));

                Assert.True(state.ResetTemplate("builtin:basin"));
                Assert.False(state.ToggleFavorite("builtin:toilet"));

                File.WriteAllText(Path.Combine(folder, FurnitureLibraryStore.FileName), "{hỏng");
                Assert.Empty(FurnitureLibraryStore.Read(folder).Templates);
                FurnitureLibraryStore.Update(folder, s => s.ToggleFavorite("builtin:bed1"));
                Assert.True(File.Exists(Path.Combine(folder, FurnitureLibraryStore.FileName + ".hong"))); // giữ bản hỏng, không xóa mất
                Assert.Single(FurnitureLibraryStore.Read(folder).Favorites);
            }
            finally
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }
            }
        }

        [Fact]
        public void Queue_Steps_Skips_And_Jumps()
        {
            var queue = new FurnitureQueue(new[] { "a", "b", "c" });
            Assert.Equal("a", queue.Current);
            Assert.Equal("b", queue.Next());
            Assert.Equal("a", queue.JumpTo(0));
            Assert.Equal("c", queue.JumpTo(2));
            Assert.Null(queue.Next());
            Assert.Null(queue.Next());
            Assert.Null(new FurnitureQueue(null).Current);
        }
    }
}
