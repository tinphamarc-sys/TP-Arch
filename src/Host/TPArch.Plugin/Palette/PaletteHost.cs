using System;
using System.Collections.Generic;
using System.Linq;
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

        /// <summary>
        /// Tab GHÉP (V2 06/12, spec docs/specs/ui/free-drawing.md câu 1): nút dựng từ bảng Core CommandPlacements + khối module góp (ITpaHost.AddPaletteSection).
        /// Không mô tả dưới tên tab (chữ ít, icon trước) — dòng dưới tên chỉ còn ngữ cảnh đang vẽ / đang chọn.
        /// </summary>
        private static readonly (string Id, string Title, PaletteStage Stage, int Order)[] ComposedTabs =
        {
            (PaletteTabIds.Draw, "Vẽ", PaletteStage.Model, 30),
            (PaletteTabIds.Deploy, "Triển khai", PaletteStage.Drawings, 70),
            (PaletteTabIds.Schedules, "Thống kê", PaletteStage.Drawings, 90),
        };

        /// <summary>Ô của các chặng chưa làm (spec docs/specs/ui/README.md mục 2): tên, mô tả, việc sẽ có.</summary>
        private static readonly (string Id, string Title, string Subtitle, PaletteStage Stage, int Order, string[] Plan)[] PlannedSlots =
        {
            (PaletteTabIds.Publish, "Xuất bản", "Bộ bản vẽ trên Model, danh mục, in.", PaletteStage.Publish, 100, new[]
            {
                "Khung bản vẽ (khổ × tỷ lệ, khung tên tự điền từ Dự án).",
                "Bảng bộ bản vẽ: bấm một bản vẽ → Model zoom vừa khung; đánh số; danh mục bản vẽ.",
                "In hàng loạt PDF / máy in (cửa sổ in = khung).",
            }),
        };

        public static void Show(TpaHost host)
        {
            if (_palette is null)
            {
                _palette = Create(host);
            }

            _palette.Visible = true;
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

            foreach ((string id, string title, PaletteStage stage, int order) in ComposedTabs)
            {
                if (tabs.Any(t => t.Id == id))
                {
                    host.Logger.Warn($"Module đăng ký tab {id} trùng tab ghép — bỏ tab ghép.");
                    continue;
                }

                string tabId = id;
                tabs.Add(new ShellTab(tabId, title, string.Empty, stage, order, () => new CommandBar(
                    tabId,
                    host.PaletteSections,
                    command => host.Commands.Send(command),
                    (command, name) => ShortcutRules.Tooltip(ToolShortcuts.Current, command, name),
                    host.CommandStates,
                    (message, ex) => host.Logger.Error(message, ex))));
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
}
