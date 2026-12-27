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
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>Hiện trạng một chỗ đặt lưới (neo) sau khi người dùng sửa — đầu vào cho <see cref="GridAxisSync"/> và cho lần vẽ lại.</summary>
    internal sealed class AxisObservationSet
    {
        public AxisObservationSet(ObjectId anchor, PlacedGrid placed, string grid = "")
        {
            Anchor = anchor;
            Placed = placed;
            Grid = grid;
        }

        public ObjectId Anchor { get; }

        /// <summary>Chỗ đặt LÚC TOOL GHI (nét đóng dấu theo chỗ này) — không gộp độ dời của neo: Ctrl+A → MOVE dời cả neo lẫn trục, gộp vào là dời hai lần (ảnh thử 26/11).</summary>
        public PlacedGrid Placed { get; }

        /// <summary>Mã BIM của chỗ đặt.</summary>
        public string Grid { get; }

        public Dictionary<string, AxisObservation> Axes { get; } = new Dictionary<string, AxisObservation>(StringComparer.Ordinal);

        /// <summary>Nét + bóng + đường gãy đang có của từng trục (mã trục).</summary>
        public Dictionary<string, GridAxisParts> Parts { get; } = new Dictionary<string, GridAxisParts>(StringComparer.Ordinal);

        /// <summary>Nét chép / nét lấy lại (handle) → đồ đi cùng nó.</summary>
        public Dictionary<long, GridAxisParts> Extra { get; } = new Dictionary<long, GridAxisParts>();

        /// <summary>Trục đã xóa nay có lại nét (OOPS, dán).</summary>
        public List<RestoredAxis> Restored { get; } = new List<RestoredAxis>();

        /// <summary>Neo chép kèm khi chép cả lưới.</summary>
        public List<(ObjectId Id, Vector2 At)> AnchorCopies { get; } = new List<(ObjectId Id, Vector2 At)>();

        /// <summary>Chỗ neo gốc đứng lúc tool ghi.</summary>
        public Vector2 AnchorHome { get; set; }

        /// <summary>Neo này thay một neo đã mất (MIRROR bỏ gốc, cắt rồi dán): handle neo cũ mà khung mặt bằng, bộ dim… đang trỏ tới; 0 = neo cũ còn nguyên.</summary>
        public long OldAnchor { get; set; }

        /// <summary>Neo dán từ bản vẽ khác.</summary>
        public bool Pasted { get; set; }

        /// <summary>Bóng / đường gãy không còn thuộc trục nào (chép riêng bóng, EXPLODE nét): để nguyên trên bản vẽ, làm đồ thường.</summary>
        public List<ObjectId> Plain { get; } = new List<ObjectId>();

        public AxisObservation For(string axisId)
        {
            if (!Axes.TryGetValue(axisId, out AxisObservation? o))
            {
                Axes[axisId] = o = new AxisObservation(axisId);
            }

            return o;
        }
    }

    /// <summary>Lưới trước / sau lần gần nhất mỗi trục bị xóa — OOPS, cắt rồi dán đưa nét trở lại thì trục về đúng như cũ. Một sổ cho mỗi bản vẽ đang mở.</summary>
    internal sealed class GridRemovals
    {
        private readonly Dictionary<string, (GridSystem Before, GridSystem After)> _axes = new Dictionary<string, (GridSystem, GridSystem)>(StringComparer.Ordinal);

        /// <param name="owner">Mã chỗ đặt của lưới Riêng; lưới chung = rỗng.</param>
        public void Note(string owner, GridSystem before, GridSystem after)
        {
            GridSystem was = before.Clone(), now = after.Clone(); // các trục xóa cùng lượt dùng chung một bản: lấy lại cùng lượt thì về một lần
            foreach (GridAxisDef axis in was.Axes.Where(a => now.FindAxis(a.Id) is null))
            {
                _axes[owner + "/" + axis.Id] = (was, now);
            }
        }

        public (GridSystem Before, GridSystem After)? Find(string owner, string axisId) =>
            _axes.TryGetValue(owner + "/" + axisId, out (GridSystem, GridSystem) found) ? found : ((GridSystem, GridSystem)?)null;
    }

    /// <summary>
    /// Đọc một chỗ đặt lưới trên bản vẽ: trục nào vừa dời / lật / phóng / xóa / chép / dán / OOPS, bóng nào đi với nét nào. Thứ đang thấy trên màn hình là đúng: món nào không nhận ra được thì
    /// để làm đồ thường, không món nào bị xóa hay kéo về (AGENTS mục 29, 37). Gọi trong transaction GHI (có khi phải đưa lại neo tool đã tự xóa).
    /// </summary>
    internal sealed class GridAxisObserver
    {
        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly GridScene _scene;
        private readonly ICollection<long>? _scope;
        private readonly SceneAnchor _anchor;
        private readonly List<SceneAnchor> _copies;
        private readonly AxisObservationSet _set;
        private readonly HashSet<ObjectId> _taken = new HashSet<ObjectId>();

        /// <summary>Nét biến mất vì EXPLODE / JOIN / BLOCK…, không phải bị xóa.</summary>
        private readonly HashSet<string> _broken = new HashSet<string>(StringComparer.Ordinal);
        private GridLayoutResult? _layout;
        private bool _touched;

        private GridAxisObserver(Transaction tr, Database db, GridScene scene, List<SceneAnchor> anchors, ICollection<long>? scope)
        {
            _tr = tr;
            _db = db;
            _scene = scene;
            _scope = scope;
            _anchor = anchors.FirstOrDefault(a => a.IsOriginal) ?? anchors[0];
            _copies = anchors.Where(a => a != _anchor && !a.IsOriginal).ToList();
            _set = new AxisObservationSet(_anchor.Id, _anchor.Placed, _anchor.Stamp.BimId) { AnchorHome = _anchor.Home };
        }

        /// <summary>Các chỗ đặt lưới có sửa trong phạm vi (null = cả bản vẽ).</summary>
        public static List<AxisObservationSet> Observe(Transaction tr, Database db, ICollection<long>? scope)
        {
            GridScene scene = GridScene.Read(tr, db);
            var renderer = new GridRenderer(tr, db, new ProjectSettings());
            ObjectId model = SymbolUtilityServices.GetBlockModelSpaceId(db);
            foreach (string grid in scene.Lines.Select(l => l.Data.Grid).Distinct().Where(g => scene.Anchors.All(a => a.Stamp.BimId != g)).ToList())
            {
                if (renderer.ReviveAnchor(grid, model) is BlockReference back)
                {
                    scene.Add(back); // người dùng đã xóa hết trục (tool bỏ neo theo), nay trục có lại
                }
            }

            var result = new List<AxisObservationSet>();
            foreach (IGrouping<string, SceneAnchor> group in scene.Anchors.GroupBy(a => a.Stamp.BimId))
            {
                if (new GridAxisObserver(tr, db, scene, group.ToList(), scope).Read() is AxisObservationSet set)
                {
                    result.Add(set);
                }
            }

            return result;
        }

        private AxisObservationSet? Read()
        {
            if (_anchor.Refs.Count == 0)
            {
                return null; // bản vẽ trước ADR-0012: nét còn nằm trong neo (GridSync)
            }

            if (!_anchor.IsOriginal)
            {
                _set.OldAnchor = _anchor.Stamp.Handle;
                _set.Pasted = !WasHere(_anchor.Stamp.Handle);
                Touch(_anchor.Handle);
            }

            HoldLines();
            HoldBubbles();
            ReadNewLines();
            LeaveTheRest();
            ReadNames();
            foreach (SceneLeader leader in _scene.Leaders.Where(l => l.Mark.Grid == _set.Grid && l.Edited))
            {
                Touch(leader.Line.Handle.Value); // lưới không đổi, chỉ ghi nhớ hình mới của đường gãy
            }

            return _touched ? _set : null;
        }

        // ---------------------------------------------------------------- trục đang có

        private void HoldLines()
        {
            foreach (KeyValuePair<string, long> entry in _anchor.Refs)
            {
                AxisObservation o = _set.For(entry.Key);
                SceneLine? line = _scene.Line(entry.Value);
                if (line is null || line.Data.Grid != _set.Grid || line.Data.Axis != entry.Key)
                {
                    line = Replacement(entry.Key);
                }

                if (line is null)
                {
                    o.Erased = true;
                    Touch(entry.Value);
                    if (_scope != null && _scope.Contains(entry.Value) && !EditSync.IsErase(EditSync.LastCommand(_db)))
                    {
                        _broken.Add(entry.Key);
                    }

                    continue;
                }

                Describe(o, line);
                GridAxisParts parts = line.With(GridAxisReader.PartsOf(_tr, line.Entity, line.Data));
                Take(line.Id, parts);
                _set.Parts[entry.Key] = parts;
                if (line.Stamp?.Handle != line.Handle)
                {
                    TakeLeaders(parts, line);
                }

                foreach (SceneLeader leader in _scene.Leaders.Where(l => l.Mark.Original && l.Mark.Grid == _set.Grid && l.Mark.Axis == entry.Key && !_taken.Contains(l.Id)
                    && !parts.Leaders.ContainsKey(l.Mark.End)).ToList())
                {
                    Give(parts, leader); // đường gãy đã xóa nay OOPS đưa lại
                }

                foreach (KeyValuePair<string, long> bubble in line.Data.Bubbles.Where(b => b.Value != 0 && !parts.Bubbles.ContainsKey(GridBubble.Normalize(b.Key))))
                {
                    // Bóng mất: người dùng vừa xóa, hoặc tool đã xóa theo trục mà nay trục có lại (OOPS cả lưới).
                    bool lost = !EditSync.Removed(_db, GridBubble.BimId(GridAxisObjects.BimId(_set.Grid, entry.Key), bubble.Key)).IsNull;
                    Touch(lost ? line.Handle : bubble.Value);
                }
            }
        }

        /// <summary>Nét gốc đã mất mà có nét khác mang đúng dữ liệu của trục (MIRROR bỏ gốc, cắt rồi dán): vẫn là trục đó. Nhiều nét → nét hợp với chỗ neo đang đứng nhất.</summary>
        private SceneLine? Replacement(string axisId) =>
            _scene.Lines.Where(l => !_taken.Contains(l.Id) && l.Data.Grid == _set.Grid && l.Data.Axis == axisId && !_scene.IsCopy(l))
                .OrderBy(l => l.Start is (Vector2 drawn, Vector2 now) ? _anchor.Carry(drawn).DistanceTo(now) : 0).ThenBy(l => l.Handle).FirstOrDefault();

        private void Describe(AxisObservation o, SceneLine line)
        {
            GridAxisLine? read = Reading(line, out Func<Vector2, Vector2>? moved);
            if (moved is null)
            {
                o.Line = read;
                o.Hand = line.Data.Hand;
            }
            else if (read?.Changed == true)
            {
                o.Moved = moved;
            }

            if (read?.Changed == true || line.Stamp?.Handle != line.Handle)
            {
                Touch(line.Handle);
            }

            foreach (ScenePiece piece in line.Pieces.Where(p => p.Edited))
            {
                Touch(piece.Handle); // chỉ chỗ cắt đổi: lưới không đổi, vẫn phải ghi lại các khúc
            }
        }

        /// <summary>Nét so với lúc tool ghi; block trục cũ (ADR-0012) → suy từ tư thế block (<paramref name="moved"/>).</summary>
        private GridAxisLine? Reading(SceneLine line, out Func<Vector2, Vector2>? moved)
        {
            moved = null;
            if (!(line.Entity is BlockReference block))
            {
                return line.Read();
            }

            _layout ??= _set.Placed.Layout();
            if (line.Stamp is null || !(_layout.Axis(line.Data.Axis) is LaidOutAxis laid))
            {
                return null;
            }

            moved = BimPose.Map(line.Stamp, Fingerprints.Capture(_tr, block, line.Stamp.BimId, line.Stamp.Kind));
            return GridAxisLine.Of(laid.Curve, moved);
        }

        // ---------------------------------------------------------------- bóng rời

        /// <summary>Bóng mang dữ liệu của trục đang có mà nét chưa giữ: OOPS bóng, bóng lật / dán thay bóng gốc đã mất → lại là bóng của trục.</summary>
        private void HoldBubbles()
        {
            foreach (IGrouping<(string Axis, string End), SceneBubble> role in Loose().Where(b => !_scene.IsCopy(b)).GroupBy(b => (b.Data.Axis, b.Data.End)).ToList())
            {
                if (!_set.Parts.TryGetValue(role.Key.Axis, out GridAxisParts? parts) || parts.Bubbles.ContainsKey(role.Key.End))
                {
                    continue;
                }

                GridAxisLine? read = _scene.Line(parts.Line.Handle.Value) is SceneLine line ? Reading(line, out _) : null;
                Give(parts, role.OrderBy(b => b.IsOriginal ? 0 : 1).ThenBy(b => Off(read, b.Shift)).First());
            }
        }

        private void Give(GridAxisParts parts, SceneBubble bubble)
        {
            parts.Bubbles[bubble.Data.End] = bubble.Id;
            parts.Hidden.Remove(bubble.Data.End);
            _taken.Add(bubble.Id);
            Touch(bubble.Handle);
        }

        // ---------------------------------------------------------------- nét chép, nét lấy lại

        private void ReadNewLines()
        {
            var copies = new List<(SceneLine Line, GridAxisLine? Read, Func<Vector2, Vector2>? Moved)>();
            foreach (SceneLine line in _scene.Lines.Where(l => l.Data.Grid == _set.Grid && !_taken.Contains(l.Id)).OrderBy(l => l.Handle).ToList())
            {
                GridAxisLine? read = Reading(line, out Func<Vector2, Vector2>? moved);
                if (_set.Placed.System.FindAxis(line.Data.Axis) != null)
                {
                    if (read != null)
                    {
                        copies.Add((line, read, moved));
                        GridAxisParts parts = line.With(new GridAxisParts(line.Id));
                        Take(line.Id, parts);
                        _set.Extra[line.Handle] = parts;
                        Touch(line.Handle);
                    }

                    continue;
                }

                Restore(line, read);
            }

            // Bóng, đường gãy chép cùng nét: món nằm đúng chỗ theo phép đã chép nét đó (nhiều bản chép → bản sát nhất).
            foreach ((SceneLine line, GridAxisLine? _, SceneBubble bubble, double _) in copies
                .SelectMany(c => Loose().Where(b => b.Data.Axis == c.Line.Data.Axis).Select(b => (c.Line, c.Read, Bubble: b, Off: Off(c.Read, b.Shift))))
                .Where(m => m.Off <= Math.Max(1, Math.Abs(m.Bubble.Block.ScaleFactors.X) / 2)).OrderBy(m => m.Off).ToList())
            {
                GridAxisParts parts = _set.Extra[line.Handle];
                if (!_taken.Contains(bubble.Id) && !parts.Bubbles.ContainsKey(bubble.Data.End))
                {
                    Give(parts, bubble);
                }
            }

            foreach ((SceneLine line, GridAxisLine? read, Func<Vector2, Vector2>? moved) in copies)
            {
                GridAxisParts parts = _set.Extra[line.Handle];
                TakeLeaders(parts, line);
                string? name = Text(parts, GridAxisObjects.NameTag) ?? Text(parts, GridAxisObjects.EndNameTag);
                _set.For(line.Data.Axis).Copies.Add(moved is null ? new AxisCopy(read!, name, line.Handle) : new AxisCopy(moved, name, line.Handle));
            }

            if (copies.Count > 0)
            {
                _set.AnchorCopies.AddRange(_copies.Select(c => (c.Id, c.At))); // neo chép cùng cả lưới (chép riêng neo → GridSync)
            }
        }

        /// <summary>Trục đã bỏ khỏi lưới nay có lại nét. Không có sổ (bản vẽ khác, đã đóng mở lại) → để yên nét đó.</summary>
        private void Restore(SceneLine line, GridAxisLine? read)
        {
            string axisId = line.Data.Axis;
            if (_set.Restored.Any(r => r.AxisId == axisId) || read is null
                || !(EditSync.Session<GridRemovals>(_db).Find(_set.Placed.Own ? _set.Grid : string.Empty, axisId) is (GridSystem before, GridSystem after)))
            {
                return;
            }

            Curve2? now = read.Now ?? (read.Start.DistanceTo(read.End) > GridAxisLine.Tolerance ? Curve2.Line(read.Start, read.End) : null);
            if (now is null)
            {
                return;
            }

            GridAxisParts parts = line.With(GridAxisReader.PartsOf(_tr, line.Entity, line.Data));
            Take(line.Id, parts);
            TakeLeaders(parts, line);
            foreach (SceneBubble bubble in Loose().Where(b => b.Data.Axis == axisId).OrderBy(b => Off(read, b.Shift)).ToList())
            {
                if (!parts.Bubbles.ContainsKey(bubble.Data.End))
                {
                    Give(parts, bubble);
                }
            }

            _set.Extra[line.Handle] = parts;
            _set.Restored.Add(new RestoredAxis(axisId, now, before, after, line.Handle));
            Touch(line.Handle);
        }

        /// <summary>Đường gãy chép / dán cùng nét.</summary>
        private void TakeLeaders(GridAxisParts parts, SceneLine line)
        {
            if (parts.Leaders.Count > 0 || !(Reading(line, out _) is GridAxisLine read) || !(line.Start is (Vector2 tail, _)))
            {
                return;
            }

            foreach (SceneLeader leader in _scene.Leaders.Where(l => l.Mark.Grid == _set.Grid && l.Mark.Axis == line.Data.Axis && !l.Mark.Original && !_taken.Contains(l.Id)
                && l.Mark.Tail is Vector2 from && Off(read, (from, l.Start)) <= 1).OrderBy(l => l.Mark.Tail!.Value.DistanceTo(tail)).ToList())
            {
                if (!parts.Leaders.ContainsKey(leader.Mark.End))
                {
                    Give(parts, leader);
                }
            }
        }

        private void Give(GridAxisParts parts, SceneLeader leader)
        {
            parts.Leaders[leader.Mark.End] = leader.Id;
            parts.HiddenLeaders.Remove(leader.Mark.End);
            _taken.Add(leader.Id);
            Touch(leader.Line.Handle.Value);
        }

        // ---------------------------------------------------------------- phần còn lại

        /// <summary>
        /// Bóng / đường gãy không đi với trục nào: chép riêng bóng, dán bóng của trục đã bỏ, nét bị EXPLODE / JOIN mà bóng còn → thành đồ thường, ở nguyên trên bản vẽ. Bóng của trục người dùng
        /// vừa XÓA thì xóa theo trục như trước (lúc vẽ lại).
        /// </summary>
        private void LeaveTheRest()
        {
            foreach (SceneBubble bubble in Loose().ToList())
            {
                bool gone = _set.Axes.TryGetValue(bubble.Data.Axis, out AxisObservation? o) && o.Erased;
                if (_broken.Contains(bubble.Data.Axis) || (InScope(bubble.Handle) && !(gone && bubble.IsOriginal)))
                {
                    _set.Plain.Add(bubble.Id);
                    Touch(bubble.Handle);
                }
            }

            foreach (SceneLeader leader in _scene.Leaders.Where(l => l.Mark.Grid == _set.Grid && !_taken.Contains(l.Id) && (!l.Mark.Original || _broken.Contains(l.Mark.Axis))))
            {
                _set.Plain.Add(leader.Id);
            }

            foreach (Polyline stray in _scene.Strays.Where(s => InScope(s.Handle.Value)).ToList())
            {
                _set.Plain.Add(stray.ObjectId); // khúc cắt ra rồi dời đi chỗ khác: nét thường
                _scene.Strays.Remove(stray);
                Touch(stray.Handle.Value);
            }
        }

        /// <summary>Chữ vừa gõ ở bóng (khác chữ tool ghi) = tên trục mới; bóng vừa dời / xoay / phóng cũng phải ghi lại chỗ mới.</summary>
        private void ReadNames()
        {
            foreach (KeyValuePair<string, GridAxisParts> entry in _set.Parts)
            {
                AxisObservation o = _set.For(entry.Key);
                foreach (KeyValuePair<string, ObjectId> held in entry.Value.Bubbles)
                {
                    if (!(_scene.Bubble(held.Value) is SceneBubble bubble))
                    {
                        continue;
                    }

                    if (bubble.Moved || bubble.Typed != null)
                    {
                        Touch(bubble.Handle);
                    }

                    if (bubble.Typed is string typed)
                    {
                        SetName(o, held.Key, typed);
                    }
                }

                if (_scene.Line(entry.Value.Line.Handle.Value) is SceneLine { Entity: BlockReference legacy } line && line.Stamp != null)
                {
                    // Bản vẽ cũ: chữ bóng nằm ngay trong block trục.
                    foreach (AttributeReference attribute in ToolBlocks.LiveAttributes(_tr, legacy))
                    {
                        string tag = attribute.Tag.ToUpperInvariant();
                        if ((tag == GridAxisObjects.NameTag || tag == GridAxisObjects.EndNameTag) && line.Stamp.Attributes.TryGetValue(tag, out string? was) && was != attribute.TextString)
                        {
                            SetName(o, tag, attribute.TextString);
                            Touch(line.Handle);
                        }
                    }
                }
            }
        }

        private static void SetName(AxisObservation o, string tag, string text)
        {
            if (GridBubble.Normalize(tag) == GridAxisObjects.EndNameTag)
            {
                o.EndName = text;
            }
            else
            {
                o.Name = text;
            }
        }

        // ---------------------------------------------------------------- phần dùng chung

        private IEnumerable<SceneBubble> Loose() => _scene.Bubbles.Where(b => b.Data.Grid == _set.Grid && !_taken.Contains(b.Id));

        private string? Text(GridAxisParts parts, string tag) => parts.Bubbles.TryGetValue(tag, out ObjectId id) ? _scene.Bubble(id)?.Text : null;

        private void Take(ObjectId line, GridAxisParts parts)
        {
            _taken.Add(line);
            _taken.UnionWith(parts.Bubbles.Values);
            _taken.UnionWith(parts.Leaders.Values);
            _taken.UnionWith(parts.Pieces);
        }

        /// <summary>Món đi kèm nằm lệch bao xa (mm) so với chỗ của nó theo phép đã đưa nét tới đây; nét không đọc ra phép nào → vô cực.</summary>
        private static double Off(GridAxisLine? read, (Vector2 From, Vector2 To) part)
        {
            if (read is null)
            {
                return double.PositiveInfinity;
            }

            if (!read.Changed)
            {
                return part.From.DistanceTo(part.To);
            }

            return PlanarMap.Candidates(read.Pairs ?? Array.Empty<(Vector2, Vector2)>(), GridAxisLine.Tolerance)
                .Select(map => map.Apply(part.From).DistanceTo(part.To)).DefaultIfEmpty(double.PositiveInfinity).Min();
        }

        private bool InScope(long handle) => _scope is null || _scope.Contains(handle);

        private void Touch(long handle) => _touched |= InScope(handle);

        /// <summary>Handle từng là một block trong bản vẽ này (kể cả đã xóa) — không phải thì món dán đến từ bản vẽ khác.</summary>
        private bool WasHere(long handle) =>
            handle != 0 && _db.TryGetObjectId(new Handle(handle), out ObjectId id) && id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference)));
    }
}
