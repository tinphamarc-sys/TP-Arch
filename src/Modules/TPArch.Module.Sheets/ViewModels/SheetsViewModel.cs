using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Sheets;
using TPArch.Module.Sheets.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Sheets.ViewModels
{
    /// <summary>
    /// Tab "Xuất bản" (R1b): bộ bản vẽ trên Model theo nhóm. Bấm dòng = zoom vừa khung; nhấp đúp = sửa; ↑ / ↓ đổi thứ tự.
    /// Mọi thay đổi đi qua lệnh TPA_SHEET_* (UNDO được) — ViewModel chỉ đặt Pending* rồi gửi lệnh.
    /// </summary>
    public sealed class SheetsViewModel : ObservableObject
    {
        private readonly ISheetBoard _board;
        private readonly ICommandSender _commands;
        private SheetRowViewModel? _selected;
        private string _summary = string.Empty;

        internal SheetsViewModel(ISheetBoard board, ICommandSender commands)
        {
            _board = board ?? throw new ArgumentNullException(nameof(board));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            NewCommand = new RelayCommand(() => _commands.Send(SheetsCommandNames.New));
            RenumberCommand = new RelayCommand(() => _commands.Send(SheetsCommandNames.Renumber), () => Rows.Count > 0);
            IndexCommand = new RelayCommand(() => _commands.Send(SheetsCommandNames.Index), () => Rows.Count > 0);
            UpdateCommand = new RelayCommand(() => _commands.Send(SheetsCommandNames.Update), () => Rows.Count > 0);
            GotoCommand = new RelayCommand(p => Goto(p as SheetRowViewModel), p => p is SheetRowViewModel);
            EditCommand = new RelayCommand(p => Edit(p as SheetRowViewModel), p => p is SheetRowViewModel);
            MoveUpCommand = new RelayCommand(p => Move(p as SheetRowViewModel, -1), p => p is SheetRowViewModel);
            MoveDownCommand = new RelayCommand(p => Move(p as SheetRowViewModel, 1), p => p is SheetRowViewModel);

            _board.Changed += (sender, args) => Reload();
            _board.Highlighted += (sender, handle) => Selected = Rows.FirstOrDefault(r => r.Handle == handle);
            Reload();
        }

        /// <summary>Theo thứ tự nhóm (KT, NT, KC, ĐN, Khác) rồi thứ tự trong nhóm; View nhóm theo <see cref="SheetRowViewModel.Group"/>.</summary>
        public ObservableCollection<SheetRowViewModel> Rows { get; } = new ObservableCollection<SheetRowViewModel>();

        public SheetRowViewModel? Selected
        {
            get => _selected;
            set => SetProperty(ref _selected, value);
        }

        public bool IsEmpty => Rows.Count == 0;

        public string Summary
        {
            get => _summary;
            private set => SetProperty(ref _summary, value);
        }

        public ICommand NewCommand { get; }

        public ICommand RenumberCommand { get; }

        public ICommand IndexCommand { get; }

        public ICommand UpdateCommand { get; }

        public ICommand GotoCommand { get; }

        public ICommand EditCommand { get; }

        public ICommand MoveUpCommand { get; }

        public ICommand MoveDownCommand { get; }

        /// <summary>Bấm một dòng: zoom vừa khung đó trên Model.</summary>
        public void Goto(SheetRowViewModel? row)
        {
            if (row is null)
            {
                return;
            }

            _board.PendingGoto = row.Handle;
            _commands.Send(SheetsCommandNames.Goto);
        }

        public void Edit(SheetRowViewModel? row)
        {
            if (row is null)
            {
                return;
            }

            _board.PendingEdit = row.Handle;
            _commands.Send(SheetsCommandNames.Edit);
        }

        private void Move(SheetRowViewModel? row, int direction)
        {
            if (row is null)
            {
                return;
            }

            _board.PendingMove = (row.Handle, direction);
            _commands.Send(SheetsCommandNames.Move);
        }

        private void Reload()
        {
            long keep = _selected?.Handle ?? _board.CurrentHandle;
            Rows.Clear();
            var ordered = SheetRules.Ordered(_board.Items.Select(i => i.Frame));
            foreach (SheetFrame frame in ordered)
            {
                SheetItem item = _board.Items.First(i => ReferenceEquals(i.Frame, frame));
                Rows.Add(new SheetRowViewModel(item.Handle, frame) { IsCurrent = item.Handle == _board.CurrentHandle });
            }

            _selected = null;
            Selected = Rows.FirstOrDefault(r => r.Handle == keep);
            int groups = Rows.Select(r => r.Group).Distinct().Count();
            Summary = Rows.Count == 0 ? string.Empty : $"{Rows.Count} bản vẽ · {groups} nhóm";
            OnPropertyChanged(nameof(IsEmpty));
            RelayCommand.RaiseCanExecuteChanged();
        }
    }
}
