using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Interop;
using TPArch.Module.Project.Services;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Quét lưới theo layer, xuyên block / xref (người dùng 13/12, spec free-drawing "Quét lưới theo layer"): trước khi quét, bấm nét trục (kể cả nét trong block / xref) để lấy
    /// layer; quét chọn → chỉ nét trên layer đã chọn thành trục — nét ở Model và nét trong bản chèn được chọn (đọc lồng, toạ độ thật; chỉ phần nằm trong khung quét).
    /// Layer nhớ trên máy (Enter ngay = dùng lại). Chưa chọn layer = như trước (mọi layer, chỉ nét ở Model).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Khóa ToolState: layer trục chọn lần trước (cách nhau bằng xuống dòng).</summary>
        internal const string ScanLayersKey = "grid.scan.layers";

        private const string KeywordAllLayers = "AllLayers";

        /// <summary>Độ sâu block lồng tối đa khi đọc nét (xref trong xref…).</summary>
        private const int ScanMaxDepth = 8;

        /// <summary>Layer nhớ lần trước còn có trong bản vẽ này (layer xref "XREF|TEN" chỉ có khi xref đang nạp).</summary>
        private static List<string> RememberedScanLayers(Database db, string key = ScanLayersKey)
        {
            string saved = TPArch.UI.State.ToolState.GetString(key, string.Empty);
            List<string> names = saved.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(n => n.Trim()).Where(n => n.Length > 0).ToList();
            if (names.Count == 0)
            {
                return names;
            }

            return db.Run(tr =>
            {
                var table = (LayerTable)tr.GetObject(db.LayerTableId, OpenMode.ForRead);
                return names.Where(table.Has).ToList();
            });
        }

        /// <summary>
        /// Bấm nét trục để lấy layer (nét trong block / xref → layer của chính nét đó; nét layer "0" → layer bản chèn chứa nó) tới khi Enter. X = bỏ hết (quét mọi layer).
        /// false = Esc.
        /// </summary>
        /// <param name="what">Nét cần bấm — "nét trục" (Quét lưới) / "nét cao độ" (Quét cao độ, 13/12).</param>
        private static bool AskScanLayers(Editor ed, Database db, List<string> layers, string what = "nét trục")
        {
            while (true)
            {
                var options = new PromptNestedEntityOptions($"\nBấm {what} để chọn layer ({GridScan.Describe(layers)}), Enter = quét") { AllowNone = true };
                options.Keywords.AddKey(KeywordAllLayers, "X", "Mọi layer"); // không dùng L / A: lời nhắc chọn đối tượng hiểu L = Last, A = Add
                PromptNestedEntityResult picked = ed.GetNestedEntity(options);
                if (picked.Status == PromptStatus.Keyword)
                {
                    layers.Clear();
                    continue;
                }

                if (picked.Status == PromptStatus.None)
                {
                    return true;
                }

                if (picked.Status != PromptStatus.OK)
                {
                    return false;
                }

                string layer = db.Run(tr => tr.GetObject(picked.ObjectId, OpenMode.ForRead) is Entity entity
                    ? PartnerBaseReader.EffectiveLayer(tr, entity, picked.GetContainers())
                    : string.Empty);
                if (layer.Length == 0)
                {
                    continue;
                }

                if (layers.Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase)))
                {
                    ed.WriteMessage($"\nTP-Arch: layer {layer} (đã chọn).");
                    continue;
                }

                layers.Add(layer);
                ed.WriteMessage($"\nTP-Arch: layer {layer}.");
            }
        }

        /// <summary>
        /// Khung quét (cửa sổ / cắt / đa giác) đã chọn từng đối tượng, toạ độ thật — nét trong bản chèn chỉ lấy phần chạm khung đã chọn nó. Bản chèn bấm chọn trực tiếp = không khung
        /// (lấy cả bản chèn).
        /// </summary>
        private static Dictionary<ObjectId, List<IReadOnlyList<Vector2>>> ScanRegions(SelectionSet selection)
        {
            var regions = new Dictionary<ObjectId, List<IReadOnlyList<Vector2>>>();
            foreach (SelectedObject item in selection)
            {
                if (item is null)
                {
                    continue;
                }

                if (!regions.TryGetValue(item.ObjectId, out List<IReadOnlyList<Vector2>>? own))
                {
                    regions[item.ObjectId] = own = new List<IReadOnlyList<Vector2>>();
                }

                if (item is CrossingOrWindowSelectedObject window)
                {
                    List<Vector2> region = GridScan.Region(window.GetPickPoints().Select(p => new Vector2(p.PointOnLine.X, p.PointOnLine.Y)).ToList());
                    if (region.Count >= 3)
                    {
                        own.Add(region);
                    }
                }
            }

            return regions;
        }

        /// <summary>
        /// Đọc nét trên <paramref name="layers"/> trong bản chèn (lồng nhau, xref đã nạp), toạ độ thật, chỉ nét chạm <paramref name="regions"/>. Bỏ block của tool, layout, xref chưa
        /// nạp. Trả số nét không đọc được (bản chèn kéo giãn lệch làm cung / polyline không giữ hình).
        /// </summary>
        private static int ReadNestedCurves(Transaction tr, BlockReference reference, Matrix3d outer, string parentLayer, int depth, IReadOnlyCollection<string> layers,
            IReadOnlyList<IReadOnlyList<Vector2>> regions, List<Curve2> found)
        {
            if (depth > ScanMaxDepth || !reference.Visible)
            {
                return 0;
            }

            var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
            if (block.IsLayout || ToolBlockNames.IsTool(block.Name) || (block.IsFromExternalReference && !block.IsResolved))
            {
                return 0;
            }

            Matrix3d inner = outer * reference.BlockTransform;
            int failed = 0;
            foreach (ObjectId id in block)
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity child) || !child.Visible || child is AttributeDefinition)
                {
                    continue;
                }

                string layer = string.Equals(child.Layer, "0", StringComparison.Ordinal) ? parentLayer : child.Layer;
                if (child is BlockReference nested)
                {
                    failed += ReadNestedCurves(tr, nested, inner, layer, depth + 1, layers, regions, found);
                    continue;
                }

                if (!(child is Curve) || !GridScan.Accepts(layers, layer))
                {
                    continue;
                }

                Entity? copy = null;
                try
                {
                    copy = child.GetTransformedCopy(inner);
                    var read = new List<Curve2>();
                    if (ReadCurve(copy, read))
                    {
                        found.AddRange(read.Where(c => GridScan.InRegions(c, regions)));
                    }
                }
                catch (Autodesk.AutoCAD.Runtime.Exception)
                {
                    failed++; // cung / polyline trong bản chèn kéo giãn lệch (eCannotScaleNonUniformly)
                }
                finally
                {
                    copy?.Dispose();
                }
            }

            return failed;
        }
    }
}
