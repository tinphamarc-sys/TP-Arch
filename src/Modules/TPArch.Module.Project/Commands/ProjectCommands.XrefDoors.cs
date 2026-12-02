using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Sửa cấu kiện của XREF từ hình triển khai trên file tổng (người dùng chốt 02/12, spec xref-normalize "Sửa cửa xref từ hình triển khai"):
    /// <list type="bullet">
    /// <item>cửa: mini panel cửa (dùng chung cửa nền đối tác) → số sửa nhớ ở file tổng, mặt cắt / mặt đứng đổi ngay, Ctrl+Z được (<see cref="ApplyXrefDoors"/>);</item>
    /// <item><c>TPA_XREF_UPDATE</c>: ghi các sửa đang chờ vào database của xref đã nạp (vẽ lại cửa, tải lại xref) — khi người dùng bấm nút sáng;</item>
    /// <item><c>TPA_XREF_PICK</c>: mở tab xref, chọn sẵn cấu kiện (đổi rộng / vị trí cửa, sửa tường, cột) → mini panel gốc của nó.</item>
    /// </list>
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Áp các thay đổi của mini panel cửa xref (một lệnh = một bước UNDO) rồi vẽ lại bộ triển khai đổi.</summary>
        private static void ApplyXrefDoors(Document doc, Editor ed, ProjectService service, PartnerOpeningPanelHost? panel, IReadOnlyList<(string Key, PartnerOpeningPatch Patch)> patches)
        {
            if (patches.Count == 0)
            {
                return;
            }

            Database db = doc.Database;
            if (BlockEditState.IsEditing())
            {
                ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                TPArch.UI.Feedback.Toasts.Warning("Đang sửa block — đóng rồi đổi lại", "partner.opening");
                ReloadXrefDoor(panel, doc);
                return;
            }

            string? error = null;
            bool changed = WriteXrefDoors(db, patches, out error);
            if (error != null)
            {
                ed.WriteMessage("\nTP-Arch: " + error + ".");
                TPArch.UI.Feedback.Toasts.Warning(error, "partner.opening");
            }

            if (!changed)
            {
                ReloadXrefDoor(panel, doc);
                return;
            }

            var warnings = new List<string>();
            int redrawn = RedrawChangedDeploys(db, service, warnings);
            ReloadXrefDoor(panel, doc);
            string key = patches[patches.Count - 1].Key;
            PartnerOpeningState? state = XrefDoorState(doc, key)?.State;
            string text = state is null ? "Đã sửa cửa xref"
                : $"{state.Code}: {(state.Kind == PartnerOpeningType.Skip ? "ô trống" : state.Kind == PartnerOpeningType.Window ? "cửa sổ" : "cửa đi")} cao {state.Height:0}, bậu {state.Sill:0}"
                    + (state.Own ? " (riêng cửa này)" : " (mọi cửa cùng mã)");
            ed.WriteMessage("\nTP-Arch: " + text + (redrawn > 0 ? $" — vẽ lại {redrawn} bộ triển khai" : string.Empty) + ". Bấm Cập nhật xref khi muốn ghi vào file xref.");
            if (warnings.Count > 0)
            {
                TPArch.UI.Feedback.Toasts.Warning(text + " — " + warnings[0], "partner.opening");
            }
            else
            {
                TPArch.UI.Feedback.Toasts.Show(TPArch.Core.Feedback.NoticeKind.Success, text, "partner.opening", "Cập nhật xref", ProjectCommandNames.XrefUpdate);
            }
        }

        /// <summary>Ghi sửa cửa xref vào file tổng (thiết lập xref + bộ kiểu cửa + cửa cùng kiểu vẽ ở file tổng). true = có đổi.</summary>
        private static bool WriteXrefDoors(Database db, IReadOnlyList<(string Key, PartnerOpeningPatch Patch)> patches, out string? error)
        {
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            var sharedTypes = new HashSet<string>(StringComparer.Ordinal);
            XrefNormalizeSettings? written = null;
            string? problem = null;
            bool changed = db.Run(tr =>
            {
                IReadOnlyList<XrefModel> models = XrefModels.Read(tr, db);
                XrefNormalizeSettings normalize = ReadNormalize(tr, db);
                List<DoorType>? types = ReadStoredDoorTypes(tr, db);
                bool any = false;
                foreach ((string key, PartnerOpeningPatch patch) in patches)
                {
                    if (!(XrefModels.FindOpening(models, XrefDoorEdits.OpeningId(key)) is (XrefModel Model, WallOpening Opening) hit))
                    {
                        problem = "Cửa không còn trong xref";
                        continue;
                    }

                    XrefNormalizeEntry entry = XrefNormalize.Ensure(normalize, hit.Model.Name, hit.Model.Path);
                    XrefDoorEdits.Apply(entry.DoorEdits, hit.Opening); // sửa trước đó trong cùng lệnh
                    List<XrefNormalizeEntry> sharing = models.Where(m => m.Walls.Any(w => w.Openings.Any(o => o.TypeId == hit.Opening.TypeId)))
                        .Select(m => XrefNormalize.Ensure(normalize, m.Name, m.Path)).ToList();
                    string before = JsonCodec.Serialize(normalize);
                    string beforeTypes = JsonCodec.Serialize(new DoorTypeSet { Types = types ?? new List<DoorType>() });
                    if (!XrefDoorEdits.Edit(entry, hit.Opening, patch, types ?? new List<DoorType>(), settings, sharing))
                    {
                        if (patch.Own == false)
                        {
                            problem = "Không biết kiểu cửa để về Đồng bộ";
                        }

                        continue;
                    }

                    if (Invalid(models, normalize) is string invalid)
                    {
                        problem = "Chưa đổi được: " + invalid;
                        normalize = JsonCodec.Deserialize<XrefNormalizeSettings>(before);
                        types = types is null ? null : JsonCodec.Deserialize<DoorTypeSet>(beforeTypes).Types;
                        continue;
                    }

                    if (hit.Opening.TypeId.Length > 0)
                    {
                        sharedTypes.Add(hit.Opening.TypeId);
                    }

                    any = true;
                }

                if (!any)
                {
                    return false;
                }

                if (types != null)
                {
                    EnvelopeStore.WriteNamed(tr, db, DoorTypeStorage.Key, DoorTypeStorage.Serializer.Wrap(new DoorTypeSet { Types = types }));
                }

                EnvelopeStore.WriteNamed(tr, db, XrefNormalize.Key, XrefNormalize.Serializer.Wrap(normalize));
                written = normalize;
                return true;
            });

            if (changed && sharedTypes.Count > 0 && written != null)
            {
                // Cửa cùng kiểu do tool vẽ thẳng trong file tổng cũng đổi theo (Đồng bộ = mọi cửa cùng mã).
                List<XrefDoorEdit> shared = written.Entries.SelectMany(e => e.DoorEdits).Where(e => e.OpeningId.Length == 0 && sharedTypes.Contains(e.TypeId)).ToList();
                WallModelEditors.Apply(db, w => XrefDoorEdits.Apply(shared, w), new List<string>());
            }

            error = problem;
            return changed;
        }

        /// <summary>Tường xref không hợp lệ sau khi áp sửa (cửa cao hơn tường…) mà trước đó hợp lệ → lỗi đầu tiên; null = được.</summary>
        private static string? Invalid(IReadOnlyList<XrefModel> models, XrefNormalizeSettings normalize)
        {
            foreach (XrefModel model in models)
            {
                List<XrefDoorEdit>? edits = XrefNormalize.Find(normalize, model.Name)?.DoorEdits;
                foreach (Wall wall in model.Walls.Where(w => w.Openings.Count > 0))
                {
                    Wall copy = JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(wall));
                    copy.Openings.ForEach(o => o.Id = model.RawId(o.Id));
                    if (XrefDoorEdits.Apply(edits, copy) && WallValidator.Validate(copy).FirstOrDefault() is string error && WallValidator.Validate(wall).Count == 0)
                    {
                        return error.TrimEnd('.');
                    }
                }
            }

            return null;
        }

        /// <summary>Vẽ lại các bộ triển khai có nguồn đổi (như đồng bộ sau lệnh) + khung tên đi theo. Trả số bộ đã vẽ.</summary>
        private static int RedrawChangedDeploys(Database db, ProjectService service, List<string> warnings)
        {
            ProjectModel project = service.GetCurrent();
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            var redrawn = new List<string>();
            db.Run(tr =>
            {
                var renderer = new ViewRenderer(tr, db, settings, project);
                foreach ((ObjectId id, RoomDeploy deploy) in ViewReader.All(tr, db).RoomDeploys)
                {
                    var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    if (!renderer.NeedsDeployUpdate(reference, deploy))
                    {
                        continue;
                    }

                    reference.UpgradeOpen();
                    if (renderer.UpdateRoomDeploy(reference, deploy))
                    {
                        redrawn.Add(deploy.Id);
                    }
                }

                warnings.AddRange(renderer.Warnings.Distinct());
                SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
            });
            DeploySheetSync.Sync(db, redrawn);
            return redrawn.Count;
        }

        /// <summary>Trạng thái cửa xref theo khóa mini panel; null = không còn. Chỉ đọc.</summary>
        internal static (PartnerOpeningState State, double Width)? XrefDoorState(Document doc, string key) => doc.ReadOnly(tr => XrefDoorState(tr, doc.Database, XrefDoorEdits.OpeningId(key)));

        internal static (PartnerOpeningState State, double Width)? XrefDoorState(Transaction tr, Database db, string openingId) =>
            XrefModels.FindOpening(XrefModels.Read(tr, db), openingId) is (XrefModel _, WallOpening opening)
                ? (XrefDoorEdits.State(opening, ReadStoredDoorTypes(tr, db)), opening.Width)
                : ((PartnerOpeningState, double)?)null;

        /// <summary>Số sửa cửa của bản vẽ chờ ghi vào xref.</summary>
        internal static int PendingXrefEdits(Transaction tr, Database db) => XrefDoorEdits.Pending(ReadNormalize(tr, db));

        private static void ReloadXrefDoor(PartnerOpeningPanelHost? panel, Document doc)
        {
            if (panel?.IsEditing == true && ReferenceEquals(panel.Owner, doc) && XrefDoorEdits.IsKey(panel.Key) && XrefDoorState(doc, panel.Key) is (PartnerOpeningState State, double _) now)
            {
                panel.Refresh(now.State);
            }
        }

        /// <summary>Bộ kiểu cửa đã lưu trong bản vẽ; chưa có / hỏng → null.</summary>
        private static List<DoorType>? ReadStoredDoorTypes(Transaction tr, Database db)
        {
            try
            {
                return EnvelopeStore.ReadNamed(tr, db, DoorTypeStorage.Key) is DataEnvelope envelope ? DoorTypeStorage.Serializer.Unwrap(envelope).Types : null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        // ---------- Ghi vào file xref ----------

        /// <summary>Ghi <paramref name="edits"/> vào bản vẽ xref đang là bản vẽ hiện hành: bộ kiểu cửa + cửa (vẽ lại đúng tường đổi).</summary>
        private static void FlushDoorEdits(Document xref, IReadOnlyCollection<XrefDoorEdit> edits, List<string> warnings)
        {
            if (edits.Count == 0)
            {
                return;
            }

            Database xdb = xref.Database;
            Database previous = HostApplicationServices.WorkingDatabase;
            try
            {
                HostApplicationServices.WorkingDatabase = xdb;
                using (xref.LockDocument())
                {
                    FlushDoorEdits(xdb, edits, warnings);
                }
            }
            finally
            {
                HostApplicationServices.WorkingDatabase = previous;
            }
        }

        /// <summary>Ghi sửa vào database đã được khóa bằng Document hoặc XrefFileLock.</summary>
        private static void FlushDoorEdits(Database xdb, IReadOnlyCollection<XrefDoorEdit> edits, List<string> warnings)
        {
            if (edits.Count == 0)
            {
                return;
            }

            xdb.Run(tr =>
            {
                if (ReadStoredDoorTypes(tr, xdb) is List<DoorType> types && XrefDoorEdits.ApplyTypes(edits, types))
                {
                    EnvelopeStore.WriteNamed(tr, xdb, DoorTypeStorage.Key, DoorTypeStorage.Serializer.Wrap(new DoorTypeSet { Types = types }));
                }
            });
            if (WallModelEditors.Apply(xdb, w => XrefDoorEdits.Apply(edits, w), warnings) < 0)
            {
                throw new InvalidOperationException("module Tường chưa nạp.");
            }
        }

        [CommandMethod(ProjectCommandNames.XrefUpdate, CommandFlags.Session)]
        public void XrefUpdateCommand()
        {
            DocumentCollection docs = AcApp.DocumentManager;
            Document? master = docs.MdiActiveDocument;
            ProjectService? service = ProjectRuntime.Service;
            if (master is null || service is null)
            {
                return;
            }

            Editor ed = master.Editor;
            if (_xrefTab != null && IsOpen(_xrefTab.Xref))
            {
                ed.WriteMessage($"\nTP-Arch: tab {_xrefTab.Block} đang mở — bấm Xong ở tab đó (sửa cửa đang chờ được ghi luôn).");
                TPArch.UI.Feedback.Toasts.Info("Tab xref đang mở — bấm Xong là ghi luôn", "xref.update");
                return;
            }

            if (BlockEditState.IsEditing())
            {
                ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                return;
            }

            try
            {
                Database db = master.Database;
                XrefNormalizeSettings normalize = master.ReadOnly(tr => ReadNormalize(tr, db));
                List<XrefNormalizeEntry> waiting = normalize.Entries.Where(e => e.DoorEdits.Count > 0).ToList();
                if (waiting.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có sửa nào chờ ghi vào xref.");
                    XrefUiState.Set(0);
                    return;
                }

                var done = new List<XrefNormalizeEntry>();
                var problems = new List<string>();
                var warnings = new List<string>();
                Dictionary<string, DataEnvelope> envelopes = master.ReadOnly(tr => CopiedData(tr, db));
                foreach (XrefNormalizeEntry entry in waiting)
                {
                    try
                    {
                        string? problem = WriteLoadedXref(master, docs, entry, envelopes, warnings);
                        if (problem is null)
                        {
                            done.Add(entry);
                        }
                        else
                        {
                            problems.Add(problem);
                        }
                    }
                    catch (System.Exception ex)
                    {
                        ProjectRuntime.Logger?.Error($"Lỗi khi ghi sửa cửa vào xref {entry.Block}.", ex);
                        problems.Add($"{entry.Block}: {ex.Message}");
                    }
                }

                docs.MdiActiveDocument = master;
                if (done.Count > 0)
                {
                    using (master.LockDocument())
                    {
                        var reload = new ObjectIdCollection();
                        db.Run(tr =>
                        {
                            XrefNormalizeSettings now = ReadNormalize(tr, db);
                            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                            foreach (XrefNormalizeEntry entry in done)
                            {
                                XrefNormalizeEntry? current = XrefNormalize.Find(now, entry.Block);
                                XrefDoorEdits.Clear(current, entry.DoorEdits);
                                if (current != null)
                                {
                                    current.BackedUp = true;
                                }

                                if (table.Has(entry.Block))
                                {
                                    reload.Add(table[entry.Block]);
                                }
                            }

                            EnvelopeStore.WriteNamed(tr, db, XrefNormalize.Key, XrefNormalize.Serializer.Wrap(now));
                        });
                        if (reload.Count > 0)
                        {
                            db.ReloadXrefs(reload);
                        }
                    }
                }

                string text = done.Count > 0 ? "đã ghi và tải lại xref " + string.Join(", ", done.Select(e => e.Block)) : "chưa ghi được xref";
                ed.WriteMessage("\nTP-Arch: " + text + ".");
                foreach (string line in problems.Concat(warnings.Distinct().Take(5)))
                {
                    ed.WriteMessage("\n  - " + line);
                }

                string title = char.ToUpper(text[0], System.Globalization.CultureInfo.CurrentCulture) + text.Substring(1);
                if (problems.Count > 0)
                {
                    TPArch.UI.Feedback.Toasts.Warning(title + " — " + problems[0], "xref.update");
                }
                else
                {
                    TPArch.UI.Feedback.Toasts.Success(title, "xref.update");
                }

                XrefUiState.Set(master.ReadOnly(tr => XrefDoorEdits.Pending(ReadNormalize(tr, db))));
                if (done.Count > 0)
                {
                    EditSync.SendFollowUp(master, ProjectCommandNames.RoomDeploySync);
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi cập nhật xref.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi cập nhật xref — {ex.Message} (chi tiết trong file log).");
                TPArch.UI.Feedback.Toasts.Error("Lỗi khi cập nhật xref — gõ TPA_DIAG, gửi file log");
            }
        }

        /// <summary>Ghi vào database xref đang được bản vẽ tổng nạp; không tự dựng đường dẫn từ tên tương đối cũ. null = xong.</summary>
        private static string? WriteLoadedXref(Document master, DocumentCollection docs, XrefNormalizeEntry entry, Dictionary<string, DataEnvelope> envelopes, List<string> warnings)
        {
            Database db = master.Database;
            Database? xdb = master.ReadOnly(tr =>
            {
                var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                if (!table.Has(entry.Block) || !(tr.GetObject(table[entry.Block], OpenMode.ForRead) is BlockTableRecord record) || !record.IsFromExternalReference)
                {
                    return null;
                }

                return record.GetXrefDatabase(false);
            });
            if (xdb is null)
            {
                return $"{entry.Block}: xref chưa được nạp trong bản vẽ tổng";
            }

            // PathName có thể là đường dẫn tương đối đã cũ (ví dụ file tổng được giải nén vào Temp).
            // Filename của database do AutoCAD đang dùng là nguồn hiện hành cho xref đã nạp.
            string path = xdb.Filename;
            if (string.IsNullOrWhiteSpace(path))
            {
                return $"{entry.Block}: AutoCAD không trả đường dẫn file xref đang nạp";
            }

            if (!File.Exists(path))
            {
                return $"{entry.Block}: không thấy file \"{path}\"";
            }

            if (docs.Cast<Document>().Any(d => string.Equals(SafeFull(d.Name), SafeFull(path), StringComparison.OrdinalIgnoreCase)))
            {
                return $"{entry.Block}: file đang mở ở tab khác — lưu, đóng tab đó rồi bấm lại";
            }

            if (IsLocked(path))
            {
                return $"{entry.Block}: file đang được mở ở máy / AutoCAD khác";
            }

            if (!entry.BackedUp)
            {
                BackUp(path);
            }

            Database previous = HostApplicationServices.WorkingDatabase;
            try
            {
                using (XrefFileLock.LockFile(xdb.XrefBlockId))
                {
                    xdb.RestoreOriginalXrefSymbols();
                    try
                    {
                        HostApplicationServices.WorkingDatabase = xdb;
                        xdb.Run(tr =>
                        {
                            foreach (KeyValuePair<string, DataEnvelope> pair in envelopes)
                            {
                                EnvelopeStore.WriteNamed(tr, xdb, pair.Key, pair.Value);
                            }
                        });
                        FlushDoorEdits(xdb, entry.DoorEdits, warnings);
                    }
                    finally
                    {
                        HostApplicationServices.WorkingDatabase = previous;
                        xdb.RestoreForwardingXrefSymbols();
                    }
                }

                return null;
            }
            catch
            {
                HostApplicationServices.WorkingDatabase = previous;
                throw;
            }
        }

        /// <summary>Đường dẫn lưu của xref <paramref name="block"/>; null = không còn.</summary>
        private static string? XrefPath(Transaction tr, Database db, string block)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            return table.Has(block) && tr.GetObject(table[block], OpenMode.ForRead) is BlockTableRecord record && record.IsFromExternalReference ? record.PathName ?? string.Empty : null;
        }

        // ---------- Mở tab xref, chọn sẵn cấu kiện ----------

        [CommandMethod(ProjectCommandNames.XrefPick, CommandFlags.Session)]
        public void XrefPickCommand()
        {
            (Document Doc, string Kind, string Id)? pending = PendingPick;
            PendingPick = null;
            Document? master = AcApp.DocumentManager.MdiActiveDocument;
            ProjectService? service = ProjectRuntime.Service;
            if (master is null || service is null || pending is null || !ReferenceEquals(pending.Value.Doc, master))
            {
                return;
            }

            try
            {
                Database db = master.Database;
                (string Name, string Path, string Id)? owner = master.ReadOnly(tr => XrefModels.FindOwner(XrefModels.Read(tr, db), pending.Value.Id) is XrefModel model
                    ? (model.Name, model.Path, model.RawId(pending.Value.Id))
                    : ((string, string, string)?)null);
                if (!(owner is (string Name, string Path, string Id) hit))
                {
                    TPArch.UI.Feedback.Toasts.Warning("Cấu kiện không còn trong xref", "deploy.pick");
                    return;
                }

                ProjectRuntime.PartnerOpeningPanel?.Hide();
                if (!(OpenXrefTab(master, service, hit.Name, hit.Path) is Document xref))
                {
                    return;
                }

                (ObjectId target, Extents3d? box) = xref.ReadOnly(tr =>
                {
                    ObjectId found = FindInModel(tr, xref.Database, pending.Value.Kind, hit.Id);
                    Extents3d? extents = null;
                    if (!found.IsNull && tr.GetObject(found, OpenMode.ForRead) is Entity entity)
                    {
                        try
                        {
                            extents = entity.GeometricExtents;
                        }
                        catch (Autodesk.AutoCAD.Runtime.Exception)
                        {
                            extents = null;
                        }
                    }

                    return (found, extents);
                });
                if (target.IsNull)
                {
                    TPArch.UI.Feedback.Toasts.Warning("Không tìm thấy cấu kiện trong tab xref", "deploy.pick");
                    return;
                }

                if (box is Extents3d view)
                {
                    var margin = new Vector2(1500, 1500);
                    ZoomToBox(xref.Editor, new Vector2(view.MinPoint.X, view.MinPoint.Y) - margin, new Vector2(view.MaxPoint.X, view.MaxPoint.Y) + margin);
                }

                xref.Editor.SetImpliedSelection(new[] { target }); // bộ theo dõi của module (Tường / Cửa / Cột) mở mini panel gốc
                TPArch.UI.Feedback.Toasts.Show(TPArch.Core.Feedback.NoticeKind.Info, "Sửa xong bấm Xong để về file tổng", "xref.normalize", "Xong", ProjectCommandNames.XrefNormalizeDone);
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi mở cấu kiện trong xref.", ex);
                TPArch.UI.Feedback.Toasts.Error("Lỗi khi mở xref — gõ TPA_DIAG, gửi file log");
            }
        }
    }
}
