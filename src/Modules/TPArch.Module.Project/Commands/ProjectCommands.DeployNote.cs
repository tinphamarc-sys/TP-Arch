using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_ROOM_DEPLOY_NOTE — áp thay đổi từ mini panel ghi chú vật liệu trên mặt cắt (25/11, spec room-deploy câu 18; mẫu trên máy theo loại). Từ 23/12 bỏ nút
    /// gạt Đồng bộ | Riêng:
    /// <list type="bullet">
    /// <item>Chữ / đầu / dáng leader → thiết lập của ghi chú ĐANG CHỌN (<see cref="RoomDeploy.Notes"/>) + áp thẳng lên ghi chú đó (giữ chỗ đã kéo); ↺ = chữ về theo phòng.</item>
    /// <item>Nút "Áp cho N ghi chú khác": chữ → ô hoàn thiện trần / tường / sàn của phòng (dịch vụ phòng, ngoài giao dịch) → mọi ghi chú cùng loại của phòng theo; đầu / dáng → mọi ghi
    /// chú trong bản vẽ.</item>
    /// </list>
    /// Một lệnh = một bước UNDO; vẽ lại bộ, chọn lại ghi chú để mini panel giữ nguyên.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.RoomDeployNote, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RoomDeployNoteCommand()
        {
            Run("sửa ghi chú vật liệu", (doc, ed, service) =>
            {
                DeployNotePanelHost? panel = ProjectRuntime.NotePanel;
                List<DeployNotePatch> patches = panel?.TakePending() ?? new List<DeployNotePatch>();
                if (panel is null || patches.Count == 0 || !ReferenceEquals(panel.Owner, doc))
                {
                    ed.WriteMessage("\nTP-Arch: bấm chọn một ghi chú vật liệu trên mặt cắt rồi sửa ở mini panel.");
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                var redrawn = new List<string>();
                DeployNotePatch last = patches[patches.Count - 1];

                // 1. Lan chữ → ô hoàn thiện của phòng (dịch vụ phòng tự mở giao dịch, vẽ lại tag) — trước khi vẽ lại bộ. Gõ nhiều lần thì chữ cuối.
                if (patches.LastOrDefault(p => p.Spread && p.Text != null) is DeployNotePatch finish)
                {
                    SaveRoomFinish(db, project, settings, finish, warnings);
                }

                // 2. Thiết lập ghi chú + áp lên Multileader + vẽ lại bộ.
                ObjectId selected = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    List<(ObjectId Id, RoomDeploy Deploy)> all = ViewReader.RoomDeploys(tr, db);
                    (ObjectId Id, RoomDeploy Deploy) target = all.FirstOrDefault(d => d.Id.Handle.Value == last.Anchor);
                    if (target.Deploy is null)
                    {
                        return ObjectId.Null;
                    }

                    RoomDeploy deploy = target.Deploy;
                    string baseKey = last.View + "/N/" + last.Kind;
                    (ObjectId textId, ObjectId leaderId) = NoteParts(tr, db, deploy, baseKey);
                    void Apply(ObjectId label, ObjectId pointer, string? text, DeployNotePatch patch)
                    {
                        try
                        {
                            renderer.ApplyNoteEdit(label, pointer, string.IsNullOrWhiteSpace(text) ? null : text, patch.Arrow, patch.Shape);
                        }
                        catch (Autodesk.AutoCAD.Runtime.Exception ex)
                        {
                            ProjectRuntime.Logger?.Error("Không áp được thay đổi lên ghi chú.", ex);
                            warnings.Add("Ghi chú: chưa áp được (" + ex.Message + ") — thiết lập vẫn lưu, ⟳ để vẽ lại.");
                        }
                    }

                    var changed = new HashSet<ObjectId> { target.Id };
                    List<DeployNotePatch> mine = patches.Where(p => p.Anchor == last.Anchor && p.View == last.View && p.Kind == last.Kind).ToList(); // chỉ ghi chú đang sửa
                    foreach (DeployNotePatch patch in mine)
                    {
                        if (patch.Spread)
                        {
                            SpreadNote(tr, db, all, deploy, patch, changed, Apply);
                            continue;
                        }

                        DeployNoteSetting setting = deploy.NoteOrNew(patch.View, patch.Kind);
                        string? text = patch.Text;
                        if (patch.AutoText)
                        {
                            setting.Text = string.Empty; // ↺ chữ = ô hoàn thiện của phòng
                            text = renderer.ReadRoom(deploy.RoomId) is Room room ? RoomFinish(room, patch.Kind) : null;
                        }
                        else if (patch.Text != null)
                        {
                            setting.Text = patch.Text.Trim();
                        }

                        setting.Arrow = patch.Arrow ?? setting.Arrow;
                        setting.Shape = patch.Shape ?? setting.Shape;
                        Apply(textId, leaderId, text, patch);
                    }

                    foreach ((ObjectId id, RoomDeploy item) in all.Where(d => changed.Contains(d.Id)))
                    {
                        item.Notes.RemoveAll(n => n.Text.Length == 0 && n.Arrow.Length == 0 && n.Shape.Length == 0);
                        int before = renderer.Warnings.Count;
                        renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true), item);
                        if (id != target.Id)
                        {
                            renderer.Warnings.RemoveRange(before, renderer.Warnings.Count - before); // bộ khác: không in lời nhắc thừa ra dòng lệnh
                        }

                        redrawn.Add(item.Id);
                    }

                    warnings.AddRange(renderer.Warnings.Distinct());
                    if (!last.Spread)
                    {
                        OfferNoteSpread(tr, db, doc, panel, all, target.Deploy, mine);
                    }

                    // Chọn lại chữ ghi chú vừa sửa (đã sửa tay → giữ handle; vẽ lại mới → tìm theo khóa) để mini panel giữ nguyên.
                    return NoteParts(tr, db, deploy, baseKey).Text;
                });

                DeploySheetSync.Sync(db, redrawn);
                if (!selected.IsNull)
                {
                    ed.SetImpliedSelection(new[] { selected });
                }

                TPArch.UI.Feedback.Toasts.Success("Đã cập nhật ghi chú", "deploy.note");
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>
        /// Lan một thay đổi: chữ → ghi chú cùng loại ở mọi bộ của CÙNG phòng bỏ chữ riêng, theo ô hoàn thiện (đã ghi trước); đầu / dáng → mọi ghi chú trong bản vẽ.
        /// </summary>
        private static void SpreadNote(Transaction tr, Database db, List<(ObjectId Id, RoomDeploy Deploy)> all, RoomDeploy source, DeployNotePatch patch, HashSet<ObjectId> changed,
            System.Action<ObjectId, ObjectId, string?, DeployNotePatch> apply)
        {
            foreach ((ObjectId id, RoomDeploy deploy) in all.Where(d => patch.Text is null || d.Deploy.RoomId == source.RoomId))
            {
                foreach ((string view, string kind, ObjectId text, ObjectId leader) in Notes(tr, db, deploy).Where(n => patch.Text is null || n.Kind == patch.Kind))
                {
                    if (patch.Text != null)
                    {
                        if (deploy.Note(view, kind) is DeployNoteSetting own)
                        {
                            own.Text = string.Empty;
                        }
                    }
                    else
                    {
                        DeployNoteSetting setting = deploy.NoteOrNew(view, kind);
                        setting.Arrow = patch.Arrow ?? setting.Arrow;
                        setting.Shape = patch.Shape ?? setting.Shape;
                    }

                    apply(text, leader, patch.Text?.Trim(), patch);
                    changed.Add(id);
                }
            }
        }

        /// <summary>Vừa sửa một ghi chú: đếm ghi chú khác sẽ đổi theo đúng thông số đó → mời lan. Chỉ đọc.</summary>
        private static void OfferNoteSpread(Transaction tr, Database db, Autodesk.AutoCAD.ApplicationServices.Document doc, DeployNotePanelHost panel,
            List<(ObjectId Id, RoomDeploy Deploy)> all, RoomDeploy source, List<DeployNotePatch> mine)
        {
            DeployNotePatch last = mine[mine.Count - 1];
            if (last.AutoText)
            {
                panel.Spread.Clear(); // về theo phòng: không có gì để lan
                return;
            }

            bool byText = last.Text != null;
            List<DeployNotePatch> edits = panel.Spread.Remember(doc, panel.MarkKey, byText ? "text" : "look", mine.Where(p => !p.AutoText && (p.Text != null) == byText)).ToList();
            string? arrow = edits.LastOrDefault(p => p.Arrow != null)?.Arrow;
            string? shape = edits.LastOrDefault(p => p.Shape != null)?.Shape;
            var others = new List<long>();
            foreach ((ObjectId id, RoomDeploy deploy) in all.Where(d => !byText || d.Deploy.RoomId == source.RoomId))
            {
                foreach ((string view, string kind, ObjectId text, ObjectId _) in Notes(tr, db, deploy).Where(n => !byText || n.Kind == last.Kind))
                {
                    if (text.IsNull || (id.Handle.Value == last.Anchor && view == last.View && kind == last.Kind))
                    {
                        continue;
                    }

                    DeployNoteSetting? setting = deploy.Note(view, kind);
                    bool differs = byText
                        ? !string.Equals(((DBText)tr.GetObject(text, OpenMode.ForRead)).TextString.Trim(), last.Text!.Trim(), System.StringComparison.Ordinal)
                        : (arrow != null && DeployNoteRules.ArrowOf(setting) != arrow) || (shape != null && DeployNoteRules.ShapeOf(setting, kind) != shape);
                    if (differs)
                    {
                        others.Add(text.Handle.Value);
                    }
                }
            }

            string? room = byText ? "Ghi vào hoàn thiện của phòng" : null;
            panel.Spread.Offer(others.Count > 0 ? $"Áp cho {others.Count} ghi chú khác" + (byText ? " của phòng" : string.Empty) : room, others, room);
        }

        /// <summary>Mọi ghi chú vật liệu của một bộ (khóa "&lt;hình&gt;/N/&lt;loại&gt;/T | L").</summary>
        private static List<(string View, string Kind, ObjectId Text, ObjectId Leader)> Notes(Transaction tr, Database db, RoomDeploy deploy)
        {
            var texts = new Dictionary<(string View, string Kind), ObjectId>();
            var leaders = new Dictionary<(string View, string Kind), ObjectId>();
            foreach ((System.Type type, Dictionary<(string View, string Kind), ObjectId> into, string end) in new[] { (typeof(DBText), texts, "T"), (typeof(Leader), leaders, "L") })
            {
                foreach ((ObjectId id, DeployTag tag) in TaggedParts(tr, db, deploy, type))
                {
                    string[] parts = tag.Key.Split('/');
                    if (parts.Length == 4 && parts[1] == "N" && parts[3] == end)
                    {
                        into[(tag.View, parts[2])] = id;
                    }
                }
            }

            return texts.Select(t => (t.Key.View, t.Key.Kind, t.Value, leaders.TryGetValue(t.Key, out ObjectId leader) ? leader : ObjectId.Null)).ToList();
        }

        /// <summary>Chữ + leader của một ghi chú (khóa "&lt;hình&gt;/N/&lt;loại&gt;" + "/T" / "/L") trong các nét của bộ.</summary>
        private static (ObjectId Text, ObjectId Leader) NoteParts(Transaction tr, Database db, RoomDeploy deploy, string baseKey)
        {
            ObjectId text = ObjectId.Null;
            ObjectId leader = ObjectId.Null;
            foreach (long handle in deploy.Handles)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                    || !(DeployRepresentation.Read(entity) is DeployTag tag))
                {
                    continue;
                }

                if (tag.Key == baseKey + "/T" && entity is DBText)
                {
                    text = id;
                }
                else if (tag.Key == baseKey + "/L" && entity is Leader)
                {
                    leader = id;
                }
            }

            return (text, leader);
        }

        /// <summary>Ô hoàn thiện của phòng theo loại ghi chú.</summary>
        private static string RoomFinish(Room room, string kind) =>
            kind == RoomDeployRules.NoteCeiling ? room.CeilingFinish ?? string.Empty
            : kind == RoomDeployRules.NoteFloor ? room.FloorFinish ?? string.Empty
            : room.WallFinish ?? string.Empty;

        /// <summary>Lan chữ → ô hoàn thiện của phòng (dịch vụ phòng của module Nội thất, ngoài giao dịch).</summary>
        private static void SaveRoomFinish(Database db, ProjectModel project, ProjectSettings settings, DeployNotePatch patch, List<string> warnings)
        {
            IRoomBuilder? rooms = ProjectRuntime.Host?.GetService<IRoomBuilder>();
            if (rooms is null)
            {
                warnings.Add("Chưa có module Nội thất — không ghi được ô hoàn thiện của phòng.");
                return;
            }

            Room? room = db.Run(tr =>
            {
                (ObjectId Id, RoomDeploy Deploy) target = ViewReader.RoomDeploys(tr, db).FirstOrDefault(d => d.Id.Handle.Value == patch.Anchor);
                return target.Deploy is null ? null : new ViewRenderer(tr, db, settings, project).ReadRoom(target.Deploy.RoomId);
            });
            if (room is null)
            {
                return;
            }

            string text = (patch.Text ?? string.Empty).Trim();
            if (patch.Kind == RoomDeployRules.NoteCeiling)
            {
                room.CeilingFinish = text;
            }
            else if (patch.Kind == RoomDeployRules.NoteFloor)
            {
                room.FloorFinish = text;
            }
            else
            {
                room.WallFinish = text;
            }

            if (!rooms.SaveRoom(room, out string error))
            {
                warnings.Add("Không ghi được ô hoàn thiện của phòng: " + error);
            }
        }
    }
}
