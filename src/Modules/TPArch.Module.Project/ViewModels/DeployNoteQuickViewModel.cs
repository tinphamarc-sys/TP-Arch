using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Project;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Ghi chú vật liệu đang chọn (bộ theo dõi đọc ra) → nạp mini panel ghi chú.</summary>
    public sealed class DeployNoteInfo
    {
        /// <summary><see cref="RoomDeployRules.NoteCeiling"/> / <see cref="RoomDeployRules.NoteWall"/> / <see cref="RoomDeployRules.NoteFloor"/>.</summary>
        public string Kind { get; set; } = string.Empty;

        /// <summary>Hình chứa ghi chú (A, B…).</summary>
        public string View { get; set; } = string.Empty;

        /// <summary>Tên phòng · hình (dòng phụ đầu panel).</summary>
        public string Title { get; set; } = string.Empty;

        /// <summary>Chữ đang dùng (riêng nếu có, không thì ô hoàn thiện của phòng).</summary>
        public string Text { get; set; } = string.Empty;

        /// <summary>Đang dùng chữ riêng ("Riêng").</summary>
        public bool Own { get; set; }

        public string Arrow { get; set; } = DeployNoteRules.ArrowDot;

        public string Shape { get; set; } = DeployNoteRules.ShapeAuto;

        public List<string> Presets { get; } = new List<string>();
    }

    /// <summary>Một thay đổi trên mini panel ghi chú → lệnh <c>TPA_ROOM_DEPLOY_NOTE</c>.</summary>
    public sealed class DeployNotePatch
    {
        /// <summary>Chữ mới (Đồng bộ → ô hoàn thiện của phòng; Riêng → chỉ ghi chú này); null = không đổi.</summary>
        public string? Text { get; set; }

        /// <summary>Nút gạt: true = Riêng, false = Đồng bộ; null = không đổi.</summary>
        public bool? Own { get; set; }

        /// <summary>Đầu leader; null = không đổi.</summary>
        public string? Arrow { get; set; }

        /// <summary>Dáng leader; null = không đổi.</summary>
        public string? Shape { get; set; }

        /// <summary>Đang ở chế độ Riêng lúc đổi chữ.</summary>
        public bool OwnMode { get; set; }

        /// <summary>Ô chữ đang gõ (không trả focus về bản vẽ).</summary>
        public bool Typed { get; set; }

        // Bên host điền: ghi chú đang sửa.
        public long Entity { get; set; }

        public long Anchor { get; set; }

        public string View { get; set; } = string.Empty;

        public string Kind { get; set; } = string.Empty;
    }

    /// <summary>
    /// Mini panel ghi chú vật liệu (người dùng 25/11: "có minitab điều chỉnh nâng cao cho leader như các kịch bản nội dung ghi chú do người dùng tạo sẵn để lựa chọn nhanh, thay đổi
    /// kiểu leader"; chốt: mẫu trên máy theo loại, sửa chữ = ghi vào phòng + nút gạt Đồng bộ | Riêng). Không gọi AutoCAD — đổi ô = sự kiện <see cref="Changed"/>.
    /// </summary>
    public sealed class DeployNoteQuickViewModel : ObservableObject
    {
        private bool _loading;
        private string _text = string.Empty;
        private string _committed = string.Empty;
        private bool _own;
        private string _kind = string.Empty;
        private Choice? _arrow;
        private bool _straight;
        private string? _selectedPreset;

        public DeployNoteQuickViewModel()
        {
            CommitTextCommand = new RelayCommand(p => CommitText(!Equals(p, "enter"))); // Enter → trả focus về bản vẽ; rời ô (bấm chỗ khác) → không giành focus
            SavePresetCommand = new RelayCommand(() => SavePresetRequested?.Invoke(this, Text), () => Text.Trim().Length > 0);
            RemovePresetCommand = new RelayCommand(() => RemovePresetRequested?.Invoke(this, Text), () => Presets.Contains(Text.Trim()));
            Arrows = new List<Choice>
            {
                new Choice(DeployNoteRules.ArrowDot, "Chấm tròn"),
                new Choice(DeployNoteRules.ArrowClosed, "Mũi tên"),
                new Choice(DeployNoteRules.ArrowTick, "Gạch chéo"),
                new Choice(DeployNoteRules.ArrowNone, "Không đầu"),
            };
        }

        /// <summary>Đổi một ô → host gửi lệnh áp.</summary>
        public event EventHandler<DeployNotePatch>? Changed;

        /// <summary>Lưu chữ đang có thành mẫu của loại ghi chú này.</summary>
        public event EventHandler<string>? SavePresetRequested;

        /// <summary>Bỏ mẫu đang chọn khỏi thư viện.</summary>
        public event EventHandler<string>? RemovePresetRequested;

        public ICommand CommitTextCommand { get; }

        public RelayCommand SavePresetCommand { get; }

        public RelayCommand RemovePresetCommand { get; }

        /// <summary>Mẫu nội dung của loại ghi chú đang chọn (thư viện trên máy).</summary>
        public ObservableCollection<string> Presets { get; } = new ObservableCollection<string>();

        public IReadOnlyList<Choice> Arrows { get; }

        public string KindLabel => _kind == RoomDeployRules.NoteCeiling ? "Trần" : _kind == RoomDeployRules.NoteFloor ? "Sàn" : "Tường thấy";

        public string PresetTip => HasPresets
            ? "Mẫu ghi chú " + KindLabel.ToLowerInvariant() + " đã lưu — chọn để áp"
            : "Chưa có mẫu — gõ chữ rồi bấm Lưu";

        /// <summary>Có mẫu để chọn (danh sách trống → ô chọn mờ, chú thích nhắc cách lưu).</summary>
        public bool HasPresets => Presets.Count > 0;

        public string TextTip => _own ? "Chữ riêng của ghi chú này — Enter để áp" : "Ghi vào ô hoàn thiện " + KindLabel.ToLowerInvariant() + " của phòng (mọi mặt cắt cùng đổi) — Enter để áp";

        /// <summary>Chữ ghi chú (gõ hoặc chọn mẫu).</summary>
        public string Text
        {
            get => _text;
            set
            {
                if (SetProperty(ref _text, value ?? string.Empty))
                {
                    RelayCommand.RaiseCanExecuteChanged();
                    if (_selectedPreset != null && !string.Equals(_selectedPreset, _text.Trim(), StringComparison.Ordinal))
                    {
                        _selectedPreset = null; // chữ khác mẫu → chọn lại cùng mẫu vẫn áp được
                        OnPropertyChanged(nameof(SelectedPreset));
                    }
                }
            }
        }

        /// <summary>Chọn một mẫu trong danh sách → áp ngay.</summary>
        public string? SelectedPreset
        {
            get => _selectedPreset;
            set
            {
                if (!SetProperty(ref _selectedPreset, value) || _loading || string.IsNullOrEmpty(value))
                {
                    return;
                }

                Text = value!;
                _selectedPreset = value; // Text vừa đặt có thể xóa — giữ mẫu đang chọn
                CommitText(false);
            }
        }

        public bool IsShared
        {
            get => !_own;
            set
            {
                if (value)
                {
                    SetOwn(false);
                }
            }
        }

        public bool IsOwn
        {
            get => _own;
            set
            {
                if (value)
                {
                    SetOwn(true);
                }
            }
        }

        public Choice? Arrow
        {
            get => _arrow;
            set
            {
                if (SetProperty(ref _arrow, value) && !_loading && value != null)
                {
                    Changed?.Invoke(this, new DeployNotePatch { Arrow = value.Value });
                }
            }
        }

        public bool IsStraight
        {
            get => _straight;
            set
            {
                if (value)
                {
                    SetShape(true);
                }
            }
        }

        public bool IsSquare
        {
            get => !_straight;
            set
            {
                if (value)
                {
                    SetShape(false);
                }
            }
        }

        public void Load(DeployNoteInfo info)
        {
            _loading = true;
            try
            {
                _kind = info.Kind;
                _own = info.Own;
                Text = info.Text;
                _committed = info.Text;
                Presets.Clear();
                foreach (string preset in info.Presets)
                {
                    Presets.Add(preset);
                }

                Arrow = Arrows.FirstOrDefault(a => a.Value == info.Arrow) ?? Arrows[0];
                _straight = info.Shape == DeployNoteRules.ShapeStraight || (info.Shape == DeployNoteRules.ShapeAuto && info.Kind == RoomDeployRules.NoteWall);
                _selectedPreset = Presets.FirstOrDefault(p => string.Equals(p, info.Text.Trim(), StringComparison.Ordinal));
                foreach (string name in new[] { nameof(SelectedPreset), nameof(HasPresets), nameof(KindLabel), nameof(PresetTip), nameof(TextTip), nameof(IsShared), nameof(IsOwn), nameof(IsStraight), nameof(IsSquare) })
                {
                    OnPropertyChanged(name);
                }

                RelayCommand.RaiseCanExecuteChanged();
            }
            finally
            {
                _loading = false;
            }
        }

        /// <summary>Mẫu đổi (lưu / bỏ) → nạp lại danh sách, giữ chữ đang gõ.</summary>
        public void SetPresets(IEnumerable<string> presets)
        {
            _loading = true;
            try
            {
                Presets.Clear();
                foreach (string preset in presets)
                {
                    Presets.Add(preset);
                }

                _selectedPreset = Presets.FirstOrDefault(p => string.Equals(p, Text.Trim(), StringComparison.Ordinal));
                OnPropertyChanged(nameof(SelectedPreset));
                OnPropertyChanged(nameof(HasPresets));
                OnPropertyChanged(nameof(PresetTip));
                RelayCommand.RaiseCanExecuteChanged();
            }
            finally
            {
                _loading = false;
            }
        }

        private void CommitText(bool typed)
        {
            string text = Text.Trim();
            if (_loading || text.Length == 0 || string.Equals(text, _committed, StringComparison.Ordinal))
            {
                return;
            }

            _committed = text;
            Changed?.Invoke(this, new DeployNotePatch { Text = text, OwnMode = _own, Typed = typed });
        }

        private void SetOwn(bool own)
        {
            if (_own == own)
            {
                return;
            }

            _own = own;
            OnPropertyChanged(nameof(IsShared));
            OnPropertyChanged(nameof(IsOwn));
            OnPropertyChanged(nameof(TextTip));
            if (!_loading)
            {
                Changed?.Invoke(this, new DeployNotePatch { Own = own, Text = own ? Text.Trim() : null });
            }
        }

        private void SetShape(bool straight)
        {
            if (_straight == straight)
            {
                return;
            }

            _straight = straight;
            OnPropertyChanged(nameof(IsStraight));
            OnPropertyChanged(nameof(IsSquare));
            if (!_loading)
            {
                Changed?.Invoke(this, new DeployNotePatch { Shape = straight ? DeployNoteRules.ShapeStraight : DeployNoteRules.ShapeSquare });
            }
        }

        /// <summary>Một lựa chọn trong ô chọn (giá trị + nhãn).</summary>
        public sealed class Choice
        {
            public Choice(string value, string label)
            {
                Value = value;
                Label = label;
            }

            public string Value { get; }

            public string Label { get; }

            public override string ToString() => Label;
        }
    }
}
