using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Geometry;
using TPArch.Core.Shortcuts;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Tách tường THEO NHỊP LỆNH BREAK CỦA AUTOCAD (AGENTS.md mục 21, người dùng chốt 28/10; gõ tắt BR1; spec docs/specs/walls/wall-split.md): rê → tim tường sáng
    /// cam; bấm tường — chỗ bấm là điểm cắt thứ nhất (như BREAK) → điểm cắt thứ hai (Enter = cắt đôi tại điểm 1; F = chọn lại điểm 1). Đoạn giữa thành tường
    /// riêng, được chọn sẵn để đổi kiểu — hoặc bị XÓA nếu bật chế độ X (nhớ riêng, như BREAK). C = tách cả một cạnh. Logic Core <see cref="WallSplit"/>.
    /// Một bước UNDO; tự trim lại.
    /// </summary>
    public sealed partial class WallCommands
    {
        [CommandMethod(WallCommandNames.Split, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void Split()
        {
            Run("tách tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var warnings = new List<string>();
                ObjectId wallId = SplitTarget(doc, ed, db, warnings);
                PrintWarnings(ed, warnings);
                List<WallItem> walls = wallId.IsNull ? db.Run(tr => WallSelection.All(tr, db, warnings)) : new List<WallItem>();
                if (wallId.IsNull && walls.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: bản vẽ chưa có tường TP-Arch.");
                    return;
                }

                Wall? source = wallId.IsNull ? null : db.Run(tr => WallSelection.TryRead(tr, wallId, warnings)?.Wall);
                bool edge = false;
                Vector2? firstCut = null;
                Vector2 a = default;
                Vector2? b = null;
                using (var preview = new TransientPreview())
                {
                    // Xem trước theo con trỏ: chưa chọn tường → tim tường sáng; đã chọn → điểm cắt (vòng tròn), đoạn sẽ tách ra (hai mép tô màu).
                    PointMonitorEventHandler monitor = (sender, e) =>
                    {
                        try
                        {
                            var at = new Vector2(e.Context.ComputedPoint.X, e.Context.ComputedPoint.Y);
                            if (source is null)
                            {
                                preview.Clear();
                                if (WallNear(walls, at) is WallItem hovered)
                                {
                                    AddAxis(preview, hovered.Wall, at);
                                    if (!edge)
                                    {
                                        double mark = Math.Max(hovered.Wall.Thickness * 0.75, 80);
                                        preview.Add(new Circle(WallSplit.CutPoint(hovered.Wall, at).ToPoint3d(), Vector3d.ZAxis, mark), PreviewCut);
                                    }
                                }

                                return;
                            }

                            ShowSplitPreview(preview, source, firstCut, at, edge);
                        }
                        catch (System.Exception)
                        {
                            // Xem trước lỗi: bỏ qua, không làm hỏng lệnh.
                        }
                    };

                    ed.PointMonitor += monitor;
                    try
                    {
                        // Bước 1 (như BREAK): chọn tường — chỗ bấm là điểm cắt thứ nhất. Tường đã chọn sẵn → bấm điểm cắt thứ nhất trên nó.
                        while (true)
                        {
                            string message = source is null
                                ? (edge ? "\nBấm vào cạnh tường cần tách riêng: " : "\nChọn tường (chỗ bấm = điểm cắt thứ nhất) [C cả cạnh]: ")
                                : (edge ? "\nBấm vào cạnh tường cần tách riêng: " : "\nĐiểm cắt thứ nhất [C cả cạnh]: ");
                            var ask = new PromptPointOptions(message) { AppendKeywordsToMessage = false };
                            if (!edge)
                            {
                                AddKey(ask, "Edge", "C", "Cạnh");
                            }

                            PromptPointResult first = ed.GetPoint(ask);
                            if (first.Status == PromptStatus.Keyword)
                            {
                                edge = true;
                                continue;
                            }

                            if (first.Status != PromptStatus.OK)
                            {
                                return;
                            }

                            a = ToWorld(ed, first.Value);
                            if (source is null)
                            {
                                if (!(WallNear(walls, a) is WallItem picked))
                                {
                                    ed.WriteMessage("\nTP-Arch: chưa trúng tường — rê tới khi nét tim sáng lên rồi bấm.");
                                    continue;
                                }

                                wallId = picked.Id;
                                source = picked.Wall;
                            }

                            if (edge)
                            {
                                break;
                            }

                            // Bước 2: điểm cắt thứ hai. F = chọn lại điểm thứ nhất; X = bật / tắt xóa đoạn giữa (nhớ cho lần sau).
                            firstCut = WallSplit.CutPoint(source, a);
                            bool retry = false;
                            while (true)
                            {
                                bool erase = ToolCommandMemory.Current.GetFlag(CommandMemory.BreakErase);
                                var second = new PromptPointOptions(
                                    $"\nĐiểm cắt thứ hai — đoạn giữa {(erase ? "bị xóa" : "thành tường riêng")} [F điểm thứ nhất · X {(erase ? "giữ" : "xóa")} đoạn giữa] (Enter = cắt đôi): ")
                                {
                                    AllowNone = true, UseBasePoint = true, BasePoint = first.Value, UseDashedLine = true, AppendKeywordsToMessage = false,
                                };
                                AddKey(second, "First", "F", "Điểmđầu");
                                AddKey(second, "Erase", "X", "Xóa");
                                PromptPointResult next = ed.GetPoint(second);
                                if (next.Status == PromptStatus.Keyword && next.StringResult == "Erase")
                                {
                                    ToolCommandMemory.Set(CommandMemory.BreakErase, erase ? 0 : 1);
                                    continue;
                                }

                                if (next.Status == PromptStatus.Keyword)
                                {
                                    retry = true;
                                    firstCut = null;
                                }
                                else if (next.Status == PromptStatus.OK)
                                {
                                    b = ToWorld(ed, next.Value);
                                }
                                else if (next.Status != PromptStatus.None)
                                {
                                    return;
                                }

                                break;
                            }

                            if (!retry)
                            {
                                break;
                            }

                            // F: giữ tường đã chọn, bấm lại điểm thứ nhất.
                            walls = new List<WallItem>();
                        }
                    }
                    finally
                    {
                        ed.PointMonitor -= monitor;
                    }
                }

                bool eraseMiddle = (edge || b.HasValue) && ToolCommandMemory.Current.GetFlag(CommandMemory.BreakErase);
                ObjectId selectedId = ObjectId.Null;
                int pieces = 0;
                string error = string.Empty;
                var notes = new List<string>();
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    WallItem? item = WallSelection.TryRead(tr, wallId, warnings);
                    if (item is null)
                    {
                        error = "Tường không còn đọc được.";
                        return;
                    }

                    WallSplitResult result = edge ? WallSplit.Edge(item.Wall, a) : WallSplit.AtPoints(item.Wall, a, b);
                    if (!result.Ok)
                    {
                        error = result.Error;
                        return;
                    }

                    var reference = (BlockReference)tr.GetObject(wallId, OpenMode.ForWrite, false, true);
                    ObjectId space = reference.OwnerId;

                    // Xóa đoạn giữa (như BREAK): đoạn giữ mã cũ mà bị xóa → một đoạn còn lại nhận mã cũ (vẽ lên block cũ).
                    int keep = result.KeepIndex;
                    if (eraseMiddle && keep == result.SelectedIndex)
                    {
                        keep = Enumerable.Range(0, result.Pieces.Count).First(k => k != result.SelectedIndex);
                        result.Pieces[keep].Id = item.Wall.Id;
                    }

                    // Đoạn giữ mã cũ vẽ lại lên block cũ TRƯỚC (xóa mọi block cửa cũ của tường, nhớ tham số động) → các đoạn mới vẽ sau.
                    Wall kept = result.Pieces[keep];
                    kept.OpeningRefs = new Dictionary<string, long>(item.Wall.OpeningRefs, System.StringComparer.Ordinal);
                    r.Update(reference, kept);
                    for (int k = 0; k < result.Pieces.Count; k++)
                    {
                        if (eraseMiddle && k == result.SelectedIndex)
                        {
                            continue;
                        }

                        ObjectId id = k == keep ? wallId : r.Create(result.Pieces[k], space);
                        if (k == result.SelectedIndex)
                        {
                            selectedId = id;
                        }
                    }

                    pieces = result.Pieces.Count;
                    notes.AddRange(result.Notes);
                    if (eraseMiddle && result.Pieces[result.SelectedIndex].Openings.Count > 0)
                    {
                        notes.Add("Cửa nằm trong đoạn bị xóa đã bị bỏ.");
                    }
                });

                if (error.Length > 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa tách được — " + error);
                    return;
                }

                PrintWarnings(ed, notes.Concat(warnings).Concat(renderer.Warnings));
                AutoJoin(ed, db, settings);
                if (eraseMiddle)
                {
                    ed.WriteMessage("\nTP-Arch: đã cắt bỏ đoạn giữa (U để hoàn tác).");
                    return;
                }

                // Đoạn tách ra: chọn sẵn + mini panel sửa → đổi Kiểu là áp ngay cho đoạn này.
                List<Wall> selected = db.Run(tr => WallSelection.TryRead(tr, selectedId, warnings) is WallItem picked ? new List<Wall> { picked.Wall } : new List<Wall>());
                if (selected.Count > 0)
                {
                    ed.SetImpliedSelection(new[] { selectedId });
                    WallsRuntime.Session.BeginEdit(doc, new[] { selectedId.Handle.Value }, WallTemplate.FromWall(selected[0]));
                    WallsRuntime.Panel?.ShowEdit(selected);
                }

                ed.WriteMessage($"\nTP-Arch: đã tách thành {pieces} tường — đoạn tách ra đang được chọn: đổi Kiểu trên bảng nhỏ (U để hoàn tác).");
            });
        }

        /// <summary>
        /// Hình xem trước khi tách: chưa bấm điểm 1 → vòng tròn tại điểm cắt dưới con trỏ; đã bấm điểm 1 (hoặc chế độ Cạnh) → hai mép của đoạn SẼ TÁCH RA tô
        /// màu + vòng tròn ở các điểm cắt.
        /// </summary>
        private static void ShowSplitPreview(TransientPreview preview, Wall wall, Vector2? firstCut, Vector2 cursor, bool edge)
        {
            preview.Clear();
            double mark = Math.Max(wall.Thickness * 0.75, 80);
            if (!edge && !firstCut.HasValue)
            {
                preview.Add(new Circle(WallSplit.CutPoint(wall, cursor).ToPoint3d(), Vector3d.ZAxis, mark), PreviewCut);
                return;
            }

            WallSplitResult result = edge ? WallSplit.Edge(wall, cursor) : WallSplit.AtPoints(wall, firstCut!.Value, cursor);
            if (!result.Ok)
            {
                return;
            }

            Wall piece = result.Pieces[result.SelectedIndex];
            AddWallOutline(preview, piece, PreviewPiece);
            WallVertex head = piece.Path[0], tail = piece.Path[piece.Path.Count - 1];
            preview.Add(new Circle(new Point3d(head.X, head.Y, 0), Vector3d.ZAxis, mark), PreviewCut);
            preview.Add(new Circle(new Point3d(tail.X, tail.Y, 0), Vector3d.ZAxis, mark), PreviewCut);
        }

        private const short PreviewPiece = 30; // cam

        private const short PreviewCut = 1; // đỏ

        /// <summary>Hai mép + hai đầu của một tường (chưa trim) vào hình xem trước.</summary>
        private static void AddWallOutline(TransientPreview preview, Wall wall, short color)
        {
            List<Curve2> left = WallPath.Curves(wall, wall.LeftFaceOffset);
            List<Curve2> right = WallPath.Curves(wall, wall.LeftFaceOffset - wall.Thickness);
            foreach (Curve2 c in left.Concat(right))
            {
                preview.Add(c.IsArc
                    ? new Arc(c.Center.ToPoint3d(), c.Radius, c.StartAngle, c.EndAngle)
                    : (Entity)new Line(c.Start.ToPoint3d(), c.End.ToPoint3d()), color);
            }

            IReadOnlyList<Vector2> points = wall.Points;
            if (!wall.Closed && points.Count >= 2)
            {
                foreach ((Vector2 at, Vector2 along) in new[] { (points[0], points[1] - points[0]), (points[points.Count - 1], points[points.Count - 1] - points[points.Count - 2]) })
                {
                    Vector2 normal = (along / along.Length).PerpendicularLeft();
                    preview.Add(new Line((at + (normal * wall.LeftFaceOffset)).ToPoint3d(), (at + (normal * (wall.LeftFaceOffset - wall.Thickness))).ToPoint3d()), color);
                }
            }
        }

        /// <summary>Tường cần tách đã chọn sẵn: tường đang sửa trên mini panel (đúng một) → lựa chọn sẵn (một tường / block cửa); không có → Null.</summary>
        private static ObjectId SplitTarget(Autodesk.AutoCAD.ApplicationServices.Document doc, Editor ed, Database db, List<string> warnings)
        {
            WallEditSession session = WallsRuntime.Session;
            if (session.IsEditing && ReferenceEquals(session.Owner, doc) && session.EditingHandles.Count() == 1
                && db.TryGetObjectId(new Handle(session.EditingHandles.First()), out ObjectId editing) && !editing.IsErased)
            {
                return editing;
            }

            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value.Count == 1)
            {
                ObjectId picked = db.Run(tr => WallSelection.TryReadPicked(tr, implied.Value.GetObjectIds()[0], warnings)?.Id ?? ObjectId.Null);
                if (!picked.IsNull)
                {
                    return picked;
                }
            }

            return ObjectId.Null; // chưa chọn sẵn → bước 1 của lệnh chọn tường bằng điểm bấm (như BREAK)
        }
    }
}
