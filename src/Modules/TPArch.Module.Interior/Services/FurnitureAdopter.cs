using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interior;
using TPArch.Core.Interop;
using TPArch.Core.Settings;

namespace TPArch.Module.Interior.Services
{
    /// <summary>
    /// Nhận nuôi BLOCK ĐỒ NỘI THẤT chưa có dữ liệu BIM (ADR-0011 I8b): đồ dựng sẵn <c>TPA_NT_…</c>, đồ thư viện file <c>TPA_NTF_…</c>, block đã dùng làm
    /// đồ trong bản vẽ (Core <see cref="FurnitureAdoption"/>). Block nằm ngay trong file → gắn dữ liệu + vân tay vào CHÍNH block đó (giữ tư thế);
    /// từ file đối tác → đặt đồ mới cùng tư thế. Bảng thống kê nội thất cập nhật.
    /// </summary>
    internal sealed class FurnitureAdopter : IAdopter, IPartnerApplierPreparation
    {
        public string Kind => BimKinds.Furniture;

        public IEnumerable<string> BlockPrefixes => new[] { InteriorObjects.FurniturePrefix };

        public IEnumerable<string> BlockNames(Transaction tr, Database mine) =>
            FurnitureStore.All(tr, mine).Where(f => f.Furniture.Source == FurnitureSource.Drawing).Select(f => f.Furniture.Key).Distinct();

        public IEnumerable<string> CurveLayers(Transaction tr, Database mine) => Array.Empty<string>();

        /// <summary>
        /// Đồ là block động (ADR-0011 I8c): kích thước = khung bao hình block hiện tại (representation sau khi kéo tham số) × tỷ lệ. Trả true nếu đổi.
        /// </summary>
        public static bool ResizeFromBlock(Transaction tr, BlockReference reference, Furniture item)
        {
            if (!reference.IsDynamicBlock)
            {
                return false;
            }

            (double width, double depth) = FurnitureLibrary.Size(tr, reference.BlockTableRecord);
            return InteriorSync.ResizeFromBlock(item, width * Math.Abs(reference.ScaleFactors.X), depth * Math.Abs(reference.ScaleFactors.Y));
        }

        /// <summary>Đồ thư viện file từ file đối tác: nạp block trước (ngoài giao dịch).</summary>
        public void Prepare(Database db, IReadOnlyList<PartnerChange> changes, ICollection<string> warnings)
        {
            var list = new List<string>();
            foreach (string name in changes.Where(c => !c.InOpenFile && c.Theirs != null).Select(c => c.Theirs!.Block).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (TPArch.Cad.AutoCAD.Interop.ToolBlocks.Is(name, FurnitureAdoption.FilePrefix) && FurnitureLibrary.FileForBlock(name) is string file
                    && FurnitureDisk.ModelOf(file)?.Loose != false) // mẫu ba mặt: dựng theo cỡ lúc nhận nuôi, không chép nguyên file
                {
                    FurnitureLibrary.ImportFile(db, file, list);
                }
            }

            foreach (string warning in list)
            {
                warnings.Add(warning);
            }
        }

        public PartnerApplyResult Adopt(Transaction tr, Database db, PartnerChange change)
        {
            BimFingerprint? actual = change.Theirs;
            if (actual is null)
            {
                return PartnerApplyResult.Failed("Thiếu hiện trạng của block đồ.");
            }

            ProjectSettings settings = InteriorRuntime.CurrentSettings();
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            BlockReference? source = change.InOpenFile && change.TheirHandle != 0 && db.TryGetObjectId(new Handle(change.TheirHandle), out ObjectId sourceId)
                && !sourceId.IsErased
                ? tr.GetObject(sourceId, OpenMode.ForWrite, false, true) as BlockReference
                : null;
            ObjectId blockId = source != null
                ? (source.IsDynamicBlock ? source.DynamicBlockTableRecord : source.BlockTableRecord)
                : TPArch.Cad.AutoCAD.Interop.ToolBlocks.Find(tr, db, actual.Block); // tên theo mã dự án (27/11)

            (double width, double depth) = blockId.IsNull ? (0, 0) : FurnitureLibrary.Size(tr, blockId);
            string? file = FurnitureLibrary.FileForBlock(actual.Block);
            Furniture? item = FurnitureAdoption.FromBlock(actual.Block, actual.Attributes, width * Math.Abs(actual.ScaleX), depth * Math.Abs(actual.ScaleY), file);
            if (item != null && blockId.IsNull && file != null && FurnitureDisk.ModelOf(file) is FurnitureModel model && !model.Loose)
            {
                (item.Width, item.Depth) = (item.Width > 0 ? item.Width : model.Width, item.Depth > 0 ? item.Depth : model.Depth);
                blockId = FurnitureLibrary.EnsureBlock(tr, db, item, null, model);
            }

            if (item is null)
            {
                return PartnerApplyResult.Failed("Block đồ không có tên.");
            }

            ObjectId target;
            if (source != null)
            {
                FurnitureStore.Save(tr, source, item); // gắn dữ liệu vào chính block đối tác đặt
                target = source.ObjectId;
            }
            else
            {
                if (item.Source == FurnitureSource.Builtin)
                {
                    blockId = FurnitureLibrary.EnsureBlock(tr, db, item, null);
                }

                if (blockId.IsNull)
                {
                    return PartnerApplyResult.Failed($"Không có block \"{actual.Block}\" trong bản vẽ / thư viện nội thất của bạn — chèn block đó trước rồi áp lại.");
                }

                target = FurnitureStore.Create(tr, db, settings, item, blockId, new Point3d(actual.X, actual.Y, 0), actual.Rotation,
                    table[BlockTableRecord.ModelSpace]);
                if (actual.ScaleY * actual.ScaleX < 0)
                {
                    var placed = (BlockReference)tr.GetObject(target, OpenMode.ForWrite);
                    placed.ScaleFactors = new Scale3d(1, -1, 1);
                    FurnitureStore.Save(tr, placed, item); // vân tay sau khi lật
                }
            }

            FurnitureScheduleRenderer.UpdateAll(tr, db, settings);
            var result = new PartnerApplyResult();
            result.Warnings.Add($"Nhận nuôi đồ \"{item.Name}\" ({item.SizeText}).");
            return Fingerprints.Read(tr, tr.GetObject(target, OpenMode.ForRead)) is null
                ? PartnerApplyResult.Failed("Gắn dữ liệu xong không đọc được vân tay — đã hoàn tác.")
                : result;
        }
    }
}
