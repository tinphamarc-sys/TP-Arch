using System;
using System.IO;
using System.Runtime.InteropServices;

namespace TPArch.Cad.AutoCAD
{
    /// <summary>
    /// Xóa file của người dùng (template, bộ tiêu chuẩn…) vào Thùng rác Windows — lỡ tay còn lấy lại được. Ổ không có thùng rác → xóa thẳng.
    /// Dùng chung (trước 16/12 nằm riêng trong ProjectTemplateLibrary).
    /// </summary>
    public static class RecycleBin
    {
        private const int FoDelete = 3;

        private const ushort FofSilentUndo = 0x0004 | 0x0010 | 0x0040 | 0x0400; // FOF_SILENT | FOF_NOCONFIRMATION | FOF_ALLOWUNDO | FOF_NOERRORUI

        /// <summary>Đưa file vào Thùng rác; không được → xóa thẳng. File không có → không làm gì.</summary>
        public static void Delete(string path)
        {
            if (!File.Exists(path))
            {
                return;
            }

            if (!TryRecycle(path))
            {
                File.Delete(path);
            }
        }

        /// <summary>Đưa file vào Thùng rác; không được (ổ không có thùng rác…) → false để bên gọi tự xử lý.</summary>
        public static bool TryRecycle(string path)
        {
            try
            {
                var operation = new FileOperation { Function = FoDelete, From = path + "\0\0", Flags = FofSilentUndo };
                return SHFileOperation(ref operation) == 0 && !File.Exists(path);
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException)
            {
                return false;
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct FileOperation
        {
            public IntPtr Window;
            public int Function;
            public string From;
            public string? To;
            public ushort Flags;
            public bool Aborted;
            public IntPtr NameMappings;
            public string? ProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperation(ref FileOperation operation);
    }
}
