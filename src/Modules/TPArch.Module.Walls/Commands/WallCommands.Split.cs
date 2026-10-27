using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Tách tường (spec docs/specs/walls/wall-split.md, người dùng yêu cầu 27/10): chọn tường (hoặc tường đang sửa trên mini panel) → bấm 2 điểm trên
    /// thân tường (đoạn giữa thành tường riêng), 1 điểm + Enter (cắt đôi) hoặc gõ C rồi bấm một cạnh (cả cạnh giữa hai góc thành tường riêng). Logic ở Core
    /// <see cref="WallSplit"/>. Đoạn tách ra được chọn sẵn + mini panel hiện → đổi Kiểu ngay. Một bước UNDO; tự trim lại.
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
                if (wallId.IsNull)
                {
                    return;
                }

                Wall? source = db.Run(tr => WallSelection.TryRead(tr, wallId, warnings)?.Wall);
                if (source is null)
                {
                    return;
                }

                Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                Vector2 World(Point3d p)
                {
                    Point3d w = p.TransformBy(ucs);
                    return new Vector2(w.X, w.Y);
                }

                bool edge = false;
                Vector2? firstCut = null;
                Vector2 a = default;
                Vector2? b = null;
                using (var preview = new TransientPreview())
                {
                    // Xem trước theo con trỏ: điểm cắt (vòng tròn), đoạn sẽ tách ra (hai mép tô màu).
                    PointMonitorEventHandler monitor = (sender, e) =>
                    {
                        try
                        {
                            Point3d c = e.Context.ComputedPoint;
                            ShowSplitPreview(preview, source, firstCut, new Vector2(c.X, c.Y), edge);
                        }
                        catch (System.Exception)
                        {
                            // Xem trước lỗi: bỏ qua, không làm hỏng lệnh.
                        }
                    };

                    ed.PointMonitor += monitor;
                    try
                    {
                        var ask = new PromptPointOptions("\nĐiểm cắt thứ nhất trên tường hoặc [Cạnh]: ") { AllowNone = false };
                        ask.Keywords.Add("Edge", "Canh", "Cạnh");
                        PromptPointResult first = ed.GetPoint(ask);
                        if (first.Status != PromptStatus.OK && first.Status != PromptStatus.Keyword)
                        {
                            return;
                        }

                        edge = first.Status == PromptStatus.Keyword;
                        if (edge)
                        {
                            PromptPointResult near = ed.GetPoint("\nBấm vào cạnh tường cần tách riêng (cả cạnh giữa hai góc): ");
                            if (near.Status != PromptStatus.OK)
                            {
                                return;
                            }

                            a = World(near.Value);
                        }
                        else
                        {
                            a = World(first.Value);
                            firstCut = WallSplit.CutPoint(source, a);
                            var second = new PromptPointOptions("\nĐiểm cắt thứ hai (Enter = chỉ cắt đôi tại điểm 1): ")
                            {
                                AllowNone = true, UseBasePoint = true, BasePoint = first.Value, UseDashedLine = true,
                            };
                            PromptPointResult next = ed.GetPoint(second);
                            if (next.Status == PromptStatus.OK)
                            {
                                b = World(next.Value);
                            }
                            else if (next.Status != PromptStatus.None)
                            {
                                return;
                            }
                        }
                    }
                    finally
                    {
                        ed.PointMonitor -= monitor;
                    }
                }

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

                    // Đoạn giữ mã cũ vẽ lại lên block cũ TRƯỚC (xóa mọi block cửa cũ của tường, nhớ tham số động) → các đoạn mới vẽ sau.
                    Wall kept = result.Pieces[result.KeepIndex];
                    kept.OpeningRefs = new Dictionary<string, long>(item.Wall.OpeningRefs, System.StringComparer.Ordinal);
                    r.Update(reference, kept);
                    for (int k = 0; k < result.Pieces.Count; k++)
                    {
                        ObjectId id = k == result.KeepIndex ? wallId : r.Create(result.Pieces[k], space);
                        if (k == result.SelectedIndex)
                        {
                            selectedId = id;
                        }
                    }

                    pieces = result.Pieces.Count;
                    notes.AddRange(result.Notes);
                });

                if (error.Length > 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa tách được — " + error);
                    return;
                }

                PrintWarnings(ed, notes.Concat(warnings).Concat(renderer.Warnings));
                AutoJoin(ed, db, settings);

                // Đoạn tách ra: chọn sẵn + mini panel sửa → đổi Kiểu là áp ngay cho đoạn này.
                List<Wall> walls = db.Run(tr => WallSelection.TryRead(tr, selectedId, warnings) is WallItem picked ? new List<Wall> { picked.Wall } : new List<Wall>());
                if (walls.Count > 0)
                {
                    ed.SetImpliedSelection(new[] { selectedId });
                    WallsRuntime.Session.BeginEdit(doc, new[] { selectedId.Handle.Value }, WallTemplate.FromWall(walls[0]));
                    WallsRuntime.Panel?.ShowEdit(walls);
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

        /// <summary>Tường cần tách: tường đang sửa trên mini panel (đúng một) → lựa chọn sẵn (một tường / block cửa) → hỏi chọn.</summary>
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

            var options = new PromptEntityOptions("\nChọn tường cần tách: ");
            options.SetRejectMessage("\nChỉ chọn tường.");
            options.AddAllowedClass(typeof(BlockReference), false);
            PromptEntityResult chosen = ed.GetEntity(options);
            if (chosen.Status != PromptStatus.OK)
            {
                return ObjectId.Null;
            }

            ObjectId id = db.Run(tr => WallSelection.TryReadPicked(tr, chosen.ObjectId, warnings)?.Id ?? ObjectId.Null);
            if (id.IsNull)
            {
                ed.WriteMessage("\nTP-Arch: đối tượng chọn không phải tường TP-Arch.");
            }

            return id;
        }
    }
}
