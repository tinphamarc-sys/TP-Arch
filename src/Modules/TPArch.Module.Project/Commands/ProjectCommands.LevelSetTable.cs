using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.Feedback;
using Tolerance = TPArch.Core.Geometry.Tolerance;

namespace TPArch.Module.Project.Commands
{
    public sealed partial class ProjectCommands
    {
        /// <summary>
        /// Nút Bảng cao độ trên mini panel của trục cos RIÊNG (14/12, người dùng: "bảng cao độ trong minitab chưa đồng bộ với hệ đang chọn" — như bảng đầy đủ của lưới Riêng):
        /// mở Bảng cao độ với các cao độ của BỘ đang chọn (trục Riêng cùng ±0.000, cùng cột). Lưu → đổi tên / cos từng trục, dòng xóa → xóa trục (kèm ký hiệu), dòng thêm → trục mới
        /// chép từ trục gần nhất của bộ. Bảng cao độ dự án giữ nguyên. Một bước UNDO. Trục Đồng bộ (theo tầng còn trong bảng) → false: bên gọi mở Bảng cao độ dự án.
        /// </summary>
        private static bool EditLevelSet(Document doc, Editor ed, ProjectService service, long target)
        {
            Database db = doc.Database;
            if (!db.TryGetObjectId(new Handle(target), out ObjectId id) || id.IsErased)
            {
                return false;
            }

            ProjectModel project = service.GetCurrent();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            bool Follows(LevelAxis a) => a.Synced && project.Levels.Any(l => l.Id == a.LevelId);
            List<(ObjectId Id, LevelAxis Axis)>? own = db.Run(tr =>
                !(LevelAxes.TryRead(tr, tr.GetObject(id, OpenMode.ForRead)) is LevelAxis axis) || Follows(axis)
                    ? null
                    : LevelAxes.SetOf(tr, db, id, axis, settings.DrawingScale).Where(m => !Follows(m.Axis)).ToList());
            if (own is null || own.Count == 0)
            {
                return false;
            }

            List<BuildingLevel> levels = LevelSets.Levels(own.Select(m => (m.Axis.Cos, m.Axis.Name ?? string.Empty)));
            for (int i = 0; i < levels.Count; i++)
            {
                levels[i].Id = "set-" + i;
            }

            ProjectModel model = project.Clone();
            model.Levels = levels;
            model.CurrentLevelId = string.Empty;
            var dialog = new LevelsDialog(new LevelsDialogViewModel(model, setMode: true));
            if (Application.ShowModalWindow(dialog) != true || dialog.Result is null)
            {
                return true;
            }

            List<BuildingLevel> rows = dialog.Result.Levels;
            (int changed, int added, int removed, bool renamed) = db.Run(tr =>
            {
                var context = new LevelAxisContext(settings, project, LevelAxes.ReadLook(tr, db));
                var members = new List<(ObjectId Id, LevelAxis Axis, Segment2 Line, Vector2 Up, double Cos)>(); // hình + cos TRƯỚC khi sửa (trục mới chép theo)
                foreach ((ObjectId memberId, LevelAxis _) in own)
                {
                    if (!memberId.IsErased && tr.GetObject(memberId, OpenMode.ForRead) is Polyline line && LevelAxes.TryRead(tr, line) is LevelAxis fresh)
                    {
                        members.Add((memberId, fresh, LevelAxes.LineOf(line), LevelAxes.UpOf(line, fresh), fresh.Cos));
                    }
                }

                int edits = 0;
                int erased = 0;
                foreach (BuildingLevel level in levels)
                {
                    BuildingLevel? row = rows.Find(r => r.Id == level.Id);
                    foreach ((ObjectId memberId, LevelAxis axis, Segment2 _, Vector2 _, double _) in members.Where(m => Math.Abs(Math.Round(m.Cos, 3) - level.Elevation) < Tolerance.Length))
                    {
                        if (row is null)
                        {
                            var line = (Polyline)tr.GetObject(memberId, OpenMode.ForWrite, false, true);
                            LevelAxes.EraseParts(tr, db, line); // dòng bị xóa → xóa trục + ký hiệu
                            line.Erase();
                            erased++;
                            continue;
                        }

                        double shift = row.Elevation - axis.Cos;
                        string name = (row.Name ?? string.Empty).Trim();
                        bool rename = !string.Equals(name, axis.Name ?? string.Empty, StringComparison.Ordinal);
                        if (Math.Abs(shift) >= Tolerance.Length || rename)
                        {
                            axis.LevelId = string.Empty; // trục theo tầng đã xóa → cos riêng
                            LevelAxes.Shift(tr, db, context, memberId, axis, shift, rename ? name : null);
                            edits++;
                        }
                    }
                }

                var created = new List<ObjectId>();
                foreach (BuildingLevel row in rows.Where(r => levels.All(l => l.Id != r.Id)))
                {
                    if (members.Count == 0)
                    {
                        break;
                    }

                    (ObjectId _, LevelAxis template, Segment2 line, Vector2 up, double cos) = members.OrderBy(m => Math.Abs(m.Cos - row.Elevation)).First();
                    LevelAxis axis = template.Clone();
                    axis.Id = Guid.NewGuid().ToString("D");
                    axis.LevelId = string.Empty;
                    axis.Cos = row.Elevation;
                    axis.Name = (row.Name ?? string.Empty).Trim();
                    axis.Mark = 0;
                    axis.NameText = 0;
                    axis.StartMark = 0;
                    axis.EndMark = 0;
                    Vector2 move = up * ((row.Elevation - cos) * template.PerCos);
                    var draft = new LevelAxisDraft { Axis = axis, Line = new Segment2(line.Start + move, line.End + move) };
                    created.Add(LevelAxes.Create(tr, db, context, draft)); // nét mới cùng dài, cùng ký hiệu với trục gần nhất của bộ
                }

                LevelAxes.Register(tr, db, created);
                bool overridden = false;
                if (LevelAutoNaming.RenumberAll(tr, db, context) > 0) // bộ Tự đánh tên: tên theo cos ngay khi lưu bảng (như COPY / xóa trục)
                {
                    var names = new HashSet<string>(LevelAxes.All(tr, db).Select(a => a.Axis.Name ?? string.Empty), StringComparer.Ordinal);
                    overridden = rows.Any(r => (r.Name ?? string.Empty).Trim().Length > 0 && !names.Contains((r.Name ?? string.Empty).Trim()));
                }

                if (context.LookChanged)
                {
                    LevelAxes.WriteLook(tr, db, context.Look);
                }

                return (edits, created.Count, erased, overridden);
            });

            var parts = new List<string>();
            if (changed > 0)
            {
                parts.Add($"đổi {changed}");
            }

            if (added > 0)
            {
                parts.Add($"thêm {added}");
            }

            if (removed > 0)
            {
                parts.Add($"xóa {removed}");
            }

            string message = parts.Count == 0 ? "Bộ trục cos không đổi" : "Bộ trục cos: " + string.Join(", ", parts) + " trục";
            ed.WriteMessage($"\nTP-Arch: {message}.");
            Toasts.Success(message, "levelaxis");
            if (renamed)
            {
                Toasts.Warning("Đang tự đánh tên theo cos — bỏ ô Tự đánh trên mini panel để đặt tên riêng", "levelaxis");
            }

            if (!id.IsErased)
            {
                ShowLevelAxisPanel(doc, id);
            }

            return true;
        }
    }
}
