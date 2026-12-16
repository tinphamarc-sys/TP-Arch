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
