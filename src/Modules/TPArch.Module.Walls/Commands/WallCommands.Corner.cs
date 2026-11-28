using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Shortcuts;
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
        /// <summary>
        /// Gộp tường THEO NHỊP LỆNH JOIN CỦA AUTOCAD (AGENTS.md mục 21, người dùng chốt 28/10; gõ tắt J1): chọn tường gốc hoặc nhiều tường một lúc → (chọn một thì
        /// hỏi tiếp các tường nối vào) → mọi tường chạm đầu nối thành một tường, giữ mã tường gốc. Tường đang sửa / lựa chọn sẵn dùng luôn. Logic Core
        /// <see cref="WallMerge.MergeAll"/>. Một bước UNDO; tự trim lại.
        /// </summary>
        [CommandMethod(WallCommandNames.Merge, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void MergeWalls()
        {
            Run("gộp tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var warnings = new List<string>();
                List<WallItem> walls = JoinTargets(doc, ed, db, warnings);
                PrintWarnings(ed, warnings);
                if (walls.Count < 2)
                {
                    if (walls.Count == 1)
                    {
                        ed.WriteMessage("\nTP-Arch: chưa chọn tường nào để nối vào.");
                    }

                    return;
                }

                JoinAllResult result = WallMerge.MergeAll(walls.Select(w => w.Wall).ToList());
                if (!result.Ok)
                {
                    ed.WriteMessage("\nTP-Arch: chưa gộp được — " + result.Error);
                    return;
                }

                ObjectId mergedId = walls[0].Id;
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    mergedId = r.Update((Entity)tr.GetObject(walls[0].Id, OpenMode.ForWrite, false, true), result.Wall!); // block cũ → nét tim: id mới
                    foreach (WallItem joined in walls.Skip(1).Where(w => result.Joined.Contains(w.Wall.Id)))
                    {
                        if (!joined.Id.IsErased)
                        {
                            r.Erase((Entity)tr.GetObject(joined.Id, OpenMode.ForWrite, false, true));
                        }
                    }
                });

                PrintWarnings(ed, result.Notes.Concat(renderer.Warnings));
                AutoJoin(ed, db, settings);
                SelectForEdit(doc, ed, db, mergedId, warnings);
                string skipped = result.Skipped > 0 ? $", {result.Skipped} tường không chạm đầu / khác kiểu giữ nguyên" : string.Empty;
                ed.WriteMessage($"\nTP-Arch: đã nối {result.Joined.Count} tường vào tường gốc{skipped} (U để hoàn tác).");
            });
        }

        /// <summary>
        /// Bo tường THEO NHỊP LỆNH FILLET CỦA AUTOCAD (AGENTS.md mục 21, người dùng chốt 28/10; gõ tắt F1): bán kính NHỚ RIÊNG (mặc định 0 như AutoCAD, đổi bằng
        /// phím R — lần sau dùng luôn, không hỏi lại). Rê chuột lên tường → nét tim đoạn đó sáng cam; bấm tường thứ nhất, rê tường thứ hai (xem trước), bấm → bo
        /// ngay. Hai tường chưa chạm → tự kéo / cắt cho gặp nhau (giữ phần chứa chỗ bấm); bán kính 0 = góc vuông. Hai cạnh kề của cùng một tường → bo góc đó.
        /// Logic Core <see cref="WallFillet"/>. M = nhiều góc. T = kiểu bo, nhớ riêng: uốn tường (gộp, bo đường vẽ) / bo đặc (tường giữ riêng, lấp góc trong — xây
        /// rỗng bật ở mini panel). Một lần U hoàn tác cả lệnh.
        /// </summary>
        [CommandMethod(WallCommandNames.Fillet, CommandFlags.Redraw)]
        public void FilletWalls() => CornerCommand(chamfer: false);

        /// <summary>
        /// Vát tường THEO NHỊP CHAMFER (gõ tắt CHA1): như <see cref="FilletWalls"/>, khoảng vát nhớ riêng (mặc định 0, đổi bằng phím D). Góc đã bo (cung) / đã vát:
        /// bấm hai cạnh hai bên → bỏ cung cũ, vát lại (như AutoCAD trên polyline); F1 cũng thay vát cũ bằng cung.
        /// </summary>
        [CommandMethod(WallCommandNames.Chamfer, CommandFlags.Redraw)]
        public void ChamferWalls() => CornerCommand(chamfer: true);

        private static void CornerCommand(bool chamfer)
        {
            string key = chamfer ? CommandMemory.ChamferDistance : CommandMemory.FilletRadius;
            string solidKey = chamfer ? CommandMemory.ChamferSolid : CommandMemory.FilletSolid;
            Run(chamfer ? "vát tường" : "bo tường", (doc, ed, settings) =>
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

                bool multiple = false;
                int done = 0;
                (WallItem Item, Vector2 Point)? first = null;
                using (var preview = new TransientPreview())
                {
                    PointMonitorEventHandler monitor = (sender, e) =>
                    {
                        try
                        {
                            preview.Clear();
                            var at = new Vector2(e.Context.ComputedPoint.X, e.Context.ComputedPoint.Y);
                            if (first.HasValue)
                            {
                                AddAxis(preview, first.Value.Item.Wall, first.Value.Point);
                            }

                            if (!(WallNear(walls, at) is WallItem hovered))
                            {
                                return;
                            }

                            AddAxis(preview, hovered.Wall, at);
                            if (first.HasValue)
                            {
                                PreviewCorner(preview, first.Value.Item.Wall, first.Value.Point, hovered.Wall, at, ToolCommandMemory.Get(key), chamfer,
                                    ToolCommandMemory.Current.GetFlag(solidKey));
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
                            first = null;
                            double size = ToolCommandMemory.Get(key);
                            bool solid = ToolCommandMemory.Current.GetFlag(solidKey);
                            string head = (chamfer ? $"Vát {N(size)}" : $"Bán kính {N(size)}") + (solid ? (chamfer ? " · vát đặc" : " · bo đặc") : " · uốn tường");
                            var ask1 = new PromptPointOptions($"\n{head}{(multiple ? " · nhiều góc" : string.Empty)} — chọn tường thứ nhất hoặc") { AllowNone = true };
                            AddKey(ask1, "Size", chamfer ? "D" : "R", chamfer ? "Khoảng vát" : "Bán kính");
                            AddKey(ask1, "Mode", "T", solid ? "Uốn tường" : (chamfer ? "Vát đặc" : "Bo đặc"));
                            AddKey(ask1, "Multiple", "M", multiple ? "Một góc" : "Nhiều góc");
                            PromptPointResult p1 = ed.GetPoint(ask1);
                            if (p1.Status == PromptStatus.Keyword)
                            {
                                if (p1.StringResult == "Multiple")
                                {
                                    multiple = !multiple;
                                }
                                else if (p1.StringResult == "Mode")
                                {
                                    ToolCommandMemory.Set(solidKey, solid ? 0 : 1);
                                }
                                else
                                {
                                    AskDistance(ed, key, chamfer ? "Khoảng vát đo dọc mặt trong" : "Bán kính bo mặt trong (0 = góc vuông)");
                                }

                                continue;
                            }

                            if (p1.Status != PromptStatus.OK)
                            {
                                break;
                            }

                            Vector2 a = ToWorld(ed, p1.Value);
                            if (!(WallNear(walls, a) is WallItem wa))
                            {
                                ed.WriteMessage("\nTP-Arch: chưa trúng tường — rê tới khi nét tim sáng lên rồi bấm.");
                                continue;
                            }

                            first = (wa, a);
                            PromptPointResult p2 = ed.GetPoint(new PromptPointOptions("\nChọn tường thứ hai: "));
                            if (p2.Status != PromptStatus.OK)
                            {
                                break;
                            }

                            Vector2 b = ToWorld(ed, p2.Value);
                            if (!(WallNear(walls, b) is WallItem wb))
                            {
                                ed.WriteMessage("\nTP-Arch: chưa trúng tường thứ hai.");
                                continue;
                            }

                            // Như AutoCAD: chọn xong hai đối tượng là làm ngay với số đã nhớ — không hỏi lại.
                            first = null;
                            preview.Clear();
                            string error = solid
                                ? ApplySolidCorner(ed, db, settings, wa, a, wb, b, size, chamfer)
                                : ApplyBentCorner(ed, db, settings, wa, a, wb, b, size, chamfer);
                            if (error.Length > 0)
                            {
                                ed.WriteMessage("\nTP-Arch: " + error);
                                continue;
                            }

                            done++;
                            if (!multiple)
                            {
                                break;
                            }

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
                    ed.WriteMessage($"\nTP-Arch: đã {(chamfer ? "vát" : "bo")} {done} góc tường (U để hoàn tác).");
                }
            });
        }

        /// <summary>Xem trước kết quả theo con trỏ: uốn tường → hai mép tường sau khi bo; bo đặc → mép bo (và mép trong của vỏ nếu xây rỗng).</summary>
        private static void PreviewCorner(TransientPreview preview, Wall a, Vector2 pa, Wall b, Vector2 pb, double size, bool chamfer, bool solid)
        {
            if (solid && a.Id == b.Id && !a.Closed)
            {
                // Một tường gấp góc: xem trước như sau khi tách tại góc (hai đoạn nối chữ L).
                (int ka, _) = WallFillet.SegmentNear(a, pa);
                (int kb, _) = WallFillet.SegmentNear(a, pb);
                List<WallVertex> path = WallPath.Clean(a.Path, false);
                if (Math.Abs(ka - kb) != 1)
                {
                    return;
                }

                WallVertex v = path[Math.Max(ka, kb)];
                WallSplitResult split = WallSplit.AtPoints(a, new Vector2(v.X, v.Y), null);
                if (!split.Ok || split.Pieces.Count != 2)
                {
                    return;
                }

                WallJoinResult joined = WallJoiner.Compute(split.Pieces);
                foreach (Wall piece in split.Pieces)
                {
                    piece.Joins = joined.Joins[piece.Id];
                }

                bool aOnFirst = WallFillet.SegmentNear(split.Pieces[0], pa).Distance <= WallFillet.SegmentNear(split.Pieces[1], pa).Distance;
                a = aOnFirst ? split.Pieces[0] : split.Pieces[1];
                b = aOnFirst ? split.Pieces[1] : split.Pieces[0];
            }

            if (solid && WallFillet.LocateFill(a, pa, b, pb) is FillCorner at)
            {
                WallFilletResult filled = WallFillet.Fill(a, pa, b, pb, size, chamfer);
                if (filled.Filled != null && new WallLayout(filled.Filled).FillShape(at.AtStart, at.Left, finish: false) is CornerFillShape shape)
                {
                    preview.Add(EntityFactory.CreatePolyline(shape.Edge, false), TransientPreview.TentativeColor);
                    if (shape.InnerEdge != null)
                    {
                        preview.Add(EntityFactory.CreatePolyline(shape.InnerEdge, false), TransientPreview.TentativeColor);
                    }
                }

                return;
            }

            WallFilletResult result = WallFillet.Apply(a, pa, b, pb, solid ? 0 : size, chamfer);
            foreach (Wall? shaped in new[] { result.Merged, result.First, result.Second })
            {
                if (shaped != null)
                {
                    AddWallOutline(preview, shaped, PreviewPiece);
                }
            }
        }

        /// <summary>Uốn tường (mặc định): hai tường kéo / cắt tới góc, bán kính &gt; 0 → gộp + bo / vát đường vẽ (Core <see cref="WallFillet.Apply"/>). Trả về lỗi (rỗng = xong).</summary>
        private static string ApplyBentCorner(Editor ed, Database db, ProjectSettings settings, WallItem wa, Vector2 a, WallItem wb, Vector2 b, double size, bool chamfer)
        {
            WallFilletResult result = WallFillet.Apply(wa.Wall, a, wb.Wall, b, size, chamfer);
            if (!result.Ok)
            {
                return result.Error.Length > 0 ? result.Error : "chưa bo / vát được hai tường này.";
            }

            bool same = wa.Id == wb.Id;
            WallRenderer renderer = Render(db, settings, r =>
            {
                Transaction tr = db.TransactionManager.TopTransaction;
                if (result.Merged != null && same)
                {
                    r.Update((Entity)tr.GetObject(wa.Id, OpenMode.ForWrite, false, true), result.Merged);
                }
                else if (result.Merged != null)
                {
                    ApplyMerged(tr, r, wa.Id, wb.Id, result.Merged);
                }
                else
                {
                    r.Update((Entity)tr.GetObject(wa.Id, OpenMode.ForWrite, false, true), result.First!);
                    r.Update((Entity)tr.GetObject(wb.Id, OpenMode.ForWrite, false, true), result.Second!);
                }
            });
            PrintWarnings(ed, result.Notes.Concat(renderer.Warnings));
            AutoJoin(ed, db, settings);
            return string.Empty;
        }

        /// <summary>
        /// Bo / vát ĐẶC (tùy chọn T, người dùng chốt 28/10): hai tường giữ riêng, góc trong lấp đặc (<see cref="CornerFill"/>). Chưa nối → nối trước: kéo đầu một tường
        /// tới tường kia (chữ T, không cắt tường kia) hoặc như bán kính 0 (góc L), tự trim, rồi bo. Số 0 = bỏ bo đặc ở góc đó.
        /// </summary>
        private static string ApplySolidCorner(Editor ed, Database db, ProjectSettings settings, WallItem wa, Vector2 a, WallItem wb, Vector2 b, double size, bool chamfer)
        {
            if (wa.Id == wb.Id)
            {
                // Một tường liền gấp góc (người dùng báo 28/10: lệnh không chạy) → tách tại góc thành hai tường nối chữ L rồi bo đặc góc đó.
                string split = SplitAtCorner(ed, db, settings, wa, a, b, out WallItem? pieceA, out WallItem? pieceB);
                if (split.Length > 0)
                {
                    return split;
                }

                wa = pieceA!;
                wb = pieceB!;
            }

            Wall first = wa.Wall;
            Wall second = wb.Wall;
            if (WallFillet.LocateFill(first, a, second, b) is null)
            {
                string meet = MeetWalls(ed, db, settings, wa, a, wb, b, chamfer);
                if (meet.Length > 0)
                {
                    return meet;
                }

                Wall? ra = db.Run(tr => WallSelection.TryRead(tr, wa.Id, new List<string>())?.Wall);
                Wall? rb = db.Run(tr => WallSelection.TryRead(tr, wb.Id, new List<string>())?.Wall);
                if (ra is null || rb is null)
                {
                    return "tường không còn đọc được.";
                }

                first = ra;
                second = rb;
            }

            WallFilletResult result = WallFillet.Fill(first, a, second, b, size, chamfer);
            if (!result.Ok)
            {
                return result.Error;
            }

            ObjectId stem = result.Filled!.Id == first.Id ? wa.Id : wb.Id;
            WallRenderer renderer = Render(db, settings, r =>
            {
                Transaction tr = db.TransactionManager.TopTransaction;
                r.Update((Entity)tr.GetObject(stem, OpenMode.ForWrite, false, true), result.Filled);
            });
            PrintWarnings(ed, renderer.Warnings);
            AutoJoin(ed, db, settings);
            return string.Empty;
        }

        /// <summary>
        /// Hai cạnh kề của MỘT tường (bấm ở <paramref name="a"/> / <paramref name="b"/>) → tách tường tại đỉnh góc thành hai tường (đoạn giữ mã cũ vẽ lên block cũ), tự trim
        /// thành góc L; trả về hai tường chứa chỗ bấm a / b (đã đọc lại sau trim). Lỗi → chuỗi khác rỗng, không đổi gì.
        /// </summary>
        private static string SplitAtCorner(Editor ed, Database db, ProjectSettings settings, WallItem wall, Vector2 a, Vector2 b, out WallItem? pieceA, out WallItem? pieceB)
        {
            pieceA = null;
            pieceB = null;
            if (wall.Wall.Closed)
            {
                return "tường kín: tách một chỗ trước (BR1) rồi bo đặc.";
            }

            (int ka, _) = WallFillet.SegmentNear(wall.Wall, a);
            (int kb, _) = WallFillet.SegmentNear(wall.Wall, b);
            if (Math.Abs(ka - kb) != 1)
            {
                return "bấm hai cạnh KỀ nhau ở hai bên góc cần bo đặc.";
            }

            List<WallVertex> path = WallPath.Clean(wall.Wall.Path, false);
            WallVertex v = path[Math.Max(ka, kb)];
            WallSplitResult split = WallSplit.AtPoints(wall.Wall, new Vector2(v.X, v.Y), null);
            if (!split.Ok || split.Pieces.Count != 2)
            {
                return split.Error.Length > 0 ? split.Error : "không tách được tường tại góc này.";
            }

            ObjectId other = ObjectId.Null;
            ObjectId keptId = wall.Id;
            WallRenderer renderer = Render(db, settings, r =>
            {
                Transaction tr = db.TransactionManager.TopTransaction;
                var reference = (Entity)tr.GetObject(wall.Id, OpenMode.ForWrite, false, true);
                Wall kept = split.Pieces[split.KeepIndex];
                kept.OpeningRefs = new Dictionary<string, long>(wall.Wall.OpeningRefs, StringComparer.Ordinal);
                keptId = r.Update(reference, kept); // block cũ → nét tim: id mới
                other = r.Create(split.Pieces[1 - split.KeepIndex], reference.OwnerId);
            });
            PrintWarnings(ed, split.Notes.Concat(renderer.Warnings));
            AutoJoin(ed, db, settings);

            var warnings = new List<string>();
            WallItem? first = db.Run(tr => WallSelection.TryRead(tr, keptId, warnings));
            WallItem? second = db.Run(tr => WallSelection.TryRead(tr, other, warnings));
            if (first is null || second is null)
            {
                return "tường không còn đọc được.";
            }

            bool aOnFirst = WallFillet.SegmentNear(first.Wall, a).Distance <= WallFillet.SegmentNear(second.Wall, a).Distance;
            pieceA = aOnFirst ? first : second;
            pieceB = aOnFirst ? second : first;
            return string.Empty;
        }

        /// <summary>Cho hai tường chưa chạm gặp nhau: ưu tiên kéo dài MỘT đầu tới tường kia (chữ T, giữ nguyên tường kia); không được thì như bán kính 0.</summary>
        private static string MeetWalls(Editor ed, Database db, ProjectSettings settings, WallItem wa, Vector2 a, WallItem wb, Vector2 b, bool chamfer)
        {
            WallEditsResult? extended = null;
            WallItem? target = null;
            double best = double.MaxValue;
            foreach ((WallItem w, WallItem o) in new[] { (wa, wb), (wb, wa) })
            {
                List<WallVertex> path = WallPath.Clean(w.Wall.Path, false);
                if (w.Wall.Closed || path.Count < 2)
                {
                    continue;
                }

                List<Segment2> axis = WallEdits.Axis(o.Wall);
                foreach (WallVertex end in new[] { path[0], path[path.Count - 1] })
                {
                    var p = new Vector2(end.X, end.Y);
                    double gap = axis.Select(s => s.DistanceTo(p)).DefaultIfEmpty(double.MaxValue).Min();
                    WallEditsResult attempt = WallEdits.Extend(w.Wall, p, new[] { o.Wall });
                    if (attempt.Ok && gap < best)
                    {
                        best = gap;
                        extended = attempt;
                        target = w;
                    }
                }
            }

            if (extended != null && target != null)
            {
                ApplyEdit(ed, db, settings, target, extended);
                return string.Empty;
            }

            return ApplyBentCorner(ed, db, settings, wa, a, wb, b, 0, chamfer);
        }

        /// <summary>
        /// Từ khóa kiểu AutoCAD: gõ đúng một chữ (<paramref name="letter"/>, như R của FILLET) là chọn. Tên hiện "R Bán kính" — AutoCAD tự ghép vào cuối lời nhắc
        /// thành <c>[R Bán kính/T Bo đặc/M Nhiều góc]</c>: mọi từ khóa sáng, bấm chuột được ở dòng lệnh lẫn menu cạnh con trỏ (28/11) (người dùng báo 28/10: viết tay trong lời nhắc thì chỉ chữ đầu sáng).
        /// Lời nhắc KHÔNG tự viết ngoặc / dấu ":" cuối.
        /// </summary>
        private static void AddKey(PromptOptions options, string global, string letter, string display)
        {
            options.AppendKeywordsToMessage = true;
            options.Keywords.AddKey(global, letter, display); // "R Bán kính" — bấm được cả ở menu cạnh con trỏ (thử 28/11)
        }

        /// <summary>Hỏi một khoảng (Enter = giữ số đang nhớ) rồi NHỚ cho lần sau — thiết lập riêng của lệnh (AGENTS.md mục 21).</summary>
        private static void AskDistance(Editor ed, string key, string label, bool allowZero = true)
        {
            double current = ToolCommandMemory.Get(key);
            var options = new PromptDistanceOptions($"\n{label} <{N(current)}>: ")
            {
                AllowNegative = false,
                AllowZero = allowZero,
                AllowNone = true,
                UseDefaultValue = true,
                DefaultValue = current,
            };
            PromptDoubleResult value = ed.GetDistance(options);
            if (value.Status == PromptStatus.OK)
            {
                ToolCommandMemory.Set(key, value.Value);
            }
        }

        private static Vector2 ToWorld(Editor ed, Point3d ucs)
        {
            Point3d w = ucs.TransformBy(ed.CurrentUserCoordinateSystem);
            return new Vector2(w.X, w.Y);
        }

        /// <summary>Tường dưới con trỏ: khoảng tới tim ≤ nửa bề dày + tầm bấm (2% khung nhìn). Gần nhất thắng.</summary>
        private static WallItem? WallNear(List<WallItem> walls, Vector2 at)
        {
            double reach = PickTolerance();
            WallItem? best = null;
            double bestGap = double.MaxValue;
            foreach (WallItem item in walls)
            {
                (int segment, double distance) = WallFillet.SegmentNear(item.Wall, at);
                double gap = distance - (item.Wall.Thickness / 2);
                if (segment >= 0 && gap <= reach && gap < bestGap)
                {
                    best = item;
                    bestGap = gap;
                }
            }

            return best;
        }

        /// <summary>Tô nổi nét tim đoạn tường gần <paramref name="at"/> (cam, nét đứt — hình tạm, quy tắc mục 17).</summary>
        private static void AddAxis(TransientPreview preview, Wall wall, Vector2 at)
        {
            (int segment, _) = WallFillet.SegmentNear(wall, at);
            if (segment < 0)
            {
                return;
            }

            Segment2 axis = WallFillet.Axis(wall, segment);
            double dash = System.Math.Max(axis.Length / 40, 50);
            foreach (Segment2 piece in Dashes.Split(new[] { axis.Start, axis.End }, false, dash, dash * 0.6))
            {
                preview.Add(EntityFactory.CreateLine(piece), TransientPreview.TentativeColor);
            }
        }

        /// <summary>Tường gộp vẽ lên block của <paramref name="first"/>; <paramref name="second"/> (đã gộp vào) xóa cùng block cửa của nó.</summary>
        private static void ApplyMerged(Transaction tr, WallRenderer r, ObjectId first, ObjectId second, Wall merged)
        {
            r.Update((Entity)tr.GetObject(first, OpenMode.ForWrite, false, true), merged);
            if (!second.IsErased)
            {
                r.Erase((Entity)tr.GetObject(second, OpenMode.ForWrite, false, true));
            }
        }

        /// <summary>
        /// Tường để nối (như JOIN): tường đang sửa / lựa chọn sẵn → nếu chưa có thì hỏi "tường gốc hoặc nhiều tường"; chỉ có một → hỏi thêm các tường nối vào.
        /// Phần tử đầu = tường gốc.
        /// </summary>
        private static List<WallItem> JoinTargets(Document doc, Editor ed, Database db, List<string> warnings)
        {
            var ids = new List<ObjectId>();
            WallEditSession session = WallsRuntime.Session;
            if (session.IsEditing && ReferenceEquals(session.Owner, doc))
            {
                ids.AddRange(session.EditingHandles
                    .Select(h => db.TryGetObjectId(new Handle(h), out ObjectId id) && !id.IsErased ? id : ObjectId.Null)
                    .Where(id => !id.IsNull));
            }

            if (ids.Count == 0)
            {
                PromptSelectionResult implied = ed.SelectImplied();
                if (implied.Status == PromptStatus.OK)
                {
                    ids.AddRange(implied.Value.GetObjectIds());
                }
            }

            List<WallItem> walls = ids.Count > 0
                ? db.Run(tr => ids.Select(id => WallSelection.TryReadPicked(tr, id, warnings)).OfType<WallItem>().GroupBy(w => w.Id).Select(g => g.First()).ToList())
                : db.Run(tr => WallSelection.Prompt(ed, tr, "\nChọn tường gốc hoặc nhiều tường cần nối: ", warnings));
            if (walls.Count == 1)
            {
                List<WallItem> more = db.Run(tr => WallSelection.Prompt(ed, tr, "\nChọn các tường nối vào tường gốc: ", warnings));
                walls.AddRange(more.Where(m => m.Id != walls[0].Id));
            }

            return walls;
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
