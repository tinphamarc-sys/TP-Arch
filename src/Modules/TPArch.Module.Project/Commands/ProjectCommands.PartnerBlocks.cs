using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Block đối tác mở TẠI CHỖ để chuẩn hóa (V7c, spec <c>docs/specs/project/normalize.md</c> mục 4 — người dùng chốt 07/12):
    /// <list type="bullet">
    /// <item><c>TPA_BLOCK_OPEN</c>: bản chèn đang chọn sẵn (hoặc bấm) → nét trong block về Model như nét thường (giữ handle), các bản chèn khác hiện hình cũ; các nút bước
    /// Tường / Cửa / … chạy như trên nét CAD. <c>TPA_XREF_NORMALIZE</c> (Mở xref / block) tự gọi lệnh này khi bấm trúng block thường.</item>
    /// <item><c>TPA_BLOCK_DONE</c>: đóng lại mọi block đang mở của bản vẽ (đối tượng cũ + tường / cửa vừa dựng về block, giữ tên) — nút ✓ Xong ở đầu palette.</item>
    /// </list>
    /// Hai lệnh chạy ở ngữ cảnh BẢN VẼ (không Session): mỗi lệnh đúng MỘT bước UNDO — thử 07/12: ghi bản vẽ trong lệnh Session (khóa bản vẽ) để lại thêm một bước rỗng,
    /// phải Ctrl+Z hai lần (quy tắc 20). Bỏ phiên = Ctrl+Z; tool không tự hoàn tác (AGENTS mục 29).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Bản chèn lệnh Session (Mở xref / block) vừa bấm, chờ <c>TPA_BLOCK_OPEN</c> lấy (lựa chọn sẵn có thể đã bị bỏ).</summary>
        private static ObjectId _pendingPartnerBlock = ObjectId.Null;

        [CommandMethod(ProjectCommandNames.PartnerBlockOpen, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void PartnerBlockOpenCommand()
        {
            Run("mở block để chuẩn hóa", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ObjectId target = _pendingPartnerBlock;
                _pendingPartnerBlock = ObjectId.Null;
                if (target.IsNull || target.IsErased || target.Database != db)
                {
                    target = ObjectId.Null;
                    PromptSelectionResult implied = ed.SelectImplied();
                    if (implied.Status == PromptStatus.OK && implied.Value != null)
                    {
                        ObjectId[] chosen = implied.Value.GetObjectIds();
                        if (chosen.Length == 1 && chosen[0].ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(BlockReference))))
                        {
                            target = chosen[0];
                        }
                    }
                }

                ed.SetImpliedSelection(new ObjectId[0]);
                if (target.IsNull)
                {
                    var ask = new PromptEntityOptions("\nBấm block cần mở để chuẩn hóa");
                    ask.SetRejectMessage("\nĐó không phải block.");
                    ask.AddAllowedClass(typeof(BlockReference), false);
                    PromptEntityResult picked = ed.GetEntity(ask);
                    if (picked.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    target = picked.ObjectId;
                }

                bool isXref = db.Run(tr => tr.GetObject(target, OpenMode.ForRead) is BlockReference reference
                    && tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord record && record.IsFromExternalReference);
                if (isXref)
                {
                    ed.WriteMessage("\nTP-Arch: đó là xref — bấm Mở xref / block (nhóm Chuẩn hóa) để mở file xref thành tab.");
                    return;
                }

                OpenPartnerBlock(doc, target);
            });
        }

        [CommandMethod(ProjectCommandNames.PartnerBlockDone)]
        public void PartnerBlockDoneCommand()
        {
            Run("đóng lại block", (doc, ed, service) =>
            {
                if (!ClosePartnerBlocks(doc))
                {
                    ed.WriteMessage("\nTP-Arch: không có block nào đang mở để chuẩn hóa.");
                    NormalizeUiState.Raise();
                }
            });
        }

        /// <summary>Tên các block đối tác đang mở tại chỗ trong <paramref name="doc"/> (chỉ ĐỌC — gọi được ngoài lệnh).</summary>
        private static List<string> OpenPartnerBlocks(Document doc)
        {
            try
            {
                return doc.ReadOnly(tr => PartnerBlockSpaces.Editing(tr, doc.Database).Select(e => e.Name).ToList());
            }
            catch (System.Exception ex)
            {
                ProjectRuntime.Logger?.Error("Đọc block đối tác đang mở.", ex);
                return new List<string>();
            }
        }

        /// <summary>Mở block của bản chèn <paramref name="referenceId"/> tại chỗ (trong lệnh của bản vẽ — một bước UNDO).</summary>
        private static void OpenPartnerBlock(Document doc, ObjectId referenceId)
        {
            Editor ed = doc.Editor;
            Database db = doc.Database;
            string name = string.Empty;
            string? problem = null;
            int count = db.Run(tr => PartnerBlockSpaces.Open(tr, db, referenceId, out name, out problem));
            if (problem != null)
            {
                ed.WriteMessage($"\nTP-Arch: chưa mở được block{(name.Length > 0 ? " " + name : string.Empty)} — {problem}.");
                TPArch.UI.Feedback.Toasts.Warning("Chưa mở được block — xem dòng lệnh", "xref.normalize");
                return;
            }

            Regen(ed); // bản chèn lồng trong block khác vẽ lại theo bản chụp
            NormalizeUiState.Raise();
            ProjectRuntime.GroupEdit?.RaiseChanged();
            ed.WriteMessage($"\nTP-Arch: đã mở block {name} tại chỗ ({count} đối tượng) — bấm Tường / Cửa / Nét thấy / Cột / Trục của nhóm Chuẩn hóa (hút layer → quét chọn); xong bấm ✓ Xong ở đầu palette ({ProjectCommandNames.PartnerBlockDone}). Bỏ: Ctrl+Z.");
            TPArch.UI.Feedback.Toasts.Show(TPArch.Core.Feedback.NoticeKind.Success, $"Đã mở block {name}", "xref.normalize", "Xong", ProjectCommandNames.PartnerBlockDone);
        }

        /// <summary>Đóng lại mọi block đối tác đang mở của <paramref name="doc"/> (trong lệnh của bản vẽ — một bước UNDO). false = không có block nào đang mở.</summary>
        private static bool ClosePartnerBlocks(Document doc)
        {
            Database db = doc.Database;
            List<(ObjectId Id, string Name)> open = db.Run(tr => PartnerBlockSpaces.Editing(tr, db));
            if (open.Count == 0)
            {
                return false;
            }

            Editor ed = doc.Editor;
            string names = string.Join(", ", open.Select(o => o.Name));
            int total = db.Run(tr => open.Sum(o => Math.Max(0, PartnerBlockSpaces.Close(tr, db, o.Id))));
            Regen(ed);
            ed.WriteMessage($"\nTP-Arch: đã đóng lại block {names} ({total} đối tượng, giữ tên) — tường / cửa vừa chuẩn hóa nằm trong block; sửa tiếp: bấm block rồi Mở.");
            TPArch.UI.Feedback.Toasts.Success($"Đã đóng lại block {names}", "xref.normalize");
            NormalizeUiState.Raise();
            ProjectRuntime.GroupEdit?.RaiseChanged();
            return true;
        }

        private static void Regen(Editor ed)
        {
            try
            {
                ed.Regen();
            }
            catch (System.Exception)
            {
                // Không REGEN được: hình đúng sau lần vẽ lại kế.
            }
        }
    }
}
