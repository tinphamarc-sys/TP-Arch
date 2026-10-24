using System.Collections.Generic;
using System.Linq;
using TPArch.Plugin.Infrastructure;
using TPArch.UI.Mvvm;

namespace TPArch.Plugin.Views
{
    /// <summary>Dữ liệu cho tab "Trợ giúp" của palette.</summary>
    public sealed class HomeViewModel : ObservableObject
    {
        internal HomeViewModel(TpaHost host)
        {
            Version = "Phiên bản " + host.Version;
            Modules = host.DescribeModules().ToList();
            Failures = host.ModuleFailures.ToList();
            LogDirectory = SerilogLogger.LogDirectory;
        }

        public string Version { get; }

        public IReadOnlyList<string> Modules { get; }

        public IReadOnlyList<string> Failures { get; }

        public bool HasFailures => Failures.Count > 0;

        public string LogDirectory { get; }
    }
}
