using System.Collections.Generic;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    /// <summary>Dòng tóm tắt thẻ cao độ đã lưu (kiểu C 15/12).</summary>
    public class PersonalLevelLibraryTests
    {
        [Fact]
        public void CardSummary_Shows_Count_And_Typical_Floor_Height()
        {
            var levels = new List<BuildingLevel>
            {
                new BuildingLevel("Tầng 1", 0),
                new BuildingLevel("Tầng 2", 3600),
                new BuildingLevel("Tầng 3", 7200),
                new BuildingLevel("Tầng 4", 10800),
                new BuildingLevel("Mái", 13500),
            };

            Assert.Equal("5 cao độ · tầng 3 600", PersonalLevelLibrary.CardSummary(levels));
        }

        [Fact]
        public void CardSummary_Ties_Take_Larger_Height_And_Single_Shows_Cos()
        {
            var tie = new List<BuildingLevel> { new BuildingLevel("A", 0), new BuildingLevel("B", 3300), new BuildingLevel("C", 6900) };
            Assert.Equal("3 cao độ · tầng 3 600", PersonalLevelLibrary.CardSummary(tie));
            Assert.Equal("Trống", PersonalLevelLibrary.CardSummary(new List<BuildingLevel>()));
            Assert.StartsWith("1 cao độ · ", PersonalLevelLibrary.CardSummary(new List<BuildingLevel> { new BuildingLevel("A", 0) }));
        }
    }
}
