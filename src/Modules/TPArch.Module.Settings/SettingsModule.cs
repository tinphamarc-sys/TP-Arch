using Autodesk.AutoCAD.DatabaseServices;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.Module.Settings.Services;
using TPArch.Module.Settings.ViewModels;
using TPArch.Module.Settings.Views;
using TPArch.Standards;
using TPArch.UI.Hatching;

namespace TPArch.Module.Settings
{
    /// <summary>
    /// Module Cài đặt (tab "Tiêu chuẩn" ở đáy thanh icon, ADR-0007). Order = 1 để nạp TRƯỚC mọi module dùng cài đặt.
    /// </summary>
    public sealed class SettingsModule : ITpaModule
    {
        private SettingsService? _service;

        public string Id => "settings";

        public string DisplayName => "Tiêu chuẩn";

        public int Order => 1;

        public void Initialize(ITpaHost host)
        {
            ProjectSettings defaults = StandardsFiles.LoadDefaults(host.PluginDirectory, host.Logger);

            // Ảnh xem trước hatch (tab Cài đặt, bảng chọn hatch): đọc acadiso.pat / acad.pat khi cần lần đầu.
            HatchPreviewCache.Provider = () => WithPendingPatterns(HatchPatternCatalog.GetPatterns(HostApplicationServices.WorkingDatabase));
            var service = new SettingsService(defaults, host.Logger);
            service.StartListening();
            _service = service;

            StandardsPick.HasSelection = HasPickfirst;
            TrackCurrentLayer(true);
            Services.UnitsFollower.Start(); // số lẻ đơn vị theo tool khi mở bản vẽ (19/12)
            SettingsRuntime.Service = service;
            SettingsRuntime.Logger = host.Logger;
            host.RegisterService<ISettingsService>(service);

            host.AddPaletteTab(new PaletteTabRegistration(
                PaletteTabIds.Standards,
                "Tiêu chuẩn",
                "Layer, vật liệu, kiểu dim, chữ", // chỉ là chú thích rê chuột trên thanh tab (15/12 lượt 4: trang không có dòng mô tả)
                PaletteStage.Drawings, // người dùng 15/12 (lượt 2): ⚙ Tiêu chuẩn trên thanh icon dọc ngay dưới Thống kê
                95,
                () => new SettingsView(new SettingsViewModel(
                    service,
                    host.Commands,
                    new AcadColorPicker(),
                    new AcadHatchPicker(),
                    pending => service.Pending = pending,
                    service))));

            host.AddRibbonButton(new RibbonButtonRegistration(
                "Cài đặt", "Áp chuẩn", SettingsCommandNames.Apply, "Áp bộ chuẩn đang dùng vào bản vẽ"));
        }

        /// <summary>Vùng chọn sẵn của bản vẽ đang mở (chỉ đọc, như <c>SelectionCensus</c>); lỗi → coi như có, để lệnh tự xử lý.</summary>
        /// <summary>Danh sách mẫu cho bảng chọn / ô vật liệu + mẫu hút được đang chờ Lưu (chưa có file .pat). Chưa đọc được file .pat (rỗng) → giữ rỗng, lần sau đọc lại.</summary>
        private static System.Collections.Generic.IReadOnlyList<TPArch.Core.Hatching.HatchPattern> WithPendingPatterns(
            System.Collections.Generic.IReadOnlyList<TPArch.Core.Hatching.HatchPattern> patterns)
        {
            if (patterns.Count == 0 || !StandardsPick.HasPendingPatterns)
            {
                return patterns;
            }

            var result = new System.Collections.Generic.List<TPArch.Core.Hatching.HatchPattern>(patterns);
            foreach (TPArch.Core.Hatching.HatchPattern pending in StandardsPick.PendingPatternList)
            {
                if (!result.Exists(p => string.Equals(p.Name, pending.Name, System.StringComparison.OrdinalIgnoreCase)))
                {
                    result.Add(pending);
                }
            }

            return result;
        }

        private static bool HasPickfirst()
        {
            try
            {
                Autodesk.AutoCAD.EditorInput.PromptSelectionResult result =
                    Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument?.Editor.SelectImplied()!;
                return result != null && result.Status == Autodesk.AutoCAD.EditorInput.PromptStatus.OK && result.Value != null && result.Value.Count > 0;
            }
            catch (System.Exception)
            {
                return true;
            }
        }

        /// <summary>
        /// Tab ⚙ Tiêu chuẩn tô ô layer hiện hành (17/12): nghe CLAYER đổi + đổi bản vẽ. Sự kiện chỉ so tên biến và đọc MỘT chuỗi (không giao dịch, mục 33).
        /// </summary>
        private static void TrackCurrentLayer(bool on)
        {
            if (on)
            {
                Autodesk.AutoCAD.ApplicationServices.Application.SystemVariableChanged += OnSystemVariableChanged;
                Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.DocumentBecameCurrent += OnDocumentBecameCurrent;
                ReadCurrentLayer();
            }
            else
            {
                Autodesk.AutoCAD.ApplicationServices.Application.SystemVariableChanged -= OnSystemVariableChanged;
                Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.DocumentBecameCurrent -= OnDocumentBecameCurrent;
            }
        }

        private static void OnSystemVariableChanged(object? sender, Autodesk.AutoCAD.ApplicationServices.SystemVariableChangedEventArgs e)
        {
            if (string.Equals(e.Name, "CLAYER", System.StringComparison.OrdinalIgnoreCase))
            {
                ReadCurrentLayer();
                // Nét người dùng vẽ tiếp theo độ giãn của ô layer mới hiện hành (18/12) — chỉ đọc 2 biến, đặt CELTSCALE khi cần.
                Services.LinetypeFollower.Sync(Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument);
            }
        }

        private static void OnDocumentBecameCurrent(object? sender, Autodesk.AutoCAD.ApplicationServices.DocumentCollectionEventArgs e) => ReadCurrentLayer();

        private static void ReadCurrentLayer()
        {
            try
            {
                StandardsPick.SetCurrentLayer(Autodesk.AutoCAD.ApplicationServices.Application.DocumentManager.MdiActiveDocument is null
                    ? string.Empty
                    : Autodesk.AutoCAD.ApplicationServices.Application.GetSystemVariable("CLAYER") as string);
            }
            catch (System.Exception)
            {
                // không có bản vẽ / đang đóng — bỏ qua
            }
        }

        public void Terminate()
        {
            TrackCurrentLayer(false);
            Services.UnitsFollower.Stop();
            _service?.Dispose();
        }
    }
}
