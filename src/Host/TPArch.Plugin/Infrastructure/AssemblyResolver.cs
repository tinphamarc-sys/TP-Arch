using System;
using System.IO;
using System.Reflection;

namespace TPArch.Plugin.Infrastructure
{
    /// <summary>
    /// Giúp .NET tìm DLL phụ thuộc của TP-Arch trong thư mục plugin.
    /// Plugin AutoCAD không có file .config riêng nên không dùng được binding redirect; khi một DLL
    /// được yêu cầu với phiên bản khác bản đi kèm, ta trả về bản trong thư mục plugin (nếu có).
    /// Chỉ xử lý DLL thực sự nằm trong thư mục của mình — không can thiệp DLL của AutoCAD hay plugin khác.
    /// </summary>
    internal static class AssemblyResolver
    {
        private static string? _directory;
        private static bool _registered;

        public static void Register(string pluginDirectory)
        {
            if (_registered)
            {
                return;
            }

            _directory = pluginDirectory;
            AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
            _registered = true;
        }

        private static Assembly? OnAssemblyResolve(object? sender, ResolveEventArgs args)
        {
            if (_directory is null)
            {
                return null;
            }

            string? simpleName = new AssemblyName(args.Name).Name;
            if (string.IsNullOrEmpty(simpleName))
            {
                return null;
            }

            string candidate = Path.Combine(_directory, simpleName + ".dll");
            return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
        }
    }
}
