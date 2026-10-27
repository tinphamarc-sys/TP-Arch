namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Một phím trên dòng nhắc phím của tab (vd. "F" — "lật").</summary>
    public sealed class KeyHintItem
    {
        public KeyHintItem(string key, string text)
        {
            Key = key ?? string.Empty;
            Text = text ?? string.Empty;
        }

        public string Key { get; }

        public string Text { get; }
    }
}
