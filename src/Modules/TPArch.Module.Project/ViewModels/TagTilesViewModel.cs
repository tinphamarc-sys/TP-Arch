using System;
using System.Collections.ObjectModel;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Abstractions;
using TPArch.Core.Settings;
using TPArch.UI.Mvvm;
using TPArch.UI.Symbols;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một ô ký hiệu tag trên tab Chú thích: hình + tên loại (Tường / Cửa đi / Cửa sổ), mô tả khi rê chuột.</summary>
    public sealed class TagTileItem
    {
        public TagTileItem(string title, string summary, ImageSource preview)
        {
            Title = title;
            Summary = summary;
            Preview = preview;
        }

        public string Title { get; }

        public string Summary { get; }

        public ImageSource Preview { get; }
    }

    /// <summary>
    /// Ký hiệu tag đang dùng — hiện ở tab Chú thích cạnh nút Tag tường / Tag cửa (chuyển từ tab Tiêu chuẩn 02/11: thiết lập đặt cạnh công cụ dùng nó).
    /// Bấm ô / nút → TPA_TAG_SYMBOLS (bảng thiết kế của module Cài đặt). Đọc qua <see cref="ISettingsService"/>; không gọi AutoCAD API.
    /// </summary>
    public sealed class TagTilesViewModel : ObservableObject
    {
        private readonly ISettingsService? _settings;

        public TagTilesViewModel(ISettingsService? settings, ICommandSender commands)
        {
            _settings = settings;
            DesignCommand = new RelayCommand(() => commands.Send(TpaCommandNames.TagSymbols));
            if (_settings != null)
            {
                _settings.Changed += (sender, args) => Reload();
            }

            Reload();
        }

        public ObservableCollection<TagTileItem> Items { get; } = new ObservableCollection<TagTileItem>();

        public ICommand DesignCommand { get; }

        private void Reload()
        {
            Items.Clear();
            if (_settings is null)
            {
                return;
            }

            try
            {
                TagSymbolSettings symbols = _settings.GetCurrent().TagSymbols;
                foreach (string kind in TagKinds.All)
                {
                    TagSymbol symbol = symbols.For(kind);
                    Items.Add(new TagTileItem(TagKinds.DisplayName(kind), TagSymbolPreview.Describe(symbol),
                        TagSymbolPreview.Render(symbol, TagSymbolRules.SampleValues)));
                }
            }
            catch (Exception)
            {
                // Không đọc được cài đặt (đang đổi bản vẽ): để trống, lần Changed sau nạp lại.
            }
        }
    }
}
