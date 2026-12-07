using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.UI.State;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// <c>TPA_XREF_SCOPE</c> — phạm vi chuẩn hóa xref (người dùng chốt 02/12, nút riêng "Phạm vi" đứng trước Tường; spec <c>docs/specs/project/xref-normalize.md</c> "Phạm vi"):
    /// kéo khung hai góc quanh mặt bằng (D = khoanh đa giác; nhớ cách lần trước) → mọi đối tượng trong Model có khung bao nằm TRỌN ngoài vùng (Core <see cref="XrefScope"/>) tô cam
    /// hình tạm → [V Xóa / H Hủy] → xóa một lần (một bước UNDO). Vắt qua ranh → giữ; đối tượng tool vẽ (có dữ liệu / vân tay) → giữ. Các bước Tường, Cửa, Cột, Trục sau đó chỉ còn
    /// thấy phần trong khung — layer tường / cửa rác nằm xa không làm lỗi mặt bằng chuẩn hóa. File xref có bản sao lưu gốc (câu 10).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        private const string XrefScopeModeKey = "xref.scope.mode";

        /// <summary>Hình tạm tối đa (khung bao vật sẽ xóa) — nhiều hơn chỉ vẽ khung phạm vi, tránh giật (quy tắc 33).</summary>
        private const int XrefScopePreviewLimit = 400;

        [CommandMethod(ProjectCommandNames.XrefScope)]
        public void XrefScopeCommand()
        {
            Run("phạm vi chuẩn hóa", (doc, ed, service) =>
            {
                // V7: nút nằm trên thanh "Đang chuẩn hóa" (hiện ở mọi tab bản vẽ) — lệnh XÓA nét ngoài vùng nên chỉ chạy trong tab xref của phiên (đã có bản sao lưu),
                // không bao giờ trên file tổng / bản vẽ đang làm việc (ở đó bước chuẩn hóa đã chỉ xét vùng quét chọn).
                if (XrefSession is null || !ReferenceEquals(XrefSession.Xref, doc))
                {
                    ed.WriteMessage("\nTP-Arch: Dọn ngoài vùng chỉ chạy trong tab xref đang chuẩn hóa — ở bản vẽ này cứ quét chọn vùng cần chuẩn hóa.");
                    TPArch.UI.Feedback.Toasts.Info("Dọn ngoài vùng: chỉ trong tab xref", "xref.normalize");
                    return;
                }

                Database db = doc.Database;
                bool polygon = string.Equals(ToolState.GetString(XrefScopeModeKey), "polygon", StringComparison.Ordinal);
                List<Vector2>? scope = AskScope(ed, ref polygon);
                if (scope is null)
                {
                    return;
                }

                ToolState.SetString(XrefScopeModeKey, polygon ? "polygon" : "window");
                var outside = new List<(ObjectId Id, Vector2 Min, Vector2 Max, string Layer)>();
                db.Run(tr =>
                {
                    var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
                    foreach (ObjectId id in model)
                    {
                        if (!(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || IsToolData(tr, entity))
                        {
                            continue;
                        }

                        Extents3d box;
                        try
                        {
                            box = entity.GeometricExtents;
                        }
                        catch (Autodesk.AutoCAD.Runtime.Exception)
                        {
                            continue; // không có khung bao (chữ rỗng…) → giữ
                        }

                        var min = new Vector2(box.MinPoint.X, box.MinPoint.Y);
                        var max = new Vector2(box.MaxPoint.X, box.MaxPoint.Y);
                        if (XrefScope.Outside(min, max, scope))
                        {
                            outside.Add((id, min, max, entity.Layer));
                        }
                    }
                });

                if (outside.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có đối tượng nào nằm ngoài phạm vi.");
                    return;
                }

                string layers = string.Join(", ", outside.GroupBy(o => o.Layer, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()).Take(5)
                    .Select(g => $"{g.Key} ({g.Count()})"));
                bool erase;
                using (var preview = new TransientPreview())
                {
                    preview.Add(Outline(scope), TransientPreview.TentativeColor);
                    foreach (var item in outside.Take(XrefScopePreviewLimit))
                    {
                        List<Vector2> box = XrefScope.Rectangle(item.Min, item.Max);
                        preview.Add(box.Count > 0 ? (Entity)Outline(box)
                            : new Line(new Point3d(item.Min.X, item.Min.Y, 0), new Point3d(item.Max.X, item.Max.Y, 0)), TransientPreview.TentativeColor); // nét thẳng trục: khung bao dẹt
                    }

                    var ask = new PromptKeywordOptions($"\nXóa {outside.Count} đối tượng nằm ngoài phạm vi (layer {layers})") { AllowNone = true };
                    ask.Keywords.AddKey("Erase", "V", "Xóa");
                    ask.Keywords.AddKey("Cancel", "H", "Hủy");
                    ask.Keywords.Default = "Erase";
                    PromptResult answer = ed.GetKeywords(ask);
                    erase = (answer.Status == PromptStatus.OK && answer.StringResult == "Erase") || answer.Status == PromptStatus.None;
                }

                if (!erase)
                {
                    return;
                }

                int erased = db.Run(tr =>
                {
                    int count = 0;
                    foreach (ObjectId id in outside.Select(o => o.Id).Where(i => !i.IsErased))
                    {
                        tr.GetObject(id, OpenMode.ForWrite, false, true).Erase(); // layer khóa vẫn xóa (bản gốc đã sao lưu)
                        count++;
                    }

                    return count;
                });
                string message = $"đã xóa {erased} đối tượng ngoài phạm vi chuẩn hóa";
                ed.WriteMessage("\nTP-Arch: " + message + " (U để lấy lại).");
                TPArch.UI.Feedback.Toasts.Success(char.ToUpper(message[0], CultureInfo.CurrentCulture) + message.Substring(1), "xref.scope");
            });
        }

        /// <summary>Khung hai góc (hoặc đa giác — D / K đổi cách, U lùi một đỉnh, Enter khép). null = Esc.</summary>
        private static List<Vector2>? AskScope(Editor ed, ref bool polygon)
        {
            while (true)
            {
                if (!polygon)
                {
                    var first = new PromptPointOptions("\nGóc thứ nhất khung phạm vi") { AllowNone = false };
                    first.Keywords.AddKey("Polygon", "D", "Đa giác");
                    PromptPointResult a = ed.GetPoint(first);
                    if (a.Status == PromptStatus.Keyword)
                    {
                        polygon = true;
                        continue;
                    }

                    if (a.Status != PromptStatus.OK)
                    {
                        return null;
                    }

                    PromptPointResult b = ed.GetCorner("\nGóc đối diện", a.Value);
                    if (b.Status != PromptStatus.OK)
                    {
                        return null;
                    }

                    List<Vector2> box = XrefScope.Rectangle(new Vector2(a.Value.X, a.Value.Y), new Vector2(b.Value.X, b.Value.Y));
                    if (box.Count == 0)
                    {
                        ed.WriteMessage("\nTP-Arch: khung phạm vi bằng 0 — kéo lại.");
                        continue;
                    }

                    return box;
                }

                var points = new List<Vector2>();
                using (var preview = new TransientPreview())
                {
                    while (true)
                    {
                        var next = new PromptPointOptions(points.Count == 0 ? "\nĐiểm đầu đa giác phạm vi" : points.Count < 3 ? "\nĐiểm kế" : "\nĐiểm kế, Enter khép đa giác")
                        {
                            AllowNone = points.Count >= 3,
                        };
                        if (points.Count == 0)
                        {
                            next.Keywords.AddKey("Window", "K", "Khung");
                        }
                        else
                        {
                            next.Keywords.AddKey("Undo", "U", "Lùi");
                            next.UseBasePoint = true;
                            next.UseDashedLine = true;
                            next.BasePoint = new Point3d(points[points.Count - 1].X, points[points.Count - 1].Y, 0);
                        }

                        PromptPointResult picked = ed.GetPoint(next);
                        if (picked.Status == PromptStatus.Keyword && picked.StringResult == "Window")
                        {
                            polygon = false;
                            break;
                        }

                        if (picked.Status == PromptStatus.Keyword && picked.StringResult == "Undo")
                        {
                            points.RemoveAt(points.Count - 1);
                        }
                        else if (picked.Status == PromptStatus.None && points.Count >= 3)
                        {
                            if (XrefScope.IsValid(points))
                            {
                                return points;
                            }

                            ed.WriteMessage("\nTP-Arch: đa giác không có diện tích — khoanh lại.");
                            points.Clear();
                        }
                        else if (picked.Status == PromptStatus.OK)
                        {
                            points.Add(new Vector2(picked.Value.X, picked.Value.Y));
                        }
                        else
                        {
                            return null;
                        }

                        preview.Clear();
                        if (points.Count >= 2)
                        {
                            preview.Add(Outline(points, closed: false), TransientPreview.TentativeColor);
                        }
                    }
                }
            }
        }

        private static Polyline Outline(IReadOnlyList<Vector2> points, bool closed = true)
        {
            var line = new Polyline();
            for (int i = 0; i < points.Count; i++)
            {
                line.AddVertexAt(i, new Point2d(points[i].X, points[i].Y), 0, 0, 0);
            }

            line.Closed = closed && points.Count >= 3;
            return line;
        }

        /// <summary>Đối tượng tool vẽ (dữ liệu BIM / vân tay / XData TP-Arch) → không xóa theo phạm vi.</summary>
        private static bool IsToolData(Transaction tr, Entity entity)
        {
            if (!entity.ExtensionDictionary.IsNull && (EnvelopeStore.Read(tr, entity) != null || Fingerprints.Read(tr, entity) != null))
            {
                return true;
            }

            ResultBuffer? data = entity.XData;
            if (data is null)
            {
                return false;
            }

            using (data)
            {
                return data.AsArray().Any(v => v.TypeCode == (int)DxfCode.ExtendedDataRegAppName && v.Value is string app
                    && app.StartsWith("TPA", StringComparison.OrdinalIgnoreCase)); // vd. TPA_NET_THAY (nét thấy chuẩn)
            }
        }
    }
}
