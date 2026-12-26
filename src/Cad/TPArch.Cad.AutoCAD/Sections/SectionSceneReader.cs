using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD.Interior;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using Vector2 = TPArch.Core.Geometry.Vector2;

namespace TPArch.Cad.AutoCAD.Sections
{
    /// <summary>
    /// Đọc MỘT lần nét quanh chỗ vẽ mặt cắt / mặt đứng cho <see cref="SectionScene"/> (AGENTS.md mục 33): cấu kiện vẽ rời, nét sàn / dầm / cột của hình triển khai, hình kín trên layer kết cấu,
    /// mọi LINE / polyline CAD thường và nét trong xref — tường tự chạm sàn, dầm tự treo dưới sàn trên bất kỳ bản vẽ nào, kể cả của đối tác. Chỉ đọc.
    /// </summary>
    public sealed class SectionSceneReader
    {
        private const int MaxDepth = 3;

        private static readonly RXClass LineClass = RXObject.GetClass(typeof(Line));
        private static readonly RXClass PolylineClass = RXObject.GetClass(typeof(Polyline));
        private static readonly RXClass ReferenceClass = RXObject.GetClass(typeof(BlockReference));

        private readonly Dictionary<ObjectId, int> _sources = new Dictionary<ObjectId, int>();
        private readonly Dictionary<int, ObjectId> _ids = new Dictionary<int, ObjectId>();
        private readonly Dictionary<ObjectId, (string Kind, List<Vector2> Outline)> _parts = new Dictionary<ObjectId, (string, List<Vector2>)>();
        private readonly Dictionary<ObjectId, int> _plain = new Dictionary<ObjectId, int>(); // nét CAD thường: "Từ nét" lấy đi thì không còn là nét để chạm
        private readonly Dictionary<ObjectId, int> _layers = new Dictionary<ObjectId, int>();
        private readonly HashSet<string> _skipped;
        private readonly HashSet<string> _structural;
        private readonly Extents3d? _region;
        private readonly bool _walls;

        private SectionSceneReader(ProjectSettings settings, Extents3d? region, bool walls)
        {
            _region = region;
            _walls = walls;
            _skipped = Names(settings, nameof(DeployStroke.Frame), DeployLayers.Dim, DeployLayers.Text, DeployLayers.Hatch);
            _structural = Names(settings, DeployLayers.Slab, DeployLayers.Beam, DeployLayers.Column);
        }

        public SectionScene Scene { get; } = new SectionScene();

        /// <summary>Cấu kiện vẽ rời đang có: loại + nét bao (sàn vẽ sau thì dầm, cột, tường nhường phần nằm trong nó).</summary>
        public IReadOnlyDictionary<ObjectId, (string Kind, List<Vector2> Outline)> Parts => _parts;

        /// <summary>Đúng chỗ này đã có cấu kiện cùng loại, cùng hình (bấm hai lần một chỗ không được sinh nét trùng).</summary>
        public bool Has(string kind, IReadOnlyList<Vector2> outline) => _parts.Values.Any(p => p.Kind == kind && SectionShapes.Same(p.Outline, outline));

        /// <summary>Số thứ tự của một món trong <see cref="SectionScene.Walls"/>; không phải cấu kiện vẽ rời → 0.</summary>
        public int KeyOf(ObjectId id) => _sources.TryGetValue(id, out int source) ? source : 0;

        /// <summary>Món mang số thứ tự này trong <see cref="SectionScene.Walls"/>.</summary>
        public ObjectId IdOf(int key) => _ids.TryGetValue(key, out ObjectId id) ? id : ObjectId.Null;

        /// <param name="region">Chỉ đọc quanh chỗ này (người dùng vừa sửa một cửa: khỏi đọc cả bản vẽ); null = tất cả.</param>
        /// <param name="walls">Đọc cả dữ liệu tường, cửa, hốc vào <see cref="SectionScene.Walls"/> (chỉ khi cần khoét / liền tường).</param>
        public static SectionSceneReader Read(Transaction tr, Database db, ProjectSettings settings, Extents3d? region = null, bool walls = false)
        {
            var reader = new SectionSceneReader(settings, region, walls);
            var space = (BlockTableRecord)tr.GetObject(db.CurrentSpaceId, OpenMode.ForRead);
            foreach (ObjectId id in space)
            {
                if (id.IsErased)
                {
                    continue;
                }

                if (id.ObjectClass.IsDerivedFrom(ReferenceClass))
                {
                    var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                    if (reference.Visible && reader.State(tr, reference.LayerId) >= 0 && tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord definition
                        && definition.IsFromExternalReference && definition.IsResolved)
                    {
                        reader.AddXref(tr, definition, reference.BlockTransform, 1);
                    }
                }
                else if (id.ObjectClass.IsDerivedFrom(LineClass) || id.ObjectClass.IsDerivedFrom(PolylineClass))
                {
                    reader.AddEntity(tr, (Entity)tr.GetObject(id, OpenMode.ForRead));
                }
            }

            return reader;
        }

        /// <summary>Nạp (lại) món vừa vẽ / vừa sửa, nét CAD vừa trả về, đúng như đang có trên bản vẽ; đã xóa thì bỏ.</summary>
        public void Put(Transaction tr, ObjectId id)
        {
            Remove(id);
            if (id.IsNull || !(tr.GetObject(id, OpenMode.ForRead, true) is Entity entity) || entity.IsErased)
            {
                return;
            }

            if (entity is Polyline polyline && SectionEntities.ReadMark(polyline) is SectionMark mark)
            {
                Keep(tr, polyline, mark.Kind, AddPolyline(polyline, Matrix3d.Identity, mark.Kind));
            }
            else if (entity is Line || entity is Polyline)
            {
                AddEntity(tr, entity);
            }
        }

        public void Remove(ObjectId id)
        {
            _parts.Remove(id);
            if (_sources.TryGetValue(id, out int source))
            {
                Scene.Remove(source);
                Scene.Walls.Remove(source);
                _sources.Remove(id);
                _ids.Remove(source);
            }

            if (_plain.TryGetValue(id, out int plain))
            {
                Scene.Remove(plain);
                _plain.Remove(id);
            }
        }

        private void Keep(Transaction tr, Polyline polyline, string kind, int source)
        {
            if (source <= 0)
            {
                return;
            }

            _sources[polyline.ObjectId] = source;
            _ids[source] = polyline.ObjectId;
            List<Vector2> outline = PolylineShapes.Vertices(polyline);
            _parts[polyline.ObjectId] = (kind, outline);
            if (_walls && (kind == SolidKinds.Wall || SectionHoleKinds.Is(kind)) && polyline.Closed && !PolylineShapes.HasArc(polyline) && SectionEntities.ReadActual(tr, polyline) is SectionPart part)
            {
                Scene.Walls.Put(source, part, outline);
            }

            if (kind == SectionCeilingKinds.Ceiling && polyline.Closed && SectionEntities.ReadActual(tr, polyline) is SectionPart ceiling)
            {
                Scene.Ceilings[source] = (ceiling, SectionCeilings.Flat(PolylineShapes.Loop(polyline), ceiling.Ceiling?.Zoom ?? 1)); // công cụ trần thêm giật cấp, khe vào đúng trần này
            }
        }

        private bool Outside(Entity entity) => Outside(entity, Matrix3d.Identity);

        private bool Outside(Entity entity, Matrix3d transform)
        {
            if (!(_region is Extents3d region))
            {
                return false;
            }

            try
            {
                Extents3d box = entity.GeometricExtents;
                box.TransformBy(transform);
                return box.MaxPoint.X < region.MinPoint.X || box.MinPoint.X > region.MaxPoint.X || box.MaxPoint.Y < region.MinPoint.Y || box.MinPoint.Y > region.MaxPoint.Y;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return true; // không có khung bao: không có nét
            }
        }

        private void AddEntity(Transaction tr, Entity entity)
        {
            int state = State(tr, entity.LayerId);
            if (!entity.Visible || state < 0 || Outside(entity))
            {
                return;
            }

            if (entity is Line line)
            {
                _plain[line.ObjectId] = Scene.AddShape(new[] { line.StartPoint.ToVector2(), line.EndPoint.ToVector2() }, false);
                return;
            }

            var polyline = (Polyline)entity;
            if (MoldingEntities.IsCarrier(polyline) || MoldingEntities.PartOwner(polyline) != 0)
            {
                return; // chỉ, len nằm trong góc phòng: không phải trần, sàn hay mặt tường
            }

            string kind = string.Empty;
            bool part = false;
            if (LayerLinetypeScales.HasToolData(polyline))
            {
                if (SectionEntities.ReadMark(polyline) is SectionMark mark)
                {
                    kind = mark.Kind;
                    part = true;
                }
                else if (SectionEntities.ReadFollower(polyline) is SectionFollower follower && SectionBits.IsBit(follower.Side))
                {
                    return; // khung cửa, lanh tô, vữa bọc, khung xương trần, dây LED: nét đi theo, không phải thứ để chạm hay dóng
                }
                else if (polyline.Closed && DeployTags.Read(polyline) is DeployTag tag)
                {
                    kind = KindOfRole(tag.Role);
                }
            }
            else if (polyline.Closed && state > 0)
            {
                kind = SectionShapes.GuessKind(PolylineShapes.Vertices(polyline));
            }

            int source = AddPolyline(polyline, Matrix3d.Identity, kind);
            if (part)
            {
                Keep(tr, polyline, kind, source);
            }
            else
            {
                _plain[polyline.ObjectId] = source;
            }
        }

        private int AddPolyline(Polyline polyline, Matrix3d transform, string kind)
        {
            if (polyline.NumberOfVertices < 2)
            {
                return 0;
            }

            List<Vector2> points = Enumerable.Range(0, polyline.NumberOfVertices).Select(i => polyline.GetPoint3dAt(i).TransformBy(transform).ToVector2()).ToList();
            if (!polyline.HasBulges)
            {
                return Scene.AddShape(points, polyline.Closed, kind);
            }

            int source = Scene.NewSource();
            int count = polyline.Closed ? points.Count : points.Count - 1;
            for (int i = 0; i < count; i++)
            {
                if (Math.Abs(polyline.GetBulgeAt(i)) < 1e-6)
                {
                    Scene.Add(new SectionEdge(new Segment2(points[i], points[(i + 1) % points.Count]), source, kind)); // hình có cung: chỉ dò đoạn thẳng
                }
            }

            return source;
        }

        private void AddXref(Transaction tr, BlockTableRecord definition, Matrix3d transform, int depth)
        {
            foreach (ObjectId id in definition)
            {
                if (id.IsErased)
                {
                    continue;
                }

                if (id.ObjectClass.IsDerivedFrom(ReferenceClass))
                {
                    if (depth < MaxDepth && tr.GetObject(id, OpenMode.ForRead) is BlockReference nested && nested.Visible
                        && tr.GetObject(nested.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord inner && inner.IsFromExternalReference && inner.IsResolved)
                    {
                        AddXref(tr, inner, transform * nested.BlockTransform, depth + 1);
                    }

                    continue;
                }

                bool isLine = id.ObjectClass.IsDerivedFrom(LineClass);
                if (!isLine && !id.ObjectClass.IsDerivedFrom(PolylineClass))
                {
                    continue;
                }

                var entity = (Entity)tr.GetObject(id, OpenMode.ForRead);
                if (!entity.Visible || State(tr, entity.LayerId) < 0 || Outside(entity, transform))
                {
                    continue;
                }

                if (entity is Line line)
                {
                    Scene.AddShape(new[] { line.StartPoint.TransformBy(transform).ToVector2(), line.EndPoint.TransformBy(transform).ToVector2() }, false);
                }
                else if (entity is Polyline polyline)
                {
                    AddPolyline(polyline, transform, string.Empty);
                }
            }
        }

        private static string KindOfRole(string role)
        {
            switch (role)
            {
                case DeployLayers.Slab:
                    return SolidKinds.Slab;
                case DeployLayers.Beam:
                    return SolidKinds.Beam;
                case DeployLayers.Column:
                    return SolidKinds.Column;
                default:
                    return string.Empty;
            }
        }

        /// <summary>−1 = bỏ qua (tắt, đóng băng, layer dim / chữ / khung); 1 = layer kết cấu; 0 = layer thường.</summary>
        private int State(Transaction tr, ObjectId layerId)
        {
            if (!_layers.TryGetValue(layerId, out int state))
            {
                state = 0;
                if (tr.GetObject(layerId, OpenMode.ForRead) is LayerTableRecord layer)
                {
                    state = layer.IsOff || layer.IsFrozen || _skipped.Contains(layer.Name) ? -1 : _structural.Contains(layer.Name) ? 1 : 0;
                }

                _layers[layerId] = state;
            }

            return state;
        }

        private static HashSet<string> Names(ProjectSettings settings, params string[] roles) =>
            new HashSet<string>(roles.Select(r => RoleLayers.Name(settings, r)), StringComparer.OrdinalIgnoreCase);
    }
}
