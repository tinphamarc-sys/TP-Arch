using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Grip tường / cửa (R2e, spec docs/specs/walls/wall-grips.md): áp các grip vừa kéo (<see cref="WallGripOverrule.TakePending"/>) —
    /// dời đầu / góc tường (cửa giữ chỗ), trượt cửa dọc tường. Một transaction; tường không còn hợp lệ → bỏ qua, báo dòng lệnh. Sau đó tự trim. Cửa kéo ra khỏi tường →
    /// <see cref="DropDoors"/>.
    /// </summary>
    public sealed partial class WallCommands
    {
        [CommandMethod(WallCommandNames.GripApply, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void GripApply()
        {
            EditSync.KeepFollowUp(AcApp.DocumentManager.MdiActiveDocument);
            List<PendingGrip> pending = WallGripOverrule.TakePending();
            List<PendingGrip> away = pending.Where(m => m.Drop != null).ToList();
            if (away.Count > 0)
            {
                DropDoors(away);
            }

            List<PendingGrip> moves = pending.Except(away).ToList();
            if (moves.Count == 0)
            {
                return;
            }

            Run("kéo grip tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var warnings = new List<string>();
                var changed = new HashSet<ObjectId>();
                var renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    List<(Wall Wall, ObjectId Space)> before = Snapshot(tr, db);

                    // R2f: grip DỜI cả tường → dời song song + kéo đầu các tường nối vào (như gõ dim tạm).
                    foreach (PendingGrip move in moves.Where(m => m.IsMove))
                    {
                        List<WallCandidate> all = WallCandidate.Collect(tr, db, warnings);
                        WallCandidate? selected = all.FirstOrDefault(c => c.Id.Handle.Value == move.Handle);
                        if (selected is null || move.Delta.Length < 1e-6)
                        {
                            continue;
                        }

                        List<WallCandidate> others = all.Where(c => !ReferenceEquals(c, selected)).ToList();
                        List<Wall> touched = TempDimRules.MoveWall(selected.Wall, move.Delta, others.Select(c => c.Wall));
                        foreach (WallCandidate candidate in new[] { selected }.Concat(others.Where(c => touched.Contains(c.Wall))))
                        {
                            IReadOnlyList<string> errors = WallValidator.Validate(candidate.Wall);
                            if (errors.Count > 0)
                            {
                                throw new System.ArgumentException($"tường {candidate.Wall.Name}: {errors[0]}");
                            }

                            changed.Add(r.Update((Entity)tr.GetObject(candidate.Id, OpenMode.ForWrite, false, true), candidate.Wall));
                        }
                    }

                    foreach (IGrouping<long, PendingGrip> group in moves.Where(m => !m.IsMove).GroupBy(m => m.Handle))
                    {
                        if (!db.TryGetObjectId(new Handle(group.Key), out ObjectId id))
                        {
                            continue;
                        }

                        WallItem? item = WallSelection.TryRead(tr, id, warnings);
                        if (item is null)
                        {
                            continue;
                        }

                        // Đỉnh trước, cửa sau (cửa trượt theo tường đã đổi chiều dài).
                        foreach (PendingGrip move in group.OrderBy(m => m.OpeningId is null ? 0 : 1))
                        {
                            move.ApplyTo(item.Wall);
                        }

                        WallGripRules.CloseLoop(item.Wall, WallsRuntime.AutoJoin ? item.Wall.Thickness : 0);
                        IReadOnlyList<string> errors = WallValidator.Validate(item.Wall);
                        if (errors.Count > 0)
                        {
                            warnings.Add($"Tường {item.Wall.Name}: chưa kéo được — {errors[0]}");
                            continue;
                        }

                        var reference = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        changed.Add(r.Update(reference, item.Wall));
                    }

                    if (changed.Count > 0)
                    {
                        Settle(r, db, new List<(Wall Wall, ObjectId Space)>(), changed, before);
                    }
                });

                PrintWarnings(ed, warnings.Concat(renderer.Warnings));
                if (changed.Count > 0)
                {
                    AutoJoin(ed, db, settings);
                }

                // Kéo grip của cửa đang chọn: block cửa vẽ lại có mã mới → chọn lại để mini panel cửa không tắt (lỗi 28/10).
                WallEditSession session = WallsRuntime.Session;
                if (changed.Count > 0 && session.IsEditingOpening && !session.OpeningFree && ReferenceEquals(session.OpeningOwner, doc))
                {
                    ReselectDoor(ed, db, session.OpeningWallHandle, session.OpeningId);
                }
                else if (changed.Count > 0 && session.IsEditing && ReferenceEquals(session.Owner, doc))
                {
                    KeepCarrierSelection(ed, db, session.EditingHandles);
                }
            });
        }

        /// <summary>
        /// Cửa kéo ra khỏi tường bằng tay nắm: dời block cửa y như lệnh MOVE rồi đồng bộ ngay trong lệnh này (sang tường khác / đứng riêng — spec door-free-place phần 4). Cửa vẫn được
        /// chọn, mini panel giữ.
        /// </summary>
        private static void DropDoors(List<PendingGrip> away)
        {
            var moved = new HashSet<long>();
            Run("kéo cửa", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                db.Run(tr =>
                {
                    foreach (PendingGrip move in away)
                    {
                        if (db.TryGetObjectId(new Handle(move.Handle), out ObjectId wallId) && WallSelection.TryRead(tr, wallId, new List<string>()) is WallItem item
                            && item.Wall.OpeningRefs.TryGetValue(move.OpeningId!, out long handle) && db.TryGetObjectId(new Handle(handle), out ObjectId doorId) && !doorId.IsErased)
                        {
                            var shift = new Vector3d(move.Drop!.Shift.X, move.Drop.Shift.Y, 0);
                            ((Entity)tr.GetObject(doorId, OpenMode.ForWrite, false, true)).TransformBy(Matrix3d.Displacement(shift));
                            moved.Add(handle);
                        }
                    }
                });
            });
            if (moved.Count == 0)
            {
                return;
            }

            RunSync(moved);
            Run("chọn lại cửa", (doc, ed, settings) =>
            {
                WallEditSession session = WallsRuntime.Session;
                if (session.IsEditingOpening && ReferenceEquals(session.OpeningOwner, doc))
                {
                    ReselectDoorAnywhere(ed, doc.Database, away[0].OpeningId!);
                }
                else if (session.IsEditing && ReferenceEquals(session.Owner, doc))
                {
                    KeepCarrierSelection(ed, doc.Database, session.EditingHandles);
                }
            });
        }
    }
}
