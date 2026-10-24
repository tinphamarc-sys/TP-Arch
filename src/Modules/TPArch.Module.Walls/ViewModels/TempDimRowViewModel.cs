using System.Collections.Generic;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một lựa chọn bước nhảy (mm).</summary>
    public sealed class StepOption
    {
        private StepOption(double value, string label)
        {
            Value = value;
            Label = label;
        }

        public static IReadOnlyList<StepOption> All { get; } = new[]
        {
            new StepOption(0, "tắt"), new StepOption(1, "1"), new StepOption(5, "5"), new StepOption(10, "10"), new StepOption(15, "15"),
            new StepOption(20, "20"), new StepOption(25, "25"), new StepOption(50, "50"), new StepOption(100, "100"),
        };

        public double Value { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }
}
