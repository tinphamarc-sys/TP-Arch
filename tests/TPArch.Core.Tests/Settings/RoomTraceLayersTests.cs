using System.Linq;
using TPArch.Core.Settings;
using Xunit;

namespace TPArch.Core.Tests.Settings
{
    /// <summary>Layer bỏ qua khi dò vùng kín nét CAD làm phòng (24/12: chỉ trần vẽ trước làm phòng 12,00 m² đọc ra 11,17 m²).</summary>
    public class RoomTraceLayersTests
    {
        [Fact]
        public void Standard_Layers_That_Never_Bound_A_Room_Are_Skipped()
        {
            var skipped = LayerIds.SkippedForRooms(TestStandards.Load());

            foreach (string layer in new[] { "A_Phao", "A_Len", "A_Furniture", "A_Grid", "A_Dim", "A_Text", "A_Symbol", "A_Hatch", "A_Tran_GiatCap", "A_Tran_KheRem", "A_Tran_LED" })
            {
                Assert.Contains(layer, skipped);
            }

            foreach (string layer in new[] { "A_Wall", "A_Structure slab", "A_Door and Window", "A_illustrator", "A_Border", "A_Wood", "0" })
            {
                Assert.DoesNotContain(layer, skipped);
            }

            Assert.Equal(skipped.Count, skipped.Distinct().Count());
        }

        [Fact]
        public void A_Layer_Shared_With_Walls_Or_Layer_Zero_Is_Never_Skipped()
        {
            var settings = TestStandards.Load();
            string wall = settings.GetLayer(LayerIds.WallEdge).Layer;
            settings.GetLayer(LayerIds.Skirting).Layer = wall.ToUpperInvariant();
            settings.GetLayer(LayerIds.Furniture).Layer = "0";
            settings.GetLayer(LayerIds.Cornice).Layer = string.Empty;

            var skipped = LayerIds.SkippedForRooms(settings);

            Assert.DoesNotContain(wall.ToUpperInvariant(), skipped);
            Assert.DoesNotContain("0", skipped);
            Assert.DoesNotContain(string.Empty, skipped);
            Assert.Contains("A_Grid", skipped);
        }

        [Fact]
        public void Missing_Settings_Skip_Nothing()
        {
            Assert.Empty(LayerIds.SkippedForRooms(null!));
            Assert.Empty(LayerIds.SkippedForRooms(new ProjectSettings()));
        }
    }
}
