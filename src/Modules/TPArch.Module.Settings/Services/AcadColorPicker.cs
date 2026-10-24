using Autodesk.AutoCAD.Colors;
using TPArch.Module.Settings.ViewModels;

namespace TPArch.Module.Settings.Services
{
    /// <summary>Hộp chọn màu của AutoCAD. Chỉ nhận màu Index (ACI 1–255) theo spec settings-tab.</summary>
    internal sealed class AcadColorPicker : IColorPicker
    {
        public short? Pick(short current)
        {
            var dialog = new Autodesk.AutoCAD.Windows.ColorDialog
            {
                Color = Color.FromColorIndex(ColorMethod.ByAci, current),
                IncludeByBlockByLayer = false,
            };

            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
            {
                return null;
            }

            Color picked = dialog.Color;
            if (picked.IsByAci && picked.ColorIndex >= 1 && picked.ColorIndex <= 255)
            {
                return picked.ColorIndex;
            }

            System.Windows.MessageBox.Show(
                "TP-Arch chỉ dùng màu Index (1–255). Hãy chọn màu ở thẻ \"Index Color\".",
                "TP-Arch",
                System.Windows.MessageBoxButton.OK,
                System.Windows.MessageBoxImage.Information);
            return null;
        }
    }
}
