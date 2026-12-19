using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Runtime;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Hatching;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.Standards;
using TPArch.UI.Feedback;
using TPArch.UI.Hatching;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

[assembly: CommandClass(typeof(TPArch.Module.Settings.Commands.SettingsCommands))]

namespace TPArch.Module.Settings.Commands
{
    /// <summary>
    /// Lệnh bộ chuẩn (spec docs/specs/settings/tp-arch-folder.md, ADR-0031; người dùng chốt 17/12): Lưu / Nạp chỉ ghi file trong thư mục TP Arch — KHÔNG đụng bản vẽ;
    /// bản vẽ chỉ đổi khi bấm Áp chuẩn (<see cref="Apply"/>: áp bộ chuẩn ĐÃ LƯU, một giao dịch = một bước UNDO).
    /// </summary>
    public sealed class SettingsCommands
    {
        private const string ToastGroup = "settings";

        /// <summary>Bộ chuẩn › Lưu / Lưu mới: ghi bản nháp của tab (gõ lệnh tay → bộ chuẩn đang dùng). Từ hộp hỏi "Lưu và áp chuẩn" → áp luôn lên bản vẽ.</summary>
        [CommandMethod(SettingsCommandNames.Save)]
        public void Save()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            SettingsService? service = SettingsRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            bool applyAfter = service.ApplyAfterSave;
            service.ApplyAfterSave = false;
            try
            {
                ProjectSettings settings = service.Pending ?? service.GetCurrent();
                IReadOnlyList<string> errors = SettingsValidator.Validate(settings);
                if (errors.Count > 0)
                {
                    ed.WriteMessage("\nTP-Arch: chưa lưu được tiêu chuẩn:");
                    foreach (string error in errors)
                    {
                        ed.WriteMessage("\n  - " + error);
                    }

                    return;
                }

                SaveDimSamples(); // mẫu dim hút về → TP Arch\Thư viện\Dim (19/12) — trước khi lưu bộ (lưu xong tab nạp lại, bỏ mẫu chờ)
                string name = service.Save(settings, service.PendingSaveAs);
                service.Pending = null;
                service.PendingSaveAs = null;
                string hatchNote = CopyHatchPatterns(doc, settings); // mẫu hatch chưa có → thư viện TP Arch (người dùng chốt 19/12), trước khi tab nạp lại
                service.RaiseChanged();
                ApplyUnits(doc, settings); // nút gạt Số lẻ bật → bản vẽ đang mở theo ngay (19/12, spec settings/drawing-units.md)
                if (applyAfter)
                {
                    ApplyToDrawing(doc, service, "Đã lưu và áp bộ chuẩn \"" + name + "\"" + hatchNote);
                    return;
                }

                Toasts.Success("Đã lưu bộ chuẩn \"" + name + "\"" + hatchNote, ToastGroup);
                ed.WriteMessage("\nTP-Arch: đã lưu bộ chuẩn \"" + name + "\".");
            }
            catch (System.Exception ex) when (ex is System.IO.IOException || ex is System.UnauthorizedAccessException || ex is System.ArgumentException)
            {
                service.PendingSaveAs = null;
                SettingsRuntime.Logger?.Warn("Không ghi được bộ chuẩn: " + ex.Message);
                Toasts.Error("Không ghi được vào thư mục TP Arch — " + ex.Message, ToastGroup);
                ed.WriteMessage($"\nTP-Arch: không ghi được bộ chuẩn — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                service.PendingSaveAs = null;
                SettingsRuntime.Logger?.Error("Lỗi khi lưu tiêu chuẩn.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi lưu tiêu chuẩn — {ex.Message}");
            }
        }

        /// <summary>
        /// Chép mẫu hatch vật liệu dùng mà thư viện TP Arch chưa có (không phải mẫu AutoCAD gốc) thành &lt;TÊN&gt;.pat trong TP Arch › Thư viện › Hatch — máy khác dùng
        /// thư mục TP Arch là có mẫu (người dùng chốt 19/12, spec settings/harvest.md). Nguồn: mẫu hút đang chờ → file .pat trên máy → hatch trong bản vẽ đang mở.
        /// Trả chữ thêm vào thông báo Lưu ("" nếu không chép gì); mẫu không tìm được nguồn → cảnh báo riêng.
        /// </summary>
        private static string CopyHatchPatterns(Document doc, ProjectSettings settings)
        {
            IReadOnlyList<string> names = StockHatchPatterns.ToCopy(settings.Materials.Select(m => m.Hatch), HatchPatternCatalog.InUserFolder);
            var missing = new List<string>();
            int copied = 0;
            try
            {
                foreach (string name in names)
                {
                    HatchPattern? pattern = StandardsPick.PendingPattern(name)
                        ?? HatchPatternCatalog.Find(name, doc.Database)
                        ?? doc.ReadOnly(tr => HatchPatternCatalog.FindInDrawing(tr, doc.Database, name));
                    if (pattern is null || pattern.Families.Count == 0)
                    {
                        missing.Add(name);
                        continue;
                    }

                    if (HatchPatternCatalog.SaveUserPattern(name, PatWriter.Write(pattern)))
                    {
                        copied++;
                    }
                }
            }
            catch (System.Exception ex) when (ex is System.IO.IOException || ex is System.UnauthorizedAccessException || ex is System.ArgumentException)
            {
                SettingsRuntime.Logger?.Warn("Không chép được mẫu hatch vào thư mục TP Arch: " + ex.Message);
                Toasts.Error("Không chép được mẫu hatch vào thư mục TP Arch — " + ex.Message, ToastGroup);
                return string.Empty;
            }

            StandardsPick.ClearPendingPatterns();
            HatchPreviewCache.Reset();
            if (missing.Count > 0)
            {
                Toasts.Warning("Chưa chép được mẫu " + string.Join(", ", missing) + " — máy và bản vẽ đang mở không có hatch này");
            }

            return copied == 0 ? string.Empty : " · chép " + copied + " mẫu hatch vào thư viện TP Arch";
        }

        /// <summary>Bộ chuẩn › bấm một bộ chuẩn (tên chờ ở <see cref="SettingsService.PendingLoad"/>); gõ lệnh tay → hỏi tên. Chỉ đổi bộ chuẩn đang dùng, không đụng bản vẽ.</summary>
        [CommandMethod(SettingsCommandNames.Load)]
        public void Load()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            SettingsService? service = SettingsRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            Editor ed = doc.Editor;
            string? name = service.PendingLoad;
            service.PendingLoad = null;
            try
            {
                if (string.IsNullOrWhiteSpace(name))
                {
                    IReadOnlyList<string> names = service.SetNames();
                    if (names.Count == 0)
                    {
                        ed.WriteMessage("\nTP-Arch: thư mục TP Arch chưa có bộ chuẩn nào — Bộ chuẩn › Lưu trên tab Tiêu chuẩn để tạo.");
                        return;
                    }

                    ed.WriteMessage("\nTP-Arch: các bộ chuẩn: " + string.Join(" · ", names));
                    PromptResult typed = ed.GetString(new PromptStringOptions("\nTên bộ chuẩn: ") { AllowSpaces = true });
                    if (typed.Status != PromptStatus.OK || string.IsNullOrWhiteSpace(typed.StringResult))
                    {
                        return;
                    }

                    name = typed.StringResult.Trim();
                }

                service.Use(name!);
                service.Pending = null;
                service.RaiseChanged();
                string active = service.ActiveName ?? name!;
                Toasts.Success("Đang dùng bộ chuẩn \"" + active + "\" — bấm Áp chuẩn để đổi bản vẽ", ToastGroup);
                ed.WriteMessage("\nTP-Arch: đang dùng bộ chuẩn \"" + active + "\".");
            }
            catch (System.Exception ex) when (ex is System.IO.InvalidDataException || ex is System.ArgumentException || ex is System.IO.IOException
                || ex is System.UnauthorizedAccessException)
            {
                Toasts.Error(ex.Message, ToastGroup);
                ed.WriteMessage($"\nTP-Arch: không nạp được bộ chuẩn — {ex.Message}");
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi nạp bộ chuẩn.", ex);
                ed.WriteMessage($"\nTP-Arch: lỗi khi nạp bộ chuẩn — {ex.Message}");
            }
        }

        /// <summary>Nút Áp chuẩn: bộ chuẩn ĐÃ LƯU → bản vẽ đang mở (layer, chữ dim, dấu bộ chuẩn). Bản nháp chưa lưu không áp — tab hỏi trước (Lưu và áp chuẩn / Áp bản đã lưu / Hủy).</summary>
        [CommandMethod(SettingsCommandNames.Apply)]
        public void Apply()
        {
            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            SettingsService? service = SettingsRuntime.Service;
            if (doc is null || service is null)
            {
                return;
            }

            try
            {
                string done = service.ActiveName is null ? "Đã áp tiêu chuẩn gốc" : "Đã áp bộ chuẩn \"" + service.ActiveName + "\"";
                ApplyToDrawing(doc, service, done);
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Lỗi khi áp tiêu chuẩn vào bản vẽ.", ex);
                Toasts.Error("Chưa áp chuẩn được — " + ex.Message, ToastGroup);
                doc.Editor.WriteMessage($"\nTP-Arch: lỗi khi áp tiêu chuẩn — {ex.Message}");
            }
        }

        /// <summary>
        /// Áp bộ chuẩn đang dùng (đã lưu) lên bản vẽ: layer + kiểu dim (tạo / ghi đè theo mục KIỂU DIM) + ghi dấu, một giao dịch. Bản vẽ trước đó theo bộ chuẩn / nội dung khác (dấu khác, kể cả bản vẽ cũ chưa có dấu)
        /// → vẽ lại đối tượng đã có (người dùng 02/11); dấu trùng → chỉ đặt lại layer / chữ dim (nhanh, mục 33).
        /// </summary>
        private static void ApplyToDrawing(Document doc, SettingsService service, string done)
        {
            Editor ed = doc.Editor;
            ProjectSettings settings = service.GetCurrent();
            string? stamp = service.CurrentStamp;
            bool outdated = doc.Database.Run(tr =>
            {
                string? old = DrawingSettingsStore.ReadStamp(tr, doc.Database);
                DrawingSettingsStore.Apply(tr, doc.Database, settings, stamp);
                DrawingSettingsStore.ApplyDimStyles(tr, doc.Database, settings); // mục KIỂU DIM: tạo / ghi đè M-Dim_1.xx (19/12)
                return stamp != null && !string.Equals(old, stamp, System.StringComparison.Ordinal);
            });

            try
            {
                StandardsAssignCommands.ApplyRoutes(doc, settings); // DIMLAYER / HPLAYER theo bộ chuẩn (17/12)
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Error("Không đặt được DIMLAYER / HPLAYER.", ex); // layer đã áp xong — chỉ ghi log
            }

            ApplyUnits(doc, settings);
            if (!outdated)
            {
                Toasts.Success(done, ToastGroup);
                ed.WriteMessage("\nTP-Arch: " + done + ".");
                return;
            }

            Toasts.Success(done + " — đang vẽ lại theo tiêu chuẩn mới", ToastGroup);
            ed.WriteMessage("\nTP-Arch: " + done + " — đang vẽ lại tường, cấu kiện, phòng, khung nhìn theo tiêu chuẩn mới.");
            // Xếp hàng sau lệnh (không kèm ESC như CommandInvoker khi đang có lệnh — ESC sẽ hủy lệnh vẽ lại trước đó).
            doc.SendStringToExecute(string.Concat(TpaCommandNames.RefreshAll.Select(c => "_" + c + " ")), true, false, false);
        }

        /// <summary>Mẫu dim hút về chờ Lưu → mỗi mẫu một file trong thư mục TP Arch (cùng tên → ghi đè). Lỗi ghi → ném lên (Lưu báo lỗi ghi thư mục).</summary>
        private static void SaveDimSamples()
        {
            List<DimStyleSpec> samples = StandardsPick.PendingDimSamples;
            if (samples.Count == 0)
            {
                return;
            }

            string folder = TPArch.Core.Persistence.TpaFolder.DimFolder;
            foreach (DimStyleSpec sample in samples)
            {
                DimSampleLibrary.Write(folder, sample);
            }

            samples.Clear();
        }

        /// <summary>Số lẻ đơn vị (LUPREC) theo bộ chuẩn khi nút gạt bật — lỗi chỉ ghi log (phần chính đã xong).</summary>
        private static void ApplyUnits(Document doc, ProjectSettings settings)
        {
            try
            {
                Services.UnitsFollower.ApplyNow(doc, settings);
            }
            catch (System.Exception ex)
            {
                SettingsRuntime.Logger?.Warn("Không đặt được số lẻ đơn vị (LUPREC): " + ex.Message);
            }
        }
    }
}
