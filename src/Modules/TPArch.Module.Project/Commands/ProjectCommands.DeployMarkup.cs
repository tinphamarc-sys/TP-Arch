using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Project;
using TPArch.Core.Settings;
using TPArch.Module.Project.Services;
using TPArch.Module.Project.ViewModels;
using TPArch.UI.State;

namespace TPArch.Module.Project.Commands
{
    /// <summary>
    /// TPA_ROOM_DEPLOY_MARKUP — áp thay đổi từ mini panel ký hiệu mặt bằng gốc (workflow v2 V4, người dùng chốt 08/11; spec room-deploy mục "V4"):
    /// <list type="bullet">
    /// <item>Hướng nhìn: bật / tắt một ô = bật / tắt CẢ mặt cắt đó (vẽ lại cả bộ); mẫu ký hiệu = kiểu chung, áp mọi bộ.</item>
    /// <item>Nét đứt: cách / bo góc (mm giấy) / ẩn — mặc định áp MỌI bộ (kiểu chung, nhớ trên máy); "Chỉ nét này" → chỉ bộ đang chọn (đặt riêng, kiểu chung không đè).</item>
    /// <item>Trích đoạn: số chi tiết / số bản vẽ (rỗng = tự), đánh số lại tất cả, mẫu ký hiệu (kiểu chung).</item>
    /// <item>"Chọn block trong bản vẽ…": nhận block của người dùng (thuộc tính theo vị trí) → thư viện trên máy + dùng làm mẫu.</item>
    /// </list>
    /// Một lệnh = một bước UNDO; vẽ xong chọn lại ký hiệu để mini panel giữ nguyên.
    /// </summary>
    public sealed partial class ProjectCommands
    {
        [CommandMethod(ProjectCommandNames.RoomDeployMarkup, CommandFlags.UsePickSet | CommandFlags.Redraw)]
        public void RoomDeployMarkupCommand()
        {
            Run("sửa ký hiệu triển khai", (doc, ed, service) =>
            {
                DeployMarkupPanelHost? panel = ProjectRuntime.MarkupPanel;
                List<DeployMarkupPatch> patches = panel?.TakePending() ?? new List<DeployMarkupPatch>();
                if (panel is null || patches.Count == 0 || !ReferenceEquals(panel.Owner, doc))
                {
                    ed.WriteMessage("\nTP-Arch: bấm chọn nét đứt / ký hiệu của bộ triển khai rồi sửa ở mini panel.");
                    return;
                }

                Database db = doc.Database;
                ProjectModel project = service.GetCurrent();
                ProjectSettings settings = ProjectRuntime.Settings?.GetCurrent() ?? new ProjectSettings();
                var warnings = new List<string>();
                int changed = 0;
                var anchors = new HashSet<long>();
                string kind = patches[patches.Count - 1].Kind;
                bool inDrawing = patches[patches.Count - 1].InDrawing;
                foreach (DeployMarkupPatch patch in patches) // các ô đổi liên tiếp trước khi lệnh chạy: áp lần lượt, cùng một bước UNDO
                {
                    anchors.UnionWith(patch.Anchors);
                    changed += ApplyMarkupPatch(ed, db, project, settings, patch, warnings);
                }

                Reselect(ed, db, settings, project, anchors, kind, inDrawing);
                if (changed > 0)
                {
                    TPArch.UI.Feedback.Toasts.Success(changed > 1 ? $"Đã cập nhật {changed} bộ triển khai" : "Đã cập nhật ký hiệu", "deploy.markup");
                }

                PrintWarnings(ed, warnings);
            });
        }

        /// <summary>Áp một thay đổi của mini panel. Trả số bộ đã vẽ lại.</summary>
        private static int ApplyMarkupPatch(Editor ed, Database db, ProjectModel project, ProjectSettings settings, DeployMarkupPatch patch, List<string> warnings)
        {
                var anchors = new HashSet<long>(patch.Anchors);
                if (anchors.Count == 0)
                {
                    return 0;
                }

                string symbolKind = patch.Kind == DeployMarkupRules.ElevId ? DeploySymbolKinds.Elevation : DeploySymbolKinds.Callout;
                if (patch.PickSymbol)
                {
                    patch.Symbol = PickMarkupSymbol(ed, db, settings, symbolKind);
                    if (patch.Symbol is null)
                    {
                        return 0;
                    }
                }

                if (!string.IsNullOrEmpty(patch.Symbol))
                {
                    SymbolBlocks.Ensure(db, patch.Symbol!, ProjectRuntime.DeploySymbols.BlockFile(patch.Symbol!), warnings);
                }

                ViewUpdater.Prepare(db, project, warnings);
                DeployMarkupStyle style = MarkupStyle();
                bool styleChanged = false;
                int changed = db.Run(tr =>
                {
                    var renderer = new ViewRenderer(tr, db, settings, project);
                    List<(ObjectId Id, RoomDeploy Deploy)> all = ViewReader.All(tr, db).RoomDeploys;
                    List<(ObjectId Id, RoomDeploy Deploy)> targets = all.Where(d => anchors.Contains(d.Id.Handle.Value)).ToList();
                    var redraw = new List<(ObjectId Id, RoomDeploy Deploy)>();
                    var rebuild = new List<(ObjectId Id, RoomDeploy Deploy)>();
                    bool discardBox = false;
                    if (patch.Slot is int slot)
                    {
                        foreach ((ObjectId id, RoomDeploy deploy) in targets)
                        {
                            if (DeployMarkupRules.SlotsByName(patch.InDrawing ? deploy.Markup.DrawingSlots : deploy.Markup.LastSlots, deploy.Elevations)[slot] is RoomDeployElevation elevation
                                && elevation.Enabled != patch.SlotOn)
                            {
                                elevation.Enabled = patch.SlotOn; // tắt hướng = tắt cả mặt cắt (người dùng chốt 08/11)
                                rebuild.Add((id, deploy));
                            }
                        }
                    }
                    else if (patch.DrawingOnly is bool own)
                    {
                        // Ô "Chỉ bản vẽ này" (24/11): bật = mẫu riêng cho trích đoạn (bắt đầu từ mẫu đang dùng); tắt = về đồng bộ với mặt bằng gốc.
                        foreach ((ObjectId id, RoomDeploy deploy) in targets)
                        {
                            deploy.Markup.DrawingElevOwn = own;
                            if (own)
                            {
                                deploy.Markup.DrawingElevSymbol = deploy.Markup.ElevSymbol;
                                deploy.Markup.DrawingElevItem = deploy.Markup.ElevItem?.Clone();
                            }

                            rebuild.Add((id, deploy));
                        }
                    }
                    else if (patch.Symbol != null && patch.InDrawing && patch.Kind == DeployMarkupRules.ElevId && targets.All(d => d.Deploy.Markup.DrawingElevOwn))
                    {
                        foreach ((ObjectId id, RoomDeploy deploy) in targets)
                        {
                            deploy.Markup.DrawingElevSymbol = patch.Symbol;
                            deploy.Markup.DrawingElevItem = null; // nạp lại bản sao theo mẫu mới
                            rebuild.Add((id, deploy));
                        }
                    }
                    else if (patch.Symbol != null)
                    {
                        if (patch.Kind == DeployMarkupRules.ElevId)
                        {
                            style.ElevSymbol = patch.Symbol;
                        }
                        else
                        {
                            style.CalloutSymbol = patch.Symbol;
                        }

                        styleChanged = true;
                        all.ForEach(d => DeployMarkupRules.ApplyStyle(d.Deploy.Markup, style));
                        if (patch.Kind == DeployMarkupRules.ElevId)
                        {
                            rebuild.AddRange(all.Where(d => !d.Deploy.Markup.DrawingElevOwn)); // mẫu đổi → ký hiệu trên trích đoạn đổi theo (đồng bộ)
                            redraw.AddRange(all.Where(d => d.Deploy.Markup.DrawingElevOwn)); // trích đoạn đặt "Riêng": chỉ ký hiệu mặt bằng gốc
                        }
                        else
                        {
                            redraw.AddRange(all);
                        }
                    }
                    else if (patch.Renumber)
                    {
                        DeployMarkupRules.Renumber(all.Select(d => d.Deploy.Markup));
                        redraw.AddRange(all);
                    }
                    else if (patch.Detail != null || patch.Sheet != null || patch.CalloutName != null)
                    {
                        foreach ((ObjectId id, RoomDeploy deploy) in targets)
                        {
                            deploy.Markup.DetailText = patch.Detail ?? deploy.Markup.DetailText;
                            deploy.Markup.SheetText = patch.Sheet ?? deploy.Markup.SheetText;
                            deploy.Markup.TitleText = patch.CalloutName ?? deploy.Markup.TitleText;
                            redraw.Add((id, deploy));
                        }
                    }
                    else if (patch.OnlyThis is bool only)
                    {
                        discardBox = true;
                        foreach ((ObjectId id, RoomDeploy deploy) in targets)
                        {
                            deploy.Markup.Custom = only;
                            if (!only)
                            {
                                DeployMarkupRules.ApplyStyle(deploy.Markup, style); // bỏ tick = về kiểu chung
                            }

                            redraw.Add((id, deploy));
                        }
                    }
                    else if (patch.BoxHidden is bool hidden)
                    {
                        // Icon con mắt (panel trích đoạn — V4b): chỉ phòng đang chọn, không đổi kiểu chung / phạm vi.
                        discardBox = true;
                        foreach ((ObjectId id, RoomDeploy deploy) in targets)
                        {
                            deploy.Markup.BoxHidden = hidden;
                            redraw.Add((id, deploy));
                        }
                    }
                    else if (patch.ChangesBox)
                    {
                        discardBox = true;
                        if (patch.Local)
                        {
                            foreach ((ObjectId id, RoomDeploy deploy) in targets)
                            {
                                SetBox(deploy.Markup, patch);
                                deploy.Markup.Custom = true;
                                redraw.Add((id, deploy));
                            }
                        }
                        else
                        {
                            // Mặc định: áp MỌI bộ (mm giấy — mỗi bản vẽ tự nhân tỷ lệ), trừ bộ đặt riêng.
                            style.OffsetPaper = patch.OffsetPaper ?? style.OffsetPaper;
                            style.RadiusPaper = patch.RadiusPaper ?? style.RadiusPaper;
                            ApplyLine(style.Line, patch);
                            styleChanged = true;
                            foreach ((ObjectId id, RoomDeploy deploy) in all)
                            {
                                if (!deploy.Markup.Custom || anchors.Contains(id.Handle.Value))
                                {
                                    deploy.Markup.Custom = false;
                                    DeployMarkupRules.ApplyStyle(deploy.Markup, style);
                                    redraw.Add((id, deploy));
                                }
                            }
                        }
                    }

                    foreach ((ObjectId id, RoomDeploy deploy) in rebuild)
                    {
                        renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true), deploy);
                    }

                    foreach ((ObjectId id, RoomDeploy deploy) in redraw.Where(r => rebuild.All(b => b.Id != r.Id)))
                    {
                        renderer.RedrawMarkup((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true), deploy, discardBox);
                        if (discardBox)
                        {
                            // Viền + đường cắt của mặt bằng triển khai lấy cách / bo / nét / ẩn của nét đứt này (24/11) → vẽ lại bộ; viền đã dời tay theo kiểu mới (bạn vừa đổi nó).
                            renderer.UpdateRoomDeploy((BlockReference)tr.GetObject(id, OpenMode.ForWrite, false, true), deploy, discardBorder: true);
                        }
                    }

                    warnings.AddRange(renderer.Warnings.Distinct());
                    SectionMatchNotice.Show(renderer.SectionMismatches, warnings);
                    return rebuild.Count + redraw.Count;
                });
                if (changed > 0)
                {
                    DeploySheetSync.Sync(db); // lề / cỡ chú thích đổi → hình đổi cỡ → khung tên đi theo (B6)
                }

                if (styleChanged)
                {
                    ToolState.SetObject(MarkupStyleKey, style);
                }

                return changed;
        }

        private static void SetBox(DeployMarkup markup, DeployMarkupPatch patch)
        {
            markup.OffsetPaper = patch.OffsetPaper ?? markup.OffsetPaper;
            markup.RadiusPaper = patch.RadiusPaper ?? markup.RadiusPaper;
            ApplyLine(markup.Line, patch);
        }

        /// <summary>Ô phần "Nét" (⚙ — V4b) vào nét đứt (của phòng hoặc kiểu chung).</summary>
        private static void ApplyLine(DeployLineStyle line, DeployMarkupPatch patch)
        {
            line.WidthPaper = patch.WidthPaper ?? line.WidthPaper;
            line.Linetype = patch.Linetype ?? line.Linetype;
            line.LinetypeScale = patch.LinetypeScale ?? line.LinetypeScale;
            line.Layer = patch.Layer ?? line.Layer;
            line.Color = patch.Color ?? line.Color;
        }

        /// <summary>Chọn lại ký hiệu cùng loại của MỌI bộ đang sửa (đối tượng cũ đã xóa + vẽ lại) → mini panel nạp lại, vẫn áp cho cả nhóm.</summary>
        private static void Reselect(Editor ed, Database db, ProjectSettings settings, ProjectModel project, HashSet<long> anchors, string kind, bool inDrawing = false)
        {
            List<ObjectId> targets = db.Run(tr =>
            {
                var renderer = new ViewRenderer(tr, db, settings, project);
                return ViewReader.All(tr, db).RoomDeploys.Where(d => anchors.Contains(d.Id.Handle.Value))
                    .Select(d => inDrawing ? renderer.DrawingElevEntity(d.Deploy) : renderer.MarkupEntity(d.Deploy, kind)).Where(id => !id.IsNull).ToList(); // đang sửa từ trích đoạn → chọn lại ký hiệu trên trích đoạn
            });
            if (targets.Count > 0)
            {
                ed.SetImpliedSelection(targets.ToArray());
            }
        }

        /// <summary>
        /// "Chọn block trong bản vẽ…" (V4): block có tên của người dùng → nhận thuộc tính theo vị trí (hướng nhìn: 4 ô trên / phải / dưới / trái; trích đoạn: số chi tiết trên, số
        /// bản vẽ dưới) → ghi .dwg + thư viện trên máy. Trả tên block (null = Esc / block không dùng được + báo).
        /// </summary>
        private static string? PickMarkupSymbol(Editor ed, Database db, ProjectSettings settings, string kind)
        {
            bool elevation = kind == DeploySymbolKinds.Elevation;
            var options = new PromptEntityOptions(elevation
                ? "\nChọn block ký hiệu hướng nhìn (4 thuộc tính ở 4 phía): "
                : "\nChọn block ký hiệu trích đoạn (số chi tiết trên, số bản vẽ dưới): ");
            options.SetRejectMessage("\nChỉ chọn block.");
            options.AddAllowedClass(typeof(BlockReference), true);
            PromptEntityResult picked = ed.GetEntity(options);
            if (picked.Status != PromptStatus.OK)
            {
                return null;
            }

            string error = string.Empty;
            (DeploySymbolItem? item, ObjectId blockId) = db.Run(tr =>
            {
                var reference = (BlockReference)tr.GetObject(picked.ObjectId, OpenMode.ForRead);
                ObjectId recordId = reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord;
                var record = (BlockTableRecord)tr.GetObject(recordId, OpenMode.ForRead);
                if (record.IsAnonymous || record.IsFromExternalReference || record.IsLayout || record.Name.StartsWith("TPA_TK_", StringComparison.OrdinalIgnoreCase)
                    || GroupBlockSpaces.IsAnyGroup(tr, recordId))
                {
                    error = "Chọn block CÓ TÊN do bạn vẽ (không chọn block ẩn danh, xref hay ký hiệu mẫu của tool).";
                    return ((DeploySymbolItem?)null, ObjectId.Null);
                }

                var attributes = new List<(string Tag, Vector2 Position)>();
                Extents3d? extents = null;
                foreach (ObjectId id in record)
                {
                    if (!(tr.GetObject(id, OpenMode.ForRead) is Entity entity))
                    {
                        continue;
                    }

                    if (entity is AttributeDefinition definition)
                    {
                        if (!definition.Constant)
                        {
                            Point3d p = definition.Justify == AttachmentPoint.BaseLeft ? definition.Position : definition.AlignmentPoint;
                            try
                            {
                                Extents3d box = definition.GeometricExtents; // tâm chữ — đúng cả căn Aligned / Fit / MText
                                p = new Point3d((box.MinPoint.X + box.MaxPoint.X) / 2, (box.MinPoint.Y + box.MaxPoint.Y) / 2, 0);
                            }
                            catch (Autodesk.AutoCAD.Runtime.Exception)
                            {
                                // Chữ rỗng: dùng điểm đặt.
                            }

                            attributes.Add((definition.Tag, new Vector2(p.X, p.Y)));
                        }

                        continue;
                    }

                    try
                    {
                        Extents3d e = entity.GeometricExtents;
                        extents = extents is Extents3d current ? Union(current, e) : e;
                    }
                    catch (Autodesk.AutoCAD.Runtime.Exception)
                    {
                        // Không có khung bao: bỏ qua.
                    }
                }

                List<string>? tags = elevation ? DeploySymbolRules.MapElevation(attributes, out error) : DeploySymbolRules.MapCallout(attributes, out error);
                if (tags is null)
                {
                    return (null, ObjectId.Null);
                }

                Point3d min = extents?.MinPoint ?? new Point3d(attributes.Min(a => a.Position.X), attributes.Min(a => a.Position.Y), 0);
                Point3d max = extents?.MaxPoint ?? new Point3d(attributes.Max(a => a.Position.X), attributes.Max(a => a.Position.Y), 0);
                return (new DeploySymbolItem
                {
                    Kind = kind,
                    Block = record.Name,
                    Tags = tags,
                    CaptureScale = (settings.DrawingScale > 0 ? settings.DrawingScale : 100) * (reference.ScaleFactors.X > 0 ? 1 / reference.ScaleFactors.X : 1),
                    Radius = Math.Max(max.X - min.X, max.Y - min.Y) / 2,
                    CenterX = (min.X + max.X) / 2,
                    CenterY = (min.Y + max.Y) / 2,
                }, recordId);
            });

            if (item is null)
            {
                ed.WriteMessage("\nTP-Arch: chưa dùng được block này — " + error);
                TPArch.UI.Feedback.Toasts.Warning(error);
                return null;
            }

            try
            {
                ProjectRuntime.DeploySymbols.Add(item); // thông tin mẫu trước (bộ vẽ cần tag / tâm); bản sao cũng ghi vào bản vẽ khi vẽ
            }
            catch (System.Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ProjectRuntime.Logger?.Error("Không ghi được thư viện mẫu ký hiệu.", ex);
                ed.WriteMessage("\nTP-Arch: không ghi được thư viện mẫu trên máy (" + ex.Message + ").");
                return null;
            }

            try
            {
                string file = ProjectRuntime.DeploySymbols.BlockFile(item.Block);
                Directory.CreateDirectory(Path.GetDirectoryName(file) ?? ProjectRuntime.DeploySymbols.Folder);
                using (Database output = db.Wblock(blockId))
                {
                    output.SaveAs(file, DwgVersion.Current); // bản vẽ khác chép block từ file này
                }
            }
            catch (System.Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is Autodesk.AutoCAD.Runtime.Exception)
            {
                ProjectRuntime.Logger?.Error("Không ghi được file .dwg của mẫu ký hiệu.", ex);
                ed.WriteMessage("\nTP-Arch: không ghi được file block của mẫu — bản vẽ này vẫn dùng được, bản vẽ khác chưa có block.");
            }

            ed.WriteMessage($"\nTP-Arch: đã thêm mẫu {(elevation ? "hướng nhìn" : "trích đoạn")} \"{item.Block}\" (thuộc tính {string.Join(" / ", item.Tags)}).");
            return item.Block;
        }

        private static Extents3d Union(Extents3d a, Extents3d b) => new Extents3d(
            new Point3d(Math.Min(a.MinPoint.X, b.MinPoint.X), Math.Min(a.MinPoint.Y, b.MinPoint.Y), 0),
            new Point3d(Math.Max(a.MaxPoint.X, b.MaxPoint.X), Math.Max(a.MaxPoint.Y, b.MaxPoint.Y), 0));
    }
}
