using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Mini panel cửa dùng chung (người dùng chốt 11/12: panel cửa trong file "giống hệt" panel cửa xref ở file tổng): Loại / Rộng / Cao / Bậu và Đồng bộ | Riêng của cửa tool vẽ
    /// đi ĐÚNG luật của cửa xref (Core <see cref="DoorPanelEdits"/>). Đồng bộ = sửa kiểu cửa của bản vẽ → mọi cửa cùng kiểu đổi theo (như bảng kiểu cửa); Riêng = chỉ cửa này
    /// (rời kiểu). Một lệnh TPA_OPENING_QUICKEDIT = một bước UNDO.
    /// </summary>
    public sealed partial class WallCommands
    {
        private static void DoorShapeEdit(Document doc, Editor ed, ProjectSettings settings, DoorQuickPatch patch)
        {
            WallEditSession session = WallsRuntime.Session;
            Database db = doc.Database;
            string openingId = session.OpeningId ?? string.Empty;
            bool free = session.OpeningFree;
            var warnings = new List<string>();
            if (!db.TryGetObjectId(new Handle(session.OpeningWallHandle), out ObjectId targetId) || targetId.IsErased)
            {
                Lost(ed);
                return;
            }

            // Đọc một lần: kiểu cửa + cửa đang chọn (tường chứa nó, hoặc block cửa tự do).
            List<DoorType> types = new List<DoorType>();
            WallItem? item = null;
            FreeDoor? door = null;
            db.Run(tr =>
            {
                types = DoorTypeStore.Read(tr, db, settings, out _);
                if (free)
                {
                    door = FreeDoorEntities.Read(tr, targetId);
                }
                else
                {
                    item = WallSelection.TryRead(tr, targetId, warnings);
                }
            });

            WallOpening? opening = free ? door?.Opening : item?.Wall.Openings.FirstOrDefault(o => o.Id == openingId);
            if (opening is null)
            {
                Lost(ed);
                return;
            }

            // 1) Phạm vi trước (Riêng / về Đồng bộ), 2) rồi số — một patch có thể mang cả hai (gõ liền tay trước khi lệnh chạy, DoorQuickPatch.Queue).
            var done = new List<string>();
            bool changed = false;
            if (patch.Own == true && DoorPanelEdits.Leave(opening, types))
            {
                changed = true;
                done.Add("cửa dùng thông số riêng");
            }
            else if (patch.Own == false && opening.TypeId.Length == 0)
            {
                DoorType? join = DoorPanelEdits.Rejoin(opening, types);
                if (join is null)
                {
                    ed.WriteMessage($"\nTP-Arch: chưa có kiểu cửa mã {opening.Name} — đặt mã trùng một kiểu để đồng bộ.");
                    TPArch.UI.Feedback.Toasts.Warning($"Chưa có kiểu {opening.Name}", group: "door.panel");
                }
                else
                {
                    DoorBlocks.EnsureFor(db, WallsRuntime.Library, join.Style, warnings);
                    DoorTypeRules.ApplyTo(join, opening, free || item is null ? 0 : ResizedCenter(item.Wall, opening, join.Width));
                    changed = true;
                    done.Add($"cửa theo kiểu {join.Code}");
                }
            }

            DoorType? type = DoorTypeRules.Find(types, opening.TypeId);
            DoorType? sharedType = null; // Đồng bộ: kiểu vừa sửa → áp cho mọi cửa cùng kiểu
            string? code = string.IsNullOrWhiteSpace(patch.Code) ? null : patch.Code!.Trim();
            if (code != null && type != null && XrefDoorEdits.CodeTaken(types, opening, code))
            {
                ed.WriteMessage($"\nTP-Arch: mã {code} đã là một kiểu cửa khác — chọn kiểu đó ở ô Kiểu, hoặc bấm Riêng rồi đặt mã.");
                TPArch.UI.Feedback.Toasts.Warning($"Mã {code} đã có kiểu khác", group: "door.panel");
                code = null; // như cửa xref: mã trùng kiểu khác thì không đổi
            }

            if (patch.Kind != null || code != null || patch.Width.HasValue || patch.Height.HasValue || patch.Sill.HasValue)
            {
                if (type is null && opening.TypeId.Length > 0)
                {
                    DoorPanelEdits.Leave(opening, types); // kiểu đã bị xóa khỏi bản vẽ → cửa riêng, không giữ mã kiểu treo
                }

                var shape = new PartnerOpeningPatch { Kind = patch.Kind, Code = code, Width = patch.Width, Height = patch.Height, Sill = patch.Sill };
                XrefDoorEdit? values = DoorPanelEdits.Changes(opening, type, shape, types, settings);
                if (values != null && type != null)
                {
                    DoorPanelEdits.ApplyTo(type, values);
                    sharedType = type;
                    done.Add($"kiểu {type.Code}");
                }
                else if (values != null)
                {
                    if (values.Width is double width && !free && item != null)
                    {
                        opening.Station = ResizedCenter(item.Wall, opening, width); // giữ khoảng tới nách gần (như đổi kiểu)
                    }

                    DoorPanelEdits.ApplyTo(opening, values);
                    done.Add("cửa riêng");
                }

                changed |= values != null;
            }

            // Đà lanh tô trên / dưới: luôn từng cửa (như đường cũ) — đi kèm khi gõ liền tay với ô khác.
            if (patch.LintelTop is bool top && top != opening.LintelTop)
            {
                opening.LintelTop = top;
                changed = true;
            }

            if (patch.LintelBottom is bool bottom && bottom != opening.LintelBottom)
            {
                opening.LintelBottom = bottom;
                changed = true;
            }

            if (!changed)
            {
                if (patch.Construction != null)
                {
                    WriteConstruction(db, ed, opening, patch.Construction);
                }

                ReloadPanel(ed, db, free, openingId); // số không đổi / không hợp lệ → ô về số trong bản vẽ
                return;
            }

            if (item != null)
            {
                // Kiểm tường chứa cửa đang chọn TRƯỚC khi ghi (Đồng bộ: thử áp kiểu lên bản đọc của tường này) — không hợp lệ thì không ghi gì.
                if (sharedType != null)
                {
                    foreach (WallOpening o in item.Wall.Openings.Where(o => o.TypeId == sharedType.Id).ToList())
                    {
                        DoorTypeRules.ApplyTo(sharedType, o, ResizedCenter(item.Wall, o, sharedType.Width));
                    }
                }

                IReadOnlyList<string> errors = WallValidator.Validate(item.Wall);
                if (errors.Count > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: chưa đổi được — {errors[0]}");
                    TPArch.UI.Feedback.Toasts.Warning("Chưa đổi được cửa", group: "door.panel");
                    ReloadPanel(ed, db, free, openingId);
                    return;
                }
            }

            if (free && sharedType != null)
            {
                DoorTypeRules.ApplyTo(sharedType, opening, 0); // về Đồng bộ + số mới trong cùng patch: cửa tự do đang chọn chưa mang mã kiểu trong bản vẽ
            }

            int updated = 0;
            WallRenderer renderer = Render(db, settings, r =>
            {
                Transaction tr = db.TransactionManager.TopTransaction;
                if (sharedType != null)
                {
                    // Mọi cửa cùng kiểu ở tường / cửa tự do KHÁC; tường (cửa tự do) đang chọn vẽ từ bản đã áp sẵn bên dưới (giữ cả phần riêng của cửa này: lanh tô, về Đồng bộ).
                    DoorTypeStore.Write(tr, db, types);
                    var list = new[] { sharedType };
                    updated += ApplyTypeChanges(tr, r, WallSelection.All(tr, db, warnings).Concat(NestedDoors.BlockWalls(tr, db, warnings)).Where(w => item is null || w.Id != item.Id), list, warnings);
                    updated += UpdateFreeDoors(tr, db, r, list, free ? targetId : ObjectId.Null);
                }

                if (free && door != null)
                {
                    var reference = (BlockReference)tr.GetObject(targetId, OpenMode.ForRead);
                    r.RenderFreeDoor(reference.OwnerId, door, reference, Vector2.Zero, 0);
                    updated++;
                }
                else if (item != null)
                {
                    var reference = (Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true);
                    r.Update(reference, item.Wall);
                    updated += sharedType is null ? 1 : System.Math.Max(1, item.Wall.Openings.Count(o => o.TypeId == sharedType.Id));
                }
            });

            PrintWarnings(ed, warnings.Concat(renderer.Warnings));
            UpdateSchedules(db, settings);
            WallsRuntime.DoorTypes?.Refresh(); // ô Kiểu / mã đầu panel theo kiểu vừa sửa
            if (patch.Construction != null)
            {
                WriteConstruction(db, ed, opening, patch.Construction); // sau khi mã có thể đã đổi (D → S)
            }

            string text = string.Join(", ", done);
            ed.WriteMessage($"\nTP-Arch: đã sửa {text}" + (sharedType != null && updated > 0 ? $" — cập nhật {updated} cửa." : "."));
            TPArch.UI.Feedback.Toasts.Success(sharedType != null ? $"Kiểu {sharedType.Code}: {updated} cửa" : "Đã sửa cửa", group: "door.panel");
            ReloadPanel(ed, db, free, openingId);
        }

        /// <summary>
        /// Đọc lại cửa đang chọn từ bản vẽ (sau vẽ lại tường / block cửa có mã mới), chọn lại nó và nạp mini panel. Handle lấy lại từ phiên sửa: vẽ lại có thể thay tường
        /// (<c>Render</c> → <see cref="WallEditSession.ReplaceHandle"/>).
        /// </summary>
        private static void ReloadPanel(Editor ed, Database db, bool free, string openingId)
        {
            if (!db.TryGetObjectId(new Handle(WallsRuntime.Session.OpeningWallHandle), out ObjectId id) || id.IsErased)
            {
                return;
            }

            if (free)
            {
                FreeDoor? door = db.Run(tr => FreeDoorEntities.Read(tr, id));
                if (door != null)
                {
                    SelectDoor(ed, db, id);
                    WallsRuntime.DoorPanel?.ShowEdit(door.Opening);
                }

                return;
            }

            var warnings = new List<string>();
            WallItem? item = db.Run(tr => WallSelection.TryRead(tr, id, warnings));
            WallOpening? opening = item?.Wall.Openings.FirstOrDefault(o => o.Id == openingId);
            if (item != null && opening != null)
            {
                ReselectDoor(ed, db, item.Wall, openingId);
                WallsRuntime.DoorPanel?.ShowEdit(opening, item.Wall);
            }
        }

        private static void Lost(Editor ed)
        {
            WallsRuntime.Session.EndOpeningEdit();
            WallsRuntime.DoorPanel?.Hide();
            ed.WriteMessage("\nTP-Arch: cửa đang chọn không còn trong bản vẽ.");
        }
    }
}
