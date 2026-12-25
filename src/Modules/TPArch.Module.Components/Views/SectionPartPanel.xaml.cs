using System;
using System.Collections.Generic;
using System.Windows.Controls;
using TPArch.Module.Components.ViewModels;
using TPArch.UI.Controls;
using TPArch.UI.QuickPanel;
using TPArch.UI.Shell;

namespace TPArch.Module.Components.Views
{
    /// <summary>Bảng nhỏ cấu kiện vẽ rời: nối hình có số (<c>DimFigure</c>) và hàng ô kiểu với <see cref="SectionPartViewModel"/>.</summary>
    public partial class SectionPartPanel : UserControl
    {
        /// <param name="types">Các ô kiểu + kiểu của cấu kiện đang hiện.</param>
        public SectionPartPanel(SectionPartViewModel viewModel, Func<(IReadOnlyList<QuickStripItem> Items, string CurrentId)> types)
        {
            if (viewModel is null)
            {
                throw new ArgumentNullException(nameof(viewModel));
            }

            InitializeComponent();
            DataContext = viewModel;
            var strip = new QuickStrip(string.Empty, types, viewModel.UseType);
            StripHost.Child = strip;
            viewModel.Loaded += (sender, args) => strip.Reload();
            foreach (DimFigure figure in new[] { FigureBox, DetailBox })
            {
                figure.NumberChanged += viewModel.SetNumber;
                figure.Entered += (sender, args) => QuickPanelWindow.FocusDrawing();
            }
        }

        /// <summary>Đang gõ dở một số → trả số cũ, true.</summary>
        public bool CancelTyping() => FigureBox.CancelTyping() || DetailBox.CancelTyping();

        private void OnDropDownClosed(object sender, EventArgs e) => QuickPanelWindow.FocusDrawing();
    }
}
