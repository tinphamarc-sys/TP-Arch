namespace TPArch.Module.Components.ViewModels
{
    /// <summary>Một lựa chọn trong ComboBox: giá trị lưu (<see cref="Value"/>) + chữ hiển thị (<see cref="Label"/>).</summary>
    public sealed class OptionItem
    {
        public OptionItem(string value, string label)
        {
            Value = value;
            Label = label;
        }

        public string Value { get; }

        public string Label { get; }

        public override string ToString() => Label;
    }
}
