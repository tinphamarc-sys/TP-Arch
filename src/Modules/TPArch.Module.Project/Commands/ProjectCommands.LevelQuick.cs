using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.Feedback;
using TPArch.UI.State;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// Cao độ như lưới trục (13/12, người dùng: "đồng bộ bố trí giao diện và các nút chức năng vẽ nhanh và quét của cao độ giống như lưới trục" — spec free-drawing "Cao độ như
    /// lưới trục"): Cos đơn (bấm 2 điểm = một nét cos Riêng, cos tự tính theo bộ trục cos gần), Quét cao độ (chọn layer, xuyên block / xref → nét ngang → bấm nét ±0.000), ★ Lưu bộ
    /// trục cos (thẻ trên tab). "Bộ" = các trục cùng ±0.000, chồng nhau theo X (Core <see cref="LevelSets"/>).
    /// </summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>Khóa ToolState: layer nét cao độ chọn lần trước (riêng với layer Quét lưới).</summary>
        internal const string LevelScanLayersKey = "levels.scan.layers";

        /// <summary>Tầm "gần bộ" theo ngang (mm) ở tỷ lệ 1/100 — nới theo tỷ lệ ký hiệu (như tầm bóng của trục đơn).</summary>
        private const double LevelReachAt100 = 2000;

        /// <summary>Cos đơn: bấm điểm đầu → điểm cuối = MỘT nét cos ngang (theo UCS) Riêng; lặp tới Enter / Esc như LINE. Gần bộ trục cos → cos tự tính; xa → gõ cos.</summary>
        [CommandMethod(ProjectCommandNames.LevelSingle)]
        public void LevelSingle()
        {
            Run("vẽ cos đơn", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                ProjectModel project = service.GetCurrent();
                Matrix3d ucs = ed.CurrentUserCoordinateSystem;
                double angle = UcsAngle(ed);
                double textHeight = SettingsRules.TextHeight(settings);
                double scale = GridScales.ForNew(0, ToolState.GetNumber(LevelAxisQuickViewModel.ScaleKey, 0));
                double reach = LevelReachAt100 * scale / 100;
                var made = new List<string>();
                while (true)
                {
                    PromptPointResult start = ed.GetPoint(new PromptPointOptions(made.Count == 0 ? "\nĐiểm đầu nét cos" : "\nĐiểm đầu nét cos kế (Enter = xong)") { AllowNone = true });
                    if (start.Status != PromptStatus.OK)
                    {
                        break;
                    }

                    PromptPointResult finish = ed.GetPoint(new PromptPointOptions("\nĐiểm cuối") { UseBasePoint = true, BasePoint = start.Value });
                    if (finish.Status != PromptStatus.OK)
                    {
                        break;
                    }

                    Point3d worldStart = start.Value.TransformBy(ucs);
                    Vector2 a = LevelSets.ToFrame(new Vector2(worldStart.X, worldStart.Y), angle);
                    Point3d worldEnd = finish.Value.TransformBy(ucs);
                    Vector2 b = LevelSets.ToFrame(new Vector2(worldEnd.X, worldEnd.Y), angle);
                    List<LevelLine> lines = db.Run(tr => FrameLines(tr, db, angle).Select(l => l.Line).ToList());
                    int host = LevelSets.Host(lines, a.X, b.X, a.Y, reach);
                    double cos;
                    if (host >= 0)
                    {
                        cos = LevelSets.CosAt(lines[host], a.Y);
                    }
                    else if (AskCos(ed) is double typed)
                    {
                        cos = typed;
                    }
                    else
                    {
                        break; // Esc ở ô gõ cos = hủy như AutoCAD
                    }

                    if (made.Count == 0)
                    {
                        ProjectRuntime.GroupEdit?.OpenWorkingLevel(); // block tầng đang vẽ đã đóng → tự mở — chỉ khi đã bấm đủ điểm
                    }

                    var level = new BuildingLevel { Id = string.Empty, Name = string.Empty, Elevation = cos };
                    LevelAxisDraft draft = LevelAxisRules.Layout(new[] { level }, new Vector2(a.X, a.Y - cos), b.X, textHeight)[0];
                    CreateLevelAxes(db, settings, project, new[] { ToWorld(draft, angle, scale) });
                    string text = ProjectRules.FormatCos(cos);
                    made.Add(text);
                    ed.WriteMessage($"\nTP-Arch: nét cos {text}" + (host >= 0 ? " (tính theo trục cos bên cạnh)." : "."));
                }

                if (made.Count > 0)
                {
                    Toasts.Success($"Đã vẽ {made.Count} nét cos: {string.Join(", ", made)}");
                }
            });
        }

        /// <summary>
        /// Quét cao độ: bấm nét để chọn layer (kể cả nét trong block / xref; Enter ngay = layer lần trước) → quét chọn → nét NGANG trên layer đó (Model + trong bản chèn đã chọn) gộp
        /// theo cao → bấm nét ±0.000 (Enter = nét thấp nhất) → mỗi cao một trục cos Riêng, dài đúng đoạn nét. Cao đã có trục cos của tool thì bỏ (không vẽ trùng).
        /// </summary>
        [CommandMethod(ProjectCommandNames.LevelScan)]
        public void LevelScan()
        {
            Run("quét cao độ", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                List<string> layers = RememberedScanLayers(db, LevelScanLayersKey);
                if (!AskScanLayers(ed, db, layers, "nét cao độ"))
                {
                    return;
                }

                ToolState.SetString(LevelScanLayersKey, string.Join("\n", layers));
                string scope = layers.Count > 0 ? $" — layer {GridScan.Describe(layers)}, cả trong block / xref" : string.Empty;
                var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LINE,LWPOLYLINE,INSERT") });
                PromptSelectionResult picked = ed.GetSelection(new PromptSelectionOptions { MessageForAdding = $"\nQuét chọn vùng nét cao độ{scope}: " }, filter);
                if (picked.Status != PromptStatus.OK)
                {
                    return;
                }

                Dictionary<ObjectId, List<IReadOnlyList<Vector2>>> regions = ScanRegions(picked.Value);
                var nested = new List<Curve2>();
                int nestedSkipped = 0;
                ObjectId[] ids = db.Run(tr =>
                {
                    var keep = new List<ObjectId>();
                    foreach (ObjectId id in picked.Value.GetObjectIds())
                    {
                        DBObject obj = tr.GetObject(id, OpenMode.ForRead);
                        if (obj is BlockReference reference)
                        {
                            if (layers.Count > 0)
                            {
                                List<IReadOnlyList<Vector2>> frame = regions.TryGetValue(id, out List<IReadOnlyList<Vector2>>? own) ? own : new List<IReadOnlyList<Vector2>>();
                                nestedSkipped += ReadNestedCurves(tr, reference, Matrix3d.Identity, reference.Layer, 0, layers, frame, nested);
                            }
                        }
                        else if (obj is Entity curve && GridScan.Accepts(layers, curve.Layer) && !IsToolCurve(tr, id) && !LevelAxes.IsCarrier(obj))
                        {
                            keep.Add(id);
                        }
                    }

                    return keep.ToArray();
                });
                var skipped = new List<string>();
                List<Curve2> curves = db.Run(tr => ReadCurves(tr, ids, skipped));
                curves.AddRange(nested);
                if (nestedSkipped > 0)
                {
                    skipped.Add($"bỏ qua {nestedSkipped} nét trong block bị kéo giãn lệch (không đọc được đúng hình).");
                }

                PrintWarnings(ed, skipped);
                double angle = UcsAngle(ed);
                List<LevelScanRow> rows = TPArch.Core.Project.LevelScan.Rows(curves, angle);
                if (rows.Count == 0)
                {
                    ed.WriteMessage(layers.Count > 0
                        ? $"\nTP-Arch: không có nét ngang nào trên layer {GridScan.Describe(layers)} trong vùng chọn."
                        : "\nTP-Arch: không có nét ngang nào trong vùng chọn (cần line / polyline nằm ngang theo UCS).");
                    return;
                }

                ed.WriteMessage($"\nTP-Arch: {rows.Count} cao độ" + (nested.Count > 0 ? $" ({nested.Count} nét trong block / xref)" : string.Empty) + ".");
                var zeroAsk = new PromptPointOptions("\nBấm nét ±0.000 <nét thấp nhất>") { AllowNone = true };
                PromptPointResult zeroPick = ed.GetPoint(zeroAsk);
                if (zeroPick.Status != PromptStatus.OK && zeroPick.Status != PromptStatus.None)
                {
                    return;
                }

                double? pickedY = null;
                if (zeroPick.Status == PromptStatus.OK)
                {
                    Point3d world = zeroPick.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    pickedY = LevelSets.ToFrame(new Vector2(world.X, world.Y), angle).Y;
                }

                LevelScanRow zero = rows[TPArch.Core.Project.LevelScan.Zero(rows, pickedY)];
                ProjectModel project = service.GetCurrent();
                double textHeight = SettingsRules.TextHeight(settings);
                double scale = GridScales.ForNew(0, ToolState.GetNumber(LevelAxisQuickViewModel.ScaleKey, 0));
                List<LevelLine> existing = db.Run(tr => FrameLines(tr, db, angle).Select(l => l.Line).ToList());
                var drafts = new List<LevelAxisDraft>();
                int covered = 0;
                foreach (LevelScanRow row in rows)
                {
                    if (TPArch.Core.Project.LevelScan.Covered(row, existing))
                    {
                        covered++;
                        continue;
                    }

                    double cos = TPArch.Core.Project.LevelScan.CosOf(row, zero);
                    var level = new BuildingLevel { Id = string.Empty, Name = string.Empty, Elevation = cos };
                    LevelAxisDraft draft = LevelAxisRules.Layout(new[] { level }, new Vector2(row.X0, row.Y - cos), row.X1, textHeight)[0];
                    drafts.Add(ToWorld(draft, angle, scale));
                }

                if (drafts.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: mọi cao độ quét được đều đã có trục cos — không vẽ thêm.");
                    return;
                }

                ProjectRuntime.GroupEdit?.OpenWorkingLevel();
                CreateLevelAxes(db, settings, project, drafts);
                string cosList = string.Join(", ", drafts.Select(d => ProjectRules.FormatCos(d.Axis.Cos)));
                ed.WriteMessage($"\nTP-Arch: đã vẽ {drafts.Count} trục cos riêng: {cosList}"
                    + (covered > 0 ? $"; bỏ {covered} cao độ đã có trục cos" : string.Empty) + ". Bấm một nét để sửa tên / cos, tỷ lệ, ★ Lưu.");
                Toasts.Success($"Đã quét {drafts.Count} cao độ");
                OfferEraseCurves(ed, db, ids, "trục cos mới");
            });
        }

        /// <summary>★ Lưu (mini panel trục cos): bộ trục cos đang chọn → cao độ đã lưu trên máy (%AppData%\TPArch\Levels); tên gõ ở dòng lệnh, Enter = tên gợi ý; trùng tên = thay.</summary>
        [CommandMethod(ProjectCommandNames.LevelSave)]
        public void LevelSave()
        {
            Run("lưu cao độ", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                ProjectModel project = service.GetCurrent();
                long target = ProjectRuntime.LevelAxisPanel?.TakeTarget() ?? 0;
                ObjectId id = ObjectId.Null;
                if (target == 0 || !db.TryGetObjectId(new Handle(target), out id) || id.IsErased)
                {
                    var ask = new PromptEntityOptions("\nChọn một nét trục cos của bộ cần lưu: ");
                    ask.SetRejectMessage("\nChỉ chọn nét trục cos.");
                    ask.AddAllowedClass(typeof(Polyline), true);
                    PromptEntityResult pickedLine = ed.GetEntity(ask);
                    if (pickedLine.Status != PromptStatus.OK)
                    {
                        return;
                    }

                    id = pickedLine.ObjectId;
                }

                List<BuildingLevel>? levels = db.Run(tr =>
                {
                    if (!(LevelAxes.TryRead(tr, tr.GetObject(id, OpenMode.ForRead)) is LevelAxis axis))
                    {
                        return null;
                    }

                    return LevelSets.Levels(SetOf(tr, db, id, axis, settings.DrawingScale).Select(m =>
                    {
                        BuildingLevel? level = m.Axis.Synced ? project.Levels.Find(l => l.Id == m.Axis.LevelId) : null;
                        return (level?.Elevation ?? m.Axis.Cos, level?.Name ?? m.Axis.Name);
                    }));
                });
                if (levels is null)
                {
                    ed.WriteMessage("\nTP-Arch: đối tượng chọn không phải trục cos.");
                    return;
                }

                PersonalLevelLibrary library = FileLevelTemplateStore.Default.Load();
                string suggestion = library.SuggestName(levels);
                PromptResult typed = ed.GetString(new PromptStringOptions($"\nTên cao độ lưu <{suggestion}>: ") { AllowSpaces = true });
                if (typed.Status != PromptStatus.OK)
                {
                    return;
                }

                string name = string.IsNullOrWhiteSpace(typed.StringResult) ? suggestion : typed.StringResult.Trim();
                bool replace = library.Find(name) != null;
                string? error = library.Save(name, levels);
                if (error != null)
                {
                    ed.WriteMessage($"\nTP-Arch: {error}");
                    Toasts.Warning(error);
                    return;
                }

                FileLevelTemplateStore.Default.Save(library);
                ed.WriteMessage($"\nTP-Arch: đã lưu cao độ \"{name}\" — {PersonalLevelLibrary.Summary(levels)}{(replace ? " (thay bản cùng tên)" : string.Empty)}.");
                Toasts.Success($"Đã lưu cao độ \"{name}\"");
                LevelLibraryChanged?.Invoke();
            });
        }

        /// <summary>Cao độ vừa lưu ★ — tab Trục &amp; Cos nghe để vẽ lại danh sách thẻ.</summary>
        internal static event Action? LevelLibraryChanged;

        /// <summary>
        /// Các trục cos cùng bộ với <paramref name="id"/> (gồm cả nó): cùng phương vẽ, cùng ±0.000, chồng theo X — tầm nới theo tỷ lệ ký hiệu của trục. Chỉ đọc.
        /// </summary>
        internal static List<(ObjectId Id, LevelAxis Axis)> SetOf(Transaction tr, Database db, ObjectId id, LevelAxis axis, double drawingScale)
        {
            List<(ObjectId Id, LevelAxis Axis, LevelLine Line)> lines = FrameLines(tr, db, axis.Angle);
            int index = lines.FindIndex(l => l.Id == id);
            if (index < 0)
            {
                return new List<(ObjectId, LevelAxis)> { (id, axis) };
            }

            double reach = LevelReachAt100 * axis.ScaleOr(drawingScale) / 100;
            return LevelSets.Members(lines.Select(l => l.Line).ToList(), index, reach).Select(i => (lines[i].Id, lines[i].Axis)).ToList();
        }

        /// <summary>Mọi trục cos cùng phương vẽ <paramref name="angle"/> → nét trong hệ phương vẽ (cos = cos ĐANG VẼ của nét, khớp cao Y). Chỉ đọc.</summary>
        private static List<(ObjectId Id, LevelAxis Axis, LevelLine Line)> FrameLines(Transaction tr, Database db, double angle)
        {
            var result = new List<(ObjectId, LevelAxis, LevelLine)>();
            foreach ((ObjectId id, LevelAxis axis) in LevelAxes.All(tr, db))
            {
                if (LevelSets.SameAngle(axis.Angle, angle) && tr.GetObject(id, OpenMode.ForRead) is Polyline line)
                {
                    result.Add((id, axis, LevelSets.Line(LevelAxes.LineOf(line), axis.Cos, angle)));
                }
            }

            return result;
        }

        /// <summary>Nét nháp trong hệ phương vẽ → toạ độ thật; trục Riêng, phương + tỷ lệ ký hiệu.</summary>
        private static LevelAxisDraft ToWorld(LevelAxisDraft draft, double angle, double scale)
        {
            draft.Axis.Angle = angle;
            draft.Axis.Scale = scale;
            draft.Axis.LevelId = string.Empty;
            draft.Line = new Segment2(LevelSets.FromFrame(draft.Line.Start, angle), LevelSets.FromFrame(draft.Line.End, angle));
            draft.MarkAt = LevelSets.FromFrame(draft.MarkAt, angle);
            draft.NameAt = LevelSets.FromFrame(draft.NameAt, angle);
            return draft;
        }

        /// <summary>Gõ cos cho nét không gần bộ trục cos nào: Enter = ±0.000; sai → hỏi lại; Esc → null.</summary>
        private static double? AskCos(Editor ed)
        {
            while (true)
            {
                PromptResult typed = ed.GetString(new PromptStringOptions("\nCos của nét (vd. +3.300) <±0.000>: ") { AllowSpaces = false });
                if (typed.Status != PromptStatus.OK)
                {
                    return null;
                }

                if (string.IsNullOrWhiteSpace(typed.StringResult))
                {
                    return 0;
                }

                if (ProjectRules.TryParseCos(typed.StringResult, out double cos))
                {
                    return cos;
                }

                ed.WriteMessage($"\nTP-Arch: \"{typed.StringResult}\" không phải cos (vd. +3.300, -0.450, 3300).");
            }
        }
    }
}
