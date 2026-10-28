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
    /// Bo góc đặc (người dùng yêu cầu 28/10, ảnh): lấp góc TRONG chỗ một tường (thân phụ chữ T / tường phụ góc L) chạm tường khác — mép là cung bo (hoặc
    /// vát), hatch phủ phần lấp, nét trát chạy theo, tường kia hở mép đoạn bị lấp. Logic ở Core <see cref="CornerFill"/> / <see cref="WallLayout.FillShape"/>
    /// + <see cref="WallJoiner"/>; lệnh chỉ hỏi góc, xem trước theo con trỏ, ghi dữ liệu vào tường, vẽ lại, tự trim. Spec wall-joins.md "Bo góc đặc".
    /// </summary>
    public sealed partial class WallCommands
    {
        private static double _fillRadius = 300;
        private static bool _fillChamfer;

        [CommandMethod(WallCommandNames.CornerFill, CommandFlags.Redraw)]
        public void CornerFillCommand()
        {
            Run("bo góc đặc", (doc, ed, settings) =>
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
                            if (NearestFillCorner(walls, new Vector2(c.X, c.Y)) is FillPick pick
                                && PreviewFill(pick) is CornerFillShape shape)
                            {
                                preview.Add(EntityFactory.CreatePolyline(shape.Edge, false), TransientPreview.TentativeColor);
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
                            string size = _fillChamfer ? $"vát {N(_fillRadius)}" : $"R {N(_fillRadius)}";
                            var ask = new PromptPointOptions($"\nBo góc đặc ({size}) — bấm vào góc trong chỗ hai tường gặp nhau hoặc [Bánkính/Vát/Bo/Xóa]: ")
                            {
                                AllowNone = true,
                            };
                            ask.Keywords.Add("Radius", "Bankinh", "Bánkính");
                            ask.Keywords.Add("Chamfer", "Vat", "Vát");
                            ask.Keywords.Add("Fillet", "Bo", "Bo");
                            ask.Keywords.Add("Remove", "Xoa", "Xóa");
                            PromptPointResult picked = ed.GetPoint(ask);
                            bool remove = false;
                            if (picked.Status == PromptStatus.Keyword)
                            {
                                switch (picked.StringResult)
                                {
                                    case "Chamfer":
                                        _fillChamfer = true;
                                        continue;
                                    case "Fillet":
                                        _fillChamfer = false;
                                        continue;
                                    case "Radius":
                                        var size2 = new PromptDistanceOptions($"\n{(_fillChamfer ? "Khoảng vát" : "Bán kính bo")} (đo ở mặt lõi) <{N(_fillRadius)}>: ")
                                        {
                                            AllowNegative = false,
                                            AllowZero = false,
                                            AllowNone = true,
                                            DefaultValue = _fillRadius,
                                            UseDefaultValue = true,
                                        };
                                        PromptDoubleResult r = ed.GetDistance(size2);
                                        if (r.Status == PromptStatus.OK)
                                        {
                                            _fillRadius = r.Value;
                                        }

                                        continue;
                                    case "Remove":
                                        remove = true;
                                        picked = ed.GetPoint(new PromptPointOptions("\nBấm vào góc đã bo cần bỏ: "));
                                        break;
                                }
                            }

                            if (picked.Status != PromptStatus.OK)
                            {
                                break;
                            }

                            preview.Clear();
                            Point3d w = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                            if (!(NearestFillCorner(walls, new Vector2(w.X, w.Y)) is FillPick pick))
                            {
                                ed.WriteMessage("\nTP-Arch: không thấy góc trong chỗ hai tường gặp nhau gần chỗ bấm (cần tường đã trim giao kiểu chữ T / L).");
                                continue;
                            }

                            Wall wall = WallStorage.Clone(pick.Item.Wall);
                            wall.SetFill(pick.AtStart, pick.Left, remove ? null : new CornerFill(pick.AtStart, pick.Left, _fillRadius, _fillChamfer));
                            if (!remove && new WallLayout(wall).FillShape(pick.AtStart, pick.Left, finish: false) is null)
                            {
                                ed.WriteMessage("\nTP-Arch: góc này không bo được (góc quá nhọn / quá bẹt).");
                                continue;
                            }

                            WallRenderer renderer = Render(db, settings, rr =>
                            {
                                Transaction tr = db.TransactionManager.TopTransaction;
                                rr.Update((BlockReference)tr.GetObject(pick.Item.Id, OpenMode.ForWrite, false, true), wall);
                            });
                            PrintWarnings(ed, renderer.Warnings);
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
                    ed.WriteMessage($"\nTP-Arch: đã sửa {done} góc (một lần U hoàn tác cả lệnh).");
                }
            });
        }

        /// <summary>Góc trong được bấm: tường thân phụ, đầu, mặt, điểm góc.</summary>
        private sealed class FillPick
        {
            public FillPick(WallItem item, bool atStart, bool left, Vector2 corner)
            {
                Item = item;
                AtStart = atStart;
                Left = left;
                Corner = corner;
            }

            public WallItem Item { get; }

            public bool AtStart { get; }

            public bool Left { get; }

            public Vector2 Corner { get; }
        }

        /// <summary>Góc trong gần điểm bấm nhất (trong tầm 2 × bán kính, tối thiểu 800 mm) — chỉ ở đầu tường đã nối kiểu thân phụ.</summary>
        private static FillPick? NearestFillCorner(List<WallItem> walls, Vector2 at)
        {
            FillPick? best = null;
            double bestDistance = System.Math.Max(_fillRadius * 2, 800);
            foreach (WallItem item in walls)
            {
                Wall wall = item.Wall;
                if (wall.Closed || wall.NoJoin)
                {
                    continue;
                }

                var layout = new WallLayout(wall);
                foreach (bool atStart in new[] { true, false })
                {
                    EndJoin? join = atStart ? wall.Joins.Start : wall.Joins.End;
                    if (join is null || join.Kind != EndJoinKind.Stem)
                    {
                        continue;
                    }

                    foreach (bool left in new[] { true, false })
                    {
                        double offset = left ? layout.LeftFace : layout.RightFace;
                        double station = atStart ? layout.StartStation(offset, false) : layout.EndStation(offset, false);
                        Vector2 corner = layout.PointAtStation(station, offset);

                        // Bấm phải ở phía phòng của góc (phía mặt đó), không phải trong thân tường.
                        int segment = atStart ? 0 : layout.LastSegment;
                        double side = layout.Frame.Normal(segment).Dot(at - corner) * (left ? 1 : -1);
                        double distance = at.DistanceTo(corner);
                        if (side >= -TPArch.Core.Geometry.Tolerance.Length && distance < bestDistance)
                        {
                            best = new FillPick(item, atStart, left, corner);
                            bestDistance = distance;
                        }
                    }
                }
            }

            return best;
        }

        private static CornerFillShape? PreviewFill(FillPick pick)
        {
            Wall wall = WallStorage.Clone(pick.Item.Wall);
            wall.SetFill(pick.AtStart, pick.Left, new CornerFill(pick.AtStart, pick.Left, _fillRadius, _fillChamfer));
            return new WallLayout(wall).FillShape(pick.AtStart, pick.Left, finish: false);
        }
    }
}
