using System;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Cài đặt cho module Tường, cao độ lấy theo **tầng đang vẽ** của khung công trình (ADR-0006): chân tường = cos tầng,
    /// sàn trên = cos tầng trên, dầm = cao dầm tầng. Nhờ vậy mọi công thức cũ (SettingsRules.WallHeight, WallTemplate)
    /// tự dùng số của tầng mà không phải sửa.
    /// </summary>
    internal sealed class LevelAwareSettings : ISettingsService
    {
        private readonly ISettingsService _inner;
        private readonly IProjectService _project;

        public LevelAwareSettings(ISettingsService inner, IProjectService project)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            _project = project ?? throw new ArgumentNullException(nameof(project));
            _inner.Changed += (sender, args) => Changed?.Invoke(this, EventArgs.Empty);
            _project.Changed += (sender, args) => Changed?.Invoke(this, EventArgs.Empty);
        }

        public event EventHandler? Changed;

        public bool CurrentDrawingHasSettings => _inner.CurrentDrawingHasSettings;

        public ProjectSettings GetDefaults() => _inner.GetDefaults();

        public void RaiseChanged() => _inner.RaiseChanged();

        public string SaveShared(ProjectSettings settings) => _inner.SaveShared(settings);

        public ProjectSettings GetCurrent()
        {
            ProjectSettings settings = _inner.GetCurrent();
            ProjectModel project = _project.GetCurrent();
            BuildingLevel? level = project.CurrentLevel;
            if (level != null)
            {
                settings.Levels = ProjectRules.ToLevelSettings(project, level);
            }

            return settings;
        }

        /// <summary>Cài đặt với cao độ của tầng <paramref name="levelId"/>; null nếu tầng không còn trong khung công trình.</summary>
        public ProjectSettings? GetForLevel(string levelId)
        {
            ProjectModel project = _project.GetCurrent();
            BuildingLevel? level = project.Levels.Find(l => l.Id == levelId);
            if (level is null)
            {
                return null;
            }

            ProjectSettings settings = _inner.GetCurrent();
            settings.Levels = ProjectRules.ToLevelSettings(project, level);
            return settings;
        }

        /// <summary>
        /// Cài đặt để vẽ CHÚ THÍCH (dim tạm, chữ hình tạm) theo tỷ lệ tầng (B6c2): <paramref name="levelId"/> = tầng của đối tượng đang sửa; null = tầng đang vẽ.
        /// </summary>
        public ProjectSettings ForAnnotation(string? levelId)
        {
            ProjectModel project = _project.GetCurrent(); // đọc một lần (gọi thường xuyên từ grip / dim tạm); cao độ tầng không cần cho chữ
            return LevelScales.ForLevel(_inner.GetCurrent(), project, levelId ?? project.CurrentLevelId);
        }

        /// <summary>Tên tầng đang vẽ (để tab Shop Tường ghi "theo Tầng 2").</summary>
        public string CurrentLevelName => _project.GetCurrent().CurrentLevel?.Name ?? string.Empty;
    }
}
