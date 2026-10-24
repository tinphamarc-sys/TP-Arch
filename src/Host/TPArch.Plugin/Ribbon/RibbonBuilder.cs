using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using Autodesk.Windows;
using TPArch.Cad.AutoCAD;
using TPArch.Core.Abstractions;
using TPArch.Plugin.Infrastructure;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Plugin.Ribbon
{
    /// <summary>
    /// Dựng tab ribbon "TP-Arch" bằng code (không cần file CUIX).
    ///  - Dựng ở sự kiện Idle đầu tiên vì lúc Initialize ribbon có thể chưa sẵn sàng.
    ///  - Dựng lại khi đổi workspace (WSCURRENT) vì AutoCAD xóa tab tự thêm khi nạp workspace.
    /// Mọi nút chỉ gọi lệnh qua <see cref="CommandInvoker"/>.
    /// </summary>
    internal static class RibbonBuilder
    {
        private const string TabId = "TPA_RIBBON_TAB";
        private static TpaHost? _host;
        private static bool _subscribed;

        public static void ScheduleBuild(TpaHost host)
        {
            _host = host;
            AcApp.Idle += OnIdle;

            if (!_subscribed)
            {
                AcApp.SystemVariableChanged += OnSystemVariableChanged;
                _subscribed = true;
            }
        }

        private static void OnIdle(object? sender, EventArgs e)
        {
            AcApp.Idle -= OnIdle;

            if (ComponentManager.Ribbon is null)
            {
                // Ribbon chưa được tạo (vd. người dùng tắt ribbon): chờ tới khi nó xuất hiện.
                ComponentManager.ItemInitialized += OnRibbonItemInitialized;
                return;
            }

            Build();
        }

        private static void OnRibbonItemInitialized(object? sender, RibbonItemEventArgs e)
        {
            if (ComponentManager.Ribbon is null)
            {
                return;
            }

            ComponentManager.ItemInitialized -= OnRibbonItemInitialized;
            Build();
        }

        private static void OnSystemVariableChanged(object? sender, SystemVariableChangedEventArgs e)
        {
            if (_host != null && string.Equals(e.Name, "WSCURRENT", StringComparison.OrdinalIgnoreCase))
            {
                ScheduleBuild(_host);
            }
        }

        private static void Build()
        {
            RibbonControl? ribbon = ComponentManager.Ribbon;
            TpaHost? host = _host;
            if (ribbon is null || host is null)
            {
                return;
            }

            try
            {
                RibbonTab? existing = ribbon.Tabs.FirstOrDefault(t => t.Id == TabId);
                if (existing != null)
                {
                    ribbon.Tabs.Remove(existing);
                }

                var tab = new RibbonTab { Title = "TP-Arch", Id = TabId };
                ribbon.Tabs.Add(tab);

                AddPanel(tab, "Chung", new[]
                {
                    new RibbonButtonRegistration("Chung", "Bảng công cụ", "TPA_PALETTE", "Mở bảng công cụ TP-Arch"),
                    new RibbonButtonRegistration("Chung", "Chẩn đoán", "TPA_DIAG", "In thông tin môi trường để gửi kèm khi báo lỗi"),
                });

                foreach (IGrouping<string, RibbonButtonRegistration> group in host.RibbonButtons.GroupBy(b => b.Panel))
                {
                    AddPanel(tab, group.Key, group);
                }
            }
            catch (Exception ex)
            {
                host.Logger.Error("Không dựng được ribbon TP-Arch.", ex);
            }
        }

        private static void AddPanel(RibbonTab tab, string title, IEnumerable<RibbonButtonRegistration> buttons)
        {
            var source = new RibbonPanelSource { Title = title };
            foreach (RibbonButtonRegistration button in buttons)
            {
                source.Items.Add(new RibbonButton
                {
                    Id = "TPA_BTN_" + button.CommandName,
                    Text = button.Text,
                    ShowText = true,
                    ShowImage = false,
                    Size = RibbonItemSize.Large,
                    Orientation = System.Windows.Controls.Orientation.Vertical,
                    ToolTip = button.Tooltip ?? button.Text,
                    CommandParameter = button.CommandName,
                    CommandHandler = SendCommandHandler.Instance,
                });
            }

            tab.Panels.Add(new RibbonPanel { Source = source });
        }

        /// <summary>Nhận nút ribbon được bấm, gửi lệnh trong CommandParameter.</summary>
        private sealed class SendCommandHandler : System.Windows.Input.ICommand
        {
            public static readonly SendCommandHandler Instance = new SendCommandHandler();

            public event EventHandler? CanExecuteChanged
            {
                add { }
                remove { }
            }

            public bool CanExecute(object? parameter) => true;

            public void Execute(object? parameter)
            {
                if (parameter is RibbonCommandItem item && item.CommandParameter is string commandName)
                {
                    CommandInvoker.Send(commandName);
                }
            }
        }
    }
}
