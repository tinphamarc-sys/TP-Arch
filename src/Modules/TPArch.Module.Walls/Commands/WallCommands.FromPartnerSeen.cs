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
using TPArch.Core.Project;
using TPArch.Core.Geometry;
using TPArch.Core.Interop;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.UI.State;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// <c>TPA_XREF_SEEN</c> — NÉT THẤY chuẩn từ nét đối tác (người dùng chốt 01/12, hỏi 2 câu: "Polyline chuẩn" + "Pick mẫu + pick thêm"): bấm nét mẫu → mọi nét cùng layer
    /// (nhiều layer được); P = quét / bấm thêm từng nét ở layer khác (vd. bệ cửa sổ vẽ trên layer tường); X = xóa layer đã hút, làm lại; Enter → nắn nét (hở / lệch / xiên dưới 2 mm), đầu nét
    /// sát mặt tường tool bắt đúng lên mặt tường, nối đoạn liền thành polyline (Core <see cref="SeenLineRules"/>) → hình tạm cam → [V Vẽ / H Hủy] → polyline lên layer Nét thấy
    /// theo ⚙ Tiêu chuẩn (đóng vân tay, thẻ <see cref="SeenLines"/>), XÓA nét gốc. Nét cung giữ hình, chỉ chuyển layer. Một lệnh = một bước UNDO. Layer mẫu nhớ trên máy.
    /// <c>TPA_SEEN_EDIT</c> — mini panel nét thấy đổi loại nét (thấy / khuất / mảnh) của nét đang chọn.
    /// </summary>
    public sealed partial class WallCommands
    {
        private const string SeenLayersKey = "xref.seen.layers";

        [CommandMethod(WallCommandNames.FromPartnerSeen)]
        public void FromPartnerSeen()
        {
            Run("chuẩn hóa nét thấy", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<string> layers = Split(ToolState.GetString(SeenLayersKey));
                var extra = new HashSet<ObjectId>();
                if (!AskSeenSamples(ed, db, layers, extra))
                {
                    return;
                }

                ToolState.SetString(SeenLayersKey, NormalizeLayers.Format(layers));
                NormalizeScope? scope = layers.Count > 0 ? NormalizeScope.Ask(ed) : NormalizeScope.Of(extra); // V7-2; chỉ pick từng nét (P) → không cần quét
                if (scope is null)
                {
                    return;
                }

                SeenInput input = db.Run(tr => ReadSeen(tr, db, layers, extra, scope));
                if (input.Straight.Count == 0 && input.Curved.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: không có nét thấy nào trong vùng quét trên layer đã hút.");
                    return;
                }

                // Cùng lưới 1 mm với tường đã chuẩn hóa (02/12: không còn phần thập phân).
                List<Wall> toolWalls = db.Run(tr => WallSelection.All(tr, db, new List<string>()).Select(w => w.Wall).ToList());
                (double X, double Y)? grid = toolWalls.Count > 0 ? TPArch.Core.Project.XrefDoors.GridOrigin(toolWalls) : ((double, double)?)null;
                List<List<Vector2>> chains = SeenLineRules.Normalize(input.Straight.SelectMany(s => s.Segments), input.WallFaces, out int adjusted, LineSnap.Tolerance, grid);
                bool draw;
                using (var preview = new TransientPreview())
                {
                    foreach (List<Vector2> chain in chains)
                    {
                        preview.Add(Chain(chain), TransientPreview.TentativeColor);
                    }

                    var ask = new PromptKeywordOptions($"\n{chains.Count} nét thấy (từ {input.Straight.Count + input.Curved.Count} nét gốc"
                        + (adjusted > 0 ? $", nắn {adjusted} đoạn hở / lệch" : string.Empty) + ")") { AllowNone = true };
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

                int drawn = 0, moved = 0, erased = 0;
                db.Run(tr =>
                {
                    ObjectId layerId = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(SeenLineKinds.LayerId(SeenLineKinds.Seen)));
                    var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForWrite);
                    foreach (List<Vector2> chain in chains)
                    {
                        Polyline polyline = Chain(chain);
                        polyline.SetDatabaseDefaults(db);
                        polyline.LayerId = layerId;
                        tr.AppendTo(model, polyline);
                        polyline.SetByLayer();
                        SeenLines.Tag(tr, polyline, SeenLineKinds.Seen);
                        Fingerprints.Stamp(tr, polyline, Guid.NewGuid().ToString("D"), BimKinds.SeenLine);
                        drawn++;
                    }

                    // Nét cung (cung, polyline có cung): giữ đúng hình đối tác, chỉ chuyển sang layer nét thấy + đóng thẻ.
                    foreach (ObjectId id in input.Curved)
                    {
                        var curve = (Entity)tr.GetObject(id, OpenMode.ForWrite);
                        curve.LayerId = layerId;
                        curve.SetByLayer();
                        SeenLines.Tag(tr, curve, SeenLineKinds.Seen);
                        Fingerprints.Stamp(tr, curve, Guid.NewGuid().ToString("D"), BimKinds.SeenLine);
                        moved++;
                    }

                    foreach (ObjectId id in input.Straight.Select(s => s.Id))
                    {
                        tr.GetObject(id, OpenMode.ForWrite).Erase();
                        erased++;
                    }
                });

                string text = $"đã chuẩn hóa {drawn + moved} nét thấy (xóa {erased} nét gốc"
                    + (adjusted > 0 ? $", nắn {adjusted} đoạn hở / lệch dưới 2 mm" : string.Empty) + ")";
                ed.WriteMessage("\nTP-Arch: " + text + ". Bấm vào nét để đổi loại nét.");
                TPArch.UI.Feedback.Toasts.Success(char.ToUpper(text[0], CultureInfo.CurrentCulture) + text.Substring(1), "xref.seen");
            });
        }

        [CommandMethod(WallCommandNames.SeenEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SeenEdit()
        {
            Run("đổi loại nét", (doc, ed, settings) =>
            {
                SeenPanelHost? panel = WallsRuntime.SeenPanel;
                string? kind = panel?.PendingKind;
                if (panel is null || kind is null || panel.Handles.Count == 0 || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                panel.PendingKind = null;
                Database db = doc.Database;
                int count = 0;
                db.Run(tr =>
                {
                    ObjectId layerId = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(SeenLineKinds.LayerId(kind)));
                    foreach (long handle in panel.Handles)
                    {
                        if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity)
                            || !SeenLines.IsSeen(entity))
                        {
                            continue;
                        }

                        entity.UpgradeOpen();
                        entity.LayerId = layerId;
                        SeenLines.Tag(tr, entity, kind);
                        count++;
                    }
                });

                if (count > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: {count} nét → {SeenLineKinds.Label(kind).ToLower(CultureInfo.CurrentCulture)}.");
                }
            });
        }

        /// <summary>Bấm nét mẫu tới khi Enter (P = pick thêm từng nét, X = xóa layer đã hút). Có layer / nét từ trước → Enter ngay là dùng. false = Esc.</summary>
        private static bool AskSeenSamples(Editor ed, Database db, List<string> layers, HashSet<ObjectId> extra)
        {
            while (true)
            {
                string known = (layers.Count == 0 ? "chưa hút layer" : "đã hút: " + string.Join(", ", layers))
                    + (extra.Count > 0 ? $"; thêm {extra.Count} nét" : string.Empty);
                var options = new PromptEntityOptions($"\nBấm nét thấy mẫu để hút layer ({known}), Enter xong") { AllowNone = true };
                options.Keywords.AddKey("Pick", "P", "Pick thêm");
                options.Keywords.AddKey("Reset", "X", "Xóa layer"); // không dùng L: ở lời nhắc chọn đối tượng AutoCAD hiểu L là Last (thử 07/12)
                PromptEntityResult picked = ed.GetEntity(options);
                if (picked.Status == PromptStatus.Keyword)
                {
                    if (picked.StringResult == "Reset")
                    {
                        layers.Clear();
                        extra.Clear();
                        continue;
                    }

                    var select = new PromptSelectionOptions { MessageForAdding = "\nQuét / bấm thêm nét thấy (layer bất kỳ), Enter xong" };
                    PromptSelectionResult more = ed.GetSelection(select, new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE,LWPOLYLINE,ARC") }));
                    if (more.Status == PromptStatus.OK && more.Value != null)
                    {
                        extra.UnionWith(more.Value.GetObjectIds());
                    }

                    continue;
                }

                if (picked.Status == PromptStatus.None)
                {
                    if (layers.Count > 0 || extra.Count > 0)
                    {
                        return true;
                    }

                    ed.WriteMessage("\nTP-Arch: bấm ít nhất một nét thấy mẫu (hoặc P để pick từng nét).");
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

        private sealed class SeenInput
        {
            /// <summary>Nét thẳng (đường, polyline không cung) → đoạn để nắn / nối; nét gốc xóa sau khi vẽ.</summary>
            public List<(ObjectId Id, List<Segment2> Segments)> Straight { get; } = new List<(ObjectId, List<Segment2>)>();

            /// <summary>Nét có cung — giữ hình, chỉ chuyển layer.</summary>
            public List<ObjectId> Curved { get; } = new List<ObjectId>();

            /// <summary>Cạnh vùng tường tool (mặt lõi + mặt lớp trát) — đầu nét thấy bắt vào.</summary>
            public List<Segment2> WallFaces { get; } = new List<Segment2>();
        }

        /// <summary>Đọc Model: nét trong vùng quét trên layer mẫu + nét pick thêm (bỏ đối tượng của tool), cạnh vùng tường tool (cả ngoài vùng — chỉ để bắt đầu nét).</summary>
        private static SeenInput ReadSeen(Transaction tr, Database db, List<string> layers, HashSet<ObjectId> extra, NormalizeScope scope)
        {
            var input = new SeenInput();
            var model = (BlockTableRecord)tr.GetObject(SymbolUtilityServices.GetBlockModelSpaceId(db), OpenMode.ForRead);
            foreach (ObjectId id in model)
            {
                if (!(tr.GetObject(id, OpenMode.ForRead) is Curve curve))
                {
                    continue;
                }

                if (WallEntities.RegionTag(curve) is { } tag && (tag.Role == WallEntities.RoleOuter || tag.Role == WallEntities.RoleHole) && curve is Polyline loop)
                {
                    for (int i = 0; i < loop.NumberOfVertices; i++)
                    {
                        input.WallFaces.Add(new Segment2(loop.GetPoint2dAt(i).ToVector2(), loop.GetPoint2dAt((i + 1) % loop.NumberOfVertices).ToVector2()));
                    }

                    continue;
                }

                bool wanted = extra.Contains(id) || (scope.Contains(id) && NormalizeLayers.Contains(layers, curve.Layer));
                if (!wanted || WallSelection.IsToolEntity(tr, curve) || !(curve is Line || curve is Polyline || curve is Arc))
                {
                    continue;
                }

                if (curve is Line line)
                {
                    input.Straight.Add((id, new List<Segment2> { new Segment2(line.StartPoint.ToVector2(), line.EndPoint.ToVector2()) }));
                }
                else if (curve is Polyline polyline && Enumerable.Range(0, polyline.NumberOfVertices).All(i => Math.Abs(polyline.GetBulgeAt(i)) < 1e-9))
                {
                    int count = polyline.Closed ? polyline.NumberOfVertices : polyline.NumberOfVertices - 1;
                    var segments = new List<Segment2>();
                    for (int i = 0; i < count; i++)
                    {
                        Point2d a = polyline.GetPoint2dAt(i), b = polyline.GetPoint2dAt((i + 1) % polyline.NumberOfVertices);
                        segments.Add(new Segment2(a.ToVector2(), b.ToVector2()));
                    }

                    input.Straight.Add((id, segments));
                }
                else
                {
                    input.Curved.Add(id);
                }
            }

            return input;
        }

        /// <summary>Đường gấp khúc → polyline (điểm cuối trùng điểm đầu → polyline kín).</summary>
        private static Polyline Chain(IReadOnlyList<Vector2> points)
        {
            bool closed = points.Count > 3 && points[0].IsEqualTo(points[points.Count - 1], 1e-6);
            int count = closed ? points.Count - 1 : points.Count;
            var polyline = new Polyline();
            for (int i = 0; i < count; i++)
            {
                polyline.AddVertexAt(i, new Point2d(points[i].X, points[i].Y), 0, 0, 0);
            }

            polyline.Closed = closed;
            return polyline;
        }
    }
}
