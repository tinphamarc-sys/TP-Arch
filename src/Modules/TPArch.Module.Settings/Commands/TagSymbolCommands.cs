using System.IO;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.DatabaseServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.Module.Settings.ViewModels;
using TPArch.Module.Settings.Views;
using TPArch.Standards;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Settings.Commands.TagSymbolCommands))]

namespace TPArch.Module.Settings.Commands
{
    /// <summary>
    /// TPA_TAG_SYMBOLS — bảng Ký hiệu tag (spec docs/specs/project/tags-v2.md T3 + T4). Lưu → ghi <c>tagSymbols</c> vào cài đặt bản vẽ
    /// (một bước UNDO) rồi chạy ⟳ Cập nhật để vẽ lại mọi bộ tag.
    /// </summary>
    public sealed class TagSymbolCommands
    {
        [CommandMethod(SettingsCommandNames.TagSymbols)]
        public void TagSymbols()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            SettingsService? service = SettingsRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            try
            {
                Database db = doc.Database;
                ProjectSettings settings = service.GetCurrent();
                var library = new TagSymbolLibrary();
                var viewModel = new TagSymbolsDialogViewModel(settings.TagSymbols, library);
                while (true)
                {
                    viewModel.PickBlockRequested = false;
                    bool? ok = AcApp.ShowModalWindow(new TagSymbolsDialog(viewModel));
                    if (viewModel.PickBlockRequested)
                    {
                        PickBlock(ed, db, settings, library, viewModel);
                        continue;
                    }

                    if (ok != true)
                    {
                        return;
                    }

                    break;
                }

                settings.TagSymbols = viewModel.Build();
                db.Run(tr => DrawingSettingsStore.Write(tr, db, settings));
                if (service.Pending != null)
                {
                    service.Pending.TagSymbols = settings.TagSymbols.Clone(); // giữ phần đang sửa trên tab Tiêu chuẩn
                }

                service.RaiseChanged();
                ed.WriteMessage("\nTP-Arch: đã lưu ký hiệu tag vào bản vẽ — vẽ lại các bộ tag…");
                doc.SendStringToExecute("_" + TpaCommandNames.ViewUpdate + " ", true, false, false);
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi bảng ký hiệu tag.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi bảng ký hiệu tag — {ex.Message}");
            }
        }

        /// <summary>Bấm một block ký hiệu đã chèn → chép định nghĩa ra thư viện cá nhân (.dwg) → gán cho loại tag đang chọn.</summary>
        private static void PickBlock(Editor ed, Database db, ProjectSettings settings, TagSymbolLibrary library, TagSymbolsDialogViewModel viewModel)
        {
            string kindName = viewModel.SelectedKind?.Title.ToLowerInvariant() ?? "cửa";
            var options = new PromptEntityOptions($"\nBấm vào block ký hiệu tag {kindName} (có thuộc tính, vd. Ky hieu cua)");
            options.SetRejectMessage("\nPhải bấm vào một block.");
            options.AddAllowedClass(typeof(BlockReference), false);
            PromptEntityResult picked = ed.GetEntity(options);
            if (picked.Status != PromptStatus.OK)
            {
                return;
            }

            (ObjectId blockId, string name, bool hasAttributes, string? error) = db.Run(tr =>
            {
                var reference = (BlockReference)tr.GetObject(picked.ObjectId, OpenMode.ForRead);
                ObjectId id = reference.IsDynamicBlock ? reference.DynamicBlockTableRecord : reference.BlockTableRecord;
                var record = (BlockTableRecord)tr.GetObject(id, OpenMode.ForRead);
                if (record.IsAnonymous || record.IsFromExternalReference || record.IsLayout)
                {
                    return (ObjectId.Null, string.Empty, false, "Block ẩn danh / xref không dùng làm ký hiệu được — chọn block có tên (vd. Ky hieu cua).");
                }

                return (id, record.Name, record.HasAttributeDefinitions, (string?)null);
            });
            if (error != null)
            {
                viewModel.SetMessage(error);
                return;
            }

            var scaleOptions = new PromptDoubleOptions($"\nBlock \"{name}\" vẽ cho tỷ lệ 1:")
            {
                AllowNegative = false,
                AllowZero = false,
                DefaultValue = settings.DrawingScale > 0 ? settings.DrawingScale : 100,
                UseDefaultValue = true,
            };
            PromptDoubleResult scale = ed.GetDouble(scaleOptions);
            if (scale.Status != PromptStatus.OK)
            {
                return;
            }

            string file = library.BlockFile(name);
            try
            {
                Directory.CreateDirectory(library.Folder);
                using (Database output = db.Wblock(blockId))
                {
                    output.SaveAs(file, DwgVersion.Current);
                }
            }
            catch (System.Exception ex) when (ex is IOException || ex is System.UnauthorizedAccessException || ex is Autodesk.AutoCAD.Runtime.Exception)
            {
                // Bản vẽ này vẫn dùng được block (đã có sẵn); chỉ bản vẽ khác thiếu block.
                ed.WriteMessage($"\nTP-Arch: không chép được block vào thư viện ({file}) — {ex.Message}");
            }

            viewModel.SetBlock(name, scale.Value);
            if (!hasAttributes)
            {
                viewModel.SetMessage($"Block \"{name}\" không có thuộc tính — tag chỉ chèn hình, không điền chữ. Nên thêm ATTDEF tên Kyhieucua / Kich thuoc / Cao do.");
            }
        }
    }
}
