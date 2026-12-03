using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Module.Project.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Project.ViewModels
{
    /// <summary>Một dòng chọn bộ trong danh sách của icon Đồng bộ.</summary>
    public sealed class ShareChoiceItem
    {
        public ShareChoiceItem(string label, ICommand command)
        {
            Label = label;
            Command = command;
        }

        public string Label { get; }

        public ICommand Command { get; }
    }

    /// <summary>
    /// Icon Đồng bộ ở đầu palette (spec project-share câu 2, 4): sáng khi file chưa có bộ mà tab bên cạnh có bộ, hoặc có thay đổi bản vẽ chờ; rê chuột = tên file chính + dòng thay đổi;
    /// bấm khi có thay đổi chờ = cập nhật (lệnh), còn lại mở danh sách chọn bộ. Không gọi AutoCAD — chỉ đọc <see cref="ShareUiState"/> và gửi lệnh.
    /// </summary>
    public sealed class ShareChipViewModel : ObservableObject
    {
        private readonly ICommandSender _commands;
        private bool _isOpen;

        public ShareChipViewModel(ICommandSender commands)
        {
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            ClickCommand = new RelayCommand(Click);
            ApplyCommand = new RelayCommand(() => Send(ProjectCommandNames.ShareApply));
            NewSetCommand = new RelayCommand(() => Choose(ShareUiState.NewSet));
            ShareUiState.Changed += (sender, args) => Refresh();
            Refresh();
        }

        public ICommand ClickCommand { get; }

        public ICommand ApplyCommand { get; }

        public ICommand NewSetCommand { get; }

        public ObservableCollection<ShareChoiceItem> Choices { get; } = new ObservableCollection<ShareChoiceItem>();

        public ObservableCollection<string> Lines { get; } = new ObservableCollection<string>();

        public bool Lit => ShareUiState.Lit;

        public bool HasPending => ShareUiState.Pending.Count > 0;

        public bool HasChoices => Choices.Count > 0;

        public bool CanCreate => !ShareUiState.HasShare;

        /// <summary>Dòng đầu danh sách / chú thích: file chính hoặc "chưa có bộ".</summary>
        public string Status => ShareUiState.HasShare
            ? "Bộ dữ liệu dự án: " + (ShareUiState.MainName.Length > 0 ? ShareUiState.MainName : "file này")
            : "File này chưa có bộ dữ liệu dự án";

        /// <summary>Chú thích rê chuột: tên file chính + thay đổi chờ.</summary>
        public string Tip
        {
            get
            {
                string tip = Status;
                if (HasPending)
                {
                    tip += "\nThay đổi từ " + ShareUiState.PendingFrom + " — bấm để cập nhật:\n• " + string.Join("\n• ", ShareUiState.Pending.Take(12));
                }
                else if (!ShareUiState.HasShare && ShareUiState.Candidates.Count > 0)
                {
                    tip += "\nBấm để nhận bộ của tab đang mở";
                }
                else if (ShareUiState.HasShare)
                {
                    tip += "\nĐã đồng bộ";
                }

                return tip;
            }
        }

        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                if (SetProperty(ref _isOpen, value))
                {
                    OnPropertyChanged(nameof(IsClosed));
                }
            }
        }

        public bool IsClosed => !_isOpen;

        private void Click()
        {
            if (HasPending)
            {
                Send(ProjectCommandNames.ShareApply); // câu 2: bấm nút = cập nhật
                return;
            }

            IsOpen = true;
        }

        private void Choose(string key)
        {
            ShareUiState.Choice = key;
            Send(ProjectCommandNames.ShareAssign);
        }

        private void Send(string command)
        {
            IsOpen = false;
            _commands.Send(command);
        }

        private void Refresh()
        {
            try
            {
                Choices.Clear();
                foreach (ShareCandidate candidate in ShareUiState.Candidates)
                {
                    string key = candidate.Key;
                    Choices.Add(new ShareChoiceItem((ShareUiState.HasShare ? "Đổi sang bộ của " : "Nhận bộ của ") + candidate.Label, new RelayCommand(() => Choose(key))));
                }

                Lines.Clear();
                foreach (string line in ShareUiState.Pending.Take(12))
                {
                    Lines.Add(line);
                }
            }
            catch (Exception)
            {
                // Icon chỉ là kênh phụ — lỗi đọc không làm hỏng palette.
            }

            OnPropertyChanged(nameof(Lit));
            OnPropertyChanged(nameof(HasPending));
            OnPropertyChanged(nameof(HasChoices));
            OnPropertyChanged(nameof(CanCreate));
            OnPropertyChanged(nameof(Status));
            OnPropertyChanged(nameof(Tip));
        }
    }
}
