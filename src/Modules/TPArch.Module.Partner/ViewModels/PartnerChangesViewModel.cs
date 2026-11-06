using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Interop;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Partner.ViewModels
{
    /// <summary>Bảng thay đổi xin lệnh làm gì sau khi đóng.</summary>
    public enum PartnerDialogAction
    {
        Close,
        Apply,
        Zoom,
    }

    /// <summary>Một dòng bảng thay đổi: một đối tượng đối tác đã sửa.</summary>
    public sealed class ChangeRowViewModel : ObservableObject
    {
        private bool _isSelected;

        public ChangeRowViewModel(PartnerChange change)
        {
            Change = change ?? throw new ArgumentNullException(nameof(change));
            _isSelected = CanSelect;
        }

        public PartnerChange Change { get; }

        public string File => Path.GetFileName(Change.SourceFile);

        public string KindText => BimKinds.DisplayName(Change.Kind);

        public string Summary => Change.Summary;

        /// <summary>Chi tiết từng trường (cũ → mới, giá trị bên bạn) — tooltip.</summary>
        public string Details => Change.Fields.Count == 0
            ? Change.Summary
            : string.Join("\n", Change.Fields.Select(f => f.Text + (f.Conflict ? $"  (bên bạn: {f.Mine})" : string.Empty)));

        /// <summary>ok / conflict / done / error / unsupported — XAML đổi màu theo đây.</summary>
        public string StatusKind
        {
            get
            {
                if (ApplyStatuses.IsDone(Change.ApplyStatus))
                {
                    return "done";
                }

                if (Change.ApplyStatus == ApplyStatuses.Error)
                {
                    return "error";
                }

                if (Change.ApplyStatus == ApplyStatuses.Unsupported)
                {
                    return "unsupported";
                }

                return Change.Conflict ? "conflict" : "ok";
            }
        }

        public string StatusText
        {
            get
            {
                string applied = ApplyStatuses.DisplayName(Change.ApplyStatus);
                if (applied.Length > 0)
                {
                    return applied;
                }

                return Change.Conflict ? "⚠ Xung đột" : "Áp được";
            }
        }

        /// <summary>Lý do xung đột / thông báo khi áp.</summary>
        public string Note => Change.ApplyMessage.Length > 0 ? Change.ApplyMessage : Change.Conflict ? Change.ConflictReason : Change.Note;

        public bool CanSelect => Change.CanApply && !ApplyStatuses.IsDone(Change.ApplyStatus);

        public bool CanZoom => Change.MyHandle != 0;

        public bool IsSelected
        {
            get => _isSelected && CanSelect;
            set => SetProperty(ref _isSelected, value && CanSelect);
        }
    }

    /// <summary>
    /// Bảng thay đổi giữa màn hình (spec interop "Tab Đối tác", Q2): chọn mục → áp mục đã chọn / áp hết; zoom tới đối tượng. Không gọi
    /// AutoCAD: đóng bảng với <see cref="Action"/> — lệnh TPA_PARTNER_SCAN / _CHANGES áp hoặc zoom rồi mở lại bảng.
    /// </summary>
    public sealed class PartnerChangesViewModel : ObservableObject
    {
        private ChangeRowViewModel? _selected;
        private string _filter = FilterAll;

        public const string FilterAll = "Tất cả";
        public const string FilterOpen = "Chưa áp";
        public const string FilterConflict = "Xung đột / lỗi";

        public PartnerChangesViewModel(IEnumerable<PartnerChange> changes, string summary)
        {
            AllRows = (changes ?? Array.Empty<PartnerChange>()).Select(c => new ChangeRowViewModel(c)).ToList();
            Summary = summary ?? string.Empty;
            SelectAllCommand = new RelayCommand(() => SetAll(true));
            ClearCommand = new RelayCommand(() => SetAll(false));
            ApplySelectedCommand = new RelayCommand(() => Finish(PartnerDialogAction.Apply, AllRows.Where(r => r.IsSelected)),
                () => AllRows.Any(r => r.IsSelected));
            ApplyAllCommand = new RelayCommand(() => Finish(PartnerDialogAction.Apply, AllRows.Where(r => r.CanSelect)),
                () => AllRows.Any(r => r.CanSelect));
            ZoomCommand = new RelayCommand(() =>
            {
                ZoomHandle = Selected?.Change.MyHandle ?? 0;
                Finish(PartnerDialogAction.Zoom, Array.Empty<ChangeRowViewModel>());
            }, () => Selected?.CanZoom == true);
            ApplyFilter();
        }

        /// <summary>Bảng xin đóng (đã đặt <see cref="Action"/>).</summary>
        public event EventHandler? CloseRequested;

        public List<ChangeRowViewModel> AllRows { get; }

        /// <summary>File đối tác không có thay đổi nào (trạng thái trống — Quy chuẩn UI v2 B3).</summary>
        public bool IsEmpty => AllRows.Count == 0;

        public ObservableCollection<ChangeRowViewModel> Rows { get; } = new ObservableCollection<ChangeRowViewModel>();

        public IReadOnlyList<string> Filters { get; } = new[] { FilterAll, FilterOpen, FilterConflict };

        public string Filter
        {
            get => _filter;
            set
            {
                if (SetProperty(ref _filter, value ?? FilterAll))
                {
                    ApplyFilter();
                }
            }
        }

        public string Summary { get; }

        public string Counts
        {
            get
            {
                int ok = AllRows.Count(r => r.StatusKind == "ok");
                int conflict = AllRows.Count(r => r.StatusKind == "conflict");
                int done = AllRows.Count(r => r.StatusKind == "done");
                int other = AllRows.Count - ok - conflict - done;
                return $"{AllRows.Count} thay đổi · {ok} áp được · {conflict} xung đột · {done} đã áp" + (other > 0 ? $" · {other} lỗi / chưa hỗ trợ" : string.Empty);
            }
        }

        public ChangeRowViewModel? Selected
        {
            get => _selected;
            set
            {
                if (SetProperty(ref _selected, value))
                {
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public ICommand SelectAllCommand { get; }

        public ICommand ClearCommand { get; }

        public ICommand ApplySelectedCommand { get; }

        public ICommand ApplyAllCommand { get; }

        public ICommand ZoomCommand { get; }

        public PartnerDialogAction Action { get; private set; } = PartnerDialogAction.Close;

        /// <summary>Thay đổi người dùng chọn áp (khi <see cref="Action"/> = Apply).</summary>
        public List<PartnerChange> Chosen { get; } = new List<PartnerChange>();

        /// <summary>Handle trong file đang mở để zoom tới (khi <see cref="Action"/> = Zoom).</summary>
        public long ZoomHandle { get; private set; }

        public string Hint => "Bấm dòng để xem chi tiết (rê chuột), Zoom tới để xem đối tượng trong file của bạn. Áp được = chỉ đối tác sửa; "
            + "⚠ Xung đột = bạn cũng đã sửa chỗ đó sau khi gửi (hoặc đã xóa) — tool không áp, hãy tự sửa bằng tool. Mỗi mục áp riêng: lỗi thì hoàn tác mục đó.";

        private void SetAll(bool value)
        {
            foreach (ChangeRowViewModel row in AllRows)
            {
                row.IsSelected = value;
            }

            RelayCommand.RaiseCanExecuteChanged();
        }

        private void Finish(PartnerDialogAction action, IEnumerable<ChangeRowViewModel> rows)
        {
            Action = action;
            Chosen.Clear();
            Chosen.AddRange(rows.Select(r => r.Change));
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        private void ApplyFilter()
        {
            Rows.Clear();
            foreach (ChangeRowViewModel row in AllRows.Where(r => _filter == FilterOpen ? r.CanSelect
                : _filter == FilterConflict ? r.StatusKind == "conflict" || r.StatusKind == "error" || r.StatusKind == "unsupported"
                : true))
            {
                Rows.Add(row);
            }
        }
    }
}
