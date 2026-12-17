using Autodesk.AutoCAD.Colors;
using TPArch.Core.Settings;
using TPArch.Module.Settings.ViewModels;

namespace TPArch.Module.Settings.Services
{
    /// <summary>Hộp chọn màu của AutoCAD. Chỉ nhận màu Index (ACI 1–255) theo spec settings-tab; màu ô vật liệu nhận thêm ByLayer / ByBlock.</summary>
    internal sealed class AcadColorPicker : IColorPicker
    {
        public short? Pick(short current) => Show(Color.FromColorIndex(ColorMethod.ByAci, current), withByLayer: false);

        public short? PickWithByLayer(short current)
        {
            Color start = current == MaterialColors.ByLayer ? Color.FromColorIndex(ColorMethod.ByLayer, MaterialColors.ByLayer)
                : current == MaterialColors.ByBlock ? Color.FromColorIndex(ColorMethod.ByBlock, MaterialColors.ByBlock)
                : Color.FromColorIndex(ColorMethod.ByAci, current);
            return Show(start, withByLayer: true);
        }

        private static short? Show(Color start, bool withByLayer)
        {
            var dialog = new Autodesk.AutoCAD.Windows.ColorDialog
            {
                Color = start,
                IncludeByBlockByLayer = withByLayer,
            };

            if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
            {
                return null;
            }

            Color picked = dialog.Color;
            if (withByLayer && picked.IsByLayer)
            {
                return MaterialColors.ByLayer;
            }

            if (withByLayer && picked.IsByBlock)
            {
                return MaterialColors.ByBlock;
            }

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
