using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.AutoCAD.Windows;
using TPArch.Cad.AutoCAD;
using TPArch.Cad.AutoCAD.Shortcuts;
using TPArch.Core.Abstractions;
using TPArch.Core.Feedback;
using TPArch.Core.Palette;
using TPArch.Core.Shortcuts;
using TPArch.Plugin.Infrastructure;
using TPArch.Plugin.Views;
using TPArch.UI.Shell;
using TPArch.UI.Themes;

namespace TPArch.Plugin.Palette
{
    /// <summary>
    /// Palette TP-Arch: một PaletteSet, MỘT trang = khung <see cref="TpaShell"/> (thanh icon theo quy trình, ADR-0007).
    /// Module đăng ký tab theo mã ô (<see cref="PaletteTabIds"/>); ô chưa có module điền → trang "sắp có".
    /// GUID cố định để AutoCAD nhớ vị trí / dock giữa các phiên. KHÔNG đổi GUID này.
    /// </summary>
    internal static class PaletteHost
    {
        private static readonly Guid PaletteId = new Guid("CBFBF4A4-13BC-45D0-BBEF-FC900438CDDC");
        private static PaletteSet? _palette;
        private static ShellViewModel? _shell;
        private static bool _restoring;
        private static DispatcherTimer? _sizeTimer;
        private static (int Width, int Height)? _pendingSize;
        private static DispatcherTimer? _restoreTimer;
        private static readonly PaletteResizeGuard Guard = new PaletteResizeGuard();
        private static readonly Stopwatch Clock = Stopwatch.StartNew();

        /// <summary>
        /// Tab GHÉP (V2 06/12; tab mới 24/12 — ADR-0035, spec docs/specs/ui/picture-tabs.md): nút dựng từ bảng Core CommandPlacements + khối module góp
        /// (ITpaHost.AddPaletteSection). Contents = chú thích rê chuột trên thanh tab (tab có gì) — không hiện dòng mô tả nào trên trang.
        /// </summary>
        private static readonly (string Id, string Title, string Contents, PaletteStage Stage, int Order)[] ComposedTabs =
        {
            (PaletteTabIds.Draw, "Kiến trúc", "Tường, cửa, cột, dầm, sàn", PaletteStage.Model, 30),
            (PaletteTabIds.Interior, "Nội thất", "Phòng, đồ đạc, len, trần", PaletteStage.Model, 40),
            (PaletteTabIds.Deploy, "Bản vẽ", "Mặt bằng, mặt cắt, mặt đứng, triển khai phòng", PaletteStage.Drawings, 70),
            (PaletteTabIds.Notes, "Ghi chú", "Dim, cos, tag", PaletteStage.Drawings, 80),
            (PaletteTabIds.Schedules, "Thống kê", "Bảng khối lượng", PaletteStage.Drawings, 90),
        };

        /// <summary>Ô của các chặng chưa làm (spec docs/specs/ui/README.md mục 2): tên, mô tả, việc sẽ có.</summary>
        private static readonly (string Id, string Title, string Subtitle, PaletteStage Stage, int Order, string[] Plan)[] PlannedSlots =
        {
            (PaletteTabIds.Publish, "Hồ sơ", "Khung tên, danh sách tờ, danh mục", PaletteStage.Publish, 100, new[]
            {
                "Khung bản vẽ (khổ × tỷ lệ, khung tên tự điền từ Dự án).",
                "Bảng bộ bản vẽ: bấm một bản vẽ → Model zoom vừa khung; đánh số; danh mục bản vẽ.",
                "In hàng loạt PDF / máy in (cửa sổ in = khung).",
            }),
        };

        public static void Show(TpaHost host)
        {
            bool created = false;
            if (_palette is null)
            {
                _palette = Create(host);
                created = true;
            }

            _palette.Visible = true;
            if (created)
            {
                RestoreSize(host);
                _palette.SizeChanged += (_, e) => OnSizeChanged(host, e);
                Autodesk.AutoCAD.ApplicationServices.Application.SystemVariableChanged += (_, e) => OnSystemVariableChanged(host, e);
            }
        }

        /// <summary>
        /// Vào / ra Block Editor, REFEDIT, đổi workspace → AutoCAD xếp lại palette (người dùng 19/12: palette bị đẩy xuống, nới rộng, thoát ra vẫn to).
        /// Sự kiện chỉ ghi nhớ + hẹn đặt lại cỡ người dùng lúc rảnh (quy tắc 33).
        /// </summary>
        private static void OnSystemVariableChanged(TpaHost host, SystemVariableChangedEventArgs e)
        {
            if (!PaletteResizeGuard.IsLayoutVariable(e.Name))
            {
                return;
            }

            Guard.LayoutChanged(Clock.ElapsedMilliseconds);
            ScheduleRestore(host);
        }

        /// <summary>Hẹn đặt lại cỡ người dùng sau khi AutoCAD xếp xong (gom mọi sự kiện trong 300 ms).</summary>
        private static void ScheduleRestore(TpaHost host)
        {
            if (_restoreTimer is null)
            {
                _restoreTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
                _restoreTimer.Tick += (_, __) =>
                {
                    _restoreTimer?.Stop();
                    RestoreSize(host, Guard);
                };
            }

            _restoreTimer.Stop();
            _restoreTimer.Start();
        }

        /// <summary>
        /// Đặt lại cỡ người dùng kéo lần trước (ui.json — người dùng chốt 17/12): dock → chỉ bề rộng (bề cao do AutoCAD theo cửa sổ), nổi → rộng × cao.
        /// GUID của PaletteSet không giữ bề rộng ổn định giữa các phiên nên tool tự nhớ.
        /// </summary>
        private static void RestoreSize(TpaHost host, PaletteResizeGuard? guard = null)
        {
            PaletteSet? palette = _palette;
            if (palette is null)
            {
                return;
            }

            ShellPreferences preferences = ShellPreferences.Current;
            try
            {
                _restoring = true;
                DockSides dock = palette.Dock;
                bool docked = dock != DockSides.None;
                System.Drawing.Size current = palette.Size;
                (int Width, int Height)? size = PaletteSizeMemory.Restore(
                    docked ? preferences.PaletteDockedWidth : preferences.PaletteWidth,
                    docked ? (current.Height > 0 ? current.Height : (int?)null) : preferences.PaletteHeight,
                    palette.MinimumSize.Width,
                    palette.MinimumSize.Height,
                    PaletteNativeMethods.GetSystemMetrics(PaletteNativeMethods.SmCxVirtualScreen),
                    PaletteNativeMethods.GetSystemMetrics(PaletteNativeMethods.SmCyVirtualScreen));
                if (size is null || (size.Value.Width == current.Width && size.Value.Height == current.Height))
                {
                    return;
                }

                // AutoCAD vừa tự đổi cỡ: đặt lại tối đa vài lần mỗi đợt — AutoCAD không chịu thì thôi, không giằng co.
                if (guard != null && !guard.TryRestore(Clock.ElapsedMilliseconds))
                {
                    return;
                }

                var target = new System.Drawing.Size(size.Value.Width, size.Value.Height);
                palette.Size = target;
                if (docked && palette.Size.Width != target.Width)
                {
                    // Palette đang dock bỏ qua Size → thả nổi, đặt cỡ, dock lại đúng phía cũ.
                    palette.Dock = DockSides.None;
                    palette.Size = target;
                    palette.Dock = dock;
                }
            }
            catch (Exception ex)
            {
                host.Logger.Error("Không đặt lại được cỡ palette TP-Arch.", ex);
            }
            finally
            {
                _restoring = false;
            }
        }

        /// <summary>Người dùng kéo cỡ palette → ghi ui.json sau khi thả tay (gom các lần đổi liên tục trong 400 ms; sự kiện chỉ ghi nhớ — quy tắc 33).</summary>
        private static void OnSizeChanged(TpaHost host, PaletteSetSizeEventArgs e)
        {
            if (_restoring)
            {
                return;
            }

            // Người dùng kéo = đang giữ chuột; không giữ chuột mà đang có lệnh / AutoCAD vừa xếp lại palette → cỡ của AutoCAD: không ghi, đặt lại cỡ người dùng.
            bool user = Guard.OnResize(
                Clock.ElapsedMilliseconds,
                PaletteNativeMethods.MouseDown(),
                !Equals(Convert.ToInt32(AcadEnvironment.SafeGetSystemVariable("CMDACTIVE") ?? 0), 0));
            if (!user)
            {
                ScheduleRestore(host);
            }

            _pendingSize = (e.Width, e.Height);
            if (_sizeTimer is null)
            {
                _sizeTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
                _sizeTimer.Tick += (_, __) =>
                {
                    _sizeTimer?.Stop();
                    SaveSize(host);
                };
            }

            _sizeTimer.Stop();
            _sizeTimer.Start();
        }

        private static void SaveSize(TpaHost host)
        {
            PaletteSet? palette = _palette;
            bool save = Guard.TakeSave();
            if (palette is null || _pendingSize is null)
            {
                return;
            }

            if (!save)
            {
                // Đợt đổi cỡ có phần AutoCAD tự làm (Block Editor…) — không ghi đè cỡ người dùng.
                _pendingSize = null;
                return;
            }

            try
            {
                (int width, int height) = _pendingSize.Value;
                _pendingSize = null;
                ShellPreferences preferences = ShellPreferences.Current;
                if (palette.Dock != DockSides.None)
                {
                    // Dock: chỉ bề rộng là của người dùng (bề cao theo cửa sổ AutoCAD).
                    if (!PaletteSizeMemory.ShouldSave(preferences.PaletteDockedWidth, 1, width, 1))
                    {
                        return;
                    }

                    preferences.PaletteDockedWidth = width;
                }
                else
                {
                    if (!PaletteSizeMemory.ShouldSave(preferences.PaletteWidth, preferences.PaletteHeight, width, height))
                    {
                        return;
                    }

                    preferences.PaletteWidth = width;
                    preferences.PaletteHeight = height;
                }

                preferences.Save();
                Guard.UserResized();
            }
            catch (Exception ex)
            {
                host.Logger.Error("Không ghi được cỡ palette TP-Arch.", ex);
            }
        }

        /// <summary>Chọn tab theo mã (palette phải đã tạo — gọi sau <see cref="Show"/>).</summary>
        public static bool Select(string tabId) => _shell?.SelectById(CommandPlacements.CurrentTab(tabId)) ?? false;

        private static PaletteSet Create(TpaHost host)
        {
            // Theme: lựa chọn của người dùng (tối / GitHub / sáng); chưa chọn → theo theme AutoCAD (COLORTHEME 1 = sáng, còn lại = tối).
            ShellPreferences preferences = ShellPreferences.Current;
            string theme = string.IsNullOrWhiteSpace(preferences.Theme)
                ? (Equals(Convert.ToInt32(AcadEnvironment.SafeGetSystemVariable("COLORTHEME") ?? 0), 1) ? ThemeIds.Light : ThemeIds.Dark)
                : ThemeIds.Normalize(preferences.Theme);
            TpaPalette.Apply(theme);

            var tabs = new List<ShellTab>();
            foreach (PaletteTabRegistration registration in host.PaletteTabs)
            {
                if (tabs.Any(t => t.Id == registration.Id))
                {
                    host.Logger.Warn($"Hai module cùng đăng ký ô '{registration.Id}' — bỏ ô sau ({registration.Title}).");
                    continue;
                }

                PaletteTabRegistration captured = registration;
                tabs.Add(new ShellTab(captured.Id, captured.Title, captured.Subtitle, captured.Stage, captured.Order, () =>
                {
                    object view = captured.CreateView();
                    if (!(view is System.Windows.UIElement))
                    {
                        host.Logger.Warn($"Tab '{captured.Title}' không trả về WPF UIElement.");
                    }

                    return view;
                }));
            }

            CommandTiles.Configure(
                command => host.Commands.Send(command),
                (command, name) => ShortcutRules.Tooltip(ToolShortcuts.Current, command, name),
                host.CommandStates);
            foreach ((string id, string title, string contents, PaletteStage stage, int order) in ComposedTabs)
            {
                if (tabs.Any(t => t.Id == id))
                {
                    host.Logger.Warn($"Module đăng ký tab {id} trùng tab ghép — bỏ tab ghép.");
                    continue;
                }

                string tabId = id;
                tabs.Add(new ShellTab(tabId, title, contents, stage, order,
                    () => new CommandBar(tabId, host.PaletteSections, (message, ex) => host.Logger.Error(message, ex))));
            }

            foreach (var slot in PlannedSlots.Where(s => tabs.All(t => t.Id != s.Id)))
            {
                var plan = slot.Plan;
                tabs.Add(new ShellTab(slot.Id, slot.Title, slot.Subtitle, slot.Stage, slot.Order,
                    () => ShellPlaceholder.Create(slot.Title, plan), isPlaceholder: true));
            }

            // Thiết lập (bánh răng) luôn ở đáy: thư mục TP Arch (ADR-0031) + phiên bản, module đã nạp, lỗi nạp module. Trước 16/12 tên "Trợ giúp".
            tabs.Add(new ShellTab(PaletteTabIds.Help, "Thiết lập", string.Empty, PaletteStage.Footer, 210,
                () => new HomeView(new HomeViewModel(host))));

            var palette = new PaletteSet("TP-Arch", "TPA_PALETTE", PaletteId)
            {
                Style = PaletteSetStyles.ShowPropertiesMenu
                      | PaletteSetStyles.ShowAutoHideButton
                      | PaletteSetStyles.ShowCloseButton,
                MinimumSize = new System.Drawing.Size(300, 480),
                DockEnabled = DockSides.Left | DockSides.Right,
                KeepFocus = true,
            };

            var headerItems = new List<object>();
            foreach (Func<object> create in host.PaletteHeaderItems)
            {
                try
                {
                    headerItems.Add(create());
                }
                catch (Exception ex)
                {
                    host.Logger.Error("Không tạo được phần tử đầu khung palette.", ex);
                }
            }

            var railItems = new List<object>();
            foreach (Func<object> create in host.RailItems)
            {
                try
                {
                    railItems.Add(create());
                }
                catch (Exception ex)
                {
                    host.Logger.Error("Không tạo được nút thanh icon dọc.", ex);
                }
            }

            try
            {
                _shell = new ShellViewModel(tabs, host.Commands, preferences, headerItems, railItems);
                palette.AddVisual("TP-Arch", new TpaShell(_shell));
            }
            catch (Exception ex)
            {
                host.Logger.Error("Không tạo được khung palette TP-Arch.", ex);
            }

            return palette;
        }
    }

    internal static class PaletteNativeMethods
    {
        internal const int SmCxVirtualScreen = 78;
        internal const int SmCyVirtualScreen = 79;

        /// <summary>Cỡ màn hình ảo (pixel) — kẹp cỡ palette đã lưu khi ui.json chép từ máy màn hình to sang máy nhỏ.</summary>
        [DllImport("user32.dll")]
        internal static extern int GetSystemMetrics(int index);

        private const int VkLButton = 0x01;
        private const int VkRButton = 0x02;

        /// <summary>Đang giữ chuột (nút vật lý trái / phải — chuột tay trái đảo nút) = người dùng đang kéo cỡ palette.</summary>
        internal static bool MouseDown() => (GetAsyncKeyState(VkLButton) & 0x8000) != 0 || (GetAsyncKeyState(VkRButton) & 0x8000) != 0;

        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int key);
    }
}
