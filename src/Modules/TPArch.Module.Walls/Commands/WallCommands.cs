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
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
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
        private const short PreviewColor = 4; // cyan

        [CommandMethod(WallCommandNames.Draw)]
        public void Draw()
        {
            Run("vẽ tường", (doc, ed, settings) =>
            {
                WallTemplate template = WallsRuntime.CurrentTemplate(settings);
                Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                var picked = new List<Point3d>(); // toạ độ UCS (để làm điểm gốc dây cao su)
                bool closed = false;

                using (var preview = new TransientPreview())
                {
                    // Mini panel (R2b): đổi kiểu / đường vẽ / cao ngay trong lúc vẽ; Tab đổi đường vẽ, Space lật phía.
                    Action refresh = () =>
                    {
                        template = WallsRuntime.CurrentTemplate(settings);
                        ShowPreview(preview, template, ToWcs(picked, ucs), settings);
                    };
                    WallDrawState draw = WallsRuntime.Draw;
                    var keys = new Dictionary<int, Action>
                    {
                        [KeyHook.VkTab] = () =>
                        {
                            draw.CycleJustification();
                            WallsRuntime.Panel?.RefreshDraw();
                            refresh();
                        },
                        [KeyHook.VkSpace] = () =>
                        {
                            draw.Flip();
                            WallsRuntime.Panel?.RefreshDraw();
                            refresh();
                        },
                    };
                    using (WallsRuntime.Panel?.ShowDraw(refresh))
                    using (new KeyHook(keys))
                    {
                    PromptPointResult first = ed.GetPoint("\nĐiểm đầu tường (Tab đổi đường vẽ, Space lật phía): ");
                    if (first.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    picked.Add(first.Value);
                    while (true)
                    {
                        var options = new PromptPointOptions("\nĐiểm tiếp theo / gõ chiều dài <Enter = kết thúc>")
                        {
                            UseBasePoint = true,
                            BasePoint = picked[picked.Count - 1],
                            AllowNone = true,
                            AppendKeywordsToMessage = true,
                        };
                        options.Keywords.Add("Close", "Dong", "Đóng");
                        options.Keywords.Add("Undo", "Lui", "Lùi");

                        PromptPointResult next = ed.GetPoint(options);
                        if (next.Status == PromptStatus.Keyword && next.StringResult == "Close")
                        {
                            if (picked.Count >= 3)
                            {
                                closed = true;
                                break;
                            }

                            ed.WriteMessage("\nCần ít nhất 3 điểm để đóng tường.");
                        }
                        else if (next.Status == PromptStatus.Keyword && next.StringResult == "Undo")
                        {
                            if (picked.Count > 1)
                            {
                                picked.RemoveAt(picked.Count - 1);
                            }
                        }
                        else if (next.Status == PromptStatus.None)
                        {
                            break;
                        }
                        else if (next.Status == PromptStatus.OK)
                        {
                            picked.Add(next.Value);
                        }
                        else
                        {
                            return; // ESC: không tạo gì
                        }

                        ShowPreview(preview, template, ToWcs(picked, ucs), settings);
                    }
                    }
                }

                template = WallsRuntime.CurrentTemplate(settings);
                if (picked.Count < 2)
                {
                    ed.WriteMessage("\nTP-Arch: cần ít nhất 2 điểm — chưa vẽ tường.");
                    return;
                }

                Wall wall = template.CreateWall(ToWcs(picked, ucs), closed, settings);
                var renderer = Render(doc.Database, settings, r => r.Create(wall));
                WallQuantities q = WallQuantities.Compute(wall);
                ed.WriteMessage(
                    $"\nTP-Arch: đã vẽ tường {wall.Name} dày {N(wall.Thickness)}, cao {N(wall.Height)}, dài {M(q.Length)} m.");
                PrintWarnings(ed, renderer.Warnings);
                AutoJoin(ed, doc.Database, settings);
            });
        }

        [CommandMethod(WallCommandNames.FromCurve)]
        public void FromCurve()
        {
            Run("chuyển line / polyline thành tường", (doc, ed, settings) =>
            {
                var options = new PromptSelectionOptions { MessageForAdding = "\nChọn line / polyline / cung / đường tròn để chuyển thành tường: " };
                var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE,LWPOLYLINE,ARC,CIRCLE") });
                PromptSelectionResult selection = ed.GetSelection(options, filter);
                if (selection.Status != PromptStatus.OK)
                {
                    return;
                }

                WallTemplate template = WallsRuntime.CurrentTemplate(settings);
                int created = 0;
                int skipped = 0;
                var invalid = new List<string>();
                var renderer = Render(doc.Database, settings, r =>
                {
                    Transaction tr = doc.Database.TransactionManager.TopTransaction;
                    foreach (ObjectId id in selection.Value.GetObjectIds())
                    {
                        var curve = (Curve)tr.GetObject(id, OpenMode.ForRead);
                        if (!TryGetVertices(curve, out List<WallVertex> vertices, out bool closed))
                        {
                            skipped++;
                            continue;
                        }

                        try
                        {
                            r.Create(template.CreateWall(vertices, closed, settings));
                            created++;
                        }
                        catch (ArgumentException ex)
                        {
                            invalid.Add(ex.Message);
                        }
                    }
                });

                ed.WriteMessage($"\nTP-Arch: đã tạo {created} tường.");
                if (skipped > 0)
                {
                    ed.WriteMessage($"\n  - Bỏ qua {skipped} đối tượng không đọc được.");
                }

                PrintWarnings(ed, invalid.Distinct().Select(m => "Bỏ qua: " + m).Concat(renderer.Warnings));
                if (created > 0)
                {
                    AutoJoin(ed, doc.Database, settings);
                }
            });
        }

        /// <summary>Chọn tường → mini panel sửa (R2b; bấm chọn tường khi không có lệnh cũng được).</summary>
        [CommandMethod(WallCommandNames.Edit)]
        public void Edit()
        {
            Run("chọn tường sửa", (doc, ed, settings) =>
            {
                var warnings = new List<string>();
                List<WallItem> walls = doc.Database.Run(tr => WallSelection.Prompt(ed, tr, "\nChọn tường cần sửa: ", warnings));
                PrintWarnings(ed, warnings);
                if (walls.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có tường TP-Arch nào được chọn.");
                    return;
                }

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
                    foreach (long handle in session.EditingHandles)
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

                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        if (patch.Delete)
                        {
                            r.Erase(reference);
                        }
                        else
                        {
                            int exterior = allWalls.Count > 0 ? WallExterior.ExteriorSideOnLevel(item.Wall, allWalls) : 0;
                            patch.ApplyTo(item.Wall, types, WallsRuntime.SettingsFor(item.Wall, settings, levelCache), exterior);
                            r.Update(reference, item.Wall);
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
                    WallsRuntime.Panel?.ShowEdit(walls);
                }
            });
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
            List<TempDim> dims = TempDimRules.WallDims(selected.Wall, others.Select(c => c.Wall));
            if (index < 0 || index >= dims.Count)
            {
                warnings.Add("Dim tạm đã đổi — chọn lại tường.");
                return 0;
            }

            Vector2 delta = TempDimRules.WallMoveFor(dims[index], value);
            List<Wall> changed = TempDimRules.MoveWall(selected.Wall, delta, others.Select(c => c.Wall));
            int count = 0;
            foreach (WallCandidate candidate in new[] { selected }.Concat(others.Where(c => changed.Contains(c.Wall))))
            {
                IReadOnlyList<string> errors = WallValidator.Validate(candidate.Wall);
                if (errors.Count > 0)
                {
                    throw new ArgumentException($"tường {candidate.Wall.Name}: {errors[0]}");
                }

                var reference = (BlockReference)tr.GetObject(candidate.Id, OpenMode.ForWrite, false, true);
                r.Update(reference, candidate.Wall);
                count++;
            }

            return count;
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
                    foreach (WallItem item in WallSelection.Prompt(ed, tr, "\nChọn tường cần xóa: ", warnings))
                    {
                        var reference = (BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite);
                        r.Erase(reference);
                        deleted++;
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
                    foreach (WallItem item in WallSelection.All(tr, doc.Database, warnings))
                    {
                        // Tường gắn tầng → cao độ của tầng đó (đổi cos tầng ở tab Công trình rồi "Áp dụng lại" là đúng từng tầng).
                        WallTemplate.RefreshFromSettings(item.Wall, WallsRuntime.SettingsFor(item.Wall, settings, levelCache));
                        var reference = (BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                        r.Update(reference, item.Wall);
                        count++;
                    }
                });

                ed.WriteMessage($"\nTP-Arch: đã vẽ lại {count} tường.");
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
                body(doc, ed, WallsRuntime.Settings.GetCurrent());
            }
            catch (ArgumentException ex)
            {
                ed.WriteMessage($"\nTP-Arch: chưa {action} được — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                WallsRuntime.Logger?.Error($"Lỗi khi {action}.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi {action} — {ex.Message} (chi tiết trong file log).");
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
            });
            return renderer!;
        }

        private static void ShowPreview(TransientPreview preview, WallTemplate template, List<Vector2> points, ProjectSettings settings)
        {
            preview.Clear();
            if (points.Count < 2)
            {
                return;
            }

            try
            {
                WallShape shape = WallGeometry.Compute(template.CreateWall(points, false, settings));
                preview.Add(EntityFactory.CreatePolyline(shape.LeftEdge, false), PreviewColor);
                preview.Add(EntityFactory.CreatePolyline(shape.RightEdge, false), PreviewColor);
            }
            catch (ArgumentException)
            {
                // Thông số chưa hợp lệ (vd. dày = 0): chỉ không có hình xem trước; lỗi sẽ báo khi tạo tường.
            }
        }

        private static List<Vector2> ToWcs(IEnumerable<Point3d> ucsPoints, Matrix3d ucs) =>
            ucsPoints.Select(p => p.TransformBy(ucs).ToVector2()).ToList();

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
            foreach (string warning in warnings.Distinct())
            {
                ed.WriteMessage("\n  - " + warning);
            }
        }

        private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

        private static string M(double millimeters) =>
            WallQuantities.ToMeters(millimeters).ToString("0.000", CultureInfo.InvariantCulture);
    }
}
