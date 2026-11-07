namespace TPArch.Core.Settings
{
    /// <summary>Các quy tắc tính từ cài đặt. Spec: docs/specs/settings/settings-data.md</summary>
    public static class SettingsRules
    {
        /// <summary>Cao chữ trong bản vẽ (mm) = cao chữ trên giấy × tỷ lệ. 1:50, 2.5 mm → 125.</summary>
        public static double TextHeight(ProjectSettings settings) =>
            settings.PaperTextHeightMm * settings.DrawingScale;

        /// <summary>Chiều cao tường tự tính = sàn trên − chân tường − cao dầm (không xét chế độ nhập tay).</summary>
        public static double ComputedWallHeight(LevelSettings levels) =>
            levels.UpperSlabElevation - levels.WallBaseElevation - levels.BeamDepth;

        /// <summary>Chiều cao tường mặc định của dự án: giá trị nhập tay nếu bật, ngược lại tự tính.</summary>
        public static double WallHeight(ProjectSettings settings) =>
            settings.WallHeight.Manual ? settings.WallHeight.ManualValue : ComputedWallHeight(settings.Levels);

        /// <summary>Cao độ đáy dầm = sàn trên − cao dầm.</summary>
        public static double BeamBottomElevation(LevelSettings levels) =>
            levels.UpperSlabElevation - levels.BeamDepth;
    }
}
