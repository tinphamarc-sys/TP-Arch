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
using TPArch.Core.Project;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.State;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// <c>TPA_XREF_WALLS</c> — tường chuẩn từ NÉT RỜI của mặt bằng đối tác (spec <c>docs/specs/project/xref-normalize.md</c>, chặng X2; chạy trong tab file xref, hoặc bản vẽ bất kỳ):
    /// bấm từng nét mẫu (nét tường / hatch tường — nhiều layer được, câu 4) → Enter → tool dò mọi tường trên các layer đó (Core <see cref="WallTrace"/>), hiện hình tạm → Vẽ: tường tool
    /// theo tim, bề dày đúng nét (kiểu <c>T&lt;dày&gt;</c> tự tạo — câu 5), tự nối góc; phần hatch tường không thành dải dày đều (tường vát, hộp, gờ) = TƯỜNG VÙNG TỰ DO hình đúng
    /// nét gốc (câu 12, <see cref="WallFree"/>). XÓA nét gốc nằm trong phần đã chuẩn hóa (hợp các tường + vùng tự do) và hatch tường (câu 2); nét lạ: GIỮ, báo. Một lệnh = một
    /// bước UNDO. Layer mẫu nhớ trên máy (mục 22).
    /// </summary>
    public sealed partial class WallCommands
    {
        private const string WallLayersKey = "xref.walls.layers";
        private const string WallHatchLayersKey = "xref.walls.hatchLayers";

        [CommandMethod(WallCommandNames.FromPartnerLines)]
        public void FromPartnerLines()
        {
            Run("dựng tường từ nét đối tác", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<string> lineLayers = Split(ToolState.GetString(WallLayersKey));
                List<string> hatchLayers = Split(ToolState.GetString(WallHatchLayersKey));
                if (!AskSampleLayers(ed, db, lineLayers, hatchLayers))
                {
                    return;
                }

                ToolState.SetString(WallLayersKey, NormalizeLayers.Format(lineLayers));
                ToolState.SetString(WallHatchLayersKey, NormalizeLayers.Format(hatchLayers));
                if (!(NormalizeScope.Ask(ed) is NormalizeScope scope)) // V7-2: chỉ nét vừa quét chọn + đúng layer đã hút
                {
                    return;
                }

                PartnerWallInput input = db.Run(tr => ReadPartnerWalls(tr, db, lineLayers, hatchLayers, scope));
                WallTraceResult traced = WallTrace.Trace(input.Faces.Where(f => !f.Arc).Select(f => f.Segment), input.Openings, input.Areas.Select(a => (IReadOnlyList<Vector2>)a.Loop));
                if (traced.Walls.Count == 0 && traced.Regions.Count == 0)
                {
                    if (!TidyExisting(ed, db, settings, scope)) // file đã chuẩn hóa: bấm lại = cân chỉnh tại chỗ (spec deploy-precision P4)
                    {
                        ed.WriteMessage("\nTP-Arch: không dò được tường nào trong vùng quét (cần cặp nét song song cách 50–450 mm trên layer đã hút).");
                    }

                    return;
                }

                string thicknesses = string.Join(", ", traced.Walls.Select(w => w.Thickness).GroupBy(t => Math.Round(t, 1)).OrderBy(g => g.Key)
                    .Select(g => g.Key.ToString("0.#", CultureInfo.InvariantCulture) + " × " + g.Count().ToString(CultureInfo.InvariantCulture)));
                bool draw;
                using (var preview = new TransientPreview())
                {
                    foreach (TracedWall wall in traced.Walls)
                    {
                        preview.Add(Outline(wall), TransientPreview.TentativeColor);
                    }

                    foreach (List<Vector2> region in traced.Regions)
                    {
                        preview.Add(Loop(region), TransientPreview.TentativeColor);
                    }

                    var ask = new PromptKeywordOptions($"\nTìm được {traced.Walls.Count} tường (dày {thicknesses})"
                        + (traced.Regions.Count > 0 ? $", {traced.Regions.Count} tường vùng tự do (vát / hình đặc biệt)" : string.Empty)) { AllowNone = true };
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

                int createdTypes = 0, erased = 0, kept = 0, freeWalls = 0;
                var drawnRegions = new List<IReadOnlyList<Vector2>>();
                var keepAreas = new HashSet<int>();
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    List<WallType> types = WallTypeStore.Read(tr, db, settings, out _);
                    WallTemplate TemplateFor(WallType type)
                    {
                        WallTemplate template = WallTemplate.FromSettings(settings);
                        WallTypeRules.ApplyTo(type, template);
                        template.Justification = WallJustification.Center;
                        template.AxisOffset = 0;
                        return template;
                    }

                    foreach (TracedWall wall in traced.Walls)
                    {
                        WallType type = WallTypeRules.ForThickness(types, wall.Thickness, out bool created);
                        createdTypes += created ? 1 : 0;
                        r.Create(TemplateFor(type).CreateWall(new[] { wall.Start, wall.End }, false, settings));
                    }

                    // Tường vùng tự do (câu 12): hình = đường bao phần hatch tường không thành dải dày đều; kiểu = kiểu không trát gần bề dày trung bình nhất.
                    for (int i = 0; i < traced.Regions.Count; i++)
                    {
                        List<Vector2> region = traced.Regions[i];
                        try
                        {
                            (Vector2 start, Vector2 end, double mean) = WallFree.Axis(WallFree.Clean(region));
                            WallType type = WallTypeRules.ForFree(types, mean, out bool created);
                            createdTypes += created ? 1 : 0;
                            Wall free = TemplateFor(type).CreateWall(new[] { start, end }, false, settings);
                            WallFree.Apply(free, region);
                            r.Create(free);
                            drawnRegions.Add(region);
                            freeWalls++;
                        }
                        catch (ArgumentException ex)
                        {
                            keepAreas.UnionWith(traced.RegionAreas[i]); // vùng hỏng (đường bao suy biến) → giữ hatch gốc ở đó
                            WallsRuntime.Logger?.Error("Không dựng được tường vùng tự do.", ex);
                        }
                    }

                    if (createdTypes > 0)
                    {
                        WallTypeStore.Write(tr, db, types);
                    }

                    // Nét gốc: nằm trong phần đã chuẩn hóa (hợp các tường + tường vùng tự do — nét mặt ngoài liền cả dãy tường cũng tính) → xóa (câu 2); nét lạ → giữ. Hatch tường:
                    // xóa hết (đã thành tường / tường vùng tự do), trừ hatch của vùng không dựng được.
                    foreach (IGrouping<ObjectId, PartnerFace> entity in input.Faces.GroupBy(f => f.Id))
                    {
                        if (entity.All(f => WallTrace.Covered(traced.Walls, drawnRegions, traced.Snapped(f.Segment))) && !entity.Any(f => f.Arc))
                        {
                            tr.GetObject(entity.Key, OpenMode.ForWrite).Erase();
                            erased++;
                        }
                        else
                        {
                            kept++;
                        }
                    }

                    foreach (IGrouping<ObjectId, (ObjectId Id, int Index)> hatch in input.Areas.Select((a, i) => (a.Id, Index: i)).GroupBy(a => a.Id))
                    {
                        if (hatch.Any(a => keepAreas.Contains(a.Index)))
                        {
                            kept++;
                            continue;
                        }

                        tr.GetObject(hatch.Key, OpenMode.ForWrite).Erase();
                        erased++;
                    }
                });

                WallsRuntime.Types?.Refresh();
                AutoJoin(ed, db, settings);
                string text = $"đã dựng {traced.Walls.Count} tường"
                    + (freeWalls > 0 ? $" + {freeWalls} tường vùng tự do" : string.Empty)
                    + " từ nét đối tác"
                    + (traced.Adjusted > 0 ? $" (nắn {traced.Adjusted} nét hở / lệch / xiên dưới 4 mm)" : string.Empty)
                    + (createdTypes > 0 ? $", tạo {createdTypes} kiểu tường mới" : string.Empty)
                    + $"; xóa {erased} nét / hatch gốc" + (kept > 0 ? $", giữ {kept} nét lạ" : string.Empty);
                ed.WriteMessage("\nTP-Arch: " + text + ".");
                TPArch.UI.Feedback.Toasts.Success(char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1), "xref.walls");
                PrintWarnings(ed, renderer.Warnings);
                TidyExisting(ed, db, settings, scope); // tường tool cũ trong vùng quét còn dày lẻ / cửa lệch → cân chỉnh luôn (P4)
            });
        }

        /// <summary>
        /// "Chuẩn hóa lại" (spec deploy-precision P4, người dùng 16/12): tường TOOL trong vùng quét có bề dày lẻ → số tròn, giữ mặt thẳng hàng tường bên cạnh (Core <see cref="WallTidy"/>);
        /// ô cửa bề rộng lẻ / cách đầu tường ≤ 4 mm → tròn / khít. Hỏi Vẽ / Hủy như bước dựng tường. false = không có gì để chỉnh.
        /// </summary>
        private static bool TidyExisting(Editor ed, Database db, ProjectSettings settings, NormalizeScope scope)
        {
            var warnings = new List<string>();
            List<WallItem> items = db.Run(tr => WallSelection.All(tr, db, warnings));
            List<Wall> walls = items.Select(i => i.Wall).ToList();
            List<WallTidyChange> thick = WallTidy.Thicknesses(walls, i => scope.Contains(items[i].Id));
            List<Wall> trial = items.Where(i => scope.Contains(i.Id)).Select(i => JsonCodec.Deserialize<Wall>(JsonCodec.Serialize(i.Wall))).ToList();
            int doors = trial.Count(WallTidy.Openings);
            if (thick.Count == 0 && doors == 0)
            {
                return false;
            }

            string sizes = string.Join(", ", thick.GroupBy(c => (From: Math.Round(walls[c.Index].Thickness, 1), To: c.Thickness)).OrderBy(g => g.Key.From)
                .Select(g => g.Key.From.ToString("0.#", CultureInfo.InvariantCulture) + " → " + g.Key.To.ToString("0.#", CultureInfo.InvariantCulture)));
            var ask = new PromptKeywordOptions("\nChuẩn hóa lại: " + (thick.Count > 0 ? $"{thick.Count} tường dày lẻ ({sizes})" : string.Empty)
                + (thick.Count > 0 && doors > 0 ? ", " : string.Empty) + (doors > 0 ? $"cửa lệch trên {doors} tường" : string.Empty)) { AllowNone = true };
            ask.Keywords.AddKey("Draw", "V", "Vẽ");
            ask.Keywords.AddKey("Cancel", "H", "Hủy");
            ask.Keywords.Default = "Draw";
            PromptResult answer = ed.GetKeywords(ask);
            if (!((answer.Status == PromptStatus.OK && answer.StringResult == "Draw") || answer.Status == PromptStatus.None))
            {
                return true;
            }

            int updated = 0, createdTypes = 0;
            WallRenderer renderer = Render(db, settings, r =>
            {
                Transaction tr = db.TransactionManager.TopTransaction;
                List<WallType> types = WallTypeStore.Read(tr, db, settings, out _);
                var changed = new HashSet<int>();
                foreach (WallTidyChange change in thick)
                {
                    WallType type = WallTypeRules.ForThickness(types, change.Thickness, out bool created);
                    createdTypes += created ? 1 : 0;
                    if (WallTypeRules.ApplyTo(type, walls[change.Index], change.KeepSide))
                    {
                        changed.Add(change.Index);
                    }
                }

                for (int i = 0; i < items.Count; i++)
                {
                    if (scope.Contains(items[i].Id) && WallTidy.Openings(walls[i]))
                    {
                        changed.Add(i);
                    }
                }

                if (createdTypes > 0)
                {
                    WallTypeStore.Write(tr, db, types);
                }

                foreach (int i in changed)
                {
                    r.Update((Entity)tr.GetObject(items[i].Id, OpenMode.ForWrite, false, true), walls[i]);
                    updated++;
                }
            });

            WallsRuntime.Types?.Refresh();
            if (updated > 0)
            {
                AutoJoin(ed, db, settings); // đổi bề dày → chỗ giao tính lại
            }

            string text = $"chuẩn hóa lại {updated} tường" + (createdTypes > 0 ? $", tạo {createdTypes} kiểu tường mới" : string.Empty);
            ed.WriteMessage("\nTP-Arch: " + text + ".");
            TPArch.UI.Feedback.Toasts.Success(char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1), "xref.walls");
            PrintWarnings(ed, warnings.Concat(renderer.Warnings));
            return true;
        }

        /// <summary>Bấm nét / hatch mẫu tới khi Enter; X = xóa layer đã hút, hút lại từ đầu. Có sẵn layer nhớ từ lần trước → Enter ngay là dùng luôn. false = Esc.</summary>
        private static bool AskSampleLayers(Editor ed, Database db, List<string> lineLayers, List<string> hatchLayers)
        {
            while (true)
            {
                string known = lineLayers.Count == 0 ? "chưa hút layer" : "đã hút nét: " + string.Join(", ", lineLayers)
                    + (hatchLayers.Count > 0 ? "; hatch: " + string.Join(", ", hatchLayers) : string.Empty);
                var options = new PromptEntityOptions($"\nBấm nét tường / hatch tường mẫu để hút layer ({known}), Enter xong") { AllowNone = true };
                options.Keywords.AddKey("Reset", "X", "Xóa layer"); // không dùng L: ở lời nhắc chọn đối tượng AutoCAD hiểu L là Last (thử 07/12)
                PromptEntityResult picked = ed.GetEntity(options);
                if (picked.Status == PromptStatus.Keyword)
                {
                    lineLayers.Clear();
                    hatchLayers.Clear();
                    continue;
                }

                if (picked.Status == PromptStatus.None)
                {
                    if (lineLayers.Count > 0)
                    {
                        return true;
                    }

                    ed.WriteMessage("\nTP-Arch: bấm ít nhất một nét tường mẫu.");
                    continue;
                }

                if (picked.Status != PromptStatus.OK)
                {
                    return false;
                }

                (string layer, bool hatch) = db.Run(tr => tr.GetObject(picked.ObjectId, OpenMode.ForRead) is Entity e ? (e.Layer, e is Hatch) : (string.Empty, false));
                List<string> target = hatch ? hatchLayers : lineLayers;
                if (layer.Length > 0 && !target.Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase)))
                {
                    target.Add(layer);
                }
            }
        }

        private static List<string> Split(string text) => NormalizeLayers.Parse(text);

        /// <summary>Một đoạn mặt tường của một đối tượng gốc (cạnh polyline có cung → <see cref="Arc"/>: chưa nhận, giữ đối tượng).</summary>
        private sealed class PartnerFace
        {
            public PartnerFace(ObjectId id, Segment2 segment, bool arc)
            {
                Id = id;
                Segment = segment;
                Arc = arc;
            }

            public ObjectId Id { get; }

            public Segment2 Segment { get; }

            public bool Arc { get; }
        }

        private sealed class PartnerWallInput
        {
            public List<PartnerFace> Faces { get; } = new List<PartnerFace>();

            public List<(ObjectId Id, List<Vector2> Loop)> Areas { get; } = new List<(ObjectId, List<Vector2>)>();

            public List<Vector2> Openings { get; } = new List<Vector2>();
        }

        /// <summary>
        /// Đọc Model: nét trên layer tường (đường, cạnh polyline), vòng hatch trên layer hatch tường — CHỈ đối tượng trong vùng quét <paramref name="scope"/> (V7-2); điểm chèn
        /// block (cửa — nối tường qua khe) lấy cả ngoài vùng (chỉ là gợi ý). Bỏ đối tượng của tool.
        /// </summary>
        private static PartnerWallInput ReadPartnerWalls(Transaction tr, Database db, List<string> lineLayers, List<string> hatchLayers, NormalizeScope scope)
        {
            var input = new PartnerWallInput();
            bool On(List<string> layers, string layer) => NormalizeLayers.Contains(layers, layer);
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || WallSelection.IsToolEntity(tr, entity))
                {
                    continue;
                }

                if (entity is BlockReference reference)
                {
                    input.Openings.Add(reference.Position.ToVector2());
                    continue;
                }

                if (!scope.Contains(id))
                {
                    continue;
                }

                if (entity is Hatch hatch && On(hatchLayers, hatch.Layer))
                {
                    for (int i = 0; i < hatch.NumberOfLoops; i++)
                    {
                        List<Vector2> loop = HatchLoop(hatch.GetLoopAt(i));
                        if (loop.Count >= 3)
                        {
                            input.Areas.Add((id, loop));
                        }
                    }

                    continue;
                }

                if (!On(lineLayers, entity.Layer))
                {
                    continue;
                }

                if (entity is Line line)
                {
                    input.Faces.Add(new PartnerFace(id, new Segment2(line.StartPoint.ToVector2(), line.EndPoint.ToVector2()), false));
                }
                else if (entity is Polyline polyline)
                {
                    int count = polyline.Closed ? polyline.NumberOfVertices : polyline.NumberOfVertices - 1;
                    for (int i = 0; i < count; i++)
                    {
                        Point2d a = polyline.GetPoint2dAt(i), b = polyline.GetPoint2dAt((i + 1) % polyline.NumberOfVertices);
                        input.Faces.Add(new PartnerFace(id, new Segment2(a.ToVector2(), b.ToVector2()), Math.Abs(polyline.GetBulgeAt(i)) > 1e-9));
                    }
                }
            }

            return input;
        }

        /// <summary>Vòng hatch → đỉnh (cạnh cung lấy dây cung — đủ để lọc / tìm vùng).</summary>
        private static List<Vector2> HatchLoop(HatchLoop loop)
        {
            var points = new List<Vector2>();
            if (loop.IsPolyline)
            {
                foreach (BulgeVertex vertex in loop.Polyline)
                {
                    points.Add(vertex.Vertex.ToVector2());
                }
            }
            else
            {
                foreach (Curve2d curve in loop.Curves)
                {
                    points.Add(curve.StartPoint.ToVector2());
                }
            }

            if (points.Count > 1 && points[0].IsEqualTo(points[points.Count - 1], 0.01))
            {
                points.RemoveAt(points.Count - 1);
            }

            return points;
        }

        private static Polyline Outline(TracedWall wall)
        {
            Vector2 u = (wall.End - wall.Start) / Math.Max(wall.Length, TPArch.Core.Geometry.Tolerance.Length);
            Vector2 n = new Vector2(-u.Y, u.X) * (wall.Thickness / 2);
            return Loop(new List<Vector2> { wall.Start - n, wall.End - n, wall.End + n, wall.Start + n });
        }

        private static Polyline Loop(IReadOnlyList<Vector2> points)
        {
            var polyline = new Polyline();
            for (int i = 0; i < points.Count; i++)
            {
                polyline.AddVertexAt(i, new Point2d(points[i].X, points[i].Y), 0, 0, 0);
            }

            polyline.Closed = true;
            return polyline;
        }
    }
}
