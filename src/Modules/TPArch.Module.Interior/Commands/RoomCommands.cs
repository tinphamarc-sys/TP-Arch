using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Geometry;
using TPArch.Core.Interior;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Interior.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Interior.Commands.RoomCommands))]

namespace TPArch.Module.Interior.Commands
{
    /// <summary>
    /// Phòng (R4a, spec docs/specs/interior/rooms.md): đặt phòng bằng cách bấm trong vùng tường, sửa nhanh, cập nhật theo tường, bảng thống kê
    /// phòng. Mọi lệnh vẽ lại bảng thống kê phòng (nếu có) trong cùng bước UNDO.
    /// </summary>
    public sealed class RoomCommands
    {
        [CommandMethod(InteriorCommandNames.RoomPlace)]
        public void PlaceRooms()
        {
            Run("đặt phòng", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                (string Id, string Name, double Bottom, double Top) level = InteriorRuntime.CurrentLevel();
                (List<Segment2> lines, double extend) = db.Run(tr => RoomRenderer.FaceLines(tr, db, level.Id));
                List<Room> existing = db.Run(tr => RoomReader.All(tr, db).Select(r => r.Room).ToList());
                if (lines.Count == 0)
                {
                    // Chưa có tường tool → vẫn đặt được: biên theo nét CAD quanh điểm bấm (như BOUNDARY), không bắt vẽ tường trước (ADR-0025).
                    ed.WriteMessage("\nTP-Arch: chưa có tường tool — biên phòng lấy theo nét CAD quanh điểm bấm.");
                }

                RoomQuickPanelHost? panel = InteriorRuntime.Panel;
                int created = 0;
                IDisposable? closer = panel?.ShowPlace((level.Name.Length > 0 ? level.Name + ": " : string.Empty) + $"cos {level.Bottom:0}");
                try
                {
                    while (true)
                    {
                        var options = new PromptPointOptions("\nBấm vào trong phòng để đặt tag (Enter xong)") { AllowNone = true };
                        PromptPointResult picked = ed.GetPoint(options);
                        if (picked.Status != PromptStatus.OK)
                        {
                            break;
                        }

                        Point3d wcs = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                        var point = new Vector2(wcs.X, wcs.Y);
                        Room? covering = existing.FirstOrDefault(r => r.LevelId == level.Id && RoomRules.Covers(r, point));
                        if (covering != null)
                        {
                            ed.WriteMessage($"\nTP-Arch: chỗ này đã có phòng {covering.Number} {covering.Name} — bấm tag để sửa.");
                            continue;
                        }

                        List<Vector2>? boundary = lines.Count > 0 ? RoomRules.FindBoundary(lines, extend, point) : null;
                        bool fromCad = false;
                        if (boundary is null && TraceCadBoundary(ed, settings, picked.Value) is TracedBoundary traced)
                        {
                            boundary = traced.Points; // tường tool chưa khép / chưa có → vùng kín của nét CAD bất kỳ (biên cố định), đã khép ô cửa
                            fromCad = true;
                        }

                        if (boundary is null)
                        {
                            ed.WriteMessage("\nTP-Arch: không thấy vùng kín quanh điểm này (tường / nét CAD chưa khép kín).");
                            continue;
                        }

                        RoomDefaults d = InteriorRuntime.Defaults;
                        Room room = RoomRules.Create(boundary, point, RoomRules.NextNumber(existing.Select(r => r.Number)), d.Name);
                        room.FixedBoundary = fromCad; // biên theo nét CAD — ⟳ không tìm lại theo tường tool
                        room.FloorFinish = d.FloorFinish;
                        room.WallFinish = d.WallFinish;
                        room.CeilingFinish = d.CeilingFinish;
                        room.LevelId = level.Id;
                        room.LevelElevation = level.Bottom;
                        room.CeilingHeight = RoomRules.DefaultCeiling(level.Top - level.Bottom);
                        int adopted = db.Run(tr =>
                        {
                            var renderer = new RoomRenderer(tr, db, settings);
                            renderer.Create(room);
                            RoomTables.UpdateAll(tr, db, settings);
                            return renderer.AdoptedMoldings;
                        });
                        existing.Add(room);
                        created++;
                        ed.WriteMessage($"\nTP-Arch: {room.Number} {room.Name} — {RoomRules.Area(room):0.00} m²{AdoptedText(adopted)}.");
                    }
                }
                finally
                {
                    closer?.Dispose();
                }

                if (created > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã đặt {created} phòng. Bấm tag phòng → bảng nhỏ để đổi tên / hoàn thiện / cos.");
                }
            });
        }

        /// <summary>" · gắn 3 chỉ / len" sau diện tích phòng vừa đặt (chỉ trần / len vẽ trước tag — <see cref="MoldingRoomBinder"/>); không có → rỗng.</summary>
        internal static string AdoptedText(int count) => count > 0 ? $" · gắn {count} chỉ / len đã vẽ" : string.Empty;

        /// <summary>
        /// Vùng kín của nét CAD bất kỳ quanh điểm bấm (<see cref="Editor.TraceBoundary"/> — như lệnh BOUNDARY; điểm theo UCS như GetPoint trả về). Polyline đầu tiên hợp lệ
        /// → đỉnh (cung chia nhỏ) + ô cửa đi trên biên; không có → null. Biên AutoCAD đi men theo cánh + cung mở cửa → Core <see cref="DoorSwings"/> khép lại theo mặt tường (24/12: phòng
        /// 12 m² đọc ra 11,36 m²; cánh vẽ dày 40 thì cả phòng bị từ chối). Chỉ trần, len, đồ, lưới trục… không phải biên phòng → tạm tắt layer của chúng lúc dò
        /// (<see cref="LayerIds.SkippedForRooms"/>); không ra vùng nào thì dò lại với mọi nét đang hiện.
        /// </summary>
        internal static TracedBoundary? TraceCadBoundary(Editor ed, ProjectSettings settings, Point3d pickedUcs) =>
            LayerMute.Run(ed.Document.Database, LayerIds.SkippedForRooms(settings), () => TraceVisible(ed, pickedUcs)) ?? TraceVisible(ed, pickedUcs);

        /// <summary>Dò quanh điểm bấm theo mọi nét đang hiện. Đối tượng trả về không nằm trong bản vẽ → luôn Dispose.</summary>
        private static TracedBoundary? TraceVisible(Editor ed, Point3d pickedUcs)
        {
            Vector2 seed = pickedUcs.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2();
            DBObjectCollection found;
            try
            {
                found = ed.TraceBoundary(pickedUcs, false);
            }
            catch (System.Exception)
            {
                return null; // không vùng kín / điểm ngoài màn hình
            }

            try
            {
                foreach (DBObject obj in found)
                {
                    if (!(obj is Polyline polyline) || polyline.NumberOfVertices < 3)
                    {
                        continue;
                    }

                    var vertices = new List<Vector2>();
                    var bulges = new List<double>();
                    for (int i = 0; i < polyline.NumberOfVertices; i++)
                    {
                        Point3d p = polyline.GetPoint3dAt(i);
                        vertices.Add(new Vector2(p.X, p.Y));
                        bulges.Add(polyline.Normal.Z < 0 ? -polyline.GetBulgeAt(i) : polyline.GetBulgeAt(i));
                    }

                    if (DoorSwings.Read(vertices, bulges, seed) is TracedBoundary traced)
                    {
                        return traced;
                    }
                }

                return null;
            }
            finally
            {
                foreach (DBObject obj in found)
                {
                    obj.Dispose();
                }
            }
        }

        [CommandMethod(InteriorCommandNames.RoomQuickEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void QuickEdit()
        {
            Run("sửa phòng", (doc, ed, settings) =>
            {
                RoomQuickPatch? patch = InteriorRuntime.PendingPatch;
                InteriorRuntime.PendingPatch = null;
                RoomQuickPanelHost? panel = InteriorRuntime.Panel;
                if (patch is null || panel is null || !panel.IsEditing || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                Database db = doc.Database;
                bool single = panel.EditingHandles.Count == 1;
                int count = 0;
                db.Run(tr =>
                {
                    var renderer = new RoomRenderer(tr, db, settings);
                    foreach (long handle in panel.EditingHandles)
                    {
                        if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || !(RoomReader.TryRead(tr, id) is RoomItem item))
                        {
                            continue;
                        }

                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true);
                        if (patch.Delete)
                        {
                            renderer.Erase(reference);
                        }
                        else
                        {
                            RoomRenderer.AdoptVisibility(tr, reference, item.Room); // ẩn / hiện đã đổi bằng Properties → giữ, rồi mới áp nút mắt / ô của panel
                            patch.ApplyTo(item.Room, single);
                            renderer.Update(reference, item.Room, false);
                        }

                        count++;
                    }

                    RoomTables.UpdateAll(tr, db, settings);
                });

                if (patch.Delete)
                {
                    panel.Hide();
                    ed.WriteMessage($"\nTP-Arch: đã xóa {count} phòng.");
                }
            });
        }

        /// <summary>Tính lại biên + cos mọi phòng theo tường / khung công trình hiện tại, vẽ lại bảng (nút ⟳; sau ⟳ Vẽ lại tường).</summary>
        [CommandMethod(InteriorCommandNames.RoomUpdate, CommandFlags.UsePickSet | CommandFlags.Redraw)] // tự chạy sau ⟳ tường: giữ lựa chọn (mini panel tường không tắt)
        public void UpdateRooms()
        {
            Run("cập nhật phòng", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var lost = new List<string>();
                int count = 0;
                int pending = 0;
                db.Run(tr =>
                {
                    var follower = new RoomWallFollower(tr, db, new RoomSurroundings(tr, db));
                    var renderer = new RoomRenderer(tr, db, settings);
                    foreach (RoomItem item in follower.Rooms)
                    {
                        Room room = item.Room;
                        if (ToolBlocks.HasPendingEdits(tr, (BlockReference)tr.GetObject(item.Id, OpenMode.ForRead)))
                        {
                            pending++; // sửa của đối tác chưa quét → không ghi đè (ADR-0011 nguyên tắc 4)
                            continue;
                        }

                        if (follower.Follow(room) == RoomFollow.Open)
                        {
                            lost.Add(RoomWallFollower.Label(room));
                        }

                        if (LevelElevation(room.LevelId) is double elevation)
                        {
                            room.LevelElevation = elevation;
                        }

                        renderer.Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), room);
                        count++;
                    }

                    RoomTables.UpdateAll(tr, db, settings);
                });
                RoomWallFollower.Notes(db).Clear();

                if (pending > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: {pending} phòng có sửa chưa quét (file đối tác?) — giữ nguyên; tab Đối tác › Quét file đang mở rồi áp.");
                }

                if (lost.Count > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: {lost.Count} phòng không còn vùng kín (giữ biên cũ): {string.Join(", ", lost.Take(8))}. "
                        + "Kiểm tra tường hở hoặc tag nằm ngoài phòng (MOVE tag vào trong).");
                    TPArch.UI.Feedback.Toasts.Warning($"{lost.Count} phòng không còn vùng kín — giữ biên cũ", "refresh");
                }
                else if (count > 0)
                {
                    TPArch.UI.Feedback.Toasts.Success($"Đã cập nhật {count} phòng", "refresh");
                }
            }, updateSchedules: false);
        }

        /// <summary>TPA_ROOM_WALLS_AUTO — tool tự gửi khi tường vừa đổi (<see cref="EditSync.RegisterLast"/>): phòng cạnh chỗ đổi dò lại biên, diện tích; phòng khác để yên.</summary>
        [CommandMethod(InteriorCommandNames.RoomWallsAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void FollowWalls()
        {
            Run("cập nhật phòng theo tường", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var messages = new List<string>();
                var timer = new SyncTimer();
                try
                {
                    db.Run(tr =>
                    {
                        if (RoomWallFollower.Run(tr, db, new RoomRenderer(tr, db, settings), new RoomSurroundings(tr, db), messages))
                        {
                            timer.Step("phong");
                            RoomTables.UpdateAll(tr, db, settings);
                            timer.Step("bang");
                        }
                    });
                }
                finally
                {
                    RoomWallFollower.Notes(db).Clear(); // lỗi thì bấm ⟳, không tự gửi lại mãi
                }

                timer.Log("Phòng theo tường vừa đổi");
                foreach (string message in messages)
                {
                    ed.WriteMessage("\nTP-Arch: " + message + ".");
                    TPArch.UI.Feedback.Toasts.Warning(message, "refresh");
                }
            }, updateSchedules: false);
        }

        [CommandMethod(InteriorCommandNames.RoomSchedule)]
        public void PlaceSchedule()
        {
            Run("đặt bảng thống kê phòng", (doc, ed, settings) =>
            {
                (string Id, string Name, double Bottom, double Top) level = InteriorRuntime.CurrentLevel();
                bool byLevel = false;
                Point3d? picked = null;
                while (picked is null)
                {
                    var options = new PromptPointOptions(byLevel
                        ? $"\nGóc trái trên bảng thống kê phòng — chỉ \"{(level.Name.Length > 0 ? level.Name : "tầng đang vẽ")}\""
                        : "\nGóc trái trên bảng thống kê phòng — mọi tầng")
                    {
                        AppendKeywordsToMessage = true,
                    };
                    options.Keywords.AddKey("Level", "T", "Tầng đang vẽ");
                    options.Keywords.AddKey("All", "M", "Mọi tầng");
                    PromptPointResult result = ed.GetPoint(options);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        byLevel = result.StringResult == "Level" && level.Id.Length > 0;
                        continue;
                    }

                    if (result.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    picked = result.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                }

                Database db = doc.Database;
                var schedule = new RoomSchedule
                {
                    Scale = settings.DrawingScale > 0 ? settings.DrawingScale : 100,
                    LevelId = byLevel ? level.Id : string.Empty,
                    LevelName = byLevel ? level.Name : string.Empty,
                };
                int rows = 0;
                db.Run(tr => RoomScheduleRenderer.Create(tr, db, settings, schedule, picked.Value, out rows));
                ed.WriteMessage($"\nTP-Arch: đã đặt bảng thống kê phòng ({rows} phòng) — sửa phòng / tường là bảng tự cập nhật.");
            }, updateSchedules: false);
        }

        /// <summary>Cos tầng hiện tại theo id (khung công trình); không có → null (giữ cos cũ).</summary>
        private static double? LevelElevation(string levelId)
        {
            if (levelId.Length == 0)
            {
                return null;
            }

            try
            {
                ProjectModel? project = InteriorRuntime.Project?.GetCurrent();
                BuildingLevel? level = project?.Levels.Find(l => l.Id == levelId);
                return project != null && level != null ? ProjectRules.ToLevelSettings(project, level).WallBaseElevation : (double?)null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Dùng chung cho lệnh đồ nội thất (cùng cách bắt lỗi + vẽ lại bảng phòng / đồ).</summary>
        internal static void RunShared(string action, Action<Document, Editor, ProjectSettings> body, bool updateSchedules = true) =>
            Run(action, body, updateSchedules);

        private static void Run(string action, Action<Document, Editor, ProjectSettings> body, bool updateSchedules = true)
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                ProjectSettings settings = InteriorRuntime.CurrentSettings();
                body(doc, ed, settings);
                if (updateSchedules)
                {
                    Database db = doc.Database;
                    db.Run(tr =>
                    {
                        RoomTables.UpdateAll(tr, db, settings); // cột Phòng đổi khi phòng đổi số / biên
                    });
                }
            }
            catch (ArgumentException ex)
            {
                ed.WriteMessage($"\nTP-Arch: chưa {action} được — {ex.Message}");
                TPArch.UI.Feedback.Toasts.Warning($"Chưa {action} được — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                InteriorRuntime.Logger?.Error($"Lỗi khi {action}.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi {action} — {ex.Message} (chi tiết trong file log).");
                TPArch.UI.Feedback.Toasts.Error($"Lỗi khi {action} — gõ TPA_DIAG, gửi file log");
            }
        }
    }
}
