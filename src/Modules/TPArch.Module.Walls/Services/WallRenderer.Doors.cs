using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Một cửa = MỘT block từ đầu tới cuối: vẽ lại, đổi rộng / kiểu, sang tường khác, tách tường, rời tường rồi gắn lại đều sửa ngay trên block đang có → layer, màu, kiểu nét, nhóm (GROUP), kích
    /// thước bám vào nó người dùng đã đặt không mất (AGENTS mục 29, 37). Block rời khỏi tường cũ nằm chờ (<see cref="Spare"/>) tới khi tường khác nhận; hết lượt vẽ không ai nhận mới xóa.
    /// </summary>
    internal sealed partial class WallRenderer
    {
        /// <summary>Bản chép có mã ô cửa mới: nhận ra theo chỗ (mm).</summary>
        private const double SpareReach = 100;

        /// <summary>Block cửa vừa rời chỗ cũ, chờ tường khác nhận. Mã null = chỉ nhận theo chỗ.</summary>
        private readonly List<(BlockReference Door, string? OpeningId)> _spares = new List<(BlockReference, string?)>();

        /// <summary>Cửa vừa phải tạo block mới (mã ô cửa → block): block cũ tới lúc tường nhả nó ra mới biết.</summary>
        private readonly Dictionary<string, (BlockReference Door, long Owner, Wall Wall, WallOpening Opening)> _made =
            new Dictionary<string, (BlockReference, long, Wall, WallOpening)>(StringComparer.Ordinal);

        /// <summary>Block vừa tạo rồi bỏ ngay vì block cũ về thay (handle → handle): dữ liệu tường đang giữ trong lệnh còn ghi số cũ.</summary>
        private readonly Dictionary<long, long> _swapped = new Dictionary<long, long>();

        /// <summary>
        /// Block cửa <paramref name="door"/> thôi là cửa của chỗ cũ. Tường khác vẽ sau nhận lại nó theo mã ô cửa hoặc theo chỗ; tường nhận đã vẽ trước rồi → block này thay ngay block vừa tạo.
        /// </summary>
        /// <param name="openingId">Mã ô cửa ở tường mới (null = chưa biết: bản chép đi kèm tường chép).</param>
        public void Spare(BlockReference door, string? openingId)
        {
            if (door.IsErased)
            {
                return;
            }

            if (openingId != null && _made.TryGetValue(openingId, out (BlockReference Door, long Owner, Wall Wall, WallOpening Opening) made) && !made.Door.IsErased
                && made.Door.OwnerId == door.OwnerId && made.Door.ObjectId != door.ObjectId)
            {
                _made.Remove(openingId);
                Dictionary<string, string> values = ToolBlocks.LiveAttributes(_tr, made.Door).GroupBy(a => a.Tag, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.First().TextString, StringComparer.OrdinalIgnoreCase);
                if (made.Door.IsDynamicBlock || !PlaceDoor(door, made.Door.BlockTableRecord, made.Door.Position, made.Door.Rotation, 1, values))
                {
                    Link(made.Door, made.Owner, made.Wall, made.Opening, door);
                    return;
                }

                _swapped[made.Door.Handle.Value] = door.Handle.Value;
                made.Door.Erase();
                Link(door, made.Owner, made.Wall, made.Opening, door);
                if (_db.TryGetObjectId(new Handle(made.Owner), out ObjectId id) && _tr.GetObject(id, OpenMode.ForWrite, false, true) is { } carrier && WallEntities.ReadRaw(_tr, carrier) is Wall drawn)
                {
                    drawn.OpeningRefs[openingId] = door.Handle.Value;
                    EnvelopeStore.Write(_tr, carrier, WallStorage.Serializer.Wrap(drawn));
                }

                return;
            }

            _spares.RemoveAll(s => s.Door.ObjectId == door.ObjectId);
            _spares.Add((door, openingId));
        }

        /// <summary>Block cửa đang chờ tường khác nhận.</summary>
        public bool IsSpare(ObjectId id) => _spares.Any(s => s.Door.ObjectId == id);

        private void SpareDoors(Dictionary<string, BlockReference> doors)
        {
            foreach (KeyValuePair<string, BlockReference> door in doors)
            {
                Spare(door.Value, door.Key);
            }
        }

        /// <summary>Hết lượt vẽ: block cửa không tường nào nhận → xóa.</summary>
        private void SweepSpares()
        {
            foreach ((BlockReference door, string? _) in _spares.Where(s => !s.Door.IsErased))
            {
                Remove(door);
            }

            _spares.Clear();
            _made.Clear();
        }

        /// <summary>Block đang có cho ô cửa <paramref name="openingId"/>: của chính tường này, không thì block đang chờ đúng mã, không thì block đang chờ nằm đúng chỗ. Null = phải tạo mới.</summary>
        private BlockReference? TakeDoor(Dictionary<string, BlockReference>? existing, ObjectId spaceId, string openingId, Vector2 anchor)
        {
            if (existing != null && existing.TryGetValue(openingId, out BlockReference? own))
            {
                existing.Remove(openingId);
                return own;
            }

            List<(BlockReference Door, string? OpeningId)> here = _spares.Where(s => !s.Door.IsErased && s.Door.OwnerId == spaceId).ToList();
            double Away((BlockReference Door, string? OpeningId) spare) => new Vector2(spare.Door.Position.X, spare.Door.Position.Y).DistanceTo(anchor);
            (BlockReference? door, string? _) = here.FirstOrDefault(s => s.OpeningId == openingId);
            door ??= here.Where(s => Away(s) <= SpareReach).OrderBy(Away).FirstOrDefault().Door;
            if (door != null)
            {
                _spares.RemoveAll(s => s.Door.ObjectId == door.ObjectId);
            }

            return door;
        }

        /// <summary>Đặt block cửa đang có theo hình mới của cửa. false = block động: không thay ruột được, phải dựng block khác.</summary>
        private bool PlaceDoor(BlockReference door, ObjectId definitionId, Point3d at, double angle, double scaleX, IReadOnlyDictionary<string, string> values)
        {
            if (door.IsDynamicBlock)
            {
                return false;
            }

            BlockReference placed = Writable(door);
            if (placed.BlockTableRecord != definitionId)
            {
                placed.BlockTableRecord = definitionId;
            }

            Place(placed, at, angle, new Scale3d(scaleX, 1, 1), values);
            return true;
        }

        /// <summary>Dời bản chèn (đã mở ghi) tới chỗ, góc, cỡ mới; thuộc tính đi theo, chữ theo <paramref name="values"/>.</summary>
        private void Place(BlockReference door, Point3d at, double angle, Scale3d scale, IReadOnlyDictionary<string, string> values)
        {
            if (door.ScaleFactors.IsEqualTo(scale) && door.Normal.Z > 0)
            {
                door.TransformBy(Matrix3d.Displacement(at - door.Position));
                door.TransformBy(Matrix3d.Rotation(angle - door.Rotation, Vector3d.ZAxis, at));
                door.Position = at; // hết sai số cộng dồn
                door.Rotation = angle;
                ToolBlocks.SetTexts(_tr, door, values);
            }
            else
            {
                Dictionary<string, Vector3d> moved = ToolBlocks.MovedAttributes(_tr, door);
                door.Normal = Vector3d.ZAxis;
                door.ScaleFactors = scale;
                door.Position = at;
                door.Rotation = angle;
                ToolBlocks.SetAttributes(_tr, door, values, moved);
            }

            door.RecordGraphicsModified(true);
        }

        /// <summary>
        /// Ghi block <paramref name="door"/> là ô cửa <paramref name="opening"/> của tường <paramref name="wall"/>: dữ liệu, layer (người dùng đã chuyển layer → giữ), vân tay.
        /// </summary>
        /// <param name="old">Block đang có của cửa này: chính <paramref name="door"/>, hoặc block nó thay thế (lấy lại màu, layer, kiểu nét rồi bỏ block đó). Null = cửa mới.</param>
        private void Link(BlockReference door, long owner, Wall wall, WallOpening opening, BlockReference? old)
        {
            BimFingerprint? before = old is null ? null : Fingerprints.Read(_tr, old);
            door = Writable(door);
            if (old is null || (_made.TryGetValue(opening.Id, out (BlockReference Door, long, Wall, WallOpening) made) && made.Door.ObjectId == door.ObjectId))
            {
                _made[opening.Id] = (door, owner, wall, opening);
            }
            else if (old.ObjectId != door.ObjectId)
            {
                door.SetPropertiesFrom(old);
                Remove(old);
            }

            RawDoorCutter.Unmark(door);
            if (!Linked(door, owner, wall, opening))
            {
                EnvelopeStore.Write(_tr, door, OpeningRefStorage.Serializer.Wrap(new OpeningRef { WallId = wall.Id, WallHandle = owner, OpeningId = opening.Id }));
            }

            Fingerprints.StampOnLayer(_tr, door, OpeningObjects.BimId(opening), BimKinds.Door, Layer(LayerIds.Door), before);
            wall.OpeningRefs[opening.Id] = door.Handle.Value;
        }

        private bool Linked(BlockReference door, long owner, Wall wall, WallOpening opening)
        {
            DataEnvelope? envelope = EnvelopeStore.Read(_tr, door);
            if (!OpeningRefStorage.IsOpeningRef(envelope))
            {
                return false;
            }

            try
            {
                OpeningRef link = OpeningRefStorage.Serializer.Unwrap(envelope!);
                return link.WallHandle == owner && link.WallId == wall.Id && link.OpeningId == opening.Id;
            }
            catch (System.Exception)
            {
                return false;
            }
        }
    }
}
