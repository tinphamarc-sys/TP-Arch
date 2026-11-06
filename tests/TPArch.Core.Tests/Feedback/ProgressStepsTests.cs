using System.Linq;
using TPArch.Core.Feedback;
using Xunit;

namespace TPArch.Core.Tests.Feedback
{
    public class ProgressStepsTests
    {
        [Fact]
        public void Small_Jobs_Are_Not_Shown()
        {
            Assert.False(new ProgressSteps(ProgressSteps.MinTotal - 1).Visible);
            Assert.True(new ProgressSteps(ProgressSteps.MinTotal).Visible);
            Assert.False(new ProgressSteps(-5).Visible);
        }

        [Fact]
        public void Reports_About_Every_Percent_And_Sums_To_Total()
        {
            var steps = new ProgressSteps(1000);
            int[] reports = Enumerable.Range(0, 1000).Select(_ => steps.Tick()).ToArray();

            Assert.Equal(10, steps.Stride);
            Assert.Equal(100, reports.Count(r => r > 0));
            Assert.Equal(1000, reports.Sum());
            Assert.Equal(1000, steps.Done);
        }

        [Fact]
        public void Last_Tick_Flushes_Remainder()
        {
            var steps = new ProgressSteps(205);
            int sum = Enumerable.Range(0, 205).Sum(_ => steps.Tick());

            Assert.Equal(205, sum);
        }

        [Fact]
        public void Ticks_Past_Total_Do_Nothing()
        {
            var steps = new ProgressSteps(2);
            steps.Tick();
            steps.Tick();

            Assert.Equal(0, steps.Tick());
            Assert.Equal(2, steps.Done);
        }
    }
}
