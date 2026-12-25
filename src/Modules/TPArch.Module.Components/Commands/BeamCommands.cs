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
using TPArch.Cad.AutoCAD.Grids;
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
    /// Dầm (R3b, spec docs/specs/components/beams.md): vẽ dầm nối tiếp hút giao trục / tâm cột, dầm trên mọi nhịp trục trong khung,
    /// sửa nhanh, bảng kiểu dầm. Sau mọi thay đổi dầm / cột: trim lại mọi dầm (<see cref="BeamRenderer.RetrimAll"/>) trong cùng lệnh.
    /// </summary>
    public sealed partial class ComponentCommands
    {
        /// <summary>Vẽ dầm theo hình đang chọn Bằng · Cắt · Đứng (<see cref="ByView"/>).</summary>
        [CommandMethod(ComponentCommandNames.BeamDraw)]
        public void DrawBeams() => ByView(SolidKinds.Beam, DrawBeamsOnPlan);

        /// <summary>Mặt bằng: điểm đầu → điểm cuối → điểm kế (mỗi đoạn một dầm) tới Enter. L lệch tim, T mọi nhịp trong khung. Trả về hình vừa đổi bằng từ khóa C / D.</summary>
        private static string? DrawBeamsOnPlan()
        {
            string? view = null;
            Run("vẽ dầm", (doc, ed, settings) =>
            {
                ComponentsRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                Database db = doc.Database;
                BeamType current = ComponentsRuntime.BeamTypes?.Current ?? BeamRules.Defaults()[1];
                List<GridNode> nodes = db.Run(tr => SnapNodes(tr, db));
                List<(Vector2 Start, Vector2 End)> axes = db.Run(tr => BeamReader.All(tr, db).Select(b => (b.Beam.Start, b.Beam.End)).ToList());
                LevelSpan level = ComponentsRuntime.CurrentLevel();
                double textHeight = SettingsRules.TextHeight(ComponentsRuntime.Working(settings)); // tỷ lệ tầng đang vẽ (B6c2)
                double offset = 0;
                BeamJig? jig = null;
                BeamQuickPanelHost? panel = ComponentsRuntime.BeamPanel;
                int created = 0;
                int skipped = 0;

                IDisposable? closer = panel?.ShowPlace(current, offset, ComponentSelectionWatcher.LevelText(level), patch =>
                {
                    if (patch.TypeId != null && BeamRules.Find(ComponentsRuntime.BeamTypes?.Types, patch.TypeId) is BeamType chosen)
                    {
                        current = chosen;
                        jig?.SetType(chosen);
                    }

                    offset = patch.Offset ?? offset;
                    if (patch.FlipOffset)
                    {
                        offset = -offset;
                    }

                    if (patch.AlignFace)
                    {
                        offset = (offset < 0 ? -1 : 1) * current.Width / 2;
                    }

                    if (jig != null)
                    {
                        jig.Offset = offset;
                    }

                    panel?.RefreshPlace(current, offset);
                });
                try
                {
                    bool done = false;
                    while (!done)
                    {
                        var first = new PromptPointOptions("\nĐiểm đầu dầm (hút giao trục / tâm cột)") { AllowNone = true, AppendKeywordsToMessage = true };
                        first.Keywords.AddKey(BeamJig.KeywordGrid, "T", "Trục (mọi nhịp trong khung)");
                        DrawViewKeys.Add(first.Keywords, DrawViews.Plan);
                        PromptPointResult picked = ed.GetPoint(first);
                        view = picked.Status == PromptStatus.Keyword ? DrawViewKeys.ViewOf(picked.StringResult) : null;
                        if (view != null)
                        {
                            break;
                        }

                        if (picked.Status == PromptStatus.Keyword)
                        {
                            (int added, int busy) = PlaceSpans(ed, db, settings, axes, current, offset, level);
                            created += added;
                            skipped += busy;
                            continue;
                        }

                        if (picked.Status != PromptStatus.OK)
                        {
                            break;
                        }

                        Point3d wcs = picked.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                        GridNode? startNode = ColumnRules.Nearest(nodes, new Vector2(wcs.X, wcs.Y), 500);
                        Vector2 start = startNode?.Point ?? new Vector2(wcs.X, wcs.Y);
                        string startName = startNode?.Name ?? string.Empty;

                        bool arcNext = false;
                        while (true)
                        {
                            jig = new BeamJig(current, start, nodes, textHeight) { Offset = offset, ArcNext = arcNext };
                            PromptResult result = ed.Drag(jig);
                            if (result.Status == PromptStatus.Keyword)
                            {
                                if (string.Equals(result.StringResult, BeamJig.KeywordArc, StringComparison.OrdinalIgnoreCase))
                                {
                                    arcNext = !arcNext; // G5b: dầm cong — bấm điểm cuối rồi bấm điểm trên cung
                                }
                                else if (string.Equals(result.StringResult, BeamJig.KeywordOffset, StringComparison.OrdinalIgnoreCase))
                                {
                                    var ask = new PromptDoubleOptions("\nLệch tim (mm, dương = sang trái chiều vẽ; b/2 = bằng mặt)")
                                    {
                                        DefaultValue = offset,
                                        UseDefaultValue = true,
                                    };
                                    PromptDoubleResult value = ed.GetDouble(ask);
                                    if (value.Status == PromptStatus.OK)
                                    {
                                        offset = value.Value;
                                        panel?.RefreshPlace(current, offset);
                                    }
                                }
                                else
                                {
                                    (int added, int busy) = PlaceSpans(ed, db, settings, axes, current, offset, level);
                                    created += added;
                                    skipped += busy;
                                }

                                continue;
                            }

                            if (result.Status != PromptStatus.OK)
                            {
                                done = true;
                                break;
                            }

                            string endName = jig.Node?.Name ?? string.Empty;
                            if (jig.ArcNext && jig.End.DistanceTo(start) >= 10)
                            {
                                // Dầm cong: giữ điểm cuối, rê điểm trên cung. ESC → không tạo dầm này, vẽ tiếp từ điểm đầu cũ.
                                var through = new BeamJig(current, start, nodes, textHeight) { Offset = offset, FixedEnd = jig.End };
                                GridNode? endNode = jig.Node;
                                if (ed.Drag(through).Status != PromptStatus.OK)
                                {
                                    continue;
                                }

                                Beam? curved = through.Build(BeamRules.MarkBetween(startName, endName));
                                if (curved != null)
                                {
                                    BeamRules.ApplyLevel(curved, level.Id, level.Top);
                                    db.Run(tr =>
                                    {
                                        var renderer = new BeamRenderer(tr, db, settings);
                                        renderer.Create(curved);
                                        renderer.RetrimAll();
                                    });
                                    axes.Add((curved.Start, curved.End));
                                    created++;
                                }

                                start = through.End;
                                startName = endName;
                                startNode = endNode;
                                continue;
                            }

                            Beam? beam = jig.Build(BeamRules.MarkBetween(startName, endName));
                            if (beam is null)
                            {
                                continue;
                            }

                            BeamRules.AttachBetween(beam, startNode, jig.Node); // G2b: hai đầu là nút cùng trục → lưu trục + nút–nút

                            if (BeamRules.Exists(axes, beam.Start, beam.End))
                            {
                                ed.WriteMessage($"\nTP-Arch: đã có dầm trên đoạn {(beam.Mark.Length > 0 ? beam.Mark : "này")} — bỏ qua.");
                            }
                            else
                            {
                                BeamRules.ApplyLevel(beam, level.Id, level.Top);
                                db.Run(tr =>
                                {
                                    var renderer = new BeamRenderer(tr, db, settings);
                                    renderer.Create(beam);
                                    renderer.RetrimAll();
                                });
                                axes.Add((beam.Start, beam.End));
                                created++;
                            }

                            start = jig.End;
                            startName = endName;
                            startNode = jig.Node;
                        }
                    }
                }
                finally
                {
                    jig = null;
                    closer?.Dispose();
                }

                ReportBeams(ed, created, skipped);
            });
            return view;
        }

        /// <summary>Quét khung → dầm (kiểu đang chọn) trên MỌI nhịp trục trong khung; nhịp đã có dầm thì bỏ qua.</summary>
        [CommandMethod(ComponentCommandNames.BeamGrid)]
        public void BeamsAtGrid()
        {
            Run("đặt dầm theo lưới trục", (doc, ed, settings) =>
            {
                ComponentsRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                Database db = doc.Database;
                List<(Vector2 Start, Vector2 End)> axes = db.Run(tr => BeamReader.All(tr, db).Select(b => (b.Beam.Start, b.Beam.End)).ToList());
                if (!db.Run(tr => GridReader.All(tr, db).SelectMany(g => BeamRules.GridSpans(g.Grid)).Any()))
                {
                    // Không lưới → vẽ dầm tự do (bấm điểm), không bắt tạo lưới trước (ADR-0025).
                    ed.WriteMessage("\nTP-Arch: chưa có lưới trục — vẽ dầm tự do.");
                    ByView(SolidKinds.Beam, DrawBeamsOnPlan, fromPlan: true);
                    return;
                }

                BeamType type = ComponentsRuntime.BeamTypes?.Current ?? BeamRules.Defaults()[1];
                (int created, int skipped) = PlaceSpans(ed, db, settings, axes, type, 0, ComponentsRuntime.CurrentLevel());
                ReportBeams(ed, created, skipped);
            });
        }

        /// <summary>Áp thay đổi từ mini panel dầm cho mọi dầm đang chọn, rồi trim lại (một bước UNDO).</summary>
        [CommandMethod(ComponentCommandNames.BeamQuickEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void BeamQuickEdit()
        {
            Run("sửa dầm", (doc, ed, settings) =>
            {
                BeamQuickPatch? patch = ComponentsRuntime.PendingBeamPatch;
                ComponentsRuntime.PendingBeamPatch = null;
                BeamQuickPanelHost? panel = ComponentsRuntime.BeamPanel;
                if (patch is null || panel is null || !panel.IsEditing || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                IReadOnlyList<BeamType> types = ComponentsRuntime.BeamTypes?.Types ?? (IReadOnlyList<BeamType>)Array.Empty<BeamType>();
                Database db = doc.Database;
                var levels = new Dictionary<string, LevelSpan?>(StringComparer.Ordinal);
                int count = 0;
                db.Run(tr =>
                {
                    var renderer = new BeamRenderer(tr, db, settings);
                    var changed = new Dictionary<long, Beam>();
                    foreach (long handle in panel.EditingHandles)
                    {
                        if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || !(BeamReader.TryRead(tr, id) is BeamItem item))
                        {
                            continue;
                        }

                        if (patch.Delete)
                        {
                            renderer.Erase((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true));
                        }
                        else
                        {
                            patch.ApplyTo(item.Beam, types, BeamLevel(item.Beam, levels));
                            changed[handle] = item.Beam;
                        }

                        count++;
                    }

                    renderer.RetrimAll(changed);
                });

                if (patch.Delete)
                {
                    panel.Hide();
                    ed.WriteMessage($"\nTP-Arch: đã xóa {count} dầm.");
                }
            });
        }

        /// <summary>Bảng kiểu dầm: lưu → mọi dầm thuộc kiểu vừa sửa vẽ lại + trim lại (một bước UNDO).</summary>
        [CommandMethod(ComponentCommandNames.BeamTypes)]
        public void BeamTypes()
        {
            try
            {
                BeamTypesBody();
            }
            finally
            {
                TPArch.Cad.AutoCAD.CommandResume.Run(ComponentCommandNames.BeamTypes); // V3: bảng mở từ ⚙ của mini panel lúc vẽ → đóng bảng là vẽ tiếp
            }
        }

        private void BeamTypesBody()
        {
            Run("thiết lập kiểu dầm", (doc, ed, settings) =>
            {
                BeamTypeStore? store = ComponentsRuntime.BeamTypes;
                Database db = doc.Database;
                List<BeamType> types = new List<BeamType>();
                var usage = new Dictionary<string, int>(StringComparer.Ordinal);
                db.Run(tr =>
                {
                    types = BeamTypeStore.Read(tr, db, out _);
                    foreach (BeamItem item in BeamReader.All(tr, db))
                    {
                        string id = item.Beam.TypeId;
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

                var viewModel = new BeamTypesDialogViewModel(types, usage, select);
                var dialog = new BeamTypesDialog(viewModel);
                if (AcApp.ShowModalWindow(dialog) != true || dialog.Result is null)
                {
                    return;
                }

                List<BeamType> result = dialog.Result;
                var before = types.ToDictionary(t => t.Id, t => JsonCodec.Serialize(t), StringComparer.Ordinal);
                var changedTypes = new HashSet<string>(
                    result.Where(t => !before.TryGetValue(t.Id, out string? json) || !string.Equals(json, JsonCodec.Serialize(t), StringComparison.Ordinal))
                        .Select(t => t.Id),
                    StringComparer.Ordinal);

                int updated = 0;
                db.Run(tr =>
                {
                    BeamTypeStore.Write(tr, db, result);
                    if (changedTypes.Count == 0)
                    {
                        return;
                    }

                    var changed = new Dictionary<long, Beam>();
                    foreach (BeamItem item in BeamReader.All(tr, db))
                    {
                        BeamType? type = BeamRules.Find(result, item.Beam.TypeId);
                        if (type != null && changedTypes.Contains(type.Id) && BeamRules.ApplyTo(type, item.Beam))
                        {
                            changed[item.Handle] = item.Beam;
                            updated++;
                        }
                    }

                    if (changed.Count > 0)
                    {
                        new BeamRenderer(tr, db, settings).RetrimAll(changed);
                    }
                });

                if (store != null && BeamRules.Find(result, viewModel.SelectedId) != null)
                {
                    store.CurrentId = viewModel.SelectedId;
                }

                ed.WriteMessage($"\nTP-Arch: đã lưu {result.Count} kiểu dầm" + (updated > 0 ? $", vẽ lại {updated} dầm theo kiểu mới." : "."));
            });
        }

        /// <summary>Hỏi khung → dầm trên mọi nhịp trục trong khung (bỏ nhịp đã có dầm), rồi trim lại. Trả về (số dầm, số nhịp bỏ qua).</summary>
        private static (int Created, int Skipped) PlaceSpans(Editor ed, Database db, ProjectSettings settings, List<(Vector2 Start, Vector2 End)> axes,
            BeamType type, double offset, LevelSpan level)
        {
            List<GridSpan> spans = db.Run(tr => GridReader.All(tr, db).SelectMany(g => BeamRules.GridSpans(g.Grid)).ToList());
            if (spans.Count == 0)
            {
                ed.WriteMessage("\nTP-Arch: chưa có lưới trục — bấm hai đầu để vẽ dầm.");
                return (0, 0);
            }

            PromptPointResult first = ed.GetPoint("\nGóc thứ nhất của khung chứa các nhịp cần đặt dầm: ");
            if (first.Status != PromptStatus.OK)
            {
                return (0, 0);
            }

            PromptPointResult second = ed.GetCorner(new PromptCornerOptions("\nGóc đối diện: ", first.Value));
            if (second.Status != PromptStatus.OK)
            {
                return (0, 0);
            }

            Matrix3d ucs = ed.CurrentUserCoordinateSystem;
            Point3d a = first.Value.TransformBy(ucs);
            Point3d b = second.Value.TransformBy(ucs);
            var beams = new List<Beam>();
            int skipped = 0;
            foreach (GridSpan span in BeamRules.InWindow(spans, new Vector2(a.X, a.Y), new Vector2(b.X, b.Y)))
            {
                if (BeamRules.Exists(axes, span.Start, span.End))
                {
                    skipped++;
                    continue;
                }

                Beam beam = BeamRules.Create(type, span.Start, span.End, offset, span.Name, span.Bulge); // nhịp cung → dầm cong (G5b)
                BeamRules.Attach(beam, span); // G2b: lưu trục + nút đầu / cuối của nhịp
                BeamRules.ApplyLevel(beam, level.Id, level.Top);
                beams.Add(beam);
                axes.Add((span.Start, span.End));
            }

            if (beams.Count > 0)
            {
                db.Run(tr =>
                {
                    var renderer = new BeamRenderer(tr, db, settings);
                    foreach (Beam beam in beams)
                    {
                        renderer.Create(beam);
                    }

                    renderer.RetrimAll();
                });
            }
            else if (skipped == 0)
            {
                ed.WriteMessage("\nTP-Arch: khung không chứa trọn nhịp trục nào (cần cả hai giao trục của nhịp nằm trong khung).");
            }

            return (beams.Count, skipped);
        }

        /// <summary>Điểm hút khi vẽ dầm: mọi giao trục + tâm mọi cột (bỏ điểm trùng).</summary>
        private static List<GridNode> SnapNodes(Transaction tr, Database db)
        {
            List<GridNode> nodes = AllNodes(tr, db);
            foreach (ColumnItem column in ColumnReader.All(tr, db))
            {
                Vector2 c = column.Column.Center;
                if (nodes.All(n => n.Point.DistanceTo(c) > ColumnRules.SamePlace))
                {
                    nodes.Add(new GridNode(c, column.Column.Mark, column.Column.Rotation));
                }
            }

            return nodes;
        }

        /// <summary>Trim lại mọi dầm (sau khi cột đổi). Không có dầm → không làm gì.</summary>
        private static void RetrimBeams(Database db, ProjectSettings settings) =>
            db.Run(tr => new BeamRenderer(tr, db, settings).RetrimAll());

        private static LevelSpan? BeamLevel(Beam beam, Dictionary<string, LevelSpan?> cache) =>
            beam.LevelId.Length == 0 ? ComponentsRuntime.CurrentLevel() : ComponentsRuntime.LevelById(beam.LevelId, cache);

        private static void ReportBeams(Editor ed, int created, int skipped)
        {
            if (created > 0 || skipped > 0)
            {
                ed.WriteMessage($"\nTP-Arch: đã đặt {created} dầm"
                    + (skipped > 0 ? $", bỏ qua {skipped} đoạn đã có dầm." : ".")
                    + " Chỗ giao dầm / cột tự trim. Bấm chọn dầm → bảng nhỏ để đổi kiểu / lệch / dài / xóa.");
            }
        }
    }
}
