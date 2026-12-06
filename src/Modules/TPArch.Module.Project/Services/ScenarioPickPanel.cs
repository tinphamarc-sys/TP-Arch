using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.AutoCAD.ApplicationServices;
using TPArch.Core.Project;
using TPArch.Module.Project.ViewModels;
using TPArch.Module.Project.Views;
using TPArch.UI.QuickPanel;
using TPArch.UI.State;
using AcApp = Autodesk.AutoCAD.ApplicationServices.Application;

namespace TPArch.Module.Project.Services
{
    /// <summary>
    /// Mini panel Mặt bằng (V6-6): hiện TRONG lệnh <c>TPA_SCENARIO_VIEW</c> lúc hỏi điểm đặt — tick kịch bản (nhớ trên máy, khóa <see cref="TickKey"/>), ⚙ gửi từ khóa
    /// <see cref="TemplatesKeyword"/> vào lượt hỏi điểm (lệnh mở bảng Kịch bản rồi hỏi lại). Chỉ dùng trong lệnh, không theo dõi vùng chọn.
    /// </summary>
    internal sealed class ScenarioPickPanel : IDisposable
    {
        public const string TickKey = "views.scenario.ticks";

        /// <summary>Từ khóa toàn cục của lượt hỏi điểm (chữ tắt K).</summary>
        public const string TemplatesKeyword = "Templates";

        private const string PlanIcon = "M3,3 H17 V17 H3 Z M3,10 H10 V17 M10,3 V7";

        private readonly ScenarioPickViewModel _viewModel = new ScenarioPickViewModel();
        private QuickPanelWindow? _window;

        private readonly Document? _doc = AcApp.DocumentManager.MdiActiveDocument;

        public ScenarioPickPanel(int planCount)
        {
            _viewModel.PlanCount = planCount;
            _viewModel.Changed += (sender, args) =>
            {
                ToolState.SetString(TickKey, string.Join(",", _viewModel.CheckedIds));
                QuickPanelWindow.FocusDrawing();
            };
            _viewModel.TemplatesRequested += (sender, args) =>
            {
                Document? doc = AcApp.DocumentManager.MdiActiveDocument;
                if (doc != null && ReferenceEquals(doc, _doc) && _window?.IsVisible == true)
                {
                    doc.SendStringToExecute("_" + TemplatesKeyword + " ", true, false, false);
                }
            };
        }

        public IReadOnlyList<string> CheckedIds => _viewModel.CheckedIds;

        /// <summary>Nạp kịch bản (tick theo lần trước; chưa có → kịch bản đầu) rồi hiện cạnh con trỏ (chỗ kéo tới lần trước nếu có).</summary>
        public void Show(IReadOnlyList<ViewTemplate> templates)
        {
            string saved = ToolState.GetString(TickKey, string.Empty);
            var ticked = new HashSet<string>(saved.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal);
            if (!templates.Any(t => ticked.Contains(t.Id)) && templates.Count > 0)
            {
                ticked.Add(templates[0].Id);
            }

            _viewModel.Load(templates.Select(t => (t.Id, t.Name)), ticked);
            QuickPanelWindow window = Window();
            window.PositionKey = "scenario.pick";
            window.SetHeader("Mặt bằng", $"{_viewModel.PlanCount} mặt bằng đã chọn — tick kịch bản", PlanIcon);
            window.SetHints(new[] { ("K", "Sửa kịch bản"), ("Esc", "Hủy") });
            (int x, int y) = QuickPanelWindow.CursorPosition();
            IntPtr owner = IntPtr.Zero;
            try
            {
                owner = AcApp.MainWindow.Handle;
            }
            catch (System.Exception)
            {
                // Không lấy được cửa sổ chính.
            }

            window.ShowNear(owner, x, y);
        }

        public void Hide() => _window?.Hide();

        public void Dispose()
        {
            try
            {
                _window?.Close();
            }
            catch (InvalidOperationException)
            {
                // Đang đóng.
            }

            _window = null;
        }

        private QuickPanelWindow Window()
        {
            if (_window != null)
            {
                return _window;
            }

            var window = new QuickPanelWindow { PanelWidth = 248 };
            window.SetBody(new ScenarioPickQuickPanel(_viewModel));
            window.CloseRequested += (sender, args) =>
            {
                window.Hide();
                QuickPanelWindow.FocusDrawing();
            };
            _window = window;
            return window;
        }
    }
}
