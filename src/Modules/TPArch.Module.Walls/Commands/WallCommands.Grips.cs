using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Grip tường / cửa (R2e, spec docs/specs/walls/wall-grips.md): áp các grip vừa kéo (<see cref="WallGripOverrule.TakePending"/>) —
    /// dời đầu / góc tường (cửa giữ chỗ), trượt cửa dọc tường. Một transaction; tường không còn hợp lệ → bỏ qua, báo dòng lệnh. Sau đó tự trim.
    /// </summary>
    public sealed partial class WallCommands
    {
        [CommandMethod(WallCommandNames.GripApply, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void GripApply()
        {
            Run("kéo grip tường", (doc, ed, settings) =>
            {
                List<PendingGrip> moves = WallGripOverrule.TakePending();
                if (moves.Count == 0)
                {
                    return;
                }

                Database db = doc.Database;
                var warnings = new List<string>();
                int changed = 0;
                var renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;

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

                            r.Update((Entity)tr.GetObject(candidate.Id, OpenMode.ForWrite, false, true), candidate.Wall);
                            changed++;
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

                        IReadOnlyList<string> errors = WallValidator.Validate(item.Wall);
                        if (errors.Count > 0)
                        {
                            warnings.Add($"Tường {item.Wall.Name}: chưa kéo được — {errors[0]}");
                            continue;
                        }

                        var reference = (Entity)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        r.Update(reference, item.Wall);
                        changed++;
                    }
                });

                PrintWarnings(ed, warnings.Concat(renderer.Warnings));
                if (changed > 0)
                {
                    AutoJoin(ed, db, settings);
                }

                // Kéo grip của cửa đang chọn: block cửa vẽ lại có mã mới → chọn lại để mini panel cửa không tắt (lỗi 28/10).
                WallEditSession session = WallsRuntime.Session;
                if (changed > 0 && session.IsEditingOpening && !session.OpeningFree && ReferenceEquals(session.OpeningOwner, doc))
                {
                    ReselectDoor(ed, db, session.OpeningWallHandle, session.OpeningId);
                }
                else if (changed > 0 && session.IsEditing && ReferenceEquals(session.Owner, doc))
                {
                    KeepCarrierSelection(ed, db, session.EditingHandles);
                }
            });
        }
    }
}
