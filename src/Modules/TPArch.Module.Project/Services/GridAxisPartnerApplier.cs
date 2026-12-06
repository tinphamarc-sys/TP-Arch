using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Bộ áp thay đổi của đối tác cho BLOCK TRỤC (ADR-0012): sửa tên ở bóng → đổi tên trục; dời một trục → đổi nhịp; dời mọi trục cùng một phép → dời chỗ
    /// đặt lưới; xóa trục → bỏ trục; bản sao trục → thêm trục; xoay / lật / dời cung → không nhận. Các mục cùng MỘT chỗ đặt lưới áp chung một lần (lần
    /// "Áp hết": <see cref="Prepare"/> gom theo lưới) — mục đầu áp cả nhóm, mục sau báo đã áp. Áp từng mục → chỉ mục đó (dời cả lưới phải "Áp hết").
    /// Lưới đổi + bật "cấu kiện đi theo" → cấu kiện gắn lưới dời theo trong cùng giao dịch con (G6).
    /// </summary>
    /// <remarks>
    /// Một instance cho mỗi loại: <see cref="BimKinds.GridAxis"/> (block trục) và <see cref="BimKinds.GridBubble"/> (block bóng — ADR-0020: chỉ nhận SỬA CHỮ = đổi tên
    /// trục; xóa / dời / chép bóng không có nghĩa BIM, vẽ lại trả về như cũ).
    /// </remarks>
    internal sealed class GridAxisPartnerApplier : IPartnerApplier, IPartnerApplierPreparation
    {
        private readonly Dictionary<string, List<PartnerChange>> _batch = new Dictionary<string, List<PartnerChange>>(StringComparer.Ordinal);
        private readonly HashSet<string> _applied = new HashSet<string>(StringComparer.Ordinal);

        public GridAxisPartnerApplier(string kind = BimKinds.GridAxis)
        {
            Kind = kind;
        }

        public string Kind { get; }

        private bool Bubbles => Kind == BimKinds.GridBubble;

        /// <summary>Mã chỗ đặt lưới + mã trục (+ đầu bóng khi là bóng) của một mục.</summary>
        private bool TryParse(string? bimId, out string grid, out string axis, out string end)
        {
            end = string.Empty;
            string axisBimId = bimId ?? string.Empty;
            if (Bubbles && !GridBubble.TryParseBimId(bimId, out axisBimId, out end))
            {
                grid = axis = string.Empty;
                return false;
            }

            return GridAxisObjects.TryParseBimId(axisBimId, out grid, out axis);
        }

        public void Prepare(Database db, IReadOnlyList<PartnerChange> changes, ICollection<string> warnings)
        {
            _batch.Clear();
            _applied.Clear();
            foreach (PartnerChange change in changes.Where(c => !ApplyStatuses.IsDone(c.ApplyStatus)))
            {
                if (TryParse(change.BimId, out string grid, out _, out _))
                {
                    if (!_batch.TryGetValue(grid, out List<PartnerChange>? group))
                    {
                        _batch[grid] = group = new List<PartnerChange>();
                    }

                    group.Add(change);
                }
            }
        }

        public PartnerApplyResult Apply(Transaction tr, Database db, PartnerChange change)
        {
            if (change.ChangeType == ChangeTypes.Added || !TryParse(change.BimId, out string gridId, out _, out _))
            {
                return PartnerApplyResult.NotSupported("Trục đối tác chèn thêm chưa có dữ liệu BIM — thêm trục bằng tool (Trục & Cos › Lưới trục) hoặc COPY một trục có sẵn.");
            }

            if (Bubbles && (change.ChangeType != ChangeTypes.Modified || Text(change, GridAxisObjects.NameTag) is null))
            {
                return PartnerApplyResult.NotSupported("Bóng trục chỉ nhận sửa tên — xóa / dời / chép bóng không đổi lưới (vẽ lại trả về như cũ).");
            }

            if (_applied.Contains(gridId) && _batch.TryGetValue(gridId, out List<PartnerChange>? done) && done.Contains(change))
            {
                var already = new PartnerApplyResult();
                already.Warnings.Add("Đã áp cùng lúc với các trục khác của lưới này.");
                return already;
            }

            ObjectId model = SymbolUtilityServices.GetBlockModelSpaceId(db);
            if (!(GridAxisReader.FindAnchor(tr, model, gridId) is (ObjectId anchorId, PlacedGrid placed)))
            {
                return PartnerApplyResult.Failed("Không còn lưới chứa trục này trong file của bạn.");
            }

            if (!Bubbles && change.InOpenFile && change.Field(ChangeFields.Geometry) != null && Straighten(tr, db, change, anchorId) is PartnerApplyResult straightened)
            {
                return straightened; // nét trục giữ hình sửa tay (27/11) → Áp = vẽ thẳng lại theo lưới
            }

            List<PartnerChange> group = _batch.TryGetValue(gridId, out List<PartnerChange>? batch) && batch.Contains(change) ? batch : new List<PartnerChange> { change };
            List<AxisObservationSet> sets;
            if (group.Any(c => c.InOpenFile))
            {
                // Quét file đang mở: block trục đối tác sửa nằm ngay trong file → đọc như đồng bộ trong phiên.
                sets = GridAxisEditSync.Observe(tr, db, null).Where(s => s.Anchor == anchorId).ToList();
            }
            else
            {
                var set = new AxisObservationSet(anchorId, placed);
                foreach (PartnerChange item in group)
                {
                    if (Observe(set, item) is string problem)
                    {
                        return PartnerApplyResult.Failed(problem);
                    }
                }

                sets = new List<AxisObservationSet> { set };
            }

            if (sets.Count == 0)
            {
                if (group.Any(c => c.InOpenFile))
                {
                    // File đang mở: block trục / bóng của lưới này không còn sửa nào chưa áp — mục cùng lưới (loại trục hoặc bóng, bộ áp kia) đã áp hết.
                    var appliedTogether = new PartnerApplyResult();
                    appliedTogether.Warnings.Add("Đã áp cùng lúc với các mục khác của lưới này.");
                    return appliedTogether;
                }

                return PartnerApplyResult.NotSupported("Không có thay đổi nào áp được.");
            }

            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            var messages = new List<string>();
            GridAxisApplyOutcome outcome = GridAxisEditSync.Apply(tr, db, settings, project, sets, messages);
            var result = new PartnerApplyResult();
            if (!outcome.Changed)
            {
                return outcome.Errors.Count > 0 ? PartnerApplyResult.Failed(string.Join(" ", outcome.Errors)) : PartnerApplyResult.NotSupported("Không có thay đổi nào áp được.");
            }

            result.Warnings.AddRange(messages.Distinct());
            if (outcome.Shared is GridSystem shared)
            {
                Follow(db, outcome, shared, result.Warnings);
                if (ProjectRuntime.Service?.Pending is ProjectModel draft)
                {
                    draft.Grid = shared.Clone(); // mục áp thành công → bản nháp tab nhận lưới mới
                }
            }

            _applied.Add(gridId);
            return result;
        }

        /// <summary>Một mục của file đối tác (ngoài file đang mở) → hiện trạng trục; lỗi → lý do.</summary>
        private string? Observe(AxisObservationSet set, PartnerChange change)
        {
            if (!TryParse(change.BimId, out _, out string axisId, out string bubbleEnd) || set.Placed.System.FindAxis(axisId) is null)
            {
                return "Trục này không còn trong lưới chung của bạn.";
            }

            AxisObservation o = set.For(axisId);
            if (Bubbles)
            {
                // Bóng (ADR-0020): chữ TEN của block bóng = tên trục ở đầu đó; dời / xoay bóng bỏ qua.
                if (change.ChangeType != ChangeTypes.Modified || !(Text(change, GridAxisObjects.NameTag) is string typed))
                {
                    return null;
                }

                if (bubbleEnd == GridAxisObjects.EndNameTag)
                {
                    o.EndName = typed;
                }
                else
                {
                    o.Name = typed;
                }

                return null;
            }

            if (change.ChangeType == ChangeTypes.Deleted)
            {
                o.Erased = true;
                return null;
            }

            string? name = Text(change, GridAxisObjects.NameTag);
            string? end = Text(change, GridAxisObjects.EndNameTag);
            if (Shapes(change) is (List<TPArch.Core.Geometry.BulgePoint> before, bool beforeClosed, List<TPArch.Core.Geometry.BulgePoint> after, bool afterClosed))
            {
                // Nét trục Polyline (27/11): đọc hình từ vân tay ("Hình") — vị trí trong vân tay không đổi theo nét.
                if (change.ChangeType == ChangeTypes.Copied)
                {
                    Func<TPArch.Core.Geometry.Vector2, TPArch.Core.Geometry.Vector2>? copy = GridAxisPolyline.Rigid(before, after)
                        ?? GridAxisPolyline.RigidMap(before[0].Point, before[before.Count - 1].Point, after[0].Point, after[after.Count - 1].Point);
                    if (copy is null)
                    {
                        return "Bản sao trục đã bị sửa hình — không đọc được chỗ chép.";
                    }

                    o.Copies.Add((copy, name ?? end));
                    return null;
                }

                AxisShapeReading reading = GridAxisPolyline.Read(before, beforeClosed, after, afterClosed);
                if (reading.Change == AxisShapeChange.Moved)
                {
                    o.Moved = reading.Moved;
                }
                else if (reading.Change == AxisShapeChange.Ends)
                {
                    o.Ends = (reading.Start, reading.End);
                }

                o.Name = name ?? o.Name;
                o.EndName = end ?? o.EndName;
                return null;
            }

            if (change.ChangeType == ChangeTypes.Copied)
            {
                if (change.Base is null || change.Theirs is null)
                {
                    return "Thiếu vân tay gốc / hiện trạng của bản sao trục.";
                }

                o.Copies.Add((BimPose.Map(change.Base, change.Theirs), name ?? end));
                return null;
            }

            bool moved = change.Fields.Any(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror);
            if (moved)
            {
                if (change.Base is null || change.Theirs is null)
                {
                    return "Thiếu vân tay gốc / hiện trạng của trục.";
                }

                o.Moved = BimPose.Map(change.Base, change.Theirs);
            }

            o.Mirrored = change.Base != null && change.Theirs != null && GridSync.Tilted(change.Base, change.Theirs);
            o.Name = name ?? o.Name;
            o.EndName = end ?? o.EndName;
            return null;
        }

        /// <summary>Hình nét trục Polyline gốc / của đối tác (vân tay "Hình"); block trục cũ / thiếu → null.</summary>
        private static (List<TPArch.Core.Geometry.BulgePoint>, bool, List<TPArch.Core.Geometry.BulgePoint>, bool)? Shapes(PartnerChange change)
        {
            if (change.Base is null || change.Theirs is null || string.IsNullOrEmpty(change.Base.Geometry) || string.IsNullOrEmpty(change.Theirs.Geometry))
            {
                return null;
            }

            List<TPArch.Core.Geometry.BulgePoint> before = GridAxisPolyline.Parse(change.Base.Geometry, out bool beforeClosed);
            List<TPArch.Core.Geometry.BulgePoint> after = GridAxisPolyline.Parse(change.Theirs.Geometry, out bool afterClosed);
            return before.Count >= 2 && after.Count >= 2 ? (before, beforeClosed, after, afterClosed) : ((List<TPArch.Core.Geometry.BulgePoint>, bool, List<TPArch.Core.Geometry.BulgePoint>, bool)?)null;
        }

        /// <summary>
        /// Nét trục trong file đang mở giữ hình sửa tay (<see cref="GridAxisRef.Hand"/>) → bỏ cờ, vẽ lại chỗ đặt lưới: nét thẳng lại theo lưới (spec grid-v2 "Trục = Polyline" câu 3).
        /// Nét không giữ hình sửa tay → null (áp như sửa thường).
        /// </summary>
        private static PartnerApplyResult? Straighten(Transaction tr, Database db, PartnerChange change, ObjectId anchorId)
        {
            if (change.TheirHandle == 0 || !db.TryGetObjectId(new Handle(change.TheirHandle), out ObjectId id) || id.IsErased
                || !(tr.GetObject(id, OpenMode.ForWrite, false, true) is Polyline line) || !(GridAxisReader.TryRead(tr, line) is GridAxisRef data) || !data.Hand)
            {
                return null;
            }

            data.Hand = false;
            EnvelopeStore.Write(tr, line, GridAxisObjects.Serializer.Wrap(data));
            ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
            ProjectModel project = ProjectRuntime.Service?.GetCurrent() ?? new ProjectModel();
            var anchor = (BlockReference)tr.GetObject(anchorId, OpenMode.ForWrite, false, true);
            if (GridReader.TryRead(tr, anchor) is PlacedGrid placed)
            {
                new GridRenderer(tr, db, settings).Update(anchor, placed.Follow(project.Grid));
            }

            var result = new PartnerApplyResult();
            result.Warnings.Add("Vẽ thẳng lại nét trục theo lưới.");
            return result;
        }

        /// <summary>Chữ đối tác ghi ở bóng (thuộc tính <paramref name="tag"/>); không sửa → null.</summary>
        private static string? Text(PartnerChange change, string tag) => change.Field(ChangeFields.AttributePrefix + tag)?.After;

        private static void Follow(Database db, GridAxisApplyOutcome outcome, GridSystem shared, ICollection<string> warnings)
        {
            Document? doc = Application.DocumentManager.GetDocument(db);
            if (doc is null || !shared.FollowComponents || outcome.Before.Count == 0 || GridFollowers.All.Count == 0)
            {
                return;
            }

            var context = new GridFollowContext(outcome.Before, shared);
            var moved = new List<GridFollowCount>();
            foreach (IGridFollower follower in GridFollowers.All)
            {
                moved.AddRange(follower.Apply(doc, context, warnings));
            }

            string summary = GridFollowers.Summary(moved);
            if (summary.Length > 0)
            {
                warnings.Add($"Cấu kiện đi theo lưới — {summary}.");
            }
        }
    }
}
