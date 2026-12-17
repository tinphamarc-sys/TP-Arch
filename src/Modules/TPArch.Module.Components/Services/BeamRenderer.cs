using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Services
{
    /// <summary>
    /// Vẽ dầm (R3b, spec docs/specs/components/beams.md). Một dầm = BlockReference ĐẶT TẠI ĐIỂM ĐẦU trục, xoay theo hướng dầm; block có tên
    /// <c>TPA_DAM_…</c> (ADR-0011 I5, + thuộc tính ẩn) chứa các cạnh thân dầm NÉT ĐỨT (dầm nằm dưới sàn) ở toạ độ cục bộ, ĐÃ TRIM theo dầm khác + cột cùng tầng
    /// (<see cref="BeamRules.VisibleEdges"/>). Gọi trong transaction của lệnh; sau mọi thay đổi dầm / cột gọi <see cref="RetrimAll"/>.
    /// </summary>
    internal sealed class BeamRenderer
    {
        /// <summary>Nét đứt dài khoảng 3 mm trên giấy (acadiso.lin DASHED = 12,7 mm × tỷ lệ này × tỷ lệ bản vẽ).</summary>
        private const double DashPaperFactor = 0.25;
        private const string DashedLinetype = "DASHED";

        private readonly Transaction _tr;
        private readonly Database _db;
        private readonly ProjectSettings _settings;
        private readonly LevelAnnotationScale _scales;
        private ObjectId _layer;
        private bool? _hasDashed;
        private List<BeamType>? _types;

        public BeamRenderer(Transaction tr, Database db, ProjectSettings settings)
        {
            _tr = tr ?? throw new ArgumentNullException(nameof(tr));
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _scales = new LevelAnnotationScale(tr, db);
        }

        /// <summary>Tạo dầm mới (chưa trim — gọi <see cref="RetrimAll"/> sau khi thêm xong).</summary>
        public ObjectId Create(Beam beam) => Create(beam, ObjectId.Null);

        /// <summary>Tạo dầm mới trong <paramref name="spaceId"/> (Null = không gian hiện tại).</summary>
        public ObjectId Create(Beam beam, ObjectId spaceId)
        {
            string code = TypeCode(beam);
            ObjectId blockId = ComponentBlocks.Create(_tr, _db, ComponentObjects.BlockName(ComponentObjects.BeamPrefix, code, beam.Id), BlockComment);
            Fill(blockId, beam, BeamRules.Edges(beam));
            ComponentBlocks.AddAttributeDefinitions(_tr, _db, blockId, ComponentAttributeTags.Beam, Point3d.Origin);

            var reference = new BlockReference(new Point3d(beam.X, beam.Y, 0), blockId);
            reference.SetDatabaseDefaults(_db);
            reference.Rotation = beam.Angle;
            reference.LayerId = Layer();
            ObjectId id = spaceId.IsNull
                ? _tr.AppendToCurrentSpace(_db, reference)
                : _tr.AppendTo((BlockTableRecord)_tr.GetObject(spaceId, OpenMode.ForWrite), reference);
            reference.SetByLayer();
            ComponentBlocks.SetAttributes(_tr, reference, ComponentObjects.BeamValues(beam, code));
            EnvelopeStore.Write(_tr, reference, BeamStorage.Serializer.Wrap(beam));
            Fingerprints.Stamp(_tr, reference, beam.Id, BimKinds.Beam);
            return id;
        }

        /// <summary>
        /// Ghi dữ liệu + vẽ lại một dầm với các cạnh nhìn thấy <paramref name="visible"/> (toạ độ bản vẽ). Block riêng có tên
        /// <c>TPA_DAM_&lt;mã&gt;_&lt;băm mã dầm&gt;</c>; bản COPY của AutoCAD → dầm mới (mã mới). ADR-0011 I5.
        /// </summary>
        public void Update(BlockReference reference, Beam beam, IReadOnlyList<Segment2> visible)
        {
            if (ComponentBlocks.IsCopy(_tr, _db, reference, o => BeamReader.TryRead(_tr, o) != null))
            {
                beam.Id = ComponentObjects.NewId();
            }

            TakeType(beam);
            string code = TypeCode(beam);
            if (reference.IsDynamicBlock)
            {
                // Người dùng tự đổi block dầm thành block động → giữ block, chỉ ghi dữ liệu (02/12).
                bool mirrored = reference.ScaleFactors.X < 0;
                double sx = Math.Max(1e-9, Math.Abs(reference.ScaleFactors.X)), sy = Math.Max(1e-9, Math.Abs(reference.ScaleFactors.Y));
                reference.TransformBy(Matrix3d.Displacement(new Point3d(beam.X, beam.Y, 0) - reference.Position)); // đi theo lưới
                if (reference.Normal.Z > 0)
                {
                    reference.TransformBy(Matrix3d.Rotation(beam.Angle - (mirrored ? Math.PI : 0) - reference.Rotation, Vector3d.ZAxis, reference.Position));
                }

                ComponentBlocks.SetAttributes(_tr, reference, ComponentObjects.BeamValues(beam, code));

                // Bản chèn giữ tỷ lệ / lật → dữ liệu ghi theo toạ độ block (bộ đọc nhân lại, không cộng dồn).
                Beam local = TPArch.Core.Persistence.JsonCodec.Deserialize<Beam>(TPArch.Core.Persistence.JsonCodec.Serialize(beam));
                local.Length = beam.Length / sx;
                local.Width = beam.Width / sy;
                local.Offset = (mirrored ? -beam.Offset : beam.Offset) / sy;
                local.Bulge = mirrored ? -beam.Bulge : beam.Bulge;
                EnvelopeStore.Write(_tr, reference, BeamStorage.Serializer.Wrap(local));
                Fingerprints.Stamp(_tr, reference, beam.Id, BimKinds.Beam);
                return;
            }

            ObjectId blockId = ComponentBlocks.Prepare(_tr, _db, reference, ComponentObjects.BlockName(ComponentObjects.BeamPrefix, code, beam.Id),
                ComponentObjects.BeamPrefix, BlockComment);
            Fill(blockId, beam, visible);
            ComponentBlocks.AddAttributeDefinitions(_tr, _db, blockId, ComponentAttributeTags.Beam, Point3d.Origin);
            reference.Normal = Vector3d.ZAxis;
            reference.Position = new Point3d(beam.X, beam.Y, 0);
            reference.Rotation = beam.Angle;
            reference.ScaleFactors = new Scale3d(1);
            reference.LayerId = Layer();
            ComponentBlocks.SetAttributes(_tr, reference, ComponentObjects.BeamValues(beam, code));
            EnvelopeStore.Write(_tr, reference, BeamStorage.Serializer.Wrap(beam));
            Fingerprints.Stamp(_tr, reference, beam.Id, BimKinds.Beam);
            reference.RecordGraphicsModified(true);
        }

        public void Erase(BlockReference reference)
        {
            ObjectId blockId = reference.BlockTableRecord;
            reference.Erase();
            ComponentBlocks.PurgeUnused(_tr, blockId, ComponentObjects.BeamPrefix);
        }

        /// <summary>
        /// Trim lại MỌI dầm trong không gian hiện tại: vật che của một dầm = thân các dầm khác + tiết diện cột CÙNG TẦNG. Dầm đã có
        /// dữ liệu mới trong <paramref name="changed"/> (theo handle) thì ghi dữ liệu đó. <paramref name="onlyLevel"/> ≠ null → chỉ vẽ lại dầm của tầng đó (dầm khác vẫn là
        /// vật che — B6c2 tỷ lệ tầng đổi); <paramref name="onPending"/> gọi cho mỗi dầm bỏ qua vì sửa của đối tác chưa quét. Trả về số dầm xét (lọc tầng: số dầm vẽ lại).
        /// </summary>
        public int RetrimAll(IReadOnlyDictionary<long, Beam>? changed = null, string? onlyLevel = null, Action? onPending = null)
        {
            List<BeamItem> beams = BeamReader.All(_tr, _db);
            if (changed != null)
            {
                foreach (BeamItem item in beams)
                {
                    if (changed.TryGetValue(item.Handle, out Beam? beam))
                    {
                        item.Beam = beam;
                    }
                }
            }

            List<ColumnItem> columns = ColumnReader.All(_tr, _db);
            // Vật che = các đa giác lồi của thân dầm (dầm cong: từng tứ giác dây cung — G5b).
            var outlines = beams.Select(b => (Item: b, Pieces: BeamRules.Pieces(b.Beam), Box: Box(BeamRules.Outline(b.Beam)))).ToList();
            var columnOutlines = columns.Select(c => (Level: c.Column.LevelId, Outline: (IReadOnlyList<Vector2>)BeamRules.ColumnOutline(c.Column)))
                .Select(c => (c.Level, c.Outline, Box: Box(c.Outline))).ToList();

            int redrawn = 0;
            foreach (var current in outlines)
            {
                string level = current.Item.Beam.LevelId;
                if (onlyLevel != null && level != onlyLevel)
                {
                    continue;
                }

                var obstacles = new List<IReadOnlyList<Vector2>>();
                foreach (var other in outlines)
                {
                    if (!ReferenceEquals(other.Item, current.Item) && other.Item.Beam.LevelId == level && Overlaps(current.Box, other.Box))
                    {
                        obstacles.AddRange(other.Pieces);
                    }
                }

                foreach (var column in columnOutlines)
                {
                    if (column.Level == level && Overlaps(current.Box, column.Box))
                    {
                        obstacles.Add(column.Outline);
                    }
                }

                var reference = (BlockReference)_tr.GetObject(current.Item.Id, OpenMode.ForWrite, false, true);
                bool pending = (changed is null || !changed.ContainsKey(current.Item.Handle)) && ComponentBlocks.HasPendingEdits(_tr, reference);
                if (pending)
                {
                    onPending?.Invoke();
                    continue; // sửa của đối tác chưa quét / chưa đồng bộ → không ghi đè (ADR-0011 nguyên tắc 4)
                }

                Update(reference, current.Item.Beam, BeamRules.VisibleEdges(current.Item.Beam, obstacles));
                redrawn++;
            }

            ComponentBlocks.PurgeOrphans(_tr, _db, ComponentObjects.BeamPrefix, ComponentObjects.ColumnPrefix, ComponentObjects.SlabPrefix);

            return onlyLevel is null ? beams.Count : redrawn;
        }

        /// <summary>Vật che dùng để tính dài thông thủy của dầm: tiết diện cột cùng tầng.</summary>
        public static List<IReadOnlyList<Vector2>> ColumnObstacles(Transaction tr, Database db, string levelId) =>
            ColumnReader.All(tr, db).Where(c => c.Column.LevelId == levelId)
                .Select(c => (IReadOnlyList<Vector2>)BeamRules.ColumnOutline(c.Column)).ToList();

        private static (double MinX, double MinY, double MaxX, double MaxY) Box(IReadOnlyList<Vector2> points) =>
            (points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));

        private static bool Overlaps((double MinX, double MinY, double MaxX, double MaxY) a, (double MinX, double MinY, double MaxX, double MaxY) b) =>
            a.MinX <= b.MaxX + 1 && b.MinX <= a.MaxX + 1 && a.MinY <= b.MaxY + 1 && b.MinY <= a.MaxY + 1;

        private const string BlockComment = "TP-Arch: dầm (block có thuộc tính — dữ liệu BIM trên block reference)";

        /// <summary>Bề rộng dầm đổi theo SCALE (kiểu cũ đã bỏ) → kiểu đúng tiết diện có sẵn, chưa có thì tự tạo.</summary>
        private void TakeType(Beam beam)
        {
            if (!string.IsNullOrEmpty(beam.TypeId))
            {
                return;
            }

            _types ??= BeamTypeStore.Read(_tr, _db, out _);
            BeamType? type = _types.FirstOrDefault(t => Math.Abs(t.Width - beam.Width) <= 0.5 && Math.Abs(t.Depth - beam.Depth) <= 0.5);
            if (type is null && _types.Count > 0)
            {
                type = _types[0].Clone();
                type.Id = Guid.NewGuid().ToString("D");
                type.Width = beam.Width;
                type.Depth = beam.Depth;
                type.Code = BeamRules.NextCode(_types, beam.Width, beam.Depth);
                type.Description = "Dầm " + beam.Width.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "×" + beam.Depth.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
                _types.Add(type);
                BeamTypeStore.Write(_tr, _db, _types);
            }

            beam.TypeId = type?.Id ?? string.Empty;
        }

        private string TypeCode(Beam beam) => BeamRules.Find(_types ??= BeamTypeStore.Read(_tr, _db, out _), beam.TypeId)?.Code ?? string.Empty;

        /// <summary>Thêm các cạnh (toạ độ bản vẽ) vào block, đổi sang toạ độ cục bộ của dầm (gốc = điểm đầu, trục X = hướng dầm).</summary>
        private void Fill(ObjectId blockId, Beam beam, IEnumerable<Segment2> segments)
        {
            var block = (BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite);
            Vector2 origin = beam.Start;
            Vector2 Local(Vector2 p) => ColumnRules.Rotate(p - origin, -beam.Angle);
            bool dashed = HasDashed();
            double scale = DashPaperFactor * Math.Max(1, _scales.Scale(_settings, beam.LevelId)) / Math.Max(1e-6, _db.Ltscale); // tỷ lệ tầng (B6c2)
            if (beam.IsCurved)
            {
                // Dầm cong (G5b): các dây cung liền nhau → MỘT polyline có cung thật, nét đứt chạy liền (không vụn theo từng dây cung).
                foreach (List<Vector2> chain in Polyline2.Chains(segments))
                {
                    Polyline polyline = EntityFactory.CreateArcPolyline(chain.Select(Local).ToList(), false);
                    polyline.SetDatabaseDefaults(_db);
                    polyline.LayerId = Layer();
                    _tr.AppendTo(block, polyline);
                    polyline.SetByLayer();
                    if (dashed)
                    {
                        polyline.Linetype = DashedLinetype;
                        LayerLinetypeScales.Set(_tr, polyline, scale);
                    }
                }

                return;
            }

            foreach (Segment2 segment in segments)
            {
                var line = EntityFactory.CreateLine(new Segment2(Local(segment.Start), Local(segment.End)));
                line.SetDatabaseDefaults(_db);
                line.LayerId = Layer();
                _tr.AppendTo(block, line);
                line.SetByLayer();
                if (dashed)
                {
                    line.Linetype = DashedLinetype;
                    LayerLinetypeScales.Set(_tr, line, scale);
                }
            }
        }

        private bool HasDashed()
        {
            if (_hasDashed.HasValue)
            {
                return _hasDashed.Value;
            }

            var table = (LinetypeTable)_tr.GetObject(_db.LinetypeTableId, OpenMode.ForRead);
            if (!table.Has(DashedLinetype))
            {
                try
                {
                    _db.LoadLineTypeFile(DashedLinetype, _db.Measurement == MeasurementValue.Metric ? "acadiso.lin" : "acad.lin");
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Không có file .lin: vẽ nét liền.
                }
            }

            table = (LinetypeTable)_tr.GetObject(_db.LinetypeTableId, OpenMode.ForRead);
            _hasDashed = table.Has(DashedLinetype);
            return _hasDashed.Value;
        }

        private ObjectId Layer()
        {
            if (_layer.IsNull)
            {
                LayerDefinition definition = _settings.GetLayer(LayerIds.Beam);
                _layer = SymbolTables.EnsureLayer(_tr, _db, definition);
            }

            return _layer;
        }
    }

    /// <summary>Một dầm đọc từ bản vẽ.</summary>
    internal sealed class BeamItem
    {
        public BeamItem(ObjectId id, Beam beam)
        {
            Id = id;
            Beam = beam;
        }

        public ObjectId Id { get; }

        public long Handle => Id.Handle.Value;

        public Beam Beam { get; set; }
    }

    /// <summary>Đọc dầm từ BlockReference (tpa.beam) — điểm đầu = Position, hướng = Rotation (gộp MOVE / ROTATE của AutoCAD).</summary>
    internal static class BeamReader
    {
        public static Beam? TryRead(Transaction tr, DBObject obj)
        {
            if (!(obj is BlockReference reference))
            {
                return null;
            }

            DataEnvelope? envelope = EnvelopeStore.Read(tr, reference);
            if (!BeamStorage.IsBeam(envelope))
            {
                return null;
            }

            Beam beam;
            try
            {
                beam = BeamStorage.Serializer.Unwrap(envelope!);
            }
            catch (System.Exception)
            {
                return null;
            }

            beam.X = reference.Position.X;
            beam.Y = reference.Position.Y;
            double rotation = reference.Normal.Z < 0 ? -reference.Rotation : reference.Rotation;
            if (reference.ScaleFactors.X < 0)
            {
                // MIRROR: trục X cục bộ đổi chiều → dầm đi ngược lại, phía trái / phải đổi chỗ.
                rotation += Math.PI;
                beam.Offset = -beam.Offset;
                beam.Bulge = -beam.Bulge; // dầm cong: lật đổi chiều cung (G5b)
            }

            beam.Angle = ColumnRules.NormalizeAngle(rotation);

            // SCALE (02/12 — sửa tự do): dài theo trục X, rộng theo trục Y của dầm.
            double sx = Math.Abs(reference.ScaleFactors.X), sy = Math.Abs(reference.ScaleFactors.Y);
            if (Math.Abs(sx - 1) > 1e-6 || Math.Abs(sy - 1) > 1e-6)
            {
                beam.Length *= sx;
                beam.Offset *= sy;
                beam.Width = Math.Round(beam.Width * sy, 1);
                if (Math.Abs(sy - 1) > 1e-6)
                {
                    beam.TypeId = string.Empty;
                }
            }

            return beam;
        }

        public static BeamItem? TryRead(Transaction tr, ObjectId id)
        {
            if (id.IsNull || id.IsErased || !id.ObjectClass.IsDerivedFrom(Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference))))
            {
                return null;
            }

            Beam? beam = TryRead(tr, tr.GetObject(id, OpenMode.ForRead));
            return beam is null ? null : new BeamItem(id, beam);
        }

        public static List<BeamItem> All(Transaction tr, Database db)
        {
            var result = new List<BeamItem>();
            foreach (ObjectId id in GroupBlockSpaces.SpaceEntities(tr, db, db.CurrentSpaceId)) // + block nhóm (ADR-0022)
            {
                if (TryRead(tr, id) is BeamItem item)
                {
                    result.Add(item);
                }
            }

            return result;
        }
    }
}
