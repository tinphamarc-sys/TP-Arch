using System;
using System.Windows.Input;

namespace TPArch.UI.Mvvm
{
    /// <summary>
    /// ICommand đơn giản cho nút trên palette. Theo rule wpf-mvvm: nút thay đổi bản vẽ thì Execute chỉ
    /// gọi lệnh TPA_* qua service (vd. ICommandSender), KHÔNG mở transaction trong ViewModel.
    /// </summary>
    public sealed class RelayCommand : ICommand
    {
        private readonly Action<object?> _execute;
        private readonly Func<object?, bool>? _canExecute;

        public RelayCommand(Action execute, Func<bool>? canExecute = null)
            : this(_ => execute(), canExecute is null ? null : new Func<object?, bool>(_ => canExecute()))
        {
            if (execute is null)
            {
                throw new ArgumentNullException(nameof(execute));
            }
        }

        public RelayCommand(Action<object?> execute, Func<object?, bool>? canExecute = null)
        {
            _execute = execute ?? throw new ArgumentNullException(nameof(execute));
            _canExecute = canExecute;
        }

        public event EventHandler? CanExecuteChanged
        {
            add => CommandManager.RequerySuggested += value;
            remove => CommandManager.RequerySuggested -= value;
        }

        public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

        public void Execute(object? parameter) => _execute(parameter);

        /// <summary>Yêu cầu WPF kiểm tra lại CanExecute của mọi nút.</summary>
        public static void RaiseCanExecuteChanged() => CommandManager.InvalidateRequerySuggested();
    }
}
