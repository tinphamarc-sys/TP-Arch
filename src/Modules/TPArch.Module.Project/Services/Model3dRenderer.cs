using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mô hình 3D (R5c, spec docs/specs/project/model-3d.md): block (gốc = giao trục đầu của các mặt bằng) chứa khối đặc kéo từ đường bao
    /// mặt bằng của tường / cột / dầm / sàn MỌI tầng (ghép tầng theo toạ độ lưới + cos thật). Tường có cửa cắt thành khúc (Core
    /// <see cref="Model3dRules.Prisms"/>) — không dùng Boolean. ⟳ = dựng lại.
    /// </summary>
    internal sealed partial class ViewRenderer
    {
        public ObjectId CreateModel3d(Model3dView view, Point3d position)
        {
            BlockTableRecord block = NewBlock();
            var reference = new BlockReference(position, block.ObjectId);
            reference.SetDatabaseDefaults(_db);
            reference.LayerId = _db.LayerZero;
            ObjectId id = _tr.AppendToCurrentSpace(_db, reference);
            reference.SetByLayer();
            FillModel3d(block, view);
            EnvelopeStore.Write(_tr, reference, Model3dStorage.Serializer.Wrap(view));
            return id;
        }

        /// <summary>Dựng lại. Giữ vị trí / góc người dùng đặt; bản COPY dùng chung block → tách block riêng.</summary>
        public void UpdateModel3d(BlockReference reference, Model3dView view)
        {
            var block = (BlockTableRecord)_tr.GetObject(reference.BlockTableRecord, OpenMode.ForWrite);
            int users = block.GetBlockReferenceIds(true, false).Cast<ObjectId>().Count(i => !i.IsErased);
            if (users > 1)
            {
                block = NewBlock();
                reference.BlockTableRecord = block.ObjectId;
            }
            else
            {
                Clear(block);
            }

            FillModel3d(block, view);
            reference.ScaleFactors = new Scale3d(1);
            reference.RecordGraphicsModified(true);
        }

        /// <summary>Số khối đặc theo loại của lần dựng gần nhất (cho dòng lệnh).</summary>
        public Dictionary<string, int> LastModelCounts { get; } = new Dictionary<string, int>();

        private void FillModel3d(BlockTableRecord block, Model3dView view)
        {
            LastModelCounts.Clear();
            List<SectionSolid> solids = LocalSolids(useGrids: AllGrids().Any(), out int skipped);
            if (skipped > 0)
            {
                Warnings.Add($"Mô hình 3D: {skipped} cấu kiện nằm ngoài mọi lưới trục — không dựng.");
            }

            var layers = new Dictionary<string, ObjectId>();
            int failed = 0;
            foreach (SectionSolid solid in solids.Where(s => view.Includes(s.Kind)))
            {
                if (!layers.TryGetValue(solid.Kind, out ObjectId layer))
                {
                    layer = KindLayer(solid.Kind);
                    layers[solid.Kind] = layer;
                }

                foreach (Prism prism in Model3dRules.Prisms(solid))
                {
                    Solid3d? body = Extrude(prism);
                    if (body is null)
                    {
                        failed++;
                        continue;
                    }

                    Add(block, body, layer);
                    LastModelCounts[prism.Kind] = LastModelCounts.TryGetValue(prism.Kind, out int n) ? n + 1 : 1;
                }
            }

            if (failed > 0)
            {
                Warnings.Add($"Mô hình 3D: {failed} khối không dựng được (đường bao tự cắt / quá nhỏ) — xem lại sàn / tường đó.");
            }
        }

        /// <summary>Kéo đường bao từ cos đáy lên cos đỉnh. Lỗi (đa giác tự cắt…) → null.</summary>
        private Solid3d? Extrude(Prism prism)
        {
            if (prism.Footprint.Count < 3 || prism.Height < SectionCutter.Tol || prism.Area < 1)
            {
                return null;
            }

            DBObjectCollection? regions = null;
            var outline = new Polyline();
            try
            {
                for (int i = 0; i < prism.Footprint.Count; i++)
                {
                    outline.AddVertexAt(i, new Point2d(prism.Footprint[i].X, prism.Footprint[i].Y), 0, 0, 0);
                }

                outline.Closed = true;
                outline.Elevation = prism.Bottom;
                regions = Region.CreateFromCurves(new DBObjectCollection { outline });
                if (regions.Count == 0)
                {
                    return null;
                }

                var solid = new Solid3d();
                solid.SetDatabaseDefaults(_db);
                solid.Extrude((Region)regions[0], prism.Height, 0);
                return solid;
            }
            catch (Autodesk.AutoCAD.Runtime.Exception)
            {
                return null;
            }
            finally
            {
                outline.Dispose();
                if (regions != null)
                {
                    foreach (DBObject region in regions)
                    {
                        region.Dispose();
                    }
                }
            }
        }

        private ObjectId KindLayer(string kind)
        {
            switch (kind)
            {
                case SolidKinds.Column:
                    return Layer(LayerIds.Column);
                case SolidKinds.Beam:
                    return Layer(LayerIds.Beam);
                case SolidKinds.Slab:
                    LayerDefinition slab = _settings.FindLayer(LayerIds.Slab) ?? LayerIds.SlabFallback;
                    return SymbolTables.EnsureLayer(_tr, _db, slab);
                default:
                    return Layer(LayerIds.WallEdge);
            }
        }

        /// <summary>
        /// Khối đứng của mọi tường / cột / dầm / sàn trong Model. <paramref name="useGrids"/>: mỗi cấu kiện gán cho lưới có khung bao chứa
        /// tâm của nó và đổi sang toạ độ lưới đó (ghép các tầng vẽ ở các mặt bằng khác nhau); không thuộc lưới nào → bỏ, đếm vào
        /// <paramref name="skipped"/>. Không dùng lưới → toạ độ thật.
        /// </summary>
        private List<SectionSolid> LocalSolids(bool useGrids, out int skipped)
        {
            if (_model != null)
            {
                _model.LocalSolids ??= new Dictionary<bool, (List<SectionSolid> Solids, int Skipped)>();
                if (!_model.LocalSolids.TryGetValue(useGrids, out (List<SectionSolid> Solids, int Skipped) known))
                {
                    known = (ScanLocalSolids(useGrids, out int missed), missed);
                    _model.LocalSolids[useGrids] = known;
                }

                skipped = known.Skipped;
                return new List<SectionSolid>(known.Solids);
            }

            return ScanLocalSolids(useGrids, out skipped);
        }

        private List<SectionSolid> ScanLocalSolids(bool useGrids, out int skipped)
        {
            skipped = 0;
            var result = new List<SectionSolid>();
            double radius = GridRenderer.BubbleRadius(_settings);
            List<(PlacedGrid Grid, Func<Vector2, bool> Inside)> grids = useGrids
                ? AllGrids().Select(g => (g.Grid, ViewRules.Containment(g.Grid, radius))).ToList() // khung bao tính một lần mỗi lưới
                : new List<(PlacedGrid Grid, Func<Vector2, bool> Inside)>();
            foreach (List<SectionSolid> group in ReadSolids())
            {
                if (group.Count == 0)
                {
                    continue;
                }

                if (!useGrids)
                {
                    result.AddRange(group);
                    continue;
                }

                Vector2 at = group[0].Centroid;
                PlacedGrid? owner = grids.FirstOrDefault(g => g.Inside(at)).Grid;
                if (owner is null)
                {
                    skipped++;
                    continue;
                }

                result.AddRange(group.Select(s => s.Map(p => ToLocal(p, owner.Origin, owner.Angle))));
            }

            return result;
        }
    }
}
