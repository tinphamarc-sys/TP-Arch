using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Interop;
using TPArch.Cad.AutoCAD.Sections;
using TPArch.Core.Geometry;
using TPArch.Core.Palette;
using TPArch.Core.Sections;
using TPArch.Core.Settings;
using TPArch.Module.Components.Services;
using TPArch.UI.Feedback;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;
using SectionType = TPArch.Core.Sections.SectionType;

namespace TPArch.Module.Components.Commands
{
    /// <summary>
    /// Dầm, sàn, cột, tường VẼ RỜI trên mặt cắt / mặt đứng (spec docs/specs/ui/draw-any-view.md; người dùng 24/12: "có thể vẽ dầm, sàn… tự do ở mặt cắt"): cùng lệnh, cùng kiểu với mặt bằng, vẽ theo hình
    /// đang chọn ở nút gạt Bằng · Cắt · Đứng. Sửa trên bảng nhỏ = TPA_PART_EDIT; sửa bằng lệnh AutoCAD → TPA_PART_SYNC_AUTO nhận lại.
    /// </summary>
    public sealed partial class ComponentCommands
    {
        /// <summary>Vẽ một loại cấu kiện ở hình đang chọn. false = người dùng vừa đổi về mặt bằng.</summary>
        internal static bool DrawSection(string kind)
        {
            bool done = true;
            string action = "vẽ " + SectionPartNames.Of(kind).ToLowerInvariant() + " trên " + DrawViews.Name(DrawViewState.Current).ToLowerInvariant();
            Run(action, (doc, ed, settings) => done = new SectionDrawSession(doc, settings, kind).Run(), updateSchedules: false);
            return done;
        }

        /// <summary>
        /// Một lệnh vẽ, ba hình: mặt cắt / mặt đứng → <see cref="DrawSection"/>, mặt bằng → <paramref name="plan"/> (trả về hình người dùng vừa đổi bằng từ khóa C / D, null = vẽ xong).
        /// </summary>
        /// <param name="fromPlan">Bắt đầu ở mặt bằng dù đang chọn hình khác (lệnh "theo lưới" không có lưới → vẽ tự do trên mặt bằng).</param>
        private static void ByView(string kind, Func<string?> plan, bool fromPlan = false)
        {
            while (true)
            {
                if (!fromPlan && !DrawViews.IsPlan(DrawViewState.Current) && DrawSection(kind))
                {
                    return;
                }

                fromPlan = false;
                if (!(plan() is string view))
                {
                    return;
                }

                DrawViewState.Current = view;
            }
        }

        /// <summary>Áp thay đổi trên bảng nhỏ cho mọi món đang chọn (một bước UNDO).</summary>
        [CommandMethod(ComponentCommandNames.PartEdit, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void EditParts()
        {
            List<SectionPartPatch> patches = ComponentsRuntime.PendingPartPatches.ToList();
            ComponentsRuntime.PendingPartPatches.Clear();
            SectionPartPanelHost? panel = ComponentsRuntime.PartPanel;
            if (patches.Count == 0 || panel is null || !panel.IsEditing || !ReferenceEquals(panel.Owner, AcApp.DocumentManager.MdiActiveDocument))
            {
                return;
            }

            Run("sửa cấu kiện trên hình", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                List<ObjectId> ids = panel.Handles.Select(h => db.TryGetObjectId(new Handle(h), out ObjectId id) ? id : ObjectId.Null).Where(i => !i.IsNull && !i.IsErased).ToList();
                bool delete = patches.Any(p => p.Delete);
                int loose = 0;
                var warnings = new List<string>();
                db.Run(tr =>
                {
                    var writer = new SectionWriter(tr, db, settings);
                    SectionSceneReader? around = !delete && patches.Any(p => p.Touch) ? SectionSceneReader.Read(tr, db, settings) : null;
                    var types = new Dictionary<string, IReadOnlyList<SectionType>>(StringComparer.Ordinal);
                    foreach (ObjectId id in ids)
                    {
                        if (!(tr.GetObject(id, OpenMode.ForWrite, false, true) is Polyline carrier) || !(SectionEntities.Read(tr, carrier) is SectionPart part))
                        {
                            continue;
                        }

                        if (delete)
                        {
                            writer.Erase(carrier);
                            continue;
                        }

                        SectionEntities.TrimMissing(tr, carrier, part);
                        if (!types.TryGetValue(part.Kind, out IReadOnlyList<SectionType>? own))
                        {
                            types[part.Kind] = own = SectionTypeSource.Of(part.Kind);
                        }

                        foreach (SectionPartPatch patch in patches)
                        {
                            part = Edit(writer, carrier, part, patch, own, around, ref loose);
                        }
                    }

                    warnings.AddRange(writer.Warnings);
                });

                if (delete)
                {
                    panel.Hide();
                    ed.WriteMessage($"\nTP-Arch: đã xóa {ids.Count} cấu kiện.");
                }
                else
                {
                    ed.SetImpliedSelection(ids.ToArray()); // vẫn chọn, bảng nhỏ nạp lại số mới
                }

                if (loose > 0)
                {
                    Toasts.Info(loose == 1 ? "Chưa có sàn, dầm để chạm" : loose + " món chưa có sàn, dầm để chạm", "section.touch");
                }

                PrintWarnings(ed, warnings);
            }, updateSchedules: false);
        }

        /// <summary>Đưa dữ liệu, lớp vữa, hatch theo hình người dùng vừa sửa bằng lệnh AutoCAD (bộ theo dõi gửi).</summary>
        [CommandMethod(ComponentCommandNames.PartSyncAuto, CommandFlags.Modal | CommandFlags.UsePickSet | CommandFlags.Redraw | CommandFlags.NoHistory)]
        public void SyncParts()
        {
            Database? db = AcApp.DocumentManager.MdiActiveDocument?.Database;
            HashSet<long>? scope = db is null ? null : EditSync.TakeScope(db, ComponentCommandNames.PartSyncAuto);
            if (scope is null)
            {
                return;
            }

            Run("nhận lại cấu kiện trên hình", (doc, ed, settings) =>
            {
                string last = EditSync.LastCommand(doc.Database);
                var warnings = new List<string>();
                doc.Database.Run(tr =>
                {
                    var writer = new SectionWriter(tr, doc.Database, settings);
                    SectionSync.Run(writer, tr, doc.Database, scope, last, part => SectionPartEdits.Retype(part, SectionTypeSource.Of(part.Kind)));
                    warnings.AddRange(writer.Warnings);
                });
                PrintWarnings(ed, warnings);
            }, updateSchedules: false);
        }

        /// <summary>Một thay đổi trên một món; trả về dữ liệu mới để thay đổi kế áp tiếp.</summary>
        private static SectionPart Edit(
            SectionWriter writer, Polyline carrier, SectionPart before, SectionPartPatch patch, IReadOnlyList<SectionType> types, SectionSceneReader? around, ref int loose)
        {
            SectionPart after = before.Clone();
            List<Vector2>? outline = null;
            if (patch.Touch)
            {
                around!.Remove(carrier.ObjectId); // không tự chạm chính nó
                List<Vector2> shape = PolylineShapes.Vertices(carrier);
                if (!PolylineShapes.HasArc(carrier) && SectionPlacer.Retouch(before, shape, around.Scene) is SectionDraft touched)
                {
                    outline = touched.Outline;
                    after.Height = outline.Max(p => p.Y) - outline.Min(p => p.Y);
                }
                else
                {
                    loose++;
                }

                around.Put(carrier.ObjectId, outline ?? shape, before.Kind);
            }
            else
            {
                SectionPartEdits.Apply(after, patch, types);
                outline = PolylineShapes.HasArc(carrier) ? null : SectionPartEdits.Outline(before, after, PolylineShapes.Vertices(carrier));
            }

            writer.Apply(carrier, before, after, outline);
            return after;
        }
    }
}
