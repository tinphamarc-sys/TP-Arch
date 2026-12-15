using System;
using System.IO;
using System.Runtime.InteropServices;

namespace TPArch.UI.Controls
{
    /// <summary>
    /// Hộp chọn THƯ MỤC chuẩn của Windows (IFileOpenDialog + FOS_PICKFOLDERS) — dùng được cả net48 lẫn net8, không cần WinForms (vd. chọn thư mục thư viện cửa
    /// TP_Doors trên Google Drive). Mở sẵn thư mục <c>initial</c> (nguyên tắc giao diện 13). Hủy → null.
    /// </summary>
    public static class FolderPicker
    {
        private const uint PickFolders = 0x20;
        private const uint ForceFileSystem = 0x40;
        private const uint FileSystemPath = 0x80058000;
        private const int Cancelled = unchecked((int)0x800704C7);

        public static string? Pick(IntPtr owner, string? initial, string title)
        {
            var dialog = (IFileOpenDialog)new FileOpenDialogCom();
            try
            {
                dialog.GetOptions(out uint options);
                dialog.SetOptions(options | PickFolders | ForceFileSystem);
                dialog.SetTitle(title ?? string.Empty);
                if (!string.IsNullOrWhiteSpace(initial) && Directory.Exists(initial))
                {
                    Guid shellItem = typeof(IShellItem).GUID;
                    try
                    {
                        SHCreateItemFromParsingName(initial!, IntPtr.Zero, ref shellItem, out IShellItem folder);
                        dialog.SetFolder(folder);
                    }
                    catch (COMException)
                    {
                        // thư mục không mở được — hộp mở chỗ mặc định
                    }
                }

                int result = dialog.Show(owner);
                if (result == Cancelled || result != 0)
                {
                    return null;
                }

                dialog.GetResult(out IShellItem item);
                item.GetDisplayName(FileSystemPath, out string path);
                return string.IsNullOrWhiteSpace(path) ? null : path;
            }
            finally
            {
                Marshal.ReleaseComObject(dialog);
            }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        private static extern void SHCreateItemFromParsingName(
            [MarshalAs(UnmanagedType.LPWStr)] string path, IntPtr bindContext, ref Guid riid, [MarshalAs(UnmanagedType.Interface)] out IShellItem item);

        [ComImport]
        [Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
        private class FileOpenDialogCom
        {
        }

        /// <summary>IFileOpenDialog (thứ tự hàm theo vtable: IModalWindow → IFileDialog; chỉ khai đến GetResult + phần sau không gọi).</summary>
        [ComImport]
        [Guid("d57c7288-d4ad-4768-be02-9d969532d960")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IFileOpenDialog
        {
            [PreserveSig]
            int Show(IntPtr parent);

            void SetFileTypes(uint count, IntPtr filters);

            void SetFileTypeIndex(uint index);

            void GetFileTypeIndex(out uint index);

            void Advise(IntPtr events, out uint cookie);

            void Unadvise(uint cookie);

            void SetOptions(uint options);

            void GetOptions(out uint options);

            void SetDefaultFolder(IShellItem item);

            void SetFolder(IShellItem item);

            void GetFolder(out IShellItem item);

            void GetCurrentSelection(out IShellItem item);

            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);

            void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);

            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);

            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);

            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);

            void GetResult(out IShellItem item);
        }

        [ComImport]
        [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
        [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IShellItem
        {
            void BindToHandler(IntPtr bindContext, ref Guid handler, ref Guid riid, out IntPtr result);

            void GetParent(out IShellItem parent);

            void GetDisplayName(uint kind, [MarshalAs(UnmanagedType.LPWStr)] out string name);

            void GetAttributes(uint mask, out uint attributes);

            void Compare(IShellItem other, uint hint, out int order);
        }
    }
}
