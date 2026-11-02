using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interior;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;

namespace TPArch.Module.Project.Services
{
    /// <summary>Dữ liệu mô hình đã gom cho một bộ triển khai (toạ độ mô hình = toạ độ lưới chứa phòng, không lưới = toạ độ thật).</summary>
    internal sealed class RoomDeploySource
    {
        public Room Room { get; set; } = null!;

        public RoomDeployInput Input { get; set; } = null!;

        public PlacedGrid? Grid { get; set; }

        public List<(string Id, string Name)> Templates { get; set; } = new List<(string Id, string Name)>();

        public List<ViewTemplate> TemplateList { get; set; } = new List<ViewTemplate>();

        public Vector2 ToModel(Vector2 world) => Grid is null ? world : ViewRendererMath.ToLocal(world, Grid.Origin, Grid.Angle);

        public Vector2 ToWorld(Vector2 model) => Grid is null ? model : ViewRendererMath.ToWorld(model, Grid.Origin, Grid.Angle);
    }

    internal static class ViewRendererMath
    {
        public static Vector2 ToLocal(Vector2 p, Vector2 origin, double angle)
        {
            Vector2 d = p - origin;
            double c = Math.Cos(-angle);
            double s = Math.Sin(-angle);
            return new Vector2((d.X * c) - (d.Y * s), (d.X * s) + (d.Y * c));
        }

        public static Vector2 ToWorld(Vector2 p, Vector2 origin, double angle)
        {
            double c = Math.Cos(angle);
            double s = Math.Sin(angle);
            return origin + new Vector2((p.X * c) - (p.Y * s), (p.X * s) + (p.Y * c));
        }
    }

    /// <summary>
    /// Bộ triển khai phòng (TK2, ADR-0015, spec docs/specs/project/room-deploy.md): khung <c>TPA_TK_PHONG_…</c> chứa mặt bằng phòng (chép nét mặt bằng thật,
    /// cắt theo biên nới bề dày tường) + các mặt bằng kịch bản (TK4) + các mặt đứng nội thất (cắt từ khối tường / cột / dầm / sàn của mô hình chung). Hình học ở
    /// Core <see cref="RoomDeployRules"/> (cùng nguồn với ô xem trước). ⟳ vẽ lại toàn bộ; khung không phải đối tượng BIM (không đóng vân tay, không bị chép).
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        private const string DeployComment = "TP-Arch: bộ triển khai phòng — mặt bằng + mặt đứng nội thất sinh từ mô hình (⟳ vẽ lại)";

        public ObjectId CreateRoomDeploy(RoomDeploy deploy, Point3d position)
        {
            RoomDeploySource? source = ReadDeploySource(deploy);
            if (source is null)
            {
                return ObjectId.Null;
            }

            ObjectId blockId = ToolBlocks.Create(_tr, _db, SymbolObjects.BlockName(RoomDeployStorage.BlockPrefix, deploy.Id), DeployComment);
            var reference = new BlockReference(position, blockId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = Layer(LayerIds.Text);
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            FillRoomDeploy((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), deploy, source, id);
            EnvelopeStore.Write(_tr, reference, RoomDeployStorage.Serializer.Wrap(deploy));
            return id;
        }

        /// <summary>Vẽ lại tại chỗ (giữ vị trí người dùng đặt). Phòng đã xóa → giữ hình cũ + cảnh báo.</summary>
        public bool UpdateRoomDeploy(BlockReference reference, RoomDeploy deploy)
        {
            RoomDeploySource? source = ReadDeploySource(deploy);
            if (source is null)
            {
                return false;
            }

            var current = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (ToolBlocks.CountTopLevelReferences(_tr, current) <= 1)
            {
                current.UpgradeOpen();
                ClearDetail(current); // xóa cả block ẩn danh chứa nét chép cũ
            }

            ObjectId blockId = ToolBlocks.Prepare(_tr, _db, reference, SymbolObjects.BlockName(RoomDeployStorage.BlockPrefix, deploy.Id),
                RoomDeployStorage.BlockPrefix, DeployComment, ignoreNestedCopies: true);
            FillRoomDeploy((BlockTableRecord)_tr.GetObject(blockId, OpenMode.ForWrite), deploy, source, reference.ObjectId);
            reference.Rotation = 0;
            reference.ScaleFactors = new Scale3d(1);
            EnvelopeStore.Write(_tr, reference, RoomDeployStorage.Serializer.Wrap(deploy));
            reference.RecordGraphicsModified(true);
            return true;
        }

        /// <summary>Cao chữ của bộ (mm thật): cao chữ giấy × tỷ lệ của bộ.</summary>
        internal double DeployTextHeight(RoomDeploy deploy) => _settings.PaperTextHeightMm * (deploy.Scale > 0 ? deploy.Scale : RoomDeploy.DefaultScale);

        /// <summary>Gom phòng + khối cấu kiện + cửa quanh phòng + cos tầng trên; phòng không còn → null + cảnh báo.</summary>
        /// <param name="draft">Phòng chưa ghi vào bản vẽ / đang sửa trên bảng (toạ độ thật); null = đọc phòng <see cref="RoomDeploy.RoomId"/>.</param>
        internal RoomDeploySource? ReadDeploySource(RoomDeploy deploy, Room? draft = null)
        {
            Room? world = draft ?? ReadRooms().FirstOrDefault(r => r.Id == deploy.RoomId);
            if (world is null || world.Boundary.Count < 3)
            {
                string name = string.IsNullOrWhiteSpace(deploy.Title) ? "Bộ triển khai phòng" : $"Bộ triển khai \"{deploy.Title}\"";
                Warnings.Add($"{name}: phòng đã xóa — giữ hình cũ (xóa khung này hoặc triển khai lại).");
                return null;
            }

            PlacedGrid? grid = PlacedGridAt(world.Label);
            var source = new RoomDeploySource { Room = world, Grid = grid };
            Room model = world.Clone();
            model.Boundary = world.Boundary.Select(v => source.ToModel(new Vector2(v.X, v.Y))).Select(p => new RoomVertex(p.X, p.Y)).ToList();
            Vector2 label = source.ToModel(world.Label);
            model.LabelX = label.X;
            model.LabelY = label.Y;

            List<Wall> walls = ReadWorldWalls();
            List<DoorType> doorTypes = ReadDoorTypes();
            List<RoomOpening> openings = RoomDeployRules.Openings(world, walls, o =>
                    DoorTypeRules.Find(doorTypes, o.TypeId)?.Code ?? (string.IsNullOrWhiteSpace(o.Name) ? string.Empty : o.Name))
                .Select(o => o.Map(source.ToModel)).ToList();

            BuildingLevel? level = _project.Levels.FirstOrDefault(l => l.Id == world.LevelId);
            double? above = level is null ? null : ProjectRules.Above(_project, level)?.Elevation;
            source.Input = new RoomDeployInput
            {
                Room = model,
                Solids = LocalSolids(useGrids: grid != null, out _),
                Openings = openings,
                UpperLevelElevation = above,
                WallMargin = WallMargin(world, walls),
                LevelName = level?.Name ?? string.Empty,
            };

            source.TemplateList = ViewTemplateStore.Read(_tr, _db, out _);
            source.Templates = source.TemplateList.Select(t => (t.Id, t.Name)).ToList();
            return source;
        }

        /// <summary>Phòng theo mã (toạ độ thật như dữ liệu đã lưu); null = không còn.</summary>
        internal Room? ReadRoom(string roomId) => ReadRooms().FirstOrDefault(r => r.Id == roomId);

        /// <summary>Phòng chứa điểm (cùng tầng nếu có tầng).</summary>
        internal Room? RoomAt(Vector2 point, string? levelId) =>
            ReadRooms().FirstOrDefault(r => r.Boundary.Count >= 3 && (string.IsNullOrEmpty(levelId) || string.IsNullOrEmpty(r.LevelId) || r.LevelId == levelId)
                && RoomRules.Covers(r, point));

        internal string NextRoomNumber() => RoomRules.NextNumber(ReadRooms().Select(r => r.Number));

        /// <summary>Phòng (toạ độ thật) đã có mặt tường sát biên chưa — polyline mới chưa có tường → bảng hỏi dựng tường bao.</summary>
        internal bool HasWallsAround(Room room) => WallMargin(room, ReadWorldWalls(), out bool found) > 0 && found;

        /// <summary>Bề dày tường dày nhất có mặt tường sát biên phòng (≤ 30 mm); không có → 200.</summary>
        private static double WallMargin(Room room, IEnumerable<Wall> walls) => WallMargin(room, walls, out _);

        private static double WallMargin(Room room, IEnumerable<Wall> walls, out bool found)
        {
            List<Segment2> edges = Polyline2.Segments(room.Points, true);
            double best = 0;
            foreach (Wall wall in walls)
            {
                if (wall.Thickness <= best || (!string.IsNullOrEmpty(room.LevelId) && !string.IsNullOrEmpty(wall.LevelId) && wall.LevelId != room.LevelId))
                {
                    continue;
                }

                if (RoomRules.FaceLines(wall).Any(f => edges.Any(e => e.DistanceTo(f.Start) <= 30 || e.DistanceTo(f.End) <= 30)))
                {
                    best = wall.Thickness;
                }
            }

            found = best > 0;
            return best > 0 ? Math.Min(best, 600) : 200;
        }

        /// <summary>Mọi tường cấp ngoài cùng trong Model (toạ độ thật).</summary>
        private List<Wall> ReadWorldWalls()
        {
            var walls = new List<Wall>();
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)_tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            Autodesk.AutoCAD.Runtime.RXClass referenceClass = Autodesk.AutoCAD.Runtime.RXObject.GetClass(typeof(BlockReference));
            foreach (ObjectId id in model)
            {
                if (!id.ObjectClass.IsDerivedFrom(referenceClass))
                {
                    continue;
                }

                var reference = (BlockReference)_tr.GetObject(id, OpenMode.ForRead);
                if (reference.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(_tr, reference);
                if (WallStorage.IsWall(envelope))
                {
                    try
                    {
                        walls.Add(WallStorage.Serializer.Unwrap(envelope!));
                    }
                    catch (System.Exception)
                    {
                        // Hỏng / bản mới hơn: bỏ qua.
                    }
                }
            }

            return walls;
        }

        private void FillRoomDeploy(BlockTableRecord block, RoomDeploy deploy, RoomDeploySource source, ObjectId self)
        {
            double t = DeployTextHeight(deploy);
            RoomDeployDrawing drawing = RoomDeployRules.Build(source.Input, deploy, t, source.Templates);
            deploy.Elevations = drawing.Elevations.Select(e => e.Clone()).ToList();
            foreach (string warning in drawing.Warnings)
            {
                Warnings.Add($"{RoomDeployRules.RoomTitle(source.Room, deploy)}: {warning}");
            }

            double? saved = _textHeightOverride;
            _textHeightOverride = t; // ký hiệu cos / chữ theo tỷ lệ của bộ
            try
            {
                foreach (RoomViewDrawing view in drawing.Views)
                {
                    if (view.Kind != RoomViewDrawing.ElevationKind)
                    {
                        ViewTemplate? template = view.Kind == RoomViewDrawing.ScenarioKind ? ScenarioRules.Find(source.TemplateList, view.Key) : null;
                        AddPlanCopy(block, view, source, template, self);
                    }

                    DrawDeployView(block, view, deploy, t);
                }
            }
            finally
            {
                _textHeightOverride = saved;
            }
        }

        /// <summary>Chép nét mặt bằng thật quanh phòng (mọi hạng mục, hoặc theo kịch bản + lớp phủ sàn / trần), dời về chỗ hình, cắt theo biên nới.</summary>
        private void AddPlanCopy(BlockTableRecord block, RoomViewDrawing view, RoomDeploySource source, ViewTemplate? template, ObjectId self)
        {
            List<Vector2> clipWorld = view.Clip.Select(p => source.ToWorld(p + view.ModelOrigin)).ToList();
            if (clipWorld.Count < 3)
            {
                return;
            }

            Vector2 min = new Vector2(clipWorld.Min(p => p.X), clipWorld.Min(p => p.Y));
            Vector2 max = new Vector2(clipWorld.Max(p => p.X), clipWorld.Max(p => p.Y));
            BlockTableRecord content = NewBlock();
            Vector2 origin = source.Grid?.Origin ?? Vector2.Zero;
            double angle = source.Grid?.Angle ?? 0;
            if (template != null && (template.Overlay == ViewOverlays.Floor || template.Overlay == ViewOverlays.Ceiling))
            {
                List<Vector2> local = clipWorld.Select(p => ViewRendererMath.ToLocal(p, origin, angle)).ToList();
                AddRoomOverlay(content, new ScenarioView { LevelId = source.Room.LevelId }, template.Overlay, origin, angle,
                    new Vector2(local.Min(p => p.X), local.Min(p => p.Y)), new Vector2(local.Max(p => p.X), local.Max(p => p.Y)));
            }

            ObjectIdCollection ids = CollectDeploySources(min, max, self, template);
            if (ids.Count > 0)
            {
                using (var mapping = new IdMapping())
                {
                    _db.DeepCloneObjects(ids, content.ObjectId, mapping, false);
                }
            }

            var nested = new BlockReference(Point3d.Origin, content.ObjectId);
            nested.SetDatabaseDefaults(_db);
            nested.LayerId = _db.LayerZero;
            Vector2 shift = view.Offset - view.ModelOrigin;
            nested.TransformBy(Matrix3d.Displacement(new Vector3d(shift.X, shift.Y, 0))
                * Matrix3d.Rotation(-angle, Vector3d.ZAxis, Point3d.Origin)
                * Matrix3d.Displacement(Point3d.Origin - origin.ToPoint3d()));
            _tr.AppendTo(block, nested);
            Clip(nested, clipWorld);
        }

        /// <summary>Đối tượng Model (cấp ngoài cùng, trừ khung) có khung bao giao vùng; có kịch bản → chỉ hạng mục kịch bản chọn.</summary>
        private ObjectIdCollection CollectDeploySources(Vector2 min, Vector2 max, ObjectId self, ViewTemplate? template)
        {
            var ids = new ObjectIdCollection();
            var table = (BlockTable)_tr.GetObject(_db.BlockTableId, OpenMode.ForRead);
            var model = (BlockTableRecord)_tr.GetObject(table[BlockTableRecord.ModelSpace], OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (id == self || !(_tr.GetObject(id, OpenMode.ForRead) is Entity entity) || !entity.Visible)
                {
                    continue;
                }

                DataEnvelope? envelope = entity.ExtensionDictionary.IsNull ? null : EnvelopeStore.Read(_tr, entity);
                string category = ViewCategories.ForDataType(envelope?.Type) ?? EntityCategory(entity);
                if (category.Length == 0 || (template != null && !template.Includes(category)))
                {
                    continue;
                }

                Extents3d? bounds;
                try
                {
                    bounds = entity.Bounds;
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    continue;
                }

                if (bounds is Extents3d e && e.MaxPoint.X >= min.X && e.MinPoint.X <= max.X && e.MaxPoint.Y >= min.Y && e.MinPoint.Y <= max.Y)
                {
                    ids.Add(id);
                }
            }

            return ids;
        }

        /// <summary>Nét / tô / chữ / dim thật / ký hiệu cos / tên của một hình (Core đã xếp chỗ; cộng <see cref="RoomViewDrawing.Offset"/>).</summary>
        private void DrawDeployView(BlockTableRecord block, RoomViewDrawing view, RoomDeploy deploy, double t)
        {
            Vector2 o = view.Offset;
            ObjectId edge = Layer(LayerIds.WallEdge);
            ObjectId fill = Layer(LayerIds.WallHatch);
            ObjectId text = Layer(LayerIds.Text);
            ObjectId axis = Layer(LayerIds.WallAxis);
            bool elevation = view.Kind == RoomViewDrawing.ElevationKind;
            foreach (DeployLine line in view.Lines.Where(l => !l.PreviewOnly))
            {
                var segment = new Segment2(line.Line.Start + o, line.Line.End + o);
                switch (line.Kind)
                {
                    case DeployStroke.Cut:
                        AddWeighted(block, EntityFactory.CreateLine(segment), edge, LineWeight.LineWeight050);
                        break;
                    case DeployStroke.Visible:
                        AddWeighted(block, EntityFactory.CreateLine(segment), edge, LineWeight.LineWeight018);
                        break;
                    case DeployStroke.Hidden:
                        AddWeighted(block, EntityFactory.CreateLine(segment), axis, LineWeight.LineWeight013);
                        break;
                    default:
                        AddWeighted(block, EntityFactory.CreateLine(segment), elevation ? edge : text, LineWeight.LineWeight013);
                        break;
                }
            }

            foreach (List<Vector2> polygon in view.Fills)
            {
                List<Vector2> placed = polygon.Select(p => p + o).ToList();
                if (!elevation && placed.Count == 3)
                {
                    Add(block, new Solid(placed[0].ToPoint3d(), placed[1].ToPoint3d(), placed[2].ToPoint3d(), placed[2].ToPoint3d()), text); // mũi tên ký hiệu mặt đứng
                    continue;
                }

                try
                {
                    _tr.AppendHatch(block, new[] { (IReadOnlyList<Vector2>)placed }, "SOLID", 1, fill);
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    // Vùng quá nhỏ: bỏ tô, vẫn có viền.
                }
            }

            foreach ((Vector2 center, double radius) in view.Circles)
            {
                Add(block, new Circle((center + o).ToPoint3d(), Vector3d.ZAxis, radius), text);
            }

            foreach (DeployText label in view.Texts)
            {
                var dbText = new DBText
                {
                    TextString = label.Text,
                    Height = label.Height,
                    Rotation = label.Rotation,
                    HorizontalMode = TextHorizontalMode.TextCenter,
                    VerticalMode = TextVerticalMode.TextVerticalMid,
                };
                Add(block, dbText, text);
                dbText.AlignmentPoint = (label.At + o).ToPoint3d();
                dbText.AdjustAlignment(_db);
            }

            if (view.Dims.Count > 0)
            {
                ObjectId style = EnsureDimStyle(deploy.Scale > 0 ? deploy.Scale : RoomDeploy.DefaultScale);
                ObjectId dimLayer = Layer(LayerIds.Dim);
                foreach (DimLine dim in view.Dims)
                {
                    Vector2 a = dim.A + o;
                    Vector2 b = dim.B + o;
                    double rotation = (b - a).Angle;
                    var dimension = new RotatedDimension(rotation, a.ToPoint3d(), b.ToPoint3d(), ((a + b) / 2).ToPoint3d(), string.Empty, style);
                    Add(block, dimension, dimLayer);
                    dimension.DimensionStyle = style; // SetDatabaseDefaults (trong Add) đặt về kiểu hiện hành
                    dimension.Dimtix = true;
                    dimension.RecomputeDimensionBlock(true);
                }
            }

            foreach (DeployMark mark in view.Marks)
            {
                AddMarkSymbol(block, mark.At + o, mark.Cos, mark.Name, text);
            }

            if (view.TitleLayout is PlanTitleLayout title)
            {
                AddText(block, title.Title, title.TitleCenter + o, title.TitleHeight, text, centered: true);
                var underline = new Segment2(title.Underline.Start + o, title.Underline.End + o);
                Add(block, EntityFactory.CreateLine(underline), text);
                Vector2 down = new Vector2(0, title.TitleHeight * 0.12);
                Add(block, EntityFactory.CreateLine(new Segment2(underline.Start - down, underline.End - down)), text);
                if (title.ScaleText.Length > 0)
                {
                    AddText(block, title.ScaleText, title.ScaleCenter + o, title.ScaleHeight, text, centered: true);
                }
            }
        }
    }
}
