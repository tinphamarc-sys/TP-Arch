using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Project;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Sửa block tầng bằng tool (ADR-0022, chặng B3):
    /// <list type="bullet">
    /// <item>bấm chọn MỘT bản chèn block nhóm (mặt bằng gốc, khi không có lệnh) → thông báo nhỏ có nút "Sửa" (gửi <c>TPA_GROUP_EDIT</c>, lấy lựa chọn sẵn);</item>
    /// <item>trạng thái "đang sửa" cho thanh ở đầu palette (<see cref="Changed"/>, <see cref="Editing"/>) — đọc lại sau lệnh TPA_GROUP_* / U / đổi bản vẽ;</item>
    /// <item><see cref="IGroupBlockEditor.OpenWorkingLevel"/> cho lệnh vẽ / đặt của module khác (tự mở tầng đang vẽ).</item>
    /// </list>
    /// Chỉ ĐỌC bản vẽ ngoài lệnh (<c>doc.ReadOnly</c> — quy tắc 20); ghi chỉ trong lệnh.
    /// </summary>
    internal sealed class GroupBlockEditService : IGroupBlockEditor, IDisposable
    {
        private const string ToastGroup = "Block tầng";

        private readonly ProjectService _service;
        private readonly HashSet<Document> _attached = new HashSet<Document>();
        private readonly HashSet<long> _offered = new HashSet<long>();
        private bool _disposed;

        public GroupBlockEditService(ProjectService service)
        {
            _service = service ?? throw new ArgumentNullException(nameof(service));
            DocumentCollection documents = AcApp.DocumentManager;
            foreach (Document doc in documents)
            {
                Attach(doc);
            }

            documents.DocumentCreated += OnDocumentCreated;
            documents.DocumentToBeDestroyed += OnDocumentToBeDestroyed;
            documents.DocumentBecameCurrent += OnDocumentBecameCurrent;
        }

        /// <summary>Trạng thái đang sửa đổi (mở / lưu / U / đổi bản vẽ).</summary>
        public event EventHandler? Changed;

        /// <summary>Tên vị trí (MBT1…) + tên block của các tầng đang mở sửa trong bản vẽ hiện hành; trống = không sửa gì.</summary>
        public List<(string Location, List<string> Names)> Editing()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return new List<(string, List<string>)>();
            }

            try
            {
                return doc.ReadOnly(tr => GroupBlockPacker.EditingLevels(tr, doc.Database).Select(e => (e.Location, e.Names)).ToList());
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Đọc trạng thái sửa block tầng.", ex);
                return new List<(string, List<string>)>();
            }
        }

        /// <summary>Báo thanh "Đang sửa" đọc lại (lệnh mở / lưu gọi).</summary>
        public void RaiseChanged() => Changed?.Invoke(this, EventArgs.Empty);

        public bool OpenWorkingLevel()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return false;
            }

            string levelId = _service.GetCurrent().CurrentLevelId ?? string.Empty;
            int opened;
            try
            {
                opened = doc.Database.Run(tr =>
                {
                    int count = 0;
                    foreach (long grid in GroupBlockPacker.Levels(tr, doc.Database).Where(d => d.Data.LevelId == levelId && !d.Data.Editing)
                        .Select(d => d.Data.GridHandle).Distinct().ToList())
                    {
                        count += GroupBlockPacker.OpenLevel(tr, doc.Database, levelId, grid);
                    }

                    return count;
                });
            }
            catch (System.Exception ex)
            {
                // Không mở được: lệnh vẽ vẫn chạy tiếp (đối tượng rời được gom ở lần Lưu / Đóng sau).
                ProjectRuntime.Logger?.Error("Tự mở block tầng.", ex);
                TPArch.UI.Feedback.Toasts.Warning("Chưa mở được block tầng", ToastGroup);
                return false;
            }

            if (opened == 0)
            {
                return false;
            }

            try
            {
                doc.Editor.Regen(); // trích đoạn lồng trong block khác vẽ lại theo bản chụp
            }
            catch (System.Exception)
            {
                // Không REGEN được: hình đúng sau lần vẽ lại kế.
            }

            doc.Editor.WriteMessage("\nTP-Arch: tầng đang vẽ đã đóng block — đã mở để sửa. Xong bấm Lưu (TPA_GROUP_SAVE).");
            TPArch.UI.Feedback.Toasts.Show(TPArch.Core.Feedback.NoticeKind.Info, "Đã mở block tầng để sửa", ToastGroup, "Lưu", ProjectCommandNames.GroupSave);
            RaiseChanged();
            return true;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            try
            {
                DocumentCollection documents = AcApp.DocumentManager;
                documents.DocumentCreated -= OnDocumentCreated;
                documents.DocumentToBeDestroyed -= OnDocumentToBeDestroyed;
                documents.DocumentBecameCurrent -= OnDocumentBecameCurrent;
                foreach (Document doc in _attached.ToList())
                {
                    Detach(doc);
                }
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng: bỏ qua.
            }

            _attached.Clear();
        }

        private void OnDocumentCreated(object sender, DocumentCollectionEventArgs e) => Attach(e.Document);

        private void OnDocumentToBeDestroyed(object sender, DocumentCollectionEventArgs e)
        {
            if (e.Document != null && _attached.Remove(e.Document))
            {
                Detach(e.Document);
            }
        }

        private void OnDocumentBecameCurrent(object sender, DocumentCollectionEventArgs e)
        {
            try
            {
                RaiseChanged();
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Đổi bản vẽ — thanh block tầng.", ex);
            }
        }

        private void Attach(Document? doc)
        {
            if (doc != null && _attached.Add(doc))
            {
                doc.ImpliedSelectionChanged += OnImpliedSelectionChanged;
                doc.CommandEnded += OnCommandEnded;
            }
        }

        private void Detach(Document doc)
        {
            doc.ImpliedSelectionChanged -= OnImpliedSelectionChanged;
            doc.CommandEnded -= OnCommandEnded;
        }

        private static readonly HashSet<string> RefreshAfter = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ProjectCommandNames.GroupPack, ProjectCommandNames.GroupUnpack, ProjectCommandNames.GroupEdit, ProjectCommandNames.GroupSave,
            ProjectCommandNames.RoomDeploy, ProjectCommandNames.PartnerBlockOpen, ProjectCommandNames.PartnerBlockDone, "U", "UNDO", "REDO", "MREDO",
        };

        private void OnCommandEnded(object sender, CommandEventArgs e)
        {
            try
            {
                if (RefreshAfter.Contains(e.GlobalCommandName ?? string.Empty))
                {
                    RaiseChanged();
                }
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Sau lệnh — thanh block tầng.", ex);
            }
        }

        /// <summary>
        /// Chọn đúng MỘT bản chèn block nhóm chưa mở → gợi ý "Block tầng MBT1 · Sửa" — MỘT lần mỗi bản chèn mỗi phiên (bản chèn gốc phủ cả mặt bằng: bấm đâu cũng trúng).
        /// </summary>
        private void OnImpliedSelectionChanged(object sender, EventArgs e)
        {
            if (!(sender is Document doc) || !ReferenceEquals(doc, AcApp.DocumentManager.MdiActiveDocument) || !string.IsNullOrEmpty(doc.CommandInProgress))
            {
                return;
            }

            try
            {
                PromptSelectionResult selection = doc.Editor.SelectImplied();
                if (selection.Status != PromptStatus.OK || selection.Value is null || selection.Value.Count != 1)
                {
                    return;
                }

                ObjectId id = selection.Value.GetObjectIds()[0];
                (string? name, bool partner) = doc.ReadOnly(tr =>
                    tr.GetObject(id, OpenMode.ForRead) is BlockReference reference && GroupBlockSpaces.Read(tr, reference.BlockTableRecord) is GroupBlockData data
                    && !data.Editing ? (data.Location, PartnerBlockRules.IsPartner(data)) : ((string?)null, false));
                if (name is null || !_offered.Add(id.Handle.Value))
                {
                    return;
                }

                if (partner)
                {
                    // Block đối tác đã chuẩn hóa (V7c): tường / cửa tool nằm trong block → mở tại chỗ để sửa (lệnh lấy bản chèn đang chọn).
                    TPArch.UI.Feedback.Toasts.Show(TPArch.Core.Feedback.NoticeKind.Info, "Block " + name + " đã chuẩn hóa", "xref.normalize", "Mở", ProjectCommandNames.PartnerBlockOpen);
                    return;
                }

                TPArch.UI.Feedback.Toasts.Show(TPArch.Core.Feedback.NoticeKind.Info, "Block tầng " + name, ToastGroup, "Sửa", ProjectCommandNames.GroupEdit);
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Gợi ý mở block tầng.", ex);
            }
        }
    }
}
