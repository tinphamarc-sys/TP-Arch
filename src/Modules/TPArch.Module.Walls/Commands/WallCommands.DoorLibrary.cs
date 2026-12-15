using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Geometry;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.Module.Walls.ViewModels;
using TPArch.Module.Walls.Views;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Commands
{
    /// <summary>
    /// Thư viện model cửa của người dùng (spec docs/specs/walls/door-library.md): quản lý, tạo model từ cửa trong bản vẽ /
    /// từ nét vẽ (block), thay cửa theo model, đồng bộ cửa khi sửa model.
    /// </summary>
    public sealed partial class WallCommands
    {
        /// <summary>Cửa sổ "Thư viện cửa"; các nút cần bấm trong bản vẽ đóng cửa sổ, làm xong thì mở lại.</summary>
        [CommandMethod(WallCommandNames.DoorLibrary)]
        public void ManageDoorLibrary()
        {
            Run("mở thư viện cửa", (doc, ed, settings) =>
            {
                string? select = null;
                string? section = null;
                while (true)
                {
                    DoorLibraryViewModel vm = ShowLibrary(settings, DoorLibraryMode.Manage, select, section);
                    select = vm.SelectedPath ?? vm.RequestedModelId;
                    section = vm.Section;
                    switch (vm.RequestedAction)
                    {
                        case DoorLibraryAction.PickFromDrawing:
                            select = ModelFromDrawing(ed, settings, vm.RequestedGroup) ?? select;
                            continue;

                        case DoorLibraryAction.CreateFromBlock:
                            select = CreateBlockModel(ed, doc.Database, settings, vm.RequestedModelId) ?? select;
                            continue;

                        case DoorLibraryAction.AttachDynamic:
                            select = AttachDynamicBlock(ed, doc.Database, settings, vm.RequestedModelId) ?? select;
                            continue;

                        case DoorLibraryAction.SyncDrawing:
                            SyncModel(ed, doc.Database, settings, vm.RequestedModelId);
                            continue;

                        case DoorLibraryAction.AddPart:
                            select = AddLibraryPart(ed, vm.RequestedSection, vm.RequestedGroup) ?? select;
                            continue;

                        case DoorLibraryAction.ScanSetView:
                            select = ScanSetView(ed, vm.RequestedModelId, vm.RequestedView) ?? select;
                            continue;

                        default:
                            return;
                    }
                }
            });
        }

        /// <summary>Tạo model mới từ nét vẽ: chọn nét → mép phía bản lề → mép kia → phía cửa mở → tên.</summary>
        [CommandMethod(WallCommandNames.DoorLibraryFromBlock)]
        public void CreateDoorModelFromBlock()
        {
            Run("tạo model cửa từ nét vẽ", (doc, ed, settings) =>
            {
                string? id = CreateBlockModel(ed, doc.Database, settings, null);
                if (id != null)
                {
                    ShowLibrary(settings, DoorLibraryMode.Embedded, id);
                }
            });
        }

        /// <summary>Thay cửa đã đặt bằng model trong thư viện (từng cửa, hoặc mọi cửa cùng loại).</summary>
        [CommandMethod(WallCommandNames.OpeningReplace)]
        public void ReplaceOpenings()
        {
            Run("thay cửa", (doc, ed, settings) =>
            {
                Database db = doc.Database;
                DoorModel? model = ChooseModel(ed, db, settings);
                if (model is null)
                {
                    return;
                }

                bool keepSize = true;
                int replaced = 0;
                while (true)
                {
                    var options = new PromptEntityOptions(
                        $"\nBấm lên cửa cần thay bằng \"{model.Name}\" (kích thước: {(keepSize ? "GIỮ của cửa" : "THEO model")})")
                    {
                        AllowNone = true,
                        AppendKeywordsToMessage = true,
                    };
                    options.SetRejectMessage("\nChỉ chọn tường TP-Arch.");
                    options.AddAllowedClass(typeof(BlockReference), true);
                    options.AddAllowedClass(typeof(Polyline), true); // tường nét rời: nét tim / vùng gộp (ADR-0021)
                    options.AddAllowedClass(typeof(Hatch), true);
                    options.AddAllowedClass(typeof(Line), true);
                    options.Keywords.AddKey("Size", "K", "Kích thước");
                    options.Keywords.AddKey("Same", "C", "Thay mọi cửa cùng loại");
                    options.Keywords.AddKey("Model", "M", "Đổi model");

                    PromptEntityResult result = ed.GetEntity(options);
                    if (result.Status == PromptStatus.Keyword)
                    {
                        switch (result.StringResult)
                        {
                            case "Size":
                                keepSize = !keepSize;
                                break;
                            case "Model":
                                model = ChooseModel(ed, db, settings) ?? model;
                                break;
                            case "Same":
                                replaced += ReplaceSameKind(ed, db, settings, model, keepSize);
                                break;
                        }

                        continue;
                    }

                    if (result.Status != PromptStatus.OK)
                    {
                        break;
                    }

                    var warnings = new List<string>();
                    WallItem? item = db.Run(tr => WallSelection.TryReadPicked(tr, result.ObjectId, warnings, result.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2()));
                    PrintWarnings(ed, warnings);
                    if (item is null)
                    {
                        continue;
                    }

                    Vector2 point = result.PickedPoint.TransformBy(ed.CurrentUserCoordinateSystem).ToVector2();
                    WallOpening? opening = FindOpening(new PickedWall(item.Id, item.Wall, point, result.PickedPoint));
                    if (opening is null)
                    {
                        ed.WriteMessage("\nTP-Arch: không thấy cửa tại điểm bấm.");
                        continue;
                    }

                    if (!ApplyModel(ed, item.Wall, new[] { opening }, model, keepSize))
                    {
                        continue;
                    }

                    PrintWarnings(ed, Redraw(db, settings, item.Id, item.Wall));
                    replaced++;
                }

                if (replaced > 0)
                {
                    ed.WriteMessage($"\nTP-Arch: đã thay {replaced} cửa bằng \"{model.Name}\".");
                }
            });
        }

        // ------------------------------------------------------------------ hỗ trợ

        /// <summary>Mở cửa sổ thư viện (modal, giữa AutoCAD); trả về ViewModel để đọc yêu cầu của người dùng.</summary>
        private static DoorLibraryViewModel ShowLibrary(ProjectSettings settings, DoorLibraryMode mode, string? select, string? section = null)
        {
            var vm = new DoorLibraryViewModel(settings, WallsRuntime.Library, mode, select, section);
            AcApp.ShowModalWindow(new DoorLibraryWindow(vm));
            Editor? ed = AcApp.DocumentManager.MdiActiveDocument?.Editor;
            if (ed != null)
            {
                PrintWarnings(ed, vm.Warnings);
            }

            return vm;
        }

        /// <summary>Chọn một model (cửa sổ thư viện ở chế độ "Chọn"); nạp block nếu model dùng block.</summary>
        private static DoorModel? ChooseModel(Editor ed, Database db, ProjectSettings settings)
        {
            DoorLibraryViewModel vm = ShowLibrary(settings, DoorLibraryMode.Select, WallsRuntime.Session.LastOpening?.Style.ModelId);
            if (vm.RequestedAction != DoorLibraryAction.Use || vm.RequestedModelId is null)
            {
                return null;
            }

            var warnings = new List<string>();
            DoorModel? model = WallsRuntime.Library.Load(warnings).Find(vm.RequestedModelId);
            if (model != null)
            {
                DoorBlocks.EnsureFor(db, WallsRuntime.Library, model.Style, warnings);
            }

            PrintWarnings(ed, warnings);
            return model;
        }

        /// <summary>Áp model cho các cửa của một tường; lỗi (không vừa tường) → trả lại như cũ, báo, false.</summary>
        private static bool ApplyModel(Editor ed, Wall wall, IReadOnlyList<WallOpening> openings, DoorModel model, bool keepSize)
        {
            var backups = openings.Select(Snapshot).ToList();
            foreach (WallOpening opening in openings)
            {
                double center = keepSize ? opening.Station : ResizedCenter(wall, opening, model.Width);
                DoorModelApplier.Apply(opening, model, keepSize);
                opening.Station = center;
            }

            IReadOnlyList<string> errors = WallValidator.Validate(wall);
            if (errors.Count == 0)
            {
                return true;
            }

            for (int i = 0; i < openings.Count; i++)
            {
                Restore(openings[i], backups[i]);
            }

            ed.WriteMessage($"\nTP-Arch: tường {wall.Name} — không thay được: {errors[0]}");
            return false;
        }

        /// <summary>Bấm một cửa mẫu → thay mọi cửa cùng loại (cùng model, hoặc cùng loại + kiểu + B × H) trong bản vẽ.</summary>
        private static int ReplaceSameKind(Editor ed, Database db, ProjectSettings settings, DoorModel model, bool keepSize)
        {
            PickedWall? picked = PickWall(ed, "\nBấm lên một cửa mẫu — mọi cửa cùng loại sẽ được thay", allowPlacementKeywords: false, out _);
            WallOpening? sample = picked is null ? null : FindOpening(picked);
            if (sample is null)
            {
                return 0;
            }

            WallOpening reference = sample.Clone();
            return ApplyToDrawing(ed, db, settings, model, keepSize, o => DoorModelApplier.SameKind(o, reference));
        }

        /// <summary>Sửa model xong → cập nhật mọi cửa đang dùng model (giữ kích thước, vị trí, bản lề, hướng mở, tên).</summary>
        private static void SyncModel(Editor ed, Database db, ProjectSettings settings, string? modelId)
        {
            var warnings = new List<string>();
            DoorModel? model = WallsRuntime.Library.Load(warnings).Find(modelId);
            PrintWarnings(ed, warnings);
            if (model is null)
            {
                return;
            }

            var blockWarnings = new List<string>();
            DoorBlocks.EnsureFor(db, WallsRuntime.Library, model.Style, blockWarnings);
            PrintWarnings(ed, blockWarnings);
            int count = ApplyToDrawing(ed, db, settings, model, keepSize: true, o => DoorModelApplier.Uses(o, model.Id));
            ed.WriteMessage(count > 0
                ? $"\nTP-Arch: đã cập nhật {count} cửa theo model \"{model.Name}\"."
                : $"\nTP-Arch: chưa có cửa nào dùng model \"{model.Name}\" trong bản vẽ.");
        }

        /// <summary>Áp model cho mọi cửa thỏa điều kiện trong Model + Layout; vẽ lại các tường đã đổi trong một transaction.</summary>
        private static int ApplyToDrawing(
            Editor ed, Database db, ProjectSettings settings, DoorModel model, bool keepSize, Func<WallOpening, bool> match)
        {
            var warnings = new List<string>();
            List<WallItem> walls = db.Run(tr => WallSelection.All(tr, db, warnings));
            PrintWarnings(ed, warnings);

            var changed = new List<WallItem>();
            int count = 0;
            foreach (WallItem item in walls)
            {
                List<WallOpening> targets = item.Wall.Openings.Where(match).ToList();
                if (targets.Count > 0 && ApplyModel(ed, item.Wall, targets, model, keepSize))
                {
                    changed.Add(item);
                    count += targets.Count;
                }
            }

            if (changed.Count > 0)
            {
                WallRenderer renderer = Render(db, settings, r =>
                {
                    Transaction tr = db.TransactionManager.TopTransaction;
                    foreach (WallItem item in changed)
                    {
                        r.Update((Entity)tr.GetObject(item.Id, OpenMode.ForWrite, false, true), item.Wall);
                    }
                });
                PrintWarnings(ed, renderer.Warnings);
            }

            return count;
        }

        /// <summary>
        /// Bấm lên một cửa trong bản vẽ → Bộ cửa mới (3 mặt + thông số) trong <paramref name="group"/> (rỗng = theo loại cửa). Trả về đường dẫn file (null nếu hủy).
        /// </summary>
        private static string? ModelFromDrawing(Editor ed, ProjectSettings settings, string group = "")
        {
            PickedWall? picked = PickWall(ed, "\nBấm lên cửa để lưu thành bộ cửa", allowPlacementKeywords: false, out _);
            WallOpening? opening = picked is null ? null : FindOpening(picked);
            if (opening is null)
            {
                return null;
            }

            string symbol = WallsRuntime.SymbolOf(settings, opening.DoorTypeId);
            string suggested = $"{(opening.Name.Length > 0 ? opening.Name : DoorSymbol.Label(symbol))} {N(opening.Width)}x{N(opening.Height)}";
            string? name = AskName(ed, suggested);
            if (name is null)
            {
                return null;
            }

            DoorModel model = DoorModel.FromTemplate(OpeningTemplate.FromOpening(opening), name);
            try
            {
                Services.DoorLibraryItem item = WallsRuntime.Library.Add(DoorLibrarySection.Set, group.Length > 0 ? group : DoorFolderLibrary.DefaultGroup(symbol),
                    name, DoorLibraryRecord.ForSet(model));
                ed.WriteMessage($"\nTP-Arch: đã lưu bộ cửa \"{item.Name}\" ({item.Group}).");
                return item.Path;
            }
            catch (System.Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is Autodesk.AutoCAD.Runtime.Exception)
            {
                ed.WriteMessage($"\nTP-Arch: không lưu được bộ cửa ({ex.Message}).");
                return null;
            }
        }

        /// <summary>Nút + của phần Mặt bằng / Mặt đứng / Mặt cắt: bấm / quét nét trên bản vẽ → mẫu rời mới (hỏi tên). Trả về đường dẫn file (null nếu hủy).</summary>
        private static string? AddLibraryPart(Editor ed, string section, string group)
        {
            if (!DoorLibrarySection.IsView(section))
            {
                return null;
            }

            DoorSample? sample = TPArch.Cad.AutoCAD.Interop.DoorSamplePicker.Pick(ed, section, useLibrary: false);
            if (sample is null)
            {
                return null;
            }

            string label = DoorLibrarySection.Label(section);
            string? name = AskName(ed, $"{label} {N(sample.Width)}x{N(section == DoorViewKind.Plan ? sample.Depth : sample.Height)}");
            if (name is null)
            {
                return null;
            }

            try
            {
                Services.DoorLibraryItem item = WallsRuntime.Library.Add(section, group.Length > 0 ? group : DoorFolderLibrary.DoorGroup, name,
                    DoorLibraryRecord.ForPart(section, name, sample));
                ed.WriteMessage($"\nTP-Arch: đã lưu mẫu {label.ToLowerInvariant()} \"{item.Name}\" ({item.Group}).");
                return item.Path;
            }
            catch (System.Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is Autodesk.AutoCAD.Runtime.Exception)
            {
                ed.WriteMessage($"\nTP-Arch: không lưu được mẫu ({ex.Message}).");
                return null;
            }
        }

        /// <summary>Ô quét của Bộ cửa: bấm / quét nét một mặt trên bản vẽ → ghi vào bộ <paramref name="setId"/>. Trả về đường dẫn file (null nếu hủy).</summary>
        private static string? ScanSetView(Editor ed, string? setId, string view)
        {
            Services.DoorLibraryItem? item = WallsRuntime.Library.Scan(force: true).Items
                .FirstOrDefault(i => i.Section == DoorLibrarySection.Set && i.Entry != null && i.Entry.Id == setId);
            if (item is null || !DoorLibrarySection.IsView(view))
            {
                return null;
            }

            DoorSample? sample = TPArch.Cad.AutoCAD.Interop.DoorSamplePicker.Pick(ed, view, useLibrary: false);
            if (sample is null)
            {
                return item.Path;
            }

            DoorLibraryRecord record = item.Entry!.Clone();
            if (record.Model is null)
            {
                return item.Path;
            }

            record.Model.Style.SetSample(view, sample);
            record.Model.Style.Normalize();
            try
            {
                item = WallsRuntime.Library.Update(item, record);
                ed.WriteMessage($"\nTP-Arch: đã ghi mặt {DoorLibrarySection.Label(view).ToLowerInvariant()} vào bộ \"{item.Name}\".");
            }
            catch (System.Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException || ex is Autodesk.AutoCAD.Runtime.Exception)
            {
                ed.WriteMessage($"\nTP-Arch: không ghi được bộ cửa ({ex.Message}).");
            }

            return item.Path;
        }

        /// <summary>
        /// Tạo block từ nét vẽ của người dùng và gắn vào model (<paramref name="modelId"/> có sẵn, hoặc model mới).
        /// Trả về id model (null nếu hủy).
        /// </summary>
        private static string? CreateBlockModel(Editor ed, Database db, ProjectSettings settings, string? modelId)
        {
            var selectOptions = new PromptSelectionOptions
            {
                MessageForAdding = "\nChọn nét vẽ cửa (cánh, cung, khuôn, hatch...) — KHÔNG chọn tường",
            };
            PromptSelectionResult selection = ed.GetSelection(selectOptions);
            if (selection.Status != PromptStatus.OK || selection.Value.Count == 0)
            {
                return null;
            }

            PromptPointResult hinge = ed.GetPoint("\nĐiểm mép ô cửa phía BẢN LỀ (trên mặt tường phía cửa mở): ");
            if (hinge.Status != PromptStatus.OK)
            {
                return null;
            }

            var otherOptions = new PromptPointOptions("\nĐiểm mép ô cửa phía bên kia: ")
            {
                BasePoint = hinge.Value,
                UseBasePoint = true,
            };
            PromptPointResult other = ed.GetPoint(otherOptions);
            if (other.Status != PromptStatus.OK)
            {
                return null;
            }

            var sideOptions = new PromptPointOptions("\nBấm một điểm về phía cửa MỞ: ")
            {
                BasePoint = hinge.Value,
                UseBasePoint = true,
            };
            PromptPointResult side = ed.GetPoint(sideOptions);
            if (side.Status != PromptStatus.OK)
            {
                return null;
            }

            Matrix3d ucs = ed.CurrentUserCoordinateSystem;
            Point3d p0 = hinge.Value.TransformBy(ucs);
            Point3d p1 = other.Value.TransformBy(ucs);
            Point3d ps = side.Value.TransformBy(ucs);
            var along = new Vector3d(p1.X - p0.X, p1.Y - p0.Y, 0);
            double width = along.Length;
            if (width < 1)
            {
                ed.WriteMessage("\nTP-Arch: hai mép ô cửa trùng nhau.");
                return null;
            }

            Vector3d xAxis = along.GetNormal();
            Vector3d yAxis = new Vector3d(-xAxis.Y, xAxis.X, 0);
            if (yAxis.DotProduct(new Vector3d(ps.X - p0.X, ps.Y - p0.Y, 0)) < 0)
            {
                yAxis = yAxis.Negate();
            }

            // Đưa nét về hệ block: gốc = p0, X dọc ô cửa, Y ra phía cửa mở (lật gương nếu cửa mở về bên phải).
            Matrix3d toLocal = Matrix3d.AlignCoordinateSystem(
                new Point3d(p0.X, p0.Y, 0), xAxis, yAxis, xAxis.CrossProduct(yAxis),
                Point3d.Origin, Vector3d.XAxis, Vector3d.YAxis, Vector3d.ZAxis);

            var warnings = new List<string>();
            DoorLibrary library = WallsRuntime.Library.Load(warnings);
            PrintWarnings(ed, warnings);
            DoorModel? model = library.Find(modelId);
            string? name = model?.Name ?? AskName(ed, library.UniqueName($"Cửa block {N(width)}"));
            if (name is null)
            {
                return null;
            }

            string blockName = DoorBlocks.NewBlockName(name);
            DoorBlocks.CreateDefinition(db, blockName, selection.Value.GetObjectIds(), toLocal, WallsRuntime.Library.BlockFile(blockName));

            if (model is null)
            {
                model = DoorModel.FromTemplate(WallsRuntime.CurrentOpening(settings), library.UniqueName(name));
                model.Width = Math.Round(width, 3);
                library.Models.Add(model);
            }

            model.Style.BlockName = blockName;
            model.Style.BlockBaseWidth = width;
            warnings.Clear();
            WallsRuntime.Library.Save(library, warnings);
            PrintWarnings(ed, warnings);
            ed.WriteMessage($"\nTP-Arch: đã lưu block {blockName} (rộng gốc {N(width)}) vào model \"{model.Name}\".");
            return model.Id;
        }

        private static string? AskName(Editor ed, string suggested)
        {
            var options = new PromptStringOptions($"\nTên model <{suggested}>: ")
            {
                AllowSpaces = true,
                DefaultValue = suggested,
                UseDefaultValue = true,
            };
            PromptResult result = ed.GetString(options);
            if (result.Status != PromptStatus.OK)
            {
                return null;
            }

            string name = result.StringResult.Trim();
            return name.Length > 0 ? name : suggested;
        }
    }
}
