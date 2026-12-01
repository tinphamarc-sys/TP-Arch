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
        }

        private static XrefTab? _xrefTab;

        [CommandMethod(ProjectCommandNames.XrefNormalize, CommandFlags.Session)]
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
                if (_xrefTab != null && IsOpen(_xrefTab.Xref))
                {
                    docs.MdiActiveDocument = _xrefTab.Xref;
                    _xrefTab.Xref.Editor.WriteMessage($"\nTP-Arch: đang chuẩn hóa {_xrefTab.Block} — xong bấm Xong (TPA_XREF_DONE) hoặc Hủy (TPA_XREF_CANCEL).");
                    return;
                }

                _xrefTab = null;
                var ask = new PromptEntityOptions("\nBấm vào mặt bằng XREF cần chuẩn hóa");
                ask.SetRejectMessage("\nĐó không phải xref.");
                ask.AddAllowedClass(typeof(BlockReference), true);
                PromptEntityResult picked = ed.GetEntity(ask);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                Database db = master.Database;
                (string block, string stored, bool isXref) = db.Run(tr =>
                {
                    var reference = (BlockReference)tr.GetObject(picked.ObjectId, OpenMode.ForRead);
                    var record = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                    return (record.Name, record.PathName ?? string.Empty, record.IsFromExternalReference);
                });
                if (!isXref)
                {
                    ed.WriteMessage("\nTP-Arch: đó là block thường, không phải xref — chèn mặt bằng bằng XATTACH rồi chạy lại.");
                    return;
                }

                string path = XrefNormalize.Resolve(stored, db.Filename);
                if (!File.Exists(path))
                {
                    ed.WriteMessage($"\nTP-Arch: không thấy file xref \"{path}\" — tải lại xref (XREF › Reload) rồi chạy lại.");
                    return;
                }

                Document? open = docs.Cast<Document>().FirstOrDefault(d => string.Equals(SafeFull(d.Name), SafeFull(path), StringComparison.OrdinalIgnoreCase));
                if (open is null && IsLocked(path))
                {
                    ed.WriteMessage($"\nTP-Arch: file {System.IO.Path.GetFileName(path)} đang được mở ở máy / AutoCAD khác — đóng ở đó rồi chạy lại (không ghi đè).");
                    return;
                }

                XrefNormalizeSettings normalize = db.Run(tr => ReadNormalize(tr, db));
                XrefNormalizeEntry? entry = XrefNormalize.Find(normalize, block);
                ProjectModel project = service.GetCurrent();
                string? levelId = entry != null && project.Levels.Any(l => l.Id == entry.LevelId) ? entry.LevelId : AskLevel(ed, project);
                if (levelId is null)
                {
                    return;
                }

                bool backedUp = entry?.BackedUp == true;
                if (!backedUp)
                {
                    string folder = XrefNormalize.BackupFolder(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
                    Directory.CreateDirectory(folder);
                    string copy = System.IO.Path.Combine(folder, XrefNormalize.BackupName(path, DateTime.Now));
                    File.Copy(path, copy, true);
                    ed.WriteMessage($"\nTP-Arch: đã sao lưu bản gốc: {copy}");
                }

                var envelopes = new Dictionary<string, DataEnvelope>();
                using (master.LockDocument())
                {
                    db.Run(tr =>
                    {
                        foreach (string key in XrefNormalize.CopiedKeys)
                        {
                            if (EnvelopeStore.ReadNamed(tr, db, key) is DataEnvelope envelope)
                            {
                                envelopes[key] = envelope;
                            }
                        }

                        XrefNormalizeEntry saved = XrefNormalize.Ensure(normalize, block, stored);
                        saved.LevelId = levelId;
                        saved.BackedUp = true;
                        EnvelopeStore.WriteNamed(tr, db, XrefNormalize.Key, XrefNormalize.Serializer.Wrap(normalize));
                    });
                }

                Document xref = open ?? docs.Open(path, false);
                docs.MdiActiveDocument = xref;
                using (xref.LockDocument())
                {
                    xref.Database.Run(tr =>
                    {
                        foreach (KeyValuePair<string, DataEnvelope> pair in envelopes)
                        {
                            EnvelopeStore.WriteNamed(tr, xref.Database, pair.Key, pair.Value); // file tổng là nguồn chuẩn của dự án (câu 6–8)
                        }

                        // Sổ mẫu block cửa → kiểu (mã cửa chung dự án, X3 câu 6): chỉ phần cửa, không chép mục xref của file tổng.
                        EnvelopeStore.WriteNamed(tr, xref.Database, XrefNormalize.Key, XrefNormalize.Serializer.Wrap(new XrefNormalizeSettings { Doors = normalize.Doors }));
                    });
                }

                service.SetWorkingLevel(levelId);
                ProjectRuntime.Settings?.RaiseChanged();
                _xrefTab = new XrefTab { Master = master, Xref = xref, Path = path, Block = block, Level = levelId };
                string level = project.Levels.FirstOrDefault(l => l.Id == levelId)?.Name ?? string.Empty;
                xref.Editor.WriteMessage($"\nTP-Arch: đang chuẩn hóa {block} ({level}). Tab Triển khai › Mặt bằng xref: Tường (pick nét / hatch tường mẫu) → Cửa (pick block cửa mẫu); xong bấm Xong (lưu, tải lại xref) hoặc Hủy.");
                TPArch.UI.Feedback.Toasts.Info($"Chuẩn hóa {block} ({level}) — Tường, Cửa rồi Xong", "xref.normalize");
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Lỗi khi mở xref để chuẩn hóa.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi mở xref — {ex.Message} (chi tiết trong file log).");
                TPArch.UI.Feedback.Toasts.Error("Lỗi khi mở xref — gõ TPA_DIAG, gửi file log");
            }
        }

        [CommandMethod(ProjectCommandNames.XrefNormalizeDone, CommandFlags.Session)]
        public void XrefNormalizeDoneCommand() => FinishXref(save: true);

        [CommandMethod(ProjectCommandNames.XrefNormalizeCancel, CommandFlags.Session)]
        public void XrefNormalizeCancelCommand() => FinishXref(save: false);

        private static void FinishXref(bool save)
        {
            XrefTab? tab = _xrefTab;
            Document? active = AcApp.DocumentManager.MdiActiveDocument;
            if (tab is null || !IsOpen(tab.Xref) || !IsOpen(tab.Master))
            {
                _xrefTab = null;
                active?.Editor.WriteMessage("\nTP-Arch: không có xref nào đang chuẩn hóa (bấm Chuẩn hóa xref trên file tổng).");
                return;
            }

            try
            {
                var returned = new Dictionary<string, DataEnvelope>();
                List<XrefDoorMap>? doors = null;
                GridSystem? xrefGrid = null;
                string gridNote = string.Empty;
                if (save)
                {
                    Database xdb = tab.Xref.Database;
                    using (tab.Xref.LockDocument())
                    {
                        xdb.Run(tr =>
                        {
                            foreach (string key in XrefNormalize.ReturnedKeys)
                            {
                                if (EnvelopeStore.ReadNamed(tr, xdb, key) is DataEnvelope envelope)
                                {
                                    returned[key] = envelope;
                                }
                            }

                            if (EnvelopeStore.ReadNamed(tr, xdb, ProjectStorage.Key) is DataEnvelope project)
                            {
                                xrefGrid = ProjectStorage.Serializer.Unwrap(project).Grid; // lưới dựng trong tab (X4) → lưới chung nếu file tổng chưa có (câu 8)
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

                _xrefTab = null;
                AcApp.DocumentManager.MdiActiveDocument = tab.Master;
                Database db = tab.Master.Database;
                using (tab.Master.LockDocument())
                {
                    ObjectId xrefId = ObjectId.Null;
                    db.Run(tr =>
                    {
                        foreach (KeyValuePair<string, DataEnvelope> pair in returned)
                        {
                            EnvelopeStore.WriteNamed(tr, db, pair.Key, pair.Value); // kiểu T<dày>, mã cửa mới → chung dự án
                        }

                        XrefNormalizeSettings normalize = ReadNormalize(tr, db);
                        if (save && EnvelopeStore.ReadNamed(tr, db, ProjectStorage.Key) is DataEnvelope masterEnvelope)
                        {
                            ProjectModel masterProject = ProjectStorage.Serializer.Unwrap(masterEnvelope);
                            if (XrefGrid.SharedAfter(masterProject.Grid, xrefGrid, out gridNote) is GridSystem sharedGrid)
                            {
                                masterProject.Grid = sharedGrid;
                                EnvelopeStore.WriteNamed(tr, db, ProjectStorage.Key, ProjectStorage.Serializer.Wrap(masterProject));
                            }
                        }

                        if (save)
                        {
                            if (XrefNormalize.Find(normalize, tab.Block) is XrefNormalizeEntry entry)
                            {
                                entry.Last = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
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

                string text = (save ? $"đã lưu {System.IO.Path.GetFileName(tab.Path)} và tải lại xref {tab.Block}" : $"đã đóng {System.IO.Path.GetFileName(tab.Path)} không lưu")
                    + (gridNote.Length > 0 ? "; " + gridNote : string.Empty);
                tab.Master.Editor.WriteMessage("\nTP-Arch: " + text + ".");
                TPArch.UI.Feedback.Toasts.Success(char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1), "xref.normalize");
                ProjectRuntime.Service?.RaiseChanged();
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
                ed.WriteMessage("\nTP-Arch: file tổng chưa có tầng — mở Trục & Cos › bảng tầng, thêm tầng rồi chạy lại.");
                return null;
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
