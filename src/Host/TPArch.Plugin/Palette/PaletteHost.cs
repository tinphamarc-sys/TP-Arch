using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.Windows;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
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

        /// <summary>Ô của các chặng chưa làm (spec docs/specs/ui/README.md mục 2): tên, mô tả, việc sẽ có.</summary>
        private static readonly (string Id, string Title, string Subtitle, PaletteStage Stage, int Order, string[] Plan)[] PlannedSlots =
        {
            (PaletteTabIds.Components, "Cấu kiện", "Cột, dầm, vách, sàn, lanh tô, giằng, móng.", PaletteStage.Model, 50, new[]
            {
                "Kiểu cột / dầm / vách / sàn có tên, thư viện cấu kiện.",
                "Cột tại giao trục (bấm hoặc quét vùng), dầm theo trục, sàn theo vùng tường.",
                "Lanh tô tự theo cửa, trim giao dầm.",
            }),
            (PaletteTabIds.Interior, "Nội thất", "Phòng, hoàn thiện, đồ nội thất.", PaletteStage.Model, 60, new[]
            {
                "Phòng: bấm trong vùng tường → tên, diện tích, cos sàn.",
                "Hoàn thiện sàn / trần / tường theo phòng.",
                "Thư viện đồ nội thất, đặt bám tường.",
            }),
            (PaletteTabIds.Schedules, "Thống kê", "Bảng cửa, tường, phòng, khối lượng.", PaletteStage.Drawings, 90, new[]
            {
                "Thống kê tường T1..Tn, cửa, phòng.",
                "Khối lượng xây, trát, bê tông, ván khuôn → bảng CAD / Excel / dự toán.",
            }),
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
        public static bool Select(string tabId) => _shell?.SelectById(tabId) ?? false;

        private static PaletteSet Create(TpaHost host)
        {
            // Chế độ sáng / tối: lựa chọn của người dùng, chưa chọn → theo theme AutoCAD (COLORTHEME 1 = sáng).
            ShellPreferences preferences = ShellPreferences.Current;
            bool dark = preferences.Theme switch
            {
                "light" => false,
                "dark" => true,
                _ => !Equals(Convert.ToInt32(AcadEnvironment.SafeGetSystemVariable("COLORTHEME") ?? 0), 1),
            };
            TpaPalette.Apply(dark);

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

            foreach (var slot in PlannedSlots.Where(s => tabs.All(t => t.Id != s.Id)))
            {
                var plan = slot.Plan;
                tabs.Add(new ShellTab(slot.Id, slot.Title, slot.Subtitle, slot.Stage, slot.Order,
                    () => ShellPlaceholder.Create(slot.Title, plan), isPlaceholder: true));
            }

            // Trợ giúp luôn ở đáy: phiên bản, module đã nạp, lỗi nạp module.
            tabs.Add(new ShellTab(PaletteTabIds.Help, "Trợ giúp", "Phiên bản, module đã nạp, nhật ký lỗi.", PaletteStage.Footer, 210,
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

            try
            {
                _shell = new ShellViewModel(tabs, host.Commands, preferences, headerItems);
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
