using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows.Input;
using System.Windows.Media;
using TPArch.Core.Settings;
using TPArch.Core.Walls;
using TPArch.Module.Walls.Services;
using TPArch.Module.Walls.Views;
using TPArch.UI.Mvvm;

namespace TPArch.Module.Walls.ViewModels
{
    /// <summary>Cửa sổ thư viện mở từ đâu: tab (đủ nút), bảng cửa (không có nút bấm trong bản vẽ), lệnh Thay cửa (nút "Dùng model").</summary>
    public enum DoorLibraryMode
    {
        Manage,
        Embedded,
        Select,
    }

    /// <summary>Việc người dùng yêu cầu khi đóng cửa sổ (lệnh làm tiếp trong bản vẽ rồi mở lại cửa sổ).</summary>
    public enum DoorLibraryAction
    {
        None,
        PickFromDrawing,
        CreateFromBlock,

        /// <summary>Gắn block động có sẵn trong bản vẽ (của bạn / công ty) vào model — ADR-0011 I8a.</summary>
        AttachDynamic,
        SyncDrawing,
        Use,
    }

    /// <summary>
    /// Cửa sổ "Thư viện cửa" (spec door-library.md): danh sách model bên trái, sửa thông số + ảnh xem trước bên phải;
    /// Thêm / Nhân bản / Xóa / Lưu / Nhập / Xuất; tạo model từ cửa trong bản vẽ hoặc từ nét vẽ (block); cập nhật cửa đang dùng model.
    /// </summary>
    public sealed class DoorLibraryViewModel : ObservableObject
    {
        private readonly ProjectSettings _settings;
        private readonly DoorLibraryStore _store;
        private DoorModelItem? _selected;
        private bool _dirty;
        private string _message = string.Empty;
        private string _error = string.Empty;

        internal DoorLibraryViewModel(ProjectSettings settings, DoorLibraryStore store, DoorLibraryMode mode, string? selectId)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            Mode = mode;

            foreach (DoorTypeDefinition door in settings.DoorTypes)
            {
                string label = string.IsNullOrWhiteSpace(door.Code) ? door.Name : $"{door.Name} ({door.Code})";
                DoorTypes.Add(new OptionItem(door.Id, label));
            }

            SymbolOptions.Add(new OptionItem(string.Empty, "(theo loại cửa)"));
            foreach (string symbol in DoorSymbol.All)
            {
                SymbolOptions.Add(new OptionItem(symbol, DoorSymbol.Label(symbol)));
            }

            foreach (DoorModel model in store.Load(Warnings).Models)
            {
                Models.Add(NewItem(model));
            }

            Selected = Models.FirstOrDefault(m => m.Id == selectId) ?? Models.FirstOrDefault();
            _dirty = false;

            AddCommand = new RelayCommand(Add);
            DuplicateCommand = new RelayCommand(Duplicate, () => Selected != null);
            DeleteCommand = new RelayCommand(Delete, () => Selected != null);
            SaveCommand = new RelayCommand(() => TrySave());
            RemoveBlockCommand = new RelayCommand(() => Selected?.RemoveBlock(), () => Selected?.HasBlock == true);
            PickFromDrawingCommand = new RelayCommand(() => Request(DoorLibraryAction.PickFromDrawing, null));
            CreateFromBlockCommand = new RelayCommand(() => Request(DoorLibraryAction.CreateFromBlock, null));
            AttachBlockCommand = new RelayCommand(() => Request(DoorLibraryAction.CreateFromBlock, Selected?.Id), () => Selected != null);
            AttachDynamicCommand = new RelayCommand(() => Request(DoorLibraryAction.AttachDynamic, Selected?.Id), () => Selected != null);
            SyncDrawingCommand = new RelayCommand(() => Request(DoorLibraryAction.SyncDrawing, Selected?.Id), () => Selected != null);
            UseCommand = new RelayCommand(() => Request(DoorLibraryAction.Use, Selected?.Id), () => Selected != null);
        }

        /// <summary>Cửa sổ đóng lại khi có yêu cầu (View lắng nghe).</summary>
        public event EventHandler? CloseRequested;

        public DoorLibraryMode Mode { get; }

        public string Title => Mode == DoorLibraryMode.Select ? "Chọn model cửa" : "Thư viện cửa";

        /// <summary>Nút cần bấm trong bản vẽ chỉ có khi mở từ tab.</summary>
        public bool DrawingActionsVisible => Mode == DoorLibraryMode.Manage;

        public bool UseVisible => Mode == DoorLibraryMode.Select;

        public List<string> Warnings { get; } = new List<string>();

        public ObservableCollection<DoorModelItem> Models { get; } = new ObservableCollection<DoorModelItem>();

        public ObservableCollection<OptionItem> DoorTypes { get; } = new ObservableCollection<OptionItem>();

        public ObservableCollection<OptionItem> SymbolOptions { get; } = new ObservableCollection<OptionItem>();

        public DoorModelItem? Selected
        {
            get => _selected;
            set
            {
                if (SetProperty(ref _selected, value))
                {
                    OnPropertyChanged(nameof(HasSelection));
                    RelayCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public bool HasSelection => _selected != null;

        public string? SelectedId => _selected?.Id;

        public bool IsDirty => _dirty;

        public string Message
        {
            get => _message;
            private set => SetProperty(ref _message, value);
        }

        public string Error
        {
            get => _error;
            private set => SetProperty(ref _error, value);
        }

        public DoorLibraryAction RequestedAction { get; private set; } = DoorLibraryAction.None;

        public string? RequestedModelId { get; private set; }

        public ICommand AddCommand { get; }

        public ICommand DuplicateCommand { get; }

        public ICommand DeleteCommand { get; }

        public ICommand SaveCommand { get; }

        public ICommand RemoveBlockCommand { get; }

        public ICommand PickFromDrawingCommand { get; }

        public ICommand CreateFromBlockCommand { get; }

        public ICommand AttachBlockCommand { get; }

        /// <summary>Đóng cửa sổ → bấm một block động đã chèn trong bản vẽ → gắn vào model đang chọn (tự dò tham số rộng / lật / góc).</summary>
        public ICommand AttachDynamicCommand { get; }

        public ICommand SyncDrawingCommand { get; }

        public ICommand UseCommand { get; }

        /// <summary>Lưu thư viện (kiểm tra trước). False nếu dữ liệu sai — lý do ở <see cref="Error"/>.</summary>
        public bool TrySave()
        {
            DoorLibrary library = BuildLibrary();
            IReadOnlyList<string> errors = library.Validate();
            if (errors.Count > 0)
            {
                Error = string.Join(" ", errors.Take(3));
                return false;
            }

            try
            {
                _store.Save(library);
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Error = "Không ghi được thư viện: " + ex.Message;
                return false;
            }

            Error = string.Empty;
            _dirty = false;
            Message = $"Đã lưu {library.Models.Count} model — {_store.LibraryFile}";
            return true;
        }

        /// <summary>Nhập file .json (+ block .dwg cạnh file) vào thư viện rồi lưu.</summary>
        public void ImportFrom(string path)
        {
            if (!TrySave())
            {
                return;
            }

            try
            {
                var warnings = new List<string>();
                DoorLibrary library = _store.Load(warnings);
                int count = _store.Import(library, path, warnings);
                _store.Save(library);
                Models.Clear();
                foreach (DoorModel model in library.Models)
                {
                    Models.Add(NewItem(model));
                }

                Selected = Models.LastOrDefault();
                _dirty = false;
                Warnings.AddRange(warnings);
                Error = string.Join(" ", warnings);
                Message = $"Đã nhập {count} model từ {System.IO.Path.GetFileName(path)}.";
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException
                || ex is System.IO.InvalidDataException || ex is ArgumentException
                || ex is System.Runtime.Serialization.SerializationException)
            {
                Error = "Không nhập được: " + ex.Message;
            }
        }

        /// <summary>Xuất model đang chọn (hoặc tất cả) ra file .json + block .dwg cùng thư mục.</summary>
        public void ExportTo(string path, bool all)
        {
            DoorLibrary library = BuildLibrary();
            IEnumerable<string> ids = all || Selected is null ? library.Models.Select(m => m.Id) : new[] { Selected.Id };
            try
            {
                int blocks = _store.Export(library, ids, path);
                Error = string.Empty;
                Message = $"Đã xuất {(all || Selected is null ? library.Models.Count : 1)} model"
                    + (blocks > 0 ? $" + {blocks} file block" : string.Empty) + $" → {path}";
            }
            catch (Exception ex) when (ex is System.IO.IOException || ex is UnauthorizedAccessException)
            {
                Error = "Không xuất được: " + ex.Message;
            }
        }

        private void Request(DoorLibraryAction action, string? modelId)
        {
            if (!TrySave())
            {
                return;
            }

            RequestedAction = action;
            RequestedModelId = modelId;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }

        private void Add()
        {
            DoorTypeDefinition? first = _settings.DoorTypes.FirstOrDefault();
            OpeningTemplate defaults = OpeningTemplate.DefaultFor(first?.Id ?? string.Empty, first?.Symbol ?? DoorSymbol.Door1);
            defaults.Name = first?.Code ?? string.Empty;
            DoorModel model = DoorModel.FromTemplate(defaults, BuildLibrary().UniqueName("Model cửa mới"));
            DoorModelItem item = NewItem(model);
            Models.Add(item);
            Selected = item;
            MarkDirty();
        }

        private void Duplicate()
        {
            if (Selected is null)
            {
                return;
            }

            DoorModel copy = Selected.ToModel().Clone(newId: true);
            copy.Name = BuildLibrary().UniqueName(copy.Name + " - bản sao");
            DoorModelItem item = NewItem(copy);
            Models.Insert(Models.IndexOf(Selected) + 1, item);
            Selected = item;
            MarkDirty();
        }

        private void Delete()
        {
            if (Selected is null)
            {
                return;
            }

            int index = Models.IndexOf(Selected);
            Models.Remove(Selected);
            Selected = Models.Count == 0 ? null : Models[Math.Min(index, Models.Count - 1)];
            Message = "Đã xóa khỏi danh sách — bấm Lưu để ghi. Cửa đã đặt trong bản vẽ vẫn giữ nguyên hình.";
            MarkDirty();
        }

        private DoorLibrary BuildLibrary() => new DoorLibrary { Models = Models.Select(m => m.ToModel()).ToList() };

        private DoorModelItem NewItem(DoorModel model)
        {
            var item = new DoorModelItem(model, id => _settings.FindDoorType(id)?.Symbol ?? DoorSymbol.Guess(id));
            item.Changed += (sender, args) => MarkDirty();
            return item;
        }

        private void MarkDirty()
        {
            _dirty = true;
            Message = "Có thay đổi chưa lưu.";
        }
    }

    /// <summary>Một model trong danh sách: các ô sửa + ảnh xem trước (vẽ lại mỗi khi đổi số).</summary>
    public sealed class DoorModelItem : ObservableObject
    {
        private readonly DoorModel _model;
        private readonly Func<string, string> _typeSymbol;
        private ImageSource? _preview;

        internal DoorModelItem(DoorModel model, Func<string, string> typeSymbol)
        {
            _model = (model ?? throw new ArgumentNullException(nameof(model))).Clone();
            _typeSymbol = typeSymbol;
        }

        public event EventHandler? Changed;

        public string Id => _model.Id;

        public string Name
        {
            get => _model.Name;
            set => Set(v => _model.Name = v ?? string.Empty, value, _model.Name);
        }

        public string DoorTypeId
        {
            get => _model.DoorTypeId;
            set => Set(v => _model.DoorTypeId = v ?? string.Empty, value, _model.DoorTypeId, redraw: true);
        }

        public string Symbol
        {
            get => _model.Symbol;
            set => Set(v => _model.Symbol = v ?? string.Empty, value, _model.Symbol, redraw: true);
        }

        public double Width
        {
            get => _model.Width;
            set => Set(v => _model.Width = v, value, _model.Width, redraw: true);
        }

        public double Height
        {
            get => _model.Height;
            set => Set(v => _model.Height = v, value, _model.Height);
        }

        public double SillHeight
        {
            get => _model.SillHeight;
            set => Set(v => _model.SillHeight = v, value, _model.SillHeight);
        }

        public string OpeningName
        {
            get => _model.OpeningName;
            set => Set(v => _model.OpeningName = v ?? string.Empty, value, _model.OpeningName);
        }

        public double FrameWidth
        {
            get => _model.Style.FrameWidth;
            set => Set(v => _model.Style.FrameWidth = Math.Max(0, v), value, _model.Style.FrameWidth, redraw: true);
        }

        public double LeafThickness
        {
            get => _model.Style.LeafThickness;
            set => Set(v => _model.Style.LeafThickness = Math.Max(0, v), value, _model.Style.LeafThickness, redraw: true);
        }

        public double SwingAngle
        {
            get => _model.Style.SwingAngle;
            set => Set(
                v => _model.Style.SwingAngle = Math.Min(Math.Max(v, OpeningStyle.MinSwingAngle), OpeningStyle.MaxSwingAngle),
                value, _model.Style.SwingAngle, redraw: true);
        }

        /// <summary>Tỉ lệ cánh phía bản lề (cửa 2 cánh), hiển thị theo %.</summary>
        public double LeafPercent
        {
            get => Math.Round(_model.Style.LeafRatio * 100, 1);
            set => Set(v => _model.Style.LeafRatio = Math.Min(Math.Max(v / 100, 0.1), 0.9), value, LeafPercent, redraw: true);
        }

        public string Note
        {
            get => _model.Note;
            set => Set(v => _model.Note = v ?? string.Empty, value, _model.Note);
        }

        public bool HasBlock => _model.Style.HasBlock;

        public string BlockText => !HasBlock
            ? "Vẽ theo tham số của tool (chưa gắn block)."
            : _model.Style.IsDynamic
                ? $"Block động: {_model.Style.BlockName} — {_model.Style.Dynamic.Describe()}"
                : $"Block: {_model.Style.BlockName} (rộng gốc {_model.Style.BlockBaseWidth:0} mm, co giãn theo B)";

        public string Summary => $"{DoorSymbol.Label(EffectiveSymbol)} · {Width:0}×{Height:0}" + (HasBlock ? " · block" : string.Empty);

        public ImageSource Preview => _preview ??= DoorPreview.Render(_model, EffectiveSymbol);

        private string EffectiveSymbol => DoorSymbol.IsValid(_model.Symbol) ? _model.Symbol : _typeSymbol(_model.DoorTypeId);

        public DoorModel ToModel() => _model.Clone();

        public void RemoveBlock()
        {
            _model.Style.BlockName = string.Empty;
            _model.Style.BlockBaseWidth = 0;
            _model.Style.Dynamic = new DoorBlockMap();
            Redraw();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void Set<T>(Action<T> apply, T value, T current, bool redraw = false, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
        {
            if (EqualityComparer<T>.Default.Equals(value, current))
            {
                return;
            }

            apply(value);
            OnPropertyChanged(name);
            OnPropertyChanged(nameof(Summary));
            if (redraw)
            {
                Redraw();
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        private void Redraw()
        {
            _preview = null;
            OnPropertyChanged(nameof(Preview));
            OnPropertyChanged(nameof(HasBlock));
            OnPropertyChanged(nameof(BlockText));
            OnPropertyChanged(nameof(Summary));
        }
    }
}
