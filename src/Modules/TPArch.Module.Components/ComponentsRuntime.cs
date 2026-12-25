using System;
using System.Collections.Generic;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Module.Components.Services;

namespace TPArch.Module.Components
{
    /// <summary>Dịch vụ dùng chung cho lệnh / panel. Gán trong <see cref="ComponentsModule.Initialize"/>.</summary>
    internal static class ComponentsRuntime
    {
        public static ISettingsService? Settings { get; set; }

        public static IProjectService? Project { get; set; }

        public static ITpaLogger? Logger { get; set; }

        /// <summary>Host — lấy dịch vụ module khác lúc chạy lệnh (vd. <c>IGroupBlockEditor</c>: tự mở block tầng, ADR-0022 B3).</summary>
        public static ITpaHost? Host { get; set; }

        public static ColumnTypeStore? ColumnTypes { get; set; }

        public static ColumnQuickPanelHost? ColumnPanel { get; set; }

        public static BeamTypeStore? BeamTypes { get; set; }

        public static SlabTypeStore? SlabTypes { get; set; }

        public static SlabQuickPanelHost? SlabPanel { get; set; }

        /// <summary>Thay đổi chờ lệnh TPA_SLAB_QUICKEDIT.</summary>
        public static SlabQuickPatch? PendingSlabPatch { get; set; }

        public static BeamQuickPanelHost? BeamPanel { get; set; }

        /// <summary>Thay đổi chờ lệnh TPA_BEAM_QUICKEDIT.</summary>
        public static BeamQuickPatch? PendingBeamPatch { get; set; }

        /// <summary>Thay đổi chờ lệnh TPA_COLUMN_QUICKEDIT áp (mini panel đặt rồi gửi lệnh).</summary>
        public static ColumnQuickPatch? PendingColumnPatch { get; set; }

        /// <summary>Bảng nhỏ của cấu kiện vẽ rời trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md).</summary>
        public static SectionPartPanelHost? PartPanel { get; set; }

        /// <summary>Thay đổi chờ lệnh TPA_PART_EDIT — hàng đợi: gõ hai số liền nhau thì lệnh áp cả hai.</summary>
        public static List<SectionPartPatch> PendingPartPatches { get; } = new List<SectionPartPatch>();

        public static ProjectSettings CurrentSettings()
        {
            try
            {
                return Settings?.GetCurrent() ?? new ProjectSettings();
            }
            catch (Exception)
            {
                return new ProjectSettings();
            }
        }

        /// <summary>Cài đặt theo tỷ lệ của tầng đang vẽ — chữ hình tạm khi đặt cột / dầm (B6c2).</summary>
        public static ProjectSettings Working(ProjectSettings settings)
        {
            try
            {
                return LevelScales.Working(settings, Project?.GetCurrent());
            }
            catch (Exception)
            {
                return settings;
            }
        }

        /// <summary>Tầng đang vẽ: id, cos chân (cos tầng), cos sàn tầng trên. Không có module Công trình → theo Cài đặt.</summary>
        public static LevelSpan CurrentLevel()
        {
            try
            {
                ProjectModel? project = Project?.GetCurrent();
                BuildingLevel? level = project?.CurrentLevel;
                if (project != null && level != null)
                {
                    return From(level.Id, level.Name, ProjectRules.ToLevelSettings(project, level));
                }
            }
            catch (Exception ex)
            {
                Logger?.Error("Không đọc được tầng đang vẽ — dùng cao độ ở Cài đặt.", ex);
            }

            LevelSettings levels = CurrentSettings().Levels;
            return From(levels.LevelId, string.Empty, levels);
        }

        /// <summary>Cao độ của tầng theo id (để cập nhật cột khi khung công trình đổi); không còn tầng → null.</summary>
        public static LevelSpan? LevelById(string levelId, Dictionary<string, LevelSpan?> cache)
        {
            if (string.IsNullOrEmpty(levelId))
            {
                return null;
            }

            if (cache.TryGetValue(levelId, out LevelSpan? cached))
            {
                return cached;
            }

            LevelSpan? result = null;
            ProjectModel? project = Project?.GetCurrent();
            BuildingLevel? level = project?.Levels.Find(l => l.Id == levelId);
            if (project != null && level != null)
            {
                result = From(level.Id, level.Name, ProjectRules.ToLevelSettings(project, level));
            }

            cache[levelId] = result;
            return result;
        }

        private static LevelSpan From(string id, string name, LevelSettings levels) =>
            new LevelSpan(id ?? string.Empty, name ?? string.Empty, levels.WallBaseElevation, levels.UpperSlabElevation);
    }

    /// <summary>Một tầng: id, tên, cos chân, cos sàn tầng trên (mm).</summary>
    internal sealed class LevelSpan
    {
        public LevelSpan(string id, string name, double bottom, double top)
        {
            Id = id;
            Name = name;
            Bottom = bottom;
            Top = top;
        }

        public string Id { get; }

        public string Name { get; }

        public double Bottom { get; }

        public double Top { get; }
    }
}
