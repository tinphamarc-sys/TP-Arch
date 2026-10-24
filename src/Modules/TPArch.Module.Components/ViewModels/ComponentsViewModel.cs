using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using TPArch.Core.Abstractions;
using TPArch.Core.Components;
using TPArch.Module.Components.Services;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Components.ViewModels
{
    /// <summary>
    /// Tab "Cấu kiện" (R3a cột, R3b dầm): lệnh đặt cột / vẽ dầm + danh sách kiểu cột / kiểu dầm (bấm = kiểu để đặt, nhấp đúp = sửa kiểu). Mọi nút chỉ gửi lệnh
    /// TPA_* (rule wpf-mvvm).
    /// </summary>
    public sealed class ComponentsViewModel : ObservableObject
    {
        private readonly ColumnTypeStore _types;
        private readonly BeamTypeStore _beamTypes;
        private BeamTypeItem? _selectedBeamType;
        private readonly SlabTypeStore _slabTypes;
        private SlabTypeItem? _selectedSlabType;
        private readonly ICommandSender _commands;
        private ColumnTypeItem? _selectedColumnType;
        private bool _loading;

        internal ComponentsViewModel(ColumnTypeStore types, BeamTypeStore beamTypes, SlabTypeStore slabTypes, ICommandSender commands)
        {
            _slabTypes = slabTypes ?? throw new ArgumentNullException(nameof(slabTypes));
            _types = types ?? throw new ArgumentNullException(nameof(types));
            _beamTypes = beamTypes ?? throw new ArgumentNullException(nameof(beamTypes));
            _commands = commands ?? throw new ArgumentNullException(nameof(commands));
            PlaceColumnCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.ColumnPlace));
            GridColumnsCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.ColumnGrid));
            ColumnTypesCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.ColumnTypes));
            EditColumnTypeCommand = new RelayCommand(p =>
            {
                if (p is ColumnTypeItem item)
                {
                    _types.PendingSelect = item.Id;
                }

                _commands.Send(ComponentCommandNames.ColumnTypes);
            });
            RegenCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.Regen));
            DrawBeamCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.BeamDraw));
            GridBeamsCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.BeamGrid));
            BeamTypesCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.BeamTypes));
            EditBeamTypeCommand = new RelayCommand(p =>
            {
                if (p is BeamTypeItem item)
                {
                    _beamTypes.PendingSelect = item.Id;
                }

                _commands.Send(ComponentCommandNames.BeamTypes);
            });
            PickSlabCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.SlabPick));
            ScheduleCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.Schedule));
            LintelSettingsCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.LintelSettings));
            SlabTypesCommand = new RelayCommand(() => _commands.Send(ComponentCommandNames.SlabTypes));
            EditSlabTypeCommand = new RelayCommand(p =>
            {
                if (p is SlabTypeItem item)
                {
                    _slabTypes.PendingSelect = item.Id;
                }

                _commands.Send(ComponentCommandNames.SlabTypes);
            });
            _slabTypes.Changed += (sender, args) => ReloadSlabs();
            _slabTypes.CurrentChanged += (sender, args) => SelectCurrentSlab();
            _beamTypes.Changed += (sender, args) => ReloadBeams();
            _beamTypes.CurrentChanged += (sender, args) => SelectCurrentBeam();
            ReloadBeams();
            ReloadSlabs();

            _types.Changed += (sender, args) => Reload();
            _types.CurrentChanged += (sender, args) => SelectCurrent();
            Reload();
        }

        public ObservableCollection<ColumnTypeItem> ColumnTypeItems { get; } = new ObservableCollection<ColumnTypeItem>();

        /// <summary>Kiểu cột để đặt (lệnh đặt cột dùng kiểu này).</summary>
        public ColumnTypeItem? SelectedColumnType
        {
            get => _selectedColumnType;
            set
            {
                if (SetProperty(ref _selectedColumnType, value) && !_loading && value != null)
                {
                    _types.CurrentId = value.Id;
                }
            }
        }

        public ICommand PlaceColumnCommand { get; }

        public ICommand GridColumnsCommand { get; }

        public ICommand ColumnTypesCommand { get; }

        public ICommand EditColumnTypeCommand { get; }

        public ICommand RegenCommand { get; }

        public ObservableCollection<BeamTypeItem> BeamTypeItems { get; } = new ObservableCollection<BeamTypeItem>();

        /// <summary>Kiểu dầm để vẽ.</summary>
        public BeamTypeItem? SelectedBeamType
        {
            get => _selectedBeamType;
            set
            {
                if (SetProperty(ref _selectedBeamType, value) && !_loading && value != null)
                {
                    _beamTypes.CurrentId = value.Id;
                }
            }
        }

        public ICommand DrawBeamCommand { get; }

        public ICommand GridBeamsCommand { get; }

        public ICommand BeamTypesCommand { get; }

        public ICommand EditBeamTypeCommand { get; }

        public ObservableCollection<SlabTypeItem> SlabTypeItems { get; } = new ObservableCollection<SlabTypeItem>();

        /// <summary>Kiểu sàn để tạo.</summary>
        public SlabTypeItem? SelectedSlabType
        {
            get => _selectedSlabType;
            set
            {
                if (SetProperty(ref _selectedSlabType, value) && !_loading && value != null)
                {
                    _slabTypes.CurrentId = value.Id;
                }
            }
        }

        public ICommand PickSlabCommand { get; }

        public ICommand ScheduleCommand { get; }

        public ICommand LintelSettingsCommand { get; }

        public ICommand SlabTypesCommand { get; }

        public ICommand EditSlabTypeCommand { get; }

        private void ReloadSlabs()
        {
            _loading = true;
            try
            {
                SlabTypeItems.Clear();
                foreach (SlabType type in _slabTypes.Types)
                {
                    SlabTypeItems.Add(new SlabTypeItem(type));
                }
            }
            finally
            {
                _loading = false;
            }

            SelectCurrentSlab();
        }

        private void SelectCurrentSlab()
        {
            _loading = true;
            try
            {
                string id = _slabTypes.Current?.Id ?? string.Empty;
                SelectedSlabType = SlabTypeItems.FirstOrDefault(t => t.Id == id);
            }
            finally
            {
                _loading = false;
            }
        }

        private void ReloadBeams()
        {
            _loading = true;
            try
            {
                BeamTypeItems.Clear();
                foreach (BeamType type in _beamTypes.Types)
                {
                    BeamTypeItems.Add(new BeamTypeItem(type));
                }
            }
            finally
            {
                _loading = false;
            }

            SelectCurrentBeam();
        }

        private void SelectCurrentBeam()
        {
            _loading = true;
            try
            {
                string id = _beamTypes.Current?.Id ?? string.Empty;
                SelectedBeamType = BeamTypeItems.FirstOrDefault(t => t.Id == id);
            }
            finally
            {
                _loading = false;
            }
        }

        private void Reload()
        {
            _loading = true;
            try
            {
                ColumnTypeItems.Clear();
                foreach (ColumnType type in _types.Types)
                {
                    ColumnTypeItems.Add(new ColumnTypeItem(type));
                }
            }
            finally
            {
                _loading = false;
            }

            SelectCurrent();
        }

        private void SelectCurrent()
        {
            _loading = true;
            try
            {
                string id = _types.Current?.Id ?? string.Empty;
                SelectedColumnType = ColumnTypeItems.FirstOrDefault(t => t.Id == id);
            }
            finally
            {
                _loading = false;
            }
        }
    }
}
