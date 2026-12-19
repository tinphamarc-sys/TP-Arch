namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>Chip tỷ lệ của tab ⚙ Tiêu chuẩn (kiểu C 15/12): mẫu số + chữ "1/100"; 0 = "Khác" (gõ số).</summary>
    public sealed class ScaleChoice
    {
        public ScaleChoice(double value, string label)
        {
            Value = value;
            Label = label;
        }

        public double Value { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }
}

namespace TPArch.Module.Settings.ViewModels
{
    /// <summary>Mục ô Số lẻ (19/12): số chữ số lẻ + chữ như bảng UNITS ("0.00").</summary>
    public sealed class UnitPrecisionChoice
    {
        public UnitPrecisionChoice(int value, string label)
        {
            Value = value;
            Label = label;
        }

        public int Value { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }
}
