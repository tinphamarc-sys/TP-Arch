using System.Collections.Generic;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Tầng đang vẽ đi theo khung mặt bằng đang xem + danh sách / bước tầng của ô chọn tầng.</summary>
    public class LevelFollowTests
    {
        [Fact]
        public void Entering_A_Frame_Switches_Once_Then_Manual_Choice_Is_Kept()
        {
            var follow = new LevelFollow();
            Assert.Equal("T2", follow.Update("T2", "T1"));   // mở bản vẽ, đang xem mặt bằng tầng 2
            Assert.Null(follow.Update("T2", "T3"));          // vẫn trong khung tầng 2, người dùng chọn tay tầng 3 → giữ
            Assert.Null(follow.Update(null, "T3"));          // ra vùng trống → giữ
            Assert.Equal("T2", follow.Update("T2", "T3"));   // bước lại vào khung tầng 2 → đổi
            Assert.Equal("T1", follow.Update("T1", "T2"));   // sang khung tầng 1
        }

        [Fact]
        public void Frame_Of_Current_Level_Or_Reset_Behaves()
        {
            var follow = new LevelFollow();
            Assert.Null(follow.Update("T1", "T1"));
            follow.Reset();
            Assert.Equal("T1", follow.Update("T1", "T2"));
            Assert.Null(follow.Update("", "T2"));
        }

        [Fact]
        public void Choices_Are_Top_Down_And_Step_Moves_By_Elevation()
        {
            var levels = new List<BuildingLevel>
            {
                new BuildingLevel("Tầng 1", 0) { Id = "T1" },
                new BuildingLevel("Hầm 1", -3000) { Id = "H1" },
                new BuildingLevel("Tầng 2", 3600) { Id = "T2" },
            };

            var choices = LevelChoices.TopDown(levels);
            Assert.Equal(new[] { "T2", "T1", "H1" }, new[] { choices[0].Id, choices[1].Id, choices[2].Id });
            Assert.Equal("±0.000", choices[1].Cos);
            Assert.Equal("T2", LevelChoices.Step(levels, "T1", +1));
            Assert.Equal("H1", LevelChoices.Step(levels, "T1", -1));
            Assert.Null(LevelChoices.Step(levels, "T2", +1));
            Assert.Null(LevelChoices.Step(levels, "X", +1));
        }
    }
}
