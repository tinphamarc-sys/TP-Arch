using System.Collections.Generic;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>14/12: tự đánh tên trục cos trong bộ (như Bảng cao độ) + cos của bản COPY theo chỗ đặt.</summary>
    public class LevelAutoNamesTests
    {
        private static List<string> Names(params (double Cos, string Name)[] members) => LevelAutoNames.For(members);

        [Fact]
        public void Copy_Between_Levels_Renumbers_Upwards_And_Keeps_Roof()
        {
            // COPY "Tầng 2" lên giữa Tầng 2 và Tầng 3 → bản chép trùng tên → đánh lại từ đó trở lên, Mái giữ.
            List<string> names = Names((0, "Tầng 1"), (3600, "Tầng 2"), (5250, "Tầng 2"), (6900, "Tầng 3"), (10200, "Mái"));

            Assert.Equal(new[] { "Tầng 1", "Tầng 2", "Tầng 3", "Tầng 4", "Mái" }, names);
        }

        [Fact]
        public void Erase_Closes_Gap_And_Copy_Of_Roof_Upwards_Makes_Old_Roof_A_Storey()
        {
            Assert.Equal(new[] { "Tầng 1", "Tầng 2", "Mái" }, Names((0, "Tầng 1"), (6900, "Tầng 3"), (10200, "Mái")));

            // COPY Mái lên trên: Mái cũ thành tầng, bản chép trên cùng là Mái.
            Assert.Equal(new[] { "Tầng 1", "Tầng 2", "Mái" }, Names((0, "Tầng 1"), (3600, "Mái"), (7200, "Mái")));

            // Thêm tầng trên Mái (bảng / Cos đơn / COPY tầng khác lên) → Mái lên trên cùng; tên tự đặt trên Mái (Tum) giữ, Mái đứng ngay dưới.
            Assert.Equal(new[] { "Tầng 1", "Tầng 2", "Mái" }, Names((0, "Tầng 1"), (3600, "Mái"), (7200, "Tầng 4")));
            Assert.Equal(new[] { "Tầng 1", "Mái", "Tum" }, Names((0, "Tầng 1"), (3600, "Mái"), (6600, "Tum")));

            // Trên cùng không phải Mái → đánh số như các tầng khác.
            Assert.Equal(new[] { "Tầng 1", "Tầng 2", "Tầng 3" }, Names((0, "Tầng 1"), (3600, "Tầng 2"), (7200, "Tầng 2")));
        }

        [Fact]
        public void Basements_Count_Down_From_Ground_And_Base_Keeps_Its_Name()
        {
            List<string> names = Names((-6300, ""), (-3000, "Tầng 1"), (-450, "Nền"), (0, "Tầng 1"), (3600, ""));

            Assert.Equal(new[] { "Hầm 2", "Hầm 1", "Nền", "Tầng 1", "Tầng 2" }, names);
        }

        [Fact]
        public void Seed_Is_Lowest_Numbered_Name_And_Custom_Names_Are_Kept()
        {
            // Tầng thấp nhất có số → giữ làm gốc (đổi tên trục dưới cùng = đổi cả dãy).
            Assert.Equal(new[] { "Lầu 1", "Lầu 2", "Lầu 3" }, Names((0, "Lầu 1"), (3600, "Tầng 2"), (6900, "Tầng 3")));

            // Tên tự đặt không số (Tầng lửng) giữ, không chiếm số; bản chép của nó (trùng) được đánh số.
            Assert.Equal(new[] { "Tầng 1", "Tầng lửng", "Tầng 2", "Tầng 3" },
                Names((0, "Tầng 1"), (1800, "Tầng lửng"), (3600, "Tầng 2"), (5400, "Tầng lửng")));

            // Bộ không tên (Quét, Cos đơn) → Tầng 1, 2…
            Assert.Equal(new[] { "Tầng 1", "Tầng 2" }, Names((0, ""), (3300, "")));
        }

        [Fact]
        public void Same_Cos_Shares_A_Name_And_Empty_Input_Gives_Nothing()
        {
            Assert.Equal(new[] { "Tầng 1", "Tầng 2", "Tầng 2" }, Names((0, "Tầng 1"), (3600, "Tầng 2"), (3600, "")));
            Assert.Empty(LevelAutoNames.For(new List<(double, string)>()));
        }

        [Fact]
        public void Copy_Shift_Is_Measured_Along_Up_At_Line_Middle()
        {
            var source = new Segment2(new Vector2(0, 3600), new Vector2(10000, 3600));

            Assert.Equal(1650, LevelSets.CopyShift(source, new Segment2(new Vector2(500, 5250), new Vector2(10500, 5250)), new Vector2(0, 1)));
            Assert.Equal(0, LevelSets.CopyShift(source, new Segment2(new Vector2(20000, 3600), new Vector2(30000, 3600)), new Vector2(0, 1)));
            Assert.Equal(-1650, LevelSets.CopyShift(source, new Segment2(new Vector2(0, 1950.0004), new Vector2(10000, 1950.0004)), new Vector2(0, 1)));
        }

        [Fact]
        public void AutoName_Round_Trips_And_Old_Axes_Are_Off()
        {
            var axis = new LevelAxis { Id = "a", Cos = 0, AutoName = true };
            Assert.True(LevelAxisRules.Serializer.Unwrap(LevelAxisRules.Serializer.Wrap(axis)).AutoName);
            Assert.DoesNotContain("autoName", LevelAxisRules.Serializer.Wrap(new LevelAxis { Id = "x" }).Payload);
            Assert.False(new LevelAxis().AutoName);
        }
    }
}
