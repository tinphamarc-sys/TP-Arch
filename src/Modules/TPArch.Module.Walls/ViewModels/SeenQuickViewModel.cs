using System;
using System.Collections.Generic;
using System.Linq;
using TPArch.Core.Walls;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Mini panel nét thấy (chốt 01/12): một ô Loại nét (Nét thấy / Nét khuất / Nét mảnh). Đổi ô → <see cref="KindChanged"/> (áp ngay).</summary>
    public sealed class SeenQuickViewModel : ObservableObject
    {
        private bool _loading;
        private OptionItem? _kind;
        private string _info = string.Empty;

        public SeenQuickViewModel()
        {
            Kinds = SeenLineKinds.All.Select(k => new OptionItem(k, SeenLineKinds.Label(k))).ToList();
        }

        public event EventHandler<string>? KindChanged;

        public IReadOnlyList<OptionItem> Kinds { get; }

        public OptionItem? Kind
        {
            get => _kind;
            set
            {
                if (SetProperty(ref _kind, value) && !_loading && value != null)
                {
                    KindChanged?.Invoke(this, value.Value);
                }
            }
        }

        /// <summary>"3 nét · layer theo ⚙ Tiêu chuẩn" — chữ mờ.</summary>
        public string Info
        {
            get => _info;
            private set => SetProperty(ref _info, value);
        }

        internal void Load(string kind, int count)
        {
            _loading = true;
            try
            {
                Kind = Kinds.FirstOrDefault(k => k.Value == SeenLineKinds.Normalize(kind));
                Info = (count > 1 ? count + " nét · " : string.Empty) + "layer theo ⚙ Tiêu chuẩn";
            }
            finally
            {
                _loading = false;
            }
        }
    }
}
