using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Interop;
using TPArch.Core.Settings;
using ColumnType = TPArch.Core.Components.ColumnType;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Đồng bộ cột / dầm / sàn sửa bằng lệnh AutoCAD trong phiên (ADR-0011 I5): MOVE / ROTATE / MIRROR (đọc lại từ block reference đã gộp tư
    /// thế) → vẽ lại + đóng vân tay mới; COPY → đối tượng mới (mã mới); EATTEDIT / Properties sửa thuộc tính → dữ liệu (sai → về như cũ + báo).
    /// Dầm / cột đổi → trim lại dầm. Bộ theo dõi dùng chung: <see cref="EditSync"/> → lệnh <c>TPA_COMPONENT_SYNC_AUTO</c>.
    /// </summary>
    internal static class ComponentEditSync
    {
        /// <summary>Có cấu kiện nào trong <paramref name="scope"/> (null = cả không gian hiện tại) lệch vân tay không.</summary>
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope)
        {
            foreach (ObjectId id in Components(tr, db, scope))
            {
                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if (obj is BlockReference reference && Fingerprints.Read(tr, reference) is BimFingerprint stored
                    && (stored.Handle != reference.Handle.Value || Relevant(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Count > 0))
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
            bool retrim = false;

            foreach (ObjectId id in Components(tr, db, scope))
            {
                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (!(Fingerprints.Read(tr, reference) is BimFingerprint stored))
                {
                    continue; // vẽ trước I5 — chuyển ở lần vẽ lại sau
                }

                BimFingerprint actual = Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind);
                List<FieldChange> fields = Relevant(stored, actual);
                if (stored.Handle == reference.Handle.Value && fields.Count == 0)
                {
                    continue;
                }

                List<FieldChange> edits = fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();

                if (ColumnReader.TryRead(tr, id) is ColumnItem column)
                {
                    ComponentSyncResult result = ComponentSync.ApplyColumn(column.Column, edits, columnTypes ??= ColumnTypeStore.Read(tr, db, out _));
                    Report(messages, result, "cột", column.Column.Mark, edits.Count > 0);
                    if (!result.Ok && fields.Count == edits.Count)
                    {
                        continue; // thuộc tính không đọc được → giữ chữ người dùng gõ
                    }

                    columns.Update((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true), column.Column);
                    retrim = true;
                }
                else if (BeamReader.TryRead(tr, id) is BeamItem beam)
                {
                    ComponentSyncResult result = ComponentSync.ApplyBeam(beam.Beam, edits, beamTypes ??= BeamTypeStore.Read(tr, db, out _));
                    Report(messages, result, "dầm", beam.Beam.Mark, edits.Count > 0);
                    if (!result.Ok && fields.Count == edits.Count)
                    {
                        continue;
                    }

                    changedBeams[beam.Handle] = beam.Beam;

                    retrim = true;
                }
                else if (SlabReader.TryRead(tr, id) is SlabItem slab)
                {
                    slabTypes ??= SlabTypeStore.Read(tr, db, out _);
                    ComponentSyncResult result = ComponentSync.ApplySlab(slab.Slab, edits, slabTypes);
                    Report(messages, result, "sàn", slab.Slab.Mark, edits.Count > 0);
                    if (!result.Ok && fields.Count == edits.Count)
                    {
                        continue;
                    }

                    slabs ??= new SlabRenderer(tr, db, settings, slabTypes);
                    slabs.Update((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true), slab.Slab);
                }
            }

            if (retrim)
            {
                new BeamRenderer(tr, db, settings).RetrimAll(changedBeams); // + dọn block cấu kiện không còn ai dùng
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

        /// <summary>Block reference cột / dầm / sàn trong không gian hiện tại (trong phạm vi).</summary>
        private static IEnumerable<ObjectId> Components(Transaction tr, Database db, ICollection<long>? scope)
        {
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in space)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(referenceClass) || (scope != null && !scope.Contains(id.Handle.Value)))
                {
                    continue;
                }

                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if (ColumnReader.TryRead(tr, obj) != null || BeamReader.TryRead(tr, obj) != null || SlabReader.TryRead(tr, obj) != null)
                {
                    yield return id;
                }
            }
        }
    }
}
