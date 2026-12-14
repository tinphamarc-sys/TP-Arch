using System;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Core.Persistence;
using TPArch.Core.Walls;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Ô chọn nhanh thư viện TP_Doors khi bấm ô mẫu MB / MD / MC trên mini panel cửa (spec walls/door-folder-library.md câu 4) — đăng ký vào
    /// <c>DoorSamplePicker.Library</c> nên cả cửa tool vẽ lẫn cửa nền đối tác đều có: ô hiện cạnh panel cùng lúc với dòng lệnh bấm / quét nét.
    /// </summary>
    internal static class DoorLibraryQuickPick
    {
        public static IDisposable? Open(string view, Action<DoorSample> chosen)
        {
            var service = new DoorLibraryService(WallsRuntime.Library);
            var model = new DoorLibraryPickerModel(view, service.Items(view), service.Groups(view));
            model.Chosen = entry =>
            {
                if (SampleOf(entry, view) is DoorSample sample)
                {
                    chosen(JsonCodec.Deserialize<DoorSample>(JsonCodec.Serialize(sample))); // bản chép: lệnh ghi cỡ cửa vào mẫu
                }
            };
            model.OpenLibrary = () => CommandInvoker.Send(WallCommandNames.DoorLibrary); // hủy lời nhắc chọn nét, mở Thư viện
            IntPtr owner = IntPtr.Zero;
            try
            {
                owner = AcApp.MainWindow.Handle;
            }
            catch (System.Exception)
            {
                // không lấy được cửa sổ chính — ô vẫn mở (chủ = mini panel)
            }

            return DoorLibraryPicker.Open(model, owner);
        }

        private static DoorSample? SampleOf(DoorLibraryEntry entry, string view) =>
            view == DoorViewKind.Plan ? entry.Plan : view == DoorViewKind.Section ? entry.Cut : entry.Elevation;
    }
}
