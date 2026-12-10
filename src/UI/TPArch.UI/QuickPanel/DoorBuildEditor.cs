using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;
using TPArch.UI.State;

namespace TPArch.UI.QuickPanel
{
    /// <summary>
    /// Ô "Cấu tạo" của mini panel cửa (10/12 — người dùng chốt: theo MÃ cửa, mẫu có sẵn + mẫu của tôi): chọn mẫu đề xuất thông dụng tại Việt Nam → chữ vào ô, sửa tự do; lưu chữ
    /// đang gõ thành mẫu riêng (nhớ trên máy, AGENTS mục 22). Dùng chung panel cửa tool vẽ (module Tường) và panel cửa xref / nền đối tác (module Dự án) — mỗi panel chỉ nghe
    /// <see cref="Committed"/> rồi ghi cấu tạo theo mã của cửa đang bấm.
    /// </summary>
    public sealed class DoorBuildEditor : ObservableObject
    {
        private static List<DoorBuildPreset> _builtIn = new List<DoorBuildPreset>();

        private string _text = string.Empty;
        private string _committed = string.Empty;
        private DoorBuildPreset? _selected;

        public DoorBuildEditor()
        {
            SaveMineCommand = new RelayCommand(SaveMine, () => _text.Trim().Length > 0);
            Refresh();
        }

        /// <summary>Chữ cấu tạo đã chốt (Enter / rời ô / chọn mẫu) — panel ghi theo mã cửa.</summary>
        public event EventHandler<string>? Committed;

        /// <summary>Đọc mẫu có sẵn <c>standards/door-builds.json</c> cạnh DLL (module gọi lúc khởi động; thiếu / hỏng → danh sách rỗng, vẫn gõ tay được).</summary>
        public static void LoadBuiltIn(string? pluginDirectory)
        {
            try
            {
                string path = Path.Combine(pluginDirectory ?? string.Empty, "standards", DoorBuildRules.PresetsFile);
                _builtIn = DoorBuildRules.ParsePresets(File.Exists(path) ? File.ReadAllText(path) : null);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException)
            {
                _builtIn = new List<DoorBuildPreset>();
            }
        }

        /// <summary>Mẫu đề xuất: mẫu của tôi (mới nhất trước) rồi mẫu có sẵn.</summary>
        public ObservableCollection<DoorBuildPreset> Presets { get; } = new ObservableCollection<DoorBuildPreset>();

        public string Text
        {
            get => _text;
            set
            {
                if (SetProperty(ref _text, value ?? string.Empty))
                {
                    OnPropertyChanged(nameof(IsMine));
                    OnPropertyChanged(nameof(NotMine));
                    OnPropertyChanged(nameof(SaveTip));
                    Commit();
                }
            }
        }

        /// <summary>Chọn mẫu → chữ mẫu vào ô và ghi ngay; ô chọn trở về trống để chọn lại được cùng mẫu.</summary>
        public DoorBuildPreset? SelectedPreset
        {
            get => _selected;
            set
            {
                if (value is null)
                {
                    SetProperty(ref _selected, null);
                    return;
                }

                _selected = value;
                Text = value.Text;
                _selected = null;
                OnPropertyChanged();
            }
        }

        /// <summary>Chữ đang gõ đã là mẫu của tôi → nút thành "Bỏ mẫu".</summary>
        public bool IsMine => Mine().Any(t => string.Equals(t, _text.Trim(), StringComparison.OrdinalIgnoreCase));

        public bool NotMine => !IsMine;

        /// <summary>Có mẫu để chọn (thiếu file mẫu + chưa lưu mẫu riêng → ô chọn mờ, vẫn gõ tay được).</summary>
        public bool HasPresets => Presets.Count > 0;

        public string SaveTip => IsMine ? "Bỏ khỏi mẫu của tôi" : "Lưu thành mẫu của tôi";

        public ICommand SaveMineCommand { get; }

        /// <summary>Nạp chữ của cửa đang bấm (không ghi).</summary>
        public void Load(string? text)
        {
            _committed = (text ?? string.Empty).Trim();
            _text = _committed;
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(IsMine));
            OnPropertyChanged(nameof(NotMine));
            OnPropertyChanged(nameof(SaveTip));
        }

        private void Commit()
        {
            string value = _text.Trim();
            if (string.Equals(value, _committed, StringComparison.Ordinal))
            {
                return;
            }

            _committed = value;
            Committed?.Invoke(this, value);
        }

        private void SaveMine()
        {
            List<string> mine = IsMine ? DoorBuildRules.RemoveMine(Mine(), _text) : DoorBuildRules.AddMine(Mine(), _text);
            ToolState.SetObject(DoorBuildRules.MineKey, mine);
            Refresh();
            OnPropertyChanged(nameof(IsMine));
            OnPropertyChanged(nameof(NotMine));
            OnPropertyChanged(nameof(SaveTip));
        }

        private static List<string> Mine() => ToolState.GetObject<List<string>>(DoorBuildRules.MineKey) ?? new List<string>();

        private void Refresh()
        {
            Presets.Clear();
            foreach (DoorBuildPreset preset in DoorBuildRules.Merge(Mine(), _builtIn))
            {
                Presets.Add(preset);
            }

            OnPropertyChanged(nameof(HasPresets));
        }
    }
}
