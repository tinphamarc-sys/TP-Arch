using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace TPArch.UI.Mvvm
{
    /// <summary>
    /// Lớp cơ sở cho ViewModel. Tự viết để không phụ thuộc thư viện MVVM ngoài (ADR-0004).
    /// Dùng:  private double _thickness;  public double Thickness { get => _thickness; set => SetProperty(ref _thickness, value); }
    /// </summary>
    public abstract class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
            {
                return false;
            }

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }
}
