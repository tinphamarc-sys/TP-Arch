using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Project;
using Xunit;

namespace TPArch.Core.Tests.Project
{
    public class WorkflowProgressTests
    {
        [Fact]
        public void New_Drawing_Starts_At_Project_Info()
        {
            IReadOnlyList<WorkflowStep> steps = WorkflowProgress.Evaluate(new WorkflowFacts());

            Assert.Equal(8, steps.Count);
            Assert.Equal(WorkflowStepState.Current, steps[0].State);
            Assert.All(steps.Skip(1), s => Assert.Equal(WorkflowStepState.Todo, s.State));
            Assert.Equal(0, WorkflowProgress.DoneCount(steps));
        }

        [Fact]
        public void First_Missing_Step_Is_Current()
        {
            var facts = new WorkflowFacts { HasProjectInfo = true, Levels = 4, GridAxes = 9, Walls = 12, Doors = 3 };
            IReadOnlyList<WorkflowStep> steps = WorkflowProgress.Evaluate(facts);

            Assert.Equal(4, WorkflowProgress.DoneCount(steps));
            Assert.Equal("Cột, dầm, sàn", steps.Single(s => s.State == WorkflowStepState.Current).Name);
            Assert.Equal("12 tường, 3 cửa", steps[3].Note);
            Assert.Equal("4 tầng", steps[1].Note);
            Assert.Equal("Chưa có", steps[4].Note);
        }

        [Fact]
        public void Steps_Open_The_Right_Tabs()
        {
            IReadOnlyList<WorkflowStep> steps = WorkflowProgress.Evaluate(new WorkflowFacts());

            Assert.Equal(new[] { "project", "levels", "levels", "walls", "components", "interior", "views", "publish" }, steps.Select(s => s.TabId));
        }

        [Fact]
        public void Done_Steps_Stay_Done_When_Earlier_Step_Missing()
        {
            var facts = new WorkflowFacts { Walls = 5, Sheets = 2 };
            IReadOnlyList<WorkflowStep> steps = WorkflowProgress.Evaluate(facts);

            Assert.Equal(WorkflowStepState.Current, steps[0].State);
            Assert.Equal(WorkflowStepState.Done, steps[3].State);
            Assert.Equal(WorkflowStepState.Done, steps[7].State);
        }
    }
}
