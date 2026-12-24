using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using ColumnType = TPArch.Core.Components.ColumnType;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Persistence;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Components.Services;
using TPArch.Module.Components.ViewModels;
using TPArch.Module.Components.Views;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Column = TPArch.Core.Components.Column;

namespace TPArch.Module.Components.Commands
{
    /// <summary>
    /// Sàn (R3c, spec docs/specs/components/slabs.md): bấm trong vùng tường kín → sàn theo tim tường / trục dầm cùng tầng; P = chọn polyline
    /// kín; sửa nhanh; bảng kiểu sàn. Mỗi lệnh một bước UNDO.
    /// </summary>
    public sealed partial class ComponentCommands
    {
        private const string KeywordPolyline = "Pline";

        /// <summary>Vẽ sàn theo hình đang chọn Bằng · Cắt · Đứng (<see cref="ByView"/>).</summary>
        [CommandMethod(ComponentCommandNames.SlabPick)]
        public void PickSlabs() => ByView(SolidKinds.Slab, PickSlabsOnPlan);

        /// <summary>Mặt bằng: bấm trong vùng tường kín → sàn; P chọn polyline kín. Trả về hình vừa đổi bằng từ khóa C / D.</summary>
        private static string? PickSlabsOnPlan()
        {
            string? view = null;
            Run("tạo sàn", (doc, ed, settings) =>
            {
                ComponentsRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                Database db = doc.Database;
                SlabType current = ComponentsRuntime.SlabTypes?.Current ?? SlabRules.Defaults()[1];
                LevelSpan level = ComponentsRuntime.CurrentLevel();
                (List<Segment2> lines, double extend) = db.Run(tr => SlabRenderer.BoundaryLines(tr, db, level.Id));
                List<Slab> existing = db.Run(tr => SlabReader.All(tr, db).Select(s => s.Slab).ToList());
                SlabQuickPanelHost? panel = ComponentsRuntime.SlabPanel;
                int created = 0;

                IDisposable? closer = panel?.ShowPlace(current, ComponentSelectionWatcher.LevelText(level), type => current = type);
                try
                {
                    while (true)
                    {
                        var options = new PromptPointOptions("\nBấm vào trong vùng tường kín (Enter xong)") { AllowNone = true, AppendKeywordsToMessage = true };
                        options.Keywords.AddKey(KeywordPolyline, "P", "Polyline kín");
                        DrawViewKeys.Add(options.Keywords, DrawViews.Plan);
                        PromptPointResult picked = ed.GetPoint(options);
                        view = picked.Status == PromptStatus.Keyword ? DrawViewKeys.ViewOf(picked.StringResult) : null;
                        if (view != null)
                        {
                            break;
                        }

                        if (picked.Status == PromptStatus.Keyword)
                        {
                            created += SlabsFromPolylines(ed, db, settings, current, level, existing);
                            continue;
                        }

                        if (picked.Status != PromptStatus.OK)
                        {
                            break;
                        }

                        Point3d wcs = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                        var point = new Vector2(wcs.X, wcs.Y);
                        Slab? covering = existing.FirstOrDefault(s => s.LevelId == level.Id && SlabRules.Covers(s, point));
                        if (covering != null)
                        {
                            ed.WriteMessage($"\nTP-Arch: chỗ này đã có sàn {covering.Mark} — bấm chọn sàn đó để sửa.");
                            continue;
                        }

                        List<Vector2>? region = RegionFinder.Find(lines, point, RegionFinder.DefaultGap, extend);
                        if (region is null)
                        {
                            ed.WriteMessage("\nTP-Arch: không thấy vùng kín quanh điểm này — tường / dầm cùng tầng chưa khép kín (hoặc gõ P để chọn polyline kín).");
                            continue;
                        }

                        Slab slab = SlabRules.Create(current, region, point, SlabRules.NextMark(existing.Select(s => s.Mark)));
                        SlabRules.ApplyLevel(slab, level.Id, level.Top);
                        db.Run(tr => new SlabRenderer(tr, db, settings, SlabTypesOf(tr, db)).Create(slab));
                        existing.Add(slab);
                        created++;
                        ed.WriteMessage($"\nTP-Arch: sàn {slab.Mark} — {SlabRules.Area(slab):0.##} m².");
                    }
                }
                finally
                {
                    closer?.Dispose();
                }

                if (created > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã tạo {created} sàn. Bấm chọn sàn → bảng nhỏ để đổi kiểu / cos / xóa.");
                }
            });
            return view;
        }

        [CommandMethod(ComponentCommandNames.SlabQuickEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void SlabQuickEdit()
        {
            Run("sửa sàn", (doc, ed, settings) =>
            {
                SlabQuickPatch? patch = ComponentsRuntime.PendingSlabPatch;
                ComponentsRuntime.PendingSlabPatch = null;
                SlabQuickPanelHost? panel = ComponentsRuntime.SlabPanel;
                if (patch is null || panel is null || !panel.IsEditing || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                Database db = doc.Database;
                var levels = new Dictionary<string, LevelSpan?>(StringComparer.Ordinal);
                int count = 0;
                db.Run(tr =>
                {
                    List<SlabType> types = SlabTypesOf(tr, db);
                    var renderer = new SlabRenderer(tr, db, settings, types);
                    foreach (long handle in panel.EditingHandles)
                    {
                        if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || !(SlabReader.TryRead(tr, id) is SlabItem item))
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
                            patch.ApplyTo(item.Slab, types, SlabLevel(item.Slab, levels));
                            renderer.Update(reference, item.Slab);
                        }

                        count++;
                    }
                });

                if (patch.Delete)
                {
                    panel.Hide();
                    ed.WriteMessage($"\nTP-Arch: đã xóa {count} sàn.");
                }
            });
        }

        [CommandMethod(ComponentCommandNames.SlabTypes)]
        public void SlabTypes()
        {
            try
            {
                SlabTypesBody();
            }
            finally
            {
                TPArch.Cad.AutoCAD.CommandResume.Run(ComponentCommandNames.SlabTypes); // V3: bảng mở từ ⚙ của mini panel lúc vẽ → đóng bảng là vẽ tiếp
            }
        }

        private void SlabTypesBody()
        {
            Run("thiết lập kiểu sàn", (doc, ed, settings) =>
            {
                SlabTypeStore? store = ComponentsRuntime.SlabTypes;
                Database db = doc.Database;
                List<SlabType> types = new List<SlabType>();
                var usage = new Dictionary<string, int>(StringComparer.Ordinal);
                db.Run(tr =>
                {
                    types = SlabTypeStore.Read(tr, db, out _);
                    foreach (SlabItem item in SlabReader.All(tr, db))
                    {
                        string id = item.Slab.TypeId;
                        if (id.Length > 0)
                        {
                            usage[id] = usage.TryGetValue(id, out int n) ? n + 1 : 1;
                        }
                    }
                });

                string select = string.Empty;
                if (store != null)
                {
                    select = store.PendingSelect.Length > 0 ? store.PendingSelect : store.CurrentId;
                    store.PendingSelect = string.Empty;
                }

                var viewModel = new SlabTypesDialogViewModel(types, usage, select);
                var dialog = new SlabTypesDialog(viewModel);
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                List<SlabType> result = dialog.Result;
                int updated = 0;
                db.Run(tr =>
                {
                    SlabTypeStore.Write(tr, db, result);
                    var renderer = new SlabRenderer(tr, db, settings, result);
                    foreach (SlabItem item in SlabReader.All(tr, db))
                    {
                        // Vẽ lại mọi sàn có kiểu (mã trên nhãn có thể đổi dù bề dày không đổi).
                        if (SlabRules.Find(result, item.Slab.TypeId) is SlabType type)
                        {
                            SlabRules.ApplyTo(type, item.Slab);
                            renderer.Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Slab);
                            updated++;
                        }
                    }
                });

                if (store != null && SlabRules.Find(result, viewModel.SelectedId) != null)
                {
                    store.CurrentId = viewModel.SelectedId;
                }

                ed.WriteMessage($"\nTP-Arch: đã lưu {result.Count} kiểu sàn" + (updated > 0 ? $", vẽ lại {updated} sàn." : "."));
            });
        }

        /// <summary>Chọn polyline kín → mỗi polyline một sàn (bỏ cung, lấy đỉnh). Polyline giữ nguyên.</summary>
        private static int SlabsFromPolylines(Editor ed, Database db, ProjectSettings settings, SlabType type, LevelSpan level, List<Slab> existing)
        {
            var options = new PromptSelectionOptions { MessageForAdding = "\nChọn polyline kín làm biên sàn: " };
            var filter = new SelectionFilter(new[] { new TypedValue((int)DxfCode.Start, "LWPOLYLINE") });
            PromptSelectionResult selection = ed.GetSelection(options, filter);
            if (selection.Status != PromptStatus.OK)
            {
                return 0;
            }

            int created = 0;
            int skipped = 0;
            db.Run(tr =>
            {
                var renderer = new SlabRenderer(tr, db, settings, SlabTypesOf(tr, db));
                foreach (ObjectId id in selection.Value.GetObjectIds())
                {
                    var polyline = (Polyline)tr.GetObject(id, OpenMode.ForRead);
                    var points = Enumerable.Range(0, polyline.NumberOfVertices)
                        .Select(i => polyline.GetPoint3dAt(i)).Select(p => new Vector2(p.X, p.Y)).ToList();
                    bool closed = polyline.Closed || (points.Count > 2 && points[0].DistanceTo(points[points.Count - 1]) < 1);
                    if (!closed || points.Count < 3 || Math.Abs(Polyline2.SignedArea(points)) < 1)
                    {
                        skipped++;
                        continue;
                    }

                    Slab slab = SlabRules.Create(type, points, SlabRules.Centroid(points), SlabRules.NextMark(existing.Select(s => s.Mark)));
                    SlabRules.ApplyLevel(slab, level.Id, level.Top);
                    renderer.Create(slab);
                    existing.Add(slab);
                    created++;
                }
            });

            if (skipped > 0)
            {
                ed.WriteMessage($"\nTP-Arch: bỏ qua {skipped} polyline hở / không có diện tích.");
            }

            return created;
        }

        /// <summary>Vẽ lại mọi sàn theo kiểu + cos tầng (gọi trong TPA_COMPONENT_REGEN). Trả về số sàn.</summary>
        private static int RegenSlabs(Transaction tr, Database db, ProjectSettings settings, Dictionary<string, LevelSpan?> levels)
        {
            List<SlabType> types = SlabTypesOf(tr, db);
            var renderer = new SlabRenderer(tr, db, settings, types);
            int count = 0;
            foreach (SlabItem item in SlabReader.All(tr, db))
            {
                if (SlabRules.Find(types, item.Slab.TypeId) is SlabType type)
                {
                    SlabRules.ApplyTo(type, item.Slab);
                }

                if (SlabLevel(item.Slab, levels) is LevelSpan level)
                {
                    SlabRules.ApplyLevel(item.Slab, level.Id, level.Top);
                }

                renderer.Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Slab);
                count++;
            }

            return count;
        }

        private static List<SlabType> SlabTypesOf(Transaction tr, Database db) => SlabTypeStore.Read(tr, db, out _);

        private static LevelSpan? SlabLevel(Slab slab, Dictionary<string, LevelSpan?> cache) =>
            slab.LevelId.Length == 0 ? ComponentsRuntime.CurrentLevel() : ComponentsRuntime.LevelById(slab.LevelId, cache);
    }
}
