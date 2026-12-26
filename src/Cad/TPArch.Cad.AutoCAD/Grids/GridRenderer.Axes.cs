using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Core.Settings;

namespace TPArch.Cad.AutoCAD.Grids
{
    /// <summary>
    /// Nét, bóng, đường gãy của từng trục. Thứ người dùng vừa đặt trên màn hình là đúng: nét vừa sửa không bị vẽ lại, bóng vừa dời / xoay / phóng ở nguyên chỗ đó; thứ còn lại đi theo lưới mà
    /// vẫn giữ độ lệch, layer, màu, chữ người dùng đã đặt; thứ người dùng đã xóa không mọc lại (AGENTS mục 29, 37). Chỉ ghi đối tượng thật sự đổi (mục 33).
    /// </summary>
    public sealed partial class GridRenderer
    {
        /// <summary>Kiểu vẽ của một lượt + những thứ lượt này còn dùng.</summary>
        private sealed class Pass
        {
            public Pass(BlockTableRecord space, string bimId)
            {
                Space = space;
                BimId = bimId;
            }

            public BlockTableRecord Space { get; }

            public string BimId { get; }

            public ObjectId AxisLayer { get; set; }

            public double LinetypeScale { get; set; }

            public ObjectId BubbleBlock { get; set; }

            public ObjectId BubbleLayer { get; set; }

            public string BubbleLayerName { get; set; } = string.Empty;

            public double BubbleScale { get; set; }

            /// <summary>Nét, bóng, đường gãy còn dùng.</summary>
            public HashSet<long> Kept { get; } = new HashSet<long>();

            /// <summary>Định nghĩa bóng cũ (đổi quy chuẩn / layer chữ).</summary>
            public HashSet<ObjectId> OldBlocks { get; } = new HashSet<ObjectId>();
        }

        /// <summary>Một khúc của nét trục đang vẽ (nét liền = một khúc) + dữ liệu ghi lần trước (khúc người dùng vừa cắt ra: chưa có).</summary>
        private sealed class Stroke
        {
            public Stroke(Polyline line, GridAxisRef? old)
            {
                Line = line;
                Old = old;
                Now = GridAxisCarrier.Read(line, out bool closed);
                Closed = closed;
            }

            /// <summary>Đang mở để ghi.</summary>
            public Polyline Line { get; }

            public GridAxisRef? Old { get; }

            public List<BulgePoint> Now { get; private set; }

            public bool Closed { get; private set; }

            public (IReadOnlyList<BulgePoint> Points, bool Closed) Shape => (Now, Closed);

            /// <summary>Người dùng đã sửa khúc này sau lần tool ghi.</summary>
            public bool Edited => Old is null || GridAxisLine.Read(GridAxisPolyline.Unpack(Old.Shape), Old.Closed, Now, Closed)?.Changed != false;

            public void Refresh()
            {
                Now = GridAxisCarrier.Read(Line, out bool closed);
                Closed = closed;
            }
        }

        /// <summary>
        /// Vẽ / cập nhật mọi trục; bỏ trục không còn trong lưới. Trả về mã trục → handle nét.
        /// </summary>
        /// <param name="found">
        /// Nét + bóng mà đồng bộ đã đọc trên bản vẽ (sửa của người dùng đã vào lưới); trục không có ở đây → theo dữ liệu trên nét đang giữ.
        /// </param>
        private Dictionary<string, long> RenderAxes(BlockReference anchor, string bimId, PlacedGrid grid, Dictionary<string, long> stored,
            IReadOnlyDictionary<string, GridAxisParts>? found = null)
        {
            GridLayoutResult layout = grid.Layout(BubbleRadius(_settings), _settings.Grid);
            foreach (string error in layout.Errors)
            {
                Warnings.Add("Lưới trục: " + error);
            }

            double ltScale = GridScales.LinetypeScale(_settings.DrawingScale, _db.Ltscale);
            var pass = new Pass((BlockTableRecord)_tr.GetObject(anchor.OwnerId, OpenMode.ForWrite), bimId)
            {
                AxisLayer = Layer(LayerIds.WallAxis),
                LinetypeScale = ltScale > 0 ? ltScale : 1, // nét đứt theo tỷ lệ bản vẽ của lưới × độ giãn nét của layer (17/12)
                BubbleBlock = GridBubbleBlocks.Ensure(_tr, _db, _settings),
                BubbleLayer = Layer(LayerIds.WallTag), // layer ký hiệu (A_Symbol) — vòng mảnh + vạch ByBlock
                BubbleLayerName = _settings.GetLayer(LayerIds.WallTag).Layer,
                BubbleScale = BubbleScale(_settings),
            };
            var result = new Dictionary<string, long>(StringComparer.Ordinal);
            foreach (LaidOutAxis axis in layout.Axes)
            {
                string axisBimId = GridAxisObjects.BimId(bimId, axis.Id);
                GridAxisParts? read = null;
                found?.TryGetValue(axis.Id, out read);
                Entity? existing = read != null && !read.Line.IsNull && !read.Line.IsErased ? _tr.GetObject(read.Line, OpenMode.ForRead) as Entity
                    : stored.TryGetValue(axis.Id, out long handle) ? LiveAxis(handle, bimId, axis.Id) : null;
                existing ??= Revive(axisBimId, pass.Space.ObjectId); // trục lấy lại được (OOPS ở tầng khác): đúng nét cũ
                GridAxisRef? old = existing is null ? null : GridAxisReader.TryRead(_tr, existing);
                GridAxisParts parts = read ?? (existing is null || old is null ? new GridAxisParts(ObjectId.Null) : GridAxisReader.PartsOf(_tr, existing, old));
                List<Stroke> strokes = Strokes(existing, parts, pass.Space.ObjectId);
                bool flipped = Flipped(strokes, old, axis.Curve, out bool reversed);

                var data = new GridAxisRef { Grid = bimId, Axis = axis.Id };
                Polyline line = SettleLine(pass, strokes, existing, old, read != null, axis, data, out bool pending);
                Dictionary<string, GridBubblePose> laid = Laid(axis, pass, data.Hand ? strokes : null, reversed);
                bool swap = Swapped(parts, laid, flipped);
                if (data.Hand)
                {
                    KeepPushed(parts, laid, swap);
                }

                SettleBubbles(pass, axis, axisBimId, parts, laid, swap, data);
                SettleLeaders(pass, axis, parts, laid, swap, data);
                Record(pass, strokes, line, axis, axisBimId, data, pending);
                result[axis.Id] = line.Handle.Value;
            }

            foreach (KeyValuePair<string, long> gone in stored)
            {
                if (!result.ContainsKey(gone.Key) && LiveAxis(gone.Value, bimId, gone.Key) is Entity axis)
                {
                    EraseAxis(axis); // trục đã xóa khỏi lưới chung
                }
            }

            SweepStackedAxes(pass.Space, bimId, result, pass.Kept); // nét trục thừa đè đúng chỗ (ảnh 23/11) + đường gãy mồ côi
            SweepBubbles(pass.Space, bimId, pass.Kept); // bóng của trục đã xóa / phía đã tắt bóng
            foreach (ObjectId old in pass.OldBlocks)
            {
                ToolBlocks.PurgeUnused(_tr, old, GridBubble.BlockPrefix); // định nghĩa bóng cũ (đổi quy chuẩn / layer chữ) không còn ai dùng
            }

            return result;
        }

        /// <summary>Các khúc của nét đang có, theo thứ tự dọc nét, mở để ghi (cả khi layer trục đang khóa); khúc tool đã tự xóa theo trục → đưa lại. Block trục cũ / chưa có nét → trống.</summary>
        private List<Stroke> Strokes(Entity? existing, GridAxisParts parts, ObjectId spaceId)
        {
            var result = new List<Stroke>();
            if (existing is Polyline line)
            {
                foreach (ObjectId id in parts.Pieces.Contains(line.ObjectId) ? parts.Pieces : new List<ObjectId> { line.ObjectId })
                {
                    if ((id.IsErased ? Unerase(id, spaceId) : _tr.GetObject(id, OpenMode.ForWrite, false, true)) is Polyline piece)
                    {
                        result.Add(new Stroke(piece, GridAxisReader.TryRead(_tr, piece)));
                    }
                }
            }

            return result;
        }

        /// <summary>Nét đang đi ngược chiều trục (<paramref name="reversed"/>); trả true khi nó vừa quay ngược so với lần vẽ trước (lật cả lưới, xoay nét 180°, REVERSE).</summary>
        private static bool Flipped(IReadOnlyList<Stroke> strokes, GridAxisRef? old, Curve2 axis, out bool reversed)
        {
            reversed = strokes.Count > 0 && GridBubbles.Reversed(strokes[0].Now[0].Point, strokes[strokes.Count - 1].Now.Last().Point, axis);
            List<List<BulgePoint>> shapes = strokes.Where(s => s.Old?.Shape != null).Select(s => GridAxisPolyline.Unpack(s.Old!.Shape)).Where(s => s.Count > 1).ToList();
            List<BulgePoint> tool = GridAxisPolyline.Unpack(old?.Tool);
            bool before = shapes.Count > 0 && tool.Count > 1 && GridBubbles.Reversed(shapes[0][0].Point, shapes[shapes.Count - 1].Last().Point, tool[0].Point, tool[tool.Count - 1].Point);
            return reversed != before;
        }

        /// <summary>
        /// Nét của trục: người dùng vừa sửa (đồng bộ đã đọc, <paramref name="read"/>) → giữ từng đỉnh, từng khúc; đang giữ hình sửa tay → đi theo lưới; còn lại → vẽ theo lưới, giữ handle
        /// (khung nhìn / bộ dim / bản sao đối tác vẫn trỏ đúng). Trả nét chính (handle ghi ở neo); <paramref name="strokes"/> = mọi khúc sau khi vẽ.
        /// </summary>
        /// <param name="pending">Có sửa của người dùng mà lưới chưa đọc → giữ hình đã ghi lần trước, lượt đồng bộ sau còn nhận ra.</param>
        private Polyline SettleLine(Pass pass, List<Stroke> strokes, Entity? existing, GridAxisRef? old, bool read, LaidOutAxis axis, GridAxisRef data, out bool pending)
        {
            pending = false;
            data.Tool = GridAxisPolyline.Pack(GridAxisPolyline.Of(axis.Curve, out _));
            data.LinetypeScale = pass.LinetypeScale;
            if (old is null || !(strokes.FirstOrDefault(s => s.Line.ObjectId == existing!.ObjectId) is Stroke main))
            {
                if (existing is BlockReference legacy)
                {
                    EraseAxis(legacy); // block trục cũ (ADR-0012) → Polyline (27/11); bóng giữ nguyên
                }

                Polyline fresh = EntityFactory.CreateCurvePolyline(axis.Curve);
                Add(pass.Space, fresh, pass.AxisLayer, pass.LinetypeScale);
                strokes.Clear();
                strokes.Add(new Stroke(fresh, null));
                return fresh;
            }

            if (strokes.Any(s => s.Edited) || strokes.Count != (old.Pieces?.Count ?? 1))
            {
                if (read)
                {
                    data.Hand = !GridAxisPieces.Draws(axis.Curve, strokes.Select(s => s.Shape).ToList());
                }
                else
                {
                    pending = true; // lệnh khác vẽ lại trước lượt đồng bộ: để nguyên nét
                    data.Hand = old.Hand;
                    data.Tool = old.Tool;
                    data.Pieces = old.Pieces;
                }
            }
            else if (old.Hand)
            {
                // Nét giữ hình sửa tay đi theo lưới khi tool dời / xoay / đổi khoảng (MOVE block nhóm Hệ trục, bảng lưới…) — không tách khỏi lưới.
                if (old.Tool != null && GridAxisPolyline.Follow(GridAxisPolyline.Unpack(old.Tool), GridAxisPolyline.Unpack(data.Tool)) is (Vector2 pivot, double turn, Vector2 shift))
                {
                    Matrix3d map = Matrix3d.Displacement(new Vector3d(shift.X, shift.Y, 0)) * Matrix3d.Rotation(turn, Vector3d.ZAxis, pivot.ToPoint3d());
                    strokes.ForEach(s => s.Line.TransformBy(map));
                    strokes.ForEach(s => s.Refresh());
                }

                data.Hand = !GridAxisPieces.Draws(axis.Curve, strokes.Select(s => s.Shape).ToList());
            }
            else
            {
                Lay(strokes, main, old, axis.Curve);
            }

            foreach (Stroke stroke in strokes)
            {
                SettleLinetype(stroke.Line, stroke.Old ?? old, pass);
            }

            return main.Line;
        }

        /// <summary>
        /// Nét chưa ai sửa tay về đúng hình lưới tính. Nét bị cắt (hoặc người dùng thêm đỉnh) → từng khúc đi theo, chỗ cắt để nguyên; trục mới ngắn hẳn lại → bỏ khúc nằm ngoài, nét chính luôn còn.
        /// </summary>
        private static void Lay(List<Stroke> strokes, Stroke main, GridAxisRef old, Curve2 axis)
        {
            List<BulgePoint> was = GridAxisPolyline.Unpack(old.Tool);
            Curve2? before = GridAxisPolyline.CurveOf(was);
            bool cut = strokes.Count > 1 || (before != null && (main.Now.Count != was.Count || main.Closed != CurveBulges.IsFullCircle(before)));
            List<List<BulgePoint>?>? next = cut && before != null ? GridAxisPieces.Follow(strokes.Select(s => s.Shape).ToList(), before, axis) : null;
            bool closed = false;
            int own = strokes.IndexOf(main);
            if (next is null)
            {
                next = strokes.Select((_, i) => i == own ? GridAxisPolyline.Of(axis, out closed) : null).ToList();
            }
            else if (next[own] is null)
            {
                int near = Enumerable.Range(0, next.Count).Where(i => next[i] != null).OrderBy(i => Math.Abs(i - own)).First();
                (next[own], next[near]) = (next[near], null);
            }

            for (int i = strokes.Count - 1; i >= 0; i--)
            {
                if (next[i] is List<BulgePoint> points)
                {
                    GridAxisCarrier.Write(strokes[i].Line, points, closed);
                    strokes[i].Refresh();
                }
                else
                {
                    strokes[i].Line.Erase();
                    strokes.RemoveAt(i);
                }
            }
        }

        /// <summary>Ghi dữ liệu + dấu lên từng khúc: khúc nào cũng mang đủ dữ liệu của trục, khác nhau ở hình của chính nó.</summary>
        private void Record(Pass pass, List<Stroke> strokes, Polyline line, LaidOutAxis axis, string axisBimId, GridAxisRef data, bool pending)
        {
            data.Pieces ??= strokes.Count > 1 ? strokes.Select(s => s.Line.Handle.Value).ToList() : null;
            List<BulgePoint> tool = GridAxisPolyline.Of(axis.Curve, out bool closed);
            string shape = GridAxisPolyline.Describe(tool, closed); // "Hình" = hình tool vẽ → nét sửa tay hiện ở tab Thay đổi
            foreach (Stroke stroke in strokes)
            {
                long handle = stroke.Line.Handle.Value;
                bool main = stroke.Line == line;
                data.Shape = pending ? stroke.Old?.Shape : GridAxisPolyline.Pack(stroke.Now);
                data.Closed = pending ? stroke.Old?.Closed == true : stroke.Closed;
                GridAxisCarrier.Mark(_tr, stroke.Line);
                EnvelopeStore.Write(_tr, stroke.Line, GridAxisObjects.Serializer.Wrap(data));
                Fingerprints.Stamp(_tr, stroke.Line, main ? axisBimId : GridAxisReader.PieceBimId(axisBimId, handle), main ? BimKinds.GridAxis : BimKinds.GridAxisPiece, shape);
                stroke.Line.RecordGraphicsModified(true);
                pass.Kept.Add(handle);
            }
        }

        /// <summary>Độ giãn nét đứt: tool đặt thì tool đổi theo tỷ lệ; người dùng đã đổi ở Properties → giữ (AGENTS mục 29).</summary>
        private void SettleLinetype(Polyline line, GridAxisRef old, Pass pass)
        {
            bool Is(double value) => Math.Abs(line.LinetypeScale - value) <= 1e-6 * Math.Max(1, value);
            bool recorded = old.LinetypeScale > 0;
            if (recorded ? Math.Abs(old.LinetypeScale - pass.LinetypeScale) <= 1e-9 : old.Hand)
            {
                return;
            }

            if (!recorded || Is(old.LinetypeScale * LayerLinetypeScales.Read(_tr, line.LayerId)) || Is(old.LinetypeScale * LayerLinetypeScales.Read(_tr, pass.AxisLayer)))
            {
                LayerLinetypeScales.Set(_tr, line, pass.LinetypeScale);
            }
        }

        /// <summary>Chỗ lưới đặt đầu trục + bóng, theo thuộc tính bóng; đầu lưới không đặt bóng → không có.</summary>
        /// <param name="hand">Nét đang giữ hình người dùng sửa → bóng ở đầu thật của nét; null = bóng theo lưới.</param>
        private static Dictionary<string, GridBubblePose> Laid(LaidOutAxis axis, Pass pass, IReadOnlyList<Stroke>? hand, bool reversed)
        {
            List<BulgePoint>? drawn = hand?.SelectMany(s => s.Now).ToList();
            bool closed = hand?.Any(s => s.Closed) == true;
            List<string> tags = GridAxisObjects.BubbleTags(axis);
            var result = new Dictionary<string, GridBubblePose>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < axis.Bubbles.Count && i < tags.Count; i++)
            {
                result[tags[i]] = GridBubblePose.Of(axis, i, pass.BubbleScale, drawn, closed, reversed);
            }

            return result;
        }

        /// <summary>Bóng (và đường gãy) đầu trục nay là của cuối trục (lật cả lưới…).</summary>
        private bool Swapped(GridAxisParts parts, Dictionary<string, GridBubblePose> laid, bool flipped)
        {
            Vector2? At(string tag) => parts.Bubbles.TryGetValue(tag, out ObjectId id) ? GridAxisReader.PoseOf((BlockReference)_tr.GetObject(id, OpenMode.ForRead)).Center : (Vector2?)null;
            Vector2? Want(string tag) => laid.TryGetValue(tag, out GridBubblePose pose) ? pose.Center : (Vector2?)null;
            return GridBubbles.Swapped(flipped, At(GridAxisObjects.NameTag), At(GridAxisObjects.EndNameTag), Want(GridAxisObjects.NameTag), Want(GridAxisObjects.EndNameTag));
        }

        /// <summary>Nét giữ hình người dùng sửa (kéo nghiêng, bẻ gãy…) trong lưới khít: bóng đang bị đẩy ra xa thì vẫn cách đầu nét chừng đó, không nhảy về đè bóng bên cạnh.</summary>
        private void KeepPushed(GridAxisParts parts, Dictionary<string, GridBubblePose> laid, bool swap)
        {
            foreach (string tag in laid.Keys.ToList())
            {
                if (parts.Bubbles.TryGetValue(swap ? GridAxisObjects.OtherTag(tag) : tag, out ObjectId id) && _tr.GetObject(id, OpenMode.ForRead) is BlockReference bubble
                    && GridBubblePose.Unpack(GridAxisReader.TryReadBubble(_tr, bubble)?.Tool) is GridBubblePose before)
                {
                    laid[tag] = laid[tag].Pushed(before.Away * laid[tag].Scale / before.Scale);
                }
            }
        }

        /// <summary>Bóng (ADR-0020): mỗi bóng một block riêng ở đầu trục, Scale = tỷ lệ bản vẽ.</summary>
        private void SettleBubbles(Pass pass, LaidOutAxis axis, string axisBimId, GridAxisParts parts, Dictionary<string, GridBubblePose> laid, bool swap, GridAxisRef data)
        {
            foreach (KeyValuePair<string, GridBubblePose> want in laid)
            {
                string was = swap ? GridAxisObjects.OtherTag(want.Key) : want.Key;
                if (parts.Hidden.Contains(was))
                {
                    data.Bubbles[want.Key] = 0; // người dùng đã xóa bóng này ở chỗ đặt này
                    continue;
                }

                BlockReference? existing = parts.Bubbles.TryGetValue(was, out ObjectId id) ? (BlockReference)_tr.GetObject(id, OpenMode.ForRead)
                    : Revive(GridBubble.BimId(axisBimId, was), pass.Space.ObjectId) as BlockReference;
                BlockReference bubble = SettleBubble(pass, existing, want.Value, axis.Name.Trim(), GridBubble.BimId(axisBimId, want.Key),
                    new GridBubbleRef { Grid = pass.BimId, Axis = axis.Id, End = want.Key });
                data.Bubbles[want.Key] = bubble.Handle.Value;
                pass.Kept.Add(bubble.Handle.Value);
            }
        }

        /// <summary>
        /// Một bóng: người dùng vừa dời / xoay / phóng / chép → để nguyên; chưa ai động từ lần vẽ trước → đi theo đầu trục, giữ độ lệch đã đặt. Chữ chỉ ghi khi tên trục đổi, layer chỉ đổi khi
        /// bóng còn ở layer tool đã gán.
        /// </summary>
        private BlockReference SettleBubble(Pass pass, BlockReference? bubble, GridBubblePose want, string name, string bimId, GridBubbleRef data)
        {
            data.Tool = want.Pack();
            data.Layer = pass.BubbleLayerName;
            data.Named = name;
            if (bubble is null)
            {
                bubble = GridBubbleBlocks.Insert(_tr, _db, pass.Space, pass.BubbleBlock, want.Center, want.Scale, want.Rotation, name, pass.BubbleLayer);
                EnvelopeStore.Write(_tr, bubble, GridBubble.Serializer.Wrap(data));
                Fingerprints.Stamp(_tr, bubble, bimId, BimKinds.GridBubble);
                return bubble;
            }

            GridBubbleRef? known = GridAxisReader.TryReadBubble(_tr, bubble);
            BimFingerprint? stamp = Fingerprints.Read(_tr, bubble);
            GridBubblePose now = GridAxisReader.PoseOf(bubble);
            if (stamp != null && !GridAxisReader.Moved(stamp, bubble))
            {
                GridBubblePose next = GridBubblePose.Unpack(known?.Tool) is GridBubblePose before ? now.Follow(before, want) : want;
                if (!next.Same(now, 1e-4))
                {
                    GridBubbleBlocks.Carry(_tr.ForWriting(bubble), now, next);
                }
            }

            ObjectId drawnWith = bubble.BlockTableRecord;
            if (drawnWith != pass.BubbleBlock && (drawnWith.IsErased || IsBubbleBlock(drawnWith))) // bóng người dùng thay bằng block của họ → giữ
            {
                if (!drawnWith.IsErased) // đã dọn khi bóng cuối bị xóa, nay bóng có lại (OOPS)
                {
                    pass.OldBlocks.Add(drawnWith);
                }

                _tr.ForWriting(bubble).BlockTableRecord = pass.BubbleBlock; // quy chuẩn / layer chữ đổi → block bóng mới
                ToolBlocks.SetAttributes(_tr, bubble, new Dictionary<string, string>());
            }

            string? written = known?.Named ?? (stamp != null && stamp.Attributes.TryGetValue(GridAxisObjects.NameTag, out string? text) ? text : null);
            if (!string.Equals(written, name, StringComparison.Ordinal))
            {
                ToolBlocks.SetTexts(_tr, bubble, new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { [GridAxisObjects.NameTag] = name }); // tên trục không đổi thì chữ người dùng gõ ở bóng để nguyên (02/12)
            }

            if (bubble.LayerId != pass.BubbleLayer && string.Equals(bubble.Layer, known?.Layer ?? stamp?.Layer, StringComparison.OrdinalIgnoreCase))
            {
                _tr.ForWriting(bubble).LayerId = pass.BubbleLayer; // tool đổi layer ký hiệu; người dùng đã đổi layer bóng → giữ
            }

            if (known is null || !SameRef(known, data))
            {
                EnvelopeStore.Write(_tr, _tr.ForWriting(bubble), GridBubble.Serializer.Wrap(data));
            }

            if (stamp is null || stamp.BimId != bimId || stamp.Handle != bubble.Handle.Value
                || ChangeScanner.Diff(stamp, Fingerprints.Capture(_tr, bubble, bimId, BimKinds.GridBubble)).Count > 0)
            {
                Fingerprints.Stamp(_tr, _tr.ForWriting(bubble), bimId, BimKinds.GridBubble);
            }

            if (bubble.IsWriteEnabled)
            {
                bubble.RecordGraphicsModified(true);
            }

            return bubble;
        }

        private static bool SameRef(GridBubbleRef a, GridBubbleRef b) =>
            a.Grid == b.Grid && a.Axis == b.Axis && a.End == b.End && a.Layer == b.Layer && a.Named == b.Named && a.Tool != null && b.Tool != null && a.Tool.SequenceEqual(b.Tool);

        private bool IsBubbleBlock(ObjectId blockId) =>
            !blockId.IsErased && _tr.GetObject(blockId, OpenMode.ForRead) is BlockTableRecord block && ToolBlocks.Is(block.Name, GridBubble.BlockPrefix);

        /// <summary>
        /// Đường gãy nối đầu trục với bóng bị đẩy ra xa (bóng chồng nhau — G4). Ghi đủ hai đầu trục: handle, <see cref="GridLeaders.Erased"/> (người dùng đã xóa) hoặc
        /// <see cref="GridLeaders.None"/>.
        /// </summary>
        private void SettleLeaders(Pass pass, LaidOutAxis axis, GridAxisParts parts, Dictionary<string, GridBubblePose> laid, bool swap, GridAxisRef data)
        {
            var slots = new List<long>();
            foreach (string tag in new[] { GridAxisObjects.NameTag, GridAxisObjects.EndNameTag })
            {
                string was = swap ? GridAxisObjects.OtherTag(tag) : tag;
                if (parts.HiddenLeaders.Contains(was))
                {
                    slots.Add(GridLeaders.Erased);
                    continue;
                }

                BlockReference? bubble = data.Bubbles.TryGetValue(tag, out long handle) && handle > 0 && _db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased
                    ? _tr.GetObject(id, OpenMode.ForRead) as BlockReference : null;
                parts.Leaders.TryGetValue(was, out ObjectId known);
                Polyline? leader = laid.TryGetValue(tag, out GridBubblePose place) ? SettleLeader(pass, known, place, bubble) : null; // đầu đã tắt bóng: lượt dọn bỏ luôn đường gãy
                if (leader is null)
                {
                    slots.Add(GridLeaders.None);
                    continue;
                }

                GridAxisCarrier.MarkLeader(_tr, leader, pass.BimId, axis.Id, tag, place);
                pass.Kept.Add(leader.Handle.Value);
                slots.Add(leader.Handle.Value);
            }

            data.Leaders = slots.Any(s => s != GridLeaders.None) ? slots : null;
        }

        /// <summary>
        /// Đường gãy ở một đầu trục (<paramref name="laid"/> = chỗ lưới đặt). Người dùng vừa dời / sửa / phóng nó → để nguyên; đã sửa từ trước → đi theo đầu trục, giữ hình đó; chưa ai sửa → theo lưới.
        /// Lưới thôi cần (giãn ra) → bỏ, trừ khi nó là hình của người dùng và vẫn nối tới bóng. Chưa có → chỉ vẽ khi bóng nằm đúng chỗ bị đẩy ra. Trả null = không có.
        /// </summary>
        private Polyline? SettleLeader(Pass pass, ObjectId known, GridBubblePose laid, BlockReference? bubble)
        {
            bool Reaches(IReadOnlyList<BulgePoint> shape)
            {
                GridBubblePose at = GridAxisReader.PoseOf(bubble!);
                return GridLeaders.Reaches(shape, laid.Tip, at.Center, GridBubble.Reach(IsBubbleBlock(bubble!.BlockTableRecord) ? at.Scale : laid.Scale)); // block của người dùng: cỡ tùy họ
            }

            if (!((known.IsNull ? null : known.IsErased ? Unerase(known, pass.Space.ObjectId) : _tr.GetObject(known, OpenMode.ForWrite, false, true)) is Polyline leader))
            {
                if (bubble is null || !(laid.Leader is Segment2 fresh) || !Reaches(Straight(fresh)))
                {
                    return null;
                }

                leader = EntityFactory.CreateCurvePolyline(Curve2.Line(fresh));
                Add(pass.Space, leader, pass.AxisLayer, pass.LinetypeScale);
                return leader;
            }

            GridLeaderMark? mark = GridAxisCarrier.ReadLeader(leader);
            bool edited = mark?.EditedSince(leader) == true;
            List<BulgePoint> now = GridAxisCarrier.Read(leader, out _);
            if (mark?.Laid is null ? now[0].Point.DistanceTo(laid.Tip) <= 1 && bubble != null && Reaches(now) : edited || !mark.IsLaid(leader)) // bản vẽ trước 25/12 không ghi chỗ lưới đặt
            {
                if (!edited && mark?.Laid is GridBubblePose before && before.To(laid) is PlanarMap move && !move.IsIdentity(1e-4))
                {
                    leader.TransformBy(move.ToMatrix3d());
                }

                if (laid.Leader != null || bubble is null || Reaches(GridAxisCarrier.Read(leader, out _)))
                {
                    return leader;
                }
            }
            else if (laid.Leader is Segment2 place)
            {
                GridAxisCarrier.Write(leader, Straight(place), false);
                return leader;
            }

            EraseLeader(leader); // bóng về sát đầu trục
            return null;
        }

        private static BulgePoint[] Straight(Segment2 segment) => new[] { new BulgePoint(segment.Start, 0), new BulgePoint(segment.End, 0) };

        /// <summary>Đưa lại đúng đối tượng tool đã tự xóa (OOPS / dán lại trục, bật lại bóng); không có → null.</summary>
        private Entity? Revive(string bimId, ObjectId spaceId)
        {
            ObjectId id = EditSync.Removed(_db, bimId);
            return id.IsNull ? null : Unerase(id, spaceId);
        }

        private Entity? Unerase(ObjectId id, ObjectId spaceId)
        {
            try
            {
                if (!(_tr.GetObject(id, OpenMode.ForRead, true, true) is Entity entity) || entity.OwnerId != spaceId)
                {
                    return null; // block nhóm đã đóng / mở lại: vẽ mới trong không gian hiện tại
                }

                entity = (Entity)_tr.GetObject(id, OpenMode.ForWrite, true, true);
                entity.Erase(false);
                return entity;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // đối tượng không còn trong bản vẽ → vẽ mới
            }
        }
    }
}
