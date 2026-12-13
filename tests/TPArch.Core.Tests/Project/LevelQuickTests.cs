using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class LevelQuickTests
    {
        [Fact]
        public void Heights_Build_Levels_From_First_Cos_With_Roof_On_Top()
        {
            List<BuildingLevel>? levels = LevelQuick.Build(new LevelQuickInput { Heights = "3600 2x3300", FirstCos = "-0.450", FirstName = "Tầng 1" }, out string error);

            Assert.NotNull(levels);
            Assert.Equal(string.Empty, error);
            Assert.Equal(new[] { -450.0, 3150, 6450, 9750 }, levels!.Select(l => l.Elevation));
            Assert.Equal(new[] { "Tầng 1", "Tầng 2", "Tầng 3", "Mái" }, levels.Select(l => l.Name));
            Assert.All(levels, l => Assert.Equal(string.Empty, l.Id)); // bộ cos Riêng — không phải tầng của Bảng cao độ
        }

        [Fact]
        public void Empty_Heights_Give_One_Level_At_Zero()
        {
            List<BuildingLevel>? levels = LevelQuick.Build(new LevelQuickInput { Heights = " ", FirstCos = string.Empty, FirstName = string.Empty }, out _);

            Assert.Single(levels!);
            Assert.Equal(0, levels![0].Elevation);
            Assert.Equal("Tầng 1", levels[0].Name);
        }

        [Fact]
        public void Wrong_Input_Names_The_Field()
        {
            Assert.Null(LevelQuick.Build(new LevelQuickInput { Heights = "3600 abc" }, out string error));
            Assert.StartsWith("Cao tầng:", error);
            Assert.Null(LevelQuick.Build(new LevelQuickInput { Heights = "3600", FirstCos = "cao" }, out error));
            Assert.StartsWith("Cos đầu:", error);
        }

        [Fact]
        public void Names_Continue_Own_Style()
        {
            Assert.Equal(new[] { "L1", "L2", "Mái" }, LevelQuick.Names("L1", 3));
            Assert.Equal(new[] { "Trệt" }, LevelQuick.Names("Trệt", 1));
        }

        [Fact]
        public void Describe_Round_Trips_Generated_Levels_Only()
        {
            List<BuildingLevel> levels = LevelQuick.Build(new LevelQuickInput { Heights = "3x3300", FirstCos = "±0.000", FirstName = "Tầng 1" }, out _)!;

            LevelQuickInput? input = LevelQuick.Describe(levels);
            Assert.NotNull(input);
            Assert.Equal("3x3300", input!.Heights);
            Assert.Equal("±0.000", input.FirstCos);
            Assert.Equal("Tầng 1", input.FirstName);

            levels[1].Name = "Lửng"; // tên tự đặt → bảng vẽ nguyên mẫu (ba ô mờ)
            Assert.Null(LevelQuick.Describe(levels));
            Assert.Null(LevelQuick.Describe(new List<BuildingLevel>()));
        }

        [Fact]
        public void Level_Axis_Scale_Defaults_To_Drawing_Scale_And_Round_Trips()
        {
            var axis = new LevelAxis { Id = "a", Cos = 3300 };
            Assert.Equal(50, axis.ScaleOr(50));
            Assert.Equal(100, axis.ScaleOr(0));

            axis.Scale = 200;
            DataEnvelope envelope = LevelAxisRules.Serializer.Wrap(axis);
            LevelAxis back = LevelAxisRules.Serializer.Unwrap(envelope);
            Assert.Equal(200, back.Scale);
            Assert.Equal(200, back.ScaleOr(50));
        }
    }
}
