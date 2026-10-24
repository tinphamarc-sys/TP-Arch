using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Autodesk.AutoCAD.Runtime;
using TPArch.Core.Abstractions;

namespace TPArch.Plugin.Infrastructure
{
    /// <summary>
    /// Tìm và nạp các module TPArch.Module.*.dll nằm cùng thư mục với TPArch.Plugin.dll.
    ///  1. ExtensionLoader.Load: để AutoCAD quét và đăng ký [CommandMethod] trong DLL module.
    ///  2. Tìm lớp cài đặt ITpaModule, tạo instance, gọi Initialize theo Order.
    /// Một module lỗi KHÔNG làm hỏng các module khác: lỗi được ghi log và hiện trong TPA_DIAG.
    /// </summary>
    internal static class ModuleLoader
    {
        public const string ModuleFilePattern = "TPArch.Module.*.dll";

        public static void LoadAll(TpaHost host)
        {
            var modules = new List<ITpaModule>();

            foreach (string path in Directory.GetFiles(host.PluginDirectory, ModuleFilePattern).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
            {
                string fileName = Path.GetFileName(path);
                try
                {
                    ExtensionLoader.Load(path);
                    Assembly assembly = FindLoaded(path) ?? Assembly.LoadFrom(path);
                    modules.AddRange(CreateModules(assembly));
                    host.Logger.Info($"Đã nạp {fileName}.");
                }
                catch (System.Exception ex)
                {
                    host.Logger.Error($"Không nạp được {fileName}.", ex);
                    host.RecordFailure($"{fileName}: {ex.Message}");
                }
            }

            foreach (ITpaModule module in modules.OrderBy(m => m.Order))
            {
                try
                {
                    module.Initialize(host);
                    host.RegisterModule(module);
                    host.Logger.Info($"Module {module.Id} sẵn sàng.");
                }
                catch (System.Exception ex)
                {
                    host.Logger.Error($"Module {module.Id} lỗi khi khởi tạo.", ex);
                    host.RecordFailure($"{module.Id}: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// Lấy đúng bản assembly mà ExtensionLoader vừa nạp, để lệnh [CommandMethod] và instance module
        /// dùng chung một bản (tránh hai bản cùng DLL với static state tách rời).
        /// </summary>
        private static Assembly? FindLoaded(string path)
        {
            string fullPath = Path.GetFullPath(path);
            foreach (Assembly loaded in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (loaded.IsDynamic)
                {
                    continue;
                }

                string location;
                try
                {
                    location = loaded.Location;
                }
                catch (NotSupportedException)
                {
                    continue;
                }

                if (!string.IsNullOrEmpty(location) && string.Equals(Path.GetFullPath(location), fullPath, StringComparison.OrdinalIgnoreCase))
                {
                    return loaded;
                }
            }

            return null;
        }

        private static IEnumerable<ITpaModule> CreateModules(Assembly assembly)
        {
            Type[] types;
            try
            {
                types = assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                // Thường do thiếu DLL phụ thuộc: báo rõ DLL nào.
                string missing = string.Join("; ", ex.LoaderExceptions.Where(e => e != null).Select(e => e!.Message).Distinct());
                throw new InvalidOperationException($"Thiếu thành phần phụ thuộc: {missing}", ex);
            }

            foreach (Type type in types)
            {
                if (type.IsClass && !type.IsAbstract && typeof(ITpaModule).IsAssignableFrom(type) && type.GetConstructor(Type.EmptyTypes) != null)
                {
                    yield return (ITpaModule)Activator.CreateInstance(type)!;
                }
            }
        }
    }
}
