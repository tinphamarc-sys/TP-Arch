using System;
using System.Collections.Generic;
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

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Gộp tường + bo / vát góc tường (spec docs/specs/walls/wall-split.md mục "Gộp" và "Bo góc / vát góc", người dùng yêu cầu 27/10). Logic ở Core
    /// <see cref="WallMerge"/> / <see cref="WallCorner"/>; lệnh chỉ hỏi, xem trước, vẽ lại, tự trim.
    /// </summary>
    public sealed partial class WallCommands
    {
        private static bool _chamferMode;
        private static double _filletRadius = 1000;
        private static double _chamferDistance = 600;

        /// <summary>Gộp HAI tường nối đầu nhau (thẳng hàng hoặc góc) thành một tường — tường đang sửa (2) / lựa chọn sẵn (2) / chọn lần lượt.</summary>
        [CommandMethod(WallCommandNames.Merge, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void MergeWalls()
        {
            Run("gộp tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var warnings = new List<string>();
                List<ObjectId> ids = MergeTargets(doc, ed, db, warnings);
                PrintWarnings(ed, warnings);
                if (ids.Count != 2)
                {
                    return;
                }

                ObjectId mergedId = ObjectId.Null;
                string error = string.Empty;
                var notes = new List<string>();
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    WallItem? first = WallSelection.TryRead(tr, ids[0], warnings);
                    WallItem? second = WallSelection.TryRead(tr, ids[1], warnings);
                    if (first is null || second is null)
                    {
                        error = "Tường không còn đọc được.";
                        return;
                    }

                    WallEditResult result = WallMerge.Merge(first.Wall, second.Wall);
                    if (!result.Ok)
                    {
                        error = result.Error;
                        return;
                    }

                    ApplyMerged(tr, r, first.Id, second.Id, result.Wall!);
                    mergedId = first.Id;
                    notes.AddRange(result.Notes);
                });

                if (error.Length > 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa gộp được — " + error);
                    return;
                }

                PrintWarnings(ed, notes.Concat(renderer.Warnings));
                AutoJoin(ed, db, settings);
                SelectForEdit(doc, ed, db, mergedId, warnings);
                ed.WriteMessage("\nTP-Arch: đã gộp hai tường thành một (U để hoàn tác).");
            });
        }

        /// <summary>
        /// Bo / vát góc tường như FILLET / CHAMFER: bấm gần góc (đỉnh giữa hai đoạn thẳng của một tường, hoặc chỗ hai tường cùng kiểu chạm đầu nhau — tự
        /// gộp). Bán kính / khoảng vát đo trên MẶT TRONG của góc. Hình xem trước theo con trỏ; bấm nhiều góc liên tiếp, Enter / ESC để xong.
        /// </summary>
        [CommandMethod(WallCommandNames.Fillet, CommandFlags.Redraw)]
        public void FilletWalls()
        {
            Run("bo / vát góc tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var warnings = new List<string>();
                List<WallItem> walls = db.Run(tr => WallSelection.All(tr, db, warnings));
                PrintWarnings(ed, warnings);
                if (walls.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: bản vẽ chưa có tường TP-Arch.");
                    return;
                }

                int done = 0;
                using (var preview = new TransientPreview())
                {
                    PointMonitorEventHandler monitor = (sender, e) =>
                    {
                        try
                        {
                            preview.Clear();
                            Point3d c = e.Context.ComputedPoint;
                            if (FindCorner(walls, new Vector2(c.X, c.Y)) is CornerPick pick && Shape(pick) is WallEditResult shaped && shaped.Ok)
                            {
                                AddWallOutline(preview, shaped.Wall!, PreviewPiece);
                            }
                        }
                        catch (System.Exception)
                        {
                            // Xem trước lỗi: bỏ qua.
                        }
                    };

                    ed.PointMonitor += monitor;
                    try
                    {
                        while (true)
                        {
                            string size = _chamferMode ? $"vát {N(_chamferDistance)}" : $"bo R {N(_filletRadius)}";
                            var ask = new PromptPointOptions($"\n{(_chamferMode ? "Vát" : "Bo")} góc tường ({size}, đo ở mặt trong) — bấm gần góc hoặc [Bánkính/Vát/Bo]: ")
                            {
                                AllowNone = true,
                            };
                            ask.Keywords.Add("Radius", "Bankinh", "Bánkính");
                            ask.Keywords.Add("Chamfer", "Vat", "Vát");
                            ask.Keywords.Add("Fillet", "Bo", "Bo");
                            PromptPointResult picked = ed.GetPoint(ask);
                            if (picked.Status == PromptStatus.Keyword)
                            {
                                AskCornerSize(ed, picked.StringResult);
                                continue;
                            }

                            if (picked.Status != PromptStatus.OK)
                            {
                                break;
                            }

                            preview.Clear();
                            Point3d w = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                            if (!(FindCorner(walls, new Vector2(w.X, w.Y)) is CornerPick pick))
                            {
                                ed.WriteMessage("\nTP-Arch: không thấy góc tường gần chỗ bấm (bấm sát góc: đỉnh giữa hai đoạn thẳng, hoặc chỗ hai tường cùng kiểu chạm nhau).");
                                continue;
                            }

                            WallEditResult result = Shape(pick);
                            if (!result.Ok)
                            {
                                ed.WriteMessage("\nTP-Arch: " + (result.Error.Length > 0 ? result.Error : "chưa bo / vát được góc này."));
                                continue;
                            }

                            WallRenderer renderer = Render(db, settings, r =>
                            {
                                Transaction tr = db.TransactionManager.TopTransaction;
                                if (pick.Second.HasValue)
                                {
                                    ApplyMerged(tr, r, pick.First, pick.Second.Value, result.Wall!);
                                }
                                else
                                {
                                    r.Update((BlockReference)tr.GetObject(pick.First, OpenMode.ForWrite, false, true), result.Wall!);
                                }
                            });
                            PrintWarnings(ed, pick.Notes.Concat(result.Notes).Concat(renderer.Warnings));
                            AutoJoin(ed, db, settings);
                            done++;
                            walls = db.Run(tr => WallSelection.All(tr, db, new List<string>()));
                        }
                    }
                    finally
                    {
                        ed.PointMonitor -= monitor;
                    }
                }

                if (done > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã {(_chamferMode ? "vát" : "bo")} {done} góc tường (một lần U hoàn tác cả lệnh).");
                }
            });
        }

        /// <summary>Góc được bấm: tường (hoặc hai tường chạm đầu → đã gộp thành <see cref="Wall"/>), đỉnh góc trong <see cref="Wall"/>.</summary>
        private sealed class CornerPick
        {
            public ObjectId First { get; set; }

            /// <summary>Tường thứ hai (góc là chỗ hai tường chạm đầu nhau) — xóa sau khi gộp vào <see cref="First"/>.</summary>
            public ObjectId? Second { get; set; }

            public Wall Wall { get; set; } = null!;

            public int Vertex { get; set; }

            public List<string> Notes { get; } = new List<string>();
        }

        /// <summary>
        /// Góc gần <paramref name="at"/> nhất (≤ <see cref="CornerReach"/>): đỉnh góc của một tường, hoặc đầu chạm nhau của hai tường hở (gộp tạm để bo / vát).
        /// </summary>
        private static CornerPick? FindCorner(List<WallItem> walls, Vector2 at)
        {
            CornerPick? best = null;
            double bestDistance = CornerReach;
            foreach (WallItem item in walls)
            {
                int vertex = WallCorner.NearestCorner(item.Wall, at, out double d);
                if (vertex >= 0 && d < bestDistance)
                {
                    bestDistance = d;
                    best = new CornerPick { First = item.Id, Wall = item.Wall, Vertex = vertex };
                }
            }

            // Hai tường chạm đầu nhau ở gần chỗ bấm.
            var ends = new List<(WallItem Item, Vector2 Point)>();
            foreach (WallItem item in walls.Where(w => !w.Wall.Closed && w.Wall.Path.Count >= 2))
            {
                foreach (WallVertex v in new[] { item.Wall.Path[0], item.Wall.Path[item.Wall.Path.Count - 1] })
                {
                    var p = new Vector2(v.X, v.Y);
                    if (p.DistanceTo(at) < bestDistance)
                    {
                        ends.Add((item, p));
                    }
                }
            }

            for (int i = 0; i < ends.Count; i++)
            {
                for (int j = i + 1; j < ends.Count; j++)
                {
                    if (ReferenceEquals(ends[i].Item, ends[j].Item) || ends[i].Point.DistanceTo(ends[j].Point) > WallMerge.EndTolerance)
                    {
                        continue;
                    }

                    double d = ends[i].Point.DistanceTo(at);
                    if (d >= bestDistance)
                    {
                        continue;
                    }

                    WallEditResult merged = WallMerge.Merge(ends[i].Item.Wall, ends[j].Item.Wall);
                    double dv = double.MaxValue;
                    int vertex = merged.Ok ? WallCorner.NearestCorner(merged.Wall!, ends[i].Point, out dv) : -1;
                    if (vertex >= 0 && dv <= WallMerge.EndTolerance)
                    {
                        bestDistance = d;
                        best = new CornerPick { First = ends[i].Item.Id, Second = ends[j].Item.Id, Wall = merged.Wall!, Vertex = vertex };
                        best.Notes.AddRange(merged.Notes);
                        best.Notes.Add("Hai tường ở góc đã gộp thành một tường để bo / vát.");
                    }
                }
            }

            return best;
        }

        /// <summary>Khoảng tối đa từ chỗ bấm tới góc (mm).</summary>
        private const double CornerReach = 2000;

        private static WallEditResult Shape(CornerPick pick) =>
            _chamferMode ? WallCorner.Chamfer(pick.Wall, pick.Vertex, _chamferDistance) : WallCorner.Fillet(pick.Wall, pick.Vertex, _filletRadius);

        private static void AskCornerSize(Editor ed, string keyword)
        {
            if (keyword == "Chamfer")
            {
                _chamferMode = true;
            }
            else if (keyword == "Fillet")
            {
                _chamferMode = false;
            }

            if (keyword == "Fillet" && _filletRadius > 0)
            {
                return; // chỉ đổi chế độ
            }

            var options = new PromptDistanceOptions(_chamferMode ? "\nKhoảng vát đo dọc mặt trong (mm): " : "\nBán kính mặt trong (mm, 0 = góc vuông): ")
            {
                AllowNegative = false, AllowZero = !_chamferMode, UseDefaultValue = true, DefaultValue = _chamferMode ? _chamferDistance : _filletRadius,
            };
            PromptDoubleResult value = ed.GetDistance(options);
            if (value.Status == PromptStatus.OK)
            {
                if (_chamferMode)
                {
                    _chamferDistance = value.Value;
                }
                else
                {
                    _filletRadius = value.Value;
                }
            }
        }

        /// <summary>Tường gộp vẽ lên block của <paramref name="first"/>; <paramref name="second"/> (đã gộp vào) xóa cùng block cửa của nó.</summary>
        private static void ApplyMerged(Transaction tr, WallRenderer r, ObjectId first, ObjectId second, Wall merged)
        {
            r.Update((BlockReference)tr.GetObject(first, OpenMode.ForWrite, false, true), merged);
            if (!second.IsErased)
            {
                r.Erase((BlockReference)tr.GetObject(second, OpenMode.ForWrite, false, true));
            }
        }

        /// <summary>Hai tường để gộp: đang sửa (đúng 2) → lựa chọn sẵn (đúng 2) → chọn lần lượt.</summary>
        private static List<ObjectId> MergeTargets(Document doc, Editor ed, Database db, List<string> warnings)
        {
            WallEditSession session = WallsRuntime.Session;
            if (session.IsEditing && ReferenceEquals(session.Owner, doc) && session.EditingHandles.Count == 2)
            {
                List<ObjectId> editing = session.EditingHandles
                    .Select(h => db.TryGetObjectId(new Handle(h), out ObjectId id) && !id.IsErased ? id : ObjectId.Null)
                    .Where(id => !id.IsNull)
                    .ToList();
                if (editing.Count == 2)
                {
                    return editing;
                }
            }

            PromptSelectionResult implied = ed.SelectImplied();
            if (implied.Status == PromptStatus.OK && implied.Value.Count == 2)
            {
                List<ObjectId> picked = db.Run(tr => implied.Value.GetObjectIds()
                    .Select(id => WallSelection.TryReadPicked(tr, id, warnings)?.Id ?? ObjectId.Null)
                    .Where(id => !id.IsNull)
                    .Distinct()
                    .ToList());
                if (picked.Count == 2)
                {
                    return picked;
                }
            }

            var result = new List<ObjectId>();
            if (session.IsEditing && ReferenceEquals(session.Owner, doc) && session.EditingHandles.Count == 1
                && db.TryGetObjectId(new Handle(session.EditingHandles[0]), out ObjectId current) && !current.IsErased)
            {
                result.Add(current); // tường đang sửa = tường thứ nhất (nút ⧉ Gộp trên mini panel)
            }

            foreach (string message in new[] { "\nChọn tường thứ nhất: ", "\nChọn tường thứ hai (nối đầu với tường thứ nhất): " }.Skip(result.Count))
            {
                var options = new PromptEntityOptions(message);
                options.SetRejectMessage("\nChỉ chọn tường.");
                options.AddAllowedClass(typeof(BlockReference), false);
                PromptEntityResult chosen = ed.GetEntity(options);
                if (chosen.Status != PromptStatus.OK)
                {
                    return new List<ObjectId>();
                }

                ObjectId id = db.Run(tr => WallSelection.TryReadPicked(tr, chosen.ObjectId, warnings)?.Id ?? ObjectId.Null);
                if (id.IsNull)
                {
                    ed.WriteMessage("\nTP-Arch: đối tượng chọn không phải tường TP-Arch.");
                    return new List<ObjectId>();
                }

                result.Add(id);
            }

            return result;
        }

        /// <summary>Chọn sẵn tường vừa sửa + mini panel sửa.</summary>
        private static void SelectForEdit(Document doc, Editor ed, Database db, ObjectId id, List<string> warnings)
        {
            List<Wall> walls = db.Run(tr => WallSelection.TryRead(tr, id, warnings) is WallItem item ? new List<Wall> { item.Wall } : new List<Wall>());
            if (walls.Count == 0)
            {
                return;
            }

            ed.SetImpliedSelection(new[] { id });
            WallsRuntime.Session.BeginEdit(doc, new[] { id.Handle.Value }, WallTemplate.FromWall(walls[0]));
            WallsRuntime.Panel?.ShowEdit(walls);
        }
    }
}
