using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Module.Partner.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Partner.Commands.AdoptCommands))]

namespace TPArch.Module.Partner.Commands
{
    /// <summary>
    /// TPA_ADOPT — nhận nuôi (ADR-0011 I8b, spec interop "Ghi chú I8b"): chọn sẵn hoặc chọn các đối tượng chưa có dữ liệu BIM — block cửa (TPA_CUA_…,
    /// block của model / kiểu cửa, block động công ty), block đồ nội thất thư viện, nét line / polyline trên layer tim tường → cửa trên tường gần nhất
    /// / đồ nội thất / tường của tool. Mỗi đối tượng một giao dịch (lỗi → giữ nguyên đối tượng đó + báo). Dùng chung bộ nhận nuôi với bảng thay đổi.
    /// </summary>
    public sealed class AdoptCommands
    {
        [CommandMethod(PartnerCommandNames.Adopt, CommandFlags.Modal | CommandFlags.UsePickSet)]
        public void Adopt()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            Database db = doc.Database;
            try
            {
                PromptSelectionResult selection = ed.SelectImplied();
                if (selection.Status != PromptStatus.OK)
                {
                    selection = ed.GetSelection(new PromptSelectionOptions
                    {
                        MessageForAdding = "\nChọn block cửa / nội thất thư viện, nét trên layer tim tường cần nhận nuôi",
                    });
                }

                if (selection.Status != PromptStatus.OK)
                {
                    return;
                }

                var changes = new List<PartnerChange>();
                int unknown = 0;
                db.Run(tr =>
                {
                    AdoptionCatalog catalog = Adopters.Catalog(tr, db);
                    foreach (ObjectId id in selection.Value.GetObjectIds())
                    {
                        if (Adopters.Capture(tr, tr.GetObject(id, OpenMode.ForRead), catalog) is BimFingerprint actual)
                        {
                            changes.Add(new PartnerChange
                            {
                                Kind = actual.Kind,
                                ChangeType = ChangeTypes.Added,
                                Block = actual.Block,
                                TheirHandle = id.Handle.Value,
                                Theirs = actual,
                                InOpenFile = true,
                                SourceFile = "TPA_ADOPT",
                            });
                        }
                        else
                        {
                            unknown++;
                        }
                    }
                });

                if (changes.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có đối tượng nào nhận nuôi được (đã là của tool, hoặc không phải block thư viện / nét trên layer tim tường).");
                    return;
                }

                foreach (IGrouping<string, PartnerChange> kind in changes.GroupBy(c => c.Kind))
                {
                    if (Adopters.Find(kind.Key) is IPartnerApplierPreparation preparation)
                    {
                        PartnerApplyRunner.Prepare(db, preparation, kind.ToList(), (m, ex) => PartnerRuntime.Logger?.Error(m, ex));
                    }
                }

                foreach (PartnerChange change in changes)
                {
                    PartnerApplyRunner.ApplyOne(db, change, (m, ex) => PartnerRuntime.Logger?.Error(m, ex));
                }

                int done = changes.Count(c => ApplyStatuses.IsDone(c.ApplyStatus));
                ed.WriteMessage($"\nTP-Arch: đã nhận nuôi {done}/{changes.Count} đối tượng"
                    + (unknown > 0 ? $" ({unknown} đối tượng khác không nhận ra — bỏ qua)." : "."));
                foreach (PartnerChange change in changes.Where(c => c.ApplyMessage.Length > 0))
                {
                    ed.WriteMessage($"\n  - {BimKinds.DisplayName(change.Kind)} {change.Block}: {ApplyStatuses.DisplayName(change.ApplyStatus)} — {change.ApplyMessage}");
                }
            }
            catch (System.Exception ex)
            {
                PartnerRuntime.Logger?.Error("Lỗi khi nhận nuôi đối tượng.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi nhận nuôi — {ex.Message}");
            }
        }
    }
}
