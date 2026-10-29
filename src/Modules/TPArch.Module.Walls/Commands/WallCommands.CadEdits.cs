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
    /// Lệnh sửa tường THEO NHỊP LỆNH AUTOCAD (AGENTS.md mục 21, người dùng chốt 28/10; spec docs/specs/ui/shortcuts.md "Lệnh theo nhịp AutoCAD"): TR1 cắt, EX1 kéo
    /// dài, O1 offset, CO1 chép, AR1 mảng. Mỗi lệnh riêng, thiết lập riêng nhớ ở <see cref="ToolCommandMemory"/> (đổi bằng một chữ trong lệnh, lần sau dùng luôn).
    /// Rê chuột → tim tường sáng cam + xem trước; logic Core <see cref="WallEdits"/>; một lệnh = một bước UNDO; tự trim sau mỗi lần sửa.
    /// </summary>
    public sealed partial class WallCommands
    {
        /// <summary>TRIM (TR1): bấm phần tường cần bỏ — phần giữa hai tim tường cắt qua gần nhất (hoặc tới đầu tường). Bấm liên tục; Enter / Esc = xong.</summary>
        [CommandMethod(WallCommandNames.TrimCad, CommandFlags.Redraw)]
        public void TrimWallsCad()
        {
            Run("cắt tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<WallItem> walls = LoadWalls(ed, db);
                if (walls.Count == 0)
                {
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
                            var at = new Vector2(e.Context.ComputedPoint.X, e.Context.ComputedPoint.Y);
                            if (WallNear(walls, at) is WallItem hovered)
                            {
                                WallEditsResult result = WallEdits.Trim(hovered.Wall, at, walls.Select(w => w.Wall));
                                if (result.Removed != null)
                                {
                                    AddWallOutline(preview, result.Removed, PreviewCut);
                                }
                                else
                                {
                                    AddAxis(preview, hovered.Wall, at);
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
                            PromptPointResult picked = ed.GetPoint(new PromptPointOptions("\nChọn phần tường cần cắt bỏ (Enter = xong): ") { AllowNone = true });
                            if (picked.Status != PromptStatus.OK)
                            {
                                break;
                            }

                            preview.Clear();
                            Vector2 at = ToWorld(ed, picked.Value);
                            if (!(WallNear(walls, at) is WallItem target))
                            {
                                ed.WriteMessage("\nTP-Arch: chưa trúng tường.");
                                continue;
                            }

                            WallEditsResult result = WallEdits.Trim(target.Wall, at, walls.Select(w => w.Wall));
                            if (!result.Ok)
                            {
                                ed.WriteMessage("\nTP-Arch: " + result.Error);
                                continue;
                            }

                            ApplyEdit(ed, db, settings, target, result);
                            done++;
                            walls = LoadWalls(ed, db);
                        }
                    }
                    finally
                    {
                        ed.PointMonitor -= monitor;
                    }
                }

                Done(ed, done, "cắt");
            });
        }

        /// <summary>EXTEND (EX1): bấm gần đầu tường → kéo tới tim tường gần nhất phía trước. Bấm liên tục; Enter / Esc = xong.</summary>
        [CommandMethod(WallCommandNames.Extend, CommandFlags.Redraw)]
        public void ExtendWalls()
        {
            Run("kéo dài tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<WallItem> walls = LoadWalls(ed, db);
                if (walls.Count == 0)
                {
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
                            var at = new Vector2(e.Context.ComputedPoint.X, e.Context.ComputedPoint.Y);
                            if (WallNear(walls, at) is WallItem hovered)
                            {
                                AddAxis(preview, hovered.Wall, at);
                                WallEditsResult result = WallEdits.Extend(hovered.Wall, at, walls.Select(w => w.Wall));
                                if (result.Updated != null)
                                {
                                    AddWallOutline(preview, result.Updated, PreviewPiece);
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
                            PromptPointResult picked = ed.GetPoint(new PromptPointOptions("\nChọn gần đầu tường cần kéo dài (Enter = xong): ") { AllowNone = true });
                            if (picked.Status != PromptStatus.OK)
                            {
                                break;
                            }

                            preview.Clear();
                            Vector2 at = ToWorld(ed, picked.Value);
                            if (!(WallNear(walls, at) is WallItem target))
                            {
                                ed.WriteMessage("\nTP-Arch: chưa trúng tường.");
                                continue;
                            }

                            WallEditsResult result = WallEdits.Extend(target.Wall, at, walls.Select(w => w.Wall));
                            if (!result.Ok)
                            {
                                ed.WriteMessage("\nTP-Arch: " + result.Error);
                                continue;
                            }

                            ApplyEdit(ed, db, settings, target, result);
                            done++;
                            walls = LoadWalls(ed, db);
                        }
                    }
                    finally
                    {
                        ed.PointMonitor -= monitor;
                    }
                }

                Done(ed, done, "kéo dài");
            });
        }

        /// <summary>
        /// OFFSET (O1): khoảng cách tim → tim NHỚ RIÊNG (đổi bằng D); chọn tường → bấm phía → tường mới cùng kiểu (không cửa). Lặp như OFFSET; Enter / Esc = xong.
        /// </summary>
        [CommandMethod(WallCommandNames.Offset, CommandFlags.Redraw)]
        public void OffsetWalls()
        {
            Run("offset tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<WallItem> walls = LoadWalls(ed, db);
                if (walls.Count == 0)
                {
                    return;
                }

                int done = 0;
                WallItem? source = null;
                using (var preview = new TransientPreview())
                {
                    PointMonitorEventHandler monitor = (sender, e) =>
                    {
                        try
                        {
                            preview.Clear();
                            var at = new Vector2(e.Context.ComputedPoint.X, e.Context.ComputedPoint.Y);
                            if (source != null)
                            {
                                WallEditsResult result = WallEdits.Offset(source.Wall, ToolCommandMemory.Get(CommandMemory.OffsetDistance), at);
                                foreach (Wall copy in result.Added)
                                {
                                    AddWallOutline(preview, copy, PreviewPiece);
                                }
                            }
                            else if (WallNear(walls, at) is WallItem hovered)
                            {
                                AddAxis(preview, hovered.Wall, at);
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
                            source = null;
                            double distance = ToolCommandMemory.Get(CommandMemory.OffsetDistance);
                            var ask = new PromptPointOptions($"\nOffset {N(distance)} — chọn tường hoặc") { AllowNone = true };
                            AddKey(ask, "Distance", "D", "Khoảng cách");
                            PromptPointResult picked = ed.GetPoint(ask);
                            if (picked.Status == PromptStatus.Keyword)
                            {
                                AskDistance(ed, CommandMemory.OffsetDistance, "Khoảng offset tim tới tim", allowZero: false);
                                continue;
                            }

                            if (picked.Status != PromptStatus.OK)
                            {
                                break;
                            }

                            if (!(WallNear(walls, ToWorld(ed, picked.Value)) is WallItem target))
                            {
                                ed.WriteMessage("\nTP-Arch: chưa trúng tường.");
                                continue;
                            }

                            source = target;
                            PromptPointResult side = ed.GetPoint(new PromptPointOptions("\nBấm phía cần offset: "));
                            source = null;
                            preview.Clear();
                            if (side.Status != PromptStatus.OK)
                            {
                                break;
                            }

                            WallEditsResult result = WallEdits.Offset(target.Wall, distance, ToWorld(ed, side.Value));
                            if (!result.Ok)
                            {
                                ed.WriteMessage("\nTP-Arch: " + result.Error);
                                continue;
                            }

                            ApplyEdit(ed, db, settings, target, result);
                            done++;
                            walls = LoadWalls(ed, db);
                        }
                    }
                    finally
                    {
                        ed.PointMonitor -= monitor;
                    }
                }

                Done(ed, done, "offset");
            });
        }

        /// <summary>
        /// COPY (CO1): chọn tường (lựa chọn sẵn / tường đang sửa / hỏi chọn) → điểm gốc → điểm đến (xem trước theo con trỏ). Chế độ nhiều bản / một bản NHỚ
        /// RIÊNG (đổi bằng O ở bước điểm gốc, như mOde của COPY). Bản chép có cả cửa, mã mới.
        /// </summary>
        [CommandMethod(WallCommandNames.Copy, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void CopyWalls()
        {
            Run("chép tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<WallItem> walls = TargetWalls(doc, ed, db, "\nChọn tường cần chép: ");
                if (walls.Count == 0)
                {
                    return;
                }

                Point3d basePoint;
                while (true)
                {
                    bool many = ToolCommandMemory.Current.GetFlag(CommandMemory.CopyMultiple);
                    var ask = new PromptPointOptions($"\nChép {(many ? "nhiều bản" : "một bản")} — điểm gốc hoặc");
                    AddKey(ask, "Mode", "O", many ? "Một bản" : "Nhiều bản");
                    PromptPointResult picked = ed.GetPoint(ask);
                    if (picked.Status == PromptStatus.Keyword)
                    {
                        ToolCommandMemory.Set(CommandMemory.CopyMultiple, many ? 0 : 1);
                        continue;
                    }

                    if (picked.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    basePoint = picked.Value;
                    break;
                }

                Vector2 from = ToWorld(ed, basePoint);
                int done = 0;
                using (var preview = new TransientPreview())
                {
                    PointMonitorEventHandler monitor = (sender, e) =>
                    {
                        try
                        {
                            preview.Clear();
                            Vector2 delta = new Vector2(e.Context.ComputedPoint.X, e.Context.ComputedPoint.Y) - from;
                            foreach (WallItem item in walls)
                            {
                                AddWallOutline(preview, WallEdits.Copy(item.Wall, delta), PreviewPiece);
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
                            var ask = new PromptPointOptions(done == 0 ? "\nĐiểm đến: " : "\nĐiểm đến tiếp (Enter = xong): ")
                            {
                                UseBasePoint = true,
                                BasePoint = basePoint,
                                AllowNone = done > 0,
                            };
                            PromptPointResult picked = ed.GetPoint(ask);
                            if (picked.Status != PromptStatus.OK)
                            {
                                break;
                            }

                            preview.Clear();
                            Vector2 delta = ToWorld(ed, picked.Value) - from;
                            WallRenderer renderer = Render(db, settings, r =>
                            {
                                foreach (WallItem item in walls)
                                {
                                    r.Create(WallEdits.Copy(item.Wall, delta), OwnerOf(item.Id));
                                }
                            });
                            PrintWarnings(ed, renderer.Warnings);
                            AutoJoin(ed, db, settings);
                            done++;
                            if (!ToolCommandMemory.Current.GetFlag(CommandMemory.CopyMultiple))
                            {
                                break;
                            }
                        }
                    }
                    finally
                    {
                        ed.PointMonitor -= monitor;
                    }
                }

                Done(ed, done * walls.Count, "chép");
            });
        }

        /// <summary>
        /// ARRAY chữ nhật (AR1, như ARRAYRECT): chọn tường → xem trước mảng với số cột / hàng / khoảng NHỚ RIÊNG; C số cột, R số hàng, S khoảng cách (âm = đi
        /// ngược); Enter / Space = tạo. Khoảng theo trục X / Y của bản vẽ (WCS).
        /// </summary>
        [CommandMethod(WallCommandNames.Array, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void ArrayWalls()
        {
            Run("tạo mảng tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<WallItem> walls = TargetWalls(doc, ed, db, "\nChọn tường cần tạo mảng: ");
                if (walls.Count == 0)
                {
                    return;
                }

                CommandMemory memory = ToolCommandMemory.Current;
                List<Wall> copies;
                using (var preview = new TransientPreview())
                {
                    while (true)
                    {
                        int columns = memory.GetCount(CommandMemory.ArrayColumns);
                        int rows = memory.GetCount(CommandMemory.ArrayRows);
                        double dx = memory.Get(CommandMemory.ArrayColumnSpacing);
                        double dy = memory.Get(CommandMemory.ArrayRowSpacing);
                        copies = WallEdits.Array(walls.Select(w => w.Wall), columns, rows, dx, dy);
                        preview.Clear();
                        foreach (Wall copy in copies)
                        {
                            AddWallOutline(preview, copy, PreviewPiece);
                        }

                        var ask = new PromptKeywordOptions($"\n{columns} cột × {rows} hàng, cách {N(dx)} × {N(dy)} — Enter tạo mảng, hoặc") { AllowNone = true };
                        AddKey(ask, "Columns", "C", "Số cột");
                        AddKey(ask, "Rows", "R", "Số hàng");
                        AddKey(ask, "Spacing", "S", "Khoảng cách");
                        PromptResult chosen = ed.GetKeywords(ask);
                        if (chosen.Status == PromptStatus.None)
                        {
                            break;
                        }

                        if (chosen.Status != PromptStatus.OK)
                        {
                            return;
                        }

                        switch (chosen.StringResult)
                        {
                            case "Columns":
                                AskCount(ed, CommandMemory.ArrayColumns, "Số cột");
                                break;
                            case "Rows":
                                AskCount(ed, CommandMemory.ArrayRows, "Số hàng");
                                break;
                            default:
                                AskSpacing(ed, CommandMemory.ArrayColumnSpacing, "Khoảng cách cột (theo X)");
                                AskSpacing(ed, CommandMemory.ArrayRowSpacing, "Khoảng cách hàng (theo Y)");
                                break;
                        }
                    }
                }

                if (copies.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: mảng 1 × 1 — không có bản nào để tạo.");
                    return;
                }

                int perWall = copies.Count / walls.Count;
                WallRenderer renderer = Render(db, settings, r =>
                {
                    for (int i = 0; i < copies.Count; i++)
                    {
                        r.Create(copies[i], OwnerOf(walls[i / perWall].Id));
                    }
                });
                PrintWarnings(ed, renderer.Warnings);
                AutoJoin(ed, db, settings);
                Done(ed, copies.Count, "tạo");
            });
        }

        /// <summary>Mọi tường TP-Arch của bản vẽ (rỗng → báo).</summary>
        private static List<WallItem> LoadWalls(Editor ed, Database db)
        {
            var warnings = new List<string>();
            List<WallItem> walls = db.Run(tr => WallSelection.All(tr, db, warnings));
            PrintWarnings(ed, warnings);
            if (walls.Count == 0)
            {
                ed.WriteMessage("\nTP-Arch: bản vẽ chưa có tường TP-Arch.");
            }

            return walls;
        }

        /// <summary>Kết quả <see cref="WallEdits"/>: tường giữ mã cũ vẽ lên block cũ (mang block cửa cũ để xóa hết) — null = xóa; tường mới cùng không gian.</summary>
        private static void ApplyEdit(Editor ed, Database db, ProjectSettings settings, WallItem target, WallEditsResult result)
        {
            WallRenderer renderer = Render(db, settings, r =>
            {
                Transaction tr = db.TransactionManager.TopTransaction;
                ObjectId space = tr.GetObject(target.Id, OpenMode.ForRead, false, true).OwnerId;
                if (result.Updated != null)
                {
                    result.Updated.OpeningRefs = new Dictionary<string, long>(target.Wall.OpeningRefs, StringComparer.Ordinal);
                    r.Update((BlockReference)tr.GetObject(target.Id, OpenMode.ForWrite, false, true), result.Updated);
                }
                else if (result.Added.Count == 0)
                {
                    r.Erase((BlockReference)tr.GetObject(target.Id, OpenMode.ForWrite, false, true));
                }

                foreach (Wall added in result.Added)
                {
                    r.Create(added, space);
                }
            });
            PrintWarnings(ed, result.Notes.Concat(renderer.Warnings));
            AutoJoin(ed, db, settings);
        }

        /// <summary>
        /// EXPLODE (X1, người dùng yêu cầu 29/10): tường gấp khúc → mỗi đoạn một tường riêng (Core <see cref="WallSplit.Explode"/>). Chọn như EXPLODE: tường đang sửa /
        /// lựa chọn sẵn / hỏi chọn (nhiều tường một lúc). Đoạn dài nhất giữ mã + block cũ; cửa theo đoạn chứa tâm cửa; tự trim. Một bước UNDO.
        /// </summary>
        [CommandMethod(WallCommandNames.Explode, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void ExplodeWalls()
        {
            Run("tách rời tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<WallItem> walls = TargetWalls(doc, ed, db, "\nChọn tường cần tách rời: ");
                if (walls.Count == 0)
                {
                    return;
                }

                int exploded = 0, pieces = 0, single = 0;
                var notes = new List<string>();
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    foreach (WallItem item in walls)
                    {
                        WallSplitResult result = WallSplit.Explode(item.Wall);
                        if (!result.Ok)
                        {
                            single++;
                            continue;
                        }

                        var reference = (BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                        ObjectId space = reference.OwnerId;
                        Wall kept = result.Pieces[result.KeepIndex];
                        kept.OpeningRefs = new Dictionary<string, long>(item.Wall.OpeningRefs, StringComparer.Ordinal);
                        r.Update(reference, kept);
                        for (int k = 0; k < result.Pieces.Count; k++)
                        {
                            if (k != result.KeepIndex)
                            {
                                r.Create(result.Pieces[k], space);
                            }
                        }

                        exploded++;
                        pieces += result.Pieces.Count;
                        notes.AddRange(result.Notes);
                    }
                });

                PrintWarnings(ed, notes.Distinct().Concat(renderer.Warnings));
                if (exploded == 0)
                {
                    ed.WriteMessage("\nTP-Arch: tường đã chọn chỉ có một đoạn — không có gì để tách rời.");
                    return;
                }

                AutoJoin(ed, db, settings);
                string skipped = single > 0 ? $" ({single} tường một đoạn giữ nguyên)" : string.Empty;
                ed.WriteMessage($"\nTP-Arch: đã tách {exploded} tường thành {pieces} tường rời{skipped} (U để hoàn tác).");
            });
        }

        /// <summary>Tường cần chép / tạo mảng / tách rời: tường đang sửa trên mini panel → lựa chọn sẵn → hỏi chọn.</summary>
        private static List<WallItem> TargetWalls(Document doc, Editor ed, Database db, string message)
        {
            var warnings = new List<string>();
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
                : db.Run(tr => WallSelection.Prompt(ed, tr, message, warnings));
            PrintWarnings(ed, warnings);
            return walls;
        }

        /// <summary>Không gian (Model / Layout) chứa tường — bản chép đặt cùng chỗ. Gọi trong transaction của <see cref="Render"/>.</summary>
        private static ObjectId OwnerOf(ObjectId id) =>
            id.Database.TransactionManager.TopTransaction.GetObject(id, OpenMode.ForRead, false, true).OwnerId;

        private static void AskCount(Editor ed, string key, string label)
        {
            var options = new PromptIntegerOptions($"\n{label} <{ToolCommandMemory.Current.GetCount(key)}>: ")
            {
                AllowNegative = false,
                AllowZero = false,
                AllowNone = true,
                UseDefaultValue = true,
                DefaultValue = ToolCommandMemory.Current.GetCount(key),
                LowerLimit = 1,
                UpperLimit = 200,
            };
            PromptIntegerResult value = ed.GetInteger(options);
            if (value.Status == PromptStatus.OK)
            {
                ToolCommandMemory.Set(key, value.Value);
            }
        }

        private static void AskSpacing(Editor ed, string key, string label)
        {
            double current = ToolCommandMemory.Get(key);
            var options = new PromptDistanceOptions($"\n{label} <{N(current)}>: ")
            {
                AllowNegative = true,
                AllowZero = true,
                AllowNone = true,
                UseDefaultValue = true,
                DefaultValue = current,
                Only2d = true,
            };
            PromptDoubleResult value = ed.GetDistance(options);
            if (value.Status == PromptStatus.OK)
            {
                ToolCommandMemory.Set(key, value.Value);
            }
        }

        private static void Done(Editor ed, int count, string verb)
        {
            if (count > 0)
            {
                ed.WriteMessage($"\nTP-Arch: đã {verb} {count} tường (U để hoàn tác).");
            }
        }
    }
}
