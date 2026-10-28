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
        /// Bo tường THEO NHỊP LỆNH FILLET CỦA AUTOCAD (AGENTS.md mục 21, người dùng chốt 28/10; gõ tắt F1): bán kính NHỚ RIÊNG (mặc định 0 như AutoCAD, đổi bằng
        /// phím R — lần sau dùng luôn, không hỏi lại). Rê chuột lên tường → nét tim đoạn đó sáng cam; bấm tường thứ nhất, rê tường thứ hai (xem trước), bấm → bo
        /// ngay. Hai tường chưa chạm → tự kéo / cắt cho gặp nhau (giữ phần chứa chỗ bấm); bán kính 0 = góc vuông. Hai cạnh kề của cùng một tường → bo góc đó.
        /// Logic Core <see cref="WallFillet"/>. M = nhiều góc. Một lần U hoàn tác cả lệnh.
        /// </summary>
        [CommandMethod(WallCommandNames.Fillet, CommandFlags.Redraw)]
        public void FilletWalls() => CornerCommand(chamfer: false);

        /// <summary>Vát tường THEO NHỊP CHAMFER (gõ tắt CHA1): như <see cref="FilletWalls"/>, khoảng vát nhớ riêng (mặc định 0, đổi bằng phím D).</summary>
        [CommandMethod(WallCommandNames.Chamfer, CommandFlags.Redraw)]
        public void ChamferWalls() => CornerCommand(chamfer: true);

        private static void CornerCommand(bool chamfer)
        {
            string key = chamfer ? CommandMemory.ChamferDistance : CommandMemory.FilletRadius;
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
                                WallFilletResult result = WallFillet.Apply(first.Value.Item.Wall, first.Value.Point, hovered.Wall, at, ToolCommandMemory.Get(key), chamfer);
                                foreach (Wall? shaped in new[] { result.Merged, result.First, result.Second })
                                {
                                    if (shaped != null)
                                    {
                                        AddWallOutline(preview, shaped, PreviewPiece);
                                    }
                                }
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
                            string head = chamfer ? $"Vát {N(size)}" : $"Bán kính {N(size)}";
                            string sizeKey = chamfer ? "D khoảng vát" : "R bán kính";
                            var ask1 = new PromptPointOptions($"\n{head}{(multiple ? " · nhiều" : string.Empty)} — chọn tường thứ nhất [{sizeKey} · M nhiều]: ")
                            {
                                AllowNone = true,
                                AppendKeywordsToMessage = false,
                            };
                            AddKey(ask1, "Size", chamfer ? "D" : "R", chamfer ? "Khoảngvát" : "Bánkính");
                            AddKey(ask1, "Multiple", "M", "Nhiều");
                            PromptPointResult p1 = ed.GetPoint(ask1);
                            if (p1.Status == PromptStatus.Keyword)
                            {
                                if (p1.StringResult == "Multiple")
                                {
                                    multiple = !multiple;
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
                            WallFilletResult result = WallFillet.Apply(wa.Wall, a, wb.Wall, b, ToolCommandMemory.Get(key), chamfer);
                            if (!result.Ok)
                            {
                                ed.WriteMessage("\nTP-Arch: " + (result.Error.Length > 0 ? result.Error : "chưa bo / vát được hai tường này."));
                                continue;
                            }

                            bool same = wa.Id == wb.Id;
                            WallRenderer renderer = Render(db, settings, r =>
                            {
                                Transaction tr = db.TransactionManager.TopTransaction;
                                if (result.Merged != null && same)
                                {
                                    r.Update((BlockReference)tr.GetObject(wa.Id, OpenMode.ForWrite, false, true), result.Merged);
                                }
                                else if (result.Merged != null)
                                {
                                    ApplyMerged(tr, r, wa.Id, wb.Id, result.Merged);
                                }
                                else
                                {
                                    r.Update((BlockReference)tr.GetObject(wa.Id, OpenMode.ForWrite, false, true), result.First!);
                                    r.Update((BlockReference)tr.GetObject(wb.Id, OpenMode.ForWrite, false, true), result.Second!);
                                }
                            });
                            PrintWarnings(ed, result.Notes.Concat(renderer.Warnings));
                            AutoJoin(ed, db, settings);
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

        /// <summary>
        /// Từ khóa kiểu AutoCAD: gõ đúng một chữ (<paramref name="letter"/>, như R của FILLET) là chọn; chữ hiện trên dòng lệnh viết sẵn trong lời nhắc (tiếng Việt,
        /// <c>AppendKeywordsToMessage = false</c>).
        /// </summary>
        private static void AddKey(PromptOptions options, string global, string letter, string display) => options.Keywords.Add(global, letter, display);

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
