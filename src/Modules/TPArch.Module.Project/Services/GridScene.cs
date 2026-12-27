using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mọi thứ của lưới trục trong Model — neo, nét, bóng, đường gãy — đọc MỘT lần cho cả lượt đồng bộ (AGENTS mục 33). Mỗi món kèm vân tay lúc tool ghi: vân tay mang handle khác = bản chép,
    /// bản lật bỏ gốc, bản dán.
    /// </summary>
    internal sealed class GridScene
    {
        private readonly Transaction _tr;
        private readonly Database _db;

        /// <summary>Handle nét → nét; nét bị cắt: handle của mọi khúc → cùng một nét.</summary>
        private readonly Dictionary<long, SceneLine> _lines = new Dictionary<long, SceneLine>();

        /// <summary>Nét nằm trong block nhóm Hệ trục đang đóng.</summary>
        private readonly Dictionary<long, SceneLine> _inside = new Dictionary<long, SceneLine>();
        private readonly List<Polyline> _loose = new List<Polyline>();
        private readonly Dictionary<ObjectId, SceneBubble> _bubbles = new Dictionary<ObjectId, SceneBubble>();

        private GridScene(Transaction tr, Database db)
        {
            _tr = tr;
            _db = db;
        }

        public List<SceneAnchor> Anchors { get; } = new List<SceneAnchor>();

        public IEnumerable<SceneLine> Lines => _lines.Where(l => l.Value.Handle == l.Key).Select(l => l.Value);

        /// <summary>Khúc vừa cắt ra từ một nét trục rồi bị dời đi chỗ khác trong cùng lượt: không còn nằm trên nét nào.</summary>
        public List<Polyline> Strays { get; } = new List<Polyline>();

        public IEnumerable<SceneBubble> Bubbles => _bubbles.Values;

        public List<SceneLeader> Leaders { get; } = new List<SceneLeader>();

        public static GridScene Read(Transaction tr, Database db)
        {
            var scene = new GridScene(tr, db);
            RXClass blockClass = RXObject.GetClass(typeof(BlockReference)), lineClass = RXObject.GetClass(typeof(Polyline));
            foreach (ObjectId id in (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead))
            {
                if (id.IsErased)
                {
                    continue;
                }

                if (id.ObjectClass.IsDerivedFrom(lineClass))
                {
                    var line = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                    if (GridAxisCarrier.ReadLeader(line) is GridLeaderMark mark)
                    {
                        scene.Leaders.Add(new SceneLeader(line, mark));
                    }
                    else if (GridAxisCarrier.Is(line))
                    {
                        if (GridAxisReader.TryRead(tr, line) is GridAxisRef data)
                        {
                            scene._lines[id.Handle.Value] = new SceneLine(line, data, Fingerprints.Read(tr, line));
                        }
                        else
                        {
                            scene._loose.Add(line);
                        }
                    }
                }
                else if (id.ObjectClass.IsDerivedFrom(blockClass) && tr.GetObject(id, OpenMode.ForRead) is BlockReference block && !block.ExtensionDictionary.IsNull)
                {
                    if (GridAxisReader.TryReadBubble(tr, block) is GridBubbleRef bubble)
                    {
                        scene._bubbles[id] = new SceneBubble(tr, block, bubble, Fingerprints.Read(tr, block));
                    }
                    else if (GridAxisReader.TryRead(tr, block) is GridAxisRef legacy) // block trục cũ (ADR-0012)
                    {
                        scene._lines[id.Handle.Value] = new SceneLine(block, legacy, Fingerprints.Read(tr, block));
                    }
                }
            }

            foreach ((ObjectId id, PlacedGrid moved) in GridReader.InModel(tr, db))
            {
                scene.Add((BlockReference)tr.GetObject(id, OpenMode.ForRead), moved);
            }

            scene.JoinPieces();
            return scene;
        }

        // ---------------------------------------------------------------- nét bị cắt thành nhiều khúc

        /// <summary>
        /// Gom các khúc của cùng một nét trục bị cắt (BREAK, TRIM khoét giữa). AutoCAD để lại nét cũ bị ngắn đi + khúc mới chỉ còn dấu, mất dữ liệu → khúc mới nhận về nét nó được cắt ra.
        /// </summary>
        private void JoinPieces()
        {
            var cuts = new Dictionary<SceneLine, List<Polyline>>();
            foreach (Polyline piece in _loose)
            {
                if (CutFrom(piece, _lines.Values) is SceneLine source)
                {
                    if (!cuts.TryGetValue(source, out List<Polyline>? list))
                    {
                        cuts[source] = list = new List<Polyline>();
                    }

                    list.Add(piece);
                }
                else if (GridAxisCarrier.SourceOf(piece) != 0)
                {
                    Strays.Add(piece);
                }
            }

            var held = new HashSet<long>(Anchors.SelectMany(a => a.Refs.Values));
            foreach (List<SceneLine> axis in _lines.Values.Where(l => l.Own.Drawn != null && l.Own.Now != null).GroupBy(l => (l.Data.Grid, l.Data.Axis)).Select(g => g.OrderBy(l => l.Handle).ToList()).ToList())
            {
                if (axis.All(l => l.Data.Pieces is null && !cuts.ContainsKey(l)))
                {
                    continue;
                }

                // Nét gốc: khúc neo đang giữ (đã xóa → khúc còn lại) + các khúc ghi trong dữ liệu của nhau.
                List<SceneLine> own = axis.Where(l => l.IsOriginal).ToList();
                SceneLine? main = own.FirstOrDefault(l => held.Contains(l.Handle)) ?? own.FirstOrDefault(l => l.Stamp?.Kind == BimKinds.GridAxis) ?? own.FirstOrDefault();
                if (main != null)
                {
                    own.RemoveAll(l => l != main && !main.Lists(l.Handle) && !l.Lists(main.Handle));
                    foreach (SceneLine lost in axis.Where(l => !l.IsOriginal && main.Lists(l.Stamp!.Handle) && Live(l.Stamp.Handle) is null).GroupBy(l => l.Stamp!.Handle).Select(g => g.First()).ToList())
                    {
                        own.Add(lost); // MIRROR bỏ gốc / cắt dán riêng một khúc: khúc mới thay đúng khúc cũ
                    }

                    Join(main, own, cuts, true);
                }

                // Bản chép: các khúc chép cùng một phép là một nét.
                List<SceneLine> copies = axis.Except(own).Where(l => !l.IsOriginal).OrderBy(l => l.Stamp!.Kind == BimKinds.GridAxis ? 0 : 1).ToList();
                while (copies.Count > 0)
                {
                    SceneLine head = copies[0];
                    copies.RemoveAt(0);
                    List<SceneLine> together = Together(head, copies);
                    copies.RemoveAll(together.Contains);
                    Join(head, together.Append(head).ToList(), cuts, false);
                }
            }
        }

        /// <summary>Nét mà khúc này vừa được cắt ra: nằm ngay trên hình đã ghi của nét. Dấu của bản vẽ cũ không ghi nét gốc → dò theo chỗ nằm.</summary>
        private static SceneLine? CutFrom(Polyline piece, IEnumerable<SceneLine> lines)
        {
            long source = GridAxisCarrier.SourceOf(piece);
            List<BulgePoint> shape = GridAxisCarrier.Read(piece, out bool closed);
            return lines.FirstOrDefault(l => (source == 0 || l.Handle == source) && l.Entity is Polyline && l.Own.Changed
                && GridAxisPieces.On(l.Own.Drawn ?? new List<BulgePoint>(), l.Own.DrawnClosed, shape, closed));
        }

        /// <summary>Các khúc chép cùng một phép dời / xoay / lật với <paramref name="head"/>, mỗi khúc gốc một bản.</summary>
        private static List<SceneLine> Together(SceneLine head, List<SceneLine> copies)
        {
            var best = new List<SceneLine>();
            foreach (PlanarMap map in PlanarMap.Candidates(Pairs(head), GridAxisLine.Tolerance))
            {
                List<SceneLine> found = copies.Where(c => c.Stamp!.Handle != head.Stamp!.Handle && head.Lists(c.Stamp.Handle) && map.Matches(Pairs(c), GridAxisLine.Tolerance))
                    .GroupBy(c => c.Stamp!.Handle).Select(g => g.First()).ToList();
                best = found.Count > best.Count ? found : best;
            }

            return best;
        }

        private static IReadOnlyList<(Vector2 From, Vector2 To)> Pairs(SceneLine line) =>
            line.Own.Drawn is null || line.Own.Now is null ? new List<(Vector2, Vector2)>()
                : GridAxisLine.Read(line.Own.Drawn, line.Own.DrawnClosed, line.Own.Now, line.Own.NowClosed)?.Pairs ?? new List<(Vector2, Vector2)>();

        /// <param name="held">Nét gốc: khúc ghi trong dữ liệu mà không còn = người dùng vừa xóa; bản chép: chỉ là không chép khúc đó.</param>
        private void Join(SceneLine main, List<SceneLine> members, Dictionary<SceneLine, List<Polyline>> cuts, bool held, Dictionary<long, SceneLine>? into = null)
        {
            List<long> order = main.Data.Pieces ?? new List<long> { main.SourceHandle };
            var pieces = new List<(double Spot, ScenePiece Piece)>();
            foreach (SceneLine line in members)
            {
                int index = order.IndexOf(line.SourceHandle);
                double spot = index >= 0 ? index : order.IndexOf(main.SourceHandle) + Beside(GridAxisPieces.Along(main.Own.Drawn!, main.Own.DrawnClosed, line.Own.Now!), main.Own.Drawn!.Count - 1);
                pieces.Add((spot, new ScenePiece(line.Id, index >= 0 ? line.Own : new GridAxisPiece(null, false, line.Own.Now, line.Own.NowClosed)))); // khúc vừa OOPS lại: lưới chưa biết
                foreach (Polyline cut in cuts.TryGetValue(line, out List<Polyline>? list) ? list : new List<Polyline>())
                {
                    List<BulgePoint> now = GridAxisCarrier.Read(cut, out bool closed);
                    double at = GridAxisPieces.Along(line.Own.Drawn!, line.Own.DrawnClosed, now) - GridAxisPieces.Along(line.Own.Drawn!, line.Own.DrawnClosed, line.Own.Now!);
                    pieces.Add((spot + (at / (4 * line.Own.Drawn!.Count)), new ScenePiece(cut.ObjectId, new GridAxisPiece(null, false, now, closed))));
                }
            }

            bool erased = EditSync.IsErase(EditSync.LastCommand(_db));
            for (int i = 0; held && i < order.Count; i++)
            {
                if (members.All(m => m.SourceHandle != order[i]) && Dead(order[i]) is Polyline gone)
                {
                    List<BulgePoint> last = GridAxisCarrier.Read(gone, out bool closed);
                    pieces.Add((i, new ScenePiece(gone.ObjectId, new GridAxisPiece(last, closed, erased ? null : last, closed)))); // EXPLODE / JOIN: hình còn đó → trục giữ nguyên
                }
            }

            main.Pieces.AddRange(pieces.OrderBy(p => p.Spot).Select(p => p.Piece));
            foreach (ScenePiece piece in main.Pieces.Where(p => p.Alive))
            {
                (into ?? _lines)[piece.Handle] = main;
            }
        }

        /// <summary>Chỗ dọc nét (trong nét: 0 … số đoạn) → độ lệch so với thứ tự của nét đó: trước nét &lt; 0 &lt; sau nét, chưa chạm khúc kế.</summary>
        private static double Beside(double along, int segments)
        {
            double off = along - (segments / 2.0);
            return off / (1 + System.Math.Abs(off));
        }

        private Polyline? Dead(long handle)
        {
            if (handle == 0 || !_db.TryGetObjectId(new Handle(handle), out ObjectId id) || !id.IsErased)
            {
                return null;
            }

            try
            {
                return _tr.GetObject(id, OpenMode.ForRead, true) as Polyline;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null; // đã dọn hẳn khỏi bản vẽ
            }
        }

        /// <summary>Thêm một neo (vd. neo vừa được đưa lại sau OOPS); thiếu vân tay / dữ liệu → bỏ qua.</summary>
        public void Add(BlockReference anchor, PlacedGrid? moved = null)
        {
            if (Fingerprints.Read(_tr, anchor) is BimFingerprint stamp && (moved ?? GridReader.TryRead(_tr, anchor)) is PlacedGrid now)
            {
                Anchors.Add(new SceneAnchor(anchor, stamp, GridReader.TryReadStored(_tr, anchor) ?? now, now));
            }
        }

        /// <summary>Nét trục theo handle, kể cả nét nằm trong block nhóm Hệ trục đang đóng; đã xóa / không phải nét trục → null.</summary>
        public SceneLine? Line(long handle)
        {
            if (_lines.TryGetValue(handle, out SceneLine? line) || _inside.TryGetValue(handle, out line))
            {
                return line;
            }

            return Live(handle) is Entity entity && GridAxisReader.TryRead(_tr, entity) is GridAxisRef data ? InBlock(new SceneLine(entity, data, Fingerprints.Read(_tr, entity))) : null;
        }

        /// <summary>Nét nằm trong block nhóm: tìm các khúc của nó ngay trong block đó.</summary>
        private SceneLine InBlock(SceneLine line)
        {
            _inside[line.Handle] = line;
            if (!(line.Entity is Polyline))
            {
                return line;
            }

            var cuts = new Dictionary<SceneLine, List<Polyline>>();
            var space = (BlockTableRecord)_tr.GetObject(line.Entity.OwnerId, OpenMode.ForRead);
            var members = new List<SceneLine> { line };
            foreach (ObjectId id in space.Cast<ObjectId>().Where(i => !i.IsErased && i != line.Id && i.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(Polyline)))))
            {
                var piece = (Polyline)_tr.GetObject(id, OpenMode.ForRead);
                if (!GridAxisCarrier.Is(piece))
                {
                    continue;
                }

                if (GridAxisReader.TryRead(_tr, piece) is GridAxisRef data)
                {
                    if (line.Lists(id.Handle.Value) && data.Grid == line.Data.Grid && data.Axis == line.Data.Axis)
                    {
                        members.Add(new SceneLine(piece, data, Fingerprints.Read(_tr, piece)));
                    }
                }
                else if (CutFrom(piece, members) is SceneLine source)
                {
                    cuts[source] = (cuts.TryGetValue(source, out List<Polyline>? list) ? list : new List<Polyline>()).Append(piece).ToList();
                }
            }

            if (line.Data.Pieces != null || cuts.Count > 0)
            {
                Join(line, members, cuts, true, _inside);
            }

            return line;
        }

        public SceneBubble? Bubble(ObjectId id)
        {
            if (_bubbles.TryGetValue(id, out SceneBubble? bubble))
            {
                return bubble;
            }

            return !id.IsNull && !id.IsErased && _tr.GetObject(id, OpenMode.ForRead) is BlockReference block && GridAxisReader.TryReadBubble(_tr, block) is GridBubbleRef data
                ? new SceneBubble(_tr, block, data, Fingerprints.Read(_tr, block))
                : null;
        }

        /// <summary>Bản chép: nét gốc (handle trong vân tay) còn trên bản vẽ. Gốc đã mất (MIRROR bỏ gốc, cắt rồi dán) → món này thay chỗ gốc.</summary>
        public bool IsCopy(SceneLine line) =>
            line.Stamp != null && line.Stamp.Handle != line.Handle && Line(line.Stamp.Handle) is SceneLine source && source.Data.Grid == line.Data.Grid && source.Data.Axis == line.Data.Axis;

        public bool IsCopy(SceneBubble bubble) =>
            bubble.Stamp != null && bubble.Stamp.Handle != bubble.Handle && Live(bubble.Stamp.Handle) is BlockReference source
            && GridAxisReader.TryReadBubble(_tr, source) is GridBubbleRef data && data.Grid == bubble.Data.Grid && data.Axis == bubble.Data.Axis;

        private Entity? Live(long handle) =>
            handle != 0 && _db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased ? _tr.GetObject(id, OpenMode.ForRead) as Entity : null;
    }

    /// <summary>Neo của một chỗ đặt lưới.</summary>
    internal sealed class SceneAnchor
    {
        public SceneAnchor(BlockReference block, BimFingerprint stamp, PlacedGrid placed, PlacedGrid moved)
        {
            Id = block.ObjectId;
            Handle = block.Handle.Value;
            Space = block.OwnerId;
            At = new Vector2(block.Position.X, block.Position.Y);
            Stamp = stamp;
            Placed = placed;
            Moved = moved;
        }

        public ObjectId Id { get; }

        public long Handle { get; }

        public ObjectId Space { get; }

        /// <summary>Chỗ neo đang nằm.</summary>
        public Vector2 At { get; }

        public BimFingerprint Stamp { get; }

        /// <summary>Chỗ đặt lúc TOOL GHI (nét trục đóng dấu theo chỗ này).</summary>
        public PlacedGrid Placed { get; }

        /// <summary>Chỗ đặt nếu tính cả độ dời của riêng neo.</summary>
        public PlacedGrid Moved { get; }

        public IReadOnlyDictionary<string, long> Refs => Placed.AxisRefs ?? new Dictionary<string, long>();

        public bool IsOriginal => Stamp.Handle == Handle;

        /// <summary>Chỗ tool đặt neo lần gần nhất.</summary>
        public Vector2 Home => Placed.AnchorPose is { Count: >= 2 } pose ? new Vector2(pose[0], pose[1]) : new Vector2(0, 0);

        /// <summary>Điểm đi theo neo (để đoán nét dán nào thuộc về neo này).</summary>
        public Vector2 Carry(Vector2 point) => Moved.ToWorld(Placed.ToLocal(point));
    }

    /// <summary>Nét của một trục (Polyline; bản vẽ cũ: block trục).</summary>
    internal sealed class SceneLine
    {
        public SceneLine(Entity entity, GridAxisRef data, BimFingerprint? stamp)
        {
            Entity = entity;
            Data = data;
            Stamp = stamp;
            bool closed = false;
            Own = new GridAxisPiece(GridAxisPolyline.Unpack(data.Shape), data.Closed, entity is Polyline line ? GridAxisCarrier.Read(line, out closed) : null, closed);
        }

        public Entity Entity { get; }

        public GridAxisRef Data { get; }

        public BimFingerprint? Stamp { get; }

        public ObjectId Id => Entity.ObjectId;

        public long Handle => Entity.Handle.Value;

        public bool IsOriginal => Stamp is null || Stamp.Handle == Handle;

        /// <summary>Handle lúc tool ghi (bản chép: của nét gốc).</summary>
        public long SourceHandle => Stamp?.Handle ?? Handle;

        /// <summary>Riêng nét này: hình đã ghi → hình đang có; block trục cũ → trống.</summary>
        public GridAxisPiece Own { get; }

        /// <summary>Nét bị cắt: mọi khúc theo thứ tự dọc nét, có cả nét này; nét liền: trống.</summary>
        public List<ScenePiece> Pieces { get; } = new List<ScenePiece>();

        /// <summary>Vừa bị cắt, dời, kéo, xóa bớt khúc; hoặc là bản chép, bản dán.</summary>
        public bool Edited => !IsOriginal || (Pieces.Count > 0 ? Pieces.Any(p => p.Edited) : Entity is Polyline && Own.Changed);

        /// <summary>Dữ liệu trên nét ghi khúc này là của nó.</summary>
        public bool Lists(long handle) => Data.Pieces?.Contains(handle) == true;

        /// <summary>Cả nét (qua mọi khúc) so với hình đã ghi; block trục cũ / thiếu dữ liệu → null.</summary>
        public GridAxisLine? Read()
        {
            if (!(Entity is Polyline))
            {
                return null;
            }

            Curve2? tool = Data.Hand ? null : GridAxisPolyline.CurveOf(GridAxisPolyline.Unpack(Data.Tool));
            return GridAxisPieces.Read(Pieces.Count > 0 ? Pieces.Select(p => p.Shape).ToList() : new List<GridAxisPiece> { Own }, tool != null && CurveBulges.IsFullCircle(tool) ? tool : null);
        }

        /// <summary>Đồ của trục kèm mọi khúc của nét.</summary>
        public GridAxisParts With(GridAxisParts parts)
        {
            parts.Pieces.Clear();
            parts.Pieces.AddRange(Pieces.Where(p => p.Alive).Select(p => p.Id));
            return parts;
        }

        /// <summary>Đầu nét lúc tool ghi / đang có (để đo nét dán nằm lệch bao xa).</summary>
        public (Vector2 Drawn, Vector2 Now)? Start
        {
            get
            {
                GridAxisPiece head = Pieces.Count > 0 ? Pieces[0].Shape : Own;
                return head.Drawn != null && head.Now != null ? (head.Drawn[0].Point, head.Now[0].Point) : ((Vector2, Vector2)?)null;
            }
        }
    }

    /// <summary>Một khúc của nét trục bị cắt.</summary>
    internal sealed class ScenePiece
    {
        public ScenePiece(ObjectId id, GridAxisPiece shape)
        {
            Id = id;
            Shape = shape;
        }

        public ObjectId Id { get; }

        public long Handle => Id.Handle.Value;

        public GridAxisPiece Shape { get; }

        public bool Alive => !Id.IsErased;

        public bool Edited => !Alive || Shape.Changed;
    }

    /// <summary>Một bóng tên trục.</summary>
    internal sealed class SceneBubble
    {
        public SceneBubble(Transaction tr, BlockReference block, GridBubbleRef data, BimFingerprint? stamp)
        {
            Block = block;
            Data = data;
            Stamp = stamp;
            Text = ToolBlocks.LiveAttributes(tr, block).FirstOrDefault(a => string.Equals(a.Tag, GridAxisObjects.NameTag, System.StringComparison.OrdinalIgnoreCase))?.TextString;
        }

        public BlockReference Block { get; }

        public GridBubbleRef Data { get; }

        public BimFingerprint? Stamp { get; }

        public ObjectId Id => Block.ObjectId;

        public long Handle => Block.Handle.Value;

        /// <summary>Chữ đang ghi ở bóng; null = bóng không còn chữ.</summary>
        public string? Text { get; }

        /// <summary>Chữ người dùng vừa gõ (khác chữ lúc tool ghi); chưa gõ gì → null.</summary>
        public string? Typed => Text != null && Stamp != null && Stamp.Attributes.TryGetValue(GridAxisObjects.NameTag, out string? was) && was != Text ? Text : null;

        /// <summary>Đã dời / xoay / phóng / lật, hoặc là bản chép, bản dán.</summary>
        public bool Moved => Stamp != null && GridAxisReader.Moved(Stamp, Block);

        public bool IsOriginal => Stamp is null || Stamp.Handle == Handle;

        /// <summary>Tâm bóng lúc tool ghi (bản chép: tâm của bóng gốc) → tâm hiện tại.</summary>
        public (Vector2 From, Vector2 To) Shift
        {
            get
            {
                var now = new Vector2(Block.Position.X, Block.Position.Y);
                return (Stamp is null ? now : new Vector2(Stamp.X, Stamp.Y), now);
            }
        }
    }

    /// <summary>Đường gãy nối đầu trục với bóng bị đẩy ra xa.</summary>
    internal sealed class SceneLeader
    {
        public SceneLeader(Polyline line, GridLeaderMark mark)
        {
            Line = line;
            Mark = mark;
        }

        public Polyline Line { get; }

        public GridLeaderMark Mark { get; }

        public ObjectId Id => Line.ObjectId;

        public Vector2 Start => new Vector2(Line.StartPoint.X, Line.StartPoint.Y);

        /// <summary>Người dùng vừa dời / sửa chính đường gãy tool vẽ.</summary>
        public bool Edited => Mark.Original && Mark.EditedSince(Line);
    }
}
