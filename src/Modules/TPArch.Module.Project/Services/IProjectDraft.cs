using System;
using System.Collections.Generic;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Phần dịch vụ Công trình mà tab dùng (không có kiểu AutoCAD → ViewModel test / đọc được độc lập, rule wpf-mvvm).
    /// <see cref="Pending"/> = bản nháp đang sửa trên tab; null = tab đang khớp bản vẽ.
    /// </summary>
    internal interface IProjectDraft
    {
        ProjectModel GetCurrent();

        bool CurrentDrawingHasProject { get; }

        ProjectModel? Pending { get; set; }

        ScenarioRequest? PendingScenario { get; set; }

        string PendingTemplate { get; set; }

        IReadOnlyList<ViewTemplate> LoadTemplates();

        void SetWorkingLevel(string levelId);

        event EventHandler? Changed;
    }
}
