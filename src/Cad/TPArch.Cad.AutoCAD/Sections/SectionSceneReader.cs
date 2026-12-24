using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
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
        private readonly Dictionary<ObjectId, (string Kind, List<Vector2> Outline)> _parts = new Dictionary<ObjectId, (string, List<Vector2>)>();
        private readonly Dictionary<ObjectId, int> _layers = new Dictionary<ObjectId, int>();
        private readonly HashSet<string> _skipped;
        private readonly HashSet<string> _structural;

        private SectionSceneReader(ProjectSettings settings)
        {
            _skipped = Names(settings, nameof(DeployStroke.Frame), DeployLayers.Dim, DeployLayers.Text, DeployLayers.Hatch);
            _structural = Names(settings, DeployLayers.Slab, DeployLayers.Beam, DeployLayers.Column);
        }

        public SectionScene Scene { get; } = new SectionScene();

        /// <summary>Cấu kiện vẽ rời đang có: loại + nét bao (sàn vẽ sau thì dầm, cột, tường nhường phần nằm trong nó).</summary>
        public IReadOnlyDictionary<ObjectId, (string Kind, List<Vector2> Outline)> Parts => _parts;

        /// <summary>Đúng chỗ này đã có cấu kiện cùng loại, cùng hình (bấm hai lần một chỗ không được sinh nét trùng).</summary>
        public bool Has(string kind, IReadOnlyList<Vector2> outline) => _parts.Values.Any(p => p.Kind == kind && SectionShapes.Same(p.Outline, outline));

        public static SectionSceneReader Read(Transaction tr, Database db, ProjectSettings settings)
        {
            var reader = new SectionSceneReader(settings);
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

        /// <summary>Thêm món vừa vẽ (hoặc thay hình món vừa sửa).</summary>
        public void Put(ObjectId id, IReadOnlyList<Vector2> outline, string kind)
        {
            Remove(id);
            int source = Scene.AddShape(outline, true, kind);
            _sources[id] = source;
            _parts[id] = (kind, outline.ToList());
        }

        public void Remove(ObjectId id)
        {
            _parts.Remove(id);
            if (_sources.TryGetValue(id, out int source))
            {
                Scene.Remove(source);
                _sources.Remove(id);
            }
        }

        private void AddEntity(Transaction tr, Entity entity)
        {
            int state = State(tr, entity.LayerId);
            if (!entity.Visible || state < 0)
            {
                return;
            }

            if (entity is Line line)
            {
                Scene.AddShape(new[] { line.StartPoint.ToVector2(), line.EndPoint.ToVector2() }, false);
                return;
            }

            var polyline = (Polyline)entity;
            string kind = string.Empty;
            bool part = false;
            if (LayerLinetypeScales.HasToolData(polyline))
            {
                if (SectionEntities.ReadMark(polyline) is SectionMark mark)
                {
                    kind = mark.Kind;
                    part = true;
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
            if (part && source > 0)
            {
                _sources[polyline.ObjectId] = source;
                _parts[polyline.ObjectId] = (kind, PolylineShapes.Vertices(polyline));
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
                if (!entity.Visible || State(tr, entity.LayerId) < 0)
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
