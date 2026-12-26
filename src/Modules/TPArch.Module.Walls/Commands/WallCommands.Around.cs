using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// TPA_WALL_AROUND — tường bao phòng (Triển khai phòng TK1, spec docs/specs/project/room-deploy.md; người dùng chốt 02/11 "polyline chưa có tường → dựng tường bao"):
    /// chọn polyline kín = mặt trong thông thủy → MỘT tường kín theo kiểu đang chọn, thân tường nằm PHÍA NGOÀI polyline (ngược chiều kim đồng hồ → vẽ từ mép trái,
    /// thuận chiều → mép phải), giữ cung, tự nối với tường có sẵn. Polyline giữ nguyên; kiểm tra trước như phòng (hở, tự cắt, cạnh ngắn).
    /// </summary>
    public sealed partial class WallCommands
    {
        [CommandMethod(WallCommandNames.Around)]
        public void Around()
        {
            Run("dựng tường bao phòng", (doc, ed, settings) =>
            {
                WallsRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                var options = new PromptSelectionOptions { MessageForAdding = "\nChọn polyline kín (mặt trong phòng) để dựng tường bao phía ngoài: " };
                var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LWPOLYLINE") });
                PromptSelectionResult selection = ed.GetSelection(options, filter);
                if (selection.Status != PromptStatus.OK)
                {
                    return;
                }

                var created = new List<Wall>();
                bool shared = false;
                var problems = new List<string>();
                var renderer = Render(doc.Database, settings, r =>
                {
                    Transaction tr = doc.Database.TransactionManager.TopTransaction;
                    int index = 0;
                    foreach (ObjectId id in selection.Value.GetObjectIds())
                    {
                        index++;
                        var curve = (Curve)tr.GetObject(id, OpenMode.ForRead);
                        if (WallSelection.IsToolEntity(tr, curve) || !TryGetVertices(curve, out List<WallVertex> vertices, out bool closed))
                        {
                            continue; // nét tim / vùng gộp của tường có sẵn (ADR-0021)
                        }

                        if (vertices.Count > 3 && new Vector2(vertices[0].X, vertices[0].Y).IsEqualTo(new Vector2(vertices[vertices.Count - 1].X, vertices[vertices.Count - 1].Y), 1))
                        {
                            vertices.RemoveAt(vertices.Count - 1); // khép tay: bỏ đỉnh cuối trùng đầu
                        }

                        List<Vector2> points = vertices.Select(v => new Vector2(v.X, v.Y)).ToList();
                        List<double> bulges = vertices.Select(v => v.Bulge).ToList();
                        List<string> errors = RoomGeometry.Validate(points, closed, bulges);
                        if (errors.Count > 0)
                        {
                            problems.Add($"polyline {index}: " + string.Join(" ", errors));
                            continue;
                        }

                        bool counterClockwise = Polyline2.SignedArea(RoomGeometry.Densify(points, bulges)) > 0;
                        WallTemplate template = WallsRuntime.CurrentTemplate(settings);
                        template.Justification = counterClockwise ? WallJustification.Left : WallJustification.Right;
                        template.AxisOffset = 0;
                        try
                        {
                            created.Add(template.CreateWall(vertices, true, settings));
                        }
                        catch (ArgumentException ex)
                        {
                            problems.Add($"polyline {index}: {ex.Message}");
                        }
                    }

                    DrawNew(r, doc.Database, created, out shared);
                });

                ed.WriteMessage($"\nTP-Arch: đã dựng {created.Count} tường bao (thân tường phía ngoài polyline){(shared ? "; " + SharedNote : string.Empty)}.");
                PrintWarnings(ed, problems.Select(p => "Bỏ qua " + p).Concat(renderer.Warnings));
                if (created.Count > 0)
                {
                    AutoJoin(ed, doc.Database, settings);
                }
            });
        }
    }
}
