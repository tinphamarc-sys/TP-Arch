using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Interop;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Đồng bộ ký hiệu cos / tên bản vẽ sửa bằng lệnh AutoCAD trong phiên (ADR-0011 I7): EATTEDIT / Properties sửa COS → gắn tầng / lệch cos;
    /// sửa TEN_BAN_VE / TY_LE → tên riêng / tỷ lệ của khung mặt bằng (sai → về như cũ + báo); dời / xoay / COPY ký hiệu cos → vân tay mới (bản
    /// sao = ký hiệu mới). Đường cắt / khung mặt cắt / vùng trích / trích đoạn (I7b): <see cref="ViewFrameSync"/>. Bộ theo dõi dùng chung:
    /// <see cref="EditSync"/> → <c>TPA_SYMBOL_SYNC_AUTO</c>.
    /// </summary>
    internal static class SymbolEditSync
    {
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long> scope)
        {
            foreach (BlockReference reference in Items(tr, db, scope))
            {
                if (Fingerprints.Read(tr, reference) is BimFingerprint stored
                    && (stored.Handle != reference.Handle.Value
                        || ToolBlocks.RelevantChanges(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Count > 0
                        || ((stored.Kind == BimKinds.LevelMark || stored.Kind == BimKinds.SectionCut)
                            && ToolBlocks.DynamicChanges(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)).Count > 0)
                        || ViewFrameSync.IsTilted(tr, reference)
                        || (stored.Kind == BimKinds.Grid && GridSync.Tilted(stored, Fingerprints.Capture(tr, reference, stored.BimId, stored.Kind)))))
                {
                    return true;
                }
            }

            return GridAxisEditSync.NeedsSync(tr, db, scope) // ADR-0012: block trục dời / sửa tên / COPY / xóa
                || GroupGridMoveSync.NeedsSync(tr, db, scope); // khối "Hệ trục" đang đóng bị dời / xoay / lật / phóng (26/11, 25/12)
        }

        /// <param name="gridRenames">Trục đổi tên ở bóng lưới (cũ → mới) — người gọi áp vào bản nháp tab SAU giao dịch + nạp lại tab.</param>
        public static List<string> Sync(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, ICollection<long>? scope,
            out List<(string Old, string New)> gridRenames, out GridAxisApplyOutcome axisOutcome)
        {
            // Khối "Hệ trục" đang đóng bị dời / xoay / lật / phóng / EXPLODE → sửa đó vào nội dung khối, rồi đọc nét + bóng đang nằm ở đâu TRƯỚC mọi lần vẽ lại lưới.
            var messages = new List<string>();
            bool groupMoved = GroupGridMoveSync.Settle(tr, db, ref scope, messages);
            List<AxisObservationSet> axisSets = GridAxisEditSync.Observe(tr, db, scope);
            var axisAnchors = new HashSet<ObjectId>(axisSets.Select(s => s.Anchor).Concat(axisSets.SelectMany(s => s.AnchorCopies).Select(c => c.Id)));
            var gridEdits = new List<FieldChange>();
            var renderer = new ViewRenderer(tr, db, settings, project);
            GridSync.Relink(tr, db, renderer, axisSets.Select(s => (s.OldAnchor, s.Anchor.Handle.Value)));
            var scaledLevels = new HashSet<string>(StringComparer.Ordinal);
            var titles = new List<(BlockReference Title, PlanView View)>();
            foreach (BlockReference item in Items(tr, db, scope).ToList())
            {
                if (item.IsErased || axisAnchors.Contains(item.ObjectId) || !(Fingerprints.Read(tr, item) is BimFingerprint stored))
                {
                    continue; // neo dời cùng trục của nó: GridAxisEditSync.Apply đọc cả hai một lần
                }

                BimFingerprint actual = Fingerprints.Capture(tr, item, stored.BimId, stored.Kind);
                List<FieldChange> fields = ToolBlocks.RelevantChanges(stored, actual);
                bool dynamicEdited = (stored.Kind == BimKinds.LevelMark || stored.Kind == BimKinds.SectionCut) // I8c cos / I8d đường cắt block động
                    && ToolBlocks.DynamicChanges(stored, actual).Count > 0;
                if (stored.Handle == item.Handle.Value && fields.Count == 0 && !dynamicEdited && !ViewFrameSync.IsTilted(tr, item)
                    && !(stored.Kind == BimKinds.Grid && GridSync.Tilted(stored, actual)))
                {
                    continue;
                }

                List<FieldChange> edits = fields.Where(f => f.Field.StartsWith(ChangeFields.AttributePrefix, StringComparison.OrdinalIgnoreCase)).ToList();
                var reference = (BlockReference)tr.GetObject(item.ObjectId, OpenMode.ForWrite, false, true);
                if (GridReader.TryRead(tr, reference) != null)
                {
                    GridSync.Sync(tr, db, settings, project, reference, stored, edits, messages, gridEdits);
                }
                else if (ViewFrameSync.KindOf(tr, reference) != null)
                {
                    ViewFrameSync.Sync(tr, db, renderer, reference, stored, edits, messages);
                }
                else if (ViewReader.TryReadMark(tr, reference) is LevelMark mark)
                {
                    SymbolSyncResult result = SymbolObjects.ApplyLevelMark(mark, edits, project);
                    Report(messages, result, "ký hiệu cos", edits.Count > 0);
                    if (!result.Ok)
                    {
                        continue; // chữ không đọc được → giữ chữ người dùng gõ, không vẽ đè (02/12)
                    }

                    renderer.UpdateMark(reference, mark);
                }
                else if (ViewReader.TryReadPlan(tr, reference) is PlanView view)
                {
                    if (stored.Handle != reference.Handle.Value && ToolBlocks.IsCopy(tr, db, reference, o => ViewReader.TryReadPlan(tr, o) != null))
                    {
                        EnvelopeStore.StripData(tr, reference); // hai khung cùng mã sẽ chồng nhau ở ⟳ → bản chép thành block thường, không xóa của người dùng (02/12)
                        messages.Add("bản sao tên bản vẽ để thành block thường — khung mặt bằng mới tạo bằng tool (Khung nhìn › Mặt bằng tầng)");
                        continue;
                    }

                    double scaleBefore = view.Scale;
                    SymbolSyncResult result = SymbolObjects.ApplyPlanTitle(view, edits, project);
                    Report(messages, result, "tên bản vẽ", edits.Count > 0);
                    if (!result.Ok)
                    {
                        continue; // giữ chữ người dùng gõ
                    }

                    if (GridSync.AdoptPlanScale(tr, db, project, settings, view, scaleBefore))
                    {
                        scaledLevels.Add(view.LevelId); // sửa TY_LE = đổi tỷ lệ tầng (B6c)
                        messages.Add($"tỷ lệ tầng → 1:{view.Scale.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}");
                    }

                    titles.Add((reference, view));
                }
            }

            axisOutcome = GridAxisEditSync.Apply(tr, db, settings, project, axisSets, messages); // lưới đổi → khung mặt bằng / mặt cắt / trích đoạn, bộ triển khai vẽ theo
            foreach ((BlockReference title, PlanView view) in titles.Where(t => !t.Title.IsErased))
            {
                renderer.UpdatePlanView(title, view); // SAU lưới: dời cả mặt bằng thì tên đã đi cùng, không dời lần nữa
            }

            if (groupMoved && !axisOutcome.Changed)
            {
                GroupBlockSpaces.RefreshAll(tr, db);
            }

            if (scaledLevels.Count > 0)
            {
                foreach (string levelId in scaledLevels)
                {
                    LevelScaleFollowers.Redraw(tr, db, settings, levelId, messages); // hatch / chữ / nét đứt của tầng theo tỷ lệ mới (B6c2)
                }

                ViewUpdater.UpdateAll(tr, db, project, settings, messages); // lưới + dim / tag + cos của tầng theo tỷ lệ mới (block cos tự vẽ đã nạp ở RunSymbolSync)
            }


            // Đổi tên trục MỘT lần sau khi mọi block lưới đã xong (vẽ lại hàng loạt không ghi đè block chưa tới lượt).
            gridRenames = GridSync.Finish(tr, db, settings, project, gridEdits, messages).Renamed;
            messages.AddRange(renderer.Warnings);
            return messages;
        }

        private static void Report(List<string> messages, SymbolSyncResult result, string label, bool edited)
        {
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

        private static IEnumerable<BlockReference> Items(Transaction tr, Database db, ICollection<long>? scope)
        {
            var table = (BlockTable)tr.GetObject(db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in model)
            {
                if (id.IsErased || !id.ObjectClass.IsDerivedFrom(referenceClass) || (scope != null && !scope.Contains(id.Handle.Value)))
                {
                    continue;
                }

                var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                if (!reference.ExtensionDictionary.IsNull && (ViewReader.TryReadMark(tr, reference) != null || ViewReader.TryReadPlan(tr, reference) != null
                    || ViewFrameSync.KindOf(tr, reference) != null || GridReader.TryRead(tr, reference) != null))
                {
                    yield return reference;
                }
            }
        }
    }
}
