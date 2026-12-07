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
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Components.Services;
using TPArch.UI.State;
using Column = TPArch.Core.Components.Column;
using ColumnType = TPArch.Core.Components.ColumnType;

namespace TPArch.Module.Components.Commands
{
    /// <summary>
    /// <c>TPA_XREF_COLUMNS</c> — cột tool từ hình kín của mặt bằng đối tác (chuẩn hóa xref chặng X4, spec <c>docs/specs/project/xref-normalize.md</c> câu 4): bấm nét cột mẫu
    /// (được bấm vào nét NẰM TRONG block — file mẫu để cả 10 cột trong một block), nhiều layer được, L làm lại → mọi polyline kín / hình tròn trên các layer đó (ở Model và trong
    /// block đặt ở Model) → Core <see cref="XrefColumns"/> (chữ nhật → cột b × h đúng góc, tròn → cột tròn, mặt cột đúng lưới 1 mm của tường) → hình tạm cam → [V Vẽ / H Hủy] →
    /// cột tool (kiểu theo tiết diện, tự tạo nếu chưa có), tầng đang vẽ, cao theo tầng; tường tự dừng ở mặt cột. Xóa nét + hatch cột cũ (block chỉ chứa cột → xóa cả block).
    /// Một lệnh = một bước UNDO. Layer mẫu nhớ trên máy.
    /// </summary>
    public sealed partial class ComponentCommands
    {
        private const string XrefColumnLayersKey = "xref.columns.layers";

        [CommandMethod(ComponentCommandNames.FromPartner)]
        public void ColumnsFromPartner()
        {
            Run("dựng cột từ nét đối tác", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<string> layers = (ToolState.GetString(XrefColumnLayersKey) ?? string.Empty).Split('|').Where(s => s.Trim().Length > 0).ToList();
                if (!AskColumnLayers(ed, db, layers))
                {
                    return;
                }

                ToolState.SetString(XrefColumnLayersKey, string.Join("|", layers));
                if (!(NormalizeScope.Ask(ed) is NormalizeScope scope)) // V7-2: chỉ hình vừa quét chọn + đúng layer đã hút
                {
                    return;
                }

                PartnerColumns input = db.Run(tr => ReadPartnerColumns(tr, db, layers, scope));
                if (input.Shapes.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không thấy hình kín nào trong vùng quét trên layer đã hút.");
                    return;
                }

                // Mặt cột đúng lưới 1 mm của tường đã chuẩn hóa (02/12) — chưa có tường thì chỉ làm tròn tiết diện.
                (double X, double Y)? grid = input.Walls.Count > 0 ? XrefDoors.GridOrigin(input.Walls) : ((double, double)?)null;
                var traced = new List<(PartnerShape Shape, TracedColumn Column)>();
                int odd = 0;
                foreach (PartnerShape shape in input.Shapes)
                {
                    TracedColumn? column = shape.Radius > 0 ? XrefColumns.FromCircle(shape.Points[0], shape.Radius, grid) : XrefColumns.FromOutline(shape.Points, grid);
                    if (column is null)
                    {
                        odd++;
                        continue;
                    }

                    traced.Add((shape, column));
                }

                List<Vector2> existing = db.Run(tr => ColumnReader.All(tr, db).Select(c => c.Column.Center).ToList());
                int duplicate = traced.RemoveAll(t => ColumnRules.Occupied(existing, t.Column.Center));
                if (traced.Count == 0)
                {
                    ed.WriteMessage($"\nTP-Arch: không có cột mới ({odd} hình không phải chữ nhật / tròn, {duplicate} chỗ đã có cột).");
                    return;
                }

                bool draw;
                using (var preview = new TransientPreview())
                {
                    foreach ((PartnerShape _, TracedColumn column) in traced)
                    {
                        preview.Add(Loop(column.Outline), TransientPreview.TentativeColor);
                    }

                    string sizes = string.Join(", ", traced.GroupBy(t => ColumnRules.SizeText(t.Column.Shape, t.Column.Width, t.Column.Depth)).OrderBy(g => g.Key)
                        .Select(g => g.Key + " × " + g.Count().ToString(CultureInfo.InvariantCulture)));
                    var ask = new PromptKeywordOptions($"\nTìm được {traced.Count} cột ({sizes})" + (odd > 0 ? $", {odd} hình lạ giữ nguyên" : string.Empty)) { AllowNone = true };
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

                LevelSpan level = ComponentsRuntime.CurrentLevel();
                int createdTypes = 0, erased = 0, keptBlocks = 0;
                var warnings = new List<string>();
                db.Run(tr =>
                {
                    List<ColumnType> types = ColumnTypeStore.Read(tr, db, out _);
                    var renderer = new ColumnRenderer(tr, db, settings);
                    foreach ((PartnerShape _, TracedColumn traced1) in traced)
                    {
                        ColumnType type = XrefColumns.TypeFor(types, traced1, out bool created, out bool turned);
                        createdTypes += created ? 1 : 0;
                        Column column = ColumnRules.Create(type, traced1.Center, traced1.Rotation + (turned ? Math.PI / 2 : 0), string.Empty);
                        ColumnRules.ApplyLevel(column, level.Id, level.Bottom, level.Top);
                        renderer.Create(column);
                    }

                    if (createdTypes > 0)
                    {
                        ColumnTypeStore.Write(tr, db, types);
                    }

                    warnings.AddRange(renderer.Warnings);

                    // Nét gốc đã thành cột + hatch cột cũ nằm trong cột (câu 2). Block chỉ chứa cột / hatch cột → xóa cả block; còn thứ khác → giữ, báo.
                    List<IReadOnlyList<Vector2>> outlines = traced.Select(t => t.Column.Outline).ToList();
                    bool Consumed(PartnerShape s) => traced.Any(t => ReferenceEquals(t.Shape, s))
                        || (s.IsHatch && s.Loops.All(loop => outlines.Any(o => XrefColumns.Inside(loop, o))));
                    foreach (IGrouping<ObjectId, PartnerShape> owner in input.Shapes.Concat(input.Hatches).GroupBy(s => s.Owner))
                    {
                        if (owner.Key.IsNull)
                        {
                            foreach (PartnerShape shape in owner.Where(Consumed))
                            {
                                tr.GetObject(shape.Id, OpenMode.ForWrite).Erase();
                                erased++;
                            }
                        }
                        else if (owner.All(Consumed) && owner.Count() == input.BlockSizes[owner.Key])
                        {
                            tr.GetObject(owner.Key, OpenMode.ForWrite).Erase();
                            erased += owner.Count();
                        }
                        else if (owner.Any(Consumed))
                        {
                            keptBlocks++;
                        }
                    }
                });

                RetrimBeams(db, settings); // dầm đi qua cột mới: cắt nét trong cột
                ComponentsRuntime.ColumnTypes?.Refresh();
                string text = $"đã dựng {traced.Count} cột từ nét đối tác"
                    + (createdTypes > 0 ? $", tạo {createdTypes} kiểu cột mới" : string.Empty)
                    + $"; xóa {erased} nét / hatch cột cũ"
                    + (odd > 0 ? $", giữ {odd} hình lạ" : string.Empty)
                    + (duplicate > 0 ? $", bỏ {duplicate} chỗ đã có cột" : string.Empty)
                    + (keptBlocks > 0 ? $", giữ {keptBlocks} block có thứ khác ngoài cột" : string.Empty);
                ed.WriteMessage("\nTP-Arch: " + text + ".");
                TPArch.UI.Feedback.Toasts.Success(char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1), "xref.columns");
                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>Bấm nét cột mẫu (kể cả nét trong block) tới khi Enter; L = làm lại. Có layer nhớ từ trước → Enter ngay là dùng. false = Esc.</summary>
        private static bool AskColumnLayers(Editor ed, Database db, List<string> layers)
        {
            while (true)
            {
                string known = layers.Count == 0 ? "chưa hút layer" : "đã hút: " + string.Join(", ", layers);
                var options = new PromptNestedEntityOptions($"\nBấm nét cột mẫu để hút layer ({known}), Enter xong") { AllowNone = true };
                options.Keywords.AddKey("Reset", "L", "Làm lại");
                PromptNestedEntityResult picked = ed.GetNestedEntity(options);
                if (picked.Status == PromptStatus.Keyword)
                {
                    layers.Clear();
                    continue;
                }

                if (picked.Status == PromptStatus.None)
                {
                    if (layers.Count > 0)
                    {
                        return true;
                    }

                    ed.WriteMessage("\nTP-Arch: bấm ít nhất một nét cột mẫu.");
                    continue;
                }

                if (picked.Status != PromptStatus.OK)
                {
                    return false;
                }

                string layer = db.Run(tr => tr.GetObject(picked.ObjectId, OpenMode.ForRead) is Entity e ? e.Layer : string.Empty);
                if (layer.Length > 0 && !layers.Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase)))
                {
                    layers.Add(layer);
                }
            }
        }

        /// <summary>Một hình của đối tác: polyline kín / hình tròn (cột ứng viên) hoặc hatch (có thể là hatch cột); <see cref="Owner"/> = block chứa nó (Null = ở Model).</summary>
        private sealed class PartnerShape
        {
            public ObjectId Id { get; set; }

            public ObjectId Owner { get; set; }

            public List<Vector2> Points { get; set; } = new List<Vector2>();

            public double Radius { get; set; }

            public bool IsHatch { get; set; }

            public List<List<Vector2>> Loops { get; set; } = new List<List<Vector2>>();
        }

        private sealed class PartnerColumns
        {
            public List<PartnerShape> Shapes { get; } = new List<PartnerShape>();

            public List<PartnerShape> Hatches { get; } = new List<PartnerShape>();

            /// <summary>Số đối tượng trong định nghĩa block của mỗi bản chèn có hình cột.</summary>
            public Dictionary<ObjectId, int> BlockSizes { get; } = new Dictionary<ObjectId, int>();

            public List<TPArch.Core.Walls.Wall> Walls { get; } = new List<TPArch.Core.Walls.Wall>();
        }

        /// <summary>Đọc Model: hình kín trên layer mẫu + hatch (ở Model và trong block đặt ở Model, toạ độ thật); tường tool (gốc lưới 1 mm). Bỏ đối tượng của tool.</summary>
        private static PartnerColumns ReadPartnerColumns(Transaction tr, Database db, List<string> layers, NormalizeScope scope)
        {
            var input = new PartnerColumns();
            bool On(string layer) => layers.Any(l => string.Equals(l, layer, StringComparison.OrdinalIgnoreCase));
            ObjectId modelId = SymbolUtilityServices.GetBlockModelSpaceId(db);
            input.Walls.AddRange(WallEntities.InSpace(tr, modelId).Select(w => w.Wall));
            var model = (BlockTableRecord)tr.GetObject(modelId, OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (!scope.Contains(id) || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || ColumnReader.TryRead(tr, id) != null || WallEntities.RegionTag(entity) != null
                    || WallEntities.IsWall(tr, entity))
                {
                    continue;
                }

                if (entity is BlockReference reference && !reference.IsDynamicBlock)
                {
                    var block = (BlockTableRecord)tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead);
                    if (block.IsFromExternalReference || block.IsLayout)
                    {
                        continue;
                    }

                    int count = 0, found = 0;
                    foreach (ObjectId inner in block)
                    {
                        count++;
                        if (tr.GetObject(inner, OpenMode.ForRead) is Entity child && Read(child, reference.BlockTransform, On, id) is PartnerShape shape)
                        {
                            (shape.IsHatch ? input.Hatches : input.Shapes).Add(shape);
                            found += shape.IsHatch ? 0 : 1;
                        }
                    }

                    if (found > 0)
                    {
                        input.BlockSizes[id] = count;
                    }
                    else
                    {
                        input.Hatches.RemoveAll(h => h.Owner == id);
                    }

                    continue;
                }

                if (Read(entity, Matrix3d.Identity, On, ObjectId.Null) is PartnerShape own)
                {
                    own.Id = id;
                    (own.IsHatch ? input.Hatches : input.Shapes).Add(own);
                }
            }

            return input;
        }

        /// <summary>Polyline kín / hình tròn trên layer mẫu → ứng viên cột; hatch (mọi layer) → vòng hatch. <paramref name="map"/> = biến đổi bản chèn block.</summary>
        private static PartnerShape? Read(Entity entity, Matrix3d map, Func<string, bool> onLayer, ObjectId owner)
        {
            Vector2 P(Point3d p) => p.TransformBy(map).ToVector2();
            if (entity is Hatch hatch)
            {
                var loops = new List<List<Vector2>>();
                for (int i = 0; i < hatch.NumberOfLoops; i++)
                {
                    HatchLoop loop = hatch.GetLoopAt(i);
                    var points = new List<Vector2>();
                    if (loop.IsPolyline)
                    {
                        foreach (BulgeVertex vertex in loop.Polyline)
                        {
                            points.Add(P(new Point3d(vertex.Vertex.X, vertex.Vertex.Y, 0)));
                        }
                    }
                    else
                    {
                        foreach (Curve2d curve in loop.Curves)
                        {
                            points.Add(P(new Point3d(curve.StartPoint.X, curve.StartPoint.Y, 0)));
                        }
                    }

                    if (points.Count >= 3)
                    {
                        loops.Add(points);
                    }
                }

                return loops.Count == 0 ? null : new PartnerShape { Id = hatch.ObjectId, Owner = owner, IsHatch = true, Loops = loops };
            }

            if (!onLayer(entity.Layer))
            {
                return null;
            }

            if (entity is Polyline polyline && polyline.Closed && polyline.NumberOfVertices >= 3
                && Enumerable.Range(0, polyline.NumberOfVertices).All(i => Math.Abs(polyline.GetBulgeAt(i)) < 1e-9))
            {
                return new PartnerShape
                {
                    Id = polyline.ObjectId,
                    Owner = owner,
                    Points = Enumerable.Range(0, polyline.NumberOfVertices).Select(i => P(polyline.GetPoint3dAt(i))).ToList(),
                };
            }

            if (entity is Circle circle)
            {
                Vector3d radius = new Vector3d(circle.Radius, 0, 0).TransformBy(map);
                return new PartnerShape { Id = circle.ObjectId, Owner = owner, Points = new List<Vector2> { P(circle.Center) }, Radius = radius.Length };
            }

            return null;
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
