using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.UI.QuickPanel;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Shortcuts;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Walls.Commands.WallCommands))]

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Lệnh tường P1. Specs: docs/specs/walls/wall-draw.md, wall-edit.md, docs/specs/settings/settings-apply.md
    /// Lệnh mỏng: hỏi input → Core tính → WallRenderer ghi bản vẽ. Mỗi lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class WallCommands
    {
        private const short PreviewColor = TransientPreview.TentativeColor; // nét tạm: cam, nét đứt — khác nét thật

        /// <summary>Từ khóa ẩn: phím Tab (gõ số trên dim tạm) gửi vào lượt hỏi điểm của Vẽ tường.</summary>
        private const string KeyTempDim = "TempDim";

        /// <summary>Từ khóa lượt hỏi điểm đầu của Vẽ tường: N = tường từ nét CAD (<see cref="FromCurve"/>), L = tường theo lưới (<see cref="AssignToPlan"/>).</summary>
        private const string KeyFromCurve = "FromCurve";

        private const string KeyAlongGrid = "AlongGrid";

        /// <summary>
        /// Vẽ tường theo hình đang chọn ở nút gạt Bằng · Cắt · Đứng (spec docs/specs/ui/draw-any-view.md): mặt cắt / mặt đứng do module Cấu kiện vẽ (<c>ISectionDrawer</c>), mặt bằng vẽ ở đây; từ khóa
        /// M / C / D ở lời nhắc đầu đổi hình ngay trong lệnh.
        /// </summary>
        [CommandMethod(WallCommandNames.Draw)]
        public void Draw() => ByView(TPArch.Core.Project.SolidKinds.Wall, DrawOnPlan);

        /// <summary>Một lệnh, ba hình: đang chọn mặt cắt / mặt đứng → module Cấu kiện vẽ, mặt bằng → <paramref name="plan"/> (nhận "có đổi hình được không", trả từ khóa đổi hình vừa bấm).</summary>
        private static void ByView(string kind, Func<bool, string?> plan)
        {
            TPArch.Core.Abstractions.ISectionDrawer? sections = WallsRuntime.Host?.GetService<TPArch.Core.Abstractions.ISectionDrawer>();
            string? next;
            do
            {
                if (sections?.Draw(kind) == true)
                {
                    return;
                }

                next = DrawViewKeys.ViewOf(plan(sections != null));
                if (next != null)
                {
                    TPArch.UI.State.DrawViewState.Current = next;
                }
            }
            while (next != null);
        }

        /// <returns>Từ khóa đã bấm ở lời nhắc đầu (null = vẽ xong / thôi).</returns>
        private string? DrawOnPlan(bool views)
        {
            string? switchTo = null;
            Run("vẽ tường", (doc, ed, settings) =>
            {
                WallsRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                WallTemplate template = WallsRuntime.CurrentTemplate(settings);
                Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                var picked = new List<Point3d>(); // toạ độ UCS (để làm điểm gốc dây cao su)
                var path = new List<WallVertex>(); // WCS + bulge của đoạn tới điểm sau (G5b: đoạn cung)
                bool closed = false;
                bool arcMode = false;
                Vector2? through = null; // cung qua 3 điểm: điểm trên cung đã bấm, chờ điểm cuối
                Vector2? cursorAt = null; // vị trí con trỏ lần rê gần nhất (WCS) — Tab tính dim tạm theo chỗ này
                List<Wall> neighbours = new List<Wall>(); // tường có sẵn trong không gian đang vẽ + phần đã bấm của tường đang vẽ (dim tạm)
                double dimText = TempDimDisplay.DefaultTextHeight();

                {
                    // Hình xem trước = tường TẠM (nét đứt màu nhấn, khác hẳn nét thật) chạy theo con trỏ ngay từ đoạn đầu, vẽ trong bộ theo dõi con trỏ
                    // (PointMonitor — nhẹ, tự xóa ở lần rê sau). Đổi kiểu / đường vẽ / lật (mini panel hoặc phím) → dịch con trỏ 1 điểm ảnh để vẽ lại NGAY,
                    // không phải rê chuột. Space / Enter = xong (như CAD).
                    Action refresh = () =>
                    {
                        template = WallsRuntime.CurrentTemplate(settings);
                        CursorNudge.Nudge();
                    };
                    WallDrawState state = WallsRuntime.Draw;
                    PointMonitorEventHandler monitor = (sender, e) =>
                    {
                        if (path.Count == 0 || e.Context.DrawContext is null)
                        {
                            return;
                        }

                        try
                        {
                            Vector2 cursor = e.Context.ComputedPoint.ToVector2();
                            cursorAt = cursor;
                            List<WallVertex> tentative = WithNext(path, cursor, through, straight: !arcMode);
                            if (tentative.Count >= 2)
                            {
                                Wall preview = template.CreateWall(WallPath.CloseLoop(tentative, LoopReach(template), out bool loop), loop, settings);
                                WallsRuntime.Draw.ApplyEnds(preview); // hình tạm đúng vữa đầu đã chọn
                                DrawTentative(e.Context.DrawContext, preview);
                            }

                            // Dim tạm của đoạn đang vẽ (tới tường bên cạnh + dài) chạy theo con trỏ — Tab gõ số vào đó (góp ý 29/10, như Revit).
                            if (!arcMode)
                            {
                                TempDimDisplay.Draw(e.Context.DrawContext, DrawDims(path, cursor, template, settings, neighbours, dimText), dimText);
                            }
                        }
                        catch (System.Exception)
                        {
                            // Xem trước lỗi (điểm trùng, thông số chưa hợp lệ…): bỏ qua, không làm hỏng lệnh.
                        }
                    };

                    using (WallsRuntime.Panel?.ShowDraw(refresh))
                    using (KeyHook.ForWall(
                        () =>
                        {
                            state.CycleJustification();
                            WallsRuntime.Panel?.RefreshDraw();
                            refresh();
                        },
                        () =>
                        {
                            if (path.Count > 0 && !arcMode)
                            {
                                KeyHook.SendKeyword(KeyTempDim); // lượt hỏi điểm dừng → gõ số trên dim tạm
                            }
                        }))
                    {
                    string keys = KeyHook.Hint((ToolActions.Distance, "khoảng cách"), (ToolActions.Cycle, "đường vẽ"));
                    // Tường từ nét CAD / theo lưới = tùy chọn của lệnh Vẽ tường (người dùng 17/12: bỏ 2 nút trên tab, "lựa chọn phụ dưới command").
                    var firstOptions = new PromptPointOptions($"\nĐiểm đầu tường ({keys})") { AppendKeywordsToMessage = true };
                    firstOptions.Keywords.AddKey(KeyFromCurve, "N", "Từ nét");
                    firstOptions.Keywords.AddKey(KeyAlongGrid, "L", "Theo lưới");
                    if (views)
                    {
                        DrawViewKeys.Add(firstOptions.Keywords, TPArch.Core.Palette.DrawViews.Plan);
                    }

                    PromptPointResult first = ed.GetPoint(firstOptions);
                    if (first.Status == PromptStatus.Keyword)
                    {
                        switchTo = first.StringResult;
                        return;
                    }

                    if (first.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    picked.Add(first.Value);
                    path.Add(new WallVertex(first.Value.TransformBy(ucs).X, first.Value.TransformBy(ucs).Y));
                    var collectWarnings = new List<string>();
                    neighbours = doc.Database.Run(tr => WallCandidate.Collect(tr, doc.Database, collectWarnings)).Select(c => c.Wall).ToList();
                    ed.PointMonitor += monitor;
                    try
                    {
                    while (true)
                    {
                        bool needThrough = arcMode && through is null && path.Count < 2;
                        string message = !arcMode ? "\nĐiểm tiếp theo / gõ chiều dài <Space = xong>"
                            : through.HasValue ? "\nĐiểm cuối cung"
                            : needThrough ? "\nĐiểm trên cung (đoạn đầu chưa có hướng tiếp tuyến)"
                            : "\nĐiểm cuối cung (tiếp tuyến đoạn trước)";
                        var options = new PromptPointOptions(message)
                        {
                            UseBasePoint = true,
                            BasePoint = picked[picked.Count - 1],
                            AllowNone = true,
                            AppendKeywordsToMessage = true,
                        };
                        options.Keywords.AddKey("Close", "D", "Đóng");
                        options.Keywords.AddKey("Undo", "L", "Lùi");
                        options.Keywords.Add(KeyTempDim, KeyTempDim, KeyTempDim, false, true); // ẩn — phím Tab gửi
                        if (arcMode)
                        {
                            options.Keywords.AddKey("Line", "T", "Thẳng");
                            if (!needThrough && through is null)
                            {
                                options.Keywords.AddKey("Through", "Q", "Qua");
                            }
                        }
                        else
                        {
                            options.Keywords.AddKey("Arc", "C", "Cung");
                        }

                        PromptPointResult next = ed.GetPoint(options);
                        if (next.Status == PromptStatus.Keyword && next.StringResult == KeyTempDim)
                        {
                            if (!arcMode && cursorAt.HasValue)
                            {
                                TypeOnDim(ed, ucs, picked, path, cursorAt.Value, template, settings, neighbours, dimText);
                            }
                        }
                        else if (next.Status == PromptStatus.Keyword && next.StringResult == "Close")
                        {
                            if (path.Count >= 3 || (arcMode && path.Count >= 2))
                            {
                                // Chế độ cung: khép bằng cung tiếp tuyến về điểm đầu (như PLINE).
                                if (arcMode && path.Count >= 2)
                                {
                                    path[path.Count - 1].Bulge = NextBulge(path, new Vector2(path[0].X, path[0].Y), null);
                                }

                                closed = true;
                                break;
                            }

                            ed.WriteMessage("\nCần ít nhất 3 điểm để đóng tường.");
                        }
                        else if (next.Status == PromptStatus.Keyword && next.StringResult == "Undo")
                        {
                            if (through.HasValue)
                            {
                                through = null;
                            }
                            else if (picked.Count > 1)
                            {
                                picked.RemoveAt(picked.Count - 1);
                                path.RemoveAt(path.Count - 1);
                                path[path.Count - 1].Bulge = 0;
                            }
                        }
                        else if (next.Status == PromptStatus.Keyword && next.StringResult == "Arc")
                        {
                            arcMode = true;
                        }
                        else if (next.Status == PromptStatus.Keyword && next.StringResult == "Line")
                        {
                            arcMode = false;
                            through = null;
                        }
                        else if (next.Status == PromptStatus.Keyword && next.StringResult == "Through")
                        {
                            needThrough = true;
                            PromptPointResult mid = ed.GetPoint(new PromptPointOptions("\nĐiểm trên cung: ")
                            {
                                UseBasePoint = true,
                                BasePoint = picked[picked.Count - 1],
                            });
                            if (mid.Status == PromptStatus.OK)
                            {
                                through = mid.Value.TransformBy(ucs).ToVector2();
                            }
                        }
                        else if (next.Status == PromptStatus.None)
                        {
                            break;
                        }
                        else if (next.Status == PromptStatus.OK)
                        {
                            Vector2 point = next.Value.TransformBy(ucs).ToVector2();
                            if (needThrough)
                            {
                                through = point; // đoạn đầu ở chế độ cung: điểm này nằm trên cung, hỏi tiếp điểm cuối
                            }
                            else
                            {
                                if (arcMode)
                                {
                                    path[path.Count - 1].Bulge = NextBulge(path, point, through);
                                    through = null;
                                }

                                picked.Add(next.Value);
                                path.Add(new WallVertex(point.X, point.Y));
                            }
                        }
                        else
                        {
                            if (path.Count >= 2 && TPArch.Cad.AutoCAD.CommandResume.IsPending(WallCommandNames.Draw))
                            {
                                break; // V3: bấm ⚙ Kiểu trên mini panel lúc vẽ → giữ phần tường đã vẽ, đóng bảng là vẽ tiếp
                            }

                            return; // ESC: không tạo gì
                        }

                        CursorNudge.Nudge();
                    }
                    }
                    finally
                    {
                        ed.PointMonitor -= monitor;
                    }
                    }
                }

                template = WallsRuntime.CurrentTemplate(settings);
                if (path.Count < 2)
                {
                    ed.WriteMessage("\nTP-Arch: cần ít nhất 2 điểm — chưa vẽ tường.");
                    return;
                }

                if (!closed)
                {
                    path = WallPath.CloseLoop(path, LoopReach(template), out closed); // bấm lại điểm đầu rồi Space = tường kín, góc cuối liền như gõ "Đóng"
                }

                Wall wall = template.CreateWall(path, closed, settings);
                WallsRuntime.Draw.ApplyEnds(wall); // vữa đầu / cuối như lần trước (nhớ trên máy, 01/12)
                var drawn = new List<Wall>();
                bool shared = false;
                var renderer = Render(doc.Database, settings, r => drawn = DrawNew(r, doc.Database, new[] { wall }, out shared));
                ed.WriteMessage(
                    $"\nTP-Arch: đã vẽ tường {wall.Name} dày {N(wall.Thickness)}, cao {N(wall.Height)}, dài {M(drawn.Sum(w => WallQuantities.Compute(w).Length))} m{(shared ? "; " + SharedNote : string.Empty)}.");
                PrintWarnings(ed, renderer.Warnings);
                AutoJoin(ed, doc.Database, settings);
            });

            // N / L ở lượt hỏi điểm đầu: chạy lệnh tương ứng ngay trong lệnh này (không gửi chuỗi lệnh mới — một lệnh, một bước UNDO).
            if (switchTo == KeyFromCurve)
            {
                FromCurve();
            }
            else if (switchTo == KeyAlongGrid)
            {
                AssignToPlan();
            }

            return switchTo;
        }

        /// <summary>Hai đầu của một tường đang vẽ hở tới đâu thì tự nối góc: bằng bề dày khi bật tự trim giao (như hai tường riêng), tắt → chỉ khi bấm đúng điểm đầu.</summary>
        private static double LoopReach(WallTemplate template) => WallsRuntime.AutoJoin ? template.Thickness : 0;

        /// <summary>
        /// Dim tạm của đoạn đang vẽ (đỉnh cuối → con trỏ): tới tường song song gần nhất mỗi bên (kể cả các đoạn đã bấm của chính tường này). Core
        /// <see cref="WallDrawDims.Compute"/>.
        /// </summary>
        private static List<TempDim> DrawDims(
            List<WallVertex> path, Vector2 cursor, WallTemplate template, ProjectSettings settings, List<Wall> neighbours, double textHeight)
        {
            WallVertex last = path[path.Count - 1];
            if (new Vector2(last.X, last.Y).DistanceTo(cursor) < textHeight)
            {
                return new List<TempDim>();
            }

            Wall segment = template.CreateWall(new[] { new WallVertex(last.X, last.Y), new WallVertex(cursor.X, cursor.Y) }, false, settings);
            IEnumerable<Wall> others = neighbours;
            if (path.Count >= 2)
            {
                // Đoạn đã bấm của tường đang vẽ (trừ đoạn sát đoạn đang vẽ — chạm nhau ở góc): phòng chữ U → dim tới đoạn đầu.
                List<WallVertex> done = path.Take(path.Count - 1).Select(v => new WallVertex(v.X, v.Y, v.Bulge)).ToList();
                if (done.Count >= 2)
                {
                    done[done.Count - 1].Bulge = 0;
                    others = others.Concat(new[] { template.CreateWall(done, false, settings) });
                }
            }

            return WallDrawDims.Compute(segment, others, textHeight);
        }

        /// <summary>
        /// Phím Tab khi đang vẽ: ô gõ số đè lên dim tạm (gần nhất trước; trong ô Tab = sang dim kế, Enter = áp, Esc = thôi) — như đặt cửa. Gõ số → dời đoạn đang
        /// vẽ cho đúng khoảng thông thủy tới tường bên cạnh (điểm đầu đoạn trượt dọc đoạn trước, Core <see cref="WallDrawDims.ShiftStart"/>). Hình tạm + dim đứng yên
        /// (dim đang gõ tô vàng) trong lúc gõ. Chiều dài: gõ số ở ô Dynamic Input của AutoCAD như cũ.
        /// </summary>
        private static void TypeOnDim(Editor ed, Matrix3d ucs, List<Point3d> picked, List<WallVertex> path, Vector2 cursor, WallTemplate template,
            ProjectSettings settings, List<Wall> neighbours, double textHeight)
        {
            List<TempDim> dims = DrawDims(path, cursor, template, settings, neighbours, textHeight);
            if (dims.Count == 0)
            {
                return;
            }

            WallVertex last = path[path.Count - 1];
            Wall tentative = template.CreateWall(WithNext(path, cursor, null, straight: true), false, settings);
            int index = 0;
            double? typed = null;
            for (int turn = 0; turn < dims.Count * 4; turn++)
            {
                using (var frozen = new TransientPreview())
                {
                    foreach (Segment2 dash in TentativeOutline(WallGeometry.Compute(tentative), false))
                    {
                        frozen.Add(new Line(dash.Start.ToPoint3d(), dash.End.ToPoint3d()), PreviewColor);
                    }

                    TempDimDisplay.Draw(frozen, dims, textHeight, index);
                    ed.UpdateScreen();
                    Point3d label = TempDimDisplay.LabelPoint(dims[index], textHeight).ToPoint3d();
                    if (!(ScreenPoints.Of(ed.Document, label) is System.Windows.Point screen))
                    {
                        typed = AskDim(ed, dims[index]);
                        break;
                    }

                    (double? value, bool other) = DimInputBox.Ask(screen.X, screen.Y, dims[index].Text);
                    if (!other)
                    {
                        typed = value;
                        break;
                    }
                }

                index = (index + 1) % dims.Count;
            }

            if (!typed.HasValue)
            {
                return;
            }

            TempDim dim = dims[index];
            Point3d ToUcs(Vector2 wcs, Point3d like) => new Point3d(wcs.X, wcs.Y, like.TransformBy(ucs).Z).TransformBy(ucs.Inverse());
            if (typed.Value <= 0)
            {
                ed.WriteMessage("\nTP-Arch: khoảng cách phải lớn hơn 0.");
                return;
            }

            Vector2 moved = WallDrawDims.ShiftStart(path, TempDimRules.WallMoveFor(dim, typed.Value));
            last.X = moved.X;
            last.Y = moved.Y;
            picked[picked.Count - 1] = ToUcs(moved, picked[picked.Count - 1]);
            ed.WriteMessage($"\nTP-Arch: cách {dim.Target} {N(typed.Value)} mm — vẽ tiếp từ điểm đầu mới.");
        }

        private static double? AskDim(Editor ed, TempDim dim)
        {
            var options = new PromptDistanceOptions($"\nKhoảng cách tới {dim.Target} <{dim.Text}>: ")
            {
                AllowNegative = false,
                AllowNone = true,
                DefaultValue = dim.Value,
                UseDefaultValue = true,
            };
            PromptDoubleResult result = ed.GetDistance(options);
            return result.Status == PromptStatus.OK ? result.Value : (double?)null;
        }

        /// <summary>Bulge của đoạn từ đỉnh cuối tới <paramref name="next"/>: qua điểm <paramref name="through"/>, hoặc tiếp tuyến đoạn trước (G5b).</summary>
        private static double NextBulge(List<WallVertex> path, Vector2 next, Vector2? through)
        {
            WallVertex last = path[path.Count - 1];
            var end = new Vector2(last.X, last.Y);
            if (through.HasValue)
            {
                return ArcFit.BulgeThrough(end, through.Value, next);
            }

            if (path.Count < 2)
            {
                return 0;
            }

            WallVertex before = path[path.Count - 2];
            Vector2 tangent = ArcFit.EndTangent(new Vector2(before.X, before.Y), end, before.Bulge);
            return ArcFit.TangentBulge(tangent, end, next);
        }

        /// <summary>Đường vẽ tạm = đường đã bấm + điểm con trỏ (thẳng, hoặc cung theo chế độ hiện tại) — cho hình xem trước.</summary>
        private static List<WallVertex> WithNext(List<WallVertex> path, Vector2 cursor, Vector2? through, bool straight = false)
        {
            List<WallVertex> copy = path.Select(v => new WallVertex(v.X, v.Y, v.Bulge)).ToList();
            WallVertex last = copy[copy.Count - 1];
            if (new Vector2(last.X, last.Y).DistanceTo(cursor) < TPArch.Core.Geometry.Tolerance.Length)
            {
                return copy;
            }

            if (straight)
            {
                copy.Add(new WallVertex(cursor.X, cursor.Y));
                return copy;
            }

            if (path.Count < 2 && !through.HasValue)
            {
                return copy;
            }

            copy[copy.Count - 1].Bulge = NextBulge(path, cursor, through);
            copy.Add(new WallVertex(cursor.X, cursor.Y));
            return copy;
        }

        [CommandMethod(WallCommandNames.FromCurve)]
        public void FromCurve()
        {
            Run("chuyển line / polyline thành tường", (doc, ed, settings) =>
            {
                WallsRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                var options = new PromptSelectionOptions { MessageForAdding = "\nChọn line / polyline / cung / đường tròn để chuyển thành tường: " };
                var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE,LWPOLYLINE,ARC,CIRCLE") });
                PromptSelectionResult selection = ed.GetSelection(options, filter);
                if (selection.Status != PromptStatus.OK)
                {
                    return;
                }

                WallTemplate template = WallsRuntime.CurrentTemplate(settings);
                var created = new List<Wall>();
                bool shared = false;
                int skipped = 0;
                var invalid = new List<string>();
                var renderer = Render(doc.Database, settings, r =>
                {
                    Transaction tr = doc.Database.TransactionManager.TopTransaction;
                    foreach (ObjectId id in selection.Value.GetObjectIds())
                    {
                        var curve = (Curve)tr.GetObject(id, OpenMode.ForRead);
                        if (WallSelection.IsToolEntity(tr, curve) || !TryGetVertices(curve, out List<WallVertex> vertices, out bool closed))
                        {
                            skipped++; // nét tim / vùng gộp của tường có sẵn: không tạo tường chồng
                            continue;
                        }

                        try
                        {
                            created.Add(template.CreateWall(vertices, closed, settings));
                        }
                        catch (ArgumentException ex)
                        {
                            invalid.Add(ex.Message);
                        }
                    }

                    DrawNew(r, doc.Database, created, out shared);
                });

                ed.WriteMessage($"\nTP-Arch: đã tạo {created.Count} tường{(shared ? "; " + SharedNote : string.Empty)}.");
                if (skipped > 0)
                {
                    ed.WriteMessage($"\n  - Bỏ qua {skipped} đối tượng không đọc được.");
                }

                PrintWarnings(ed, invalid.Distinct().Select(m => "Bỏ qua: " + m).Concat(renderer.Warnings));
                if (created.Count > 0)
                {
                    AutoJoin(ed, doc.Database, settings);
                }
            });
        }

        /// <summary>Chọn tường → mini panel sửa (R2b; bấm chọn tường khi không có lệnh cũng được).</summary>
        [CommandMethod(WallCommandNames.Edit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Edit()
        {
            Run("chọn tường sửa", (doc, ed, settings) =>
            {
                var warnings = new List<string>();
                List<WallItem> walls = doc.Database.Run(tr => WallSelectionWatcher.Selected(doc, tr, warnings));
                if (walls.Count == 0)
                {
                    walls = doc.Database.Run(tr => WallSelection.Prompt(ed, tr, "\nChọn tường cần sửa: ", warnings));
                }

                PrintWarnings(ed, warnings);
                if (walls.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có tường TP-Arch nào được chọn.");
                    return;
                }

                KeepCarrierSelection(ed, doc.Database, walls.Select(w => w.Id.Handle.Value)); // lệnh xong mà không có gì được chọn thì bảng tự đóng
                WallsRuntime.Session.BeginEdit(doc, walls.Select(w => w.Id.Handle.Value), WallTemplate.FromWall(walls[0].Wall));
                WallsRuntime.Panel?.ShowEdit(walls.Select(w => w.Wall).ToList());
                ed.WriteMessage($"\nTP-Arch: đang sửa {walls.Count} tường — đổi ô trên bảng nhỏ là áp ngay (UNDO được).");
            });
        }

        /// <summary>
        /// Áp MỘT thay đổi từ mini panel (<see cref="WallsRuntime.PendingPatch"/>) cho mọi tường đang chọn — một bước UNDO. Giữ lựa chọn
        /// (UsePickSet | Redraw) để sửa tiếp; xong thì nạp lại bảng và tự trim giao.
        /// </summary>
        [CommandMethod(WallCommandNames.QuickEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void QuickEdit()
        {
            Run("sửa tường", (doc, ed, settings) =>
            {
                WallQuickPatch? patch = WallsRuntime.PendingPatch;
                WallsRuntime.PendingPatch = null;
                WallEditSession session = WallsRuntime.Session;
                if (patch is null || !session.IsEditing || !ReferenceEquals(session.Owner, doc))
                {
                    return;
                }

                IReadOnlyList<WallType> types = WallsRuntime.Types?.Types ?? (IReadOnlyList<WallType>)Array.Empty<WallType>();
                Database db = doc.Database;
                var warnings = new List<string>();
                var levelCache = new Dictionary<string, ProjectSettings?>();
                int count = 0;
                var renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    if (patch.DimIndex.HasValue && patch.DimValue.HasValue)
                    {
                        // R2f: gõ số vào dim tạm → dời tường song song + kéo đầu các tường nối vào.
                        count = MoveByDim(tr, db, r, session.EditingHandles.FirstOrDefault(), patch.DimIndex.Value, patch.DimValue.Value, warnings);
                        return;
                    }

                    // T2: đổi kiểu → cần mọi tường (trước khi sửa) để biết tường nào là tường ngoài.
                    List<Wall> allWalls = patch.TypeId != null && !patch.Delete
                        ? WallSelection.All(tr, db, new List<string>()).Select(w => w.Wall).ToList()
                        : new List<Wall>();
                    foreach (long handle in session.EditingHandles.ToList())
                    {
                        if (!db.TryGetObjectId(new Handle(handle), out ObjectId id))
                        {
                            continue;
                        }

                        WallItem? item = WallSelection.TryRead(tr, id, warnings);
                        if (item is null)
                        {
                            continue;
                        }

                        var reference = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        if (patch.Delete)
                        {
                            r.Erase(reference);
                        }
                        else
                        {
                            int exterior = allWalls.Count > 0 ? WallExterior.ExteriorSideOnLevel(item.Wall, allWalls) : 0;
                            patch.ApplyTo(item.Wall, types, WallsRuntime.SettingsFor(item.Wall, settings, levelCache), exterior);
                            session.ReplaceHandle(handle, r.Update(reference, item.Wall).Handle.Value); // block cũ → nét tim (handle mới)
                        }

                        count++;
                    }
                });

                PrintWarnings(ed, warnings.Concat(renderer.Warnings));
                if (patch.Delete)
                {
                    session.EndEdit();
                    WallsRuntime.Panel?.Hide();
                    ed.WriteMessage($"\nTP-Arch: đã xóa {count} tường.");
                }

                if (count > 0)
                {
                    AutoJoin(ed, db, settings);
                }

                if (!patch.Delete)
                {
                    var walls = new List<Wall>();
                    db.Run(tr =>
                    {
                        foreach (long handle in session.EditingHandles)
                        {
                            if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && WallSelection.TryRead(tr, id, warnings) is WallItem item)
                            {
                                walls.Add(item.Wall);
                            }
                        }
                    });
                    KeepCarrierSelection(ed, db, session.EditingHandles);
                    WallsRuntime.Panel?.ShowEdit(walls);
                }
            });
        }

        /// <summary>
        /// Tường nét rời (ADR-0021): vùng gộp vẽ lại sau mỗi lần sửa → vùng chọn cũ (vùng / hatch) mất → chọn lại NÉT TIM các tường đang sửa để mini panel + grip giữ
        /// nguyên. Block tường cũ không cần.
        /// </summary>
        private static void KeepCarrierSelection(Editor ed, Database db, IEnumerable<long> handles)
        {
            var ids = new List<ObjectId>();
            foreach (long handle in handles)
            {
                if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && id.ObjectClass.IsDerivedFrom(RXObject.GetClass(typeof(Curve))))
                {
                    ids.Add(id);
                }
            }

            if (ids.Count > 0)
            {
                ed.SetImpliedSelection(ids.ToArray());
            }
        }

        /// <summary>
        /// Dời tường <paramref name="handle"/> để dim tạm thứ <paramref name="index"/> bằng <paramref name="value"/>: tường dời vuông góc,
        /// đầu các tường nối vào (L / T) kéo theo. Trả về số tường đã vẽ lại.
        /// </summary>
        private static int MoveByDim(Transaction tr, Database db, WallRenderer r, long handle, int index, double value, List<string> warnings)
        {
            List<WallCandidate> all = WallCandidate.Collect(tr, db, warnings);
            WallCandidate? selected = all.FirstOrDefault(c => c.Id.Handle.Value == handle);
            if (selected is null)
            {
                return 0;
            }

            List<WallCandidate> others = all.Where(c => !ReferenceEquals(c, selected)).ToList();
            List<TempDim> dims = TempDimRules.WallDims(selected.Wall, others.Select(c => c.Wall), TempDimDisplay.DefaultTextHeight(selected.Wall.LevelId));
            if (index < 0 || index >= dims.Count)
            {
                warnings.Add("Dim tạm đã đổi — chọn lại tường.");
                return 0;
            }

            Vector2 delta = TempDimRules.WallMoveFor(dims[index], value);
            List<(Wall Wall, ObjectId Space)> before = Snapshot(tr, all.Select(c => (c.Id, c.Wall)));
            List<Wall> changed = TempDimRules.MoveWall(selected.Wall, delta, others.Select(c => c.Wall), dims[index].Segment);
            var moved = new List<ObjectId>();
            foreach (WallCandidate candidate in new[] { selected }.Concat(others.Where(c => changed.Contains(c.Wall))))
            {
                IReadOnlyList<string> errors = WallValidator.Validate(candidate.Wall);
                if (errors.Count > 0)
                {
                    throw new ArgumentException($"tường {candidate.Wall.Name}: {errors[0]}");
                }

                var reference = (Entity)tr.GetObject(candidate.Id, OpenMode.ForWrite, false, true);
                moved.Add(r.Update(reference, candidate.Wall));
            }

            Settle(r, db, new List<(Wall Wall, ObjectId Space)>(), moved, before);
            return moved.Count;
        }

        /// <summary>Lệnh cũ (trước R2b): sửa tường giờ áp ngay trên mini panel.</summary>
        [CommandMethod(WallCommandNames.Update)]
        public void Update()
        {
            Run("cập nhật tường", (doc, ed, settings) =>
                ed.WriteMessage("\nTP-Arch: bấm chọn tường → đổi ô trên bảng nhỏ là áp ngay (không cần Cập nhật)."));
        }

        [CommandMethod(WallCommandNames.Delete)]
        public void Delete()
        {
            Run("xóa tường", (doc, ed, settings) =>
            {
                var warnings = new List<string>();
                int deleted = 0;
                Render(doc.Database, settings, r =>
                {
                    Transaction tr = doc.Database.TransactionManager.TopTransaction;
                    List<(Wall Wall, ObjectId Space)> before = Snapshot(tr, doc.Database);
                    foreach (WallItem item in WallSelection.Prompt(ed, tr, "\nChọn tường cần xóa: ", warnings))
                    {
                        var reference = (Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                        r.Erase(reference);
                        deleted++;
                    }

                    if (deleted > 0)
                    {
                        Settle(r, doc.Database, new List<(Wall Wall, ObjectId Space)>(), Array.Empty<ObjectId>(), before);
                    }
                });

                ed.WriteMessage($"\nTP-Arch: đã xóa {deleted} tường.");
                PrintWarnings(ed, warnings);
                if (deleted > 0)
                {
                    AutoJoin(ed, doc.Database, settings); // tường còn lại liền nét chỗ tường vừa xóa
                }
            });
        }

        [CommandMethod(WallCommandNames.Regen)]
        public void Regen()
        {
            Run("vẽ lại tường", (doc, ed, settings) =>
            {
                var warnings = new List<string>();
                int count = 0;
                var renderer = Render(doc.Database, settings, r =>
                {
                    Transaction tr = doc.Database.TransactionManager.TopTransaction;
                    var levelCache = new Dictionary<string, ProjectSettings?>();
                    List<WallItem> items = WallSelection.All(tr, doc.Database, warnings).ToList();
                    using (var progress = new TPArch.Cad.AutoCAD.Feedback.CadProgress("TP-Arch: vẽ lại tường", items.Count))
                    {
                        foreach (WallItem item in items)
                        {
                            // Tường gắn tầng → cao độ của tầng đó (đổi cos tầng ở tab Công trình rồi "Áp dụng lại" là đúng từng tầng).
                            WallTemplate.RefreshFromSettings(item.Wall, WallsRuntime.SettingsFor(item.Wall, settings, levelCache));
                            var reference = (Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                            r.Update(reference, item.Wall);
                            count++;
                            progress.Step();
                        }
                    }
                });

                ed.WriteMessage($"\nTP-Arch: đã vẽ lại {count} tường.");
                TPArch.UI.Feedback.Toasts.Success($"Đã vẽ lại {count} tường", "refresh");
                PrintWarnings(ed, warnings.Concat(renderer.Warnings));
                AutoJoin(ed, doc.Database, settings);
            });
        }

        /// <summary>
        /// Khung chung: lấy bản vẽ + cài đặt, bắt lỗi. Lỗi dữ liệu (ArgumentException) in ra dòng lệnh;
        /// lỗi khác ghi log. Transaction trong <see cref="Render"/> chưa Commit thì bản vẽ giữ nguyên.
        /// </summary>
        private static void Run(string action, Action<Document, Editor, ProjectSettings> body)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                EditSync.KeepFollowUp(doc);
                body(doc, ed, WallsRuntime.Settings.GetCurrent());
            }
            catch (ArgumentException ex)
            {
                ed.WriteMessage($"\nTP-Arch: chưa {action} được — {ex.Message}");
                TPArch.UI.Feedback.Toasts.Warning($"Chưa {action} được — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                WallsRuntime.Logger?.Error($"Lỗi khi {action}.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi {action} — {ex.Message} (chi tiết trong file log).");
                TPArch.UI.Feedback.Toasts.Error($"Lỗi khi {action} — gõ TPA_DIAG, gửi file log");
            }
        }

        /// <summary>Mở MỘT transaction cho cả lệnh; lỗi giữa chừng → không Commit, không đổi gì.</summary>
        private static WallRenderer Render(Database db, ProjectSettings settings, Action<WallRenderer> work)
        {
            WallRenderer? renderer = null;
            db.Run(tr =>
            {
                renderer = new WallRenderer(tr, db, settings);
                work(renderer);
                renderer.FlushRegions(); // vùng gộp polyline + hatch dựng lại một lần cuối lệnh (ADR-0021)
                foreach (KeyValuePair<long, long> moved in renderer.Replaced)
                {
                    WallsRuntime.Session.ReplaceHandle(moved.Key, moved.Value); // tường block cũ vừa chuyển sang nét tim
                }
            });
            return renderer!;
        }

        /// <summary>Vẽ tường TẠM (nét đứt, màu nhấn) vào khung nhìn của bộ theo dõi con trỏ.</summary>
        private static void DrawTentative(Autodesk.AutoCAD.GraphicsInterface.ViewportDraw draw, Wall wall)
        {
            WallShape shape = WallGeometry.Compute(wall);
            draw.SubEntityTraits.Color = PreviewColor;
            foreach (Segment2 dash in TentativeOutline(shape, wall.Closed))
            {
                draw.Geometry.WorldLine(dash.Start.ToPoint3d(), dash.End.ToPoint3d());
            }
        }

        /// <summary>
        /// Viền tường TẠM bằng nét đứt (nét 8 px, khe 5 px theo độ phóng hiện tại): hai mép + hai đầu (tường hở) — người dùng phân biệt ngay với
        /// nét thật (góp ý 27/10).
        /// </summary>
        private static List<Segment2> TentativeOutline(WallShape shape, bool closed)
        {
            double pixel = PixelSize();
            var lines = new List<Segment2>();
            lines.AddRange(Dashes.Split(shape.LeftEdge, closed, 8 * pixel, 5 * pixel));
            lines.AddRange(Dashes.Split(shape.RightEdge, closed, 8 * pixel, 5 * pixel));
            if (!closed && shape.LeftEdge.Count > 0 && shape.RightEdge.Count > 0)
            {
                lines.AddRange(Dashes.Split(new[] { shape.LeftEdge[0], shape.RightEdge[0] }, false, 8 * pixel, 5 * pixel));
                lines.AddRange(Dashes.Split(
                    new[] { shape.LeftEdge[shape.LeftEdge.Count - 1], shape.RightEdge[shape.RightEdge.Count - 1] }, false, 8 * pixel, 5 * pixel));
            }

            return lines;
        }

        /// <summary>Một điểm ảnh màn hình = bao nhiêu mm ở khung nhìn hiện tại (VIEWSIZE / chiều cao khung nhìn tính bằng điểm ảnh).</summary>
        internal static double PixelSize() => TentativePreview.PixelSize();

        /// <summary>
        /// Đỉnh (WCS) + bulge của line / polyline / cung / đường tròn (G5: cung giữ nguyên là cung). Mặt phẳng lật (pháp tuyến −Z) → bulge đổi dấu.
        /// False nếu không đọc được.
        /// </summary>
        private static bool TryGetVertices(Curve curve, out List<WallVertex> vertices, out bool closed)
        {
            vertices = new List<WallVertex>();
            closed = false;
            switch (curve)
            {
                case Line line:
                    vertices.Add(new WallVertex(line.StartPoint.X, line.StartPoint.Y));
                    vertices.Add(new WallVertex(line.EndPoint.X, line.EndPoint.Y));
                    return true;

                case Polyline polyline:
                    double sign = polyline.Normal.Z < 0 ? -1 : 1;
                    var points = new List<Vector2>();
                    for (int i = 0; i < polyline.NumberOfVertices; i++)
                    {
                        Point3d p = polyline.GetPoint3dAt(i);
                        points.Add(p.ToVector2());
                        vertices.Add(new WallVertex(p.X, p.Y, sign * polyline.GetBulgeAt(i)));
                    }

                    // Polyline "khép tay" (điểm cuối trùng điểm đầu nhưng chưa bật Closed) cũng coi là tường kín.
                    closed = polyline.Closed
                        || (points.Count > 3 && points[0].IsEqualTo(points[points.Count - 1]));
                    return true;

                case Arc arc:
                    double bulge = WallPath.BulgeOf(arc.TotalAngle) * (arc.Normal.Z < 0 ? -1 : 1);
                    vertices.Add(new WallVertex(arc.StartPoint.X, arc.StartPoint.Y, bulge));
                    vertices.Add(new WallVertex(arc.EndPoint.X, arc.EndPoint.Y));
                    return true;

                case Circle circle:
                    vertices.Add(new WallVertex(circle.Center.X + circle.Radius, circle.Center.Y, 1));
                    vertices.Add(new WallVertex(circle.Center.X - circle.Radius, circle.Center.Y, 1));
                    closed = true;
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>Nét tim (WCS) của line / polyline / cung / đường tròn dạng <see cref="Curve2"/> — mỗi đoạn một đường (G5: cung giữ là cung).</summary>
        private static List<Curve2> CurvesOf(Curve curve)
        {
            var result = new List<Curve2>();
            if (!TryGetVertices(curve, out List<WallVertex> vertices, out bool closed))
            {
                return result;
            }

            if (curve is Circle circle)
            {
                result.Add(Curve2.Arc(circle.Center.ToVector2(), circle.Radius, 0, 2 * Math.PI));
                return result;
            }

            int n = vertices.Count;
            for (int i = 0; i < (closed ? n : n - 1); i++)
            {
                WallVertex a = vertices[i], b = vertices[(i + 1) % n];
                var p = new Vector2(a.X, a.Y);
                var q = new Vector2(b.X, b.Y);
                if (p.DistanceTo(q) <= TPArch.Core.Geometry.Tolerance.Length)
                {
                    continue;
                }

                result.Add(Math.Abs(a.Bulge) <= WallPath.StraightBulge ? Curve2.Line(p, q) : TPArch.Core.Grids.GridCurves.FromBulge(p, q, a.Bulge));
            }

            return result;
        }

        private static void PrintWarnings(Editor ed, IEnumerable<string> warnings)
        {
            List<string> list = warnings.Distinct().ToList();
            foreach (string warning in list)
            {
                ed.WriteMessage("\n  - " + warning);
            }

            if (list.Count > 0)
            {
                TPArch.UI.Feedback.Toasts.Warning(list.Count == 1 ? list[0] : list.Count + " cảnh báo — xem dòng lệnh");
            }
        }

        private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private static string M(double millimeters) =>
            WallQuantities.ToMeters(millimeters).ToString("0.000", CultureInfo.InvariantCulture);
    }
}
