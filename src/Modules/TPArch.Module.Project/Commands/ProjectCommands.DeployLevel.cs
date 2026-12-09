using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_ROOM_DEPLOY_LEVEL — áp thay đổi từ mini panel ký hiệu cao độ trên mặt cắt phòng (25/11, spec room-deploy câu 22, chặng C1; luật áp Core <see cref="LevelMarkRules.Apply"/>).
    /// Chữ người dùng sửa thẳng trên ký hiệu (EATTEDIT) được đọc ngược vào thiết lập trước; ký hiệu chưa bị dời / xoay / phóng / đổi layer → vẽ lại theo panel, đã dời → giữ chỗ.
    /// Đồng bộ → vẽ lại mọi bộ; Riêng → chỉ bộ đang sửa. Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.RoomDeployLevel, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RoomDeployLevelCommand()
        {
            Run("sửa ký hiệu cao độ", (doc, ed, service) =>
            {
                DeployLevelPanelHost? panel = ProjectRuntime.LevelPanel;
                List<DeployLevelPatch> patches = panel?.TakePending() ?? new List<DeployLevelPatch>();
                if (panel is null || patches.Count == 0 || !ReferenceEquals(panel.Owner, doc))
                {
                    ed.WriteMessage("\nTP-Arch: bấm chọn một ký hiệu cao độ trên mặt cắt phòng rồi sửa ở mini panel.");
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                var redrawn = new List<string>();
                DeployLevelPatch last = patches[patches.Count - 1];
                (bool found, ObjectId selected) = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    ViewSet set = ViewReader.All(tr, db);
                    List<(ObjectId Id, RoomDeploy Deploy)> all = set.RoomDeploys;
                    (ObjectId Id, RoomDeploy Deploy) target = all.FirstOrDefault(d => d.Id.Handle.Value == last.Anchor);
                    if (target.Deploy is null)
                    {
                        return (false, ObjectId.Null);
                    }

                    List<List<DeployLevelMarkSetting>> lists = all.Select(d => d.Deploy.LevelMarks).ToList();
                    bool shared = false;
                    string? sharedTemplate = null; // đổi mẫu CHUNG mặt cắt → trục cos + mặt cắt công trình theo (07/12, mục 31)
                    ObjectId markId = FindLevelMark(tr, db, target.Deploy, last.View, last.Kind);
                    if (!markId.IsNull && tr.GetObject(markId, OpenMode.ForRead) is BlockReference mark)
                    {
                        // Chữ sửa thẳng trên ký hiệu (EATTEDIT) → nhận vào thiết lập trước (mục 29 / ADR-0011: đọc lại sửa của người dùng, không ghi đè im lặng).
                        Room? room = renderer.ReadRoom(target.Deploy.RoomId);
                        string autoName = room is null ? string.Empty : AutoLevelName(project, room, last.Kind);
                        LevelMarkLook look = LevelMarkRules.Resolve(target.Deploy.LevelMarks, last.View, last.Kind, last.Elevation, ProjectRules.FormatCos(last.Elevation), autoName);
                        Dictionary<string, string> typed = MarkAttributes(tr, mark);
                        var adopt = new LevelMarkEdit { View = last.View, Kind = last.Kind, Elevation = last.Elevation, OwnMode = look.Own };
                        if (typed.TryGetValue(LevelMarkTemplates.CosTag, out string? cos) && cos.Trim().Length > 0 && cos.Trim() != look.Cos)
                        {
                            adopt.Cos = cos.Trim();
                        }

                        if (look.ShowName && typed.TryGetValue(LevelMarkTemplates.NameTag, out string? name) && name.Trim() != look.Name)
                        {
                            adopt.Name = name.Trim();
                        }

                        if (adopt.Cos != null || adopt.Name != null)
                        {
                            shared |= LevelMarkRules.Apply(target.Deploy.LevelMarks, lists, adopt);
                        }

                        renderer.ReleaseLevelMark(markId); // chưa dời / xoay / phóng / đổi layer → vẽ lại theo panel
                    }

                    foreach (DeployLevelPatch patch in patches.Where(p => p.Anchor == last.Anchor && p.View == last.View && p.Kind == last.Kind))
                    {
                        LevelMarkEdit edit = patch.ToEdit();
                        shared |= LevelMarkRules.Apply(target.Deploy.LevelMarks, lists, edit);
                        sharedTemplate = LevelMarkRules.SharedSectionTemplateOf(edit) ?? sharedTemplate;
                    }

                    foreach ((ObjectId id, RoomDeploy deploy) in all.Where(d => shared || d.Id == target.Id))
                    {
                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        int before = renderer.Warnings.Count;
                        if (renderer.UpdateRoomDeploy(reference, deploy))
                        {
                            redrawn.Add(deploy.Id);
                        }
                        else
                        {
                            EnvelopeStore.Write(tr, reference, RoomDeployStorage.Serializer.Wrap(deploy)); // không vẽ lại được (phòng đã xóa…) vẫn giữ thiết lập chung
                        }

                        if (id != target.Id)
                        {
                            renderer.Warnings.RemoveRange(before, renderer.Warnings.Count - before); // bộ khác: không in lời nhắc thừa ra dòng lệnh
                        }
                    }

                    warnings.AddRange(renderer.Warnings.Distinct());
                    if (sharedTemplate != null)
                    {
                        LevelMarkSharing.ToAxes(tr, db, settings, project, renderer, set, sharedTemplate);
                    }

                    return (true, FindLevelMark(tr, db, target.Deploy, last.View, last.Kind));
                });

                if (!found)
                {
                    TPArch.UI.Feedback.Toasts.Warning("Không thấy bộ triển khai của ký hiệu này — chọn lại ký hiệu", "deploy.level");
                    return;
                }

                DeploySheetSync.Sync(db, redrawn); // chỉ bộ vừa vẽ lại: khung dời tay của bộ khác không bị kéo về
                if (!selected.IsNull)
                {
                    ed.SetImpliedSelection(new[] { selected });
                }

                TPArch.UI.Feedback.Toasts.Success("Đã cập nhật ký hiệu cao độ", "deploy.level");
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>Ký hiệu cos của hình / loại trong các nét của bộ.</summary>
        private static ObjectId FindLevelMark(Transaction tr, Database db, RoomDeploy deploy, string view, string kind)
        {
            foreach (long handle in deploy.Handles)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForRead) is BlockReference mark
                    && DeployRepresentation.Read(mark) is DeployTag tag && tag.SourceKind == DeploySymbolKinds.Level && tag.SourceId == kind && tag.View == view)
                {
                    return id;
                }
            }

            return ObjectId.Null;
        }

        /// <summary>Giá trị thuộc tính của bản chèn (tag HOA).</summary>
        private static Dictionary<string, string> MarkAttributes(Transaction tr, BlockReference mark)
        {
            var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (AttributeReference attribute in TPArch.Cad.AutoCAD.Interop.ToolBlocks.LiveAttributes(tr, mark))
            {
                values[attribute.Tag] = attribute.TextString;
            }

            return values;
        }

        /// <summary>Tên tự dưới vạch: cos tầng / sàn (không hạ cos) = tên tầng; sàn tầng trên = tên tầng trên; sàn hạ cos = trống.</summary>
        internal static string AutoLevelName(ProjectModel project, Room room, string kind)
        {
            BuildingLevel? level = project.Levels.FirstOrDefault(l => l.Id == room.LevelId);
            if (level is null)
            {
                return string.Empty;
            }

            if (kind == LevelMarkRules.Upper)
            {
                return ProjectRules.Above(project, level)?.Name ?? string.Empty;
            }

            if (kind == LevelMarkRules.Plan)
            {
                return string.Empty; // cos mặt bằng dưới tên phòng: không lặp tên tầng (gõ tay được)
            }

            return kind == LevelMarkRules.Floor && Math.Abs(room.LevelElevation - room.FloorElevation) > 0.5 ? string.Empty : level.Name;
        }
    }
}
