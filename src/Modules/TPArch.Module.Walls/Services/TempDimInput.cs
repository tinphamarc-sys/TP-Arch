using System;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Geometry;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Placement;
using TPArch.Core.Geometry;
using TPArch.Core.Walls;
using TPArch.UI.QuickPanel;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Walls.Services
{
    /// <summary>
    /// Gõ số trực tiếp trên dim tạm như Revit (R2f, góp ý 20/10 — KHÔNG đặt ô số trên mini panel): khi đang chọn tường / cửa, không có lệnh —
    ///  - bấm chuột TRÚNG SỐ dim trên vùng vẽ → không chọn lại đối tượng; dim đó tô cam + ô gõ số (<see cref="DimInputBox"/>) hiện đè lên số;
    ///  - Tab (phím đang ở vùng vẽ) → dim kế tiếp; trong ô số Tab cũng sang dim kế.
    /// Enter = dời đối tượng (lệnh TPA_WALL_QUICKEDIT / TPA_OPENING_QUICKEDIT, một bước UNDO).
    /// </summary>
    internal sealed class TempDimInput : IDisposable
    {
        private const int WmKeyDown = 0x0100;
        private const int WmLButtonDown = 0x0201;
        private const int WmMouseMove = 0x0200;
        private const int VkTab = 0x09;

        private int _next;

        /// <summary>Bộ dim lần Tab trước — bộ dim đổi (chọn đối tượng khác, vừa sửa xong) thì Tab đầu tiên mở lại dim ĐẦU (F 131).</summary>
        private object? _nextFor;
        private bool _disposed;

        public TempDimInput()
        {
            AcApp.PreTranslateMessage += OnPreTranslateMessage;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            DimInputBox.Close();
            try
            {
                AcApp.PreTranslateMessage -= OnPreTranslateMessage;
            }
            catch (System.Exception)
            {
                // AutoCAD đang đóng.
            }
        }

        private static bool Editing() => TempDimDisplay.External != null || WallsRuntime.Panel?.IsEditing == true || WallsRuntime.DoorPanel?.IsEditing == true;

        private void OnPreTranslateMessage(object sender, PreTranslateMessageEventArgs e)
        {
            int message = e.Message.message;
            if (message == WmMouseMove)
            {
                Document? active = AcApp.DocumentManager.MdiActiveDocument;
                if (active != null && ScreenPoints.InDrawing(active, e.Message.hwnd))
                {
                    ScreenPoints.ViewWindow = e.Message.hwnd;
                }

                return;
            }

            if ((message != WmKeyDown && message != WmLButtonDown) || TempDimDisplay.Dims.Count == 0 || DimInputBox.IsOpen)
            {
                return;
            }

            Document? doc = AcApp.DocumentManager.MdiActiveDocument;
            if (doc is null || !string.IsNullOrEmpty(doc.CommandInProgress) || !Editing())
            {
                return;
            }

            if (message == WmKeyDown)
            {
                // Tab chỉ khi phím đang ở vùng vẽ (không phải ô nhập của palette / mini panel).
                if (e.Message.wParam.ToInt32() != VkTab || System.Windows.Input.Keyboard.FocusedElement != null)
                {
                    return;
                }

                e.Handled = true;
                if (!ReferenceEquals(_nextFor, TempDimDisplay.Dims))
                {
                    _next = 0; // bộ dim mới (lỗi 28/10: Tab mở dim giữa chừng của đối tượng chọn trước)
                }

                Open(doc, _next % TempDimDisplay.Dims.Count);
                return;
            }

            // Chuột: chỉ khi bấm trong cửa sổ bản vẽ, trúng số dim.
            if (!ScreenPoints.InDrawing(doc, e.Message.hwnd) || !(WallSelectionWatcher.LastPoint is Point3d point))
            {
                return;
            }

            ScreenPoints.ViewWindow = e.Message.hwnd;
            int hit = TempDimDisplay.HitTest(point);
            if (hit >= 0)
            {
                e.Handled = true;
                Open(doc, hit);
            }
        }

        /// <summary>Tô dim + mở ô gõ số đè lên số của dim đó.</summary>
        private void Open(Document doc, int index)
        {
            if (index < 0 || index >= TempDimDisplay.Dims.Count)
            {
                return;
            }

            _next = index + 1;
            _nextFor = TempDimDisplay.Dims;
            TempDim dim = TempDimDisplay.Dims[index];
            Vector2 label = TempDimDisplay.LabelPoint(dim, TempDimDisplay.TextHeight);
            if (!(ScreenPoints.Of(doc, label.ToPoint3d()) is System.Windows.Point screen))
            {
                return;
            }

            IntPtr owner;
            try
            {
                owner = AcApp.MainWindow.Handle;
            }
            catch (System.Exception)
            {
                return;
            }

            TempDimDisplay.SetActive(index);
            Action<int, double>? external = TempDimDisplay.External;
            bool wall = WallsRuntime.Panel?.IsEditing == true;
            DimInputBox.Show(
                owner,
                screen.X,
                screen.Y,
                dim.Text,
                value =>
                {
                    if (external != null)
                    {
                        external(index, value); // bộ dim của module khác (nét trần — ITempDimEditor)
                    }
                    else if (wall)
                    {
                        WallsRuntime.Panel?.CommitDim(index, value);
                    }
                    else
                    {
                        WallsRuntime.DoorPanel?.CommitDim(index, value);
                    }
                },
                () => Open(doc, (index + 1) % Math.Max(TempDimDisplay.Dims.Count, 1)),
                () => TempDimDisplay.SetActive(-1));
        }
    }
}
