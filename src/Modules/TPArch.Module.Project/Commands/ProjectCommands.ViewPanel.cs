using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.UI.Feedback;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Commands
{
    /// <summary>Lệnh của bảng nhỏ "Khung nhìn" (spec docs/specs/project/view-panel.md): sửa, xóa, đến nửa kia, vẽ nửa còn thiếu.</summary>
    public sealed partial class ProjectCommands
    {
        /// <summary>
        /// TPA_VIEW_EDIT: áp mọi ô vừa đổi trên bảng cho các hình đang chọn, hoặc xóa cả cặp. Chỉ vẽ lại những hình đó, một bước Ctrl+Z. Tỷ lệ, bật tắt lớp vừa đổi thì mời
        /// "Áp cho N hình khác" (người dùng 23/12: sửa chỉ đổi món đang chọn, muốn lan thì bấm nút).
        /// </summary>
        [CommandMethod(ProjectCommandNames.ViewEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void ViewEditCommand()
        {
            Run("sửa khung nhìn", (doc, ed, service) =>
            {
                if (!(ProjectRuntime.ViewPanel is ViewPanelHost panel) || !panel.IsEditing || !ReferenceEquals(panel.Owner, doc))
                {
                    return;
                }

                List<long> chosen = panel.Handles;
                List<(ViewFramePatch Patch, bool Spread)> patches = panel.TakePending(doc, out bool delete);
                if (!delete && patches.Count == 0)
                {
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var messages = new List<string>();
                if (delete)
                {
                    db.Run(tr => ViewSetOf(tr, db, new ViewRenderer(tr, db, settings, project), chosen, messages).Delete(chosen));
                    panel.Hide();
                    return;
                }

                int spread = 0;
                ViewUpdater.Prepare(db, project, messages);
                db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    ViewFrameSet set = Settled(tr, db, renderer, chosen, messages);
                    List<(ViewFrameItem? Symbol, ViewFrameItem? Frame)> pairs = set.Pairs(chosen);
                    foreach ((ViewFramePatch patch, bool wide) in patches)
                    {
                        List<(ViewFrameItem? Symbol, ViewFrameItem? Frame)> targets = wide ? set.Others(pairs) : pairs;
                        set.Edit(targets, patch);
                        spread = wide ? targets.Count(t => t.Frame!.Redraw) : spread;
                    }

                    set.DrawSections();
                    set.DrawDetails();
                    messages.AddRange(renderer.Warnings);
                });

                if (doc.ReadOnly(tr => ViewPanelHost.Read(tr, db, Ids(db, chosen))) is ViewPanelState state)
                {
                    panel.Show(doc, state);
                    OfferViews(doc, panel, settings, project, patches.Where(p => !p.Spread).Select(p => p.Patch).ToList());
                }
                else
                {
                    panel.Hide();
                }

                if (spread > 0)
                {
                    Toasts.Success($"Đã đổi {spread} hình", "view.panel");
                }

                PrintWarnings(ed, messages);
            });
        }

        /// <summary>Còn hình khác sẽ đổi theo tỷ lệ, lớp vừa chỉnh → mời "Áp cho N…".</summary>
        private static void OfferViews(Document doc, ViewPanelHost panel, ProjectSettings settings, ProjectModel project, List<ViewFramePatch> mine)
        {
            if (ViewFramePatch.Shared(mine) is null || !(ViewFramePatch.Shared(panel.Spread.Remember(doc, panel.Key, "view", mine)) is ViewFramePatch shared))
            {
                return; // chữ, kích thước, tên là của riêng từng hình
            }

            (List<long> targets, string name) = doc.ReadOnly(tr =>
            {
                ViewFrameSet set = ViewSetOf(tr, doc.Database, new ViewRenderer(tr, doc.Database, settings, project), panel.Handles, new List<string>());
                List<ViewFrameItem> others = set.WouldChange(set.Pairs(panel.Handles), shared);
                return (others.Select(i => i.Handle).ToList(), ViewPanelInfo.NameOf(others.Any(i => i.Detail != null), others.Select(i => i.Section?.IsElevation == true).ToList()));
            });
            panel.Spread.Offer(targets.Count == 0 ? null : $"Áp cho {targets.Count} {name} khác", targets);
        }

        /// <summary>TPA_VIEW_GOTO: từ đường cắt, vùng trích đến hình của nó và ngược lại, chọn luôn nửa đó (bảng nhỏ đi theo). ZOOM P về chỗ cũ như AutoCAD.</summary>
        [CommandMethod(ProjectCommandNames.ViewGoto, CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)] // có mốc UNDO vì có thể đổi TILEMODE (như TPA_SHEET_GOTO)
        public void ViewGotoCommand()
        {
            Run("đến hình", (doc, ed, service) =>
            {
                Database db = doc.Database;
                ViewPanelState? state = doc.ReadOnly(tr => ViewPanelHost.Read(tr, db, ChosenViews(doc, ed)));
                ObjectId other = state is null ? ObjectId.Null : Ids(db, new[] { state.Other }).FirstOrDefault();
                if (other.IsNull || !(doc.ReadOnly(tr => Extents(tr, new[] { other })) is (Vector2 min, Vector2 max)))
                {
                    ed.WriteMessage("\nTP-Arch: chọn một đường cắt, vùng trích hay hình của nó rồi gõ lại lệnh.");
                    Toasts.Warning("Chưa có hình để đến", "view.panel");
                    return;
                }

                if (Convert.ToInt32(AcApp.GetSystemVariable("TILEMODE"), CultureInfo.InvariantCulture) == 0)
                {
                    try
                    {
                        AcApp.SetSystemVariable("TILEMODE", 1);
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        ed.WriteMessage("\nTP-Arch: thoát Block Editor / REFEDIT trước rồi gõ lại.");
                        return;
                    }
                }

                Vector2 pad = (max - min) * (state!.OnFrame ? 0.15 : 0.04); // về mặt bằng: chừa chỗ cho nhà quanh đường cắt
                ZoomToBox(ed, min - pad, max + pad);
                ed.SetImpliedSelection(new[] { other });
            });
        }

        /// <summary>
        /// TPA_VIEW_DRAW: vẽ nửa còn thiếu của cặp đang chọn. Đường cắt, vùng trích chưa có hình (vừa chép riêng, hoặc hình đã xóa) → bấm chỗ đặt. Hình mà đường cắt, vùng trích đã xóa
        /// → vẽ lại đúng chỗ hình đang cắt, không hỏi.
        /// </summary>
        [CommandMethod(ProjectCommandNames.ViewDraw, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void ViewDrawCommand()
        {
            Run("vẽ nửa còn thiếu", (doc, ed, service) =>
            {
                Database db = doc.Database;
                List<ObjectId> picked = ChosenViews(doc, ed);
                if (!(doc.ReadOnly(tr => ViewPanelHost.Read(tr, db, picked)) is ViewPanelState state) || state.Info.Count != 1 || state.Info.HasSymbol == state.Info.HasFrame)
                {
                    ed.WriteMessage("\nTP-Arch: chọn một đường cắt, vùng trích chưa có hình (hoặc hình đã mất đường cắt) rồi gõ lại lệnh.");
                    return;
                }

                ObjectId made = ObjectId.Null;
                try
                {
                    Point3d at = Point3d.Origin;
                    if (!state.Info.HasFrame)
                    {
                        PromptPointResult place = ed.GetPoint($"\nĐiểm đặt {char.ToLowerInvariant(state.Info.Heading[0])}{state.Info.Heading.Substring(1)} "
                            + (state.Info.IsDetail ? "(tâm hình): " : "(điểm cos ±0.000 ở đầu trái, chỗ trống ngoài mặt bằng): "));
                        if (place.Status != PromptStatus.OK)
                        {
                            return;
                        }

                        at = place.Value.TransformBy(ed.CurrentUserCoordinateSystem);
                    }

                    ProjectModel project = service.GetCurrent();
                    ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                    var messages = new List<string>();
                    List<long> chosen = picked.Select(id => id.Handle.Value).ToList();
                    ViewUpdater.Prepare(db, project, messages);
                    db.Run(tr =>
                    {
                        var renderer = new ViewRenderer(tr, db, settings, project);
                        ViewFrameSet set = Settled(tr, db, renderer, chosen, messages);
                        set.DrawSections();
                        set.DrawDetails();
                        (ViewFrameItem? symbol, ViewFrameItem? frame) = set.Pairs(chosen)[0];
                        made = frame is null ? set.DrawFrame(symbol!, at) : set.DrawSymbol(frame);
                        messages.AddRange(renderer.Warnings);
                    });
                    PrintWarnings(ed, messages);
                }
                finally
                {
                    ed.SetImpliedSelection(made.IsNull ? picked.ToArray() : new[] { made }); // Esc: chọn lại như cũ, bảng nhỏ hiện lại
                }
            });
        }

        private static ViewFrameSet ViewSetOf(Transaction tr, Database db, ViewRenderer renderer, IEnumerable<long> chosen, ICollection<string> messages) =>
            new ViewFrameSet(tr, db, renderer, ViewReader.FrameIds(tr, db, renderer.CutBlockMap).Concat(Ids(db, chosen)), messages);

        /// <summary>Bộ khung hình đã nhận mọi điều người dùng vừa sửa tay ở cặp đang chọn, để lần sửa từ bảng chồng lên đúng.</summary>
        private static ViewFrameSet Settled(Transaction tr, Database db, ViewRenderer renderer, IReadOnlyCollection<long> chosen, ICollection<string> messages)
        {
            ViewFrameSet set = ViewSetOf(tr, db, renderer, chosen, messages);
            set.Settle(set.Pairs(chosen.ToList()).SelectMany(p => new[] { p.Symbol, p.Frame }).OfType<ViewFrameItem>().Select(i => i.Handle).ToList(), all: false);
            return set;
        }

        /// <summary>Đang chọn gì; lựa chọn vừa mất mà bảng nhỏ còn mở → các đối tượng của bảng.</summary>
        private static List<ObjectId> ChosenViews(Document doc, Editor ed)
        {
            PromptSelectionResult implied = ed.SelectImplied();
            return implied.Status == PromptStatus.OK && implied.Value?.Count > 0 ? implied.Value.GetObjectIds().ToList()
                : ProjectRuntime.ViewPanel is ViewPanelHost panel && ReferenceEquals(panel.Owner, doc) ? Ids(doc.Database, panel.Handles) : new List<ObjectId>();
        }

        private static List<ObjectId> Ids(Database db, IEnumerable<long> handles) =>
            handles.Select(h => h != 0 && db.TryGetObjectId(new Handle(h), out ObjectId id) && !id.IsErased ? id : ObjectId.Null).Where(id => !id.IsNull).ToList();
    }
}
