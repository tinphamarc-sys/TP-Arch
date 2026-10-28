using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Project;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Đổi tầng đang vẽ bằng bàn phím (spec docs/specs/project/working-level.md): <c>TPA_LEVEL_UP</c> / <c>TPA_LEVEL_DOWN</c> lên / xuống một tầng theo cos.
    /// Lệnh trong suốt — gõ được giữa lệnh khác ('TPA_LEVEL_UP); đặt phím tắt / alias tùy người dùng. Chỉ đổi trong bộ nhớ, không ghi bản vẽ.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.LevelUp, CommandFlags.Transparent)]
        public void LevelUp() => StepLevel(+1);

        [CommandMethod(ProjectCommandNames.LevelDown, CommandFlags.Transparent)]
        public void LevelDown() => StepLevel(-1);

        private static void StepLevel(int step) => Run("đổi tầng đang vẽ", (doc, ed, service) =>
        {
            ProjectModel project = service.GetCurrent();
            string? next = LevelChoices.Step(project.Levels, project.CurrentLevelId, step);
            BuildingLevel? level = next is null ? null : project.Levels.Find(l => l.Id == next);
            if (level is null)
            {
                ed.WriteMessage(step > 0 ? "\nTP-Arch: đang ở tầng cao nhất." : "\nTP-Arch: đang ở tầng thấp nhất.");
                return;
            }

            service.SetWorkingLevel(level.Id);
            ed.WriteMessage($"\nTP-Arch: tầng đang vẽ → {level.Name} ({ProjectRules.FormatCos(level.Elevation)}).");
        });
    }
}
