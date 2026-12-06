using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>Hiện trạng các block trục của MỘT chỗ đặt lưới (neo) — đầu vào cho <see cref="GridAxisSync"/>.</summary>
    internal sealed class AxisObservationSet
    {
        public AxisObservationSet(ObjectId anchor, PlacedGrid placed)
        {
            Anchor = anchor;
            Placed = placed;
        }

        public ObjectId Anchor { get; }

        public PlacedGrid Placed { get; }

        public Dictionary<string, AxisObservation> Axes { get; } = new Dictionary<string, AxisObservation>(StringComparer.Ordinal);

        /// <summary>Block trục bản COPY (đọc xong → xóa, trục mới do tool vẽ).</summary>
        public List<ObjectId> Copies { get; } = new List<ObjectId>();

        /// <summary>Nét trục Polyline có sửa (27/11): mã trục → nét; cờ "giữ hình người sửa" ghi lên nét trước khi vẽ lại.</summary>
        public Dictionary<string, ObjectId> Lines { get; } = new Dictionary<string, ObjectId>(StringComparer.Ordinal);

        public AxisObservation For(string axisId)
        {
            if (!Axes.TryGetValue(axisId, out AxisObservation? o))
            {
                Axes[axisId] = o = new AxisObservation(axisId);
            }

            return o;
        }
    }

    /// <summary>Kết quả áp sửa block trục: lưới chung mới (null = không đổi) + chỗ đặt lưới TRƯỚC khi đổi (để cấu kiện đi theo — G6).</summary>
    internal sealed class GridAxisApplyOutcome
    {
        public GridSystem? Shared { get; set; }

        public List<PlacedGrid> Before { get; } = new List<PlacedGrid>();

        public bool Any { get; set; }

        /// <summary>Có sửa nào được nhận (đổi lưới chung / dời / thêm / bỏ chỗ đặt).</summary>
        public bool Changed { get; set; }

        /// <summary>Sửa không nhận (đã trả về như cũ).</summary>
        public List<string> Errors { get; } = new List<string>();
    }

    /// <summary>
    /// Mỗi trục là một block riêng (ADR-0012): đọc sửa bằng lệnh AutoCAD / file đối tác trên block trục (đổi tên ở bóng, MOVE, ERASE, COPY) → sửa lưới chung
    /// (<see cref="GridAxisSync"/>) → mọi chỗ đặt + khung nhìn vẽ lại. Gọi trong giao dịch của lệnh đồng bộ (<c>TPA_SYMBOL_SYNC(_AUTO)</c>) / bộ áp đối tác.
    /// </summary>
    internal static class GridAxisEditSync
    {
        /// <summary>Có block trục (trong phạm vi) bị dời / sửa tên / COPY / xóa so với lúc tool vẽ.</summary>
        public static bool NeedsSync(Transaction tr, Database db, ICollection<long>? scope)
        {
            // Chạy lúc rảnh sau mỗi lệnh có sửa: có phạm vi (thường vài handle) → chỉ đọc đúng các đối tượng đó; có đối tượng bị xóa → quét đủ bên dưới.
            if (scope != null && ScopeOnly(tr, db, scope) is bool quick)
            {
                return quick;
            }

            foreach ((Entity axis, GridAxisRef data) in AxisRefs(tr, db))
            {
                if (InScope(scope, axis, data) && Fingerprints.Read(tr, axis) is BimFingerprint stamped
                    && (stamped.Handle != axis.Handle.Value || Changed(tr, axis, stamped, data) || BubblesChanged(tr, db, data)))
                {
                    return true;
                }
            }

            foreach (BlockReference bubble in BubbleRefs(tr, db))
            {
                if ((scope is null || scope.Contains(bubble.Handle.Value)) && Fingerprints.Read(tr, bubble) is BimFingerprint stamped
                    && stamped.Handle != bubble.Handle.Value)
                {
                    return true; // bản COPY bóng → vẽ lại lưới sẽ dọn
                }
            }

            var renderer = new GridRenderer(tr, db, new ProjectSettings());
            foreach ((ObjectId id, PlacedGrid _) in GridReader.InModel(tr, db))
            {
                foreach (long handle in renderer.StoredAxisRefs((BlockReference)tr.GetObject(id, OpenMode.ForRead)).Values)
                {
                    if ((scope is null || scope.Contains(handle)) && (!db.TryGetObjectId(new Handle(handle), out ObjectId axis) || axis.IsErased))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Kiểm nhanh theo phạm vi: block trục / bóng trong phạm vi có dời / sửa chữ / là bản COPY → true; không có gì → false; có handle đã xóa → null (người gọi quét đủ:
        /// trục xóa, bóng xóa).
        /// </summary>
        private static bool? ScopeOnly(Transaction tr, Database db, ICollection<long> scope)
        {
            bool erased = false;
            foreach (long handle in scope)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id))
                {
                    continue;
                }

                if (id.IsErased)
                {
                    erased = true;
                    continue;
                }

                bool isLine = id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Polyline)));
                if (!isLine && !id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference))))
                {
                    continue;
                }

                DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                if ((isLine && !GridAxisCarrier.Is(obj)) || !(obj is Entity entity) || !(Fingerprints.Read(tr, entity) is BimFingerprint stamped))
                {
                    continue;
                }

                if (GridAxisReader.TryRead(tr, entity) is GridAxisRef data)
                {
                    if (stamped.Handle != handle || Changed(tr, entity, stamped, data) || BubblesChanged(tr, db, data))
                    {
                        return true;
                    }
                }
                else if (!(entity is BlockReference reference))
                {
                    continue;
                }
                else if (GridAxisReader.TryReadBubble(tr, reference) != null)
                {
                    BimFingerprint actual = Fingerprints.Capture(tr, reference, stamped.BimId, stamped.Kind);
                    if (stamped.Handle != handle || ToolBlocks.RelevantChanges(stamped, actual).Count > 0 || GridSync.Tilted(stamped, actual))
                    {
                        return true;
                    }
                }
            }

            return erased ? (bool?)null : false;
        }

        /// <summary>Hiện trạng block trục trong bản vẽ đang mở, theo từng neo có sửa (phạm vi null = mọi neo).</summary>
        public static List<AxisObservationSet> Observe(Transaction tr, Database db, ICollection<long>? scope)
        {
            var result = new List<AxisObservationSet>();
            var renderer = new GridRenderer(tr, db, new ProjectSettings());
            List<(Entity Axis, GridAxisRef Data)> axes = AxisRefs(tr, db).ToList();
            List<BlockReference> bubbles = BubbleRefs(tr, db).ToList();
            foreach ((ObjectId anchorId, PlacedGrid moved) in GridReader.InModel(tr, db))
            {
                var anchor = (BlockReference)tr.GetObject(anchorId, OpenMode.ForRead);
                if (!(Fingerprints.Read(tr, anchor) is BimFingerprint anchorStamp))
                {
                    continue;
                }

                // Chỗ đặt LÚC TOOL GHI (block trục đóng vân tay theo chỗ này) — không gộp độ dời của neo: Ctrl+A → MOVE dời cả neo lẫn trục, gộp vào là dời hai lần
                // (lưới văng xa gấp đôi, tưởng bị xóa — ảnh thử 26/11).
                PlacedGrid placed = GridReader.TryReadStored(tr, anchor) ?? moved;
                Dictionary<string, long> stored = renderer.StoredAxisRefs(anchor);
                var set = new AxisObservationSet(anchorId, placed);
                bool touched = false;
                foreach (KeyValuePair<string, long> entry in stored)
                {
                    bool inScope = scope is null || scope.Contains(entry.Value);
                    if (!db.TryGetObjectId(new Handle(entry.Value), out ObjectId axisId) || axisId.IsErased)
                    {
                        set.For(entry.Key).Erased = true;
                        touched |= inScope;
                        continue;
                    }

                    if (!(tr.GetObject(axisId, OpenMode.ForRead) is Entity axis) || !(Fingerprints.Read(tr, axis) is BimFingerprint stamped))
                    {
                        continue;
                    }

                    GridAxisRef? data = GridAxisReader.TryRead(tr, axis);
                    inScope |= data != null && InScope(scope, axis, data);
                    AxisObservation o = set.For(entry.Key);
                    if (axis is Polyline line && data != null)
                    {
                        // Nét trục Polyline (27/11): đọc hình — dời nguyên nét / hai đầu mới / hình sửa tay (giữ hình, lưới theo hai đầu).
                        DescribeLine(o, line, data, Names(tr, axis));
                        if (Changed(tr, axis, stamped, data))
                        {
                            set.Lines[entry.Key] = line.ObjectId;
                        }
                    }
                    else if (axis is BlockReference block)
                    {
                        Describe(o, stamped, Fingerprints.Capture(tr, block, stamped.BimId, stamped.Kind), Names(tr, axis));
                    }

                    touched |= inScope && (Changed(tr, axis, stamped, data) || (data != null && BubblesChanged(tr, db, data)));
                }

                // Bản COPY bóng (chép riêng bóng) → vẽ lại chỗ đặt dọn đi.
                foreach (BlockReference bubble in bubbles)
                {
                    if ((scope is null || scope.Contains(bubble.Handle.Value)) && GridAxisReader.TryReadBubble(tr, bubble) is GridBubbleRef bubbleData
                        && bubbleData.Grid == anchorStamp.BimId && Fingerprints.Read(tr, bubble) is BimFingerprint bubbleStamp
                        && bubbleStamp.Handle != bubble.Handle.Value)
                    {
                        touched = true;
                    }
                }

                // Bản COPY: block trục cùng chỗ đặt nhưng không phải block tool đang giữ.
                var held = new HashSet<long>(stored.Values);
                foreach ((Entity axis, GridAxisRef data) in axes.Where(a => a.Data.Grid == anchorStamp.BimId && !held.Contains(a.Axis.Handle.Value)))
                {
                    if (!(Fingerprints.Read(tr, axis) is BimFingerprint stamped) || placed.System.FindAxis(data.Axis) is null)
                    {
                        continue;
                    }

                    Func<Vector2, Vector2>? found = axis is Polyline copyLine
                        ? CopyMap(data, copyLine)
                        : BimPose.Map(stamped, Fingerprints.Capture(tr, (BlockReference)axis, stamped.BimId, stamped.Kind));
                    if (!(found is Func<Vector2, Vector2> map))
                    {
                        continue; // nét chép rồi sửa hình — không đọc được phép chép (giữ nguyên, không thành trục)
                    }

                    (string? name, string? end) = data.Bubbles.Count > 0 ? CopyNames(tr, db, data, map, bubbles) : Names(tr, axis);
                    set.For(data.Axis).Copies.Add((map, name ?? end));
                    set.Copies.Add(axis.ObjectId);
                    touched |= scope is null || scope.Contains(axis.Handle.Value);
                }

                if (touched)
                {
                    result.Add(set);
                }
            }

            return result;
        }

        /// <summary>Điền dời / lật / tên cho một trục từ vân tay lúc tool ghi → hiện trạng.</summary>
        public static void Describe(AxisObservation o, BimFingerprint stamped, BimFingerprint actual, (string? Name, string? End) names)
        {
            List<FieldChange> diff = ChangeScanner.Diff(stamped, actual);
            if (diff.Any(f => f.Field == ChangeFields.Position || f.Field == ChangeFields.Rotation || f.Field == ChangeFields.Mirror))
            {
                o.Moved = BimPose.Map(stamped, actual);
            }

            o.Mirrored = GridSync.Tilted(stamped, actual);
            o.Name = names.Name;
            o.EndName = names.End;
        }

        /// <summary>Kéo grip trên nét đang giữ hình sửa tay → bỏ cờ: nét vẽ thẳng lại theo lưới mới (grip đặt theo lưới, không theo nét).</summary>
        public static void ReleaseHand(Transaction tr, Database db, long anchorHandle, IEnumerable<string> axisIds)
        {
            if (!db.TryGetObjectId(new Handle(anchorHandle), out ObjectId anchorId) || anchorId.IsErased || !(tr.GetObject(anchorId, OpenMode.ForRead) is BlockReference anchor))
            {
                return;
            }

            Dictionary<string, long> stored = new GridRenderer(tr, db, new ProjectSettings()).StoredAxisRefs(anchor);
            foreach (string axisId in axisIds.Distinct())
            {
                if (stored.TryGetValue(axisId, out long handle) && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased
                    && tr.GetObject(id, OpenMode.ForRead) is Polyline line && GridAxisReader.TryRead(tr, line) is GridAxisRef data && data.Hand)
                {
                    data.Hand = false;
                    EnvelopeStore.Write(tr, tr.GetObject(id, OpenMode.ForWrite, false, true), GridAxisObjects.Serializer.Wrap(data));
                }
            }
        }

        /// <summary>Nét trục Polyline (27/11): so hình hiện tại với hình đã ghi (<see cref="GridAxisRef.Shape"/>) → dời / hai đầu / hình sửa tay.</summary>
        public static void DescribeLine(AxisObservation o, Polyline line, GridAxisRef data, (string? Name, string? End) names)
        {
            AxisShapeReading reading = Read(line, data);
            switch (reading.Change)
            {
                case AxisShapeChange.Moved:
                    o.Moved = reading.Moved;
                    break;
                case AxisShapeChange.Ends:
                    o.Ends = (reading.Start, reading.End);
                    break;
            }

            // Hình sửa tay vẫn còn (dời nguyên nét đang sửa tay / không đổi) → giữ; nét thẳng lại đúng phương → bỏ cờ, tool vẽ lại thẳng.
            o.HandShaped = reading.HandShaped || (data.Hand && (reading.Change == AxisShapeChange.Moved || reading.Change == AxisShapeChange.None));
            o.Name = names.Name;
            o.EndName = names.End;
        }

        private static AxisShapeReading Read(Polyline line, GridAxisRef data) =>
            GridAxisPolyline.Read(GridAxisPolyline.Unpack(data.Shape), data.Closed, GridAxisCarrier.Read(line, out bool closed), closed);

        /// <summary>Bản COPY nét trục → phép chép (hình gốc → hình bản chép); chép rồi sửa hình → theo hai đầu nếu còn cùng độ dài, không thì null.</summary>
        private static Func<Vector2, Vector2>? CopyMap(GridAxisRef data, Polyline copy)
        {
            List<TPArch.Core.Geometry.BulgePoint> shape = GridAxisPolyline.Unpack(data.Shape);
            List<TPArch.Core.Geometry.BulgePoint> now = GridAxisCarrier.Read(copy, out _);
            if (shape.Count < 2 || now.Count < 2)
            {
                return null;
            }

            return GridAxisPolyline.Rigid(shape, now)
                ?? GridAxisPolyline.RigidMap(shape[0].Point, shape[shape.Count - 1].Point, now[0].Point, now[now.Count - 1].Point);
        }

        /// <summary>
        /// Ghi cờ "giữ hình người sửa" (+ hình hiện tại) lên các nét trục có sửa — trước khi vẽ lại (vẽ lại đọc cờ này). Trục có sửa bị từ chối (<paramref name="refused"/>,
        /// "trả về như cũ") → bỏ cờ, nét vẽ lại theo lưới.
        /// </summary>
        private static void MarkHandShapes(Transaction tr, AxisObservationSet set, ICollection<string> refused)
        {
            foreach (KeyValuePair<string, ObjectId> entry in set.Lines)
            {
                if (entry.Value.IsErased || !set.Axes.TryGetValue(entry.Key, out AxisObservation? o)
                    || !(tr.GetObject(entry.Value, OpenMode.ForWrite, false, true) is Polyline line) || !(GridAxisReader.TryRead(tr, line) is GridAxisRef data))
                {
                    continue;
                }

                // Sửa lưới không nhận (xoay riêng một trục, lật, dời trục cung…) → GIỮ đúng nét người sửa, không kéo về (ADR-0025, AGENTS mục 29 / 34).
                data.Hand = o.HandShaped || refused.Contains(entry.Key);
                if (data.Hand)
                {
                    data.Shape = GridAxisPolyline.Pack(GridAxisCarrier.Read(line, out bool closed));
                    data.Closed = closed;
                    data.Tool = null; // lưới vừa đổi DO chính sửa tay này → lần vẽ lại này không dời nét theo lưới (vẽ lại ghi hình thẳng mới)
                }

                EnvelopeStore.Write(tr, line, GridAxisObjects.Serializer.Wrap(data));
            }
        }

        /// <summary>
        /// Áp các bộ hiện trạng: lưới chung → mọi neo vẽ lại (neo có sửa theo chỗ đặt mới), chép cả lưới → neo mới, xóa mọi trục → bỏ neo; bản COPY trục xóa
        /// (trục mới do tool vẽ). Lưới đổi → khung công trình ĐÃ LƯU + khung nhìn. Thông báo vào <paramref name="messages"/>.
        /// </summary>
        public static GridAxisApplyOutcome Apply(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, IReadOnlyList<AxisObservationSet> sets,
            List<string> messages)
        {
            var outcome = new GridAxisApplyOutcome();
            if (sets.Count == 0)
            {
                return outcome;
            }

            outcome.Any = true;
            List<(ObjectId Id, PlacedGrid Grid)> before = GridReader.InModel(tr, db);
            outcome.Before.AddRange(before.Select(b => b.Grid));
            var renderer = new GridRenderer(tr, db, settings);
            var options = new GridLayoutOptions { Tolerances = settings.Grid };
            GridSystem shared = project.Grid.Clone();
            bool systemChanged = false;
            var placements = new Dictionary<ObjectId, PlacedGrid>();
            var removed = new HashSet<ObjectId>();
            ObjectId model = SymbolUtilityServices.GetBlockModelSpaceId(db);
            foreach (AxisObservationSet set in sets)
            {
                bool own = set.Placed.Own; // lưới riêng (V4-1): sửa trục đổi lưới của RIÊNG nó
                GridAxisSyncResult result = GridAxisSync.Apply(own ? set.Placed.System : shared, set.Placed, set.Axes.Values.ToList(), options);
                messages.AddRange(result.Messages.Select(m => "lưới trục: " + m));
                messages.AddRange(result.Errors.Select(e => "lưới trục: " + e));
                outcome.Errors.AddRange(result.Errors);
                outcome.Changed |= result.Changed;
                foreach (ObjectId copy in set.Copies.Where(c => !c.IsErased))
                {
                    renderer.EraseAxis((Entity)tr.GetObject(copy, OpenMode.ForWrite, false, true));
                }

                MarkHandShapes(tr, set, result.Refused);

                if (result.PlacementRemoved)
                {
                    renderer.Erase((BlockReference)tr.GetObject(set.Anchor, OpenMode.ForWrite, false, true));
                    removed.Add(set.Anchor);
                    continue;
                }

                if (result.SystemChanged && !own)
                {
                    shared = result.System;
                    systemChanged = true;
                }

                placements[set.Anchor] = own ? result.Placement.With(result.System) : result.Placement;
                foreach (PlacedGrid fresh in result.NewPlacements)
                {
                    // Không bao giờ đặt lưới mới đè lên chỗ đặt có sẵn (ảnh 23/11: 16 lưới chồng nhau) — vd. COPY cả neo lẫn trục: neo chép đã thành chỗ đặt đó.
                    if (GridStacking.AnyAt(before.Select(b => b.Grid).Concat(placements.Values), fresh))
                    {
                        continue;
                    }

                    PlacedGrid copy = own ? fresh.With(result.System) : fresh;
                    placements[renderer.Create(copy.Follow(shared), model)] = copy;
                }
            }

            if (systemChanged)
            {
                project.Grid = shared.Clone();
                DataEnvelope? envelope = EnvelopeStore.ReadNamed(tr, db, ProjectStorage.Key);
                if (ProjectStorage.IsProject(envelope))
                {
                    ProjectModel stored = ProjectStorage.Serializer.Unwrap(envelope!);
                    stored.Grid = shared.Clone();
                    ProjectService.Write(tr, db, stored);
                }

                outcome.Shared = shared.Clone();
            }

            // Neo có sửa: vẽ lại theo chỗ đặt mới (trục sửa không nhận → về như cũ). Neo khác: theo lưới chung nếu lưới đổi.
            foreach (KeyValuePair<ObjectId, PlacedGrid> entry in placements)
            {
                renderer.Update((BlockReference)tr.GetObject(entry.Key, OpenMode.ForWrite, false, true), entry.Value.Follow(shared));
            }

            if (systemChanged)
            {
                List<(ObjectId Id, PlacedGrid Grid)> others = GridReader.InModel(tr, db).Where(b => !placements.ContainsKey(b.Id) && !removed.Contains(b.Id)).ToList();
                GridSync.UpdateBlocks(tr, db, renderer, others, shared, messages);
            }

            ViewUpdater.UpdateAll(tr, db, project, settings, messages); // tên trục / vị trí trục trên khung mặt bằng, mặt cắt, trích đoạn
            return outcome;
        }

        /// <summary>Nét trục đổi hình so với hình đã ghi (Polyline) / block trục cũ có dời / lật / sửa chữ so với vân tay.</summary>
        public static bool Changed(Transaction tr, Entity axis, BimFingerprint stamped, GridAxisRef? data = null)
        {
            if (axis is Polyline line)
            {
                data ??= GridAxisReader.TryRead(tr, line);
                return data != null && Read(line, data).Change != AxisShapeChange.None;
            }

            if (!(axis is BlockReference block))
            {
                return false;
            }

            BimFingerprint actual = Fingerprints.Capture(tr, block, stamped.BimId, stamped.Kind);
            return ToolBlocks.RelevantChanges(stamped, actual).Count > 0 || GridSync.Tilted(stamped, actual);
        }

        /// <summary>Có block trục của neo này có chữ bóng sửa chưa quét (file đối tác) — vẽ lại hàng loạt phải bỏ qua neo này.</summary>
        public static bool HasPendingAxisText(Transaction tr, Database db, BlockReference anchor)
        {
            var renderer = new GridRenderer(tr, db, new ProjectSettings());
            foreach (long handle in renderer.StoredAxisRefs(anchor).Values)
            {
                if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased)
                {
                    continue;
                }

                var axis = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (axis is BlockReference block && ViewUpdater.HasPendingText(tr, block))
                {
                    return true;
                }

                if (axis is Polyline line && Fingerprints.Read(tr, line) is BimFingerprint lineStamp && Changed(tr, line, lineStamp))
                {
                    return true; // nét trục đổi hình chưa đọc (file đối tác) — vẽ lại hàng loạt không được vẽ đè mất (spec grid-v2 "Trục = Polyline" câu 3)
                }

                if (GridAxisReader.TryRead(tr, axis) is GridAxisRef data
                    && data.Bubbles.Values.Any(b => LiveBubble(tr, db, b) is BlockReference bubble && ViewUpdater.HasPendingText(tr, bubble)))
                {
                    return true; // chữ bóng (ADR-0020) sửa chưa quét
                }
            }

            return false;
        }

        /// <summary>
        /// Chữ đang ghi ở bóng đầu (TEN) / bóng cuối (TEN_2); bóng không có → null. Bóng là block riêng (ADR-0020) → đọc chữ TEN của block bóng; bản vẽ cũ (bóng
        /// nằm trong block trục) → đọc thuộc tính của block trục.
        /// </summary>
        public static (string? Name, string? End) Names(Transaction tr, Entity axis)
        {
            string? name = null, end = null;
            if (GridAxisReader.TryRead(tr, axis) is GridAxisRef data && data.Bubbles.Count > 0)
            {
                foreach (KeyValuePair<string, long> bubble in data.Bubbles)
                {
                    if (!(LiveBubble(tr, axis.Database, bubble.Value) is BlockReference reference))
                    {
                        continue;
                    }

                    string? text = Text(tr, reference, GridAxisObjects.NameTag);
                    if (GridBubble.Normalize(bubble.Key) == GridAxisObjects.EndNameTag)
                    {
                        end = text;
                    }
                    else
                    {
                        name = text;
                    }
                }

                return (name, end);
            }

            if (!(axis is BlockReference legacy))
            {
                return (name, end);
            }

            foreach (ObjectId id in legacy.AttributeCollection)
            {
                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is AttributeReference attribute))
                {
                    continue;
                }

                if (string.Equals(attribute.Tag, GridAxisObjects.NameTag, StringComparison.OrdinalIgnoreCase))
                {
                    name = attribute.TextString;
                }
                else if (string.Equals(attribute.Tag, GridAxisObjects.EndNameTag, StringComparison.OrdinalIgnoreCase))
                {
                    end = attribute.TextString;
                }
            }

            return (name, end);
        }

        /// <summary>Có bóng của trục bị xóa / dời / sửa chữ so với lúc tool vẽ (ADR-0020) → vẽ lại (sửa chữ = đổi tên trục, còn lại trả về như cũ).</summary>
        public static bool BubblesChanged(Transaction tr, Database db, GridAxisRef data)
        {
            foreach (long handle in data.Bubbles.Values)
            {
                if (!(LiveBubble(tr, db, handle) is BlockReference bubble) || !(Fingerprints.Read(tr, bubble) is BimFingerprint stamped))
                {
                    return true;
                }

                BimFingerprint actual = Fingerprints.Capture(tr, bubble, stamped.BimId, stamped.Kind);
                if (stamped.Handle != bubble.Handle.Value || ToolBlocks.RelevantChanges(stamped, actual).Count > 0 || GridSync.Tilted(stamped, actual))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Tên ở bóng của bản COPY trục (ADR-0020): bản COPY mang handle bóng của trục GỐC → tìm bóng chép (cùng trục + đầu, nằm đúng chỗ bóng gốc dời theo phép COPY) và đọc
        /// chữ của nó. Chép riêng nét trục (không có bóng chép) → null (tên tự đặt).
        /// </summary>
        private static (string? Name, string? End) CopyNames(Transaction tr, Database db, GridAxisRef data, Func<Vector2, Vector2> map, List<BlockReference> bubbles)
        {
            string? name = null, end = null;
            foreach (KeyValuePair<string, long> original in data.Bubbles)
            {
                if (!(LiveBubble(tr, db, original.Value) is BlockReference source))
                {
                    continue;
                }

                string role = GridBubble.Normalize(original.Key);
                Vector2 expected = map(new Vector2(source.Position.X, source.Position.Y));
                double tolerance = Math.Max(1.0, Math.Abs(source.ScaleFactors.X) * 0.5);
                BlockReference? copy = bubbles.FirstOrDefault(b => b.Handle != source.Handle && !b.IsErased
                    && GridAxisReader.TryReadBubble(tr, b) is GridBubbleRef d && d.Grid == data.Grid && d.Axis == data.Axis && d.End == role
                    && new Vector2(b.Position.X, b.Position.Y).DistanceTo(expected) <= tolerance);
                string? text = copy is null ? null : Text(tr, copy, GridAxisObjects.NameTag);
                if (role == GridAxisObjects.EndNameTag)
                {
                    end = text;
                }
                else
                {
                    name = text;
                }
            }

            return (name, end);
        }

        /// <summary>Block trục hoặc một bóng của nó nằm trong phạm vi sửa.</summary>
        private static bool InScope(ICollection<long>? scope, Entity axis, GridAxisRef data) =>
            scope is null || scope.Contains(axis.Handle.Value) || data.Bubbles.Values.Any(scope.Contains);

        private static BlockReference? LiveBubble(Transaction tr, Database db, long handle) =>
            handle != 0 && db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased
                && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference && GridAxisReader.TryReadBubble(tr, reference) != null
                ? reference
                : null;

        private static string? Text(Transaction tr, BlockReference reference, string tag)
        {
            foreach (ObjectId id in reference.AttributeCollection)
            {
                if (!id.IsErased && tr.GetObject(id, OpenMode.ForRead) is AttributeReference attribute
                    && string.Equals(attribute.Tag, tag, StringComparison.OrdinalIgnoreCase))
                {
                    return attribute.TextString;
                }
            }

            return null;
        }

        private static IEnumerable<BlockReference> BubbleRefs(Transaction tr, Database db)
        {
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in model)
            {
                if (!id.IsErased && id.ObjectClass.IsDerivedFrom(referenceClass) && tr.GetObject(id, OpenMode.ForRead) is BlockReference reference
                    && GridAxisReader.TryReadBubble(tr, reference) != null)
                {
                    yield return reference;
                }
            }
        }

        /// <summary>Nét trục Polyline (27/11) + block trục cũ (ADR-0012) trong Model.</summary>
        private static IEnumerable<(Entity Axis, GridAxisRef Data)> AxisRefs(Transaction tr, Database db)
        {
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            Autodesk.AutoCAD.Runtime.RXClass polylineClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(Polyline));
            foreach (ObjectId id in model)
            {
                if (id.IsErased)
                {
                    continue;
                }

                bool isLine = id.ObjectClass.IsDerivedFrom(polylineClass);
                if (!isLine && !id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if ((!isLine || GridAxisCarrier.Is(entity)) && GridAxisReader.TryRead(tr, entity) is GridAxisRef data)
                {
                    yield return (entity, data);
                }
            }
        }
    }
}
