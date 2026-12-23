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
using TPArch.Cad.AutoCAD.Walls;
using TPArch.Core.Geometry;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.Feedback;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Ký hiệu cửa quét chọn (V8b — người dùng 09/12: "nút tag cửa: chọn nút, quét chọn qua các cửa, tool tự tạo ra kí hiệu cửa như trong ảnh … có minitab điều chỉnh, có thể chỉnh
    /// tỉ lệ tự do, đúng quy chuẩn nét tỉ lệ"; spec <c>docs/specs/project/annotate-free.md</c> mục 2b):
    /// <list type="bullet">
    /// <item><c>TPA_TAG_DOOR</c> — quét chọn cửa tool vẽ / cửa trong xref đã chuẩn hóa → ký hiệu ở phía không mở cánh (luật tag cửa đã duyệt); trúng đúng MỘT cửa → rê ký hiệu
    /// chọn chỗ. Cửa đã có ký hiệu thì bỏ qua. Một lệnh = một bước UNDO, chạy trên bản vẽ không lưới / không tầng.</item>
    /// <item><c>TPA_DOOR_TAG_EDIT</c> — mini panel Ký hiệu cửa gửi (tỷ lệ, mẫu, ẩn / hiện dòng, xóa).</item>
    /// </list>
    /// Chữ tự theo cửa (câu 3): sửa cửa xref trên panel Cửa → cập nhật trong cùng lệnh (<see cref="SyncDoorTags"/>); sửa cửa tool vẽ → bộ theo dõi gửi lệnh theo sau
    /// (<c>TPA_DIM_SYNC_AUTO</c>, chung với dim tự theo).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.TagDoor, CommandFlags.UsePickSet)]
        public void TagDoorCommand()
        {
            Run("tag cửa", (doc, ed, service) =>
            {
                if (BlockEditState.IsEditing())
                {
                    ed.WriteMessage("\nTP-Arch: " + BlockEditState.Message + ".");
                    return; // ký hiệu chèn lúc REFEDIT / BEDIT sẽ lọt vào block đang sửa
                }

                List<(ObjectId Id, List<Point3d>? Window, Point3d? Pick)>? picks = AskDoorSelection(ed);
                if (picks is null)
                {
                    return;
                }

                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                double reach = PickReach();
                int already = 0;
                DoorTagLook look = new DoorTagLook();
                List<DoorTagService.Door> doors = new List<DoorTagService.Door>();
                List<Wall> context = new List<Wall>();
                string scaleNote = string.Empty;
                var timer = new RedrawTimer(); // đo cả lệnh kể cả Commit (AGENTS mục 33); thời gian rê chuột đặt ký hiệu không tính
                doc.ReadOnly(tr =>
                {
                    look = DoorTagService.ReadLook(tr, db);
                    List<DoorType> types = DoorTagService.DoorTypes(tr, db, settings);
                    (doors, context) = DoorsIn(tr, db, picks, types, reach);
                    HashSet<string> tagged = DoorTagService.TaggedDoors(tr, db);
                    already = doors.Count(d => tagged.Contains(d.Id));
                    doors = doors.Where(d => !tagged.Contains(d.Id)).ToList();
                    if (doors.Count == 0 && already == 0)
                    {
                        scaleNote = XrefModelRules.ScaleNote(XrefModels.Scaled(tr, db)); // 14/12: xref lệch tỷ lệ (đơn vị) → nói rõ thay vì chỉ "không có cửa"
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

                if (doors.Count == 0)
                {
                    string text = already > 0 ? "các cửa đã có ký hiệu — bấm ký hiệu để chỉnh"
                        : scaleNote.Length > 0 ? "vùng quét không có cửa đọc được — " + scaleNote
                        : "vùng quét không có cửa — quét qua cửa tool vẽ hoặc cửa xref đã chuẩn hóa";
                    ed.WriteMessage("\nTP-Arch: " + text + ".");
                    Toasts.Info(already > 0 ? "Các cửa đã có ký hiệu" : scaleNote.Length > 0 ? "Xref chèn lệch tỷ lệ" : "Vùng quét không có cửa", "door.tag");
                    return;
                }

                DoorTagShape shape = DoorTagRules.Shape(look);
                double scale = DoorTagRules.ScaleOf(look);
                Vector3d ucsX = ed.CurrentUserCoordinateSystem.CoordinateSystem3d.Xaxis;
                double rotation = Math.Atan2(ucsX.Y, ucsX.X); // ký hiệu đứng thẳng theo UCS (như bản chèn mẫu)
                Dictionary<string, TPArch.Core.Geometry.Vector2> places = DoorTagService.Places(doors, context, shape, scale);
                var at = new Dictionary<string, Point3d>(StringComparer.Ordinal);
                foreach (DoorTagService.Door door in doors)
                {
                    TPArch.Core.Geometry.Vector2 p = places.TryGetValue(door.Id, out TPArch.Core.Geometry.Vector2 found) ? found : Center(door);
                    at[door.Id] = new Point3d(p.X, p.Y, 0);
                }

                timer.Step("đọc cửa"); // TRƯỚC lúc rê ký hiệu: log cũ tính cả thời gian người dùng rê chuột (tới 4,7 giây — không phải tool chậm)
                timer.Log("TPA_TAG_DOOR đọc");
                if (doors.Count == 1)
                {
                    // Trúng đúng MỘT cửa (V8-3): rê ký hiệu chọn chỗ; Enter = chỗ mặc định; Esc = thôi.
                    DoorTagService.Door only = doors[0];
                    var jig = new DoorTagJig(shape, DoorTagRules.Texts(shape, only.Values), scale, rotation, at[only.Id]);
                    PromptResult dragged = ed.Drag(jig);
                    if (dragged.Status == PromptStatus.OK)
                    {
                        at[only.Id] = jig.At;
                    }
                    else if (!(jig.Entered || dragged.Status == PromptStatus.None))
                    {
                        return;
                    }
                }

                var writeTimer = new RedrawTimer();
                int placed = db.Run(tr =>
                {
                    ObjectId layer = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(LayerIds.DoorTag));
                    ObjectId textLayer = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(LayerIds.Text));
                    foreach (DoorTagService.Door door in doors)
                    {
                        DoorTagService.Insert(tr, db, shape, at[door.Id], rotation, scale, layer, textLayer, door.Values,
                            new DoorTagLink { DoorId = door.Id, WallHandle = door.WallHandle });
                    }

                    return doors.Count;
                });

                writeTimer.Step("ghi + commit");
                writeTimer.Log("TPA_TAG_DOOR ghi " + placed + " ký hiệu");
                string skipped = already > 0 ? $" (bỏ {already} cửa đã có ký hiệu)" : string.Empty;
                ed.WriteMessage($"\nTP-Arch: đã đặt {placed} ký hiệu cửa{skipped}. Bấm một ký hiệu để chỉnh tỷ lệ / mẫu; sửa cửa thì chữ tự theo.");
                Toasts.Success($"Đã đặt {placed} ký hiệu cửa", "door.tag");
            });
        }

        /// <summary>
        /// Mini panel Ký hiệu cửa gửi: tỷ lệ / mẫu / dòng — CHỈ ký hiệu đang chọn (23/12), rồi mời "Áp cho N ký hiệu cửa khác"; bấm nút đó → mọi ký hiệu cửa + cách hiện chung (ký hiệu
        /// mới, bảng thống kê cửa) đổi đúng thông số ấy; xóa. Một bước UNDO.
        /// </summary>
        [CommandMethod(ProjectCommandNames.DoorTagEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void DoorTagEditCommand()
        {
            Run("sửa ký hiệu cửa", (doc, ed, service) =>
            {
                DoorTagPanelHost? panel = ProjectRuntime.DoorTagPanel;
                List<DoorTagPatch> patches = panel?.TakePending() ?? new List<DoorTagPatch>();
                if (panel is null || patches.Count == 0 || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                bool deleted = false;
                int changed = 0;
                var timer = new RedrawTimer();
                db.Run(tr =>
                {
                    DoorTagLook shared = DoorTagService.ReadLook(tr, db);
                    List<DoorTagPatch> mine = patches.Where(p => !p.Spread).ToList();
                    List<DoorTagPatch> wide = patches.Where(p => p.Spread).ToList();
                    var selected = new List<(BlockReference Reference, DoorTagLink Link)>();
                    foreach (long handle in patches[patches.Count - 1].Handles)
                    {
                        if (db.TryGetObjectId(new Handle(handle), out ObjectId id) && !id.IsErased && tr.GetObject(id, OpenMode.ForWrite, false, true) is BlockReference reference
                            && DoorTagService.Link(tr, reference) is DoorTagLink link)
                        {
                            selected.Add((reference, link));
                        }
                    }

                    if (patches.Any(p => p.Delete))
                    {
                        selected.ForEach(s => s.Reference.Erase());
                        deleted = selected.Count > 0;
                        return;
                    }

                    var reader = new DoorTagService.DoorReader(tr, db, DoorTagService.DoorTypes(tr, db, settings));
                    ObjectId textLayer = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(LayerIds.Text));

                    // Chỉ phóng khi tỷ lệ vừa đổi — đổi mẫu / ẩn dòng giữ cỡ người dùng đã SCALE tay (AGENTS mục 29).
                    void Apply(BlockReference reference, DoorTagLink link, DoorTagLook look, bool rescale)
                    {
                        if (DoorTagService.Restyle(tr, db, reference, link, look, reader.Values(link), textLayer, rescale))
                        {
                            changed++;
                        }
                        else
                        {
                            EnvelopeStore.Write(tr, reference, DoorTagRules.Links.Wrap(link)); // cách hiện đổi mà hình không đổi
                        }
                    }

                    if (mine.Count > 0)
                    {
                        foreach ((BlockReference reference, DoorTagLink link) in selected)
                        {
                            DoorTagLook look = DoorTagRules.MakeOwn(link, shared, Math.Abs(reference.ScaleFactors.X));
                            mine.ForEach(p => ApplyLook(look, p));
                            Apply(reference, link, look, mine.Any(p => p.Scale != null));
                        }

                        OfferTagSpread(tr, db, doc, panel, shared, mine);
                    }

                    if (wide.Count > 0)
                    {
                        DoorTagLook before = shared.Clone();
                        wide.ForEach(p => ApplyLook(shared, p));
                        DoorTagService.WriteLook(tr, db, shared);
                        bool rescale = wide.Any(p => p.Scale != null);
                        foreach ((BlockReference reference, DoorTagLink link) in DoorTagService.Tags(tr, db))
                        {
                            DoorTagLook now = TagLook(reference, link, before);
                            DoorTagLook next = now.Clone();
                            wide.ForEach(p => ApplyLook(next, p));
                            if (now.SameAs(next))
                            {
                                continue; // đã đúng → không mở ghi (AGENTS mục 33)
                            }

                            if (link.Own && link.Look != null)
                            {
                                wide.ForEach(p => ApplyLook(link.Look, p)); // ký hiệu đã sửa: chỉ đổi đúng thông số đang lan
                            }

                            Apply(reference, link, DoorTagRules.Effective(link, shared), rescale);
                        }

                        SyncDoorBoards(tr, db, settings, service.GetCurrent()); // ký hiệu cửa trong bảng thống kê cửa theo mẫu chung mới, cùng bước UNDO
                    }
                });
                timer.Step("ghi + commit");
                timer.Log("TPA_DOOR_TAG_EDIT");

                if (deleted)
                {
                    panel.Hide();
                    Toasts.Info("Đã xóa ký hiệu cửa", "door.tag");
                    return;
                }

                if (changed > 1)
                {
                    Toasts.Success($"Đã đổi {changed} ký hiệu cửa", "door.tag");
                }

                DoorTagInfo? info = doc.ReadOnly(tr => DoorTagPanelHost.Read(tr, db, panel.Handles.Select(h => db.TryGetObjectId(new Handle(h), out ObjectId id) ? id : ObjectId.Null)
                    .Where(id => !id.IsNull).ToList()));
                if (info != null)
                {
                    panel.ShowEdit(doc, info);
                }
            });
        }

        /// <summary>
        /// Chữ ký hiệu cửa theo cửa hiện tại (câu 3 — "chữ tự theo, chỗ giữ"): chỉ ký hiệu lọc qua <paramref name="which"/>, chỉ ghi khi chữ đổi; cửa đã xóa → giữ chữ. Gọi trong
        /// giao dịch của lệnh vừa sửa cửa (một bước UNDO). Trả số ký hiệu đã đổi.
        /// </summary>
        internal static int SyncDoorTags(Transaction tr, Database db, ProjectSettings settings, Func<DoorTagLink, bool> which)
        {
            List<(BlockReference Reference, DoorTagLink Link)> tags = DoorTagService.Tags(tr, db).Where(t => which(t.Link)).ToList();
            if (tags.Count == 0)
            {
                return 0;
            }

            DoorTagLook shared = DoorTagService.ReadLook(tr, db);
            var reader = new DoorTagService.DoorReader(tr, db, DoorTagService.DoorTypes(tr, db, settings));
            int changed = 0;
            ObjectId textLayer = ObjectId.Null;
            foreach ((BlockReference reference, DoorTagLink link) in tags)
            {
                DoorTagLook effective = DoorTagRules.Effective(link, shared);
                DoorTagValues? values = reader.Values(link);
                if (DoorTagService.IsOldStandard(tr, reference))
                {
                    // Ký hiệu dựng bằng mẫu chuẩn bản đầu (Ø12, chữ 2,5 / 1,8) → bản thu nhỏ 09/12; giữ tỷ lệ, chữ gõ tay, chỗ dời.
                    if (textLayer.IsNull)
                    {
                        textLayer = SymbolTables.EnsureLayer(tr, db, settings.GetLayer(LayerIds.Text));
                    }

                    if (DoorTagService.Restyle(tr, db, reference, link, effective, values, textLayer, rescale: false))
                    {
                        changed++;
                    }

                    continue;
                }

                if (values != null && DoorTagService.RefreshTexts(tr, reference, link, effective, values))
                {
                    changed++;
                }
            }

            return changed;
        }

        /// <summary>Có ký hiệu (cửa tool vẽ trên tường <paramref name="walls"/>, hoặc mọi ký hiệu khi null) mà chữ không còn khớp cửa? CHỈ ĐỌC — bộ theo dõi dùng.</summary>
        internal static bool DoorTagsStale(Transaction tr, Database db, ICollection<long>? walls)
        {
            List<(BlockReference Reference, DoorTagLink Link)> tags = DoorTagService.Tags(tr, db)
                .Where(t => t.Link.WallHandle != 0 && (walls is null || walls.Contains(t.Link.WallHandle))).ToList();
            if (tags.Count == 0)
            {
                return false;
            }

            DoorTagLook shared = DoorTagService.ReadLook(tr, db);
            // Thiết lập chỉ đọc khi CÓ ký hiệu cần xét (bộ theo dõi chạy sau mọi lệnh — AGENTS mục 33).
            var reader = new DoorTagService.DoorReader(tr, db, DoorTagService.DoorTypes(tr, db, ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings()));
            foreach ((BlockReference reference, DoorTagLink link) in tags)
            {
                if (!(reader.Values(link) is DoorTagValues values))
                {
                    continue;
                }

                Dictionary<string, string> wanted = DoorTagRules.Texts(DoorTagRules.Shape(DoorTagRules.Effective(link, shared)), values);
                var current = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                foreach (AttributeReference attribute in ToolBlocks.LiveAttributes(tr, reference))
                {
                    current[attribute.Tag] = attribute.TextString; // block BEDIT có hai ATTDEF trùng tag: không ném lỗi
                }

                if (DoorTagRules.Changes(wanted.Where(w => current.ContainsKey(w.Key)).ToDictionary(w => w.Key, w => w.Value, StringComparer.OrdinalIgnoreCase), current, link.Written).Count > 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Cách hiện đang THẤY của một ký hiệu (cỡ = cỡ thật trên bản vẽ).</summary>
        private static DoorTagLook TagLook(BlockReference reference, DoorTagLink link, DoorTagLook shared)
        {
            DoorTagLook look = DoorTagRules.Effective(link, shared);
            double now = Math.Abs(reference.ScaleFactors.X);
            look.Scale = now > 1e-9 ? now : DoorTagRules.ScaleOf(look);
            return look;
        }

        /// <summary>
        /// Vừa sửa ký hiệu đang chọn: còn ký hiệu cửa khác sẽ đổi theo thông số đó → mời "Áp cho N ký hiệu cửa khác". Không còn cái nào (đã chọn hết) → thông số thành cách hiện chung
        /// luôn, ký hiệu đặt sau ra giống vậy.
        /// </summary>
        private static void OfferTagSpread(Transaction tr, Database db, Document doc, DoorTagPanelHost panel, DoorTagLook shared, List<DoorTagPatch> mine)
        {
            IReadOnlyList<DoorTagPatch> edits = panel.Spread.Remember(doc, panel.Key, "tag", mine);
            var chosen = new HashSet<long>(panel.Handles);
            var others = new List<long>();
            foreach ((BlockReference reference, DoorTagLink link) in DoorTagService.Tags(tr, db).Where(t => !chosen.Contains(t.Reference.Handle.Value)))
            {
                DoorTagLook now = TagLook(reference, link, shared);
                DoorTagLook next = now.Clone();
                foreach (DoorTagPatch patch in edits)
                {
                    ApplyLook(next, patch);
                }

                if (!now.SameAs(next))
                {
                    others.Add(reference.Handle.Value);
                }
            }

            DoorTagLook wanted = shared.Clone();
            foreach (DoorTagPatch patch in edits)
            {
                ApplyLook(wanted, patch);
            }

            bool boards = DoorBoardService.Handles(tr, db).Count > 0
                && (wanted.Symbol != shared.Symbol || wanted.ShowSize != shared.ShowSize || wanted.ShowLevel != shared.ShowLevel);
            if (others.Count == 0 && !boards)
            {
                if (!wanted.SameAs(shared))
                {
                    DoorTagService.WriteLook(tr, db, wanted);
                }

                panel.Spread.Offer(null, others);
                return;
            }

            panel.Spread.Offer(others.Count > 0 ? $"Áp cho {others.Count} ký hiệu cửa khác" : "Áp cho bảng thống kê cửa", others,
                boards && others.Count > 0 ? "Cả bảng thống kê cửa" : null);
        }

        private static void ApplyLook(DoorTagLook look, DoorTagPatch patch)
        {
            if (patch.Scale is double scale)
            {
                look.Scale = scale;
            }

            if (patch.Symbol != null)
            {
                look.Symbol = DoorTagRules.NormalizeSymbol(patch.Symbol);
            }

            if (patch.ShowSize is bool size)
            {
                look.ShowSize = size;
            }

            if (patch.ShowLevel is bool level)
            {
                look.ShowLevel = level;
            }
        }

        /// <summary>Lựa chọn sẵn hoặc hỏi quét chọn; mỗi mục kèm khung quét / điểm bấm (để lọc cửa trong xref). Esc / không chọn gì → null.</summary>
        private static List<(ObjectId Id, List<Point3d>? Window, Point3d? Pick)>? AskDoorSelection(Editor ed)
        {
            PromptSelectionResult result = ed.SelectImplied();
            if (result.Status != PromptStatus.OK || result.Value is null || result.Value.Count == 0)
            {
                var options = new PromptSelectionOptions
                {
                    MessageForAdding = "\nQuét chọn qua các cửa cần ký hiệu",
                    MessageForRemoval = "\nBỏ chọn",
                };
                result = ed.GetSelection(options);
            }

            if (result.Status != PromptStatus.OK || result.Value is null || result.Value.Count == 0)
            {
                return null;
            }

            var picks = new List<(ObjectId, List<Point3d>?, Point3d?)>();
            var regions = new List<List<Point3d>>();
            foreach (SelectedObject selected in result.Value)
            {
                if (selected is null)
                {
                    continue;
                }

                List<Point3d>? window = null;
                Point3d? pick = null;
                try
                {
                    if (selected is CrossingOrWindowSelectedObject box)
                    {
                        window = box.GetPickPoints().Select(p => p.PointOnLine).ToList();
                        if (selected.SelectionMethod == SelectionMethod.Window && window.Count >= 2 && !regions.Any(r => SameWindow(r, window)))
                        {
                            // Quét trái → phải (Window / WPolygon): AutoCAD chỉ chọn thứ nằm TRỌN trong khung, bản chèn xref không lọt vào — giữ khung làm "vùng" để
                            // DoorsIn tự tìm cửa xref có tâm trong khung (người dùng 10/12: bảng cửa không quét được cửa xref).
                            regions.Add(window);
                        }
                    }
                    else if (selected is PickPointSelectedObject point)
                    {
                        pick = point.PickPoint.PointOnLine;
                    }
                }
                catch (System.Exception)
                {
                    // Không đọc được khung quét: lấy cả đối tượng.
                }

                picks.Add((selected.ObjectId, window, pick));
            }

            picks.AddRange(regions.Select(r => (ObjectId.Null, (List<Point3d>?)r, (Point3d?)null)));
            return picks;
        }

        private static bool SameWindow(List<Point3d> a, List<Point3d> b) =>
            a.Count == b.Count && a.Zip(b, (p, q) => p.DistanceTo(q) <= TPArch.Core.Geometry.Tolerance.Length).All(x => x);

        /// <summary>Sai số bấm trúng cửa xref (mm) theo khung nhìn, như bấm cửa xref mở panel Cửa.</summary>
        private static double PickReach()
        {
            try
            {
                return Convert.ToDouble(Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("VIEWSIZE"), System.Globalization.CultureInfo.InvariantCulture) / 200;
            }
            catch (System.Exception)
            {
                return 20;
            }
        }

        /// <summary>
        /// Cửa trong vùng chọn: bản chèn cửa tool (dữ liệu ô cửa → tường), tường tool quét qua (ô cửa có tâm trong khung quét), bản chèn xref đã chuẩn hóa (cửa có tâm trong khung quét /
        /// dưới điểm bấm). Kèm tường xung quanh để biết trong / ngoài nhà.
        /// </summary>
        private static (List<DoorTagService.Door> Doors, List<Wall> Context) DoorsIn(Transaction tr, Database db, List<(ObjectId Id, List<Point3d>? Window, Point3d? Pick)> picks,
            List<DoorType> types, double reach)
        {
            var doors = new List<DoorTagService.Door>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var context = new List<Wall>();
            bool toolWalls = false;
            IReadOnlyList<XrefModel>? models = null;
            var stored = new Lazy<List<DoorType>?>(() => ReadStoredDoorTypes(tr, db));

            void Take(string id, Wall wall, WallOpening opening, long wallHandle, DoorTagValues values)
            {
                if (seen.Add(id) && values.Code.Length > 0)
                {
                    doors.Add(new DoorTagService.Door(id, wall, opening, wallHandle, values));
                }
            }

            var contextRefs = new HashSet<ObjectId>();

            // Cửa của một bản chèn xref: dưới điểm bấm, có tâm trong khung quét, hoặc đúng mã (ký hiệu cửa được chọn).
            void TakeXref(XrefModel model, List<TPArch.Core.Geometry.Vector2>? box, Point3d? pick, string? doorId)
            {
                int before = doors.Count;
                var hits = new HashSet<string>(StringComparer.Ordinal);
                if (pick is Point3d at && XrefDoorEdits.Hit(model.Walls, model.FreeDoors, new TPArch.Core.Geometry.Vector2(at.X, at.Y), reach) is (string Kind, string Id) hit && hit.Kind == "opening")
                {
                    hits.Add(hit.Id);
                }

                if (doorId != null)
                {
                    hits.Add(doorId);
                }

                foreach (Wall wall in model.DoorWalls) // kể cả cửa tự do trong xref (10/12)
                {
                    foreach (WallOpening opening in wall.Openings)
                    {
                        if (!(hits.Contains(opening.Id) || (box != null && Inside(box, wall, opening))))
                        {
                            continue;
                        }

                        PartnerOpeningState state = XrefDoorEdits.State(opening, stored.Value); // bộ kiểu đã lưu đọc MỘT lần (mục 33)
                        if (state.Kind != PartnerOpeningType.Skip)
                        {
                            Take(opening.Id, wall, opening, 0, new DoorTagValues(state.Code, opening.Width, state.Height, state.Sill));
                        }
                    }
                }

                if (doors.Count > before && contextRefs.Add(model.ReferenceId))
                {
                    context.AddRange(model.Walls); // tường quanh cửa: biết phía trong / ngoài nhà (luật tag cửa)
                }
            }

            // Cửa tool nằm TRONG block (14/12 — người dùng: "tag cửa … không thể quét xuyên qua xref / block"): mặt bằng gốc đã đóng block nhóm (ADR-0022) → quét chỉ chọn được
            // bản chèn block, tường / cửa bên trong không lọt vào vùng chọn. Khung quét / điểm bấm trên block → tìm trong mọi tường + cửa tự do của mô hình (Model + định nghĩa block
            // nhóm, toạ độ thật — GroupBlockSpaces), đọc MỘT lần.
            var boxes = new List<List<TPArch.Core.Geometry.Vector2>>();
            var blockPicks = new List<TPArch.Core.Geometry.Vector2>();

            foreach ((ObjectId id, List<Point3d>? window, Point3d? pick) in picks)
            {
                List<TPArch.Core.Geometry.Vector2>? box = Box(window);
                if (box != null && !boxes.Any(b => b.SequenceEqual(box)))
                {
                    boxes.Add(box);
                }

                if (id.IsNull)
                {
                    // Khung quét trái → phải (AskDoorSelection): bản chèn xref không nằm trọn trong khung nên không được chọn — vẫn lấy cửa xref có tâm trong khung
                    // (kể cả xref nằm trong block / lồng xref — ReadDeep).
                    if (box != null)
                    {
                        models ??= XrefModels.ReadDeep(tr, db);
                        foreach (XrefModel model in models)
                        {
                            TakeXref(model, box, null, null);
                        }
                    }

                    continue;
                }

                if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                {
                    continue;
                }

                if (entity is BlockReference reference && tr.GetObject(reference.BlockTableRecord, OpenMode.ForRead) is BlockTableRecord record)
                {
                    bool xref = record.IsFromExternalReference;
                    bool container = xref || entity.ExtensionDictionary.IsNull || GroupBlockSpaces.Read(tr, record.ObjectId) != null;
                    if (container)
                    {
                        // Bản chèn xref / block thường có thể chứa xref / block nhóm chứa tường: cửa bên trong theo khung quét / điểm bấm.
                        models ??= XrefModels.ReadDeep(tr, db);
                        foreach (XrefModel model in models.Where(m => m.ReferenceId == id))
                        {
                            TakeXref(model, box, pick, null);
                        }

                        if (!xref && pick is Point3d at)
                        {
                            blockPicks.Add(new TPArch.Core.Geometry.Vector2(at.X, at.Y));
                        }
                    }

                    if (xref || entity.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }
                }

                if (entity.ExtensionDictionary.IsNull)
                {
                    continue;
                }

                if (DoorTagService.IsTag(entity) && DoorTagService.Link(tr, entity) is DoorTagLink link && link.DoorId.Length > 0)
                {
                    // Quét qua ký hiệu cửa → cửa của ký hiệu (cửa tool theo tường, cửa xref theo mã có hậu tố bản chèn).
                    if (link.WallHandle != 0)
                    {
                        if (DoorTagService.WallByHandle(tr, db, link.WallHandle) is Wall tagWall && tagWall.Openings.FirstOrDefault(o => o.Id == link.DoorId) is WallOpening tagOpening)
                        {
                            toolWalls = true;
                            Take(tagOpening.Id, tagWall, tagOpening, link.WallHandle, DoorTagService.ToolValues(tagOpening, types));
                        }
                    }
                    else
                    {
                        models ??= XrefModels.ReadDeep(tr, db);
                        foreach (XrefModel model in models.Where(m => m.DoorWalls.Any(w => w.Openings.Any(o => o.Id == link.DoorId))))
                        {
                            TakeXref(model, null, null, link.DoorId);
                        }
                    }

                    continue;
                }

                DataEnvelope? envelope = EnvelopeStore.Read(tr, entity);
                if (OpeningRefStorage.IsOpeningRef(envelope))
                {
                    OpeningRef? door = null;
                    try
                    {
                        door = OpeningRefStorage.Serializer.Unwrap(envelope!);
                    }
                    catch (System.Exception)
                    {
                        // Dữ liệu cửa hỏng: bỏ qua.
                    }

                    if (door != null && DoorTagService.WallByHandle(tr, db, door.WallHandle) is Wall wall && wall.Openings.FirstOrDefault(o => o.Id == door.OpeningId) is WallOpening opening)
                    {
                        toolWalls = true;
                        Take(opening.Id, wall, opening, door.WallHandle, DoorTagService.ToolValues(opening, types));
                    }

                    continue;
                }

                if (FreeDoorStorage.IsFreeDoor(envelope))
                {
                    // Cửa tự do (10/12): handle của chính block cửa thay handle tường.
                    if (FreeDoorEntities.PlacedWall(tr, entity) is Wall carrier && carrier.Openings.Count == 1)
                    {
                        toolWalls = true;
                        Take(carrier.Openings[0].Id, carrier, carrier.Openings[0], entity.Handle.Value, DoorTagService.ToolValues(carrier.Openings[0], types));
                    }

                    continue;
                }

                if (box != null && WallStorage.IsWall(envelope) && DoorTagService.ReadWall(tr, entity) is Wall quetWall)
                {
                    foreach (WallOpening opening in quetWall.Openings.Where(o => Inside(box, quetWall, o)))
                    {
                        toolWalls = true;
                        Take(opening.Id, quetWall, opening, entity.Handle.Value, DoorTagService.ToolValues(opening, types));
                    }
                }
            }

            // Tường + cửa tự do của mô hình (Model + block nhóm): đọc MỘT lần khi cần (khung quét / bấm trên block / làm ngữ cảnh).
            List<(Wall Wall, long Handle)>? hostWalls = null;
            List<(Wall Carrier, long Handle)>? hostFree = null;
            void ReadHost()
            {
                if (hostWalls != null)
                {
                    return;
                }

                hostWalls = new List<(Wall, long)>();
                hostFree = new List<(Wall, long)>();
                foreach (ObjectId id in GroupBlockSpaces.ModelEntities(tr, db))
                {
                    if (id.IsErased || !(tr.GetObject(id, OpenMode.ForRead) is Entity entity) || entity.ExtensionDictionary.IsNull)
                    {
                        continue;
                    }

                    if (DoorTagService.ReadWall(tr, entity) is Wall wall)
                    {
                        hostWalls.Add((wall, entity.Handle.Value));
                    }
                    else if (entity is BlockReference && FreeDoorEntities.PlacedWall(tr, entity) is Wall carrier && carrier.Openings.Count == 1)
                    {
                        hostFree.Add((carrier, entity.Handle.Value));
                    }
                }
            }

            if (boxes.Count > 0 || blockPicks.Count > 0)
            {
                ReadHost();
                foreach ((Wall wall, long handle) in hostWalls!.Concat(hostFree!))
                {
                    foreach (WallOpening opening in wall.Openings)
                    {
                        bool hit = boxes.Any(b => Inside(b, wall, opening))
                            || blockPicks.Any(p => XrefDoorEdits.Hit(new[] { wall }, p, reach) is (string Kind, string Id) h && h.Kind == "opening" && h.Id == opening.Id);
                        if (hit && !seen.Contains(opening.Id))
                        {
                            toolWalls = true;
                            Take(opening.Id, wall, opening, handle, DoorTagService.ToolValues(opening, types));
                        }
                    }
                }
            }

            if (toolWalls)
            {
                ReadHost();
                context.AddRange(hostWalls!.Select(w => w.Wall)); // tường quanh cửa: biết phía trong / ngoài nhà (luật tag cửa)
            }

            return (doors, context);
        }

        /// <summary>Khung quét (2 góc → chữ nhật; nhiều điểm → đa giác); không có → null.</summary>
        private static List<TPArch.Core.Geometry.Vector2>? Box(List<Point3d>? window)
        {
            if (window is null || window.Count < 2)
            {
                return null;
            }

            if (window.Count == 2)
            {
                double x0 = Math.Min(window[0].X, window[1].X), x1 = Math.Max(window[0].X, window[1].X);
                double y0 = Math.Min(window[0].Y, window[1].Y), y1 = Math.Max(window[0].Y, window[1].Y);
                return new List<TPArch.Core.Geometry.Vector2> { new TPArch.Core.Geometry.Vector2(x0, y0), new TPArch.Core.Geometry.Vector2(x1, y0), new TPArch.Core.Geometry.Vector2(x1, y1), new TPArch.Core.Geometry.Vector2(x0, y1) };
            }

            return window.Select(p => new TPArch.Core.Geometry.Vector2(p.X, p.Y)).ToList();
        }

        private static bool Inside(List<TPArch.Core.Geometry.Vector2> box, Wall wall, WallOpening opening)
        {
            try
            {
                var layout = new WallLayout(wall, useJoins: false);
                return PolygonClip.Contains(box, layout.PointAtStation(opening.Station, layout.Center));
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        private static TPArch.Core.Geometry.Vector2 Center(DoorTagService.Door door)
        {
            try
            {
                var layout = new WallLayout(door.Wall, useJoins: false);
                return layout.PointAtStation(door.Opening.Station, layout.Center);
            }
            catch (ArgumentException)
            {
                return new TPArch.Core.Geometry.Vector2(0, 0);
            }
        }
    }
}
