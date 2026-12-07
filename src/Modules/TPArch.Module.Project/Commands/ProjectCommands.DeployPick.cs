using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_ROOM_DEPLOY_PICK — bấm cấu kiện (cửa, tường…) trên hình triển khai mà cấu kiện gốc đang nằm TRONG block tầng đã đóng (ADR-0022) → mở block tầng đó để sửa (B3,
    /// giữ mã) rồi chọn sẵn cấu kiện gốc → mini panel của nó hiện như trên mặt bằng gốc, sửa thẳng mô hình (R5, spec room-deploy câu 23; AGENTS.md mục 32). Một lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Cấu kiện chờ mở (bộ theo dõi đặt trước khi gửi lệnh).</summary>
        internal static (Document Doc, string Kind, string Id)? PendingPick { get; set; }

        [CommandMethod(ProjectCommandNames.RoomDeployPick, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RoomDeployPickCommand()
        {
            Run("mở cấu kiện trên hình triển khai", (doc, ed, service) =>
            {
                (Document Doc, string Kind, string Id)? pending = PendingPick;
                PendingPick = null;
                if (pending is null || !ReferenceEquals(pending.Value.Doc, doc) || string.IsNullOrEmpty(pending.Value.Id))
                {
                    return;
                }

                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    TPArch.UI.Feedback.Toasts.Warning("Đang sửa block — đóng rồi làm lại", "deploy.pick");
                    return;
                }

                Database db = doc.Database;
                string id = pending.Value.Id;
                bool partnerBlock = false;
                (int opened, ObjectId target) = db.Run(tr =>
                {
                    ObjectId inModel = FindInModel(tr, db, pending.Value.Kind, id);
                    if (!inModel.IsNull)
                    {
                        return (0, inModel); // tầng chưa đóng / đang mở sửa: chọn luôn
                    }

                    int count = 0;
                    foreach ((ObjectId blockId, GroupBlockData data) in GroupBlockSpaces.Definitions(tr, db).Where(d => !d.Data.Editing).ToList())
                    {
                        var block = (BlockTableRecord)tr.GetObject(blockId, OpenMode.ForRead);
                        if (block.Cast<ObjectId>().Any(e => Mentions(tr, e, id)))
                        {
                            count += PartnerBlockRules.IsPartner(data)
                                ? PartnerBlockSpaces.Reopen(tr, db, blockId, out _, out _) // block đối tác đã chuẩn hóa (V7c): mở tại chỗ
                                : GroupBlockPacker.OpenLevel(tr, db, data.LevelId, data.GridHandle); // mở cả tầng (như tự mở khi vẽ — B3)
                            partnerBlock = PartnerBlockRules.IsPartner(data);
                            break;
                        }
                    }

                    return (count, count > 0 ? FindInModel(tr, db, pending.Value.Kind, id) : ObjectId.Null);
                });

                if (opened > 0)
                {
                    ProjectRuntime.GroupEdit?.RaiseChanged();
                    NormalizeUiState.Raise();
                    TPArch.UI.Feedback.Toasts.Info(partnerBlock ? "Đã mở block đối tác để sửa — ✓ Xong khi xong" : "Đã mở block tầng để sửa — Lưu khi xong", "deploy.pick");
                }

                if (target.IsNull)
                {
                    TPArch.UI.Feedback.Toasts.Warning("Không tìm thấy cấu kiện gốc", "deploy.pick");
                    return;
                }

                if (target.Database != db || target.IsErased)
                {
                    TPArch.UI.Feedback.Toasts.Warning("Không tìm thấy cấu kiện gốc", "deploy.pick");
                    return;
                }

                ed.SetImpliedSelection(new[] { target }); // chọn sẵn → bộ theo dõi của module (Tường / Cửa…) mở mini panel
            });
        }

        /// <summary>Đối tượng có dữ liệu nhắc tới mã <paramref name="id"/> (mã đối tượng / mã cửa trong tường).</summary>
        private static bool Mentions(Transaction tr, ObjectId entityId, string id)
        {
            if (entityId.IsErased || !(tr.GetObject(entityId, OpenMode.ForRead) is Entity entity) || entity.ExtensionDictionary.IsNull)
            {
                return false;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, entity);
            return envelope != null && (envelope.Payload.IndexOf("\"id\":\"" + id + "\"", StringComparison.Ordinal) >= 0
                || envelope.Payload.IndexOf("\"openingId\":\"" + id + "\"", StringComparison.Ordinal) >= 0);
        }

        private static bool IsComponent(string type) =>
            type.StartsWith("tpa.wall", StringComparison.Ordinal) || type == "tpa.opening" || type == "tpa.column" || type == "tpa.beam" || type == "tpa.slab";

        /// <summary>Cấu kiện gốc trong Model sau khi mở: ưu tiên block có đúng loại (block cửa riêng) hơn dữ liệu tường chứa mã cửa.</summary>
        private static ObjectId FindInModel(Transaction tr, Database db, string kind, string id)
        {
            ObjectId fallback = ObjectId.Null;
            // CHỈ Model thật (ModelEntities gồm cả đối tượng trong định nghĩa block nhóm — chọn chúng bằng SetImpliedSelection → eInvalidInput)
            foreach (ObjectId entityId in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
            {
                if (!Mentions(tr, entityId, id))
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(tr, tr.GetObject(entityId, OpenMode.ForRead));
                if (envelope is null || RoomDeployStorage.IsDeploy(envelope) || !IsComponent(envelope.Type))
                {
                    continue; // chỉ cấu kiện BIM (block nhóm / khung mặt cắt cũng có trường "id" — không chọn nhầm)
                }

                if (string.Equals(envelope.Type, "tpa.wall", StringComparison.Ordinal) && kind != "wall")
                {
                    fallback = fallback.IsNull ? entityId : fallback;
                    continue;
                }

                return entityId;
            }

            return fallback;
        }
    }
}
