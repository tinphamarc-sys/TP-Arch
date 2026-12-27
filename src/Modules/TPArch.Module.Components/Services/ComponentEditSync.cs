using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using Column = TPArch.Core.Components.Column;
using ColumnType = TPArch.Core.Components.ColumnType;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Đồng bộ cột / dầm / sàn sửa bằng lệnh AutoCAD trong phiên (ADR-0011 I5): MOVE / ROTATE / MIRROR (đọc lại từ block reference đã gộp tư
    /// thế) → vẽ lại + đóng vân tay mới; COPY → đối tượng mới (mã mới); EATTEDIT / Properties sửa thuộc tính → dữ liệu (sai → về như cũ + báo).
    /// ERASE cột / dầm → tường, dầm quanh đó liền lại; OOPS → chừa chỗ lại; EXPLODE cột → tường, dầm giữ nguyên (<see cref="ColumnRemains"/>).
    /// Dầm / cột đổi → trim lại dầm chạm chỗ cũ + chỗ mới. Bộ theo dõi dùng chung: <see cref="EditSync"/> → lệnh <c>TPA_COMPONENT_SYNC_AUTO</c>.
    /// </summary>
    internal static class ComponentEditSync
    {
        /// <summary>Có cấu kiện nào trong <paramref name="scope"/> (null = cả không gian hiện tại) lệch vân tay không.</summary>
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope)
        {
            string last = EditSync.LastCommand(db);
            foreach (BlockReference reference in References(tr, db, scope))
            {
                if (reference.IsErased)
                {
                    if (Lost(tr, reference, last) != null)
                    {
                        return true;
                    }

                    continue;
                }

                DataEnvelope? data = EnvelopeStore.Read(tr, reference);
                if (!IsComponent(data) || !(Fingerprints.Read(tr, reference) is BimFingerprint stored))
                {
                    continue;
                }

                if (stored.Handle != reference.Handle.Value || Relevant(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Count > 0 || Reshaped(tr, reference, data!)
                    || (!SlabStorage.IsSlab(data) && EditSync.WasRestored(db, reference.Handle.Value)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Đồng bộ trong MỘT transaction; trả thông báo cho dòng lệnh.</summary>
        public static List<string> Sync(Transaction tr, Database db, ProjectSettings settings, ICollection<long>? scope)
        {
            var messages = new List<string>();
            List<ColumnType>? columnTypes = null;
            List<BeamType>? beamTypes = null;
            List<SlabType>? slabTypes = null;
            var columns = new ColumnRenderer(tr, db, settings);
            SlabRenderer? slabs = null;
            var changedBeams = new Dictionary<long, Beam>();
            var cuts = new List<IReadOnlyList<Vector2>>(); // chỗ cột mất đi / trở lại: tường ở đó vẽ lại
            var around = new List<IReadOnlyList<Vector2>>(); // chỗ cũ + chỗ mới của cột, dầm vừa đổi: dầm chạm vào phải cắt lại
            string last = EditSync.LastCommand(db);

            foreach (BlockReference reference in References(tr, db, scope))
            {
                if (reference.IsErased)
                {
                    object? lost = Lost(tr, reference, last);
                    if (lost is Column gone && EditSync.IsBreakUp(last))
                    {
                        ColumnRemains.Keep(tr, db, reference, gone);
                    }
                    else if (lost is Column erased)
                    {
                        cuts.Add(ColumnRenderer.WorldOutline(erased));
                        around.Add(ColumnRenderer.WorldOutline(erased));
                    }
                    else if (lost is Beam erasedBeam)
                    {
                        around.Add(BeamRules.Outline(erasedBeam));
                    }

                    continue;
                }

                DataEnvelope? data = EnvelopeStore.Read(tr, reference);
                if (!IsComponent(data) || !(Fingerprints.Read(tr, reference) is BimFingerprint stored))
                {
                    continue; // không phải cấu kiện; hoặc vẽ trước I5 — chuyển ở lần vẽ lại sau
                }

                if (EditSync.WasRestored(db, reference.Handle.Value))
                {
                    if (ColumnReader.TryRead(tr, reference) is Column back)
                    {
                        cuts.Add(ColumnRenderer.WorldOutline(back));
                        around.Add(ColumnRenderer.WorldOutline(back));
                    }
                    else if (BeamReader.TryRead(tr, reference) is Beam backBeam)
                    {
                        around.Add(BeamRules.Outline(backBeam));
                    }

                    EditSync.ForgetRestored(db, reference.Handle.Value);
                }

                BimFingerprint actual = Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind);
                List<FieldChange> fields = Relevant(stored, actual);
                if (stored.Handle == reference.Handle.Value && fields.Count == 0 && !Reshaped(tr, reference, data!))
                {
                    continue;
                }

                List<FieldChange> edits = fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();

                if (ColumnReader.TryRead(tr, reference) is Column column)
                {
                    ComponentSyncResult result = ComponentSync.ApplyColumn(column, edits, columnTypes ??= ColumnTypeStore.Read(tr, db, out _));
                    Report(messages, result, "cột", column.Mark, edits.Count > 0);
                    if (!result.Ok && fields.Count == edits.Count)
                    {
                        continue; // thuộc tính không đọc được → giữ chữ người dùng gõ
                    }

                    if (ColumnReader.Stored(data) is Column before)
                    {
                        around.Add(ColumnRenderer.WorldOutline(before));
                    }

                    columns.Update(reference, column);
                    around.Add(ColumnRenderer.WorldOutline(column));
                }
                else if (BeamReader.TryRead(tr, reference) is Beam beam)
                {
                    ComponentSyncResult result = ComponentSync.ApplyBeam(beam, edits, beamTypes ??= BeamTypeStore.Read(tr, db, out _));
                    Report(messages, result, "dầm", beam.Mark, edits.Count > 0);
                    if (!result.Ok && fields.Count == edits.Count)
                    {
                        continue;
                    }

                    if (BeamReader.Stored(data) is Beam before)
                    {
                        around.Add(BeamRules.Outline(before));
                    }

                    changedBeams[reference.Handle.Value] = beam;
                    around.Add(BeamRules.Outline(beam));
                }
                else if (SlabReader.TryRead(tr, reference) is Slab slab)
                {
                    slabTypes ??= SlabTypeStore.Read(tr, db, out _);
                    ComponentSyncResult result = ComponentSync.ApplySlab(slab, edits, slabTypes);
                    Report(messages, result, "sàn", slab.Mark, edits.Count > 0);
                    if (!result.Ok && fields.Count == edits.Count)
                    {
                        continue;
                    }

                    slabs ??= new SlabRenderer(tr, db, settings, slabTypes);
                    slabs.Update(reference, slab);
                }
            }

            WallCutters.Refresh(tr, db, db.CurrentSpaceId, cuts, columns.Warnings);
            if (around.Count > 0)
            {
                new BeamRenderer(tr, db, settings).RetrimAll(changedBeams, around: around); // + dọn block cấu kiện không còn ai dùng
            }
            else
            {
                ComponentBlocks.PurgeOrphans(tr, db, ComponentObjects.ColumnPrefix, ComponentObjects.BeamPrefix, ComponentObjects.SlabPrefix);
            }

            messages.AddRange(columns.Warnings);
            TypesChanged = columns.TypesChanged;
            return messages;
        }

        /// <summary>Lần đồng bộ vừa rồi đã tự tạo kiểu cột mới (tab Cấu kiện nạp lại danh sách).</summary>
        public static bool TypesChanged { get; private set; }

        /// <summary>Trường đáng đồng bộ: dời, xoay, lật, co giãn, tham số block động, thuộc tính (bỏ qua layer / màu).</summary>
        public static List<FieldChange> Relevant(BimFingerprint stored, BimFingerprint actual) =>
            ChangeScanner.Diff(stored, actual)
                .Where(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror || f.Field == ChangeFields.Scale
                    || f.Field == ChangeFields.Block || f.Field.StartsWith(ChangeFields.DynamicPrefix, StringComparison.OrdinalIgnoreCase)
                    || f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase))
                .ToList();

        private static void Report(List<string> messages, ComponentSyncResult result, string noun, string mark, bool edited)
        {
            string label = mark.Length > 0 ? $"{noun} {mark}" : noun;
            if (!result.Ok)
            {
                messages.AddRange(result.Errors.Select(e => $"{label}: {e} — giữ chữ bạn gõ, chưa áp"));
            }
            else if (edited)
            {
                messages.Add($"cập nhật {label}");
                messages.AddRange(result.Notes);
            }
        }

        /// <summary>Bản chèn không nhúc nhích nhưng hình trong khối đã khác dữ liệu: người dùng sửa cột, sàn bằng BEDIT / REFEDIT, kéo cạnh sàn bằng STRETCH.</summary>
        private static bool Reshaped(Transaction tr, BlockReference reference, DataEnvelope data)
        {
            if (SlabStorage.IsSlab(data))
            {
                return SlabReader.Reshaped(tr, reference, data);
            }

            return ColumnReader.Stored(data) is Column stored && ColumnReader.TryRead(tr, reference) is Column shown
                && (shown.Shape != stored.Shape || Math.Abs(shown.Width - stored.Width) > ChangeScanner.PositionTolerance || Math.Abs(shown.Depth - stored.Depth) > ChangeScanner.PositionTolerance
                    || shown.Center.DistanceTo(stored.Center) > ChangeScanner.PositionTolerance);
        }

        /// <summary>Mọi cột, dầm, sàn trong không gian hiện tại: đóng BEDIT / REFEDIT xong thì xét lại hình trong khối.</summary>
        public static IEnumerable<long> Handles(Transaction tr, Database db) =>
            References(tr, db, null).Where(r => IsComponent(EnvelopeStore.Read(tr, r))).Select(r => r.Handle.Value).ToList();

        private static bool IsComponent(DataEnvelope? data) => ColumnStorage.IsColumn(data) || BeamStorage.IsBeam(data) || SlabStorage.IsSlab(data);

        /// <summary>
        /// Cột / dầm vừa mất mà thứ quanh nó phải đổi theo: xóa thật (ERASE, cắt, LISP) → cột hoặc dầm đó; phá khối (EXPLODE, đóng block…) → chỉ cột (nhớ nét biên). Khác → null.
        /// </summary>
        private static object? Lost(Transaction tr, BlockReference reference, string last)
        {
            if (!EditSync.IsErase(last) && !EditSync.IsBreakUp(last))
            {
                return null;
            }

            return ColumnReader.ReadErased(tr, reference) ?? (EditSync.IsErase(last) ? (object?)BeamReader.ReadErased(tr, reference) : null);
        }

        /// <summary>
        /// Block reference trong không gian hiện tại: có phạm vi → đúng những handle đó, cả bản chèn vừa bị xóa (theo thứ tự vẽ, mã tự đặt không nhảy lung tung); không → mọi bản chèn còn sống.
        /// </summary>
        private static IEnumerable<BlockReference> References(Transaction tr, Database db, ICollection<long>? scope)
        {
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            IEnumerable<ObjectId> ids = scope is null
                ? ((BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead)).Cast<ObjectId>().Where(id => !id.IsErased).ToList()
                : scope.OrderBy(h => h).Select(h => db.TryGetObjectId(new Handle(h), out ObjectId id) ? id : ObjectId.Null).Where(id => !id.IsNull).ToList();
            foreach (ObjectId id in ids)
            {
                if (id.ObjectClass.IsDerivedFrom(referenceClass) && tr.GetObject(id, OpenMode.ForRead, true) is BlockReference reference && reference.OwnerId == db.CurrentSpaceId)
                {
                    yield return reference;
                }
            }
        }
    }
}
