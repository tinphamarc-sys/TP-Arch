using System;
using System.Globalization;
using System.Runtime.InteropServices;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.EditorInput;
using Autodesk.AutoCAD.Geometry;
using TPArch.Core.Geometry;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Cad.AutoCAD.Placement
{
    /// <summary>
    /// Điểm bản vẽ → điểm màn hình (pixel) để đặt ô gõ số ĐÈ lên số của dim tạm. Dùng chung tường / cửa / hốc / đồ nội thất (chuyển từ module Tường 23/12).
    /// <see cref="ViewWindow"/> do bộ nghe chuột của module Tường ghi (cửa sổ khung nhìn chuột vừa rê qua); chưa có → cửa sổ bản vẽ.
    /// </summary>
    public static class ScreenPoints
    {
        /// <summary>Cửa sổ khung nhìn bản vẽ nơi chuột vừa rê / bấm.</summary>
        public static IntPtr ViewWindow { get; set; }

        /// <summary>Điểm màn hình (pixel) của một điểm WCS trên khung nhìn đang dùng; null nếu không tính được.</summary>
        public static System.Windows.Point? Of(Document doc, Point3d wcs)
        {
            try
            {
                int viewport = Convert.ToInt32(AcApp.GetSystemVariable("CVPORT"), CultureInfo.InvariantCulture);
                System.Windows.Point client = doc.Editor.PointToScreen(wcs, viewport);
                var p = new NativePoint { X = (int)Math.Round(client.X), Y = (int)Math.Round(client.Y) };
                IntPtr view = ViewWindow != IntPtr.Zero && InDrawing(doc, ViewWindow) ? ViewWindow : doc.Window.Handle;
                return ClientToScreen(view, ref p) ? new System.Windows.Point(p.X, p.Y) : (System.Windows.Point?)null;
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Như <see cref="Of(Document, Point3d)"/>; không được thì lấy con trỏ chuột (đang ở <paramref name="cursorWcs"/>) làm mốc — lệch nếu OSNAP vừa hút điểm.</summary>
        public static System.Windows.Point? Of(Editor ed, Point3d wcs, Vector2 cursorWcs)
        {
            if (Of(ed.Document, wcs) is System.Windows.Point exact)
            {
                return exact;
            }

            try
            {
                if (!GetCursorPos(out NativePoint mouse))
                {
                    return null;
                }

                int viewport = Convert.ToInt32(AcApp.GetSystemVariable("CVPORT"), CultureInfo.InvariantCulture);
                System.Windows.Point target = ed.PointToScreen(wcs, viewport);
                System.Windows.Point at = ed.PointToScreen(cursorWcs.ToPoint3d(), viewport);
                return new System.Windows.Point(mouse.X + (target.X - at.X), mouse.Y + (target.Y - at.Y));
            }
            catch (System.Exception)
            {
                return null;
            }
        }

        /// <summary>Cửa sổ <paramref name="hwnd"/> là vùng vẽ của <paramref name="doc"/>.</summary>
        public static bool InDrawing(Document doc, IntPtr hwnd)
        {
            try
            {
                IntPtr view = doc.Window.Handle;
                return hwnd == view || IsChild(view, hwnd);
            }
            catch (System.Exception)
            {
                return false;
            }
        }

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsChild(IntPtr parent, IntPtr child);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ClientToScreen(IntPtr hwnd, ref NativePoint point);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorPos(out NativePoint point);

        [StructLayout(LayoutKind.Sequential)]
        private struct NativePoint
        {
            public int X;
            public int Y;
        }
    }
}
