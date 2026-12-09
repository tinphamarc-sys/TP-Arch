using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Grids;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Chuẩn hóa mặt bằng XREF (spec <c>docs/specs/project/xref-normalize.md</c>, chặng X1):
    /// <list type="bullet">
    /// <item><c>TPA_XREF_NORMALIZE</c> (file tổng): bấm xref → tầng (nhớ — câu 7) → sao lưu bản gốc lần đầu vào thư mục cá nhân (câu 10) → mở FILE XREF thành tab (câu 3), chép ⚙ Tiêu chuẩn,
    /// khung công trình, bộ kiểu từ file tổng sang, đặt tầng đang vẽ. Trong tab: <c>TPA_XREF_WALLS</c> (tường), các loại khác theo chặng sau.</item>
    /// <item><c>TPA_XREF_DONE</c> (trong tab): chép bộ kiểu (kiểu T&lt;dày&gt;, mã cửa chung — câu 6) về file tổng, LƯU file xref (giữ tên — câu 1), đóng tab, về file tổng, tải lại xref.</item>
    /// <item><c>TPA_XREF_CANCEL</c>: đóng tab không lưu.</item>
    /// <item>V7c (07/12, spec <c>normalize.md</c> mục 4): <c>TPA_XREF_NORMALIZE</c> bấm trúng BLOCK thường → gọi <c>TPA_BLOCK_OPEN</c> (mở tại chỗ);
    /// <c>TPA_XREF_DONE</c> khi bản vẽ có block đang mở → gọi <c>TPA_BLOCK_DONE</c>; bỏ = Ctrl+Z (file <c>ProjectCommands.PartnerBlocks.cs</c>).</item>
    /// </list>
    /// Lệnh chạy ở ngữ cảnh ứng dụng (Session — mở / đóng bản vẽ); ghi bản vẽ nào thì khóa bản vẽ đó.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Phiên chuẩn hóa đang mở (một lúc một xref).</summary>
        private sealed class XrefTab
        {
            public Document Master = null!;
            public Document Xref = null!;
            public string Path = string.Empty;
            public string Block = string.Empty;
            public string Level = string.Empty;

            /// <summary>Sửa cửa của file tổng đã ghi vào tab lúc mở (<see cref="XrefDoorEdits"/>).</summary>
            public List<XrefDoorEdit> Written = new List<XrefDoorEdit>();
        }

        private static XrefTab? _xrefSession;

        /// <summary>Phiên chuẩn hóa đang mở (file tổng + tab xref); đổi → thanh "Đang chuẩn hóa" ở đầu palette đọc lại.</summary>
        private static XrefTab? XrefSession
        {
            get => _xrefSession;
            set
            {
                bool changed = !ReferenceEquals(_xrefSession, value);
                _xrefSession = value;
                if (changed)
                {
                    NormalizeUiState.Raise();
                }
            }
        }

        /// <summary>
        /// Tên phiên chuẩn hóa cho thanh đầu palette: block đối tác đang mở tại chỗ trong bản vẽ hiện hành (V7c), không có thì xref đang chuẩn hóa (tab còn mở); không có
        /// phiên → chuỗi trống.
        /// </summary>
        internal static string NormalizeSessionName()
        {
            string block = NormalizeBlockSession();
            if (block.Length > 0)
            {
                return block;
            }

            XrefTab? tab = _xrefSession;
            return tab != null && IsOpen(tab.Xref) ? tab.Block : string.Empty;
        }

        /// <summary>
        /// Block đối tác đang mở tại chỗ trong bản vẽ hiện hành (V7c) — tên (+ số block còn lại); không có → trống. Trạng thái nằm trong bản vẽ (U / REDO đổi theo), chỉ
        /// ĐỌC (quy tắc 20). Tab xref của phiên chuẩn hóa xref: phiên xref lo (Xong đóng luôn block đang mở trong file đó).
        /// </summary>
        internal static string NormalizeBlockSession()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            XrefTab? tab = _xrefSession;
            if (doc is null || (tab != null && ReferenceEquals(doc, tab.Xref)))
            {
                return string.Empty;
            }

            try
            {
                return PartnerBlockRules.Describe(OpenPartnerBlocks(doc));
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Đọc block đối tác đang mở.", ex);
                return string.Empty;
            }
        }

        [CommandMethod(ProjectCommandNames.XrefNormalize, CommandFlags.Session | CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void XrefNormalizeCommand()
        {
            DocumentCollection docs = AcApp.DocumentManager;
            Document? master = docs.MdiActiveDocument;
            ProjectService? service = ProjectRuntime.Service;
            if (master is null || service is null)
            {
                return;
            }

            Editor ed = master.Editor;
            try
            {
                if (XrefSession != null && IsOpen(XrefSession.Xref))
                {
                    docs.MdiActiveDocument = XrefSession.Xref;
                    XrefSession.Xref.Editor.WriteMessage($"\nTP-Arch: đang chuẩn hóa {XrefSession.Block} — xong bấm Xong (TPA_XREF_DONE) hoặc Hủy (TPA_XREF_CANCEL).");
                    return;
                }

                XrefSession = null;
                // Đang chọn sẵn đúng một bản chèn (gợi ý "Block … đã chuẩn hóa · Mở") → lấy luôn, không hỏi lại.
                ObjectId target = ObjectId.Null;
                PromptSelectionResult implied = ed.SelectImplied();
                if (implied.Status == PromptStatus.OK && implied.Value != null)
                {
                    ObjectId[] chosen = implied.Value.GetObjectIds();
                    if (chosen.Length == 1 && chosen[0].ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(BlockReference))))
                    {
                        target = chosen[0];
                    }

                    ed.SetImpliedSelection(new ObjectId[0]);
                }

                if (target.IsNull)
                {
                    var ask = new PromptEntityOptions("\nBấm xref hoặc block cần mở để chuẩn hóa");
                    ask.SetRejectMessage("\nĐó không phải xref / block.");
                    ask.AddAllowedClass(typeof(BlockReference), false);
                    PromptEntityResult picked = ed.GetEntity(ask);
                    if (picked.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    target = picked.ObjectId;
                }

                Database db = master.Database;
                (string block, string stored, bool isXref) = db.Run(tr =>
                {
                    var reference = (BlockReference)tr.GetObject(target, OpenMode.ForRead);
                    var record = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                    return (record.Name, record.PathName ?? string.Empty, record.IsFromExternalReference);
                });
                if (!isXref)
                {
                    // V7c: block thường → mở tại chỗ bằng lệnh của BẢN VẼ (ghi trong lệnh Session để lại thêm bước UNDO rỗng — thử 07/12).
                    _pendingPartnerBlock = target;
                    EditSync.SendFollowUp(master, ProjectCommandNames.PartnerBlockOpen);
                    return;
                }

                OpenXrefTab(master, service, block, stored);
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi mở xref để chuẩn hóa.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi mở xref — {ex.Message} (chi tiết trong file log).");
                TPArch.UI.Feedback.Toasts.Error("Lỗi khi mở xref — gõ TPA_DIAG, gửi file log");
            }
        }

        /// <summary>
        /// Mở file xref <paramref name="block"/> thành tab chuẩn hóa: tầng (nhớ / hỏi), sao lưu lần đầu, chép dữ liệu dự án, ghi sửa cửa đang chờ của file tổng. null = không mở
        /// được (đã báo). Đang có tab: cùng xref → về tab đó, xref khác → báo.
        /// </summary>
        private static Document? OpenXrefTab(Document master, ProjectService service, string block, string stored)
        {
            DocumentCollection docs = AcApp.DocumentManager;
            Editor ed = master.Editor;
            if (XrefSession != null && IsOpen(XrefSession.Xref))
            {
                if (!string.Equals(XrefSession.Block, block, StringComparison.OrdinalIgnoreCase))
                {
                    ed.WriteMessage($"\nTP-Arch: đang mở tab {XrefSession.Block} — bấm Xong hoặc Hủy ở tab đó trước.");
                    TPArch.UI.Feedback.Toasts.Warning($"Đang mở tab {XrefSession.Block} — Xong / Hủy trước", "xref.normalize");
                    return null;
                }

                docs.MdiActiveDocument = XrefSession.Xref;
                return XrefSession.Xref;
            }

            XrefSession = null;
            Database db = master.Database;
            // File AutoCAD đang nạp cho xref này (không tính từ Database.Filename — sau lưu tự động nó là file .sv$ trong Temp); xref đã gỡ → theo đường dẫn lưu.
            string path = master.ReadOnly(tr => XrefFiles.Locate(tr, db, block));
            if (path.Length == 0)
            {
                path = XrefNormalize.Resolve(stored, XrefFiles.HostPath(db));
            }

            if (!File.Exists(path))
            {
                ed.WriteMessage($"\nTP-Arch: không thấy file xref \"{path}\" — tải lại xref (XREF › Reload) rồi chạy lại.");
                TPArch.UI.Feedback.Toasts.Warning("Không thấy file xref", "xref.normalize");
                return null;
            }

            Document? open = docs.Cast<Document>().FirstOrDefault(d => string.Equals(SafeFull(d.Name), SafeFull(path), StringComparison.OrdinalIgnoreCase));
            if (open is null && IsLocked(path))
            {
                ed.WriteMessage($"\nTP-Arch: file {System.IO.Path.GetFileName(path)} đang được mở ở máy / AutoCAD khác — đóng ở đó rồi chạy lại (không ghi đè).");
                TPArch.UI.Feedback.Toasts.Warning("File xref đang được mở ở máy khác", "xref.normalize");
                return null;
            }

            XrefNormalizeSettings normalize = db.Run(tr => ReadNormalize(tr, db));
            XrefNormalizeEntry? entry = XrefNormalize.Find(normalize, block);
            ProjectModel project = service.GetCurrent();
            string? levelId = entry != null && project.Levels.Any(l => l.Id == entry.LevelId) ? entry.LevelId : AskLevel(ed, project);
            if (levelId is null)
            {
                return null;
            }

            bool backedUp = entry?.BackedUp == true;
            if (!backedUp)
            {
                ed.WriteMessage($"\nTP-Arch: đã sao lưu bản gốc: {BackUp(path)}");
            }

            var waiting = new List<XrefDoorEdit>();
            using (master.LockDocument())
            {
                db.Run(tr =>
                {
                    XrefNormalizeEntry saved = XrefNormalize.Ensure(normalize, block, stored);
                    saved.LevelId = levelId;
                    saved.BackedUp = true;
                    waiting = saved.DoorEdits.ToList();
                    EnvelopeStore.WriteNamed(tr, db, XrefNormalize.Key, XrefNormalize.Serializer.Wrap(normalize));
                });
            }

            Document xref = open ?? docs.Open(path, false);
            docs.MdiActiveDocument = xref;
            // Bộ dữ liệu chung (spec project-share, người dùng 03/12): xref nhận mục CHƯA CÓ của file tổng — không chép đè tầng / lưới / thiết lập xref đã có (trước đây chép
            // một chiều toàn bộ TPA_PROJECT… làm mất lưới đã chuẩn hóa của xref). Khác nhau → icon Đồng bộ báo ở bên cũ hơn, bấm mới ghi.
            ProjectShareStore.JoinXref(master, xref);
            using (xref.LockDocument())
            {
                // Sổ mẫu block cửa → kiểu (mã cửa chung dự án, X3 câu 6): chỉ phần cửa, không chép mục xref của file tổng.
                xref.Database.Run(tr => EnvelopeStore.WriteNamed(tr, xref.Database, XrefNormalize.Key, XrefNormalize.Serializer.Wrap(new XrefNormalizeSettings { Doors = normalize.Doors })));
            }

            service.SetWorkingLevel(levelId);
            ProjectRuntime.Settings?.RaiseChanged();
            XrefSession = new XrefTab { Master = master, Xref = xref, Path = path, Block = block, Level = levelId };
            if (waiting.Count > 0)
            {
                // Sửa cửa làm trên hình triển khai: vào tab trước, để sửa tiếp trong tab không bị bản chờ ghi đè lúc Xong.
                var flushed = new List<string>();
                FlushDoorEdits(xref, waiting, flushed);
                XrefSession.Written = waiting;
                flushed.Distinct().Take(5).ToList().ForEach(w => xref.Editor.WriteMessage("\n  - " + w));
            }

            string level = project.Levels.FirstOrDefault(l => l.Id == levelId)?.Name ?? "chưa gán tầng";
            xref.Editor.WriteMessage($"\nTP-Arch: đang chuẩn hóa {block} ({level}). Tab Triển khai › Mặt bằng xref: Tường (pick nét / hatch tường mẫu) → Cửa (pick block cửa mẫu); xong bấm Xong (lưu, tải lại xref) hoặc Hủy.");
            TPArch.UI.Feedback.Toasts.Info($"Chuẩn hóa {block} ({level}) — Tường, Cửa rồi Xong", "xref.normalize");
            return xref;
        }

        /// <summary>Sao lưu file xref vào thư mục cá nhân (câu 10); trả đường dẫn bản sao.</summary>
        private static string BackUp(string path)
        {
            string folder = XrefNormalize.BackupFolder(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            Directory.CreateDirectory(folder);
            string copy = System.IO.Path.Combine(folder, XrefNormalize.BackupName(path, DateTime.Now));
            File.Copy(path, copy, true);
            return copy;
        }

        [CommandMethod(ProjectCommandNames.XrefNormalizeDone, CommandFlags.Session)]
        public void XrefNormalizeDoneCommand() => FinishXref(save: true);

        [CommandMethod(ProjectCommandNames.XrefNormalizeCancel, CommandFlags.Session)]
        public void XrefNormalizeCancelCommand() => FinishXref(save: false);

        private static void FinishXref(bool save)
        {
            XrefTab? tab = XrefSession;
            Document? active = AcApp.DocumentManager.MdiActiveDocument;
            // V7c: bản vẽ hiện hành (không phải tab xref của phiên) có block đối tác đang mở tại chỗ → Xong / Hủy là của block đó.
            if (active != null && (tab is null || !ReferenceEquals(active, tab.Xref)))
            {
                List<string> blocks = OpenPartnerBlocks(active);
                if (blocks.Count > 0 && save)
                {
                    EditSync.SendFollowUp(active, ProjectCommandNames.PartnerBlockDone); // ghi ở lệnh của bản vẽ — một bước UNDO
                    return;
                }

                if (blocks.Count > 0)
                {
                    active.Editor.WriteMessage($"\nTP-Arch: block {string.Join(", ", blocks)} đang mở tại chỗ — muốn bỏ thì bấm Ctrl+Z lùi tới lúc mở block; giữ thì bấm ✓ Xong.");
                    TPArch.UI.Feedback.Toasts.Info("Bỏ block đang mở: Ctrl+Z", "xref.normalize");
                    return;
                }
            }

            if (tab is null || !IsOpen(tab.Xref) || !IsOpen(tab.Master))
            {
                XrefSession = null;
                active?.Editor.WriteMessage("\nTP-Arch: không có xref / block nào đang chuẩn hóa (bấm Mở xref / block).");
                return;
            }

            try
            {
                List<XrefDoorMap>? doors = null;
                var written = new List<XrefDoorEdit>(tab.Written);
                if (save)
                {
                    // Sửa cửa trên file tổng sau lúc mở tab: ghi nốt trước khi lưu (bộ kiểu cửa chép ngược về file tổng không mất sửa đó).
                    List<XrefDoorEdit> now = tab.Master.ReadOnly(tr => XrefNormalize.Find(ReadNormalize(tr, tab.Master.Database), tab.Block)?.DoorEdits ?? new List<XrefDoorEdit>());
                    var before = new HashSet<string>(tab.Written.Select(e => JsonCodec.Serialize(e)), StringComparer.Ordinal);
                    List<XrefDoorEdit> later = now.Where(e => !before.Contains(JsonCodec.Serialize(e))).ToList();
                    if (later.Count > 0)
                    {
                        AcApp.DocumentManager.MdiActiveDocument = tab.Xref;
                        FlushDoorEdits(tab.Xref, later, new List<string>());
                        written.AddRange(later);
                    }

                    Database xdb = tab.Xref.Database;
                    using (tab.Xref.LockDocument())
                    {
                        // Kiểu / lưới dựng trong tab KHÔNG chép thẳng vào file tổng nữa (người dùng 03/12): file tổng đọc xref vừa lưu, icon Đồng bộ báo, bấm mới ghi.
                        xdb.Run(tr =>
                        {
                            // Block đối tác mở tại chỗ TRONG file xref (V7c) → đóng lại trước khi lưu (không lưu file ở trạng thái đang mở).
                            foreach ((ObjectId blockId, string _) in PartnerBlockSpaces.Editing(tr, xdb))
                            {
                                PartnerBlockSpaces.Close(tr, xdb, blockId);
                            }

                            if (EnvelopeStore.ReadNamed(tr, xdb, XrefNormalize.Key) is DataEnvelope map)
                            {
                                doors = XrefNormalize.Serializer.Unwrap(map).Doors; // tab bắt đầu bằng bản chép của file tổng → tập lớn hơn
                            }
                        });
                    }

                    tab.Xref.CloseAndSave(tab.Path);
                }
                else
                {
                    tab.Xref.CloseAndDiscard();
                }

                XrefSession = null;
                AcApp.DocumentManager.MdiActiveDocument = tab.Master;
                Database db = tab.Master.Database;
                using (tab.Master.LockDocument())
                {
                    ObjectId xrefId = ObjectId.Null;
                    db.Run(tr =>
                    {
                        XrefNormalizeSettings normalize = ReadNormalize(tr, db);

                        if (save)
                        {
                            if (XrefNormalize.Find(normalize, tab.Block) is XrefNormalizeEntry entry)
                            {
                                entry.Last = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                                XrefDoorEdits.Clear(entry, written);
                            }

                            if (doors != null)
                            {
                                normalize.Doors = doors;
                            }

                            EnvelopeStore.WriteNamed(tr, db, XrefNormalize.Key, XrefNormalize.Serializer.Wrap(normalize));
                        }

                        var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
                        xrefId = table.Has(tab.Block) ? table[tab.Block] : ObjectId.Null;
                    });
                    if (save && !xrefId.IsNull)
                    {
                        db.ReloadXrefs(new ObjectIdCollection { xrefId });
                    }
                }

                string text = save ? $"đã lưu {System.IO.Path.GetFileName(tab.Path)} và tải lại xref {tab.Block}" : $"đã đóng {System.IO.Path.GetFileName(tab.Path)} không lưu";
                tab.Master.Editor.WriteMessage("\nTP-Arch: " + text + ".");
                TPArch.UI.Feedback.Toasts.Success(char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1), "xref.normalize");
                ProjectRuntime.Service?.RaiseChanged();
                XrefUiState.Set(tab.Master.ReadOnly(tr => XrefDoorEdits.Pending(ReadNormalize(tr, db))));
                if (save)
                {
                    EditSync.SendFollowUp(tab.Master, ProjectCommandNames.RoomDeploySync); // hình triển khai theo xref vừa sửa (02/12)
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi đóng tab xref.", ex);
                active?.Editor.WriteMessage($"\nTP-Arch: lỗi khi lưu / đóng xref — {ex.Message} (chi tiết trong file log).");
                TPArch.UI.Feedback.Toasts.Error("Lỗi khi lưu xref — gõ TPA_DIAG, gửi file log");
            }
        }

        private static XrefNormalizeSettings ReadNormalize(Transaction tr, Database db) =>
            EnvelopeStore.ReadNamed(tr, db, XrefNormalize.Key) is DataEnvelope envelope ? XrefNormalize.Serializer.Unwrap(envelope) : new XrefNormalizeSettings();

        /// <summary>Tầng của xref: danh sách tầng của file tổng, mặc định tầng đang vẽ. null = Esc.</summary>
        private static string? AskLevel(Editor ed, ProjectModel project)
        {
            List<BuildingLevel> levels = project.Levels;
            if (levels.Count == 0)
            {
                return string.Empty; // chưa có tầng → chuẩn hóa không gán tầng (gán sau khi cần — ADR-0025), không bắt thêm tầng trước
            }

            int current = Math.Max(0, levels.FindIndex(l => l.Id == project.CurrentLevelId));
            for (int i = 0; i < levels.Count; i++)
            {
                ed.WriteMessage($"\n  {i + 1}. {levels[i].Name} ({ProjectRules.FormatCos(levels[i].Elevation)})");
            }

            var ask = new PromptIntegerOptions($"\nXref này là tầng số") { AllowNone = true, LowerLimit = 1, UpperLimit = levels.Count, DefaultValue = current + 1, UseDefaultValue = true };
            PromptIntegerResult answer = ed.GetInteger(ask);
            if (answer.Status == PromptStatus.None)
            {
                return levels[current].Id;
            }

            return answer.Status == PromptStatus.OK ? levels[answer.Value - 1].Id : null;
        }

        private static bool IsOpen(Document doc) => doc != null && AcApp.DocumentManager.Cast<Document>().Any(d => ReferenceEquals(d, doc));

        private static string SafeFull(string path)
        {
            try
            {
                return System.IO.Path.GetFullPath(path);
            }
            catch (System.Exception)
            {
                return path ?? string.Empty;
            }
        }

        /// <summary>File đang bị chương trình khác giữ (AutoCAD khác mở) — mở độc quyền thử, đóng ngay.</summary>
        private static bool IsLocked(string path)
        {
            try
            {
                using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    return false;
                }
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true; // chỉ đọc
            }
        }
    }
}
