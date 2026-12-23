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
    /// TPA_ROOM_DEPLOY_LEVEL — áp thay đổi từ mini panel ký hiệu cao độ trên mặt cắt phòng (25/11, spec room-deploy câu 22, chặng C1).
    /// Chữ người dùng sửa thẳng trên ký hiệu (EATTEDIT) được đọc ngược vào thiết lập trước; ký hiệu chưa bị dời / xoay / phóng / đổi layer → vẽ lại theo panel, đã dời → giữ chỗ.
    /// Sửa chỉ đổi ký hiệu đang chọn (<see cref="LevelMarkRules.ApplyToMark"/> — 23/12); nút "Áp cho N ký hiệu cos khác" → <see cref="LevelMarkRules.Spread"/> ở mọi bộ. Một lệnh = một
    /// bước UNDO.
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

                    var changed = new HashSet<ObjectId> { target.Id };
                    string? sharedTemplate = null; // lan mẫu mặt cắt → trục cos + mặt cắt công trình theo (07/12, mục 31)
                    ObjectId markId = FindLevelMark(tr, db, target.Deploy, last.View, last.Kind);
                    if (!markId.IsNull && tr.GetObject(markId, OpenMode.ForRead) is BlockReference mark)
                    {
                        // Chữ sửa thẳng trên ký hiệu (EATTEDIT) → nhận vào thiết lập trước (mục 29 / ADR-0011: đọc lại sửa của người dùng, không ghi đè im lặng).
                        Room? room = renderer.ReadRoom(target.Deploy.RoomId);
                        string autoName = room is null ? string.Empty : AutoLevelName(project, room, last.Kind);
                        LevelMarkLook look = LevelMarkRules.Resolve(target.Deploy.LevelMarks, last.View, last.Kind, last.Elevation, ProjectRules.FormatCos(last.Elevation), autoName);
                        Dictionary<string, string> typed = MarkAttributes(tr, mark);
                        var adopt = new LevelMarkEdit { View = last.View, Kind = last.Kind, Elevation = last.Elevation };
                        if (typed.TryGetValue(LevelMarkTemplates.CosTag, out string? cos) && cos.Trim().Length > 0 && cos.Trim() != look.Cos)
                        {
                            adopt.Cos = cos.Trim();
                        }

                        if (look.ShowName && typed.TryGetValue(LevelMarkTemplates.NameTag, out string? name) && name.Trim() != look.Name)
                        {
                            adopt.Name = name.Trim();
                        }

                        if (adopt.ChangesText)
                        {
                            LevelMarkRules.ApplyToMark(target.Deploy.LevelMarks, adopt);
                        }

                        renderer.ReleaseLevelMark(markId); // chưa dời / xoay / phóng / đổi layer → vẽ lại theo panel
                    }

                    foreach (DeployLevelPatch patch in patches.Where(p => p.Anchor == last.Anchor && p.View == last.View && p.Kind == last.Kind))
                    {
                        LevelMarkEdit edit = patch.ToEdit();
                        if (!patch.Spread)
                        {
                            LevelMarkRules.ApplyToMark(target.Deploy.LevelMarks, edit);
                            continue;
                        }

                        foreach ((ObjectId id, RoomDeploy deploy) in all)
                        {
                            if (LevelMarkRules.Spread(deploy.LevelMarks, ElevationIn(renderer, project, deploy), edit))
                            {
                                changed.Add(id);
                            }
                        }

                        sharedTemplate = LevelMarkRules.SpreadSectionTemplate(edit) ?? sharedTemplate;
                    }

                    foreach ((ObjectId id, RoomDeploy deploy) in all.Where(d => changed.Contains(d.Id)))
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

                    if (!last.Spread)
                    {
                        OfferLevelSpread(tr, db, doc, panel, renderer, project, set, patches);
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

        /// <summary>
        /// Vừa sửa một ký hiệu cos: đếm ký hiệu khác sẽ đổi theo đúng thông số đó → mời lan. Mẫu / phía: mọi ký hiệu cos cùng loại (mẫu mặt cắt: cả trục cos, mặt cắt công trình); tên / số
        /// cos: ký hiệu cùng cao độ. Chỉ đọc.
        /// </summary>
        private static void OfferLevelSpread(Transaction tr, Database db, Autodesk.AutoCAD.ApplicationServices.Document doc, DeployLevelPanelHost panel, ViewRenderer renderer,
            ProjectModel project, ViewSet set, List<DeployLevelPatch> patches)
        {
            DeployLevelPatch last = patches[patches.Count - 1];
            bool look = last.ToEdit().ChangesLook;
            List<LevelMarkEdit> edits = panel.Spread.Remember(doc, panel.MarkKey, look ? "look" : "text", patches.Where(p => p.ToEdit().ChangesLook == look)).Select(p => p.ToEdit()).ToList();
            var others = new List<long>();
            foreach ((ObjectId id, RoomDeploy deploy) in set.RoomDeploys)
            {
                others.AddRange(MarksChangedBy(tr, db, deploy, ElevationIn(renderer, project, deploy), edits)
                    .Where(m => id.Handle.Value != last.Anchor || m.View != last.View || m.Kind != last.Kind).Select(m => m.Id.Handle.Value));
            }

            string? tip = null;
            string? label = null;
            if (edits.Select(LevelMarkRules.SpreadSectionTemplate).LastOrDefault(t => t != null) is string template)
            {
                LevelAxisLook axisLook = LevelAxes.ReadLook(tr, db);
                others.AddRange(LevelAxes.All(tr, db).Where(a => a.Axis.TemplateOr(axisLook) != template).Select(a => a.Id.Handle.Value));
                if (set.Sections.Count > 0 && LevelMarkTemplates.Normalize(axisLook.Template) != template)
                {
                    tip = "Cả mặt cắt, mặt đứng công trình";
                    label = "Áp cho mặt cắt công trình";
                }
            }

            panel.Spread.Offer(others.Count > 0 ? look ? $"Áp cho {others.Count} ký hiệu cos khác" : $"Áp cho {others.Count} ký hiệu cùng cao độ" : label, others, tip);
        }

        /// <summary>Ký hiệu cos của một bộ sẽ đổi nếu lan <paramref name="edits"/> — bộ đã đúng thì không đọc nét. Chỉ đọc.</summary>
        internal static List<(ObjectId Id, string View, string Kind)> MarksChangedBy(Transaction tr, Database db, RoomDeploy deploy, Func<string, double?> elevation, IReadOnlyList<LevelMarkEdit> edits)
        {
            var found = new List<(ObjectId Id, string View, string Kind)>();
            List<DeployLevelMarkSetting> after = deploy.LevelMarks.Select(m => m.Clone()).ToList();
            bool any = false;
            foreach (LevelMarkEdit edit in edits)
            {
                any |= LevelMarkRules.Spread(after, elevation, edit);
            }

            if (!any)
            {
                return found;
            }

            foreach ((ObjectId markId, DeployTag tag) in TaggedParts(tr, db, deploy, typeof(BlockReference)).Where(p => p.Tag.SourceKind == DeploySymbolKinds.Level))
            {
                double at = elevation(tag.SourceId) ?? 0;
                LevelMarkLook now = LevelMarkRules.Resolve(deploy.LevelMarks, tag.View, tag.SourceId, at, string.Empty, string.Empty);
                LevelMarkLook next = LevelMarkRules.Resolve(after, tag.View, tag.SourceId, at, string.Empty, string.Empty);
                if (now.Template != next.Template || now.Cos != next.Cos || now.Name != next.Name || now.ShowName != next.ShowName
                    || LevelMarkRules.LeftSide(deploy.LevelMarks, tag.View, tag.SourceId) != LevelMarkRules.LeftSide(after, tag.View, tag.SourceId))
                {
                    found.Add((markId, tag.View, tag.SourceId));
                }
            }

            return found;
        }

        /// <summary>Cao độ thật (mm) theo loại ký hiệu cos ở phòng của một bộ; phòng đã xóa → null.</summary>
        private static Func<string, double?> ElevationIn(ViewRenderer renderer, ProjectModel project, RoomDeploy deploy)
        {
            Room? room = renderer.ReadRoom(deploy.RoomId);
            return kind => room is null ? (double?)null : LevelMarkElevation(project, room, kind);
        }

        /// <summary>Cao độ thật của ký hiệu cos theo loại (sàn phòng / cos tầng / sàn tầng trên / cos mặt bằng).</summary>
        internal static double LevelMarkElevation(ProjectModel project, Room room, string kind)
        {
            if (kind == LevelMarkRules.Level)
            {
                return room.LevelElevation;
            }

            BuildingLevel? level = kind == LevelMarkRules.Upper ? project.Levels.FirstOrDefault(l => l.Id == room.LevelId) : null;
            return (level is null ? null : ProjectRules.Above(project, level)?.Elevation) ?? room.FloorElevation;
        }

        /// <summary>Các nét CÒN SỐNG của một bộ, đúng loại đối tượng AutoCAD (lọc trước khi mở — AGENTS mục 33) + thẻ của nó.</summary>
        private static IEnumerable<(ObjectId Id, DeployTag Tag)> TaggedParts(Transaction tr, Database db, RoomDeploy deploy, System.Type type)
        {
            RXClass wanted = RXObject.GetClass(type);
            foreach (long handle in deploy.Handles)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && id.ObjectClass.IsDerivedFrom(wanted)
                    && tr.GetObject(id, OpenMode.ForRead) is Entity entity && DeployRepresentation.Read(entity) is DeployTag tag)
                {
                    yield return (id, tag);
                }
            }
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
