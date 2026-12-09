using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.UI.State;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// <c>TPA_XREF_GRID</c> — lưới trục tool từ nét trục + bóng trục của mặt bằng đối tác (chuẩn hóa xref chặng X4, spec <c>docs/specs/project/xref-normalize.md</c> câu 4, 8):
    /// bấm nét trục mẫu (mọi nét cùng layer; nhiều layer được) và bóng trục mẫu (block — tên trục = chữ trong bóng), X xóa layer đã hút → nét trục thẳng về lưới 1 mm của tường
    /// (<see cref="XrefGrid.Snap"/>) → gợi ý nhóm như "Nét CAD → trục" (<see cref="GridCurves.Import"/>) → tên theo bóng (<see cref="XrefGrid.ApplyNames"/>) → hình tạm cam →
    /// [V Vẽ / H Hủy] → lưới chung của bản vẽ + lưới tool đúng chỗ nét cũ; xóa nét trục + bóng cũ. Bấm Xong trong tab xref: file tổng chưa có lưới → lưới này thành lưới chung dự án.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string XrefGridLayersKey = "xref.grid.layers";
        private const string XrefGridBubblesKey = "xref.grid.bubbles";

        [CommandMethod(ProjectCommandNames.XrefGrid)]
        public void XrefGridCommand()
        {
            Run("dựng lưới từ nét đối tác", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                List<(ObjectId Id, PlacedGrid Grid)> blocks = db.Run(tr => GridReader.All(tr, db));
                if (blocks.Count > 0)
                {
                    ed.WriteMessage("\nTP-Arch: bản vẽ đã có lưới trục tool — thêm trục bằng bảng lưới (＋ Thêm từ nét CAD…).");
                    return;
                }

                List<string> layers = Split(ToolState.GetString(XrefGridLayersKey));
                List<string> bubbleNames = Split(ToolState.GetString(XrefGridBubblesKey));
                if (!AskGridSamples(ed, db, layers, bubbleNames))
                {
                    return;
                }

                ToolState.SetString(XrefGridLayersKey, NormalizeLayers.Format(layers));
                ToolState.SetString(XrefGridBubblesKey, NormalizeLayers.Format(bubbleNames));
                if (!(NormalizeScope.Ask(ed) is NormalizeScope scope)) // V7-2: chỉ nét / bóng trục vừa quét chọn
                {
                    return;
                }

                var skipped = new List<string>();
                (List<ObjectId> lineIds, List<Curve2> curves, List<(ObjectId Id, Vector2 Point, string Name)> bubbles, List<Wall> walls) = db.Run(tr =>
                {
                    var ids = new List<ObjectId>();
                    var found = new List<(ObjectId, Vector2, string)>();
                    var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    foreach (ObjectId id in model)
                    {
                        if (!scope.Contains(id) || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || IsToolCurve(tr, id))
                        {
                            continue;
                        }

                        if (entity is BlockReference reference)
                        {
                            if (bubbleNames.Any(n => string.Equals(n, EffectiveName(tr, reference), StringComparison.OrdinalIgnoreCase)) && BubbleText(tr, reference) is string text)
                            {
                                Extents3d box = reference.GeometricExtents;
                                found.Add((id, new Vector2((box.MinPoint.X + box.MaxPoint.X) / 2, (box.MinPoint.Y + box.MaxPoint.Y) / 2), text));
                            }

                            continue;
                        }

                        if ((entity is Line || entity is Polyline || entity is Arc) && layers.Any(l => string.Equals(l, entity.Layer, StringComparison.OrdinalIgnoreCase)))
                        {
                            ids.Add(id);
                        }
                    }

                    return (ids, ReadCurves(tr, ids, skipped), found, WallEntities.InSpace(tr, model.ObjectId).Select(w => w.Wall).ToList());
                });

                PrintWarnings(ed, skipped);
                if (curves.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có nét trục nào trên layer đã chọn.");
                    return;
                }

                // Cùng lưới 1 mm với tường đã chuẩn hóa (02/12); chưa có tường → theo chính các nét trục.
                (double X, double Y) origin = walls.Count > 0
                    ? XrefDoors.GridOrigin(walls)
                    : LineSnap.GridOrigin(curves.Where(c => !c.IsArc).Select(c => new Segment2(c.Start, c.End)));
                curves = XrefGrid.Snap(curves, origin);
                PlacedGrid? placed = GridCurves.Import(curves, settings.Grid, out _);
                if (placed is null)
                {
                    return;
                }

                GridSystem current = service.GetEffective().Grid;
                placed.System.Overhang = current.Overhang;
                placed.System.CopyBubbles(current);
                XrefGrid.ReachLoneAxes(placed.System); // nhóm trục kéo tới trục xiên / trục một mình
                int named = XrefGrid.ApplyNames(placed, bubbles.Select(b => (b.Point, b.Name)));
                GridLayoutResult layout = GridLayout.Compute(placed.System);
                bool draw;
                using (var preview = new TransientPreview())
                {
                    foreach (LaidOutAxis axis in layout.Axes)
                    {
                        foreach (Segment2 piece in Polyline2.Segments(axis.Curve.Tessellate(10).Select(placed.ToWorld).ToList(), false))
                        {
                            preview.Add(new Line(new Autodesk.AutoCAD.Geometry.Point3d(piece.Start.X, piece.Start.Y, 0), new Autodesk.AutoCAD.Geometry.Point3d(piece.End.X, piece.End.Y, 0)),
                                TransientPreview.TentativeColor);
                        }
                    }

                    var ask = new PromptKeywordOptions($"\nTìm được {layout.Axes.Count} trục ({string.Join(", ", layout.Axes.Select(a => a.Name))}), "
                        + $"{named} tên lấy từ bóng trục") { AllowNone = true };
                    ask.Keywords.AddKey("Draw", "V", "Vẽ");
                    ask.Keywords.AddKey("Cancel", "H", "Hủy");
                    ask.Keywords.Default = "Draw";
                    PromptResult answer = ed.GetKeywords(ask);
                    draw = (answer.Status == PromptStatus.OK && answer.StringResult == "Draw") || answer.Status == PromptStatus.None;
                }

                if (!draw)
                {
                    return;
                }

                GridSystem shared = placed.System;
                SaveSharedGrid(doc, ed, service, settings, blocks, shared, new PlacedGrid(shared.Clone(), placed.OriginX, placed.OriginY, placed.Angle));
                int erased = db.Run(tr =>
                {
                    int count = 0;
                    foreach (ObjectId id in lineIds.Concat(bubbles.Select(b => b.Id)).Where(i => !i.IsErased).Distinct())
                    {
                        tr.GetObject(id, OpenMode.ForWrite, false, true).Erase(); // nét gốc đã thành trục (câu 2)
                        count++;
                    }

                    return count;
                });
                string message = $"đã dựng lưới {layout.Axes.Count} trục từ nét đối tác ({named} tên theo bóng trục); xóa {erased} nét / bóng trục cũ";
                ed.WriteMessage("\nTP-Arch: " + message + ".");
                TPArch.UI.Feedback.Toasts.Success(char.ToUpper(message[0], CultureInfo.CurrentCulture) + message.Substring(1), "xref.grid");
                service.RaiseChanged();
            });
        }

        /// <summary>Bấm nét trục mẫu (→ layer) hoặc bóng trục mẫu (→ tên block) tới khi Enter; X = xóa layer đã hút. Đã nhớ từ trước → Enter ngay là dùng. false = Esc.</summary>
        private static bool AskGridSamples(Editor ed, Database db, List<string> layers, List<string> bubbles)
        {
            while (true)
            {
                string known = (layers.Count == 0 ? "chưa hút layer" : "đã hút nét: " + string.Join(", ", layers)) + (bubbles.Count > 0 ? "; bóng: " + string.Join(", ", bubbles) : string.Empty);
                var options = new PromptEntityOptions($"\nBấm nét trục mẫu / bóng trục mẫu để hút layer ({known}), Enter xong") { AllowNone = true };
                options.Keywords.AddKey("Reset", "X", "Xóa layer"); // không dùng L: ở lời nhắc chọn đối tượng AutoCAD hiểu L là Last (thử 07/12)
                PromptEntityResult picked = ed.GetEntity(options);
                if (picked.Status == PromptStatus.Keyword)
                {
                    layers.Clear();
                    bubbles.Clear();
                    continue;
                }

                if (picked.Status == PromptStatus.None)
                {
                    if (layers.Count > 0)
                    {
                        return true;
                    }

                    ed.WriteMessage("\nTP-Arch: bấm ít nhất một nét trục mẫu.");
                    continue;
                }

                if (picked.Status != PromptStatus.OK)
                {
                    return false;
                }

                (string layer, string block) = db.Run(tr => tr.GetObject(picked.ObjectId, OpenMode.ForRead) is Entity e
                    ? (e is BlockReference r ? (string.Empty, EffectiveName(tr, r)) : (e.Layer, string.Empty))
                    : (string.Empty, string.Empty));
                List<string> target = block.Length > 0 ? bubbles : layers;
                string value = block.Length > 0 ? block : layer;
                if (value.Length > 0 && !target.Any(v => string.Equals(v, value, StringComparison.OrdinalIgnoreCase)))
                {
                    target.Add(value);
                }
            }
        }

        private static string EffectiveName(Transaction tr, BlockReference reference) =>
            ((BlockTableRecord)tr.GetObject(reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord, OpenMode.ForRead)).Name;

        /// <summary>Chữ trong bóng trục: thuộc tính đầu tiên có chữ; không có thuộc tính → null.</summary>
        private static string? BubbleText(Transaction tr, BlockReference reference)
        {
            foreach (AttributeReference attribute in TPArch.Cad.AutoCAD.Interop.ToolBlocks.LiveAttributes(tr, reference)) // bỏ thuộc tính đã xóa (eWasErased)
            {
                if (attribute.TextString.Trim().Length > 0)
                {
                    return attribute.TextString.Trim();
                }
            }

            return null;
        }

        private static List<string> Split(string? text) => NormalizeLayers.Parse(text);
    }
}
