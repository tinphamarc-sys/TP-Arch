using TPArch.Module.Settings.ViewModels;
using TPArch.UI.Hatching;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Settings.Services
{
    /// <summary>Mở bảng "Chọn mẫu hatch" (ảnh xem trước) làm hộp thoại con của cửa sổ AutoCAD.</summary>
    internal sealed class AcadHatchPicker : IHatchPicker
    {
        public string? Pick(string current)
        {
            var window = new HatchPickerWindow(HatchPreviewCache.Patterns, current);
            bool? result = AcApp.ShowModalWindow(window);
            return result == true ? window.SelectedName : null;
        }
    }
}
