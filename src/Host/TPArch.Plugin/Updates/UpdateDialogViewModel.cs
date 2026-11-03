using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Threading;
using TPArch.Core.Updates;
using TPArch.UI.Mvvm;

namespace TPArch.Plugin.Updates
{
    /// <summary>
    /// Bảng "có bản mới" (ADR-0014): ghi chú có gì mới → Cập nhật = tải + kiểm tra + chuẩn bị (luồng nền, thanh tiến độ) → xong: nhắc tắt AutoCAD rồi mở lại
    /// (người dùng chốt 02/11: tool KHÔNG tự đóng AutoCAD). Không gọi AutoCAD API.
    /// </summary>
    public sealed class UpdateDialogViewModel : ObservableObject
    {
        private readonly UpdateService _service;
        private readonly UpdateInfo _info;
        private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
        private CancellationTokenSource? _cts;
        private Stage _stage;
        private double _progress;
        private string _status = string.Empty;

        internal UpdateDialogViewModel(UpdateService service, UpdateInfo info)
        {
            _service = service;
            _info = info;
            _stage = service.IsStaged(info.Version) ? Stage.Done : Stage.Ready;
            PrimaryCommand = new RelayCommand(OnPrimary, () => _stage != Stage.Downloading);
            SecondaryCommand = new RelayCommand(OnSecondary);
            UpdateTexts();
        }

        private enum Stage
        {
            Ready,
            Downloading,
            Done,
            Failed,
        }

        public event EventHandler? RequestClose;

        public string Title => $"TP-Arch {_info.Version}";

        public string Subtitle => $"Đang dùng {_service.Current}";

        public string Notes => _info.Notes.Length > 0 ? _info.Notes : "Bản sửa lỗi và cải tiến.";

        public bool IsDownloading => _stage == Stage.Downloading;

        public double Progress
        {
            get => _progress;
            private set => SetProperty(ref _progress, value);
        }

        /// <summary>Dòng nhắc chân bảng (lỗi thay chỗ).</summary>
        public string Status
        {
            get => _status;
            private set => SetProperty(ref _status, value);
        }

        public bool HasError => _stage == Stage.Failed;

        public string PrimaryText => _stage == Stage.Done ? "Đóng" : _stage == Stage.Failed ? "Thử lại" : "Cập nhật";

        public string SecondaryText => _stage == Stage.Downloading ? "Hủy" : "Để sau";

        public bool ShowSecondary => _stage != Stage.Done;

        public ICommand PrimaryCommand { get; }

        public ICommand SecondaryCommand { get; }

        private void OnPrimary()
        {
            if (_stage == Stage.Done)
            {
                RequestClose?.Invoke(this, EventArgs.Empty);
                return;
            }

            Download();
        }

        private void OnSecondary()
        {
            if (_stage == Stage.Downloading)
            {
                _cts?.Cancel();
                return;
            }

            RequestClose?.Invoke(this, EventArgs.Empty);
        }

        private void Download()
        {
            _cts = new CancellationTokenSource();
            CancellationToken token = _cts.Token;
            SetStage(Stage.Downloading);
            Progress = 0;
            var progress = new Progress<double>(p => Progress = p * 100);
            Task.Run(() => _service.StageAsync(_info, progress, token), token).ContinueWith(
                t => _dispatcher.BeginInvoke(new Action(() =>
                {
                    if (t.Status == TaskStatus.RanToCompletion)
                    {
                        SetStage(Stage.Done);
                    }
                    else if (t.IsCanceled || token.IsCancellationRequested)
                    {
                        SetStage(Stage.Ready);
                    }
                    else
                    {
                        SetStage(Stage.Failed, "Chưa tải được: " + (t.Exception?.GetBaseException().Message ?? "lỗi mạng"));
                    }
                })),
                TaskScheduler.Default);
        }

        private void SetStage(Stage stage, string error = "")
        {
            _stage = stage;
            UpdateTexts(error);
            RelayCommand.RaiseCanExecuteChanged();
        }

        private void UpdateTexts(string error = "")
        {
            Status = _stage == Stage.Ready ? "Tải về chạy nền, không ảnh hưởng bản vẽ."
                : _stage == Stage.Downloading ? "Đang tải…"
                : _stage == Stage.Done ? "Đã sẵn sàng. Tắt HẾT AutoCAD, đợi 15 giây rồi mở lại."
                : error;
            OnPropertyChanged(nameof(IsDownloading));
            OnPropertyChanged(nameof(HasError));
            OnPropertyChanged(nameof(PrimaryText));
            OnPropertyChanged(nameof(SecondaryText));
            OnPropertyChanged(nameof(ShowSecondary));
        }
    }
}
