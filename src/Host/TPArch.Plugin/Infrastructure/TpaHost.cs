using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TPArch.Core.Abstractions;

namespace TPArch.Plugin.Infrastructure
{
    /// <summary>
    /// Cài đặt <see cref="ITpaHost"/>: gom các tab palette, nút ribbon mà module đăng ký.
    /// Đây cũng là "composition root" — nơi duy nhất nối các thành phần với nhau (không dùng DI container, ADR-0004).
    /// </summary>
    internal sealed class TpaHost : ITpaHost
    {
        private readonly List<ITpaModule> _modules = new List<ITpaModule>();
        private readonly List<PaletteTabRegistration> _paletteTabs = new List<PaletteTabRegistration>();
        private readonly List<Func<object>> _paletteHeaderItems = new List<Func<object>>();
        private readonly List<Func<object>> _railItems = new List<Func<object>>();
        private readonly List<PaletteSectionRegistration> _paletteSections = new List<PaletteSectionRegistration>();
        private readonly List<PaletteCommandState> _commandStates = new List<PaletteCommandState>();
        private readonly List<RibbonButtonRegistration> _ribbonButtons = new List<RibbonButtonRegistration>();
        private readonly List<string> _moduleFailures = new List<string>();
        private readonly Dictionary<Type, object> _services = new Dictionary<Type, object>();

        public TpaHost(string pluginDirectory, ITpaLogger logger)
        {
            PluginDirectory = pluginDirectory;
            Logger = logger;
            Version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        }

        public string Version { get; }

        public string PluginDirectory { get; }

        public ITpaLogger Logger { get; }

        public ICommandSender Commands { get; } = new AcadCommandSender();

        public IReadOnlyList<ITpaModule> Modules => _modules;

        public IReadOnlyList<PaletteTabRegistration> PaletteTabs => _paletteTabs.OrderBy(t => t.Order).ToList();

        public IReadOnlyList<RibbonButtonRegistration> RibbonButtons => _ribbonButtons;

        /// <summary>Phần tử đầu khung palette module đăng ký (theo thứ tự nạp module).</summary>
        public IReadOnlyList<Func<object>> PaletteHeaderItems => _paletteHeaderItems;

        /// <summary>Nút module góp vào thanh icon dọc (dưới các ô tab).</summary>
        public IReadOnlyList<Func<object>> RailItems => _railItems;

        /// <summary>Khối module góp vào tab ghép (V2).</summary>
        public IReadOnlyList<PaletteSectionRegistration> PaletteSections => _paletteSections;

        /// <summary>Trạng thái nút lệnh của tab ghép (V2).</summary>
        public IReadOnlyList<PaletteCommandState> CommandStates => _commandStates;

        public IReadOnlyList<string> ModuleFailures => _moduleFailures;

        public void AddPaletteTab(PaletteTabRegistration tab) =>
            _paletteTabs.Add(tab ?? throw new ArgumentNullException(nameof(tab)));

        public void AddPaletteHeaderItem(Func<object> createView) =>
            _paletteHeaderItems.Add(createView ?? throw new ArgumentNullException(nameof(createView)));

        public void AddRailItem(Func<object> createView) =>
            _railItems.Add(createView ?? throw new ArgumentNullException(nameof(createView)));

        public void AddPaletteSection(PaletteSectionRegistration section) =>
            _paletteSections.Add(section ?? throw new ArgumentNullException(nameof(section)));

        public void AddCommandState(PaletteCommandState state) =>
            _commandStates.Add(state ?? throw new ArgumentNullException(nameof(state)));

        public void ShowPaletteTab(string tabId)
        {
            try
            {
                Palette.PaletteHost.Show(this);
                Palette.PaletteHost.Select(tabId);
            }
            catch (Exception ex)
            {
                Logger.Error("Không mở được tab " + tabId + ".", ex);
            }
        }

        public void AddRibbonButton(RibbonButtonRegistration button) =>
            _ribbonButtons.Add(button ?? throw new ArgumentNullException(nameof(button)));

        public void RegisterService<T>(T service)
            where T : class
        {
            if (service is null)
            {
                throw new ArgumentNullException(nameof(service));
            }

            if (_services.ContainsKey(typeof(T)))
            {
                Logger.Warn($"Dịch vụ {typeof(T).Name} được đăng ký lại — dùng bản mới.");
            }

            _services[typeof(T)] = service;
        }

        public T? GetService<T>()
            where T : class =>
            _services.TryGetValue(typeof(T), out object? service) ? (T)service : null;

        internal void RegisterModule(ITpaModule module) => _modules.Add(module);

        internal void RecordFailure(string message) => _moduleFailures.Add(message);

        internal IEnumerable<string> DescribeModules() =>
            _modules.Select(m => $"{m.DisplayName} ({m.Id}) — {m.GetType().Assembly.GetName().Version}");

        internal void TerminateModules()
        {
            foreach (ITpaModule module in _modules)
            {
                try
                {
                    module.Terminate();
                }
                catch (Exception ex)
                {
                    Logger.Error($"Lỗi khi dừng module {module.Id}.", ex);
                }
            }
        }
    }
}
