using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;
using TPArch.UI.Feedback;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Bảng thống kê cửa dạng hình (người dùng 09/12: "khi quét/chọn cửa trên mặt bằng … tạo bảng 3 loại cửa như trên, có dim kích thước sơ bộ … cửa nào chưa có mẫu thì dùng nét
    /// polyline rồi dim … gán mẫu cửa bằng minitab thì sẽ hiện lên trên bảng, tận dụng kí hiệu cote để làm kí hiệu sàn hoàn thiện"; spec <c>docs/specs/project/door-board.md</c>):
    /// <list type="bullet">
    /// <item><c>TPA_DOOR_BOARD</c> — quét cửa tool vẽ / cửa xref đã chuẩn hóa → mỗi mã một cột (đếm cửa đã quét), khung A3 polyline tỷ lệ 1/100 → bấm góc trái dưới khung.
    /// Một lệnh = một bước UNDO; chạy được trên bản vẽ không lưới / không tầng.</item>
    /// <item>Tự theo (B3): sửa cửa / kiểu / mẫu → <see cref="SyncDoorBoards"/> vẽ lại đúng mục đổi (⟳, sửa cửa xref, lệnh theo sau của bộ theo dõi); mục người dùng sửa tay / xóa giữ.</item>
    /// </list>
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.DoorBoard, CommandFlags.UsePickSet)]
        public void DoorBoardCommand()
        {
            Run("bảng thống kê cửa", (doc, ed, service) =>
            {
                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    return; // bảng vẽ lúc REFEDIT / BEDIT sẽ lọt vào block đang sửa
                }

                List<(ObjectId Id, List<Point3d>? Window, Point3d? Pick)>? picks = AskDoorSelection(ed);
                if (picks is null)
                {
                    return;
                }

                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                double reach = PickReach();
                List<DoorTagService.Door> doors = new List<DoorTagService.Door>();
                List<DoorBoardDoor> data = new List<DoorBoardDoor>();
                string scaleNote = string.Empty;
                var timer = new RedrawTimer(); // đo cả lệnh kể cả Commit (AGENTS mục 33); thời gian rê chuột đặt bảng không tính
                doc.ReadOnly(tr =>
                {
                    List<DoorType> types = DoorTagService.DoorTypes(tr, db, settings);
                    (doors, _) = DoorsIn(tr, db, picks, types, reach);
                    var reader = new DoorTagService.DoorReader(tr, db, types);
                    doors = doors.GroupBy(d => d.Id, StringComparer.Ordinal).Select(g => g.First()).ToList();
                    foreach (DoorTagService.Door door in doors)
                    {
                        if (reader.BoardDoor(door.Id, door.WallHandle) is DoorBoardDoor one)
                        {
                            data.Add(one);
                        }
                    }

                    if (data.Count == 0)
                    {
                        scaleNote = XrefModelRules.ScaleNote(XrefModels.Scaled(tr, db)); // 14/12: xref lệch tỷ lệ → nói rõ
                    }

                    return 0;
                });

                try
                {
                    ed.SetImpliedSelection(Array.Empty<ObjectId>());
                }
                catch (System.Exception)
                {
                    // Không bỏ chọn được.
                }

                if (data.Count == 0)
                {
                    ed.WriteMessage(scaleNote.Length > 0
                        ? "\nTP-Arch: vùng quét không có cửa đọc được — " + scaleNote + "."
                        : "\nTP-Arch: vùng quét không có cửa — quét qua cửa tool vẽ hoặc cửa xref đã chuẩn hóa.");
                    Toasts.Info(scaleNote.Length > 0 ? "Xref chèn lệch tỷ lệ" : "Vùng quét không có cửa", "door.board");
                    return;
                }

                List<DoorBoardColumn> columns = DoorBoardRules.Columns(data);
                timer.Step("đọc cửa");
                timer.Log("TPA_DOOR_BOARD đọc"); // ngay sau khi đọc: tổng không tính lúc người dùng rê chuột đặt bảng
                var board = new DoorBoard();
                board.Doors.AddRange(doors.Select(d => new DoorBoardEntry { DoorId = d.Id, WallHandle = d.WallHandle }));
                // 16/12: mỗi lần chạy mặc định 1/50 A4 ngang (người dùng chọn "Luôn 1/50, gõ T đổi" — cố ý KHÔNG nhớ, ngoại lệ AGENTS mục 22); T → 1/100 A3 cho lần này.
                board.UseScale(DoorBoardRules.NewBoardScale);
                var jig = new DoorBoardJig(columns, board.Scale, board.PerSheet, board.Paper, Point3d.Origin);
                while (true)
                {
                    PromptResult picked = ed.Drag(jig);
                    if (picked.Status == PromptStatus.Keyword && picked.StringResult == DoorBoardJig.KeywordScale)
                    {
                        board.UseScale(DoorBoardRules.ToggleScale(board.Scale));
                        jig = new DoorBoardJig(columns, board.Scale, board.PerSheet, board.Paper, jig.At);
                        continue;
                    }

                    if (picked.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    break;
                }

                board.X = jig.At.X;
                board.Y = jig.At.Y;
                ProjectModel project = service.GetCurrent();
                var result = new DoorBoardService.RenderResult();
                var writeTimer = new RedrawTimer();
                bool drawn = db.Run(tr =>
                {
                    Polyline? carrier = DoorBoardService.Render(tr, db, settings, project, db.CurrentSpaceId, board, columns, result);
                    if (carrier is null)
                    {
                        return false;
                    }

                    DoorBoardService.Write(tr, carrier, board);
                    DoorBoardService.SetRegistry(tr, db, DoorBoardService.Handles(tr, db).Concat(new[] { carrier.Handle.Value }));
                    return true;
                });

                writeTimer.Step("ghi + commit");
                writeTimer.Log("TPA_DOOR_BOARD vẽ " + result.Drawn + " mục");
                if (!drawn)
                {
                    ed.WriteMessage("\nTP-Arch: chưa vẽ được bảng cửa.");
                    Toasts.Error("Chưa vẽ được bảng cửa", "door.board");
                    return;
                }

                foreach (string warning in result.Warnings.Distinct())
                {
                    ed.WriteMessage("\nTP-Arch: " + warning);
                }

                int sheets = DoorBoardRules.Sheets(columns, board.Scale, board.Paper, board.PerSheet);
                string text = $"bảng cửa {columns.Count} mã, {doors.Count} cửa" + (sheets > 1 ? $", {sheets} khung" : string.Empty)
                    + ", " + DoorBoardRules.ScaleLabel(board.Scale, board.Paper);
                ed.WriteMessage($"\nTP-Arch: đã vẽ {text}. Gán mẫu cửa trên mini panel cửa → bảng tự vẽ lại hình.");
                Toasts.Success("Đã vẽ " + text, "door.board");
            });
        }

        /// <summary>
        /// Vẽ lại các bảng cửa theo cửa hiện tại (B3 — tự theo, giữ sửa tay): chỉ mục đổi. <paramref name="walls"/> = chỉ bảng có cửa tool vẽ trên các tường này (null = mọi bảng).
        /// Gọi trong giao dịch của lệnh đang chạy (một bước UNDO). Trả số mục vẽ lại.
        /// </summary>
        internal static int SyncDoorBoards(Transaction tr, Database db, ProjectSettings settings, ProjectModel project, ICollection<long>? walls = null)
        {
            List<(Polyline Frame, DoorBoard Board)> boards = DoorBoardService.Boards(tr, db);
            List<long> handles = DoorBoardService.Handles(tr, db);
            if (handles.Count == 0)
            {
                return 0;
            }

            var reader = new DoorTagService.DoorReader(tr, db, DoorTagService.DoorTypes(tr, db, settings));
            // Khung còn sống mà JSON không đọc được (hỏng / bản tool mới hơn ghi) vẫn giữ trong sổ — không làm mất bảng.
            var carriers = handles.Where(h => !boards.Any(b => b.Frame.Handle.Value == h)).ToList();
            int drawn = 0;
            foreach ((Polyline frame, DoorBoard board) in boards)
            {
                carriers.Add(frame.Handle.Value);
                if (walls != null && !board.Doors.Any(d => d.WallHandle != 0 && walls.Contains(d.WallHandle)))
                {
                    continue;
                }

                string before = JsonCodec.Serialize(board);
                List<DoorBoardColumn>? columns = DoorBoardService.Columns(board, reader);
                if (columns is null)
                {
                    ProjectRuntime.Logger?.Info("Bảng cửa: có cửa không đọc được (xref chưa tải / tường đổi) — giữ nguyên bảng.");
                    continue;
                }

                var result = new DoorBoardService.RenderResult();
                Polyline? carrier = DoorBoardService.Render(tr, db, settings, project, frame.OwnerId, board, columns, result);
                drawn += result.Drawn + result.Erased;
                foreach (string warning in result.Warnings.Distinct())
                {
                    ProjectRuntime.Logger?.Info("Bảng cửa: " + warning);
                }

                if (carrier is null)
                {
                    continue; // khung đầu không còn (người dùng xóa) → SetRegistry bỏ handle đã xóa
                }

                if (carrier.Handle != frame.Handle || JsonCodec.Serialize(board) != before)
                {
                    DoorBoardService.Write(tr, carrier, board);
                }

                if (carrier.Handle != frame.Handle)
                {
                    carriers.Add(carrier.Handle.Value);
                }
            }

            DoorBoardService.SetRegistry(tr, db, carriers);
            return drawn;
        }

        /// <summary>
        /// Bộ theo dõi (CHỈ ĐỌC): có bảng cửa phải vẽ lại không. <paramref name="walls"/> = tường vừa đổi (null = mọi bảng có cửa tool vẽ — bộ kiểu cửa / dữ liệu bản vẽ đổi). Bảng chỉ có
        /// cửa xref theo lệnh sửa cửa xref / ⟳, hoặc khi <paramref name="xrefToo"/> (dữ liệu bản vẽ vừa ghi — vd. cấu tạo theo mã của cửa xref, 10/12); không đọc xref sau mỗi lệnh (mục 33).
        /// </summary>
        internal static bool DoorBoardsStale(Transaction tr, Database db, ICollection<long>? walls, bool xrefToo = false)
        {
            if (!DoorBoardService.Any(tr, db))
            {
                return false;
            }

            List<DoorBoard> candidates = DoorBoardService.Boards(tr, db).Select(b => b.Board)
                .Where(b => b.Doors.Any(d => d.WallHandle == 0 ? xrefToo : walls is null || walls.Contains(d.WallHandle))).ToList();
            if (candidates.Count == 0)
            {
                return false;
            }

            // Thiết lập chỉ đọc khi CÓ bảng cần xét.
            var reader = new DoorTagService.DoorReader(tr, db, DoorTagService.DoorTypes(tr, db, ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings()));
            DoorBoardService.Look look = DoorBoardService.ReadLook(tr, db);
            return candidates.Any(board => DoorBoardService.Columns(board, reader) is List<DoorBoardColumn> columns
                && DoorBoardService.Stale(board, DoorBoardService.Contents(board, columns, look)));
        }
    }
}
