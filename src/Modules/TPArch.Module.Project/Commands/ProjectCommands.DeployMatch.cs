using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Abstractions;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Cad.AutoCAD;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Cho khớp mặt bằng và mặt cắt phòng (B5, người dùng chốt 16/11 — hai chiều): mỗi mặt cắt đã sửa tay mà lệch mô hình → hỏi
    /// [Mặt bằng theo mặt cắt (C) / Mặt cắt theo mặt bằng (B) / Bỏ qua (Q)]. C ghi cao trần / lớp / cửa đọc được vào mô hình rồi dựng lại mặt cắt; B dựng lại mặt cắt theo
    /// mô hình (bỏ phần sửa tay). Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string MatchToast = "Mặt cắt";

        [CommandMethod(ProjectCommandNames.DeployMatch)]
        public void DeployMatchCommand()
        {
            Run("cho khớp mặt bằng và mặt cắt", (doc, ed, service) =>
            {
                if (TPArch.Cad.AutoCAD.BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + TPArch.Cad.AutoCAD.BlockEditState.Message + ".");
                    return; // nét tool vẽ lúc REFEDIT / BEDIT sẽ lọt vào block đang sửa (16/11)
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                List<SectionMismatch> found = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    return ViewReader.All(tr, db).RoomDeploys.SelectMany(d => renderer.FindSectionMismatches(d.Deploy)).ToList();
                });

                if (found.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: mặt bằng và các mặt cắt phòng đang khớp nhau.");
                    TPArch.UI.Feedback.Toasts.Info("Mặt bằng và mặt cắt đang khớp", MatchToast);
                    return;
                }

                var rebuild = new HashSet<string>();
                var warnings = new List<string>();
                int toModel = 0;
                foreach (SectionMismatch m in found)
                {
                    bool readable = !m.Edits.IsEmpty;
                    ed.WriteMessage($"\nTP-Arch: {m.Title} — {SectionMatchNotice.Describe(m)}" + (m.ModelChanged ? " (mặt bằng cũng đã đổi)." : "."));
                    var options = new PromptKeywordOptions($"\n{m.Title}: cho khớp theo");
                    if (readable)
                    {
                        options.Keywords.AddKey("C", "C", "Mặt bằng theo mặt cắt");
                    }

                    options.Keywords.AddKey("B", "B", "Mặt cắt theo mặt bằng");
                    options.Keywords.AddKey("Q", "Q", "Bỏ qua");
                    options.Keywords.Default = readable ? "C" : "B";
                    options.AllowNone = true;
                    PromptResult answer = ed.GetKeywords(options);
                    if (answer.Status == PromptStatus.Cancel)
                    {
                        break;
                    }

                    string choice = answer.Status == PromptStatus.None ? options.Keywords.Default : answer.StringResult;
                    if (choice == "Q")
                    {
                        continue;
                    }

                    if (choice == "C" && readable)
                    {
                        if (!ApplySectionToModel(db, settings, project, m, warnings))
                        {
                            continue; // mô hình chưa nhận giá trị → GIỮ mặt cắt đã sửa (không dựng lại mất phần sửa tay)
                        }

                        toModel++;
                    }

                    rebuild.Add(ViewRenderer.SectionKey(m.DeployId, m.ViewKey));
                }

                if (rebuild.Count == 0)
                {
                    PrintWarnings(ed, warnings);
                    return;
                }

                // Dựng lại mặt cắt đã chọn theo mô hình (sau khi ghi mô hình nếu C) — bỏ phần sửa tay của mặt cắt đó.
                var deployIds = new HashSet<string>(found.Where(m => rebuild.Contains(ViewRenderer.SectionKey(m.DeployId, m.ViewKey))).Select(m => m.DeployId));
                db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    renderer.RebuildSections.UnionWith(rebuild);
                    foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys.Where(d => deployIds.Contains(d.Deploy.Id)))
                    {
                        renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite), deploy);
                    }

                    warnings.AddRange(renderer.Warnings.Distinct());
                });

                DeploySheetSync.Sync(db, deployIds);
                ed.Regen();
                ed.WriteMessage($"\nTP-Arch: đã cho khớp {rebuild.Count} mặt cắt" + (toModel > 0 ? $" ({toModel} theo mặt cắt — mô hình đã sửa)." : " theo mặt bằng."));
                TPArch.UI.Feedback.Toasts.Success(toModel > 0 ? "Đã sửa mặt bằng theo mặt cắt" : "Đã dựng lại mặt cắt theo mặt bằng", MatchToast);
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>
        /// Ghi thông số đọc ngược từ mặt cắt vào mô hình: cao trần / dày lớp (phòng), rộng / cao / bậu / vị trí cửa (tường). Ngoài transaction. Trả false nếu có phần chưa ghi
        /// được (cảnh báo đã thêm).
        /// </summary>
        private static bool ApplySectionToModel(Database db, ProjectSettings settings, ProjectModel project, SectionMismatch m, List<string> warnings)
        {
            bool ok = true;
            if (m.Edits.HasRoomChanges)
            {
                IRoomBuilder? rooms = ProjectRuntime.Host?.GetService<IRoomBuilder>();
                Room? room = db.Run(tr => new ViewRenderer(tr, db, settings, project).ReadRoom(m.RoomId));
                if (rooms is null || room is null)
                {
                    warnings.Add(m.Title + ": không ghi được phòng (thiếu module Nội thất / phòng đã xóa).");
                    ok = false;
                }
                else if (m.Edits.ApplyTo(room) && !rooms.SaveRoom(room, out string error))
                {
                    warnings.Add(m.Title + ": chưa ghi được phòng — " + error);
                    ok = false;
                }
            }

            if (m.Edits.Openings.Count == 0)
            {
                return ok;
            }

            IWallBuilder? walls = ProjectRuntime.Host?.GetService<IWallBuilder>();
            if (walls is null)
            {
                warnings.Add(m.Title + ": không có module Tường — chưa sửa cửa.");
                return false;
            }

            foreach (SectionOpeningEdit edit in m.Edits.Openings)
            {
                if (!walls.PlaceOpening(edit.WallId, edit.OpeningId, edit.Center ?? Vector2.Zero, edit.Width ?? 0, edit.Height ?? 0, edit.Sill ?? 0, out string error))
                {
                    warnings.Add($"{m.Title}: cửa {edit.Code} — {error}");
                    ok = false;
                }
            }

            return ok;
        }
    }
}
