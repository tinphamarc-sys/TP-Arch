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
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Core.Components;
using TPArch.Core.Geometry;
using TPArch.Core.Grids;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Components.Services;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using Column = TPArch.Core.Components.Column;

[assembly: CommandClass(typeof(TPArch.Module.Components.Commands.ComponentCommands))]

namespace TPArch.Module.Components.Commands
{
    /// <summary>
    /// Cột (R3a, spec docs/specs/components/columns.md): đặt cột hút giao trục, cột tại mọi giao trục trong khung, sửa nhanh từ mini panel,
    /// vẽ lại theo kiểu + tầng. Mỗi lệnh = một bước UNDO.
    /// </summary>
    public sealed partial class ComponentCommands
    {
        /// <summary>Đặt cột theo hình đang chọn Bằng · Cắt · Đứng (<see cref="ByView"/>).</summary>
        [CommandMethod(ComponentCommandNames.ColumnPlace)]
        public void PlaceColumns() => ByView(SolidKinds.Column, PlaceColumnsOnPlan);

        /// <summary>Mặt bằng: rê cột theo con trỏ (hút giao trục) → bấm đặt, lặp tới Enter. X xoay 90°, T = mọi giao trục trong khung. Trả về hình vừa đổi bằng từ khóa C / D.</summary>
        private static string? PlaceColumnsOnPlan()
        {
            string? view = null;
            Run("đặt cột", (doc, ed, settings) =>
            {
                ComponentsRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                Database db = doc.Database;
                ColumnType current = ComponentsRuntime.ColumnTypes?.Current ?? ColumnRules.Defaults()[0];
                List<GridNode> nodes = db.Run(tr => AllNodes(tr, db));
                List<Vector2> centers = db.Run(tr => ColumnReader.All(tr, db).Select(c => c.Column.Center).ToList());
                LevelSpan level = ComponentsRuntime.CurrentLevel();
                if (nodes.Count == 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa có lưới trục — cột đặt tự do.");
                }

                var jig = new ColumnJig(current, nodes, SettingsRules.TextHeight(ComponentsRuntime.Working(settings)), Point3d.Origin); // tỷ lệ tầng đang vẽ (B6c2)
                ColumnQuickPanelHost? panel = ComponentsRuntime.ColumnPanel;
                var warnings = new List<string>();
                int placed = 0;
                int skipped = 0;

                void Rotate()
                {
                    jig.ExtraRotation = ColumnRules.NormalizeAngle(jig.ExtraRotation + (Math.PI / 2));
                    panel?.RefreshPlace(current, jig.Rotation);
                }

                IDisposable? closer = panel?.ShowPlace(current, jig.Rotation, ComponentSelectionWatcher.LevelText(level), type =>
                {
                    current = type;
                    jig.SetType(type);
                    panel?.RefreshPlace(type, jig.Rotation);
                }, Rotate);
                try
                {
                    while (true)
                    {
                        PromptResult result = ed.Drag(jig);
                        view = result.Status == PromptStatus.Keyword ? DrawViewKeys.ViewOf(result.StringResult) : null;
                        if (view != null)
                        {
                            break;
                        }

                        if (result.Status == PromptStatus.Keyword)
                        {
                            if (string.Equals(result.StringResult, ColumnJig.KeywordRotate, StringComparison.OrdinalIgnoreCase))
                            {
                                Rotate();
                            }
                            else if (string.Equals(result.StringResult, ColumnJig.KeywordGrid, StringComparison.OrdinalIgnoreCase))
                            {
                                (int added, int busy) = PlaceInWindow(ed, db, settings, nodes, centers, current, jig.ExtraRotation, level, warnings);
                                placed += added;
                                skipped += busy;
                            }

                            continue;
                        }

                        if (result.Status != PromptStatus.OK)
                        {
                            break;
                        }

                        Column column = jig.Build();
                        if (ColumnRules.Occupied(centers, column.Center))
                        {
                            ed.WriteMessage($"\nTP-Arch: đã có cột tại {(column.Mark.Length > 0 ? column.Mark : "điểm này")} — bỏ qua.");
                            continue;
                        }

                        ColumnRules.ApplyLevel(column, level.Id, level.Bottom, level.Top);
                        db.Run(tr =>
                        {
                            var renderer = new ColumnRenderer(tr, db, settings);
                            renderer.Create(column);
                            warnings.AddRange(renderer.Warnings);
                        });
                        centers.Add(column.Center);
                        placed++;
                    }
                }
                finally
                {
                    closer?.Dispose();
                }

                if (placed > 0)
                {
                    RetrimBeams(db, settings); // dầm đi qua cột mới: cắt nét trong cột
                }

                Report(ed, placed, skipped, warnings);
            });
            return view;
        }

        /// <summary>Quét khung → cột (kiểu đang chọn) tại MỌI giao trục trong khung; giao trục đã có cột thì bỏ qua.</summary>
        [CommandMethod(ComponentCommandNames.ColumnGrid)]
        public void ColumnsAtGrid()
        {
            Run("đặt cột theo lưới trục", (doc, ed, settings) =>
            {
                ComponentsRuntime.Host?.GetService<TPArch.Core.Abstractions.IGroupBlockEditor>()?.OpenWorkingLevel(); // tầng đang vẽ đã đóng block → tự mở để sửa (ADR-0022 B3)
                Database db = doc.Database;
                List<GridNode> nodes = db.Run(tr => AllNodes(tr, db));
                if (nodes.Count == 0)
                {
                    // Không lưới → đặt cột tự do theo con trỏ, không bắt tạo lưới trước (ADR-0025).
                    ed.WriteMessage("\nTP-Arch: chưa có lưới trục — đặt cột tự do.");
                    ByView(SolidKinds.Column, PlaceColumnsOnPlan, fromPlan: true);
                    return;
                }

                List<Vector2> centers = db.Run(tr => ColumnReader.All(tr, db).Select(c => c.Column.Center).ToList());
                ColumnType type = ComponentsRuntime.ColumnTypes?.Current ?? ColumnRules.Defaults()[0];
                var warnings = new List<string>();
                (int placed, int skipped) = PlaceInWindow(ed, db, settings, nodes, centers, type, 0, ComponentsRuntime.CurrentLevel(), warnings);
                if (placed > 0)
                {
                    RetrimBeams(db, settings); // dầm đi qua cột mới: cắt nét trong cột
                }

                Report(ed, placed, skipped, warnings);
            });
        }

        /// <summary>Áp thay đổi từ mini panel cột cho mọi cột đang chọn (một bước UNDO).</summary>
        [CommandMethod(ComponentCommandNames.ColumnQuickEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void QuickEdit()
        {
            Run("sửa cột", (doc, ed, settings) =>
            {
                ColumnQuickPatch? patch = ComponentsRuntime.PendingColumnPatch;
                ComponentsRuntime.PendingColumnPatch = null;
                ColumnQuickPanelHost? panel = ComponentsRuntime.ColumnPanel;
                if (patch is null || panel is null || !panel.IsEditing || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                IReadOnlyList<ColumnType> types = ComponentsRuntime.ColumnTypes?.Types ?? (IReadOnlyList<ColumnType>)Array.Empty<ColumnType>();
                Database db = doc.Database;
                var warnings = new List<string>();
                var levels = new Dictionary<string, LevelSpan?>(StringComparer.Ordinal);
                int count = 0;
                db.Run(tr =>
                {
                    var renderer = new ColumnRenderer(tr, db, settings);
                    foreach (long handle in panel.EditingHandles)
                    {
                        if (!db.TryGetObjectId(new Handle(handle), out ObjectId id) || !(ColumnReader.TryRead(tr, id) is ColumnItem item))
                        {
                            continue;
                        }

                        var reference = (BlockReference)tr.GetObject(id, OpenMode.ForRead);
                        if (patch.Delete)
                        {
                            renderer.Erase(reference);
                        }
                        else
                        {
                            patch.ApplyTo(item.Column, types, LevelOf(item.Column, levels));
                            renderer.Update(reference, item.Column);
                        }

                        count++;
                    }

                    warnings.AddRange(renderer.Warnings);
                    if (count > 0)
                    {
                        new BeamRenderer(tr, db, settings).RetrimAll();
                    }
                });

                if (patch.Delete)
                {
                    panel.Hide();
                    ed.WriteMessage($"\nTP-Arch: đã xóa {count} cột.");
                }

                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>Vẽ lại mọi cột + dầm theo kiểu + cao độ tầng hiện tại của khung công trình, trim lại dầm (nút ⟳).</summary>
        [CommandMethod(ComponentCommandNames.Regen)]
        public void Regen()
        {
            Run("vẽ lại cấu kiện", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                var warnings = new List<string>();
                var levels = new Dictionary<string, LevelSpan?>(StringComparer.Ordinal);
                int count = 0;
                int beams = 0;
                int slabs = 0;
                bool newTypes = false;
                db.Run(tr =>
                {
                    List<ColumnType> types = ColumnTypeStore.Read(tr, db, out _);
                    var renderer = new ColumnRenderer(tr, db, settings);
                    foreach (ColumnItem item in ColumnReader.All(tr, db))
                    {
                        if (ColumnRules.Find(types, item.Column.TypeId) is ColumnType type)
                        {
                            ColumnRules.ApplyTo(type, item.Column);
                        }

                        if (LevelOf(item.Column, levels) is LevelSpan level)
                        {
                            ColumnRules.ApplyLevel(item.Column, level.Id, level.Bottom, level.Top);
                        }

                        renderer.Update((BlockReference)tr.GetObject(item.Id, OpenMode.ForRead), item.Column);
                        count++;
                    }

                    warnings.AddRange(renderer.Warnings);
                    newTypes = renderer.TypesChanged;

                    // Dầm: áp kiểu + đỉnh theo tầng, rồi trim lại theo cột / dầm mới.
                    List<BeamType> beamTypes = BeamTypeStore.Read(tr, db, out _);
                    var changed = new Dictionary<long, Beam>();
                    foreach (BeamItem item in BeamReader.All(tr, db))
                    {
                        if (BeamRules.Find(beamTypes, item.Beam.TypeId) is BeamType beamType)
                        {
                            BeamRules.ApplyTo(beamType, item.Beam);
                        }

                        if (BeamLevel(item.Beam, levels) is LevelSpan level)
                        {
                            BeamRules.ApplyLevel(item.Beam, level.Id, level.Top);
                        }

                        changed[item.Handle] = item.Beam;
                    }

                    beams = new BeamRenderer(tr, db, settings).RetrimAll(changed);
                    slabs = RegenSlabs(tr, db, settings, levels);
                });

                if (newTypes)
                {
                    ComponentsRuntime.ColumnTypes?.Refresh();
                }

                if (count + beams + slabs > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã vẽ lại {count} cột, {beams} dầm, {slabs} sàn theo kiểu + cao độ tầng.");
                    TPArch.UI.Feedback.Toasts.Success($"Đã vẽ lại {count} cột, {beams} dầm, {slabs} sàn", "refresh");
                }

                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>Hỏi khung (hai góc) → đặt cột tại giao trục trong khung. Trả về (số cột đặt, số giao trục đã có cột).</summary>
        private static (int Placed, int Skipped) PlaceInWindow(Editor ed, Database db, ProjectSettings settings, IReadOnlyList<GridNode> nodes,
            List<Vector2> centers, ColumnType type, double extraRotation, LevelSpan level, List<string> warnings)
        {
            if (nodes.Count == 0)
            {
                ed.WriteMessage("\nTP-Arch: chưa có lưới trục có cả trục dọc và trục ngang.");
                return (0, 0);
            }

            PromptPointResult first = ed.GetPoint("\nGóc thứ nhất của khung chứa các giao trục cần đặt cột: ");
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
            List<GridNode> inside = ColumnRules.InWindow(nodes, new Vector2(a.X, a.Y), new Vector2(b.X, b.Y));
            var columns = new List<Column>();
            int skipped = 0;
            foreach (GridNode node in inside)
            {
                if (ColumnRules.Occupied(centers, node.Point))
                {
                    skipped++;
                    continue;
                }

                Column column = ColumnRules.Create(type, node.Point, node.Angle + extraRotation, node.Name);
                ColumnRules.Attach(column, node); // G2b: lưu nút + độ lệch (0) + góc lệch
                ColumnRules.ApplyLevel(column, level.Id, level.Bottom, level.Top);
                columns.Add(column);
                centers.Add(column.Center);
            }

            if (columns.Count > 0)
            {
                db.Run(tr =>
                {
                    var renderer = new ColumnRenderer(tr, db, settings);
                    foreach (Column column in columns)
                    {
                        renderer.Create(column);
                    }

                    warnings.AddRange(renderer.Warnings);
                });
            }

            if (inside.Count == 0)
            {
                ed.WriteMessage("\nTP-Arch: khung không chứa giao trục nào.");
            }

            return (columns.Count, skipped);
        }

        /// <summary>Mọi giao trục của mọi lưới trong không gian hiện tại (bỏ điểm trùng của hai lưới chồng nhau).</summary>
        private static List<GridNode> AllNodes(Transaction tr, Database db)
        {
            var nodes = new List<GridNode>();
            foreach (var entry in GridReader.All(tr, db))
            {
                foreach (GridNode node in ColumnRules.GridNodes(entry.Grid))
                {
                    if (nodes.All(n => n.Point.DistanceTo(node.Point) > ColumnRules.SamePlace))
                    {
                        nodes.Add(node);
                    }
                }
            }

            return nodes;
        }

        /// <summary>Tầng của cột (theo id); cột cũ chưa có tầng → tầng đang vẽ; tầng đã xóa → null (giữ cao độ cũ).</summary>
        private static LevelSpan? LevelOf(Column column, Dictionary<string, LevelSpan?> cache) =>
            column.LevelId.Length == 0 ? ComponentsRuntime.CurrentLevel() : ComponentsRuntime.LevelById(column.LevelId, cache);

        private static void Report(Editor ed, int placed, int skipped, IEnumerable<string> warnings)
        {
            if (placed > 0 || skipped > 0)
            {
                ed.WriteMessage($"\nTP-Arch: đã đặt {placed} cột"
                    + (skipped > 0 ? $", bỏ qua {skipped} giao trục đã có cột." : ".")
                    + " Bấm chọn cột → bảng nhỏ để đổi kiểu / xoay / xóa.");
            }

            PrintWarnings(ed, warnings);
        }

        private static void PrintWarnings(Editor ed, IEnumerable<string> warnings)
        {
            List<string> list = warnings.Distinct().ToList();
            foreach (string warning in list.Take(10))
            {
                ed.WriteMessage("\n  ! " + warning);
            }

            if (list.Count > 0)
            {
                TPArch.UI.Feedback.Toasts.Warning(list.Count == 1 ? list[0] : list.Count + " cảnh báo — xem dòng lệnh");
            }
        }

        /// <param name="updateSchedules">Sau khi chạy xong: vẽ lại bảng thống kê cấu kiện (nếu có) trong cùng lệnh — một bước UNDO.</param>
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
                EditSync.KeepFollowUp(doc);
                ProjectSettings settings = ComponentsRuntime.CurrentSettings();
                body(doc, ed, settings);
                if (updateSchedules)
                {
                    Database db = doc.Database;
                    db.Run(tr => ComponentScheduleRenderer.UpdateAll(tr, db));
                }
            }
            catch (ArgumentException ex)
            {
                ed.WriteMessage($"\nTP-Arch: chưa {action} được — {ex.Message}");
                TPArch.UI.Feedback.Toasts.Warning($"Chưa {action} được — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                ComponentsRuntime.Logger?.Error($"Lỗi khi {action}.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi {action} — {ex.Message} (chi tiết trong file log).");
                TPArch.UI.Feedback.Toasts.Error($"Lỗi khi {action} — gõ TPA_DIAG, gửi file log");
            }
        }
    }
}
