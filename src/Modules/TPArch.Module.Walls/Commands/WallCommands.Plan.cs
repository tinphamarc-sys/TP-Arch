using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Grids;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Dựng tường từ lưới trục (spec docs/specs/walls/plan-walls.md; nhóm 3 "Dựng tường" của tab Shop Tường): áp tường lên nét tim.
    /// Form lưới trục (TPA_GRID_FORM) thuộc module Công trình — lưới chung của công trình (ADR-0006).
    /// </summary>
    public sealed partial class WallCommands
    {
        /// <summary>
        /// Áp tường lên mặt bằng: chọn nét tim (line / polyline) hoặc lưới trục → tách tại giao điểm → mỗi đoạn một tường
        /// LUÔN đặt giữa tim (chốt 19/10; lệch dùng nhóm Sửa tường). Tên / dày / cao / vật liệu / trát theo tab Shop Tường.
        /// Đoạn đã có tường trùng tim → bỏ qua.
        /// </summary>
        [CommandMethod(WallCommandNames.AssignToPlan)]
        public void AssignToPlan()
        {
            Run("áp tường lên mặt bằng", (doc, ed, settings) =>
            {
                WallTemplate template = WallsRuntime.CurrentTemplate(settings).Clone();
                template.Justification = WallJustification.Center;
                template.AxisOffset = 0;
                if (!(template.Thickness > 0))
                {
                    ed.WriteMessage("\nTP-Arch: bề dày tường ở tab Shop Tường phải lớn hơn 0.");
                    return;
                }

                var options = new PromptSelectionOptions { MessageForAdding = "\nChọn nét tim (line / polyline / cung / đường tròn) hoặc lưới trục: " };
                var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE,LWPOLYLINE,ARC,CIRCLE,INSERT") });
                PromptSelectionResult selection = ed.GetSelection(options, filter);
                if (selection.Status != PromptStatus.OK)
                {
                    return;
                }

                Database db = doc.Database;
                var axes = new List<Curve2>(); // G5: cung giữ là cung → tường cong
                var spans = new List<LaidOutSpan>(); // nhịp lưới (toạ độ thật) — tường trùng nhịp được gắn vào lưới (G2b)
                var gridsSeen = new HashSet<ObjectId>();
                var axesSeen = new HashSet<(ObjectId, string)>();
                db.Run(tr =>
                {
                    foreach (ObjectId id in selection.Value.GetObjectIds())
                    {
                        DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                        switch (obj)
                        {
                            case Curve curve when (curve is Line || curve is Polyline || curve is Arc || curve is Circle) && !WallSelection.IsToolEntity(tr, curve) && !GridAxisCarrier.Is(curve) && !GridAxisCarrier.IsLeader(curve):
                                axes.AddRange(CurvesOf(curve));
                                break;

                            case Entity reference when reference is BlockReference || GridAxisCarrier.Is(reference): // nét trục Polyline (27/11) = như block trục
                                PlacedGrid? grid = GridReader.TryRead(tr, reference);
                                ObjectId gridId = reference.ObjectId;
                                string? only = null;
                                if (grid is null && GridAxisReader.AnchorOf(tr, reference) is (ObjectId anchor, PlacedGrid owner, string axisId))
                                {
                                    grid = owner; // ADR-0012: block trục → chỉ trục đó, nhịp của cả lưới chứa nó
                                    gridId = anchor;
                                    only = axisId;
                                }

                                if (grid != null)
                                {
                                    // Phần trục giữa hai giao điểm ngoài cùng (không thò ra); trục cung → tường cong (G5).
                                    GridLayoutResult layout = grid.Layout(0, settings.Grid);
                                    axes.AddRange(layout.Axes
                                        .Where(a => a.Core != null && (only is null || a.Id == only) && axesSeen.Add((gridId, a.Id)))
                                        .Select(a => a.Core!));
                                    if (gridsSeen.Add(gridId))
                                    {
                                        spans.AddRange(layout.Spans);
                                    }
                                }

                                break;
                        }
                    }
                });

                List<Curve2> pieces = AxisSplitter.SplitCurves(axes, minLength: 1);
                if (pieces.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có nét tim nào (line / polyline / cung / lưới trục) trong vùng chọn.");
                    return;
                }

                // Không tạo trùng: đoạn đã có tường nằm đúng trên tim (spec: "nét tim đã áp tường rồi → không tạo trùng").
                var warnings = new List<string>();
                List<Curve2> existing = db.Run(tr => WallSelection.All(tr, db, warnings))
                    .SelectMany(item => WallPath.Curves(item.Wall, item.Wall.CenterOffset))
                    .ToList();
                List<Curve2> fresh = pieces.Where(p => !existing.Any(e => AxisSplitter.Same(e, p, 1))).ToList();

                var invalid = new List<string>();
                var created = new List<Wall>();
                WallRenderer renderer = Render(db, settings, r =>
                {
                    foreach (Curve2 piece in fresh)
                    {
                        try
                        {
                            Wall wall = template.CreateWall(WallPath.FromCurve(piece, out bool closed), closed, settings);
                            // G2b: trục + nút–nút; nét tim tự vẽ → null. G5: nhịp cung so cả điểm giữa.
                            wall.Host = closed ? null
                                : GridHosts.Match(spans, piece.Start, piece.End, wall.AxisOffset, 1, piece.IsArc ? piece.PointAt(0.5) : (Vector2?)null);
                            created.Add(wall);
                        }
                        catch (ArgumentException ex)
                        {
                            invalid.Add(ex.Message);
                        }
                    }

                    DrawNew(r, db, created, out _);
                });

                ed.WriteMessage(
                    $"\nTP-Arch: đã áp {created.Count} tường dày {N(template.Thickness)} lên mặt bằng (giữa tim)"
                    + (pieces.Count - fresh.Count > 0 ? $"; bỏ qua {pieces.Count - fresh.Count} đoạn đã có tường" : string.Empty) + ".");
                PrintWarnings(ed, warnings.Concat(invalid.Distinct().Select(m => "Bỏ qua: " + m)).Concat(renderer.Warnings));
                if (created.Count > 0)
                {
                    AutoJoin(ed, db, settings);
                }
            });
        }
    }
}
