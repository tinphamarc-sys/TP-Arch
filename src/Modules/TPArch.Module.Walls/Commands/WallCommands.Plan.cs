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

                var options = new PromptSelectionOptions { MessageForAdding = "\nChọn nét tim (line / polyline) hoặc lưới trục: " };
                var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE,LWPOLYLINE,INSERT") });
                PromptSelectionResult selection = ed.GetSelection(options, filter);
                if (selection.Status != PromptStatus.OK)
                {
                    return;
                }

                Database db = doc.Database;
                var axes = new List<Segment2>();
                var spans = new List<LaidOutSpan>(); // nhịp lưới (toạ độ thật) — tường trùng nhịp được gắn vào lưới (G2b)
                int arcs = 0;
                db.Run(tr =>
                {
                    foreach (ObjectId id in selection.Value.GetObjectIds())
                    {
                        DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                        switch (obj)
                        {
                            case Curve curve when curve is Line || curve is Polyline:
                                if (!TryGetPoints(curve, out List<Vector2> points, out bool closed))
                                {
                                    arcs++; // polyline có cung tròn
                                    break;
                                }

                                axes.AddRange(Polyline2.Segments(points, closed));
                                break;

                            case BlockReference reference:
                                PlacedGrid? grid = GridReader.TryRead(tr, reference);
                                if (grid != null)
                                {
                                    // Phần trục giữa hai giao điểm ngoài cùng (không thò ra); trục cung → tường cong ở G5.
                                    GridLayoutResult layout = grid.Layout(0, settings.Grid);
                                    axes.AddRange(layout.Axes.Where(a => a.Core != null && !a.Core.IsArc)
                                        .Select(a => new Segment2(a.Core!.Start, a.Core.End)));
                                    spans.AddRange(layout.Spans);
                                }

                                break;
                        }
                    }
                });

                List<Segment2> pieces = AxisSplitter.Split(axes, minLength: 1);
                if (pieces.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có nét tim nào (line / polyline thẳng / lưới trục) trong vùng chọn.");
                    return;
                }

                // Không tạo trùng: đoạn đã có tường nằm đúng trên tim (spec: "nét tim đã áp tường rồi → không tạo trùng").
                var warnings = new List<string>();
                List<Segment2> existing = db.Run(tr => WallSelection.All(tr, db, warnings))
                    .SelectMany(item => CenterSegments(item.Wall))
                    .ToList();
                List<Segment2> fresh = pieces.Where(p => !existing.Any(e => AxisSplitter.Same(e, p, 1))).ToList();

                var invalid = new List<string>();
                int created = 0;
                WallRenderer renderer = Render(db, settings, r =>
                {
                    foreach (Segment2 piece in fresh)
                    {
                        try
                        {
                            Wall wall = template.CreateWall(new[] { piece.Start, piece.End }, false, settings);
                            wall.Host = GridHosts.Match(spans, piece.Start, piece.End, wall.AxisOffset, 1); // G2b: trục + nút–nút; nét tim tự vẽ → null
                            r.Create(wall);
                            created++;
                        }
                        catch (ArgumentException ex)
                        {
                            invalid.Add(ex.Message);
                        }
                    }
                });

                ed.WriteMessage(
                    $"\nTP-Arch: đã áp {created} tường dày {N(template.Thickness)} lên mặt bằng (giữa tim)"
                    + (pieces.Count - fresh.Count > 0 ? $"; bỏ qua {pieces.Count - fresh.Count} đoạn đã có tường" : string.Empty) + ".");
                if (arcs > 0)
                {
                    ed.WriteMessage($"\n  - Bỏ qua {arcs} đoạn cung tròn (chưa hỗ trợ).");
                }

                PrintWarnings(ed, warnings.Concat(invalid.Distinct().Select(m => "Bỏ qua: " + m)).Concat(renderer.Warnings));
                if (created > 0)
                {
                    AutoJoin(ed, db, settings);
                }
            });
        }

        /// <summary>Các đoạn tim thật (giữa hai mặt) của một tường — để nhận ra đoạn tim đã có tường.</summary>
        private static IEnumerable<Segment2> CenterSegments(Wall wall)
        {
            var layout = new WallLayout(wall, useJoins: false);
            for (int k = 0; k < layout.Frame.Segments.Count; k++)
            {
                double length = layout.Frame.Segments[k].Length;
                yield return new Segment2(layout.Frame.PointAt(k, 0, layout.Center), layout.Frame.PointAt(k, length, layout.Center));
            }
        }
    }
}
